using System;
using UnityEngine;

namespace Heartforge.Gameplay.Bosses
{
    public sealed class BossEventArgs : EventArgs
    {
        public BossEventArgs(int stageIndex, int waveIndex, string bossId, string bossName, int phaseIndex, string phaseLabel, float healthNormalized, Vector2 position = default)
        {
            StageIndex = stageIndex;
            WaveIndex = waveIndex;
            BossId = bossId ?? string.Empty;
            BossName = bossName ?? string.Empty;
            PhaseIndex = phaseIndex;
            PhaseLabel = phaseLabel ?? string.Empty;
            HealthNormalized = healthNormalized;
            Position = position;
        }

        public int StageIndex { get; }

        public int WaveIndex { get; }

        public string BossId { get; }

        public string BossName { get; }

        public int PhaseIndex { get; }

        public string PhaseLabel { get; }

        public float HealthNormalized { get; }

        // Where the boss stands (TRANSITION_VFX): the eruption and phase effects are drawn there.
        public Vector2 Position { get; }
    }
}
