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
            int pierce, float reach, float critChance, StatusEffectType? status, float statusPower = 0f, float statusSeconds = 0f)
        {
            StatusPower = statusPower;
            StatusSeconds = statusSeconds;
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

        // The Status Power and Status Duration upgrades (PLAYTEST_2026-12-22 U3), for the status numbers.
        public float StatusPower { get; }

        public float StatusSeconds { get; }

        public bool IsValid => FireInterval > 0f;

        public float ShotsPerSecond => FireInterval > 0f ? 1f / FireInterval : 0f;

        // Sustained, reload included (PLAYTEST_2026-12-17 T17): a magazine fires for Magazine × FireInterval,
        // then reloads. Every screen that shows or ranks DPS reads this one number. No magazine, no reload.
        public float DamagePerSecond
        {
            get
            {
                var burst = DamagePerHit * Projectiles * ShotsPerSecond;
                var firing = Magazine * FireInterval;
                return Magazine > 0 ? burst * firing / (firing + ReloadSeconds) : burst;
            }
        }

        // A weapon's own numbers before any run exists - the New Run screen's start weapons
        // (MAIN_MENU_2026-10-26 P2-1): data and tier only, no cards. The other arguments are the
        // permanent progression (Upgrades, skill tree) the New Run screen shows on top (playtest
        // 2026-11-22; magazine, reload and crit since 2026-12-22 R2.1); their defaults leave the
        // weapon's own numbers. critChance adds to the weapon's innate crit.
        public static WeaponStatSheet FromData(WeaponData weapon, int tier = 0, float damagePool = 1f, float fireIntervalMultiplier = 1f,
            int magazineBonus = 0, float reloadMultiplier = 1f, float critChance = 0f, float statusPower = 0f, float statusSeconds = 0f)
        {
            if (weapon == null)
            {
                return default;
            }

            var pattern = weapon.AttackPattern;
            var projectile = weapon.Projectile;
            var profile = weapon.DamageProfile;
            var magazine = pattern != null ? pattern.MagazineSize : 0;
            return new WeaponStatSheet(
                (profile != null ? profile.BaseDamage : 1f) * WeaponTierRules.DamageMultiplier(tier) * damagePool,
                pattern != null ? pattern.ProjectileCount : 1,
                Mathf.Max(0.03f, (pattern != null ? pattern.FireIntervalSeconds : 0.2f) * WeaponTierRules.FireIntervalMultiplier(tier) * fireIntervalMultiplier),
                // The same floors PlayerCombatController.ResolveMagazineSize / ResolveReloadSeconds use.
                magazine > 0 ? Mathf.Max(1, magazine + magazineBonus) : 0,
                Mathf.Max(0.1f, (pattern != null ? pattern.ReloadSeconds : 1f) * reloadMultiplier),
                projectile != null ? projectile.PierceCount : 0,
                projectile != null ? projectile.Speed * projectile.LifetimeSeconds : 0f,
                weapon.IsStatusWeapon ? 0f : Mathf.Clamp01(InnateCritChance(weapon) + critChance),
                profile != null && profile.ApplyStatusEffect ? profile.StatusEffectType : (StatusEffectType?)null,
                statusPower, statusSeconds);
        }

        private static float InnateCritChance(WeaponData weapon)
        {
            var chance = 0f;
            var innate = weapon.InnateEffects;

            for (var index = 0; innate != null && index < innate.Length; index++)
            {
                chance += innate[index].Target == WeaponModifierTarget.CriticalChance ? innate[index].Value : 0f;
            }

            return chance;
        }
    }
}
