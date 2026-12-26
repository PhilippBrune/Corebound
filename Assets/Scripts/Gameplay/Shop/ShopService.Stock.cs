using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Waves;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Shop
{
    // What the shop holds and what it asks for it (0.4.3 S1-S3): the draw, the prices, the reroll.
    public sealed partial class ShopService
    {
        // ---- S1: the draw ----------------------------------------------------------------------------------------

        private readonly Dictionary<CardData, ShopOfferData> _poolOffers = new Dictionary<CardData, ShopOfferData>();

        private void BuildOffers()
        {
            _currentOffers.Clear();
            _bought.Clear();
            _refusalUntil = 0f;
            _rerolls = 0;
            CapturePriceBasis();
            DrawOffers(ShopRowLength, ShopRowLength);
        }

        // Every available offer competes by weight, without replacement (Shop.md). A new shop always has six offers: the
        // table alone ran short (no weapon while one waits for a slot, few unlocked or offerable cards), so what it lacks
        // comes from the reward pool, then - on a reroll - from the offers shown before, then from the other kind.
        private void DrawOffers(int weapons, int others)
        {
            var shown = _currentOffers.ToArray();
            _currentOffers.Clear();

            var offerTable = _activeShopData != null ? _activeShopData.OfferTableData : null;
            var authored = offerTable != null ? offerTable.Offers : null;

            if (authored == null || _cardService == null)
            {
                return;
            }

            var table = new List<ShopOfferData>(authored);
            // A pool card the table lists stays the table's: its stage range and price hold.
            var pool = new List<ShopOfferData>();

            foreach (var card in _cardService.PoolCards)
            {
                if (card != null && !table.Exists(offer => offer != null && offer.CardData == card))
                {
                    pool.Add(PoolOffer(card));
                }
            }

            table.RemoveAll(offer => !IsOfferAvailable(offer, _activeStageIndex, _cardService));
            pool.RemoveAll(offer => !IsOfferAvailable(offer, _activeStageIndex, _cardService));
            _cardService.PrepareOfferWeights(_waves != null && _waves.IsEndless ? EndlessRules.RarityStage(_waves.EndlessRound, _activeStageIndex) : _activeStageIndex);

            var before = table.FindAll(offer => System.Array.IndexOf(shown, offer) >= 0);
            before.AddRange(pool.FindAll(offer => System.Array.IndexOf(shown, offer) >= 0));
            table.RemoveAll(before.Contains);
            pool.RemoveAll(before.Contains);
            var sources = new[] { table, pool, before };

            DrawKind(sources, true, weapons);
            DrawKind(sources, false, others);
            DrawKind(sources, false, weapons + others - _currentOffers.Count);
            DrawKind(sources, true, weapons + others - _currentOffers.Count);

            // Never an empty redraw: the offers on show stay.
            if (_currentOffers.Count == 0)
            {
                _currentOffers.AddRange(shown);
            }
        }

        private ShopOfferData PoolOffer(CardData card)
        {
            if (!_poolOffers.TryGetValue(card, out var offer) || offer == null)
            {
                _poolOffers[card] = offer = ShopOfferData.ForPoolCard(card);
            }

            return offer;
        }

        private void DrawKind(List<ShopOfferData>[] sources, bool weapons, int count)
        {
            foreach (var source in sources)
            {
                while (count > 0)
                {
                    var drawn = DrawWeightedIndex(source, weapons);

                    if (drawn < 0)
                    {
                        break;
                    }

                    _currentOffers.Add(source[drawn]);
                    source.RemoveAt(drawn);
                    count--;
                }
            }
        }

        // R2.3 / E8: an owned weapon x1.5, judged by P1's hand - the one the offers are drawn for (shortcut: a guest's
        // loadout does not tip the shared shop; upgrade when the shop draws per seat). A pool card weighs as in a reward.
        private float DrawWeight(ShopOfferData offer) => offer.FromPool
            ? _cardService.ResolveOfferWeight(offer.CardData)
            : offer.SelectionWeight * _cardService.OwnedWeaponFactor(offer.CardData);

        // Among the candidates of one kind. Returns -1 when every remaining one is weighted 0, which is the author
        // saying "never offer these" - filling the slot anyway would defeat the weight.
        private int DrawWeightedIndex(List<ShopOfferData> candidates, bool weapons)
        {
            float KindWeight(ShopOfferData offer) => IsWeaponOffer(offer) == weapons ? DrawWeight(offer) : 0f;
            var totalWeight = 0f;

            foreach (var candidate in candidates)
            {
                totalWeight += KindWeight(candidate);
            }

            if (totalWeight <= Mathf.Epsilon)
            {
                return -1;
            }

            var roll = Random.value * totalWeight;

            for (var index = 0; index < candidates.Count; index++)
            {
                roll -= KindWeight(candidates[index]);

                if (roll <= 0f && KindWeight(candidates[index]) > 0f)
                {
                    return index;
                }
            }

            return candidates.FindLastIndex(candidate => KindWeight(candidate) > 0f);
        }

        // ---- S2: prices ------------------------------------------------------------------------------------------

        // F2 (owner 2026-12-26): a normal card - base 36, the median of the non-weapon offers - costs 0.6 x the mean
        // Scrap income of the last three waves per seat; every other offer keeps its ratio to 36.
        public const int NormalCardCost = 36;
        public const float NormalCardIncomeShare = 0.6f;

        // The floor under a run of poor waves: a normal card never costs less than 12.
        public const float MinIncomePerSeat = 20f;

        // Taken when the shop opens, so no price moves while it is open. -1: no wave has paid yet.
        public float PriceMeanIncome { get; private set; } = -1f;

        // Local co-op shares one wallet; online every player has a wallet and a shop of their own.
        public int PriceSeats => Heartforge.Gameplay.Coop.Online.NetSession.IsRunning ? 1 : Heartforge.Gameplay.Coop.CoopSession.PlayerCount;

        private void CapturePriceBasis()
        {
            PriceMeanIncome = _resourceWalletService != null ? _resourceWalletService.MeanWaveIncome : -1f;
        }

        public static float IncomePrice(int baseCost, float meanIncome, int seats)
        {
            return (float)baseCost / NormalCardCost * NormalCardIncomeShare * Mathf.Max(MinIncomePerSeat, meanIncome / Mathf.Max(1, seats));
        }

        public int ResolveOfferCost(ShopOfferData offer)
        {
            return offer != null ? ResolvePrice(offer.Cost) : 0;
        }

        private int ResolvePrice(int baseCost)
        {
            var stageFactor = _activeShopData != null ? _activeShopData.StagePriceMultiplier : 1f;
            var price = Mathf.RoundToInt(HeatRules.ShopPriceMultiplier * (PriceMeanIncome >= 0f
                ? IncomePrice(baseCost, PriceMeanIncome, PriceSeats)
                : OfferPrice(baseCost, stageFactor, _activeWave, CoopPriceShare)));
            return _economyService != null ? _economyService.ResolveCost(price) : price;
        }

        // The fallback while the run has no income on record (0.4.2's price by wave): base x stage factor
        // x (1 + 0.15 per wave after the first), the bases set so a Stage 1 offer costs about one wave's Scrap.
        public const float PricePerWave = 0.15f;

        public static int OfferPrice(int baseCost, float stageFactor, int wave, float coopShare)
        {
            return Mathf.Max(0, Mathf.RoundToInt(baseCost * stageFactor * (1f + PricePerWave * (Mathf.Max(1, wave) - 1)) * coopShare));
        }

        // Fallback only, an income price divides by the seats itself: the shared wallet earns the co-op Scrap share times
        // the extra enemies, and every seat buys its own pair (owner 2026-12-25). 1 solo, online and in Endless.
        private float CoopPriceShare => _waves != null && _waves.IsEndless ? 1f : CoopPriceShareFor(PriceSeats, _activeStageIndex);

        public static float CoopPriceShareFor(int players, int stageIndex)
        {
            var seats = Mathf.Max(1, players);
            return Heartforge.Gameplay.Coop.CoopRules.ScrapMultiplierFor(seats, stageIndex)
                * Heartforge.Gameplay.Coop.CoopRules.CountMultiplierFor(seats) / seats;
        }

        // ---- S3: the reroll --------------------------------------------------------------------------------------

        // F3 (owner 2026-12-26): the first costs 25 % of a normal card, each further one in the same shop half as much
        // again. The price follows ResolvePrice, so income, Heat and discounts are in it.
        // Not saved: a quit in the shop goes on with the next wave, and the shop after that is a new one, so a reload
        // rerolls nothing.
        public const float RerollShare = 0.25f;
        public const float RerollGrowth = 1.5f;

        private int _rerolls;
        private int _rerolledFrame = -1;

        // How often this shop was rerolled (the presenter deals the new cards in when it rises).
        public int Rerolls => _rerolls;

        public int RerollPrice => RerollPriceFor(ResolvePrice(NormalCardCost), _rerolls);

        public static int RerollPriceFor(int normalCardPrice, int rerolls)
        {
            return Mathf.Max(1, Mathf.RoundToInt(normalCardPrice * RerollShare * Mathf.Pow(RerollGrowth, rerolls)));
        }

        private void OnRerollPressed()
        {
            TryReroll();
        }

        // Any seat's, paid by the shared wallet. Online each player has a shop and a wallet of their own, so it needs no
        // message. One per frame: two seats pressing together pay once.
        public bool TryReroll()
        {
            if (!IsOpen || WaveStatePresenter.BlocksChoiceInput || Time.frameCount == _openedFrame || Time.frameCount == _rerolledFrame || _currentOffers.Count == 0)
            {
                return false;
            }

            if (!TryCommitPurchase(RerollPrice))
            {
                _refusal = LocalizationService.Resolve("Not enough Scrap to reroll.", "Nicht genug Schrott zum Neuwürfeln.");
                _refusalUntil = Time.unscaledTime + RefusalSeconds;
                ShopEvents.RaisePurchaseDeclined(CreateEventArgs(-1, false));
                StateChanged?.Invoke();
                return false;
            }

            _rerolls++;
            _rerolledFrame = Time.frameCount;
            var weapons = _currentOffers.FindAll(IsWeaponOffer).Count;
            DrawOffers(weapons, _currentOffers.Count - weapons);

            // A buy pressed in this same frame was meant for the card that just left.
            _primaryBlockedFrame = Time.frameCount;
            _selectedIndex = Mathf.Clamp(_selectedIndex, 0, Mathf.Max(0, _currentOffers.Count - 1));

            foreach (var seat in _seats)
            {
                seat.BlockedFrame = Time.frameCount;
                seat.Selected = Mathf.Clamp(seat.Selected, 0, Mathf.Max(0, _currentOffers.Count - 1));
            }

            ShopEvents.RaiseShopOfferSelected(CreateEventArgs(_selectedIndex, false));
            StateChanged?.Invoke();
            return true;
        }
    }
}
