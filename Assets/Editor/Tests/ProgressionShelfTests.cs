using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.MetaProgression;
using Heartforge.UI;
using Heartforge.UI.Cards;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // The Progression screen's card shelf (owner decision 2026-11-30): the Unlock and Upgrade face
    // models, and the grid the stick moves on. Plain C#, no scene.
    public sealed class ProgressionShelfTests
    {
        private bool _wasGerman;

        [SetUp]
        public void SetUp()
        {
            _wasGerman = LocalizationService.IsGerman;
            LocalizationService.IsGerman = false;
        }

        [TearDown]
        public void TearDown()
        {
            LocalizationService.IsGerman = _wasGerman;
        }

        [Test]
        public void Unlock_ForSale_ShowsPriceAgainstTheWallet_AndItsSystem()
        {
            var model = CardFacePresentation.BuildUnlock("Sentry Tower", "Towers", "Adds the tower.", CardStat.TowerDamage, 45, 30, false);

            Assert.IsTrue(model.Price.HasPrice);
            Assert.AreEqual(45, model.Price.Cost);
            Assert.AreEqual(15, model.Price.Missing);
            Assert.AreEqual(CardFaceBadgeKind.None, model.Badge.Kind);
            Assert.AreEqual(CardFaceHeroKind.Text, model.HeroKind);
            Assert.AreEqual("Towers", model.Hero.Label);
            Assert.AreEqual(CardStat.TowerDamage, model.Hero.Stat);
            Assert.AreEqual("Adds the tower.", model.Prose);
            Assert.AreEqual("Unlock", model.RarityLabel);
        }

        [Test]
        public void Unlock_Owned_HasAnOwnedBadge_AndNoPrice()
        {
            var model = CardFacePresentation.BuildUnlock("Spread Gun", "Weapons", "Adds it.", CardStat.Damage, 20, 500, true);

            Assert.AreEqual(CardFaceBadgeKind.Owned, model.Badge.Kind);
            Assert.AreEqual("OWNED", model.Badge.Text);
            Assert.IsFalse(model.Price.HasPrice);

            LocalizationService.IsGerman = true;
            Assert.AreEqual("BESESSEN", CardFacePresentation.BuildUnlock("x", "y", "z", CardStat.Damage, 20, 0, true).Badge.Text);
        }

        [Test]
        public void Unlock_BehindAnotherUnlock_IsLocked_AndSaysWhatItNeeds()
        {
            var model = CardFacePresentation.BuildUnlock("Status II", "Cards", "More status cards.", CardStat.Status, 80, 500, false, "Status I");

            Assert.AreEqual(CardFaceBadgeKind.Locked, model.Badge.Kind);
            Assert.IsFalse(model.Price.HasPrice);
            StringAssert.StartsWith("Needs Status I.", model.Prose);
        }

        [Test]
        public void Unlock_EarnedElsewhere_HasNoPrice()
        {
            var model = CardFacePresentation.BuildUnlock("Second Weapon Mount", "Weapons", "Clear any stage once.", CardStat.Projectiles, 0, 0, false);

            Assert.IsFalse(model.Price.HasPrice);
            Assert.AreEqual(CardFaceBadgeKind.None, model.Badge.Kind);
        }

        [Test]
        public void UnlockRarity_FollowsTheCostTiers()
        {
            Assert.AreEqual(CardRarity.Common, CardFacePresentation.UnlockRarity(20));
            Assert.AreEqual(CardRarity.Rare, CardFacePresentation.UnlockRarity(45));
            Assert.AreEqual(CardRarity.Epic, CardFacePresentation.UnlockRarity(80));
            Assert.AreEqual(CardRarity.Legendary, CardFacePresentation.UnlockRarity(120));
        }

        [Test]
        public void Upgrade_ShowsNowToNext_RankPips_AndPrice()
        {
            var model = CardFacePresentation.BuildUpgrade("Rapid", "Damage", CardStat.Damage, "10", "11", 2, 5, 30, 100, false);

            Assert.AreEqual("Damage", model.Title);
            Assert.AreEqual("Rapid", model.RarityLabel);
            Assert.AreEqual(CardFaceHeroKind.Stat, model.HeroKind);
            Assert.AreEqual("10 → 11", model.Hero.Value);
            Assert.AreEqual(1, model.Lines.Count);
            Assert.AreEqual("2/5", model.Lines[0].Value);
            StringAssert.Contains("■■</color>", model.Lines[0].Label);
            Assert.IsTrue(model.Price.IsAffordable);
            Assert.AreEqual(CardRarity.Rare, model.Rarity);
        }

        [Test]
        public void Upgrade_AtMaxRank_IsLegendary_WithAMaxBadge_AndNoPrice()
        {
            var model = CardFacePresentation.BuildUpgrade("Rapid", "Damage", CardStat.Damage, "15", "15", 5, 5, 0, 100, false);

            Assert.AreEqual("15", model.Hero.Value);
            Assert.AreEqual(CardFaceBadgeKind.Owned, model.Badge.Kind);
            Assert.AreEqual("MAX", model.Badge.Text);
            Assert.IsFalse(model.Price.HasPrice);
            Assert.AreEqual(CardRarity.Legendary, model.Rarity);
        }

        [Test]
        public void Upgrade_OfALockedItem_IsLocked_AndHasNoPrice()
        {
            var model = CardFacePresentation.BuildUpgrade("Launcher", "Damage", CardStat.Damage, "20", "22", 0, 10, 25, 500, true);

            Assert.AreEqual(CardFaceBadgeKind.Locked, model.Badge.Kind);
            Assert.IsFalse(model.Price.HasPrice);
            Assert.AreEqual(CardRarity.Common, model.Rarity);
        }

        [Test]
        public void UpgradeRarity_ClimbsWithTheRank()
        {
            Assert.AreEqual(CardRarity.Common, CardFacePresentation.UpgradeRarity(0, 10));
            Assert.AreEqual(CardRarity.Rare, CardFacePresentation.UpgradeRarity(4, 10));
            Assert.AreEqual(CardRarity.Epic, CardFacePresentation.UpgradeRarity(5, 10));
            Assert.AreEqual(CardRarity.Legendary, CardFacePresentation.UpgradeRarity(10, 10));
        }

        [Test]
        public void Layout_LabelsStartTheirOwnLine_CardsWrapAtTheColumnCount()
        {
            // label, 3 cards, label, 1 card - with 2 columns.
            var cells = ProgressionShelfLayout.Layout(new List<bool> { false, true, true, true, false, true }, 2);

            Assert.AreEqual(0, cells[0].Line);
            Assert.IsFalse(cells[0].IsCard);
            Assert.AreEqual(1, cells[1].Line);
            Assert.AreEqual(1, cells[2].Line);
            Assert.AreEqual(1, cells[2].Column);
            Assert.AreEqual(2, cells[3].Line);
            Assert.AreEqual(0, cells[3].Column);
            Assert.AreEqual(3, cells[4].Line);
            Assert.AreEqual(4, cells[5].Line);
        }

        [Test]
        public void Step_UpDownKeepsTheColumn_AndSkipsWhatCannotBeSelected()
        {
            // Two lines of three: 0 1 2 / 3 4 5; card 4 is information only.
            var cells = ProgressionShelfLayout.Layout(new List<bool> { true, true, true, true, true, true }, 3);
            var selectable = new List<bool> { true, true, true, true, false, true };

            Assert.AreEqual(3, ProgressionShelfLayout.Step(cells, selectable, 0, 0, 1));
            Assert.AreEqual(3, ProgressionShelfLayout.Step(cells, selectable, 1, 0, 1), "the nearest selectable card on the line below");
            Assert.AreEqual(2, ProgressionShelfLayout.Step(cells, selectable, 5, 0, -1));
            Assert.AreEqual(-1, ProgressionShelfLayout.Step(cells, selectable, 1, 0, -1));
            Assert.AreEqual(5, ProgressionShelfLayout.Step(cells, selectable, 3, 1, 0));
            Assert.AreEqual(-1, ProgressionShelfLayout.Step(cells, selectable, 5, 1, 0));
        }

        [Test]
        public void Step_CrossesALabelLineThatCannotBeSelected()
        {
            // card, header label, card: down from the first card lands on the second.
            var cells = ProgressionShelfLayout.Layout(new List<bool> { true, false, true }, 5);
            var selectable = new List<bool> { true, false, true };

            Assert.AreEqual(2, ProgressionShelfLayout.Step(cells, selectable, 0, 0, 1));
        }
    }
}
