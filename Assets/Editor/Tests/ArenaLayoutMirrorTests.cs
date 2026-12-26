using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using Heartforge.SaveSystem;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // ARENA_LAYOUT_MIRROR (0.4.0): every authored layout reflected left-right still holds, the roll that
    // online copies share keeps 0.3.0's index and gate seed, and a save from before the bit loads plain.
    public sealed class ArenaLayoutMirrorTests
    {
        [Test]
        public void MirroredNegatesEveryCoordinate()
        {
            foreach (var (_, variant) in AllLayouts())
            {
                var mirrored = variant.Mirrored();
                AssertMirrored(variant.Outline, mirrored.Outline, true, variant.Name + " outline");
                AssertMirrored(variant.Landmark, mirrored.Landmark, true, variant.Name + " landmark");
                AssertMirrored(variant.Nodes, mirrored.Nodes, false, variant.Name + " nodes");
                AssertMirrored(variant.Pads, mirrored.Pads, false, variant.Name + " pads");
                AssertMirrored(variant.CorePads, mirrored.CorePads, false, variant.Name + " core pads");
                AssertMirrored(variant.FeaturePositions, mirrored.FeaturePositions, false, variant.Name + " features");
            }
        }

        [Test]
        public void MirroredKeepsGraphGatesAndSockets()
        {
            foreach (var (_, variant) in AllLayouts())
            {
                var mirrored = variant.Mirrored();
                CollectionAssert.AreEqual(variant.Edges, mirrored.Edges, variant.Name);
                CollectionAssert.AreEqual(variant.GateNodes, mirrored.GateNodes, variant.Name);
                Assert.AreEqual(variant.CoreNode, mirrored.CoreNode, variant.Name);
                Assert.AreEqual(variant.SocketCount, mirrored.SocketCount, variant.Name);
                Assert.AreEqual(variant.BasePadCount, mirrored.BasePadCount, variant.Name);

                for (var socket = 0; socket < variant.SocketCount; socket++)
                {
                    Assert.AreEqual(variant.SocketEdge(socket), mirrored.SocketEdge(socket), variant.Name);
                    var position = variant.SocketPosition(socket);
                    Assert.Less(Vector2.Distance(new Vector2(-position.x, position.y), mirrored.SocketPosition(socket)), 0.001f, variant.Name + " socket " + socket);
                }
            }
        }

        [Test]
        public void MirroredKeepsAreaAndWinding()
        {
            foreach (var (_, variant) in AllLayouts())
            {
                var mirrored = variant.Mirrored();
                Assert.AreEqual(SignedArea(variant.Outline), SignedArea(mirrored.Outline), 0.01f, variant.Name + " outline");
                Assert.AreEqual(SignedArea(variant.Landmark), SignedArea(mirrored.Landmark), 0.01f, variant.Name + " landmark");
            }
        }

        [Test]
        public void MirroringTwiceGivesTheLayoutBack()
        {
            foreach (var (_, variant) in AllLayouts())
            {
                var twice = variant.Mirrored().Mirrored();
                CollectionAssert.AreEqual(variant.Outline, twice.Outline, variant.Name);
                CollectionAssert.AreEqual(variant.Landmark, twice.Landmark, variant.Name);
                CollectionAssert.AreEqual(variant.Nodes, twice.Nodes, variant.Name);
                CollectionAssert.AreEqual(variant.Pads, twice.Pads, variant.Name);
                CollectionAssert.AreEqual(variant.CorePads, twice.CorePads, variant.Name);
                CollectionAssert.AreEqual(variant.FeaturePositions, twice.FeaturePositions, variant.Name);
            }
        }

        [Test]
        public void EveryMirroredLayoutHolds()
        {
            var problems = new List<string>();
            var count = 0;

            for (var stage = 1; stage <= 5; stage++)
            {
                var data = LoadStage(stage);

                foreach (var variant in data.Variants)
                {
                    ArenaLayoutTests.Check(stage, variant.Mirrored(), problems);
                    ArenaLayoutTests.CheckBorder(stage, variant.Mirrored(), data.ArenaSize, problems);
                    count++;
                }
            }

            Assert.AreEqual(15, count);
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void SharedRollKeepsIndexAndGateSeed()
        {
            var mirroredSeen = 0;

            for (var seed = 1; seed <= 200; seed++)
            {
                var stage = 1 + seed % 5;
                var round = seed % 3;

                // The 0.3.0 two-value roll, as ArenaLayoutRuntime.Activate drew it.
                var old = new System.Random(seed ^ (stage * 7919) ^ (round * 104729));
                var oldIndex = old.Next(3);
                var oldGateSeed = old.Next(1, int.MaxValue);

                var roll = ArenaLayoutRuntime.RollShared(seed, stage, round, 3, false);
                Assert.AreEqual(oldIndex, roll.index, "seed " + seed);
                Assert.AreEqual(oldGateSeed, roll.gatePlanSeed, "seed " + seed);
                Assert.AreEqual(roll, ArenaLayoutRuntime.RollShared(seed, stage, round, 3, false), "host and client, seed " + seed);
                mirroredSeen += roll.mirrored ? 1 : 0;

                var tutorial = ArenaLayoutRuntime.RollShared(seed, stage, round, 3, true);
                Assert.AreEqual(0, tutorial.index);
                Assert.IsFalse(tutorial.mirrored, "tutorial, seed " + seed);
            }

            Assert.That(mirroredSeen, Is.InRange(60, 140), "about half mirrored");
        }

        [Test]
        public void SaveWithoutTheBitLoadsPlain()
        {
            var old = JsonUtility.FromJson<RunSaveData>("{\"_saveFormatVersion\":2,\"_arenaLayoutStage\":2,\"_arenaLayoutIndex\":1,\"_gatePlanSeed\":77}");
            Assert.AreEqual(1, old.ArenaLayoutIndex);
            Assert.AreEqual(77, old.GatePlanSeed);
            Assert.IsFalse(old.ArenaLayoutMirrored);

            old.SetArenaLayout(2, 0, 1, 77, true);
            Assert.IsTrue(JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(old)).ArenaLayoutMirrored);
        }

        private static StageArenaLayoutData LoadStage(int stage)
        {
            var data = AssetDatabase.LoadAssetAtPath<StageArenaLayoutData>("Assets/ScriptableObjects/Gameplay/Waves/ArenaLayout_Stage" + stage + ".asset");
            Assert.IsNotNull(data, "Stage " + stage);
            return data;
        }

        private static IEnumerable<(int stage, ArenaLayoutVariant variant)> AllLayouts()
        {
            for (var stage = 1; stage <= 5; stage++)
            {
                foreach (var variant in LoadStage(stage).Variants)
                {
                    yield return (stage, variant);
                }
            }
        }

        private static void AssertMirrored(Vector2[] source, Vector2[] mirrored, bool reversed, string what)
        {
            Assert.AreEqual(source.Length, mirrored.Length, what);

            for (var index = 0; index < source.Length; index++)
            {
                var point = source[reversed ? source.Length - 1 - index : index];
                Assert.AreEqual(new Vector2(-point.x, point.y), mirrored[index], what + " " + index);
            }
        }

        private static float SignedArea(Vector2[] polygon)
        {
            var area = 0f;

            for (var index = 0; index < polygon.Length; index++)
            {
                var a = polygon[index];
                var b = polygon[(index + 1) % polygon.Length];
                area += a.x * b.y - b.x * a.y;
            }

            return area * 0.5f;
        }
    }
}
