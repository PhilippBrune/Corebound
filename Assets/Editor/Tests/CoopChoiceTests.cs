using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Coop;
using Heartforge.UI;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-17 C2: the co-op card reward ticks its last five seconds (T6), a pick can be taken
    // back until everyone has picked (T7), and every team effect has its own short line (T8).
    public sealed class CoopChoiceTests
    {
        private bool _wasGerman;

        [SetUp]
        public void SetUp() => _wasGerman = LocalizationService.IsGerman;

        [TearDown]
        public void TearDown() => LocalizationService.IsGerman = _wasGerman;

        [Test]
        public void Countdown_TicksOncePerSecond_ForTheLastFive()
        {
            var ticks = new List<int>();
            var shown = 20;

            // The 20 s clock, sampled every 0.05 s, as the shown "N s" moves down.
            for (var elapsed = 0f; elapsed <= 20.001f; elapsed += 0.05f)
            {
                var left = Math.Max(0, (int)Math.Ceiling(20f - elapsed - 1e-4f));
                var tick = CoopRewardRows.TickFor(shown, left);
                shown = left;

                if (tick > 0)
                {
                    ticks.Add(tick);
                }
            }

            CollectionAssert.AreEqual(new[] { 5, 4, 3, 2, 1 }, ticks);
            Assert.AreEqual(0, CoopRewardRows.TickFor(5, 5), "a standing clock (pause) does not tick again");
            Assert.AreEqual(0, CoopRewardRows.TickFor(7, 6));
        }

        [Test]
        public void TickCues_AreSet_AndTheLastIsHigher()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UIThemeData>("Assets/ScriptableObjects/UI/UITheme_Default.asset");

            Assert.NotNull(theme.ChoiceTickCue);
            Assert.NotNull(theme.ChoiceTickLastCue);
            Assert.IsTrue(theme.ChoiceTickCue.HasRealClips);
            Assert.Greater(theme.ChoiceTickLastCue.PitchRange.x, theme.ChoiceTickCue.PitchRange.y);
            Assert.Greater(theme.ChoiceTickLastCue.Volume, theme.ChoiceTickCue.Volume);
        }

        [Test]
        public void Pick_Undo_Repick_ThenUndoIsRefusedOnceEveryoneHasPicked()
        {
            // Frame 10: P2 picks. The same frame's Cancel must not take it back.
            var picked = CoopRewardRows.CanPick(false, -1, 10);
            Assert.IsTrue(picked);
            Assert.IsFalse(CoopRewardRows.CanUndo(picked, false, 10, 10), "the press that picked also undid");

            // Frame 12: Cancel takes it back; a Confirm in that frame does not pick again.
            Assert.IsTrue(CoopRewardRows.CanUndo(picked, false, 10, 12));
            picked = false;
            Assert.IsFalse(CoopRewardRows.CanPick(picked, 12, 12), "the undo frame re-picked");

            // Frame 13: picks again.
            Assert.IsTrue(CoopRewardRows.CanPick(picked, 12, 13));
            picked = true;
            Assert.IsFalse(CoopRewardRows.CanPick(picked, 13, 14), "a picked band picked twice");

            // Once everyone has picked, nothing is taken back.
            Assert.IsFalse(CoopRewardRows.CanUndo(picked, true, 13, 20));
            Assert.IsFalse(CoopRewardRows.CanUndo(false, false, 13, 20), "undo without a pick");
        }

        [Test]
        public void EveryTeamEffect_HasItsOwnShortLine_InBothLanguages()
        {
            var count = 0;

            foreach (CardEffectTarget target in Enum.GetValues(typeof(CardEffectTarget)))
            {
                if (CardEffectDescriber.TeamSentence(target, 0.1f) == null)
                {
                    continue;
                }

                count++;
                LocalizationService.IsGerman = false;
                var english = CardEffectDescriber.TeamLabel(target);
                LocalizationService.IsGerman = true;
                var german = CardEffectDescriber.TeamLabel(target);

                foreach (var label in new[] { english, german })
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(label), target + " has no short line");
                    Assert.AreNotEqual("team", label.ToLowerInvariant(), target + " still says only team");
                    Assert.LessOrEqual(label.Length, 34, target + ": " + label + " is too long for the face");
                }

                Assert.AreNotEqual(english, german, target + " is not translated");
            }

            Assert.AreEqual(32, count);
        }

        [Test]
        public void TeamCardFace_ShowsTheShortLine_AndKeepsTheSentence()
        {
            LocalizationService.IsGerman = false;
            var effect = AssetDatabase.LoadAssetAtPath<CardEffectData>("Assets/ScriptableObjects/Gameplay/Cards/CardEffect_TeamBuddySystem.asset");
            var line = CardEffectDescriber.DescribeEffectLines(new[] { effect }, null)[0];

            Assert.AreEqual("+6%", line.Value);
            Assert.AreEqual("dmg near ally", line.Label);
            StringAssert.Contains("teammate is within", line.Sentence);
        }
    }
}
