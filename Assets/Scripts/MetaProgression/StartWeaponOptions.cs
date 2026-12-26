using System.Collections.Generic;
using Heartforge.Gameplay.Weapons;
using Heartforge.SaveSystem;

namespace Heartforge.MetaProgression
{
    // B11 (spec review 2026-09-22): which weapons a new run may start with. A weapon is available
    // when nothing gates it, or when its licence has been bought. Shared by the New Run panel and
    // by PlayerCombatController, so the list the player picks from is exactly the list the run
    // honours.
    public static class StartWeaponOptions
    {
        // The weapon every profile starts with before anything is unlocked.
        public const string DefaultWeaponId = "weapon_rapid";

        public static bool IsAvailable(WeaponData weapon, MetaProgressionSaveData saveData, MetaProgressionDefinitionData definitionData)
        {
            if (weapon == null)
            {
                return false;
            }

            if (weapon.WeaponId == DefaultWeaponId)
            {
                return true;
            }

            var unlockId = ResolveUnlockId(weapon, definitionData);

            // Licensed weapon: the licence is the whole gate, buying it makes it a start option.
            if (!string.IsNullOrWhiteSpace(unlockId))
            {
                return saveData != null && saveData.HasPurchased(unlockId);
            }

            // Unlicensed weapon: it has to have been held in a run at least once (owner 2026-09-25,
            // "a new profile should have only one default weapon; when first picking up a weapon it
            // can be chosen"). Without this a fresh profile could start with any of the five
            // unlicensed weapons, which gave the first run nothing to discover.
            return saveData != null && saveData.HasDiscoveredWeapon(weapon.WeaponId);
        }

        public static void Collect(WeaponCatalogData catalog, MetaProgressionSaveData saveData, MetaProgressionDefinitionData definitionData, List<WeaponData> result)
        {
            result.Clear();

            if (catalog == null || catalog.Weapons == null)
            {
                return;
            }

            for (var index = 0; index < catalog.Weapons.Length; index++)
            {
                var weapon = catalog.Weapons[index];

                if (IsAvailable(weapon, saveData, definitionData))
                {
                    result.Add(weapon);
                }
            }
        }

        // Where a row starts: the profile's own pick if it may still start with it, else the default weapon.
        public static int IndexOf(IReadOnlyList<WeaponData> options, string preferredId)
        {
            var fallback = 0;

            for (var index = 0; options != null && index < options.Count; index++)
            {
                if (options[index] != null && options[index].WeaponId == preferredId)
                {
                    return index;
                }

                if (options[index] != null && options[index].WeaponId == DefaultWeaponId)
                {
                    fallback = index;
                }
            }

            return fallback;
        }

        // A licence is the unlock whose reward is this weapon; the weapons added 2026-09-22 carry
        // no reward reference, so they are matched by the id convention instead
        // ("weapon_railgun" -> "unlock_weapon_railgun").
        private static string ResolveUnlockId(WeaponData weapon, MetaProgressionDefinitionData definitionData)
        {
            if (definitionData == null || definitionData.Unlocks == null)
            {
                return string.Empty;
            }

            var byConvention = "unlock_" + weapon.WeaponId;

            for (var index = 0; index < definitionData.Unlocks.Length; index++)
            {
                var unlock = definitionData.Unlocks[index];

                if (unlock == null)
                {
                    continue;
                }

                if (unlock.WeaponReward == weapon || unlock.UnlockId == byConvention)
                {
                    return unlock.UnlockId;
                }
            }

            return string.Empty;
        }
    }

    // PLAYTEST_2026-12-17 B1: one co-op lobby seat's start-weapon row - the weapons that seat's profile may
    // start with (the same list the New Run panel shows), and the one it stands on.
    public sealed class StartWeaponRow
    {
        public readonly List<WeaponData> Options = new List<WeaponData>();

        public int Index { get; private set; }

        public WeaponData Selected => Index >= 0 && Index < Options.Count ? Options[Index] : null;

        public string SelectedId => Selected != null ? Selected.WeaponId : string.Empty;

        public void Fill(WeaponCatalogData catalog, MetaProgressionSaveData saveData, MetaProgressionDefinitionData definitionData)
        {
            StartWeaponOptions.Collect(catalog, saveData, definitionData, Options);
            Index = StartWeaponOptions.IndexOf(Options, saveData != null ? saveData.PreferredStartWeaponId : string.Empty);
        }

        // Wraps both ways.
        public void Step(int step)
        {
            Index = Options.Count == 0 ? 0 : ((Index + step) % Options.Count + Options.Count) % Options.Count;
        }
    }
}
