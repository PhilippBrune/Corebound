using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Shared;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // The three class end nodes (CHARACTER_CLASSES_2026-09-30, Trees, owner 2026-12-06).
    public sealed class ClassEndNodeTests
    {
        // Engineer's Extra Foundation: 8 lane pads per layout, 2 Core pads; Stage 1 opens 4, Stage 5 all 8.
        [Test]
        public void TowerPads_OneMoreWithTheNode_ButNeverMoreThanTheLayoutHas()
        {
            Assert.AreEqual(4, ArenaLayoutRuntime.LanePadCount(8, 4, 2, 0, 0), "Stage 1 without the node");
            Assert.AreEqual(5, ArenaLayoutRuntime.LanePadCount(8, 4, 2, 0, 1), "Stage 1 with it");
            Assert.AreEqual(8, ArenaLayoutRuntime.LanePadCount(8, 8, 2, 0, 1), "Stage 5 opens all eight already");
            Assert.AreEqual(5, ArenaLayoutRuntime.LanePadCount(8, 4, 2, 7, 0), "the floor of seven pads carried over");
            Assert.AreEqual(6, ArenaLayoutRuntime.LanePadCount(8, 4, 2, 7, 1), "the floor plus the node");
        }

        // Salvager's Reroll Interest: 20, 2 less per 100 Scrap held, never below 6.
        [Test]
        public void RerollPrice_FallsWithScrapHeld_AndIsNeverFree()
        {
            Assert.AreEqual(20, CharacterEffects.RerollPrice(0));
            Assert.AreEqual(20, CharacterEffects.RerollPrice(99));
            Assert.AreEqual(18, CharacterEffects.RerollPrice(100));
            Assert.AreEqual(14, CharacterEffects.RerollPrice(300));
            Assert.AreEqual(6, CharacterEffects.RerollPrice(700));
            Assert.AreEqual(6, CharacterEffects.RerollPrice(100000));
            Assert.AreEqual(20, CharacterEffects.RerollPrice(-30), "a negative wallet reads as empty");
        }

        // Without the node a run is untouched: the configured defaults grant none of the three.
        [Test]
        public void WithoutTheNode_NothingChanges()
        {
            CharacterEffects.ResetToDefaults();

            Assert.AreEqual(0, CharacterEffects.ExtraTowerPads);
            Assert.IsFalse(CharacterEffects.HasRerollInterest);
            Assert.IsFalse(CharacterEffects.ShockSeeksPoison);
        }

        // Catalyst's Toxic Conduction: poisoned candidates first, each group keeping its order.
        [Test]
        public void PoisonedFirst_IsAStablePartition()
        {
            var candidates = new List<int> { 1, 2, 3, 4, 5, 6 };
            var poisoned = new HashSet<int> { 5, 2 };

            CharacterEffects.PoisonedFirst(candidates, value => poisoned.Contains(value));

            CollectionAssert.AreEqual(new[] { 2, 5, 1, 3, 4, 6 }, candidates);
        }

        [Test]
        public void PoisonedFirst_WithNonePoisoned_KeepsTheOrder()
        {
            var candidates = new List<int> { 3, 1, 2 };

            CharacterEffects.PoisonedFirst(candidates, value => false);

            CollectionAssert.AreEqual(new[] { 3, 1, 2 }, candidates);
        }
    }
}
