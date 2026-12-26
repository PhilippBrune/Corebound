using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-22 R1.2 / E5 (no Legendary weapon after Stage 1's first wave, a linear rise to 2 % from Stage 2)
    // and R2.3 / E8 (a weapon in one of the hand's slots is offered x1.5 as often).
    public sealed class WeaponOfferOddsTests
    {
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
            public WeaponData Held;

            public bool TryGrantWeapon(WeaponData weapon, int tier, int purchasePrice) => true;

            public bool HasPendingWeapon => false;

            public bool HoldsWeapon(WeaponData weapon) => weapon != null && weapon == Held;

            public bool HoldsCritCapableWeapon => Held == null || !Held.IsStatusWeapon;

            // Every status, so the R1.4 source rule (B6) leaves this test as it was.
            public StatusSourceFlags HeldStatusSources => (StatusSourceFlags)~0;
        }

        [Test]
        public void Legendary_NoneAfterStageOneWaveOne_RisesToTwoPercentFromStageTwo()
        {
            Assert.AreEqual(0f, CardService.LegendaryWeaponChance(1, 1, 6));
            Assert.AreEqual(0.02f / 6f, CardService.LegendaryWeaponChance(1, 2, 6), 1e-6f);
            Assert.AreEqual(0.02f * 5f / 6f, CardService.LegendaryWeaponChance(1, 6, 6), 1e-6f);
            Assert.AreEqual(0.02f, CardService.LegendaryWeaponChance(2, 1, 6));
            Assert.AreEqual(0.02f, CardService.LegendaryWeaponChance(5, 1, 6));
            Assert.AreEqual(0.02f, CardService.LegendaryWeaponChance(1, int.MaxValue, 0), "no save: the full share, as before");
        }

        [Test]
        public void RarityRoll_ZeroLegendaryChance_NeverLegendary_EpicKeepsTenPercent()
        {
            Assert.AreEqual(CardRarity.Epic, CardService.WeaponRarityForRoll(1f, 0f), "Random.value can be 1");
            Assert.AreEqual(CardRarity.Epic, CardService.WeaponRarityForRoll(0.9999f, 0f));
            Assert.AreEqual(CardRarity.Epic, CardService.WeaponRarityForRoll(0.90f, 0f));
            Assert.AreEqual(CardRarity.Rare, CardService.WeaponRarityForRoll(0.8999f, 0f));
            Assert.AreEqual(CardRarity.Common, CardService.WeaponRarityForRoll(0.6399f, 0f), "the freed 2 % went to Common");

            // Today's 62 / 26 / 10 / 2 at the full share.
            Assert.AreEqual(CardRarity.Common, CardService.WeaponRarityForRoll(0.6199f, 0.02f));
            Assert.AreEqual(CardRarity.Rare, CardService.WeaponRarityForRoll(0.8799f, 0.02f));
            Assert.AreEqual(CardRarity.Epic, CardService.WeaponRarityForRoll(0.9799f, 0.02f));
            Assert.AreEqual(CardRarity.Legendary, CardService.WeaponRarityForRoll(0.9801f, 0.02f));
        }

        [Test]
        public void OwnedWeapon_IsOfferedHalfAgainAsOften()
        {
            var held = Track(ScriptableObject.CreateInstance<WeaponData>());
            var other = Track(ScriptableObject.CreateInstance<WeaponData>());
            var hand = Track(new GameObject("Hand")).AddComponent<CardService>();
            hand.WeaponGrantHandler = new Holder { Held = held };
            var heldCard = WeaponCard(held);
            var otherCard = WeaponCard(other);

            Assert.AreEqual(1.5f, hand.OwnedWeaponFactor(heldCard));
            Assert.AreEqual(1f, hand.OwnedWeaponFactor(otherCard));
            Assert.AreEqual(1f, hand.OwnedWeaponFactor(Track(ScriptableObject.CreateInstance<CardData>())), "not a weapon card");
            Assert.AreEqual(1.5f, hand.ResolveOfferWeight(heldCard) / hand.ResolveOfferWeight(otherCard), 1e-5f, "the reward roll uses it");
        }

        private T Track<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }

        private CardData WeaponCard(WeaponData weapon)
        {
            var card = Track(ScriptableObject.CreateInstance<CardData>());
            var serialized = new SerializedObject(card);
            serialized.FindProperty("_grantedWeapon").objectReferenceValue = weapon;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return card;
        }
    }
}
