using System.Collections.Generic;
using System.Linq;
using Heartforge.Gameplay.Arena;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // 0.4.4 G2: the gates roll with every burst, a one-burst wave is split without losing an enemy, and the
    // Salvage Cache lies well away from every player.
    public sealed class RollingGateTests
    {
        private static readonly int[] OneGate = { 1 };

        [Test]
        public void GateOrder_IsTheSameForTheSameSeed_WhateverTheBurstCount()
        {
            for (var seed = 1; seed <= 50; seed++)
            {
                var plan = ArenaLayoutRuntime.RollGateOrder(seed, 4, new[] { 0, 2 }, 6);
                var again = ArenaLayoutRuntime.RollGateOrder(seed, 4, new[] { 0, 2 }, 3);

                for (var burst = 0; burst < again.Count; burst++)
                {
                    CollectionAssert.AreEqual(plan[burst], again[burst], "seed " + seed + " burst " + burst);
                }
            }
        }

        [Test]
        public void EveryBurst_ClosesOneGate_AndOpensOneThatWasClosed()
        {
            for (var gateCount = 2; gateCount <= 4; gateCount++)
            {
                for (var openCount = 1; openCount < gateCount; openCount++)
                {
                    for (var seed = 1; seed <= 50; seed++)
                    {
                        var plan = ArenaLayoutRuntime.RollGateOrder(seed, gateCount, Enumerable.Range(0, openCount).ToArray(), 6);

                        for (var burst = 1; burst < plan.Count; burst++)
                        {
                            Assert.AreEqual(openCount, plan[burst].Distinct().Count());
                            Assert.AreEqual(1, plan[burst].Except(plan[burst - 1]).Count(), "one gate opens");
                            Assert.IsFalse(plan[burst - 1].Contains(plan[burst][0]), "the first group's gate is the new one");
                        }
                    }
                }
            }
        }

        [Test]
        public void OneOpenGateOfThree_VisitsEveryGateBeforeReturning()
        {
            for (var seed = 1; seed <= 50; seed++)
            {
                var plan = ArenaLayoutRuntime.RollGateOrder(seed, 3, OneGate, 3);
                Assert.AreEqual(3, plan.Select(open => open[0]).Distinct().Count());
            }
        }

        [Test]
        public void EveryGateOpen_OnlyTheOrderRotates()
        {
            var plan = ArenaLayoutRuntime.RollGateOrder(7, 3, new[] { 0, 1, 2 }, 4);

            for (var burst = 1; burst < plan.Count; burst++)
            {
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, plan[burst]);
                Assert.AreEqual(plan[burst - 1][2], plan[burst][0]);
            }
        }

        [Test]
        public void SplitWave_KeepsEveryEnemy_AndFillsBothBursts()
        {
            // Stage 1's one-burst waves as authored, and Wave 1 at the least and most its count varies to.
            foreach (var wave in new[] { new[] { 3 }, new[] { 3, 2 }, new[] { 2, 1 }, new[] { 2 }, new[] { 4 } })
            {
                var first = 0;
                var second = 0;

                for (var group = 0; group < wave.Length; group++)
                {
                    var half = WaveManager.FirstHalf(wave[group], group);
                    Assert.That(half, Is.InRange(0, wave[group]));
                    first += half;
                    second += wave[group] - half;
                }

                Assert.AreEqual(wave.Sum(), first + second);
                Assert.Greater(first, 0);
                Assert.Greater(second, 0);
            }
        }

        [Test]
        public void Cache_LiesTenMetresFromEveryPlayer()
        {
            var spots = new List<Vector2> { new Vector2(0f, 0f), new Vector2(9f, 0f), new Vector2(11f, 0f), new Vector2(-11f, 0f) };
            var players = new List<Vector2> { Vector2.zero, new Vector2(-8f, 0f) };

            foreach (var roll in new[] { 0f, 0.5f, 1f })
            {
                Assert.AreEqual(new Vector2(11f, 0f), ArenaObjectiveService.PickSpot(spots, players, roll));
            }
        }

        [Test]
        public void Cache_WithNoSpotFarEnough_TakesTheFarthest()
        {
            var spots = new List<Vector2> { new Vector2(2f, 0f), new Vector2(7f, 0f), new Vector2(-4f, 0f) };

            Assert.AreEqual(new Vector2(7f, 0f), ArenaObjectiveService.PickSpot(spots, new List<Vector2> { Vector2.zero }, 0.9f));
        }

        [Test]
        public void CacheChance_StartsAtSixtyPercent_AndStopsAtNinety()
        {
            var cache = AssetDatabase.LoadAssetAtPath<ArenaObjectiveData>("Assets/ScriptableObjects/Gameplay/Arena/ArenaObjective_SalvageCache.asset");

            Assert.AreEqual(0.6f, cache.ResolveSpawnChance(1), 0.001f);
            Assert.AreEqual(0.8f, cache.ResolveSpawnChance(3), 0.001f);
            Assert.AreEqual(0.9f, cache.ResolveSpawnChance(5), 0.001f);
            Assert.AreEqual(0.4f, cache.ScrapFractionOfWaveBudget, 0.001f);
        }
    }
}
