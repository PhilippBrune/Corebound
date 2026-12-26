using Heartforge.Gameplay.Bosses;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // BOSS_HELPERS §5.
    public sealed class BossReinforcementTests
    {
        [Test]
        public void ReinforcementWaitsForTheInterval()
        {
            Assert.IsFalse(BossReinforcementRules.ShouldSpawn(19.9f, 0f, 20f, false, 0, 8));
            Assert.IsTrue(BossReinforcementRules.ShouldSpawn(20f, 0f, 20f, false, 0, 8));
            Assert.IsFalse(BossReinforcementRules.ShouldSpawn(39f, 20f, 20f, false, 0, 8));
            Assert.IsFalse(BossReinforcementRules.ShouldSpawn(500f, 0f, 0f, false, 0, 8), "interval 0 is off");
        }

        [Test]
        public void ReinforcementStopsAtTheCap()
        {
            Assert.IsTrue(BossReinforcementRules.ShouldSpawn(25f, 0f, 20f, false, 7, 8));
            Assert.IsFalse(BossReinforcementRules.ShouldSpawn(25f, 0f, 20f, false, 8, 8));
            Assert.IsFalse(BossReinforcementRules.ShouldSpawn(25f, 0f, 20f, true, 9, 8));
        }

        [Test]
        public void ReinforcementComesFasterWhenEnraged()
        {
            Assert.IsFalse(BossReinforcementRules.ShouldSpawn(12f, 0f, 20f, false, 0, 8));
            Assert.IsTrue(BossReinforcementRules.ShouldSpawn(12f, 0f, 20f, true, 0, 8));
            Assert.IsFalse(BossReinforcementRules.ShouldSpawn(11.9f, 0f, 20f, true, 0, 8));
            Assert.IsTrue(BossReinforcementRules.ShouldSpawn(8f, 0f, 8f, true, 0, 8), "a shorter interval is not lengthened");
        }

        [Test]
        public void ReinforcementGroupsRotate()
        {
            Assert.AreEqual(new[] { 0, 1, 2, 0, 1 }, new[]
            {
                BossReinforcementRules.NextGroupIndex(0, 3), BossReinforcementRules.NextGroupIndex(1, 3), BossReinforcementRules.NextGroupIndex(2, 3),
                BossReinforcementRules.NextGroupIndex(3, 3), BossReinforcementRules.NextGroupIndex(4, 3),
            });
            Assert.AreEqual(0, BossReinforcementRules.NextGroupIndex(7, 1));
            Assert.AreEqual(-1, BossReinforcementRules.NextGroupIndex(0, 0));
        }

        // The controller sets both the phase clock and the last spawn to 0 at a phase start, so a new
        // phase always waits the full interval, whatever the old phase's timer held.
        [Test]
        public void ReinforcementTimerResetsOnPhaseChange()
        {
            Assert.IsTrue(BossReinforcementRules.ShouldSpawn(38f, 18f, 20f, false, 0, 8), "old phase was due");
            Assert.IsFalse(BossReinforcementRules.ShouldSpawn(0.02f, 0f, 20f, false, 0, 8), "new phase starts over");
        }

        [Test]
        public void CoopScalesHelperCounts()
        {
            Assert.AreEqual(3, BossReinforcementRules.ScaledCount(3, 1f));
            Assert.AreEqual(5, BossReinforcementRules.ScaledCount(3, 1.7f));
            Assert.AreEqual(5, BossReinforcementRules.ScaledCount(2, 2.3f));
            Assert.AreEqual(2, BossReinforcementRules.ScaledCount(1, 2.3f));
            Assert.AreEqual(1, BossReinforcementRules.ScaledCount(1, 0.2f), "never below one");
            Assert.AreEqual(0, BossReinforcementRules.ScaledCount(0, 2.3f));
        }

        private static readonly string[] PhaseAssets =
        {
            "BossPhase_01", "BossPhase_02", "BossPhase_Stage2_P1", "BossPhase_Stage2_P2", "BossPhase_Stage3_P1",
            "BossPhase_Stage3_P2", "BossPhase_Stage4_P1", "BossPhase_Stage4_P2", "BossPhase_Stage5_P1", "BossPhase_Stage5_P2",
        };

        [Test]
        public void EveryBossPhaseHasAHelperGroup()
        {
            foreach (var name in PhaseAssets)
            {
                var phase = AssetDatabase.LoadAssetAtPath<BossPhaseData>("Assets/ScriptableObjects/Gameplay/Bosses/" + name + ".asset");
                Assert.IsNotNull(phase, name);
                Assert.IsTrue(phase.HelperSpawnGroups != null && System.Array.Exists(phase.HelperSpawnGroups, g => g != null && g.EnemyData != null && g.Count > 0), name + " helpers");
                Assert.IsTrue(phase.ReinforcementGroups != null && phase.ReinforcementGroups.Length > 0
                    && System.Array.TrueForAll(phase.ReinforcementGroups, g => g != null && g.EnemyData != null && g.Count > 0), name + " reinforcements");
                Assert.AreEqual(20f, phase.ReinforcementIntervalSeconds, name);
                Assert.AreEqual(8, phase.ReinforcementCap, name);
            }
        }
    }
}
