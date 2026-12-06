using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Heartforge.Settings
{
    // Playtest 2026-11-18 (Q12, Q23): borderless fullscreen looked dark on a display in Windows HDR
    // mode, because the game sent an SDR picture and Windows drew it at its "SDR content brightness".
    // The player now outputs HDR when the display is in HDR mode (Player Settings: Use HDR Display
    // Output), tonemapped to the paper white Windows reports; Brightness (50-150 %) scales that
    // paper white in HDR and is an exposure step in SDR. One global volume, created at start, outlives
    // scene loads; every camera renders post-processing for it.
    public sealed class DisplayOutput : MonoBehaviour
    {
        private const float VolumePriority = 100f;

        private static DisplayOutput s_instance;
        private static float s_brightness = 1f;

        private VolumeProfile _profile;
        private ColorAdjustments _adjustments;
        private Tonemapping _tonemapping;
        private bool _hdrShown;
        private float _paperWhite;
        private float _nextWhiteCheck;
        private const float WhiteCheckSeconds = 2f;
        private const float MinPaperWhite = 200f;

        public static bool IsHdrActive => HDROutputSettings.main != null && HDROutputSettings.main.active;

        public static void SetBrightness(float brightness)
        {
            s_brightness = Mathf.Clamp(brightness, 0.5f, 1.5f);
            EnsureInstance().Apply();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateAtStart()
        {
            EnsureInstance();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, _) => EnablePostProcessing();
            EnablePostProcessing();
        }

        // Set here rather than in the scene files, so every camera of every scene gets it - the
        // volume does nothing on a camera that skips post-processing.
        private static void EnablePostProcessing()
        {
            foreach (var camera in Camera.allCameras)
            {
                var data = camera.GetUniversalAdditionalCameraData();

                if (data != null)
                {
                    data.renderPostProcessing = true;
                }
            }
        }

        private static DisplayOutput EnsureInstance()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var root = new GameObject("DisplayOutput");
            DontDestroyOnLoad(root);
            s_instance = root.AddComponent<DisplayOutput>();
            s_instance.Build();
            return s_instance;
        }

        private void Build()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.hideFlags = HideFlags.DontSave;
            _adjustments = _profile.Add<ColorAdjustments>(true);
            _tonemapping = _profile.Add<Tonemapping>(true);
            _tonemapping.mode.Override(TonemappingMode.Neutral);
            _tonemapping.detectPaperWhite.Override(true);
            _tonemapping.detectBrightnessLimits.Override(true);

            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = VolumePriority;
            volume.sharedProfile = _profile;
        }

        // HDR can come and go while the game runs (Windows' HDR switch, another monitor), and the
        // SDR brightness slider can move; both are checked every two seconds at most.
        private void Update()
        {
            if (_hdrShown != IsHdrActive)
            {
                Apply();
                return;
            }

            if (_hdrShown && Time.unscaledTime >= _nextWhiteCheck)
            {
                _nextWhiteCheck = Time.unscaledTime + WhiteCheckSeconds;

                if (WindowsSdrWhite.TryGetNits(out var nits) && Mathf.Abs(nits - _paperWhite) > 1f)
                {
                    Apply();
                }
            }
        }

        private void Apply()
        {
            _hdrShown = IsHdrActive;

            // SDR keeps the picture as it was drawn; only HDR output needs the tonemapper.
            _tonemapping.active = _hdrShown;

            if (!_hdrShown)
            {
                _paperWhite = 0f;
                _adjustments.postExposure.Override(Mathf.Log(s_brightness, 2f));
                _tonemapping.detectPaperWhite.Override(true);
                return;
            }

            // Playtest 0.2.10 (owner 2026-11-30: still dark with Windows HDR on). URP draws the whole
            // HDR frame - the overlay canvases too - at the tonemapper's paper white, while an exposure
            // step reaches only the camera: the menus stayed at Windows' SDR white whatever Brightness
            // said. In HDR, Brightness now scales the paper white itself (Windows' SDR white x 50-150 %).
            var windowsWhite = WindowsSdrWhite.TryGetNits(out var nits) ? nits : 0f;
            _paperWhite = windowsWhite;
            var baseWhite = windowsWhite > 0f ? windowsWhite : Mathf.Max(HDROutputSettings.main.paperWhiteNits, MinPaperWhite);
            var paperWhite = baseWhite * s_brightness;
            _adjustments.postExposure.Override(0f);
            _tonemapping.detectPaperWhite.Override(false);
            _tonemapping.paperWhite.Override(paperWhite);
            Debug.Log("[Display] HDR output, paper white " + paperWhite.ToString("0") + " nits ("
                + (windowsWhite > 0f ? "Windows " : "Unity ") + baseWhite.ToString("0") + " x " + s_brightness.ToString("0.00") + ")");
        }

        private void OnDestroy()
        {
            if (_profile != null)
            {
                Destroy(_profile);
            }

            if (s_instance == this)
            {
                s_instance = null;
            }
        }
    }
}
