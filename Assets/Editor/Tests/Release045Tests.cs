using System.Linq;
using Heartforge.Gameplay.Arena;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Waves;
using Heartforge.Gameplay.Weapons;
using Heartforge.SaveSystem;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // 0.4.5: the bugs B1-B14 and the balance picks (OPEN_TOPICS, 2026-12-26).
    public sealed class Release045Tests
    {
        [TearDown]
        public void TearDown()
        {
            EndlessMarket.Load(null);
            RepairState.Load(null);
        }

        [Test]
        public void Temper_FollowsItsCopy_WhenTwoSlotsSwap()
        {
            var save = new RunSaveData();
            save.SetEndlessProgress(2, 5);
            save.SetMarket(new[] { EndlessMarket.TemperKey(1, "rapid"), EndlessMarket.TemperKey(3, "beam") }, new string[0], 0);
            EndlessRulesTests.MarkEndless(save);
            EndlessMarket.Load(save);
            var tier = WeaponTierRules.MaxTier;
            var step = EndlessMarket.TemperMultiplier(1, "rapid", tier);
            Assert.Greater(step, 1f);

            EndlessMarket.SwapTempers(null, 1, 3);

            Assert.AreEqual(step, EndlessMarket.TemperMultiplier(3, "rapid", tier), 1e-4f);
            Assert.AreEqual(step, EndlessMarket.TemperMultiplier(1, "beam", tier), 1e-4f);
            Assert.AreEqual(1f, EndlessMarket.TemperMultiplier(1, "rapid", tier), 1e-4f, "the old slot");
        }

        [Test]
        public void CacheBudget_GrowsWithTheWavesRealSize()
        {
            Assert.AreEqual(100, ArenaObjectiveService.ScaledBudget(100, 10, 10));
            Assert.AreEqual(250, ArenaObjectiveService.ScaledBudget(100, 10, 25));
            Assert.AreEqual(0, ArenaObjectiveService.ScaledBudget(100, 0, 25));
        }

        [Test]
        public void Repairs_SurviveContinue_AndEndWithTheRun()
        {
            var save = new RunSaveData();
            RepairState.Load(null);
            RepairState.CoreRepairs = 3;
            RepairState.PlayerRepairs = 2;
            RepairState.ClassFreeRepairUsed = true;
            RepairState.FieldRepairStage = 4;
            RepairState.Write(save);
            RepairState.Load(null);
            Assert.AreEqual(0, RepairState.CoreRepairs);

            RepairState.Load(JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(save)));
            Assert.AreEqual(3, RepairState.CoreRepairs);
            Assert.AreEqual(2, RepairState.PlayerRepairs);
            Assert.IsTrue(RepairState.ClassFreeRepairUsed);
            Assert.AreEqual(4, RepairState.FieldRepairStage);

            save.SetInactive();
            RepairState.Load(save);
            Assert.AreEqual(0, RepairState.CoreRepairs + RepairState.PlayerRepairs + RepairState.FieldRepairStage);
            Assert.IsFalse(RepairState.ClassFreeRepairUsed);
        }

        [Test]
        public void NoGate_StaysClosedForMoreThanTwoWaves()
        {
            foreach (var (gates, count) in new[] { (3, 1), (3, 2), (4, 2), (4, 3) })
            {
                for (var seed = 1; seed <= 200; seed++)
                {
                    var random = new System.Random(seed);
                    var closedFor = new int[gates];

                    for (var wave = 1; wave <= 10; wave++)
                    {
                        var open = ArenaLayoutRuntime.PickOpenGates(random, gates, count, closedFor);
                        Assert.AreEqual(count, open.Distinct().Count());

                        for (var gate = 0; gate < gates; gate++)
                        {
                            closedFor[gate] = open.Contains(gate) ? 0 : closedFor[gate] + 1;
                            Assert.LessOrEqual(closedFor[gate], 2, gates + " gates, " + count + " open, seed " + seed + ", wave " + wave);
                        }
                    }
                }
            }
        }

        [Test]
        public void SupportTower_CarriesEveryWeaponStatus()
        {
            var tower = AssetDatabase.LoadAssetAtPath<TowerData>("Assets/ScriptableObjects/Gameplay/Towers/Tower_Support.asset");
            Assert.IsTrue(tower.SpreadsWeaponStatuses);

            Assert.AreEqual(CombatHitEffects.Burn | CombatHitEffects.Shock, StatusSources.HitEffectsOf(StatusSourceFlags.Burn | StatusSourceFlags.Shock));
            Assert.AreEqual(CombatHitEffects.Poison | CombatHitEffects.Bleed, StatusSources.HitEffectsOf(StatusSourceFlags.Poison | StatusSourceFlags.Bleed));
            Assert.AreEqual(CombatHitEffects.None, StatusSources.HitEffectsOf(StatusSourceFlags.Freeze), "Freeze is the hit's own status");
        }

        [Test]
        public void OnlyLightEnemies_ArePushed()
        {
            Assert.IsTrue(EnemyRuntimeController.CanBePushed(EnemyRoleType.Chaser, false));
            Assert.IsFalse(EnemyRuntimeController.CanBePushed(EnemyRoleType.Chaser, true), "an elite");
            Assert.AreEqual(3, System.Enum.GetValues(typeof(EnemyRoleType)).Cast<EnemyRoleType>().Count(role => EnemyRuntimeController.CanBePushed(role, false)));
        }

        [Test]
        public void ThreeCopies_KeepTheDamageOfTwo()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/ScriptableObjects/Gameplay/Weapons" }))
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.GreaterOrEqual(Damage(weapon, 3), Damage(weapon, 2), weapon.name);
            }
        }

        private static float Damage(WeaponData weapon, int copies)
        {
            var tier = weapon.SetBonuses.First(bonus => bonus.RequiredCopies == copies);
            return tier.Effects.Where(effect => effect.Target == WeaponModifierTarget.DamageMultiplier).Select(effect => effect.Value).DefaultIfEmpty(1f).First();
        }
    }
}
