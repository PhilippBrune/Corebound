using Heartforge.Gameplay.Bosses;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // The geometry behind the boss signature attacks (BOSS_ATTACKS_2026-11-04).
    public sealed class BossSignatureMathTests
    {
        [Test]
        public void RingWithGap_LeavesOutOnlyTheShotsFacingTheGap()
        {
            var bearings = BossSignatureMath.RingWithGap(18, 90f, 50f);

            Assert.AreEqual(16, bearings.Count);

            foreach (var bearing in bearings)
            {
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(bearing, 90f)), 25f);
            }
        }

        [Test]
        public void RingWithGap_WithoutGapKeepsEveryShot()
        {
            Assert.AreEqual(12, BossSignatureMath.RingWithGap(12, 0f, 0f).Count);
        }

        [Test]
        public void DistanceToSegment_MeasuresToTheLineNotItsEnds()
        {
            var from = new Vector2(0f, 0f);
            var to = new Vector2(10f, 0f);

            Assert.AreEqual(2f, BossSignatureMath.DistanceToSegment(new Vector2(5f, 2f), from, to), 1e-4f);
            Assert.AreEqual(5f, BossSignatureMath.DistanceToSegment(new Vector2(13f, 4f), from, to), 1e-4f);
            Assert.AreEqual(1f, BossSignatureMath.DistanceToSegment(new Vector2(0f, 1f), from, from), 1e-4f);
        }

        [Test]
        public void IsInLane_CoversTheStripAheadOnly()
        {
            var origin = Vector2.zero;
            var direction = new Vector2(1f, 1f);

            Assert.IsTrue(BossSignatureMath.IsInLane(new Vector2(3f, 3f), origin, direction, 9f, 0.9f));
            Assert.IsTrue(BossSignatureMath.IsInLane(new Vector2(3.2f, 2.9f), origin, direction, 9f, 0.9f));
            Assert.IsFalse(BossSignatureMath.IsInLane(new Vector2(3f, 1f), origin, direction, 9f, 0.9f), "beside the lane");
            Assert.IsFalse(BossSignatureMath.IsInLane(new Vector2(-1f, -1f), origin, direction, 9f, 0.9f), "behind the origin");
            Assert.IsFalse(BossSignatureMath.IsInLane(new Vector2(7f, 7f), origin, direction, 9f, 0.9f), "past its end");
        }

        [Test]
        public void AngleAndDirection_RoundTrip()
        {
            var direction = BossSignatureMath.DirectionOf(135f);

            Assert.AreEqual(135f, BossSignatureMath.AngleOf(direction), 1e-3f);
        }

        // Owner 2026-12-06: the Siphon never heals above the health the boss had when the cast began.
        [Test]
        public void SiphonHeal_NeverAboveTheHealthAtCastStart()
        {
            Assert.AreEqual(0.005f, BossSignatureMath.SiphonHeal(0.6f, 0.5f, 0.005f), 1e-6f, "far below: the full tick");
            Assert.AreEqual(0.002f, BossSignatureMath.SiphonHeal(0.6f, 0.598f, 0.005f), 1e-6f, "close: only the gap");
            Assert.AreEqual(0f, BossSignatureMath.SiphonHeal(0.6f, 0.6f, 0.005f), "at the cap: nothing");
            Assert.AreEqual(0f, BossSignatureMath.SiphonHeal(0.6f, 0.7f, 0.005f), "above it: nothing, and never negative");

            // A whole 6 s tether untouched: the boss ends where it began.
            var health = 0.6f;

            for (var tick = 0; tick < 12; tick++)
            {
                health += BossSignatureMath.SiphonHeal(0.6f, health, 0.005f);
            }

            Assert.AreEqual(0.6f, health, 1e-6f);
        }

        [Test]
        public void Enrage_StartsAtThreeMinutesOfFight()
        {
            Assert.IsFalse(BossSignatureMath.IsEnraged(179.9f));
            Assert.IsTrue(BossSignatureMath.IsEnraged(180f));
            Assert.AreEqual(1.5f, BossSignatureMath.EnrageDamageMultiplier);
            Assert.AreEqual(1.3f, BossSignatureMath.EnrageAttackRateMultiplier);
        }
    }
}
