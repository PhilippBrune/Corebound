using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.MainMenu
{
    // The Records screen's tab strip and card collection grid (playtest 2026-09-29: "an overview
    // of all cards, blurred if not collected, clear if collected once").
    //
    // uGUI has no blur, and a render-texture pass is a lot of machinery for one menu page. A card
    // here is only a frame, an icon and a name, so an uncollected one is drawn as a stack of
    // faint, slightly offset copies of its icon and name over a dimmed frame. That reads as out of
    // focus: the rarity and the shape of the thing are visible, the name is not.
    //
    // Owned by MainMenuRoutePanelPresenter, which decides when Records is showing. Everything the
    // view draws comes from IRecordsViewSource, so keyboard, pad and mouse share one selection.
    public sealed class RecordsPanelView
    {

        private const float TabWidth = 260f;
        private const float CellHeight = 150f;
        private const float FilterRowHeight = 38f;
        private const int FilterFontSize = 19;
        private const float CardAspect = 0.82f;
        private const int GhostCopies = 10;

        private static readonly Color UncollectedFrameTint = new Color(0.42f, 0.45f, 0.5f, 0.55f);
        private static readonly Color GhostTint = new Color(0.82f, 0.86f, 0.9f, 1f);
        private static readonly Color CollectedNameColor = new Color(0.16f, 0.18f, 0.22f, 1f);

        private readonly RectTransform _root;
        private readonly RectTransform _tabsRoot;
        private readonly RectTransform _gridRoot;
        private readonly ScrollRect _gridScroll;
        private readonly RectTransform _filterRoot;
        private readonly MenuKit.Chip[] _rarityChips = new MenuKit.Chip[RecordsCardFilter.RarityCount + 1];
        private readonly MenuKit.Chip[] _groupChips = new MenuKit.Chip[RecordsCardFilter.GroupCount];
        private readonly Text _filterCount;
        private readonly Text _emptyLine;
        private readonly RecordsCardOverlay _overlay;
        private readonly Text[] _tabLabels = new Text[5];
        private readonly Image[] _tabUnderlines = new Image[5];
        private readonly Text _cardDetail;
        private readonly Color _selectedColor;
        private readonly Color _idleColor;
        private readonly List<RectTransform> _cells = new List<RectTransform>();
        private readonly Sprite[] _frames = new Sprite[4];

        private readonly RecordsDashboardView _dashboard;
        private RectTransform _selectionHalo;
        private int _builtCount = -1;
        private int _builtCollected = -1;
        private int _builtRarity;
        private RecordsCardGroup _builtGroup;
        private bool _selectionFromPointer;

        // Open Topics 3.2 (2026-10-01): the first main-menu view on UIThemeData. Its font and its two
        // text colours come from the theme through ProceduralUIBuilder instead of being handed in
        // from the menu skin; the theme's accent and secondary colours are the skin's selected and
        // idle colours to within a few percent, so the page looks the same. The card faces keep
        // their own tints below - those are the card art's colours, not the UI's.
        public RecordsPanelView(RectTransform panel)
        {
            _selectedColor = ProceduralUIBuilder.ResolveAccentColor();
            _idleColor = ProceduralUIBuilder.ResolveSecondaryTextColor();

            _root = new GameObject("RecordsView", typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(panel, false);
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;

            _tabsRoot = new GameObject("Tabs", typeof(RectTransform)).GetComponent<RectTransform>();
            _tabsRoot.SetParent(_root, false);

            for (var index = 0; index < _tabLabels.Length; index++)
            {
                var label = ProceduralUIBuilder.CreateText("Tab" + index, _tabsRoot, 26, FontStyle.Bold, TextAnchor.MiddleCenter, _idleColor);
                var rect = label.rectTransform;
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(TabWidth, 0f);
                rect.anchoredPosition = new Vector2(index * (TabWidth + 16f), 0f);
                _tabLabels[index] = label;

                var underline = ProceduralUIBuilder.CreateImage("TabUnderline" + index, _tabsRoot, null, _selectedColor, Image.Type.Simple);
                underline.raycastTarget = false;
                var underlineRect = underline.rectTransform;
                underlineRect.anchorMin = new Vector2(0f, 0f);
                underlineRect.anchorMax = new Vector2(0f, 0f);
                underlineRect.pivot = new Vector2(0f, 0f);
                underlineRect.sizeDelta = new Vector2(TabWidth, 3f);
                underlineRect.anchoredPosition = new Vector2(index * (TabWidth + 16f), 0f);
                _tabUnderlines[index] = underline;
            }

            _filterRoot = MenuKit.AddGroup(_root, "CardFilters");
            var font = ProceduralUIBuilder.ResolveFont();

            for (var index = 0; index < _rarityChips.Length; index++)
            {
                _rarityChips[index] = new MenuKit.Chip(_filterRoot, font, FilterFontSize);
            }

            for (var index = 0; index < _groupChips.Length; index++)
            {
                _groupChips[index] = new MenuKit.Chip(_filterRoot, font, FilterFontSize);
            }

            _filterCount = MenuKit.AddText(_filterRoot, font, 21, FontStyle.Bold, TextAnchor.MiddleRight, _selectedColor, 0f, 0f, 10f, 10f);

            // Eleven columns by the height of the band made cards 33 units wide once the pool passed a hundred
            // cards, so the grid scrolls and a cell keeps its size.
            var viewport = new GameObject("CardViewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(_root, false);
            _gridRoot = new GameObject("CardGrid", typeof(RectTransform)).GetComponent<RectTransform>();
            _gridRoot.SetParent(viewport, false);
            _gridRoot.anchorMin = new Vector2(0f, 1f);
            _gridRoot.anchorMax = new Vector2(1f, 1f);
            _gridRoot.pivot = new Vector2(0.5f, 1f);
            _gridScroll = viewport.gameObject.AddComponent<ScrollRect>();
            _gridScroll.content = _gridRoot;
            _gridScroll.viewport = viewport;
            _gridScroll.horizontal = false;
            _gridScroll.movementType = ScrollRect.MovementType.Clamped;

            _emptyLine = MenuKit.AddText(_root, font, 24, FontStyle.Normal, TextAnchor.MiddleCenter, _idleColor, 0f, 0f, 10f, 10f);

            _cardDetail = ProceduralUIBuilder.CreateText("CardDetail", _root, 21, FontStyle.Normal, TextAnchor.MiddleLeft, _idleColor);
            _cardDetail.horizontalOverflow = HorizontalWrapMode.Wrap;
            _cardDetail.verticalOverflow = VerticalWrapMode.Overflow;
            _cardDetail.supportRichText = true;

            // The same frames as the reward and shop cards, Rare blue and Legendary amber included.
            for (var rarity = 0; rarity < _frames.Length; rarity++)
            {
                _frames[rarity] = Heartforge.UI.Cards.CardFrameArt.Load((CardRarity)rarity, FrameBorder);
            }

            _dashboard = new RecordsDashboardView(_root);
            _overlay = new RecordsCardOverlay(_root, BuildCard);
            _root.gameObject.SetActive(false);
        }

        // Positions are passed in rather than hard-coded so the presenter keeps the one place
        // where the Records layout is described. Every value is a distance from the panel's top.
        public void Layout(float sideInset, float tabsTop, float tabsBottom, float gridTop, float gridBottom, float detailTop, float detailBottom)
        {
            SetBand(_tabsRoot, sideInset, tabsTop, tabsBottom);
            // The filter rows sit where the other tabs' content starts, the grid under them.
            SetBand(_filterRoot, sideInset, tabsBottom + 8f, tabsBottom + 8f + 2f * FilterRowHeight);
            SetBand(_gridScroll.viewport, sideInset, tabsBottom + 16f + 2f * FilterRowHeight, gridBottom);
            SetBand(_emptyLine.rectTransform, sideInset, gridTop + 60f, gridBottom);
            SetBand(_cardDetail.rectTransform, sideInset, detailTop, detailBottom);
            _dashboard.Layout(sideInset, gridTop, _root.rect.width > 1f ? _root.rect.width - 2f * sideInset : 1800f - 2f * sideInset);
            _builtCount = -1;
        }

        public void Hide()
        {
            if (_root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(false);
            }
        }

        public void Show(IRecordsViewSource source)
        {
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();

            var cards = source.RecordsCards;
            var collected = source.RecordsCollectedCount;
            _tabLabels[0].text = LocalizationService.Resolve("Runs", "Runs");
            var questCards = 0;

            for (var index = 0; index < cards.Count; index++)
            {
                questCards += cards[index].Card.CountsForCollection ? 1 : 0;
            }

            _tabLabels[1].text = LocalizationService.Resolve("Cards  ", "Karten  ") + collected + " / " + questCards;
            _tabLabels[2].text = LocalizationService.Resolve("Core Logs  ", "Kern-Logs  ") + source.RecordsLogUnlockedCount + " / " + source.RecordsLogCount;
            _tabLabels[3].text = LocalizationService.Resolve("Credits", "Credits");
            _tabLabels[4].text = "Endless";

            for (var index = 0; index < _tabLabels.Length; index++)
            {
                var active = index == source.RecordsTab;
                _tabLabels[index].color = active ? _selectedColor : _idleColor;
                _tabUnderlines[index].gameObject.SetActive(active);
            }

            var showCards = source.RecordsTab == 1;
            var showLogs = source.RecordsTab == 2;

            if (source.RecordsTab == 0)
            {
                _dashboard.Show(source);
            }
            else if (source.RecordsTab == 4)
            {
                _dashboard.ShowEndless(source);
            }
            else
            {
                _dashboard.Hide();
            }

            _gridScroll.gameObject.SetActive(showCards);
            _filterRoot.gameObject.SetActive(showCards);
            _emptyLine.gameObject.SetActive(showCards && source.RecordsShownCards.Count == 0);
            _overlay.Show(source);
            _cardDetail.gameObject.SetActive((showCards && !source.RecordsCardOpen) || showLogs);

            if (showLogs)
            {
                _cardDetail.text = source.RecordsSelectedLogText;
                return;
            }

            if (!showCards)
            {
                return;
            }

            var shown = source.RecordsShownCards;

            if (_builtCount != cards.Count || _builtCollected != collected || _builtRarity != source.RecordsRarityFilter || _builtGroup != source.RecordsGroupFilter)
            {
                RebuildGrid(shown);
                _gridRoot.anchoredPosition = Vector2.zero;
                _builtCount = cards.Count;
                _builtCollected = collected;
                _builtRarity = source.RecordsRarityFilter;
                _builtGroup = source.RecordsGroupFilter;
            }

            ShowFilters(source, shown);
            var selected = source.RecordsSelectedCard;
            PlaceHalo(source.RecordsFilterRow > 0 ? -1 : selected);
            _cardDetail.text = DescribeSelected(cards, shown, selected);

            // The outline, not the card, so its edge is not cut off. Not for the mouse: the grid would slide away
            // under the pointer.
            if (selected >= 0 && !_selectionFromPointer)
            {
                UIScrollUtility.ScrollToShow(_gridScroll, _selectionHalo);
            }
        }

        // The row the stick is on shows the arrows that change it.
        private void ShowFilters(IRecordsViewSource source, IReadOnlyList<RecordsCardEntry> shown)
        {
            var left = 0f;

            for (var index = 0; index < _rarityChips.Length; index++)
            {
                var rarity = index + RecordsCardFilter.AllRarities;
                left = ShowChip(_rarityChips[index], RecordsCardFilter.RarityLabel(rarity), rarity == source.RecordsRarityFilter, source.RecordsFilterRow == 1, left, 0f);
            }

            left = 0f;

            for (var index = 0; index < _groupChips.Length; index++)
            {
                var group = (RecordsCardGroup)index;
                left = ShowChip(_groupChips[index], RecordsCardFilter.GroupLabel(group), group == source.RecordsGroupFilter, source.RecordsFilterRow == 2, left, FilterRowHeight);
            }

            var found = 0;

            for (var index = 0; index < shown.Count; index++)
            {
                found += shown[index].Collected ? 1 : 0;
            }

            MenuKit.Place(_filterCount.rectTransform, _filterRoot.rect.width - 420f, 0f, 420f, FilterRowHeight - 4f);
            _filterCount.text = found + " / " + shown.Count + LocalizationService.Resolve(" found", " gefunden");
            _emptyLine.text = source.RecordsGroupFilter == RecordsCardGroup.Missing
                ? LocalizationService.Resolve("You have found every card here.", "Hier hast du jede Karte gefunden.")
                : LocalizationService.Resolve("No card matches both filters.", "Keine Karte passt zu beiden Filtern.");
        }

        private float ShowChip(MenuKit.Chip chip, string label, bool active, bool focused, float left, float top)
        {
            return chip.Show(active && focused ? "◄ " + label + " ►" : label, active ? _selectedColor : _idleColor, left, top) + 8f;
        }

        // The wheel, on every frame: HandlePointer only runs when the mouse moved or clicked.
        public void HandleWheel(float scroll, Vector2 pointer)
        {
            if (!_overlay.IsVisible && MenuKit.Contains(_gridScroll.viewport, pointer))
            {
                UIScrollUtility.ScrollBy(_gridScroll, UIScrollUtility.WheelToPixels(scroll));
            }
        }

        // Tabs and cards answer the mouse directly: the menu canvas has no raycaster on this
        // panel, the same reason the route panel hit-tests its own rows.
        public bool HandlePointer(IRecordsViewSource source, Vector2 pointer, bool moved, bool clicked)
        {
            if (!_root.gameObject.activeInHierarchy)
            {
                return false;
            }

            // The full-size card takes every click: its arrows step, anywhere else closes it.
            if (_overlay.IsVisible)
            {
                if (clicked)
                {
                    _overlay.HandleClick(source, pointer);
                }

                return true;
            }

            if (clicked)
            {
                for (var index = 0; index < _tabLabels.Length; index++)
                {
                    if (RectTransformUtility.RectangleContainsScreenPoint(_tabLabels[index].rectTransform, pointer, null))
                    {
                        source.TrySelectRecordsTab(index);
                        return true;
                    }
                }

                var view = source.RecordsTab == 4 ? _dashboard.HitEndlessView(pointer) : -1;

                if (view >= 0)
                {
                    source.TrySelectRecordsEndlessView(view);
                    return true;
                }
            }

            if (source.RecordsTab != 1 || (!moved && !clicked))
            {
                return false;
            }

            for (var index = 0; clicked && index < _rarityChips.Length; index++)
            {
                if (_rarityChips[index].Contains(pointer))
                {
                    source.TrySetRecordsRarityFilter(index + RecordsCardFilter.AllRarities);
                    return true;
                }
            }

            for (var index = 0; clicked && index < _groupChips.Length; index++)
            {
                if (_groupChips[index].Contains(pointer))
                {
                    source.TrySetRecordsGroupFilter((RecordsCardGroup)index);
                    return true;
                }
            }

            // Cards scrolled out of the band are still laid out.
            if (!MenuKit.Contains(_gridScroll.viewport, pointer))
            {
                return false;
            }

            for (var index = 0; index < _cells.Count; index++)
            {
                if (_cells[index] != null && RectTransformUtility.RectangleContainsScreenPoint(_cells[index], pointer, null))
                {
                    _selectionFromPointer = true;
                    source.TrySelectRecordsCard(index);

                    if (clicked)
                    {
                        source.TryOpenRecordsCard();
                    }

                    _selectionFromPointer = false;
                    return true;
                }
            }

            return false;
        }

        private void RebuildGrid(IReadOnlyList<RecordsCardEntry> cards)
        {
            for (var index = _gridRoot.childCount - 1; index >= 0; index--)
            {
                // Rename, deactivate and detach before Destroy: ProceduralUIFactory reuses a child
                // it finds by name, and Destroy is deferred to the end of the frame.
                var child = _gridRoot.GetChild(index);
                child.name += "_Discarded";
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }

            _cells.Clear();
            _selectionHalo = null;

            var columns = MainMenuRouteTargetController.RecordsCardColumns;
            var lastSlot = cards.Count > 0 ? MainMenuRouteTargetController.RecordsSlotOf(cards, cards.Count - 1) : 0;
            var rows = Mathf.Max(1, lastSlot / columns + 1);
            var cellWidth = _gridScroll.viewport.rect.width / columns;
            var cellHeight = CellHeight;
            _gridRoot.sizeDelta = new Vector2(0f, rows * cellHeight);
            var cardHeight = Mathf.Min(cellHeight - 8f, (cellWidth - 10f) / CardAspect);
            var cardSize = new Vector2(cardHeight * CardAspect, cardHeight);

            // An outline, not a fill: an uncollected card is translucent, and a solid highlight
            // behind it turned the selected card into a yellow block.
            _selectionHalo = new GameObject("SelectionHalo", typeof(RectTransform)).GetComponent<RectTransform>();
            _selectionHalo.SetParent(_gridRoot, false);
            _selectionHalo.sizeDelta = cardSize + new Vector2(10f, 10f);
            SetTopLeft(_selectionHalo);
            AddHaloEdge("Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero);
            AddHaloEdge("Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f));
            AddHaloEdge("Left", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(3f, 0f));
            AddHaloEdge("Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-3f, 0f), Vector2.zero);

            for (var index = 0; index < cards.Count; index++)
            {
                var slot = MainMenuRouteTargetController.RecordsSlotOf(cards, index);
                var column = slot % columns;
                var row = slot / columns;
                var cell = new GameObject("Card" + index, typeof(RectTransform)).GetComponent<RectTransform>();
                cell.SetParent(_gridRoot, false);
                SetTopLeft(cell);
                cell.sizeDelta = cardSize;
                cell.anchoredPosition = new Vector2(
                    column * cellWidth + (cellWidth - cardSize.x) * 0.5f,
                    -(row * cellHeight + (cellHeight - cardSize.y) * 0.5f));
                BuildCard(cell, cards[index], cardSize);
                _cells.Add(cell);
            }
        }

        private void AddHaloEdge(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var edge = ProceduralUIBuilder.CreateImage(name, _selectionHalo, null, _selectedColor, Image.Type.Simple);
            edge.raycastTarget = false;
            var rect = edge.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private void BuildCard(RectTransform cell, RecordsCardEntry entry, Vector2 size)
        {
            var card = entry.Card;
            var frame = ProceduralUIBuilder.CreateImage("Frame", cell, _frames[Mathf.Clamp((int)card.Rarity, 0, 3)],
                entry.Collected ? Color.white : UncollectedFrameTint, Image.Type.Sliced);
            frame.raycastTarget = false;
            // The frame's 27 px border was sized for a 282 px reward card; at a fifth of that size
            // it would swallow the card.
            frame.pixelsPerUnitMultiplier = 3.2f;
            Stretch(frame.rectTransform, Vector2.zero, Vector2.zero);

            var icon = ResolveIcon(card);
            var iconSize = size.x * 0.52f;
            var iconCentre = new Vector2(0f, size.y * 0.1f);
            var nameBand = new Vector2(size.x - 14f, size.y * 0.36f);
            var nameCentre = new Vector2(0f, -size.y * 0.26f);

            if (entry.Collected)
            {
                AddIcon(cell, "Icon", icon, iconCentre, iconSize, Color.white);
                // Dark ink on the frame's cream panel, as on the reward cards.
                AddName(cell, "Name", card.DisplayName, nameCentre, nameBand, CollectedNameColor, FontStyle.Bold);
                return;
            }

            for (var copy = 0; copy < GhostCopies; copy++)
            {
                var angle = copy * Mathf.PI * 2f / GhostCopies;
                var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                AddIcon(cell, "IconGhost" + copy, icon, iconCentre + offset * 4.5f, iconSize, new Color(GhostTint.r, GhostTint.g, GhostTint.b, 0.13f));
                AddName(cell, "NameGhost" + copy, card.DisplayName, nameCentre + offset * 3f, nameBand,
                    new Color(GhostTint.r, GhostTint.g, GhostTint.b, 0.16f), FontStyle.Bold);
            }
        }

        private void AddIcon(RectTransform cell, string name, Sprite sprite, Vector2 centre, float size, Color color)
        {
            if (sprite == null)
            {
                return;
            }

            var image = ProceduralUIBuilder.CreateImage(name, cell, sprite, color, Image.Type.Simple);
            image.preserveAspect = true;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = centre;
        }

        private void AddName(RectTransform cell, string name, string text, Vector2 centre, Vector2 band, Color color, FontStyle style)
        {
            var label = ProceduralUIBuilder.CreateText(name, cell, 15, style, TextAnchor.MiddleCenter, color);
            label.text = text;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 15;
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = band;
            rect.anchoredPosition = centre;
        }

        private void PlaceHalo(int selected)
        {
            if (_selectionHalo == null)
            {
                return;
            }

            var visible = selected >= 0 && selected < _cells.Count;
            _selectionHalo.gameObject.SetActive(visible);

            if (!visible)
            {
                return;
            }

            _selectionHalo.anchoredPosition = _cells[selected].anchoredPosition + new Vector2(-5f, 5f);
            // On top: it is only an outline, so it hides nothing of the card.
            _selectionHalo.SetAsLastSibling();
        }

        private static string DescribeSelected(IReadOnlyList<RecordsCardEntry> cards, IReadOnlyList<RecordsCardEntry> shown, int selected)
        {
            if (selected < 0 || selected >= shown.Count)
            {
                return string.Empty;
            }

            var entry = shown[selected];
            var rarity = Heartforge.UI.Cards.CardFacePresentation.RarityLabel(entry.Card.Rarity);

            // A co-op card is out of the collection quest too: solo it is never offered.
            if (entry.Card.IsCoopOnly)
            {
                rarity = LocalizationService.Resolve("Co-op card", "Koop-Karte") + "   ·   " + rarity;
            }

            // A class card says whose it is, and counts apart from the collection quest.
            if (entry.Card.IsClassCard)
            {
                var classCards = 0;
                var classCollected = 0;

                for (var index = 0; index < cards.Count; index++)
                {
                    if (cards[index].Card.IsClassCard)
                    {
                        classCards++;
                        classCollected += cards[index].Collected ? 1 : 0;
                    }
                }

                var service = Object.FindFirstObjectByType<Heartforge.MetaProgression.MetaProgressionService>();
                var character = service != null && service.DefinitionData != null ? service.DefinitionData.FindCharacter(entry.Card.RequiredCharacterId) : null;
                var owner = character != null && character.CharacterId == entry.Card.RequiredCharacterId ? character.DisplayName : entry.Card.RequiredCharacterId;
                rarity = LocalizationService.Resolve("Class card - ", "Klassenkarte - ") + owner + "   ·   " + rarity
                    + "   ·   " + LocalizationService.Resolve("class cards ", "Klassenkarten ") + classCollected + " / " + classCards;
            }

            if (!entry.Collected)
            {
                return rarity + "   ·   " + LocalizationService.Resolve(
                    "Not collected yet - take it from a reward or the shop once to reveal it.",
                    "Noch nicht gesammelt - einmal aus einer Belohnung oder dem Shop nehmen, um sie aufzudecken.");
            }

            var numbers = CardEffectDescriber.Describe(entry.Card);
            var description = entry.Card.Description;
            var body = string.IsNullOrWhiteSpace(description) ? numbers
                : string.IsNullOrWhiteSpace(numbers) ? description
                : description + "   " + numbers;
            return "<b>" + entry.Card.DisplayName + "</b>   ·   " + rarity + "   ·   " + body;
        }

        // A weapon card shows its weapon, as on the reward screen; any other card its first tag.
        private static Sprite ResolveIcon(CardData card)
        {
            if (card.IsWeaponCard && card.GrantedWeapon != null && card.GrantedWeapon.Presentation != null)
            {
                var weaponIcon = card.GrantedWeapon.Presentation.ResolveIconSprite();

                if (weaponIcon != null)
                {
                    return weaponIcon;
                }
            }

            var tags = card.Tags;
            return tags != null && tags.Length > 0 ? CardTagIconAtlas.ResolveIcon(tags[0]) : null;
        }

        // The reward screen's former slice border, which this grid was tuned with.
        private static readonly Vector4 FrameBorder = new Vector4(27f, 27f, 27f, 27f);

        private static void SetBand(RectTransform rect, float sideInset, float top, float bottom)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(sideInset, -bottom);
            rect.offsetMax = new Vector2(-sideInset, -top);
        }

        private static void SetTopLeft(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
        }

        private static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
