using System.Collections.Generic;
using Heartforge.Gameplay.Towers;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-09 round 2, R1: three co-op build browsers at neighbouring slots never overlap and
    // stay whole on screen. Canvas halves: 1920 x 1080 and 1280 x 720 both scale to 1920 x 1080 units;
    // 2560 x 1080 (match 0.5) to about 2217 x 935. The row is the six-card row at the co-op scale.
    public sealed class CoopBrowserSeparationTests
    {
        private static readonly Vector2[] Halves = { new Vector2(960f, 540f), new Vector2(1108.5f, 467.7f) };
        private static readonly Vector2 RowSize = new Vector2(572f, 241f);
        private static readonly Vector2[] NeighbourSteps = { new Vector2(150f, 0f), new Vector2(0f, 150f), new Vector2(-150f, 0f), new Vector2(150f, 150f), new Vector2(300f, 0f) };

        [Test]
        public void ClearRow_StaysWhereItWants()
        {
            var taken = new List<Rect> { new Rect(-700f, -400f, RowSize.x, RowSize.y) };
            var wanted = new Vector2(400f, 0f);

            Assert.AreEqual(wanted, TowerBuildBrowserPresenter.SeparateCoopRow(wanted, Halves[0], RowSize, taken));
        }

        [Test]
        public void ThreeSeats_AtNeighbouringSlots_NeverOverlap_AndStayOnScreen()
        {
            var taken = new List<Rect>();

            foreach (var half in Halves)
            {
                foreach (var step in NeighbourSteps)
                {
                    for (var x = -half.x; x <= half.x; x += 60f)
                    {
                        for (var y = -half.y; y <= half.y; y += 60f)
                        {
                            taken.Clear();

                            for (var seat = 0; seat < 3; seat++)
                            {
                                var slot = new Vector2(x, y) + step * seat;
                                var position = TowerBuildBrowserPresenter.SeparateCoopRow(
                                    TowerBuildBrowserPresenter.CoopRowPosition(slot, half, RowSize), half, RowSize, taken);
                                var row = new Rect(position.x - RowSize.x * 0.5f, position.y, RowSize.x, RowSize.y);
                                var where = "seat " + seat + ", slot " + slot + ", half " + half;

                                foreach (var other in taken)
                                {
                                    Assert.IsFalse(row.Overlaps(other), "overlap at " + where);
                                }

                                Assert.GreaterOrEqual(row.xMin, -half.x, "left edge at " + where);
                                Assert.LessOrEqual(row.xMax, half.x, "right edge at " + where);
                                Assert.GreaterOrEqual(row.yMin, -half.y, "bottom edge at " + where);
                                Assert.LessOrEqual(row.yMax, half.y, "top edge at " + where);
                                taken.Add(row);
                            }
                        }
                    }
                }
            }
        }

        // Round 3: a seat at a built tower shows its upgrade card instead of a row; card and row of
        // neighbouring seats never overlap, whichever seat holds the card.
        [Test]
        public void BrowserAndUpgradeCard_AtNeighbouringSlots_NeverOverlap_AndStayOnScreen()
        {
            var taken = new List<Rect>();
            var hud = new List<Rect>();
            var compactCards = 0;

            foreach (var half in Halves)
            {
                foreach (var step in NeighbourSteps)
                {
                    for (var x = -half.x; x <= half.x; x += 60f)
                    {
                        for (var y = -half.y; y <= half.y; y += 60f)
                        {
                            for (var cardSeat = 0; cardSeat < 2; cardSeat++)
                            {
                                taken.Clear();

                                for (var seat = 0; seat < 2; seat++)
                                {
                                    var slot = new Vector2(x, y) + step * seat;
                                    Rect placed;

                                    if (seat == cardSeat)
                                    {
                                        placed = TowerUpgradePanel.Layout(slot, half, taken, true, out var compact);
                                        compactCards += compact ? 1 : 0;
                                        AssertOffTheHud(placed, half, true, hud, "slot " + slot + ", half " + half);
                                    }
                                    else
                                    {
                                        var position = TowerBuildBrowserPresenter.SeparateCoopRow(
                                            TowerBuildBrowserPresenter.CoopRowPosition(slot, half, RowSize), half, RowSize, taken);
                                        placed = new Rect(position.x - RowSize.x * 0.5f, position.y, RowSize.x, RowSize.y);
                                    }

                                    var where = "seat " + seat + " (card seat " + cardSeat + "), slot " + slot + ", half " + half;

                                    foreach (var other in taken)
                                    {
                                        Assert.IsFalse(placed.Overlaps(other), "overlap at " + where);
                                    }

                                    Assert.GreaterOrEqual(placed.xMin, -half.x, "left edge at " + where);
                                    Assert.LessOrEqual(placed.xMax, half.x, "right edge at " + where);
                                    Assert.GreaterOrEqual(placed.yMin, -half.y, "bottom edge at " + where);
                                    Assert.LessOrEqual(placed.yMax, half.y, "top edge at " + where);
                                    taken.Add(placed);
                                }
                            }
                        }
                    }
                }
            }

            Assert.Greater(compactCards, 0, "the sweep never needed the compact card");
        }

        // G23 (0.4.4): alone, the card is whole wherever that leaves the HUD free, compact in the corners.
        [Test]
        public void UpgradeCard_Solo_NeverCoversTheHud_AndStaysWholeInTheOpen()
        {
            var hud = new List<Rect>();

            foreach (var half in Halves)
            {
                for (var x = -half.x; x <= half.x; x += 60f)
                {
                    for (var y = -half.y; y <= half.y; y += 60f)
                    {
                        var placed = TowerUpgradePanel.Layout(new Vector2(x, y), half, null, false, out _);
                        var where = "tower " + new Vector2(x, y) + ", half " + half;
                        AssertOffTheHud(placed, half, false, hud, where);
                        Assert.IsTrue(placed.xMin >= -half.x && placed.xMax <= half.x && placed.yMin >= -half.y && placed.yMax <= half.y, "off screen at " + where);
                    }
                }

                TowerUpgradePanel.Layout(Vector2.zero, half, null, false, out var compact);
                Assert.IsFalse(compact, "whole in the middle");
                TowerUpgradePanel.Layout(new Vector2(-half.x + 40f, half.y - 60f), half, null, false, out compact);
                Assert.IsTrue(compact, "compact under the health bars");
            }
        }

        private static void AssertOffTheHud(Rect card, Vector2 half, bool teamStrip, List<Rect> hud, string where)
        {
            hud.Clear();
            TowerUpgradePanel.AddHud(half, teamStrip, hud);
            Assert.IsFalse(hud.Exists(group => group.Overlaps(card)), "on the HUD at " + where);
        }
    }
}
