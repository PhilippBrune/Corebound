using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI
{
    // The October visual language as building blocks for the menu screens (MAIN_MENU_2026-10-26):
    // dark wells with a thin outline, gold for focus, chips for states and prices, the card
    // screens' colours. WeaponMenuView and the card faces use the same sprites and colours.
    // Every element gets a unique name: ProceduralUIFactory reuses a child it finds by name.
    public static class MenuKit
    {
        public static readonly Color Ink = new Color(0.94f, 0.93f, 0.9f, 1f);
        public static readonly Color Secondary = new Color(0.67f, 0.71f, 0.78f, 1f);
        public static readonly Color Dim = new Color(0.45f, 0.48f, 0.55f, 1f);
        public static readonly Color Accent = new Color(1f, 0.78f, 0.35f, 1f);
        public static readonly Color Better = new Color(0.41f, 0.86f, 0.5f, 1f);
        public static readonly Color Worse = new Color(0.94f, 0.36f, 0.32f, 1f);
        public static readonly Color Info = new Color(0.6f, 0.82f, 1f, 1f);
        public static readonly Color WellColor = new Color(0.1f, 0.13f, 0.19f, 0.96f);
        public static readonly Color PlateColor = new Color(0.055f, 0.075f, 0.115f, 0.97f);
        public static readonly Color EdgeColor = new Color(0.27f, 0.32f, 0.41f, 1f);

        private static int _uid;
        private static Sprite _routeFrame;

        // The route-panel frame (New Run, Profiles, Records, Settings) for screens that have no
        // MainMenuSkinData - the run's pause menu and run summary (OTHER_MENUS P1-1). The same file
        // and border as MainMenuSkin_Default; read through the art mirror like all runtime art.
        public const string RouteFrameTexturePath = "Assets/Art/UI/MainMenu/route_panel_frame.png";
        public static readonly Vector4 RouteFrameBorder = new Vector4(140f, 130f, 140f, 130f);
        public static readonly Color RouteFrameTint = new Color(0.62f, 0.68f, 0.78f, 1f);

        public static Sprite RouteFrame
        {
            get
            {
                if (_routeFrame == null)
                {
                    _routeFrame = Heartforge.Gameplay.Shared.DebugSpriteFactory.CreateSprite(
                        Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadTextureFromProjectFile(RouteFrameTexturePath), 100f, RouteFrameBorder);
                }

                return _routeFrame;
            }
        }

        public static Text AddText(RectTransform parent, Font font, int size, FontStyle style, TextAnchor anchor, Color color,
            float left, float top, float width, float height)
        {
            var text = ProceduralUIFactory.CreateText("Text" + _uid++, parent, font, size, style, color, anchor);
            text.raycastTarget = false;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            Place(text.rectTransform, left, top, width, height);
            return text;
        }

        public static Image AddImage(RectTransform parent, Sprite sprite, Color color)
        {
            var sliced = sprite == CardFaceSprites.Plate || sprite == CardFaceSprites.Outline || sprite == CardFaceSprites.Glow;
            var image = ProceduralUIFactory.CreateImage("Image" + _uid++, parent, sprite, color, sliced ? Image.Type.Sliced : Image.Type.Simple);
            image.raycastTarget = false;
            return image;
        }

        public static RectTransform AddGroup(RectTransform parent, string name)
        {
            var groupObject = new GameObject(name + _uid++, typeof(RectTransform));
            groupObject.transform.SetParent(parent, false);
            var group = groupObject.GetComponent<RectTransform>();
            Stretch(group);
            return group;
        }

        // A dark plate with an outline, positioned top-left based; returns the outline so a caller
        // can recolour it for focus.
        public static Image AddWell(RectTransform parent, float left, float top, float width, float height, out Image plate)
        {
            plate = AddImage(parent, CardFaceSprites.Plate, WellColor);
            Place(plate.rectTransform, left, top, width, height);
            var outline = AddImage(parent, CardFaceSprites.Outline, EdgeColor);
            Place(outline.rectTransform, left, top, width, height);
            return outline;
        }

        // Top-left based placement inside the parent.
        public static void Place(RectTransform rect, float left, float top, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static bool Contains(RectTransform rect, Vector2 pointer)
        {
            return rect != null && rect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rect, pointer, null);
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        // A rounded label: tinted plate, outline and text in one tone.
        public sealed class Chip
        {
            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Text _text;

            public Chip(RectTransform parent, Font font, int size)
            {
                _plate = AddImage(parent, CardFaceSprites.Plate, Color.white);
                _outline = AddImage(parent, CardFaceSprites.Outline, Color.white);
                _text = AddText(parent, font, size, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, 0f, 0f, 10f, 10f);
            }

            public float Width => _plate.rectTransform.sizeDelta.x;

            public bool Contains(Vector2 pointer) => MenuKit.Contains(_plate.rectTransform, pointer);

            // Returns its right edge, for the next chip in a row.
            public float Show(string label, Color tone, float left, float top)
            {
                _plate.gameObject.SetActive(true);
                _outline.gameObject.SetActive(true);
                _text.gameObject.SetActive(true);
                _text.text = label;
                _text.color = tone;
                var width = _text.preferredWidth + 30f;
                var height = _text.fontSize + 14f;
                Place(_plate.rectTransform, left, top, width, height);
                Place(_outline.rectTransform, left, top, width, height);
                Place(_text.rectTransform, left, top, width, height);
                _plate.color = WithAlpha(tone, 0.16f);
                _outline.color = tone;
                return left + width;
            }

            // Right-aligned at `right`.
            public void ShowRight(string label, Color tone, float right, float top)
            {
                Show(label, tone, 0f, top);
                Show(label, tone, right - Width, top);
            }

            public void Hide()
            {
                _plate.gameObject.SetActive(false);
                _outline.gameObject.SetActive(false);
                _text.gameObject.SetActive(false);
            }
        }
    }
}
