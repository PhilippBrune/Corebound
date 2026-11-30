using UnityEngine;

namespace Heartforge.Gameplay.Coop
{
    // Specs/DIY/MULTIPLAYER_2026-11-22.md section 2, the scaling table, and the way back (build step 2).
    // Every number is x1 in a solo run.
    public static class CoopRules
    {
        // Team cards (COOP_CARDS_2026-11-23 section 3): first values, measured with coopN runs.
        public const float TeamCardRadius = 4f;
        public const float CoveringFireWindow = 2f;
        // Rally runs from the start of the wave after a fall (2026-11-29), when few enemies are out yet.
        public const float RallySeconds = 8f;
        public const float LastStandSpeedShare = 0.75f;
        public const float MaxPlatingShare = 0.6f;
        public const float MinCoreBondFactor = 0.4f;
        public const float BuddyRadius = 5f;
        public const float SpotterWindow = 3f;
        public const float CrossfireWindow = 1f;
        public const float GuardianRadius = 6f;
        public const float CorePactRadius = 8f;
        public const float PhoenixStandUpBonus = 0.4f;

        public const float NextWaveHealth = 0.1f;

        private static readonly float[] ArenaScales = { 1f, 1f, 1.25f, 1.4f };
        private static readonly float[] CountMultipliers = { 1f, 1f, 1.7f, 2.3f };
        private static readonly float[] HealthMultipliers = { 1f, 1f, 1.4f, 1.7f };
        private static readonly float[] DamageMultipliers = { 1f, 1f, 1.15f, 1.25f };
        private static readonly float[] SecondBossHealth = { 0f, 0f, 0.6f, 0.8f };

        // Online (COOP_ONLINE step 3), the host's run counts the players on the other PCs too.
        private static int Players => Mathf.Clamp((CoopSession.IsActive ? CoopSession.PlayerCount : 1) + Heartforge.Gameplay.Coop.Online.NetSession.RemotePlayerCount, 1, CoopSession.MaxPlayers);

        public static float ArenaScale => ArenaScales[Players];

        public static float CountMultiplier => CountMultipliers[Players];

        public static float EnemyHealthMultiplier => HealthMultipliers[Players];

        public static float EnemyDamageMultiplier => DamageMultipliers[Players];

        // The second boss's share of its own health; 0 = no second boss (solo).
        public static float SecondBossHealthShare => SecondBossHealth[Players];

        // For tests: the table by player count.
        public static float ArenaScaleFor(int players) => ArenaScales[Mathf.Clamp(players, 1, CoopSession.MaxPlayers)];

        public static float CountMultiplierFor(int players) => CountMultipliers[Mathf.Clamp(players, 1, CoopSession.MaxPlayers)];
    }
}
