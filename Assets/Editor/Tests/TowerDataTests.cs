using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Towers;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-09 C1 (D7, data follows the text) and C4 (the build card shows the built tower's numbers).
    public sealed class TowerDataTests
    {
        private const string Folder = "Assets/ScriptableObjects/Gameplay/Towers/";

        private static TowerData Load(string name)
        {
            var tower = AssetDatabase.LoadAssetAtPath<TowerData>(Folder + name + ".asset");
            Assert.IsNotNull(tower, name);
            return tower;
        }

        [Test]
        public void Ballista_HasTheBestSingleTargetDps()
        {
            var ballista = Load("Tower_Ballista").DamagePerSecond;

            Assert.Greater(ballista, Load("Tower_Sentinel").DamagePerSecond);
            Assert.Greater(ballista, Load("Tower_Mortar").DamagePerSecond);
            Assert.Greater(ballista, Load("Tower_Support").DamagePerSecond);
        }

        [Test]
        public void Support_DealsAlmostNoDamage()
        {
            Assert.Less(Load("Tower_Support").DamagePerSecond, 0.5f);
        }

        [Test]
        public void Mortar_Splashes()
        {
            var mortar = Load("Tower_Mortar");

            Assert.Greater(mortar.SplashRadius, 1f);
            Assert.Greater(mortar.SplashDamageShare, 0f);
            Assert.AreEqual(0f, Load("Tower_Ballista").SplashRadius);
        }

        // A tower and a player weapon sharing one profile meant a weapon change moved the tower too.
        [Test]
        public void TowersDoNotShareThePlayersDamageProfiles()
        {
            foreach (var name in new[] { "Tower_Ballista", "Tower_Sentinel", "Tower_Mortar", "Tower_Support" })
            {
                StringAssert.DoesNotStartWith("DamageProfile_Player", Load(name).DamageProfile.name, name);
            }
        }

        [Test]
        public void PreviewDps_IsTheBaseDpsTimesTheCardPool()
        {
            var ballista = Load("Tower_Ballista");

            Assert.AreEqual(ballista.DamagePerSecond, TowerRuntimeController.PreviewDps(ballista, 1f, TowerSlotTrait.Standard), 0.0001f);
            Assert.AreEqual(ballista.DamagePerSecond * 1.5f, TowerRuntimeController.PreviewDps(ballista, 1.5f, TowerSlotTrait.Standard), 0.0001f);
            Assert.AreEqual(ballista.DamagePerSecond * 1.1f, TowerRuntimeController.PreviewDps(ballista, 1f, TowerSlotTrait.Overclocked), 0.0001f);
        }

        // R3 (owner 2026-12-14): the Ballista hits a boss in full, every other tower at the boss's share.
        // The asset's id is checked too: a renamed id would silently put the Ballista back at 35 %.
        [Test]
        public void BossTowerHitShare_ExemptsOnlyTheBallista()
        {
            Assert.AreEqual(CombatHitReceiver.BallistaTowerId, Load("Tower_Ballista").TowerId);
            Assert.AreEqual(1f, CombatHitReceiver.BossTowerHitShare(Load("Tower_Ballista").TowerId, 0.35f));

            foreach (var name in new[] { "Tower_Sentinel", "Tower_Mortar", "Tower_Support" })
            {
                Assert.AreEqual(0.35f, CombatHitReceiver.BossTowerHitShare(Load(name).TowerId, 0.35f), name);
            }

            Assert.AreEqual(0.35f, CombatHitReceiver.BossTowerHitShare(null, 0.35f));
        }
    }
}
