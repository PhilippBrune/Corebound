using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Weapons
{
    [Serializable]
    public struct WeaponBonusEffect
    {
        [SerializeField] private WeaponModifierTarget _target;
        [SerializeField] private float _value;

        public WeaponBonusEffect(WeaponModifierTarget target, float value)
        {
            _target = target;
            _value = value;
        }

        public WeaponModifierTarget Target => _target;

        public float Value => _value;
    }

    // WeaponLoadout.md, Synergy: one tier of a weapon's Set Bonus ladder (Paired 2 / Aligned 3 /
    // Focused 4 / Synchronised 5 / Perfected 6). The spec lists the effects as references to
    // WeaponModifierData assets; they are inline (target, value) pairs instead, because a bonus
    // effect belongs to exactly one tier of one weapon and fifteen single-number assets per weapon
    // would be noise. The targets and their stacking rules are WeaponModifierTarget's, unchanged.
    [Serializable]
    public sealed class WeaponSetBonusData
    {
        [SerializeField] private int _requiredCopies = 2;
        [SerializeField] private string _displayName = "Paired";
        [SerializeField] private string _displayNameDe = "Gepaart";
        [SerializeField] private string _description = string.Empty;
        [SerializeField] private string _descriptionDe = string.Empty;
        [SerializeField] private WeaponBonusEffect[] _effects = Array.Empty<WeaponBonusEffect>();

        public int RequiredCopies => Mathf.Clamp(_requiredCopies, 2, 6);

        public string DisplayName => LocalizationService.Resolve(_displayName, _displayNameDe);

        public string Description => LocalizationService.Resolve(_description, _descriptionDe);

        public WeaponBonusEffect[] Effects => _effects;
    }

    // Per-copy in-run tier (owner decision 2026-09-22: "each weapon needs to be upgraded
    // separately"). Reuses CardRarity so a copy's tier reads with the same colour language as
    // cards. Numbers are data-light on purpose: four fixed steps, tuned in one place.
    public static class WeaponTierRules
    {
        public const int MaxTier = (int)CardRarity.Legendary;

        private static readonly float[] DamageMultipliers = { 1f, 1.2f, 1.45f, 1.75f };
        private static readonly float[] FireIntervalMultipliers = { 1f, 0.95f, 0.9f, 0.85f };

        public static float DamageMultiplier(int tier)
        {
            return DamageMultipliers[Mathf.Clamp(tier, 0, MaxTier)];
        }

        public static float FireIntervalMultiplier(int tier)
        {
            return FireIntervalMultipliers[Mathf.Clamp(tier, 0, MaxTier)];
        }

        // Scrap to raise a copy from tier to tier + 1 (raised from 0.75x on 2026-09-22: "increase the
        // cost of upgrading weapons in a run"). Scales with the weapon's price so an
        // expensive weapon is expensive to improve, and with the tier so Legendary is a goal.
        // Playtest 2026-11-22 ("weapon upgrades feel too cheap next to tower upgrades"): geometric
        // like the tower levels (x1.5-1.8 a step) instead of linear - a Rapid copy 24 / 43 / 78
        // Scrap instead of 15 / 30 / 45, while one step still adds about a quarter of its DPS.
        public static int UpgradeCost(WeaponData weapon, int tier)
        {
            var basePrice = weapon != null ? weapon.BasePurchaseCost : 14;
            return Mathf.RoundToInt(basePrice * UpgradeCostBase * Mathf.Pow(UpgradeCostGrowth, Mathf.Clamp(tier, 0, MaxTier)));
        }

        private const float UpgradeCostBase = 2f;
        private const float UpgradeCostGrowth = 1.8f;

        // WeaponLoadout.md, Selling: 50% of what the copy cost, rounded down.
        public static int SellValue(int purchasePrice)
        {
            return Mathf.Max(0, purchasePrice) / 2;
        }
    }

    public readonly struct ActiveSetBonus
    {
        public ActiveSetBonus(WeaponData weapon, int copies, WeaponSetBonusData tier, WeaponSetBonusData nextTier, int equippedCopies = -1)
        {
            Weapon = weapon;
            Copies = copies;
            EquippedCopies = equippedCopies >= 0 ? equippedCopies : copies;
            Tier = tier;
            NextTier = nextTier;
        }

        public WeaponData Weapon { get; }

        // The copies the Set Bonus counts. For the Vanguard that is one more than are equipped
        // (Loadout Discipline), so panels show both: "x3 (+1)" (Open Topics 5, (a), 2026-10-07).
        public int Copies { get; }

        public int EquippedCopies { get; }

        public WeaponSetBonusData Tier { get; }

        public WeaponSetBonusData NextTier { get; }
    }

    // WeaponLoadout.md Runtime: "a plain class, testable - takes the six equipped WeaponData
    // references and returns the active Set Bonuses plus the Arsenal flag. Pure function of the
    // loadout." Copies are counted by WeaponId alone (owner decision 2026-09-22: different tiers
    // of one weapon count toward the same Set Bonus).
    public static class WeaponSetBonusResolver
    {
        public const int ArsenalDistinctWeapons = 6;
        public const float ArsenalDamageMultiplier = 1.12f;
        public const int ArsenalProjectileBudgetHeadroom = 1;

        public static bool Resolve(IReadOnlyList<WeaponData> equipped, List<ActiveSetBonus> result)
        {
            result.Clear();

            if (equipped == null)
            {
                return false;
            }

            var counted = new List<WeaponData>(6);
            var copies = new List<int>(6);
            var filled = 0;

            for (var index = 0; index < equipped.Count; index++)
            {
                var weapon = equipped[index];

                if (weapon == null)
                {
                    continue;
                }

                filled++;
                var found = -1;

                for (var countedIndex = 0; countedIndex < counted.Count; countedIndex++)
                {
                    if (counted[countedIndex].WeaponId == weapon.WeaponId)
                    {
                        found = countedIndex;
                        break;
                    }
                }

                if (found < 0)
                {
                    counted.Add(weapon);
                    copies.Add(1);
                }
                else
                {
                    copies[found]++;
                }
            }

            // Vanguard (CHARACTER_CLASSES_2026-09-30): from two copies on, every archetype counts one
            // copy more, and the largest stack more again with the Full Kit card or tree node.
            var largest = -1;

            for (var index = 0; index < counted.Count; index++)
            {
                if (largest < 0 || copies[index] > copies[largest])
                {
                    largest = index;
                }
            }

            for (var index = 0; index < counted.Count; index++)
            {
                var effective = copies[index];

                // Full Kit counts on the largest stack from its first copy (playtest 0.2.4: with a single
                // weapon, as in a first run, it did nothing); the Vanguard's copy discount still starts at two.
                var focus = index == largest ? Heartforge.Gameplay.Combat.CharacterEffects.SetBonusFocusBonus : 0;

                if (effective >= 2 || focus > 0)
                {
                    effective += (effective >= 2 ? Heartforge.Gameplay.Combat.CharacterEffects.SetBonusCopyDiscount : 0) + focus;
                    effective = System.Math.Min(ArsenalDistinctWeapons, effective);
                }

                // Only the highest tier reached applies; tiers do not stack with each other.
                var tier = FindTier(counted[index], effective, out var nextTier);

                if (tier != null || nextTier != null)
                {
                    result.Add(new ActiveSetBonus(counted[index], effective, tier, nextTier, copies[index]));
                }
            }

            // Six distinct archetypes; mutually exclusive with every Set Bonus by construction.
            return counted.Count >= ArsenalDistinctWeapons && filled >= ArsenalDistinctWeapons;
        }

        // R2.6 (PLAYTEST_2026-12-22): the set tiers and the Arsenal that putting `replacement` into
        // `slotIndex` gains and loses, as "Paired (Scorcher ×2)" and "Focused (Rapid ×4 → ×3)".
        // Copies are the equipped ones, the count the player sees in the slots.
        public static void DiffReplace(IReadOnlyList<WeaponData> equipped, int slotIndex, WeaponData replacement, List<string> gained, List<string> lost)
        {
            gained.Clear();
            lost.Clear();
            var after = new WeaponData[equipped.Count];

            for (var index = 0; index < after.Length; index++)
            {
                after[index] = index == slotIndex ? replacement : equipped[index];
            }

            var beforeBonuses = new List<ActiveSetBonus>(6);
            var afterBonuses = new List<ActiveSetBonus>(6);
            var arsenalBefore = Resolve(equipped, beforeBonuses);
            var arsenalAfter = Resolve(after, afterBonuses);

            foreach (var now in afterBonuses)
            {
                var was = Find(beforeBonuses, now.Weapon.WeaponId);

                if (now.Tier != null && now.Tier.RequiredCopies > (was.Tier != null ? was.Tier.RequiredCopies : 0))
                {
                    gained.Add(now.Tier.DisplayName + " (" + now.Weapon.DisplayName + " ×" + now.EquippedCopies + ")");
                }
            }

            foreach (var was in beforeBonuses)
            {
                var now = Find(afterBonuses, was.Weapon.WeaponId);

                if (was.Tier != null && (now.Tier == null || now.Tier.RequiredCopies < was.Tier.RequiredCopies))
                {
                    lost.Add(was.Tier.DisplayName + " (" + was.Weapon.DisplayName + " ×" + was.EquippedCopies + " → ×" + now.EquippedCopies + ")");
                }
            }

            var arsenal = LocalizationService.Resolve("Arsenal (six different weapons)", "Arsenal (sechs verschiedene Waffen)");

            if (arsenalAfter && !arsenalBefore)
            {
                gained.Add(arsenal);
            }
            else if (arsenalBefore && !arsenalAfter)
            {
                lost.Add(arsenal);
            }
        }

        private static ActiveSetBonus Find(List<ActiveSetBonus> bonuses, string weaponId)
        {
            foreach (var bonus in bonuses)
            {
                if (bonus.Weapon.WeaponId == weaponId)
                {
                    return bonus;
                }
            }

            return default;
        }

        public static WeaponSetBonusData FindTier(WeaponData weapon, int copies, out WeaponSetBonusData nextTier)
        {
            nextTier = null;
            WeaponSetBonusData best = null;
            var bonuses = weapon.SetBonuses;

            if (bonuses == null)
            {
                return null;
            }

            for (var index = 0; index < bonuses.Length; index++)
            {
                var bonus = bonuses[index];

                if (bonus == null)
                {
                    continue;
                }

                if (bonus.RequiredCopies <= copies && (best == null || bonus.RequiredCopies > best.RequiredCopies))
                {
                    best = bonus;
                }
                else if (bonus.RequiredCopies > copies && (nextTier == null || bonus.RequiredCopies < nextTier.RequiredCopies))
                {
                    nextTier = bonus;
                }
            }

            return best;
        }
    }
}
