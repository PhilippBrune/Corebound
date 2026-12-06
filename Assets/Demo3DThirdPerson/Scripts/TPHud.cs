using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Demo3DTP
{
    // The third-person demo's HUD: health and Core bars, scrap, the wave line, one slot per owned
    // weapon (ammo and a reload bar - they all fire together, as in the 2D game), the boss bar, a
    // crosshair, one prompt line, a centred message and the tower picker's list panel.
    public sealed class TPHud
    {
        public struct Row
        {
            public string Title;
            public string Body;
            public string Price;
            public bool Enabled;
        }

        private const int MaxRows = 6;
        private const int MaxWeapons = 4;
        private const float WeaponSlotWidth = 300f;
        private static readonly Color AmmoColor = new Color(0.4f, 0.85f, 1f);
        private static readonly Color ReloadColor = new Color(1f, 0.62f, 0.2f);
        private static readonly Color RowColor = new Color(0.08f, 0.09f, 0.13f, 0.92f);
        private static readonly Color SelectedColor = new Color(0.55f, 0.32f, 0.95f, 0.95f);

        private readonly Font _font;
        private readonly RectTransform _playerFill;
        private readonly RectTransform _coreFill;
        private readonly Text _wave;
        private readonly Text _scrap;
        private readonly GameObject _weaponRow;
        private readonly GameObject[] _weaponSlots = new GameObject[MaxWeapons];
        private readonly Text[] _weaponNames = new Text[MaxWeapons];
        private readonly Text[] _weaponAmmo = new Text[MaxWeapons];
        private readonly RectTransform[] _weaponFills = new RectTransform[MaxWeapons];
        private readonly Image[] _weaponFillImages = new Image[MaxWeapons];
        private readonly GameObject _bossBar;
        private readonly RectTransform _bossFill;
        private readonly Text _bossTitle;
        private readonly Text _prompt;
        private readonly Text _center;
        private readonly Text _crosshair;
        private readonly GameObject _menu;
        private readonly Text _menuHeader;
        private readonly Text _menuFooter;
        private readonly Image[] _rowBacks = new Image[MaxRows];
        private readonly Text[] _rowTitles = new Text[MaxRows];
        private readonly Text[] _rowBodies = new Text[MaxRows];
        private readonly Text[] _rowPrices = new Text[MaxRows];

        public TPHud(Transform parent)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasObject = new GameObject("Demo3DTPHud", typeof(RectTransform));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasObject.transform;

            _playerFill = Bar(root, "PLAYER", new Vector2(40f, -40f), new Color(0.35f, 0.85f, 1f));
            _coreFill = Bar(root, "CORE", new Vector2(40f, -100f), new Color(0.78f, 0.45f, 1f));
            _scrap = Label(root, "Scrap", new Vector2(0f, 1f), new Vector2(40f, -170f), 34, TextAnchor.UpperLeft);
            _wave = Label(root, "Wave", new Vector2(0.5f, 1f), new Vector2(0f, -36f), 40, TextAnchor.UpperCenter);
            _weaponRow = BuildWeaponRow(root);
            _bossFill = Bar(root, "BOSS", new Vector2(0f, -100f), new Color(1f, 0.32f, 0.22f), new Vector2(0.5f, 1f), 800f);
            _bossBar = _bossFill.parent.parent.gameObject;
            _bossTitle = _bossBar.transform.Find("Title").GetComponent<Text>();
            _bossTitle.fontSize = 26;
            _bossBar.SetActive(false);
            _prompt = Label(root, "Prompt", new Vector2(0.5f, 0f), new Vector2(0f, 160f), 36, TextAnchor.LowerCenter);
            _prompt.color = new Color(1f, 0.85f, 0.4f);
            _center = Label(root, "Message", new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), 64, TextAnchor.MiddleCenter);
            _crosshair = Label(root, "Crosshair", new Vector2(0.5f, 0.5f), Vector2.zero, 44, TextAnchor.MiddleCenter);
            _crosshair.text = "+";
            var hint = Label(root, "Hint", new Vector2(0.5f, 0f), new Vector2(0f, 14f), 22, TextAnchor.LowerCenter);
            hint.text = "WASD / left stick move  ·  mouse / right stick turn + aim  ·  LMB / RT fire (all weapons)  ·  R / X reload  ·  F / Y build  ·  G / Back next wave";
            hint.color = new Color(1f, 1f, 1f, 0.55f);

            _menu = BuildMenu(root, out _menuHeader, out _menuFooter);
            _menu.SetActive(false);
        }

        public void Refresh(float player, float core, string wave, int scrap, string prompt, string message, bool cardScreen)
        {
            _playerFill.anchorMax = new Vector2(Mathf.Clamp01(player), 1f);
            _coreFill.anchorMax = new Vector2(Mathf.Clamp01(core), 1f);
            _wave.text = wave;
            _scrap.text = "Scrap  " + scrap;
            _prompt.text = prompt;
            _center.text = message;
            var clear = !_menu.activeSelf && !cardScreen;
            _crosshair.enabled = clear;
            _weaponRow.SetActive(clear);
            _wave.enabled = !cardScreen;
        }

        // One slot per owned weapon: its name, "ammo / size" (or RELOAD), and a bar - the ammo left, or
        // the reload filling up in orange.
        public void SetWeapon(int index, int count, string name, string ammo, float fill, bool reloading)
        {
            for (var slot = count; slot < MaxWeapons; slot++)
            {
                _weaponSlots[slot].SetActive(false);
            }

            if (index >= MaxWeapons)
            {
                return;
            }

            var holder = (RectTransform)_weaponSlots[index].transform;
            holder.anchoredPosition = new Vector2((index - (count - 1) * 0.5f) * (WeaponSlotWidth + 16f), 0f);
            _weaponSlots[index].SetActive(true);
            _weaponNames[index].text = name;
            _weaponAmmo[index].text = ammo;
            _weaponAmmo[index].color = reloading ? ReloadColor : Color.white;
            _weaponFills[index].anchorMax = new Vector2(Mathf.Clamp01(fill), 1f);
            _weaponFillImages[index].color = reloading ? ReloadColor : AmmoColor;
        }

        // fraction < 0 hides the bar.
        public void SetBoss(string title, float fraction)
        {
            _bossBar.SetActive(fraction >= 0f);
            _bossTitle.text = title;
            _bossFill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        }

        private GameObject BuildWeaponRow(Transform root)
        {
            var row = new GameObject("WeaponRow", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(root, false);
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 0f);
            row.sizeDelta = Vector2.zero; // a zero-size anchor point, so the slots sit at its height
            row.anchoredPosition = new Vector2(0f, 62f);

            for (var index = 0; index < MaxWeapons; index++)
            {
                var slot = Panel(row, "Weapon" + index, new Color(0f, 0f, 0f, 0.55f));
                slot.anchorMin = slot.anchorMax = new Vector2(0.5f, 0f);
                slot.pivot = new Vector2(0.5f, 0f);
                slot.sizeDelta = new Vector2(WeaponSlotWidth, 76f);
                _weaponNames[index] = Label(slot, "Name", new Vector2(0f, 1f), new Vector2(12f, -6f), 24, TextAnchor.UpperLeft);
                _weaponAmmo[index] = Label(slot, "Ammo", new Vector2(1f, 1f), new Vector2(-12f, -6f), 24, TextAnchor.UpperRight);
                var back = Panel(slot, "Back", new Color(0f, 0f, 0f, 0.7f));
                back.anchorMin = new Vector2(0f, 0f);
                back.anchorMax = new Vector2(1f, 0f);
                back.pivot = new Vector2(0.5f, 0f);
                back.offsetMin = new Vector2(10f, 10f);
                back.offsetMax = new Vector2(-10f, 28f);
                var fill = Panel(back, "Fill", AmmoColor);
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = Vector2.one;
                fill.offsetMin = new Vector2(2f, 2f);
                fill.offsetMax = new Vector2(-2f, -2f);
                _weaponFills[index] = fill;
                _weaponFillImages[index] = fill.GetComponent<Image>();
                _weaponSlots[index] = slot.gameObject;
                slot.gameObject.SetActive(false);
            }

            return row.gameObject;
        }

        public void ShowMenu(string header, IList<Row> rows, int selected, string footer)
        {
            _menu.SetActive(true);
            _menuHeader.text = header;
            _menuFooter.text = footer;

            for (var index = 0; index < MaxRows; index++)
            {
                var visible = index < rows.Count;
                _rowBacks[index].gameObject.SetActive(visible);

                if (!visible)
                {
                    continue;
                }

                _rowBacks[index].color = index == selected ? SelectedColor : RowColor;
                var alpha = rows[index].Enabled ? 1f : 0.4f;
                _rowTitles[index].text = rows[index].Title;
                _rowTitles[index].color = new Color(1f, 1f, 1f, alpha);
                _rowBodies[index].text = rows[index].Body;
                _rowBodies[index].color = new Color(0.85f, 0.88f, 0.95f, alpha);
                _rowPrices[index].text = rows[index].Price;
                _rowPrices[index].color = new Color(1f, 0.85f, 0.4f, alpha);
            }
        }

        public void HideMenu() => _menu.SetActive(false);

        private GameObject BuildMenu(Transform root, out Text header, out Text footer)
        {
            var panel = Panel(root, "Menu", new Color(0f, 0f, 0f, 0.55f));
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            header = Label(panel, "Header", new Vector2(0.5f, 1f), new Vector2(0f, -128f), 56, TextAnchor.UpperCenter);
            footer = Label(panel, "Footer", new Vector2(0.5f, 1f), new Vector2(0f, -222f), 26, TextAnchor.UpperCenter);

            for (var index = 0; index < MaxRows; index++)
            {
                var row = Panel(panel, "Row" + index, RowColor);
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.sizeDelta = new Vector2(1240f, 92f);
                row.anchoredPosition = new Vector2(0f, -272f - index * 100f);
                _rowBacks[index] = row.GetComponent<Image>();
                _rowTitles[index] = Label(row, "Title", new Vector2(0f, 1f), new Vector2(28f, -8f), 34, TextAnchor.UpperLeft);
                _rowBodies[index] = Label(row, "Body", new Vector2(0f, 1f), new Vector2(28f, -52f), 22, TextAnchor.UpperLeft);
                _rowBodies[index].horizontalOverflow = HorizontalWrapMode.Wrap;
                _rowBodies[index].rectTransform.sizeDelta = new Vector2(980f, 36f);
                _rowPrices[index] = Label(row, "Price", new Vector2(1f, 0.5f), new Vector2(-28f, 0f), 36, TextAnchor.MiddleRight);
                _rowPrices[index].rectTransform.sizeDelta = new Vector2(300f, 60f);
            }

            return panel.gameObject;
        }

        private RectTransform Bar(Transform parent, string title, Vector2 position, Color color, Vector2? anchor = null, float width = 420f)
        {
            var holder = new GameObject(title + "Bar", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            holder.anchorMin = holder.anchorMax = anchor ?? new Vector2(0f, 1f);
            holder.pivot = new Vector2(holder.anchorMin.x, 1f);
            holder.anchoredPosition = position;
            holder.sizeDelta = new Vector2(width, 50f);

            var label = Label(holder, "Title", new Vector2(0f, 1f), Vector2.zero, 20, TextAnchor.UpperLeft);
            label.text = title;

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
            rect.sizeDelta = new Vector2(1600f, size * 1.6f);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            rect.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            return text;
        }
    }
}
