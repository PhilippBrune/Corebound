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

        // A drawn shot (online, no owner) or an owner that is gone or inactive: back to where it was thrown.
        public static Vector2 ReturnTarget(GameObject owner, Vector2 launchOrigin)
        {
            return owner != null && owner.activeInHierarchy ? (Vector2)owner.transform.position : launchOrigin;
        }
    }
}
