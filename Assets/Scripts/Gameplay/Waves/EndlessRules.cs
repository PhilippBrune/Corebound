using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // Specs/DIY/ENDLESS_RUN_2026-11-17.md (owner Q18-Q25, Q39, Q43): the numbers of an Endless run, in
    // one place. WaveManager sets the active round; every system that grows with it reads it here
    // instead of the run save, because enemies spawn every few frames. Round 0 means "not Endless".
    public static class EndlessRules
    {
        private const float HealthPerRound = 0.25f;
        private const float DamagePerRound = 0.25f;
        private const int DamageGrowsUpToRound = 10;
        private const int ExtraBurstFromRound = 3;

        // Playtest 2026-11-22: round 2's Stage 1 brought round 1's enemy count - every round now
        // brings more, +20 % per spawn group and round.
        // shortcut: capped at x4 (round 16) for the enemy count on screen, raise once a late round
        // has been measured.
        private const float CountPerRound = 0.2f;
        private const float MaxCountMultiplier = 4f;
        private const float ExperiencePerRound = 0.1f;
        private const int FullRarityFromRound = 2;

        // Paid by a boss when every relic is already held (Q22), per stage index.
        public const int RelicFallbackScrapPerStage = 60;
        public const int RelicFallbackExperiencePerStage = 250;

        // Achievements for reaching these rounds (Q26, Q40; G19: a round takes about 20 minutes).
        public static readonly int[] AchievementRounds = { 3, 5, 10, 15, 20 };

        public static int ActiveRound { get; private set; }

        public static bool IsActive => ActiveRound > 0;

        public static void SetActiveRound(int round)
        {
            ActiveRound = Mathf.Max(0, round);
        }

        public static float HealthMultiplier(int round) => round <= 0 ? 1f : 1f + HealthPerRound * (round - 1);

        public static float DamageMultiplier(int round) => round <= 0 ? 1f : 1f + DamagePerRound * (Mathf.Min(round, DamageGrowsUpToRound) - 1);

        public static int ExtraBursts(int round) => round >= ExtraBurstFromRound ? 1 : 0;

        public static float CountMultiplier(int round) => round <= 1 ? 1f : Mathf.Min(MaxCountMultiplier, 1f + CountPerRound * (round - 1));

        public static float CurrentCountMultiplier => CountMultiplier(ActiveRound);

        public static float ExperienceMultiplier(int round) => round <= 1 ? 1f : 1f + ExperiencePerRound * (round - 1);

        // Round 2 on uses the Stage 5 rarity everywhere (Q43).
        public static int RarityStage(int round, int stageIndex) => round >= FullRarityFromRound ? 5 : stageIndex;

        public static float CurrentHealthMultiplier => HealthMultiplier(ActiveRound);

        public static float CurrentDamageMultiplier => DamageMultiplier(ActiveRound);

        public static int CurrentExtraBursts => ExtraBursts(ActiveRound);

        public static float CurrentExperienceMultiplier => ExperienceMultiplier(ActiveRound);

        public static string AchievementId(int round) => "ACH_ENDLESS_" + round;

        // The furthest point reached as one number: round, then stage (1-5), then wave (1-7, the
        // boss is 7). Used for the best in Records, the menu row and the Steam leaderboard.
        public static int Score(int round, int stageIndex, int wave)
        {
            var stagesPassed = (Mathf.Max(1, round) - 1) * 5 + Mathf.Clamp(stageIndex, 1, 5);
            return stagesPassed * 10 + Mathf.Clamp(wave, 0, 9);
        }

        // Score back into round, stage and wave - the leaderboard keeps only the number.
        public static (int round, int stage, int wave) Decode(int score)
        {
            var stagesPassed = Mathf.Max(1, score / 10);
            return ((stagesPassed - 1) / 5 + 1, (stagesPassed - 1) % 5 + 1, Mathf.Max(0, score % 10));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSessionStart()
        {
            ActiveRound = 0;
        }
    }
}
