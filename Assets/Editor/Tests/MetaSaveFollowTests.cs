using System;
using System.Reflection;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Heartforge.Editor.Tests
{
    // 0.4.2 Checkpoint B: New Run saves the class through the save manager, which keeps a clone of what it last saved,
    // while MetaProgressionService held the copy it loaded first - so a Map purchase in the same menu session wrote the
    // old class back. The fake keeps the real manager's clone-on-save.
    public sealed class MetaSaveFollowTests
    {
        private sealed class CloningMetaSave : ScriptableObject, ISaveManager
        {
            public MetaProgressionSaveData Meta;

            public event Action<string, string> SaveFailed { add { } remove { } }

            public event Action<string, string> LoadFailed { add { } remove { } }

            public RunSaveData LoadRunSaveData() => new RunSaveData();

            public void SaveRunSaveData(RunSaveData saveData) { }

            public void ResetRunSaveDataToBootstrap() { }

            public void ClearRunSaveData() { }

            public SettingsSaveData LoadSettingsSaveData(SettingsSaveData defaults) => defaults;

            public void SaveSettingsSaveData(SettingsSaveData saveData) { }

            public MetaProgressionSaveData LoadMetaProgressionSaveData(MetaProgressionSaveData defaults) => Meta ??= defaults.Clone();

            public void SaveMetaProgressionSaveData(MetaProgressionSaveData saveData) => Meta = saveData.Clone();

            public StatisticsSaveData LoadStatisticsSaveData(StatisticsSaveData defaults) => defaults;

            public void SaveStatisticsSaveData(StatisticsSaveData saveData) { }

            public RunHistorySaveData LoadRunHistorySaveData() => null;

            public void SaveRunHistorySaveData(RunHistorySaveData saveData) { }
        }

        [Test]
        public void ClassPickedThroughTheSaveManager_SurvivesALaterServiceCommit()
        {
            var save = ScriptableObject.CreateInstance<CloningMetaSave>();
            var host = new GameObject("MetaSaveFollowTests_Service");

            try
            {
                var service = host.AddComponent<MetaProgressionService>();
                typeof(MetaProgressionService).GetField("_saveManagerSource", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(service, save);
                var first = service.SaveData;
                save.SaveMetaProgressionSaveData(first);

                // New Run: a fresh load from the manager, the class set, saved back.
                var menuCopy = save.LoadMetaProgressionSaveData(new MetaProgressionSaveData());
                menuCopy.SetSelectedCharacterId("engineer");
                save.SaveMetaProgressionSaveData(menuCopy);

                Assert.AreEqual("engineer", service.SaveData.SelectedCharacterId, "the Map reads the class New Run saved");
                service.Commit();
                Assert.AreEqual("engineer", save.Meta.SelectedCharacterId, "a Map purchase keeps it");
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(save);
            }
        }
    }
}
