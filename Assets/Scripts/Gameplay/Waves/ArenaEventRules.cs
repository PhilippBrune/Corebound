namespace Heartforge.Gameplay.Waves
{
    // ARENA_EVENTS_2026-12-09 §3.1: whether a wave gets its stage's event, as a pure function of the
    // stage's gate-plan seed. No state, so a resumed run and every online copy get the same answer.
    // Draws come from a System.Random of their own: UnityEngine.Random (cards, weapons, the layout)
    // and the gate plan's own System.Random are never touched.
    public static class ArenaEventRules
    {
        // Never in wave 1-2 of a stage (0-based wave index below 2).
        public const int FirstEventWaveIndex = 2;

        // The event's own hash. The inputs go through a full mixer first: System.Random's first draw is
        // close to an affine function of its seed, so a plain sum would tie wave N's roll to wave N+1's.
        public static System.Random Draws(int seed, int stage, int round, int waveIndex)
        {
            var hash = Mix(Mix(Mix(Mix((uint)seed ^ 0x2E7E47u) ^ (uint)stage) ^ (uint)round) ^ (uint)waveIndex);
            return new System.Random((int)(hash & 0x7FFFFFFF));
        }

        // A 32-bit finalizer (lowbias32).
        private static uint Mix(uint value)
        {
            unchecked
            {
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;
                return value;
            }
        }

        public static float Chance(float baseChance, int stage, bool tutorial, bool endless, int heatLevel, bool clearedAnyStage)
        {
            if (tutorial || (stage <= 1 && !clearedAnyStage))
            {
                return 0f;
            }

            // A1: Heat 0 halves it outside Endless (Endless runs at Heat 0 by force and keeps the full chance).
            return heatLevel <= 0 && !endless ? baseChance * 0.5f : baseChance;
        }

        // blockedWaves[i]: wave i is an elite wave. A wave past the array (the boss) never rolls.
        public static bool Rolls(int seed, int stage, int round, int waveIndex, bool[] blockedWaves, float chance)
        {
            if (waveIndex < FirstEventWaveIndex || blockedWaves == null || waveIndex >= blockedWaves.Length || blockedWaves[waveIndex])
            {
                return false;
            }

            if (Draws(seed, stage, round, waveIndex).NextDouble() >= chance)
            {
                return false;
            }

            // Never twice in a row; the recursion ends at FirstEventWaveIndex.
            return !Rolls(seed, stage, round, waveIndex - 1, blockedWaves, chance);
        }

        // Seconds into the wave the event starts, from the same hash (its second draw).
        public static float StartDelay(int seed, int stage, int round, int waveIndex, float min, float max)
        {
            var draws = Draws(seed, stage, round, waveIndex);
            draws.NextDouble();
            return min + (float)draws.NextDouble() * (max - min);
        }
    }
}
