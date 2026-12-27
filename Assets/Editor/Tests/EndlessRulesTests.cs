using System;
using Heartforge.Gameplay.Waves;
using Heartforge.SaveSystem;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Specs/Endless_and_Heat.md: the growth per round (Q21, Q39, Q19, Q43), the score the
    // leaderboard and Records sort by, and the Endless history keeping its best.
    public sealed class EndlessRulesTests
    {
        [Test]
        public void HealthGrowsAQuarterPerRoundWithoutCap()
        {
            Assert.AreEqual(1f, EndlessRules.HealthMultiplier(0), 1e-5f, "not Endless");
            Assert.AreEqual(1f, EndlessRules.HealthMultiplier(1), 1e-5f);
            Assert.AreEqual(1.5f, EndlessRules.HealthMultiplier(3), 1e-5f);
            Assert.AreEqual(2f, EndlessRules.HealthMultiplier(5), 1e-5f);
            Assert.AreEqual(25.75f, EndlessRules.HealthMultiplier(100), 1e-4f);
        }

        [Test]
        public void DamageStopsGrowingAtRoundTen()
        {
            Assert.AreEqual(1f, EndlessRules.DamageMultiplier(1), 1e-5f);
            Assert.AreEqual(1.5f, EndlessRules.DamageMultiplier(3), 1e-5f);
            Assert.AreEqual(3.25f, EndlessRules.DamageMultiplier(10), 1e-5f);
            Assert.AreEqual(3.25f, EndlessRules.DamageMultiplier(50), 1e-5f);
        }

        [Test]
        public void ExtraBurstFromRoundThreeAndXpAndRarity()
        {
            Assert.AreEqual(0, EndlessRules.ExtraBursts(2));
            Assert.AreEqual(1, EndlessRules.ExtraBursts(3));
            Assert.AreEqual(1f, EndlessRules.ExperienceMultiplier(1), 1e-5f);
            Assert.AreEqual(1.4f, EndlessRules.ExperienceMultiplier(5), 1e-5f);
            Assert.AreEqual(1f, EndlessRules.CountMultiplier(1), 1e-5f, "round 1 as authored");
            Assert.AreEqual(1.2f, EndlessRules.CountMultiplier(2), 1e-5f, "round 2 brings more (playtest 2026-11-22)");
            Assert.Less(EndlessRules.CountMultiplier(5), EndlessRules.CountMultiplier(6));
            Assert.AreEqual(4f, EndlessRules.CountMultiplier(40), 1e-5f, "capped");
            Assert.AreEqual(2, EndlessRules.RarityStage(1, 2), "round 1 keeps the stage's rarity");
            Assert.AreEqual(5, EndlessRules.RarityStage(2, 1), "round 2 on uses Stage 5's");
        }

        [Test]
        public void ScoreOrdersRoundThenStageThenWaveAndDecodes()
        {
            Assert.Less(EndlessRules.Score(1, 5, 7), EndlessRules.Score(2, 1, 1));
            Assert.Less(EndlessRules.Score(2, 1, 6), EndlessRules.Score(2, 2, 1));
            Assert.Less(EndlessRules.Score(2, 3, 2), EndlessRules.Score(2, 3, 3));

            foreach (var (round, stage, wave) in new[] { (1, 1, 1), (1, 5, 7), (7, 3, 4), (100, 5, 7) })
            {
                Assert.AreEqual((round, stage, wave), EndlessRules.Decode(EndlessRules.Score(round, stage, wave)));
            }
        }

        [Test]
        public void EndlessHistoryKeepsTheBestPastTheLimit()
        {
            var history = new RunHistorySaveData();
            var start = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
            var best = Entry(start, 9, 3, 4);
            history.AddEndless(best);

            for (var index = 1; index <= RunHistorySaveData.RecentLimit + 5; index++)
            {
                history.AddEndless(Entry(start.AddHours(index), 1, 2, 3));
            }

            Assert.AreEqual(RunHistorySaveData.RecentLimit, history.EndlessEntries.Count);
            Assert.AreSame(best, history.BestEndless);
            Assert.AreEqual(0, history.Entries.Count, "Endless runs stay out of the Runs tab");

            // The save manager writes a clone: the first Endless run of 2026-11-18 was lost there.
            var saved = history.Clone();
            Assert.AreEqual(RunHistorySaveData.RecentLimit, saved.EndlessEntries.Count);
            Assert.AreSame(best, saved.BestEndless);
        }

        // ENDLESS_SCRAP_2026-11-22 E2-E4.
        [Test]
        public void Market_PricesGrowFortyPercentARound_FromRoundTwo()
        {
            Assert.AreEqual(120, EndlessMarket.RoundPrice(EndlessMarket.ReforgeBasePrice, 2));
            Assert.AreEqual(168, EndlessMarket.RoundPrice(EndlessMarket.ReforgeBasePrice, 3));
            Assert.AreEqual(224, EndlessMarket.RoundPrice(EndlessMarket.OverclockBasePrice, 3));
            Assert.AreEqual(280, EndlessMarket.RoundPrice(EndlessMarket.TemperBasePrice, 3));
        }

        [Test]
        public void Market_FortifyCostsFiftyPercentMoreEachTime_AndBankIsFourToOne()
        {
            Assert.AreEqual(150, EndlessMarket.FortifyPrice(0));
            Assert.AreEqual(225, EndlessMarket.FortifyPrice(1));
            Assert.AreEqual(338, EndlessMarket.FortifyPrice(2));
            Assert.AreEqual(25, EndlessMarket.BankedExperience(103));
            Assert.AreEqual(0, EndlessMarket.BankedExperience(-5));
        }

        [Test]
        public void Market_TemperCountsOnlyPastLegendary_AndOnlyForThatCopy()
        {
            var save = new RunSaveData();
            save.SetEndlessProgress(2, 5);
            save.SetMarket(new[] { EndlessMarket.TemperKey(1, "rapid"), EndlessMarket.TemperKey(1, "rapid") }, new string[0], 0);
            MarkEndless(save);
            EndlessMarket.Load(save);

            Assert.AreEqual(1.16f, EndlessMarket.TemperMultiplier(1, "rapid", Heartforge.Gameplay.Weapons.WeaponTierRules.MaxTier), 1e-4f);
            Assert.AreEqual(1f, EndlessMarket.TemperMultiplier(1, "rapid", 2), 1e-4f, "below Legendary");
            Assert.AreEqual(1f, EndlessMarket.TemperMultiplier(1, "spread", Heartforge.Gameplay.Weapons.WeaponTierRules.MaxTier), 1e-4f, "another weapon in that slot");
            EndlessMarket.Load(null);
            Assert.AreEqual(1f, EndlessMarket.TemperMultiplier(1, "rapid", Heartforge.Gameplay.Weapons.WeaponTierRules.MaxTier), 1e-4f, "outside Endless");
        }

        [Test]
        public void MostPlayers_StaysWhenAFriendLeaves_AndANewRunStartsAtOne()
        {
            var save = new RunSaveData();
            Assert.AreEqual(1, save.MostPlayers);

            save.SetMostPlayers(3);
            save.SetMostPlayers(1);
            Assert.AreEqual(3, UnityEngine.JsonUtility.FromJson<RunSaveData>(UnityEngine.JsonUtility.ToJson(save)).MostPlayers);

            save.SetInactive();
            Assert.AreEqual(1, save.MostPlayers);
        }

        // G19: rounds a run can reach, and every one of them named on both sides.
        [Test]
        public void AchievementRoundsAreReachableAndNamed()
        {
            CollectionAssert.AreEqual(new[] { 3, 5, 10, 15, 20 }, EndlessRules.AchievementRounds);

            foreach (var round in EndlessRules.AchievementRounds)
            {
                var id = EndlessRules.AchievementId(round);
                Assert.AreNotEqual(id, Heartforge.MetaProgression.AchievementNames.Resolve(id), id + " has no name");
            }
        }

        internal static void MarkEndless(RunSaveData save)
        {
            typeof(RunSaveData).GetField("_isEndless", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(save, true);
        }

        private static RunHistoryEntry Entry(DateTime started, int round, int stage, int wave)
        {
            var entry = RunHistoryEntry.Create(started, RunOutcome.Died, 600f, 620f, stage, wave, "Core destroyed", 2, 0);
            entry.SetEndless(round, round * 5);
            return entry;
        }
    }
}
