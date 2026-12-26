using System.Collections.Generic;
using UnityEngine;

namespace Heartforge.Gameplay.Weapons
{
    // The single place a weapon's effective numbers are resolved. Before this, three of them were
    // read straight off CardService inside FireProjectile and the other four (Crit, Crit damage,
    // Multishot, Status chance) had nowhere to live at all, which is what Weapons.md's audit note
    // calls out as the spec's concretest gap.
    //
    // Deliberately a plain class, not a MonoBehaviour or ScriptableObject: Weapons.md asks for
    // "testbare Runtime-Klassen", and this one has no Unity dependencies beyond Mathf.
    public sealed class WeaponModifierState
    {
        private readonly List<WeaponModifierData> _activeModifiers = new List<WeaponModifierData>();

        public float DamageMultiplier { get; private set; } = 1f;

        public float FireIntervalMultiplier { get; private set; } = 1f;

        public float ProjectileSpeedMultiplier { get; private set; } = 1f;

        public float CriticalChance { get; private set; }

        public float CriticalDamageMultiplier { get; private set; } = 2f;

        public int AdditionalProjectiles { get; private set; }

        // Starts at 1 so a weapon whose DamageProfile applies a status keeps applying it with no
        // modifiers present. A modifier can only scale that chance down or keep it at 1 - giving a
        // status to a weapon that has none is a DamageProfile change, not a modifier.
        public float StatusEffectChance { get; private set; } = 1f;

        // WeaponLoadout.md Set Bonus rule changes (2026-09-22).
        public int AdditionalPierce { get; private set; }

        public int CriticalEveryNthShot { get; private set; }

        // U4: the status weapons' stand-ins for crit set bonuses (Cryo Lance x6, Arc Caster x5).
        public int DoubleDamageEveryNthShot { get; private set; }

        public float ShockDamageMultiplier { get; private set; } = 1f;

        public bool FullRing { get; private set; }

        // Slice 17 P8 (Ring Discharge): a FullRing value of 2 or more rings every Nth volley only;
        // 0 = off. A value in (0, 2) keeps meaning "every volley" (FullRing), as the set bonuses author it.
        public int FullRingEveryNth { get; private set; }

        public const int MinFullRingEveryNth = 3;

        public bool ExplodeOnExpire { get; private set; }

        // E19 (PLAYTEST_2026-12-22 U5): a modifier asked for the expiry burst, but a status weapon never bursts.
        public bool ExplodeOnExpireBlocked { get; private set; }

        public bool ExplodeOnImpact { get; private set; }

        public bool SlowOnHit { get; private set; }

        public float HeldDamageRampPerSecond { get; private set; }

        // Slice 17 P8 (Heat Sink, owner 2026-12-08): the ramp that came from cards (WeaponModifierData)
        // stops rising after CardRampCapSeconds of held fire; the set-bonus ramp (Beam Perfected) does not.
        public float CardHeldDamageRampPerSecond { get; private set; }

        public const float CardRampCapSeconds = 8f;

        public float SpreadAngleMultiplier { get; private set; } = 1f;

        public int MagazineBonus { get; private set; }

        public float ReloadTimeMultiplier { get; private set; } = 1f;

        // NEW_CARD_MECHANICS (2026-09-29): on-hit chances, rolled per shot.
        public float PoisonChance { get; private set; }

        public float ShockChance { get; private set; }

        public float BleedChance { get; private set; }

        public float BurnChance { get; private set; }

        // Slice 17 P5 (Brittle Frost): Freeze when the weapon's own status did not roll.
        public float FreezeChance { get; private set; }

        public bool VulnerableOnHit { get; private set; }

        // The share of DamageMultiplier / FireIntervalMultiplier that came from the loadout's Set
        // Bonuses, kept apart so the HUD can say "from your loadout" separately from "from your
        // cards" (WeaponLoadout.md Runtime).
        public float LoadoutDamageMultiplier { get; private set; } = 1f;

        public float LoadoutFireIntervalMultiplier { get; private set; } = 1f;

        public IReadOnlyList<WeaponModifierData> ActiveModifiers => _activeModifiers;

        public bool HasActiveModifiers => _activeModifiers.Count > 0;

        // Bumped whenever Rebuild actually changed something, so UI can redraw on a cheap integer
        // compare instead of diffing seven floats every frame.
        public int Version { get; private set; }

        // Returns true when the resolved values differ from the previous call, which is what
        // decides whether a WeaponModified event goes out. Reuses its own list, so calling this
        // once per frame allocates nothing.
        public bool Rebuild(
            string weaponId,
            float baseDamageMultiplier,
            float baseFireIntervalMultiplier,
            float baseProjectileSpeedMultiplier,
            IReadOnlyList<WeaponModifierData> modifiers)
        {
            return Rebuild(weaponId, baseDamageMultiplier, baseFireIntervalMultiplier, baseProjectileSpeedMultiplier, modifiers, null);
        }

        // loadoutEffects are the equipped weapon's active Set Bonus (and Arsenal) effects. They
        // compose multiplicatively with the card modifiers like any other modifier - the order of
        // a product does not matter - but are also accumulated on their own for display.
        public bool Rebuild(
            string weaponId,
            float baseDamageMultiplier,
            float baseFireIntervalMultiplier,
            float baseProjectileSpeedMultiplier,
            IReadOnlyList<WeaponModifierData> modifiers,
            IReadOnlyList<WeaponBonusEffect> loadoutEffects,
            bool isStatusWeapon = false)
        {
            var previousLoadoutDamage = LoadoutDamageMultiplier;
            var previousLoadoutInterval = LoadoutFireIntervalMultiplier;
            var previousRuleSignature = RuleSignature();
            var previousDamage = DamageMultiplier;
            var previousFireInterval = FireIntervalMultiplier;
            var previousProjectileSpeed = ProjectileSpeedMultiplier;
            var previousCriticalChance = CriticalChance;
            var previousCriticalDamage = CriticalDamageMultiplier;
            var previousAdditionalProjectiles = AdditionalProjectiles;
            var previousStatusChance = StatusEffectChance;
            var previousModifierCount = _activeModifiers.Count;

            DamageMultiplier = baseDamageMultiplier;
            FireIntervalMultiplier = baseFireIntervalMultiplier;
            ProjectileSpeedMultiplier = baseProjectileSpeedMultiplier;
            CriticalChance = 0f;
            CriticalDamageMultiplier = 2f;
            AdditionalProjectiles = 0;
            StatusEffectChance = 1f;
            AdditionalPierce = 0;
            CriticalEveryNthShot = 0;
            DoubleDamageEveryNthShot = 0;
            ShockDamageMultiplier = 1f;
            FullRing = false;
            FullRingEveryNth = 0;
            ExplodeOnExpire = false;
            ExplodeOnImpact = false;
            SlowOnHit = false;
            HeldDamageRampPerSecond = 0f;
            CardHeldDamageRampPerSecond = 0f;
            SpreadAngleMultiplier = 1f;
            MagazineBonus = 0;
            ReloadTimeMultiplier = 1f;
            PoisonChance = 0f;
            ShockChance = 0f;
            BleedChance = 0f;
            FreezeChance = 0f;
            BurnChance = 0f;
            VulnerableOnHit = false;
            LoadoutDamageMultiplier = 1f;
            LoadoutFireIntervalMultiplier = 1f;

            var modifiersChanged = false;
            var appliedCount = 0;

            if (modifiers != null)
            {
                for (var index = 0; index < modifiers.Count; index++)
                {
                    var modifier = modifiers[index];

                    if (modifier == null || !modifier.AppliesTo(weaponId))
                    {
                        continue;
                    }

                    if (appliedCount >= _activeModifiers.Count)
                    {
                        _activeModifiers.Add(modifier);
                        modifiersChanged = true;
                    }
                    else if (_activeModifiers[appliedCount] != modifier)
                    {
                        _activeModifiers[appliedCount] = modifier;
                        modifiersChanged = true;
                    }

                    appliedCount++;
                    Apply(modifier);
                }
            }

            if (_activeModifiers.Count > appliedCount)
            {
                _activeModifiers.RemoveRange(appliedCount, _activeModifiers.Count - appliedCount);
                modifiersChanged = true;
            }

            if (loadoutEffects != null)
            {
                for (var index = 0; index < loadoutEffects.Count; index++)
                {
                    var effect = loadoutEffects[index];

                    if (effect.Target == WeaponModifierTarget.DamageMultiplier)
                    {
                        LoadoutDamageMultiplier += effect.Value - 1f;
                    }
                    else if (effect.Target == WeaponModifierTarget.FireIntervalMultiplier)
                    {
                        LoadoutFireIntervalMultiplier *= effect.Value;
                    }

                    Apply(effect.Target, effect.Value);
                }
            }

            CriticalChance = Mathf.Clamp01(CriticalChance);
            CriticalDamageMultiplier = Mathf.Max(1f, CriticalDamageMultiplier);
            AdditionalProjectiles = Mathf.Max(0, AdditionalProjectiles);
            StatusEffectChance = Mathf.Clamp01(StatusEffectChance);
            PoisonChance = Mathf.Clamp01(PoisonChance);
            ShockChance = Mathf.Clamp01(ShockChance);
            BleedChance = Mathf.Clamp01(BleedChance);
            FreezeChance = Mathf.Clamp01(FreezeChance);
            BurnChance = Mathf.Clamp01(BurnChance);
            ExplodeOnExpireBlocked = isStatusWeapon && ExplodeOnExpire;
            ExplodeOnExpire &= !isStatusWeapon;

            var changed = modifiersChanged
                || previousModifierCount != _activeModifiers.Count
                || !Mathf.Approximately(previousDamage, DamageMultiplier)
                || !Mathf.Approximately(previousFireInterval, FireIntervalMultiplier)
                || !Mathf.Approximately(previousProjectileSpeed, ProjectileSpeedMultiplier)
                || !Mathf.Approximately(previousCriticalChance, CriticalChance)
                || !Mathf.Approximately(previousCriticalDamage, CriticalDamageMultiplier)
                || previousAdditionalProjectiles != AdditionalProjectiles
                || !Mathf.Approximately(previousStatusChance, StatusEffectChance)
                || !Mathf.Approximately(previousLoadoutDamage, LoadoutDamageMultiplier)
                || !Mathf.Approximately(previousLoadoutInterval, LoadoutFireIntervalMultiplier)
                || previousRuleSignature != RuleSignature();

            if (changed)
            {
                Version++;
            }

            return changed;
        }

        // Rolls a crit for one shot. Kept here rather than in PlayerCombatController so tower and
        // any future weapon owner crit by the same rule.
        public bool RollCritical()
        {
            return CriticalChance > 0f && Random.value < CriticalChance;
        }

        public bool RollStatusEffect()
        {
            return StatusEffectChance >= 1f || Random.value < StatusEffectChance;
        }

        public float ResolveDamageMultiplier(bool isCritical)
        {
            return isCritical ? DamageMultiplier * CriticalDamageMultiplier : DamageMultiplier;
        }

        // The damage factor after heldSeconds of held fire: set-bonus ramp uncapped, card ramp capped.
        public float HeldDamageRampFactor(float heldSeconds)
        {
            return 1f + HeldDamageRampPerSecond * heldSeconds
                + CardHeldDamageRampPerSecond * Mathf.Min(heldSeconds, CardRampCapSeconds);
        }

        // volleyCount is the slot's count including this volley (1 for the first).
        public bool FiresFullRing(int volleyCount)
        {
            return FullRing || (FullRingEveryNth > 0 && volleyCount % FullRingEveryNth == 0);
        }

        private int RuleSignature()
        {
            return AdditionalPierce
                + CriticalEveryNthShot * 16
                + (FullRing ? 1 << 10 : 0)
                + (ExplodeOnExpire ? 1 << 11 : 0)
                + (SlowOnHit ? 1 << 12 : 0)
                + (ExplodeOnImpact ? 1 << 9 : 0)
                + Mathf.RoundToInt(HeldDamageRampPerSecond * 100f) * (1 << 13)
                + Mathf.RoundToInt(SpreadAngleMultiplier * 100f) * 7
                + MagazineBonus * 131
                + Mathf.RoundToInt(ReloadTimeMultiplier * 100f) * 17
                + Mathf.RoundToInt(PoisonChance * 100f) * 19
                + Mathf.RoundToInt(ShockChance * 100f) * 23
                + Mathf.RoundToInt(BleedChance * 100f) * 29
                + Mathf.RoundToInt(FreezeChance * 100f) * 31
                + FullRingEveryNth * 37
                + Mathf.RoundToInt(CardHeldDamageRampPerSecond * 100f) * 41
                + (VulnerableOnHit ? 1 << 20 : 0)
                + DoubleDamageEveryNthShot * 43
                + Mathf.RoundToInt(ShockDamageMultiplier * 100f) * 47
                + Mathf.RoundToInt(BurnChance * 100f) * 53;
        }

        private void Apply(WeaponModifierData modifier)
        {
            // Card (and relic) modifiers arrive here, set bonuses through Apply(target, value) only.
            if (modifier.Target == WeaponModifierTarget.HeldDamageRamp)
            {
                CardHeldDamageRampPerSecond += modifier.Value;
                return;
            }

            Apply(modifier.Target, modifier.Value);
        }

        private void Apply(WeaponModifierTarget target, float value)
        {
            switch (target)
            {
                case WeaponModifierTarget.DamageMultiplier:
                    // Q12: the same pool the cards' weapon damage starts it at.
                    DamageMultiplier += value - 1f;
                    return;
                case WeaponModifierTarget.FireIntervalMultiplier:
                    FireIntervalMultiplier *= value;
                    return;
                case WeaponModifierTarget.ProjectileSpeedMultiplier:
                    ProjectileSpeedMultiplier *= value;
                    return;
                case WeaponModifierTarget.CriticalChance:
                    CriticalChance += value;
                    return;
                case WeaponModifierTarget.CriticalDamageMultiplier:
                    CriticalDamageMultiplier *= value;
                    return;
                case WeaponModifierTarget.AdditionalProjectiles:
                    AdditionalProjectiles += Mathf.RoundToInt(value);
                    return;
                case WeaponModifierTarget.StatusEffectChance:
                    StatusEffectChance += value;
                    return;
                case WeaponModifierTarget.AdditionalPierce:
                    AdditionalPierce += Mathf.RoundToInt(value);
                    return;
                case WeaponModifierTarget.CriticalEveryNthShot:
                    // The strongest (smallest N) wins; two sources never make it rarer.
                    var every = Mathf.RoundToInt(value);
                    CriticalEveryNthShot = CriticalEveryNthShot <= 0 ? every : Mathf.Min(CriticalEveryNthShot, every);
                    return;
                case WeaponModifierTarget.DoubleDamageEveryNthShot:
                    var doubled = Mathf.RoundToInt(value);
                    DoubleDamageEveryNthShot = DoubleDamageEveryNthShot <= 0 ? doubled : Mathf.Min(DoubleDamageEveryNthShot, doubled);
                    return;
                case WeaponModifierTarget.ShockDamageMultiplier:
                    ShockDamageMultiplier *= value;
                    return;
                case WeaponModifierTarget.FullRing:
                    if (value >= 2f)
                    {
                        // R2.7 (PLAYTEST_2026-12-22): a second Ring Discharge did nothing while the smallest N won.
                        // Every further source now lowers N by one: 6, 5, 4, never below MinFullRingEveryNth.
                        var nth = Mathf.RoundToInt(value);
                        FullRingEveryNth = FullRingEveryNth <= 0 ? nth : Mathf.Max(MinFullRingEveryNth, Mathf.Min(FullRingEveryNth, nth) - 1);
                    }
                    else
                    {
                        FullRing |= value > 0f;
                    }

                    return;
                case WeaponModifierTarget.ExplodeOnExpire:
                    ExplodeOnExpire |= value > 0f;
                    return;
                case WeaponModifierTarget.ExplodeOnImpact:
                    ExplodeOnImpact |= value > 0f;
                    return;
                case WeaponModifierTarget.SlowOnHit:
                    SlowOnHit |= value > 0f;
                    return;
                case WeaponModifierTarget.HeldDamageRamp:
                    HeldDamageRampPerSecond += value;
                    return;
                case WeaponModifierTarget.SpreadAngleMultiplier:
                    SpreadAngleMultiplier *= value;
                    return;
                case WeaponModifierTarget.MagazineBonus:
                    MagazineBonus += Mathf.RoundToInt(value);
                    return;
                case WeaponModifierTarget.ReloadTimeMultiplier:
                    ReloadTimeMultiplier *= value;
                    return;
                case WeaponModifierTarget.PoisonChance:
                    PoisonChance += value;
                    return;
                case WeaponModifierTarget.ShockChance:
                    ShockChance += value;
                    return;
                case WeaponModifierTarget.BleedChance:
                    BleedChance += value;
                    return;
                case WeaponModifierTarget.FreezeChance:
                    FreezeChance += value;
                    return;
                case WeaponModifierTarget.BurnChance:
                    BurnChance += value;
                    return;
                case WeaponModifierTarget.VulnerableOnHit:
                    VulnerableOnHit |= value > 0f;
                    return;
            }
        }
    }
}
