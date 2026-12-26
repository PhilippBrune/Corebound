using System.Collections.Generic;
using System.Linq;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;
using Heartforge.UI;
using Heartforge.UI.Cards;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-22 U9 / E10 (0.4.2 D2): one legendary per card type, "X per <type> card" - copies count, the
    // per-card legendaries never, up to 10; the count follows the hand, and the face shows it before the pick.
    public sealed class PerCardLegendaryTests
    {
        private const string CardFolder = "Assets/ScriptableObjects/Gameplay/Cards/";
        private readonly List<Object> _made = new List<Object>();
        private bool _wasGerman;

        private static readonly string[] Doctrines =
        {
            "Card_DividendEngine", "Card_FoundryDoctrine", "Card_ArsenalDoctrine", "Card_PlagueDoctrine", "Card_PrecisionDoctrine"
        };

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

            foreach (var made in _made)
            {
                if (made != null)
                {
                    Object.DestroyImmediate(made);
                }
            }

            _made.Clear();
        }

        private sealed class Holder : IWeaponGrantHandler
        {
            public StatusSourceFlags Sources;
            public bool CritCapable = true;

            public bool TryGrantWeapon(WeaponData weapon, int tier, int purchasePrice) => true;

            public bool HasPendingWeapon => false;

            public bool HoldsWeapon(WeaponData weapon) => false;

            public bool HoldsCritCapableWeapon => CritCapable;

            public StatusSourceFlags HeldStatusSources => Sources;
        }

        private static CardData Card(string name)
        {
            var card = AssetDatabase.LoadAssetAtPath<CardData>(CardFolder + name + ".asset");
            Assert.IsNotNull(card, name);
            return card;
        }

        private (CardService Hand, Holder Holder) MakeHand()
        {
            var go = new GameObject("Hand");
            _made.Add(go);
            var hand = go.AddComponent<CardService>();
            var save = ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>();
            _made.Add(save);
            var serialized = new SerializedObject(hand);
            serialized.FindProperty("_saveManagerSource").objectReferenceValue = save;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var holder = new Holder();
            hand.WeaponGrantHandler = holder;
            return (hand, holder);
        }

        private static void Take(CardService hand, string name, int copies = 1)
        {
            for (var copy = 0; copy < copies; copy++)
            {
                Assert.IsTrue(hand.TryApplyCard(Card(name)), name);
            }
        }

        [Test]
        public void TheFiveCards_AreUniqueLegendariesInThePool_CappedAtTen_InBothLanguages()
        {
            var pool = AssetDatabase.LoadAssetAtPath<CardPoolData>(CardFolder + "CardPool_Default.asset");

            foreach (var name in Doctrines)
            {
                var card = Card(name);
                Assert.AreEqual(CardRarity.Legendary, card.Rarity, name);
                Assert.IsFalse(card.Stackable, name + " is held once");
                Assert.IsTrue(card.ScalesPerCard, name);
                Assert.AreEqual(10, card.PerCardCap, name);
                Assert.IsTrue(pool.Cards.Contains(card), name + " in the pool");
                Assert.IsTrue(card.HasTag(card.PerCardOfTags[0]), name + " carries the tag it counts");

                foreach (var german in new[] { false, true })
                {
                    LocalizationService.IsGerman = german;
                    Assert.IsFalse(string.IsNullOrWhiteSpace(card.DisplayName) || string.IsNullOrWhiteSpace(card.Description), name);
                }

                LocalizationService.IsGerman = false;
            }

            CollectionAssert.AreEquivalent(new[] { CardTagType.StatusEffect, CardTagType.Burn, CardTagType.Freeze, CardTagType.Poison, CardTagType.Shock, CardTagType.Bleed },
                Card("Card_PlagueDoctrine").PerCardOfTags, "a Status card is any card with a status tag");
        }

        [Test]
        public void Count_TakesCopies_SkipsPerCardLegendaries_AndCaps()
        {
            var dividend = Card("Card_DividendEngine");
            var salvage = Card("Card_SalvageProtocol");
            var hand = new List<CardData> { dividend, salvage, salvage, Card("Card_HarvestProtocol"), Card("Card_FoundryDoctrine"), Card("Card_RapidChamber") };
            Assert.AreEqual(3, CardService.PerCardCount(dividend, hand), "two Salvage Protocols and a Harvest Protocol");

            Assert.AreEqual(1, CardService.PerCardCount(Card("Card_ArsenalDoctrine"), hand), "Rapid Chamber; the Foundry Doctrine never counts");
            Assert.AreEqual(0, CardService.PerCardCount(Card("Card_FoundryDoctrine"), hand));

            hand.AddRange(Enumerable.Repeat(salvage, 12));
            Assert.AreEqual(10, CardService.PerCardCount(dividend, hand), "cap");
        }

        [Test]
        public void DividendEngine_FollowsTheHand()
        {
            var (hand, _) = MakeHand();
            Take(hand, "Card_DividendEngine");
            Assert.AreEqual(1f, hand.WeaponDamageMultiplier, 1e-4f, "no resource card yet");

            Take(hand, "Card_SalvageProtocol", 2);
            Take(hand, "Card_HarvestProtocol");
            Assert.AreEqual(1.18f, hand.WeaponDamageMultiplier, 1e-4f, "three resource cards: +18 %");

            Take(hand, "Card_SalvageProtocol", 10);
            Assert.AreEqual(1.6f, hand.WeaponDamageMultiplier, 1e-4f, "capped at ten: +60 %");
        }

        [Test]
        public void FoundryPlagueAndPrecision_ReachTheirTargets()
        {
            var (hand, _) = MakeHand();
            Take(hand, "Card_FoundryDoctrine");
            Take(hand, "Card_PlagueDoctrine");
            Take(hand, "Card_PrecisionDoctrine");
            Take(hand, "Card_SerratedRounds", 2);
            Take(hand, "Card_ThermalShock");
            Take(hand, "Card_CriticalFocus", 3);

            Assert.AreEqual(0.24f, hand.Total(CardEffectTarget.StatusTickPower), 1e-4f, "three status cards x 8 %");
            Assert.AreEqual(3 * 0.12f + 3 * 0.03f, hand.CurrentTotal(CardEffectKey.ForWeaponModifier(WeaponModifierTarget.CriticalChance, string.Empty)), 1e-4f,
                "three Critical Focus and +3 % for each");
            Assert.AreEqual(1f, hand.TowerDamageMultiplier, 1e-4f, "no tower card");
        }

        [Test]
        public void Offer_PrecisionNeedsACritWeapon_PlagueATickingStatus()
        {
            var (hand, holder) = MakeHand();
            var precision = Card("Card_PrecisionDoctrine");
            var plague = Card("Card_PlagueDoctrine");

            holder.CritCapable = false;
            Assert.IsFalse(hand.CanOfferCard(precision), "only status weapons");
            Assert.IsTrue(hand.CanOfferCard(Card("Card_PrecisionAssay")), "pays for a status weapon's crit effects too");
            holder.CritCapable = true;
            Assert.IsTrue(hand.CanOfferCard(precision));

            holder.Sources = StatusSourceFlags.Freeze | StatusSourceFlags.Shock;
            Assert.IsFalse(hand.CanOfferCard(plague), "Freeze and Shock do not tick");
            holder.Sources = StatusSourceFlags.Poison;
            Assert.IsTrue(hand.CanOfferCard(plague));

            Take(hand, "Card_DividendEngine");
            Assert.IsFalse(hand.CanOfferCard(Card("Card_DividendEngine")), "held once");
        }

        [Test]
        public void Texts_NameTheType_AndTheFaceShowsTheCountAndBonus_InBothLanguages()
        {
            var dividend = Card("Card_DividendEngine");
            Assert.AreEqual("+6% weapon damage per Resource card (up to 10)", CardEffectDescriber.Describe(dividend));
            Assert.AreEqual("+3% crit chance per Critical card (up to 10)", CardEffectDescriber.Describe(Card("Card_PrecisionDoctrine")));
            Assert.AreEqual("+8% Burn, Poison and Bleed damage per tick per Status card (up to 10)", CardEffectDescriber.Describe(Card("Card_PlagueDoctrine")));
            Assert.AreEqual("+4% weapon damage per Weapon mod card (up to 10)", CardEffectDescriber.Describe(Card("Card_ArsenalDoctrine")));

            var three = new CardFaceContext(null, null, null, false, 0, null, null, card => 3);
            Assert.AreEqual("You hold 3 Resource cards: +18% weapon damage", CardFacePresentation.Build(dividend, CardRarity.Legendary, three).Preview);
            Assert.AreEqual("You hold 3 Tower cards: +15% tower damage", CardFacePresentation.Build(Card("Card_FoundryDoctrine"), CardRarity.Legendary, three).Preview);
            Assert.AreEqual("You hold 3 Status cards: +24% Burn, Poison and Bleed damage per tick",
                CardFacePresentation.Build(Card("Card_PlagueDoctrine"), CardRarity.Legendary, three).Preview);
            var ten = new CardFaceContext(null, null, null, false, 0, null, null, card => 10);
            Assert.AreEqual("You hold 10 Critical cards: +30% crit chance (max)", CardFacePresentation.Build(Card("Card_PrecisionDoctrine"), CardRarity.Legendary, ten).Preview);

            LocalizationService.IsGerman = true;
            Assert.AreEqual("Dividendenmaschine", dividend.DisplayName);
            Assert.AreEqual("+6% Waffenschaden je Karte „Ressource“ (höchstens 10)", CardEffectDescriber.Describe(dividend));
            Assert.AreEqual("Du hast 3 Karten „Ressource“: +18% Waffenschaden", CardFacePresentation.Build(dividend, CardRarity.Legendary, three).Preview);
        }

        [Test]
        public void FaceContext_FromRun_CountsTheHand()
        {
            var (hand, _) = MakeHand();
            Take(hand, "Card_SalvageProtocol", 2);
            var context = CardFaceContext.FromRun(hand, null);
            Assert.AreEqual(2, context.PerCardCount(Card("Card_DividendEngine")));
            StringAssert.StartsWith("You hold 2 Resource cards: +12%", CardFacePresentation.Build(Card("Card_DividendEngine"), CardRarity.Legendary, context).Preview);
        }
    }
}
