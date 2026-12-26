using System;
using UnityEngine;

namespace Heartforge.Gameplay.Shared
{
    // Specs/DIY/TOWERS_AND_MAP_2026-11-17.md (reworked 2026-11-22), Q16-Q18, Q48-Q53: one of three
    // hand-built layouts of a stage - its outline, landmark, waypoint network with gates and Core,
    // barricade sockets, pads and the place of the stage's feature. Coordinates are arena-local
    // (the arena's centre is 0,0), the same space StageData's spawn points use. Authored by
    // Tools/build_arena_layouts.py, which also checks every layout before writing it.
    [Serializable]
    public sealed class ArenaLayoutVariant
    {
        [SerializeField] private string _name = "Layout";
        [SerializeField] private string _nameDe = "Layout";

        // The walls, a closed polygon in order. Movement and the floor end at it.
        [SerializeField] private Vector2[] _outline = Array.Empty<Vector2>();

        // What everyone walks around (Q6): a closed polygon and the sprite it is drawn with.
        [SerializeField] private string _landmarkName = string.Empty;
        [SerializeField] private Vector2[] _landmark = Array.Empty<Vector2>();
        [SerializeField] private Color _landmarkTint = new Color(0.36f, 0.22f, 0.16f, 1f);

        // The lane network (Q16): gates, forks and the Core are nodes; enemies take the shortest
        // open way along the edges.
        [SerializeField] private Vector2[] _nodes = Array.Empty<Vector2>();
        [SerializeField] private Vector2Int[] _edges = Array.Empty<Vector2Int>();
        [SerializeField] private int[] _gateNodes = Array.Empty<int>();
        [SerializeField] private int _coreNode;

        // A barricade closes one edge; it stands at this share of the edge's length from its first node.
        [SerializeField] private int[] _socketEdges = Array.Empty<int>();
        [SerializeField] private float[] _socketAlong = Array.Empty<float>();

        // Lane pads in priority order: the first _basePadCount are open on a stage's first visit, the
        // rest open when the stage before had more (a stage never has fewer slots, owner 2026-11-22).
        [SerializeField] private Vector2[] _pads = Array.Empty<Vector2>();
        [SerializeField] private int _basePadCount = 4;
        [SerializeField] private Vector2[] _corePads = Array.Empty<Vector2>();

        // Where the stage's feature stands: the forge or the crane once, the vents and conduits twice,
        // the power lines at the pads they link.
        [SerializeField] private Vector2[] _featurePositions = Array.Empty<Vector2>();

        // Co-op (MULTIPLAYER scaling): a copy grown about the arena's middle - walls, landmark,
        // lanes, pads and feature spots alike; the authored layout is left as it is.
        public ArenaLayoutVariant Scaled(float factor)
        {
            var copy = (ArenaLayoutVariant)MemberwiseClone();
            copy._outline = Scale(_outline, factor);
            copy._landmark = Scale(_landmark, factor);
            copy._nodes = Scale(_nodes, factor);
            copy._pads = Scale(_pads, factor);
            copy._corePads = Scale(_corePads, factor);
            copy._featurePositions = Scale(_featurePositions, factor);
            return copy;
        }

        // ARENA_LAYOUT_MIRROR (0.4.0): the same layout reflected left-right. Every coordinate's x is negated;
        // the two polygons are also reversed so their winding stays the source's. Node indices, edges,
        // gates and sockets keep their meaning, because the nodes keep their order.
        public ArenaLayoutVariant Mirrored()
        {
            var copy = (ArenaLayoutVariant)MemberwiseClone();
            copy._outline = Mirror(_outline, true);
            copy._landmark = Mirror(_landmark, true);
            copy._nodes = Mirror(_nodes, false);
            copy._pads = Mirror(_pads, false);
            copy._corePads = Mirror(_corePads, false);
            copy._featurePositions = Mirror(_featurePositions, false);
            return copy;
        }

        private static Vector2[] Mirror(Vector2[] points, bool reverse)
        {
            var count = points != null ? points.Length : 0;
            var mirrored = new Vector2[count];

            for (var index = 0; index < count; index++)
            {
                var point = points[reverse ? count - 1 - index : index];
                mirrored[index] = new Vector2(-point.x, point.y);
            }

            return mirrored;
        }

        private static Vector2[] Scale(Vector2[] points, float factor)
        {
            var scaled = new Vector2[points != null ? points.Length : 0];

            for (var index = 0; index < scaled.Length; index++)
            {
                scaled[index] = points[index] * factor;
            }

            return scaled;
        }

        public string Name => Heartforge.UI.LocalizationService.Resolve(_name, _nameDe);

        public Vector2[] Outline => _outline ?? Array.Empty<Vector2>();

        public string LandmarkName => _landmarkName ?? string.Empty;

        public Vector2[] Landmark => _landmark ?? Array.Empty<Vector2>();

        public Color LandmarkTint => _landmarkTint;

        public Vector2[] Nodes => _nodes ?? Array.Empty<Vector2>();

        public Vector2Int[] Edges => _edges ?? Array.Empty<Vector2Int>();

        public int[] GateNodes => _gateNodes ?? Array.Empty<int>();

        public int CoreNode => _coreNode;

        public Vector2 CorePosition => _coreNode >= 0 && _coreNode < Nodes.Length ? Nodes[_coreNode] : Vector2.zero;

        public int GateCount => GateNodes.Length;

        public Vector2 GatePosition(int gate) => gate >= 0 && gate < GateCount && GateNodes[gate] < Nodes.Length ? Nodes[GateNodes[gate]] : Vector2.zero;

        public int SocketCount => Mathf.Min(_socketEdges != null ? _socketEdges.Length : 0, _socketAlong != null ? _socketAlong.Length : 0);

        public int SocketEdge(int socket) => _socketEdges[socket];

        public Vector2 SocketPosition(int socket)
        {
            var edge = Edges[SocketEdge(socket)];
            return Vector2.Lerp(Nodes[edge.x], Nodes[edge.y], Mathf.Clamp01(_socketAlong[socket]));
        }

        // The direction a barricade stands across: perpendicular to its edge.
        public Vector2 SocketAcross(int socket)
        {
            var edge = Edges[SocketEdge(socket)];
            var along = (Nodes[edge.y] - Nodes[edge.x]).normalized;
            return new Vector2(-along.y, along.x);
        }

        public Vector2[] Pads => _pads ?? Array.Empty<Vector2>();

        public int BasePadCount => Mathf.Clamp(_basePadCount, 0, Pads.Length);

        public Vector2[] CorePads => _corePads ?? Array.Empty<Vector2>();

        public Vector2[] FeaturePositions => _featurePositions ?? Array.Empty<Vector2>();

        // "West", "North" ... by where the gate stands from the arena's centre - the gate plan's banner.
        public static string DirectionName(Vector2 position)
        {
            if (Mathf.Abs(position.x) >= Mathf.Abs(position.y))
            {
                return position.x < 0f
                    ? Heartforge.UI.LocalizationService.Resolve("West", "West")
                    : Heartforge.UI.LocalizationService.Resolve("East", "Ost");
            }

            return position.y > 0f
                ? Heartforge.UI.LocalizationService.Resolve("North", "Nord")
                : Heartforge.UI.LocalizationService.Resolve("South", "Süd");
        }

        public static bool Contains(Vector2[] polygon, Vector2 point)
        {
            var inside = false;

            for (int index = 0, previous = polygon.Length - 1; index < polygon.Length; previous = index++)
            {
                var a = polygon[index];
                var b = polygon[previous];

                if ((a.y > point.y) != (b.y > point.y)
                    && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                {
                    inside = !inside;
                }
            }

            return inside;
        }
    }

    // Q52: one per stage, acting on the towers near it.
    public enum StageFeatureKind
    {
        None = 0,
        Forge = 1,
        ReactorVents = 2,
        MagnetCrane = 3,
        FrostConduits = 4,
        PowerLines = 5
    }
}
