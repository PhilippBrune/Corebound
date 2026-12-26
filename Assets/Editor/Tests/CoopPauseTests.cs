using Heartforge.Gameplay.Coop;
using Heartforge.Gameplay.Waves;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-09 D10: every seat opens the pause menu, the opener steers it, LB/RB walk the players.
    public sealed class CoopPauseTests
    {
        [Test]
        public void Closed_AnySeatMayOpen_ButOnlyP1PassesOtherPresses()
        {
            Assert.IsTrue(WaveStatePresenter.PauseInputAccepted(false, 0, 2, true), "a guest's Start opens it");
            Assert.IsTrue(WaveStatePresenter.PauseInputAccepted(false, 0, 0, false), "P1 as before");
            Assert.IsFalse(WaveStatePresenter.PauseInputAccepted(false, 0, 1, false), "a guest's Confirm with nothing open");
        }

        [Test]
        public void Open_OnlyTheOpenerSteers()
        {
            Assert.IsTrue(WaveStatePresenter.PauseInputAccepted(true, 1, 1, false));
            Assert.IsFalse(WaveStatePresenter.PauseInputAccepted(true, 1, 0, false), "P1 is ignored while P2 steers");
            Assert.IsFalse(WaveStatePresenter.PauseInputAccepted(true, 1, 2, true), "P3's Start neither closes nor takes it");
            Assert.IsTrue(WaveStatePresenter.PauseInputAccepted(true, 0, 0, true), "solo: P1's Start closes it");
        }

        [Test]
        public void CyclePauseSeat_WrapsBothWays()
        {
            Assert.AreEqual(2, WaveStatePresenter.CyclePauseSeat(1, 1, 3));
            Assert.AreEqual(0, WaveStatePresenter.CyclePauseSeat(2, 1, 3));
            Assert.AreEqual(2, WaveStatePresenter.CyclePauseSeat(0, -1, 3));
            Assert.AreEqual(0, WaveStatePresenter.CyclePauseSeat(0, 1, 1), "solo stays on P1");
        }

        // PLAYTEST_2026-12-17 D2: the game runs on only once every seat has confirmed.
        private static readonly System.Func<int, bool> AllPresent = seat => true;

        [Test]
        public void Confirm_EverySeatMustConfirm()
        {
            var confirm = new CoopPauseConfirm();
            confirm.Open(3);
            Assert.IsTrue(confirm.Toggle(1, 10));
            Assert.IsTrue(confirm.Toggle(2, 10), "two seats in one frame both count");
            Assert.IsFalse(confirm.AllConfirmed(AllPresent), "P1 still missing");
            confirm.Toggle(0, 11);
            Assert.IsTrue(confirm.AllConfirmed(AllPresent));
        }

        [Test]
        public void Confirm_PressingAgainUnreadies_OncePerFrame()
        {
            var confirm = new CoopPauseConfirm();
            confirm.Open(2);
            confirm.Toggle(1, 5);
            Assert.IsFalse(confirm.Toggle(1, 5), "Start and A in one frame count once");
            Assert.IsTrue(confirm.IsReady(1));
            confirm.Toggle(1, 6);
            Assert.IsFalse(confirm.IsReady(1), "a second press takes it back");
            confirm.Toggle(0, 7);
            Assert.IsFalse(confirm.AllConfirmed(AllPresent));
            confirm.Toggle(1, 8);
            Assert.IsTrue(confirm.AllConfirmed(AllPresent));
        }

        [Test]
        public void Confirm_ASeatWithoutDeviceCountsAsConfirmed()
        {
            var confirm = new CoopPauseConfirm();
            confirm.Open(3);
            confirm.Toggle(0, 1);
            Assert.IsFalse(confirm.AllConfirmed(AllPresent));
            Assert.IsTrue(confirm.AllConfirmed(seat => seat != 1 && seat != 2), "two dropped pads cannot hold the run");
            Assert.IsFalse(confirm.AllConfirmed(seat => seat != 2), "P2 is there and has not confirmed");
        }

        [Test]
        public void Confirm_SoloNeedsOneConfirm_AndOpenClearsTheLastPause()
        {
            var confirm = new CoopPauseConfirm();
            confirm.Open(1);
            Assert.IsFalse(confirm.Toggle(1, 1), "no seat 2 in solo");
            confirm.Toggle(0, 1);
            Assert.IsTrue(confirm.AllConfirmed(AllPresent));
            confirm.Open(2);
            Assert.IsFalse(confirm.IsReady(0), "a new pause starts with nobody ready");
            Assert.IsTrue(confirm.Toggle(0, 1), "the frame guard resets too");
        }
    }
}
