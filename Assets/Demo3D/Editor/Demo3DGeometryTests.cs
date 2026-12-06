using Heartforge.Demo3D;
using NUnit.Framework;
using UnityEngine;

// The namespace the project's TestRequest.txt runner scans (EditModeTestRequest.TestNamespace).
namespace Heartforge.Editor.Tests
{
    // The 3D demo's plain maths: floor triangulation, movement against walls and landmark, lanes.
    public sealed class Demo3DGeometryTests
    {
        // Stage 1 "Kiln Hall" outline, as written by Tools/build_arena_layouts.py (clockwise).
        private static readonly Vector2[] KilnHall =
        {
            new Vector2(-10.5f, 5.4f), new Vector2(2.4f, 6f), new Vector2(6.6f, 3.9f), new Vector2(10.5f, 3.9f),
            new Vector2(10.5f, -3.9f), new Vector2(4.5f, -6f), new Vector2(-3.9f, -6f), new Vector2(-10.5f, -3.3f)
        };

        private static readonly Vector2[] LShape =
        {
            new Vector2(0f, 0f), new Vector2(4f, 0f), new Vector2(4f, 1f), new Vector2(1f, 1f), new Vector2(1f, 4f), new Vector2(0f, 4f)
        };

        [Test]
        public void Triangulate_CoversTheWholeArea_ForConvexAndConcaveOutlines()
        {
            foreach (var outline in new[] { KilnHall, LShape })
            {
                var polygon = ArenaGeometry.CounterClockwise(outline);
                var triangles = ArenaGeometry.Triangulate(polygon);
                var area = 0f;

                for (var index = 0; index < triangles.Length; index += 3)
                {
                    area += ArenaGeometry.SignedArea(new[] { polygon[triangles[index]], polygon[triangles[index + 1]], polygon[triangles[index + 2]] });
                }

                Assert.AreEqual(polygon.Length - 2, triangles.Length / 3);
                Assert.AreEqual(Mathf.Abs(ArenaGeometry.SignedArea(outline)), area, 0.001f);
            }
        }

        [Test]
        public void CounterClockwise_TurnsAClockwiseOutline()
        {
            Assert.Less(ArenaGeometry.SignedArea(KilnHall), 0f);
            Assert.Greater(ArenaGeometry.SignedArea(ArenaGeometry.CounterClockwise(KilnHall)), 0f);
        }

        [Test]
        public void Slide_StopsAtTheWall_AndSlidesAlongIt()
        {
            var square = new[] { new Vector2(-5f, -5f), new Vector2(5f, -5f), new Vector2(5f, 5f), new Vector2(-5f, 5f) };
            var block = new[] { new Vector2(1f, -1f), new Vector2(3f, -1f), new Vector2(3f, 1f), new Vector2(1f, 1f) };

            var atWall = ArenaGeometry.Slide(square, null, new Vector2(4.4f, 0f), new Vector2(0.5f, 0.5f), 0.4f);
            Assert.AreEqual(4.4f, atWall.x, 0.0001f);
            Assert.AreEqual(0.5f, atWall.y, 0.0001f);

            var intoBlock = ArenaGeometry.Slide(square, block, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), 0.4f);
            Assert.AreEqual(new Vector2(0.5f, 0f), intoBlock);
            Assert.IsFalse(ArenaGeometry.IsWalkable(square, block, new Vector2(2f, 0f), 0.1f));
        }

        [Test]
        public void ShortestPath_TakesTheShorterLane_AndEndsAtTheCore()
        {
            // Gate 0 -> core 3, via the short node 1 or the long detour over node 2.
            var nodes = new[] { new Vector2(0f, 0f), new Vector2(5f, 1f), new Vector2(5f, 8f), new Vector2(10f, 0f) };
            var edges = new[] { new Vector2Int(0, 1), new Vector2Int(1, 3), new Vector2Int(0, 2), new Vector2Int(2, 3) };

            CollectionAssert.AreEqual(new[] { 0, 1, 3 }, ArenaGeometry.ShortestPath(nodes, edges, 0, 3));
            CollectionAssert.IsEmpty(ArenaGeometry.ShortestPath(nodes, new[] { new Vector2Int(0, 1) }, 0, 3));
        }
    }
}
