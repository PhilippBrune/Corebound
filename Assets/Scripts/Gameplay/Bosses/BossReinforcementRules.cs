using UnityEngine;

namespace Heartforge.Gameplay.Bosses
{
    // BOSS_HELPERS §3.2: when a boss calls reinforcements, kept apart from the controller so tests need no scene.
    public static class BossReinforcementRules
    {
        public const float EnragedIntervalSeconds = 12f;

        // The phase timer starts at 0 on each phase start, and so does lastSpawnAt.
        public static bool ShouldSpawn(float elapsedInPhase, float lastSpawnAt, float interval, bool enraged, int aliveHelpers, int cap)
        {
            if (interval <= 0f || aliveHelpers >= cap)
            {
                return false;
            }

            var wait = enraged ? Mathf.Min(interval, EnragedIntervalSeconds) : interval;
            return elapsedInPhase - lastSpawnAt >= wait;
        }

        public static int NextGroupIndex(int step, int count)
        {
            return count > 0 ? ((step % count) + count) % count : -1;
        }

        public static int ScaledCount(int count, float coopMultiplier)
        {
            return count <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(count * coopMultiplier));
        }
    }
}
