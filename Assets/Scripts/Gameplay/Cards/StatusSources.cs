using System;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Weapons;

namespace Heartforge.Gameplay.Cards
{
    // The statuses a hand can put on an enemy. Serialized by value (CardData._needsStatuses), so never renumber.
    [Flags]
    public enum StatusSourceFlags
    {
        None = 0,
        Burn = 1,
        Freeze = 2,
        Poison = 4,
        Bleed = 8,
        Shock = 16
    }

    // PLAYTEST_2026-12-22 R1.4: a card that works on a status (Haemorrhage, Thermal Shock, ...) is offered only while
    // the hand has a source of it. Source cards (Serrated Rounds, Toxic Rounds, ...) need nothing and stay offerable.
    public static class StatusSources
    {
        // One slot: its weapon's own status and whatever its rebuilt modifiers add - cards, relics, set bonuses
        // (Beam's slow, Shredder's Barbed) and innate chances (Shredder, Arc Caster).
        public static StatusSourceFlags Of(WeaponData weapon, WeaponModifierState modifiers)
        {
            if (weapon == null || modifiers == null)
            {
                return StatusSourceFlags.None;
            }

            var flags = StatusSourceFlags.None;
            var profile = weapon.DamageProfile;

            if (profile != null && profile.ApplyStatusEffect && modifiers.StatusEffectChance > 0f)
            {
                flags |= Of(profile.StatusEffectType);
            }

            if (modifiers.SlowOnHit || modifiers.FreezeChance > 0f)
            {
                flags |= StatusSourceFlags.Freeze;
            }

            if (modifiers.BurnChance > 0f)
            {
                flags |= StatusSourceFlags.Burn;
            }

            if (modifiers.PoisonChance > 0f)
            {
                flags |= StatusSourceFlags.Poison;
            }

            if (modifiers.ShockChance > 0f)
            {
                flags |= StatusSourceFlags.Shock;
            }

            if (modifiers.BleedChance > 0f)
            {
                flags |= StatusSourceFlags.Bleed;
            }

            return flags;
        }

        public static StatusSourceFlags Of(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Burn:
                    return StatusSourceFlags.Burn;
                case StatusEffectType.Freeze:
                    return StatusSourceFlags.Freeze;
                case StatusEffectType.Poison:
                    return StatusSourceFlags.Poison;
                case StatusEffectType.Bleed:
                    return StatusSourceFlags.Bleed;
                default:
                    return StatusSourceFlags.None;
            }
        }

        // What a hit must carry to apply these; Freeze travels as the hit's own status (DamageContext.StatusEffect).
        public static CombatHitEffects HitEffectsOf(StatusSourceFlags flags)
        {
            return ((flags & StatusSourceFlags.Burn) != 0 ? CombatHitEffects.Burn : CombatHitEffects.None)
                | ((flags & StatusSourceFlags.Poison) != 0 ? CombatHitEffects.Poison : CombatHitEffects.None)
                | ((flags & StatusSourceFlags.Bleed) != 0 ? CombatHitEffects.Bleed : CombatHitEffects.None)
                | ((flags & StatusSourceFlags.Shock) != 0 ? CombatHitEffects.Shock : CombatHitEffects.None);
        }

        // NeedsStatusCount of the card's needed statuses must have a source; 0 means all of them.
        public static bool Satisfies(CardData card, StatusSourceFlags held)
        {
            return card == null || Satisfies(card.NeedsStatuses, card.NeedsStatusCount, held);
        }

        // The same rule for a relic (0.4.2 D1, RelicData._needsStatuses).
        public static bool Satisfies(StatusSourceFlags needs, int needsCount, StatusSourceFlags held)
        {
            if (needs == StatusSourceFlags.None)
            {
                return true;
            }

            var required = needsCount > 0 ? needsCount : Count(needs);
            return Count(needs & held) >= required;
        }

        public static int Count(StatusSourceFlags flags)
        {
            var count = 0;

            for (var bits = (int)flags; bits != 0; bits &= bits - 1)
            {
                count++;
            }

            return count;
        }
    }
}
