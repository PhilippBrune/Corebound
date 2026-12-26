using UnityEngine;

namespace Heartforge.Input
{
    // Playtest 0.2.0: "playing with the controller needs to disable the mouse", and "the game should
    // recognise the leading input". The leading input is the one the scene's reader last heard - the
    // same flag the button glyphs follow - so the hints and the cursor always agree. While a gamepad
    // leads, the cursor hides and hover stops moving selections; moving the mouse takes it back.
    public sealed class PointerGate : MonoBehaviour
    {
        private const int ReaderLookupInterval = 30;

        private static PointerGate s_instance;
        private HeartforgeInputReader _reader;
        private bool? _shown;

        public static bool PadLeading { get; private set; }

        // The aim reticle draws its own cursor in combat and hides the system one.
        public static bool HiddenByGameplay { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateAtStart()
        {
            if (s_instance != null)
            {
                return;
            }

            var root = new GameObject("PointerGate");
            DontDestroyOnLoad(root);
            s_instance = root.AddComponent<PointerGate>();
            ApplyDefaultCursor();
        }

        // The game's own arrow for menus (playtest 2026-12-09), loaded once like all runtime art; without
        // the file the Windows arrow stays. Combat swaps in the reticle cursor and comes back through here.
        private const string MenuCursorPath = "Assets/Art/UI/Cursor/cursor_menu.png";
        // 32 px reads as tiny from 1440p up (3440 x 1440 in the playtest), so tall screens get the 64 px file.
        private const string MenuCursorPathLarge = "Assets/Art/UI/Cursor/cursor_menu_64.png";
        private const int LargeCursorScreenHeight = 1440;
        // The arrow's tip in the 32 / 64 px file (Asset 156); Windows clicks at the hotspot, not the corner.
        private static Vector2 s_menuCursorHotspot = new Vector2(1f, 1f);
        private static Texture2D s_menuCursor;
        private static bool s_menuCursorLoaded;

        public static void ApplyDefaultCursor()
        {
            if (!s_menuCursorLoaded)
            {
                s_menuCursorLoaded = true;
                var large = Screen.height >= LargeCursorScreenHeight;
                s_menuCursorHotspot = large ? new Vector2(2f, 2f) : new Vector2(1f, 1f);
                s_menuCursor = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadTextureFromProjectFile(large ? MenuCursorPathLarge : MenuCursorPath);
            }

            SetCursorImage(s_menuCursor, s_menuCursor != null ? s_menuCursorHotspot : Vector2.zero, "menu");
        }

        // Every cursor image goes through here (the menu arrow and the combat reticle), so a refocus can set
        // the one that is current again.
        public static void SetCursorImage(Texture2D texture, Vector2 hotspot, string name)
        {
            s_cursorTexture = texture;
            s_cursorHotspot = hotspot;
            s_cursorName = name;
            Cursor.SetCursor(texture, hotspot, CursorMode.Auto);
        }

        private static Texture2D s_cursorTexture;
        private static Vector2 s_cursorHotspot;
        private static string s_cursorName = "menu";

        // G1 (playtest 2026-12-22): after Alt+Tab the cursor stayed invisible until Esc. 0.3.1 rewrote the
        // image and visibility in the focus frame itself, which never helped. Likely cause (not proven): Unity
        // skips a write that matches what it last set, and the focus frame comes before Windows routes the
        // cursor back to the (frameless) window. Esc worked because the pause menu sets a different image a
        // few frames later. So a refocus waits RefocusDelay, hides with no image for one frame and then writes the
        // current visibility, lock and image, all real changes; the first mouse move after that does it
        // once more (a move inside the delay does not count: the window may not have the cursor yet).
        public const float RefocusDelay = 0.1f;

        public enum RefocusStep { Idle, Waiting, Hide, Show }

        public static RefocusStep NextRefocusStep(RefocusStep step, float sinceFocus, bool mouseMoved, bool awaitingMove)
        {
            switch (step)
            {
                case RefocusStep.Waiting:
                    return sinceFocus >= RefocusDelay ? RefocusStep.Hide : RefocusStep.Waiting;
                case RefocusStep.Hide:
                    return RefocusStep.Show;
                case RefocusStep.Show:
                    return RefocusStep.Idle;
                default:
                    return awaitingMove && mouseMoved ? RefocusStep.Hide : RefocusStep.Idle;
            }
        }

        private RefocusStep _refocusStep;
        private float _focusedAt;
        private bool _awaitingMove;
        private bool _logPending;

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                _refocusStep = RefocusStep.Waiting;
                _focusedAt = Time.unscaledTime;
                _awaitingMove = true;
                _logPending = true;
            }
        }

        private void TickRefocus(bool show)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var mouseMoved = mouse != null && mouse.delta.ReadValue().sqrMagnitude > 0f;
            var previous = _refocusStep;
            _refocusStep = NextRefocusStep(previous, Time.unscaledTime - _focusedAt, mouseMoved, _awaitingMove);

            if (_refocusStep == RefocusStep.Hide)
            {
                _awaitingMove &= previous != RefocusStep.Idle;
                Cursor.visible = false;
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                _shown = false;
            }
            else if (_refocusStep == RefocusStep.Show)
            {
                // The game never locks or confines the cursor.
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = show;
                _shown = show;
                Cursor.SetCursor(s_cursorTexture, s_cursorHotspot, CursorMode.Auto);

                if (_logPending)
                {
                    _logPending = false;
                    Debug.Log("[Cursor] reapplied after focus state=" + (show ? s_cursorName : "hidden")
                        + " visible=" + Cursor.visible + " lock=" + Cursor.lockState);
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
            s_menuCursor = null;
            s_menuCursorLoaded = false;
            s_cursorTexture = null;
            s_cursorName = "menu";
            PadLeading = false;
            HiddenByGameplay = false;
        }

        private void Update()
        {
            if ((_reader == null || !_reader.isActiveAndEnabled) && Time.frameCount % ReaderLookupInterval == 0)
            {
                _reader = HeartforgeInputReader.FindPrimary();
            }

            PadLeading = _reader != null && _reader.IsUsingGamepad;
            var show = !PadLeading && !HiddenByGameplay;

            if (_refocusStep != RefocusStep.Idle || _awaitingMove)
            {
                TickRefocus(show);
            }

            if (_refocusStep == RefocusStep.Hide || _refocusStep == RefocusStep.Show)
            {
                return;
            }

            // Written only on a change, so nothing else that sets the cursor is fought every frame.
            if (_shown != show)
            {
                _shown = show;
                Cursor.visible = show;
            }
        }
    }
}
