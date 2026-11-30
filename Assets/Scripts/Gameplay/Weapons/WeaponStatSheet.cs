using Heartforge.Gameplay.Combat;
using UnityEngine;

namespace Heartforge.Gameplay.Weapons
{
    // WEAPON_MENU_2026-10-22 P2-1: what one copy does, as the loadout panel shows it - built by
    // PlayerCombatController from the resolvers the shot itself uses. Crits, the held-fire ramp and
    // arena buffs are left out: they are moments, not the weapon.
    public readonly struct WeaponStatSheet
    {
        public WeaponStatSheet(float damagePerHit, int projectiles, float fireInterval, int magazine, float reloadSeconds,
            int pierce, float reach, float critChance, StatusEffectType? status)
        {
            DamagePerHit = damagePerHit;
            Projectiles = projectiles;
            FireInterval = fireInterval;
            Magazine = magazine;
            ReloadSeconds = reloadSeconds;
            Pierce = pierce;
            Reach = reach;
            CritChance = critChance;
            Status = status;
        }

        public float DamagePerHit { get; }

        public int Projectiles { get; }

        public float FireInterval { get; }

        public int Magazine { get; }

        public float ReloadSeconds { get; }

        public int Pierce { get; }

        public float Reach { get; }

        public float CritChance { get; }

        public StatusEffectType? Status { get; }

        public bool IsValid => FireInterval > 0f;

        public float ShotsPerSecond => FireInterval > 0f ? 1f / FireInterval : 0f;

        // While the trigger is held and the magazine lasts; reloads are their own row.
        public float DamagePerSecond => DamagePerHit * Projectiles * ShotsPerSecond;

        // A weapon's own numbers before any run exists - the New Run screen's start weapons
        // (MAIN_MENU_2026-10-26 P2-1): data and tier only, no cards, skills or upgrades.
        // damagePool and fireIntervalMultiplier: the permanent progression (Upgrades, skill tree) the
        // New Run screen shows on top since playtest 2026-11-22; 1 leaves the weapon's own numbers.
        public static WeaponStatSheet FromData(WeaponData weapon, int tier = 0, float damagePool = 1f, float fireIntervalMultiplier = 1f)
        {
            if (weapon == null)
            {
                return default;
            }

            var pattern = weapon.AttackPattern;
            var projectile = weapon.Projectile;
            var profile = weapon.DamageProfile;
            return new WeaponStatSheet(
                (profile != null ? profile.BaseDamage : 1f) * WeaponTierRules.DamageMultiplier(tier) * damagePool,
                pattern != null ? pattern.ProjectileCount : 1,
                Mathf.Max(0.03f, (pattern != null ? pattern.FireIntervalSeconds : 0.2f) * WeaponTierRules.FireIntervalMultiplier(tier) * fireIntervalMultiplier),
                pattern != null ? pattern.MagazineSize : 0,
                pattern != null ? pattern.ReloadSeconds : 1f,
                projectile != null ? projectile.PierceCount : 0,
                projectile != null ? projectile.Speed * projectile.LifetimeSeconds : 0f,
                0f,
                profile != null && profile.ApplyStatusEffect ? profile.StatusEffectType : (StatusEffectType?)null);
        }
    }
}
