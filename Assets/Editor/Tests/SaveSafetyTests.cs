using System;
using System.IO;
using Heartforge.SaveSystem;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Audit 2026-11-30: the levelling promise (level 70 pays exactly the 161 SP the tree costs), the
    // one-time v2 -> v3 migration, and the save store's recovery from a swap that failed halfway.
    public sealed class SaveSafetyTests
    {
        [Serializable]
        private sealed class Payload
        {
            public int Value;
        }

        private string _folder;

        [SetUp]
        public void MakeFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "HeartforgeSaveSafety_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        [Test]
        public void LevelSeventy_PaysExactlyTheWholeTree()
        {
            var save = new MetaProgressionSaveData();

            save.GrantExperience(MetaProgressionSaveData.ExperienceToReachLevel(MetaProgressionSaveData.MaxLevel));

            Assert.AreEqual(70, save.Level);
            Assert.AreEqual(161, save.SkillPointsEarned);
        }

        [Test]
        public void MigratingAVersionTwoSave_PaysOnlyOnce()
        {
            // Old rules: one SP per level-up, so a level-10 profile had earned 9.
            var save = new MetaProgressionSaveData();
            JsonUtility.FromJsonOverwrite("{\"_saveFormatVersion\":2,\"_level\":10,\"_experience\":0,\"_skillPointsEarned\":9}", save);

            Assert.IsTrue(save.MigrateToCurrentFormat());
            var level = save.Level;
            var earned = save.SkillPointsEarned;

            Assert.GreaterOrEqual(level, 10, "a level is never taken away");
            Assert.AreEqual(MetaProgressionSaveData.ResolveLevelSkillPoints(level), earned);
            Assert.IsFalse(save.MigrateToCurrentFormat(), "a second load changes nothing");
            Assert.AreEqual(level, save.Level);
            Assert.AreEqual(earned, save.SkillPointsEarned);
        }

        [Test]
        public void MainFileMissing_LoadsTheBackup()
        {
            // What a File.Replace that fails with Win32 1177 leaves behind: the old data only in .bak.
            var path = Path.Combine(_folder, "meta.json");
            File.WriteAllText(path + ".bak", JsonUtility.ToJson(new Payload { Value = 42 }));

            Assert.IsTrue(new JsonFileSaveStore().TryLoad<Payload>(path, out var data));
            Assert.AreEqual(42, data.Value);
        }

        [Test]
        public void UnreadableFileWithoutBackup_IsKeptAsBroken()
        {
            var path = Path.Combine(_folder, "meta.json");
            File.WriteAllText(path, "{ not json");

            Assert.IsFalse(new JsonFileSaveStore().TryLoad<Payload>(path, out _));
            Assert.IsTrue(File.Exists(path + ".broken"));
        }
    }
}
