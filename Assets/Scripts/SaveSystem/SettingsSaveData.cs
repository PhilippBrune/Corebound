using System;
using UnityEngine;

namespace Heartforge.SaveSystem
{
    [Serializable]
    public sealed class SettingsSaveData
    {
        [SerializeField] private int _saveFormatVersion = 1;
        [SerializeField] private float _musicVolume = 0.8f;
        [SerializeField] private float _sfxVolume = 0.85f;
        [SerializeField] private float _uiVolume = 0.9f;
        [SerializeField] private int _qualityPresetIndex = 1;
        [SerializeField] private int _resolutionPresetIndex = 2;
        [SerializeField] private int _fullscreenModeIndex = 1;
        [SerializeField] private bool _vSyncEnabled = true;
        [SerializeField] private float _screenShakeIntensity = 0.5f;
        [SerializeField] private float _effectsIntensity = 0.75f;
        [SerializeField] private float _hudScale = 1f;

        // Run timer / XP bar visibility. Default false - see SettingsOptionKey.ShowRunTimer.
        [SerializeField] private bool _showRunTimer;
        [SerializeField] private float _controllerAimAssistStrength = 0.65f;
        [SerializeField] private int _controlProfileIndex;
        [SerializeField] private int _languageIndex;
        [SerializeField] private int _inputDeviceIndex;

        // Core alerts (CORE_PROTECTION_FEEL P1-1). True by default - a settings file written before
        // the field existed loads it as true too, since JsonUtility keeps the initialiser.
        [SerializeField] private bool _showCoreAlerts = true;

        // Playtest 2026-11-17 (Q6, Q10). Initialisers keep older settings files at the defaults.
        [SerializeField] private bool _showLowHealthWarning = true;
        [SerializeField] private float _hitStopIntensity = 1f;

        // Playtest 2026-11-17 (Q34): the chosen size itself, from the monitor's list; 0 x 0 is the
        // monitor's native size and follows a monitor change. Replaces _resolutionPresetIndex,
        // which stays only so old files still load.
        [SerializeField] private int _resolutionWidth;
        [SerializeField] private int _resolutionHeight;

        // Playtest 2026-11-18 (Q10, Q23). Initialisers keep older settings files at the defaults.
        [SerializeField] private bool _showScreenHints = true;
        [SerializeField] private float _brightness = 1f;

        public int SaveFormatVersion => _saveFormatVersion;

        public float MusicVolume => _musicVolume;

        public float SfxVolume => _sfxVolume;

        public float UiVolume => _uiVolume;

        public int QualityPresetIndex => _qualityPresetIndex;

        public int ResolutionPresetIndex => _resolutionPresetIndex;

        public int FullscreenModeIndex => _fullscreenModeIndex;

        public bool VSyncEnabled => _vSyncEnabled;

        public float ScreenShakeIntensity => _screenShakeIntensity;

        public float EffectsIntensity => _effectsIntensity;

        public float HudScale => _hudScale;

        public bool ShowRunTimer => _showRunTimer;

        public float ControllerAimAssistStrength => _controllerAimAssistStrength;

        public int ControlProfileIndex => _controlProfileIndex;

        // 0 = English, 1 = German. Index rather than a bool so a third language needs no
        // save-format change.
        public int LanguageIndex => _languageIndex;

        // 0 = automatic, 1 = controller, 2 = mouse and keyboard (spec review A12).
        public int InputDeviceIndex => _inputDeviceIndex;

        public bool ShowCoreAlerts => _showCoreAlerts;

        public bool ShowLowHealthWarning => _showLowHealthWarning;

        public float HitStopIntensity => _hitStopIntensity;

        public int ResolutionWidth => _resolutionWidth;

        public int ResolutionHeight => _resolutionHeight;

        public bool ShowScreenHints => _showScreenHints;

        public float Brightness => _brightness;

        public void SetShowScreenHints(bool value)
        {
            _showScreenHints = value;
        }

        public void SetBrightness(float value)
        {
            _brightness = Mathf.Clamp(Mathf.Round(value * 10f) / 10f, 0.5f, 1.5f);
        }

        public void SetResolution(int width, int height)
        {
            _resolutionWidth = Mathf.Max(0, width);
            _resolutionHeight = Mathf.Max(0, height);
        }

        public void SetShowLowHealthWarning(bool value)
        {
            _showLowHealthWarning = value;
        }

        public void SetHitStopIntensity(float value)
        {
            _hitStopIntensity = Mathf.Clamp01(value);
        }

        public void SetInputDeviceIndex(int value)
        {
            _inputDeviceIndex = Mathf.Clamp(value, 0, 2);
        }

        public void SetShowCoreAlerts(bool value)
        {
            _showCoreAlerts = value;
        }

        // Every field. Apply saves a clone of the edited copy, so a field missing here is a setting
        // that silently reverts: _showRunTimer and _inputDeviceIndex were missing until 2026-10-12,
        // which made "Show Run Timer" and "Input Device" impossible to keep.
        public SettingsSaveData Clone()
        {
            return new SettingsSaveData
            {
                _saveFormatVersion = _saveFormatVersion,
                _musicVolume = _musicVolume,
                _sfxVolume = _sfxVolume,
                _uiVolume = _uiVolume,
                _qualityPresetIndex = _qualityPresetIndex,
                _resolutionPresetIndex = _resolutionPresetIndex,
                _fullscreenModeIndex = _fullscreenModeIndex,
                _vSyncEnabled = _vSyncEnabled,
                _screenShakeIntensity = _screenShakeIntensity,
                _effectsIntensity = _effectsIntensity,
                _hudScale = _hudScale,
                _showRunTimer = _showRunTimer,
                _controllerAimAssistStrength = _controllerAimAssistStrength,
                _controlProfileIndex = _controlProfileIndex,
                _languageIndex = _languageIndex,
                _inputDeviceIndex = _inputDeviceIndex,
                _showCoreAlerts = _showCoreAlerts,
                _showLowHealthWarning = _showLowHealthWarning,
                _hitStopIntensity = _hitStopIntensity,
                _resolutionWidth = _resolutionWidth,
                _resolutionHeight = _resolutionHeight,
                _showScreenHints = _showScreenHints,
                _brightness = _brightness
            };
        }

        public void SetMusicVolume(float value)
        {
            _musicVolume = Mathf.Clamp01(value);
        }

        public void SetSfxVolume(float value)
        {
            _sfxVolume = Mathf.Clamp01(value);
        }

        public void SetUiVolume(float value)
        {
            _uiVolume = Mathf.Clamp01(value);
        }

        public void SetQualityPresetIndex(int value)
        {
            _qualityPresetIndex = Mathf.Max(0, value);
        }

        public void SetResolutionPresetIndex(int value)
        {
            _resolutionPresetIndex = Mathf.Max(0, value);
        }

        // 0 Windowed, 1 Borderless Fullscreen, 2 Exclusive Fullscreen, 3 Frameless Window
        // (appended 2026-10-12; see WindowModeController).
        public void SetFullscreenModeIndex(int value)
        {
            _fullscreenModeIndex = Mathf.Clamp(value, 0, 3);
        }

        public void SetVSyncEnabled(bool value)
        {
            _vSyncEnabled = value;
        }

        public void SetScreenShakeIntensity(float value)
        {
            _screenShakeIntensity = Mathf.Clamp01(value);
        }

        public void SetEffectsIntensity(float value)
        {
            _effectsIntensity = Mathf.Clamp01(value);
        }

        public void SetShowRunTimer(bool value)
        {
            _showRunTimer = value;
        }

        public void SetHudScale(float value)
        {
            _hudScale = Mathf.Clamp(value, 0.8f, 1.4f);
        }

        public void SetControllerAimAssistStrength(float value)
        {
            _controllerAimAssistStrength = Mathf.Clamp01(value);
        }

        public void SetLanguageIndex(int value)
        {
            _languageIndex = Mathf.Max(0, value);
        }

        public void SetControlProfileIndex(int value)
        {
            _controlProfileIndex = Mathf.Max(0, value);
        }
    }
}