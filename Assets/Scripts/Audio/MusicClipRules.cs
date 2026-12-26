using UnityEngine;

namespace Heartforge.Audio
{
    // STAGE_AUDIO §3.1: Calm and Combat take the stage's own loop when one is set (index = stage - 1);
    // an empty slot, stage 0 (the menu) or the Boss state play the shared clip the caller passes.
    public static class MusicClipRules
    {
        public static AudioClip Pick(MusicState state, int stageIndex, AudioClip[] stageClips, AudioClip shared)
        {
            if (state == MusicState.Boss || stageClips == null)
            {
                return shared;
            }

            var index = stageIndex - 1;
            return index >= 0 && index < stageClips.Length && stageClips[index] != null ? stageClips[index] : shared;
        }

        // G1 (0.4.4): calm and combat go on where they stopped; a boss fight opens its loop from the start.
        public static int ResumeSamples(MusicState state, int stoppedAt, int clipSamples)
        {
            return state == MusicState.Boss || stoppedAt <= 0 || clipSamples <= 0 ? 0 : stoppedAt % clipSamples;
        }
    }
}
