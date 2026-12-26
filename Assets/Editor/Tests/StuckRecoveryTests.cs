using Heartforge.Gameplay.Enemies;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-09 B4: a stuck enemy is nudged once, then respawned on its lane; one found inside
    // a wall or landmark is respawned at once.
    public sealed class StuckRecoveryTests
    {
        [Test]
        public void Moving_DoesNothing()
        {
            Assert.AreEqual(EnemyRuntimeController.StuckAction.None, EnemyRuntimeController.DecideStuckAction(0f, 0, false));
            Assert.AreEqual(EnemyRuntimeController.StuckAction.None, EnemyRuntimeController.DecideStuckAction(0f, 1, true), "a moving body is not tested for walls");
        }

        [Test]
        public void ShortStall_WaitsForTheNudgeTime()
        {
            Assert.AreEqual(EnemyRuntimeController.StuckAction.None,
                EnemyRuntimeController.DecideStuckAction(EnemyRuntimeController.StuckNudgeSeconds - 0.5f, 0, false));
        }

        [Test]
        public void FirstStall_Nudges_SecondRespawns()
        {
            var seconds = EnemyRuntimeController.StuckNudgeSeconds;

            Assert.AreEqual(EnemyRuntimeController.StuckAction.Nudge, EnemyRuntimeController.DecideStuckAction(seconds, 0, false));
            Assert.AreEqual(EnemyRuntimeController.StuckAction.Respawn, EnemyRuntimeController.DecideStuckAction(seconds, 1, false));
        }

        [Test]
        public void InsideAWall_RespawnsAtOnce()
        {
            Assert.AreEqual(EnemyRuntimeController.StuckAction.Respawn, EnemyRuntimeController.DecideStuckAction(0.5f, 0, true));
        }
    }
}
