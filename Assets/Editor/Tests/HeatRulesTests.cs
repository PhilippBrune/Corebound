using Heartforge.Gameplay.Waves;
using Heartforge.SaveSystem;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Specs/DIY/HEAT_LEVELS_2026-11-22.md: each level keeps the rules below it, a win unlocks the
    // next level for that class only, and a lower win never lowers the ladder.
    public sealed class HeatRulesTests
    {
        [TearDown]
        public void Reset()
        {
            HeatRules.SetActiveLevel(0);
        }

        [Test]
        public void EachLevel_KeepsEveryRuleBelowIt()
        {
            HeatRules.SetActiveLevel(4);

            Assert.IsTrue(HeatRules.AddsEliteWave);
            Assert.AreEqual(1.1f, HeatRules.EnemyHealthMultiplier, 1e-4f);
            Assert.AreEqual(0.85f, HeatRules.CoreStageStartCap, 1e-4f);
            Assert.AreEqual(1.15f, HeatRules.PriceMultiplier, 1e-4f);
            Assert.AreEqual(1f, HeatRules.BossHealthMultiplier, 1e-4f, "rule 5 is above 4");
            Assert.AreEqual(3, HeatRules.CardChoices(3));
            Assert.AreEqual(1.2f, HeatRules.ExperienceMultiplier, 1e-4f);
        }

        [Test]
        public void HeatTen_HasEveryRule()
        {
            HeatRules.SetActiveLevel(10);

            Assert.AreEqual(2, HeatRules.CardChoices(3));
            Assert.AreEqual(1, HeatRules.ExtraBursts(3));
            Assert.AreEqual(0, HeatRules.ExtraBursts(2));
            Assert.AreEqual(0.5f, HeatRules.HealingMultiplier, 1e-4f);
            Assert.AreEqual(1.15f, HeatRules.EnemyDamageMultiplier, 1e-4f);
            Assert.AreEqual(1, HeatRules.BossStartPhase(5, 0));
            Assert.AreEqual(0, HeatRules.BossStartPhase(4, 0));
            Assert.AreEqual(1.5f, HeatRules.ExperienceMultiplier, 1e-4f);
        }

        // D1 (PLAYTEST_2026-12-09): 3 % of the run's XP per Heat level, capped at 30 %, floored at the level's start.
        // One plain test, not [TestCase]: the TestRequest.txt runner skips parameterised tests.
        [Test]
        public void DeathMalus_ScalesWithHeat_CapsAndKeepsTheLevel()
        {
            Assert.AreEqual(0, HeatRules.ApplyDeathMalus(1000, 0, 5000), "Heat 0 takes nothing");
            Assert.AreEqual(30, HeatRules.ApplyDeathMalus(1000, 1, 5000));
            Assert.AreEqual(150, HeatRules.ApplyDeathMalus(1000, 5, 5000));
            Assert.AreEqual(300, HeatRules.ApplyDeathMalus(1000, 10, 5000));
            Assert.AreEqual(300, HeatRules.ApplyDeathMalus(1000, 12, 5000), "capped at 30 %");
            Assert.AreEqual(120, HeatRules.ApplyDeathMalus(1000, 10, 120), "never below the current level's start");
            Assert.AreEqual(0, HeatRules.ApplyDeathMalus(1000, 5, 0));
            Assert.AreEqual(0, HeatRules.ApplyDeathMalus(0, 10, 5000));
        }

        [Test]
        public void Win_UnlocksTheNextLevel_PerClass_AndNeverLowers()
        {
            var save = new MetaProgressionSaveData();

            Assert.AreEqual(1, save.RecordHeatWin("vanguard", 0), "the first win unlocks Heat 1");
            Assert.AreEqual(0, save.RecordHeatWin("vanguard", 0), "a second Heat 0 win changes nothing");
            Assert.AreEqual(2, save.RecordHeatWin("vanguard", 1));
            Assert.AreEqual(2, save.HighestHeatUnlocked("vanguard"));
            Assert.AreEqual(0, save.HighestHeatUnlocked("engineer"), "another class climbs on its own");
            Assert.AreEqual(10, HeatRules.UnlockAfterWin(10, 10), "capped at 10");
        }
    }
}
