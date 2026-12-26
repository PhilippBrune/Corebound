using System;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.Settings
{
    public sealed class SettingsManager : MonoBehaviour
    {
        // The fallback when the monitor reports no list (some Editor and remote setups).
        private static readonly ResolutionPreset[] ResolutionPresets =
        {
            new ResolutionPreset(1280, 720),
            new ResolutionPreset(1600, 900),
            new ResolutionPreset(1920, 1080)
        };

        // Playtest 2026-11-17 (Q34, Q7): the monitor's own sizes (720 high and up), smallest first;
        // the default is the native size. Wider than 2.4:1 the picture is held to a centred area
        // (MaxAspect): HUD and arena were laid out for 16:9-21:9, and on 32:9 the corners of the
        // screen are out of sight. 2.4 rather than 21/9 (2.33): "21:9" monitors are 2.37-2.4 wide
        // (3440 x 1440 is 2.39), and a 21/9 cap left desktop strips beside them (playtest 2026-12-09, A6).
        private const float MaxAspect = 2.4f;
        private const int MinListedHeight = 720;
        private static Vector2Int[] _monitorSizes;

        public static Vector2Int NativeSize => Display.main != null && Display.main.systemWidth > 0
            ? new Vector2Int(Display.main.systemWidth, Display.main.systemHeight)
            : new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);

        public static Vector2Int[] MonitorSizes
        {
            get
            {
                if (_monitorSizes != null)
                {
                    return _monitorSizes;
                }

                var sizes = new System.Collections.Generic.List<Vector2Int>();

                foreach (var resolution in Screen.resolutions)
                {
                    var size = new Vector2Int(resolution.width, resolution.height);

                    if (size.y >= MinListedHeight && !sizes.Contains(size))
                    {
                        sizes.Add(size);
                    }
                }

                if (!sizes.Contains(NativeSize))
                {
                    sizes.Add(NativeSize);
                }

                if (sizes.Count < 2)
                {
                    foreach (var preset in ResolutionPresets)
                    {
                        var size = new Vector2Int(preset.Width, preset.Height);

                        if (!sizes.Contains(size))
                        {
                            sizes.Add(size);
                        }
                    }
                }

                sizes.Sort((a, b) => (a.x * a.y).CompareTo(b.x * b.y));
                _monitorSizes = sizes.ToArray();
                return _monitorSizes;
            }
        }

        // 0 x 0 (the default) is native.
        public static Vector2Int ResolveChosenSize(SettingsSaveData settings)
        {
            return settings == null || settings.ResolutionWidth <= 0 || settings.ResolutionHeight <= 0
                ? NativeSize
                : new Vector2Int(settings.ResolutionWidth, settings.ResolutionHeight);
        }

        // What is actually rendered: no wider than MaxAspect.
        public static Vector2Int ClampToMaxAspect(Vector2Int size)
        {
            var maxWidth = Mathf.RoundToInt(size.y * MaxAspect);
            return size.x > maxWidth ? new Vector2Int(maxWidth, size.y) : size;
        }

        private static void StepResolution(SettingsSaveData candidate, int direction)
        {
            var sizes = MonitorSizes;
            var current = System.Array.IndexOf(sizes, ResolveChosenSize(candidate));
            var next = current < 0 ? sizes.Length - 1 : (current + direction + sizes.Length) % sizes.Length;
            var size = sizes[next];
            candidate.SetResolution(size == NativeSize ? 0 : size.x, size == NativeSize ? 0 : size.y);
        }

        // D-3 (playtest 2026-12-09, owner decision D6): the three presets the screen offers are the
        // three Unity quality levels 0-2 (Low, Medium, High in QualitySettings.asset). Low halves
        // mip-mapped textures there; the rest is here - VFX density and High's bloom.
        public const int HighQualityLevel = 2;
        private static readonly float[] VfxDensityByLevel = { 0.4f, 0.7f, 1f };

        // The preset last applied (preview or saved), 0 Low, 1 Medium, 2 High.
        public static int QualityLevel { get; private set; } = 1;

        // The share of cosmetic combat VFX that is drawn (CombatVfxSpawner), on top of Effects Intensity.
        public static float VfxDensity => VfxDensityFor(QualityLevel);

        public static float VfxDensityFor(int qualityLevel)
        {
            return VfxDensityByLevel[Mathf.Clamp(qualityLevel, 0, VfxDensityByLevel.Length - 1)];
        }

        public static string DescribeSize(Vector2Int size)
        {
            return size.x + " × " + size.y + (size == NativeSize ? Heartforge.UI.LocalizationService.Resolve("  (native)", "  (nativ)") : string.Empty);
        }

        [SerializeField] private SettingsDefinitionData _definitionData;
        [SerializeField] private UnityEngine.Object _saveManagerSource;

        private SettingsSaveData _savedSettings;
        private SettingsSaveData _runtimeSettings;

        // A12 (playtest 2026-12-09): Show Hints Again waits for Apply like every other entry; Cancel
        // drops it, and opening the screen starts without it.
        private bool _resetHintsPending;

        public event Action SettingsApplied;

        public SettingsDefinitionData DefinitionData => _definitionData;

        public SettingsSaveData RuntimeSettings => _runtimeSettings;

        private ISaveManager SaveManager => SaveManagerResolver.Resolve(_saveManagerSource);

        private void Awake()
        {
            EnsureLoaded();
        }

        // Start, not Awake: the save manager subscribes in its Awake and drops the old profile's cache
        // first; asked before it, it would hand the old settings back.
        private void Start()
        {
            ProfileSelection.ActiveProfileChanged += OnActiveProfileChanged;
        }

        private void OnDestroy()
        {
            ProfileSelection.ActiveProfileChanged -= OnActiveProfileChanged;
        }

        // 0.4.4 G13: the settings belong to the profile. Until now the first profile's stayed active after a
        // switch, and Apply wrote them into the next one.
        private void OnActiveProfileChanged()
        {
            var previous = _runtimeSettings;
            LoadActiveProfile();
            var sameWindow = SameWindow(previous, _runtimeSettings);
            ApplyRuntimeSettings(_runtimeSettings, !sameWindow);
            Debug.Log("[Settings] reloaded for profile " + ProfileSelection.ActiveIndex + " window=" + (sameWindow ? "kept" : "applied"));
            SettingsApplied?.Invoke();
        }

        // Only reads: a switch writes no profile's file.
        public void LoadActiveProfile()
        {
            var defaults = _definitionData != null ? _definitionData.CreateDefaultSaveData() : new SettingsSaveData();
            _savedSettings = SaveManager != null ? SaveManager.LoadSettingsSaveData(defaults) : defaults;
            _runtimeSettings = _savedSettings.Clone();
            _resetHintsPending = false;
        }

        // True when both ask for the same window. Borderless always covers the monitor, whatever the size says.
        public static bool SameWindow(SettingsSaveData a, SettingsSaveData b)
        {
            return a != null && b != null && a.FullscreenModeIndex == b.FullscreenModeIndex
                && (a.FullscreenModeIndex == WindowModeController.BorderlessFullscreen || ResolveChosenSize(a) == ResolveChosenSize(b));
        }

        public SettingsSaveData CreateWorkingCopy()
        {
            EnsureLoaded();
            _resetHintsPending = false;
            return _savedSettings.Clone();
        }

        public void ApplyPreview(SettingsSaveData candidate)
        {
            EnsureLoaded();

            if (candidate == null)
            {
                return;
            }

            _runtimeSettings = candidate.Clone();
            ApplyRuntimeSettings(_runtimeSettings);
            SettingsApplied?.Invoke();
        }

        public void Commit(SettingsSaveData candidate)
        {
            EnsureLoaded();

            if (candidate == null)
            {
                return;
            }

            _savedSettings = candidate.Clone();
            _runtimeSettings = _savedSettings.Clone();
            ApplyRuntimeSettings(_runtimeSettings);

            if (_resetHintsPending)
            {
                _resetHintsPending = false;
                Heartforge.UI.ScreenHints.ResetAll();
            }

            if (SaveManager != null)
            {
                SaveManager.SaveSettingsSaveData(_savedSettings);
            }

            SettingsApplied?.Invoke();
        }

        public void RevertToSaved()
        {
            EnsureLoaded();
            ApplyPreview(_savedSettings);
        }

        public void AdjustValue(SettingsSaveData candidate, SettingsDefinitionData.OptionDefinition optionDefinition, int direction)
        {
            if (candidate == null || direction == 0)
            {
                return;
            }

            switch (optionDefinition.Key)
            {
                case SettingsOptionKey.MusicVolume:
                    candidate.SetMusicVolume(candidate.MusicVolume + optionDefinition.StepValue * direction);
                    return;
                case SettingsOptionKey.SfxVolume:
                    candidate.SetSfxVolume(candidate.SfxVolume + optionDefinition.StepValue * direction);
                    return;
                case SettingsOptionKey.UiVolume:
                    candidate.SetUiVolume(candidate.UiVolume + optionDefinition.StepValue * direction);
                    return;
                case SettingsOptionKey.QualityPreset:
                    candidate.SetQualityPresetIndex(AdjustChoice(candidate.QualityPresetIndex, optionDefinition, direction));
                    return;
                case SettingsOptionKey.ResolutionPreset:
                    StepResolution(candidate, direction);
                    return;
                case SettingsOptionKey.FullscreenMode:
                    candidate.SetFullscreenModeIndex(AdjustChoice(candidate.FullscreenModeIndex, optionDefinition, direction));
                    return;
                case SettingsOptionKey.VSync:
                    candidate.SetVSyncEnabled(!candidate.VSyncEnabled);
                    return;
                case SettingsOptionKey.ScreenShakeIntensity:
                    candidate.SetScreenShakeIntensity(candidate.ScreenShakeIntensity + optionDefinition.StepValue * direction);
                    return;
                case SettingsOptionKey.EffectsIntensity:
                    candidate.SetEffectsIntensity(candidate.EffectsIntensity + optionDefinition.StepValue * direction);
                    return;
                case SettingsOptionKey.HudScale:
                    candidate.SetHudScale(candidate.HudScale + optionDefinition.StepValue * direction);
                    return;
                case SettingsOptionKey.ShowRunTimer:
                    candidate.SetShowRunTimer(!candidate.ShowRunTimer);
                    return;
                case SettingsOptionKey.ShowCoreAlerts:
                    candidate.SetShowCoreAlerts(!candidate.ShowCoreAlerts);
                    return;
                case SettingsOptionKey.ShowLowHealthWarning:
                    candidate.SetShowLowHealthWarning(!candidate.ShowLowHealthWarning);
                    return;
                case SettingsOptionKey.HitStopIntensity:
                    candidate.SetHitStopIntensity(candidate.HitStopIntensity + optionDefinition.StepValue * direction);
                    return;
                case SettingsOptionKey.ControllerAimAssistStrength:
                    candidate.SetControllerAimAssistStrength(candidate.ControllerAimAssistStrength + optionDefinition.StepValue * direction);
                    return;
                case SettingsOptionKey.ControlProfile:
                    candidate.SetControlProfileIndex(AdjustChoice(candidate.ControlProfileIndex, optionDefinition, direction));
                    return;
                case SettingsOptionKey.Language:
                    candidate.SetLanguageIndex(AdjustChoice(candidate.LanguageIndex, optionDefinition, direction));
                    return;
                case SettingsOptionKey.InputDevice:
                    candidate.SetInputDeviceIndex(AdjustChoice(candidate.InputDeviceIndex, optionDefinition, direction));
                    return;
                case SettingsOptionKey.ShowScreenHints:
                    candidate.SetShowScreenHints(!candidate.ShowScreenHints);
                    return;
                case SettingsOptionKey.ResetScreenHints:
                    _resetHintsPending = !_resetHintsPending;
                    return;
                case SettingsOptionKey.Brightness:
                    candidate.SetBrightness(candidate.Brightness + optionDefinition.StepValue * direction);
                    return;
            }
        }

        // The value behind an option as a number: the value of a range, 1 or 0 for a toggle, the
        // index of a choice. The Settings screen draws its sliders and chips from it.
        public float GetValue(SettingsSaveData candidate, SettingsDefinitionData.OptionDefinition optionDefinition)
        {
            var settings = candidate ?? _savedSettings;

            switch (optionDefinition.Key)
            {
                case SettingsOptionKey.MusicVolume:
                    return settings.MusicVolume;
                case SettingsOptionKey.SfxVolume:
                    return settings.SfxVolume;
                case SettingsOptionKey.UiVolume:
                    return settings.UiVolume;
                case SettingsOptionKey.QualityPreset:
                    return settings.QualityPresetIndex;
                case SettingsOptionKey.ResolutionPreset:
                    return System.Array.IndexOf(MonitorSizes, ResolveChosenSize(settings));
                case SettingsOptionKey.FullscreenMode:
                    return settings.FullscreenModeIndex;
                case SettingsOptionKey.VSync:
                    return settings.VSyncEnabled ? 1f : 0f;
                case SettingsOptionKey.ScreenShakeIntensity:
                    return settings.ScreenShakeIntensity;
                case SettingsOptionKey.EffectsIntensity:
                    return settings.EffectsIntensity;
                case SettingsOptionKey.HudScale:
                    return settings.HudScale;
                case SettingsOptionKey.ShowRunTimer:
                    return settings.ShowRunTimer ? 1f : 0f;
                case SettingsOptionKey.ShowCoreAlerts:
                    return settings.ShowCoreAlerts ? 1f : 0f;
                case SettingsOptionKey.ShowLowHealthWarning:
                    return settings.ShowLowHealthWarning ? 1f : 0f;
                case SettingsOptionKey.HitStopIntensity:
                    return settings.HitStopIntensity;
                case SettingsOptionKey.ControllerAimAssistStrength:
                    return settings.ControllerAimAssistStrength;
                case SettingsOptionKey.InputDevice:
                    return settings.InputDeviceIndex;
                case SettingsOptionKey.ControlProfile:
                    return settings.ControlProfileIndex;
                case SettingsOptionKey.Language:
                    return settings.LanguageIndex;
                case SettingsOptionKey.ShowScreenHints:
                    return settings.ShowScreenHints ? 1f : 0f;
                case SettingsOptionKey.ResetScreenHints:
                    return _resetHintsPending || Heartforge.UI.ScreenHints.SeenCount == 0 ? 1f : 0f;
                case SettingsOptionKey.Brightness:
                    return settings.Brightness;
                default:
                    return 0f;
            }
        }

        public string GetDisplayValue(SettingsSaveData candidate, SettingsDefinitionData.OptionDefinition optionDefinition)
        {
            var settings = candidate ?? _savedSettings;

            switch (optionDefinition.Key)
            {
                case SettingsOptionKey.MusicVolume:
                    return ToPercentLabel(settings.MusicVolume);
                case SettingsOptionKey.SfxVolume:
                    return ToPercentLabel(settings.SfxVolume);
                case SettingsOptionKey.UiVolume:
                    return ToPercentLabel(settings.UiVolume);
                case SettingsOptionKey.QualityPreset:
                    return ResolveChoiceLabel(optionDefinition, settings.QualityPresetIndex);
                case SettingsOptionKey.ResolutionPreset:
                    return DescribeSize(ResolveChosenSize(settings));
                case SettingsOptionKey.FullscreenMode:
                    return ResolveChoiceLabel(optionDefinition, settings.FullscreenModeIndex);
                case SettingsOptionKey.VSync:
                    return SettingsText.OnOff(settings.VSyncEnabled);
                case SettingsOptionKey.ScreenShakeIntensity:
                    return ToPercentLabel(settings.ScreenShakeIntensity);
                case SettingsOptionKey.EffectsIntensity:
                    return ToPercentLabel(settings.EffectsIntensity);
                case SettingsOptionKey.HudScale:
                    return string.Format("{0:0.00}x", settings.HudScale);
                case SettingsOptionKey.ShowRunTimer:
                    return SettingsText.OnOff(settings.ShowRunTimer);
                case SettingsOptionKey.ShowCoreAlerts:
                    return SettingsText.OnOff(settings.ShowCoreAlerts);
                case SettingsOptionKey.ShowLowHealthWarning:
                    return SettingsText.OnOff(settings.ShowLowHealthWarning);
                case SettingsOptionKey.HitStopIntensity:
                    return ToPercentLabel(settings.HitStopIntensity);
                case SettingsOptionKey.ControllerAimAssistStrength:
                    return ToPercentLabel(settings.ControllerAimAssistStrength);
                case SettingsOptionKey.InputDevice:
                    return ResolveChoiceLabel(optionDefinition, settings.InputDeviceIndex);
                case SettingsOptionKey.ControlProfile:
                    return ResolveChoiceLabel(optionDefinition, settings.ControlProfileIndex);
                case SettingsOptionKey.Language:
                    return ResolveChoiceLabel(optionDefinition, settings.LanguageIndex);
                case SettingsOptionKey.ShowScreenHints:
                    return SettingsText.OnOff(settings.ShowScreenHints);
                case SettingsOptionKey.ResetScreenHints:
                    return _resetHintsPending || Heartforge.UI.ScreenHints.SeenCount == 0
                        ? Heartforge.UI.LocalizationService.Resolve("All again", "Alle wieder")
                        : Heartforge.UI.ScreenHints.SeenCount + Heartforge.UI.LocalizationService.Resolve(" seen", " gesehen");
                case SettingsOptionKey.Brightness:
                    return ToPercentLabel(settings.Brightness);
                case SettingsOptionKey.PlayTutorial:
                    return Heartforge.UI.LocalizationService.Resolve("Start", "Starten");
                default:
                    return string.Empty;
            }
        }

        private void EnsureLoaded()
        {
            if (_savedSettings != null)
            {
                return;
            }

            LoadActiveProfile();
            ApplyRuntimeSettings(_runtimeSettings);
        }

        private void ApplyRuntimeSettings(SettingsSaveData settings, bool applyWindow = true)
        {
            if (settings == null)
            {
                return;
            }

            // Applied on preview as well as on commit, so arrowing through the option changes
            // the Settings screen's own labels immediately - the clearest possible confirmation
            // that the setting took effect.
            Heartforge.UI.LocalizationService.IsGerman = settings.LanguageIndex == 1;

            // A12: forcing the device is a setting, not a guess from the last input.
            Heartforge.Input.HeartforgeInputReader.ForcedInputDeviceIndex = settings.InputDeviceIndex;

            QualityLevel = Mathf.Clamp(settings.QualityPresetIndex, 0, HighQualityLevel);
            var unityLevel = Mathf.Clamp(QualityLevel, 0, Mathf.Max(0, QualitySettings.names.Length - 1));

            // Applied on every preview step: only a real change pays for SetQualityLevel's texture reload.
            if (QualitySettings.GetQualityLevel() != unityLevel)
            {
                QualitySettings.SetQualityLevel(unityLevel, true);
            }

            DisplayOutput.SetBloom(QualityLevel == HighQualityLevel);
            QualitySettings.vSyncCount = settings.VSyncEnabled ? 1 : 0;

            // Playtest 0.2.0 ("controller input feels delayed"): one frame queued, not two.
            QualitySettings.maxQueuedFrames = 1;

            // Display Mode: Windowed, Borderless Fullscreen, Exclusive Fullscreen, Frameless Window.
            if (applyWindow)
            {
                var size = ClampToMaxAspect(ResolveChosenSize(settings));
                WindowModeController.Apply(settings.FullscreenModeIndex, size.x, size.y, MonitorSizes);
            }

            DisplayOutput.SetBrightness(settings.Brightness);
        }

        private static int AdjustChoice(int currentIndex, SettingsDefinitionData.OptionDefinition optionDefinition, int direction)
        {
            var choiceCount = optionDefinition.ChoiceLabels != null ? optionDefinition.ChoiceLabels.Length : 0;

            if (choiceCount <= 0)
            {
                return 0;
            }

            var nextIndex = currentIndex + direction;

            if (nextIndex < 0)
            {
                return choiceCount - 1;
            }

            if (nextIndex >= choiceCount)
            {
                return 0;
            }

            return nextIndex;
        }

        private static string ResolveChoiceLabel(SettingsDefinitionData.OptionDefinition optionDefinition, int index)
        {
            return SettingsText.Choice(optionDefinition, index);
        }

        // A range value as the screen shows it: "80%", or "1.00x" for the HUD scale.
        public static string FormatRange(SettingsDefinitionData.OptionDefinition optionDefinition, float value)
        {
            return optionDefinition.Key == SettingsOptionKey.HudScale ? string.Format("{0:0.00}x", value) : ToPercentLabel(value);
        }

        private static string ToPercentLabel(float value)
        {
            return string.Format("{0:0}%", value * 100f);
        }

        private readonly struct ResolutionPreset
        {
            public ResolutionPreset(int width, int height)
            {
                Width = width;
                Height = height;
            }

            public int Width { get; }

            public int Height { get; }
        }
    }
}