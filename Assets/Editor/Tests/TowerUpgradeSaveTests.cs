using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Heartforge.Gameplay.Towers;
using Heartforge.SaveSystem;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Heartforge.Editor.Tests
{
    // 2026-12-05: an upgrade was saved at the selected *slot* index, but the built list is in build
    // order, so a tower built onto a lower slot later than another lost its level at the next stage.
    // Drives the real TowerService (no Awake in Edit Mode) through its public build and upgrade paths;
    // only the slots and the private fields are set by reflection.
    public sealed class TowerUpgradeSaveTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        [Test]
        public void Upgrade_IsSavedAtTheTowersBuiltIndex_NotItsSlot()
        {
            var created = new List<Object>();
            var serviceObject = new GameObject("TowerUpgradeSaveTests");
            created.Add(serviceObject);

            try
            {
                var tower = Tower("test_tower", 3, created);
                var catalog = ScriptableObject.CreateInstance<TowerCatalogData>();
                created.Add(catalog);
                SetField(catalog, "_towers", new[] { tower });
                var save = ScriptableObject.CreateInstance<FakeSaveManager>();
                created.Add(save);

                var service = serviceObject.AddComponent<TowerService>();
                SetField(service, "_towerCatalog", catalog);
                SetField(service, "_saveManagerSource", save);
                AddSlots(service, serviceObject.transform, 0f, 10f, 20f);

                // Built first onto slot 2, then onto slot 0: slot order and build order disagree.
                Assert.IsTrue(service.TryPlaceKitTower("test_tower", new Vector3(20f, 0f, 0f)));
                Assert.IsTrue(service.TryPlaceKitTower("test_tower", new Vector3(0f, 0f, 0f)));

                SelectSlot(service, 0);
                Assert.IsTrue(service.TryApplyUpgradeFromShop());
                CollectionAssert.AreEqual(new[] { 0, 1 }, service.BuiltTowerUpgradeLevels, "the tower on slot 0 is built entry 1");

                SelectSlot(service, 2);
                Assert.IsTrue(service.TryApplyUpgradeFromShop());
                Assert.IsTrue(service.TryApplyUpgradeFromShop());
                CollectionAssert.AreEqual(new[] { 2, 1 }, service.BuiltTowerUpgradeLevels, "the tower on slot 2 is built entry 0");
                CollectionAssert.AreEqual(new[] { 2, 1 }, save.Run.BuiltTowerUpgradeLevels, "the run save holds the same levels");
            }
            finally
            {
                foreach (var runtimeTower in (IList)typeof(TowerService).GetField("_runtimeTowers", Private).GetValue(serviceObject.GetComponent<TowerService>()))
                {
                    if (runtimeTower is TowerRuntimeController controller && controller != null)
                    {
                        Object.DestroyImmediate(controller.gameObject);
                    }
                }

                foreach (var item in created)
                {
                    if (item != null)
                    {
                        Object.DestroyImmediate(item);
                    }
                }
            }
        }

        private static TowerData Tower(string id, int levels, List<Object> created)
        {
            var tower = ScriptableObject.CreateInstance<TowerData>();
            created.Add(tower);
            var upgradeLevels = new TowerLevelData[levels];

            for (var index = 0; index < levels; index++)
            {
                upgradeLevels[index] = ScriptableObject.CreateInstance<TowerLevelData>();
                created.Add(upgradeLevels[index]);
            }

            SetField(tower, "_towerId", id);
            SetField(tower, "_upgradeLevels", upgradeLevels);
            return tower;
        }

        private static void AddSlots(TowerService service, Transform parent, params float[] xs)
        {
            var slotType = typeof(TowerService).GetNestedType("TowerSlotRuntime", BindingFlags.NonPublic);
            var slots = (IList)typeof(TowerService).GetField("_runtimeSlots", Private).GetValue(service);

            foreach (var x in xs)
            {
                var slot = new GameObject("Slot").transform;
                slot.SetParent(parent, false);
                slot.position = new Vector3(x, 0f, 0f);
                slots.Add(Activator.CreateInstance(slotType, slot, null, 1f, TowerSlotTrait.Standard));
            }
        }

        // P1's build cursor (TowerService.Seats, E6) holds the selected slot since 0.3.1.
        private static void SelectSlot(TowerService service, int slot)
        {
            var cursor = ((System.Array)typeof(TowerService).GetField("_cursors", Private).GetValue(service)).GetValue(0);
            cursor.GetType().GetField("SlotIndex").SetValue(cursor, slot);
        }

        private static void SetField(object target, string name, object value)
        {
            target.GetType().GetField(name, Private).SetValue(target, value);
        }

        // Keeps the run save in memory, so the test never touches a profile on disk.
        internal sealed class FakeSaveManager : ScriptableObject, ISaveManager
        {
            public RunSaveData Run = new RunSaveData();

            public event Action<string, string> SaveFailed { add { } remove { } }

            public event Action<string, string> LoadFailed { add { } remove { } }

            public RunSaveData LoadRunSaveData() => Run;

            public void SaveRunSaveData(RunSaveData saveData) => Run = saveData;

            public void ResetRunSaveDataToBootstrap() => Run = new RunSaveData();

            public void ClearRunSaveData() => Run = new RunSaveData();

            public SettingsSaveData LoadSettingsSaveData(SettingsSaveData defaults) => defaults;

            public void SaveSettingsSaveData(SettingsSaveData saveData) { }

            public MetaProgressionSaveData Meta;

            public MetaProgressionSaveData LoadMetaProgressionSaveData(MetaProgressionSaveData defaults) => Meta ?? defaults;

            public void SaveMetaProgressionSaveData(MetaProgressionSaveData saveData) { }

            public StatisticsSaveData LoadStatisticsSaveData(StatisticsSaveData defaults) => defaults;

            public void SaveStatisticsSaveData(StatisticsSaveData saveData) { }

            public RunHistorySaveData LoadRunHistorySaveData() => null;

            public void SaveRunHistorySaveData(RunHistorySaveData saveData) { }
        }
    }
}
