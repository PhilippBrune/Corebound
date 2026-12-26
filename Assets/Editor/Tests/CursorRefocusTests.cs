using Heartforge.Input;
using NUnit.Framework;
using Step = Heartforge.Input.PointerGate.RefocusStep;

namespace Heartforge.Editor.Tests
{
    // G1 (PLAYTEST_2026-12-22): the cursor is written again 0.1 s after a refocus, hidden for one frame and
    // shown the next, and once more on the first mouse move after that.
    public sealed class CursorRefocusTests
    {
        [Test]
        public void Refocus_WaitsTheDelayThenHidesThenShows()
        {
            Assert.AreEqual(Step.Waiting, PointerGate.NextRefocusStep(Step.Waiting, 0.05f, false, true));
            Assert.AreEqual(Step.Hide, PointerGate.NextRefocusStep(Step.Waiting, PointerGate.RefocusDelay, false, true));
            Assert.AreEqual(Step.Show, PointerGate.NextRefocusStep(Step.Hide, 0.12f, false, true));
            Assert.AreEqual(Step.Idle, PointerGate.NextRefocusStep(Step.Show, 0.13f, false, true));
        }

        [Test]
        public void MouseMoveInsideTheDelay_DoesNotCutItShort()
        {
            Assert.AreEqual(Step.Waiting, PointerGate.NextRefocusStep(Step.Waiting, 0.01f, true, true));
        }

        [Test]
        public void FirstMouseMoveAfterwards_ReappliesOnlyWhileAwaited()
        {
            Assert.AreEqual(Step.Idle, PointerGate.NextRefocusStep(Step.Idle, 5f, false, true));
            Assert.AreEqual(Step.Hide, PointerGate.NextRefocusStep(Step.Idle, 5f, true, true));
            Assert.AreEqual(Step.Idle, PointerGate.NextRefocusStep(Step.Idle, 5f, true, false));
        }
    }
}
