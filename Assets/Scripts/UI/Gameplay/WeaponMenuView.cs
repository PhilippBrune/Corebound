using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Weapons;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // WEAPON_MENU_2026-10-22 (owner: all recommendations), the look of the loadout panel; what it
    // does stays in WeaponLoadoutPanelPresenter. A scrim over the arena (P5-1), six slots with icon,
    // tier frame and copies (P1-1); for the selected copy its damage per second, six stat rows with
    // the next tier in green and its effects as chips (P2-1); the actions as rows with price chips
    // (P3-1); the set as progress with its effects (P4-1); with a weapon waiting, both weapons side
    // by side (P4-1); a glyph footer (P5-1). Built in code like the panel always was.
    public sealed class WeaponMenuView
    {
        public const int RowCount = 6;

        private static readonly Vector2 PanelSize = new Vector2(1320f, 840f);
        private const float SlotWidth = 170f;
        private const float SlotHeight = 156f;
        private const float SlotGap = 18f;
        private const float SlotTop = 78f;
        private const float RightColumn = 740f;
        private const float RightWidth = 540f;

        public static readonly Color InkColor = new Color(0.94f, 0.93f, 0.9f, 1f);
        public static readonly Color SecondaryColor = new Color(0.67f, 0.71f, 0.78f, 1f);
        public static readonly Color AccentColor = new Color(1f, 0.78f, 0.35f, 1f);
        public static readonly Color BetterColor = new Color(0.41f, 0.86f, 0.5f, 1f);
        public static readonly Color WorseColor = new Color(0.94f, 0.36f, 0.32f, 1f);
        private static readonly Color WellColor = new Color(0.1f, 0.13f, 0.19f, 1f);
        private static readonly Color PlateColor = new Color(0.055f, 0.075f, 0.115f, 1f);
        private static readonly Color ScrimColor = new Color(0.016f, 0.024f, 0.047f, 0.62f);
        private static readonly Color DimColor = new Color(0.45f, 0.48f, 0.55f, 1f);

        // 0.4.1 C3 (T2, D5): in local co-op every seat has its own panel, a smaller copy in a cell of its own -
        // P1 top left, P2 top right, P3 bottom centre - with "P2" above it and the outline in the seat's
        // colour, never above the 0.3.1 build menus' scale (TowerBuildBrowserPresenter.CoopScale). No scrim:
        // the others keep playing.
        public const float CoopScale = 0.55f;
        private const float SeatLabelHeight = 48f;
        private const float CoopMargin = 12f;

        private static int _uid;

        private readonly Font _font;
        private readonly RectTransform _panel;
        private readonly GameObject _scrim;
        private readonly Image _outline;
        private bool _seated;
        private readonly Text _title;
        private readonly Text _subtitle;
        private readonly Text _scrap;
        private readonly SlotView[] _slots = new SlotView[WeaponLoadoutRuntime.Capacity];
        private readonly RectTransform _detail;
        private readonly RectTransform _compare;
        private readonly List<ActionView> _actions = new List<ActionView>();
        private readonly Text _footer;

        // Detail (one copy)
        private readonly Text _name;
        private readonly Chip _tierChip;
        private readonly Text _summary;
        private readonly Text _dps;
        private readonly Text _dpsLabel;
        private readonly Text _dpsNext;
        private readonly Text _dpsRank;
        private readonly StatRow[] _rows = new StatRow[RowCount];
        private readonly Chip[] _effectChips = new Chip[3];
        private readonly Text _setBlock;
        // R1.3 (playtest 2026-12-22): how the copy's status works, under the chips.
        private readonly Text _statusHow;

        // Compare (a weapon waiting)
        private readonly CompareCard _current;
        private readonly CompareCard _offered;
        private readonly Text _compareNote;

        public WeaponMenuView(RectTransform canvas, Font font, Sprite square)
        {
            _font = font;
            var scrim = ProceduralUIBuilder.CreateImage("Scrim", canvas, square, ScrimColor, Image.Type.Simple);
            scrim.raycastTarget = false;
            Stretch(scrim.rectTransform);
            _scrim = scrim.gameObject;

            var panelObject = new GameObject("WeaponMenu", typeof(RectTransform));
            panelObject.transform.SetParent(canvas, false);
            _panel = panelObject.GetComponent<RectTransform>();
            _panel.sizeDelta = PanelSize;
            Stretch(AddImage(_panel, CardFaceSprites.Plate, PlateColor).rectTransform);
            _outline = AddImage(_panel, CardFaceSprites.Outline, new Color(0.27f, 0.32f, 0.41f, 1f));
            Stretch(_outline.rectTransform);

            _title = AddText(_panel, 34, FontStyle.Bold, TextAnchor.MiddleLeft, AccentColor, 40f, 18f, 320f, 48f);
            _subtitle = AddText(_panel, 19, FontStyle.Normal, TextAnchor.MiddleLeft, SecondaryColor, 300f, 22f, 780f, 40f);
            var scrapIcon = AddImage(_panel, CardStatIconAtlas.CurrencyIcon, Color.white);
            scrapIcon.preserveAspect = true;
            Place(scrapIcon.rectTransform, 1150f, 22f, 36f, 36f);
            _scrap = AddText(_panel, 30, FontStyle.Bold, TextAnchor.MiddleRight, new Color(1f, 0.86f, 0.55f, 1f), 1190f, 18f, 90f, 44f);

            var slotsWidth = WeaponLoadoutRuntime.Capacity * SlotWidth + (WeaponLoadoutRuntime.Capacity - 1) * SlotGap;
            var startX = (PanelSize.x - slotsWidth) * 0.5f;

            for (var index = 0; index < _slots.Length; index++)
            {
                _slots[index] = new SlotView(this, startX + index * (SlotWidth + SlotGap));
            }

            _detail = Group("Detail");
            _name = AddText(_detail, 34, FontStyle.Bold, TextAnchor.MiddleLeft, InkColor, 40f, 262f, 520f, 46f);
            _tierChip = new Chip(this, _detail, 16);
            _summary = AddText(_detail, 18, FontStyle.Normal, TextAnchor.UpperLeft, SecondaryColor, 40f, 308f, 640f, 50f);
            _summary.horizontalOverflow = HorizontalWrapMode.Wrap;
            var well = AddImage(_detail, CardFaceSprites.Plate, WellColor);
            Place(well.rectTransform, 40f, 366f, 660f, 88f);
            _dps = AddText(_detail, 54, FontStyle.Bold, TextAnchor.MiddleLeft, InkColor, 64f, 366f, 150f, 88f);
            _dpsLabel = AddText(_detail, 18, FontStyle.Normal, TextAnchor.MiddleLeft, SecondaryColor, 200f, 376f, 300f, 30f);
            _dpsNext = AddText(_detail, 20, FontStyle.Bold, TextAnchor.MiddleLeft, BetterColor, 200f, 408f, 300f, 34f);
            _dpsRank = AddText(_detail, 17, FontStyle.Normal, TextAnchor.MiddleRight, SecondaryColor, 440f, 366f, 244f, 88f);

            for (var index = 0; index < RowCount; index++)
            {
                _rows[index] = new StatRow(this, _detail, 40f, 478f + index * 40f, true);
            }

            for (var index = 0; index < _effectChips.Length; index++)
            {
                _effectChips[index] = new Chip(this, _detail, 17);
            }

            _statusHow = AddText(_detail, 15, FontStyle.Normal, TextAnchor.UpperLeft, SecondaryColor, 40f, 761f, 700f, 22f);
            _setBlock = AddText(_detail, 18, FontStyle.Normal, TextAnchor.UpperLeft, SecondaryColor, RightColumn, 610f, RightWidth, 180f);
            _setBlock.supportRichText = true;
            _setBlock.horizontalOverflow = HorizontalWrapMode.Wrap;

            _compare = Group("Compare");
            _current = new CompareCard(this, _compare, 40f);
            _offered = new CompareCard(this, _compare, 680f);
            // Two lines between the cards and the actions: the sell note and the set change (R2.6).
            _compareNote = AddText(_compare, 17, FontStyle.Normal, TextAnchor.MiddleLeft, SecondaryColor, 40f, 686f, 1240f, 46f);
            _compareNote.supportRichText = true;

            _footer = AddText(_panel, 20, FontStyle.Normal, TextAnchor.MiddleLeft, InkColor, 40f, 786f, 1240f, 34f);
            _footer.supportRichText = true;
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            _scrim.SetActive(visible && !_seated);
            _panel.gameObject.SetActive(visible);
        }

        // Co-op: the seat's label and colour, no scrim. Solo never calls this, so its panel stays as it was.
        public void UseSeat(Color colour, string label)
        {
            _seated = true;
            _outline.color = colour;
            var seatText = AddText(_panel, 40, FontStyle.Bold, TextAnchor.LowerCenter, colour, (PanelSize.x - 240f) * 0.5f, -SeatLabelHeight, 240f, SeatLabelHeight);
            seatText.text = label;
            var shadow = seatText.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        public void PlaceForSeat(int seat, Vector2 canvasSize)
        {
            var cell = SeatRect(seat, canvasSize, out var scale);
            _panel.localScale = new Vector3(scale, scale, 1f);
            _panel.anchoredPosition = cell.center - new Vector2(0f, SeatLabelHeight * scale * 0.5f);
        }

        // The seat's panel with its label, in canvas-centre units: two cells on top, the third below, the
        // panel scaled to fit its cell.
        public static Rect SeatRect(int seat, Vector2 canvasSize, out float scale)
        {
            var cell = canvasSize * 0.5f;
            scale = Mathf.Min(CoopScale, (cell.x - 2f * CoopMargin) / PanelSize.x, (cell.y - 2f * CoopMargin) / (PanelSize.y + SeatLabelHeight));
            var centre = seat >= 2 ? new Vector2(0f, -cell.y * 0.5f) : new Vector2((seat == 0 ? -0.5f : 0.5f) * cell.x, cell.y * 0.5f);
            var size = new Vector2(PanelSize.x, PanelSize.y + SeatLabelHeight) * scale;
            return new Rect(centre - size * 0.5f, size);
        }

        public RectTransform SlotRect(int index) => _slots[index].Root;

        public int ActionCount => _actions.Count;

        public RectTransform ActionRect(int index) => _actions[index].Root;

        public void SetHeader(string title, string subtitle, int scrap)
        {
            _title.text = title;
            _subtitle.text = subtitle;
            _scrap.text = scrap.ToString();
        }

        public void SetFooter(string footer)
        {
            _footer.text = footer;
        }

        public void SetSlot(int index, WeaponSlotRuntime slot, bool locked, bool selected)
        {
            _slots[index].Show(slot, locked, selected);
        }

        // One copy: name, tier, summary, DPS now and at the next tier, six stat rows, effect chips.
        public void ShowDetail(WeaponData weapon, int tier, WeaponStatSheet now, WeaponStatSheet next, string rank, string setText, bool missBurstBlocked = false)
        {
            _detail.gameObject.SetActive(weapon != null);
            _compare.gameObject.SetActive(false);

            if (weapon == null)
            {
                return;
            }

            var tone = CardRarityPalette.Resolve((CardRarity)tier);
            _name.text = weapon.DisplayName;
            _tierChip.Show(TierName(tier).ToUpperInvariant(), tone, 40f + _name.preferredWidth + 18f, 272f);
            _summary.text = weapon.Summary;
            _dps.text = now.DamagePerSecond.ToString("0.0");

            // The label follows the number: "108.1" is wider than "7.4".
            var labelLeft = Mathf.Max(200f, 64f + _dps.preferredWidth + 24f);
            Place(_dpsLabel.rectTransform, labelLeft, 376f, 300f, 30f);
            Place(_dpsNext.rectTransform, labelLeft, 408f, 300f, 34f);
            _dpsLabel.text = LocalizationService.Resolve("damage per second", "Schaden pro Sekunde");
            _dpsNext.text = next.IsValid
                ? LocalizationService.Resolve("at ", "als ") + TierName(tier + 1) + "  " + next.DamagePerSecond.ToString("0.0") + "  (" + Percent(now.DamagePerSecond, next.DamagePerSecond) + ")"
                : string.Empty;
            _dpsRank.text = rank;
            FillRows(_rows, now, next.IsValid ? next : (WeaponStatSheet?)null, null);

            var chip = 0;
            var x = 40f;

            if (now.Status.HasValue)
            {
                x = ShowEffect(chip++, StatusEffectText.Numbers(now.Status.Value, now.DamagePerHit, CharacterEffects.StatusDurationMultiplier, now.StatusPower, now.StatusSeconds),
                    new Color(0.6f, 0.82f, 1f, 1f), x);
            }

            _statusHow.text = now.Status.HasValue ? StatusEffectText.How(now.Status.Value) : string.Empty;

            if (now.Projectiles > 1)
            {
                x = ShowEffect(chip++, "×" + now.Projectiles + LocalizationService.Resolve(" per shot", " pro Schuss"), InkColor, x);
            }

            if (now.CritChance > 0.001f)
            {
                x = ShowEffect(chip++, LocalizationService.Resolve("crit ", "Krit ") + Mathf.RoundToInt(now.CritChance * 100f) + " %", AccentColor, x);
            }

            // E19 (PLAYTEST_2026-12-22 U5): Fused Rounds is held but this status weapon never bursts. Only status
            // weapons get here and they show no crit chip, so the third chip is free.
            if (missBurstBlocked && chip < _effectChips.Length)
            {
                ShowEffect(chip++, LocalizationService.Resolve("misses explode: off", "Fehlschüsse explodieren: aus"), DimColor, x);
            }

            for (; chip < _effectChips.Length; chip++)
            {
                _effectChips[chip].Hide();
            }

            _setBlock.text = setText;
        }

        // A weapon waiting with every slot full: the copy in the selected slot beside the one offered.
        public void ShowCompare(WeaponSlotRuntime slot, WeaponStatSheet slotStats, WeaponData offered, int offeredTier, WeaponStatSheet offeredStats, string note)
        {
            _detail.gameObject.SetActive(false);
            _compare.gameObject.SetActive(true);
            var hasSlot = slot != null && !slot.IsEmpty;
            _current.Show(hasSlot ? slot.Weapon : null, hasSlot ? slot.Tier : 0, slotStats, null,
                hasSlot ? LocalizationService.Resolve("in the slot", "im Platz") : LocalizationService.Resolve("empty slot", "leerer Platz"));
            _offered.Show(offered, offeredTier, offeredStats, hasSlot ? slotStats : (WeaponStatSheet?)null, LocalizationService.Resolve("offered", "angeboten"));
            _compareNote.text = note;
        }

        public void SetActions(IReadOnlyList<ActionRow> rows, int selected, float top)
        {
            while (_actions.Count < rows.Count)
            {
                _actions.Add(new ActionView(this, _panel));
            }

            var y = top;

            for (var index = 0; index < _actions.Count; index++)
            {
                if (index >= rows.Count)
                {
                    _actions[index].Root.gameObject.SetActive(false);
                    continue;
                }

                var row = rows[index];
                // Two half-width rows in a row share a line (Move left | Move right).
                var pairedWithPrevious = row.Half && index > 0 && rows[index - 1].Half;
                var x = row.X > 0f ? row.X : RightColumn;
                var width = row.Width > 0f ? row.Width : RightWidth;

                if (pairedWithPrevious)
                {
                    y -= ActionView.RowHeight + 12f;
                }

                var left = row.Half ? (pairedWithPrevious ? x + width * 0.5f + 6f : x) : x;
                var rowWidth = row.Half ? width * 0.5f - 6f : width;
                y += _actions[index].Show(row, index == selected, left, y, rowWidth) + 12f;
            }
        }

        public static string TierName(int tier)
        {
            switch ((CardRarity)Mathf.Clamp(tier, 0, WeaponTierRules.MaxTier))
            {
                case CardRarity.Rare:
                    return LocalizationService.Resolve("Rare", "Selten");
                case CardRarity.Epic:
                    return LocalizationService.Resolve("Epic", "Episch");
                case CardRarity.Legendary:
                    return LocalizationService.Resolve("Legendary", "Legendär");
                default:
                    return LocalizationService.Resolve("Common", "Gewöhnlich");
            }
        }

        public static string Percent(float before, float after)
        {
            if (before <= Mathf.Epsilon)
            {
                return string.Empty;
            }

            var percent = (after / before - 1f) * 100f;
            return (percent >= 0f ? "+" : string.Empty) + percent.ToString("0") + " %";
        }

        private float ShowEffect(int index, string label, Color tone, float x)
        {
            return _effectChips[index].Show(label, tone, x, 724f) + 12f;
        }

        // The six rows of the menu, in the weapon's own units; compareTo marks better / worse.
        private void FillRows(StatRow[] rows, WeaponStatSheet now, WeaponStatSheet? next, WeaponStatSheet? compareTo)
        {
            var hasMagazine = now.Magazine > 0;
            rows[0].Show(CardStat.Damage, LocalizationService.Resolve("Damage per hit", "Schaden pro Treffer"),
                now.DamagePerHit.ToString("0.0") + (now.Projectiles > 1 ? " ×" + now.Projectiles : string.Empty),
                Changed(next, s => s.DamagePerHit, now.DamagePerHit, "0.0"), Better(compareTo, s => s.DamagePerHit * s.Projectiles, now.DamagePerHit * now.Projectiles, true));
            rows[1].Show(CardStat.FireRate, LocalizationService.Resolve("Shots per second", "Schüsse pro Sekunde"), now.ShotsPerSecond.ToString("0.0"),
                Changed(next, s => s.ShotsPerSecond, now.ShotsPerSecond, "0.0"), Better(compareTo, s => s.ShotsPerSecond, now.ShotsPerSecond, true));
            rows[2].Show(CardStat.Projectiles, LocalizationService.Resolve("Magazine", "Magazin"), hasMagazine ? now.Magazine.ToString() : "∞",
                null, Better(compareTo, s => s.Magazine <= 0 ? 9999f : s.Magazine, hasMagazine ? now.Magazine : 9999f, true));
            rows[3].Show(CardStat.Reload, LocalizationService.Resolve("Reload", "Nachladen"), hasMagazine ? now.ReloadSeconds.ToString("0.0") + " s" : "-",
                null, Better(compareTo, s => s.ReloadSeconds, now.ReloadSeconds, false));
            rows[4].Show(CardStat.Pierce, LocalizationService.Resolve("Pierces", "Durchschlägt"),
                now.Pierce == 0 ? LocalizationService.Resolve("none", "keine")
                    : now.Pierce == 1 ? LocalizationService.Resolve("1 enemy", "1 Gegner") : now.Pierce + LocalizationService.Resolve(" enemies", " Gegner"),
                null, Better(compareTo, s => s.Pierce, now.Pierce, true));
            rows[5].Show(null, LocalizationService.Resolve("Reach", "Reichweite"), now.Reach.ToString("0.0") + " m",
                null, Better(compareTo, s => s.Reach, now.Reach, true));
        }

        private static string Changed(WeaponStatSheet? next, System.Func<WeaponStatSheet, float> value, float now, string format)
        {
            if (!next.HasValue)
            {
                return null;
            }

            var after = value(next.Value);
            return Mathf.Abs(after - now) > 0.049f ? after.ToString(format) : null;
        }

        // +1 better than the other weapon, -1 worse, 0 the same or nothing to compare to.
        private static int Better(WeaponStatSheet? other, System.Func<WeaponStatSheet, float> value, float mine, bool higherIsBetter)
        {
            if (!other.HasValue)
            {
                return 0;
            }

            var theirs = value(other.Value);

            if (Mathf.Abs(mine - theirs) < 0.0001f)
            {
                return 0;
            }

            return (mine > theirs) == higherIsBetter ? 1 : -1;
        }

        private RectTransform Group(string name)
        {
            var groupObject = new GameObject(name, typeof(RectTransform));
            groupObject.transform.SetParent(_panel, false);
            var group = groupObject.GetComponent<RectTransform>();
            Stretch(group);
            return group;
        }

        private Text AddText(RectTransform parent, int size, FontStyle style, TextAnchor anchor, Color color, float left, float top, float width, float height)
        {
            // Unique names: ProceduralUIFactory reuses a child it finds by name.
            var text = ProceduralUIBuilder.CreateText("Text" + _uid++, parent, size, style, anchor, color, _font);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            Place(text.rectTransform, left, top, width, height);
            return text;
        }

        private static Image AddImage(RectTransform parent, Sprite sprite, Color color)
        {
            var image = ProceduralUIBuilder.CreateImage("Image" + _uid++, parent, sprite, color,
                sprite == CardFaceSprites.Plate || sprite == CardFaceSprites.Outline || sprite == CardFaceSprites.Glow ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple);
            image.raycastTarget = false;
            return image;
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

        // One action as the presenter describes it: a title, an optional price chip, up to two
        // sub-lines (the upgrade's result), half width for the Move pair.
        public struct ActionRow
        {
            public string Title;
            public string Chip;
            public Color ChipTone;
            public string Sub;
            public Color SubTone;
            public string Sub2;
            public bool Half;
            public bool Disabled;
            public float X;
            public float Width;

            public static ActionRow Plain(string title)
            {
                return new ActionRow { Title = title, X = -1f };
            }
        }

        private sealed class SlotView
        {
            private readonly Image _glow;
            private readonly Image _outline;
            private readonly Image _icon;
            private readonly Text _name;
            private readonly Text _tier;
            private readonly Text _copies;
            private readonly Text _plus;
            private readonly float _x;

            public SlotView(WeaponMenuView view, float x)
            {
                _x = x;
                var rootObject = new GameObject("Slot", typeof(RectTransform));
                rootObject.transform.SetParent(view._panel, false);
                Root = rootObject.GetComponent<RectTransform>();
                Place(Root, x, SlotTop, SlotWidth, SlotHeight);

                _glow = AddImage(Root, CardFaceSprites.Glow, AccentColor);
                _glow.rectTransform.anchorMin = Vector2.zero;
                _glow.rectTransform.anchorMax = Vector2.one;
                _glow.rectTransform.offsetMin = new Vector2(-18f, -18f);
                _glow.rectTransform.offsetMax = new Vector2(18f, 18f);
                Stretch(AddImage(Root, CardFaceSprites.Plate, WellColor).rectTransform);
                _outline = AddImage(Root, CardFaceSprites.Outline, Color.white);
                Stretch(_outline.rectTransform);
                _icon = AddImage(Root, null, Color.white);
                _icon.preserveAspect = true;
                Place(_icon.rectTransform, (SlotWidth - 82f) * 0.5f, 14f, 82f, 82f);
                _name = view.AddText(Root, 19, FontStyle.Bold, TextAnchor.MiddleCenter, InkColor, 6f, 96f, SlotWidth - 12f, 28f);
                _tier = view.AddText(Root, 14, FontStyle.Bold, TextAnchor.MiddleCenter, SecondaryColor, 6f, 122f, SlotWidth - 12f, 22f);
                _copies = view.AddText(Root, 15, FontStyle.Normal, TextAnchor.UpperLeft, SecondaryColor, 12f, 8f, 60f, 22f);
                _plus = view.AddText(Root, 40, FontStyle.Normal, TextAnchor.MiddleCenter, DimColor, 0f, 30f, SlotWidth, 60f);
            }

            public RectTransform Root { get; }

            public void Show(WeaponSlotRuntime slot, bool locked, bool selected)
            {
                var empty = slot == null || slot.IsEmpty;
                var tone = empty ? DimColor : CardRarityPalette.Resolve((CardRarity)slot.Tier);
                Root.anchoredPosition = new Vector2(_x, -SlotTop + (selected ? 8f : 0f));
                _glow.enabled = selected && !empty;
                _glow.color = new Color(tone.r, tone.g, tone.b, 0.7f);
                _outline.color = selected ? tone : new Color(tone.r, tone.g, tone.b, empty ? 0.5f : 0.85f);
                _icon.enabled = !empty;
                _icon.sprite = !empty && slot.Weapon.Presentation != null ? slot.Weapon.Presentation.ResolveIconSprite() : null;
                _plus.text = empty && !locked ? "+" : string.Empty;
                _copies.text = string.Empty;
                _name.text = locked ? LocalizationService.Resolve("Locked", "Gesperrt")
                    : empty ? LocalizationService.Resolve("Empty", "Leer") : slot.Weapon.DisplayName;
                _name.color = empty ? DimColor : InkColor;
                _name.fontSize = empty ? 17 : 19;
                _tier.text = empty ? string.Empty : TierName(slot.Tier).ToUpperInvariant();
                _tier.color = tone;
            }

            public void SetCopies(int copies)
            {
                _copies.text = copies > 1 ? "×" + copies : string.Empty;
            }
        }

        public void SetSlotCopies(int index, int copies)
        {
            _slots[index].SetCopies(copies);
        }

        private sealed class StatRow
        {
            private readonly Image _icon;
            private readonly Text _label;
            private readonly Text _value;
            private readonly Text _next;
            private readonly Text _mark;

            public StatRow(WeaponMenuView view, RectTransform parent, float left, float top, bool withNext)
            {
                _icon = AddImage(parent, null, Color.white);
                _icon.preserveAspect = true;
                Place(_icon.rectTransform, left + 4f, top + 4f, 30f, 30f);
                _label = view.AddText(parent, 19, FontStyle.Normal, TextAnchor.MiddleLeft, SecondaryColor, left + 46f, top, 230f, 38f);
                _value = view.AddText(parent, 22, FontStyle.Bold, TextAnchor.MiddleRight, InkColor, left + 250f, top, 140f, 38f);
                _next = withNext ? view.AddText(parent, 20, FontStyle.Bold, TextAnchor.MiddleLeft, BetterColor, left + 408f, top, 200f, 38f) : null;
                _mark = view.AddText(parent, 18, FontStyle.Bold, TextAnchor.MiddleLeft, BetterColor, left + 408f, top, 40f, 38f);
            }

            public void Show(CardStat? stat, string label, string value, string next, int mark)
            {
                _icon.sprite = stat.HasValue ? CardStatIconAtlas.Resolve(stat.Value) : null;
                _icon.enabled = _icon.sprite != null;
                _label.text = label;
                _value.text = value;

                if (_next != null)
                {
                    _next.text = next != null ? "→  " + next : string.Empty;
                }

                _mark.text = mark > 0 ? "▲" : mark < 0 ? "▼" : string.Empty;
                _mark.color = mark > 0 ? BetterColor : WorseColor;
            }
        }

        private sealed class Chip
        {
            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Text _text;

            public Chip(WeaponMenuView view, RectTransform parent, int size)
            {
                _plate = AddImage(parent, CardFaceSprites.Plate, Color.white);
                _outline = AddImage(parent, CardFaceSprites.Outline, Color.white);
                _text = view.AddText(parent, size, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, 0f, 0f, 10f, 10f);
            }

            // Returns its right edge, for the next chip in the row.
            public float Show(string label, Color tone, float left, float top)
            {
                _plate.gameObject.SetActive(true);
                _outline.gameObject.SetActive(true);
                _text.gameObject.SetActive(true);
                _text.text = label;
                _text.color = tone;
                var width = _text.preferredWidth + 32f;
                var height = _text.fontSize + 16f;
                Place(_plate.rectTransform, left, top, width, height);
                Place(_outline.rectTransform, left, top, width, height);
                Place(_text.rectTransform, left, top, width, height);
                _plate.color = new Color(tone.r, tone.g, tone.b, 0.18f);
                _outline.color = tone;
                return left + width;
            }

            public void Hide()
            {
                _plate.gameObject.SetActive(false);
                _outline.gameObject.SetActive(false);
                _text.gameObject.SetActive(false);
            }
        }

        private sealed class ActionView
        {
            public const float RowHeight = 52f;
            private const float TallHeight = 150f;

            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Text _title;
            private readonly Text _sub;
            private readonly Text _sub2;
            private readonly Chip _chip;
            private readonly Image _chipIcon;

            public ActionView(WeaponMenuView view, RectTransform parent)
            {
                var rootObject = new GameObject("Action", typeof(RectTransform));
                rootObject.transform.SetParent(parent, false);
                Root = rootObject.GetComponent<RectTransform>();
                _plate = AddImage(Root, CardFaceSprites.Plate, WellColor);
                Stretch(_plate.rectTransform);
                _outline = AddImage(Root, CardFaceSprites.Outline, AccentColor);
                Stretch(_outline.rectTransform);
                _title = view.AddText(Root, 22, FontStyle.Bold, TextAnchor.MiddleLeft, InkColor, 22f, 0f, 340f, RowHeight);
                _sub = view.AddText(Root, 19, FontStyle.Normal, TextAnchor.MiddleLeft, BetterColor, 22f, 52f, 480f, 30f);
                _sub2 = view.AddText(Root, 19, FontStyle.Normal, TextAnchor.MiddleLeft, SecondaryColor, 22f, 84f, 480f, 30f);
                _chip = new Chip(view, Root, 21);
                _chipIcon = AddImage(Root, CardStatIconAtlas.CurrencyIcon, Color.white);
                _chipIcon.preserveAspect = true;
            }

            public RectTransform Root { get; }

            public float Show(ActionRow row, bool selected, float left, float top, float width)
            {
                var tall = !string.IsNullOrEmpty(row.Sub);
                var height = tall ? (string.IsNullOrEmpty(row.Sub2) ? 118f : TallHeight) : RowHeight;
                Root.gameObject.SetActive(true);
                Place(Root, left, top, width, height);
                _outline.color = selected ? AccentColor : new Color(1f, 1f, 1f, 0.06f);
                _title.text = row.Title;
                _title.color = row.Disabled ? DimColor : selected ? AccentColor : InkColor;
                _title.alignment = row.Half ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                Place(_title.rectTransform, row.Half ? 0f : 22f, 0f, row.Half ? width : width - 200f, RowHeight);
                _sub.text = row.Sub ?? string.Empty;
                _sub.color = row.SubTone;
                _sub2.text = row.Sub2 ?? string.Empty;

                if (string.IsNullOrEmpty(row.Chip))
                {
                    _chip.Hide();
                    _chipIcon.enabled = false;
                }
                else
                {
                    var chipLeft = width - 160f;
                    _chip.Show("      " + row.Chip, row.ChipTone, chipLeft, 8f);
                    _chipIcon.enabled = true;
                    Place(_chipIcon.rectTransform, chipLeft + 12f, 13f, 26f, 26f);
                }

                return height;
            }
        }

        private sealed class CompareCard
        {
            private readonly Image _outline;
            private readonly Image _icon;
            private readonly Text _name;
            private readonly Text _context;
            private readonly Text _dps;
            private readonly Text _dpsLabel;
            private readonly StatRow[] _rows = new StatRow[RowCount];
            private readonly WeaponMenuView _view;

            public CompareCard(WeaponMenuView view, RectTransform parent, float left)
            {
                _view = view;
                var plate = AddImage(parent, CardFaceSprites.Plate, WellColor);
                Place(plate.rectTransform, left, 262f, 600f, 420f);
                _outline = AddImage(parent, CardFaceSprites.Outline, Color.white);
                Place(_outline.rectTransform, left, 262f, 600f, 420f);
                _icon = AddImage(parent, null, Color.white);
                _icon.preserveAspect = true;
                Place(_icon.rectTransform, left + 20f, 278f, 64f, 64f);
                _name = view.AddText(parent, 30, FontStyle.Bold, TextAnchor.MiddleLeft, InkColor, left + 100f, 278f, 480f, 36f);
                _context = view.AddText(parent, 16, FontStyle.Bold, TextAnchor.MiddleLeft, SecondaryColor, left + 100f, 314f, 480f, 24f);
                _dps = view.AddText(parent, 46, FontStyle.Bold, TextAnchor.MiddleLeft, InkColor, left + 24f, 352f, 140f, 60f);
                _dpsLabel = view.AddText(parent, 18, FontStyle.Normal, TextAnchor.MiddleLeft, SecondaryColor, left + 160f, 352f, 300f, 60f);

                for (var index = 0; index < RowCount; index++)
                {
                    _rows[index] = new StatRow(view, parent, left + 8f, 420f + index * 42f, false);
                }
            }

            public void Show(WeaponData weapon, int tier, WeaponStatSheet stats, WeaponStatSheet? compareTo, string context)
            {
                var tone = weapon != null ? CardRarityPalette.Resolve((CardRarity)tier) : DimColor;
                _outline.color = tone;
                _icon.enabled = weapon != null && weapon.Presentation != null;
                _icon.sprite = _icon.enabled ? weapon.Presentation.ResolveIconSprite() : null;
                _name.text = weapon != null ? weapon.DisplayName : LocalizationService.Resolve("Empty slot", "Leerer Platz");
                _context.text = weapon != null ? TierName(tier).ToUpperInvariant() + "  ·  " + context : context;
                _context.color = tone;
                _dps.text = weapon != null ? stats.DamagePerSecond.ToString("0.0") : string.Empty;
                _dpsLabel.text = weapon != null ? LocalizationService.Resolve("damage per second", "Schaden pro Sekunde") : string.Empty;

                for (var index = 0; index < _rows.Length; index++)
                {
                    _rows[index].Show(null, string.Empty, string.Empty, null, 0);
                }

                if (weapon != null)
                {
                    _view.FillRows(_rows, stats, null, compareTo);
                }
            }
        }
    }
}
