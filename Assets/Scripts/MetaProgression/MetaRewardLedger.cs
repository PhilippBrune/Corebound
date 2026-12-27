using System;
using System.Collections.Generic;
using UnityEngine;
using Heartforge.SaveSystem;

namespace Heartforge.MetaProgression
{
    public readonly struct MetaRewardGrant
    {
        public MetaRewardGrant(int skillPoints, int alloy, bool isFirstKill)
        {
            SkillPoints = skillPoints;
            Alloy = alloy;
            IsFirstKill = isFirstKill;
        }

        public int SkillPoints { get; }

        public int Alloy { get; }

        public bool IsFirstKill { get; }

        public bool IsEmpty => SkillPoints <= 0 && Alloy <= 0;
    }

    // The single place XP and Alloy are paid during a run. Alloy comes from bosses and elites
    // (owner decision 2026-09-22). Skill Points come only from levels and quests since 2026-09-29
    // (P3-2): bosses pay an XP lump instead, and a boss's first kill completes its quest.
    //
    // Written straight to the save at the moment of the kill rather than at run end, so a run that
    // beats the Stage 2 boss and then dies keeps what it earned - that is what makes going deeper
    // worth it even when the run fails. MetaProgressionService only exists in the MainMenu scene,
    // so this goes through the save manager exactly like the unlock checks do.
    public static class MetaRewardLedger
    {
        // 0.3.0 R2 (RUN_REWARD_SUMMARY 2026-12-07): where a run's XP, Alloy and Skill Points came from, for
        // the run end's Rewards page. Heat and Endless hold what their multipliers added on top of the
        // others' base amounts, so the columns sum to the run totals. Appended only: the save indexes by it.
        public enum RewardSource
        {
            Kills,
            Waves,
            Bosses,
            Elites,
            Quests,
            Levels,
            Heat,
            Endless,

            // D1 (PLAYTEST_2026-12-09): what a death on Heat took back - a negative XP row.
            DeathMalus
        }

        public const int RewardSourceCount = (int)RewardSource.DeathMalus + 1;

        public readonly struct SourceRow
        {
            public SourceRow(RewardSource source, int experience, int alloy, int skillPoints)
            {
                Source = source;
                Experience = experience;
                Alloy = alloy;
                SkillPoints = skillPoints;
            }

            public RewardSource Source { get; }

            public int Experience { get; }

            public int Alloy { get; }

            public int SkillPoints { get; }
        }

        public static event Action<MetaRewardGrant> RewardGranted;

        // What the current run has earned so far, for the Run Failed screen (playtest 2026-09-22:
        // "add to Run Failed the earned resources"). Reset by WaveManager when a run's scene loads;
        // a resumed run therefore shows what it earned since the resume.
        //
        // Playtest 2026-09-29: "I died in stage one at the boss and got no EXP." The waves had paid
        // XP, but the screen only counted Skill Points and Alloy, found both zero and said "Earned
        // this run: nothing". XP, levels and the SP that levels and quests pay are counted here too.
        //
        // 0.3.0 R2: kept per source in the run save under the run's id, so a Continue restores the
        // whole run's totals instead of starting from zero (the earnings chips and the Rewards page agree).
        public static int RunSkillPoints => Sum(_data.SkillPoints);

        public static int RunAlloy => Sum(_data.Alloy);

        public static int RunExperience => Sum(_data.Experience);

        public static int RunLevelsGained => _data.LevelsGained;

        public static int RunTemperGained => _data.TemperGained;

        // Playtest 2026-11-17 (Q5): where the summary's XP bar starts - the share of the level (or,
        // at the level cap, of the Temper level) already filled when the run started (kept by a Continue).
        public static float RunStartProgress => _data.StartProgress;

        public static bool RunStartAtCap => _data.StartAtCap;

        private static RunSaveData.RewardData _data = Fresh();
        private static ISaveManager _saveManager;
        private static RunSaveData _run;

        public static void ResetRunTotals()
        {
            _data = Fresh();
            _run = null;
            _saveManager = null;
        }

        // saveManager: the run save the totals are kept in. A save whose rewards carry this run's id
        // (Continue) restores them, start of the XP bar included; anything else starts from zero.
        public static void NoteRunStart(MetaProgressionSaveData saveData, ISaveManager saveManager = null)
        {
            _data.StartAtCap = saveData != null && saveData.IsAtLevelCap;
            _data.StartProgress = saveData != null && saveData.ExperienceForNextLevel > 0
                ? Mathf.Clamp01(saveData.Experience / (float)saveData.ExperienceForNextLevel)
                : 0f;
            _saveManager = saveManager;
            _run = saveManager != null ? saveManager.LoadRunSaveData() : null;

            if (_run == null)
            {
                return;
            }

            var runId = _run.EnsureRunId();

            if (_run.Rewards.RunId == runId)
            {
                _data = _run.Rewards;
                _data.Fit(RewardSourceCount);
                return;
            }

            _data.RunId = runId;
            _run.Rewards = _data;
            saveManager.SaveRunSaveData(_run);
        }

        // The run's scene is gone: the totals stay readable (autopilot SUMMARY) but are detached from a
        // run that is only paused in the main menu, so a quest finished there does not land in it.
        public static void End()
        {
            _data = _data.Clone();
            _run = null;
            _saveManager = null;
        }

        // Every source with something in it, most XP first (ties keep the source order).
        public static List<SourceRow> SourceRows()
        {
            var rows = new List<SourceRow>(RewardSourceCount);

            for (var index = 0; index < RewardSourceCount; index++)
            {
                if (_data.Experience[index] != 0 || _data.Alloy[index] != 0 || _data.SkillPoints[index] != 0)
                {
                    rows.Add(new SourceRow((RewardSource)index, _data.Experience[index], _data.Alloy[index], _data.SkillPoints[index]));
                }
            }

            rows.Sort((a, b) => a.Experience != b.Experience ? b.Experience.CompareTo(a.Experience) : a.Source.CompareTo(b.Source));
            return rows;
        }

        // What a quest paid while a run was going on (QuestLedger calls these on completion).
        public static void NoteQuestSkillPoints(int skillPoints)
        {
            _data.SkillPoints[(int)RewardSource.Quests] += Mathf.Max(0, skillPoints);
            Write();
        }

        public static void NoteQuestAlloy(int alloy)
        {
            _data.Alloy[(int)RewardSource.Quests] += Mathf.Max(0, alloy);
            Write();
        }

        // D1 (PLAYTEST_2026-12-09): a death takes back part of the XP this run banked (HeatRules.ApplyDeathMalus),
        // kept as a negative row so the Rewards page and the earnings chips show the net. Returns the XP taken.
        public static int ApplyDeathMalus(ISaveManager saveManager, MetaProgressionDefinitionData definition, int heat)
        {
            if (saveManager == null || definition == null)
            {
                return 0;
            }

            var saveData = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
            var amount = saveData != null ? Heartforge.Gameplay.Waves.HeatRules.ApplyDeathMalus(RunExperience, heat, saveData.Experience) : 0;

            if (amount <= 0)
            {
                return 0;
            }

            saveData.TakeBackExperience(amount);
            saveManager.SaveMetaProgressionSaveData(saveData);
            _data.Experience[(int)RewardSource.DeathMalus] -= amount;
            Write();
            return amount;
        }

        private static void Record(MetaRewardGrant grant, RewardSource source)
        {
            _data.SkillPoints[(int)source] += grant.SkillPoints;
            _data.Alloy[(int)source] += grant.Alloy;
            Write();
            RewardGranted?.Invoke(grant);
        }

        private static RunSaveData.RewardData Fresh()
        {
            var data = new RunSaveData.RewardData();
            data.Fit(RewardSourceCount);
            return data;
        }

        private static int Sum(int[] column)
        {
            var total = 0;

            for (var index = 0; index < column.Length; index++)
            {
                total += column[index];
            }

            return total;
        }

        // Only while this run is still the save's run (as RunNews): a lost run's cleared save, a New Run
        // or a profile switch put a new object in the save manager's cache, and saving ours would bring
        // the old run back. Coalesced by the save manager, so a write per kill costs a dictionary set.
        private static void Write()
        {
            if (_run != null && _saveManager != null && ReferenceEquals(_saveManager.LoadRunSaveData(), _run))
            {
                _saveManager.SaveRunSaveData(_run);
            }
        }

        // Playtest 2026-09-27: "after the very first time earning Alloy or SP the game should show
        // the player how to spend them." Both grant paths funnel through here, so the check lives
        // here rather than being repeated in each caller - and it fires at the moment of the kill,
        // where the player can connect the number to what they just did, instead of on some later
        // screen where it reads as a stray tip.
        //
        // Fires once per profile: the flag is saved with the same write that banks the currency, so
        // a run that earns Alloy and then dies still counts as having seen it.
        private static void TryShowMetaCurrencyHint(ISaveManager saveManager, MetaProgressionSaveData saveData, MetaRewardGrant grant)
        {
            if (saveData == null || saveData.HasSeenMetaCurrencyHint || grant.IsEmpty)
            {
                return;
            }

            saveData.MarkMetaCurrencyHintSeen();

            UI.NotificationPresenter.Show(UI.LocalizationService.Resolve(
                "First Alloy earned - spend it in Progression, from the Main Menu. It is kept when a run ends.",
                "Erste Legierung verdient - ausgeben im Fortschritt-Menü im Hauptmenü. Sie bleibt erhalten, wenn ein Run endet."));
        }

        // The Skill Points of a level (0.4.5 B7: only bosses and elites asked, and they pay none). Not for a profile that
        // had Skill Points before this: its player has spent some.
        private static void TryShowSkillPointHint(MetaProgressionSaveData saveData, int granted)
        {
            if (granted <= 0 || saveData.HasSeenSkillPointHint)
            {
                return;
            }

            saveData.MarkSkillPointHintSeen();

            if (saveData.SkillPointsEarned <= granted)
            {
                UI.NotificationPresenter.Show(UI.LocalizationService.Resolve(
                    "First Skill Points earned - spend them in Progression, from the Main Menu. They are kept when a run ends.",
                    "Erste Skillpunkte verdient - ausgeben im Fortschritt-Menü im Hauptmenü. Sie bleiben erhalten, wenn ein Run endet."));
            }
        }

        // Owner 2026-09-22: "Tutorial should not give any Alloy or SP". The guided first run uses
        // the same systems as a real run, so the payouts have to be refused here rather than in
        // each caller.
        private static bool IsTutorialRun(ISaveManager saveManager)
        {
            var runSaveData = saveManager != null ? saveManager.LoadRunSaveData() : null;
            return runSaveData != null && runSaveData.IsTutorialRun;
        }

        // L1 (owner 2026-09-28): weighted kills, wave clears and stage clears, not kills alone.
        // Kills alone reward grinding a wave already beaten and punish a build that lets towers do
        // the work; weighting the clears makes XP track progress, which is what a level is supposed
        // to represent, while kills keep the bar moving so it never looks stuck.
        //
        // Retuned 2026-09-29 ("I want to get EXP per wave, and the boss gives extra"). A wave paid
        // a flat 18, so a Stage 1 run that died at the boss earned ~100 XP against a 400 XP first
        // level - nothing visible. A wave now pays 25 per stage of depth, and the boss is the lump:
        // 250 per stage, which replaces the old separate stage-clear payment (a stage is only ever
        // cleared by killing its boss). A Stage 1 death at the boss now crosses the first level.
        public const int ExperiencePerKill = 2;
        public const int ExperiencePerWavePerStage = 25;
        public const int BossExperiencePerStage = 250;

        public static int ResolveWaveExperience(int stageIndex)
        {
            return ExperiencePerWavePerStage * Mathf.Max(1, stageIndex);
        }

        // Fired once per level crossed, with the Skill Points that level paid (2, or 5 on a tenth
        // level), so the HUD can toast without the save layer knowing about UI.
        public static event Action<int, int> LevelGained;

        // Fired once per Paragon level crossed past the cap; each pays one Ascension Point.
        public static event Action<int> ParagonLevelGained;

        // scaled: false for XP whose rate is fixed already (the Endless Scrap bank, ENDLESS_SCRAP E4).
        public static void GrantExperience(ISaveManager saveManager, MetaProgressionDefinitionData definition, int amount, RewardSource source, bool scaled = true)
        {
            if (saveManager == null || definition == null || amount <= 0 || IsTutorialRun(saveManager))
            {
                return;
            }

            var saveData = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());

            if (saveData == null)
            {
                return;
            }

            var paid = scaled ? ScaleExperience(amount) : amount;
            var result = saveData.GrantExperience(paid);
            TryShowSkillPointHint(saveData, result.SkillPointsGranted);
            saveManager.SaveMetaProgressionSaveData(saveData);
            AnnounceExperience(saveData, result, amount, paid, source);
        }

        // Endless (Q19): +10 % XP per round from round 2. The only thing an Endless run pays.
        // HEAT_LEVELS H5: +5 % per Heat level on everything a run pays (Heat is 0 in Endless).
        private static int ScaleExperience(int amount)
        {
            return Heartforge.Gameplay.Waves.EndlessRules.IsActive
                ? Mathf.RoundToInt(amount * Heartforge.Gameplay.Waves.EndlessRules.CurrentExperienceMultiplier)
                : Mathf.RoundToInt(amount * Heartforge.Gameplay.Waves.HeatRules.ExperienceMultiplier);
        }

        private static bool IsEndless => Heartforge.Gameplay.Waves.EndlessRules.IsActive;

        // One enemy kill: its XP, and the kill quests it advances - the weapon or tower that landed
        // the blow, the enemy type and the elite affix. One load and one write for all of it; this
        // runs on every kill of every wave.
        public static void RecordEnemyKill(ISaveManager saveManager, MetaProgressionDefinitionData definition,
            string weaponId, string towerId = null, string enemyId = null, string eliteAffixKey = null)
        {
            if (saveManager == null || definition == null || IsTutorialRun(saveManager))
            {
                return;
            }

            var saveData = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());

            if (saveData == null)
            {
                return;
            }

            var killExperience = ScaleExperience(ExperiencePerKill);
            var result = saveData.GrantExperience(killExperience);
            TryShowSkillPointHint(saveData, result.SkillPointsGranted);

            // Endless counts no quests (Q25).
            if (!IsEndless)
            {
                QuestLedger.RecordKill(saveData, definition, weaponId, towerId, enemyId, eliteAffixKey);
            }

            saveManager.SaveMetaProgressionSaveData(saveData);
            AnnounceExperience(saveData, result, ExperiencePerKill, killExperience, RewardSource.Kills);
        }

        // raw goes to the source, what the Heat or Endless multiplier added (paid - raw) to that one.
        private static void AnnounceExperience(MetaProgressionSaveData saveData, MetaProgressionSaveData.ExperienceResult result, int raw, int paid, RewardSource source)
        {
            paid = Mathf.Max(0, paid);
            raw = Mathf.Min(Mathf.Max(0, raw), paid);
            _data.Experience[(int)source] += raw;
            _data.Experience[(int)(IsEndless ? RewardSource.Endless : RewardSource.Heat)] += paid - raw;
            _data.LevelsGained += result.LevelsGained;
            _data.TemperGained += result.ParagonLevelsGained;
            _data.SkillPoints[(int)RewardSource.Levels] += result.SkillPointsGranted;
            Write();

            for (var index = 0; index < result.LevelsGained; index++)
            {
                var level = saveData.Level - result.LevelsGained + index + 1;
                LevelGained?.Invoke(level, MetaProgressionSaveData.ResolveSkillPointsForLevel(level));
            }

            for (var index = 0; index < result.ParagonLevelsGained; index++)
            {
                ParagonLevelGained?.Invoke(saveData.ParagonLevel - result.ParagonLevelsGained + index + 1);
            }
        }

        public static MetaRewardGrant GrantBossDefeat(ISaveManager saveManager, MetaProgressionDefinitionData definition, int stageIndex, string bossId)
        {
            if (saveManager == null || definition == null || IsTutorialRun(saveManager))
            {
                return default;
            }

            // Endless: the boss's XP only - no Alloy, no first-kill flag, no quest (Q25).
            if (IsEndless)
            {
                var endlessSave = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
                var endlessRaw = BossExperiencePerStage * Mathf.Max(1, stageIndex);
                var endlessExperience = ScaleExperience(endlessRaw);
                var endlessResult = endlessSave.GrantExperience(endlessExperience);
                TryShowSkillPointHint(endlessSave, endlessResult.SkillPointsGranted);
                saveManager.SaveMetaProgressionSaveData(endlessSave);
                AnnounceExperience(endlessSave, endlessResult, endlessRaw, endlessExperience, RewardSource.Bosses);
                return default;
            }

            var saveData = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
            var isFirstKill = saveData.RecordBossDefeated(bossId);
            var alloy = definition.ResolveBossAlloy(stageIndex) + (isFirstKill ? definition.BossFirstKillAlloy : 0);
            saveData.GrantAlloy(alloy);

            // P3-2: no SP from the boss itself. The first kill completes "Defeat the Stage N boss",
            // which pays its SP, counts it for the run and toasts on its own; every kill pays the
            // XP lump. The grant therefore carries Alloy only, so nothing is counted twice.
            if (isFirstKill)
            {
                QuestLedger.RecordBossFirstKill(saveData, definition, stageIndex);
            }

            // Owner 2026-12-08: the boss lump takes the Heat bonus like every other XP a run pays (H5).
            var bossRaw = BossExperiencePerStage * Mathf.Max(1, stageIndex);
            var bossExperience = ScaleExperience(bossRaw);
            var experience = saveData.GrantExperience(bossExperience);
            TryShowSkillPointHint(saveData, experience.SkillPointsGranted);
            var grant = new MetaRewardGrant(0, alloy, isFirstKill);
            TryShowMetaCurrencyHint(saveManager, saveData, grant);
            saveManager.SaveMetaProgressionSaveData(saveData);
            AnnounceExperience(saveData, experience, bossRaw, bossExperience, RewardSource.Bosses);
            Record(grant, RewardSource.Bosses);
            return grant;
        }

        public static MetaRewardGrant GrantEliteKill(ISaveManager saveManager, MetaProgressionDefinitionData definition)
        {
            if (saveManager == null || definition == null || definition.EliteKillAlloy <= 0 || IsTutorialRun(saveManager) || IsEndless)
            {
                return default;
            }

            var saveData = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
            saveData.GrantAlloy(definition.EliteKillAlloy);

            var grant = new MetaRewardGrant(0, definition.EliteKillAlloy, false);
            TryShowMetaCurrencyHint(saveManager, saveData, grant);
            saveManager.SaveMetaProgressionSaveData(saveData);
            Record(grant, RewardSource.Elites);
            return grant;
        }

        // Weapons.md: weapon slot 2 unlocks permanently on the first stage cleared in any run.
        // slotWeaponIds is the loadout at the moment of clearing, for the "clear the game carrying
        // six of one weapon" quests; only read when the run is complete.
        public static void RecordStageCleared(ISaveManager saveManager, MetaProgressionDefinitionData definition, bool completedFullRun, IReadOnlyList<string> slotWeaponIds = null)
        {
            if (saveManager == null)
            {
                return;
            }

            var saveData = saveManager.LoadMetaProgressionSaveData(definition != null ? definition.CreateDefaultSaveData() : new MetaProgressionSaveData());
            saveData.MarkStageCleared();

            if (completedFullRun)
            {
                saveData.MarkFullRunCompleted();

                if (!IsTutorialRun(saveManager))
                {
                    QuestLedger.RecordGameCleared(saveData, definition, slotWeaponIds);

                    // Steam "<class>: ..." - the run history keeps no class, so it is awarded here,
                    // on the save this write already holds. The run's snapshot names the class
                    // actually played, whatever the menu has selected since.
                    AchievementLedger.Award(saveData, AchievementLedger.ClearClassId(RunProgressionSnapshot.Current.CharacterId));

                    // HEAT_LEVELS H6: the win unlocks the next Heat for the class played.
                    Heartforge.Gameplay.Waves.HeatRules.UnlockedThisRun = saveData.RecordHeatWin(
                        RunProgressionSnapshot.Current.CharacterId, Heartforge.Gameplay.Waves.HeatRules.ActiveLevel);

                    // Co-op (owner, 2026-11-23): the win counts for every class in the run - on the
                    // host's profile only for a guest without a profile of their own.
                    var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;

                    for (var seat = 1; Heartforge.Gameplay.Coop.CoopSession.IsActive && seat < seats.Count; seat++)
                    {
                        if (seats[seat].Save == null)
                        {
                            saveData.RecordHeatWin(seats[seat].ClassId, Heartforge.Gameplay.Waves.HeatRules.ActiveLevel);
                            AchievementLedger.Award(saveData, AchievementLedger.ClearClassId(seats[seat].ClassId));
                        }
                    }
                }
            }

            saveManager.SaveMetaProgressionSaveData(saveData);
            RecordGuestStageCleared(definition, completedFullRun && !IsTutorialRun(saveManager));
        }

        // A local guest's own profile (owner, 2026-11-23): the stage, the full run and the Heat win
        // for their class go into it. Steam achievements stay the host's - they belong to the Steam
        // account at the keyboard.
        private static void RecordGuestStageCleared(MetaProgressionDefinitionData definition, bool completedFullRun)
        {
            var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;

            for (var seat = 1; Heartforge.Gameplay.Coop.CoopSession.IsActive && seat < seats.Count; seat++)
            {
                var guestSave = seats[seat].Save;

                if (guestSave == null)
                {
                    continue;
                }

                var guest = guestSave.LoadMetaProgressionSaveData(definition != null ? definition.CreateDefaultSaveData() : new MetaProgressionSaveData());
                guest.MarkStageCleared();

                if (completedFullRun)
                {
                    guest.MarkFullRunCompleted();
                    guest.RecordHeatWin(seats[seat].ClassId, Heartforge.Gameplay.Waves.HeatRules.ActiveLevel);
                }

                guestSave.SaveMetaProgressionSaveData(guest);
            }
        }

        // At the run's end every local guest with a profile earns the run's XP, as the host did.
        public static void PayCoopGuests(MetaProgressionDefinitionData definition)
        {
            var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;

            for (var seat = 1; Heartforge.Gameplay.Coop.CoopSession.IsActive && seat < seats.Count; seat++)
            {
                var guestSave = seats[seat].Save;

                if (guestSave == null || RunExperience <= 0)
                {
                    continue;
                }

                var guest = guestSave.LoadMetaProgressionSaveData(definition != null ? definition.CreateDefaultSaveData() : new MetaProgressionSaveData());
                guest.GrantExperience(RunExperience);
                guestSave.SaveMetaProgressionSaveData(guest);
                Debug.Log("[Coop] " + seats[seat].Label + " earned " + RunExperience + " XP on profile " + guestSave.ProfileIndex);
            }
        }
    }
}
