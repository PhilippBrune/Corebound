using Heartforge.Gameplay.Cards;
using Heartforge.MetaProgression;
using Heartforge.UI;
using Heartforge.UI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // COMBAT_HUD_READABILITY (payout feed) and PROGRESSION_SCREEN (skill effect totals), both
    // implemented 2026-10-21: the decisions that are plain C#, checked without a scene.
    public sealed class HudAndProgressionTests
    {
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

        [Test]
        public void PayoutFeed_MergesTheSameSourceWithinTheWindow()
        {
            var feed = new PayoutFeedModel();
            feed.Report("Salvage Trickle", 3, 1f, 10f);
            feed.Report("Salvage Trickle", 3, 1.25f, 11.5f);

            Assert.AreEqual(1, feed.Count);
            Assert.AreEqual("+6  Salvage Trickle  ·  2 payouts  ×1.25", feed.LineText(0));
        }

        [Test]
        public void PayoutFeed_ANewSourceGoesOnTop_AndOnlyTwoLinesStay()
        {
            var feed = new PayoutFeedModel();
            feed.Report("A", 1, 1f, 0f);
            feed.Report("B", 2, 1f, 0.5f);
            feed.Report("C", 3, 1f, 1f);

            Assert.AreEqual(PayoutFeedModel.MaxLines, feed.Count);
            Assert.AreEqual("+3  C", feed.LineText(0));
            Assert.AreEqual("+2  B", feed.LineText(1));
        }

        [Test]
        public void PayoutFeed_FadesAndExpires()
        {
            var feed = new PayoutFeedModel();
            feed.Report("A", 1, 1f, 0f);

            Assert.AreEqual(1f, feed.LineAlpha(0, 2f), 0.001f);
            Assert.AreEqual(0.5f, feed.LineAlpha(0, PayoutFeedModel.LineLifetimeSeconds - 0.5f), 0.001f);
            feed.Expire(PayoutFeedModel.LineLifetimeSeconds + 0.1f);
            Assert.AreEqual(0, feed.Count);
        }

        [Test]
        public void PayoutFeed_AfterTheMergeWindow_StartsANewLine()
        {
            var feed = new PayoutFeedModel();
            feed.Report("A", 1, 1f, 0f);
            feed.Report("A", 1, 1f, PayoutFeedModel.MergeWindowSeconds + 0.5f);

            Assert.AreEqual(2, feed.Count);
        }

        [Test]
        public void SkillEffectText_FormatsTotalsInTheStatsOwnUnits()
        {
            Assert.AreEqual("+7%", SkillEffectText.Format(SkillEffectTarget.CriticalChance, 0.07f));
            Assert.AreEqual("+12%", SkillEffectText.Format(SkillEffectTarget.WeaponDamageMultiplier, 1.12f));
            Assert.AreEqual("-6%", SkillEffectText.Format(SkillEffectTarget.WeaponFireIntervalMultiplier, 0.94f));
            Assert.AreEqual("+3", SkillEffectText.Format(SkillEffectTarget.MagazineSize, 3f));
            Assert.AreEqual("on", SkillEffectText.Format(SkillEffectTarget.OpeningVolleyCritical, 1f));
            Assert.AreEqual("off", SkillEffectText.Format(SkillEffectTarget.OpeningVolleyCritical, 0f));
        }

        [Test]
        public void SkillEffectText_RanksApplyTheWaySnapshotsDo()
        {
            var crit = Effect(SkillEffectTarget.CriticalChance, CardEffectOperation.Add, 0.01f);
            var damage = Effect(SkillEffectTarget.WeaponDamageMultiplier, CardEffectOperation.Multiply, 1.1f);

            Assert.AreEqual(0.03f, SkillEffectText.AtRank(crit, 3), 0.0001f);
            Assert.AreEqual(1.21f, SkillEffectText.AtRank(damage, 2), 0.0001f);
            Assert.AreEqual(0.08f, SkillEffectText.Next(crit, 0.07f), 0.0001f);

            var snapshot = new SkillModifierSnapshot();
            snapshot.Apply(damage, 2);
            Assert.AreEqual(snapshot[SkillEffectTarget.WeaponDamageMultiplier], SkillEffectText.AtRank(damage, 2), 0.0001f);
        }

        [Test]
        public void SkillEffectText_EveryTargetHasWordsAndAnIcon()
        {
            foreach (SkillEffectTarget target in System.Enum.GetValues(typeof(SkillEffectTarget)))
            {
                Assert.AreNotEqual(target.ToString(), SkillEffectText.Label(target), target + " has no label");
                Assert.IsTrue(System.Enum.IsDefined(typeof(CardStat), SkillEffectText.Stat(target)));
            }
        }

        [Test]
        public void ProgressionDetail_SaysWhatIsMissing()
        {
            var detail = new ProgressionDetail("Keen Eye", 2, 3, "crit chance", "+2%", "+3%", "Your tree", "+7%", "+8%", 12, "SP", 5, true, CardStat.CritChance, true);

            Assert.IsTrue(detail.HasCost);
            Assert.IsFalse(detail.IsAffordable);
            Assert.AreEqual(7, detail.Missing);
            Assert.IsFalse(ProgressionDetail.Info("Owned row").HasCost);
        }

        private static SkillEffectData Effect(SkillEffectTarget target, CardEffectOperation operation, float value)
        {
            // SkillEffectData is a [Serializable] class with private fields; a throwaway holder
            // object lets SerializedObject write them.
            var holder = ScriptableObject.CreateInstance<SkillEffectTestHolder>();
            var serialized = new SerializedObject(holder);
            var property = serialized.FindProperty("Effect");
            property.FindPropertyRelative("_target").intValue = (int)target;
            property.FindPropertyRelative("_operation").intValue = (int)operation;
            property.FindPropertyRelative("_value").floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var effect = holder.Effect;
            Object.DestroyImmediate(holder);
            return effect;
        }
    }
}
