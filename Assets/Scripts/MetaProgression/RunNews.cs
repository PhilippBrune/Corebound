using System.Collections.Generic;
using Heartforge.SaveSystem;
using Heartforge.Story;
using Heartforge.UI;

namespace Heartforge.MetaProgression
{
    // Playtest 2026-11-18 (Q11, Q22): what a run unlocked, for the "New this run" row of its summary.
    // Quests, achievements, first-time cards and discovered weapons arrive as events; classes, Core
    // Logs and the second weapon slot are computed rules, so they are compared with a snapshot taken
    // when the run's scene starts. The list and the snapshot live in the run save (0.3.0 R1), so a
    // Continue lists what was earned before the quit too.
    public static class RunNews
    {
        private static RunSaveData.NewsData _news = new RunSaveData.NewsData();
        private static ISaveManager _saveManager;
        private static RunSaveData _run;

        static RunNews()
        {
            QuestLedger.QuestCompleted += quest => Add(_news.Quests, quest.Title + "  " + quest.RewardLabel);
            AchievementLedger.Earned += apiName => Add(_news.Achievements, AchievementNames.Resolve(apiName));
            Heartforge.Gameplay.Cards.CardService.CardCollectedFirstTime += _ =>
            {
                _news.NewCards++;
                Write();
            };
        }

        // Continue (the save's news carry this run's id) restores the list and the start snapshot;
        // anything else - New Run, a save from 0.2.14, no save manager - starts empty with a new snapshot.
        public static void Begin(MetaProgressionSaveData save, StatisticsSaveData statistics, MetaProgressionDefinitionData definition, ISaveManager saveManager = null)
        {
            _saveManager = saveManager;
            _run = saveManager != null ? saveManager.LoadRunSaveData() : null;
            var runId = _run != null ? _run.EnsureRunId() : string.Empty;

            if (_run != null && _run.News.RunId == runId)
            {
                _news = _run.News;
                return;
            }

            _news = new RunSaveData.NewsData
            {
                RunId = runId,
                HasSnapshot = save != null && definition != null,
                SlotAtStart = save != null && save.HasClearedAnyStage,
            };
            CollectUnlocked(save, statistics, definition, _news.ClassesAtStart, _news.LogsAtStart);

            if (_run != null)
            {
                _run.News = _news;
                saveManager.SaveRunSaveData(_run);
            }
        }

        // The run's scene is gone: news arriving in the main menu must not land in a run that is only
        // paused there, so the list is detached from the save.
        public static void End()
        {
            _news = new RunSaveData.NewsData();
            _run = null;
            _saveManager = null;
        }

        public static void NoteWeaponDiscovered(string weaponName)
        {
            Add(_news.Weapons, weaponName);
        }

        private static void Add(List<string> list, string entry)
        {
            list.Add(entry);
            Write();
        }

        // Only while this run is still the save's run: a lost run's cleared save, a New Run or a profile
        // switch put a new object in the save manager's cache, and saving ours would bring the old run back.
        private static void Write()
        {
            if (_run != null && _saveManager != null && ReferenceEquals(_saveManager.LoadRunSaveData(), _run))
            {
                _saveManager.SaveRunSaveData(_run);
            }
        }

        // In the order of the decision: classes, weapons, the slot, cards, Core Logs, achievements,
        // quests with their reward.
        public static List<(string Label, bool IsQuest)> Collect(MetaProgressionSaveData save, StatisticsSaveData statistics, MetaProgressionDefinitionData definition)
        {
            var result = new List<(string, bool)>();
            var classesNow = new List<string>();
            var logsNow = new List<string>();
            var compare = _news.HasSnapshot && save != null && definition != null;

            if (compare)
            {
                CollectUnlocked(save, statistics, definition, classesNow, logsNow);

                for (var index = 0; definition.Characters != null && index < definition.Characters.Length; index++)
                {
                    var character = definition.Characters[index];

                    if (character != null && classesNow.Contains(character.CharacterId) && !_news.ClassesAtStart.Contains(character.CharacterId))
                    {
                        result.Add((LocalizationService.Resolve("Class: ", "Klasse: ") + character.DisplayName, false));
                    }
                }
            }

            for (var index = 0; index < _news.Weapons.Count; index++)
            {
                result.Add((LocalizationService.Resolve("Weapon: ", "Waffe: ") + _news.Weapons[index], false));
            }

            if (compare && !_news.SlotAtStart && save.HasClearedAnyStage)
            {
                result.Add((LocalizationService.Resolve("Second weapon slot", "Zweiter Waffenplatz"), false));
            }

            var newCards = _news.NewCards;

            if (newCards > 0)
            {
                result.Add(("+" + newCards + LocalizationService.Resolve(newCards == 1 ? " new card" : " new cards", newCards == 1 ? " neue Karte" : " neue Karten"), false));
            }

            var logs = compare && definition.Story != null ? definition.Story.CoreLogs : null;

            for (var index = 0; logs != null && index < logs.Length; index++)
            {
                if (logs[index] != null && logsNow.Contains(logs[index].LogId) && !_news.LogsAtStart.Contains(logs[index].LogId))
                {
                    result.Add(("Core Log: " + logs[index].Title.Text, false));
                }
            }

            for (var index = 0; index < _news.Achievements.Count; index++)
            {
                result.Add((LocalizationService.Resolve("Achievement: ", "Errungenschaft: ") + _news.Achievements[index], false));
            }

            for (var index = 0; index < _news.Quests.Count; index++)
            {
                result.Add((_news.Quests[index], true));
            }

            return result;
        }

        private static void CollectUnlocked(MetaProgressionSaveData save, StatisticsSaveData statistics, MetaProgressionDefinitionData definition,
            List<string> classes, List<string> logs)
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
