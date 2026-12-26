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
    // REWARD_SHOP_READABILITY_2026-10-19: the card face model is plain C# so its decisions - hero
    // value, badges, chips, price, the build preview - are checked here without a scene.
    public sealed class CardFacePresentationTests
    {
        private readonly List<Object> _created = new List<Object>();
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

            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void Describe_ReproducesTheFrozenText_ForEveryCardAsset_InBothLanguages()
        {
            var cards = LoadAllCards();
            Assert.Greater(cards.Count, 40, "expected the project's card assets");

            foreach (var german in new[] { false, true })
            {
                LocalizationService.IsGerman = german;

                foreach (var card in cards)
                {
                    Assert.AreEqual(FrozenCardEffectDescriber.Describe(card), CardEffectDescriber.Describe(card), card.name + (german ? " (DE)" : " (EN)"));
                }
            }
        }

        [Test]
        public void EveryCardAsset_GetsAFaceWithAHeroAndAtMostThreeLines()
        {
            foreach (var card in LoadAllCards())
            {
                var model = CardFacePresentation.Build(card, card.Rarity, CardFaceContext.Empty);
                Assert.AreNotEqual(CardFaceHeroKind.None, model.HeroKind, card.name);
                Assert.LessOrEqual(model.Lines.Count, CardFacePresentation.MaxLines, card.name);
                Assert.LessOrEqual(model.Chips.Count, CardFacePresentation.MaxChips, card.name);
                Assert.IsNotEmpty(model.RarityLabel, card.name);
            }
        }

        [Test]
        public void EffectCard_HeroIsTheFirstLineWithANumber()
        {
            var card = Card("card_test", CardRarity.Rare, new[] { CardTagType.Critical }, Modifier(WeaponModifierTarget.CriticalChance, 0.12f));
            var model = CardFacePresentation.Build(card, CardRarity.Rare, CardFaceContext.Empty);

            Assert.AreEqual(CardFaceHeroKind.Stat, model.HeroKind);
            Assert.AreEqual("+12%", model.Hero.Value);
            Assert.AreEqual("crit chance", model.Hero.Label);
            Assert.AreEqual(CardStat.CritChance, model.Hero.Stat);
            Assert.AreEqual(CardEffectPolarity.Gain, model.Hero.Polarity);
            Assert.AreEqual("Rare", model.RarityLabel);
        }

        [Test]
        public void LowerIsBetter_FireIntervalCutIsAGain_DamageTakenRiseIsACost()
        {
            var card = Card("card_risk", CardRarity.Epic, null, Effect(CardEffectTarget.WeaponFireIntervalMultiplier, CardEffectOperation.Multiply, 0.93f), Effect(CardEffectTarget.IncomingDamageTakenMultiplier, CardEffectOperation.Multiply, 1.1f));
            var lines = CardEffectDescriber.DescribeLines(card);

            Assert.AreEqual("-7%", lines[0].Value);
            Assert.AreEqual(CardEffectPolarity.Gain, lines[0].Polarity);
            Assert.AreEqual("+10%", lines[1].Value);
            Assert.AreEqual(CardEffectPolarity.Cost, lines[1].Polarity);
        }

        [Test]
        public void Badge_IsNewWhenNotOwned_AndCountsUpWhenOwned()
        {
            var card = Card("card_stack", CardRarity.Common, null, Effect(CardEffectTarget.WeaponDamageMultiplier, CardEffectOperation.Multiply, 1.15f));

            var fresh = CardFacePresentation.Build(card, CardRarity.Common, CardFaceContext.Empty);
            var owned = CardFacePresentation.Build(card, CardRarity.Common, Context(new Dictionary<string, int> { { "card_stack", 2 } }));

            Assert.AreEqual(CardFaceBadgeKind.New, fresh.Badge.Kind);
            Assert.AreEqual(CardFaceBadgeKind.Stack, owned.Badge.Kind);
            Assert.AreEqual("×2 → ×3", owned.Badge.Text);
        }

        [Test]
        public void Preview_ShowsTheBuildTotalBeforeAndAfter()
        {
            var card = Card("card_damage", CardRarity.Common, null, Modifier(WeaponModifierTarget.DamageMultiplier, 1.15f));
            var context = new CardFaceContext(null, null, null, false, 0, key => 1.12f);
            var model = CardFacePresentation.Build(card, CardRarity.Common, context);

            // Damage adds to one pool since 2026-11-17 (Q12): +12% and +15% make +27%, not +28.8%.
            StringAssert.Contains("+12% → +27%", model.Preview);
        }

        [Test]
        public void Preview_NothingOwned_StartsAtZero()
        {
            var card = Card("card_crit", CardRarity.Common, null, Modifier(WeaponModifierTarget.CriticalChance, 0.12f));
            var model = CardFacePresentation.Build(card, CardRarity.Common, CardFaceContext.Empty);

            StringAssert.Contains("crit chance +0% → +12%", model.Preview);
        }

        [Test]
        public void Chips_LightUp_WhenTheBuildHasTheTag()
        {
            var card = Card("card_chips", CardRarity.Common, new[] { CardTagType.Critical, CardTagType.Weapon }, Modifier(WeaponModifierTarget.CriticalChance, 0.1f));
            var context = new CardFaceContext(null, new Dictionary<CardTagType, int> { { CardTagType.Critical, 1 } }, null, false, 0, null);
            var model = CardFacePresentation.Build(card, CardRarity.Common, context);

            Assert.IsTrue(model.Chips[0].IsLit);
            Assert.IsFalse(model.Chips[1].IsLit);
            StringAssert.Contains("Critical cards 1 → 2", model.Preview);
        }

        [Test]
        public void Price_SaysHowMuchIsMissing()
        {
            var price = new CardFacePrice(14, 12);

            Assert.IsFalse(price.IsAffordable);
            Assert.AreEqual(2, price.Missing);
            Assert.IsTrue(new CardFacePrice(8, 12).IsAffordable);
        }

        [Test]
        public void DescribeTotal_UsesTheCardsOwnUnits()
        {
            var key = CardEffectKey.ForWeaponModifier(WeaponModifierTarget.CriticalChance, string.Empty);

            Assert.AreEqual("+24%", CardEffectDescriber.DescribeTotal(key, 0.24f).Value);
            Assert.AreEqual(0.24f, key.Apply(0.12f, 0.12f), 0.0001f);
        }

        [Test]
        public void German_LabelsAreGerman()
        {
            LocalizationService.IsGerman = true;
            var card = Card("card_de", CardRarity.Legendary, new[] { CardTagType.Tower }, Effect(CardEffectTarget.TowerDamageMultiplier, CardEffectOperation.Multiply, 1.2f));
            var model = CardFacePresentation.Build(card, CardRarity.Legendary, CardFaceContext.Empty);

            Assert.AreEqual("Legendär", model.RarityLabel);
            Assert.AreEqual("Turmschaden", model.Hero.Label);
            Assert.AreEqual("Turm", model.Chips[0].Label);
            Assert.AreEqual("NEU", model.Badge.Text);
        }

        [Test]
        public void Reveal_RareOrBetterHoldsLonger()
        {
            Assert.Greater(CardFaceView.RevealDelay(0, CardRarity.Rare), CardFaceView.RevealDelay(0, CardRarity.Common));
            Assert.Greater(CardFaceView.RevealDelay(0, CardRarity.Legendary), CardFaceView.RevealDelay(0, CardRarity.Epic));
            Assert.Greater(CardFaceView.RevealDelay(2, CardRarity.Common), CardFaceView.RevealDelay(1, CardRarity.Common));
        }

        [Test]
        public void WeaponCard_Badges_FollowTheLoadout()
        {
            var weapon = Weapon("weapon_test", 2, magazine: 0, burns: false);
            var card = WeaponCard("card_weapon_test", weapon);

            var fresh = CardFacePresentation.Build(card, CardRarity.Common, CardFaceContext.Empty);
            var oneEquipped = CardFacePresentation.Build(card, CardRarity.Common, Loadout("weapon_test", 1, false));
            var full = CardFacePresentation.Build(card, CardRarity.Common, Loadout("weapon_test", 1, true));

            Assert.AreEqual(CardFaceBadgeKind.New, fresh.Badge.Kind);
            StringAssert.Contains("first copy", fresh.Preview);
            Assert.AreEqual(CardFaceBadgeKind.Set, oneEquipped.Badge.Kind, "the second copy reaches the x2 set tier");
            Assert.AreEqual(CardFaceBadgeKind.Replaces, full.Badge.Kind);
            StringAssert.Contains("Loadout full", full.Preview);
        }

        [Test]
        public void VanguardDiscount_MovesTheSetTierOneCopyEarlier()
        {
            var weapon = Weapon("weapon_test", 3, magazine: 0, burns: false);

            Assert.IsFalse(CardFacePresentation.ReachesSetTier(weapon, 1, 0, out _), "x2 of a x3 tier without the Vanguard");
            Assert.IsTrue(CardFacePresentation.ReachesSetTier(weapon, 1, 1, out _), "x2 counts as x3 for the Vanguard");
        }

        [Test]
        public void WeaponCard_KeepsItsStatusOnTheFace_AndTheRestGoesToTheFooter()
        {
            var weapon = Weapon("weapon_burner", 2, magazine: 24, burns: true);
            var model = CardFacePresentation.Build(WeaponCard("card_burner", weapon), CardRarity.Common, CardFaceContext.Empty);

            Assert.AreEqual(3, model.Lines.Count);
            Assert.AreEqual(CardStat.Burn, model.Lines[2].Stat, "burns on hit outranks the magazine");
            StringAssert.Contains("24 rounds", model.HiddenSentences);
            StringAssert.Contains("24 rounds", CardFacePresentation.FooterText(model));
        }

        [Test]
        public void NthShotCrit_GetsNoBuildPreview()
        {
            var card = Card("card_nth", CardRarity.Rare, null, Modifier(WeaponModifierTarget.CriticalEveryNthShot, 5f));
            var model = CardFacePresentation.Build(card, CardRarity.Rare, CardFaceContext.Empty);
            var key = CardEffectKey.ForWeaponModifier(WeaponModifierTarget.CriticalEveryNthShot, string.Empty);

            Assert.AreEqual("5th", model.Hero.Value);
            Assert.AreEqual(string.Empty, model.Preview);
            Assert.AreEqual(5f, key.Apply(0f, 5f), "none owned: the card's N");
            Assert.AreEqual(4f, key.Apply(4f, 5f), "the smallest N wins");
        }

        // PLAYTEST_2026-12-22 R2.7: the copies held and the N the offered copy makes.
        [Test]
        public void RingDischarge_PreviewsHeldCopiesAndTheNextN()
        {
            var card = Card("card_ring", CardRarity.Rare, null, Modifier(WeaponModifierTarget.FullRing, 6f));
            var fresh = CardFacePresentation.Build(card, CardRarity.Rare, CardFaceContext.Empty);
            var held = CardFacePresentation.Build(card, CardRarity.Rare,
                new CardFaceContext(new Dictionary<string, int> { { "card_ring", 1 } }, null, null, false, 0, key => 6f));

            Assert.AreEqual("You hold 0: every 6th volley", fresh.Preview);
            Assert.AreEqual("You hold 1: every 6th → 5th volley", held.Preview);
        }

        [Test]
        public void AddOnAMultiplierTarget_PreviewsAsAPercentage()
        {
            var card = Card("card_add", CardRarity.Common, null, Effect(CardEffectTarget.WeaponDamageMultiplier, CardEffectOperation.Add, 0.15f));
            var context = new CardFaceContext(null, null, null, false, 0, key => 1f);
            var model = CardFacePresentation.Build(card, CardRarity.Common, context);

            StringAssert.Contains("+0% → +15%", model.Preview);
        }

        [Test]
        public void TowerUpgrade_CarriesItsProseOnTheFace()
        {
            var model = CardFacePresentation.BuildTowerUpgrade("Tower Upgrade", "Raise the selected tower one level.");

            Assert.AreEqual(CardFaceHeroKind.TowerUpgrade, model.HeroKind);
            Assert.AreEqual(0, model.Lines.Count);
            Assert.AreEqual(string.Empty, CardFacePresentation.FooterText(model), "the prose is on the face, not repeated below");
        }

        private static CardFaceContext Loadout(string weaponId, int copies, bool full)
        {
            return new CardFaceContext(null, null, new Dictionary<string, int> { { weaponId, copies } }, full, 0, null);
        }

        private WeaponData Weapon(string id, int setBonusCopies, int magazine, bool burns)
        {
            var pattern = Track(ScriptableObject.CreateInstance<WeaponAttackPatternData>());
            var patternData = new SerializedObject(pattern);
            patternData.FindProperty("_magazineSize").intValue = magazine;
            patternData.ApplyModifiedPropertiesWithoutUndo();

            var damage = Track(ScriptableObject.CreateInstance<Heartforge.Gameplay.Combat.DamageProfileData>());
            var damageData = new SerializedObject(damage);
            damageData.FindProperty("_applyStatusEffect").boolValue = burns;
            damageData.ApplyModifiedPropertiesWithoutUndo();

            var weapon = Track(ScriptableObject.CreateInstance<WeaponData>());
            var serialized = new SerializedObject(weapon);
            serialized.FindProperty("_weaponId").stringValue = id;
            serialized.FindProperty("_attackPattern").objectReferenceValue = pattern;
            serialized.FindProperty("_damageProfile").objectReferenceValue = damage;
            var bonuses = serialized.FindProperty("_setBonuses");
            bonuses.arraySize = 1;
            bonuses.GetArrayElementAtIndex(0).FindPropertyRelative("_requiredCopies").intValue = setBonusCopies;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return weapon;
        }

        private CardData WeaponCard(string id, WeaponData weapon)
        {
            var card = Card(id, CardRarity.Common, new[] { CardTagType.Weapon });
            var serialized = new SerializedObject(card);
            serialized.FindProperty("_grantedWeapon").objectReferenceValue = weapon;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return card;
        }

        private static List<CardData> LoadAllCards()
        {
            var cards = new List<CardData>();

            foreach (var guid in AssetDatabase.FindAssets("t:CardData"))
            {
                var card = AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid));

                if (card != null)
                {
                    cards.Add(card);
                }
            }

            return cards;
        }

        [Test]
        public void TeamCard_GetsALocalisedChipAndTheTeamLine_InBothLanguages()
        {
            var card = Card("card_team", CardRarity.Rare, new[] { CardTagType.Team }, Modifier(WeaponModifierTarget.CriticalChance, 0.12f));

            foreach (var german in new[] { false, true })
            {
                LocalizationService.IsGerman = german;
                var model = CardFacePresentation.Build(card, CardRarity.Rare, CardFaceContext.Empty);

                Assert.AreEqual("Team", model.Chips[0].Label);
                StringAssert.StartsWith(CardFacePresentation.TeamLine, model.Prose);
                StringAssert.Contains(german ? "Mitspielern" : "teammates", CardFacePresentation.FooterText(model));
            }
        }

        // D8 (playtest 2026-12-17): only a card that grants a weapon reads "Weapon"; a stat card with
        // the Weapon tag reads "Weapon mod". Checked on the real assets so a re-tagged card shows up.
        [Test]
        public void WeaponTag_ReadsWeaponOnlyOnCardsThatGrantAWeapon_InBothLanguages()
        {
            var weaponCards = 0;
            var modCards = 0;

            foreach (var german in new[] { false, true })
            {
                LocalizationService.IsGerman = german;

                foreach (var card in LoadAllCards())
                {
                    if (!card.HasTag(CardTagType.Weapon))
                    {
                        continue;
                    }

                    var chip = CardFacePresentation.Build(card, card.Rarity, CardFaceContext.Empty).Chips;
                    var label = chip[IndexOf(chip, CardTagType.Weapon)].Label;
                    var expected = card.IsWeaponCard ? (german ? "Waffe" : "Weapon") : (german ? "Waffen-Mod" : "Weapon mod");
                    Assert.AreEqual(expected, label, card.name + (german ? " (DE)" : " (EN)"));

                    if (!german)
                    {
                        if (card.IsWeaponCard) weaponCards++; else modCards++;
                    }
                }
            }

            Assert.AreEqual(13, weaponCards, "Card_Weapon_* cards");
            Assert.AreEqual(27, modCards, "Weapon-tagged cards that only strengthen weapons (Target Painter since 0.4.2 B6, Arsenal Doctrine D2, four mine charges 0.4.4)");
        }

        private static int IndexOf(IReadOnlyList<CardFaceChip> chips, CardTagType tag)
        {
            for (var index = 0; index < chips.Count; index++)
            {
                if (chips[index].Tag == tag)
                {
                    return index;
                }
            }

            Assert.Fail("no " + tag + " chip");
            return -1;
        }

        [Test]
        public void NonTeamCard_KeepsItsOwnProse()
        {
            var card = Card("card_solo", CardRarity.Rare, new[] { CardTagType.Critical }, Modifier(WeaponModifierTarget.CriticalChance, 0.12f));
            var model = CardFacePresentation.Build(card, CardRarity.Rare, CardFaceContext.Empty);

            Assert.AreEqual(string.Empty, model.Prose);
        }

        private static CardFaceContext Context(Dictionary<string, int> ownedCopies)
        {
            return new CardFaceContext(ownedCopies, null, null, false, 0, null);
        }

        private CardData Card(string id, CardRarity rarity, CardTagType[] tags, params Object[] effects)
        {
            var card = Track(ScriptableObject.CreateInstance<CardData>());
            var serialized = new SerializedObject(card);
            serialized.FindProperty("_cardId").stringValue = id;
            serialized.FindProperty("_displayName").stringValue = id;
            serialized.FindProperty("_rarity").intValue = (int)rarity;
            var tagProperty = serialized.FindProperty("_tags");
            tagProperty.arraySize = tags != null ? tags.Length : 0;

            for (var index = 0; tags != null && index < tags.Length; index++)
            {
                tagProperty.GetArrayElementAtIndex(index).intValue = (int)tags[index];
            }

            var cardEffects = new List<CardEffectData>();
            var modifiers = new List<WeaponModifierData>();

            foreach (var effect in effects)
            {
                if (effect is CardEffectData cardEffect)
                {
                    cardEffects.Add(cardEffect);
                }
                else if (effect is WeaponModifierData modifier)
                {
                    modifiers.Add(modifier);
                }
            }

            SetArray(serialized.FindProperty("_effects"), cardEffects);
            SetArray(serialized.FindProperty("_weaponModifiers"), modifiers);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return card;
        }

        private CardEffectData Effect(CardEffectTarget target, CardEffectOperation operation, float value)
        {
            var effect = Track(ScriptableObject.CreateInstance<CardEffectData>());
            var serialized = new SerializedObject(effect);
            serialized.FindProperty("_target").intValue = (int)target;
            serialized.FindProperty("_operation").intValue = (int)operation;
            serialized.FindProperty("_value").floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return effect;
        }

        private WeaponModifierData Modifier(WeaponModifierTarget target, float value)
        {
            var modifier = Track(ScriptableObject.CreateInstance<WeaponModifierData>());
            var serialized = new SerializedObject(modifier);
            serialized.FindProperty("_target").intValue = (int)target;
            serialized.FindProperty("_value").floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return modifier;
        }

        private static void SetArray<T>(SerializedProperty property, List<T> values) where T : Object
        {
            property.arraySize = values.Count;

            for (var index = 0; index < values.Count; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            }
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
