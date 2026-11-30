using Heartforge.Gameplay.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // STATUS_EFFECTS S1: the burn jumps to the nearest eligible enemy. Eligibility (alive, not the
    // dying enemy, never the Core or a tower) is decided by ResolveHostileReceiver, which the
    // Poison and contagion spreads share; this pins the choice among the eligible ones.
    public sealed class BurnJumpTargetTests
    {
        [Test]
        public void PicksTheNearestEligible()
        {
            var positions = new[] { new Vector2(2f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-1f, 0f) };
            var eligible = new[] { true, true, true };

            Assert.AreEqual(1, CombatHitReceiver.PickNearest(Vector2.zero, positions, eligible, 3));
        }

        [Test]
        public void SkipsANearerOneThatIsNotEligible()
        {
            var positions = new[] { new Vector2(0.2f, 0f), new Vector2(2f, 0f) };
            var eligible = new[] { false, true };

            Assert.AreEqual(1, CombatHitReceiver.PickNearest(Vector2.zero, positions, eligible, 2));
        }

        [Test]
        public void NoEligibleMeansNoJump()
        {
            var positions = new[] { new Vector2(1f, 0f) };

            Assert.AreEqual(-1, CombatHitReceiver.PickNearest(Vector2.zero, positions, new[] { false }, 1));
            Assert.AreEqual(-1, CombatHitReceiver.PickNearest(Vector2.zero, positions, new[] { true }, 0));
        }
    }
}
