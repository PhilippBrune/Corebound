using Heartforge.Gameplay.Waves;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-11-17 (Q3): the boss comes through the gate farthest from the Core, and not
    // through the one the player stands in.
    public sealed class BossSpawnGateTests
    {
        private static readonly Vector2[] TwoGates = { new Vector2(-5.6f, -2.6f), new Vector2(5.6f, 2.6f) };
        private static readonly Vector2[] ThreeGates = { new Vector2(-7.5f, 0f), new Vector2(7.5f, 0f), new Vector2(0f, 4.2f) };

        [Test]
        public void TakesTheGateFarthestFromTheCore()
        {
            var landing = WaveSpawnPlacement.PickBossGatePosition(TwoGates, new Vector2(4f, 2f), Vector2.zero, 1.6f);

            Assert.Less(landing.x, 0f);
        }

        [Test]
        public void AvoidsTheGateThePlayerStandsIn()
        {
            var landing = WaveSpawnPlacement.PickBossGatePosition(ThreeGates, new Vector2(6f, 0f), new Vector2(-6f, 0f), 1.6f);

            Assert.Greater(landing.y, 0f);
        }

        [Test]
        public void LandsInsideTheGate()
        {
            var landing = WaveSpawnPlacement.PickBossGatePosition(new[] { new Vector2(8f, 0f) }, Vector2.zero, Vector2.zero, 1.6f);

            Assert.AreEqual(6.4f, landing.x, 0.001f);
        }
    }
}
