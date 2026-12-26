using Heartforge.Gameplay.Player;
using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // The Main Camera used to sit static at world origin (confirmed via Inspector) while the arena
    // extends further than its fixed orthographic view in some directions/stages, letting the
    // player run near/off screen. This clamps the camera to the player each LateUpdate, bounded by
    // the arena's actual size (StageArenaArtPresenter.ArenaSize) so the camera never shows past the
    // boundary walls, and simply re-centers (no clamp) on any axis where the arena is smaller than
    // the camera's view.
    public sealed class CameraFollowController : MonoBehaviour
    {
        [SerializeField] private Transform _playerTarget;
        [SerializeField] private StageArenaArtPresenter _arenaPresenter;
        [SerializeField] private float _followSmoothTime = 0.12f;

        // Frames the arena's full height rather than using one fixed zoom for every stage.
        [SerializeField] private bool _frameArenaHeight = true;
        [SerializeField] private float _framingMargin = 0.4f;
        // Lowered from 5 (2026-09-22): "cover" framing below needs to zoom in further on wide
        // screens - a 16 x 10 arena fills a 2:1 screen only at about 4.
        [SerializeField] private float _minOrthographicSize = 3.5f;

        // The boundary wall art drawn just outside ArenaSize; the view may show this much past
        // the playable edge, and no more.
        [SerializeField] private float _wallAllowance = 0.6f;
        [SerializeField] private float _maxOrthographicSize = 7.5f;
        [SerializeField] private float _zoomSpeed = 4f;

        private Camera _camera;
        private Vector3 _velocity;
        private CameraShake _shake;
        private Vector3 _followPosition;
        private Vector3 _focusPoint;
        private float _focusWeight;
        private float _focusZoom = 1f;

        // BossIntroDirector borrows the camera: weight 0 follows the player, 1 frames the point,
        // zoomed in by zoomScale; anything between blends the two.
        public void SetFocus(Vector3 point, float weight, float zoomScale)
        {
            _focusPoint = point;
            _focusWeight = Mathf.Clamp01(weight);
            _focusZoom = zoomScale;
        }

        private void Awake()
        {
            // The clear colour only ever shows if framing fails; it was project-default blue, which
            // is what the playtest saw as "a blue frame around the arena" in fullscreen.
            var ownCamera = GetComponent<Camera>();

            if (ownCamera != null)
            {
                ownCamera.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 1f);
            }

            _camera = GetComponent<Camera>();
            _shake = GetComponent<CameraShake>();
            _followPosition = transform.position;

            if (_playerTarget == null)
            {
                var player = FindFirstObjectByType<PlayerController>();
                _playerTarget = player != null ? player.transform : null;
            }

            if (_arenaPresenter == null)
            {
                _arenaPresenter = FindFirstObjectByType<StageArenaArtPresenter>();
            }
        }

        // Local co-op (T9 / D4): the picture the players are held in - the view at the co-op cap, where the camera
        // would sit at that zoom. Null in solo and online, and while this camera is gone.
        public static Rect? PlayerHold { get; private set; }

        // The co-op cap this frame, for the autopilot's CAMERA line; 0 outside local co-op.
        public float CoopZoomCap { get; private set; }

        private bool _localCoop;
        private Vector2 _playersMin;
        private Vector2 _playersMax;

        private void OnDisable()
        {
            PlayerHold = null;
        }

        private void LateUpdate()
        {
            if (_camera == null || _playerTarget == null)
            {
                return;
            }

            // Online, a fallen player's camera follows the teammate they watch (NetSpectate).
            var watching = Heartforge.Gameplay.Coop.Online.NetSpectate.Watching;
            _localCoop = watching == null && ResolvePlayersBox(out _playersMin, out _playersMax);
            UpdateFramingZoom();
            UpdatePlayerHold();

            var desired = watching != null ? watching.position
                : _localCoop ? (Vector3)Heartforge.Gameplay.Coop.CoopRules.PlayersFrameCentre(_playersMin, _playersMax)
                : _playerTarget.position;
            var targetPosition = ResolveClampedTargetPosition(desired);

            // Not clamped to the walls: a boss arrives at the arena's edge, and the clamp kept it at
            // the screen's edge, under the letterbox bar.
            if (_focusWeight > 0f)
            {
                targetPosition = Vector3.Lerp(targetPosition, new Vector3(_focusPoint.x, _focusPoint.y, targetPosition.z), _focusWeight);
            }

            // Smoothed on its own position, so the shake on top never feeds back into the follow.
            var currentZ = transform.position.z;
            _followPosition = Vector3.SmoothDamp(_followPosition, targetPosition, ref _velocity, _followSmoothTime);
            var shake = _shake != null ? _shake.Offset : Vector3.zero;
            transform.position = new Vector3(_followPosition.x + shake.x, _followPosition.y + shake.y, currentZ);
        }

        // The box around the living local players; false in a solo run (and when nobody stands).
        private static bool ResolvePlayersBox(out Vector2 min, out Vector2 max)
        {
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            var players = Heartforge.Gameplay.Coop.CoopPlayers.All;

            if (players.Count < 2)
            {
                return false;
            }

            var any = false;

            foreach (var player in players)
            {
                if (player != null && player.IsAlive)
                {
                    min = Vector2.Min(min, player.transform.position);
                    max = Vector2.Max(max, player.transform.position);
                    any = true;
                }
            }

            return any;
        }

        private float ArenaFrameSize(Vector2 arenaSize)
        {
            var heightFit = arenaSize.y * 0.5f + Mathf.Min(_framingMargin, _wallAllowance);
            var widthFit = (arenaSize.x * 0.5f + _wallAllowance) / Mathf.Max(0.1f, _camera.aspect);
            return Mathf.Max(heightFit, widthFit);
        }

        // The view at the co-op cap, placed where the camera would sit at that zoom (the arena clamp included).
        // It holds the arena floor today, so it bites only on what would carry a player off it.
        private void UpdatePlayerHold()
        {
            var arenaSize = _arenaPresenter != null ? _arenaPresenter.ArenaSize : Vector2.zero;

            if (!_localCoop || arenaSize.x <= 0f || arenaSize.y <= 0f)
            {
                PlayerHold = null;
                return;
            }

            var half = new Vector2(CoopZoomCap * _camera.aspect, CoopZoomCap);
            var halfArena = arenaSize * 0.5f + new Vector2(_wallAllowance, _wallAllowance);
            var centre = Heartforge.Gameplay.Coop.CoopRules.PlayersFrameCentre(_playersMin, _playersMax);
            centre = new Vector2(ClampAxis(centre.x, halfArena.x, half.x), ClampAxis(centre.y, halfArena.y, half.y));
            PlayerHold = new Rect(centre - half, half * 2f);
        }

        // Playtest 2026-09-21: "stage 5 arena is too big, player cannot see the edge."
        //
        // Before the Dynamic Arena Slice every arena was 16x10 and a fixed orthographic size framed
        // it exactly. Now arenas differ per stage - Stage 5 is 22x12 - and the same fixed zoom shows
        // a 10-unit-tall window onto a 12-unit-tall arena, so the top and bottom walls are simply
        // never on screen. That breaks vision Section 5.5's requirement that the player can see the
        // Core's condition and where the arena ends.
        //
        // Fixing it by shrinking Stage 5 would throw away the per-stage variation the slice exists
        // to provide. Zooming to frame the arena's height instead fixes every stage at once, and
        // scales automatically to any arena authored later. At 16:9 a 12-unit-tall arena framed
        // vertically also shows 21.3 units horizontally, which covers all but the last half unit of
        // Stage 5's width.
        //
        // The cap matters: without it a very large future arena would zoom out until the player is
        // an unreadable speck, which trades one readability problem for a worse one.
        private void UpdateFramingZoom()
        {
            if (!_frameArenaHeight || _camera == null)
            {
                return;
            }

            var arenaSize = _arenaPresenter != null ? _arenaPresenter.ArenaSize : Vector2.zero;

            if (arenaSize.y <= 0f)
            {
                return;
            }

            // Two playtests pulled this in opposite directions. 2026-09-22 morning: a "blue frame
            // around the arena" in fullscreen, fixed by covering (Mathf.Min - crop to the walls).
            // 2026-09-22 evening: "in fullscreen not all of the arena can be seen, so I cannot see
            // all enemies". Seeing every enemy wins - an unseen enemy is unfair, an edge of backdrop
            // is only cosmetic - so the view *contains* the arena again (Mathf.Max), and the
            // darkened backdrop tiles outside the walls are what fills the leftover screen.
            // Co-op: the bigger arena may zoom out as far as it grew, and further to frame every player (T9 / D4).
            var requiredSize = ArenaFrameSize(arenaSize);
            CoopZoomCap = _localCoop ? Heartforge.Gameplay.Coop.CoopRules.ZoomCap(arenaSize, _camera.aspect, _wallAllowance) : 0f;
            var playersFrame = _localCoop ? Heartforge.Gameplay.Coop.CoopRules.PlayersFrameSize(_playersMin, _playersMax, _camera.aspect) : 0f;
            var targetSize = Heartforge.Gameplay.Coop.CoopRules.ZoomTarget(requiredSize, playersFrame, CoopZoomCap, _minOrthographicSize,
                _maxOrthographicSize, Heartforge.Gameplay.Coop.CoopRules.ArenaScale, _localCoop) * Mathf.Lerp(1f, _focusZoom, _focusWeight);

            _camera.orthographicSize = Mathf.Approximately(_camera.orthographicSize, targetSize)
                ? targetSize
                : Mathf.MoveTowards(_camera.orthographicSize, targetSize, _zoomSpeed * Time.deltaTime);
        }

        private Vector3 ResolveClampedTargetPosition(Vector3 desired)
        {
            var arenaSize = _arenaPresenter != null ? _arenaPresenter.ArenaSize : Vector2.zero;

            if (arenaSize.x <= 0f || arenaSize.y <= 0f)
            {
                return new Vector3(desired.x, desired.y, desired.z);
            }

            var halfViewHeight = _camera.orthographicSize;
            var halfViewWidth = halfViewHeight * _camera.aspect;
            var halfArena = arenaSize * 0.5f + new Vector2(_wallAllowance, _wallAllowance);

            var clampX = ClampAxis(desired.x, halfArena.x, halfViewWidth);
            var clampY = ClampAxis(desired.y, halfArena.y, halfViewHeight);

            return new Vector3(clampX, clampY, desired.z);
        }

        // When the arena is smaller than the camera's view on an axis, clamping to
        // [-(halfArena-halfView), halfArena-halfView] would invert min/max - re-center on that axis
        // (arena origin, 0) instead of clamping, since there's nowhere useful to pan.
        private static float ClampAxis(float desired, float halfArena, float halfView)
        {
            var limit = halfArena - halfView;

            if (limit <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp(desired, -limit, limit);
        }
    }
}
