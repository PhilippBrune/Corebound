using System.Collections.Generic;
using Heartforge.SaveSystem;
using Heartforge.Story;
using Heartforge.UI;

namespace Heartforge.MetaProgression
{
    // Playtest 2026-11-18 (Q11, Q22): what a run unlocked, for the "New this run" row of its summary.
    // Quests, achievements, first-time cards and discovered weapons arrive as events; classes, Core
    // Logs and the second weapon slot are computed rules, so they are compared with a snapshot taken
    // when the run's scene starts.
    // shortcut: a Continue takes a new snapshot, so news from before the save is not listed - keep
    // the list in RunSaveData if players miss it.
    public static class RunNews
    {
        private static readonly List<string> Weapons = new List<string>();
        private static readonly List<string> Achievements = new List<string>();
        private static readonly List<string> Quests = new List<string>();
        private static readonly HashSet<string> ClassesAtStart = new HashSet<string>();
        private static readonly HashSet<string> LogsAtStart = new HashSet<string>();
        private static bool _hasSnapshot;
        private static bool _slotAtStart;
        private static int _newCards;

        static RunNews()
        {
            QuestLedger.QuestCompleted += quest => Quests.Add(quest.Title + "  " + quest.RewardLabel);
            AchievementLedger.Earned += apiName => Achievements.Add(AchievementNames.Resolve(apiName));
            Heartforge.Gameplay.Cards.CardService.CardCollectedFirstTime += _ => _newCards++;
        }

        public static void Begin(MetaProgressionSaveData save, StatisticsSaveData statistics, MetaProgressionDefinitionData definition)
        {
            Weapons.Clear();
            Achievements.Clear();
            Quests.Clear();
            _newCards = 0;
            _hasSnapshot = save != null && definition != null;
            _slotAtStart = save != null && save.HasClearedAnyStage;
            CollectUnlocked(save, statistics, definition, ClassesAtStart, LogsAtStart);
        }

        public static void NoteWeaponDiscovered(string weaponName)
        {
            Weapons.Add(weaponName);
        }

        // In the order of the decision: classes, weapons, the slot, cards, Core Logs, achievements,
        // quests with their reward.
        public static List<(string Label, bool IsQuest)> Collect(MetaProgressionSaveData save, StatisticsSaveData statistics, MetaProgressionDefinitionData definition)
        {
            var result = new List<(string, bool)>();
            var classesNow = new HashSet<string>();
            var logsNow = new HashSet<string>();
            var compare = _hasSnapshot && save != null && definition != null;

            if (compare)
            {
                CollectUnlocked(save, statistics, definition, classesNow, logsNow);

                for (var index = 0; definition.Characters != null && index < definition.Characters.Length; index++)
                {
                    var character = definition.Characters[index];

                    if (character != null && classesNow.Contains(character.CharacterId) && !ClassesAtStart.Contains(character.CharacterId))
                    {
                        result.Add((LocalizationService.Resolve("Class: ", "Klasse: ") + character.DisplayName, false));
                    }
                }
            }

            for (var index = 0; index < Weapons.Count; index++)
            {
                result.Add((LocalizationService.Resolve("Weapon: ", "Waffe: ") + Weapons[index], false));
            }

            if (compare && !_slotAtStart && save.HasClearedAnyStage)
            {
                result.Add((LocalizationService.Resolve("Second weapon slot", "Zweiter Waffenplatz"), false));
            }

            if (_newCards > 0)
            {
                result.Add(("+" + _newCards + LocalizationService.Resolve(_newCards == 1 ? " new card" : " new cards", _newCards == 1 ? " neue Karte" : " neue Karten"), false));
            }

            var logs = compare && definition.Story != null ? definition.Story.CoreLogs : null;

            for (var index = 0; logs != null && index < logs.Length; index++)
            {
                if (logs[index] != null && logsNow.Contains(logs[index].LogId) && !LogsAtStart.Contains(logs[index].LogId))
                {
                    result.Add(("Core Log: " + logs[index].Title.Text, false));
                }
            }

            for (var index = 0; index < Achievements.Count; index++)
            {
                result.Add((LocalizationService.Resolve("Achievement: ", "Errungenschaft: ") + Achievements[index], false));
            }

            for (var index = 0; index < Quests.Count; index++)
            {
                result.Add((Quests[index], true));
            }

            return result;
        }

        private static void CollectUnlocked(MetaProgressionSaveData save, StatisticsSaveData statistics, MetaProgressionDefinitionData definition,
            HashSet<string> classes, HashSet<string> logs)
        {
            classes.Clear();
            logs.Clear();

            if (save == null || definition == null)
            {
                return;
            }

            for (var index = 0; definition.Characters != null && index < definition.Characters.Length; index++)
            {
                var character = definition.Characters[index];

                if (character != null && CharacterUnlockRules.IsUnlocked(character, save, definition))
                {
                    classes.Add(character.CharacterId);
                }
            }

            var coreLogs = definition.Story != null ? definition.Story.CoreLogs : null;

            for (var index = 0; coreLogs != null && index < coreLogs.Length; index++)
            {
                if (coreLogs[index] != null && CoreLogRules.IsUnlocked(coreLogs[index], save, statistics, definition))
                {
                    logs.Add(coreLogs[index].LogId);
                }
            }
        }
    }
}
