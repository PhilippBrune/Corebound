using Heartforge.MetaProgression;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-22 M2 / M3 (B1): a refused Map node shakes and ends at rest, and the class row steps
    // over locked classes onto each class's own tree.
    public sealed class ProgressionMapClassTests
    {
        private const string DefinitionPath = "Assets/ScriptableObjects/MetaProgression/MetaProgressionDefinition_Default.asset";

        [Test]
        public void RefusalShake_StaysWithinSixPixels_AndEndsAtRest()
        {
            for (var elapsed = 0f; elapsed < 0.25f; elapsed += 0.01f)
            {
                Assert.LessOrEqual(UnityEngine.Mathf.Abs(MetaProgressionRouteTargetPresenter.RefusalShakeOffset(elapsed)), 6f);
            }

            Assert.AreNotEqual(0f, MetaProgressionRouteTargetPresenter.RefusalShakeOffset(0.05f), "it moves mid-shake");
            Assert.AreEqual(0f, MetaProgressionRouteTargetPresenter.RefusalShakeOffset(0.25f));
            Assert.AreEqual(0f, MetaProgressionRouteTargetPresenter.RefusalShakeOffset(1f));
            Assert.AreEqual(1f, MetaProgressionRouteTargetPresenter.RefusalFlash(0f));
            Assert.AreEqual(0f, MetaProgressionRouteTargetPresenter.RefusalFlash(0.25f), "the reason is back to red");
        }

        [Test]
        public void ClassStep_SkipsLockedClasses_AndWraps()
        {
            var unlocked = new[] { true, false, true, false, false };

            Assert.AreEqual(2, MetaProgressionRouteTargetController.StepClass(unlocked, 0, 1));
            Assert.AreEqual(0, MetaProgressionRouteTargetController.StepClass(unlocked, 2, 1), "past the end round to the first");
            Assert.AreEqual(2, MetaProgressionRouteTargetController.StepClass(unlocked, 0, -1));
            Assert.AreEqual(0, MetaProgressionRouteTargetController.StepClass(new[] { true, false }, 0, 1), "nothing else to pick");
        }

        [Test]
        public void EveryClass_ShowsItsOwnTree()
        {
            var definition = AssetDatabase.LoadAssetAtPath<MetaProgressionDefinitionData>(DefinitionPath);
            Assert.IsNotNull(definition);
            Assert.Greater(definition.Characters.Length, 1);

            foreach (var character in definition.Characters)
            {
                var tree = definition.FindSkillTree(character.CharacterId);
                Assert.IsNotNull(tree, character.CharacterId);
                Assert.AreEqual(character.CharacterId, tree.CharacterId, "the row would show another class's tree");
            }
        }
    }
}
