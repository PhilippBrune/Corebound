using Heartforge.Gameplay.Waves;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using NUnit.Framework;
using UnityEngine;
using Source = Heartforge.MetaProgression.MetaRewardLedger.RewardSource;

namespace Heartforge.Editor.Tests
{
    // Slice 17 P10 (R2): the run's XP, Alloy and Skill Points by source sum to the run totals, Heat's share
    // is what its multiplier added, and a Continue restores both from the run save under the run's id.
    public sealed class RewardSourceTests
    {
        private TowerUpgradeSaveTests.FakeSaveManager _save;
        private MetaProgressionDefinitionData _definition;

        [SetUp]
        public void SetUp()
        {
            _save = ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>();
            _definition = ScriptableObject.CreateInstance<MetaProgressionDefinitionData>();
            HeatRules.SetActiveLevel(0);
            EndlessRules.SetActiveRound(0);
            MetaRewardLedger.ResetRunTotals();
        }

        [TearDown]
        public void TearDown()
        {
            HeatRules.SetActiveLevel(0);
            MetaRewardLedger.ResetRunTotals();
            Object.DestroyImmediate(_save);
            Object.DestroyImmediate(_definition);
        }

        [Test]
        public void HeatShare_IsWhatTheMultiplierAdded()
        {
            HeatRules.SetActiveLevel(3);
            MetaRewardLedger.NoteRunStart(null, _save);

            MetaRewardLedger.GrantExperience(_save, _definition, 100, Source.Waves);

            Assert.AreEqual(115, MetaRewardLedger.RunExperience, "Heat 3 pays +15 %");
            Assert.AreEqual(100, Row(Source.Waves).Experience, "the wave keeps its raw amount");
            Assert.AreEqual(15, Row(Source.Heat).Experience, "raw + heat = scaled");
        }

        // Owner 2026-12-08: the boss lump outside Endless goes through the Heat multiplier too.
        [Test]
        public void BossXp_TakesTheHeatBonus_AsItsOwnShare()
        {
            HeatRules.SetActiveLevel(3);
            MetaRewardLedger.NoteRunStart(null, _save);

            MetaRewardLedger.GrantBossDefeat(_save, _definition, 2, "boss_test");

            Assert.AreEqual(500, Row(Source.Bosses).Experience, "the boss keeps its raw 250 per stage");
            Assert.AreEqual(75, Row(Source.Heat).Experience, "Heat 3 adds +15 % of 500");
            Assert.AreEqual(575, MetaRewardLedger.RunExperience);
        }

        [Test]
        public void Sources_SumToTheRunTotals_AndSortByXp()
        {
            HeatRules.SetActiveLevel(2);
            MetaRewardLedger.NoteRunStart(null, _save);

            MetaRewardLedger.GrantExperience(_save, _definition, 50, Source.Waves);
            MetaRewardLedger.GrantExperience(_save, _definition, 500, Source.Waves);
            MetaRewardLedger.RecordEnemyKill(_save, _definition, null);
            MetaRewardLedger.GrantExperience(_save, _definition, 40, Source.Endless, false);
            MetaRewardLedger.NoteQuestSkillPoints(3);
            MetaRewardLedger.NoteQuestAlloy(25);

            var rows = MetaRewardLedger.SourceRows();
            int experience = 0, alloy = 0, skillPoints = 0;

            for (var index = 0; index < rows.Count; index++)
            {
                experience += rows[index].Experience;
                alloy += rows[index].Alloy;
                skillPoints += rows[index].SkillPoints;

                if (index > 0)
                {
                    Assert.LessOrEqual(rows[index].Experience, rows[index - 1].Experience, "most XP first");
                }
            }

            Assert.AreEqual(MetaRewardLedger.RunExperience, experience);
            Assert.AreEqual(MetaRewardLedger.RunAlloy, alloy);
            Assert.AreEqual(MetaRewardLedger.RunSkillPoints, skillPoints);
            Assert.AreEqual(Source.Waves, rows[0].Source);
            Assert.AreEqual(2, Row(Source.Kills).Experience);
            Assert.AreEqual(40, Row(Source.Endless).Experience, "unscaled XP has no Heat share");
            Assert.AreEqual(25, Row(Source.Quests).Alloy);
            Assert.AreEqual(3, Row(Source.Quests).SkillPoints);
            Assert.Greater(MetaRewardLedger.RunLevelsGained, 0, "550 XP crosses the first level");
            Assert.Greater(Row(Source.Levels).SkillPoints, 0, "the level's Skill Points are a source of their own");
        }

        [Test]
        public void Continue_RestoresSourcesAndTotals_WhenTheRunIdMatches()
        {
            MetaRewardLedger.NoteRunStart(null, _save);
            MetaRewardLedger.GrantExperience(_save, _definition, 500, Source.Waves);
            MetaRewardLedger.NoteQuestAlloy(25);
            var experience = MetaRewardLedger.RunExperience;
            var levels = MetaRewardLedger.RunLevelsGained;
            var skillPoints = MetaRewardLedger.RunSkillPoints;

            // Quit and Continue: the save comes back from disk as a new object, the scene starts over.
            _save.Run = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(_save.Run));
            MetaRewardLedger.End();
            MetaRewardLedger.ResetRunTotals();
            Assert.AreEqual(0, MetaRewardLedger.RunExperience);
            MetaRewardLedger.NoteRunStart(null, _save);

            Assert.AreEqual(experience, MetaRewardLedger.RunExperience);
            Assert.AreEqual(levels, MetaRewardLedger.RunLevelsGained);
            Assert.AreEqual(skillPoints, MetaRewardLedger.RunSkillPoints);
            Assert.AreEqual(25, MetaRewardLedger.RunAlloy);
            Assert.AreEqual(500, Row(Source.Waves).Experience);

            MetaRewardLedger.GrantExperience(_save, _definition, 50, Source.Waves);
            Assert.AreEqual(550, _save.Run.Rewards.Experience[(int)Source.Waves], "later grants keep writing the save");
        }

        [Test]
        public void NewRunOrAnotherRunsId_StartsFromZero()
        {
            MetaRewardLedger.NoteRunStart(null, _save);
            MetaRewardLedger.GrantExperience(_save, _definition, 100, Source.Waves);

            _save.Run.Rewards.RunId = "another run";
            MetaRewardLedger.ResetRunTotals();
            MetaRewardLedger.NoteRunStart(null, _save);
            Assert.AreEqual(0, MetaRewardLedger.RunExperience, "rewards of another run are dropped");

            _save.ClearRunSaveData();
            MetaRewardLedger.GrantExperience(_save, _definition, 100, Source.Waves);
            Assert.AreEqual(0, _save.Run.Rewards.Experience.Length, "a cleared run's save is not written back");

            MetaRewardLedger.ResetRunTotals();
            MetaRewardLedger.NoteRunStart(null, _save);
            Assert.AreEqual(0, MetaRewardLedger.RunExperience, "a New Run starts from zero");
            Assert.AreEqual(_save.Run.RunId, _save.Run.Rewards.RunId);
        }

        [Test]
        public void ASaveFrom0_2_14_LoadsWithoutRewardsAndStartsFromZero()
        {
            _save.Run = JsonUtility.FromJson<RunSaveData>("{\"_saveFormatVersion\":2,\"_hasActiveRun\":true,\"_stageIndex\":2,\"_waveIndex\":3}");

            MetaRewardLedger.NoteRunStart(null, _save);
            MetaRewardLedger.GrantExperience(_save, _definition, 100, Source.Waves);

            Assert.IsTrue(_save.Run.HasActiveRun);
            Assert.IsNotEmpty(_save.Run.RunId);
            Assert.AreEqual(_save.Run.RunId, _save.Run.Rewards.RunId);
            Assert.AreEqual(100, MetaRewardLedger.RunExperience);
            Assert.AreEqual(100, _save.Run.Rewards.Experience[(int)Source.Waves]);
        }

        private static MetaRewardLedger.SourceRow Row(Source source)
        {
            foreach (var row in MetaRewardLedger.SourceRows())
            {
                if (row.Source == source)
                {
                    return row;
                }
            }

            return new MetaRewardLedger.SourceRow(source, 0, 0, 0);
        }
    }
}
