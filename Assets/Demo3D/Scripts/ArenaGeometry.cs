using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Demo3D
{
    // Plain 2D maths on the layout's arena-local plane (x, y), which the demo lays on the world's
    // x/z ground. No physics anywhere in the demo: movement and shots are checked against the
    // outline and the landmark polygon directly.
    public static class ArenaGeometry
    {
        public static float SignedArea(Vector2[] polygon)
        {
            var area = 0f;

            for (int index = 0, previous = polygon.Length - 1; index < polygon.Length; previous = index++)
            {
                area += polygon[previous].x * polygon[index].y - polygon[index].x * polygon[previous].y;
            }

            return area * 0.5f;
        }

        // The polygon turned counter-clockwise, so an edge's outward side is always its right.
        public static Vector2[] CounterClockwise(Vector2[] polygon)
        {
            var copy = (Vector2[])polygon.Clone();

            if (SignedArea(copy) < 0f)
            {
                System.Array.Reverse(copy);
            }

            return copy;
        }

        // Ear clipping of a simple counter-clockwise polygon; indices into it, three per triangle.
        public static int[] Triangulate(Vector2[] polygon)
        {
            var triangles = new List<int>();
            var remaining = new List<int>();

            for (var index = 0; index < polygon.Length; index++)
            {
                remaining.Add(index);
            }

            while (remaining.Count > 3)
            {
                if (!ClipOneEar(polygon, remaining, triangles))
                {
                    break; // degenerate input: what was clipped so far is kept
                }
            }

            if (remaining.Count == 3)
            {
                triangles.AddRange(remaining);
            }

            return triangles.ToArray();
        }

        private static bool ClipOneEar(Vector2[] polygon, List<int> remaining, List<int> triangles)
        {
            var count = remaining.Count;

            for (var index = 0; index < count; index++)
            {
                var a = remaining[(index + count - 1) % count];
                var b = remaining[index];
                var c = remaining[(index + 1) % count];

                if (Cross(polygon[b] - polygon[a], polygon[c] - polygon[b]) <= 1e-6f || AnyInside(polygon, remaining, a, b, c))
                {
                    continue;
                }

                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
                remaining.RemoveAt(index);
                return true;
            }

            return false;
        }

        private static bool AnyInside(Vector2[] polygon, List<int> remaining, int a, int b, int c)
        {
            foreach (var other in remaining)
            {
                if (other != a && other != b && other != c && InTriangle(polygon[other], polygon[a], polygon[b], polygon[c]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool InTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c)
        {
            return Cross(b - a, point - a) >= 0f && Cross(c - b, point - b) >= 0f && Cross(a - c, point - c) >= 0f;
        }

        public static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        public static float DistanceToSegment(Vector2 a, Vector2 b, Vector2 point)
        {
            var along = b - a;
            var t = along.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, along) / along.sqrMagnitude) : 0f;
            return Vector2.Distance(point, a + along * t);
        }

        public static float DistanceToEdges(Vector2[] polygon, Vector2 point)
        {
            var best = float.MaxValue;

            for (int index = 0, previous = polygon.Length - 1; index < polygon.Length; previous = index++)
            {
                best = Mathf.Min(best, DistanceToSegment(polygon[previous], polygon[index], point));
            }

            return best;
        }

        // Inside the walls and clear of the landmark, with radius to spare on both.
        public static bool IsWalkable(Vector2[] outline, Vector2[] landmark, Vector2 point, float radius)
        {
            if (!ArenaLayoutVariant.Contains(outline, point) || DistanceToEdges(outline, point) < radius)
            {
                return false;
            }

            return landmark == null || landmark.Length < 3
                || (!ArenaLayoutVariant.Contains(landmark, point) && DistanceToEdges(landmark, point) >= radius);
        }

        // The whole step, else each axis alone, so a body slides along a wall instead of sticking.
        // A body that already stands somewhere unwalkable (a spawn in a gate) moves freely until it is out.
        public static Vector2 Slide(Vector2[] outline, Vector2[] landmark, Vector2 from, Vector2 delta, float radius)
        {
            if (!IsWalkable(outline, landmark, from, radius))
            {
                return from + delta;
            }

            foreach (var step in new[] { delta, new Vector2(delta.x, 0f), new Vector2(0f, delta.y) })
            {
                if (IsWalkable(outline, landmark, from + step, radius))
                {
                    return from + step;
                }
            }

            return from;
        }

        // Dijkstra over the lane network; the node indices from `from` to `to`, empty when unreachable.
        public static List<int> ShortestPath(Vector2[] nodes, Vector2Int[] edges, int from, int to)
        {
            var distance = new float[nodes.Length];
            var previous = new int[nodes.Length];
            var done = new bool[nodes.Length];

            for (var index = 0; index < nodes.Length; index++)
            {
                distance[index] = float.MaxValue;
                previous[index] = -1;
            }

            distance[from] = 0f;

            for (var round = 0; round < nodes.Length; round++)
            {
                var current = -1;

                for (var index = 0; index < nodes.Length; index++)
                {
                    if (!done[index] && distance[index] < float.MaxValue && (current < 0 || distance[index] < distance[current]))
                    {
                        current = index;
                    }
                }

                if (current < 0)
                {
                    break;
                }

                done[current] = true;

                foreach (var edge in edges)
                {
                    var other = edge.x == current ? edge.y : edge.y == current ? edge.x : -1;

                    if (other < 0 || done[other])
                    {
                        continue;
                    }

                    var length = distance[current] + Vector2.Distance(nodes[current], nodes[other]);

                    if (length < distance[other])
                    {
                        distance[other] = length;
                        previous[other] = current;
                    }
                }
            }

            var path = new List<int>();

            if (distance[to] == float.MaxValue)
            {
                return path;
            }

            for (var node = to; node >= 0; node = previous[node])
            {
                path.Insert(0, node);
            }

            return path;
        }
    }
}
