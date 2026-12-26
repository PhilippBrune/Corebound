using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Waves;
using Heartforge.Gameplay.Weapons;
using Heartforge.Input;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Coop
{
    // Specs/DIY/COOP_CARDS_2026-11-23.md, C1/C2: every player picks a card at the same time. The wave
    // goes on when the last player has picked; after 20 s everyone still picking gets their
    // highlighted card. PLAYTEST_2026-12-09 E3: one equal band per seat (P1 on top), headed in the
    // seat colour, each with that player's offer as the same card faces the reward screen uses.
    // P1's band shows CardRewardController's state, which P1's reader already drives; a guest's band
    // is driven by the guest's own reader. The mouse belongs to the seat that holds it. While the
    // bands show, the scene's reward panel is switched off so it neither shows nor takes clicks.
    public sealed class CoopRewardRows : MonoBehaviour
    {
        private const float PickSeconds = 20f;
        private const float ClickGuardSeconds = 0.5f;
        private const int SlotCount = 3;
        private const float Side = 16f;
        private const string RewardCanvasName = "RewardCanvas";
        private const string RewardPanelPath = "RewardScreen/CardRewardChoicePanel";
        private static readonly Color Backdrop = new Color(0.02f, 0.04f, 0.06f, 0.94f);

        // Band layout in the 1080-high reference (the canvas matches height, so it holds at every aspect).
        public const float CanvasHeight = 1080f;
        public const float TitleHeight = 78f;
        public const float BottomMargin = 18f;
        public const float BandGap = 10f;
        public const float CardPadding = 18f;
        public const float CardGap = 34f;
        public const float HeaderWidth = 300f;
        public const float MaxCardScale = 0.85f;

        // The reward screen's slot; a face is built at this size and scaled, so it looks the same, only smaller.
        public static readonly Vector2 CardSize = new Vector2(360f, 440f);

        public static float BandHeight(int bands) => (CanvasHeight - TitleHeight - BottomMargin - BandGap * (bands - 1)) / bands;

        public static float BandTop(int index, int bands) => TitleHeight + index * (BandHeight(bands) + BandGap);

        public static float CardScale(int bands) => Mathf.Min(MaxCardScale, (BandHeight(bands) - 2f * CardPadding) / CardSize.y);

        // Relative to the band's centre: the cards sit centred in what the header column leaves.
        public static float CardCenterX(int slot, int bands) => HeaderWidth * 0.5f + (slot - 1) * (CardSize.x * CardScale(bands) + CardGap);

        private sealed class Band
        {
            public RectTransform Root;
            public Text Header;
            public Text Status;
            public readonly RectTransform[] Slots = new RectTransform[SlotCount];
            public readonly CardFaceView[] Faces = new CardFaceView[SlotCount];
            public readonly CardFaceModel[] Models = new CardFaceModel[SlotCount];
            public string Shown;
            public string Revealed;
        }

        private sealed class Guest
        {
            public PlayerCombatController Player;
            public CoopSession.Seat Seat;
            public HeartforgeInputReader Reader;
            public int Selected;
            public bool Picked;
            public string PickedName;
            // T7: the pick is applied only when everyone has picked, so Cancel can take it back until then.
            public CardData Pending;
            public int ChangedFrame = -1;
            public Action<Vector2> OnNavigate;
            public Action OnConfirm;
            public Action OnCancel;
            public Band Band;
        }

        private static CoopRewardRows s_instance;
        private readonly List<Guest> _guests = new List<Guest>();
        private CardRewardController _controller;
        private Canvas _canvas;
        private Text _title;
        private Band _primary;
        private GameObject _hiddenPanel;
        private Vector2 _lastPointer;
        private bool _active;
        private float _openedAt;
        private int _secondsShown;

        // PLAYTEST_2026-12-17 T6: a tick for each of the last seconds.
        public const int TickSeconds = 5;

        // P1's pick waits while a guest is still choosing.
        public static bool WaitingForGuests => s_instance != null && s_instance._active && s_instance._guests.Exists(guest => !guest.Picked);

        // The bands are up: every pick (P1's too) waits for the others and is applied in ApplyPendingPicks.
        public static bool Active => s_instance != null && s_instance._active;

        // T6: the second to tick when the clock moved from `before` to `now` whole seconds left, else 0.
        public static int TickFor(int before, int now) => now >= 1 && now <= TickSeconds && now < before ? now : 0;

        // T7: a pick can be taken back until everyone has picked; neither a pick nor an undo acts twice in one
        // frame, so the press that changed it cannot also change it back (CLAUDE.md, single-frame consumption).
        public static bool CanUndo(bool picked, bool everyonePicked, int changedFrame, int frame) => picked && !everyonePicked && changedFrame != frame;

        public static bool CanPick(bool picked, int changedFrame, int frame) => !picked && changedFrame != frame;

        // Called once by CardRewardController.FinishReward, when the last player has picked: the guests' cards land.
        public static void ApplyPendingPicks()
        {
            if (s_instance == null)
            {
                return;
            }

            foreach (var guest in s_instance._guests)
            {
                var card = guest.Pending;
                guest.Pending = null;

                // CanOfferCard keeps cards that cannot be taken out of the offer, so this is not expected to fail.
                if (card != null && guest.Player != null && guest.Player.Cards != null && !guest.Player.Cards.TryApplyCard(card))
                {
                    Debug.LogWarning("[Coop] " + guest.Seat.Label + "'s card " + card.CardId + " could not be applied");
                }
            }
        }

        public void Add(PlayerCombatController player, CoopSession.Seat seat)
        {
            s_instance = this;
            _guests.Add(new Guest { Player = player, Seat = seat, Reader = seat.Reader });
        }

        private void OnDestroy()
        {
            End();

            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void Update()
        {
            if (_controller == null)
            {
                _controller = FindFirstObjectByType<CardRewardController>();
            }

            var open = _controller != null && _controller.IsOpen;

            if (open && !_active)
            {
                Begin();
            }
            else if (!open && _active)
            {
                End();
            }

            if (!_active)
            {
                return;
            }

            // The clock stands while the pause or a hint card holds the screen, so nobody is auto-picked behind it.
            if (WaveStatePresenter.BlocksChoiceInput)
            {
                _openedAt += Time.unscaledDeltaTime;
            }

            // T6: no tick while the pause or a hint holds the clock (it stands still then).
            var tick = 0;

            if (!WaveStatePresenter.BlocksChoiceInput)
            {
                var secondsLeft = SecondsLeft();
                tick = TickFor(_secondsShown, secondsLeft);
                _secondsShown = secondsLeft;
            }

            if (tick > 0)
            {
                var theme = UIManager.Instance != null ? UIManager.Instance.DefaultTheme : null;
                Heartforge.Audio.AudioManager.PlayCueStatic(theme == null ? null : tick == 1 ? theme.ChoiceTickLastCue : theme.ChoiceTickCue);
                Debug.Log("[Coop] COUNTDOWN tick=" + tick);
            }

            // C2: the time is up - everyone still picking takes what they have highlighted.
            if (Time.unscaledTime - _openedAt >= PickSeconds)
            {
                foreach (var guest in _guests)
                {
                    Pick(guest);
                }

                if (!_controller.PrimaryPicked)
                {
                    _controller.ConfirmSelection();
                }
            }

            // The timeout may have closed the reward this frame.
            if (!_controller.IsOpen)
            {
                End();
                return;
            }

            HandleMouse();
            Render();
        }

        private void Begin()
        {
            _active = true;
            _openedAt = Time.unscaledTime;
            _secondsShown = SecondsLeft();
            EnsureCanvas();
            HideScenePanel();
            var bands = 1 + _guests.Count;
            var p1 = CoopSession.Seats.Count > 0 ? CoopSession.Seats[0] : null;
            _primary = PlaceBand(_primary, 0, bands, "P1", p1 != null ? p1.Colour : CoopSession.Colours[0]);

            for (var index = 0; index < _guests.Count; index++)
            {
                var guest = _guests[index];
                var hand = guest.Player != null ? guest.Player.Cards : null;
                guest.Selected = 0;
                guest.PickedName = null;
                guest.Pending = null;
                guest.ChangedFrame = -1;
                guest.Picked = hand == null || guest.Player == null;

                if (!guest.Picked)
                {
                    _controller.OpenOffer(index + 1, hand);
                    guest.Picked = hand.CurrentOffer.Count == 0;
                }

                guest.Band = PlaceBand(guest.Band, index + 1, bands, guest.Seat.Label, guest.Seat.Colour);

                if (guest.Reader != null)
                {
                    var captured = guest;
                    guest.OnNavigate = direction => Navigate(captured, direction);
                    guest.OnConfirm = () => Confirm(captured);
                    guest.OnCancel = () => Undo(captured);
                    guest.Reader.NavigatePerformed += guest.OnNavigate;
                    guest.Reader.ConfirmPressed += guest.OnConfirm;
                    guest.Reader.CancelPressed += guest.OnCancel;

                    // The reward's controls (Navigate, Confirm) live in the reward context.
                    if (_controller.RewardInputContext != null)
                    {
                        guest.Reader.ApplyContext(_controller.RewardInputContext);
                    }
                }
            }

            _canvas.gameObject.SetActive(true);
        }

        private void End()
        {
            _active = false;

            foreach (var guest in _guests)
            {
                if (guest.Reader != null && guest.OnNavigate != null)
                {
                    guest.Reader.NavigatePerformed -= guest.OnNavigate;
                    guest.Reader.ConfirmPressed -= guest.OnConfirm;
                    guest.Reader.CancelPressed -= guest.OnCancel;

                    if (_controller != null && _controller.GameplayInputContext != null)
                    {
                        guest.Reader.ApplyContext(_controller.GameplayInputContext);
                    }
                }

                guest.OnNavigate = null;
                guest.OnConfirm = null;
                guest.OnCancel = null;
            }

            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }

            if (_hiddenPanel != null)
            {
                _hiddenPanel.SetActive(true);
                _hiddenPanel = null;
            }
        }

        private void Navigate(Guest guest, Vector2 direction)
        {
            var offer = guest.Player != null && guest.Player.Cards != null ? guest.Player.Cards.CurrentOffer : null;

            if (guest.Picked || offer == null || offer.Count == 0 || WaveStatePresenter.BlocksChoiceInput
                || Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y)) < _controller.NavigateThreshold)
            {
                return;
            }

            var step = Mathf.Abs(direction.y) >= Mathf.Abs(direction.x) ? (direction.y > 0f ? -1 : 1) : (direction.x > 0f ? 1 : -1);
            guest.Selected = (guest.Selected + step + offer.Count) % offer.Count;
        }

        // A press while pause or a hint holds the screen is not a pick; the timeout's Pick ignores that.
        private void Confirm(Guest guest)
        {
            if (!WaveStatePresenter.BlocksChoiceInput && CanPick(guest.Picked, guest.ChangedFrame, Time.frameCount))
            {
                Pick(guest);
            }
        }

        // T7: B / Esc on the guest's own device takes the pick back while someone is still choosing. A Cancel
        // that just closed the pause is consumed there (BlocksChoiceInput), so it does not also undo.
        private void Undo(Guest guest)
        {
            if (!_active || guest.Pending == null || WaveStatePresenter.BlocksChoiceInput || !CanUndo(guest.Picked, !WaitingForGuests && _controller.PrimaryPicked, guest.ChangedFrame, Time.frameCount))
            {
                return;
            }

            guest.Picked = false;
            guest.Pending = null;
            guest.PickedName = null;
            guest.ChangedFrame = Time.frameCount;
        }

        private void Pick(Guest guest)
        {
            var hand = guest.Player != null ? guest.Player.Cards : null;

            if (guest.Picked || hand == null || hand.CurrentOffer.Count == 0)
            {
                guest.Picked = true;
                TryFinish();
                return;
            }

            var card = hand.CurrentOffer[Mathf.Clamp(guest.Selected, 0, hand.CurrentOffer.Count - 1)];
            guest.Pending = card;
            guest.Picked = true;
            guest.PickedName = card.DisplayName;
            guest.ChangedFrame = Time.frameCount;
            TryFinish();
        }

        private void TryFinish()
        {
            if (_active && !WaitingForGuests && _controller != null)
            {
                _controller.CoopPicksDone();
            }
        }

        // Hover selects, a click takes - in the band of the seat that holds the mouse (P1 unless a guest does).
        private void HandleMouse()
        {
            var mouse = Mouse.current;

            if (mouse == null || WaveStatePresenter.BlocksChoiceInput)
            {
                return;
            }

            var pointer = mouse.position.ReadValue();
            var moved = (pointer - _lastPointer).sqrMagnitude > 4f;
            _lastPointer = pointer;
            var clicked = mouse.leftButton.wasPressedThisFrame && Time.unscaledTime - _openedAt > ClickGuardSeconds;

            if (!moved && !clicked)
            {
                return;
            }

            var guest = MouseGuest(mouse);
            var band = guest != null ? guest.Band : _primary;

            for (var slot = 0; band != null && slot < SlotCount; slot++)
            {
                if (!MenuKit.Contains(band.Slots[slot], pointer))
                {
                    continue;
                }

                if (guest == null)
                {
                    _controller.SelectIndex(slot);

                    if (clicked)
                    {
                        _controller.ConfirmSelection();
                    }
                }
                else if (!guest.Picked)
                {
                    guest.Selected = slot;

                    if (clicked)
                    {
                        Pick(guest);
                    }
                }

                return;
            }
        }

        private Guest MouseGuest(Mouse mouse)
        {
            foreach (var guest in _guests)
            {
                var devices = guest.Seat != null ? guest.Seat.Devices : null;

                for (var index = 0; devices != null && index < devices.Count; index++)
                {
                    if (devices[index] == mouse)
                    {
                        return guest;
                    }
                }
            }

            return null;
        }

        // The scene's reward screen stays open (it holds the screen for UIManager) but its panel goes
        // dark, so its own mouse hit-test finds no active slot.
        private void HideScenePanel()
        {
            var canvas = GameObject.Find(RewardCanvasName);
            var panel = canvas != null ? canvas.transform.Find(RewardPanelPath) : null;

            if (panel != null && panel.gameObject.activeSelf)
            {
                panel.gameObject.SetActive(false);
                _hiddenPanel = panel.gameObject;
            }
        }

        // ---- View ------------------------------------------------------------------------------

        private void EnsureCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            _canvas = BuildCanvas(transform, "CoopRewardRows", out _title);
        }

        // Backdrop and title line, shared with the co-op shop (CoopShopColumns).
        public static Canvas BuildCanvas(Transform parent, string name, out Text title)
        {
            var canvasObject = new GameObject(name);
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Above RewardCanvas (301) and ShopCanvas (302), below OverlayCanvas (450+): pause and notices stay on top.
            canvas.sortingOrder = 310;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, CanvasHeight);
            scaler.matchWidthOrHeight = 1f;
            var root = canvas.GetComponent<RectTransform>();
            var backdrop = MenuKit.AddImage(root, null, Backdrop);
            MenuKit.Stretch(backdrop.rectTransform);
            title = MenuKit.AddText(root, UIFontResolver.Resolve(), 30, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, 0f, 0f, 0f, TitleHeight);
            var rect = title.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, TitleHeight);
            return canvas;
        }

        private Band PlaceBand(Band band, int index, int bands, string label, Color colour)
        {
            var font = UIFontResolver.Resolve();

            if (band == null)
            {
                band = new Band { Root = MenuKit.AddGroup(_canvas.GetComponent<RectTransform>(), "Band_" + label) };
                MenuKit.Stretch(MenuKit.AddImage(band.Root, CardFaceSprites.Plate, MenuKit.PlateColor).rectTransform);
                MenuKit.Stretch(MenuKit.AddImage(band.Root, CardFaceSprites.Outline, MenuKit.WithAlpha(colour, 0.75f)).rectTransform);
                band.Header = MenuKit.AddText(band.Root, font, 52, FontStyle.Bold, TextAnchor.UpperLeft, colour, 28f, 14f, HeaderWidth - 40f, 64f);
                band.Status = MenuKit.AddText(band.Root, font, 19, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, 28f, 88f, HeaderWidth - 40f, 200f);
                band.Status.horizontalOverflow = HorizontalWrapMode.Wrap;

                for (var slot = 0; slot < SlotCount; slot++)
                {
                    var slotObject = new GameObject("Slot" + slot, typeof(RectTransform)) { layer = band.Root.gameObject.layer };
                    slotObject.transform.SetParent(band.Root, false);
                    band.Slots[slot] = (RectTransform)slotObject.transform;
                    band.Slots[slot].sizeDelta = CardSize;
                    band.Faces[slot] = CardFaceView.Ensure(band.Slots[slot]);
                    // Packed cards: only the selected one glows, or the halos run together.
                    band.Faces[slot].IdleGlow = false;
                }
            }

            band.Header.text = label;
            band.Root.anchorMin = new Vector2(0f, 1f);
            band.Root.anchorMax = new Vector2(1f, 1f);
            band.Root.pivot = new Vector2(0.5f, 1f);
            band.Root.offsetMin = new Vector2(Side, -BandTop(index, bands) - BandHeight(bands));
            band.Root.offsetMax = new Vector2(-Side, -BandTop(index, bands));
            band.Status.rectTransform.sizeDelta = new Vector2(HeaderWidth - 40f, BandHeight(bands) - 100f);

            for (var slot = 0; slot < SlotCount; slot++)
            {
                band.Slots[slot].localScale = Vector3.one * CardScale(bands);
                band.Slots[slot].anchoredPosition = new Vector2(CardCenterX(slot, bands), 0f);
                band.Models[slot] = null;
            }

            band.Shown = null;
            band.Revealed = null;
            return band;
        }

        private int SecondsLeft() => Mathf.Max(0, Mathf.CeilToInt(PickSeconds - (Time.unscaledTime - _openedAt)));

        private void Render()
        {
            var left = SecondsLeft();
            _title.text = LocalizationService.Resolve("Choose a card - one each", "Wählt eine Karte - jeder eine") + "  ·  " + _controller.PendingRewardLabel;

            var p1 = _controller.InputSource;
            var reroll = _controller.RemainingRerolls > 0
                ? CardScreenGlyphs.Key(p1, "Previous", "LB", "Q") + LocalizationService.Resolve(" Reroll (", " Neu würfeln (") + _controller.RemainingRerolls + LocalizationService.Resolve(" left)", " übrig)")
                : _controller.PaidRerollPrice > 0
                    ? CardScreenGlyphs.Key(p1, "Previous", "LB", "Q") + LocalizationService.Resolve(" Reroll (", " Neu würfeln (") + _controller.PaidRerollPrice + LocalizationService.Resolve(" Scrap)", " Schrott)")
                    : null;
            RenderBand(_primary, _controller.Cards, CardFaceContext.ResolveLoadout(_controller.Cards), _controller.SelectedIndex, _controller.PrimaryPicked, p1, reroll, left);

            foreach (var guest in _guests)
            {
                RenderBand(guest.Band, guest.Player != null ? guest.Player.Cards : null, guest.Player != null ? guest.Player.Loadout : null, guest.Selected, guest.Picked, guest.Reader, null, left);
            }
        }

        // Faces are rebuilt only when the offer, the selection or the pick changed; after a pick the
        // offer is gone, so the band keeps the taken card's face from before.
        private static void RenderBand(Band band, CardService hand, WeaponLoadoutRuntime loadout, int selected, bool picked, IInputReader reader, string extra, int secondsLeft)
        {
            if (band == null)
            {
                return;
            }

            var offer = hand != null ? hand.CurrentOffer : (IReadOnlyList<CardData>)Array.Empty<CardData>();
            var pickedTitle = picked && selected >= 0 && selected < SlotCount && band.Models[selected] != null ? band.Models[selected].Title : null;
            band.Status.text = picked
                ? "<color=#6ADB80><b>" + LocalizationService.Resolve("picked", "gewählt") + "</b></color> - " + CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc")
                    + LocalizationService.Resolve(" to change", " zum Ändern") + "\n" + (pickedTitle ?? "-") + "\n\n"
                    + LocalizationService.Resolve("Waiting for the others...", "Warte auf die anderen...")
                : CardScreenGlyphs.ConfirmKey(reader) + LocalizationService.Resolve(" Take", " Nehmen") + (extra != null ? "\n" + extra : string.Empty) + "\n\n" + secondsLeft + " s";

            var ids = string.Empty;

            for (var index = 0; index < offer.Count; index++)
            {
                ids += (offer[index] != null ? offer[index].CardId : "-") + "|";
            }

            var shown = picked ? "picked " + selected : ids + selected;

            if (shown == band.Shown)
            {
                return;
            }

            band.Shown = shown;

            if (!picked)
            {
                var context = CardFaceContext.FromRun(hand, loadout);

                for (var slot = 0; slot < SlotCount; slot++)
                {
                    band.Models[slot] = slot < offer.Count && offer[slot] != null ? CardFacePresentation.Build(offer[slot], hand.ResolveOfferedRarity(offer[slot]), context) : null;
                }
            }

            var reveal = !picked && ids != band.Revealed;

            for (var slot = 0; slot < SlotCount; slot++)
            {
                var model = band.Models[slot];
                var show = model != null && (!picked || slot == selected);
                band.Slots[slot].gameObject.SetActive(show);

                if (!show)
                {
                    continue;
                }

                band.Faces[slot].Apply(model, slot == selected, false);

                if (reveal)
                {
                    band.Faces[slot].PlayReveal(CardFaceView.RevealDelay(slot, model.Rarity));
                }
            }

            if (reveal)
            {
                band.Revealed = ids;
            }
        }

#if UNITY_EDITOR
        // Autopilot (T7 undo probe): a guest's reader while the bands are up, and the id of the card it holds.
        public static HeartforgeInputReader DebugGuestReader(int guest) =>
            Active && guest < s_instance._guests.Count ? s_instance._guests[guest].Reader : null;

        public static string DebugGuestPick(int guest) =>
            Active && guest < s_instance._guests.Count && s_instance._guests[guest].Picked && s_instance._guests[guest].Pending != null
                ? s_instance._guests[guest].Pending.CardId
                : null;

        // Autopilot: every guest still choosing takes the first card; what each took, or null.
        public static string DebugPickAll()
        {
            if (!WaitingForGuests)
            {
                return null;
            }

            var picks = new List<string>();

            foreach (var guest in s_instance._guests)
            {
                if (!guest.Picked)
                {
                    guest.Selected = 0;
                    s_instance.Pick(guest);
                    picks.Add(guest.Seat.Label + "=" + (guest.PickedName ?? "-"));
                }
            }

            return string.Join(" ", picks);
        }
#endif
    }
}
