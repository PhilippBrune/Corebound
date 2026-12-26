using System.Collections.Generic;
using UnityEngine;

namespace Heartforge.Gameplay.Bosses
{
    // The geometry behind the signature attacks, kept apart from the MonoBehaviour so Edit Mode
    // tests can pin it (BossSignatureMathTests).
    public static class BossSignatureMath
    {
        public static float AngleOf(Vector2 direction)
        {
            return Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }

        public static Vector2 DirectionOf(float degrees)
        {
            var radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        // Core Siphon's tether is broken by standing on the line between boss and Core.
        public static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to)
        {
            var segment = to - from;
            var lengthSquared = segment.sqrMagnitude;

            if (lengthSquared < 1e-6f)
            {
                return Vector2.Distance(point, from);
            }

            var t = Mathf.Clamp01(Vector2.Dot(point - from, segment) / lengthSquared);
            return Vector2.Distance(point, from + segment * t);
        }

        // Owner 2026-12-06: a siphon tick heals at most back to the health the boss had when the cast
        // began, never above it, and never takes health away.
        public static float SiphonHeal(float castStartHealth, float currentHealth, float tickHeal)
        {
            return Mathf.Clamp(castStartHealth - currentHealth, 0f, Mathf.Max(0f, tickHeal));
        }

        // Owner 2026-12-06: after this much fight the boss enrages - more damage, attacks come faster
        // (wind-ups keep their length, so every attack stays readable).
        // shortcut: one step; escalate (say +25 % per further minute) if fights still stall.
        public const float EnrageSeconds = 180f;
        public const float EnrageDamageMultiplier = 1.5f;
        public const float EnrageAttackRateMultiplier = 1.3f;

        public static bool IsEnraged(float fightSeconds)
        {
            return fightSeconds >= EnrageSeconds;
        }

        // Containment Beam (R2.5): the lane turned from fromDegrees to toDegrees since the last tick; a
        // point it passed over, or one in the lane where it now stands, is struck. Checking only the lane's
        // current place would miss most players: at 9 m it moves 1.4 m per tick.
        public static bool IsInBeamSweep(Vector2 point, Vector2 origin, float fromDegrees, float toDegrees, float length, float width)
        {
            if (IsInLane(point, origin, DirectionOf(toDegrees), length, width))
            {
                return true;
            }

            var offset = point - origin;

            if (offset.sqrMagnitude > length * length || offset.sqrMagnitude < 1e-6f)
            {
                return false;
            }

            var swept = toDegrees - fromDegrees;
            var turned = Mathf.Repeat(AngleOf(offset) - fromDegrees, 360f);
            return swept > 0f && turned <= swept;
        }

        // Frost Lanes and Forge Charge: a lane starts at origin and runs length along direction.
        public static bool IsInLane(Vector2 point, Vector2 origin, Vector2 direction, float length, float width)
        {
            if (direction.sqrMagnitude < 1e-6f)
            {
                return false;
            }

            direction.Normalize();
            var offset = point - origin;
            var along = Vector2.Dot(offset, direction);

            if (along < 0f || along > length)
            {
                return false;
            }

            var across = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
            return across <= width * 0.5f;
        }

        // Hammer and Sparks: a ring of count shots with the ones inside the gap left out.
        public static List<float> RingWithGap(int count, float gapDegrees, float gapWidthDegrees)
        {
            var bearings = new List<float>(Mathf.Max(0, count));
            var step = 360f / Mathf.Max(1, count);

            for (var index = 0; index < count; index++)
            {
                // Offset by half a step so a gap of one step's width always removes exactly one shot
                // instead of landing between two.
                var bearing = gapDegrees + step * 0.5f + step * index;

                if (Mathf.Abs(Mathf.DeltaAngle(bearing, gapDegrees)) <= gapWidthDegrees * 0.5f)
                {
                    continue;
                }

                bearings.Add(bearing);
            }

            return bearings;
        }
    }
}
