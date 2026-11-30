using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Cards
{
    // Builds the CardFace hierarchy. Assets/Editor/CardScreenLayoutTool saves it as the CardFace
    // prefab and places that in the two canvases; at runtime it only runs for a slot the scene left
    // without one. Positions are fractions of the card, measured off the frame art: the cream face
    // spans x 0.18-0.81, y 0.15-0.80 on all four frames, the title plaque sits above 0.84.
    public static class CardFaceBuilder
    {
        public const int LineCount = 3;
        public const int ChipCount = 3;
        private const int UiLayer = 5;
        private const float GlowReach = 70f;

        internal sealed class Parts
        {
            public CanvasGroup Group;
            public RectTransform Body;
            public Image Glow;
            public Image Outline;
            public Image Frame;
            public RectTransform ShimmerMask;
            public Image Shimmer;
            public Text Title;
            public Image Ribbon;
            public Text RibbonText;
            public Image Badge;
            public Text BadgeText;
            public Image FirstFind;
            public Text FirstFindText;
            public Image HeroIcon;
            public Text HeroValue;
            public Text HeroLabel;
            public Image BigIcon;
            public RectTransform[] LineRows = new RectTransform[LineCount];
            public Image[] LineIcons = new Image[LineCount];
            public Text[] LineLabels = new Text[LineCount];
            public Text[] LineValues = new Text[LineCount];
            public Text Prose;
            public Image[] Chips = new Image[ChipCount];
            public Image[] ChipIcons = new Image[ChipCount];
            public Text[] ChipLabels = new Text[ChipCount];
            public Image Flash;
            public RectTransform Price;
            public Image PriceBorder;
            public Image PriceFill;
            public Image PriceIcon;
            public Text PriceText;
            public Text NeedMore;
        }

        private static readonly Color Ink = new Color(0.16f, 0.13f, 0.1f, 1f);

        public static CardFaceView Build(RectTransform parent, Font font)
        {
            var root = NewRect(CardFaceView.ObjectName, parent, Vector2.zero, Vector2.one);
            var parts = new Parts { Group = root.gameObject.AddComponent<CanvasGroup>() };
            parts.Group.blocksRaycasts = false;
            parts.Group.interactable = false;

            // Everything that scales with selection and the reveal sits under Body; the price stays put.
            var body = NewRect("Body", root, Vector2.zero, Vector2.one);
            parts.Body = body;

            // The glow's opaque centre ends exactly at the card edge, so all that shows is the fade:
            // the rect reaches GlowReach past the card and the slice border is drawn that wide.
            parts.Glow = NewImage("Glow", body, Vector2.zero, Vector2.one, Image.Type.Sliced, 48f / GlowReach);
            parts.Glow.rectTransform.offsetMin = new Vector2(-GlowReach, -GlowReach);
            parts.Glow.rectTransform.offsetMax = new Vector2(GlowReach, GlowReach);
            parts.Outline = NewImage("Outline", body, new Vector2(-0.03f, -0.025f), new Vector2(1.03f, 1.025f), Image.Type.Sliced, 1.2f);
            parts.Outline.gameObject.SetActive(false);
            parts.Frame = NewImage("Frame", body, Vector2.zero, Vector2.one, Image.Type.Simple, 1f);

            parts.ShimmerMask = NewRect("ShimmerMask", body, new Vector2(0.17f, 0.14f), new Vector2(0.82f, 0.81f));
            parts.ShimmerMask.gameObject.AddComponent<RectMask2D>();
            parts.Shimmer = NewImage("Shimmer", parts.ShimmerMask, new Vector2(-0.45f, -0.2f), new Vector2(-0.15f, 1.2f), Image.Type.Simple, 1f);
            parts.Shimmer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            parts.ShimmerMask.gameObject.SetActive(false);

            parts.Title = NewText("Title", body, new Vector2(0.2f, 0.85f), new Vector2(0.8f, 0.955f), font, 24, FontStyle.Bold, new Color(0.98f, 0.96f, 0.9f, 1f), TextAnchor.MiddleCenter);
            Fit(parts.Title, 12, 24);
            var shadow = parts.Title.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(1.4f, -1.4f);

            parts.Ribbon = NewImage("Ribbon", body, new Vector2(0.22f, 0.748f), new Vector2(0.78f, 0.795f), Image.Type.Sliced, 2.6f);
            parts.RibbonText = NewText("RibbonText", parts.Ribbon.rectTransform, Vector2.zero, Vector2.one, font, 14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Fit(parts.RibbonText, 9, 14);

            parts.Badge = NewImage("Badge", body, new Vector2(0.52f, 0.688f), new Vector2(0.8f, 0.736f), Image.Type.Sliced, 2.6f);
            parts.BadgeText = NewText("BadgeText", parts.Badge.rectTransform, new Vector2(0.06f, 0f), new Vector2(0.94f, 1f), font, 14, FontStyle.Bold, Ink, TextAnchor.MiddleCenter);
            Fit(parts.BadgeText, 8, 14);
            AddFirstFind(body, font, out parts.FirstFind, out parts.FirstFindText);

            parts.HeroIcon = NewImage("HeroIcon", body, new Vector2(0.19f, 0.525f), new Vector2(0.4f, 0.68f), Image.Type.Simple, 1f);
            parts.HeroIcon.preserveAspect = true;
            parts.HeroValue = NewText("HeroValue", body, new Vector2(0.41f, 0.575f), new Vector2(0.81f, 0.69f), font, 52, FontStyle.Bold, Ink, TextAnchor.MiddleLeft);
            Fit(parts.HeroValue, 14, 52);
            parts.HeroLabel = NewText("HeroLabel", body, new Vector2(0.41f, 0.525f), new Vector2(0.81f, 0.578f), font, 16, FontStyle.Normal, new Color(0.3f, 0.25f, 0.2f, 1f), TextAnchor.UpperLeft);
            Fit(parts.HeroLabel, 10, 16);

            parts.BigIcon = NewImage("BigIcon", body, new Vector2(0.24f, 0.5f), new Vector2(0.76f, 0.735f), Image.Type.Simple, 1f);
            parts.BigIcon.preserveAspect = true;

            for (var index = 0; index < LineCount; index++)
            {
                var top = 0.5f - index * 0.062f;
                var row = NewRect("Line" + index, body, new Vector2(0.19f, top - 0.056f), new Vector2(0.8f, top));
                parts.LineRows[index] = row;
                parts.LineIcons[index] = NewImage("Icon", row, new Vector2(0f, 0.05f), new Vector2(0.11f, 0.95f), Image.Type.Simple, 1f);
                parts.LineIcons[index].preserveAspect = true;
                parts.LineLabels[index] = NewText("Label", row, new Vector2(0.13f, 0f), new Vector2(0.72f, 1f), font, 16, FontStyle.Normal, Ink, TextAnchor.MiddleLeft);
                Fit(parts.LineLabels[index], 10, 16);
                parts.LineValues[index] = NewText("Value", row, new Vector2(0.66f, 0f), new Vector2(1f, 1f), font, 16, FontStyle.Bold, Ink, TextAnchor.MiddleRight);
                Fit(parts.LineValues[index], 10, 16);
            }

            parts.Prose = NewText("Prose", body, new Vector2(0.2f, 0.25f), new Vector2(0.8f, 0.49f), font, 16, FontStyle.Italic, new Color(0.3f, 0.25f, 0.2f, 1f), TextAnchor.UpperCenter);
            Fit(parts.Prose, 10, 16);

            var chipRow = NewRect("Chips", body, new Vector2(0.18f, 0.163f), new Vector2(0.82f, 0.222f));
            var rowLayout = chipRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            rowLayout.spacing = 5f;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = true;

            for (var index = 0; index < ChipCount; index++)
            {
                var chip = NewImage("Chip" + index, chipRow, Vector2.zero, Vector2.one, Image.Type.Sliced, 3.2f);
                var chipLayout = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
                chipLayout.padding = new RectOffset(5, 8, 2, 2);
                chipLayout.spacing = 3f;
                chipLayout.childAlignment = TextAnchor.MiddleLeft;
                chipLayout.childControlWidth = true;
                chipLayout.childControlHeight = true;
                chipLayout.childForceExpandWidth = false;
                chipLayout.childForceExpandHeight = true;
                parts.Chips[index] = chip;
                parts.ChipIcons[index] = NewImage("Icon", chip.rectTransform, Vector2.zero, Vector2.one, Image.Type.Simple, 1f);
                parts.ChipIcons[index].preserveAspect = true;
                var iconSize = parts.ChipIcons[index].gameObject.AddComponent<LayoutElement>();
                iconSize.preferredWidth = 18f;
                iconSize.minWidth = 18f;
                parts.ChipLabels[index] = NewText("Label", chip.rectTransform, Vector2.zero, Vector2.one, font, 13, FontStyle.Bold, Ink, TextAnchor.MiddleLeft);
                parts.ChipLabels[index].horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            parts.Flash = NewImage("Flash", body, new Vector2(-0.15f, -0.15f), new Vector2(1.15f, 1.15f), Image.Type.Simple, 1f);
            parts.Flash.preserveAspect = true;
            parts.Flash.gameObject.SetActive(false);

            // Under the card, outside its face (suggestion 13). Only the shop shows it.
            parts.Price = NewRect("Price", root, new Vector2(0.24f, -0.155f), new Vector2(0.76f, -0.05f));
            parts.PriceBorder = NewImage("Border", parts.Price, Vector2.zero, Vector2.one, Image.Type.Sliced, 1.6f);
            parts.PriceFill = NewImage("Fill", parts.Price, Vector2.zero, Vector2.one, Image.Type.Sliced, 1.6f);
            parts.PriceFill.rectTransform.offsetMin = new Vector2(3f, 3f);
            parts.PriceFill.rectTransform.offsetMax = new Vector2(-3f, -3f);
            parts.PriceIcon = NewImage("Icon", parts.Price, new Vector2(0.08f, 0.14f), new Vector2(0.3f, 0.86f), Image.Type.Simple, 1f);
            parts.PriceIcon.preserveAspect = true;
            parts.PriceText = NewText("Cost", parts.Price, new Vector2(0.32f, 0f), new Vector2(0.92f, 1f), font, 28, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            parts.Price.gameObject.SetActive(false);
            parts.NeedMore = NewText("NeedMore", root, new Vector2(0f, -0.22f), new Vector2(1f, -0.16f), font, 17, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            parts.NeedMore.gameObject.SetActive(false);

            var view = root.gameObject.AddComponent<CardFaceView>();
            view.Bind(parts);
            return view;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var gameObject = new GameObject(name, typeof(RectTransform)) { layer = UiLayer };
            gameObject.transform.SetParent(parent, false);
            var rect = (RectTransform)gameObject.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        // Left of the badge, the same size. Also called by CardFaceView on a prefab built before it
        // existed (2026-11-22), so the prefab and the two card scenes need no rebuild for it.
        internal static void AddFirstFind(Transform body, Font font, out Image plate, out Text text)
        {
            plate = NewImage("FirstFind", body, new Vector2(0.2f, 0.688f), new Vector2(0.48f, 0.736f), Image.Type.Sliced, 2.6f);
            text = NewText("FirstFindText", plate.rectTransform, new Vector2(0.06f, 0f), new Vector2(0.94f, 1f), font, 14, FontStyle.Bold, Ink, TextAnchor.MiddleCenter);
            Fit(text, 8, 14);
            plate.gameObject.SetActive(false);
        }

        private static Image NewImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Image.Type type, float pixelsPerUnitMultiplier)
        {
            var rect = NewRect(name, parent, anchorMin, anchorMax);
            var image = rect.gameObject.AddComponent<Image>();
            image.type = type;
            image.raycastTarget = false;
            image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            return image;
        }

        private static Text NewText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Font font, int size, FontStyle style, Color color, TextAnchor alignment)
        {
            var rect = NewRect(name, parent, anchorMin, anchorMax);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static void Fit(Text text, int min, int max)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = min;
            text.resizeTextMaxSize = max;
        }
    }
}
