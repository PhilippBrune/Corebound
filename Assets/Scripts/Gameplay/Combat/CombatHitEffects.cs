using System;

namespace Heartforge.Gameplay.Combat
{
    // On-hit card mechanics rolled when a player shot is fired (NEW_CARD_MECHANICS, 2026-09-29) and
    // applied by CombatHitReceiver when it lands. Flags, because one shot can carry several.
    [Flags]
    public enum CombatHitEffects
    {
        None = 0,
        Poison = 1,
        Shock = 2,
        Vulnerable = 4,
        Bleed = 8,
        // A tower beside a Frost conduit (roadmap 0.3, owner 2026-12-01): the hit holds an ordinary
        // enemy in place for a moment instead of only slowing it. Bosses keep the plain slow.
        FrostLock = 16,
        Burn = 32,
        // 0.4.4 G16: a status weapon's hit that sets off crit effects without being a crit, and the second roll that
        // counts only on a frozen target (the frozen crit's counterpart). NetShot sends all of these as one byte: it is full.
        CritEffects = 64,
        FrozenCritEffects = 128
    }

    // The card values combat code needs that are not per weapon: how far Virulent Strain spreads
    // Poison, how much harder a marked enemy is hit, how much less the Core takes. CardService
    // writes these whenever its modifier snapshot is rebuilt, and resets them with it, so a new run
    // or a resumed one always starts from what its own cards say.
    public static class RunCombatEffects
    {
        // Target Painter: "marked enemies take +15% damage from every source, towers included".
        // Every card stacks (owner decision 2026-09-21), and a mark is on or off, so a second copy
        // would otherwise do nothing: each copy adds its 15% to the mark instead.
        public const float VulnerableBonusPerCopy = 0.15f;
        public const float VulnerableSeconds = 3f;

        public static float VulnerableDamageBonus { get; private set; } = VulnerableBonusPerCopy;

        public static void SetVulnerableCopies(int copies)
        {
            VulnerableDamageBonus = VulnerableBonusPerCopy * Math.Max(1, copies);
        }

        // Arc Coil: "arcs to 2 enemies within 2.5 units for 50% damage".
        public const int ShockTargets = 2;
        public const float ShockRadius = 2.5f;
        public const float ShockDamageFraction = 0.5f;

        // 0.4.4 G16: crit effects on a status weapon happen when a hit applies the weapon's status, but on no more than this
        // share of its hits - a weapon that always applies it (Arc Caster, Scorcher, Cryo Lance) would trigger them every time.
        public const float CritEffectMaxChance = 0.35f;

        // The part of the hits with the status that also set off crit effects.
        public static float CritEffectShare(float statusChance)
        {
            return statusChance <= CritEffectMaxChance ? 1f : CritEffectMaxChance / statusChance;
        }

        // NEW_WEAPONS §2.3: an Arc Caster crit arcs to one enemy more; it cannot crit, so a hit with CritEffects does.
        public const string ArcCasterWeaponId = "weapon_arc_caster";

        public static int ShockTargetsFor(DamageContext hit)
        {
            return ShockTargets + ShockExtraTargets + (hit.TriggersCritEffects && hit.SourceId == ArcCasterWeaponId ? 1 : 0);
        }

        public static float PoisonSpreadRadius { get; private set; }

        public static float CoreDamageTakenMultiplier { get; private set; } = 1f;

        // Core Aegis: fraction of the Core's max health restored per second during an Intermission.
        public static float CoreIntermissionRegen { get; private set; }

        // Overclock Beacon: how much faster towers near the player fire (0.2 = 20%).
        public static float TowerAuraFireRate { get; private set; }

        // Where the aura is centred - the living player - or null when there is none.
        public static UnityEngine.Transform AuraCenter { get; set; }

        public static void Set(float poisonSpreadRadius, float coreDamageTakenMultiplier, float coreIntermissionRegen, float towerAuraFireRate)
        {
            PoisonSpreadRadius = Math.Max(0f, poisonSpreadRadius);
            CoreDamageTakenMultiplier = Math.Max(0.1f, coreDamageTakenMultiplier);
            CoreIntermissionRegen = Math.Max(0f, coreIntermissionRegen);
            TowerAuraFireRate = Math.Max(0f, towerAuraFireRate);
        }

        // Slice 17 P5, the status cards. Brittle Frost: extra crit damage on a frozen enemy. Thermal
        // Shock: a Burn hit on a frozen enemy deals more and ends the Freeze. Plague Conductor: shock
        // arcs poison. Haemorrhage: Bleed runs this many times faster on a burning enemy. Cascade
        // Failure: a death with CascadeMinStatuses statuses spreads them this far. Every hand in the run,
        // online friends' too (CardService.PublishTeamStatics, NetTeamHands).
        public const int CascadeMinStatuses = 3;
        public const int ContagionMinStatuses = 2;

        public static float FrozenCritBonus { get; private set; }
        public static float ThermalShockBonus { get; private set; }
        public static bool PlagueConductor { get; private set; }
        public static float HaemorrhageRate { get; private set; }
        public static float CascadeRadius { get; private set; }

        public static void SetStatusCards(float frozenCritBonus, float thermalShockBonus, bool plagueConductor, float haemorrhageRate, float cascadeRadius)
        {
            FrozenCritBonus = Math.Max(0f, frozenCritBonus);
            ThermalShockBonus = Math.Max(0f, thermalShockBonus);
            PlagueConductor = plagueConductor;
            HaemorrhageRate = Math.Max(0f, haemorrhageRate);
            CascadeRadius = Math.Max(0f, cascadeRadius);
        }

        // 0.4.2 D1 (PLAYTEST_2026-12-22 U7), the status relics. Like the status cards they act on the enemy, so
        // every hand in the run adds up (Contagion's radius is a reach: the largest). Statuses on the Core and
        // arena statuses get none of it (CombatHitReceiver.TryApplyStatus).
        public static float BurnPower { get; private set; }
        public static float BurnBonusSeconds { get; private set; }
        public static float FreezePower { get; private set; }
        public static float FreezeBonusSeconds { get; private set; }
        public static float BleedBurstBonus { get; private set; }
        public static int ShockExtraTargets { get; private set; }
        public static float StatusTickPower { get; private set; }
        public static float StatusDurationBonus { get; private set; }
        public static float RelicContagionRadius { get; private set; }

        public static void SetStatusRelics(float burnPower, float burnSeconds, float freezePower, float freezeSeconds, float bleedBurstBonus,
            float shockExtraTargets, float tickPower, float durationBonus, float contagionRadius)
        {
            BurnPower = Math.Max(0f, burnPower);
            BurnBonusSeconds = Math.Max(0f, burnSeconds);
            FreezePower = Math.Max(0f, freezePower);
            FreezeBonusSeconds = Math.Max(0f, freezeSeconds);
            BleedBurstBonus = Math.Max(0f, bleedBurstBonus);
            ShockExtraTargets = Math.Max(0, (int)Math.Round(shockExtraTargets));
            StatusTickPower = Math.Max(0f, tickPower);
            StatusDurationBonus = Math.Max(0f, durationBonus);
            RelicContagionRadius = Math.Max(0f, contagionRadius);
        }

        // The relics' power on one status: Ember Heart's on Burn, Glacier Core's on Freeze's slow, Contagion
        // Engine's on the three that tick (Freeze deals no ticks, so its slow is not touched).
        public static float RelicPower(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Burn:
                    return BurnPower + StatusTickPower;
                case StatusEffectType.Freeze:
                    return FreezePower;
                case StatusEffectType.Poison:
                case StatusEffectType.Bleed:
                    return StatusTickPower;
                default:
                    return 0f;
            }
        }

        public static float RelicBonusSeconds(StatusEffectType type)
        {
            return type == StatusEffectType.Burn ? BurnBonusSeconds : type == StatusEffectType.Freeze ? FreezeBonusSeconds : 0f;
        }

        // A weapon's Status Power ranks and the relics multiply: "+60 % burn ticks" stays +60 % whatever the ranks.
        public static float CombinedPower(float upgradePower, float relicPower)
        {
            return (1f + Math.Max(0f, upgradePower)) * (1f + Math.Max(0f, relicPower)) - 1f;
        }

        // Brittle Frost: a crit (rolled or frozen) on a frozen enemy.
        public static float FrozenCritFactor(bool frozen, bool critical, float bonus)
        {
            return frozen && critical && bonus > 0f ? 1f + bonus : 1f;
        }

        // Thermal Shock: only a Burn hit on a frozen enemy.
        public static float ThermalShockFactor(bool frozen, bool burnHit, float bonus)
        {
            return frozen && burnHit && bonus > 0f ? 1f + bonus : 1f;
        }

        // Haemorrhage: how much faster a Bleed's clock runs this frame. 1 unless the enemy burns.
        public static float BleedTimeScale(bool burning, float rate)
        {
            return burning && rate > 1f ? rate : 1f;
        }

        // The Catalyst's contagion (2) and Cascade Failure (3): enough different statuses at death.
        public static bool SpreadsOnDeath(float radius, int statusCount, int minStatuses)
        {
            return radius > 0f && statusCount >= minStatuses;
        }

#if UNITY_EDITOR
        // Autopilot counters (Open Topics 4): tower shots sped up by an aura, hits that a mark
        // amplified, and the Core health Core Aegis mended in intermissions.
        public static int DebugTowerAuraBoosts;
        public static int DebugMarkedHits;
        public static float DebugCoreRegenFraction;

        // Slice 17 P5: how often each status card fired.
        public static int DebugBrittleCrits;
        public static int DebugThermalShocks;
        public static int DebugPlagueArcs;
        public static int DebugHaemorrhageTicks;
        public static int DebugCascades;

        // 0.4.2 D1: statuses the relics strengthened, per StatusEffectType; arcs past the base count (Storm Lattice);
        // Bleed closing hits the Bloodletter raised; enemies a poisoned death passed Poison to (Plague Censer,
        // Virulent Strain).
        public static readonly int[] DebugRelicBoosts = new int[4];
        public static int DebugLatticeArcs;
        public static int DebugBloodletterBursts;
        public static int DebugPoisonSpreads;
#endif

        // The divisor a tower at this position applies to its fire interval.
        public static float ResolveTowerAuraRateMultiplier(UnityEngine.Vector2 towerPosition)
        {
            // Overclock Beacon (card) and the Engineer's signature add up; both reach 3 units.
            var rate = TowerAuraFireRate + CharacterEffects.TowerAuraRate;

            if (rate <= 0f || AuraCenter == null)
            {
                return 1f;
            }

            var offset = (UnityEngine.Vector2)AuraCenter.position - towerPosition;

            if (offset.sqrMagnitude > PlayerSupportRules.TowerAuraRadius * PlayerSupportRules.TowerAuraRadius)
            {
                return 1f;
            }

#if UNITY_EDITOR
            DebugTowerAuraBoosts++;
#endif
            return 1f + rate;
        }
    }

    // The fixed numbers of the four support cards and the drone, in one place so the card text
    // (CardEffectDescriber) and the code that does it read the same value.
    public static class PlayerSupportRules
    {
        // Leech Rounds: "up to 5 per wave" - five healing kills, not five health.
        public const int HealPerKillCapPerWave = 5;

        // Reactive Plating: one blocked hit, then this long to recharge. Each further copy
        // shortens it by a fifth.
        public const float ShieldRechargeSeconds = 12f;
        public const float ShieldRechargeStackFactor = 0.8f;

        // Overclock Beacon: towers this close to the player fire faster.
        public const float TowerAuraRadius = 3f;

        // Sentry Drone.
        public const float DroneDamageFraction = 0.35f;
        public const float DroneFireIntervalSeconds = 0.5f;
        public const float DroneRange = 7f;
        public const float DroneOrbitRadius = 1.1f;
        public const float DroneOrbitDegreesPerSecond = 90f;

        public static float ResolveShieldRechargeSeconds(int stacks)
        {
            return ShieldRechargeSeconds * (float)Math.Pow(ShieldRechargeStackFactor, Math.Max(0, stacks - 1));
        }
    }
}
