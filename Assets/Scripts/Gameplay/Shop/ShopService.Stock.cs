using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Waves;
using Heartforge.SaveSystem;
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
            CapturePriceBasis();
            _seats.FindAll(seat => !seat.Left).ForEach(seat => DrawOffers(seat, RowLength, RowLength));
        }

        // Every available offer competes by weight, without replacement (Economy.md), for the seat's own hand. A new shop is
        // always full: the table alone ran short (no weapon while one waits for a slot, few unlocked or offerable cards),
        // so what it lacks comes from the reward pool, then - on a reroll - from the offers shown before, then from the
        // other kind. A weapon the hand holds may come back at once (G7), or six of a kind are out of reach.
        private void DrawOffers(ShopSeat seat, int weapons, int others)
        {
            var hand = seat.Hand;
            var offers = seat.OfferList;
            var shown = offers.ToArray();
            offers.Clear();

            var offerTable = _activeShopData != null ? _activeShopData.OfferTableData : null;
            var authored = offerTable != null ? offerTable.Offers : null;

            if (authored == null || hand == null)
            {
                return;
            }

            var table = new List<ShopOfferData>(authored);
            // A pool card the table lists stays the table's: its stage range and price hold.
            var pool = new List<ShopOfferData>();

            foreach (var card in hand.PoolCards)
            {
                if (card != null && !table.Exists(offer => offer != null && offer.CardData == card))
                {
                    pool.Add(PoolOffer(card));
                }
            }

            table.RemoveAll(offer => !IsOfferAvailable(offer, _activeStageIndex, hand));
            pool.RemoveAll(offer => !IsOfferAvailable(offer, _activeStageIndex, hand));
            hand.PrepareOfferWeights(_waves != null && _waves.IsEndless ? EndlessRules.RarityStage(_waves.EndlessRound, _activeStageIndex) : _activeStageIndex);

            bool WasShown(ShopOfferData offer) => System.Array.IndexOf(shown, offer) >= 0 && !hand.HoldsWeaponOf(offer.CardData);
            var before = table.FindAll(WasShown);
            before.AddRange(pool.FindAll(WasShown));
            table.RemoveAll(before.Contains);
            pool.RemoveAll(before.Contains);
            var sources = new[] { table, pool, before };

            DrawKind(seat, sources, true, weapons);
            DrawKind(seat, sources, false, others);
            DrawKind(seat, sources, false, weapons + others - offers.Count);
            DrawKind(seat, sources, true, weapons + others - offers.Count);

            // Never an empty redraw: the offers on show stay.
            if (offers.Count == 0)
            {
                offers.AddRange(shown);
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

        private static void DrawKind(ShopSeat seat, List<ShopOfferData>[] sources, bool weapons, int count)
        {
            foreach (var source in sources)
            {
                while (count > 0)
                {
                    var drawn = DrawWeightedIndex(seat.Hand, source, weapons);

                    if (drawn < 0)
                    {
                        break;
                    }

                    seat.OfferList.Add(source[drawn]);
                    source.RemoveAt(drawn);
                    count--;
                }
            }
        }

        // R2.3 / E8: a weapon the hand holds x1.5. A pool card weighs as in a reward.
        private static float DrawWeight(CardService hand, ShopOfferData offer) => offer.FromPool
            ? hand.ResolveOfferWeight(offer.CardData)
            : offer.SelectionWeight * hand.OwnedWeaponFactor(offer.CardData);

        // Among the candidates of one kind. Returns -1 when every remaining one is weighted 0, which is the author
        // saying "never offer these" - filling the slot anyway would defeat the weight.
        private static int DrawWeightedIndex(CardService hand, List<ShopOfferData> candidates, bool weapons)
        {
            float KindWeight(ShopOfferData offer) => IsWeaponOffer(offer) == weapons ? DrawWeight(hand, offer) : 0f;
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

        // G9 (owner 2026-12-26): a normal card - base 36, the median of the non-weapon offers - costs 1.5 x the mean
        // Scrap income of the last three waves per seat; every other offer keeps its ratio to 36.
        public const int NormalCardCost = 36;
        public const float NormalCardIncomeShare = 1.5f;

        // The floor under a run of poor waves: a normal card never costs less than 12. (The first shop's mean is about 17.)
        public const float MinIncomePerSeat = 8f;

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
        // Counted per seat, and saved with the shop, so a reload does not start over.
        public const float RerollShare = 0.25f;
        public const float RerollGrowth = 1.5f;

        // How often P1's shop was rerolled (the presenter deals the new cards in when it rises).
        public int Rerolls => _primary.Rerolls;

        public int RerollPrice => RerollPriceOf(_primary);

        public int RerollPriceOf(ShopSeat seat) => RerollPriceFor(ResolvePrice(NormalCardCost), seat.Rerolls);

        public static int RerollPriceFor(int normalCardPrice, int rerolls)
        {
            return Mathf.Max(1, Mathf.RoundToInt(normalCardPrice * RerollShare * Mathf.Pow(RerollGrowth, rerolls)));
        }

        private void OnRerollPressed()
        {
            TryReroll();
        }

        public bool TryReroll() => TryReroll(_primary);

        // The seat's own offers, paid by the shared wallet. Online each player has a shop and a wallet of their own, so
        // it needs no message.
        public bool TryReroll(ShopSeat seat)
        {
            if (!IsOpen || seat.Left || IsDown(seat) || WaveStatePresenter.BlocksChoiceInput || Time.frameCount == _openedFrame
                || Time.frameCount == seat.RerolledFrame || seat.OfferList.Count == 0)
            {
                return false;
            }

            if (!TryCommitPurchase(RerollPriceOf(seat)))
            {
                Refuse(seat, LocalizationService.Resolve("Not enough Scrap to reroll.", "Nicht genug Schrott zum Neuwürfeln."));
                ShopEvents.RaisePurchaseDeclined(CreateEventArgs(seat, -1, false));
                StateChanged?.Invoke();
                return false;
            }

            seat.Rerolls++;
            var weapons = seat.OfferList.FindAll(IsWeaponOffer).Count;
            DrawOffers(seat, weapons, seat.OfferList.Count - weapons);
            seat.RerolledFrame = seat.BlockedFrame = Time.frameCount;
            seat.Selected = Mathf.Clamp(seat.Selected, 0, Mathf.Max(0, seat.OfferList.Count - 1));
            SaveShop();
            ShopEvents.RaiseShopOfferSelected(CreateEventArgs(seat, seat.Selected, false));
            StateChanged?.Invoke();
            return true;
        }

        // ---- G21: a quit inside the shop -------------------------------------------------------------------------

        private void SaveShop()
        {
            if (SaveManager == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData() ?? new RunSaveData();
            var state = new RunSaveData.ShopState { Wave = _activeWave, Closed = !IsOpen, MeanIncome = PriceMeanIncome };

            foreach (var seat in _seats)
            {
                state.Seats.Add(new RunSaveData.ShopSeatState
                {
                    OfferIds = seat.OfferList.ConvertAll(offer => offer.OfferId),
                    WeaponsBought = seat.WeaponsBought,
                    OthersBought = seat.OthersBought,
                    Rerolls = seat.Rerolls,
                    Left = seat.Left
                });
            }

            runSaveData.Shop = state;

            if (IsOpen)
            {
                runSaveData.SetShopPending(_activeShopData != null ? _activeShopData.ShopId : string.Empty, Title);
            }
            else
            {
                runSaveData.ClearShopPending();
            }

            SaveManager.SaveRunSaveData(runSaveData);
        }

        // False when the run goes on with another number of players: they get a new shop. An offer this build no longer
        // has is left out.
        private bool RestoreOffers(RunSaveData.ShopState saved)
        {
            // Continued with another player count: new offers, but what a seat already bought and rerolled still counts.
            if (saved.Seats.Count != _seats.Count)
            {
                for (var index = 0; index < Mathf.Min(saved.Seats.Count, _seats.Count); index++)
                {
                    _seats[index].WeaponsBought = saved.Seats[index].WeaponsBought;
                    _seats[index].OthersBought = saved.Seats[index].OthersBought;
                    _seats[index].Rerolls = saved.Seats[index].Rerolls;
                    _seats[index].Left |= saved.Seats[index].Left;
                }

                return false;
            }

            PriceMeanIncome = saved.MeanIncome;

            for (var index = 0; index < _seats.Count; index++)
            {
                var seat = _seats[index];
                var state = saved.Seats[index];
                seat.OfferList.AddRange(state.OfferIds.ConvertAll(id => FindOffer(seat.Hand, id)));
                seat.OfferList.RemoveAll(offer => offer == null);
                seat.WeaponsBought = state.WeaponsBought;
                seat.OthersBought = state.OthersBought;
                seat.Rerolls = state.Rerolls;
                seat.Left |= state.Left;
            }

            return true;
        }

        private ShopOfferData FindOffer(CardService hand, string id)
        {
            var table = _activeShopData != null && _activeShopData.OfferTableData != null ? _activeShopData.OfferTableData.Offers : null;

            foreach (var offer in table ?? System.Array.Empty<ShopOfferData>())
            {
                if (offer != null && offer.OfferId == id)
                {
                    return offer;
                }
            }

            foreach (var card in hand != null ? hand.PoolCards : System.Array.Empty<CardData>())
            {
                if (card != null && ShopOfferData.PoolOfferId(card) == id)
                {
                    return PoolOffer(card);
                }
            }

            return null;
        }
    }
}
