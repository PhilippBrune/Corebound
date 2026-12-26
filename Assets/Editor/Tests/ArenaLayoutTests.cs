using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // TOWERS_AND_MAP (reworked 2026-11-22): the lane graph, and every authored layout as Unity loads
    // it - what Tools/build_arena_layouts.py checks before writing, checked again on the assets.
    public sealed class ArenaLayoutTests
    {
        [Test]
        public void LaneGraphTakesTheShortestOpenWay()
        {
            // 0 - 1 - 3 short, 0 - 2 - 3 long; closing 1-3 sends it the long way; 4 is cut off.
            var graph = new LaneGraph(
                new[] { new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(1f, -3f), new Vector2(2f, 0f), new Vector2(9f, 9f) },
                new[] { new Vector2Int(0, 1), new Vector2Int(1, 3), new Vector2Int(0, 2), new Vector2Int(2, 3) });

            CollectionAssert.AreEqual(new[] { 0, 1, 3 }, graph.ShortestPath(0, 3));
            CollectionAssert.AreEqual(new[] { 0, 2, 3 }, graph.ShortestPath(0, 3, new HashSet<int> { 1 }));
            Assert.IsEmpty(graph.ShortestPath(0, 4));

            graph.SetClosed(new[] { 1, 3 });
            Assert.IsEmpty(graph.ShortestPath(0, 3), "both ways closed");
        }

        [Test]
        public void EveryStageHasThreeLayoutsThatHold()
        {
            var problems = new List<string>();

            for (var stage = 1; stage <= 5; stage++)
            {
                var data = AssetDatabase.LoadAssetAtPath<StageArenaLayoutData>("Assets/ScriptableObjects/Gameplay/Waves/ArenaLayout_Stage" + stage + ".asset");
                Assert.IsNotNull(data, "Stage " + stage);
                Assert.AreEqual(3, data.Variants.Length, "Stage " + stage + " layouts");
                Assert.AreNotEqual(StageFeatureKind.None, data.FeatureKind, "Stage " + stage + " feature");

                foreach (var variant in data.Variants)
                {
                    Check(stage, variant, problems);
                    CheckBorder(stage, variant, data.ArenaSize, problems);
                }
            }

            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // Playtest 2026-12-09 (D2): the walls stand on the arena's border, so no strip between the
        // border and the outline looks like floor nobody can reach. Each side is touched by the outline.
        internal static void CheckBorder(int stage, ArenaLayoutVariant variant, Vector2 arenaSize, List<string> problems)
        {
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);

            foreach (var point in variant.Outline)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            var half = arenaSize * 0.5f;

            if (Vector2.Distance(min, -half) > 0.01f || Vector2.Distance(max, half) > 0.01f)
            {
                problems.Add("Stage " + stage + " '" + variant.Name + "': outline spans " + min + " to " + max + ", the arena " + -half + " to " + half);
            }
        }

        internal static void Check(int stage, ArenaLayoutVariant variant, List<string> problems)
        {
            var name = "Stage " + stage + " '" + variant.Name + "': ";
            var graph = new LaneGraph(variant.Nodes, variant.Edges);

            for (var gate = 0; gate < variant.GateCount; gate++)
            {
                if (graph.ShortestPath(variant.GateNodes[gate], variant.CoreNode).Count == 0)
                {
                    problems.Add(name + "gate " + gate + " cannot reach the Core");
                }
            }

            for (var socket = 0; socket < variant.SocketCount; socket++)
            {
                var closed = new HashSet<int> { variant.SocketEdge(socket) };

                for (var gate = 0; gate < variant.GateCount; gate++)
                {
                    if (graph.ShortestPath(variant.GateNodes[gate], variant.CoreNode, closed).Count == 0)
                    {
                        problems.Add(name + "socket " + socket + " alone cuts gate " + gate + " off");
                    }
                }
            }

            // Ten slots, so a stage never offers fewer than Stage 5's (owner, 2026-11-22).
            if (variant.Pads.Length + variant.CorePads.Length < 10)
            {
                problems.Add(name + "only " + (variant.Pads.Length + variant.CorePads.Length) + " pads");
            }

            foreach (var pad in variant.Pads)
            {
                if (!ArenaLayoutVariant.Contains(variant.Outline, pad) || ArenaLayoutVariant.Contains(variant.Landmark, pad))
                {
                    problems.Add(name + "pad " + pad + " outside the floor");
                }

                for (var edge = 0; edge < variant.Edges.Length; edge++)
                {
                    if (StageArenaArtPresenter.DistanceToSegment(pad, variant.Nodes[variant.Edges[edge].x], variant.Nodes[variant.Edges[edge].y]) < 0.95f)
                    {
                        problems.Add(name + "pad " + pad + " stands on a lane");
                    }
                }
            }

            if (!ArenaLayoutVariant.Contains(variant.Outline, variant.CorePosition))
            {
                problems.Add(name + "the Core is outside the walls");
            }
        }
    }
}
