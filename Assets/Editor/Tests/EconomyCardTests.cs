using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Shop;
using Heartforge.UI;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Slice 17 P6: War Chest (owner 2026-12-08: +2 % per 100 Scrap held at wave start, max +20 %) and
    // Reinvestment's refund, as pure numbers.
    public sealed class EconomyCardTests
    {
        private const float PerHundred = 0.02f;

        [TestCase(0, 0f)]
        [TestCase(99, 0f)]
        [TestCase(100, 0.02f)]
        [TestCase(1000, 0.20f)]
        [TestCase(1499, 0.20f)]
        [TestCase(99999, 0.20f)]
        public void WarChest_PaysPerFullHundred_UpToTheCap(int held, float expected)
        {
            Assert.That(EconomyCardRules.WarChest(held, PerHundred), Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void WarChest_AtTheListedHoldings()
        {
            // TestCase parameterised tests are skipped by TestRequest.txt; the same points, plain.
            Assert.That(EconomyCardRules.WarChest(0, PerHundred), Is.EqualTo(0f).Within(0.0001f));
            Assert.That(EconomyCardRules.WarChest(99, PerHundred), Is.EqualTo(0f).Within(0.0001f));
            Assert.That(EconomyCardRules.WarChest(100, PerHundred), Is.EqualTo(0.02f).Within(0.0001f));
            Assert.That(EconomyCardRules.WarChest(950, PerHundred), Is.EqualTo(0.18f).Within(0.0001f));
            Assert.That(EconomyCardRules.WarChest(1000, PerHundred), Is.EqualTo(0.20f).Within(0.0001f));
            Assert.That(EconomyCardRules.WarChest(99999, PerHundred), Is.EqualTo(EconomyCardRules.WarChestCap).Within(0.0001f));
            Assert.That(EconomyCardRules.WarChest(500, PerHundred * 2f), Is.EqualTo(0.20f).Within(0.0001f), "two copies reach the same cap sooner");
            Assert.That(EconomyCardRules.WarChest(5000, 0f), Is.EqualTo(0f), "without the card");
        }

        [Test]
        public void Reinvestment_RoundsToWholeScrap()
        {
            Assert.That(EconomyCardRules.Refund(0, 0.2f), Is.EqualTo(0));
            Assert.That(EconomyCardRules.Refund(120, 0.2f), Is.EqualTo(24));
            Assert.That(EconomyCardRules.Refund(37, 0.2f), Is.EqualTo(7), "7.4 rounds down");
            Assert.That(EconomyCardRules.Refund(38, 0.2f), Is.EqualTo(8), "7.6 rounds up");
            Assert.That(EconomyCardRules.Refund(2, 0.2f), Is.EqualTo(0), "0.4 is nothing");
            Assert.That(EconomyCardRules.Refund(-30, 0.2f), Is.EqualTo(0), "a refunded upgrade never pays");
            Assert.That(EconomyCardRules.Refund(500, 0f), Is.EqualTo(0), "without the card");
        }

        [Test]
        public void ShopOfferCount()
        {
            // Slice 17 P7: Market Insider adds an offer; ShopCanvas has four slots, so four at most.
            Assert.That(ShopService.OfferCount(3, 0f), Is.EqualTo(3), "without the card");
            Assert.That(ShopService.OfferCount(3, 1f), Is.EqualTo(4));
            Assert.That(ShopService.OfferCount(3, 2f), Is.EqualTo(4), "a second holder (co-op) stays at four");
            Assert.That(ShopService.OfferCount(3, 0.4f), Is.EqualTo(3), "rounds to whole offers");
            Assert.That(ShopService.OfferCount(1, 1f), Is.EqualTo(2));
        }

        [Test]
        public void Sentences_ExistInBothLanguages()
        {
            var wasGerman = LocalizationService.IsGerman;

            try
            {
                LocalizationService.IsGerman = false;
                StringAssert.Contains("per 100 Scrap held, up to +20%", CardEffectDescriber.ReleaseSentence(CardEffectTarget.WarChestPerHundred, 0.02f));
                StringAssert.Contains("+25 Scrap", CardEffectDescriber.ReleaseSentence(CardEffectTarget.EliteScrapCache, 25f));
                StringAssert.StartsWith("20% of your tower spending", CardEffectDescriber.ReleaseSentence(CardEffectTarget.TowerSpendRefund, 0.2f));
                Assert.That(CardEffectDescriber.ReleaseSentence(CardEffectTarget.ShopExtraOffers, 1f), Is.EqualTo("the shop shows +1 offer"));

                LocalizationService.IsGerman = true;
                StringAssert.Contains("höchstens +20 %", CardEffectDescriber.ReleaseSentence(CardEffectTarget.WarChestPerHundred, 0.02f));
                StringAssert.Contains("+25 Schrott", CardEffectDescriber.ReleaseSentence(CardEffectTarget.EliteScrapCache, 25f));
                StringAssert.StartsWith("20 % deiner Turmausgaben", CardEffectDescriber.ReleaseSentence(CardEffectTarget.TowerSpendRefund, 0.2f));
                Assert.That(CardEffectDescriber.ReleaseSentence(CardEffectTarget.ShopExtraOffers, 1f), Is.EqualTo("der Shop zeigt +1 Angebot"));
            }
            finally
            {
                LocalizationService.IsGerman = wasGerman;
            }
        }
    }
}
