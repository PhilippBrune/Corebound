using Heartforge.Gameplay.Combat;
using Heartforge.Settings;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Specs/DIY/PLAYTEST_2026-12-09.md: A6 (3440 x 1440 fills the monitor), D-3 (VFX density per
    // quality preset), D-4 (SDR brightness overlay).
    public sealed class GraphicsSettingsTests
    {
        [Test]
        public void MaxAspect_KeepsUltrawideMonitors_AndClampsSuperwide()
        {
            Assert.AreEqual(new Vector2Int(3440, 1440), SettingsManager.ClampToMaxAspect(new Vector2Int(3440, 1440)));
            Assert.AreEqual(new Vector2Int(2560, 1080), SettingsManager.ClampToMaxAspect(new Vector2Int(2560, 1080)));
            Assert.AreEqual(new Vector2Int(3840, 1600), SettingsManager.ClampToMaxAspect(new Vector2Int(3840, 1600)));
            Assert.AreEqual(new Vector2Int(3456, 1440), SettingsManager.ClampToMaxAspect(new Vector2Int(5120, 1440)), "32:9 keeps its clamp");
        }

        [Test]
        public void VfxDensity_PerPreset()
        {
            Assert.AreEqual(0.4f, SettingsManager.VfxDensityFor(0), 1e-4f);
            Assert.AreEqual(0.7f, SettingsManager.VfxDensityFor(1), 1e-4f);
            Assert.AreEqual(1f, SettingsManager.VfxDensityFor(2), 1e-4f);
            Assert.AreEqual(1f, SettingsManager.VfxDensityFor(5), 1e-4f, "an old save's higher index reads as High");
        }

        // Plain [Test], not [TestCase]: the TestRequest.txt runner skips parameterised tests.
        [Test]
        public void DensityShare_DrawsThatShareOfTheSpawns()
        {
            Assert.AreEqual(40, CountDrawn(0.4f, 100), 1);
            Assert.AreEqual(70, CountDrawn(0.7f, 100), 1);
            Assert.AreEqual(100, CountDrawn(1f, 100));
        }

        private static int CountDrawn(float density, int spawns)
        {
            var carry = 0f;
            var drawn = 0;

            for (var index = 0; index < spawns; index++)
            {
                drawn += CombatVfxSpawner.TakeDensityShare(ref carry, density) ? 1 : 0;
            }

            return drawn;
        }

        [Test]
        public void BrightnessOverlay_DarkensBelowAndLiftsAbove()
        {
            Assert.AreEqual(new Color(0f, 0f, 0f, 0.5f), DisplayOutput.BrightnessOverlayColor(0.5f));
            Assert.AreEqual(0f, DisplayOutput.BrightnessOverlayColor(1f).a, 1e-4f);
            var lift = DisplayOutput.BrightnessOverlayColor(1.5f);
            Assert.AreEqual(1f, lift.r);
            Assert.AreEqual(0.12f, lift.a, 1e-4f);
        }
    }
}
