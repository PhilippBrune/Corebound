using System.Collections.Generic;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Towers
{
    // TOWERS_AND_MAP_2026-10-22 P2-1: the upgrade card beside the tower it describes, with a thin
    // leader line to it, instead of the parchment card at the bottom edge. DPS, reach and fire
    // interval before -> after, the price as the card screens' Scrap chip (green, or red with
    // "need N more"), and its own key glyph. TowerBuildBrowserPresenter owns it and its canvas.
    public sealed class TowerUpgradePanel
    {
        private static readonly Vector2 PanelSize = new Vector2(340f, 270f);
        // G23 (0.4.4): name, level, price and key only, for where the whole card would lie on the HUD.
        private static readonly Vector2 CompactSize = new Vector2(340f, 118f);
        private const float FullPriceTop = 202f;
        private const float CompactPriceTop = 54f;
        private const float TowerGap = 70f;
        private const float EdgeMargin = 20f;
        // Clear of the HUD's top groups and the weapon strip / intermission bar at the bottom.
        private const float VerticalMargin = 130f;

        private static readonly Color PlateColor = new Color(0.055f, 0.075f, 0.115f, 1f);
        private static readonly Color AccentColor = new Color(1f, 0.78f, 0.35f, 1f);
        private static readonly Color SecondaryColor = new Color(0.67f, 0.71f, 0.78f, 1f);
        private static readonly Color InkColor = new Color(0.94f, 0.93f, 0.9f, 1f);
        private static readonly Color BetterColor = new Color(0.41f, 0.86f, 0.5f, 1f);
        private static readonly Color MissingColor = new Color(0.94f, 0.36f, 0.32f, 1f);

        private readonly RectTransform _canvas;
        private readonly RectTransform _root;
        private readonly Image _leader;
        private readonly Image _outline;
        private string _seatLabel = string.Empty;
        private readonly Text _title;
        private readonly Text _level;
        private readonly Text _subtitle;
        private readonly Text[] _labels = new Text[3];
        private readonly Text[] _values = new Text[3];
        private readonly Image _chip;
        private readonly Image _chipIcon;
        private readonly Text _chipText;
        private readonly Text _missing;
        private readonly Text _action;

        public TowerUpgradePanel(RectTransform canvas, Font font, Sprite barSprite)
        {
            _canvas = canvas;

            _leader = ProceduralUIBuilder.CreateImage("UpgradeLeader", canvas, barSprite, new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.8f), Image.Type.Simple);
            _leader.raycastTarget = false;
            _leader.rectTransform.pivot = new Vector2(0f, 0.5f);

            var rootObject = new GameObject("TowerUpgradePanel", typeof(RectTransform));
            rootObject.transform.SetParent(canvas, false);
            _root = rootObject.GetComponent<RectTransform>();
            _root.sizeDelta = PanelSize;

            Stretch(ProceduralUIBuilder.CreateImage("Plate", _root, CardFaceSprites.Plate, PlateColor, Image.Type.Sliced).rectTransform);
            _outline = ProceduralUIBuilder.CreateImage("Outline", _root, CardFaceSprites.Outline, AccentColor, Image.Type.Sliced);
            Stretch(_outline.rectTransform);

            _title = AddText(font, "Title", 24, FontStyle.Bold, TextAnchor.MiddleLeft, InkColor, 20f, 16f, 220f, 34f);
            _level = AddText(font, "Level", 21, FontStyle.Bold, TextAnchor.MiddleRight, AccentColor, 200f, 16f, 120f, 34f);
            _subtitle = AddText(font, "Subtitle", 15, FontStyle.Normal, TextAnchor.MiddleLeft, SecondaryColor, 20f, 50f, 300f, 22f);

            for (var index = 0; index < 3; index++)
            {
                var top = 86f + index * 34f;
                _labels[index] = AddText(font, "Label" + index, 17, FontStyle.Normal, TextAnchor.MiddleLeft, SecondaryColor, 20f, top, 120f, 28f);
                _values[index] = AddText(font, "Value" + index, 19, FontStyle.Bold, TextAnchor.MiddleLeft, InkColor, 140f, top, 190f, 28f);
            }

            _chip = ProceduralUIBuilder.CreateImage("PriceChip", _root, CardFaceSprites.Plate, BetterColor, Image.Type.Sliced);
            _chip.raycastTarget = false;
            _chipIcon = ProceduralUIBuilder.CreateImage("ScrapIcon", _chip.rectTransform, CardStatIconAtlas.CurrencyIcon, Color.white, Image.Type.Simple);
            _chipIcon.preserveAspect = true;
            _chipIcon.raycastTarget = false;
            Place(_chipIcon.rectTransform, 12f, 6f, 28f, 28f);
            _chipText = ProceduralUIBuilder.CreateText("Cost", _chip.rectTransform, 21, FontStyle.Bold, TextAnchor.MiddleLeft, BetterColor, font);
            _chipText.raycastTarget = false;
            Place(_chipText.rectTransform, 46f, 0f, 70f, 40f);
            _missing = AddText(font, "Missing", 14, FontStyle.Normal, TextAnchor.MiddleLeft, MissingColor, 20f, 0f, 200f, 20f);
            _action = AddText(font, "Action", 19, FontStyle.Bold, TextAnchor.MiddleLeft, InkColor, 156f, 0f, 170f, 40f);
            _action.supportRichText = true;
            ShowForm(false);

            Hide();
            s_panels.Add(this);
        }

        public RectTransform Root => _root;

        public bool IsShowing => _root.gameObject.activeSelf;

        // Canvas-centre coordinates, the same space as the co-op browser rows.
        public Rect Placed => new Rect(_root.anchoredPosition - _root.sizeDelta * 0.5f, _root.sizeDelta);

        // The notice strip waits while this card shows: the card follows its tower and can sit
        // anywhere, the strip's spot under the wave banner included (stage4_wave3_browser, 2026-11-30).
        // In local co-op every player has a card of their own (E6), so any of them counts.
        private static readonly List<TowerUpgradePanel> s_panels = new List<TowerUpgradePanel>();

        public static bool AnyShowing
        {
            get
            {
                s_panels.RemoveAll(panel => panel._root == null);
                return s_panels.Exists(panel => panel._root.gameObject.activeInHierarchy);
            }
        }

        // Local co-op (E6): the card's frame and leader in its player's colour, and "P2" before the slot.
        public void Tint(Color colour, string seatLabel)
        {
            _outline.color = colour;
            _leader.color = new Color(colour.r, colour.g, colour.b, 0.8f);
            _seatLabel = seatLabel ?? string.Empty;
        }

        public void Hide()
        {
            _root.gameObject.SetActive(false);
            _leader.gameObject.SetActive(false);
        }

        public void Refresh(TowerRuntimeController tower, TowerService service, int slotIndex)
        {
            var level = tower.CurrentUpgradeLevel;
            var canUpgrade = tower.CanUpgrade;
            var next = canUpgrade ? level + 1 : level;
            var trait = service.GetSlotTrait(slotIndex);

            _title.text = tower.DisplayName;
            _level.text = LocalizationService.Resolve("Lv ", "St ") + (level + 1) + (canUpgrade ? " → " + (next + 1) : "  ·  MAX");
            _subtitle.text = (_seatLabel.Length > 0 ? _seatLabel + "  ·  " : string.Empty)
                + (canUpgrade ? tower.UpgradeLabel + "  ·  " : string.Empty)
                + LocalizationService.Resolve("slot ", "Platz ") + (slotIndex + 1)
                + (trait != TowerSlotTrait.Standard ? "  ·  " + TowerSlotTraitRules.DisplayName(trait) : string.Empty);

            var dpsNow = tower.DpsAtLevel(level);
            var dpsNext = tower.DpsAtLevel(next);
            SetRow(0, LocalizationService.Resolve("DPS", "SPS"), dpsNow.ToString("0.#"), canUpgrade ? dpsNext.ToString("0.#") + "   " + Percent(dpsNow, dpsNext) : null);
            SetRow(1, LocalizationService.Resolve("Range", "Reichweite"), tower.RangeAtLevel(level).ToString("0.0") + " m",
                canUpgrade ? tower.RangeAtLevel(next).ToString("0.0") + " m" : null);
            SetRow(2, LocalizationService.Resolve("Shots every", "Schuss alle"), tower.FireIntervalAtLevel(level).ToString("0.00") + " s",
                canUpgrade && Mathf.Abs(tower.FireIntervalAtLevel(next) - tower.FireIntervalAtLevel(level)) > 0.005f ? tower.FireIntervalAtLevel(next).ToString("0.00") + " s" : null);

            _chip.gameObject.SetActive(canUpgrade);
            _action.gameObject.SetActive(canUpgrade);
            _missing.gameObject.SetActive(false);

            if (!canUpgrade)
            {
                return;
            }

            var cost = service.ResolveUpgradeCost(tower);
            var affordable = service.CanAffordUpgrade(tower);
            var tone = affordable ? BetterColor : MissingColor;
            _chip.color = new Color(tone.r, tone.g, tone.b, 0.22f);
            _chipText.color = tone;
            _chipText.text = cost.ToString();
            _action.text = "<color=#FFC75A>" + service.BuildInteractKeyLabel + "</color>  " + LocalizationService.Resolve("Upgrade", "Verbessern");

            if (!affordable)
            {
                var missing = cost - service.CurrentScrap;
                _missing.gameObject.SetActive(missing > 0);
                _missing.text = LocalizationService.Resolve("need " + missing + " more", "fehlen noch " + missing);
            }
        }

        // Beside the tower, on the side with more room, kept clear of the screen edges and the HUD;
        // the leader runs from the tower to the panel's near edge. In local co-op `taken` holds the lower
        // seats' rows and cards (PLAYTEST_2026-12-09 round 3), which the card steps clear of by the
        // browsers' own rule; null in solo. teamStrip: the teammates' health rows are on screen (local or online co-op).
        public void Place(Vector3 towerWorld, Camera camera, IReadOnlyList<Rect> taken, bool teamStrip)
        {
            if (camera == null)
            {
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, camera.WorldToScreenPoint(towerWorld), null, out var tower))
            {
                return;
            }

            _root.gameObject.SetActive(true);
            var half =_canvas.rect.size * 0.5f;
            var placed = Layout(tower, half, taken, teamStrip, out var compact);
            var position = placed.center;
            var size = placed.size;
            var side = position.x >= tower.x ? 1f : -1f;
            ShowForm(compact);
            _root.anchoredPosition = position;

            var edge = new Vector2(position.x - side * size.x * 0.5f,
                Mathf.Clamp(tower.y, position.y - size.y * 0.5f + 24f, position.y + size.y * 0.5f - 24f));
            var start = tower + new Vector2(side * 34f, 0f);
            var delta = edge - start;
            _leader.gameObject.SetActive(delta.magnitude > 8f);
            _leader.rectTransform.anchoredPosition = start;
            _leader.rectTransform.sizeDelta = new Vector2(delta.magnitude, 2f);
            _leader.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        private static readonly List<Rect> s_obstacles = new List<Rect>(10);

        // Where the card goes (canvas-centre coordinates). Whole, if that spot is off the HUD; else compact, stepping
        // clear of the HUD's groups like of another seat's row.
        public static Rect Layout(Vector2 tower, Vector2 half, IReadOnlyList<Rect> taken, bool teamStrip, out bool compact)
        {
            s_obstacles.Clear();

            if (taken != null)
            {
                s_obstacles.AddRange(taken);
            }

            var full = Settle(tower, half, PanelSize, VerticalMargin);
            AddHud(half, teamStrip, s_obstacles);
            compact = s_obstacles.Exists(other => other.Overlaps(full));
            return compact ? Settle(tower, half, CompactSize, EdgeMargin) : full;
        }

        private static Rect Settle(Vector2 tower, Vector2 half, Vector2 size, float verticalMargin)
        {
            var side = tower.x > 0f ? -1f : 1f;
            var x = Mathf.Clamp(tower.x + side * (TowerGap + size.x * 0.5f), -half.x + size.x * 0.5f + EdgeMargin, half.x - size.x * 0.5f - EdgeMargin);
            var y = Mathf.Clamp(tower.y + size.y * 0.2f, -half.y + size.y * 0.5f + verticalMargin, half.y - size.y * 0.5f - verticalMargin);
            // SeparateCoopRow works on bottom-centres.
            var bottom = TowerBuildBrowserPresenter.SeparateCoopRow(new Vector2(x, y - size.y * 0.5f), half, size, s_obstacles);
            return new Rect(bottom.x - size.x * 0.5f, bottom.y, size.x, size.y);
        }

        // The HUD's fixed groups in this canvas's space (all canvases scale alike): HudLayoutTool's Vitals, WaveBlock,
        // Economy and IntermissionBar, WeaponHudPresenter's strip and CoopTeamStrip's two rows.
        public static void AddHud(Vector2 half, bool teamStrip, List<Rect> into)
        {
            into.Add(new Rect(-half.x + 22f, half.y - 164f, 448f, 146f));
            into.Add(new Rect(-210f, half.y - 64f, 420f, 50f));
            into.Add(new Rect(half.x - 280f, half.y - 84f, 258f, 66f));
            into.Add(new Rect(half.x - 702f, -half.y + 24f, 680f, 66f));
            into.Add(new Rect(-half.x + 26f, -half.y + 26f, 408f, 88f));

            if (teamStrip)
            {
                into.Add(new Rect(-half.x + 486f, half.y - 128f, 240f, 110f));
            }
        }

        private void ShowForm(bool compact)
        {
            _root.sizeDelta = compact ? CompactSize : PanelSize;
            // A MAX tower has no price: its slot line fills that space.
            _subtitle.gameObject.SetActive(!compact || !_chip.gameObject.activeSelf);

            for (var index = 0; index < _labels.Length; index++)
            {
                _labels[index].gameObject.SetActive(!compact);
                _values[index].gameObject.SetActive(!compact);
            }

            var top = compact ? CompactPriceTop : FullPriceTop;
            Place(_chip.rectTransform, 20f, top, 120f, 40f);
            Place(_action.rectTransform, 156f, top, 170f, 40f);
            Place(_missing.rectTransform, 20f, top + 41f, 200f, 20f);
#if UNITY_EDITOR
            if (compact != _debugCompact)
            {
                _debugCompact = compact;
                Debug.Log("[Tower] upgrade card compact=" + compact + (_seatLabel.Length > 0 ? " seat=" + _seatLabel : string.Empty));
            }
#endif
        }

#if UNITY_EDITOR
        private bool _debugCompact;

        public static bool DebugCompactShowing => AnyShowing && s_panels.Exists(panel => panel._debugCompact && panel._root.gameObject.activeInHierarchy);
#endif

        private void SetRow(int index, string label, string now, string next)
        {
            _labels[index].text = label;
            _values[index].text = next == null ? now : now + "  →  " + next;
            _values[index].color = next == null ? InkColor : BetterColor;
        }

        private static string Percent(float before, float after)
        {
            if (before <= Mathf.Epsilon)
            {
                return string.Empty;
            }

            var percent = (after / before - 1f) * 100f;
            return (percent >= 0f ? "+" : string.Empty) + percent.ToString("0") + " %";
        }

        private Text AddText(Font font, string name, int size, FontStyle style, TextAnchor anchor, Color color, float left, float top, float width, float height)
        {
            var text = ProceduralUIBuilder.CreateText(name, _root, size, style, anchor, color, font);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Place(text.rectTransform, left, top, width, height);
            return text;
        }

        // Top-left based placement inside the parent.
        private static void Place(RectTransform rect, float left, float top, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
