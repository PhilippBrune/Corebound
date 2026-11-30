using Heartforge.Gameplay.Combat;
using Heartforge.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // Playtest 2026-11-17 (Q6): "HP close to death" needed a warning that reaches a player who is
    // looking at the Core, not at the health bar. Below 25 % health a red edge pulses around the
    // screen at about 1 Hz, deeper the closer to death. Its own canvas just under the Core alerts'
    // (90), so a Core hit's blue pulse still reads on top. Off with Settings > Low Health Warning.
    public sealed class LowHealthVignette : MonoBehaviour
    {
        private const float Threshold = 0.25f;
        private const float PulsesPerSecond = 1f;
        private const float MaxAlpha = 0.55f;
        private const float Thickness = 0.1f;
        private const int SortingOrder = 89;
        private static readonly Color Red = new Color(0.95f, 0.12f, 0.1f, 1f);

        private CombatHitReceiver _player;
        private SettingsManager _settings;
        private float _nextSettingsLookup;
        private GameObject _overlay;
        private Image[] _edges;

#if UNITY_EDITOR
        public static float DebugShownSeconds;
#endif

        public void Bind(CombatHitReceiver player)
        {
            _player = player;
        }

        private void Update()
        {
            var show = _player != null && _player.IsAlive && _player.CurrentHealthNormalized < Threshold
                && Time.timeScale > 0f && Enabled;

            if (!show)
            {
                if (_overlay != null && _overlay.activeSelf)
                {
                    _overlay.SetActive(false);
                }

                return;
            }

            EnsureOverlay();
            _overlay.SetActive(true);
#if UNITY_EDITOR
            DebugShownSeconds += Time.deltaTime;
#endif
            var beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * PulsesPerSecond * 2f * Mathf.PI);
            var depth = Mathf.Lerp(1f, 0.55f, _player.CurrentHealthNormalized / Threshold);
            var color = Red;
            color.a = MaxAlpha * depth * (0.3f + 0.7f * beat);

            for (var index = 0; index < _edges.Length; index++)
            {
                _edges[index].color = color;
            }
        }

        private void OnDestroy()
        {
            if (_overlay != null)
            {
                Destroy(_overlay);
            }
        }

        private bool Enabled
        {
            get
            {
                if (_settings == null && Time.unscaledTime >= _nextSettingsLookup)
                {
                    _nextSettingsLookup = Time.unscaledTime + 2f;
                    _settings = FindFirstObjectByType<SettingsManager>();
                }

                return _settings == null || _settings.RuntimeSettings == null || _settings.RuntimeSettings.ShowLowHealthWarning;
            }
        }

        private void EnsureOverlay()
        {
            if (_overlay != null)
            {
                return;
            }

            // A root object of its own, like CoreThreatPresenter's: a Canvas on a gameplay object
            // would rescale its world-space children.
            _overlay = new GameObject("LowHealthVignette", typeof(RectTransform));
            var canvas = _overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var root = (RectTransform)_overlay.transform;
            _edges = new[]
            {
                CoreThreatPresenter.CreateEdge(root, "EdgeLeft", CoreThreatPresenter.HorizontalFadeSprite, new Vector2(0f, 0f), new Vector2(Thickness, 1f), Vector3.one),
                CoreThreatPresenter.CreateEdge(root, "EdgeRight", CoreThreatPresenter.HorizontalFadeSprite, new Vector2(1f - Thickness, 0f), new Vector2(1f, 1f), new Vector3(-1f, 1f, 1f)),
                CoreThreatPresenter.CreateEdge(root, "EdgeBottom", CoreThreatPresenter.VerticalFadeSprite, new Vector2(0f, 0f), new Vector2(1f, Thickness * 1.6f), Vector3.one),
                CoreThreatPresenter.CreateEdge(root, "EdgeTop", CoreThreatPresenter.VerticalFadeSprite, new Vector2(0f, 1f - Thickness * 1.6f), new Vector2(1f, 1f), new Vector3(1f, -1f, 1f)),
            };

            for (var index = 0; index < _edges.Length; index++)
            {
                _edges[index].enabled = true;
            }
        }
    }
}
