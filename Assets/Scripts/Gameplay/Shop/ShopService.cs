using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Economy;
using Heartforge.Gameplay.Resources;
using Heartforge.Input;
using Heartforge.SaveSystem;
using Heartforge.UI;
using Heartforge.UI.MainMenu;
using UnityEngine;

namespace Heartforge.Gameplay.Shop
{
    public sealed partial class ShopService : MonoBehaviour
    {

        [SerializeField] private ShopData _fallbackShopData;
        [SerializeField] private CardService _cardService;
        [SerializeField] private Heartforge.Gameplay.Towers.TowerService _towerService;
        [SerializeField] private ResourceWalletService _resourceWalletService;
        [SerializeField] private EconomyService _economyService;
        [SerializeField] private CardRewardController _cardRewardController;
        [SerializeField] private UnityEngine.Object _inputReaderSource;
        [SerializeField] private UnityEngine.Object _saveManagerSource;
        [SerializeField] private MainMenuSkinData _skinData;
        [SerializeField] private Heartforge.Input.InputAssistData _inputAssistData;

        private float NavigateThreshold => _inputAssistData != null ? _inputAssistData.MenuNavigateThreshold : InputAssistData.DefaultMenuNavigateThreshold;

        private int _openedFrame = -1;

        private ShopData _activeShopData;
        private int _activeStageIndex = 1;
        private int _activeWave = 1;
        private Heartforge.Gameplay.Waves.WaveManager _waves;
        private const float RefusalSeconds = 2.5f;

        public event Action StateChanged;

        public event Action ShopResolved;

        public bool IsOpen { get; private set; }

        public int SelectedIndex => _primary.Selected;

        // Mouse support, as on the reward screen: the presenter hit-tests the slots (no EventSystem
        // in the gameplay scene) and drives selection and purchase through these.
        public void SelectIndex(int index) => SelectIndex(_primary, index);

        public void SelectIndex(ShopSeat seat, int index)
        {
            if (!IsOpen || seat.Left || index == seat.Selected || index < 0 || index >= seat.OfferList.Count)
            {
                return;
            }

            seat.Selected = index;
            StateChanged?.Invoke();
        }

        public float OpenedAtUnscaledTime { get; private set; }

        public string Title => _activeShopData != null && _activeShopData.PresentationData != null && !string.IsNullOrWhiteSpace(_activeShopData.PresentationData.Title)
            ? _activeShopData.PresentationData.Title
            : (_activeShopData != null ? _activeShopData.DisplayName : LocalizationService.Resolve("Foundry Exchange", "Schmiedebörse"));

        // A refused buy's reason stands in for the subtitle for a moment, in red.
        public string Summary => _primary.Refusal != null ? "<color=#FF7A5C>" + _primary.Refusal + "</color>"
            : _activeShopData != null && _activeShopData.PresentationData != null
            ? _activeShopData.PresentationData.Summary
            : LocalizationService.Resolve("One weapon and one other card per player.", "Eine Waffe und eine andere Karte pro Spieler.");

        // The wave the prices are set for (the wave just completed).
        public int PriceWave => _activeWave;

        public string FooterHint => _activeShopData != null && _activeShopData.PresentationData != null
            ? _activeShopData.PresentationData.FooterHint
            : LocalizationService.Resolve("Confirm or click buys. Cancel or right-click skips the shop.", "Bestätigen oder Klick kauft. Abbrechen oder Rechtsklick überspringt den Shop.");

        public string ResourceSummary => _resourceWalletService != null ? _resourceWalletService.DisplayLabel + ": " + _resourceWalletService.CurrentAmount : string.Empty;

        public string SelectedDescription
        {
            get
            {
                if (_primary.Selected < 0 || _primary.Selected >= _primary.OfferList.Count)
                {
                    return string.Empty;
                }

                // Same rule as the reward screen (Reward_Screen.md): the card body carries the
                // prose, this line carries the numbers.
                var offer = _primary.OfferList[_primary.Selected];
                var effects = offer != null && offer.CardData != null
                    ? Heartforge.Gameplay.Cards.CardEffectDescriber.Describe(offer.CardData)
                    : string.Empty;

                return (string.IsNullOrWhiteSpace(effects) ? ResolveOfferDescription(offer) : effects)
                    + LocalizationService.Resolve("   Cost ", "   Kosten ") + ResolveOfferCost(offer);
            }
        }

        public MainMenuSkinData SkinData => _skinData;

        // For the card faces: the wallet behind the price chip, the build behind the badges, and the
        // glyph bar's active device (REWARD_SHOP_READABILITY_2026-10-19).
        public int WalletAmount => _resourceWalletService != null ? _resourceWalletService.CurrentAmount : 0;

        public CardService Cards => _cardService;

        public IInputReader InputSource => InputReader;

        // P1's; every seat's own are in Seats.
        public IReadOnlyList<ShopOfferData> CurrentOffers => _primary.OfferList;

        private IInputReader InputReader => _inputReaderSource as IInputReader;

        private ISaveManager SaveManager => SaveManagerResolver.Resolve(_saveManagerSource);

        private void Awake()
        {
            if (_cardService == null)
            {
                _cardService = GetComponent<CardService>();
            }

            if (_resourceWalletService == null)
            {
                _resourceWalletService = GetComponent<ResourceWalletService>();
            }

            if (_economyService == null)
            {
                _economyService = GetComponent<EconomyService>();
            }

            if (_cardRewardController == null)
            {
                _cardRewardController = GetComponent<CardRewardController>();
            }

            if (_towerService == null)
            {
                _towerService = GetComponent<Heartforge.Gameplay.Towers.TowerService>();
            }

            _waves = GetComponent<Heartforge.Gameplay.Waves.WaveManager>();
            var presenter = GetComponent<ShopPresenter>();

            if (presenter == null)
            {
                presenter = gameObject.AddComponent<ShopPresenter>();
            }
        }

        private void OnEnable()
        {
            if (InputReader != null)
            {
                InputReader.NavigatePerformed += OnNavigatePerformed;
                InputReader.ConfirmPressed += OnConfirmPressed;
                InputReader.CancelPressed += OnCancelPressed;
                InputReader.PreviousPressed += OnRerollPressed;
            }
        }

        private void OnDisable()
        {
            if (InputReader != null)
            {
                InputReader.NavigatePerformed -= OnNavigatePerformed;
                InputReader.ConfirmPressed -= OnConfirmPressed;
                InputReader.CancelPressed -= OnCancelPressed;
                InputReader.PreviousPressed -= OnRerollPressed;
            }
        }

        // afterBoss: the build phase after a boss opens the shop whatever the stage's wave list says.
        // resumed: a run continued from its save takes up the shop it was left in (G21), and gets no second one once that
        // shop was closed.
        public bool TryOpenForIntermission(Gameplay.Waves.StageData stageData, int completedWaveNumber, bool afterBoss = false, bool resumed = false)
        {
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;
            var shopData = stageData != null && stageData.ShopData != null ? stageData.ShopData : _fallbackShopData;

            if (shopData == null)
            {
                return false;
            }

            var saved = resumed && runSaveData != null && runSaveData.Shop.Wave == Mathf.Max(1, completedWaveNumber) ? runSaveData.Shop : null;

            if (saved != null ? saved.Closed : !afterBoss && !shopData.ShouldOpenAfterWave(completedWaveNumber))
            {
                return false;
            }

            _activeStageIndex = stageData != null ? stageData.StageIndex : 1;
            _activeWave = Mathf.Max(1, completedWaveNumber);
            _activeShopData = shopData;
            CreateSeats();

            if (saved == null || !RestoreOffers(saved))
            {
                BuildOffers();
            }

            _seats.ForEach(seat => seat.Left |= seat.OfferList.Count == 0);

            if (_seats.TrueForAll(seat => seat.Left))
            {
                if (runSaveData != null && runSaveData.IsShopPending)
                {
                    runSaveData.ClearShopPending();
                    SaveManager.SaveRunSaveData(runSaveData);
                }

                return false;
            }

            IsOpen = true;
            OpenedAtUnscaledTime = Time.unscaledTime;
            _openedFrame = Time.frameCount;
            SaveShop();

            if (!_primary.Left && InputReader != null && _cardRewardController != null && _cardRewardController.RewardInputContext != null)
            {
                InputReader.ApplyContext(_cardRewardController.RewardInputContext);
                InputReader.ResetInputState();
            }

            BeginSeats();
            ShopEvents.RaiseShopOpened(CreateEventArgs(_primary, _primary.Selected, false));
            StateChanged?.Invoke();
            return true;
        }

        // C1 (S1, PLAYTEST_2026-12-22): ShopCanvas has six slots in two rows of three - weapon offers on the top
        // row (ShopSlot0-2), the other offers below (ShopSlot3-5).
        public const int MaxShopSlots = 6;
        public const int ShopRowLength = 3;

        public static bool IsWeaponOffer(ShopOfferData offer)
        {
            return offer != null && offer.OfferType == ShopOfferType.Card && offer.CardData != null && offer.CardData.IsWeaponCard;
        }

        // S1 / E4: each buyer takes at most one weapon and one other offer per shop; every Market Insider copy it holds
        // adds one purchase of either kind (E15).
        public static bool MayBuy(int weaponsBought, int othersBought, bool weapon, int extraPurchases)
        {
            var extrasUsed = Mathf.Max(0, weaponsBought - 1) + Mathf.Max(0, othersBought - 1);
            return (weapon ? weaponsBought : othersBought) < 1 || extrasUsed < extraPurchases;
        }

        public int Bought(CardService hand, bool weapon)
        {
            var seat = _seats.Find(candidate => candidate.Hand == hand);
            return seat == null ? 0 : weapon ? seat.WeaponsBought : seat.OthersBought;
        }

        // Whether the seat may still take one of this kind in this shop.
        public bool KindOpen(ShopSeat seat, bool weapon)
        {
            return seat.Hand != null && MayBuy(seat.WeaponsBought, seat.OthersBought, weapon, Mathf.RoundToInt(seat.Hand.Total(CardEffectTarget.ShopExtraOffers)));
        }

        private static void Refuse(ShopSeat seat, string reason)
        {
            seat.Refusal = reason;
            seat.RefusalUntil = Time.unscaledTime + RefusalSeconds;
        }

        // The slot each offer shows in: weapons fill the top row and the others the bottom, in offer order; a kind
        // with more than its row spills into the other row's free slots.
        public static int[] SlotsFor(IReadOnlyList<bool> isWeapon, int rowLength = ShopRowLength)
        {
            var slots = new int[isWeapon.Count];
            int top = 0, bottom = 0;

            for (var index = 0; index < slots.Length; index++)
            {
                slots[index] = isWeapon[index] && top < rowLength ? top++
                    : !isWeapon[index] && bottom < rowLength ? rowLength + bottom++ : -1;
            }

            for (var index = 0; index < slots.Length; index++)
            {
                if (slots[index] < 0)
                {
                    slots[index] = top < rowLength ? top++ : rowLength + bottom++;
                }
            }

            return slots;
        }

        public int[] OfferSlots() => OfferSlots(_primary);

        public int[] OfferSlots(ShopSeat seat)
        {
            return SlotsFor(seat.OfferList.ConvertAll(IsWeaponOffer), RowLength);
        }

        // One pad step over the two rows, offer index in and out. Left/right walks the slots in reading order and
        // wraps, so a single row behaves as before; up/down jumps to the nearest card of the other row as drawn
        // (each row is centred), and stays put when that row is empty.
        public static int Step(int[] slots, int current, Vector2 input, int rowLength = ShopRowLength)
        {
            if (current < 0 || current >= slots.Length)
            {
                return slots.Length > 0 ? 0 : current;
            }

            if (Mathf.Abs(input.x) >= Mathf.Abs(input.y))
            {
                var order = new int[slots.Length];
                var keys = (int[])slots.Clone();

                for (var index = 0; index < order.Length; index++)
                {
                    order[index] = index;
                }

                System.Array.Sort(keys, order);
                var at = System.Array.IndexOf(order, current);
                return order[(at + (input.x > 0f ? 1 : -1) + order.Length) % order.Length];
            }

            var row = slots[current] / rowLength;
            var column = DrawnColumn(slots, current, rowLength);
            var best = current;
            var bestDistance = float.MaxValue;

            for (var index = 0; index < slots.Length; index++)
            {
                var distance = Mathf.Abs(DrawnColumn(slots, index, rowLength) - column);

                if (slots[index] / rowLength != row && (distance < bestDistance || (distance == bestDistance && slots[index] < slots[best])))
                {
                    best = index;
                    bestDistance = distance;
                }
            }

            return best;
        }

        // The card's place in its centred row: its rank there minus the row's middle.
        public static float DrawnColumn(int[] slots, int offer, int rowLength)
        {
            var row = slots[offer] / rowLength;
            int rank = 0, count = 0;

            foreach (var slot in slots)
            {
                if (slot / rowLength == row)
                {
                    count++;
                    rank += slot < slots[offer] ? 1 : 0;
                }
            }

            return rank - (count - 1) * 0.5f;
        }

        // hand: the buyer's - a guest's own cards decide whether a unique or a weapon card can still be its.
        private bool IsOfferAvailable(ShopOfferData offer, int stageIndex, CardService hand)
        {
            if (offer == null || stageIndex < offer.MinStageIndex || stageIndex > offer.MaxStageIndex)
            {
                return false;
            }

            switch (offer.OfferType)
            {
                case ShopOfferType.Card:
                    return offer.CardData != null && hand != null && hand.CanOfferCard(offer.CardData);
                case ShopOfferType.TowerUpgrade:
                    return _towerService != null && _towerService.CanUpgradeSelectedTowerForShop();
                default:
                    return false;
            }
        }

        private void OnNavigatePerformed(Vector2 navigationInput)
        {
            if (Navigate(_primary, navigationInput))
            {
                ShopEvents.RaiseShopOfferSelected(CreateEventArgs(_primary, _primary.Selected, false));
            }
        }

        private bool Navigate(ShopSeat seat, Vector2 input)
        {
            if (!IsOpen || seat.Left || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || IsBelowThreshold(input) || seat.OfferList.Count == 0)
            {
                return false;
            }

            seat.Selected = Step(OfferSlots(seat), seat.Selected, input, RowLength);
            StateChanged?.Invoke();
            return true;
        }

        private bool IsBelowThreshold(Vector2 input) => Mathf.Max(Mathf.Abs(input.x), Mathf.Abs(input.y)) < NavigateThreshold;

        // Mouse click on a slot (the presenter hit-tests, there is no EventSystem in this scene).
        public void TryPurchaseSelectedOffer()
        {
            OnConfirmPressed();
        }

        private void OnConfirmPressed()
        {
            Confirm(_primary);
        }

        // A click in a co-op column goes the same way as that seat's own Confirm. A downed guest cannot buy.
        public void Confirm(ShopSeat seat)
        {
            if (!IsOpen || seat.Left || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || IsDown(seat))
            {
                return;
            }

            // The shop opens *during* a Confirm press, not between two of them: confirming the card
            // reward closes the reward screen, which synchronously raises StateChanged ->
            // WaveManager.OnRewardStateChanged -> StartIntermission -> TryOpenForIntermission. All
            // of that happens inside the ConfirmPressed invocation list, and this handler is also
            // subscribed to ConfirmPressed - so the very press that opened the shop arrived here a
            // moment later and resolved it immediately. The shop was opening and closing within a
            // single frame, every time, which is why three playtests in a row reported "shop still
            // not shown" while the offers were being built correctly.
            //
            // Same shape as WaveManager._intermissionGateResolvedFrame, which exists for the same
            // reason on the same event.
            if (Time.frameCount == _openedFrame)
            {
                return;
            }

            SeatBuy(seat);
        }

        // One buy: the shared wallet pays, the seat's own hand (and through it its loadout) receives. The seats buy one
        // after another on the main thread, check and debit in one TryPurchase, so two in one frame cannot overspend.
        private bool TryBuy(ShopSeat seat)
        {
            var index = seat.Selected;
            var offer = index >= 0 && index < seat.OfferList.Count ? seat.OfferList[index] : null;

            if (offer == null)
            {
                return false;
            }

            var cost = ResolveOfferCost(offer);

            ShopEvents.RaisePurchaseRequested(CreateEventArgs(seat, index, false));

            if (!CanPurchaseOffer(seat, offer) || !TryCommitPurchase(cost))
            {
                if (!KindOpen(seat, IsWeaponOffer(offer)))
                {
                    Refuse(seat, IsWeaponOffer(offer)
                        ? LocalizationService.Resolve("You already bought your weapon in this shop.", "Du hast in diesem Shop schon deine Waffe gekauft.")
                        : LocalizationService.Resolve("You already bought your other card in this shop.", "Du hast in diesem Shop schon deine andere Karte gekauft."));
                    StateChanged?.Invoke();
                }

                Declined?.Invoke(seat, index);
                ShopEvents.RaisePurchaseDeclined(CreateEventArgs(seat, index, false));
                return false;
            }

            var purchased = false;

            switch (offer.OfferType)
            {
                case ShopOfferType.Card:
                    purchased = seat.Hand != null && seat.Hand.TryApplyCard(offer.CardData, cost);
                    break;
                case ShopOfferType.TowerUpgrade:
                    purchased = _towerService != null && _towerService.TryApplyUpgradeFromShop();
                    break;
            }

            if (!purchased)
            {
                RefundPurchase(cost);
                return false;
            }

            seat.WeaponsBought += IsWeaponOffer(offer) ? 1 : 0;
            seat.OthersBought += IsWeaponOffer(offer) ? 0 : 1;
            ShopEvents.RaisePurchaseSucceeded(CreateEventArgs(seat, index, true));

            // Playtest 2026-09-21: "currently i can only buy one item in the shop, make it
            // unlimited as long as the player has the money". Closing on the first purchase
            // made every shop visit a single forced choice; the player could not spend a good
            // Scrap balance even when three offers were all affordable.
            //
            // The bought offer is removed rather than left in place, so a card cannot be bought
            // twice from one visit, and the shop closes on its own once nothing is left.
            seat.OfferList.RemoveAt(index);
            seat.Selected = Mathf.Clamp(index, 0, Mathf.Max(0, seat.OfferList.Count - 1));
            // The neighbour slid under the cursor: another press in this frame was not meant for it.
            seat.BlockedFrame = Time.frameCount;

            if (seat.OfferList.Count == 0)
            {
                Leave(seat, true);
                return true;
            }

            SaveShop();
            StateChanged?.Invoke();
            return true;
        }

        private bool TryCommitPurchase(int cost)
        {
            if (_economyService != null)
            {
                return _economyService.TryPurchase(cost);
            }

            return _resourceWalletService != null && _resourceWalletService.TrySpend(cost);
        }

        private void RefundPurchase(int amount)
        {
            if (_economyService != null)
            {
                _economyService.Refund(amount);
                return;
            }

            _resourceWalletService?.AddFlat(amount);
        }

        // Right click on the open shop (playtest 2026-09-29, mouse everywhere): the pointer's
        // Cancel, as it is on the main menu's panels. Same guard as the key.
        public void RequestSkip()
        {
            RequestLeave(_primary);
        }

        private void OnCancelPressed()
        {
            RequestLeave(_primary);
        }

        // Economy.md requires the UI show "Kosten, Kaufbarkeit, Seltenheit". Affordability used to
        // be evaluated only when Confirm was pressed, so an unaffordable offer looked exactly
        // like an affordable one. ShopPresenter reads this per offer while drawing.
        public bool CanAffordOffer(ShopOfferData offer)
        {
            return offer != null
                && _resourceWalletService != null
                && _resourceWalletService.CurrentAmount >= ResolveOfferCost(offer);
        }

        // Affordable and available: what a Confirm on this offer would actually accept.
        public bool CanPurchaseOffer(ShopOfferData offer) => CanPurchaseOffer(_primary, offer);

        public bool CanPurchaseOffer(ShopSeat seat, ShopOfferData offer)
        {
            return CanAffordOffer(offer)
                && IsOfferAvailable(offer, _activeStageIndex, seat.Hand)
                && KindOpen(seat, IsWeaponOffer(offer));
        }

        private void CloseShop(bool purchased)
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            SaveShop();
            ShopEvents.RaiseShopClosed(CreateEventArgs(_primary, _primary.Selected, purchased));
            ShopResolved?.Invoke();
            StateChanged?.Invoke();
        }

        public string ResolveOfferTitle(ShopOfferData offer)
        {
            if (offer == null)
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(offer.LabelOverride))
            {
                return offer.LabelOverride;
            }

            switch (offer.OfferType)
            {
                case ShopOfferType.Card:
                    return offer.CardData != null ? offer.CardData.DisplayName : "Card";
                case ShopOfferType.TowerUpgrade:
                    return _towerService != null ? _towerService.SelectedTowerUpgradeTitle() : LocalizationService.Resolve("Tower Upgrade", "Turmausbau");
                default:
                    return offer.OfferId;
            }
        }

        public string ResolveOfferDescription(ShopOfferData offer)
        {
            if (offer == null)
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(offer.DescriptionOverride))
            {
                return offer.DescriptionOverride;
            }

            switch (offer.OfferType)
            {
                case ShopOfferType.Card:
                    return offer.CardData != null ? offer.CardData.Description : string.Empty;
                case ShopOfferType.TowerUpgrade:
                    return _towerService != null ? _towerService.SelectedTowerUpgradeDescription() : string.Empty;
                default:
                    return string.Empty;
            }
        }

        // An offer's card face with its price against the wallet, for both shop screens.
        public Heartforge.UI.Cards.CardFaceModel BuildFace(ShopOfferData offer, Heartforge.UI.Cards.CardFaceContext context)
        {
            var model = offer.OfferType == ShopOfferType.Card && offer.CardData != null
                ? Heartforge.UI.Cards.CardFacePresentation.Build(offer.CardData, ResolveOfferRarity(offer), context)
                : Heartforge.UI.Cards.CardFacePresentation.BuildTowerUpgrade(ResolveOfferTitle(offer), ResolveOfferDescription(offer));
            return model.WithPrice(new Heartforge.UI.Cards.CardFacePrice(ResolveOfferCost(offer), WalletAmount));
        }

        public CardRarity ResolveOfferRarity(ShopOfferData offer)
        {
            if (offer != null && offer.OfferType == ShopOfferType.Card && offer.CardData != null)
            {
                return offer.CardData.Rarity;
            }

            return CardRarity.Common;
        }

        private ShopEventArgs CreateEventArgs(ShopSeat seat, int offerIndex, bool purchased)
        {
            var offer = offerIndex >= 0 && offerIndex < seat.OfferList.Count ? seat.OfferList[offerIndex] : null;
            return new ShopEventArgs(
                _activeShopData != null ? _activeShopData.ShopId : string.Empty,
                offer != null ? offer.OfferId : string.Empty,
                ResolveOfferTitle(offer),
                offerIndex,
                ResolveOfferCost(offer),
                purchased);
        }
    }
}