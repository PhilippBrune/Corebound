using System.Collections.Generic;
using Heartforge.MetaProgression;
using Heartforge.UI;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // Slice 17 P11 (R3): the run summary's next-goal line - only when something is reachable.
    public sealed class NextGoalRulesTests
    {
        private const string DefinitionPath = "Assets/ScriptableObjects/MetaProgression/MetaProgressionDefinition_Default.asset";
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
        }

        private static NextGoalRules.UnlockOption Unlock(string title, int cost, bool owned = false, bool requirementMet = true)
        {
            return new NextGoalRules.UnlockOption(title, cost, owned, requirementMet);
        }

        private static NextGoalRules.QuestOption Quest(string title, int progress, int target)
        {
            return new NextGoalRules.QuestOption(title, progress, target);
        }

        [Test]
        public void NothingReachable_ReturnsNull()
        {
            var unlocks = new[] { Unlock("Too dear", 500), Unlock("Owned", 10, owned: true) };
            var quests = new[] { Quest("Far", 10, 100), Quest("Done", 5, 5) };

            Assert.IsNull(NextGoalRules.Pick(100, 0, unlocks, quests));
        }

        [Test]
        public void AffordableUnlock_WinsOverSkillPointsAndQuest_CheapestFirst()
        {
            var unlocks = new[] { Unlock("Railgun License", 120), Unlock("Nova Pulse License", 35), Unlock("Too dear", 900) };
            var quests = new[] { Quest("Almost", 9, 10) };

            Assert.AreEqual("Next: Nova Pulse License  ·  35 Alloy, ready to buy", NextGoalRules.Pick(200, 4, unlocks, quests));
        }

        [Test]
        public void UnmetRequirement_IsSkipped()
        {
            var unlocks = new[] { Unlock("Status II", 20, requirementMet: false), Unlock("Railgun License", 120) };

            Assert.AreEqual("Next: Railgun License  ·  120 Alloy, ready to buy", NextGoalRules.Pick(200, 0, unlocks, null));
            Assert.AreEqual("Next: spend 3 Skill Points", NextGoalRules.Pick(100, 3, unlocks, null));
            Assert.AreEqual("Next: spend 1 Skill Point", NextGoalRules.Pick(100, 1, unlocks, null));
        }

        [Test]
        public void Quest_At74Percent_IsNot_At75Percent_Is_NearestWins()
        {
            Assert.IsNull(NextGoalRules.Pick(0, 0, null, new[] { Quest("Kills", 74, 100) }));
            Assert.AreEqual("Next quest: Kills  ·  75 / 100", NextGoalRules.Pick(0, 0, null, new[] { Quest("Kills", 75, 100) }));
            Assert.AreEqual("Next quest: Bosses  ·  8 / 10",
                NextGoalRules.Pick(0, 0, null, new[] { Quest("Kills", 760, 1000), Quest("Tier", 3, 4), Quest("Bosses", 8, 10) }));
        }

        [Test]
        public void German_Text()
        {
            LocalizationService.IsGerman = true;

            Assert.AreEqual("Als Nächstes: Nova  ·  35 Legierung, jetzt kaufbar", NextGoalRules.Pick(35, 0, new[] { Unlock("Nova", 35) }, null));
            Assert.AreEqual("Als Nächstes: 2 Skillpunkte vergeben", NextGoalRules.Pick(0, 2, null, null));
            Assert.AreEqual("Als Nächstes: 1 Skillpunkt vergeben", NextGoalRules.Pick(0, 1, null, null));
            Assert.AreEqual("Nächste Quest: Q  ·  8 / 10", NextGoalRules.Pick(0, 0, null, new[] { Quest("Q", 8, 10) }));
        }

        // The save reader against the real definition: a fresh profile has nothing reachable, and enough
        // Alloy points at the cheapest Unlock without a requirement.
        [Test]
        public void Resolve_ReadsTheSave()
        {
            var definition = AssetDatabase.LoadAssetAtPath<MetaProgressionDefinitionData>(DefinitionPath);
            Assert.IsNotNull(definition, DefinitionPath);
            var save = definition.CreateDefaultSaveData();

            Assert.IsNull(NextGoalRules.Resolve(save, definition, new HashSet<string>()));

            save.GrantAlloy(20);
            StringAssert.StartsWith("Next: ", NextGoalRules.Resolve(save, definition, new HashSet<string>()));
            StringAssert.EndsWith("20 Alloy, ready to buy", NextGoalRules.Resolve(save, definition, new HashSet<string>()));
        }
    }
}
