using System.Reflection;
using Heartforge.Gameplay.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // STATUS_EFFECTS_2026-11-12: Poison grows 5 % every 5th tick up to +50 % and keeps it when
    // re-applied; Bleed ticks five times, then lands one hit worth two ticks, and only then ends.
    public sealed class StatusEffectRuleTests
    {
        private static StatusEffectData Make(StatusEffectType type, float duration, float interval, float damage)
        {
            var data = ScriptableObject.CreateInstance<StatusEffectData>();
            Set(data, "_effectType", type);
            Set(data, "_durationSeconds", duration);
            Set(data, "_tickIntervalSeconds", interval);
            Set(data, "_tickDamage", damage);
            return data;
        }

        private static void Set(object target, string field, object value)
        {
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        }

        [Test]
        public void Poison_GrowsByFivePercentAfterEveryFifthTick()
        {
            var poison = new StatusEffectRuntime(Make(StatusEffectType.Poison, 100f, 0.5f, 1f));

            for (var tick = 1; tick <= 5; tick++)
            {
                Assert.AreEqual(1f, poison.Advance(0.5f), 1e-4f, "tick " + tick);
            }

            Assert.AreEqual(1, poison.PoisonSteps);
            Assert.AreEqual(1.05f, poison.Advance(0.5f), 1e-4f, "the tick after the step");
        }

        [Test]
        public void Poison_StopsGrowingAtFiftyPercent()
        {
            var poison = new StatusEffectRuntime(Make(StatusEffectType.Poison, 1000f, 0.5f, 1f));
            var last = 0f;

            for (var tick = 0; tick < 80; tick++)
            {
                last = poison.Advance(0.5f);
            }

            Assert.AreEqual(StatusEffectRuntime.PoisonMaxSteps, poison.PoisonSteps);
            Assert.AreEqual(1.5f, last, 1e-4f);
        }

        [Test]
        public void Poison_KeepsGrowthAndProgressWhenReapplied()
        {
            var data = Make(StatusEffectType.Poison, 4f, 0.5f, 1f);
            var first = new StatusEffectRuntime(data);

            for (var tick = 0; tick < 7; tick++)
            {
                first.Advance(0.5f);
            }

            // One step reached, two ticks towards the next.
            var second = new StatusEffectRuntime(data, 1f, first);
            Assert.AreEqual(1, second.PoisonSteps);

            for (var tick = 0; tick < 3; tick++)
            {
                second.Advance(0.5f);
            }

            Assert.AreEqual(2, second.PoisonSteps, "the 10th tick overall is a step, across the re-application");
        }

        [Test]
        public void Bleed_TicksFiveTimesThenHitsDoubleAndEnds()
        {
            var bleed = new StatusEffectRuntime(Make(StatusEffectType.Bleed, 2.5f, 0.5f, 0.4f));
            var total = 0f;

            for (var tick = 1; tick <= 4; tick++)
            {
                total += bleed.Advance(0.5f);
                Assert.AreEqual(0f, bleed.TakeBurst(), "no burst before the fifth tick");
                Assert.IsFalse(bleed.IsExpired);
            }

            total += bleed.Advance(0.5f);
            Assert.AreEqual(5, bleed.Ticks);
            Assert.AreEqual(0.8f, bleed.TakeBurst(), 1e-4f);
            Assert.AreEqual(0f, bleed.TakeBurst(), "the burst lands once");
            Assert.IsTrue(bleed.IsExpired);
            Assert.AreEqual(2f, total, 1e-4f);
        }

        [Test]
        public void Bleed_IsNotCutShortByItsClock()
        {
            // A duration that runs out before the fifth tick must not swallow the closing hit.
            var bleed = new StatusEffectRuntime(Make(StatusEffectType.Bleed, 1f, 0.5f, 0.4f));

            for (var tick = 0; tick < 5; tick++)
            {
                bleed.Advance(0.5f);
            }

            Assert.AreEqual(0.8f, bleed.TakeBurst(), 1e-4f);
        }

        // STATUS_BALANCE_2026-11-22 A: a tick is a share of the applying hit, the flat value its floor.
        [Test]
        public void Tick_ScalesWithTheApplyingHit_AboveTheFlatFloor()
        {
            var burn = Make(StatusEffectType.Burn, 2f, 0.5f, 0.5f);
            Set(burn, "_hitShare", 0.06f);

            Assert.AreEqual(6f, new StatusEffectRuntime(burn, 1f, null, 100f).Advance(0.5f), 1e-4f, "6 % of a 100 hit");
            Assert.AreEqual(0.5f, new StatusEffectRuntime(burn, 1f, null, 2f).Advance(0.5f), 1e-4f, "a weak hit keeps the floor");
            Assert.AreEqual(0.5f, new StatusEffectRuntime(burn).Advance(0.5f), 1e-4f, "an arena status ticks at the floor");
        }

        [Test]
        public void Repoisoning_KeepsTheStrongerHit()
        {
            var data = Make(StatusEffectType.Poison, 4f, 0.5f, 0.35f);
            Set(data, "_hitShare", 0.04f);
            var strong = new StatusEffectRuntime(data, 1f, null, 200f);
            var weaker = new StatusEffectRuntime(data, 1f, strong, 10f);

            Assert.AreEqual(200f, weaker.AppliedHit, 1e-4f);
            Assert.AreEqual(8f, weaker.Advance(0.5f), 1e-4f);
        }

        [Test]
        public void PoisonedElite_TakesDamageAsIfItsExtraHealthWereHalved()
        {
            Assert.AreEqual(1.8f / 1.4f, CombatHitReceiver.PoisonedEliteFactor(1.8f), 1e-4f);
            Assert.AreEqual(1f, CombatHitReceiver.PoisonedEliteFactor(1f), 1e-4f);
        }
    }
}
