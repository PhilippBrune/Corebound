using System;
using System.Linq;
using System.Reflection;
using Heartforge.SaveSystem;
using Heartforge.Settings;
using Heartforge.UI;
using Heartforge.UI.MainMenu;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Heartforge.Editor.Tests
{
    // 0.4.4 G13-G15: one menu size for every profile, the settings follow the profile, the tutorial row
    // stays out of the pause menu, and a stat's share reads as part of its total.
    public sealed class MainMenuProfileTests
    {
        private const string FlowPath = "Assets/ScriptableObjects/UI/MainMenu/MainMenuFlow_Default.asset";
        private const string DefinitionPath = "Assets/ScriptableObjects/Settings/SettingsDefinition_Default.asset";

        private sealed class SettingsOnlySave : ScriptableObject, ISaveManager
        {
            public SettingsSaveData Settings;
            public int Writes;

            public event Action<string, string> SaveFailed { add { } remove { } }

            public event Action<string, string> LoadFailed { add { } remove { } }

            public RunSaveData LoadRunSaveData() => new RunSaveData();

            public void SaveRunSaveData(RunSaveData saveData) => Writes++;

            public void ResetRunSaveDataToBootstrap() => Writes++;

            public void ClearRunSaveData() => Writes++;

            public SettingsSaveData LoadSettingsSaveData(SettingsSaveData defaults) => Settings;

            public void SaveSettingsSaveData(SettingsSaveData saveData) => Writes++;

            public MetaProgressionSaveData LoadMetaProgressionSaveData(MetaProgressionSaveData defaults) => defaults;

            public void SaveMetaProgressionSaveData(MetaProgressionSaveData saveData) => Writes++;

            public StatisticsSaveData LoadStatisticsSaveData(StatisticsSaveData defaults) => defaults;

            public void SaveStatisticsSaveData(StatisticsSaveData saveData) => Writes++;

            public RunHistorySaveData LoadRunHistorySaveData() => null;

            public void SaveRunHistorySaveData(RunHistorySaveData saveData) => Writes++;
        }

        private GameObject _host;
        private SettingsOnlySave _save;
        private SettingsManager _manager;
        private bool _wasGerman;

        [SetUp]
        public void SetUp()
        {
            _wasGerman = LocalizationService.IsGerman;
            _save = ScriptableObject.CreateInstance<SettingsOnlySave>();
            _save.Settings = new SettingsSaveData();
            _host = new GameObject("MainMenuProfileTests");
            _manager = _host.AddComponent<SettingsManager>();
            Set("_saveManagerSource", _save);
            Set("_definitionData", AssetDatabase.LoadAssetAtPath<SettingsDefinitionData>(DefinitionPath));
        }

        [TearDown]
        public void TearDown()
        {
            LocalizationService.IsGerman = _wasGerman;
            Object.DestroyImmediate(_host);
            Object.DestroyImmediate(_save);
        }

        private void Set(string field, Object value)
        {
            typeof(SettingsManager).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_manager, value);
        }

        [Test]
        public void MenuScale_FitsTheTallestMenu_OnEveryScreen()
        {
            var all = AssetDatabase.LoadAssetAtPath<MainMenuFlowData>(FlowPath).Entries;
            var withoutContinue = all.Where(entry => entry.Route != MainMenuRoute.Continue).ToArray();
            Assert.IsFalse(all.Any(entry => entry == null || entry.Route == MainMenuRoute.Tutorial), "the Tutorial row is gone");
            Assert.AreEqual(2, MainMenuController.CountPrimary(all));
            Assert.AreEqual(1, MainMenuController.CountPrimary(withoutContinue));
            Assert.Less(MainMenuCanvasPresenter.ColumnHeight(withoutContinue), MainMenuCanvasPresenter.ColumnHeight(all));

            // 16:9 and 1280 x 720 are 1080 canvas units high.
            Assert.AreEqual(1f, MainMenuCanvasPresenter.ColumnScale(1080f, all), 1e-4f);

            // 3440 x 1440 and 2560 x 1080 with the scaler's match of 0.5: about 932 and 935 units.
            foreach (var height in new[] { 1440f / Mathf.Sqrt(3440f / 1920f * (1440f / 1080f)), 1080f / Mathf.Sqrt(2560f / 1920f) })
            {
                var scale = MainMenuCanvasPresenter.ColumnScale(height, all);
                Assert.Less(scale, 1f);
                Assert.Greater(scale, 0.75f);
                Assert.LessOrEqual(scale * MainMenuCanvasPresenter.ColumnHeight(all), height - 400f + 0.01f, "logo above and glyph bar below stay free");
            }
        }

        [Test]
        public void ProfileSwitch_ReadsTheNewSettings_AndWritesNothing()
        {
            _save.Settings.SetMusicVolume(0.2f);
            _manager.LoadActiveProfile();
            Assert.AreEqual(0.2f, _manager.RuntimeSettings.MusicVolume, 1e-4f);

            var other = new SettingsSaveData();
            other.SetMusicVolume(0.7f);
            other.SetLanguageIndex(1);
            _save.Settings = other;
            _manager.LoadActiveProfile();

            Assert.AreEqual(0.7f, _manager.RuntimeSettings.MusicVolume, 1e-4f);
            Assert.AreEqual(1, _manager.CreateWorkingCopy().LanguageIndex, "the Settings screen edits the new profile's values");
            Assert.AreEqual(0, _save.Writes);
        }

        [Test]
        public void SameWindow_OnlyWhenModeAndSizeAgree()
        {
            var a = new SettingsSaveData();
            var b = new SettingsSaveData();
            a.SetFullscreenModeIndex(WindowModeController.Windowed);
            b.SetFullscreenModeIndex(WindowModeController.Windowed);
            a.SetResolution(1280, 720);
            b.SetResolution(1280, 720);
            Assert.IsTrue(SettingsManager.SameWindow(a, b));
            b.SetResolution(1600, 900);
            Assert.IsFalse(SettingsManager.SameWindow(a, b));
            a.SetFullscreenModeIndex(WindowModeController.BorderlessFullscreen);
            Assert.IsFalse(SettingsManager.SameWindow(a, b));
            b.SetFullscreenModeIndex(WindowModeController.BorderlessFullscreen);
            Assert.IsTrue(SettingsManager.SameWindow(a, b), "borderless covers the monitor at any chosen size");
        }

        [Test]
        public void TutorialRow_ShowsOnlyWhereItCanStart()
        {
            _manager.LoadActiveProfile();
            var screen = _host.AddComponent<SettingsRouteTargetController>();
            screen.Bind(_manager);
            screen.Open();
            screen.SelectTab(screen.TabNames.Count - 1);
            Assert.IsFalse(screen.Rows.Any(row => row.Kind == SettingsOptionKind.Action), "the pause menu has no tutorial row");
            screen.Close();

            screen.PlayTutorial = () => { };
            screen.Open();
            Assert.AreEqual(SettingsOptionKind.Action, screen.Rows[screen.Rows.Count - 1].Kind);
            screen.TrySelectOption(screen.Rows.Count - 1);
            Assert.IsTrue(screen.ActionFocused);
            Assert.IsEmpty(screen.SelectedDefault);
            Assert.IsFalse(screen.TryAdjustSelected(1));
        }

        [Test]
        public void StatShare_IsRoundedLikeTheTotal_AndReadsAsPartOfIt()
        {
            LocalizationService.IsGerman = false;
            const string open = "<color=#69DB80>";
            Assert.AreEqual("Crit chance 17.5 %" + open + " (incl. +17.5 from progression)</color>", WeaponStatText.Crit(0.175f, 0.175f, true));
            Assert.AreEqual("Crit chance 17.5 %" + open + " (+17.5)</color>", WeaponStatText.Crit(0.175f, 0.175f, false));
            Assert.AreEqual("Crit chance 5 %", WeaponStatText.Crit(0.05f, 0f, true));
            Assert.AreEqual("0.85 s" + open + " (−0.15)</color>", WeaponStatText.WithShare(0.85f, -0.15f, 0.01f, "0.00", " s"));
            Assert.AreEqual("4.0", WeaponStatText.WithShare(4f, 0.04f, 0.1f, "0.0"), "a share below the step is not shown");

            LocalizationService.IsGerman = true;
            Assert.AreEqual("Kritchance 17,5 %" + open + " (davon +17,5 aus Fortschritt)</color>", WeaponStatText.Crit(0.175f, 0.175f, true));
        }
    }
}
