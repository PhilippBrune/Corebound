using System.Collections.Generic;
using Heartforge.Gameplay.Weapons;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // Specs/Endless_and_Heat.md (owner: every recommendation - E1 proposals 1, 2 and 3).
    // The round market's prices and lasting effects, and the Scrap-to-XP bank. The buys live in the
    // run save; this keeps a copy for the hot paths (a tower's and a weapon's damage, the Core's
    // health). Outside Endless everything here is a no-op x1.
    public static class EndlessMarket
    {
        public const int ReforgeBasePrice = 120;
        public const int OverclockBasePrice = 160;
        public const int TemperBasePrice = 200;
        public const int FortifyBasePrice = 150;
        public const float RoundPriceGrowth = 1.4f;
        public const float FortifyPriceGrowth = 1.5f;
        public const float OverclockStep = 0.1f;
        public const float TemperStep = 0.08f;
        public const float FortifyStep = 0.05f;
        public const int ScrapPerExperience = 4;

        // One entry per step bought, keyed by the target's identity ("slot:weaponId",
        // "builtIndex:towerId"): a sold weapon or a tower built anew on that pad drops its steps.
        private static readonly List<string> Tempers = new List<string>();
        private static readonly List<string> Overclocks = new List<string>();

        public static int FortifySteps { get; private set; }

        // Set when an Endless run ends with Scrap left; the summary shows it as an earning.
        public static int LastBankedExperience { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAtSessionStart()
        {
            Tempers.Clear();
            Overclocks.Clear();
            FortifySteps = 0;
            LastBankedExperience = 0;
        }

        public static void Load(RunSaveData save)
        {
            Tempers.Clear();
            Overclocks.Clear();
            FortifySteps = 0;

            if (save == null || !save.IsEndless)
            {
                return;
            }

            Tempers.AddRange(save.MarketTempers);
            Overclocks.AddRange(save.MarketOverclocks);
            FortifySteps = save.CoreFortifySteps;
        }

        // E2: base price in round 2, +40 % a round after it.
        public static int RoundPrice(int basePrice, int round)
        {
            return Mathf.RoundToInt(basePrice * Mathf.Pow(RoundPriceGrowth, Mathf.Max(0, round - 2)));
        }

        // E3: +50 % a purchase, no cap.
        public static int FortifyPrice(int steps)
        {
            return Mathf.RoundToInt(FortifyBasePrice * Mathf.Pow(FortifyPriceGrowth, Mathf.Max(0, steps)));
        }

        // E4: whole XP only; the rate is not multiplied by the round's XP factor.
        public static int BankedExperience(int scrap)
        {
            return Mathf.Max(0, scrap) / ScrapPerExperience;
        }

        public static string TemperKey(int slotIndex, string weaponId) => slotIndex + ":" + weaponId;

        public static string OverclockKey(int builtIndex, string towerId) => builtIndex + ":" + towerId;

        public static int TemperSteps(int slotIndex, string weaponId) => Count(Tempers, TemperKey(slotIndex, weaponId));

        public static int OverclockSteps(int builtIndex, string towerId) => Count(Overclocks, OverclockKey(builtIndex, towerId));

        // Temper works past Legendary only: a copy that is merged down or replaced loses it.
        public static float TemperMultiplier(int slotIndex, string weaponId, int tier)
        {
            return slotIndex < 0 || tier < WeaponTierRules.MaxTier ? 1f : 1f + TemperStep * TemperSteps(slotIndex, weaponId);
        }

        public static float OverclockMultiplier(int builtIndex, string towerId)
        {
            return builtIndex < 0 ? 1f : 1f + OverclockStep * OverclockSteps(builtIndex, towerId);
        }

        public static float CoreFortifyMultiplier => 1f + FortifyStep * FortifySteps;

        public static void AddTemper(ISaveManager saveManager, int slotIndex, string weaponId)
        {
            Tempers.Add(TemperKey(slotIndex, weaponId));
            Persist(saveManager);
        }

        // The steps belong to the copy, so they follow it when two slots change places.
        public static void SwapTempers(ISaveManager saveManager, int first, int second)
        {
            if (first == second || Tempers.Count == 0)
            {
                return;
            }

            for (var index = 0; index < Tempers.Count; index++)
            {
                var split = Tempers[index].IndexOf(':');
                var slot = Tempers[index].Substring(0, split);
                var other = slot == first.ToString() ? second : slot == second.ToString() ? first : -1;

                if (other >= 0)
                {
                    Tempers[index] = other + Tempers[index].Substring(split);
                }
            }

            Persist(saveManager);
        }

        public static void AddOverclock(ISaveManager saveManager, int builtIndex, string towerId)
        {
            Overclocks.Add(OverclockKey(builtIndex, towerId));
            Persist(saveManager);
        }

        public static void AddFortify(ISaveManager saveManager)
        {
            FortifySteps++;
            Persist(saveManager);
        }

        private static int Count(List<string> list, string key)
        {
            var count = 0;

            for (var index = 0; index < list.Count; index++)
            {
                if (list[index] == key)
                {
                    count++;
                }
            }

            return count;
        }

        private static void Persist(ISaveManager saveManager)
        {
            var save = saveManager != null ? saveManager.LoadRunSaveData() : null;

            if (save == null)
            {
                return;
            }

            save.SetMarket(Tempers, Overclocks, FortifySteps);
            saveManager.SaveRunSaveData(save);
        }
    }
}
