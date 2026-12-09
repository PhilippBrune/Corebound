using System.Collections.Generic;
using Heartforge.SaveSystem;
using Heartforge.UI;

namespace Heartforge.MetaProgression
{
    // Slice 17 P11 (owner decision R3, 2026-12-08): one line under the run summary's XP bar, and only
    // when something is reachable right now - an Unlock the player can buy, unspent Skill Points, or a
    // quest at 75 % or more. Reads the save, because MetaProgressionService only lives in MainMenu.
    // shortcut: Alloy upgrades are not considered (whether a weapon is unlocked lives in the Progression
    // controller), add them if the owner wants the line to point at upgrades too.
    public static class NextGoalRules
    {
        public readonly struct UnlockOption
        {
            public UnlockOption(string title, int cost, bool owned, bool requirementMet)
            {
                Title = title;
                Cost = cost;
                Owned = owned;
                RequirementMet = requirementMet;
            }

            public string Title { get; }
            public int Cost { get; }
            public bool Owned { get; }
            public bool RequirementMet { get; }
        }

        public readonly struct QuestOption
        {
            public QuestOption(string title, int progress, int target)
            {
                Title = title;
                Progress = progress;
                Target = target;
            }

            public string Title { get; }
            public int Progress { get; }
            public int Target { get; }
        }

        public static string Resolve(MetaProgressionSaveData save, MetaProgressionDefinitionData definition, ICollection<string> collectedCardIds)
        {
            if (save == null || definition == null)
            {
                return null;
            }

            var unlocks = new List<UnlockOption>();

            for (var index = 0; definition.Unlocks != null && index < definition.Unlocks.Length; index++)
            {
                var unlock = definition.Unlocks[index];

                if (unlock != null && !string.IsNullOrEmpty(unlock.UnlockId))
                {
                    unlocks.Add(new UnlockOption(unlock.Title, unlock.Cost, save.HasPurchased(unlock.UnlockId),
                        string.IsNullOrEmpty(unlock.RequiresUnlockId) || save.HasPurchased(unlock.RequiresUnlockId)));
                }
            }

            var quests = new List<QuestOption>();
            var catalog = QuestLedger.BuildCatalog(definition);

            for (var index = 0; index < catalog.Count; index++)
            {
                var quest = catalog[index];

                if (save.IsQuestCompleted(QuestLedger.QuestOwnerId, quest.QuestId))
                {
                    continue;
                }

                // Mastery's catalogue target is 1; its real one is the number of upgrade ranks.
                var target = quest.Group == QuestGroup.WeaponMastery ? QuestLedger.ResolveMasteryTarget(definition, quest) : quest.Target;
                quests.Add(new QuestOption(quest.Title, QuestLedger.ResolveProgress(save, definition, quest, collectedCardIds), target));
            }

            return Pick(save.AlloyBalance, save.SkillPointsAvailable, unlocks, quests);
        }

        // Order: the cheapest Unlock that can be bought now, else unspent Skill Points, else the quest
        // nearest to done at 75 % or more. Ties keep the first in data order.
        public static string Pick(int alloy, int skillPoints, IReadOnlyList<UnlockOption> unlocks, IReadOnlyList<QuestOption> quests)
        {
            var cheapest = -1;

            for (var index = 0; unlocks != null && index < unlocks.Count; index++)
            {
                var unlock = unlocks[index];

                if (!unlock.Owned && unlock.RequirementMet && unlock.Cost <= alloy && (cheapest < 0 || unlock.Cost < unlocks[cheapest].Cost))
                {
                    cheapest = index;
                }
            }

            if (cheapest >= 0)
            {
                var unlock = unlocks[cheapest];
                return LocalizationService.Resolve(
                    "Next: " + unlock.Title + "  ·  " + unlock.Cost + " Alloy, ready to buy",
                    "Als Nächstes: " + unlock.Title + "  ·  " + unlock.Cost + " Legierung, jetzt kaufbar");
            }

            if (skillPoints > 0)
            {
                return LocalizationService.Resolve(
                    "Next: spend " + skillPoints + (skillPoints == 1 ? " Skill Point" : " Skill Points"),
                    "Als Nächstes: " + skillPoints + (skillPoints == 1 ? " Skillpunkt" : " Skillpunkte") + " vergeben");
            }

            var nearest = -1;

            for (var index = 0; quests != null && index < quests.Count; index++)
            {
                var quest = quests[index];

                // Integer form of progress / target >= 0.75, so 74 / 100 never rounds up.
                if (quest.Target > 0 && quest.Progress < quest.Target && quest.Progress * 4 >= quest.Target * 3
                    && (nearest < 0 || (long)quest.Progress * quests[nearest].Target > (long)quests[nearest].Progress * quest.Target))
                {
                    nearest = index;
                }
            }

            if (nearest < 0)
            {
                return null;
            }

            var best = quests[nearest];
            return LocalizationService.Resolve("Next quest: ", "Nächste Quest: ") + best.Title + "  ·  " + best.Progress + " / " + best.Target;
        }
    }
}
