using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-11-18 (Q22): the run-end "New this run" row lists what the run gave for good, in
    // the decided order, with the achievement's in-game name rather than its API name.
    public sealed class RunNewsTests
    {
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
    }
}
