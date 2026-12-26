using System.Linq;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // ARENA_EVENTS_2026-12-09 §5.
    public sealed class ArenaEventRollTests
    {
        private static readonly bool[] SevenPlain = new bool[7];

        [Test]
        public void NeverInTheFirstTwoWaves()
        {
            for (var seed = 1; seed <= 2000; seed++)
            {
                Assert.IsFalse(ArenaEventRules.Rolls(seed, 2, 0, 0, SevenPlain, 1f));
                Assert.IsFalse(ArenaEventRules.Rolls(seed, 2, 0, 1, SevenPlain, 1f));
            }

            Assert.IsTrue(ArenaEventRules.Rolls(7, 2, 0, 2, SevenPlain, 1f), "wave 3 can roll");
        }

        [Test]
        public void NeverInEliteOrBossWaves()
        {
            var elite = new bool[7];
            elite[4] = true;

            for (var seed = 1; seed <= 2000; seed++)
            {
                Assert.IsFalse(ArenaEventRules.Rolls(seed, 3, 0, 4, elite, 1f), "elite wave 5");
                Assert.IsFalse(ArenaEventRules.Rolls(seed, 3, 0, 7, elite, 1f), "the boss, past the waves");
                Assert.IsFalse(ArenaEventRules.Rolls(seed, 3, 0, 3, null, 1f), "no wave list");
            }
        }

        [Test]
        public void NeverTwiceInARow()
        {
            var events = 0;

            for (var seed = 1; seed <= 3000; seed++)
            {
                for (var wave = 3; wave < 7; wave++)
                {
                    var now = ArenaEventRules.Rolls(seed, 1, 0, wave, SevenPlain, 0.5f);
                    events += now ? 1 : 0;
                    Assert.IsFalse(now && ArenaEventRules.Rolls(seed, 1, 0, wave - 1, SevenPlain, 0.5f), "seed " + seed + " wave " + wave);
                }
            }

            Assert.Greater(events, 1000);

            // At chance 1 the waves alternate: 3, 5, 7.
            Assert.AreEqual(new[] { true, false, true, false, true },
                new[] { 2, 3, 4, 5, 6 }.Select(wave => ArenaEventRules.Rolls(11, 1, 0, wave, SevenPlain, 1f)).ToArray());
        }

        [Test]
        public void ChanceHoldsOverManySeeds()
        {
            // Wave 3 has no wave before it that can roll, so its rate is the chance itself.
            var rolled = 0;

            for (var seed = 1; seed <= 10000; seed++)
            {
                rolled += ArenaEventRules.Rolls(seed * 7 + 13, 2, 0, 2, SevenPlain, 0.3f) ? 1 : 0;
            }

            Assert.That(rolled, Is.InRange(2700, 3300));

            // Neighbouring waves draw independently: both under 0.3 about 9 % of the time, not tied together.
            var both = 0;

            for (var seed = 1; seed <= 10000; seed++)
            {
                var third = ArenaEventRules.Draws(seed, 2, 0, 2).NextDouble() < 0.3;
                var fourth = ArenaEventRules.Draws(seed, 2, 0, 3).NextDouble() < 0.3;
                both += third && fourth ? 1 : 0;
            }

            Assert.That(both, Is.InRange(750, 1050));
        }

        [Test]
        public void HeatZeroHalvesOutsideEndless()
        {
            Assert.AreEqual(0.15f, ArenaEventRules.Chance(0.3f, 2, false, false, 0, true), 1e-5f);
            Assert.AreEqual(0.3f, ArenaEventRules.Chance(0.3f, 2, false, false, 1, true), 1e-5f);
            Assert.AreEqual(0.3f, ArenaEventRules.Chance(0.3f, 2, false, true, 0, true), 1e-5f, "Endless keeps the full chance");
        }

        [Test]
        public void TutorialAndFirstRunStageOneRollNothing()
        {
            Assert.AreEqual(0f, ArenaEventRules.Chance(0.3f, 2, true, false, 3, true));
            Assert.AreEqual(0f, ArenaEventRules.Chance(0.3f, 1, false, false, 3, false));
            Assert.AreEqual(0.3f, ArenaEventRules.Chance(0.3f, 2, false, false, 3, false), 1e-5f, "only Stage 1 waits");

            for (var seed = 1; seed <= 500; seed++)
            {
                Assert.IsFalse(ArenaEventRules.Rolls(seed, 1, 0, 2, SevenPlain, 0f));
            }
        }

        [Test]
        public void SameSeedSameRoll()
        {
            for (var seed = 1; seed <= 500; seed++)
            {
                for (var wave = 2; wave < 7; wave++)
                {
                    Assert.AreEqual(ArenaEventRules.Rolls(seed, 4, 2, wave, SevenPlain, 0.3f), ArenaEventRules.Rolls(seed, 4, 2, wave, SevenPlain, 0.3f));
                    var delay = ArenaEventRules.StartDelay(seed, 4, 2, wave, 8f, 15f);
                    Assert.AreEqual(delay, ArenaEventRules.StartDelay(seed, 4, 2, wave, 8f, 15f));
                    Assert.That(delay, Is.InRange(8f, 15f));
                }
            }

            // The Endless round is in the hash: some seed rolls differently in another round.
            var differs = false;

            for (var seed = 1; seed <= 200 && !differs; seed++)
            {
                differs = ArenaEventRules.Rolls(seed, 4, 0, 2, SevenPlain, 0.3f) != ArenaEventRules.Rolls(seed, 4, 1, 2, SevenPlain, 0.3f);
            }

            Assert.IsTrue(differs);
        }

        [Test]
        public void OldRollsUnchanged()
        {
            // The layout, gate seed and mirror bit for fixed seeds, as 0.3.0 + A rolled them.
            UnityEngine.Random.InitState(4242);
            var cardDraws = new[] { UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value };
            UnityEngine.Random.InitState(4242);

            for (var seed = 1; seed <= 300; seed++)
            {
                for (var wave = 0; wave < 7; wave++)
                {
                    ArenaEventRules.Rolls(seed, 1 + seed % 5, seed % 3, wave, SevenPlain, 0.3f);
                    ArenaEventRules.StartDelay(seed, 1 + seed % 5, seed % 3, wave, 8f, 15f);
                }
            }

            // UnityEngine.Random (cards, weapons, the offline layout roll) did not move.
            Assert.AreEqual(cardDraws, new[] { UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value });
            Assert.AreEqual((0, 202261526, false), ArenaLayoutRuntime.RollShared(12345, 2, 0, 3, false));
            Assert.AreEqual((1, 1446204535, false), ArenaLayoutRuntime.RollShared(987654321, 4, 1, 3, false));
            Assert.AreEqual((2, 162727971, true), ArenaLayoutRuntime.RollShared(42, 1, 0, 3, false));
        }

        [Test]
        public void EveryStageHasItsEvent()
        {
            for (var stage = 1; stage <= 5; stage++)
            {
                var data = AssetDatabase.LoadAssetAtPath<StageData>("Assets/ScriptableObjects/Gameplay/Waves/Stage_0" + stage + ".asset");
                Assert.IsNotNull(data, "Stage_0" + stage);
                var arenaEvent = data.ArenaEvent;
                Assert.IsNotNull(arenaEvent, "Stage_0" + stage + " has no event");
                Assert.AreEqual((ArenaEventKind)stage, arenaEvent.Kind, "Stage_0" + stage);
                Assert.IsFalse(string.IsNullOrWhiteSpace(arenaEvent.DisplayNameDe), arenaEvent.name + " German name");
                Assert.IsFalse(string.IsNullOrWhiteSpace(arenaEvent.EventId), arenaEvent.name + " id");
                Assert.IsNotNull(arenaEvent.WarningCue, arenaEvent.name + " warning cue");
                Assert.AreEqual(0.3f, arenaEvent.Chance, 1e-5f, arenaEvent.name);
            }
        }

        // Core Flux's pull (slice 18 E2): it stops short of whatever lies in the way, and a step too short to
        // read is no step.
        [Test]
        public void PullStopsShortOfWhatIsInTheWay()
        {
            Assert.AreEqual(1f, Heartforge.Gameplay.Enemies.EnemyRuntimeController.PullLength(1f, float.MaxValue), 1e-5f);
            Assert.AreEqual(0.55f, Heartforge.Gameplay.Enemies.EnemyRuntimeController.PullLength(1f, 0.6f), 1e-5f);
            Assert.AreEqual(0f, Heartforge.Gameplay.Enemies.EnemyRuntimeController.PullLength(1f, 0.2f));
            Assert.AreEqual(0f, Heartforge.Gameplay.Enemies.EnemyRuntimeController.PullLength(1f, 0f));
        }
    }
}
