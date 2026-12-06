using System;
using Heartforge.Input;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.UI.MainMenu
{
    public sealed class MainMenuInputHandler : MonoBehaviour
    {

        [SerializeField] private MainMenuController _mainMenuController;
        [SerializeField] private UnityEngine.Object _inputReaderSource;
        [SerializeField] private UnityEngine.Object _routeTargetControllerSource;
        [SerializeField] private InputContextData _inputContext;
        [SerializeField] private InputAssistData _inputAssistData;

        private float NavigateThreshold => _inputAssistData != null ? _inputAssistData.MenuNavigateThreshold : InputAssistData.DefaultMenuNavigateThreshold;

        private IInputReader InputReader => _inputReaderSource as IInputReader;

        private IMainMenuRouteTargetController RouteTargetController => _routeTargetControllerSource as IMainMenuRouteTargetController;

    public event Action NavigateSubmitted;

    public event Action ConfirmSubmitted;

    public event Action CancelSubmitted;

        private void OnEnable()
        {
            if (_mainMenuController == null || InputReader == null)
            {
                enabled = false;
                return;
            }

            InputReader.ApplyContext(_inputContext);
            InputReader.ResetInputState();
            InputReader.NavigatePerformed += OnNavigatePerformed;
            InputReader.PreviousPressed += OnPreviousPressed;
            InputReader.NextPressed += OnNextPressed;
            InputReader.LoadoutPressed += OnLoadoutPressed;
            InputReader.ConfirmPressed += OnConfirmPressed;
            InputReader.CancelPressed += OnCancelPressed;
        }

        private void OnDisable()
        {
            if (InputReader == null)
            {
                return;
            }

            InputReader.NavigatePerformed -= OnNavigatePerformed;
            InputReader.PreviousPressed -= OnPreviousPressed;
            InputReader.NextPressed -= OnNextPressed;
            InputReader.LoadoutPressed -= OnLoadoutPressed;
            InputReader.ConfirmPressed -= OnConfirmPressed;
            InputReader.CancelPressed -= OnCancelPressed;
        }

        // I / View on New Run: the weapon sets and their bonuses (playtest 2026-11-17, Q16). On the
        // main menu itself: What's new (playtest 2026-11-18, Q19).
        private void OnLoadoutPressed()
        {
            if (CrashReporter.NoticeOpen)
            {
                return;
            }

            if (RouteTargetController != null && RouteTargetController.TryToggleNewRunSets())
            {
                NavigateSubmitted?.Invoke();
                return;
            }

            if ((RouteTargetController == null || !RouteTargetController.IsRouteTargetOpen) && !_mainMenuController.IsIntroVisible)
            {
                ReleaseNotes.Toggle();
                NavigateSubmitted?.Invoke();
            }
        }

        // Q / LB: the profile panel's secondary action (delete). Every other panel ignores it.
        private void OnPreviousPressed()
        {
            if (RouteTargetController != null && RouteTargetController.IsRouteTargetOpen)
            {
                RouteTargetController.TryHandleTabSwitch(-1);
            }
        }

        private void OnNextPressed()
        {
            if (RouteTargetController != null && RouteTargetController.IsRouteTargetOpen)
            {
                RouteTargetController.TryHandleTabSwitch(1);
            }
        }

        private void OnNavigatePerformed(Vector2 navigationInput)
        {
            if (CrashReporter.NoticeOpen)
            {
                return;
            }

            if (ReleaseNotes.IsOpen)
            {
                if (Mathf.Abs(navigationInput.y) >= NavigateThreshold)
                {
                    ReleaseNotes.SelectBy(navigationInput.y > 0f ? -1 : 1);
                }
                else if (Mathf.Abs(navigationInput.x) >= NavigateThreshold)
                {
                    ReleaseNotes.ScrollBy(navigationInput.x > 0f ? 1 : -1);
                }

                return;
            }

            if (RouteTargetController != null && RouteTargetController.IsRouteTargetOpen)
            {
                RouteTargetController.TryHandleNavigation(navigationInput);
                return;
            }

            if (_mainMenuController.IsIntroVisible)
            {
                return;
            }

            // MAIN_MENU_2026-10-26 P1-1: one column, so Up/Down walks all of it; Left/Right switches
            // the profile on the chip. MainMenuController notices the new index and re-reads the
            // menu (Continue, Tutorial) for that profile.
            if (Mathf.Abs(navigationInput.x) >= NavigateThreshold && Mathf.Abs(navigationInput.x) > Mathf.Abs(navigationInput.y))
            {
                var count = SaveSystem.ProfileSelection.ProfileCount;
                var next = (SaveSystem.ProfileSelection.ActiveIndex - 1 + (navigationInput.x > 0f ? 1 : -1) + count) % count + 1;
                SaveSystem.ProfileSelection.SetActive(next);
                NavigateSubmitted?.Invoke();
                return;
            }

            if (Mathf.Abs(navigationInput.y) < NavigateThreshold)
            {
                return;
            }

            if (_mainMenuController.MoveSelection(navigationInput.y > 0f ? -1 : 1))
            {
                NavigateSubmitted?.Invoke();
            }
        }

        // Mouse-driven counterpart to keyboard/gamepad Navigate: a pointer hovering a top-level
        // entry selects it the same way a dpad/arrow press would. Scoped to the top-level list
        // only (RouteTargetController.IsRouteTargetOpen guards sub-panel rows out for now, same
        // as OnNavigatePerformed above) - sub-panel row hover is a deliberate follow-up, not part
        // of this pass.
        public void RequestSelectIndex(int index)
        {
            if (MainMenuLogoIntro.BlocksInput || ReleaseNotes.IsOpen || CrashReporter.NoticeOpen || (RouteTargetController != null && RouteTargetController.IsRouteTargetOpen))
            {
                return;
            }

            if (_mainMenuController.IsIntroVisible)
            {
                return;
            }

            if (_mainMenuController.SelectIndex(index))
            {
                NavigateSubmitted?.Invoke();
            }
        }

        // Playtest 2026-09-22: the New Run confirmation "can only be closed via Enter - make it Enter
        // or left mouse click". Route info panels (New Run, Quit, Continue...) have no clickable
        // element, so a click anywhere acts as Confirm and a right click as Cancel. Only for those
        // panels: an interactive target like the Progression screen would turn a stray click into a
        // purchase. Ignored in the frame the panel opened, or the click that opened it would also
        // confirm it.
        private int _panelOpenedFrame = -1;
        private bool _wasPanelOpen;
        private int _notesOpenedFrame = -1;
        private int _crashOpenedFrame = -1;
        private int _progressionOpenedFrame = -1;
        private bool _wasProgressionOpen;
        private bool _notesWereOpen;

        private void Update()
        {
            var controller = RouteTargetController;
            var panelOpen = controller != null && controller.IsRouteTargetOpen && controller.ActivePanelData != null;

            if (panelOpen && !_wasPanelOpen)
            {
                _panelOpenedFrame = Time.frameCount;
            }

            _wasPanelOpen = panelOpen;
            var mouse = UnityEngine.InputSystem.Mouse.current;

            // The click that skips the logo intro is not also "Press Start"; the co-op lobby reads
            // its own devices.
            if (mouse == null || MainMenuLogoIntro.BlocksInput || CoopLobby.IsOpen)
            {
                return;
            }

            // "Press Start" is the first thing anyone sees, and a mouse player's first instinct is
            // to click it rather than hunt for a key (playtest 2026-09-23).
            if (_mainMenuController.IsIntroVisible)
            {
                if (mouse.leftButton.wasPressedThisFrame && _mainMenuController.AcknowledgeIntro())
                {
                    ConfirmSubmitted?.Invoke();
                }

                return;
            }

            // A click closes the crash notice like Cancel, but not one in the frame it opened.
            if (CrashReporter.NoticeOpen)
            {
                _crashOpenedFrame = _crashOpenedFrame < 0 ? Time.frameCount : _crashOpenedFrame;

                if ((mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) && Time.frameCount > _crashOpenedFrame)
                {
                    OnCancelPressed();
                }

                return;
            }

            _crashOpenedFrame = -1;

            // A click anywhere closes What's new, like Cancel - but not the click that opened it.
            if (ReleaseNotes.IsOpen)
            {
                if (ReleaseNotes.IsOpen != _notesWereOpen)
                {
                    _notesOpenedFrame = Time.frameCount;
                }

                _notesWereOpen = true;

                if ((mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) && Time.frameCount > _notesOpenedFrame)
                {
                    OnCancelPressed();
                }

                return;
            }

            _notesWereOpen = false;

            if (controller is MainMenuRouteTargetController routes && routes.IsProgressionOpen)
            {
                if (!_wasProgressionOpen)
                {
                    _progressionOpenedFrame = Time.frameCount;
                }

                _wasProgressionOpen = true;

                if (mouse.rightButton.wasPressedThisFrame && Time.frameCount > _progressionOpenedFrame + 1)
                {
                    OnCancelPressed();
                }

                return;
            }

            _wasProgressionOpen = false;

            if (!panelOpen || Time.frameCount <= _panelOpenedFrame + 1)
            {
                return;
            }

            // Cards and buttons take their own clicks (MAIN_MENU_2026-10-26): a click on a class
            // card picks the class, it does not start the run.
            if (mouse.leftButton.wasPressedThisFrame && !controller.PanelHandlesPointer)
            {
                OnConfirmPressed();
            }
            else if (mouse.rightButton.wasPressedThisFrame)
            {
                OnCancelPressed();
            }
        }

        // Mouse-driven counterpart to keyboard/gamepad Confirm - reuses the exact same routing
        // (route-target-open vs. top-level list) so a click behaves identically to pressing
        // Enter/gamepad South on the same entry.
        // Its callers are the top-level rows and the profile chip. Playtest 2026-11-17: MenuKit
        // graphics let clicks through, so a click on a New Run class card also reached the menu row
        // underneath and confirmed the open panel - Catalyst (locked) did nothing, Vanguard started
        // the run. Same route-open guard as RequestSelectIndex.
        public void RequestConfirm()
        {
            if (MainMenuLogoIntro.BlocksInput || ReleaseNotes.IsOpen || CrashReporter.NoticeOpen || (RouteTargetController != null && RouteTargetController.IsRouteTargetOpen))
            {
                return;
            }

            OnConfirmPressed();
        }

        private void OnConfirmPressed()
        {
            if (CrashReporter.NoticeOpen)
            {
                CrashReporter.CloseNotice(true);
                ConfirmSubmitted?.Invoke();
                return;
            }

            if (ReleaseNotes.IsOpen)
            {
                ReleaseNotes.Close();
                CancelSubmitted?.Invoke();
                return;
            }

            if (RouteTargetController != null && RouteTargetController.IsRouteTargetOpen)
            {
                if (RouteTargetController.TryHandleConfirm())
                {
                    ConfirmSubmitted?.Invoke();
                }

                return;
            }

            if (_mainMenuController.ConfirmSelection())
            {
                ConfirmSubmitted?.Invoke();
            }
        }

        private void OnCancelPressed()
        {
            if (CrashReporter.NoticeOpen)
            {
                CrashReporter.CloseNotice(false);
                CancelSubmitted?.Invoke();
                return;
            }

            if (ReleaseNotes.IsOpen)
            {
                ReleaseNotes.Close();
                CancelSubmitted?.Invoke();
                return;
            }

            if (RouteTargetController != null && RouteTargetController.IsRouteTargetOpen)
            {
                if (RouteTargetController.TryHandleCancel())
                {
                    CancelSubmitted?.Invoke();
                }

                return;
            }

            if (_mainMenuController.IsIntroVisible)
            {
                if (_mainMenuController.AcknowledgeIntro())
                {
                    CancelSubmitted?.Invoke();
                }
            }
        }
    }
}