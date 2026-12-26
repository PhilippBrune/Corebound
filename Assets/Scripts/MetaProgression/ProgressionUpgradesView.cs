using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.MetaProgression
{
    // The Upgrades tab (0.4.4 G10, owner: "Liste + Details"): every weapon and tower in one list, the chosen
    // item's tracks beside it, the presenter's details column on the right. Row heights share the space there
    // is, so nothing scrolls. Draws the controller's rows; HitRow gives the row under the pointer.
    public sealed class ProgressionUpgradesView
    {
        private const float ListWidth = 410f;
        private const float ColumnGap = 22f;
        private const float HeadingHeight = 26f;
        private const float MaxItemHeight = 42f;
        private const float MaxTrackHeight = 74f;

        private static readonly Color SelectedPlate = new Color(0.32f, 0.22f, 0.07f, 0.95f);

        private readonly RectTransform _root;
        private readonly Font _font;
        private readonly List<ItemRow> _items = new List<ItemRow>();
        private readonly List<TrackRow> _tracks = new List<TrackRow>();
        private readonly Text _towerHeading;

        private sealed class ItemRow
        {
            public Image Plate;
            public Image Outline;
            public Image Icon;
            public Image Mark;
            public Text Name;
            public Text Ranks;
            public Object IconOf;
            public int Row;
        }

        private sealed class TrackRow
        {
            public Image Plate;
            public Image Outline;
            public Image Icon;
            public Text Name;
            public Text Values;
            public Text Pips;
            public Text Price;
            public int Row;
        }

        public ProgressionUpgradesView(RectTransform panel, Font font, Vector2 offsetMin, Vector2 offsetMax)
        {
            _font = font;
            _root = MenuKit.AddGroup(panel, "UpgradesView");
            _root.offsetMin = offsetMin;
            _root.offsetMax = offsetMax;
            _towerHeading = MenuKit.AddText(_root, font, 17, FontStyle.Bold, TextAnchor.LowerLeft, MenuKit.Accent, 0f, 0f, ListWidth, HeadingHeight);
            _root.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            _root.gameObject.SetActive(visible);
        }

        public void Refresh(MetaProgressionRouteTargetController controller)
        {
            var items = controller.UpgradeItems;
            var selected = controller.SelectedUpgradeItem;
            var inTracks = controller.IsUpgradeTrackSelected;
            var area = _root.rect;
            var itemHeight = Mathf.Min(MaxItemHeight, (area.height - HeadingHeight) / Mathf.Max(1, items.Count));
            var top = 0f;
            _towerHeading.gameObject.SetActive(false);

            for (var index = 0; index < items.Count; index++)
            {
                if (items[index].Tower != null && !_towerHeading.gameObject.activeSelf)
                {
                    _towerHeading.gameObject.SetActive(true);
                    _towerHeading.text = LocalizationService.Resolve("Towers", "Türme");
                    MenuKit.Place(_towerHeading.rectTransform, 10f, top, ListWidth, HeadingHeight - 3f);
                    top += HeadingHeight;
                }

                ShowItem(EnsureItem(index), items[index], index == selected, index == selected && !inTracks, top, itemHeight);
                top += itemHeight;
            }

            for (var index = items.Count; index < _items.Count; index++)
            {
                Hide(_items[index].Plate, _items[index].Outline);
                _items[index].Row = -1;
            }

            var trackCount = selected >= 0 ? items[selected].TrackCount : 0;
            var trackHeight = Mathf.Min(MaxTrackHeight, area.height / Mathf.Max(1, trackCount));

            for (var index = 0; index < trackCount; index++)
            {
                var row = items[selected].Row + 1 + index;
                ShowTrack(EnsureTrack(index), controller.DetailAt(row), controller.Rows[row], row, index * trackHeight, area.width - ListWidth - ColumnGap, trackHeight);
            }

            for (var index = trackCount; index < _tracks.Count; index++)
            {
                Hide(_tracks[index].Plate, _tracks[index].Outline);
                _tracks[index].Row = -1;
            }
        }

        public int HitRow(Vector2 pointer)
        {
            foreach (var item in _items)
            {
                if (item.Row >= 0 && MenuKit.Contains(item.Plate.rectTransform, pointer))
                {
                    return item.Row;
                }
            }

            foreach (var track in _tracks)
            {
                if (track.Row >= 0 && MenuKit.Contains(track.Plate.rectTransform, pointer))
                {
                    return track.Row;
                }
            }

            return -1;
        }

        private static void ShowItem(ItemRow view, ProgressionUpgradeItem item, bool open, bool focused, float top, float height)
        {
            var inner = height - 3f;
            view.Row = item.Row;
            PlacePlate(view.Plate, view.Outline, open, focused, 0f, top, ListWidth, inner);
            Object source = item.Weapon != null ? item.Weapon : (Object)item.Tower;

            if (view.IconOf != source)
            {
                view.IconOf = source;
                view.Icon.sprite = item.Weapon != null
                    ? (item.Weapon.Presentation != null ? item.Weapon.Presentation.ResolveIconSprite() : null)
                    : Heartforge.Gameplay.Towers.TowerRuntimeController.ResolveSprite(item.Tower);
            }

            view.Icon.enabled = view.Icon.sprite != null;
            view.Icon.color = item.Unlocked ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            MenuKit.Place(view.Icon.rectTransform, 8f, 1f, inner - 2f, inner - 2f);
            MenuKit.Place(view.Name.rectTransform, 48f, 0f, 230f, inner);
            view.Name.text = item.Name;
            view.Name.color = !item.Unlocked ? MenuKit.Dim : open ? MenuKit.Accent : MenuKit.Ink;
            view.Mark.enabled = item.Buyable > 0;
            MenuKit.Place(view.Mark.rectTransform, 286f, inner * 0.5f - 6f, 12f, 12f);
            MenuKit.Place(view.Ranks.rectTransform, 300f, 0f, ListWidth - 312f, inner);
            view.Ranks.text = item.Unlocked ? item.Bought + "/" + item.Total : LocalizationService.Resolve("Locked", "Gesperrt");
            view.Ranks.color = !item.Unlocked ? MenuKit.Dim : item.Bought >= item.Total ? MenuKit.Better : MenuKit.Secondary;
        }

        private static void ShowTrack(TrackRow view, ProgressionDetail detail, MetaProgressionRouteTargetController.DisplayRow row, int rowIndex, float top, float width, float height)
        {
            var inner = height - 6f;
            view.Row = rowIndex;
            PlacePlate(view.Plate, view.Outline, row.IsSelected, row.IsSelected, ListWidth + ColumnGap, top, width, inner);
            view.Icon.sprite = CardStatIconAtlas.Resolve(detail.Stat);
            view.Icon.enabled = view.Icon.sprite != null;
            MenuKit.Place(view.Icon.rectTransform, 12f, inner * 0.5f - 18f, 36f, 36f);

            var atMax = detail.Rank >= detail.MaxRank;
            var locked = row.State == MetaProgressionRouteTargetController.RowState.Locked;
            MenuKit.Place(view.Name.rectTransform, 60f, inner * 0.5f - 27f, 230f, 28f);
            view.Name.text = detail.EffectLabel;
            view.Name.color = locked ? MenuKit.Dim : row.IsSelected ? MenuKit.Accent : MenuKit.Ink;
            MenuKit.Place(view.Values.rectTransform, 60f, inner * 0.5f + 1f, 230f, 24f);
            view.Values.text = atMax ? detail.Now : detail.Now + " → " + detail.Next;
            MenuKit.Place(view.Pips.rectTransform, 296f, 0f, width - 416f, inner);
            view.Pips.text = MetaProgressionRouteTargetController.BuildPips(detail.Rank, detail.MaxRank);
            MenuKit.Place(view.Price.rectTransform, width - 116f, 0f, 102f, inner);
            view.Price.text = atMax ? "Max" : locked ? LocalizationService.Resolve("Locked", "Gesperrt") : detail.Cost.ToString();
            view.Price.color = atMax ? MenuKit.Secondary : locked ? MenuKit.Dim : detail.IsAffordable ? MenuKit.Better : MenuKit.Worse;
        }

        private static void PlacePlate(Image plate, Image outline, bool lit, bool focused, float left, float top, float width, float height)
        {
            plate.gameObject.SetActive(true);
            outline.gameObject.SetActive(true);
            plate.color = lit ? SelectedPlate : MenuKit.WellColor;
            outline.color = focused ? MenuKit.Accent : MenuKit.WithAlpha(MenuKit.EdgeColor, 0.55f);
            MenuKit.Place(plate.rectTransform, left, top, width, height);
            MenuKit.Place(outline.rectTransform, left, top, width, height);
        }

        private static void Hide(Image plate, Image outline)
        {
            plate.gameObject.SetActive(false);
            outline.gameObject.SetActive(false);
        }

        private ItemRow EnsureItem(int index)
        {
            while (_items.Count <= index)
            {
                var row = new ItemRow { Outline = MenuKit.AddWell(_root, 0f, 0f, 10f, 10f, out var plate), Plate = plate };
                row.Icon = AddIcon(plate.rectTransform);
                row.Mark = MenuKit.AddImage(plate.rectTransform, CardFaceSprites.Disc, MenuKit.Better);
                row.Name = AddFittedText(plate.rectTransform, 21, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink);
                row.Ranks = AddFittedText(plate.rectTransform, 19, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Secondary);
                _items.Add(row);
            }

            return _items[index];
        }

        private TrackRow EnsureTrack(int index)
        {
            while (_tracks.Count <= index)
            {
                var row = new TrackRow { Outline = MenuKit.AddWell(_root, 0f, 0f, 10f, 10f, out var plate), Plate = plate };
                row.Icon = AddIcon(plate.rectTransform);
                row.Name = AddFittedText(plate.rectTransform, 22, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink);
                row.Values = AddFittedText(plate.rectTransform, 19, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary);
                // Fits ten full-width squares.
                row.Pips = MenuKit.AddText(plate.rectTransform, _font, 18, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white, 0f, 0f, 10f, 10f);
                row.Price = AddFittedText(plate.rectTransform, 20, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Better);
                _tracks.Add(row);
            }

            return _tracks[index];
        }

        private static Image AddIcon(RectTransform parent)
        {
            var icon = MenuKit.AddImage(parent, null, Color.white);
            icon.preserveAspect = true;
            return icon;
        }

        // A long German name shrinks a little instead of running into the next column.
        private Text AddFittedText(RectTransform parent, int size, FontStyle style, TextAnchor anchor, Color color)
        {
            var text = MenuKit.AddText(parent, _font, size, style, anchor, color, 0f, 0f, 10f, 10f);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 15;
            text.resizeTextMaxSize = size;
            return text;
        }
    }
}
