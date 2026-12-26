using Heartforge.Gameplay.Towers;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-12-09, D8 / E6: per-player build menus in local co-op. A slot serves one player at a
    // time (first there keeps it, a tie goes to the lower seat), and each browser sits beside its own
    // player's slot without leaving the screen.
    public sealed class TowerSeatTests
    {
        private static readonly Vector2 Half = new Vector2(960f, 540f);
        private static readonly Vector2 RowSize = new Vector2(660f, 240f);

        [Test]
        public void Solo_HoldsItsSlotWheneverNear()
        {
            var holds = new bool[3];

            TowerService.ResolveSlotClaims(new[] { 2, -1, -1 }, new[] { true, false, false }, holds);
            Assert.IsTrue(holds[0]);

            TowerService.ResolveSlotClaims(new[] { 2, -1, -1 }, new[] { false, false, false }, holds);
            Assert.IsFalse(holds[0]);
        }

        [Test]
        public void TwoSeatsArrivingTogether_LowerSeatGetsTheSlot()
        {
            var holds = new bool[3];

            TowerService.ResolveSlotClaims(new[] { 1, 1, -1 }, new[] { true, true, false }, holds);

            Assert.IsTrue(holds[0]);
            Assert.IsFalse(holds[1], "two players cannot both build on one slot");
        }

        [Test]
        public void FirstThere_KeepsTheSlot_WhenAnotherArrives()
        {
            var holds = new bool[3];
            TowerService.ResolveSlotClaims(new[] { 0, 1, -1 }, new[] { false, true, false }, holds);
            Assert.IsTrue(holds[1]);

            // P1 walks onto P2's slot: P2 keeps it.
            TowerService.ResolveSlotClaims(new[] { 1, 1, -1 }, new[] { true, true, false }, holds);
            Assert.IsFalse(holds[0]);
            Assert.IsTrue(holds[1]);
        }

        [Test]
        public void SlotPassesOn_OnceItsHolderLeaves()
        {
            var holds = new bool[3];
            var slots = new[] { 1, 1, -1 };
            TowerService.ResolveSlotClaims(slots, new[] { false, true, false }, holds);
            TowerService.ResolveSlotClaims(slots, new[] { true, true, false }, holds);
            Assert.IsFalse(holds[0]);

            // P2 steps away; P1 takes the slot within a frame.
            TowerService.ResolveSlotClaims(slots, new[] { true, false, false }, holds);
            TowerService.ResolveSlotClaims(slots, new[] { true, false, false }, holds);
            Assert.IsTrue(holds[0]);
            Assert.IsFalse(holds[1]);
        }

        [Test]
        public void ThreeSeatsAtThreeSlots_AllBuildAtOnce()
        {
            var holds = new bool[3];

            TowerService.ResolveSlotClaims(new[] { 0, 1, 2 }, new[] { true, true, true }, holds);

            Assert.IsTrue(holds[0] && holds[1] && holds[2]);
        }

        [Test]
        public void CoopRow_SitsAboveASlotInTheMiddle()
        {
            var slot = new Vector2(100f, -200f);

            var position = TowerBuildBrowserPresenter.CoopRowPosition(slot, Half, RowSize);

            Assert.Greater(position.y, slot.y, "above the slot");
            Assert.AreEqual(slot.x, position.x, 0.01f);
        }

        [Test]
        public void CoopRow_GoesBelowASlotNearTheTop()
        {
            var slot = new Vector2(0f, 400f);

            var position = TowerBuildBrowserPresenter.CoopRowPosition(slot, Half, RowSize);

            Assert.Less(position.y + RowSize.y, slot.y, "below the slot, clear of it");
        }

        [Test]
        public void CoopRow_StaysOnScreen_AtEveryCorner()
        {
            foreach (var slot in new[] { new Vector2(-950f, -530f), new Vector2(950f, 530f), new Vector2(-950f, 530f), new Vector2(950f, -530f) })
            {
                var position = TowerBuildBrowserPresenter.CoopRowPosition(slot, Half, RowSize);

                Assert.GreaterOrEqual(position.x - RowSize.x * 0.5f, -Half.x, "left edge for " + slot);
                Assert.LessOrEqual(position.x + RowSize.x * 0.5f, Half.x, "right edge for " + slot);
                Assert.GreaterOrEqual(position.y, -Half.y, "bottom edge for " + slot);
                Assert.LessOrEqual(position.y + RowSize.y, Half.y, "top edge for " + slot);
            }
        }
    }
}
