using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // 0.4.4: the three Scrap cards' numbers, and the Scrap income that opens the Salvager and pays a quest.
    public sealed class ScrapCardTests
    {
        private const string CharacterFolder = "Assets/ScriptableObjects/MetaProgression/";

        [Test]
        public void IsDue_PaysOnTheTenth_NotTheNinth_AndStartsAgain()
        {
            var counter = 0;

            for (var crit = 1; crit <= 9; crit++)
            {
                Assert.IsFalse(ScrapCardRules.IsDue(ref counter, ScrapCardRules.CritsPerPayout), "crit " + crit);
            }

            Assert.IsTrue(ScrapCardRules.IsDue(ref counter, ScrapCardRules.CritsPerPayout), "crit 10");
            Assert.IsFalse(ScrapCardRules.IsDue(ref counter, ScrapCardRules.CritsPerPayout), "crit 11 starts the next ten");
        }

        [Test]
        public void KillPay_OnePerStatus_FreezeDoesNotCount()
        {
            var carried = new HashSet<StatusEffectType> { StatusEffectType.Burn, StatusEffectType.Freeze, StatusEffectType.Bleed };

            Assert.AreEqual(2, ScrapCardRules.StatusCount(carried.Contains));
            Assert.AreEqual(0, ScrapCardRules.KillPay(0));
            Assert.AreEqual(1, ScrapCardRules.KillPay(1));
            Assert.AreEqual(3, ScrapCardRules.KillPay(3));
        }

        [Test]
        public void PulsePay_CountsLevels_MaxDouble_CappedAtEight()
        {
            Assert.AreEqual(3, ScrapCardRules.LevelWeight(3, 4));
            Assert.AreEqual(8, ScrapCardRules.LevelWeight(4, 4));
            Assert.AreEqual(0, ScrapCardRules.PulsePay(0));
            Assert.AreEqual(5, ScrapCardRules.PulsePay(5));
            Assert.AreEqual(8, ScrapCardRules.PulsePay(24));
        }

        [Test]
        public void TheThreeCardAssets_AreUnique_AndNameTheirPay()
        {
            var found = 0;

            foreach (var guid in AssetDatabase.FindAssets("t:CardData"))
            {
                var card = AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid));

                if (ScrapCardRules.IsScrapCard(card.CardId))
                {
                    found++;
                    Assert.IsFalse(card.Stackable, card.CardId);
                    Assert.IsNotEmpty(card.ShortLine, card.CardId);
                }
            }

            Assert.AreEqual(3, found);
        }

        [Test]
        public void Salvager_OpensAt3000ScrapInOneRun_NotBelow()
        {
            var salvager = AssetDatabase.LoadAssetAtPath<CharacterData>(CharacterFolder + "Characters/Character_Salvager.asset");
            var save = new MetaProgressionSaveData();

            QuestLedger.RecordScrapIncome(save, null, 2999);
            Assert.IsFalse(CharacterUnlockRules.IsUnlocked(salvager, save, null));

            QuestLedger.RecordScrapIncome(save, null, 3000);
            Assert.IsTrue(CharacterUnlockRules.IsUnlocked(salvager, save, null));

            QuestLedger.RecordScrapIncome(save, null, 200);
            Assert.IsTrue(CharacterUnlockRules.IsUnlocked(salvager, save, null), "a poorer run takes nothing back");
        }

        [Test]
        public void Salvager_StaysOpen_ForAProfileThatEarnedHimWithTheFactory()
        {
            var salvager = AssetDatabase.LoadAssetAtPath<CharacterData>(CharacterFolder + "Characters/Character_Salvager.asset");
            var save = new MetaProgressionSaveData();
            save.SetQuestProgress(QuestLedger.QuestOwnerId, "factory_tier4", 3, false);

            Assert.IsTrue(CharacterUnlockRules.IsUnlocked(salvager, save, null));
            Assert.IsFalse(save.IsQuestCompleted(QuestLedger.QuestOwnerId, QuestLedger.ScrapIncomeQuestId), "the new quest is still open");
        }

        [Test]
        public void ScrapIncomeQuest_PaysOnce_At8000()
        {
            var definition = AssetDatabase.LoadAssetAtPath<MetaProgressionDefinitionData>(CharacterFolder + "MetaProgressionDefinition_Default.asset");
            var save = new MetaProgressionSaveData();

            Assert.IsFalse(QuestLedger.RecordScrapIncome(save, definition, 7999));
            Assert.IsTrue(QuestLedger.RecordScrapIncome(save, definition, 8000));
            Assert.IsFalse(QuestLedger.RecordScrapIncome(save, definition, 9000), "paid once");
        }
    }
}
