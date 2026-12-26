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
            var card = TowerUpgradePanel.Size;
            var lift = new Vector2(0f, card.y * 0.5f);
            var taken = new List<Rect>();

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
                                        var bottom = TowerBuildBrowserPresenter.SeparateCoopRow(
                                            TowerUpgradePanel.CardCentre(slot, half) - lift, half, card, taken);
                                        placed = new Rect(bottom.x - card.x * 0.5f, bottom.y, card.x, card.y);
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
        }
    }
}
