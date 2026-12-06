using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Demo3D
{
    // The demo's whole HUD: two health bars, the wave line, a boss bar and one centred message.
    public sealed class Demo3DHud
    {
        private readonly RectTransform _playerFill;
        private readonly RectTransform _coreFill;
        private readonly RectTransform _bossFill;
        private readonly GameObject _bossBar;
        private readonly Text _wave;
        private readonly Text _center;
        private readonly Font _font;

        public Demo3DHud(Transform parent)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasObject = new GameObject("Demo3DHud", typeof(RectTransform));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasObject.transform;

            _playerFill = Bar(root, "PLAYER", new Vector2(0f, 1f), new Vector2(40f, -40f), new Color(0.35f, 0.85f, 1f), 420f);
            _coreFill = Bar(root, "CORE", new Vector2(0f, 1f), new Vector2(40f, -100f), new Color(0.78f, 0.45f, 1f), 420f);
            _bossFill = Bar(root, "FOUNDRY WARDEN", new Vector2(0.5f, 1f), new Vector2(-350f, -110f), new Color(1f, 0.32f, 0.22f), 700f);
            _bossBar = _bossFill.parent.parent.gameObject;
            _bossBar.SetActive(false);
            _wave = Label(root, "Wave", new Vector2(0.5f, 1f), new Vector2(0f, -40f), 40, TextAnchor.UpperCenter);
            _center = Label(root, "Message", new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), 72, TextAnchor.MiddleCenter);
            var hint = Label(root, "Hint", new Vector2(0.5f, 0f), new Vector2(0f, 30f), 22, TextAnchor.LowerCenter);
            hint.text = "WASD / left stick move  ·  mouse / right stick aim  ·  LMB / RT fire  ·  R / Start restart";
            hint.color = new Color(1f, 1f, 1f, 0.6f);
        }

        public void Refresh(float player, float core, string wave, string message, float boss)
        {
            SetFill(_playerFill, player);
            SetFill(_coreFill, core);
            _wave.text = wave;
            _center.text = message;
            _bossBar.SetActive(boss >= 0f);
            SetFill(_bossFill, Mathf.Max(0f, boss));
        }

        private static void SetFill(RectTransform fill, float fraction)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        }

        private RectTransform Bar(Transform parent, string title, Vector2 anchor, Vector2 position, Color color, float width)
        {
            var holder = new GameObject(title + "Bar", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            holder.anchorMin = holder.anchorMax = anchor;
            holder.pivot = new Vector2(0f, 1f);
            holder.anchoredPosition = position;
            holder.sizeDelta = new Vector2(width, 50f);

            var label = Label(holder, "Title", new Vector2(0f, 1f), Vector2.zero, 20, TextAnchor.UpperLeft);
            label.text = title;
            label.rectTransform.pivot = new Vector2(0f, 1f);

            var back = Panel(holder, "Back", new Color(0f, 0f, 0f, 0.6f));
            back.anchorMin = new Vector2(0f, 0f);
            back.anchorMax = new Vector2(1f, 0f);
            back.pivot = new Vector2(0f, 0f);
            back.sizeDelta = new Vector2(0f, 22f);

            var fill = Panel(back, "Fill", color);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(3f, 3f);
            fill.offsetMax = new Vector2(-3f, -3f);
            return fill;
        }

        private static RectTransform Panel(Transform parent, string name, Color color)
        {
            var panel = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(parent, false);
            panel.gameObject.AddComponent<Image>().color = color;
            return panel;
        }

        private Text Label(Transform parent, string name, Vector2 anchor, Vector2 position, int size, TextAnchor alignment)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(1400f, size * 1.6f);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            rect.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            return text;
        }
    }
}
