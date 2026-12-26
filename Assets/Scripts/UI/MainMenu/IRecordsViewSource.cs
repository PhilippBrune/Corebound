using System.Collections.Generic;
using Heartforge.Gameplay.Cards;

namespace Heartforge.UI.MainMenu
{
    public readonly struct RecordsCardEntry
    {
        public RecordsCardEntry(CardData card, bool collected)
        {
            Card = card;
            Collected = collected;
        }

        public CardData Card { get; }

        public bool Collected { get; }
    }

    // What the route panel needs to draw the Records screen's two tabs. Separate from
    // IMainMenuRouteTargetController so the other panels do not grow a Records vocabulary.
    public interface IRecordsViewSource
    {
        MainMenuRoute? ActivePanelRoute { get; }

        // 0 = runs, 1 = cards, 2 = Core Logs, 3 = credits (STORY_2026-09-30), 4 = Endless.
        int RecordsTab { get; }

        // The Endless tab's table: 0 = your runs, 1 = Steam global, 2 = Steam friends.
        int RecordsEndlessView { get; }

        bool TrySelectRecordsEndlessView(int view);

        int RecordsLogCount { get; }

        int RecordsLogUnlockedCount { get; }

        // The selected Core Log's text, shown under the list; empty unless the Logs tab shows.
        string RecordsSelectedLogText { get; }

        // Every card of the pool; the tab's counter reads it whatever the filter.
        IReadOnlyList<RecordsCardEntry> RecordsCards { get; }

        // The cards the two filter rows let through: what the grid shows and the selection walks.
        IReadOnlyList<RecordsCardEntry> RecordsShownCards { get; }

        // RecordsCardFilter.AllRarities, or a CardRarity.
        int RecordsRarityFilter { get; }

        RecordsCardGroup RecordsGroupFilter { get; }

        // Which filter row the stick is on: 0 none (the grid), 1 rarity, 2 group.
        int RecordsFilterRow { get; }

        bool TrySetRecordsRarityFilter(int rarity);

        bool TrySetRecordsGroupFilter(RecordsCardGroup group);

        // The full-size card over the grid.
        bool RecordsCardOpen { get; }

        bool TryOpenRecordsCard();

        bool TryCloseRecordsCard();

        bool TryStepRecordsCard(int direction);

        // How to find a card not collected yet, and how often the stored runs held one that is.
        string DescribeMissingCard(CardData card);

        string DescribeFoundCard(CardData card);

        int RecordsCollectedCount { get; }

        // Into RecordsShownCards; -1 unless the Cards tab is showing cards.
        int RecordsSelectedCard { get; }

        // The Runs tab's dashboard (MAIN_MENU_2026-10-26 P6-1).
        Heartforge.SaveSystem.StatisticsSaveData RecordsStatistics { get; }

        Heartforge.SaveSystem.RunHistorySaveData RecordsHistory { get; }

        Heartforge.Gameplay.Weapons.WeaponData FindWeapon(string weaponId);

        bool TrySelectRecordsTab(int tab);

        bool TrySelectRecordsCard(int index);
    }
}
