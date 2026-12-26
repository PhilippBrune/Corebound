using System.Collections.Generic;
using System.Linq;
using Heartforge.Gameplay.Cards;
using Heartforge.MetaProgression;
using Heartforge.UI.MainMenu;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // 0.4.4 G10-G12: the Upgrades list's steps, the Records filters over the real pool, and co-op cards out of the
    // collection goals.
    public sealed class RecordsCardFilterTests
    {
        private const string PoolPath = "Assets/ScriptableObjects/Gameplay/Cards/CardPool_Default.asset";
        private const string DefinitionPath = "Assets/ScriptableObjects/MetaProgression/MetaProgressionDefinition_Default.asset";

        private static List<CardData> Pool()
        {
            var pool = AssetDatabase.LoadAssetAtPath<CardPoolData>(PoolPath);
            Assert.IsNotNull(pool, PoolPath);
            return pool.Cards.Where(card => card != null).ToList();
        }

        private static bool Shows(CardData card, bool collected, int rarity, RecordsCardGroup group)
        {
            return RecordsCardFilter.Matches(new RecordsCardEntry(card, collected), rarity, group);
        }

        [Test]
        public void EveryCard_IsInAGroupOfItsOwn_AndUnderItsRarity()
        {
            foreach (var card in Pool())
            {
                var groups = 0;

                for (var group = RecordsCardGroup.Status; group < RecordsCardGroup.Missing; group++)
                {
                    groups += Shows(card, true, RecordsCardFilter.AllRarities, group) ? 1 : 0;
                }

                Assert.Greater(groups, 0, card.CardId + " is only reachable through All");
                Assert.IsTrue(Shows(card, true, (int)card.Rarity, RecordsCardGroup.All), card.CardId);
                Assert.IsTrue(Shows(card, false, RecordsCardFilter.AllRarities, RecordsCardGroup.All), card.CardId);
            }
        }

        [Test]
        public void EveryGroupChip_ShowsCards()
        {
            var pool = Pool();

            for (var group = RecordsCardGroup.All; group <= RecordsCardGroup.Missing; group++)
            {
                Assert.IsTrue(pool.Any(card => Shows(card, false, RecordsCardFilter.AllRarities, group)), group + " is empty");
            }
        }

        [Test]
        public void Missing_ShowsOnlyCardsNotCollected_AndCombinesWithTheRarity()
        {
            foreach (var card in Pool())
            {
                Assert.IsFalse(Shows(card, true, RecordsCardFilter.AllRarities, RecordsCardGroup.Missing), card.CardId);
                Assert.IsTrue(Shows(card, false, (int)card.Rarity, RecordsCardGroup.Missing), card.CardId);
                Assert.IsFalse(Shows(card, false, ((int)card.Rarity + 1) % RecordsCardFilter.RarityCount, RecordsCardGroup.Missing), card.CardId);
            }
        }

        [Test]
        public void WeaponMods_AreNotWeapons()
        {
            foreach (var card in Pool())
            {
                Assert.IsFalse(Shows(card, true, RecordsCardFilter.AllRarities, RecordsCardGroup.Weapons)
                    && Shows(card, true, RecordsCardFilter.AllRarities, RecordsCardGroup.WeaponMods), card.CardId);
            }
        }

        [Test]
        public void CollectionGoals_LeaveOutClassAndCoopCards_AndASoloCollectionMeetsThem()
        {
            var definition = AssetDatabase.LoadAssetAtPath<MetaProgressionDefinitionData>(DefinitionPath);
            Assert.IsNotNull(definition, DefinitionPath);
            var solo = definition.CardCollection.Cards.Where(card => card != null && !card.IsClassCard && !card.HasTag(CardTagType.Team)).ToList();
            var team = definition.CardCollection.Cards.Where(card => card != null && card.HasTag(CardTagType.Team)).ToList();
            Assert.IsNotEmpty(team);

            var save = definition.CreateDefaultSaveData();
            var soloIds = new HashSet<string>(solo.Select(card => card.CardId));
            var teamIds = new HashSet<string>(team.Select(card => card.CardId));
            var goals = QuestLedger.BuildCatalog(definition).Where(quest => quest.Group == QuestGroup.Collection || quest.Group == QuestGroup.RarityCollection).ToList();
            Assert.AreEqual(1 + RecordsCardFilter.RarityCount, goals.Count);

            foreach (var quest in goals)
            {
                var expected = quest.Group == QuestGroup.Collection ? solo.Count : solo.Count(card => card.Rarity == quest.Rarity);
                Assert.AreEqual(expected, quest.Target, quest.QuestId);
                Assert.AreEqual(quest.Target, QuestLedger.ResolveProgress(save, definition, quest, soloIds), quest.QuestId);
                Assert.AreEqual(0, QuestLedger.ResolveProgress(save, definition, quest, teamIds), quest.QuestId + " counts co-op cards");
            }
        }

        [Test]
        public void UpgradesList_StepsThroughItems_AndInAndOutOfTheTracks()
        {
            // Item 0 with tracks 1-3, item 4 with tracks 5-6.
            var items = new List<ProgressionUpgradeItem>
            {
                new ProgressionUpgradeItem("a", null, null, 0, 3, 0, 0, 0, true),
                new ProgressionUpgradeItem("b", null, null, 4, 2, 0, 0, 0, true)
            };

            Assert.AreEqual(4, ProgressionUpgradeItem.Step(items, 0, 0, 1), "the next item, not its first track");
            Assert.AreEqual(4, ProgressionUpgradeItem.Step(items, 0, 0, -1), "wraps");
            Assert.AreEqual(-1, ProgressionUpgradeItem.Step(items, 4, -1, 0));
            Assert.AreEqual(5, ProgressionUpgradeItem.Step(items, 4, 1, 0));
            Assert.AreEqual(6, ProgressionUpgradeItem.Step(items, 5, 0, 1));
            Assert.AreEqual(5, ProgressionUpgradeItem.Step(items, 6, 0, 1), "stays in the item's tracks");
            Assert.AreEqual(4, ProgressionUpgradeItem.Step(items, 6, -1, 0));
            Assert.AreEqual(-1, ProgressionUpgradeItem.Step(items, 6, 1, 0));
            Assert.AreEqual(1, ProgressionUpgradeItem.IndexAt(items, 6));
            Assert.AreEqual(-1, ProgressionUpgradeItem.IndexAt(items, 7));
        }
    }
}
