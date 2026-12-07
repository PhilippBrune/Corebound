using Heartforge.Gameplay.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // 2026-12-07: an enemy blocked by a slanted face slides along it instead of into it.
    public sealed class EnemyAvoidanceTests
    {
        [Test]
        public void SlantedFaceIsSlidAlongNotPushedInto()
        {
            // The Stage 3 landmark's north edge, the player south-west behind it (the stuck Bruiser's numbers).
            var desired = new Vector2(-0.75f, -0.66f).normalized;
            var normal = new Vector2(-0.13f, 0.99f).normalized;

            var side = EnemyRuntimeController.ChooseAvoidSide(desired, normal, 1);
            var steer = EnemyRuntimeController.AvoidanceSteer(desired, normal, side);

            Assert.Greater(Vector2.Dot(steer, desired), 0f, "keeps some progress");
            Assert.Greater(Vector2.Dot(steer, normal), -0.25f, "barely into the face");

            // The old steer, square to the wanted direction on the fallback side, went straight in.
            var old = (desired * 0.35f + new Vector2(-desired.y, desired.x)).normalized;
            Assert.Less(Vector2.Dot(old, normal), -0.8f);
        }

        [Test]
        public void HeadOnFaceUsesTheFallbackSide()
        {
            var desired = Vector2.down;
            var normal = Vector2.up;

            Assert.AreEqual(-1f, EnemyRuntimeController.ChooseAvoidSide(desired, normal, -1));
            Assert.AreEqual(1f, EnemyRuntimeController.ChooseAvoidSide(desired, normal, 1));
        }
    }
}
