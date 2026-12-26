using Heartforge.MetaProgression;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // R1.1 (PLAYTEST_2026-12-22): a Catalyst run started with a Support Tower built, because the bought
    // Engineer Start Package applied to every class. It applies to Engineer runs only now.
    public sealed class StartLoadoutClassTests
    {
        private const string EngineerLoadoutPath = "Assets/ScriptableObjects/MetaProgression/StartLoadout_Engineer.asset";

        [Test]
        public void EngineerPackageAppliesOnlyToEngineerRuns()
        {
            var engineer = AssetDatabase.LoadAssetAtPath<StartLoadoutData>(EngineerLoadoutPath);
            Assert.IsNotNull(engineer, EngineerLoadoutPath);
            var unlocked = new[] { engineer };

            Assert.AreSame(engineer, StartLoadoutData.PickFor(unlocked, "engineer"));

            foreach (var other in new[] { "vanguard", "catalyst", "custodian", "salvager" })
            {
                Assert.IsNull(StartLoadoutData.PickFor(unlocked, other), other + " got the Engineer package");
            }
        }

        [Test]
        public void ClasslessLoadoutStillAppliesToEveryClass()
        {
            var anyClass = ScriptableObject.CreateInstance<StartLoadoutData>();
            var engineer = AssetDatabase.LoadAssetAtPath<StartLoadoutData>(EngineerLoadoutPath);

            try
            {
                // The last fitting one wins: the Engineer's for an Engineer, the classless one for the rest.
                var unlocked = new[] { anyClass, engineer };
                Assert.AreSame(engineer, StartLoadoutData.PickFor(unlocked, "engineer"));
                Assert.AreSame(anyClass, StartLoadoutData.PickFor(unlocked, "catalyst"));
                Assert.IsNull(StartLoadoutData.PickFor(null, "catalyst"));
            }
            finally
            {
                Object.DestroyImmediate(anyClass);
            }
        }
    }
}
