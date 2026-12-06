using System.Collections.Generic;
using Heartforge.Demo3D;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;
using UnityEngine;

namespace Heartforge.Demo3DTP
{
    // The third-person demo's plain maths, kept apart so Edit Mode tests can reach it. Plane points
    // are (x, z) of the world, like Demo3DVisuals.Plane; yaw 0 looks along +z.
    public static class TPMath
    {
        // The card targets the demo has a stat for; a card touching anything else is left out of its pool.
        private static readonly HashSet<CardEffectTarget> SupportedTargets = new HashSet<CardEffectTarget>
        {
            CardEffectTarget.WeaponDamageMultiplier, CardEffectTarget.WeaponFireIntervalMultiplier, CardEffectTarget.ResourceGainMultiplier,
            CardEffectTarget.TowerDamageMultiplier, CardEffectTarget.IncomingDamageTakenMultiplier, CardEffectTarget.ProjectileSpeedMultiplier,
            CardEffectTarget.PlayerMovementSpeedMultiplier, CardEffectTarget.PurchaseCostMultiplier, CardEffectTarget.HealOnWaveClear,
            CardEffectTarget.HealPerKill, CardEffectTarget.CoreDamageTakenMultiplier
        };

        private static readonly WeaponPatternResolver PatternResolver = new WeaponPatternResolver();

        public static Vector2 YawForward(float yawDegrees)
        {
            var radians = yawDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        }

        public static float YawOf(Vector2 direction) => Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;

        // Stick or WASD (x right, y forward) turned into a plane direction relative to the camera's yaw.
        public static Vector2 CameraRelativeMove(Vector2 input, float yawDegrees)
        {
            var forward = YawForward(yawDegrees);
            var right = new Vector2(forward.y, -forward.x);
            return Vector2.ClampMagnitude(right * input.x + forward * input.y, 1f);
        }

        // The chase camera looks through a pivot above the player, so the screen-centre ray leaves the
        // pivot at the camera's pitch whatever the camera distance. Where it meets shot height is the aim
        // point; level or upward pitch (and anything past maxDistance) aims at maxDistance.
        public static float AimDistance(float pitchDegrees, float pivotHeight, float shotHeight, float maxDistance)
        {
            if (pitchDegrees <= 0.5f)
            {
                return maxDistance;
            }

            return Mathf.Min(maxDistance, (pivotHeight - shotHeight) / Mathf.Tan(pitchDegrees * Mathf.Deg2Rad));
        }

        // The inverse: the pitch that puts the aim point at this distance (used by the auto bot).
        public static float PitchForAimDistance(float distance, float pivotHeight, float shotHeight)
        {
            return Mathf.Atan2(pivotHeight - shotHeight, Mathf.Max(0.1f, distance)) * Mathf.Rad2Deg;
        }

        // How far behind the player the camera may sit before it would leave the arena: the walls carry
        // no colliders, so this walks the plane instead of raycasting. Never closer than minDistance.
        public static float CameraPullIn(Vector2[] outline, Vector2 player, Vector2 back, float desired, float minDistance, float margin)
        {
            const int Steps = 24;

            for (var step = Steps; step >= 0; step--)
            {
                var distance = Mathf.Lerp(minDistance, desired, step / (float)Steps);

                if (ArenaGeometry.IsWalkable(outline, null, player + back.normalized * distance, margin))
                {
                    return distance;
                }
            }

            return minDistance;
        }

        // A continuous beam's hits: every body whose circle the segment passes, nearest first, at most maxHits.
        public static List<int> BeamHits(Vector2 origin, Vector2 direction, float length, float halfWidth, IList<Vector2> positions, IList<float> radii, int maxHits)
        {
            var hits = new List<KeyValuePair<float, int>>();
            var end = origin + direction.normalized * length;

            for (var index = 0; index < positions.Count; index++)
            {
                if (ArenaGeometry.DistanceToSegment(origin, end, positions[index]) <= radii[index] + halfWidth)
                {
                    hits.Add(new KeyValuePair<float, int>(Vector2.Dot(positions[index] - origin, direction.normalized), index));
                }
            }

            hits.Sort((a, b) => a.Key.CompareTo(b.Key));
            var result = new List<int>();

            for (var index = 0; index < hits.Count && result.Count < maxHits; index++)
            {
                result.Add(hits[index].Value);
            }

            return result;
        }

        // The weapon's real shot pattern (WeaponPatternResolver), as a list.
        public static List<Vector2> ShotDirections(Vector2 forward, WeaponData weapon)
        {
            var directions = new List<Vector2>();
            PatternResolver.ForEachShotDirection(forward, weapon != null ? weapon.AttackPattern : null, directions.Add);
            return directions;
        }

        // A card the demo can honour: a weapon card for one of its weapons, or a non-class card whose
        // every effect is a stat the demo has (no weapon modifiers, no status effects).
        public static bool IsDemoCard(CardData card, IList<WeaponData> demoWeapons)
        {
            if (card == null || card.IsClassCard)
            {
                return false;
            }

            if (card.IsWeaponCard)
            {
                return demoWeapons.Contains(card.GrantedWeapon);
            }

            if (card.Effects == null || card.Effects.Length == 0 || (card.WeaponModifiers != null && card.WeaponModifiers.Length > 0))
            {
                return false;
            }

            foreach (var effect in card.Effects)
            {
                if (effect == null || !SupportedTargets.Contains(effect.Target))
                {
                    return false;
                }
            }

            return true;
        }

        // Build pads beside the lanes: one every `spacing` metres on alternating sides, `offset` from the
        // lane, kept where it is walkable and at least `gap` from every other pad, lane node and the Core.
        public static List<Vector2> PadsAlongLanes(Vector2[] outline, Vector2[] landmark, Vector2[] nodes, Vector2Int[] edges, IList<Vector2> existing,
            float spacing, float offset, float gap)
        {
            var pads = new List<Vector2>(existing);

            foreach (var edge in edges)
            {
                var from = nodes[edge.x];
                var to = nodes[edge.y];
                var along = (to - from).normalized;
                var side = new Vector2(-along.y, along.x);
                var length = Vector2.Distance(from, to);

                for (var step = 1; step * spacing < length; step++)
                {
                    var spot = from + along * step * spacing + side * offset * (step % 2 == 0 ? 1f : -1f);

                    if (!ArenaGeometry.IsWalkable(outline, landmark, spot, 1.2f) || pads.Exists(pad => Vector2.Distance(pad, spot) < gap)
                        || System.Array.Exists(nodes, node => Vector2.Distance(node, spot) < gap * 0.6f))
                    {
                        continue;
                    }

                    pads.Add(spot);
                }
            }

            return pads;
        }

        public static int Price(int baseCost, float multiplier) => Mathf.Max(1, Mathf.CeilToInt(baseCost * multiplier - 0.001f));
    }
}
