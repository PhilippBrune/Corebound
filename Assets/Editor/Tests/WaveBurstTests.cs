using Heartforge.Gameplay.Waves;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-11-17 (Q11): Stage 1 has 1-2 bursts per wave, Stage 5 3-4; the higher number
    // from the second half of a stage's waves on.
    public sealed class WaveBurstTests
    {
        [Test]
        public void BurstCountFollowsTheStage()
        {
            // stage, wave, waves, expected
            var cases = new[,]
            {
                { 1, 1, 6, 1 }, { 1, 3, 6, 1 }, { 1, 4, 6, 2 }, { 1, 6, 6, 2 },
                { 2, 1, 6, 2 }, { 2, 6, 6, 2 },
                { 3, 1, 6, 2 }, { 3, 6, 6, 3 },
                { 4, 1, 6, 3 }, { 4, 6, 6, 3 },
                { 5, 1, 6, 3 }, { 5, 6, 6, 4 },
            };

            for (var row = 0; row < cases.GetLength(0); row++)
            {
                Assert.AreEqual(cases[row, 3], WaveManager.ResolveBurstCount(cases[row, 0], cases[row, 1], cases[row, 2]),
                    "stage " + cases[row, 0] + " wave " + cases[row, 1]);
            }
        }
    }
}
