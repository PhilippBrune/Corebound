using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

namespace Heartforge.Settings
{
    // Playtest 2026-11-18 (Q12, Q23): borderless fullscreen looked dark on a display in Windows HDR
    // mode, because the game sent an SDR picture and Windows drew it at its "SDR content brightness".
    // The player now outputs HDR when the display is in HDR mode (Player Settings: Use HDR Display
    // Output), tonemapped to the paper white Windows reports; Brightness (50-150 %) scales that
    // paper white in HDR and is a full-screen overlay in SDR (D-4). One global volume, created at start, outlives
    // scene loads; every camera renders post-processing for it.
    public sealed class DisplayOutput : MonoBehaviour
    {
        private const float VolumePriority = 100f;

        // D-3 High preset: a subtle glow on the brightest pixels (VFX, lava); the URP default
        // profile already carries Bloom at intensity 0, so "off" is intensity 0 here too.
        private const float BloomIntensity = 0.6f;
        private const float BloomThreshold = 0.9f;
        private const float BloomScatter = 0.6f;

        // D-4 SDR brightness above 100 %: a white lift of at most this alpha at 150 % (a plain
        // alpha-blend, so it raises the shadows gently instead of clipping the highlights).
        private const float MaxBrightLift = 0.12f;
        private const int OverlaySortingOrder = short.MaxValue;

        private static DisplayOutput s_instance;
        private static float s_brightness = 1f;
        private static bool s_bloom;

        private VolumeProfile _profile;
        private ColorAdjustments _adjustments;
        private Tonemapping _tonemapping;
        private Bloom _bloom;
        private Image _brightnessOverlay;
        private GameObject _brightnessOverlayRoot;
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

        public static void SetBloom(bool enabled)
        {
            if (s_bloom == enabled && s_instance != null)
            {
                return;
            }

            s_bloom = enabled;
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
            _bloom = _profile.Add<Bloom>(true);
            _bloom.threshold.Override(BloomThreshold);
            _bloom.scatter.Override(BloomScatter);

            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = VolumePriority;
            volume.sharedProfile = _profile;
            BuildBrightnessOverlay();
        }

        // Playtest 2026-12-09 (D-4): menus and HUD are overlay canvases, which no camera exposure
        // reaches, so in SDR Brightness is a full-screen layer above every canvas instead.
        private void BuildBrightnessOverlay()
        {
            var overlayRoot = _brightnessOverlayRoot = new GameObject("BrightnessOverlay");
            overlayRoot.transform.SetParent(transform, false);
            var canvas = overlayRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OverlaySortingOrder;

            var imageObject = new GameObject("Tint", typeof(RectTransform));
            imageObject.transform.SetParent(overlayRoot.transform, false);
            var rect = (RectTransform)imageObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _brightnessOverlay = imageObject.AddComponent<Image>();
            _brightnessOverlay.raycastTarget = false;
            overlayRoot.SetActive(false);
        }

        // Black at 1 - b below 100 % (the picture times b); white at up to MaxBrightLift above it.
        public static Color BrightnessOverlayColor(float brightness)
        {
            return brightness < 1f
                ? new Color(0f, 0f, 0f, 1f - brightness)
                : new Color(1f, 1f, 1f, (brightness - 1f) * 2f * MaxBrightLift);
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
            _bloom.intensity.Override(s_bloom ? BloomIntensity : 0f);

            // HDR scales the paper white, which reaches the canvases too; SDR uses the overlay alone,
            // so the world is not darkened twice by an exposure step under it.
            var overlayColor = BrightnessOverlayColor(s_brightness);
            _brightnessOverlay.color = overlayColor;
            _brightnessOverlayRoot.SetActive(!_hdrShown && overlayColor.a > 0.001f);

            if (!_hdrShown)
            {
                _paperWhite = 0f;
                _adjustments.postExposure.Override(0f);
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
