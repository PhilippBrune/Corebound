using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // NEW_WEAPONS §3.3: the returning projectile's decisions, kept out of CombatProjectile so Edit Mode
    // tests reach them without a scene.
    public static class ProjectileFlightRules
    {
        public const float CatchDistance = 0.4f;

        // The way out is half the lifetime; the way back gets the whole lifetime again, so the blade can
        // catch up with an owner who kept moving.
        public static float OutboundSeconds(float lifetimeSeconds)
        {
            return lifetimeSeconds * 0.5f;
        }

        // The step term stops a fast blade from jumping back and forth across its owner.
        public static bool IsCaught(Vector2 position, Vector2 target, float radius, float step)
        {
            return (target - position).magnitude <= Mathf.Max(CatchDistance, radius, step);
        }

        public const float LandingMargin = 0.3f;
        private const float LandingStep = 0.25f;
        private static readonly System.Collections.Generic.List<Collider2D> LandingHits = new System.Collections.Generic.List<Collider2D>();

        // Where a thrown mine comes down: the farthest free spot on the way out, or the thrower's own spot. Online the
        // host and every client work it out from the same origin and direction.
        public static Vector2 LandingPoint(Vector2 origin, Vector2 direction, float distance)
        {
            for (var reach = distance; reach > 0f; reach -= LandingStep)
            {
                var point = origin + direction * reach;

                if (CanLandAt(point))
                {
                    return point;
                }
            }

            return origin;
        }

        // Open floor, and not inside anything solid: a raised barricade, cover or a tower. Whoever can be hit is no obstacle.
        private static bool CanLandAt(Vector2 point)
        {
            if (!Heartforge.Gameplay.Shared.ArenaLayoutRuntime.IsOpenFloor(point, LandingMargin))
            {
                return false;
            }

            var count = Physics2D.OverlapCircle(point, LandingMargin, SolidFilter, LandingHits);

            for (var index = 0; index < count; index++)
            {
                if (LandingHits[index].GetComponentInParent<ICombatHitReceiver>() == null)
                {
                    return false;
                }
            }

            return true;
        }

        private static ContactFilter2D SolidFilter
        {
            get
            {
                var filter = new ContactFilter2D { useTriggers = false };
                filter.SetLayerMask(Physics2D.DefaultRaycastLayers);
                return filter;
            }
        }

        // A drawn shot (online, no owner) or an owner that is gone or inactive: back to where it was thrown.
        public static Vector2 ReturnTarget(GameObject owner, Vector2 launchOrigin)
        {
            return owner != null && owner.activeInHierarchy ? (Vector2)owner.transform.position : launchOrigin;
        }
    }
}
