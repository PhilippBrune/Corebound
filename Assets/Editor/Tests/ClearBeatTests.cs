using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Waves;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-17 T16: the beat between a wave's end and its card.
    public sealed class ClearBeatTests
    {
        [Test]
        public void NormalWave_WaitsOnePointTwoSeconds()
        {
            Assert.AreEqual(1.2f, WaveManager.ClearBeatSeconds(false), 0.0001f);
        }

        [Test]
        public void BossWave_WaitsAtLeastTwoPointFive_AndTheWholeEruption()
        {
            var seconds = WaveManager.ClearBeatSeconds(true);
            Assert.GreaterOrEqual(seconds, 2.5f);
            Assert.GreaterOrEqual(seconds, CombatVfxSpawner.EruptionSeconds, "the card must not cover the boss eruption");
            Assert.AreEqual(0.96f, CombatVfxSpawner.EruptionSeconds, 0.0001f, "three 0.12 s bursts, then a 0.6 s ring and sparks");
        }
    }
}
