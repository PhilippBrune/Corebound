using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Waves;
using Heartforge.Gameplay.Weapons;
using Heartforge.UI.Cards;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-22 B7: the replace view's set gain and loss (R2.6), Reactive Plating's recharge
    // per copy count (R3.1, E6) and the pause perks grouped with ×N and sorted by tag (P1).
    public sealed class ReplaceSetAndShieldTextTests
    {
        private const string WeaponFolder = "Assets/ScriptableObjects/Gameplay/Weapons/";
        private const string CardFolder = "Assets/ScriptableObjects/Gameplay/Cards/";

        [SetUp]
        public void SetUp()
        {
            // The default class, the Vanguard: one extra set copy from two on, no Full Kit.
            CharacterEffects.ResetToDefaults();
        }

        private static WeaponData Weapon(string name)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponFolder + name + ".asset");
            Assert.IsNotNull(weapon, name);
            return weapon;
        }

        private static CardData Card(string name)
        {
            var card = AssetDatabase.LoadAssetAtPath<CardData>(CardFolder + name + ".asset");
            Assert.IsNotNull(card, name);
            return card;
        }

        [Test]
        public void ReplacingARapid_LosesItsTierAndGainsTheSpreadPair()
        {
            var rapid = Weapon("Weapon_Rapid");
            var spread = Weapon("Weapon_Spread");
            var gained = new List<string>();
            var lost = new List<string>();

            WeaponSetBonusResolver.DiffReplace(new[] { rapid, rapid, rapid, rapid, spread, null }, 0, spread, gained, lost);

            // Vanguard counts: Rapid 4 → 3 equipped is 5 → 4 counted, Spread 1 → 2 is 1 → 3.
            var rapidBefore = WeaponSetBonusResolver.FindTier(rapid, 5, out _);
            var spreadAfter = WeaponSetBonusResolver.FindTier(spread, 3, out _);
            Assert.AreNotEqual(rapidBefore, WeaponSetBonusResolver.FindTier(rapid, 4, out _));
            CollectionAssert.AreEqual(new[] { rapidBefore.DisplayName + " (" + rapid.DisplayName + " ×4 → ×3)" }, lost);
            CollectionAssert.AreEqual(new[] { spreadAfter.DisplayName + " (" + spread.DisplayName + " ×2)" }, gained);
        }

        [Test]
        public void BreakingSixDifferent_LosesTheArsenal()
        {
            var rapid = Weapon("Weapon_Rapid");
            var equipped = new[] { rapid, Weapon("Weapon_Spread"), Weapon("Weapon_Scorcher"), Weapon("Weapon_SMG"), Weapon("Weapon_Beam"), Weapon("Weapon_Railgun") };
            var gained = new List<string>();
            var lost = new List<string>();

            WeaponSetBonusResolver.DiffReplace(equipped, 5, rapid, gained, lost);

            Assert.AreEqual(1, lost.Count, string.Join(" | ", lost));
            StringAssert.StartsWith("Arsenal", lost[0]);
            Assert.AreEqual(1, gained.Count, string.Join(" | ", gained));
            StringAssert.Contains(rapid.DisplayName + " ×2", gained[0]);
        }

        [Test]
        public void ReplacingWithTheSameWeapon_ChangesNoSet()
        {
            var rapid = Weapon("Weapon_Rapid");
            var gained = new List<string> { "stale" };
            var lost = new List<string> { "stale" };

            WeaponSetBonusResolver.DiffReplace(new[] { rapid, rapid, null, null, null, null }, 1, rapid, gained, lost);

            Assert.AreEqual(0, gained.Count);
            Assert.AreEqual(0, lost.Count);
            StringAssert.DoesNotContain("+", Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.DescribeSetChange(gained, lost));
        }

        [Test]
        public void ShieldRecharge_ShortensAFifthPerCopy()
        {
            Assert.AreEqual("12 s", CardEffectDescriber.ShieldRecharge(1));
            Assert.AreEqual("9.6 s", CardEffectDescriber.ShieldRecharge(2));
            Assert.AreEqual("7.7 s", CardEffectDescriber.ShieldRecharge(3));
            Assert.AreEqual("12 s", CardEffectDescriber.ShieldRecharge(0), "no copy reads as the first one's");
        }

        [Test]
        public void ReactivePlating_FaceAndTotalReadTheRechargeForTheCopiesHeld()
        {
            var card = Card("Card_RelayOverclock");
            var line = CardEffectDescriber.DescribeLines(card)[0];
            Assert.AreEqual("12 s", line.Value);
            StringAssert.EndsWith("12 s", line.Sentence);

            Assert.AreEqual("9.6 s", CardEffectDescriber.DescribeTotal(line.Key, 2f).Value);

            var holdingOne = new CardFaceContext(null, null, null, false, 0, key => 1f);
            StringAssert.Contains("2: ", CardFacePresentation.Build(card, card.Rarity, holdingOne).Preview);
            StringAssert.Contains("12 s → 9.6 s", CardFacePresentation.Build(card, card.Rarity, holdingOne).Preview);
            StringAssert.DoesNotContain("12 s →", CardFacePresentation.Build(card, card.Rarity, CardFaceContext.Empty).Preview);
        }

        [Test]
        public void PausePerks_GroupCopiesAndSortByFirstTag()
        {
            var plating = Card("Card_RelayOverclock");
            var tower = Card("Card_ApexOverload");
            var resource = Card("Card_ClassDeepPockets");

            var groups = WaveStatePresenter.GroupPerkCards(new[] { plating, resource, plating, null, tower });

            Assert.AreEqual(3, groups.Count);
            Assert.AreEqual(tower, groups[0].Key, "Tower (2) before Resource (3)");
            Assert.AreEqual(resource, groups[1].Key, "Resource (3) before Support (10)");
            Assert.AreEqual(plating, groups[2].Key);
            Assert.AreEqual(2, groups[2].Value);
        }
    }
}
