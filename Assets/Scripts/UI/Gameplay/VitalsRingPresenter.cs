using Corebound.Gameplay.Combat;
using Corebound.Gameplay.Shared;
using UnityEngine;

namespace Corebound.UI.Gameplay
{
    // COMBAT_HUD_READABILITY P1-1, suggestions 2 and 3: how hurt the Core and the player are, where
    // the eyes already are. A segmented ring around the Core drains with its health, amber and red at
    // CoreData's danger thresholds (the threat lines say *that* it is hit, the ring says *how bad*);
    // a short arc under the player shows only below full health or for two seconds after a hit, so a
    // full-health player sees nothing new.
    //
    // Built from stretched one-unit quads like CombatShockArcRuntime: they render with the default
    // sprite material in URP 2D, where a LineRenderer would need a material found by shader name.
    public sealed class VitalsRingPresenter : MonoBehaviour
    {
        private const int CoreSegments = 48;
        private const int PlayerSegments = 18;
        private const float CoreRingWidth = 0.09f;
        private const float PlayerArcWidth = 0.07f;
        private const float PlayerArcRadius = 0.62f;
        private const float PlayerArcDegrees = 130f;
        private const float PlayerShowAfterHitSeconds = 2f;
        private const float RebindIntervalSeconds = 1f;

        private static readonly Color TrackColor = new Color(0.04f, 0.05f, 0.08f, 0.55f);
        private static readonly Color CoreColor = new Color(0.45f, 0.72f, 1f, 1f);
        private static readonly Color PlayerColor = new Color(0.4f, 0.84f, 0.47f, 1f);
        private static readonly Color AmberColor = new Color(1f, 0.7f, 0.28f, 1f);
        private static readonly Color RedColor = new Color(0.94f, 0.33f, 0.29f, 1f);

        private static Sprite _unitSprite;

        private Transform _coreTransform;
        private CombatHitReceiver _coreReceiver;
        private PlayerCombatController _player;
        private SpriteRenderer[] _coreSegments;
        private SpriteRenderer[] _playerSegments;
        private Transform _coreRing;
        private Transform _playerArc;
        private Vector2 _corePainted = new Vector2(-1f, -1f);
        private Vector2 _playerPainted = new Vector2(-1f, -1f);
        private float _lastPlayerHealth = 1f;
        private float _playerVisibleUntil;
        private float _nextBind;
        private Corebound.Settings.SettingsManager _settings;
        private float _nextSettingsSearch;

        private void OnDestroy()
        {
            DestroyRing(_coreRing);
            DestroyRing(_playerArc);
        }

        private void LateUpdate()
        {
            if ((_coreReceiver == null || _player == null) && Time.unscaledTime >= _nextBind)
            {
                _nextBind = Time.unscaledTime + RebindIntervalSeconds;
                Bind();
            }

            // The rings are not children of what they ring: the Core pulses its scale in danger,
            // and a child ring would pulse with it. They follow the position only.
            Follow(_coreRing, _coreTransform);
            Follow(_playerArc, _player != null ? _player.transform : null);

            var tuning = CoreController.Tuning;
            var intensity = EffectsIntensity();
            UpdateCoreRing(tuning, intensity);
            UpdatePlayerArc(tuning, intensity);
        }

        private void Bind()
        {
            if (_coreReceiver == null)
            {
                var core = GameObject.Find(CombatHitReceiver.CoreAnchorObjectName);
                _coreReceiver = core != null ? core.GetComponent<CombatHitReceiver>() : null;
                _coreTransform = core != null ? core.transform : null;

                if (_coreTransform != null)
                {
                    var bounds = ResolveBounds(_coreTransform, out var sortingLayer, out var order);
                    var radius = Mathf.Max(0.8f, Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.12f);
                    DestroyRing(_coreRing);
                    _coreRing = BuildRing("CoreVitalsRing", radius, 0f, 360f, CoreSegments, CoreRingWidth, sortingLayer, order - 1, out _coreSegments);
                    _corePainted = new Vector2(-1f, -1f);
                }
            }

            if (_player == null)
            {
                _player = FindFirstObjectByType<PlayerCombatController>();

                if (_player != null)
                {
                    ResolveBounds(_player.transform, out var sortingLayer, out var order);
                    DestroyRing(_playerArc);
                    // Centred under the player: from 270 - half the arc to 270 + half.
                    _playerArc = BuildRing("PlayerVitalsArc", PlayerArcRadius, 270f - PlayerArcDegrees * 0.5f, PlayerArcDegrees, PlayerSegments, PlayerArcWidth, sortingLayer, order - 1, out _playerSegments);
                    _playerPainted = new Vector2(-1f, -1f);
                    _lastPlayerHealth = _player.CurrentHealthNormalized;
                }
            }
        }

        private void UpdateCoreRing(CoreData tuning, float intensity)
        {
            if (_coreRing == null)
            {
                return;
            }

            // A Core destroyed with the stage leaves its ring behind until the next one is found;
            // hidden, not painted at the old place.
            _coreRing.gameObject.SetActive(_coreReceiver != null);

            if (_coreReceiver == null)
            {
                return;
            }

            var health = Mathf.Clamp01(_coreReceiver.CurrentHealthNormalized);
            var color = StateColor(health, CoreColor, tuning);
            // Quiet at full health, clear once it is losing some.
            color.a = (health >= 0.999f ? 0.45f : 0.95f) * intensity;
            Paint(_coreSegments, health, color, intensity, ref _corePainted);
        }

        private void UpdatePlayerArc(CoreData tuning, float intensity)
        {
            if (_playerArc == null)
            {
                return;
            }

            if (_player == null)
            {
                _playerArc.gameObject.SetActive(false);
                return;
            }

            var health = Mathf.Clamp01(_player.CurrentHealthNormalized);

            if (health < _lastPlayerHealth - 0.0005f)
            {
                _playerVisibleUntil = Time.unscaledTime + PlayerShowAfterHitSeconds;
            }

            _lastPlayerHealth = health;
            var visible = health < 0.999f || Time.unscaledTime < _playerVisibleUntil;
            _playerArc.gameObject.SetActive(visible);

            if (!visible)
            {
                return;
            }

            var color = StateColor(health, PlayerColor, tuning);
            color.a = 0.95f * intensity;
            Paint(_playerSegments, health, color, intensity, ref _playerPainted);
        }

        // The first fraction of the segments in the state colour, the rest as a dark track. Only
        // when the lit count or the colour changed: most frames neither does.
        private static void Paint(SpriteRenderer[] segments, float fraction, Color color, float intensity, ref Vector2 painted)
        {
            var lit = Mathf.RoundToInt(fraction * segments.Length);
            var key = new Vector2(lit, color.r + color.g * 3f + color.b * 7f + color.a * 11f);

            if (key == painted)
            {
                return;
            }

            painted = key;
            var track = TrackColor;
            track.a *= intensity;

            for (var index = 0; index < segments.Length; index++)
            {
                segments[index].color = index < lit ? color : track;
            }
        }

        private static Color StateColor(float health, Color healthy, CoreData tuning)
        {
            return health <= tuning.DangerRedThreshold ? RedColor : health <= tuning.DangerAmberThreshold ? AmberColor : healthy;
        }

        private static void Follow(Transform ring, Transform target)
        {
            if (ring != null && target != null)
            {
                ring.position = target.position;
            }
        }

        private static Transform BuildRing(string name, float radius, float startDegrees, float spanDegrees, int count, float width, int sortingLayer, int order, out SpriteRenderer[] segments)
        {
            if (_unitSprite == null)
            {
                _unitSprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);
            }

            var ring = new GameObject(name).transform;
            segments = new SpriteRenderer[count];
            var step = spanDegrees / count;
            // A small gap between segments makes it read as a gauge rather than a line.
            var length = 2f * Mathf.PI * radius * (step / 360f) * 0.72f;

            for (var index = 0; index < count; index++)
            {
                var angle = (startDegrees + step * (index + 0.5f)) * Mathf.Deg2Rad;
                var segment = new GameObject("Segment").AddComponent<SpriteRenderer>();
                segment.sprite = _unitSprite;
                segment.sortingLayerID = sortingLayer;
                segment.sortingOrder = order;
                var t = segment.transform;
                t.SetParent(ring, false);
                t.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
                t.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg + 90f);
                t.localScale = new Vector3(length, width, 1f);
                segments[index] = segment;
            }

            // Counter-clockwise from the start is the fill direction; for the Core ring the start is
            // the top, so it drains from the top like the HUD's radial sweeps.
            if (spanDegrees >= 359f)
            {
                ring.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            return ring;
        }

        private static Bounds ResolveBounds(Transform target, out int sortingLayer, out int order)
        {
            var renderer = target.GetComponentInChildren<SpriteRenderer>();
            sortingLayer = renderer != null ? renderer.sortingLayerID : 0;
            order = renderer != null ? renderer.sortingOrder : 0;
            return renderer != null ? renderer.bounds : new Bounds(target.position, Vector3.one);
        }

        private static void DestroyRing(Transform ring)
        {
            if (ring != null)
            {
                ring.gameObject.SetActive(false);
                Destroy(ring.gameObject);
            }
        }

        private float EffectsIntensity()
        {
            // At most one search a second while no settings exist (a scene opened directly).
            if (_settings == null && Time.unscaledTime >= _nextSettingsSearch)
            {
                _nextSettingsSearch = Time.unscaledTime + RebindIntervalSeconds;
                _settings = FindFirstObjectByType<Corebound.Settings.SettingsManager>();
            }

            var intensity = _settings != null && _settings.RuntimeSettings != null ? _settings.RuntimeSettings.EffectsIntensity : 1f;
            return Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(intensity));
        }
    }
}
