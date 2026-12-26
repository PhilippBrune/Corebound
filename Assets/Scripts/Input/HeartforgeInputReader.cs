using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace Heartforge.Input
{
    public sealed class HeartforgeInputReader : MonoBehaviour, IInputReader
    {
        private const string GameplayMapName = "Gameplay";
        private const string BuildMapName = "Build";
        private const string UiMapName = "UI";
        private const string SystemMapName = "System";

        private const string MoveActionName = "Move";
        private const string AimActionName = "Aim";
        private const string PrimaryFireActionName = "PrimaryFire";
        private const string InteractActionName = "Interact";
        private const string PauseActionName = "Pause";
        private const string LoadoutActionName = "Loadout";
        private const string NavigateActionName = "Navigate";
        private const string ConfirmActionName = "Confirm";
        private const string CancelActionName = "Cancel";
        private const string PreviousActionName = "PreviousSlot";
        private const string UiPreviousActionName = "Previous";
        private const string UiNextActionName = "Next";
        private const string NextActionName = "NextSlot";
        private const string PreviousTowerTypeActionName = "PreviousTowerType";
        private const string NextTowerTypeActionName = "NextTowerType";

        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private InputContextData _initialContext;

        private InputActionMap _gameplayMap;
        private InputActionMap _buildMap;
        private InputActionMap _uiMap;
        private InputAction _uiPreviousAction;
        private InputAction _uiNextAction;
        private InputActionMap _systemMap;

        private InputAction _moveAction;
        private InputAction _aimAction;
        private InputAction _primaryFireAction;
        private InputAction _interactAction;
        private InputAction _buildNavigateAction;
        private InputAction _buildConfirmAction;
        private InputAction _buildCancelAction;
        private InputAction _previousSlotAction;
        private InputAction _nextSlotAction;
        private InputAction _previousTowerTypeAction;
        private InputAction _nextTowerTypeAction;
        private InputAction _uiNavigateAction;
        private InputAction _uiConfirmAction;
        private InputAction _uiCancelAction;
        private InputAction _systemPauseAction;
        private InputAction _systemLoadoutAction;

        private bool _callbacksHooked;
        private (InputAction action, Action<InputAction.CallbackContext> handler)[] _performedBindings;
        private (InputAction action, Action<InputAction.CallbackContext> handler)[] _canceledBindings;

        private Vector2 _move;

        public Vector2 Move
        {
            get => InputHold.GameplayLocked || InputHold.ActionsLocked ? Vector2.zero : _move;
            private set => _move = value;
        }

        // Stick and pointer are kept apart (playtest 2026-09-22, Xbox 360 pad: "not possible to aim
        // because the char turns always towards the mouse"). Aim used to be one Value action over
        // both the right stick and <Pointer>/position, and a Value action follows the control with
        // the largest actuation - a mouse position of (1200, 600) always outweighs a stick in
        // [-1, 1], so Aim kept reporting the mouse and flipped IsUsingGamepad back to false. The
        // action is PassThrough now, each control reports itself, and Aim returns the one that
        // matches the active device.
        public Vector2 Aim
        {
            get => IsUsingGamepad ? _stickAim : _pointerAim;
            private set
            {
                _stickAim = value;
                _pointerAim = value;
            }
        }

        private Vector2 _stickAim;
        private Vector2 _pointerAim;
        private bool _hasPointerSample;

        // A mouse that has not moved must not take aiming back from the stick; pointer position
        // events also arrive for sub-pixel jitter and window focus changes.
        private const float PointerTakeoverPixels = 4f;
        private const float StickTakeoverMagnitude = 0.25f;

        private bool _primaryFireHeld;
        private bool _interactHeld;

        public bool IsPrimaryFireHeld
        {
            get => _primaryFireHeld && !InputHold.GameplayLocked && !InputHold.ActionsLocked;
            private set => _primaryFireHeld = value;
        }

        public bool IsInteractHeld
        {
            get => _interactHeld && !InputHold.GameplayLocked && !InputHold.ActionsLocked;
            private set => _interactHeld = value;
        }

        // Hold-to-confirm in menus (MAIN_MENU_2026-10-26: deleting a profile is a two-second hold).
        public bool IsUiConfirmHeld => _uiConfirmAction != null && _uiConfirmAction.enabled && _uiConfirmAction.IsPressed();

        // A12: Settings can force the device. 0 = auto (the thresholds below decide), 1 = always
        // controller, 2 = always mouse and keyboard.
        public static int ForcedInputDeviceIndex { get; set; }

        // A co-op guest ignores the forced device: the setting belongs to P1's keyboard or pad.
        public bool IsUsingGamepad => IsGuest ? _isUsingGamepad : ForcedInputDeviceIndex == 1 || (ForcedInputDeviceIndex != 2 && _isUsingGamepad);

        // ---- Co-op (Specs/DIY/MULTIPLAYER_2026-11-22.md, step 1) ----------------------------------------
        // Each player has a reader with a private copy of the actions asset that hears only their own
        // devices. P1's is the scene's reader (Primary); a guest's is made by CoopDirector.
        public static HeartforgeInputReader Primary { get; private set; }

        public bool IsGuest { get; private set; }

        private InputContextData _lastContext;
        private bool _ownsActions;

        // The scene's P1 reader, never a guest's - what "the" reader always meant.
        public static HeartforgeInputReader FindPrimary()
        {
            return Primary != null ? Primary : FindFirstObjectByType<HeartforgeInputReader>();
        }

        // Before the guest's GameObject is first enabled: the same asset and starting context as P1's.
        public void ConfigureGuest(HeartforgeInputReader primary, IReadOnlyList<InputDevice> devices)
        {
            IsGuest = true;
            _inputActions = primary != null ? primary._inputActions : _inputActions;
            _initialContext = primary != null ? primary._initialContext : _initialContext;
            RestrictToDevices(devices);
        }

        // Only these devices drive this reader from now on (P1's in co-op, or a guest's).
        public void RestrictToDevices(IReadOnlyList<InputDevice> devices)
        {
            var wasHooked = _callbacksHooked;

            if (wasHooked)
            {
                UnhookCallbacks();
                DisableAllMaps();
            }

            if (_inputActions != null && !_ownsActions)
            {
                _inputActions = Instantiate(_inputActions);
                _ownsActions = true;
            }

            if (_inputActions != null)
            {
                var list = new InputDevice[devices != null ? devices.Count : 0];

                for (var index = 0; index < list.Length; index++)
                {
                    list[index] = devices[index];
                }

                _inputActions.devices = new ReadOnlyArray<InputDevice>(list);
            }

            if (wasHooked && TryCacheActions())
            {
                HookCallbacks();
                ApplyContext(_lastContext != null ? _lastContext : _initialContext);
            }
        }

        private bool _isUsingGamepad;

        public event Action<Vector2> NavigatePerformed;

        public event Action ConfirmPressed;

        public event Action CancelPressed;

        public event Action InteractPressed;

        public event Action PausePressed;

        // WeaponLoadout.md: opens the Intermission loadout panel; since 2026-11-17 also the player
        // view over the card reward and the shop (WaveStatePresenter), hence on IInputReader.
        public event Action LoadoutPressed;

        public event Action PreviousPressed;

        public event Action NextPressed;

        public event Action PreviousTowerTypePressed;

        public event Action NextTowerTypePressed;

#if UNITY_EDITOR
        // Editor-only injection surface for DebugAutopilot (Assets/Editor/DebugAutopilot.cs).
        // Synthetic OS input never reaches Unity's Input System, so the only way to drive a real
        // run from a script is to write the same state the InputAction callbacks below write.
        // Everything downstream - PlayerController, PlayerCombatController, TowerService,
        // ShopService, WaveManager - reads this one instance through IInputReader and is already
        // subscribed to these exact events, so the whole game runs its normal code paths.
        // Compiled out of player builds; nothing in Assets/Scripts calls any of it.
        public void DebugSetMove(Vector2 value)
        {
            Move = value;
        }

        public void DebugSetAim(Vector2 value)
        {
            Aim = value;
        }

        public void DebugSetPrimaryFireHeld(bool value)
        {
            IsPrimaryFireHeld = value;
        }

        // PlayerAimResolver treats Aim as a *screen position* in mouse mode and as a stick
        // direction in gamepad mode. A driven test has no real mouse, so it must announce itself
        // as a gamepad or every shot is aimed at whatever screen corner the fed vector maps to.
        // Controller-first is also the project's binding target, so this is the representative path.
        public void DebugSetUsingGamepad(bool value)
        {
            _isUsingGamepad = value;
        }

        public void DebugSetInteractHeld(bool value)
        {
            IsInteractHeld = value;
        }

        public void DebugRaiseConfirm()
        {
            if (!InputHold.TryConsume())
            {
                ConfirmPressed?.Invoke();
            }
        }

        public void DebugRaiseCancel()
        {
            if (!InputHold.TryConsume())
            {
                CancelPressed?.Invoke();
            }
        }

        public void DebugRaiseInteract()
        {
            InteractPressed?.Invoke();
        }

        public void DebugRaisePause()
        {
            PausePressed?.Invoke();
        }

        public void DebugRaiseLoadout()
        {
            LoadoutPressed?.Invoke();
        }

        public void DebugRaiseNextTowerType()
        {
            NextTowerTypePressed?.Invoke();
        }

        public void DebugRaiseNavigate(Vector2 direction)
        {
            NavigatePerformed?.Invoke(direction);
        }

        public void DebugRaiseNext()
        {
            NextPressed?.Invoke();
        }

        public void DebugRaisePrevious()
        {
            PreviousPressed?.Invoke();
        }

        private void OnValidate()
        {
            TryAssignDefaultInputActions();
        }
#endif

        private void OnEnable()
        {
            if (!TryCacheActions())
            {
                enabled = false;
                return;
            }

            if (!IsGuest)
            {
                Primary = this;
            }

            HookCallbacks();
            ApplyContext(_initialContext);
        }

        private void OnDisable()
        {
            if (Primary == this)
            {
                Primary = null;
            }

            UnhookCallbacks();
            DisableAllMaps();
            ResetInputState();
        }

        private void OnDestroy()
        {
            if (_ownsActions && _inputActions != null)
            {
                Destroy(_inputActions);
            }
        }

        public InputContextData Context => _lastContext;

        public void ApplyContext(InputContextData context)
        {
            _lastContext = context;
            DisableAllMaps();

            if (context == null)
            {
                return;
            }

            SetMapEnabled(_gameplayMap, context.EnableGameplay);
            SetMapEnabled(_buildMap, context.EnableBuild);
            SetMapEnabled(_uiMap, context.EnableUi);
            SetMapEnabled(_systemMap, context.EnableSystem);
        }

        public void ResetInputState()
        {
            Move = Vector2.zero;
            Aim = Vector2.zero;
            IsPrimaryFireHeld = false;
            IsInteractHeld = false;
        }

        private bool TryCacheActions()
        {
            TryAssignDefaultInputActions();

            if (_inputActions == null)
            {
                Debug.LogError("HeartforgeInputReader requires an InputActionAsset reference.", this);
                return false;
            }

            _gameplayMap = _inputActions.FindActionMap(GameplayMapName, true);
            _buildMap = _inputActions.FindActionMap(BuildMapName, true);
            _uiMap = _inputActions.FindActionMap(UiMapName, true);
            _systemMap = _inputActions.FindActionMap(SystemMapName, true);

            _moveAction = _gameplayMap.FindAction(MoveActionName, true);
            _aimAction = _gameplayMap.FindAction(AimActionName, true);
            _primaryFireAction = _gameplayMap.FindAction(PrimaryFireActionName, true);
            _interactAction = _gameplayMap.FindAction(InteractActionName, true);

            _buildNavigateAction = _buildMap.FindAction(NavigateActionName, true);
            _buildConfirmAction = _buildMap.FindAction(ConfirmActionName, true);
            _buildCancelAction = _buildMap.FindAction(CancelActionName, true);
            _previousSlotAction = _buildMap.FindAction(PreviousActionName, true);
            _nextSlotAction = _buildMap.FindAction(NextActionName, true);
            _previousTowerTypeAction = _buildMap.FindAction(PreviousTowerTypeActionName, true);
            _nextTowerTypeAction = _buildMap.FindAction(NextTowerTypeActionName, true);

            _uiNavigateAction = _uiMap.FindAction(NavigateActionName, true);
            _uiConfirmAction = _uiMap.FindAction(ConfirmActionName, true);
            _uiCancelAction = _uiMap.FindAction(CancelActionName, true);

            // Optional (false): Previous/Next were added to the UI map on 2026-09-23, so an older
            // actions asset still loads. Without them the menus never saw Q / Tab or the shoulder
            // buttons at all - tab switching and the profile panel's delete were dead keys, because
            // the only Previous/Next lived in the Build map, which menus do not enable.
            _uiPreviousAction = _uiMap.FindAction(UiPreviousActionName, false);
            _uiNextAction = _uiMap.FindAction(UiNextActionName, false);

            _systemPauseAction = _systemMap.FindAction(PauseActionName, true);

            // Optional (false): an actions asset from before the loadout existed still loads.
            _systemLoadoutAction = _systemMap.FindAction(LoadoutActionName, false);

            BuildCallbackBindings();
            return true;
        }

        // Every (action, handler) pair below gets both a "performed" and a "canceled" hook in
        // one place, so HookCallbacks/UnhookCallbacks can loop instead of hand-pairing 20+/-=
        // lines that would otherwise need to be kept in sync by hand.
        //
        // Gameplay.Pause and System.Submit are deliberately not cached/bound at all (2026-09-11):
        // InputContext_Gameplay/_Build enable the Gameplay, Build and System maps at the same
        // time, and Gameplay.Pause/System.Pause share the Escape key while Build.Confirm/
        // System.Submit share Enter. Wiring both sides of either pair fires the same event twice
        // per physical key press - for Pause specifically this made WaveStatePresenter toggle its
        // overlay open then immediately closed in the same frame, i.e. "ESC does nothing".
        // System.Pause/Build.Confirm alone already cover every context that needs them
        // (System.Pause also covers Build-only intermission moments Gameplay.Pause would miss).
        private void BuildCallbackBindings()
        {
            _performedBindings = new (InputAction action, Action<InputAction.CallbackContext> handler)[]
            {
                (_moveAction, OnMovePerformed),
                (_aimAction, OnAimPerformed),
                (_primaryFireAction, OnPrimaryFirePerformed),
                (_interactAction, OnInteractPerformed),
                (_buildNavigateAction, OnNavigatePerformed),
                (_buildConfirmAction, OnConfirmPerformed),
                (_buildCancelAction, OnCancelPerformed),
                (_previousSlotAction, OnPreviousPerformed),
                (_nextSlotAction, OnNextPerformed),
                (_previousTowerTypeAction, OnPreviousTowerTypePerformed),
                (_nextTowerTypeAction, OnNextTowerTypePerformed),
                (_uiNavigateAction, OnNavigatePerformed),
                (_uiConfirmAction, OnConfirmPerformed),
                (_uiCancelAction, OnCancelPerformed),
                (_uiPreviousAction, OnPreviousPerformed),
                (_uiNextAction, OnNextPerformed),
                (_systemPauseAction, OnPausePerformed),
                (_systemLoadoutAction, OnLoadoutPerformed),
            };

            _canceledBindings = new (InputAction action, Action<InputAction.CallbackContext> handler)[]
            {
                (_moveAction, OnMoveCanceled),
                (_primaryFireAction, OnPrimaryFireCanceled),
                (_interactAction, OnInteractCanceled),
                (_buildNavigateAction, OnNavigateCanceled),
                (_uiNavigateAction, OnNavigateCanceled),
            };
        }

        private void TryAssignDefaultInputActions()
        {
            _inputActions = DefaultInputActionsProvider.Resolve(_inputActions);
        }

        private void HookCallbacks()
        {
            if (_callbacksHooked)
            {
                return;
            }

            for (var index = 0; index < _performedBindings.Length; index++)
            {
                if (_performedBindings[index].action != null)
                {
                    _performedBindings[index].action.performed += _performedBindings[index].handler;
                }
            }

            for (var index = 0; index < _canceledBindings.Length; index++)
            {
                _canceledBindings[index].action.canceled += _canceledBindings[index].handler;
            }

            _callbacksHooked = true;
        }

        private void UnhookCallbacks()
        {
            if (!_callbacksHooked)
            {
                return;
            }

            for (var index = 0; index < _performedBindings.Length; index++)
            {
                if (_performedBindings[index].action != null)
                {
                    _performedBindings[index].action.performed -= _performedBindings[index].handler;
                }
            }

            for (var index = 0; index < _canceledBindings.Length; index++)
            {
                _canceledBindings[index].action.canceled -= _canceledBindings[index].handler;
            }

            _callbacksHooked = false;
        }

        private void DisableAllMaps()
        {
            SetMapEnabled(_gameplayMap, false);
            SetMapEnabled(_buildMap, false);
            SetMapEnabled(_uiMap, false);
            SetMapEnabled(_systemMap, false);
        }

        private static void SetMapEnabled(InputActionMap map, bool isEnabled)
        {
            if (map == null)
            {
                return;
            }

            if (isEnabled)
            {
                map.Enable();
                return;
            }

            map.Disable();
        }

        private void OnMovePerformed(InputAction.CallbackContext context)
        {
            var value = context.ReadValue<Vector2>();

            // Playtest 2026-09-29: "the new aim jumps for some frames when moving." Move is a Value
            // action over WASD and the left stick. Releasing a key hands the action to whichever
            // control is still actuated, and a pad resting on the desk reports a little stick drift
            // above the default deadzone - so every key release flipped the reader to gamepad, Aim
            // switched from the mouse to the stick, and the reticle jumped to the stick orbit until
            // the mouse moved 4 px again. A stick now claims the device only with a real push,
            // the same threshold the aim stick already used.
            if (context.control?.device is Gamepad)
            {
                if (value.sqrMagnitude >= StickTakeoverMagnitude * StickTakeoverMagnitude)
                {
                    _isUsingGamepad = true;
                }
            }
            else
            {
                _isUsingGamepad = false;
            }

            Move = value;
        }

        private void OnMoveCanceled(InputAction.CallbackContext context)
        {
            Move = Vector2.zero;
        }

        private void OnAimPerformed(InputAction.CallbackContext context)
        {
            var value = context.ReadValue<Vector2>();

            if (context.control?.device is Gamepad)
            {
                _stickAim = KeepStickAim(_stickAim, value);

                if (value.sqrMagnitude >= StickTakeoverMagnitude * StickTakeoverMagnitude)
                {
                    _isUsingGamepad = true;
                }

                return;
            }

            var moved = !_hasPointerSample || (value - _pointerAim).sqrMagnitude >= PointerTakeoverPixels * PointerTakeoverPixels;
            _pointerAim = value;
            _hasPointerSample = true;

            if (moved)
            {
                _isUsingGamepad = false;
            }
        }

        // Playtest 2026-12-09 (A7): a released stick passes small values on its way back to centre and
        // then cancels, which snapped the reticle to the right and the shots to the move direction. A
        // light touch below the takeover push keeps the last real aim; only ResetInputState clears it.
        public static Vector2 KeepStickAim(Vector2 previous, Vector2 value)
        {
            return value.sqrMagnitude >= StickTakeoverMagnitude * StickTakeoverMagnitude ? value : previous;
        }

        private void OnPrimaryFirePerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);
            IsPrimaryFireHeld = true;
        }

        private void OnPrimaryFireCanceled(InputAction.CallbackContext context)
        {
            IsPrimaryFireHeld = false;
        }

        // Build.Navigate/UI.Navigate now bind the Gamepad left stick directly (added so shop/reward
        // navigation actually works with the analog stick, not just the D-pad) alongside the
        // existing D-pad/arrow-key digital bindings. A digital button's .performed fires once per
        // press, but a Value-type stick control fires .performed on every frame its value changes at
        // all - which is nearly every frame while displaced, since real sticks report tiny value
        // jitter continuously. Every consumer of NavigatePerformed (Shop/CardReward/MainMenu offer
        // and row selection) does a flat +/-1 step per event with no debounce of its own, so without
        // this throttle, holding the stick in any direction would spam dozens of selection steps per
        // second instead of moving one slot at a time. The 180ms window still lets a held stick
        // auto-repeat at a normal menu pace instead of only firing once per press.
        // Playtest 0.2.0: "controller input feels delayed". The old flat 180 ms window also swallowed
        // a quick second D-pad tap. Now a new direction (or a press after letting go) steps at once;
        // only holding the same direction repeats, after a first pause, like a key held down.
        private const float NavigateFirstRepeatSeconds = 0.32f;
        private const float NavigateRepeatSeconds = 0.11f;
        private const float NavigateDirectionThreshold = 0.5f;
        private Vector2Int _navigateHeld;
        private float _nextNavigateRepeat;

        private void OnNavigatePerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);

            // Held with the rest while a screen reads the devices itself (boss intro, co-op lobby).
            if (InputHold.GameplayLocked)
            {
                return;
            }

            var value = context.ReadValue<Vector2>();
            var direction = new Vector2Int(
                Mathf.Abs(value.x) >= NavigateDirectionThreshold ? (int)Mathf.Sign(value.x) : 0,
                Mathf.Abs(value.y) >= NavigateDirectionThreshold ? (int)Mathf.Sign(value.y) : 0);

            if (direction == Vector2Int.zero)
            {
                _navigateHeld = Vector2Int.zero;
                return;
            }

            if (direction == _navigateHeld && Time.unscaledTime < _nextNavigateRepeat)
            {
                return;
            }

            _nextNavigateRepeat = Time.unscaledTime + (direction == _navigateHeld ? NavigateRepeatSeconds : NavigateFirstRepeatSeconds);
            _navigateHeld = direction;
            NavigatePerformed?.Invoke(value);
        }

        private void OnNavigateCanceled(InputAction.CallbackContext context)
        {
            _navigateHeld = Vector2Int.zero;
        }

        // XInput pads are polled, at 60 Hz by default - up to a frame of extra delay on every press.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RaisePadPollingRate()
        {
            InputSystem.pollingFrequency = 250f;
        }

        private void OnConfirmPerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);

            if (!InputHold.GameplayLocked && !InputHold.TryConsume())
            {
                ConfirmPressed?.Invoke();
            }
        }

        private void OnCancelPerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);

            if (!InputHold.GameplayLocked && !InputHold.TryConsume())
            {
                CancelPressed?.Invoke();
            }
        }

        private void OnInteractPerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);
            IsInteractHeld = true;

            if (!InputHold.GameplayLocked)
            {
                InteractPressed?.Invoke();
            }
        }

        private void OnInteractCanceled(InputAction.CallbackContext context)
        {
            IsInteractHeld = false;
        }

        private void OnPausePerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);

            if (!InputHold.GameplayLocked && !InputHold.TryConsume())
            {
                PausePressed?.Invoke();
            }
        }

        private void OnLoadoutPerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);

            if (!InputHold.GameplayLocked)
            {
                LoadoutPressed?.Invoke();
            }
        }

        private void OnPreviousPerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);

            if (!InputHold.GameplayLocked)
            {
                PreviousPressed?.Invoke();
            }
        }

        private void OnNextPerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);

            if (!InputHold.GameplayLocked)
            {
                NextPressed?.Invoke();
            }
        }

        private void OnPreviousTowerTypePerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);

            if (!InputHold.GameplayLocked)
            {
                PreviousTowerTypePressed?.Invoke();
            }
        }

        private void OnNextTowerTypePerformed(InputAction.CallbackContext context)
        {
            UpdateInputDevice(context);

            if (!InputHold.GameplayLocked)
            {
                NextTowerTypePressed?.Invoke();
            }
        }

        private void UpdateInputDevice(InputAction.CallbackContext context)
        {
            _isUsingGamepad = context.control?.device is Gamepad;
        }

        public string GetBindingDisplayString(string mapName, string actionName, string bindingGroup = "Keyboard&Mouse")
        {
            TryAssignDefaultInputActions();

            if (_inputActions == null)
            {
                return string.Empty;
            }

            var map = _inputActions.FindActionMap(mapName, false);
            var action = map != null ? map.FindAction(actionName, false) : null;

            if (action == null)
            {
                return string.Empty;
            }

            for (var index = 0; index < action.bindings.Count; index++)
            {
                var binding = action.bindings[index];

                if (binding.isComposite || binding.isPartOfComposite)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(bindingGroup) && !string.Equals(binding.groups, bindingGroup, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                return action.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            }

            return action.GetBindingDisplayString();
        }
    }
}