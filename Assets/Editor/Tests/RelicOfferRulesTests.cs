using System.Collections.Generic;
using Heartforge.Gameplay.Relics;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Specs/DIY/RELIC_CHOICE_2026-12-05.md: a boss offers up to three distinct relics the player does not
    // hold (and has unlocked), fewer when fewer remain.
    public sealed class RelicOfferRulesTests
    {
        private static readonly string[] Pool = { "a", "b", "c", "d", "e", "f" };

        [Test]
        public void OffersThreeDistinctUnheldRelics()
        {
            var held = new HashSet<string> { "a", "c" };
            var random = new System.Random(7);

            for (var roll = 0; roll < 200; roll++)
            {
                var offer = RelicOfferRules.Roll(Pool, id => !held.Contains(id), RelicOfferRules.OfferSize, random.Next);

                Assert.AreEqual(3, offer.Count);
                CollectionAssert.AllItemsAreUnique(offer);
                CollectionAssert.IsSubsetOf(offer, Pool);
                Assert.IsFalse(offer.Contains("a") || offer.Contains("c"), "a held relic was offered: " + string.Join(",", offer));
            }
        }

        [Test]
        public void OffersFewerWhenFewRemain()
        {
            var held = new HashSet<string> { "a", "b", "c", "d" };
            var offer = RelicOfferRules.Roll(Pool, id => !held.Contains(id), RelicOfferRules.OfferSize, new System.Random(1).Next);

            CollectionAssert.AreEquivalent(new[] { "e", "f" }, offer);
        }

        [Test]
        public void OffersNothingWhenEveryRelicIsHeld()
        {
            Assert.IsEmpty(RelicOfferRules.Roll(Pool, id => false, RelicOfferRules.OfferSize, new System.Random(1).Next));
            Assert.IsEmpty(RelicOfferRules.Roll<string>(null, id => true, RelicOfferRules.OfferSize, new System.Random(1).Next));
        }

        [Test]
        public void ADuplicateOrEmptyPoolEntryCountsOnce()
        {
            var pool = new[] { "x", null, "x", "y" };
            var offer = RelicOfferRules.Roll(pool, id => true, RelicOfferRules.OfferSize, new System.Random(3).Next);

            CollectionAssert.AreEquivalent(new[] { "x", "y" }, offer);
        }
    }
}
