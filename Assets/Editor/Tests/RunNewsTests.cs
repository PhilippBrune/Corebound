using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-11-18 (Q22): the run-end "New this run" row lists what the run gave for good, in
    // the decided order, with the achievement's in-game name rather than its API name.
    // 0.3.0 R1: the row survives a quit and Continue, keyed by the run save's run id.
    public sealed class RunNewsTests
    {
        private TowerUpgradeSaveTests.FakeSaveManager _save;

        [SetUp]
        public void SetUp()
        {
            _save = ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>();
        }

        [TearDown]
        public void TearDown()
        {
            RunNews.End();
            Object.DestroyImmediate(_save);
        }

        [Test]
        public void ListsWeaponsBeforeAchievementsAndNamesTheAchievement()
        {
            var wasGerman = LocalizationService.IsGerman;
            LocalizationService.IsGerman = false;

            try
            {
                RunNews.Begin(null, null, null);
                Assert.IsTrue(AchievementLedger.Award(new MetaProgressionSaveData(), AchievementLedger.Tutorial));
                RunNews.NoteWeaponDiscovered("Cryo Lance");

                var news = RunNews.Collect(null, null, null);

                Assert.AreEqual(2, news.Count);
                Assert.AreEqual("Weapon: Cryo Lance", news[0].Label);
                Assert.AreEqual("Achievement: Power-On Self Test", news[1].Label);
                Assert.IsFalse(news[1].IsQuest);

                RunNews.Begin(null, null, null);
                Assert.AreEqual(0, RunNews.Collect(null, null, null).Count, "a new run starts empty");
            }
            finally
            {
                LocalizationService.IsGerman = wasGerman;
            }
        }

        [Test]
        public void RunSaveData_KeepsItsNewsAndRunId_ThroughJson()
        {
            var run = new RunSaveData();
            var runId = run.EnsureRunId();
            run.News = new RunSaveData.NewsData { RunId = runId, NewCards = 2, HasSnapshot = true, SlotAtStart = true };
            run.News.Weapons.Add("Cryo Lance");
            run.News.Achievements.Add("Power-On Self Test");
            run.News.Quests.Add("Quest A  +50 XP");
            run.News.ClassesAtStart.Add("vanguard");
            run.News.LogsAtStart.Add("log_01");

            var loaded = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(run));

            Assert.AreEqual(runId, loaded.RunId);
            Assert.AreEqual(runId, loaded.EnsureRunId(), "a loaded run keeps its id");
            Assert.AreEqual(runId, loaded.News.RunId);
            CollectionAssert.AreEqual(new[] { "Cryo Lance" }, loaded.News.Weapons);
            CollectionAssert.AreEqual(new[] { "Power-On Self Test" }, loaded.News.Achievements);
            CollectionAssert.AreEqual(new[] { "Quest A  +50 XP" }, loaded.News.Quests);
            CollectionAssert.AreEqual(new[] { "vanguard" }, loaded.News.ClassesAtStart);
            CollectionAssert.AreEqual(new[] { "log_01" }, loaded.News.LogsAtStart);
            Assert.AreEqual(2, loaded.News.NewCards);
            Assert.IsTrue(loaded.News.HasSnapshot);
            Assert.IsTrue(loaded.News.SlotAtStart);
        }

        [Test]
        public void Continue_RestoresTheNews_WhenTheRunIdMatches()
        {
            RunNews.Begin(null, null, null, _save);
            RunNews.NoteWeaponDiscovered("Cryo Lance");
            Assert.AreEqual(1, _save.Run.News.Weapons.Count, "every add writes the run save");

            // Quit and Continue: the save comes back from disk as a new object.
            _save.Run = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(_save.Run));
            RunNews.End();
            RunNews.Begin(null, null, null, _save);

            var news = RunNews.Collect(null, null, null);
            Assert.AreEqual(1, news.Count);
            StringAssert.EndsWith("Cryo Lance", news[0].Label);
        }

        [Test]
        public void NewRun_StartsEmpty_WhenTheRunIdDiffers()
        {
            RunNews.Begin(null, null, null, _save);
            RunNews.NoteWeaponDiscovered("Cryo Lance");

            // A stale list under another run's id, then a New Run's fresh save.
            _save.Run.News.RunId = "another run";
            RunNews.Begin(null, null, null, _save);
            Assert.AreEqual(0, RunNews.Collect(null, null, null).Count, "news of another run are dropped");

            _save.ResetRunSaveDataToBootstrap();
            RunNews.Begin(null, null, null, _save);
            Assert.AreEqual(0, RunNews.Collect(null, null, null).Count, "a New Run starts empty");
            Assert.AreEqual(_save.Run.RunId, _save.Run.News.RunId);
        }

        [Test]
        public void ASaveFrom0_2_14_LoadsWithEmptyNewsAndGetsARunId()
        {
            _save.Run = JsonUtility.FromJson<RunSaveData>("{\"_saveFormatVersion\":2,\"_hasActiveRun\":true,\"_stageIndex\":2,\"_waveIndex\":3,\"_runStartedUtcTicks\":638000000000000000}");

            RunNews.Begin(null, null, null, _save);

            Assert.IsTrue(_save.Run.HasActiveRun);
            Assert.AreEqual(2, _save.Run.StageIndex);
            Assert.IsNotEmpty(_save.Run.RunId);
            Assert.AreEqual(_save.Run.RunId, _save.Run.News.RunId);
            Assert.AreEqual(0, RunNews.Collect(null, null, null).Count);
        }

        [Test]
        public void ALostRunsClearedSave_IsNotBroughtBackByLateNews()
        {
            RunNews.Begin(null, null, null, _save);
            _save.ClearRunSaveData();
            var cleared = _save.Run;

            RunNews.NoteWeaponDiscovered("Cryo Lance");

            Assert.AreSame(cleared, _save.Run, "the dead run's save must not be written back");
            Assert.AreEqual(0, cleared.News.Weapons.Count);
            Assert.AreEqual(1, RunNews.Collect(null, null, null).Count, "the run-end summary still lists it");
        }

        [Test]
        public void AfterTheRunsSceneEnds_NewsDoNotLandInThePausedRun()
        {
            RunNews.Begin(null, null, null, _save);
            RunNews.End();

            RunNews.NoteWeaponDiscovered("Cryo Lance");

            Assert.AreEqual(0, _save.Run.News.Weapons.Count);
        }
    }
}
