using System;
using System.Collections.Generic;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.MetaProgression
{
    // The 45 Steam achievements of Docs/STEAM_PAGE.md section 1 (the five ACH_ENDLESS_N are named by
    // EndlessRules and awarded by WaveManager when round N begins). This side knows nothing about
    // Steam: it decides what a profile has earned and records it in the meta save; SteamPlatform
    // listens to the two events and tells Steam. So a run without Steam, and every Editor session,
    // earns exactly the same and simply has no one to tell.
    //
    // Two kinds of rule. Most are read from state the game already keeps (quests, the statistics,
    // the run history, the story flags) and are checked by Evaluate at quiet moments: the main
    // menu, a cleared stage, the frame after a quest completes. The rest are moments inside a run
    // (a set bonus at its top tier, a status trio, a near-dead Core at a boss kill) and are
    // awarded by AchievementTracker or MetaRewardLedger the moment they happen.
    public static class AchievementLedger
    {
        // ---- Story and stages
        public const string Tutorial = "ACH_TUTORIAL";
        public const string Ending = "ACH_ENDING";
        public const string LogsAll = "ACH_LOGS_ALL";
        public const string FirstRelic = "ACH_FIRST_RELIC";
        // ---- Classes
        public const string ClassCards = "ACH_CLASS_CARDS";
        // ---- Builds
        public const string FullArsenal = "ACH_FULL_ARSENAL";
        public const string SetTier3 = "ACH_SET_TIER3";
        public const string LegendaryWeapon = "ACH_LEGENDARY_WEAPON";
        public const string ScrapIncome = "ACH_CHAIN_TIER4"; // the name Steamworks already has, from the Factory
        public const string FourTowerTypes = "ACH_FOUR_TOWER_TYPES";
        public const string TowerMaxAll = "ACH_TOWER_MAX_ALL";
        public const string StatusTrio = "ACH_STATUS_TRIO";
        public const string ScrapHoard = "ACH_SCRAP_HOARD";
        public const string RelicsFive = "ACH_RELICS_FIVE";
        // ---- Mastery
        public const string Weapon1000 = "ACH_WEAPON_1000";
        public const string AllCards = "ACH_ALL_CARDS";
        public const string Kills10K = "ACH_KILLS_10K";
        public const string Elite50 = "ACH_ELITE_50";
        public const string Level70 = "ACH_LEVEL_70";
        public const string TreeFull = "ACH_TREE_FULL";
        public const string Ascension1 = "ACH_ASCENSION_1";
        // ---- Challenges
        public const string UntouchedAll = "ACH_UNTOUCHED_ALL";
        public const string OneWeaponAll = "ACH_ONE_WEAPON_ALL";
        public const string NoTowers = "ACH_NO_TOWERS";
        public const string CoreClose = "ACH_CORE_CLOSE";
        public const string FastClear = "ACH_FAST_CLEAR";

        // The numbers STEAM_PAGE.md marks for tuning after a human playtest.
        public const int ScrapHoardAmount = 500;
        public const int RelicsFiveCount = 5;
        public const int FourTowerTypesCount = 4;
        public const int Kills10KCount = 10000;
        public const float CoreCloseHealth = 0.05f;
        public const float FastClearSeconds = 20f * 60f;

        public static string BossId(int stageIndex) => "ACH_BOSS_" + stageIndex;

        public static string UnlockClassId(string characterId) => "ACH_UNLOCK_" + (characterId ?? string.Empty).ToUpperInvariant();

        public static string ClearClassId(string characterId) => "ACH_CLEAR_" + (characterId ?? string.Empty).ToUpperInvariant();

        // Heat I-X (owner, 2026-11-23): won on that Heat level with every class.
        public static string HeatId(int level) => "ACH_HEAT_" + level;

        public static bool EveryClassWonHeat(MetaProgressionSaveData save, MetaProgressionDefinitionData definition, int level)
        {
            var characters = definition != null ? definition.Characters : null;
            var counted = 0;

            for (var index = 0; characters != null && index < characters.Length; index++)
            {
                if (characters[index] == null)
                {
                    continue;
                }

                if (save.HighestHeatWon(characters[index].CharacterId) < level)
                {
                    return false;
                }

                counted++;
            }

            return counted > 0;
        }

        // A newly earned achievement, from any rule.
        public static event Action<string> Earned;

        // Everything the active profile holds, after a full check - so a profile that earned some
        // before Steam ran (or before achievements existed) gets them on the next start with Steam.
        public static event Action<IReadOnlyList<string>> Evaluated;

        // The definition the game last handed in, so a profile switch can be re-checked from places
        // that do not hold one.
        public static MetaProgressionDefinitionData LastDefinition { get; private set; }

        public static bool Award(MetaProgressionSaveData save, string apiName)
        {
            // A -netgod test client is invulnerable: nothing it does counts toward an achievement.
            if (save == null || Heartforge.Gameplay.Combat.DebugGodMode.NetGodRequested || !save.RecordAchievement(apiName))
            {
                return false;
            }

            Debug.Log("[Achievements] earned " + apiName);
            Earned?.Invoke(apiName);
            return true;
        }

        // Loads the meta save, checks every state rule, writes it back if anything was earned.
        // Never call this while someone else holds a loaded meta save they are about to write:
        // their write would drop what this one recorded (the reason AchievementTracker defers).
        public static void EvaluateAndSave(ISaveManager saveManager, MetaProgressionDefinitionData definition)
        {
            if (saveManager == null)
            {
                return;
            }

            definition = definition != null ? definition : LastDefinition;

            if (definition == null)
            {
                return;
            }

            var save = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());

            if (Evaluate(save, saveManager, definition))
            {
                saveManager.SaveMetaProgressionSaveData(save);
            }

            Announce(save);
        }

        // Hands the profile's whole list to whoever tells Steam.
        public static void Announce(MetaProgressionSaveData save)
        {
            if (save != null)
            {
                Evaluated?.Invoke(save.AchievementIds);
            }
        }

        // Returns true when the save changed.
        public static bool Evaluate(MetaProgressionSaveData save, ISaveManager saveManager, MetaProgressionDefinitionData definition)
        {
            if (save == null || definition == null)
            {
                return false;
            }

            LastDefinition = definition;
            var owner = QuestLedger.QuestOwnerId;
            var statistics = saveManager != null ? saveManager.LoadStatisticsSaveData(new StatisticsSaveData()) : new StatisticsSaveData();
            var history = saveManager != null ? saveManager.LoadRunHistorySaveData() : null;
            var changed = false;

            void Check(bool earned, string apiName)
            {
                if (earned)
                {
                    changed |= Award(save, apiName);
                }
            }

            // ---- Story and stages
            Check(save.HasSeenTutorial, Tutorial);
            var stageCount = definition.StageProgression != null && definition.StageProgression.Stages != null ? definition.StageProgression.Stages.Length : 0;

            for (var stage = 1; stage <= stageCount; stage++)
            {
                Check(save.IsQuestCompleted(owner, QuestLedger.BossQuestId(stage)), BossId(stage));
            }

            Check(save.HasSeenEnding, Ending);
            Check(AllCoreLogsUnlocked(save, statistics, definition), LogsAll);
            Check(AnyRun(history, entry => entry.RelicIds != null && entry.RelicIds.Count > 0), FirstRelic);

            // ---- Classes: an unlock is read from the same rules the class screen uses.
            var characters = definition.Characters;

            for (var index = 0; characters != null && index < characters.Length; index++)
            {
                var character = characters[index];

                if (character != null && character.Unlock != CharacterUnlock.Start)
                {
                    Check(CharacterUnlockRules.IsUnlocked(character, save, definition), UnlockClassId(character.CharacterId));
                }
            }

            var collected = new HashSet<string>();

            if (saveManager != null)
            {
                CardCollectionRecord.ResolveCollectedIds(saveManager, collected);
            }

            Check(AllClassCardsCollected(definition, collected), ClassCards);

            // ---- Builds
            Check(save.IsQuestCompleted(owner, QuestLedger.ScrapIncomeQuestId), ScrapIncome);
            Check(AllTowersMastered(save, definition), TowerMaxAll);
            Check(AnyRun(history, entry => CountDistinct(entry.TowerIds) >= FourTowerTypesCount), FourTowerTypes);
            Check(AnyRun(history, entry => entry.RelicIds != null && entry.RelicIds.Count >= RelicsFiveCount), RelicsFive);

            // ---- Mastery
            Check(AnyWeaponKillQuest(save, definition), Weapon1000);
            Check(save.IsQuestCompleted(owner, QuestLedger.CollectionQuestId), AllCards);
            Check(statistics.TotalEnemyKills >= Kills10KCount, Kills10K);
            Check(AnyEliteQuest(save, definition), Elite50);
            Check(save.Level >= MetaProgressionSaveData.MaxLevel, Level70);
            Check(AnyTreeComplete(save, definition), TreeFull);
            Check(save.AscensionRank >= 1, Ascension1);

            for (var level = 1; level <= Heartforge.Gameplay.Waves.HeatRules.MaxLevel; level++)
            {
                Check(EveryClassWonHeat(save, definition, level), HeatId(level));
            }

            // ---- Challenges
            Check(AllStages(stageCount, stage => save.IsQuestCompleted(owner, QuestLedger.UntouchedCoreQuestId(stage))), UntouchedAll);
            Check(AllStages(stageCount, stage => save.IsQuestCompleted(owner, QuestLedger.OneWeaponQuestId(stage))), OneWeaponAll);
            Check(AnyRun(history, entry => entry.Outcome == RunOutcome.Completed && entry.ElapsedActiveSeconds > 0f && entry.ElapsedActiveSeconds < FastClearSeconds), FastClear);

            return changed;
        }

        private static bool AllCoreLogsUnlocked(MetaProgressionSaveData save, StatisticsSaveData statistics, MetaProgressionDefinitionData definition)
        {
            var logs = definition.Story != null ? definition.Story.CoreLogs : null;

            if (logs == null || logs.Length == 0)
            {
                return false;
            }

            for (var index = 0; index < logs.Length; index++)
            {
                if (!Heartforge.Story.CoreLogRules.IsUnlocked(logs[index], save, statistics, definition))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool AllClassCardsCollected(MetaProgressionDefinitionData definition, HashSet<string> collected)
        {
            var cards = definition.CardCollection != null ? definition.CardCollection.Cards : null;
            var classCards = 0;

            for (var index = 0; cards != null && index < cards.Length; index++)
            {
                if (cards[index] == null || !cards[index].IsClassCard)
                {
                    continue;
                }

                classCards++;

                if (!collected.Contains(cards[index].CardId))
                {
                    return false;
                }
            }

            return classCards > 0;
        }

        private static bool AllTowersMastered(MetaProgressionSaveData save, MetaProgressionDefinitionData definition)
        {
            var towers = definition.UpgradeTowers != null ? definition.UpgradeTowers.Towers : null;
            var count = 0;

            for (var index = 0; towers != null && index < towers.Length; index++)
            {
                if (towers[index] == null)
                {
                    continue;
                }

                count++;

                if (!save.IsQuestCompleted(QuestLedger.QuestOwnerId, QuestLedger.TowerMasteryQuestId(towers[index].TowerId)))
                {
                    return false;
                }
            }

            return count > 0;
        }

        private static bool AnyWeaponKillQuest(MetaProgressionSaveData save, MetaProgressionDefinitionData definition)
        {
            var weapons = definition.UpgradeWeapons != null ? definition.UpgradeWeapons.Weapons : null;

            for (var index = 0; weapons != null && index < weapons.Length; index++)
            {
                if (weapons[index] != null && save.IsQuestCompleted(QuestLedger.QuestOwnerId, QuestLedger.KillQuestId(weapons[index].WeaponId)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AnyEliteQuest(MetaProgressionSaveData save, MetaProgressionDefinitionData definition)
        {
            var affixes = definition.QuestEliteAffixes;

            for (var index = 0; affixes != null && index < affixes.Length; index++)
            {
                if (affixes[index] != null && save.IsQuestCompleted(QuestLedger.QuestOwnerId, QuestLedger.EliteKillQuestId(QuestLedger.EliteAffixKey(affixes[index]))))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AnyTreeComplete(MetaProgressionSaveData save, MetaProgressionDefinitionData definition)
        {
            var characters = definition.Characters;

            for (var index = 0; characters != null && index < characters.Length; index++)
            {
                if (characters[index] != null && SkillTreeRules.IsTreeComplete(save, characters[index].SkillTree))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AllStages(int stageCount, Func<int, bool> cleared)
        {
            if (stageCount <= 0)
            {
                return false;
            }

            for (var stage = 1; stage <= stageCount; stage++)
            {
                if (!cleared(stage))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool AnyRun(RunHistorySaveData history, Func<RunHistoryEntry, bool> test)
        {
            var entries = history != null ? history.Entries : null;

            for (var index = 0; entries != null && index < entries.Count; index++)
            {
                if (entries[index] != null && test(entries[index]))
                {
                    return true;
                }
            }

            return false;
        }

        private static int CountDistinct(IReadOnlyList<string> ids)
        {
            if (ids == null)
            {
                return 0;
            }

            var distinct = new HashSet<string>();

            for (var index = 0; index < ids.Count; index++)
            {
                if (!string.IsNullOrEmpty(ids[index]))
                {
                    distinct.Add(ids[index]);
                }
            }

            return distinct.Count;
        }
    }
}
