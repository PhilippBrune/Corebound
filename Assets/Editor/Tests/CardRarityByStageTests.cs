using Heartforge.Gameplay.Cards;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-11-17 (Q31, Q42): no Epic card in Stage 1, then 0.75 / 1.2 / 1.6 / 2; no
    // Legendary before Stage 3; Common and Rare keep their authored weights.
    public sealed class CardRarityByStageTests
    {
        [Test]
        public void EpicWeightFollowsTheStage()
        {
            var expected = new[] { 0f, 0.75f, 1.2f, 1.6f, 2f };

            for (var stage = 1; stage <= 5; stage++)
            {
                Assert.AreEqual(expected[stage - 1], CardService.ResolveStageRarityWeight(CardRarity.Epic, stage, 2f), 0.0001f, "stage " + stage);
            }
        }

        [Test]
        public void NoLegendaryBeforeStageThree()
        {
            Assert.AreEqual(0f, CardService.ResolveStageRarityWeight(CardRarity.Legendary, 2, 1f));
            Assert.AreEqual(1f, CardService.ResolveStageRarityWeight(CardRarity.Legendary, 3, 1f));
        }

        [Test]
        public void CommonAndRareKeepTheirWeights()
        {
            Assert.AreEqual(10f, CardService.ResolveStageRarityWeight(CardRarity.Common, 1, 10f));
            Assert.AreEqual(5f, CardService.ResolveStageRarityWeight(CardRarity.Rare, 5, 5f));
        }
    }
}
