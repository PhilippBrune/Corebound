using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Input;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Coop
{
    // Specs/DIY/COOP_CARDS_2026-11-23.md, C1/C2: every player picks a card at the same time. P1 keeps
    // the big reward screen; each guest gets a column beside it - P2 left, P3 right - with three cards
    // rolled from their own hand, a cursor on their own device (Up/Down or Left/Right, A to pick). The
    // wave goes on when the last player has picked; after 20 s everyone still picking gets their
    // highlighted card. Shortcut: the guests' cards are text cards, not the full card faces - upgrade
    // with the per-player panels of MULTIPLAYER step 3.
    public sealed class CoopRewardRows : MonoBehaviour
    {
        private const float PickSeconds = 20f;
        private const float ColumnWidth = 290f;
        private const float ColumnTop = 140f;
        private const float CardHeight = 150f;
        private const float CardGap = 12f;
        private const float Side = 16f;

        private sealed class Guest
        {
            public PlayerCombatController Player;
            public CoopSession.Seat Seat;
            public HeartforgeInputReader Reader;
            public int Selected;
            public bool Picked;
            public string PickedName;
            public System.Action<Vector2> OnNavigate;
            public System.Action OnConfirm;
            public RectTransform Column;
            public Text Header;
            public Text Status;
            public readonly List<(Image Outline, Text Name, Text Rarity, Text Body)> Cards = new List<(Image, Text, Text, Text)>();
        }

        private static CoopRewardRows s_instance;
        private readonly List<Guest> _guests = new List<Guest>();
        private CardRewardController _controller;
        private Canvas _canvas;
        private bool _active;
        private float _openedAt;

        // P1's pick waits while a guest is still choosing.
        public static bool WaitingForGuests => s_instance != null && s_instance._active && s_instance._guests.Exists(guest => !guest.Picked);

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

            Render();
        }

        private void Begin()
        {
            _active = true;
            _openedAt = Time.unscaledTime;
            EnsureCanvas();

            for (var index = 0; index < _guests.Count; index++)
            {
                var guest = _guests[index];
                var hand = guest.Player != null ? guest.Player.Cards : null;
                guest.Selected = 0;
                guest.PickedName = null;
                guest.Picked = hand == null || guest.Player == null;

                if (!guest.Picked)
                {
                    hand.BuildRewardOffer();
                    guest.Picked = hand.CurrentOffer.Count == 0;
                }

                BuildColumn(guest, index);

                if (guest.Reader != null)
                {
                    var captured = guest;
                    guest.OnNavigate = direction => Navigate(captured, direction);
                    guest.OnConfirm = () => Pick(captured);
                    guest.Reader.NavigatePerformed += guest.OnNavigate;
                    guest.Reader.ConfirmPressed += guest.OnConfirm;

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

                    if (_controller != null && _controller.GameplayInputContext != null)
                    {
                        guest.Reader.ApplyContext(_controller.GameplayInputContext);
                    }
                }

                guest.OnNavigate = null;
                guest.OnConfirm = null;
            }

            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }
        }

        private void Navigate(Guest guest, Vector2 direction)
        {
            var offer = guest.Player != null && guest.Player.Cards != null ? guest.Player.Cards.CurrentOffer : null;

            if (guest.Picked || offer == null || offer.Count == 0)
            {
                return;
            }

            var step = Mathf.Abs(direction.y) >= Mathf.Abs(direction.x) ? (direction.y > 0f ? -1 : 1) : (direction.x > 0f ? 1 : -1);
            guest.Selected = (guest.Selected + step + offer.Count) % offer.Count;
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

            // A weapon card a full loadout cannot take is refused; the cursor stays for another pick.
            if (!hand.TryApplyCard(card))
            {
                return;
            }

            guest.Picked = true;
            guest.PickedName = card.DisplayName;
            TryFinish();
        }

        private void TryFinish()
        {
            if (_active && !WaitingForGuests && _controller != null)
            {
                _controller.CoopPicksDone();
            }
        }

        // ---- View ------------------------------------------------------------------------------

        private void EnsureCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            var canvasObject = new GameObject("CoopRewardRows");
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 3200;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        private void BuildColumn(Guest guest, int index)
        {
            if (guest.Column != null)
            {
                return;
            }

            var font = UIFontResolver.Resolve();
            var column = MenuKit.AddGroup(_canvas.GetComponent<RectTransform>(), "Column_" + guest.Seat.Label);
            var right = index % 2 == 1;
            column.anchorMin = column.anchorMax = column.pivot = new Vector2(right ? 1f : 0f, 1f);
            column.anchoredPosition = new Vector2(right ? -Side : Side, -ColumnTop);
            column.sizeDelta = new Vector2(ColumnWidth, 3f * (CardHeight + CardGap) + 80f);
            guest.Column = column;
            guest.Header = MenuKit.AddText(column, font, 24, FontStyle.Bold, TextAnchor.MiddleLeft, guest.Seat.Colour, 0f, 0f, ColumnWidth, 32f);
            guest.Status = MenuKit.AddText(column, font, 17, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 0f, 32f, ColumnWidth, 26f);
            guest.Status.supportRichText = true;

            for (var card = 0; card < 3; card++)
            {
                var top = 66f + card * (CardHeight + CardGap);
                var outline = MenuKit.AddWell(column, 0f, top, ColumnWidth, CardHeight, out _);
                var name = MenuKit.AddText(column, font, 20, FontStyle.Bold, TextAnchor.UpperLeft, MenuKit.Ink, 14f, top + 10f, ColumnWidth - 28f, 28f);
                var rarity = MenuKit.AddText(column, font, 14, FontStyle.Bold, TextAnchor.UpperLeft, MenuKit.Secondary, 14f, top + 38f, ColumnWidth - 28f, 20f);
                var body = MenuKit.AddText(column, font, 15, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, 14f, top + 60f, ColumnWidth - 28f, CardHeight - 68f);
                body.horizontalOverflow = HorizontalWrapMode.Wrap;
                body.verticalOverflow = VerticalWrapMode.Truncate;
                guest.Cards.Add((outline, name, rarity, body));
            }
        }

        private void Render()
        {
            var left = Mathf.Max(0, Mathf.CeilToInt(PickSeconds - (Time.unscaledTime - _openedAt)));

            foreach (var guest in _guests)
            {
                if (guest.Column == null)
                {
                    continue;
                }

                var hand = guest.Player != null ? guest.Player.Cards : null;
                var offer = hand != null ? hand.CurrentOffer : null;
                guest.Header.text = guest.Seat.Label;
                var keys = guest.Reader != null && guest.Reader.IsUsingGamepad ? "A" : "Enter";
                guest.Status.text = guest.Picked
                    ? "<color=#6ADB80>" + LocalizationService.Resolve("PICKED: ", "GEWÄHLT: ") + (guest.PickedName ?? "-") + "</color>"
                    : CardScreenGlyphs.Paint(keys) + LocalizationService.Resolve(" pick  ·  ", " wählen  ·  ") + left + " s";

                for (var index = 0; index < guest.Cards.Count; index++)
                {
                    var view = guest.Cards[index];
                    var card = offer != null && index < offer.Count ? offer[index] : null;
                    view.Outline.gameObject.SetActive(card != null);
                    view.Name.gameObject.SetActive(card != null);
                    view.Rarity.gameObject.SetActive(card != null);
                    view.Body.gameObject.SetActive(card != null);

                    if (card == null)
                    {
                        continue;
                    }

                    var rarity = hand.ResolveOfferedRarity(card);
                    var selected = !guest.Picked && index == guest.Selected;
                    view.Outline.color = selected ? guest.Seat.Colour : guest.Picked ? MenuKit.EdgeColor : CardRarityPalette.Resolve(rarity);
                    view.Name.text = card.DisplayName;
                    view.Name.color = guest.Picked && card.DisplayName != guest.PickedName ? MenuKit.Dim : MenuKit.Ink;
                    view.Rarity.text = rarity.ToString().ToUpperInvariant() + (card.HasTag(CardTagType.Team) ? "  ·  TEAM" : string.Empty);
                    view.Rarity.color = card.HasTag(CardTagType.Team) ? MenuKit.Info : CardRarityPalette.Resolve(rarity);
                    view.Body.text = CardEffectDescriber.Describe(card);
                }
            }
        }

#if UNITY_EDITOR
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
