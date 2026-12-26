using System.Collections.Generic;
using Heartforge.Gameplay.Coop;
using Heartforge.Gameplay.Waves;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Shop
{
    // 0.4.4 G8: the shop in local co-op. One column per seat, side by side, headed and framed in the seat colour like the
    // reward bands (CoopRewardRows): its two weapons over its two other cards, the chosen card's numbers, its own reroll
    // button and keys. The mouse belongs to the seat that holds it. ShopPresenter shows and hides it.
    public sealed class CoopShopColumns : MonoBehaviour
    {
        private const float ClickGuardSeconds = 0.5f;
        private const int SlotCount = ShopService.CoopRowLength * 2;

        // In the 1080-high reference; the canvas matches height, so only the width changes with the aspect.
        public const float Side = 16f;
        public const float ColumnGap = 10f;
        public const float MaxColumnWidth = 640f;
        public const float ColumnHeight = CoopRewardRows.CanvasHeight - CoopRewardRows.TitleHeight - CoopRewardRows.BottomMargin;
        public const float CardsTop = 78f;
        public const float CardGap = 22f;
        public const float MaxCardScale = 0.66f;
        // A face with its price chip and the "need N more" line under it (CardFaceBuilder: down to -0.22 of the face).
        public const float CardFootprint = 1.22f * 440f;
        public const float FooterTop = CardsTop + 2f * CardFootprint * MaxCardScale + 4f;
        private const float DetailHeight = 80f;
        private const float RerollHeight = 40f;
        private const float Inset = 16f;
        private static readonly Color RerollPlate = new Color(0.1f, 0.13f, 0.19f, 0.96f);
        private static readonly Color RerollHover = new Color(0.24f, 0.2f, 0.12f, 0.98f);

        public static float ColumnWidth(float canvasWidth, int seats) =>
            Mathf.Min(MaxColumnWidth, (canvasWidth - 2f * Side - ColumnGap * (seats - 1)) / seats);

        public static float CardScale(float columnWidth) =>
            Mathf.Min(MaxCardScale, (columnWidth - 2f * Inset - CardGap) / (2f * CoopRewardRows.CardSize.x));

        private sealed class Column
        {
            public RectTransform Root;
            public Text Header;
            public Text Status;
            public Text Detail;
            public Text Keys;
            public Image Reroll;
            public Text RerollText;
            public readonly RectTransform[] Slots = new RectTransform[SlotCount];
            public readonly CardFaceView[] Faces = new CardFaceView[SlotCount];
            // The offer each slot shows, -1 for none.
            public readonly int[] Offers = new int[SlotCount];
            public float CardScale;
            public int ShownRerolls;
        }

        private readonly List<Column> _columns = new List<Column>();
        private ShopService _service;
        private Canvas _canvas;
        private Text _title;
        private float _openedAt = -1f;
        private float _placedWidth;
        private Vector2 _lastPointer;

        // service: the open shop, or null to hide.
        public void Show(ShopService service)
        {
            if (_service != null)
            {
                _service.Declined -= OnDeclined;
            }

            _service = service;

            if (service == null)
            {
                _openedAt = -1f;

                if (_canvas != null)
                {
                    _canvas.gameObject.SetActive(false);
                }

                return;
            }

            _service.Declined += OnDeclined;

            if (_canvas == null)
            {
                _canvas = CoopRewardRows.BuildCanvas(transform, "CoopShopColumns", out _title);
            }

            _canvas.gameObject.SetActive(true);

            if (_openedAt != service.OpenedAtUnscaledTime)
            {
                _openedAt = service.OpenedAtUnscaledTime;
                PlaceColumns();
                _columns.ForEach(column => column.ShownRerolls = -1);
            }

            Render();
        }

        private void OnDestroy()
        {
            if (_service != null)
            {
                _service.Declined -= OnDeclined;
            }
        }

        private void OnDeclined(ShopSeat seat, int offer)
        {
            var column = ColumnOf(seat);
            var slot = column != null ? System.Array.IndexOf(column.Offers, offer) : -1;

            if (slot >= 0)
            {
                column.Faces[slot].ShakePrice();
            }
        }

        private Column ColumnOf(ShopSeat seat)
        {
            for (var index = 0; index < _service.Seats.Count && index < _columns.Count; index++)
            {
                if (_service.Seats[index] == seat)
                {
                    return _columns[index];
                }
            }

            return null;
        }

        // ---- Mouse -----------------------------------------------------------------------------

        // Hover selects, a click buys or rerolls, a right click is done - in the column of the seat that holds the mouse.
        private void Update()
        {
            var mouse = Mouse.current;

            if (_service == null || !_service.IsOpen)
            {
                return;
            }

            if (!Mathf.Approximately(_placedWidth, CanvasWidth))
            {
                PlaceColumns();
                Render();
            }

            if (mouse == null || WaveStatePresenter.BlocksChoiceInput)
            {
                return;
            }

            var seat = MouseSeat(mouse);
            var column = ColumnOf(seat);

            if (column == null || seat.Left)
            {
                return;
            }

            var pointer = mouse.position.ReadValue();
            var moved = (pointer - _lastPointer).sqrMagnitude > 4f;
            _lastPointer = pointer;
            var armed = Time.unscaledTime - _service.OpenedAtUnscaledTime > ClickGuardSeconds;
            var clicked = armed && mouse.leftButton.wasPressedThisFrame;

            if (armed && mouse.rightButton.wasPressedThisFrame)
            {
                _service.RequestLeave(seat);
                return;
            }

            if (!moved && !clicked)
            {
                return;
            }

            var onReroll = MenuKit.Contains(column.Reroll.rectTransform, pointer);
            column.Reroll.color = onReroll ? RerollHover : RerollPlate;

            if (onReroll)
            {
                if (clicked)
                {
                    _service.TryReroll(seat);
                }

                return;
            }

            for (var slot = 0; slot < SlotCount; slot++)
            {
                if (column.Offers[slot] < 0 || !MenuKit.Contains(column.Slots[slot], pointer))
                {
                    continue;
                }

                _service.SelectIndex(seat, column.Offers[slot]);

                if (clicked)
                {
                    _service.Confirm(seat);
                }

                return;
            }
        }

        private ShopSeat MouseSeat(Mouse mouse)
        {
            foreach (var seat in _service.Seats)
            {
                var devices = seat.Seat != null ? seat.Seat.Devices : null;

                for (var index = 0; devices != null && index < devices.Count; index++)
                {
                    if (devices[index] == mouse)
                    {
                        return seat;
                    }
                }
            }

            return _service.Seats[0];
        }

        // ---- View ------------------------------------------------------------------------------

        // Not the canvas's own rect: its scaler takes effect a frame after the canvas was made.
        private static float CanvasWidth => CoopRewardRows.CanvasHeight * Screen.width / Mathf.Max(1, Screen.height);

        private void PlaceColumns()
        {
            var root = _canvas.GetComponent<RectTransform>();
            var seats = _service.Seats.Count;
            _placedWidth = CanvasWidth;
            var width = ColumnWidth(_placedWidth, seats);
            var left = (_placedWidth - seats * width - (seats - 1) * ColumnGap) * 0.5f;

            for (var index = 0; index < Mathf.Max(seats, _columns.Count); index++)
            {
                if (index == _columns.Count)
                {
                    _columns.Add(BuildColumn(root, _service.Seats[index].Seat));
                }

                var column = _columns[index];
                column.Root.gameObject.SetActive(index < seats);

                if (index >= seats)
                {
                    continue;
                }

                var inner = width - 2f * Inset;
                MenuKit.Place(column.Root, left + index * (width + ColumnGap), CoopRewardRows.TitleHeight, width, ColumnHeight);
                MenuKit.Place(column.Header.rectTransform, Inset + 4f, 8f, 90f, 60f);
                MenuKit.Place(column.Status.rectTransform, 116f, 10f, width - 116f - Inset, 58f);
                MenuKit.Place(column.Detail.rectTransform, Inset, FooterTop, inner, DetailHeight);
                MenuKit.Place(column.Reroll.rectTransform, Inset, FooterTop + DetailHeight + 6f, inner, RerollHeight);
                MenuKit.Place(column.Keys.rectTransform, Inset, FooterTop + DetailHeight + RerollHeight + 12f, inner, 32f);
                column.CardScale = CardScale(width);
            }
        }

        private static Column BuildColumn(RectTransform parent, CoopSession.Seat seat)
        {
            var font = UIFontResolver.Resolve();
            var column = new Column { Root = MenuKit.AddGroup(parent, "Column_" + seat.Label) };
            MenuKit.Stretch(MenuKit.AddImage(column.Root, CardFaceSprites.Plate, MenuKit.PlateColor).rectTransform);
            MenuKit.Stretch(MenuKit.AddImage(column.Root, CardFaceSprites.Outline, MenuKit.WithAlpha(seat.Colour, 0.75f)).rectTransform);
            column.Header = MenuKit.AddText(column.Root, font, 46, FontStyle.Bold, TextAnchor.MiddleLeft, seat.Colour, 0f, 0f, 0f, 0f);
            column.Header.text = seat.Label;
            column.Status = Wrapped(column.Root, font, 19, TextAnchor.MiddleLeft, MenuKit.Secondary);
            column.Detail = Wrapped(column.Root, font, 18, TextAnchor.MiddleCenter, MenuKit.Ink);
            column.Reroll = MenuKit.AddImage(column.Root, CardFaceSprites.Plate, RerollPlate);
            column.RerollText = MenuKit.AddText(column.Reroll.rectTransform, font, 20, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, 0f, 0f, 0f, 0f);
            MenuKit.Stretch(column.RerollText.rectTransform);
            column.Keys = MenuKit.AddText(column.Root, font, 19, FontStyle.Normal, TextAnchor.MiddleCenter, MenuKit.Secondary, 0f, 0f, 0f, 0f);

            for (var slot = 0; slot < SlotCount; slot++)
            {
                var slotObject = new GameObject("Slot" + slot, typeof(RectTransform)) { layer = column.Root.gameObject.layer };
                slotObject.transform.SetParent(column.Root, false);
                column.Slots[slot] = (RectTransform)slotObject.transform;
                column.Slots[slot].anchorMin = column.Slots[slot].anchorMax = new Vector2(0.5f, 1f);
                column.Slots[slot].pivot = new Vector2(0.5f, 1f);
                column.Slots[slot].sizeDelta = CoopRewardRows.CardSize;
                column.Faces[slot] = CardFaceView.Ensure(column.Slots[slot]);
                // Packed cards: only the selected one glows, or the halos run together.
                column.Faces[slot].IdleGlow = false;
            }

            return column;
        }

        // A long German line shrinks instead of running into the next element.
        private static Text Wrapped(RectTransform parent, Font font, int size, TextAnchor anchor, Color colour)
        {
            var text = MenuKit.AddText(parent, font, size, FontStyle.Normal, anchor, colour, 0f, 0f, 0f, 0f);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = size;
            return text;
        }

        private void Render()
        {
            _title.text = _service.Title + "  ·  " + _service.WalletAmount + LocalizationService.Resolve(" Scrap for all", " Schrott für alle");

            for (var index = 0; index < _service.Seats.Count; index++)
            {
                RenderColumn(_columns[index], _service.Seats[index]);
            }
        }

        private void RenderColumn(Column column, ShopSeat seat)
        {
            column.Status.text = StatusOf(seat);
            column.Reroll.gameObject.SetActive(!seat.Left);
            column.Keys.gameObject.SetActive(!seat.Left);
            var slots = _service.OfferSlots(seat);
            CardFaceModel selected = null;

            for (var slot = 0; slot < SlotCount; slot++)
            {
                column.Offers[slot] = seat.Left ? -1 : System.Array.IndexOf(slots, slot);
                column.Slots[slot].gameObject.SetActive(column.Offers[slot] >= 0);
            }

            if (seat.Left)
            {
                column.Detail.text = string.Empty;
                return;
            }

            var context = CardFaceContext.FromRun(seat.Hand, CardFaceContext.ResolveLoadout(seat.Hand));
            var reveal = column.ShownRerolls != seat.Rerolls;
            column.ShownRerolls = seat.Rerolls;

            for (var slot = 0; slot < SlotCount; slot++)
            {
                if (column.Offers[slot] < 0)
                {
                    continue;
                }

                var offer = seat.Offers[column.Offers[slot]];
                var isSelected = column.Offers[slot] == seat.Selected;
                var model = _service.BuildFace(offer, context);
                var row = slot / ShopService.CoopRowLength;
                var pitch = CoopRewardRows.CardSize.x * column.CardScale + CardGap;
                column.Slots[slot].localScale = Vector3.one * column.CardScale;
                column.Slots[slot].anchoredPosition = new Vector2(
                    ShopService.DrawnColumn(slots, column.Offers[slot], ShopService.CoopRowLength) * pitch,
                    -CardsTop - row * CardFootprint * column.CardScale);
                column.Faces[slot].Apply(model, isSelected, !_service.CanPurchaseOffer(seat, offer));
                selected = isSelected ? model : selected;

                if (reveal)
                {
                    column.Faces[slot].PlayReveal(CardFaceView.RevealDelay(slot % ShopService.CoopRowLength, _service.ResolveOfferRarity(offer)));
                }
            }

            column.Detail.text = CardFacePresentation.FooterText(selected);
            var price = _service.RerollPriceOf(seat);
            column.RerollText.text = CardScreenGlyphs.SeatKey(seat.Reader, "Previous", "LB", "Q") + LocalizationService.Resolve(" Reroll  ", " Neu würfeln  ")
                + (_service.WalletAmount >= price ? "<color=#7FE08A>" : "<color=#FF7A5C>") + price + LocalizationService.Resolve(" Scrap", " Schrott") + "</color>";
            column.Keys.text = CardScreenGlyphs.SeatKey(seat.Reader, "Confirm", "A", "Enter") + LocalizationService.Resolve(" Buy", " Kaufen")
                + "        " + CardScreenGlyphs.SeatKey(seat.Reader, "Cancel", "B", "Esc") + LocalizationService.Resolve(" Done", " Fertig");
        }

        private string StatusOf(ShopSeat seat)
        {
            if (seat.Left)
            {
                return "<color=#6ADB80><b>" + LocalizationService.Resolve("Done", "Fertig") + "</b></color>\n"
                    + LocalizationService.Resolve("Waiting for the others...", "Warte auf die anderen...");
            }

            return seat.Refusal != null ? "<color=#FF7A5C>" + seat.Refusal + "</color>"
                : LocalizationService.Resolve("Weapon: ", "Waffe: ") + KindState(seat, true) + "\n"
                    + LocalizationService.Resolve("Other card: ", "Andere Karte: ") + KindState(seat, false);
        }

        private string KindState(ShopSeat seat, bool weapon)
        {
            return _service.KindOpen(seat, weapon)
                ? LocalizationService.Resolve("still open", "noch frei")
                : "<color=#6ADB80>" + LocalizationService.Resolve("bought", "gekauft") + "</color>";
        }
    }
}
