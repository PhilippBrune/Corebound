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

        // Playtest 2026-12-17 T9 / D4: the shared camera's co-op cap and the edge hold. Values as CameraFollowController
        // has them: min 3.5, max 7.5, wall allowance 0.6, framing margin 0.4; the five layouts' arena sizes.
        private static readonly Vector2[] StageArenas = { new Vector2(24f, 15f), new Vector2(27f, 16.5f), new Vector2(30f, 18f), new Vector2(27f, 21f), new Vector2(34.5f, 21f) };
        private static readonly float[] Aspects = { 16f / 9f, 21f / 9f, 4f / 3f };

        private static float ArenaFrame(Vector2 arena, float aspect) => Mathf.Max(arena.y * 0.5f + 0.4f, (arena.x * 0.5f + 0.6f) / aspect);

        [Test]
        public void CoopZoomCap_FramesTheWholeArena_AndNeverMore()
        {
            foreach (var players in new[] { 2, 3 })
            {
                foreach (var stageArena in StageArenas)
                {
                    foreach (var aspect in Aspects)
                    {
                        var arena = stageArena * CoopRules.ArenaScaleFor(players);
                        var frame = ArenaFrame(arena, aspect);
                        var cap = CoopRules.ZoomCap(arena, aspect, 0.6f);
                        var spread = CoopRules.ZoomTarget(frame, 1000f, cap, 3.5f, 7.5f, CoopRules.ArenaScaleFor(players), true);

                        Assert.GreaterOrEqual(cap, frame - 1e-4f);
                        // Only a tag's room above the top wall beyond the arena framing.
                        Assert.LessOrEqual(cap, frame + CoopRules.ViewHoldTop - 0.4f + 1e-4f);
                        Assert.AreEqual(cap, spread, 1e-4f, "players spread wider than the arena still stop at the cap");
                        Assert.GreaterOrEqual(CoopRules.ZoomTarget(frame, 0f, cap, 3.5f, 7.5f, CoopRules.ArenaScaleFor(players), true),
                            Mathf.Min(frame, 7.5f * CoopRules.ArenaScaleFor(players)) - 1e-4f, "players together keep the old zoom");
                    }
                }
            }
        }

        [Test]
        public void SoloZoom_IsUnchanged_WhateverThePlayersFrame()
        {
            foreach (var arena in StageArenas)
            {
                var frame = ArenaFrame(arena, 16f / 9f);

                Assert.AreEqual(Mathf.Clamp(frame, 3.5f, 7.5f), CoopRules.ZoomTarget(frame, 1000f, 50f, 3.5f, 7.5f, 1f, false), 1e-4f);
                Assert.AreEqual(Mathf.Clamp(frame, 3.5f, 7.5f), CoopRules.ZoomTarget(frame, 0f, 0f, 3.5f, 7.5f, 1f, false), 1e-4f);
            }
        }

        [Test]
        public void HeldInView_ClampsAnOutsidePoint_InsideWithTheMargins()
        {
            var view = new Rect(-10f, -5f, 20f, 10f);

            Assert.AreEqual(new Vector2(10f - CoopRules.ViewHoldSide, 5f - CoopRules.ViewHoldTop), CoopRules.HeldInView(new Vector2(14f, 9f), view));
            Assert.AreEqual(new Vector2(-10f + CoopRules.ViewHoldSide, -5f + CoopRules.ViewHoldBottom), CoopRules.HeldInView(new Vector2(-12f, -5f), view));
            Assert.AreEqual(new Vector2(3f, -2f), CoopRules.HeldInView(new Vector2(3f, -2f), view), "a point inside stays where it is");
        }

        [Test]
        public void PlayersFrame_HoldsEveryPlayer_AndTheCapViewTakesNoFloor()
        {
            var min = new Vector2(-8f, -4f);
            var max = new Vector2(6f, 3f);
            var aspect = 16f / 9f;
            var size = CoopRules.PlayersFrameSize(min, max, aspect);
            var centre = CoopRules.PlayersFrameCentre(min, max);
            var view = new Rect(centre - new Vector2(size * aspect, size), new Vector2(size * aspect, size) * 2f);

            Assert.AreEqual(min, CoopRules.HeldInView(min, view));
            Assert.AreEqual(max, CoopRules.HeldInView(max, view));

            // The hold at the cap (camera centred, the whole arena framed) never moves a player off a corner of the floor.
            foreach (var stageArena in StageArenas)
            {
                var arena = stageArena * CoopRules.ArenaScaleFor(3);
                var cap = CoopRules.ZoomCap(arena, aspect, 0.6f);
                var capView = new Rect(-cap * aspect, -cap, cap * aspect * 2f, cap * 2f);
                var corner = arena * 0.5f;

                Assert.AreEqual(corner, CoopRules.HeldInView(corner, capView));
                Assert.AreEqual(-corner, CoopRules.HeldInView(-corner, capView));
            }
        }
    }
}
