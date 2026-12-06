using System.Linq;
using Heartforge.Demo3DTP;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// The namespace the project's TestRequest.txt runner scans (EditModeTestRequest.TestNamespace).
namespace Heartforge.Editor.Tests
{
    // Round 2 of the third-person demo: the sprite-to-voxel builder and the per-weapon magazine.
    public sealed class TPVoxelAndMagazineTests
    {
        private static readonly Color32 Red = new Color32(200, 20, 20, 255);
        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        private static TPVoxel.Grid Grid(int width, int height, params int[] heights)
        {
            return new TPVoxel.Grid { Width = width, Height = height, Heights = heights, Colors = Enumerable.Repeat(Red, width * height).ToArray() };
        }

        [Test]
        public void Downsample_SkipsTransparentPixels_AndKeepsTheColourOfOpaqueOnes()
        {
            // 4 x 4, the left half opaque red, the right half clear.
            var pixels = new Color32[16];

            for (var index = 0; index < pixels.Length; index++)
            {
                pixels[index] = index % 4 < 2 ? Red : Clear;
            }

            var grid = TPVoxel.Downsample(pixels, 4, 4, 4);
            Assert.AreEqual(4, grid.Width);
            Assert.AreEqual(4, grid.Height);
            Assert.AreEqual(8, grid.Heights.Count(height => height > 0));
            Assert.AreEqual(0, grid.Heights[3], "a clear pixel makes no column");
            Assert.AreEqual(Red, grid.Colors[0]);

            var half = TPVoxel.Downsample(pixels, 4, 4, 2);
            Assert.AreEqual(2, half.Width);
            CollectionAssert.AreEqual(new[] { 1, 0, 1, 0 }, half.Heights, "2 x 2 blocks: the clear half stays empty");
        }

        [Test]
        public void BuildMesh_MakesOneCubePerOpaqueCellAndLevel()
        {
            // 3 x 2 cells, four of them filled two cubes deep.
            var grid = Grid(3, 2, 2, 2, 0, 2, 0, 2);
            var mesh = TPVoxel.BuildMesh(grid, 0.1f, 0.2f, out var cubes);

            Assert.AreEqual(8, cubes);
            Assert.AreEqual(grid.CubeCount, cubes);
            Assert.AreEqual(0.4f, mesh.bounds.size.y, 0.001f, "two cubes of 0.2 m");
            Assert.IsTrue(mesh.colors32.All(color => color.Equals(Red)), "every vertex carries its cell's colour");
        }

        [Test]
        public void BuildMesh_LeavesOutFacesBetweenNeighbours()
        {
            var single = TPVoxel.BuildMesh(Grid(1, 1, 1), 1f, 1f, out _);
            Assert.AreEqual(24, single.vertexCount, "six faces of four corners");
            Assert.AreEqual(36, single.triangles.Length);

            var pair = TPVoxel.BuildMesh(Grid(2, 1, 1, 1), 1f, 1f, out var cubes);
            Assert.AreEqual(2, cubes);
            Assert.AreEqual(40, pair.vertexCount, "the shared face is gone on both cubes: 10 faces");

            var empty = TPVoxel.BuildMesh(Grid(2, 2, 0, 0, 0, 0), 1f, 1f, out cubes);
            Assert.AreEqual(0, cubes);
            Assert.AreEqual(0, empty.vertexCount);
        }

        [Test]
        public void Dome_RaisesTheMiddleOfTheSilhouette_UpToTheDepth()
        {
            var grid = Grid(5, 5, Enumerable.Repeat(1, 25).ToArray());
            TPVoxel.Dome(grid, 5);
            Assert.AreEqual(1, grid.Heights[0], "corner");
            Assert.AreEqual(1, grid.Heights[2], "edge");
            Assert.AreEqual(3, grid.Heights[12], "centre, three cells in");

            var flat = Grid(5, 5, Enumerable.Repeat(1, 25).ToArray());
            TPVoxel.Dome(flat, 2);
            Assert.AreEqual(2, flat.Heights[12], "capped at the depth");
        }

        [Test]
        public void Magazine_EmptyingStartsTheWeaponsReload_ThenRefills()
        {
            var magazine = new TPMagazine(3, 1.5f);
            var volleys = 0;

            for (var frame = 0; frame < 60; frame++)
            {
                volleys += magazine.Tick(0.05f, true, 0f, 0.9f, 0.1f) ? 1 : 0;
            }

            // 3 s of holding the trigger: three rounds, a 1.5 s reload, three more, and the second reload.
            Assert.AreEqual(6, volleys);
            Assert.AreEqual(2, magazine.Reloads);

            magazine = new TPMagazine(3, 1.5f);

            for (var shot = 0; shot < 3; shot++)
            {
                Assert.IsTrue(magazine.Tick(0.2f, true, 0f, 0.9f, 0.1f));
            }

            Assert.IsTrue(magazine.IsReloading);
            Assert.AreEqual(0, magazine.Ammo);
            Assert.IsFalse(magazine.Tick(1.4f, true, 0f, 0.9f, 0.1f), "no shot while reloading");
            Assert.IsTrue(magazine.IsReloading);
            magazine.Tick(0.2f, true, 0f, 0.9f, 0.1f);
            Assert.IsFalse(magazine.IsReloading);
            Assert.AreEqual(3, magazine.Ammo);
        }

        [Test]
        public void Magazine_FiresOnItsInterval()
        {
            var magazine = new TPMagazine(10, 1f);
            Assert.IsTrue(magazine.Tick(0.01f, true, 0f, 0.9f, 0.5f));
            Assert.IsFalse(magazine.Tick(0.3f, true, 0f, 0.9f, 0.5f));
            Assert.IsTrue(magazine.Tick(0.3f, true, 0f, 0.9f, 0.5f));
            Assert.AreEqual(8, magazine.Ammo);
        }

        [Test]
        public void Magazine_TopsUpAfterTheTriggerRests_AndReloadsByHandOnlyWhenNotFull()
        {
            var magazine = new TPMagazine(5, 1f);
            Assert.IsFalse(magazine.BeginReload(), "a full magazine does not reload by hand");
            magazine.Tick(0.01f, true, 0f, 0.9f, 0.1f);
            magazine.Tick(0.5f, false, 0.5f, 0.9f, 0.1f);
            Assert.IsFalse(magazine.IsReloading, "released for less than the idle delay");
            magazine.Tick(0.5f, false, 1f, 0.9f, 0.1f);
            Assert.IsTrue(magazine.IsReloading, "released past the idle delay: top up");

            var byHand = new TPMagazine(5, 1f);
            byHand.Tick(0.01f, true, 0f, 0.9f, 0.1f);
            Assert.IsTrue(byHand.BeginReload());
            Assert.IsFalse(byHand.BeginReload(), "already reloading");

            var endless = new TPMagazine(0, 1f);

            for (var shot = 0; shot < 50; shot++)
            {
                Assert.IsTrue(endless.Tick(1f, true, 0f, 0.9f, 0.1f), "no magazine: never empty");
            }

            Assert.IsFalse(endless.BeginReload());
        }

        [Test]
        public void Magazine_UsesTheRealWeaponValues()
        {
            var launcher = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/ScriptableObjects/Gameplay/Weapons/Weapon_Launcher.asset");
            var magazine = new TPMagazine(launcher.AttackPattern.MagazineSize, launcher.AttackPattern.ReloadSeconds);
            Assert.AreEqual(launcher.AttackPattern.MagazineSize, magazine.Size);
            Assert.AreEqual(launcher.AttackPattern.ReloadSeconds, magazine.ReloadDuration, 0.0001f);
            Assert.Greater(magazine.Size, 0);
        }
    }
}
