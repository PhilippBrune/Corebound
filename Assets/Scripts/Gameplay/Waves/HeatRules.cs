using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // Specs/DIY/HEAT_LEVELS_2026-11-22.md (owner: every recommendation). Heat 1-10 per class: each
    // level adds one rule and keeps the ones below it. Unlocked by a win - Heat 1 after the class's
    // first, Heat N+1 after a win on Heat N. Never in the guided run or Endless (H7, H8). Each dial
    // lives where the game already had it; this only says how far it turns.
    public static class HeatRules
    {
        public const int MaxLevel = 10;
        public const float ExperiencePerLevel = 0.05f;

        public static int ActiveLevel { get; private set; }

        // Set when a won run raised the class's ladder; the run-end "New this run" row names it.
        public static int UnlockedThisRun { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAtSessionStart()
        {
            ActiveLevel = 0;
            UnlockedThisRun = 0;
        }

        public static void SetActiveLevel(int level)
        {
            ActiveLevel = Mathf.Clamp(level, 0, MaxLevel);
        }

        public static bool Has(int rule) => ActiveLevel >= rule;

        // 1: one more elite wave a stage - the first wave the stage has without an elite.
        public static bool AddsEliteWave => Has(1);

        // 2 and 9.
        public static float EnemyHealthMultiplier => Has(2) ? 1.1f : 1f;

        public static float EnemyDamageMultiplier => Has(9) ? 1.15f : 1f;

        // 3: the Core starts each stage at no more than this.
        public static float CoreStageStartCap => Has(3) ? 0.85f : 1f;

        // 4.
        public static float PriceMultiplier => Has(4) ? 1.15f : 1f;

        // F6 (0.4.3, owner): shop prices and rerolls +5 % per level, on top of rule 4. Not towers.
        public const float ShopPricePerLevel = 0.05f;

        public static float ShopPriceMultiplier => 1f + ShopPricePerLevel * ActiveLevel;

        // 5.
        public static float BossHealthMultiplier => Has(5) ? 1.25f : 1f;

        public static float BossSignatureCooldownMultiplier => Has(5) ? 1f / 1.2f : 1f;

        // 6.
        public static int CardChoices(int normal) => Has(6) ? Mathf.Min(normal, 2) : normal;

        // 7.
        public static int ExtraBursts(int stageIndex) => Has(7) && stageIndex >= 3 ? 1 : 0;

        // 8: Field Dressing, Leech Rounds and the Core's regeneration between waves.
        public static float HealingMultiplier => Has(8) ? 0.5f : 1f;

        // 10.
        public static int BossStartPhase(int stageIndex, int restoredPhase) => Has(10) && stageIndex >= 5 ? Mathf.Max(1, restoredPhase) : restoredPhase;

        // H5: +5 % on everything the run pays.
        public static float ExperienceMultiplier => 1f + ExperiencePerLevel * ActiveLevel;

        // D1 (PLAYTEST_2026-12-09, owner): a death takes back 3 % of the run's XP per Heat level, at most
        // 30 %. Heat is no longer only reward (H5); a run ended from the pause menu pays no malus.
        public const float DeathXpMalusPerLevel = 0.03f;
        public const float MaxDeathXpMalus = 0.3f;

        public static float DeathXpMalusFraction(int heat) => Mathf.Min(MaxDeathXpMalus, DeathXpMalusPerLevel * Mathf.Max(0, heat));

        // The XP a death takes back: XP only, and never more than the current level holds, so no level is lost.
        public static int ApplyDeathMalus(int runXp, int heat, int xpIntoCurrentLevel)
        {
            var amount = Mathf.RoundToInt(Mathf.Max(0, runXp) * DeathXpMalusFraction(heat));
            return Mathf.Clamp(amount, 0, Mathf.Max(0, xpIntoCurrentLevel));
        }

        // H6: a win on `wonLevel` unlocks the next one; a lower win never lowers the ladder.
        public static int UnlockAfterWin(int unlocked, int wonLevel)
        {
            return Mathf.Clamp(Mathf.Max(unlocked, wonLevel + 1), 0, MaxLevel);
        }

        public static string Label(int level) => LocalizationService.Resolve("HEAT ", "HITZE ") + level;

        public static string RuleText(int level)
        {
            switch (level)
            {
                case 1: return LocalizationService.Resolve("One more elite wave a stage", "Eine Elitewelle mehr pro Stage");
                case 2: return LocalizationService.Resolve("Enemies +10 % health", "Gegner +10 % Leben");
                case 3: return LocalizationService.Resolve("The Core starts each stage at 85 %", "Der Kern beginnt jede Stage mit 85 %");
                case 4: return LocalizationService.Resolve("Shop and tower prices +15 %", "Shop- und Turmpreise +15 %");
                case 5: return LocalizationService.Resolve("Bosses +25 % health, signature attacks 20 % more often", "Bosse +25 % Leben, Spezialangriffe 20 % häufiger");
                case 6: return LocalizationService.Resolve("Card rewards offer two cards", "Kartenbelohnungen bieten zwei Karten");
                case 7: return LocalizationService.Resolve("One more burst a wave from Stage 3", "Ein Schub mehr pro Welle ab Stage 3");
                case 8: return LocalizationService.Resolve("Healing is halved", "Heilung ist halbiert");
                case 9: return LocalizationService.Resolve("Enemies +15 % damage", "Gegner +15 % Schaden");
                case 10: return LocalizationService.Resolve("The Stage 5 boss opens in its second phase", "Der Boss von Stage 5 beginnt in seiner zweiten Phase");
                default: return string.Empty;
            }
        }
    }
}
