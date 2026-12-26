using System;
using System.Collections.Generic;
using Heartforge.UI;
using Heartforge.UI.MainMenu;
using Heartforge.Input;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.Settings
{
    // MAIN_MENU_2026-10-26 P4-1: the options of one tab as rows with a slider, on/off chips or a
    // choice, what the selected one does and its default, and a "reset this tab" row under the
    // list (Down past the last option). Every change previews at once; Apply keeps it, Cancel
    // puts the opening values back.
    public sealed class SettingsRouteTargetController : MonoBehaviour, IMainMenuInteractiveRouteTarget
    {
        private readonly List<OptionRow> _rows = new List<OptionRow>();
        private readonly List<SettingsDefinitionData.OptionDefinition> _options = new List<SettingsDefinitionData.OptionDefinition>();
        private readonly List<string> _tabNames = new List<string>();

        [SerializeField] private SettingsManager _settingsManager;
        [SerializeField] private InputAssistData _inputAssistData;

        private float NavigationThreshold => _inputAssistData != null ? _inputAssistData.MenuNavigateThreshold : InputAssistData.DefaultMenuNavigateThreshold;

        private bool _isOpen;
        private int _selectedOptionIndex;
        private int _tabIndex;
        private SettingsSaveData _openingSnapshot;
        private SettingsSaveData _workingCopy;

        public event Action TargetChanged;

        public bool IsOpen => _isOpen;

        public MainMenuRoute Route => MainMenuRoute.Settings;

        public IReadOnlyList<OptionRow> Rows => _rows;

        public string Title => LocalizationService.Resolve("SETTINGS", "EINSTELLUNGEN");

        public string Summary => LocalizationService.Resolve(
            "Changes show at once. Apply keeps them, Cancel puts everything back.",
            "Änderungen wirken sofort. Übernehmen behält sie, Abbrechen stellt alles zurück.");

        // The main menu starts the guided run with this; the pause menu leaves it empty, which hides the row.
        public Action PlayTutorial { get; set; }

        public bool ActionFocused => _isOpen && TryGetSelectedOption(out var option) && option.OptionKind == SettingsOptionKind.Action;

        // The reset row sits one past the last option.
        public bool ResetFocused => _isOpen && _selectedOptionIndex == _options.Count;

        public string SelectedTitle => ResetFocused
            ? LocalizationService.Resolve("Reset this tab", "Tab zurücksetzen")
            : TryGetSelectedOption(out var option) ? SettingsText.Label(option) : string.Empty;

        public string SelectedDescription => ResetFocused
            ? LocalizationService.Resolve("Sets every option on this tab back to its default. Apply keeps it, Cancel undoes it.",
                "Setzt jede Option dieses Tabs auf ihren Standard. Übernehmen behält es, Abbrechen nimmt es zurück.")
            : TryGetSelectedOption(out var option) ? WithDetail(SettingsText.Description(option), SettingsText.ValueDetail(option.Key, _settingsManager.GetValue(_workingCopy, option))) : string.Empty;

        // The selected option and the value being previewed, for the detail well's sample.
        public bool TryGetSelectedValue(out SettingsOptionKey key, out float value)
        {
            SettingsDefinitionData.OptionDefinition option = null;
            var found = !ResetFocused && TryGetSelectedOption(out option);
            key = found ? option.Key : default;
            value = found ? _settingsManager.GetValue(_workingCopy, option) : 0f;
            return found;
        }

        private static string WithDetail(string description, string detail) => detail.Length == 0 ? description : description + "\n\n" + detail;

        public string SelectedDefault => !ResetFocused && !ActionFocused && TryGetSelectedOption(out var option)
            ? LocalizationService.Resolve("Default  ", "Standard  ") + FormatDefault(option)
            : string.Empty;

        // The pause menu hosts this screen in the run scene, where nothing serialized the manager.
        public void Bind(SettingsManager settingsManager)
        {
            _settingsManager = settingsManager;
        }

        public void Open()
        {
            if (_settingsManager == null)
            {
                return;
            }

            _isOpen = true;
            _openingSnapshot = _settingsManager.CreateWorkingCopy();
            _workingCopy = _openingSnapshot.Clone();
            _selectedOptionIndex = 0;
            RebuildRows();
            TargetChanged?.Invoke();
        }

        public void Close()
        {
            _isOpen = false;
            TargetChanged?.Invoke();
        }

        public bool TryHandleNavigation(Vector2 navigationInput)
        {
            if (!_isOpen)
            {
                return false;
            }

            if (Mathf.Abs(navigationInput.y) >= NavigationThreshold && Mathf.Abs(navigationInput.y) >= Mathf.Abs(navigationInput.x))
            {
                MoveSelection(navigationInput.y > 0f ? -1 : 1);
                return true;
            }

            if (Mathf.Abs(navigationInput.x) < NavigationThreshold)
            {
                return false;
            }

            return TryAdjustSelected(navigationInput.x > 0f ? 1 : -1);
        }

        public IReadOnlyList<string> TabNames
        {
            get
            {
                _tabNames.Clear();
                var categories = Categories;

                for (var index = 0; categories != null && index < categories.Length; index++)
                {
                    _tabNames.Add(SettingsText.Tab(categories[index]));
                }

                return _tabNames;
            }
        }

        public int ActiveTabIndex => _tabIndex;

        public int SelectedOptionIndex => _selectedOptionIndex;

        public bool SelectTab(int tabIndex)
        {
            if (!_isOpen || tabIndex == _tabIndex || tabIndex < 0 || tabIndex >= TabNames.Count)
            {
                return false;
            }

            SwitchTab(tabIndex - _tabIndex);
            return true;
        }

        public bool TrySelectOption(int optionIndex)
        {
            if (!_isOpen || optionIndex < 0 || optionIndex > _options.Count || optionIndex == _selectedOptionIndex)
            {
                return false;
            }

            _selectedOptionIndex = optionIndex;
            RebuildRows();
            TargetChanged?.Invoke();
            return true;
        }

        public bool TrySelectReset() => TrySelectOption(_options.Count);

        public bool TryAdjustSelected(int direction)
        {
            if (!_isOpen || !TryGetSelectedOption(out var optionDefinition) || optionDefinition.OptionKind == SettingsOptionKind.Action)
            {
                return false;
            }

            _settingsManager.AdjustValue(_workingCopy, optionDefinition, direction);
            _settingsManager.ApplyPreview(_workingCopy);
            RebuildRows();
            TargetChanged?.Invoke();
            return true;
        }

        // A click on the On or Off chip: only a change when it is not already that.
        public bool TrySetSelectedToggle(bool on)
        {
            return TryGetSelectedOption(out var option) && option.OptionKind == SettingsOptionKind.Toggle
                && (_settingsManager.GetValue(_workingCopy, option) > 0.5f) != on && TryAdjustSelected(1);
        }

        // PLAYTEST_2026-12-17 O7: a click on a slider's bar sets the value under the pointer. It goes through the
        // arrows' AdjustValue, so only the working copy changes and Apply / Cancel decide as before: first down to
        // the minimum (every range setter clamps there), then whole steps up, so an off-grid value such as the aim
        // assist's 65 % lands on the step grid too.
        public bool TrySetSelectedFraction(float fraction)
        {
            if (!_isOpen || !TryGetSelectedOption(out var option) || option.OptionKind != SettingsOptionKind.Range || option.StepValue <= 0f)
            {
                return false;
            }

            var target = BarValueAt(fraction, option.MinValue, option.MaxValue, option.StepValue);

            if (Mathf.Abs(target - _settingsManager.GetValue(_workingCopy, option)) < option.StepValue * 0.01f)
            {
                return false;
            }

            _settingsManager.AdjustValue(_workingCopy, option, -int.MaxValue / 2);
            return TryAdjustSelected(Mathf.RoundToInt((target - option.MinValue) / option.StepValue));
        }

        // A point on the bar (0 = left end, 1 = right end) as a value on the option's step grid, inside its range.
        public static float BarValueAt(float fraction, float min, float max, float step)
        {
            var value = min + Mathf.Round(Mathf.Clamp01(fraction) * (max - min) / step) * step;
            return Mathf.Clamp(value, min, max);
        }

        public bool TryResetTab()
        {
            if (!_isOpen || _workingCopy == null)
            {
                return false;
            }

            foreach (var option in _options)
            {
                SettingsDefinitionData.ApplyDefault(_workingCopy, option);
            }

            _settingsManager.ApplyPreview(_workingCopy);
            RebuildRows();
            TargetChanged?.Invoke();
            return true;
        }

        // Confirm on the reset row resets, on an action row runs it; anywhere else it applies and closes.
        public bool TryHandleConfirm()
        {
            if (!_isOpen || _workingCopy == null)
            {
                return false;
            }

            if (ResetFocused)
            {
                return TryResetTab();
            }

            var startTutorial = ActionFocused;
            TryApply();

            if (startTutorial)
            {
                PlayTutorial?.Invoke();
            }

            return true;
        }

        // The Apply button, whatever row is selected.
        public bool TryApply()
        {
            if (!_isOpen || _workingCopy == null)
            {
                return false;
            }

            _settingsManager.Commit(_workingCopy);
            Close();
            return true;
        }

        public bool TryHandleCancel()
        {
            if (!_isOpen)
            {
                return false;
            }

            _settingsManager.ApplyPreview(_openingSnapshot);
            Close();
            return true;
        }

        // Q / Tab and LB / RB, the same switch as the pause menu and the Progression screen.
        public void SwitchTab(int direction)
        {
            var categories = Categories;

            if (!_isOpen || categories == null || categories.Length == 0)
            {
                return;
            }

            _tabIndex = (_tabIndex + direction + categories.Length) % categories.Length;
            _selectedOptionIndex = 0;
            RebuildRows();
            TargetChanged?.Invoke();
        }

        private SettingsDefinitionData.CategoryDefinition[] Categories =>
            _settingsManager != null && _settingsManager.DefinitionData != null ? _settingsManager.DefinitionData.Categories : null;

        // Down from the last option reaches the reset row, Down from there wraps to the top.
        private void MoveSelection(int direction)
        {
            var count = _options.Count + 1;
            _selectedOptionIndex = ((_selectedOptionIndex + direction) % count + count) % count;
            RebuildRows();
            TargetChanged?.Invoke();
        }

        private void RebuildRows()
        {
            _rows.Clear();
            _options.Clear();
            var categories = Categories;

            if (categories == null || categories.Length == 0)
            {
                return;
            }

            _tabIndex = Mathf.Clamp(_tabIndex, 0, categories.Length - 1);
            var activeOptions = categories[_tabIndex].Options;

            for (var index = 0; activeOptions != null && index < activeOptions.Length; index++)
            {
                var option = activeOptions[index];

                if (option.Key == SettingsOptionKey.PlayTutorial && PlayTutorial == null)
                {
                    continue;
                }

                var value = _settingsManager.GetValue(_workingCopy, option);
                var span = option.MaxValue - option.MinValue;
                _options.Add(option);
                _rows.Add(new OptionRow(
                    SettingsText.Label(option),
                    option.OptionKind,
                    _settingsManager.GetDisplayValue(_workingCopy, option),
                    span > 0f ? Mathf.Clamp01((value - option.MinValue) / span) : 0f,
                    value > 0.5f,
                    _options.Count - 1 == _selectedOptionIndex));
            }

            _selectedOptionIndex = Mathf.Clamp(_selectedOptionIndex, 0, _options.Count);
        }

        private static string FormatDefault(SettingsDefinitionData.OptionDefinition option)
        {
            switch (option.OptionKind)
            {
                case SettingsOptionKind.Toggle:
                    return SettingsText.OnOff(option.DefaultToggleValue);
                case SettingsOptionKind.Choice:
                    return option.Key == SettingsOptionKey.ResolutionPreset
                        ? LocalizationService.Resolve("native", "nativ")
                        : SettingsText.Choice(option, option.DefaultChoiceIndex);
                default:
                    return SettingsManager.FormatRange(option, option.DefaultFloatValue);
            }
        }

        private bool TryGetSelectedOption(out SettingsDefinitionData.OptionDefinition optionDefinition)
        {
            optionDefinition = _selectedOptionIndex >= 0 && _selectedOptionIndex < _options.Count ? _options[_selectedOptionIndex] : null;
            return optionDefinition != null && _settingsManager != null;
        }

        public readonly struct OptionRow
        {
            public OptionRow(string label, SettingsOptionKind kind, string value, float fill, bool isOn, bool isSelected)
            {
                Label = label;
                Kind = kind;
                Value = value;
                Fill = fill;
                IsOn = isOn;
                IsSelected = isSelected;
            }

            public string Label { get; }

            public SettingsOptionKind Kind { get; }

            // "80%", "Borderless Fullscreen", "On".
            public string Value { get; }

            // A range's position between its minimum and maximum, 0 to 1.
            public float Fill { get; }

            public bool IsOn { get; }

            public bool IsSelected { get; }
        }
    }
}
