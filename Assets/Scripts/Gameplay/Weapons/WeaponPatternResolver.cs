using System;
using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Gameplay.Weapons
{
    public sealed class WeaponPatternResolver
    {
        // A weapon authored as a single shot has no fan for Multishot to widen, so extra shots have
        // to introduce one - otherwise every added projectile travels the same line and reads as
        // one thicker bullet rather than more of them.
        private const float DefaultExtraSpreadDegrees = 9f;

        // A full ring fires the volley's projectiles, never fewer than this.
        public const int MinRingShots = 6;

        // Playtest 2026-12-22 W1: an even count fanned around the aim line puts no shot on it, so
        // two shots fly parallel this far apart - narrow enough that both still hit one normal
        // enemy (player shots are 0.3-0.44 m wide, a normal enemy's box is wider than that).
        public const float ParallelShotGap = 0.25f;

        public void ForEachShotDirection(Vector2 forwardDirection, WeaponAttackPatternData attackPattern, Action<Vector2> shotDirectionHandler)
        {
            ForEachShotDirection(forwardDirection, attackPattern, 0, shotDirectionHandler);
        }

        // additionalProjectiles is WeaponModifierState.AdditionalProjectiles - Weapons.md's
        // "Multishot" hook.
        public void ForEachShotDirection(Vector2 forwardDirection, WeaponAttackPatternData attackPattern, int additionalProjectiles, Action<Vector2> shotDirectionHandler)
        {
            ForEachShotDirection(forwardDirection, attackPattern, additionalProjectiles, 1f, false, shotDirectionHandler);
        }

        // spreadMultiplier and fullRing are WeaponLoadout.md Set Bonus rules (Spread Aligned narrows
        // the fan; Spread Perfected fires a full ring). The fan count is unchanged either way.
        public void ForEachShotDirection(Vector2 forwardDirection, WeaponAttackPatternData attackPattern, int additionalProjectiles, float spreadMultiplier, bool fullRing, Action<Vector2> shotDirectionHandler)
        {
            if (shotDirectionHandler != null)
            {
                Resolve(forwardDirection, attackPattern, additionalProjectiles, spreadMultiplier, fullRing, false, (direction, _) => shotDirectionHandler(direction));
            }
        }

        // The player's volley (W1): every even count keeps a shot on the aim line. lateralOffset is
        // how far the shot starts beside the line, positive to the left of the aim direction.
        // parallelLanes false fans every count out: thrown mines must not land on one spot.
        public void ForEachShot(Vector2 forwardDirection, WeaponAttackPatternData attackPattern, int additionalProjectiles, float spreadMultiplier, bool fullRing, Action<Vector2, float> shotHandler, bool parallelLanes = true)
        {
            if (shotHandler != null)
            {
                Resolve(forwardDirection, attackPattern, additionalProjectiles, spreadMultiplier, fullRing, parallelLanes, shotHandler);
            }
        }

        private static void Resolve(Vector2 forwardDirection, WeaponAttackPatternData attackPattern, int additionalProjectiles, float spreadMultiplier, bool fullRing, bool parallelLanes, Action<Vector2, float> shotDirectionHandler)
        {
            if (fullRing)
            {
                var ringBase = forwardDirection.sqrMagnitude < Mathf.Epsilon ? Vector2.right : forwardDirection.normalized;
                var ringCount = Mathf.Max(MinRingShots,(attackPattern != null ? attackPattern.ProjectileCount : 1) + Mathf.Max(0, additionalProjectiles));

                // Divides by count, not count - 1, so the first and last shot do not share a bearing.
                for (var index = 0; index < ringCount; index++)
                {
                    shotDirectionHandler(CombatMath.Rotate(ringBase, 360f * index / ringCount), 0f);
                }

                return;
            }

            var baseDirection = forwardDirection.sqrMagnitude < Mathf.Epsilon ? Vector2.right : forwardDirection.normalized;
            var extraProjectiles = Mathf.Max(0, additionalProjectiles);
            var spreadScale = Mathf.Max(0.05f, spreadMultiplier);

            // Playtest 2026-12-17 T14: the fan the extra shots open must narrow too, or "narrower
            // spread" does nothing on a weapon authored without one (Rapid, Railgun).
            if (attackPattern == null)
            {
                EmitFan(baseDirection, 1 + extraProjectiles, DefaultExtraSpreadDegrees * extraProjectiles * spreadScale, parallelLanes, shotDirectionHandler);
                return;
            }

            var projectileCount = attackPattern.ProjectileCount + extraProjectiles;

            if (projectileCount <= 1)
            {
                shotDirectionHandler(baseDirection, 0f);
                return;
            }

            var spreadAngle = attackPattern.SpreadAngleDegrees * spreadScale;

            if (spreadAngle <= Mathf.Epsilon)
            {
                spreadAngle = DefaultExtraSpreadDegrees * extraProjectiles * spreadScale;
            }

            EmitFan(baseDirection, projectileCount, spreadAngle, parallelLanes, shotDirectionHandler);
        }

        private static void EmitFan(Vector2 baseDirection, int projectileCount, float spreadAngle, bool parallelLanes, Action<Vector2, float> shotDirectionHandler)
        {
            if (projectileCount <= 1)
            {
                shotDirectionHandler(baseDirection, 0f);
                return;
            }

            if (parallelLanes && projectileCount == 2)
            {
                shotDirectionHandler(baseDirection, -ParallelShotGap * 0.5f);
                shotDirectionHandler(baseDirection, ParallelShotGap * 0.5f);
                return;
            }

            // Even counts from 4: an odd fan keeps its centre shot on the line, the extra shot flies
            // parallel beside it.
            if (parallelLanes && projectileCount % 2 == 0)
            {
                EmitFan(baseDirection, projectileCount - 1, spreadAngle, true, shotDirectionHandler);
                shotDirectionHandler(baseDirection, ParallelShotGap);
                return;
            }

            var startAngle = -spreadAngle * 0.5f;
            var stepAngle = spreadAngle / (projectileCount - 1);

            // The player's volley goes centre-out (mid, mid - 1, mid + 1, ...), so one the projectile
            // budget cuts short keeps its shot on the line, not the fan's left edge (B10 probe,
            // 2026-12-22). The old overloads keep their left-to-right order.
            for (var step = 0; step < projectileCount; step++)
            {
                var index = !parallelLanes ? step : projectileCount / 2 + ((step & 1) == 0 ? step / 2 : -(step + 1) / 2);
                var shotAngle = startAngle + stepAngle * index;
                shotDirectionHandler(CombatMath.Rotate(baseDirection, shotAngle), 0f);
            }
        }
    }
}
