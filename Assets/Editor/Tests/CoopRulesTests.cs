using Heartforge.Gameplay.Coop;
using Heartforge.Gameplay.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Specs/DIY/MULTIPLAYER_2026-11-22.md section 2: the scaling table, x1 in a solo run, and the
    // arena grown per side without touching the authored layout.
    public sealed class CoopRulesTests
    {
        [Test]
        public void ScalingTable_GrowsWithThePlayerCount()
        {
            Assert.AreEqual(1f, CoopRules.ArenaScaleFor(1), 1e-4f);
            Assert.AreEqual(1.25f, CoopRules.ArenaScaleFor(2), 1e-4f);
            Assert.AreEqual(1.4f, CoopRules.ArenaScaleFor(3), 1e-4f);
            Assert.AreEqual(1.7f, CoopRules.CountMultiplierFor(2), 1e-4f);
            Assert.AreEqual(2.3f, CoopRules.CountMultiplierFor(3), 1e-4f);
        }

        [Test]
        public void SoloRun_ScalesNothing()
        {
            CoopSession.End();

            Assert.AreEqual(1f, CoopRules.ArenaScale, 1e-4f);
            Assert.AreEqual(1f, CoopRules.EnemyHealthMultiplier, 1e-4f);
            Assert.AreEqual(1f, CoopRules.EnemyDamageMultiplier, 1e-4f);
            Assert.AreEqual(0f, CoopRules.SecondBossHealthShare, 1e-4f);
        }

        [Test]
        public void ScaledLayout_GrowsAboutTheMiddle_AndLeavesTheOriginal()
        {
            var original = new ArenaLayoutVariant();
            typeof(ArenaLayoutVariant).GetField("_pads", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(original, new[] { new Vector2(2f, -1f) });

            var scaled = original.Scaled(1.25f);

            Assert.AreEqual(new Vector2(2.5f, -1.25f), scaled.Pads[0]);
            Assert.AreEqual(new Vector2(2f, -1f), original.Pads[0]);
        }
    }
}
