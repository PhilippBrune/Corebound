using Heartforge.UI.MainMenu;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-12-09 D-6: What's new scrolls one step per wheel notch, whether the driver reports
    // 120 or 1 per notch, and a touchpad's small values add up instead of each scrolling a step.
    public sealed class ReleaseNotesWheelTests
    {
        [Test]
        public void OneNotch_IsOneStep_InEitherScale()
        {
            var carry = 0f;

            Assert.AreEqual(-1, ReleaseNotes.WheelSteps(ref carry, 120f), "wheel up scrolls up");
            Assert.AreEqual(1, ReleaseNotes.WheelSteps(ref carry, -1f));
            Assert.AreEqual(0f, carry, 1e-4f);
        }

        [Test]
        public void TouchpadFractions_AddUpToOneStep()
        {
            var carry = 0f;
            var steps = 0;

            for (var frame = 0; frame < 4; frame++)
            {
                steps += ReleaseNotes.WheelSteps(ref carry, -0.3f);
            }

            Assert.AreEqual(1, steps, "four 0.3 notches are one step down");
            Assert.AreEqual(0.2f, -carry, 1e-4f);
        }

        [Test]
        public void NoScroll_NoStep()
        {
            var carry = 0f;

            Assert.AreEqual(0, ReleaseNotes.WheelSteps(ref carry, 0f));
        }
    }
}
