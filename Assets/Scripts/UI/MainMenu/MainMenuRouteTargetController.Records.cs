using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.MetaProgression;
using UnityEngine;

namespace Heartforge.UI.MainMenu
{
    // Records > Cards (0.4.4 G11): the two filter rows over the grid and the full-size card. State only;
    // RecordsPanelView draws it.
    public sealed partial class MainMenuRouteTargetController
    {
        private readonly List<RecordsCardEntry> _recordsShown = new List<RecordsCardEntry>();
        private int _recordsRarityFilter = RecordsCardFilter.AllRarities;
        private RecordsCardGroup _recordsGroupFilter;
        private int _recordsFilterRow;
        private bool _recordsCardOpen;

        public IReadOnlyList<RecordsCardEntry> RecordsShownCards => _recordsShown;

        public int RecordsRarityFilter => _recordsRarityFilter;

        public RecordsCardGroup RecordsGroupFilter => _recordsGroupFilter;

        public int RecordsFilterRow => _recordsTab == 1 ? _recordsFilterRow : 0;

        public bool RecordsCardOpen => _recordsCardOpen && _recordsTab == 1 && ActivePanelRoute == MainMenuRoute.Records;

        public bool TrySetRecordsRarityFilter(int rarity)
        {
            if (rarity < RecordsCardFilter.AllRarities || rarity >= RecordsCardFilter.RarityCount || rarity == _recordsRarityFilter)
            {
                return false;
            }

            _recordsRarityFilter = rarity;
            ApplyRecordsFilter();
            return true;
        }

        public bool TrySetRecordsGroupFilter(RecordsCardGroup group)
        {
            if (group < 0 || (int)group >= RecordsCardFilter.GroupCount || group == _recordsGroupFilter)
            {
                return false;
            }

            _recordsGroupFilter = group;
            ApplyRecordsFilter();
            return true;
        }

        public bool TryOpenRecordsCard()
        {
            if (RecordsSelectedCard < 0 || _recordsFilterRow > 0 || _recordsCardOpen)
            {
                return false;
            }

            _recordsCardOpen = true;
            RouteTargetChanged?.Invoke();
            return true;
        }

        public bool TryCloseRecordsCard()
        {
            if (!RecordsCardOpen)
            {
                return false;
            }

            _recordsCardOpen = false;
            RouteTargetChanged?.Invoke();
            return true;
        }

        public bool TryStepRecordsCard(int direction)
        {
            return RecordsCardOpen && TrySelectRecordsCard(_recordsCardIndex + direction);
        }

        public string DescribeMissingCard(CardData card)
        {
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            var text = LocalizationService.Resolve("Not found yet", "Noch nicht gefunden");

            if (definition == null)
            {
                return text;
            }

            var unlock = _metaProgressionService.IsCardUnlocked(card) ? null : definition.FindUnlock(card.RequiredUnlockId);

            if (unlock != null)
            {
                text = LocalizationService.Resolve("Needs an unlock (Progression > Unlocks):\n", "Braucht eine Freischaltung (Fortschritt > Freischaltungen):\n")
                    + unlock.Title + ", " + unlock.Cost + LocalizationService.Resolve(" Alloy", " Legierung");
            }

            if (card.IsClassCard)
            {
                var character = definition.FindCharacter(card.RequiredCharacterId);
                text += "\n" + LocalizationService.Resolve("Offered only to this class: ", "Nur für diese Klasse: ") + (character != null ? character.DisplayName : card.RequiredCharacterId);

                if (character != null && !IsCharacterOptionUnlocked(character))
                {
                    text += "\n" + LocalizationService.Resolve("Unlock the class: ", "Klasse freischalten: ") + character.UnlockHint;
                }
            }

            return card.IsCoopOnly ? text + "\n" + LocalizationService.Resolve("Offered only in co-op runs.", "Gibt es nur in Koop-Runs.") : text;
        }

        // shortcut: no save counts a card's copies, so this counts them in the stored runs (the last 50 and the
        // best); weapon cards are not kept there and read only "Found". Upgrade with a counter in the statistics save.
        public string DescribeFoundCard(CardData card)
        {
            var found = LocalizationService.Resolve("Found", "Gefunden");
            var history = RecordsHistory;

            if (history == null || history.Entries == null)
            {
                return found;
            }

            var copies = 0;

            foreach (var entry in history.Entries)
            {
                for (var index = 0; entry != null && index < entry.CardIds.Count; index++)
                {
                    copies += entry.CardIds[index] == card.CardId ? 1 : 0;
                }
            }

            return copies > 0 ? found + "   ·   ×" + copies + LocalizationService.Resolve(" in your stored runs", " in deinen gespeicherten Runs") : found;
        }

        private void ResetRecordsCardView()
        {
            _recordsRarityFilter = RecordsCardFilter.AllRarities;
            _recordsGroupFilter = RecordsCardGroup.All;
            _recordsFilterRow = 0;
            _recordsCardOpen = false;
        }

        private void FilterRecordsCards()
        {
            _recordsShown.Clear();

            foreach (var entry in _recordsCards)
            {
                if (RecordsCardFilter.Matches(entry, _recordsRarityFilter, _recordsGroupFilter))
                {
                    _recordsShown.Add(entry);
                }
            }
        }

        private void ApplyRecordsFilter()
        {
            FilterRecordsCards();
            _recordsCardIndex = 0;
            _recordsCardOpen = false;
            RouteTargetChanged?.Invoke();
        }

        // Left/Right changes the row's filter, Up/Down moves between rarity, group and the grid. An empty grid
        // has nothing to select, so the stick stays on the rows.
        private bool TryNavigateRecordsFilter(Vector2 navigationInput)
        {
            var row = Mathf.Max(1, _recordsFilterRow);

            if (Mathf.Abs(navigationInput.x) >= 0.5f && Mathf.Abs(navigationInput.x) > Mathf.Abs(navigationInput.y))
            {
                var step = navigationInput.x > 0f ? 1 : -1;
                _recordsFilterRow = row;
                return row == 1 ? TrySetRecordsRarityFilter(_recordsRarityFilter + step) : TrySetRecordsGroupFilter(_recordsGroupFilter + step);
            }

            if (Mathf.Abs(navigationInput.y) < 0.5f)
            {
                return false;
            }

            var target = navigationInput.y > 0f ? 1 : row == 1 ? 2 : 0;
            return (target > 0 || _recordsShown.Count > 0) && FocusRecordsFilterRow(target);
        }

        private bool FocusRecordsFilterRow(int row)
        {
            if (_recordsFilterRow == row)
            {
                return false;
            }

            _recordsFilterRow = row;
            RouteTargetChanged?.Invoke();
            return true;
        }
    }
}
