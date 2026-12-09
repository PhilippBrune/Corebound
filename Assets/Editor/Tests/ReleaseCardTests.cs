using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Heartforge.Editor.Tests
{
    // Slice 17 P1: the card plumbing every 0.3.0 card shares - a unique card, and the "Installs" line
    // of a Factory chain card. Drives the real CardService (no Awake in Edit Mode) with the run save in
    // memory, so no profile on disk is touched.
    public sealed class ReleaseCardTests
    {
        private readonly List<Object> _created = new List<Object>();
        private bool _wasGerman;

        [SetUp]
        public void SetUp()
        {
            _wasGerman = LocalizationService.IsGerman;
        }

        [TearDown]
        public void TearDown()
        {
            LocalizationService.IsGerman = _wasGerman;

            foreach (var created in _created)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }

            _created.Clear();
        }

        [Test]
        public void UniqueCard_IsRefusedASecondTime_AndNoLongerOffered()
        {
            var service = Service();
            var unique = Card("card_test_unique", true, string.Empty, string.Empty);

            Assert.IsTrue(service.CanOfferCard(unique), "offered before it is held");
            Assert.IsTrue(service.TryApplyCard(unique));
            Assert.IsFalse(service.TryApplyCard(unique), "a second copy is refused");
            Assert.AreEqual(1, service.CountSelected("card_test_unique"));
            Assert.IsFalse(service.CanOfferCard(unique), "not offered once held");
        }

        [Test]
        public void OrdinaryCard_StillStacks()
        {
            var service = Service();
            var card = Card("card_test_plain", false, string.Empty, string.Empty);

            Assert.IsTrue(service.TryApplyCard(card));
            Assert.IsTrue(service.TryApplyCard(card));
            Assert.AreEqual(2, service.CountSelected("card_test_plain"));
            Assert.IsTrue(service.CanOfferCard(card));
        }

        [Test]
        public void InstallsLine_IsDescribed_InBothLanguages_LikeTheFrozenText()
        {
            var card = Card("card_test_rig", true, "Reclamation Line", "Rückgewinnungslinie");

            LocalizationService.IsGerman = false;
            Assert.AreEqual("Installs: Reclamation Line", CardEffectDescriber.Describe(card));
            Assert.AreEqual(FrozenCardEffectDescriber.Describe(card), CardEffectDescriber.Describe(card));

            LocalizationService.IsGerman = true;
            Assert.AreEqual("Installiert: Rückgewinnungslinie", CardEffectDescriber.Describe(card));
            Assert.AreEqual(FrozenCardEffectDescriber.Describe(card), CardEffectDescriber.Describe(card));
        }

        [Test]
        public void NewTargets_KeepTheirIndices_AndNoneStartsWithTeam()
        {
            Assert.AreEqual(55, (int)CardEffectTarget.FrozenCritDamageBonus);
            Assert.AreEqual(63, (int)CardEffectTarget.ShopExtraOffers);
            Assert.AreEqual(21, (int)Heartforge.Gameplay.Weapons.WeaponModifierTarget.FreezeChance);

            for (var target = CardEffectTarget.FrozenCritDamageBonus; target <= CardEffectTarget.ShopExtraOffers; target++)
            {
                StringAssert.DoesNotStartWith("Team", target.ToString());
            }
        }

        private CardService Service()
        {
            var host = new GameObject("ReleaseCardTests");
            _created.Add(host);
            var save = ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>();
            _created.Add(save);
            var service = host.AddComponent<CardService>();
            var serialized = new SerializedObject(service);
            serialized.FindProperty("_saveManagerSource").objectReferenceValue = save;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return service;
        }

        private CardData Card(string id, bool unique, string installs, string installsDe)
        {
            var card = ScriptableObject.CreateInstance<CardData>();
            _created.Add(card);
            var serialized = new SerializedObject(card);
            serialized.FindProperty("_cardId").stringValue = id;
            serialized.FindProperty("_displayName").stringValue = id;
            serialized.FindProperty("_unique").boolValue = unique;
            serialized.FindProperty("_installsLine").stringValue = installs;
            serialized.FindProperty("_installsLineDe").stringValue = installsDe;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return card;
        }
    }
}
