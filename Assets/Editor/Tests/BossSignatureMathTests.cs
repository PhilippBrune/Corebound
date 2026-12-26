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

        // R2.5: the beam strikes what it swept over since the last tick, not only where it now stands.
        [Test]
        public void IsInBeamSweep_CoversTheWedgeSinceTheLastTick()
        {
            var origin = Vector2.zero;

            Assert.IsTrue(BossSignatureMath.IsInBeamSweep(BossSignatureMath.DirectionOf(5f) * 8f, origin, 0f, 9f, 9f, 0.7f), "far out, inside the wedge");
            Assert.IsTrue(BossSignatureMath.IsInBeamSweep(BossSignatureMath.DirectionOf(2f) * 8f, origin, 355f, 364f, 9f, 0.7f), "wedge across 360");
            Assert.IsTrue(BossSignatureMath.IsInBeamSweep(BossSignatureMath.DirectionOf(9.5f) * 3f, origin, 0f, 9f, 9f, 0.7f), "on the lane's body width");
            Assert.IsFalse(BossSignatureMath.IsInBeamSweep(BossSignatureMath.DirectionOf(20f) * 8f, origin, 0f, 9f, 9f, 0.7f), "not reached yet");
            Assert.IsFalse(BossSignatureMath.IsInBeamSweep(BossSignatureMath.DirectionOf(-5f) * 8f, origin, 0f, 9f, 9f, 0.7f), "already passed last tick");
            Assert.IsFalse(BossSignatureMath.IsInBeamSweep(BossSignatureMath.DirectionOf(5f) * 9.5f, origin, 0f, 9f, 9f, 0.7f), "past the lane's end");
        }

        // R2.8 (owner 2026-12-22): from the middle of a Volley's field a player walks out within the windup.
        [Test]
        public void VolleyField_IsEscapableFromItsMiddleWithinTheWindup()
        {
            var player = UnityEditor.AssetDatabase.LoadAssetAtPath<Heartforge.Gameplay.Player.PlayerData>("Assets/ScriptableObjects/Gameplay/Player/PlayerData_Default.asset");
            Assert.IsNotNull(player);
            var checkedPhases = 0;

            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:BossData"))
            {
                var boss = UnityEditor.AssetDatabase.LoadAssetAtPath<BossData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));

                foreach (var phase in boss.Phases)
                {
                    var pattern = phase != null ? phase.AttackPatternData : null;

                    if (pattern == null || pattern.AttackShape != BossAttackShape.Volley)
                    {
                        continue;
                    }

                    checkedPhases++;
                    var reach = player.MoveSpeed * pattern.WindupSeconds;
                    Assert.LessOrEqual(BossRuntimeController.VolleyFieldHalfWidth(pattern), reach + 1e-3f,
                        boss.name + " / " + phase.name + ": half-width against " + reach.ToString("0.00") + " m of walking");
                }
            }

            Assert.Greater(checkedPhases, 0, "no boss uses the Volley");
        }

        // R1 (0.4.3): from the middle of a boss's ring a player reacts, then walks out before it fires.
        // Enrage and Heat only shorten the pause between attacks, never a windup.
        private const float RingReactionSeconds = 0.3f;

        [Test]
        public void RingField_IsEscapableFromItsMiddleWithinTheWindup()
        {
            var checkedPhases = 0;

            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:BossData"))
            {
                var boss = UnityEditor.AssetDatabase.LoadAssetAtPath<BossData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));

                foreach (var phase in boss.Phases)
                {
                    var pattern = phase != null ? phase.AttackPatternData : null;

                    if (pattern == null || (pattern.AttackShape != BossAttackShape.Ring && pattern.AttackShape != BossAttackShape.Spiral))
                    {
                        continue;
                    }

                    checkedPhases++;
                    AssertRingEscapable(boss.name + " / " + phase.name, BossRuntimeController.RingFieldRadius, pattern.WindupSeconds);
                }
            }

            Assert.AreEqual(5, checkedPhases, "Stage 2 and 4 in both phases, Stage 5 in its first");
        }

        [Test]
        public void TowerSurge_IsEscapableFromBesideTheBoss()
        {
            AssertRingEscapable("Tower Surge", BossSignatureRunner.SurgeRadius, BossSignatureRunner.SurgeWindupSeconds);
            Assert.GreaterOrEqual(BossSignatureRunner.SurgeWindupSeconds, 1.84f, "`needed=` of a slowed player in the 0.4.3 probe");
        }

        // G22 (0.4.4): Stage 4 keeps its warning, so the pause carries the pace; 0.35 s is the least the boss may rest.
        [Test]
        public void Stage4Spiral_RestsShortlyButNeverLessThanTheMinimum()
        {
            foreach (var phase in new[] { "P1", "P2" })
            {
                var pattern = UnityEditor.AssetDatabase.LoadAssetAtPath<BossAttackPatternData>("Assets/ScriptableObjects/Gameplay/Bosses/BossAttackPattern_Stage4_" + phase + ".asset");
                Assert.IsNotNull(pattern, phase);
                Assert.GreaterOrEqual(pattern.FireIntervalSeconds, 0.35f - 1e-4f, phase);
                Assert.LessOrEqual(pattern.WindupSeconds + pattern.FireIntervalSeconds, 1.31f, phase + ": the whole cycle");
            }
        }

        private static void AssertRingEscapable(string label, float radius, float windupSeconds)
        {
            var player = UnityEditor.AssetDatabase.LoadAssetAtPath<Heartforge.Gameplay.Player.PlayerData>("Assets/ScriptableObjects/Gameplay/Player/PlayerData_Default.asset");
            Assert.IsNotNull(player);
            var needed = radius / player.MoveSpeed + RingReactionSeconds;
            Assert.GreaterOrEqual(windupSeconds, needed - 1e-3f, label + ": needs " + needed.ToString("0.00") + " s to react and walk out");
        }
    }
}
