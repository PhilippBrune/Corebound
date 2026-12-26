using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;
using Heartforge.UI;
using Heartforge.UI.Cards;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-22 R1.4 / R2.4 (B6): a status card is offered only while the hand has a source of its
    // status, and Target Painter is a Weapon + Tower card, not a status card.
    public sealed class StatusCardSourceTests
    {
        private const string CardFolder = "Assets/ScriptableObjects/Gameplay/Cards/";
        private const string WeaponFolder = "Assets/ScriptableObjects/Gameplay/Weapons/";
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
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

            public bool TryGrantWeapon(WeaponData weapon, int tier, int purchasePrice) => true;

            public bool HasPendingWeapon => false;

            public bool HoldsWeapon(WeaponData weapon) => false;

            public bool HoldsCritCapableWeapon => true;

            public StatusSourceFlags HeldStatusSources => Sources;
        }

        private static IEnumerable<CardData> AllCards()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:CardData", new[] { CardFolder.TrimEnd('/') }))
            {
                yield return AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid));
            }
        }

        private static CardData Card(string name)
        {
            var card = AssetDatabase.LoadAssetAtPath<CardData>(CardFolder + name + ".asset");
            Assert.IsNotNull(card, name);
            return card;
        }

        private static WeaponData Weapon(string name)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponFolder + name + ".asset");
            Assert.IsNotNull(weapon, name);
            return weapon;
        }

        private (CardService Hand, Holder Holder) MakeHand()
        {
            var hand = Track(new GameObject("Hand")).AddComponent<CardService>();
            var serialized = new SerializedObject(hand);
            serialized.FindProperty("_saveManagerSource").objectReferenceValue = Track(ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>());
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var holder = new Holder();
            hand.WeaponGrantHandler = holder;
            return (hand, holder);
        }

        [Test]
        public void EveryCardThatNeedsAStatus_IsOfferedOnlyWithItsSource()
        {
            var (hand, holder) = MakeHand();
            var gated = new List<string>();

            foreach (var card in AllCards())
            {
                if (card.NeedsStatuses == StatusSourceFlags.None)
                {
                    // Source cards (Serrated Rounds, Toxic Rounds, ...) and every other card: sources change nothing.
                    holder.Sources = StatusSourceFlags.None;
                    var withNone = hand.CanOfferCard(card);
                    holder.Sources = (StatusSourceFlags)~0;
                    Assert.AreEqual(withNone, hand.CanOfferCard(card), card.name);
                    continue;
                }

                gated.Add(card.name);
                holder.Sources = StatusSourceFlags.None;
                Assert.IsFalse(hand.CanOfferCard(card), card.name + " without a source");
                holder.Sources = card.NeedsStatuses;
                Assert.IsTrue(hand.CanOfferCard(card), card.name + " with its sources");
            }

            gated.Sort();
            CollectionAssert.AreEqual(new[] { "Card_CascadeFailure", "Card_Haemorrhage", "Card_PlagueConductor", "Card_PlagueDoctrine", "Card_ReclaimerRig", "Card_ThermalShock", "Card_UnstablePayload" }, gated);
        }

        [Test]
        public void PartialSources_FollowEachCardsCount()
        {
            // Owner 2026-12-22 (E20): a bleed source alone is enough.
            Assert.IsTrue(StatusSources.Satisfies(Card("Card_Haemorrhage"), StatusSourceFlags.Bleed), "a Shredder or Serrated Rounds alone");
            Assert.IsFalse(StatusSources.Satisfies(Card("Card_Haemorrhage"), StatusSourceFlags.Burn), "the owner's Scorcher run");
            Assert.IsTrue(StatusSources.Satisfies(Card("Card_Haemorrhage"), StatusSourceFlags.Bleed | StatusSourceFlags.Burn));
            Assert.IsFalse(StatusSources.Satisfies(Card("Card_ThermalShock"), StatusSourceFlags.Freeze));
            Assert.IsTrue(StatusSources.Satisfies(Card("Card_ReclaimerRig"), StatusSourceFlags.Poison), "any one of Burn, Poison, Bleed");
            Assert.IsFalse(StatusSources.Satisfies(Card("Card_ReclaimerRig"), StatusSourceFlags.Shock | StatusSourceFlags.Freeze));
            Assert.IsFalse(StatusSources.Satisfies(Card("Card_CascadeFailure"), StatusSourceFlags.Poison | StatusSourceFlags.Shock), "Shock does not stay on an enemy");
            Assert.IsTrue(StatusSources.Satisfies(Card("Card_CascadeFailure"), StatusSourceFlags.Poison | StatusSourceFlags.Bleed));
            Assert.IsTrue(StatusSources.Satisfies(Card("Card_UnstablePayload"), StatusSourceFlags.Freeze));
            Assert.IsFalse(StatusSources.Satisfies(Card("Card_UnstablePayload"), StatusSourceFlags.Bleed));
        }

        [Test]
        public void SlotSources_ComeFromWeaponsCardsAndSetBonuses()
        {
            Assert.AreEqual(StatusSourceFlags.Burn, SlotSources("Weapon_Scorcher"));
            Assert.AreEqual(StatusSourceFlags.Freeze, SlotSources("Weapon_Cryo"));
            Assert.AreEqual(StatusSourceFlags.Bleed, SlotSources("Weapon_Shredder"));
            Assert.AreEqual(StatusSourceFlags.Shock, SlotSources("Weapon_ArcCaster"));
            Assert.AreEqual(StatusSourceFlags.None, SlotSources("Weapon_Rapid"));
            Assert.AreEqual(StatusSourceFlags.None, SlotSources("Weapon_Beam"), "Beam names Freeze but does not apply it");

            Assert.AreEqual(StatusSourceFlags.Bleed, SlotSources("Weapon_Rapid", "Card_SerratedRounds"));
            Assert.AreEqual(StatusSourceFlags.Poison, SlotSources("Weapon_Rapid", "Card_OverchargedRounds"), "Toxic Rounds");
            Assert.AreEqual(StatusSourceFlags.Poison, SlotSources("Weapon_Rapid", "Card_StatusArchive"), "Virulent Strain");
            Assert.AreEqual(StatusSourceFlags.Shock, SlotSources("Weapon_Rapid", "Card_TwinBarrel"), "Arc Coil");
            Assert.AreEqual(StatusSourceFlags.Freeze, SlotSources("Weapon_Rapid", "Card_BrittleFrost"));

            var beam = Weapon("Weapon_Beam");
            var state = new WeaponModifierState();
            state.Rebuild(beam.WeaponId, 1f, 1f, 1f, null, WeaponSetBonusResolver.FindTier(beam, 5, out _).Effects);
            Assert.AreEqual(StatusSourceFlags.Freeze, StatusSources.Of(beam, state), "Beam x5 (Synchronised) slows");
        }

        private static StatusSourceFlags SlotSources(string weaponName, string cardName = null)
        {
            var weapon = Weapon(weaponName);
            var state = new WeaponModifierState();
            state.Rebuild(weapon.WeaponId, 1f, 1f, 1f, cardName != null ? Card(cardName).WeaponModifiers : null, weapon.InnateEffects, weapon.IsStatusWeapon);
            return StatusSources.Of(weapon, state);
        }

        [Test]
        public void TargetPainter_IsWeaponAndTower_NotAStatusCard()
        {
            var painter = Card("Card_AssemblyLine");
            Assert.AreEqual("card_assembly_line", painter.CardId);
            CollectionAssert.AreEqual(new[] { CardTagType.Weapon, CardTagType.Tower }, painter.Tags);
            Assert.AreEqual(StatusSourceFlags.None, painter.NeedsStatuses);

            var wasGerman = LocalizationService.IsGerman;
            LocalizationService.IsGerman = false;
            var chips = CardFacePresentation.Build(painter, painter.Rarity, CardFaceContext.Empty).Chips;
            LocalizationService.IsGerman = wasGerman;
            var labels = new List<string>();

            foreach (var chip in chips)
            {
                labels.Add(chip.Label);
            }

            CollectionAssert.AreEqual(new[] { "Weapon mod", "Tower" }, labels);
        }

        private T Track<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }
    }
}
