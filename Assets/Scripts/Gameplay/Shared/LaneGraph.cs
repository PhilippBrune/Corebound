using System.Collections.Generic;
using UnityEngine;

namespace Heartforge.Gameplay.Shared
{
    // The lane network of one layout (TOWERS_AND_MAP Q16): Dijkstra over a dozen nodes, edges
    // closed by raised barricades. Pure, so the Edit Mode tests check every authored layout.
    public sealed class LaneGraph
    {
        private readonly Vector2[] _nodes;
        private readonly Vector2Int[] _edges;
        private readonly HashSet<int> _closedEdges = new HashSet<int>();

        public LaneGraph(Vector2[] nodes, Vector2Int[] edges)
        {
            _nodes = nodes ?? new Vector2[0];
            _edges = edges ?? new Vector2Int[0];
        }

        public void SetClosed(IEnumerable<int> closedEdges)
        {
            _closedEdges.Clear();

            if (closedEdges != null)
            {
                foreach (var edge in closedEdges)
                {
                    _closedEdges.Add(edge);
                }
            }
        }

        // Node indices from `from` to `to`, both included; empty when `to` cannot be reached.
        public List<int> ShortestPath(int from, int to, ICollection<int> extraClosed = null)
        {
            var count = _nodes.Length;
            var path = new List<int>();

            if (from < 0 || from >= count || to < 0 || to >= count)
            {
                return path;
            }

            var distance = new float[count];
            var previous = new int[count];
            var done = new bool[count];

            for (var index = 0; index < count; index++)
            {
                distance[index] = float.MaxValue;
                previous[index] = -1;
            }

            distance[from] = 0f;

            for (var step = 0; step < count; step++)
            {
                var current = -1;

                for (var index = 0; index < count; index++)
                {
                    if (!done[index] && distance[index] < float.MaxValue && (current < 0 || distance[index] < distance[current]))
                    {
                        current = index;
                    }
                }

                if (current < 0 || current == to)
                {
                    break;
                }

                done[current] = true;

                for (var edgeIndex = 0; edgeIndex < _edges.Length; edgeIndex++)
                {
                    if (_closedEdges.Contains(edgeIndex) || (extraClosed != null && extraClosed.Contains(edgeIndex)))
                    {
                        continue;
                    }

                    var edge = _edges[edgeIndex];
                    var other = edge.x == current ? edge.y : edge.y == current ? edge.x : -1;

                    if (other < 0 || other >= count || done[other])
                    {
                        continue;
                    }

                    var candidate = distance[current] + Vector2.Distance(_nodes[current], _nodes[other]);

                    if (candidate < distance[other])
                    {
                        distance[other] = candidate;
                        previous[other] = current;
                    }
                }
            }

            if (distance[to] == float.MaxValue)
            {
                return path;
            }

            for (var node = to; node >= 0; node = previous[node])
            {
                path.Add(node);
            }

            path.Reverse();
            return path;
        }

        public float Length(List<int> path)
        {
            var length = 0f;

            for (var index = 1; path != null && index < path.Count; index++)
            {
                length += Vector2.Distance(_nodes[path[index - 1]], _nodes[path[index]]);
            }

            return length;
        }
    }
}
