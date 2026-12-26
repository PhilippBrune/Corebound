using Heartforge.Gameplay.Weapons;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    public sealed class PlayerAimResolver
    {
        // Reused across calls so the once-per-shot soft-aim scan doesn't allocate a fresh
        // Collider2D[] every time a gamepad player fires. Sized for a full arena: the scan sees every
        // layer, so the player's own bolts, walls and towers share it with the enemies.
        private static readonly Collider2D[] SoftAimHitBuffer = new Collider2D[64];

        // The Aim Assist Strength setting's default; at it the magnetism is exactly CombatBalance's.
        public const float DefaultAssistStrength = 0.65f;

        // PLAYTEST_2026-12-17 T15: at 100 % the cone and the reach grow to these; at the default and below
        // they stay CombatBalance's (25 deg / 9 m). The weapon's profile still multiplies on top.
        public const float FullAssistConeDegrees = 40f;
        public const float FullAssistRange = 11f;

        // The lead never moves the aim point further than this from the target, so a fast dash or a
        // slow shell does not swing the aim off into the wall.
        public const float MaxLeadDistance = 2f;

        private Heartforge.Settings.SettingsManager _settings;
        private float _nextSettingsLookup;

        public Vector2 ResolveAimDirection(
            Vector2 moveInput,
            Vector2 aimInput,
            Vector2 origin,
            bool isUsingGamepad,
            CombatBalanceData combatBalance,
            WeaponAimAssistProfile aimAssistProfile,
            float projectileSpeed)
        {
            var baseDirection = ResolveBaseDirection(moveInput, aimInput, origin, isUsingGamepad);
            var strength = AssistStrength;

            if (!isUsingGamepad || combatBalance == null || strength <= 0f || baseDirection.sqrMagnitude < Mathf.Epsilon)
            {
                return baseDirection;
            }

            var target = FindSoftAimTarget(origin, baseDirection, combatBalance, aimAssistProfile, strength);

            if (target == null)
            {
                return baseDirection;
            }

            var aimPoint = LeadPoint(origin, target.transform.position, target.linearVelocity, projectileSpeed);
            var targetDirection = (aimPoint - origin).normalized;
            return Vector2.Lerp(baseDirection, targetDirection, ResolveMagnetism(combatBalance.ControllerSoftAimMagnetism, aimAssistProfile, strength)).normalized;
        }

        // Playtest 2026-12-09 (A8): the Controller Aim Assist Strength setting was stored and never read.
        // 0 turns the assist off; the default keeps the tuned magnetism; 100 % pulls harder, up to a snap.
        public static float ResolveMagnetism(float magnetism, WeaponAimAssistProfile aimAssistProfile, float strength)
        {
            return Mathf.Clamp01(magnetism * ResolveAssistMultiplier(aimAssistProfile) * Mathf.Max(0f, strength) / DefaultAssistStrength);
        }

        public static float ResolveCone(float baseCone, float strength) => ScaleWithStrength(baseCone, FullAssistConeDegrees, strength);

        public static float ResolveRange(float baseRange, float strength) => ScaleWithStrength(baseRange, FullAssistRange, strength);

        private static float ScaleWithStrength(float atDefault, float atFull, float strength) =>
            Mathf.Lerp(atDefault, atFull, Mathf.InverseLerp(DefaultAssistStrength, 1f, strength));

        // T15: where the shot meets a target that keeps its velocity - position + velocity x flight time.
        public static Vector2 LeadPoint(Vector2 origin, Vector2 targetPosition, Vector2 targetVelocity, float projectileSpeed)
        {
            if (projectileSpeed <= 0f)
            {
                return targetPosition;
            }

            var flightSeconds = Vector2.Distance(origin, targetPosition) / projectileSpeed;
            return targetPosition + Vector2.ClampMagnitude(targetVelocity * flightSeconds, MaxLeadDistance);
        }

        private float AssistStrength
        {
            get
            {
                if (_settings == null && Time.unscaledTime >= _nextSettingsLookup)
                {
                    _nextSettingsLookup = Time.unscaledTime + 2f;
                    _settings = Object.FindFirstObjectByType<Heartforge.Settings.SettingsManager>();
                }

                return _settings != null && _settings.RuntimeSettings != null ? _settings.RuntimeSettings.ControllerAimAssistStrength : DefaultAssistStrength;
            }
        }

        // Only what the player's shots are for: a live enemy or boss (the towers' own target test), or a
        // host enemy's mirror on an online client. The scan used to take the nearest collider of any kind
        // - the player's own bolts, towers, walls, the Core - so the pull mostly went nowhere useful.
        private static Rigidbody2D ResolveAssistTarget(Collider2D candidate)
        {
            var body = candidate != null ? candidate.attachedRigidbody : null;

            if (body == null)
            {
                return null;
            }

            if (body.GetComponent<Heartforge.Gameplay.Coop.Online.NetEnemy>() != null)
            {
                return body;
            }

            var receiver = body.GetComponent<CombatHitReceiver>();
            var enemy = body.GetComponent<Heartforge.Gameplay.Enemies.EnemyRuntimeController>() != null
                || body.GetComponent<Heartforge.Gameplay.Bosses.BossRuntimeController>() != null;
            return receiver != null && receiver.IsAlive && enemy ? body : null;
        }

        private static Vector2 ResolveBaseDirection(Vector2 moveInput, Vector2 aimInput, Vector2 origin, bool isUsingGamepad)
        {
            if (isUsingGamepad)
            {
                if (aimInput.sqrMagnitude >= Mathf.Epsilon)
                {
                    return aimInput.normalized;
                }

                if (moveInput.sqrMagnitude >= Mathf.Epsilon)
                {
                    return moveInput.normalized;
                }

                return Vector2.right;
            }

            if (aimInput.sqrMagnitude >= Mathf.Epsilon)
            {
                var mainCamera = Camera.main;

                if (mainCamera != null)
                {
                    var worldAimPosition = (Vector2)mainCamera.ScreenToWorldPoint(aimInput);
                    var worldDirection = worldAimPosition - origin;

                    if (worldDirection.sqrMagnitude >= Mathf.Epsilon)
                    {
                        return worldDirection.normalized;
                    }
                }
            }

            if (moveInput.sqrMagnitude >= Mathf.Epsilon)
            {
                return moveInput.normalized;
            }

            return Vector2.right;
        }

        private static Rigidbody2D FindSoftAimTarget(Vector2 origin, Vector2 baseDirection, CombatBalanceData combatBalance, WeaponAimAssistProfile aimAssistProfile, float strength)
        {
            var assistMultiplier = ResolveAssistMultiplier(aimAssistProfile);
            var range = ResolveRange(combatBalance.ControllerSoftAimRange, strength);
            var cone = ResolveCone(combatBalance.ControllerSoftAimAngleDegrees, strength) * assistMultiplier;
            var hitCount = Physics2D.OverlapCircleNonAlloc(origin, range * assistMultiplier, SoftAimHitBuffer, combatBalance.EnemyLayerMask);
            var bestScore = float.MinValue;
            Rigidbody2D bestTarget = null;

            for (var index = 0; index < hitCount; index++)
            {
                var candidate = ResolveAssistTarget(SoftAimHitBuffer[index]);

                if (candidate == null)
                {
                    continue;
                }

                var position = (Vector2)candidate.transform.position;
                var direction = (position - origin).normalized;
                var angle = Vector2.Angle(baseDirection, direction);

                if (angle > cone)
                {
                    continue;
                }

                var distance = Vector2.Distance(origin, position);

                if (distance <= 0.05f)
                {
                    continue;
                }

                var score = (range - distance) - angle * 0.1f;

                if (score <= bestScore)
                {
                    continue;
                }

                bestScore = score;
                bestTarget = candidate;
            }

            return bestTarget;
        }

        private static float ResolveAssistMultiplier(WeaponAimAssistProfile aimAssistProfile)
        {
            switch (aimAssistProfile)
            {
                case WeaponAimAssistProfile.Low:
                    return 0.8f;
                case WeaponAimAssistProfile.High:
                    return 1.2f;
                default:
                    return 1f;
            }
        }
    }
}