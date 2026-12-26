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

        private readonly List<ShopOfferData> _currentOffers = new List<ShopOfferData>();
        private int _openedFrame = -1;
        private int _primaryBlockedFrame = -1;


        private ShopData _activeShopData;
        private int _activeStageIndex = 1;
        private int _activeWave = 1;
        private int _selectedIndex;
        private Heartforge.Gameplay.Waves.WaveManager _waves;

        // S1 / E4 (PLAYTEST_2026-12-22): what each buyer's hand took in this shop, [0] weapons and [1] other offers.
        private readonly Dictionary<CardService, int[]> _bought = new Dictionary<CardService, int[]>();
        private string _refusal;
        private float _refusalUntil;
        private const float RefusalSeconds = 2.5f;

        public event Action StateChanged;

        public event Action ShopResolved;

        public bool IsOpen { get; private set; }

        public int SelectedIndex => _selectedIndex;

        // Mouse support, as on the reward screen: the presenter hit-tests the slots (no EventSystem
        // in the gameplay scene) and drives selection and purchase through these.
        public void SelectIndex(int index)
        {
            if (!IsOpen || index == _selectedIndex || index < 0 || index >= _currentOffers.Count)
            {
                return;
            }

            _selectedIndex = index;
            StateChanged?.Invoke();
        }

        public float OpenedAtUnscaledTime { get; private set; }

        public string Title => _activeShopData != null && _activeShopData.PresentationData != null && !string.IsNullOrWhiteSpace(_activeShopData.PresentationData.Title)
            ? _activeShopData.PresentationData.Title
            : (_activeShopData != null ? _activeShopData.DisplayName : LocalizationService.Resolve("Foundry Exchange", "Schmiedebörse"));

        // A refused buy's reason stands in for the subtitle for a moment, in red.
        public string Summary => _refusalUntil > 0f ? "<color=#FF7A5C>" + _refusal + "</color>"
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
                if (_selectedIndex < 0 || _selectedIndex >= _currentOffers.Count)
                {
                    return string.Empty;
                }

                // Same rule as the reward screen (Reward_Screen.md): the card body carries the
                // prose, this line carries the numbers.
                var offer = _currentOffers[_selectedIndex];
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

        public IReadOnlyList<ShopOfferData> CurrentOffers => _currentOffers;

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
        public bool TryOpenForIntermission(Gameplay.Waves.StageData stageData, int completedWaveNumber, bool afterBoss = false)
        {
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;
            var shopData = stageData != null && stageData.ShopData != null ? stageData.ShopData : _fallbackShopData;

            if (shopData == null)
            {
                return false;
            }

            var shouldRestore = runSaveData != null && runSaveData.IsShopPending && runSaveData.PendingShopId == shopData.ShopId;

            if (!shouldRestore && !afterBoss && !shopData.ShouldOpenAfterWave(completedWaveNumber))
            {
                return false;
            }

            _activeStageIndex = stageData != null ? stageData.StageIndex : 1;
            _activeWave = Mathf.Max(1, completedWaveNumber);
            _activeShopData = shopData;
            BuildOffers();

            if (_currentOffers.Count == 0)
            {
                if (runSaveData != null && runSaveData.IsShopPending)
                {
                    runSaveData.ClearShopPending();
                    SaveManager.SaveRunSaveData(runSaveData);
                }

                return false;
            }

            _selectedIndex = Mathf.Clamp(_selectedIndex, 0, _currentOffers.Count - 1);
            IsOpen = true;
            OpenedAtUnscaledTime = Time.unscaledTime;
            _openedFrame = Time.frameCount;

            if (SaveManager != null)
            {
                runSaveData = runSaveData ?? new RunSaveData();
                runSaveData.SetShopPending(shopData.ShopId, Title);
                SaveManager.SaveRunSaveData(runSaveData);
            }

            if (InputReader != null && _cardRewardController != null && _cardRewardController.RewardInputContext != null)
            {
                InputReader.ApplyContext(_cardRewardController.RewardInputContext);
                InputReader.ResetInputState();
            }

            BeginSeats();
            ShopEvents.RaiseShopOpened(CreateEventArgs(_selectedIndex, false));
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
            return hand != null && _bought.TryGetValue(hand, out var bought) ? bought[weapon ? 0 : 1] : 0;
        }

        private bool KindAllows(ShopOfferData offer, CardService hand)
        {
            return hand != null && MayBuy(Bought(hand, true), Bought(hand, false), IsWeaponOffer(offer),
                Mathf.RoundToInt(hand.Total(CardEffectTarget.ShopExtraOffers)));
        }

        private void RecordBuy(ShopOfferData offer, CardService hand)
        {
            if (!_bought.TryGetValue(hand, out var bought))
            {
                _bought[hand] = bought = new int[2];
            }

            bought[IsWeaponOffer(offer) ? 0 : 1]++;
        }

        private void Refuse(ShopOfferData offer, CardService hand)
        {
            var seat = _seats.Find(cursor => cursor.Hand == hand);
            var who = seat != null && seat.Player != null && seat.Player.Seat != null ? seat.Player.Seat.Label + ": " : string.Empty;
            _refusal = who + (IsWeaponOffer(offer)
                ? LocalizationService.Resolve("You already bought your weapon in this shop.", "Du hast in diesem Shop schon deine Waffe gekauft.")
                : LocalizationService.Resolve("You already bought your other card in this shop.", "Du hast in diesem Shop schon deine andere Karte gekauft."));
            _refusalUntil = Time.unscaledTime + RefusalSeconds;
        }

        // The slot each offer shows in: weapons fill the top row and the others the bottom, in offer order; a kind
        // with more than three spills into the other row's free slots.
        public static int[] SlotsFor(IReadOnlyList<bool> isWeapon)
        {
            var slots = new int[isWeapon.Count];
            int top = 0, bottom = 0;

            for (var index = 0; index < slots.Length; index++)
            {
                slots[index] = isWeapon[index] && top < ShopRowLength ? top++
                    : !isWeapon[index] && bottom < ShopRowLength ? ShopRowLength + bottom++ : -1;
            }

            for (var index = 0; index < slots.Length; index++)
            {
                if (slots[index] < 0)
                {
                    slots[index] = top < ShopRowLength ? top++ : ShopRowLength + bottom++;
                }
            }

            return slots;
        }

        public int[] OfferSlots()
        {
            var isWeapon = new bool[_currentOffers.Count];

            for (var index = 0; index < isWeapon.Length; index++)
            {
                isWeapon[index] = IsWeaponOffer(_currentOffers[index]);
            }

            return SlotsFor(isWeapon);
        }

        // One pad step over the two rows, offer index in and out. Left/right walks the slots in reading order and
        // wraps, so a single row behaves as before; up/down jumps to the nearest card of the other row as drawn
        // (each row is centred), and stays put when that row is empty.
        public static int Step(int[] slots, int current, Vector2 input)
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

            var row = slots[current] / ShopRowLength;
            var column = DrawnColumn(slots, current);
            var best = current;
            var bestDistance = float.MaxValue;

            for (var index = 0; index < slots.Length; index++)
            {
                var distance = Mathf.Abs(DrawnColumn(slots, index) - column);

                if (slots[index] / ShopRowLength != row && (distance < bestDistance || (distance == bestDistance && slots[index] < slots[best])))
                {
                    best = index;
                    bestDistance = distance;
                }
            }

            return best;
        }

        // The card's place in its centred row: its rank there minus the row's middle.
        private static float DrawnColumn(int[] slots, int offer)
        {
            var row = slots[offer] / ShopRowLength;
            int rank = 0, count = 0;

            foreach (var slot in slots)
            {
                if (slot / ShopRowLength == row)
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
            if (!IsOpen || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || IsBelowThreshold(navigationInput) || _currentOffers.Count == 0)
            {
                return;
            }

            _selectedIndex = Step(OfferSlots(), _selectedIndex, navigationInput);
            ShopEvents.RaiseShopOfferSelected(CreateEventArgs(_selectedIndex, false));
            StateChanged?.Invoke();
        }

        private bool IsBelowThreshold(Vector2 input) => Mathf.Max(Mathf.Abs(input.x), Mathf.Abs(input.y)) < NavigateThreshold;

        // Mouse click on a slot (the presenter hit-tests, there is no EventSystem in this scene).
        public void TryPurchaseSelectedOffer()
        {
            OnConfirmPressed();
        }

        private void OnConfirmPressed()
        {
            if (!IsOpen || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || _selectedIndex < 0 || _selectedIndex >= _currentOffers.Count)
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

            if (_primaryBlockedFrame == Time.frameCount)
            {
                return;
            }

            TryBuy(_selectedIndex, _cardService);
        }

        // One buy, by any seat: the shared wallet pays, the buyer's hand (and through it the buyer's loadout)
        // receives. Check and debit are one TryPurchase on the main thread, and the bought offer leaves the list
        // before the next press is handled, so two seats in one frame can neither overspend nor buy it twice.
        private bool TryBuy(int index, CardService hand)
        {
            var offer = index >= 0 && index < _currentOffers.Count ? _currentOffers[index] : null;

            if (offer == null)
            {
                return false;
            }

            var cost = ResolveOfferCost(offer);

            ShopEvents.RaisePurchaseRequested(CreateEventArgs(index, false));

            if (!CanPurchase(offer, hand) || !TryCommitPurchase(cost))
            {
                if (!KindAllows(offer, hand))
                {
                    Refuse(offer, hand);
                    StateChanged?.Invoke();
                }

                ShopEvents.RaisePurchaseDeclined(CreateEventArgs(index, false));
                return false;
            }

            var purchased = false;

            switch (offer.OfferType)
            {
                case ShopOfferType.Card:
                    purchased = hand != null && hand.TryApplyCard(offer.CardData, cost);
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

            RecordBuy(offer, hand);
            ShopEvents.RaisePurchaseSucceeded(CreateEventArgs(index, true));

            // Playtest 2026-09-21: "currently i can only buy one item in the shop, make it
            // unlimited as long as the player has the money". Closing on the first purchase
            // made every shop visit a single forced choice; the player could not spend a good
            // Scrap balance even when three offers were all affordable.
            //
            // The bought offer is removed rather than left in place, so a card cannot be bought
            // twice from one visit, and the shop closes on its own once nothing is left.
            _currentOffers.RemoveAt(index);
            ShiftCursors(index);

            if (_currentOffers.Count == 0)
            {
                CloseShop(true);
                return true;
            }

            StateChanged?.Invoke();
            return true;
        }

        // Every cursor keeps pointing at the offer it was on; one that was on the bought offer moves to its
        // neighbour and ignores presses for the rest of this frame.
        private void ShiftCursors(int removed)
        {
            if (_selectedIndex == removed)
            {
                _primaryBlockedFrame = Time.frameCount;
            }

            _selectedIndex = AfterRemoval(_selectedIndex, removed, _currentOffers.Count);

            foreach (var seat in _seats)
            {
                if (seat.Selected == removed)
                {
                    seat.BlockedFrame = Time.frameCount;
                }

                seat.Selected = AfterRemoval(seat.Selected, removed, _currentOffers.Count);
            }
        }

        public static int AfterRemoval(int selected, int removed, int remaining)
        {
            return Mathf.Clamp(selected > removed ? selected - 1 : selected, 0, Mathf.Max(0, remaining - 1));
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
            OnCancelPressed();
        }

        private void OnCancelPressed()
        {
            // Same single-frame guard as OnConfirmPressed: whichever press opened the shop must
            // not also dismiss it.
            if (!IsOpen || Heartforge.Gameplay.Waves.WaveStatePresenter.BlocksChoiceInput || Time.frameCount == _openedFrame)
            {
                return;
            }

            CloseShop(false);
        }

        // Shop.md requires the UI show "Kosten, Kaufbarkeit, Seltenheit". Affordability used to
        // be evaluated only when Confirm was pressed, so an unaffordable offer looked exactly
        // like an affordable one. ShopPresenter reads this per offer while drawing.
        public bool CanAffordOffer(ShopOfferData offer)
        {
            return offer != null
                && _resourceWalletService != null
                && _resourceWalletService.CurrentAmount >= ResolveOfferCost(offer);
        }

        // Affordable and available: what a Confirm on this offer would actually accept.
        public bool CanPurchaseOffer(ShopOfferData offer)
        {
            return CanPurchase(offer, _cardService);
        }

        // The same for one co-op seat's hand (the autopilot's guest probe).
        public bool CanPurchaseOffer(ShopOfferData offer, CardService hand)
        {
            return CanPurchase(offer, hand);
        }

        private bool CanPurchase(ShopOfferData offer, CardService hand)
        {
            return offer != null
                && _resourceWalletService != null
                && _resourceWalletService.CurrentAmount >= ResolveOfferCost(offer)
                && IsOfferAvailable(offer, _activeStageIndex, hand)
                && KindAllows(offer, hand);
        }

        private void CloseShop(bool purchased)
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            EndSeats();

            if (SaveManager != null)
            {
                var runSaveData = SaveManager.LoadRunSaveData() ?? new RunSaveData();
                runSaveData.ClearShopPending();
                SaveManager.SaveRunSaveData(runSaveData);
            }

            if (InputReader != null && _cardRewardController != null && _cardRewardController.GameplayInputContext != null)
            {
                InputReader.ApplyContext(_cardRewardController.GameplayInputContext);
                InputReader.ResetInputState();
            }

            ShopEvents.RaiseShopClosed(CreateEventArgs(_selectedIndex, purchased));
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

        public CardRarity ResolveOfferRarity(ShopOfferData offer)
        {
            if (offer != null && offer.OfferType == ShopOfferType.Card && offer.CardData != null)
            {
                return offer.CardData.Rarity;
            }

            return CardRarity.Common;
        }

        private ShopEventArgs CreateEventArgs(int offerIndex, bool purchased)
        {
            var offer = offerIndex >= 0 && offerIndex < _currentOffers.Count ? _currentOffers[offerIndex] : null;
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