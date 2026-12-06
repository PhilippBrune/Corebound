using System.Collections.Generic;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Demo3DTP
{
    // The card choice and the shop over the 3D view, with the game's own card face (CardFaceView, the
    // one the 2D Reward and Shop screens use), built at runtime into slots the way the Progression
    // shelf does it. Cards sit side by side; an optional Continue button follows the last card in the
    // selection order. Selection and hit-testing only - the game decides what a pick does.
    public sealed class TPCardScreen
    {
        // CardFaceBuilder's own proportions (the reward card is 360 x 440).
        private static readonly Vector2 FaceSize = new Vector2(360f, 440f);
        private const float Gap = 44f;
        private const float CardScale = 1.1f;
        private static readonly Color ButtonColor = new Color(0.1f, 0.11f, 0.16f, 0.95f);
        private static readonly Color ButtonSelected = new Color(0.55f, 0.32f, 0.95f, 0.98f);

        private readonly GameObject _root;
        private readonly RectTransform _row;
        private readonly Text _header;
        private readonly Text _footer;
        private readonly RectTransform _button;
        private readonly Image _buttonBack;
        private readonly Text _buttonText;
        private readonly List<RectTransform> _slots = new List<RectTransform>();
        private readonly List<CardFaceView> _faces = new List<CardFaceView>();
        private readonly List<CardFaceModel> _models = new List<CardFaceModel>();
        private readonly List<bool> _dimmed = new List<bool>();
        private bool _hasButton;

        public TPCardScreen(Transform parent)
        {
            var font = UIFontResolver.Resolve();
            _root = new GameObject("Demo3DTPCards", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f; // height decides: the cards must fit a short Game view

            var dim = NewRect("Dim", _root.transform, Vector2.zero, Vector2.one);
            dim.gameObject.AddComponent<Image>().color = new Color(0.01f, 0.01f, 0.03f, 0.62f);
            _header = NewText("Header", _root.transform, font, 54, new Vector2(0.5f, 1f), new Vector2(0f, -40f));
            _footer = NewText("Footer", _root.transform, font, 26, new Vector2(0.5f, 1f), new Vector2(0f, -112f));
            _row = NewRect("Row", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _row.anchoredPosition = new Vector2(0f, 50f);

            _button = NewRect("Continue", _root.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            _button.pivot = new Vector2(0.5f, 0f);
            _button.sizeDelta = new Vector2(420f, 70f);
            _button.anchoredPosition = new Vector2(0f, 28f);
            _buttonBack = _button.gameObject.AddComponent<Image>();
            _buttonText = NewText("Label", _button, font, 34, new Vector2(0.5f, 0.5f), Vector2.zero);
            _buttonText.alignment = TextAnchor.MiddleCenter;
            _root.SetActive(false);
        }

        public bool Visible => _root.activeSelf;

        public int CardCount => _models.Count;

        // Cards plus the button, if there is one.
        public int Count => _models.Count + (_hasButton ? 1 : 0);

        public int Selected { get; private set; }

        public void Show(string header, string footer, IList<CardFaceModel> models, IList<bool> dimmed, string buttonLabel, bool reveal)
        {
            _root.SetActive(true);
            _header.text = header;
            _footer.text = footer;
            _models.Clear();
            _models.AddRange(models);
            _dimmed.Clear();
            _dimmed.AddRange(dimmed);
            _hasButton = !string.IsNullOrEmpty(buttonLabel);
            _button.gameObject.SetActive(_hasButton);
            _buttonText.text = buttonLabel ?? string.Empty;

            var width = models.Count * FaceSize.x * CardScale + (models.Count - 1) * Gap;

            for (var index = 0; index < models.Count; index++)
            {
                var slot = EnsureSlot(index);
                slot.gameObject.SetActive(true);
                slot.anchoredPosition = new Vector2(-width * 0.5f + FaceSize.x * CardScale * (index + 0.5f) + Gap * index, 0f);

                if (reveal)
                {
                    _faces[index].PlayReveal(CardFaceView.RevealDelay(index, models[index].Rarity));
                }
            }

            for (var index = models.Count; index < _slots.Count; index++)
            {
                _slots[index].gameObject.SetActive(false);
            }

            Select(Mathf.Clamp(Selected, 0, Count - 1));
        }

        public void Select(int index)
        {
            Selected = Mathf.Clamp(index, 0, Mathf.Max(0, Count - 1));

            for (var card = 0; card < _models.Count; card++)
            {
                _faces[card].Apply(_models[card], card == Selected, _dimmed[card]);
            }

            _buttonBack.color = _hasButton && Selected == _models.Count ? ButtonSelected : ButtonColor;
        }

        // The card or button under a screen point, or -1.
        public int HitTest(Vector2 screenPoint)
        {
            for (var index = 0; index < _models.Count; index++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_slots[index].GetChild(0), screenPoint, null))
                {
                    return index;
                }
            }

            return _hasButton && RectTransformUtility.RectangleContainsScreenPoint(_button, screenPoint, null) ? _models.Count : -1;
        }

        public void Hide() => _root.SetActive(false);

        private RectTransform EnsureSlot(int index)
        {
            while (_slots.Count <= index)
            {
                var slot = NewRect("Slot" + _slots.Count, _row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                slot.sizeDelta = FaceSize * CardScale;
                var face = NewRect("Face", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                face.sizeDelta = FaceSize;
                face.localScale = Vector3.one * CardScale;
                _slots.Add(slot);
                _faces.Add(CardFaceView.Ensure(face));
            }

            return _slots[index];
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Text NewText(string name, Transform parent, Font font, int size, Vector2 anchor, Vector2 position)
        {
            var rect = NewRect(name, parent, anchor, anchor);
            rect.pivot = new Vector2(0.5f, anchor.y);
            rect.sizeDelta = new Vector2(1800f, size * 1.5f);
            rect.anchoredPosition = position;
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.UpperCenter;
            text.color = Color.white;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            rect.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            return text;
        }
    }
}
