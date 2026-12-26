using Heartforge.Gameplay.Coop;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-09 E3: one band per seat, the three card faces inside it, clear of the header
    // column, at 16:9 and at 4:3 (the canvas matches height, so only the width changes). Plain [Test]s
    // with loops: the TestRequest.txt runner skips parameterised tests.
    public sealed class CoopRewardBandsTests
    {
        [Test]
        public void Bands_StackBetweenTitleAndBottom_WithoutOverlap()
        {
            for (var bands = 2; bands <= CoopSession.MaxPlayers; bands++)
            {
                for (var index = 0; index < bands; index++)
                {
                    var top = CoopRewardRows.BandTop(index, bands);
                    Assert.GreaterOrEqual(top, CoopRewardRows.TitleHeight);
                    Assert.LessOrEqual(top + CoopRewardRows.BandHeight(bands), CoopRewardRows.CanvasHeight - CoopRewardRows.BottomMargin + 0.01f);

                    if (index > 0)
                    {
                        Assert.GreaterOrEqual(top, CoopRewardRows.BandTop(index - 1, bands) + CoopRewardRows.BandHeight(bands));
                    }
                }
            }
        }

        [Test]
        public void Cards_FitTheBand_AndClearTheHeader()
        {
            foreach (var canvasWidth in new[] { 1920f, 1440f })
            {
                for (var bands = 2; bands <= CoopSession.MaxPlayers; bands++)
                {
                    var scale = CoopRewardRows.CardScale(bands);
                    var width = CoopRewardRows.CardSize.x * scale;
                    Assert.LessOrEqual(CoopRewardRows.CardSize.y * scale + 2f * CoopRewardRows.CardPadding, CoopRewardRows.BandHeight(bands) + 0.01f);

                    // The band spans the canvas less 16 px a side; the header column takes its left edge.
                    var bandHalf = canvasWidth * 0.5f - 16f;
                    var leftEdge = CoopRewardRows.CardCenterX(0, bands) - width * 0.5f;
                    var rightEdge = CoopRewardRows.CardCenterX(2, bands) + width * 0.5f;
                    Assert.Greater(leftEdge, -bandHalf + CoopRewardRows.HeaderWidth, "first card runs into the header");
                    Assert.Less(rightEdge, bandHalf, "last card runs off the band");
                    Assert.GreaterOrEqual(CoopRewardRows.CardCenterX(1, bands) - CoopRewardRows.CardCenterX(0, bands), width, "cards overlap");
                }
            }
        }
    }
}
