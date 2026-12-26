using System.Collections.Generic;
using Heartforge.Gameplay.Coop;
using Heartforge.Input;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Heartforge.UI.MainMenu
{
    // Specs/DIY/MULTIPLAYER_2026-11-22.md, the lobby (owner, 2026-11-23: in 0.2.0 as early access).
    // One screen for local co-op and Steam Remote Play Together: P1 is whoever opened it; another
    // gamepad presses A to join (B leaves), the keyboard joins with Enter - any number of pads and at
    // most one keyboard. Playtest 0.2.0 (mockup A, coop_lobby_mockup_a.jpg): New Run's class row
    // once, with a P1/P2/P3 marker over each player's class; Left/Right moves the marker, A / Start
    // (Enter) toggles Ready. P1 picks the mode (LB/RB, Q/E: normal or Endless) and the Heat (Up/Down,
    // up to the lowest ladder of the classes picked), and Y / I opens Steam's Remote Play Together
    // invite - a friend's controller then joins here like a local pad. Everyone Ready, two or more:
    // the run starts.
    // Continue on a co-op save opens it with the saved seats, each to be taken before going on.
    // The devices are read directly; the menu's own input is held while it is open.
    public sealed class CoopLobby : MonoBehaviour
    {
        private const float PanelWidth = 1200f;
        private const float PanelHeight = 740f;
        private const float Side = 40f;
        private const float ClassTop = 150f;
        private const float ClassHeight = 220f;
        private const float ClassGap = 26f;
        private const float SeatTop = 410f;
        private const float SeatWidth = 350f;
        private const float SeatHeight = 150f;
        private const float ChipTop = 590f;
        private const float StartDelay = 1.2f;
        private const string DefaultPortrait = "Assets/Art/Characters/Player/player_base_topdown.png";

        private sealed class Seat
        {
            public InputDevice[] Devices = new InputDevice[0];
            public bool IsKeyboard;
            public int ClassIndex;
            public string SavedClassId;

            // B1 (PLAYTEST_2026-12-17): its own start weapon, from its own profile's unlocked ones.
            public readonly StartWeaponRow Weapon = new StartWeaponRow();
            public bool Claimed;
            public bool Ready;
            public float LastStickX;
            public float LastStickY;

            // A local guest's own profile (owner 2026-11-23): 1-3, or 0 for the host's.
            public int ProfileIndex;

            // Online: the player's Steam name on another PC.
            public string Name;
            public MetaProgressionSaveData Meta;
        }

        private sealed class SeatView
        {
            public Image Outline;
            public Image Portrait;
            public Text Title;
            public Text ClassName;
            public Text Weapon;
            public Text Device;
            public Text Status;
        }

        private sealed class ClassView
        {
            public Image Outline;
            public Image Portrait;
            public Text Name;
            public Text Locked;
            public Text Mark;
            public MenuKit.Chip[] Markers;
        }

        // Owner 2026-11-23: a Random card after the classes, rolled for that seat at launch.
        private int RandomIndex => _classes.Count;

        private bool IsPickable(int index) => index == RandomIndex || (index >= 0 && index < _unlocked.Count && _unlocked[index]);

        // A guest with a profile of their own plays its unlocked classes, not the host's.
        private bool IsPickable(Seat seat, int index)
        {
            if (seat == null || seat.Meta == null || index == RandomIndex)
            {
                return IsPickable(index);
            }

            return ClassAt(index) != null && CharacterUnlockRules.IsUnlocked(ClassAt(index), seat.Meta, _host.MetaDefinition);
        }

        private int HeatFor(Seat seat, string classId) => seat != null && seat.Meta != null ? seat.Meta.HighestHeatUnlocked(classId) : _host.HeatUnlockedFor(classId);

        // The next profile no other seat holds and the host is not playing, in the step's direction;
        // 0 (the host's profile) is one of the stops.
        private void StepProfile(Seat seat, int step)
        {
            var profile = seat.ProfileIndex;

            for (var tries = 0; tries <= ProfileSelection.ProfileCount; tries++)
            {
                profile = ((profile + step) % (ProfileSelection.ProfileCount + 1) + ProfileSelection.ProfileCount + 1) % (ProfileSelection.ProfileCount + 1);

                if (profile == 0 || (profile != ProfileSelection.ActiveIndex && !_seats.Exists(other => other != seat && other.ProfileIndex == profile)))
                {
                    break;
                }
            }

            SetProfile(seat, profile);
        }

        private void SetProfile(Seat seat, int profile)
        {
            seat.ProfileIndex = profile;
            var definition = _host.MetaDefinition;
            seat.Meta = profile > 0 && definition != null ? GuestProfileSave.Peek(profile, definition.CreateDefaultSaveData()) : null;

            if (!IsPickable(seat, seat.ClassIndex))
            {
                seat.ClassIndex = FirstUnlocked(seat, seat.ClassIndex, 1);
            }

            FillWeapons(seat);
        }

        // A host-profile seat (P1, or a guest without a profile of its own) offers the host's weapons.
        private void FillWeapons(Seat seat)
        {
            var definition = _host.MetaDefinition;
            seat.Weapon.Fill(definition != null ? definition.UpgradeWeapons : null, seat.Meta ?? _host.MetaSave, definition);
        }

        private CharacterData ClassAt(int index) => index >= 0 && index < _classes.Count ? _classes[index] : null;

        // A seat's class at launch: its own, or a random unlocked one for the Random card.
        private string ResolveClassId(Seat seat, int index)
        {
            if (index != RandomIndex)
            {
                return ClassAt(index) != null ? ClassAt(index).CharacterId : string.Empty;
            }

            var unlocked = new List<int>();

            for (var candidate = 0; candidate < _classes.Count; candidate++)
            {
                if (IsPickable(seat, candidate))
                {
                    unlocked.Add(candidate);
                }
            }

            return unlocked.Count > 0 ? _classes[unlocked[Random.Range(0, unlocked.Count)]].CharacterId : string.Empty;
        }

        public static bool IsOpen { get; private set; }

        private readonly List<Seat> _seats = new List<Seat>();
        private readonly List<CharacterData> _classes = new List<CharacterData>();
        private readonly List<bool> _unlocked = new List<bool>();
        private readonly Dictionary<string, Sprite> _portraits = new Dictionary<string, Sprite>();
        private MainMenuRouteTargetController _host;
        private bool _resume;
        private bool _endless;
        private int _heat;
        private float _startTimer = -1f;
        private int _openedFrame;

        private GameObject _root;
        private Text _title;
        private Text _mode;
        private Text _footer;
        private Text _message;
        private SeatView[] _views;
        private ClassView[] _classViews;
        private MenuKit.Chip _modeChip;
        private MenuKit.Chip _heatChip;
        private MenuKit.Chip _inviteChip;
        private RectTransform _panel;
        private Font _font;

        public void Open(MainMenuRouteTargetController host, bool resume)
        {
            _host = host;

            // A second H (or reopening) while this copy already hosts goes back to that session, never a second lobby.
            _online = !resume && (Heartforge.Gameplay.Coop.Online.NetSession.IsHost || HostPending);
            _isClient = false;
            _resume = resume;
            _endless = false;
            _heat = 0;
            _startTimer = -1f;
            _seats.Clear();
            _classes.Clear();
            _unlocked.Clear();

            // Every class shows, as on New Run; a seat only ever stands on an unlocked one.
            foreach (var character in host.NewRunClasses)
            {
                if (character != null)
                {
                    _classes.Add(character);
                    _unlocked.Add(host.IsNewRunClassUnlocked(character));
                }
            }

            // P1: the device that confirmed the menu row.
            var reader = HeartforgeInputReader.FindPrimary();
            var host1 = new Seat { Claimed = true };

            if (reader != null && reader.IsUsingGamepad && Gamepad.current != null)
            {
                host1.Devices = new InputDevice[] { Gamepad.current };
            }
            else
            {
                host1.IsKeyboard = true;
                host1.Devices = KeyboardDevices();
            }

            host1.ClassIndex = FirstUnlocked(host1, Mathf.Max(0, _classes.FindIndex(character => character.CharacterId == host.SelectedClassId)), 1);
            FillWeapons(host1);
            _seats.Add(host1);

            if (resume)
            {
                foreach (var classId in host.SavedCoopClassIds)
                {
                    _seats.Add(new Seat { SavedClassId = classId, ClassIndex = Mathf.Max(0, _classes.FindIndex(character => character.CharacterId == classId)) });
                }

                _endless = host.SavedRunIsEndless;
            }

            EnsureBuilt();
            IsOpen = true;
            InputHold.GameplayLocked = true;
            _openedFrame = Time.frameCount;
            _root.SetActive(true);
            Render();
        }

        // ---- Online (COOP_ONLINE, owner 2026-11-23: "Online (test)" in the lobby) ---------------------
        // P1 hosts with X (H): a Steam lobby and Steam's invite in a Steam start, a development host on
        // port 7777 otherwise. The seats then come from the connected copies (Steam names); a client's
        // copy opens this lobby itself, picks its class and Ready, and starts when the host starts.
        private bool _online;
        private bool _isClient;
        private readonly List<Seat> _netSeats = new List<Seat>();

        // Until the host's own avatar exists (Steam lobby still being created) the local seat shows.
        private List<Seat> Shown => _online && _netSeats.Count > 0 ? _netSeats : _seats;

        // Playtest 2026-12-09 A3: Steam creates the lobby asynchronously, and the session only runs once it
        // exists - until then the lobby must not read "not running" as "the session ended".
        private const float HostPendingSeconds = 15f;
        private float _hostPendingUntil = -1f;

        private bool HostPending => _hostPendingUntil >= 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void HookOnline()
        {
            Heartforge.Gameplay.Coop.Online.NetSession.JoinedAsClient += () =>
            {
                var menu = FindFirstObjectByType<MainMenuRouteTargetController>();

                if (menu != null && !Heartforge.Gameplay.Coop.Online.NetSession.Rejoining)
                {
                    menu.gameObject.GetOrAdd<CoopLobby>().OpenAsClient(menu);
                }
            };

            // Step 8: the host let this player back into its running run - straight in, with this player's
            // own save of that run when there is one (its cards, loadout and Scrap), a fresh run otherwise
            // (it then catches up with the host's stage).
            Heartforge.Gameplay.Coop.Online.NetSession.RejoinRequested += (endless, heat, seed) =>
            {
                var menu = FindFirstObjectByType<MainMenuRouteTargetController>();

                if (menu == null)
                {
                    return;
                }

                var lobby = FindFirstObjectByType<CoopLobby>();

                if (lobby != null && IsOpen)
                {
                    lobby.Close();
                }

                var saves = Heartforge.SaveSystem.LocalProfileSaveManager.Instance;
                var run = saves != null ? saves.LoadRunSaveData() : null;
                var resume = run != null && run.HasActiveRun && run.NetRunSeed == seed;
                Debug.Log("[Net] rejoining the run with " + (resume ? "this player's save of it" : "a fresh run"));
                menu.StartCoopRun(endless, heat, resume, new List<string>());
            };

            Heartforge.Platform.SteamPlatform.OnlineLobbyFailed += () =>
            {
                var lobby = FindFirstObjectByType<CoopLobby>();

                if (lobby != null && lobby.HostPending)
                {
                    lobby.FailHost();
                }
            };

            // The host left while this copy waited in its lobby.
            Heartforge.Gameplay.Coop.Online.NetSession.HostLost += () =>
            {
                var lobby = FindFirstObjectByType<CoopLobby>();

                if (lobby != null && IsOpen && lobby._isClient)
                {
                    lobby.Close(false);
                }
            };
        }

        public void OpenAsClient(MainMenuRouteTargetController host)
        {
            Open(host, false);
            _online = true;
            _isClient = true;
            _seats.RemoveRange(1, _seats.Count - 1);
            Heartforge.Gameplay.Coop.Online.NetSession.RunStarted -= OnHostStartedRun;
            Heartforge.Gameplay.Coop.Online.NetSession.RunStarted += OnHostStartedRun;

            // A test client (-netautoready) is ready at once, so a session plays without hands.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-netautoready") >= 0)
            {
                _seats[0].Ready = true;
            }
        }

        private void StartOnlineHost()
        {
            _seats.RemoveRange(1, _seats.Count - 1);
            _online = true;
            _isClient = false;
            _startTimer = -1f;

            if (Heartforge.Platform.SteamPlatform.HostOnlineLobby())
            {
                _hostPendingUntil = Time.unscaledTime + HostPendingSeconds;
            }
            else
            {
                Heartforge.Gameplay.Coop.Online.NetSession.StartDevHost();
                NotificationPresenter.Show(LocalizationService.Resolve(
                    "Online host without Steam: development only (port 7777).",
                    "Online-Host ohne Steam: nur zum Entwickeln (Port 7777)."));
            }
        }

        private void FailHost()
        {
            _hostPendingUntil = -1f;

            if (!IsOpen || !_online)
            {
                return;
            }

            NotificationPresenter.Show(LocalizationService.Resolve(
                "The Steam lobby could not be created. Try again in a moment.",
                "Die Steam-Lobby konnte nicht erstellt werden. Versuch es gleich noch einmal."));
            Close(true);
        }

        // P1's own seat travels to the other copies; the host's also carries the mode and Heat.
        private void PushChoice()
        {
            var avatar = Heartforge.Gameplay.Coop.Online.NetAvatar.Local;

            if (avatar == null || _seats.Count == 0)
            {
                return;
            }

            var seat = _seats[0];
            var character = ClassAt(seat.ClassIndex);
            var sprite = character != null && !string.IsNullOrWhiteSpace(character.SpritePath) ? character.SpritePath : DefaultPortrait;
            avatar.SetLobbyChoice(character != null ? character.CharacterId : "random", sprite, seat.Ready);

            if (!_isClient)
            {
                avatar.SetMode(_endless, _heat);
            }
        }

        private void RebuildNetSeats()
        {
            _netSeats.Clear();
            var avatars = new List<Heartforge.Gameplay.Coop.Online.NetAvatar>(Heartforge.Gameplay.Coop.Online.NetAvatar.All);
            avatars.Sort((a, b) => a.Seat.CompareTo(b.Seat));

            foreach (var avatar in avatars)
            {
                var index = _classes.FindIndex(character => character.CharacterId == avatar.ClassId);
                _netSeats.Add(new Seat
                {
                    Claimed = true,
                    Ready = avatar.IsReady,
                    ClassIndex = index >= 0 ? index : RandomIndex,
                    Name = avatar.DisplayName,
                });
            }
        }

        private void OnHostStartedRun(bool endless, int heat)
        {
            Heartforge.Gameplay.Coop.Online.NetSession.RunStarted -= OnHostStartedRun;

            if (!IsOpen || _seats.Count == 0)
            {
                return;
            }

            var classId = ResolveClassId(_seats[0], _seats[0].ClassIndex);
            _host.SelectClassById(classId);
            Close();
            _host.StartCoopRun(endless, endless ? 0 : heat, false, new List<string>());
        }

        private void Close(bool leaveSession)
        {
            if (leaveSession && _online)
            {
                Heartforge.Gameplay.Coop.Online.NetSession.Stop();
            }

            _online = false;
            _isClient = false;
            _hostPendingUntil = -1f;
            Close();
        }

        private void Close()
        {
            IsOpen = false;
            InputHold.GameplayLocked = false;

            if (_root != null)
            {
                _root.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (IsOpen)
            {
                Close();
            }

            if (_root != null)
            {
                Destroy(_root);
            }
        }

        private static InputDevice[] KeyboardDevices()
        {
            var devices = new List<InputDevice>();

            if (Keyboard.current != null)
            {
                devices.Add(Keyboard.current);
            }

            if (Mouse.current != null)
            {
                devices.Add(Mouse.current);
            }

            return devices.ToArray();
        }

        // ---- Input ---------------------------------------------------------------------------------

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _openedFrame)
            {
                return;
            }

            if (_online)
            {
                if (Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
                {
                    _hostPendingUntil = -1f;
                }
                else if (HostPending && Time.unscaledTime >= _hostPendingUntil)
                {
                    FailHost();
                    return;
                }

                // The host went away, or the session ended elsewhere.
                if (!Heartforge.Gameplay.Coop.Online.NetSession.IsRunning && !HostPending)
                {
                    NotificationPresenter.Show(LocalizationService.Resolve("The online session ended.", "Die Online-Sitzung ist beendet."));
                    Close(false);
                    return;
                }

                RebuildNetSeats();
                PushChoice();
            }

            // Typing a chat line: the keys are the chat's. The Steam overlay (invite dialog) likewise: the B
            // that closes it must not also leave the lobby.
            if (Heartforge.Gameplay.Coop.Online.NetChat.IsCapturingInput || Heartforge.Platform.SteamPlatform.OverlayBlocksInput)
            {
                Render();
                return;
            }

            foreach (var pad in Gamepad.all)
            {
                ReadPad(pad);

                if (!IsOpen)
                {
                    return;
                }
            }

            ReadKeyboard();

            if (!IsOpen)
            {
                return;
            }

            TickStart();
            Render();
        }

        private void ReadPad(Gamepad pad)
        {
            var seat = SeatOf(pad);

            if (seat == null)
            {
                if (!_online && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
                {
                    Join(new InputDevice[] { pad }, false);
                }

                return;
            }

            var stick = pad.leftStick.ReadValue();
            var left = pad.dpad.left.wasPressedThisFrame || (stick.x < -0.6f && seat.LastStickX >= -0.6f);
            var right = pad.dpad.right.wasPressedThisFrame || (stick.x > 0.6f && seat.LastStickX <= 0.6f);
            var up = pad.dpad.up.wasPressedThisFrame || (stick.y > 0.6f && seat.LastStickY <= 0.6f);
            var down = pad.dpad.down.wasPressedThisFrame || (stick.y < -0.6f && seat.LastStickY >= -0.6f);
            seat.LastStickX = stick.x;
            seat.LastStickY = stick.y;
            Act(seat,
                pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame,
                pad.buttonEast.wasPressedThisFrame,
                left ? -1 : right ? 1 : 0,
                pad.leftShoulder.wasPressedThisFrame ? -1 : pad.rightShoulder.wasPressedThisFrame ? 1 : 0,
                up ? 1 : down ? -1 : 0,
                pad.buttonNorth.wasPressedThisFrame,
                pad.buttonWest.wasPressedThisFrame,
                pad.leftTrigger.wasPressedThisFrame ? -1 : pad.rightTrigger.wasPressedThisFrame ? 1 : 0);
        }

        private void ReadKeyboard()
        {
            var keyboard = Keyboard.current;

            if (keyboard == null)
            {
                return;
            }

            var seat = SeatOf(keyboard);
            var confirm = keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame;

            if (seat == null)
            {
                if (confirm && !_online)
                {
                    Join(KeyboardDevices(), true);
                }

                return;
            }

            Act(seat,
                confirm,
                keyboard.escapeKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame,
                keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame ? -1 : keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame ? 1 : 0,
                keyboard.qKey.wasPressedThisFrame ? -1 : keyboard.eKey.wasPressedThisFrame ? 1 : 0,
                keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame ? 1 : keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame ? -1 : 0,
                keyboard.iKey.wasPressedThisFrame,
                keyboard.hKey.wasPressedThisFrame,
                keyboard.rKey.wasPressedThisFrame ? -1 : keyboard.fKey.wasPressedThisFrame ? 1 : 0);
        }

        private Seat SeatOf(InputDevice device)
        {
            foreach (var seat in _seats)
            {
                if (seat.Claimed && System.Array.IndexOf(seat.Devices, device) >= 0)
                {
                    return seat;
                }
            }

            return null;
        }

        // A free seat, or in a resumed run the next saved seat nobody has taken yet.
        private void Join(InputDevice[] devices, bool keyboard)
        {
            if (keyboard && _seats.Exists(seat => seat.Claimed && seat.IsKeyboard))
            {
                return;
            }

            var free = _seats.Find(seat => !seat.Claimed);

            if (free == null)
            {
                if (_resume || _seats.Count >= CoopSession.MaxPlayers)
                {
                    return;
                }

                free = new Seat();
                _seats.Add(free);
                free.ClassIndex = FirstUnlocked(free, (_seats.Count - 1) % Mathf.Max(1, _classes.Count), 1);
                FillWeapons(free);
            }

            free.Claimed = true;
            free.Devices = devices;
            free.IsKeyboard = keyboard;
            free.Ready = false;
            _startTimer = -1f;

            // A new guest takes the first free profile; the autopilot's guests never do (Profile 2 rule).
            if (!_resume && !CoopSession.GuestProfilesBlocked)
            {
                StepProfile(free, 1);
            }
        }

        private void Act(Seat seat, bool confirm, bool cancel, int classStep, int modeStep, int heatStep, bool invite, bool hostOnline = false, int weaponStep = 0)
        {
            var isHost = seat == _seats[0];

            if (hostOnline && isHost && !_online && !_resume)
            {
                StartOnlineHost();
                return;
            }

            // Online, B leaves the session (an unready host closes it for everyone).
            if (cancel && _online && isHost && !seat.Ready)
            {
                Close(true);
                return;
            }

            if (confirm)
            {
                seat.Ready = !seat.Ready;
                _startTimer = -1f;
            }

            if (cancel)
            {
                if (seat.Ready)
                {
                    seat.Ready = false;
                    _startTimer = -1f;
                }
                else if (isHost)
                {
                    Close();
                    return;
                }
                else
                {
                    Leave(seat);
                    return;
                }
            }

            // A resumed run keeps the classes it was saved with.
            if (classStep != 0 && !seat.Ready && !_resume && _classes.Count > 0)
            {
                var count = _classes.Count + 1;
                seat.ClassIndex = FirstUnlocked(seat, (seat.ClassIndex + classStep + count) % count, classStep);

                if (isHost && ClassAt(seat.ClassIndex) != null)
                {
                    _host.SelectClassById(ClassAt(seat.ClassIndex).CharacterId);
                }
            }

            // LT/RT (R/F) on the seat's own device: like the class, never in a resumed run (it keeps its saved
            // weapons). Online each copy starts with its own profile's New Run pick, so the row stays local.
            if (weaponStep != 0 && !seat.Ready && !_resume && !_online)
            {
                seat.Weapon.Step(weaponStep);
            }

            // A guest's Up/Down picks the profile they play from.
            if (!isHost && heatStep != 0 && !seat.Ready && !_resume && !CoopSession.GuestProfilesBlocked)
            {
                StepProfile(seat, heatStep < 0 ? 1 : -1);
            }

            if (!isHost || _resume)
            {
                return;
            }

            if (modeStep != 0 && _host.IsEndlessUnlocked)
            {
                _endless = !_endless;
            }

            if (heatStep != 0 && !_endless)
            {
                _heat = Mathf.Clamp(_heat + heatStep, 0, MaxHeat());
            }

            if (_isClient)
            {
                return;
            }

            if (invite && _online)
            {
                if (!Heartforge.Platform.SteamPlatform.ShowLobbyInvite())
                {
                    NotificationPresenter.Show(LocalizationService.Resolve(
                        "Steam invites need the game started through Steam.",
                        "Steam-Einladungen brauchen ein über Steam gestartetes Spiel."));
                }
            }
            else if (invite && !Heartforge.Platform.SteamPlatform.ShowRemotePlayInvite())
            {
                NotificationPresenter.Show(LocalizationService.Resolve(
                    "Remote Play Together needs the game started through Steam.",
                    "Remote Play Together braucht ein über Steam gestartetes Spiel."));
            }
        }

        // From index on in the step's direction, the first class the host's profile has unlocked.
        private int FirstUnlocked(Seat seat, int index, int step)
        {
            var count = _classes.Count + 1;

            for (var tries = 0; tries < count; tries++)
            {
                var candidate = ((index + tries * (step < 0 ? -1 : 1)) % count + count) % count;

                if (IsPickable(seat, candidate))
                {
                    return candidate;
                }
            }

            return 0;
        }

        private void Leave(Seat seat)
        {
            if (_resume)
            {
                seat.Claimed = false;
                seat.Devices = new InputDevice[0];
                seat.Ready = false;
            }
            else
            {
                _seats.Remove(seat);
            }

            _startTimer = -1f;
        }

        // HEAT_LEVELS in co-op (owner, 2026-11-23): up to the lowest ladder of the classes picked.
        private int MaxHeat()
        {
            var max = int.MaxValue;

            foreach (var seat in _seats)
            {
                if (!seat.Claimed || _classes.Count == 0)
                {
                    continue;
                }

                // A Random seat can land on any unlocked class: only the Heat all of them reached.
                for (var index = 0; index < _classes.Count; index++)
                {
                    if (seat.ClassIndex == index || (seat.ClassIndex == RandomIndex && IsPickable(seat, index)))
                    {
                        max = Mathf.Min(max, HeatFor(seat, _classes[index].CharacterId));
                    }
                }
            }

            return max == int.MaxValue ? 0 : max;
        }

        // Online, the host starts when every connected copy is ready; a client waits for the host.
        private bool CanStart => _online
            ? !_isClient && _netSeats.Count >= 2 && _netSeats.TrueForAll(seat => seat.Ready)
            : _seats.Count >= 2 && _seats.TrueForAll(seat => seat.Claimed && seat.Ready);

        private void TickStart()
        {
            _heat = Mathf.Min(_heat, MaxHeat());

            if (!CanStart)
            {
                _startTimer = -1f;
                return;
            }

            _startTimer = _startTimer < 0f ? StartDelay : _startTimer - Time.unscaledDeltaTime;

            if (_startTimer <= 0f)
            {
                Launch();
            }
        }

        private void Launch()
        {
            if (_online)
            {
                LaunchOnline();
                return;
            }

            var seats = new List<CoopSession.Seat>();
            var guestClasses = new List<string>();

            for (var index = 0; index < _seats.Count; index++)
            {
                var classId = _resume && index > 0 && !string.IsNullOrEmpty(_seats[index].SavedClassId)
                    ? _seats[index].SavedClassId
                    : ResolveClassId(_seats[index], _seats[index].ClassIndex);

                if (index == 0 && _seats[index].ClassIndex == RandomIndex)
                {
                    _host.SelectClassById(classId);
                }
                seats.Add(SessionSeat(index, _seats[index].Devices, classId, _seats[index].Weapon, _seats[index].ProfileIndex));

                if (!_resume)
                {
                    RememberWeapon(index, _seats[index]);
                }

                if (index > 0)
                {
                    guestClasses.Add(classId);
                }
            }

            CoopSession.Begin(seats);
            Close();
            _host.StartCoopRun(_endless, _endless ? 0 : _heat, _resume, guestClasses);
        }

        // B1: one seat's entry carries its own row's weapon (P1's reaches its slot through the saved pick).
        public static CoopSession.Seat SessionSeat(int index, InputDevice[] devices, string classId, StartWeaponRow weapon, int profileIndex)
        {
            return new CoopSession.Seat(index, devices, classId) { StartWeaponId = weapon != null ? weapon.SelectedId : string.Empty, ProfileIndex = profileIndex };
        }

        // The pick is kept where the New Run panel keeps it: P1's in the host's profile, a guest's in its own.
        // A guest on the host's profile keeps nothing, or it would overwrite P1's pick.
        private void RememberWeapon(int index, Seat seat)
        {
            var weaponId = seat.Weapon.SelectedId;

            if (index == 0)
            {
                _host.SavePreferredStartWeaponId(weaponId);
                return;
            }

            if (seat.ProfileIndex > 0 && seat.Meta != null && !string.IsNullOrEmpty(weaponId) && seat.Meta.PreferredStartWeaponId != weaponId)
            {
                seat.Meta.SetPreferredStartWeaponId(weaponId);
                new GuestProfileSave(seat.ProfileIndex, null).SaveMetaProgressionSaveData(seat.Meta);
            }
        }

        // The host's run for everyone: the clients start their copies as followers (step 3).
        private void LaunchOnline()
        {
            var classId = ResolveClassId(_seats[0], _seats[0].ClassIndex);
            _host.SelectClassById(classId);
            var seed = UnityEngine.Random.Range(1, int.MaxValue);
            Heartforge.Gameplay.Shared.ArenaLayoutRuntime.SharedSeed = seed;
            Heartforge.Gameplay.Coop.Online.NetRoster.Capture();
            Heartforge.Gameplay.Coop.Online.NetAvatar.Local?.StartRunRpc(_endless, _endless ? 0 : _heat, seed, MainMenuRouteTargetController.NewRunStartStage);
            Close();
            _host.StartCoopRun(_endless, _endless ? 0 : _heat, false, new List<string>());
        }

        // ---- View ----------------------------------------------------------------------------------

        private void EnsureBuilt()
        {
            if (_root != null)
            {
                return;
            }

            _root = new GameObject("CoopLobby");
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4500;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = _root.GetComponent<RectTransform>();
            _font = UIFontResolver.Resolve();
            var dim = MenuKit.AddImage(root, null, new Color(0f, 0f, 0f, 0.72f));
            MenuKit.Stretch(dim.rectTransform);

            _panel = MenuKit.AddGroup(root, "Panel");
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            MenuKit.AddWell(_panel, 0f, 0f, PanelWidth, PanelHeight, out var plate).color = MenuKit.Accent;

            // Opaque: the main menu's lines must not show through the lobby.
            plate.color = MenuKit.WithAlpha(plate.color, 1f);
            _title = MenuKit.AddText(_panel, _font, 44, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, Side, 26f, PanelWidth - Side * 2f, 56f);
            _message = MenuKit.AddText(_panel, _font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 82f, PanelWidth - Side * 2f, 30f);
            BuildClassRow();
            BuildSeats();
            _modeChip = new MenuKit.Chip(_panel, _font, 22);
            _heatChip = new MenuKit.Chip(_panel, _font, 22);
            _inviteChip = new MenuKit.Chip(_panel, _font, 22);
            _footer = MenuKit.AddText(_panel, _font, 20, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, Side, PanelHeight - 76f, PanelWidth - Side * 2f, 44f);
            _footer.supportRichText = true;
            _root.SetActive(false);
        }

        private float ClassWidth => Mathf.Min(200f, (PanelWidth - Side * 2f - ClassGap * _classes.Count) / (_classes.Count + 1));

        private void BuildClassRow()
        {
            _classViews = new ClassView[_classes.Count + 1];
            var width = ClassWidth;

            for (var index = 0; index < _classViews.Length; index++)
            {
                var left = Side + index * (width + ClassGap);
                var view = new ClassView();
                view.Outline = MenuKit.AddWell(_panel, left, ClassTop, width, ClassHeight, out _);
                view.Portrait = MenuKit.AddImage(_panel, null, Color.white);
                view.Portrait.preserveAspect = true;
                MenuKit.Place(view.Portrait.rectTransform, left + 24f, ClassTop + 18f, width - 48f, ClassHeight - 82f);
                view.Name = MenuKit.AddText(_panel, _font, 24, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, left, ClassTop + ClassHeight - 62f, width, 34f);
                view.Locked = MenuKit.AddText(_panel, _font, 16, FontStyle.Normal, TextAnchor.MiddleCenter, MenuKit.Dim, left, ClassTop + ClassHeight - 32f, width, 24f);
                view.Mark = MenuKit.AddText(_panel, _font, 72, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Secondary, left, ClassTop + 18f, width, ClassHeight - 82f);
                view.Markers = new MenuKit.Chip[CoopSession.MaxPlayers];

                for (var marker = 0; marker < view.Markers.Length; marker++)
                {
                    view.Markers[marker] = new MenuKit.Chip(_panel, _font, 18);
                }

                _classViews[index] = view;
            }
        }

        private void BuildSeats()
        {
            _views = new SeatView[CoopSession.MaxPlayers];
            var gap = (PanelWidth - Side * 2f - CoopSession.MaxPlayers * SeatWidth) / (CoopSession.MaxPlayers - 1);

            for (var index = 0; index < _views.Length; index++)
            {
                var left = Side + index * (SeatWidth + gap);
                var view = new SeatView();
                view.Outline = MenuKit.AddWell(_panel, left, SeatTop, SeatWidth, SeatHeight, out _);
                view.Portrait = MenuKit.AddImage(_panel, null, Color.white);
                view.Portrait.preserveAspect = true;
                MenuKit.Place(view.Portrait.rectTransform, left + 16f, SeatTop + 25f, 100f, 100f);
                view.Title = MenuKit.AddText(_panel, _font, 26, FontStyle.Bold, TextAnchor.MiddleLeft, CoopSession.Colours[index], left + 130f, SeatTop + 16f, 120f, 34f);
                view.Status = MenuKit.AddText(_panel, _font, 20, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Dim, left + 150f, SeatTop + 16f, SeatWidth - 170f, 34f);
                view.ClassName = MenuKit.AddText(_panel, _font, 26, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, left + 130f, SeatTop + 54f, SeatWidth - 146f, 36f);
                view.ClassName.supportRichText = true;
                view.Weapon = MenuKit.AddText(_panel, _font, 18, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, left + 130f, SeatTop + 88f, SeatWidth - 146f, 26f);
                view.Weapon.supportRichText = true;
                view.Device = MenuKit.AddText(_panel, _font, 18, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, left + 130f, SeatTop + 114f, SeatWidth - 146f, 28f);
                view.Device.supportRichText = true;
                _views[index] = view;
            }
        }

        private Sprite Portrait(CharacterData character)
        {
            var path = character != null && !string.IsNullOrWhiteSpace(character.SpritePath) ? character.SpritePath : DefaultPortrait;

            if (!_portraits.TryGetValue(path, out var sprite) || sprite == null)
            {
                sprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(path);
                _portraits[path] = sprite;
            }

            return sprite;
        }

        // The keys of the device a seat holds - only that device's, as everywhere else.
        private static string Keys(Seat seat, string pad, string keyboard) => CardScreenGlyphs.Paint(seat != null && seat.IsKeyboard ? keyboard : pad);

        private void Render()
        {
            _title.text = _resume ? LocalizationService.Resolve("CO-OP  ·  CONTINUE", "KOOP  ·  FORTSETZEN") : LocalizationService.Resolve("CO-OP", "KOOP");
            var keyboardFree = !_seats.Exists(seat => seat.Claimed && seat.IsKeyboard);
            _message.text = _startTimer >= 0f
                ? LocalizationService.Resolve("Starting...", "Startet...")
                : _isClient ? LocalizationService.Resolve("ONLINE (test)  ·  your class and Ready - the host starts the run  ·  chat: T or right stick",
                    "ONLINE (Test)  ·  deine Klasse und Bereit - der Gastgeber startet den Run  ·  Chat: T oder rechter Stick")
                : _online && HostPending ? LocalizationService.Resolve("ONLINE (test)  ·  creating the Steam lobby...", "ONLINE (Test)  ·  Steam-Lobby wird erstellt...")
                : _online ? LocalizationService.Resolve("ONLINE (test)  ·  invite friends with Y / I  ·  everyone Ready starts  ·  chat: T or right stick",
                    "ONLINE (Test)  ·  Freunde mit Y / I einladen  ·  sind alle bereit, startet es  ·  Chat: T oder rechter Stick")
                : _resume
                    ? LocalizationService.Resolve("early access  ·  every saved player takes their seat on their own device",
                        "Early Access  ·  jeder gespeicherte Spieler nimmt seinen Platz auf seinem eigenen Gerät")
                    : LocalizationService.Resolve("early access  ·  2-3 players  ·  any gamepads, one keyboard  ·  everyone Ready starts the run",
                        "Early Access  ·  2-3 Spieler  ·  beliebige Gamepads, eine Tastatur  ·  sind alle bereit, startet der Run");
            RenderClassRow();
            RenderSeats(keyboardFree);
            RenderChips();
        }

        private void RenderClassRow()
        {
            var width = ClassWidth;

            for (var index = 0; index < _classViews.Length; index++)
            {
                var view = _classViews[index];
                var character = ClassAt(index);
                var left = Side + index * (width + ClassGap);
                var first = -1;
                var markerLeft = left + 8f;

                for (var seatIndex = 0; seatIndex < view.Markers.Length; seatIndex++)
                {
                    var seat = seatIndex < Shown.Count ? Shown[seatIndex] : null;

                    if (seat == null || !seat.Claimed || seat.ClassIndex != index)
                    {
                        view.Markers[seatIndex].Hide();
                        continue;
                    }

                    first = first < 0 ? seatIndex : first;
                    markerLeft = view.Markers[seatIndex].Show("P" + (seatIndex + 1) + (seat.Ready ? " ✓" : string.Empty), CoopSession.Colours[seatIndex], markerLeft, ClassTop - 34f) + 6f;
                }

                view.Outline.color = first >= 0 ? CoopSession.Colours[first] : MenuKit.EdgeColor;

                if (character == null)
                {
                    view.Portrait.enabled = false;
                    view.Mark.text = "?";
                    view.Name.text = LocalizationService.Resolve("Random", "Zufall");
                    view.Name.color = MenuKit.Ink;
                    view.Locked.text = string.Empty;
                    continue;
                }

                view.Mark.text = string.Empty;
                view.Portrait.sprite = Portrait(character);
                view.Portrait.enabled = view.Portrait.sprite != null;
                view.Portrait.color = _unlocked[index] ? character.Tint : new Color(0.25f, 0.27f, 0.32f, 0.85f);
                view.Name.text = character.DisplayName;
                view.Name.color = _unlocked[index] ? MenuKit.Ink : MenuKit.Dim;
                view.Locked.text = _unlocked[index] ? string.Empty : LocalizationService.Resolve("locked", "gesperrt");
            }
        }

        private void RenderSeats(bool keyboardFree)
        {
            for (var index = 0; index < _views.Length; index++)
            {
                var view = _views[index];
                var seat = index < Shown.Count ? Shown[index] : null;
                view.Title.text = "P" + (index + 1);
                var character = seat != null ? ClassAt(seat.ClassIndex) : null;
                view.Portrait.sprite = character != null ? Portrait(character) : null;
                view.Portrait.enabled = view.Portrait.sprite != null;
                view.Portrait.color = character != null ? (seat.Claimed ? character.Tint : MenuKit.WithAlpha(character.Tint, 0.4f)) : Color.white;

                if (seat == null)
                {
                    view.Outline.color = MenuKit.EdgeColor;
                    view.ClassName.text = _resume ? string.Empty : LocalizationService.Resolve("Join: ", "Beitreten: ")
                        + CardScreenGlyphs.Paint("A") + (keyboardFree ? "  ·  " + CardScreenGlyphs.Paint("Enter") : string.Empty);
                    view.Device.text = string.Empty;
                    view.Weapon.text = string.Empty;
                    view.Status.text = string.Empty;
                    continue;
                }

                view.Outline.color = seat.Claimed ? CoopSession.Colours[index] : MenuKit.EdgeColor;
                view.ClassName.text = character != null ? character.DisplayName
                    : seat.ClassIndex == RandomIndex ? LocalizationService.Resolve("Random  ?", "Zufall  ?") : "-";
                // The keys sit on the seat's own line; the footer has no room for another entry.
                var weapon = seat.Weapon.Selected;
                view.Weapon.text = _resume || _online || !seat.Claimed || weapon == null ? string.Empty
                    : seat.Weapon.Options.Count > 1 ? Keys(seat, "LT", "R") + "  " + weapon.DisplayName + "  " + Keys(seat, "RT", "F")
                    : weapon.DisplayName;
                view.Device.text = !seat.Claimed
                    ? LocalizationService.Resolve("saved seat - take it: ", "gespeicherter Platz - übernehmen: ") + CardScreenGlyphs.Paint("A")
                    : _online ? (string.IsNullOrEmpty(seat.Name) ? LocalizationService.Resolve("online", "online") : seat.Name) + "  ·  online"
                    : (seat.IsKeyboard ? LocalizationService.Resolve("Keyboard", "Tastatur") : LocalizationService.Resolve("Gamepad", "Gamepad"))
                        + "  ·  " + (index == 0 ? ProfileSelection.DisplayName(ProfileSelection.ActiveIndex)
                            : seat.ProfileIndex > 0 ? ProfileSelection.DisplayName(seat.ProfileIndex)
                            : LocalizationService.Resolve("host's profile", "Profil des Gastgebers"));
                view.Status.text = !seat.Claimed ? string.Empty
                    : seat.Ready ? LocalizationService.Resolve("READY", "BEREIT")
                    : LocalizationService.Resolve("not ready", "nicht bereit");
                view.Status.color = seat.Ready ? MenuKit.Better : MenuKit.Secondary;
            }
        }

        private void RenderChips()
        {
            var host = _seats.Count > 0 ? _seats[0] : null;
            var modeLabel = _endless ? "Endless" : LocalizationService.Resolve("Run", "Run");
            var left = _modeChip.Show("◄  " + modeLabel + "  ►", MenuKit.Accent, Side, ChipTop) + 16f;
            var heatText = _endless
                ? LocalizationService.Resolve("no Heat in Endless", "keine Hitze in Endless")
                : (_heat > 0 ? Heartforge.Gameplay.Waves.HeatRules.Label(_heat) : LocalizationService.Resolve("no Heat", "keine Hitze"))
                    + "   (max " + MaxHeat() + ")";
            left = _heatChip.Show(heatText, MenuKit.Secondary, left, ChipTop) + 16f;
            _inviteChip.Show(_online
                    ? Keys(host, "Y", "I") + "  " + LocalizationService.Resolve("Invite to the online game", "Ins Online-Spiel einladen")
                    : Keys(host, "Y", "I") + "  " + LocalizationService.Resolve("Remote Play", "Remote Play") + "   " + Keys(host, "X", "H") + "  " + LocalizationService.Resolve("Host online (test)", "Online hosten (Test)"),
                MenuKit.Secondary, left, ChipTop);
            _footer.text = CardScreenGlyphs.Join(
                Keys(host, "◄ ►", "← →") + LocalizationService.Resolve(" Class", " Klasse"),
                Keys(host, "A", "Enter") + LocalizationService.Resolve(" Ready", " Bereit"),
                Keys(host, "B", "Esc") + LocalizationService.Resolve(" Leave", " Verlassen"),
                Keys(host, "LB RB", "Q E") + LocalizationService.Resolve(" Run / Endless (P1)", " Run / Endless (P1)"),
                Keys(host, "▲ ▼", "↑ ↓") + LocalizationService.Resolve(" Heat (P1) · profile (P2, P3)", " Hitze (P1) · Profil (P2, P3)"));
        }

#if UNITY_EDITOR
        // Autopilot: how many seats are taken and ready.
        public static string DebugDescribe(CoopLobby lobby)
        {
            if (lobby == null)
            {
                return "closed";
            }

            var parts = new List<string>();

            foreach (var seat in lobby._seats)
            {
                parts.Add((seat.Claimed ? seat.IsKeyboard ? "kb" : "pad" : "free") + (seat.Ready ? "+ready" : string.Empty));
            }

            return string.Join(",", parts) + (lobby._startTimer >= 0f ? " starting" : string.Empty);
        }

        // Autopilot `coopmenuN`: every seat's start-weapon row ("P1=weapon_rapid P2=...").
        public static string DebugWeapons(CoopLobby lobby)
        {
            var parts = new List<string>();

            for (var index = 0; lobby != null && index < lobby._seats.Count; index++)
            {
                parts.Add("P" + (index + 1) + "=" + lobby._seats[index].Weapon.SelectedId + "(of " + lobby._seats[index].Weapon.Options.Count + ")");
            }

            return string.Join(" ", parts);
        }
#endif
    }
}
