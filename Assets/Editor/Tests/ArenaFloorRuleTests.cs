using Heartforge.Gameplay.Player;
using Heartforge.Gameplay.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-12-17 O3 ("man klippt durch die mittel boundary"): the floor rule follows the landmark shape that
    // blocks (the art's traced outline), so a player in a corner of the authored polygon the round art leaves open
    // stays where they are instead of being put back toward the Core - across the landmark.
    public sealed class ArenaFloorRuleTests
    {
        [TearDown]
        public void Clear() => ArenaLayoutRuntime.DebugUse(null, 1, false);

        [Test]
        public void PolygonCornerOutsideTheArt_IsFloor_AndThePlayerIsNotMoved()
        {
            var openCorners = 0;

            for (var stage = 1; stage <= 5; stage++)
            {
                var data = AssetDatabase.LoadAssetAtPath<StageArenaLayoutData>("Assets/ScriptableObjects/Gameplay/Waves/ArenaLayout_Stage" + stage + ".asset");
                var art = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSpriteTrimmed(StageArenaArtPresenter.LandmarkArtPath(stage), 1f);
                Assert.NotNull(art, "stage " + stage + " landmark art");

                foreach (var authored in data.Variants)
                {
                    foreach (var variant in new[] { authored, authored.Mirrored() })
                    {
                        var mirrored = variant != authored;
                        var solid = StageArenaArtPresenter.LandmarkSolidOutline(art, variant.Landmark, mirrored);
                        ArenaLayoutRuntime.DebugUse(variant, stage, mirrored);
                        ArenaLayoutRuntime.UseSolidLandmark(solid);
                        var centre = Vector2.zero;

                        foreach (var point in solid)
                        {
                            centre += point / solid.Length;
                        }

                        Assert.IsFalse(ArenaLayoutRuntime.IsOpenFloor(centre, 0f), variant.Name + ": the art's middle is no floor");

                        foreach (var corner in variant.Landmark)
                        {
                            var inside = Vector2.MoveTowards(corner, centre, 0.1f);

                            if (!ArenaLayoutVariant.Contains(variant.Landmark, inside) || ArenaLayoutVariant.Contains(solid, inside))
                            {
                                continue;
                            }

                            openCorners++;
                            Assert.AreEqual(inside, PlayerController.KeptOnFloor(inside), variant.Name + (mirrored ? " mirrored" : string.Empty) + " corner " + corner);
                        }
                    }
                }
            }

            // Not vacuous: the round art leaves polygon corners open on every stage (wall walk test, 2026-12-20).
            Assert.Greater(openCorners, 10);
        }

        [Test]
        public void WithoutArt_ThePolygonStaysTheLandmark()
        {
            var data = AssetDatabase.LoadAssetAtPath<StageArenaLayoutData>("Assets/ScriptableObjects/Gameplay/Waves/ArenaLayout_Stage1.asset");
            var variant = data.Variants[0];
            ArenaLayoutRuntime.DebugUse(variant, 1, false);
            var centre = Vector2.zero;

            foreach (var point in variant.Landmark)
            {
                centre += point / variant.Landmark.Length;
            }

            Assert.IsFalse(ArenaLayoutRuntime.IsOpenFloor(centre, 0f));
            Assert.IsNull(StageArenaArtPresenter.LandmarkSolidOutline(null, variant.Landmark, false));
        }
    }
}
