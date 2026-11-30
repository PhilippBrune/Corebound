using System;
using System.Collections.Generic;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Heartforge.UI.MainMenu
{
    // One main-menu entry (MAIN_MENU_2026-10-26 P1-1): a dark well with a gold outline when it has
    // the focus, the label, and - for Continue - the run it continues, the weapons as icons and the
    // run time; for the quiet rows a hint chip ("3 to buy", "38 / 42 cards").
    public sealed class MainMenuEntryView : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        private const float LabelLeft = 30f;
        private const int MaxIcons = 6;

        private Image _plate;
        private Image _outline;
        private Image _glow;
        private Text _labelText;
        private Text _subText;
        private Text _rightText;
        private MenuKit.Chip _hint;
        private readonly List<Image> _icons = new List<Image>();
        private int _entryIndex;
        private Action<int> _onPointerEnter;
        private Action<int> _onPointerClick;

        public void Initialize(RectTransform parent, Font font, int entryIndex, Action<int> onPointerEnter, Action<int> onPointerClick)
        {
            transform.SetParent(parent, false);
            _entryIndex = entryIndex;
            _onPointerEnter = onPointerEnter;
            _onPointerClick = onPointerClick;
            var rect = (RectTransform)transform;

            _glow = MenuKit.AddImage(rect, CardFaceSprites.Glow, MenuKit.WithAlpha(MenuKit.Accent, 0.5f));
            _glow.rectTransform.anchorMin = Vector2.zero;
            _glow.rectTransform.anchorMax = Vector2.one;
            _glow.rectTransform.offsetMin = new Vector2(-16f, -16f);
            _glow.rectTransform.offsetMax = new Vector2(16f, 16f);

            // The plate is the raycast target: hover and click reach the entry through the
            // canvas's GraphicRaycaster and the scene's EventSystem.
            _plate = MenuKit.AddImage(rect, CardFaceSprites.Plate, MenuKit.PlateColor);
            _plate.raycastTarget = true;
            MenuKit.Stretch(_plate.rectTransform);
            _outline = MenuKit.AddImage(rect, CardFaceSprites.Outline, MenuKit.EdgeColor);
            MenuKit.Stretch(_outline.rectTransform);

            _labelText = MenuKit.AddText(rect, font, 28, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, LabelLeft, 0f, 10f, 10f);
            _subText = MenuKit.AddText(rect, font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, LabelLeft, 0f, 10f, 10f);
            _rightText = MenuKit.AddText(rect, font, 18, FontStyle.Normal, TextAnchor.MiddleRight, MenuKit.Secondary, 0f, 0f, 10f, 10f);
            _hint = new MenuKit.Chip(rect, font, 15);

            for (var index = 0; index < MaxIcons; index++)
            {
                var icon = MenuKit.AddImage(rect, null, Color.white);
                icon.preserveAspect = true;
                _icons.Add(icon);
            }
        }

        // What this row currently shows. MainMenuCanvasPresenter compares it against the model so a
        // profile swap that trades one entry for another - same count, different menu - still forces
        // a rebuild instead of leaving the previous profile's rows on screen.
        public MenuEntryData AppliedEntry { get; private set; }

        // Large rows (Continue, New Run, Tutorial) have a sub-line; the quiet rows a hint chip.
        public void Apply(MenuEntryData entry, bool isSelected, Vector2 size, bool large, string subLine, string hint, Color hintTone,
            IReadOnlyList<Sprite> icons, string rightText, bool locked = false)
        {
            AppliedEntry = entry;
            var rect = (RectTransform)transform;
            rect.sizeDelta = size;
            var hasSub = large && !string.IsNullOrEmpty(subLine);

            _glow.enabled = isSelected;
            _outline.color = isSelected ? MenuKit.Accent : MenuKit.EdgeColor;
            _labelText.text = entry != null ? entry.Label : string.Empty;
            _labelText.fontSize = large ? (hasSub ? 34 : 30) : 22;
            _labelText.color = isSelected ? MenuKit.Accent : locked ? MenuKit.Dim : MenuKit.Ink;
            MenuKit.Place(_labelText.rectTransform, LabelLeft, hasSub ? 14f : 0f, size.x - LabelLeft * 2f, hasSub ? 48f : size.y);

            _subText.gameObject.SetActive(hasSub);

            if (hasSub)
            {
                _subText.text = subLine;
                MenuKit.Place(_subText.rectTransform, LabelLeft, size.y - 52f, size.x - LabelLeft * 2f - 120f, 34f);
            }

            var chipLeft = size.x;

            if (!large && !string.IsNullOrEmpty(hint))
            {
                _hint.ShowRight(hint, hintTone, size.x - 18f, (size.y - 29f) * 0.5f);
                chipLeft = size.x - 18f - _hint.Width;
            }
            else if (large && !hasSub && !string.IsNullOrEmpty(hint))
            {
                _hint.ShowRight(hint, hintTone, size.x - 22f, (size.y - 29f) * 0.5f);
                chipLeft = size.x - 22f - _hint.Width;
            }
            else
            {
                _hint.Hide();
            }

            // Playtest 0.2.0: the Co-op row's line ran under its "early access" chip - the line now
            // ends left of a chip and never reaches into the label.
            var rightEdge = Mathf.Min(size.x - 24f, chipLeft - 14f);
            // A sub-line row keeps its old start: the line sits beside the sub-line, not the label.
            var labelEnd = hasSub ? size.x - 380f : LabelLeft + _labelText.preferredWidth + 18f;
            _rightText.text = rightText ?? string.Empty;
            MenuKit.Place(_rightText.rectTransform, labelEnd, hasSub ? size.y - 52f : (size.y - 34f) * 0.5f, Mathf.Max(0f, rightEdge - labelEnd), 34f);
            _rightText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _rightText.resizeTextForBestFit = true;
            _rightText.resizeTextMinSize = 13;
            _rightText.resizeTextMaxSize = 18;

            var count = icons != null ? Mathf.Min(icons.Count, MaxIcons) : 0;

            for (var index = 0; index < _icons.Count; index++)
            {
                var visible = index < count && icons[index] != null;
                _icons[index].gameObject.SetActive(visible);

                if (visible)
                {
                    _icons[index].sprite = icons[index];
                    MenuKit.Place(_icons[index].rectTransform, size.x - 24f - (count - index) * 44f, 16f, 38f, 34f);
                }
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            // A resting, hidden cursor must not steal the selection from the pad when rows move.
            if (Heartforge.Input.PointerGate.PadLeading)
            {
                return;
            }

            _onPointerEnter?.Invoke(_entryIndex);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            _onPointerClick?.Invoke(_entryIndex);
        }
    }
}
