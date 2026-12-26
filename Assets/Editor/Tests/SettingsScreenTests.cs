using Heartforge.Settings;
using Heartforge.UI;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Specs/DIY/PLAYTEST_2026-12-09.md D-1 and D-5: every control profile and quality level says
    // what it does in both languages, and the settings scrollbar's thumb and wheel stay in range.
    public sealed class SettingsScreenTests
    {
        [TearDown]
        public void Reset()
        {
            LocalizationService.IsGerman = false;
        }

        [Test]
        public void EveryProfileAndQualityLevel_HasItsOwnDetail_InBothLanguages()
        {
            foreach (var german in new[] { false, true })
            {
                LocalizationService.IsGerman = german;

                for (var index = 0; index < 4; index++)
                {
                    StringAssert.Contains(german ? "Nur Controller" : "Controller only", SettingsText.ValueDetail(SettingsOptionKey.ControlProfile, index));
                }

                for (var index = 0; index < 3; index++)
                {
                    Assert.IsNotEmpty(SettingsText.ValueDetail(SettingsOptionKey.QualityPreset, index));
                }

                Assert.AreNotEqual(SettingsText.ValueDetail(SettingsOptionKey.QualityPreset, 0), SettingsText.ValueDetail(SettingsOptionKey.QualityPreset, 2));
            }

            Assert.IsEmpty(SettingsText.ValueDetail(SettingsOptionKey.HudScale, 1f));
            Assert.IsEmpty(SettingsText.ValueDetail(SettingsOptionKey.ControlProfile, 7));
        }

        [Test]
        public void Thumb_CoversTheVisibleShare_AndEndsAtTheTrackEnd()
        {
            var top = SettingsRouteTargetPresenter.ScrollThumb(0, 8, 6);
            var bottom = SettingsRouteTargetPresenter.ScrollThumb(2, 8, 6);

            Assert.AreEqual(0f, top.x, 1e-4f);
            Assert.AreEqual(0.75f, top.y, 1e-4f);
            Assert.AreEqual(1f, bottom.x + bottom.y, 1e-4f, "the last window's thumb reaches the track's end");
            Assert.AreEqual(1f, SettingsRouteTargetPresenter.ScrollThumb(0, 4, 6).y, 1e-4f);
        }

        [Test]
        public void ScrollTarget_StopsAtBothEnds()
        {
            Assert.AreEqual(0, SettingsRouteTargetPresenter.ScrollTarget(-3, 8, 6));
            Assert.AreEqual(2, SettingsRouteTargetPresenter.ScrollTarget(8, 8, 6));
            Assert.AreEqual(1, SettingsRouteTargetPresenter.ScrollTarget(1, 8, 6));
            Assert.AreEqual(0, SettingsRouteTargetPresenter.ScrollTarget(2, 4, 6));
        }

        // PLAYTEST_2026-12-17 O7: a click on a slider's bar sets the value at that point, on the step grid.
        [Test]
        public void BarClick_SnapsToTheStep_AndStaysInRange()
        {
            Assert.AreEqual(0.7f, SettingsRouteTargetController.BarValueAt(0.68f, 0f, 1f, 0.1f), 1e-5f);
            Assert.AreEqual(0f, SettingsRouteTargetController.BarValueAt(-0.3f, 0f, 1f, 0.1f), 1e-5f);
            Assert.AreEqual(1f, SettingsRouteTargetController.BarValueAt(1.4f, 0f, 1f, 0.1f), 1e-5f);
            Assert.AreEqual(1.1f, SettingsRouteTargetController.BarValueAt(0.5f, 0.8f, 1.4f, 0.1f), 1e-5f);
            Assert.AreEqual(0.5f, SettingsRouteTargetController.BarValueAt(0.4f, 0f, 1f, 0.25f), 1e-5f);
        }
    }
}
