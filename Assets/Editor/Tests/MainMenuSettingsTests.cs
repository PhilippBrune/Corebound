using Heartforge.SaveSystem;
using Heartforge.Settings;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // MAIN_MENU_2026-10-26 P4-1 (built 2026-11-03): "Reset this tab to defaults" and the German
    // option names, against the shipped settings definition.
    public sealed class MainMenuSettingsTests
    {
        private const string DefinitionPath = "Assets/ScriptableObjects/Settings/SettingsDefinition_Default.asset";

        [Test]
        public void ApplyDefault_ResetsEveryOption_IncludingRunTimerAndInputDevice()
        {
            var definition = AssetDatabase.LoadAssetAtPath<SettingsDefinitionData>(DefinitionPath);
            Assert.IsNotNull(definition);
            var defaults = definition.CreateDefaultSaveData();
            var changed = defaults.Clone();

            // Show Run Timer and Input Device were the two options ApplyDefault skipped.
            changed.SetShowRunTimer(!defaults.ShowRunTimer);
            changed.SetInputDeviceIndex(2);
            changed.SetMusicVolume(0.1f);
            changed.SetLanguageIndex(1);

            foreach (var category in definition.Categories)
            {
                foreach (var option in category.Options)
                {
                    SettingsDefinitionData.ApplyDefault(changed, option);
                }
            }

            Assert.AreEqual(defaults.ShowRunTimer, changed.ShowRunTimer);
            Assert.AreEqual(defaults.InputDeviceIndex, changed.InputDeviceIndex);
            Assert.AreEqual(defaults.MusicVolume, changed.MusicVolume, 0.0001f);
            Assert.AreEqual(defaults.LanguageIndex, changed.LanguageIndex);
        }

        [Test]
        public void EveryOption_HasAGermanLabelAndDescription()
        {
            var definition = AssetDatabase.LoadAssetAtPath<SettingsDefinitionData>(DefinitionPath);
            var wasGerman = Heartforge.UI.LocalizationService.IsGerman;

            try
            {
                Heartforge.UI.LocalizationService.IsGerman = true;

                foreach (var category in definition.Categories)
                {
                    foreach (var option in category.Options)
                    {
                        // VSync is the same word in German.
                        if (option.Key != SettingsOptionKey.VSync)
                        {
                            Assert.AreNotEqual(option.Label, SettingsText.Label(option), option.Key.ToString());
                        }

                        Assert.AreNotEqual(option.Description, SettingsText.Description(option), option.Key.ToString());
                    }
                }
            }
            finally
            {
                Heartforge.UI.LocalizationService.IsGerman = wasGerman;
            }
        }
    }
}
