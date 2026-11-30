using Heartforge.Gameplay.Combat;
using Heartforge.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Bosses
{
    // The boss's arrival as a short scene (owner 2026-10-27: "the boss spawn should feel more
    // cinematic"). It plays inside the window the boss already has - WaveManager's spawn delay, in
    // which the boss is intangible and fades in - so the fight starts exactly when it did before:
    // letterbox bars, the camera on the boss, its name as a title card, a shockwave and a shake as it
    // lands, then back to the player while the boss bar fills. Scaled time, so the pause menu holds it
    // like everything else; any button skips to the return.
    public sealed class BossIntroDirector : MonoBehaviour
    {
        // Seconds into the 5 s window. The boss turns solid at the landing
        // (BossRuntimeController.MaterialiseVisibleShare = ImpactAt / 5 s).
        private const float BarsInEnd = 0.4f;
        private const float PanStart = 0.15f;
        private const float PanEnd = 1.0f;
        private const float TitleIn = 0.8f;
        private const float TitleOut = 3.8f;
        private const float ImpactAt = 3.4f;
        private const float ReturnAt = 3.8f;
        private const float ReturnEnd = 4.6f;
        private const float SkippableAfter = 0.5f;
        private const float BarHeight = 132f;
        private const float FocusZoom = 0.8f;
        private const int CanvasOrder = 250; // above the HUD and the boss bar (100s, 200s), below pause (300s)

        // The boss bar's share while the intro runs: empty until the camera returns, then filling.
        public static float BarFill { get; private set; } = 1f;

        // The notification strip waits while this is true, as it does for the weapon menu.
        public static bool IsAnyPlaying { get; private set; }

        private Transform _boss;
        private CameraFollowController _camera;
        private CameraShake _shake;
        private GameObject _canvasObject;
        private RectTransform _topBar;
        private RectTransform _bottomBar;
        private CanvasGroup _title;
        private RectTransform _titleLine;
        private float _window;
        private float _time = -1f;
        private bool _impactDone;

        public bool IsPlaying => _time >= 0f;

        public float Elapsed => _time;

        public void Play(Transform boss, string bossName, string stageLine, float window)
        {
            Finish();
            _boss = boss;
            _window = Mathf.Max(ReturnEnd + 0.4f, window);
            _time = 0f;
            _impactDone = false;
            _camera = FindFirstObjectByType<CameraFollowController>();
            _shake = _camera != null ? _camera.GetComponent<CameraShake>() : null;
            BarFill = 0f;
            IsAnyPlaying = true;
            Heartforge.Input.InputHold.GameplayLocked = true;
            BuildOverlay(bossName, stageLine);
            Apply();
        }

        private void Update()
        {
            if (!IsPlaying)
            {
                return;
            }

            if (_boss == null || !_boss.gameObject.activeInHierarchy)
            {
                Finish();
                return;
            }

            _time += Time.deltaTime;

            if (_time > SkippableAfter && _time < ReturnAt && Time.timeScale > 0f && AnyButtonPressed())
            {
                // Playtest 2026-11-17: a skip returned the camera while the boss was still fading
                // in, so it "spawned" in play. Before the landing a skip now jumps to the landing
                // and brings the boss's own arrival forward by the same time.
                if (_time < ImpactAt)
                {
                    var boss = _boss.GetComponent<BossRuntimeController>();

                    if (boss != null)
                    {
                        boss.ShortenSpawnDelay(ImpactAt - _time);
                    }

                    _time = ImpactAt;
                }
                else
                {
                    _time = ReturnAt;
                }
            }

            if (!_impactDone && _time >= ImpactAt)
            {
                Impact();
            }

            if (_time >= _window)
            {
                Finish();
                return;
            }

            Apply();
        }

        private void OnDisable()
        {
            Finish();
        }

        private void Apply()
        {
            var bars = Ease(_time / BarsInEnd) * (1f - Ease((_time - ReturnEnd) / 0.4f));
            _topBar.sizeDelta = new Vector2(0f, BarHeight * bars);
            _bottomBar.sizeDelta = new Vector2(0f, BarHeight * bars);

            var weight = Ease((_time - PanStart) / (PanEnd - PanStart)) * (1f - Ease((_time - ReturnAt) / (ReturnEnd - ReturnAt)));

            if (_camera != null)
            {
                _camera.SetFocus(_boss.position, weight, FocusZoom);
            }

            var titleIn = Ease((_time - TitleIn) / 0.4f);
            _title.alpha = titleIn * (1f - Ease((_time - TitleOut) / 0.4f));
            ((RectTransform)_title.transform).anchoredPosition = new Vector2(0f, -40f * (1f - titleIn));
            _titleLine.sizeDelta = new Vector2(460f * titleIn, 3f);
            BarFill = Ease((_time - ReturnEnd) / Mathf.Max(0.1f, _window - ReturnEnd));
        }

        // The landing: a gold ring off the boss and a shake (scaled by the Screen Shake setting).
        private void Impact()
        {
            _impactDone = true;
            CombatVfxSpawner.SpawnBossArrival(_boss.position);

            if (_shake != null)
            {
                _shake.Kick(0.32f, 0.45f);
            }
        }

        private void Finish()
        {
            // A skip or an early end still lands the boss - but not while the scene is unloading.
            if (_time >= 0f && !_impactDone && isActiveAndEnabled && _boss != null && _boss.gameObject.activeInHierarchy)
            {
                Impact();
            }

            // Playtest 2026-11-22: the fight starts when the scene ends - the boss turns solid then,
            // whatever was left of its arrival window, and the player's input comes back.
            if (_time >= 0f && _boss != null)
            {
                var runtime = _boss.GetComponent<BossRuntimeController>();

                if (runtime != null)
                {
                    runtime.ShortenSpawnDelay(float.MaxValue);
                }
            }

            Heartforge.Input.InputHold.GameplayLocked = false;

            _time = -1f;
            BarFill = 1f;
            IsAnyPlaying = false;

            if (_camera != null)
            {
                _camera.SetFocus(Vector3.zero, 0f, 1f);
            }

            if (_canvasObject != null)
            {
                Destroy(_canvasObject);
                _canvasObject = null;
            }
        }

        private static bool AnyButtonPressed()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            var mouse = Mouse.current;
            return (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
                || (mouse != null && mouse.leftButton.wasPressedThisFrame)
                || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
                    || pad.startButton.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame));
        }

        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private void BuildOverlay(string bossName, string stageLine)
        {
            // Its own root object: a Canvas added to an object with world-space children corrupts them.
            _canvasObject = new GameObject("BossIntroCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_canvasObject, gameObject.scene);
            var canvas = _canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasOrder;
            var scaler = _canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)_canvasObject.transform;
            var font = UIFontResolver.Resolve();

            _topBar = Bar(root, 1f);
            _bottomBar = Bar(root, 0f);

            var titleRoot = MenuKit.AddGroup(root, "BossTitle");
            titleRoot.anchorMin = new Vector2(0.5f, 0.32f);
            titleRoot.anchorMax = new Vector2(0.5f, 0.32f);
            titleRoot.sizeDelta = new Vector2(1400f, 160f);
            _title = titleRoot.gameObject.AddComponent<CanvasGroup>();
            _title.alpha = 0f;

            var stage = MenuKit.AddText(titleRoot, font, 24, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Accent, 0f, 0f, 1400f, 34f);
            stage.text = stageLine;
            _titleLine = MenuKit.AddImage(titleRoot, null, MenuKit.Accent).rectTransform;
            _titleLine.anchorMin = new Vector2(0.5f, 1f);
            _titleLine.anchorMax = new Vector2(0.5f, 1f);
            _titleLine.pivot = new Vector2(0.5f, 0.5f);
            _titleLine.anchoredPosition = new Vector2(0f, -44f);
            var title = MenuKit.AddText(titleRoot, font, 70, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, 0f, 54f, 1400f, 96f);
            title.text = bossName;
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(4f, -4f);
        }

        private static RectTransform Bar(RectTransform root, float edge)
        {
            var bar = MenuKit.AddImage(root, null, Color.black).rectTransform;
            bar.anchorMin = new Vector2(0f, edge);
            bar.anchorMax = new Vector2(1f, edge);
            bar.pivot = new Vector2(0.5f, edge);
            bar.anchoredPosition = Vector2.zero;
            bar.sizeDelta = Vector2.zero;
            return bar;
        }
    }
}
