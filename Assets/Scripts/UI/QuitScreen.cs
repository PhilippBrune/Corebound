using Heartforge.Gameplay.Shared;
using Heartforge.Input;
using Heartforge.SaveSystem;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Heartforge.UI
{
    // Owner 2026-11-30 (Specs/DIY/QUIT_SCREEN_2026-11-30.md, variant C, "Lights out in the Works"):
    // Menu > Quit, the window's X and Alt+F4 show a short goodbye before the game closes. Saving comes
    // first: the first frame says "Saving", the second writes every queued file, and only then does
    // "Saved. Safe to close." appear and the countdown start. A failed write keeps the screen open
    // with Try again / Quit anyway. A front sweeps the last picture dark from left to right while the
    // Core's crystal keeps glowing. Any key or button closes it once saved; a hard timeout closes it
    // whatever happens, so a fault here can never trap the player in the game.
    public sealed class QuitScreen : MonoBehaviour
    {
        private const int CanvasOrder = 1000;
        private const float SweepSeconds = 2.4f;
        private const float AfterSweepSeconds = 0.5f;
        private const float HardTimeoutSeconds = 8f;
        private const float MaxFrameSeconds = 0.1f;
        private const float InputDelaySeconds = 0.25f;
        private const string CorePath = "Assets/Art/Environment/Arena/core_main_sprite.png";

        private static QuitScreen s_active;
        private static bool s_allowQuit;

        private CanvasGroup _group;
        private RawImage _picture;
        private RectTransform _dark;
        private RectTransform _spark;
        private RectTransform _line;
        private Image _core;
        private Text _status;
        private Text[] _ticks;
        private Texture2D _shot;
        private float _time;
        private int _frame;
        private bool _saved;
        private bool _failed;
        private bool _closeRequested;
        private bool _keysReleased;
        private bool _gameplayWasLocked;

        // Editor preview (QuitScreenRequest.txt): plays without closing the game.
        public static bool PreviewOnly { get; set; }

        public static bool IsShowing => s_active != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            Application.wantsToQuit -= OnWantsToQuit;
            Application.wantsToQuit += OnWantsToQuit;
            s_allowQuit = false;
        }

        // The window's X and Alt+F4 (player only; the Editor's Stop does not ask).
        private static bool OnWantsToQuit()
        {
            if (s_allowQuit)
            {
                return true;
            }

            // runInBackground is off, so an unfocused player (taskbar "Close window") never runs Update
            // and the goodbye would wait for a click into the window: save and close at once instead.
            if (!Application.isFocused && !PreviewOnly)
            {
                ProfileSelection.FlushAllWrites();
                PlaytimeTracker.FlushNow();
                return true;
            }

            if (s_active != null)
            {
                // A second Alt+F4 while it shows: close as soon as the save is written.
                s_active._closeRequested = true;
                return false;
            }

            Begin();
            return false;
        }

        public static void Begin()
        {
            if (s_active != null)
            {
                return;
            }

            var root = new GameObject("QuitScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            DontDestroyOnLoad(root);
            s_active = root.AddComponent<QuitScreen>();
            s_active.Build();
        }

        private void Build()
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasOrder;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = GetComponent<CanvasGroup>();
            _group.blocksRaycasts = true;

            var root = (RectTransform)transform;
            var pictureObject = new GameObject("LastPicture", typeof(RectTransform), typeof(RawImage));
            pictureObject.transform.SetParent(root, false);
            _picture = pictureObject.GetComponent<RawImage>();
            _picture.color = new Color(0.55f, 0.6f, 0.68f, 1f);
            _picture.raycastTarget = false;
            MenuKit.Stretch(_picture.rectTransform);

            // The front: everything left of it is dark.
            _dark = MenuKit.AddImage(root, null, new Color(0.02f, 0.025f, 0.04f, 0.97f)).rectTransform;
            _dark.anchorMin = Vector2.zero;
            _dark.anchorMax = new Vector2(0f, 1f);
            _dark.pivot = new Vector2(0f, 0.5f);
            _dark.sizeDelta = Vector2.zero;
            _spark = MenuKit.AddImage(root, null, MenuKit.Accent).rectTransform;
            _spark.anchorMin = Vector2.zero;
            _spark.anchorMax = new Vector2(0f, 1f);
            _spark.pivot = new Vector2(0.5f, 0.5f);
            _spark.sizeDelta = new Vector2(3f, 0f);

            var core = DebugSpriteFactory.LoadProjectSprite(CorePath);
            _core = MenuKit.AddImage(root, core, new Color(1f, 0.85f, 0.55f, 0f));
            _core.preserveAspect = true;
            _core.rectTransform.anchorMin = _core.rectTransform.anchorMax = new Vector2(0.5f, 0.55f);
            _core.rectTransform.sizeDelta = new Vector2(220f, 220f);
            _core.gameObject.SetActive(core != null);

            var bar = MenuKit.AddGroup(root, "Bar");
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(1f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.sizeDelta = new Vector2(0f, 120f);
            MenuKit.Stretch(MenuKit.AddImage(bar, null, new Color(0f, 0f, 0f, 0.55f)).rectTransform);
            var font = UIFontResolver.Resolve();
            var labels = new[]
            {
                LocalizationService.Resolve("Run", "Lauf"), LocalizationService.Resolve("Progress", "Fortschritt"),
                LocalizationService.Resolve("Records", "Statistik"), LocalizationService.Resolve("Settings", "Einstellungen"),
            };
            _ticks = new Text[labels.Length];

            for (var index = 0; index < labels.Length; index++)
            {
                _ticks[index] = MenuKit.AddText(bar, font, 24, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Dim, 90f + index * 230f, 34f, 220f, 40f);
                _ticks[index].text = "○  " + labels[index];
                _ticks[index].rectTransform.anchorMin = _ticks[index].rectTransform.anchorMax = new Vector2(0f, 1f);
            }

            _status = MenuKit.AddText(bar, font, 26, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Ink, 0f, 34f, 900f, 40f);
            _status.rectTransform.anchorMin = _status.rectTransform.anchorMax = _status.rectTransform.pivot = new Vector2(1f, 1f);
            _status.rectTransform.anchoredPosition = new Vector2(-90f, -34f);
            _status.text = LocalizationService.Resolve("Saving your Works ...", "Deine Anlage wird gespeichert ...");

            _line = MenuKit.AddImage(bar, null, MenuKit.Accent).rectTransform;
            _line.anchorMin = Vector2.zero;
            _line.anchorMax = Vector2.zero;
            _line.pivot = Vector2.zero;
            _line.sizeDelta = new Vector2(0f, 3f);

            _gameplayWasLocked = InputHold.GameplayLocked;
            InputHold.GameplayLocked = true;

            // The run stands still while the goodbye plays: an Alt+F4 in combat must not let the Core
            // fall (and the run save be cleared) behind a locked player. Online the session just ends.
            if (!Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
            {
                Heartforge.Gameplay.Waves.GameplayTimeScaleGuard.TryAcquire(this);
            }

            JsonFileSaveStore.AnySaveFailed += OnSaveFailed;
            StartCoroutine(TakePicture());
        }

        // The last frame of the game as the picture the lights go out on.
        private System.Collections.IEnumerator TakePicture()
        {
            _group.alpha = 0f;
            yield return new WaitForEndOfFrame();
            _shot = ScreenCapture.CaptureScreenshotAsTexture();
            _picture.texture = _shot;
            _group.alpha = 1f;
        }

        private void OnSaveFailed(string path, string message)
        {
            _failed = true;
        }

        private void Update()
        {
            _frame++;
            // Capped: the first frame after the window was in the background carries the whole pause
            // and would hit the hard timeout before the save step (seen 2026-12-06).
            _time += Mathf.Min(Time.unscaledDeltaTime, MaxFrameSeconds);

            // Frame 1 shows "Saving"; frame 2 writes.
            if (_frame == 2)
            {
                Save();
            }

            var sweep = Mathf.Clamp01(_time / SweepSeconds);
            var width = ((RectTransform)transform).rect.width;
            _dark.sizeDelta = new Vector2(width * sweep, 0f);
            _spark.anchoredPosition = new Vector2(width * sweep, 0f);
            _spark.gameObject.SetActive(sweep < 1f);
            _line.sizeDelta = new Vector2(width * sweep, 3f);

            // The crystal comes up as the front passes the middle and keeps glimmering.
            var glow = Mathf.Clamp01((sweep - 0.45f) * 4f) * (0.75f + 0.25f * Mathf.Sin(_time * 3f));
            _core.color = new Color(1f, 0.85f, 0.55f, glow);

            if (_failed)
            {
                TickFailed();
                return;
            }

            if (_time >= HardTimeoutSeconds)
            {
                Close();
                return;
            }

            if (!_saved)
            {
                return;
            }

            if (_closeRequested || (_time >= SweepSeconds + AfterSweepSeconds) || SkipPressed())
            {
                Close();
            }
        }

        private void Save()
        {
            ProfileSelection.FlushAllWrites();
            PlaytimeTracker.FlushNow();

            if (_failed)
            {
                _status.color = MenuKit.Worse;
                return;
            }

            _saved = true;

            // shortcut: the four ticks stand for one flush of every queued file, not one file each;
            // per-file ticks need the save manager to write its queue one file at a time.
            foreach (var tick in _ticks)
            {
                tick.text = "●" + tick.text.Substring(1);
                tick.color = MenuKit.Better;
            }

            _status.text = LocalizationService.Resolve("Saved. Safe to close.", "Gespeichert. Kann geschlossen werden.");
        }

        private void TickFailed()
        {
            _status.color = MenuKit.Worse;
            _status.text = LocalizationService.Resolve("Could not save.  [A] Try again   [B] Quit anyway",
                "Speichern fehlgeschlagen.  [A] Nochmal   [B] Trotzdem beenden");
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;

            if ((keyboard != null && keyboard.enterKey.wasPressedThisFrame) || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame))
            {
                _failed = false;
                _status.color = MenuKit.Ink;
                Save();
            }
            // A second X / Alt+F4 counts as Quit anyway, so a mouse-only player is never held here.
            else if (_closeRequested || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame))
            {
                Close();
            }
        }

        // The key that started the quit (Confirm on Quit, Alt+F4) must not skip the screen: input
        // counts only after everything has been let go once.
        private bool SkipPressed()
        {
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            var mouse = Mouse.current;
            var held = (keyboard != null && keyboard.anyKey.isPressed)
                || (gamepad != null && (gamepad.buttonSouth.isPressed || gamepad.buttonEast.isPressed || gamepad.startButton.isPressed))
                || (mouse != null && mouse.leftButton.isPressed);

            if (!_keysReleased)
            {
                _keysReleased = !held && _time >= InputDelaySeconds;
                return false;
            }

            return held;
        }

        private void Close()
        {
            if (PreviewOnly)
            {
                Destroy(gameObject);
                return;
            }

            s_allowQuit = true;

            // Online the friends see "host left" at once instead of waiting for a timeout.
            if (Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
            {
                Heartforge.Gameplay.Coop.Online.NetSession.Stop();
            }
#if UNITY_EDITOR
            Destroy(gameObject);
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnDestroy()
        {
            JsonFileSaveStore.AnySaveFailed -= OnSaveFailed;

            if (s_active == this)
            {
                s_active = null;
                InputHold.GameplayLocked = _gameplayWasLocked;
                Heartforge.Gameplay.Waves.GameplayTimeScaleGuard.Release(this);
            }

            if (_shot != null)
            {
                Destroy(_shot);
            }
        }
    }
}
