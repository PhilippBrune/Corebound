using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-22 U4/U6 (B3): the four status weapons never crit, their crit set bonuses are replaced,
    // and a hand of only status weapons is not offered crit cards.
    public sealed class StatusWeaponCritTests
    {
        private const string WeaponFolder = "Assets/ScriptableObjects/Gameplay/Weapons/";
        private static readonly string[] StatusWeapons = { "Weapon_Scorcher", "Weapon_Cryo", "Weapon_Shredder", "Weapon_ArcCaster" };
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

        private static WeaponData Weapon(string name)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponFolder + name + ".asset");
            Assert.IsNotNull(weapon, name);
            return weapon;
        }

        private sealed class Holder : IWeaponGrantHandler
        {
            public WeaponData Held;

            public bool TryGrantWeapon(WeaponData weapon, int tier, int purchasePrice) => true;

            public bool HasPendingWeapon => false;

            public bool HoldsWeapon(WeaponData weapon) => weapon == Held;

            public bool HoldsCritCapableWeapon => Held != null && !Held.IsStatusWeapon;

            // Every status, so the R1.4 source rule (B6) leaves this test as it was.
            public StatusSourceFlags HeldStatusSources => (StatusSourceFlags)~0;
        }

        [Test]
        public void StatusWeapons_AreTheFourFromTheAssets()
        {
            foreach (var name in StatusWeapons)
            {
                Assert.IsTrue(Weapon(name).IsStatusWeapon, name);
            }

            foreach (var name in new[] { "Weapon_Beam", "Weapon_Rapid", "Weapon_Spread", "Weapon_Railgun", "Weapon_SMG", "Weapon_Launcher", "Weapon_Nova", "Weapon_Glaive", "Weapon_MineLayer" })
            {
                Assert.IsFalse(Weapon(name).IsStatusWeapon, name + " (Beam names Freeze but does not apply it)");
            }
        }

        [Test]
        public void StatSheet_StatusWeaponHasNoCrit_RailgunKeepsItsInnateCrit()
        {
            foreach (var name in StatusWeapons)
            {
                Assert.AreEqual(0f, WeaponStatSheet.FromData(Weapon(name), 0, 1f, 1f, 0, 1f, 0.5f).CritChance, name);
            }

            Assert.AreEqual(0.15f, WeaponStatSheet.FromData(Weapon("Weapon_Railgun")).CritChance, 1e-5f);
            Assert.AreEqual(0.2f, WeaponStatSheet.FromData(Weapon("Weapon_Rapid"), 0, 1f, 1f, 0, 1f, 0.2f).CritChance, 1e-5f);
        }

        [Test]
        public void StatusWeaponSetBonuses_HaveNoCritEffect()
        {
            foreach (var name in StatusWeapons)
            {
                foreach (var bonus in Weapon(name).SetBonuses)
                {
                    foreach (var effect in bonus.Effects)
                    {
                        Assert.AreNotEqual(WeaponModifierTarget.CriticalChance, effect.Target, name + " x" + bonus.RequiredCopies);
                        Assert.AreNotEqual(WeaponModifierTarget.CriticalDamageMultiplier, effect.Target, name + " x" + bonus.RequiredCopies);
                        Assert.AreNotEqual(WeaponModifierTarget.CriticalEveryNthShot, effect.Target, name + " x" + bonus.RequiredCopies);
                    }
                }
            }
        }

        [Test]
        public void ReplacedSetBonuses_TextAndEffect()
        {
            AssertTier("Weapon_ArcCaster", 3, "As Overcharged, and arcs deal 10% more damage.", "Wie Überladen, und Blitzbögen richten 10 % mehr Schaden an.");
            AssertTier("Weapon_Cryo", 4, "As Synchronised, and every 4th bolt deals double damage.", "Wie Synchronisiert, und jeder 4. Bolzen richtet doppelten Schaden an.");

            var arc = new WeaponModifierState();
            arc.Rebuild("weapon_arc_caster", 1f, 1f, 1f, null, Tier("Weapon_ArcCaster", 5));
            Assert.AreEqual(1.1f, arc.ShockDamageMultiplier, 1e-5f, "x5 Forked");
            arc.Rebuild("weapon_arc_caster", 1f, 1f, 1f, null, Tier("Weapon_ArcCaster", 6));
            Assert.AreEqual(1.1f, arc.ShockDamageMultiplier, 1e-5f, "x6 Stormbound keeps Forked's arcs");
            Assert.AreEqual(0f, arc.CriticalChance);

            var cryo = new WeaponModifierState();
            cryo.Rebuild("weapon_cryo", 1f, 1f, 1f, null, Tier("Weapon_Cryo", 6));
            Assert.AreEqual(4, cryo.DoubleDamageEveryNthShot);
            Assert.AreEqual(0, cryo.CriticalEveryNthShot);
        }

        private static WeaponBonusEffect[] Tier(string weapon, int copies)
        {
            var tier = WeaponSetBonusResolver.FindTier(Weapon(weapon), copies, out _);
            Assert.AreEqual(copies, tier.RequiredCopies, weapon);
            return tier.Effects;
        }

        private static void AssertTier(string weapon, int index, string en, string de)
        {
            var tier = new SerializedObject(Weapon(weapon)).FindProperty("_setBonuses").GetArrayElementAtIndex(index);
            Assert.AreEqual(en, tier.FindPropertyRelative("_description").stringValue, weapon);
            Assert.AreEqual(de, tier.FindPropertyRelative("_descriptionDe").stringValue, weapon);
        }

        [Test]
        public void CritCards_OfferedOnlyWithACritCapableWeapon()
        {
            var crit = AssetDatabase.LoadAssetAtPath<CardData>("Assets/ScriptableObjects/Gameplay/Cards/Card_CriticalFocus.asset");
            Assert.IsNotNull(crit);
            Assert.IsTrue(crit.HasTag(CardTagType.Critical));
            var plain = Track(ScriptableObject.CreateInstance<CardData>());

            var hand = Track(new GameObject("Hand")).AddComponent<CardService>();
            var serialized = new SerializedObject(hand);
            serialized.FindProperty("_saveManagerSource").objectReferenceValue = Track(ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>());
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var holder = new Holder { Held = Weapon("Weapon_Scorcher") };
            hand.WeaponGrantHandler = holder;

            Assert.IsFalse(hand.CanOfferCard(crit), "only a status weapon held");
            Assert.IsTrue(hand.CanOfferCard(plain), "a card without the Critical tag");

            holder.Held = Weapon("Weapon_Rapid");
            Assert.IsTrue(hand.CanOfferCard(crit), "a weapon that can crit");
        }

        private T Track<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }
    }
}
