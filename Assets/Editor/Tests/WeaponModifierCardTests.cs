using System.Collections.Generic;
using System.Linq;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Slice 17 P8: the five weapon-modifier cards, Ring Discharge's every-Nth rule, Heat Sink's
    // capped card ramp (owner 2026-12-08: the set-bonus ramp stays uncapped) and M1's weapon filter.
    public sealed class WeaponModifierCardTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created)
            {
                Object.DestroyImmediate(item);
            }

            _created.Clear();
        }

        [Test]
        public void RequiredWeaponId_ChangesOnlyItsWeapon()
        {
            var beamOnly = Modifier(WeaponModifierTarget.AdditionalPierce, 2f, "weapon_beam");
            var everyWeapon = Modifier(WeaponModifierTarget.AdditionalPierce, 1f);
            var modifiers = new[] { beamOnly, everyWeapon };
            var beam = new WeaponModifierState();
            var rapid = new WeaponModifierState();

            beam.Rebuild("weapon_beam", 1f, 1f, 1f, modifiers);
            rapid.Rebuild("weapon_rapid", 1f, 1f, 1f, modifiers);

            Assert.AreEqual(3, beam.AdditionalPierce);
            Assert.AreEqual(1, rapid.AdditionalPierce, "the Beam-only pierce must not reach the Rapid");
            Assert.AreEqual(2, beam.ActiveModifiers.Count);
            Assert.AreEqual(1, rapid.ActiveModifiers.Count);
        }

        [Test]
        public void FullRing_OneRingsEveryVolley_SixEverySixth()
        {
            var setBonus = new WeaponModifierState();
            setBonus.Rebuild("weapon_nova", 1f, 1f, 1f, null, new[] { new WeaponBonusEffect(WeaponModifierTarget.FullRing, 1f) });

            var card = new WeaponModifierState();
            card.Rebuild("weapon_rapid", 1f, 1f, 1f, new[] { Modifier(WeaponModifierTarget.FullRing, 6f) });

            for (var volley = 1; volley <= 12; volley++)
            {
                Assert.IsTrue(setBonus.FiresFullRing(volley), "value 1 = every volley, volley " + volley);
                Assert.AreEqual(volley % 6 == 0, card.FiresFullRing(volley), "value 6, volley " + volley);
            }

            Assert.IsFalse(card.FullRing);
            Assert.AreEqual(6, card.FullRingEveryNth);

            var both = new WeaponModifierState();
            both.Rebuild("weapon_nova", 1f, 1f, 1f, new[] { Modifier(WeaponModifierTarget.FullRing, 6f) }, new[] { new WeaponBonusEffect(WeaponModifierTarget.FullRing, 1f) });
            Assert.IsTrue(both.FiresFullRing(1) && both.FiresFullRing(5), "a set bonus ring still rings every volley beside the card");

            var key = CardEffectKey.ForWeaponModifier(WeaponModifierTarget.FullRing, string.Empty);
            Assert.AreEqual(CardEffectCombine.Min, key.Combine);
            Assert.AreEqual(6f, key.Apply(key.Apply(key.Identity, 6f), 6f), "two copies still ring every 6th");
        }

        [Test]
        public void HeatSink_CardRampStopsAtEightSeconds_SetBonusRampDoesNot()
        {
            var card = new WeaponModifierState();
            card.Rebuild("weapon_rapid", 1f, 1f, 1f, new[] { Modifier(WeaponModifierTarget.HeldDamageRamp, 0.06f) });

            Assert.AreEqual(1.24f, card.HeldDamageRampFactor(4f), 1e-4f);
            Assert.AreEqual(1.48f, card.HeldDamageRampFactor(8f), 1e-4f);
            Assert.AreEqual(1.48f, card.HeldDamageRampFactor(20f), 1e-4f, "capped after 8 s");

            var beamPerfected = new WeaponModifierState();
            beamPerfected.Rebuild("weapon_beam", 1f, 1f, 1f, null, new[] { new WeaponBonusEffect(WeaponModifierTarget.HeldDamageRamp, 0.25f) });
            Assert.AreEqual(6f, beamPerfected.HeldDamageRampFactor(20f), 1e-4f, "the set-bonus ramp is uncapped");

            var both = new WeaponModifierState();
            both.Rebuild("weapon_beam", 1f, 1f, 1f, new[] { Modifier(WeaponModifierTarget.HeldDamageRamp, 0.06f) }, new[] { new WeaponBonusEffect(WeaponModifierTarget.HeldDamageRamp, 0.25f) });
            Assert.AreEqual(1f + 5f + 0.48f, both.HeldDamageRampFactor(20f), 1e-4f);
            Assert.AreEqual(1f, both.HeldDamageRampFactor(0f));
        }

        [Test]
        public void TheFiveCardAssets_ResolveToTheirNumbers()
        {
            var state = new WeaponModifierState();
            state.Rebuild("weapon_rapid", 1f, 1f, 1f, LoadModifiers("Card_RailAccelerator", "Card_Choke", "Card_HeatSink", "Card_FusedRounds", "Card_RingDischarge"));

            Assert.AreEqual(1.35f, state.ProjectileSpeedMultiplier, 1e-4f);
            Assert.AreEqual(1, state.AdditionalPierce);
            Assert.AreEqual(0.6f, state.SpreadAngleMultiplier, 1e-4f);
            Assert.AreEqual(0.06f, state.CardHeldDamageRampPerSecond, 1e-4f);
            Assert.AreEqual(0f, state.HeldDamageRampPerSecond);
            Assert.IsTrue(state.ExplodeOnExpire);
            Assert.AreEqual(6, state.FullRingEveryNth);
            Assert.IsFalse(state.FullRing);
        }

        private List<WeaponModifierData> LoadModifiers(params string[] cardNames)
        {
            var modifiers = new List<WeaponModifierData>();

            foreach (var name in cardNames)
            {
                var card = AssetDatabase.LoadAssetAtPath<CardData>("Assets/ScriptableObjects/Gameplay/Cards/" + name + ".asset");
                Assert.IsNotNull(card, name);
                Assert.IsNotEmpty(card.WeaponModifiers, name);
                Assert.IsTrue(card.WeaponModifiers.All(modifier => modifier != null), name + " has a missing modifier reference");
                modifiers.AddRange(card.WeaponModifiers);
            }

            return modifiers;
        }

        private WeaponModifierData Modifier(WeaponModifierTarget target, float value, string requiredWeaponId = "")
        {
            var modifier = ScriptableObject.CreateInstance<WeaponModifierData>();
            _created.Add(modifier);
            var serialized = new SerializedObject(modifier);
            serialized.FindProperty("_target").intValue = (int)target;
            serialized.FindProperty("_value").floatValue = value;
            serialized.FindProperty("_requiredWeaponId").stringValue = requiredWeaponId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return modifier;
        }
    }
}
