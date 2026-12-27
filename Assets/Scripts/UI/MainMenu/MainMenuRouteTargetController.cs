using System;
using System.Collections.Generic;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Heartforge.UI.MainMenu
{
    public sealed partial class MainMenuRouteTargetController : MonoBehaviour, IMainMenuRouteTargetController, IRecordsViewSource
    {
        [SerializeField] private MainMenuController _mainMenuController;
        [SerializeField] private MainMenuRouteExecutionData _executionData;
        [SerializeField] private UnityEngine.Object _saveManagerSource;
        [SerializeField] private UnityEngine.Object _settingsTargetSource;
        [SerializeField] private UnityEngine.Object _metaProgressionTargetSource;
        [SerializeField] private MetaProgressionService _metaProgressionService;

        // Debug stage-select (2026-09-16 playtest request): lets a "New Run" start directly on a
        // chosen stage instead of always Stage 1, so Stage 2+ content is reachable without playing
        // through everything before it every time. Only active in the Editor or a debug build
        // (Debug.isDebugBuild) - never visible or reachable in a shipping build. WaveManager.
        // ResolveStageDataForSave() safely falls back to Stage 1 for any index that doesn't resolve
        // to a real StageData asset, so cycling past however many stages actually exist is harmless.
        private const int DebugMaxStageIndex = 5;
        private static int _debugStartStageIndex = 1;

        private static bool IsDebugModeAvailable => Application.isEditor || Debug.isDebugBuild;

        private IMainMenuInteractiveRouteTarget _activeTarget;
        private MainMenuRoutePanelData _activePanelData;
        private MainMenuRoute? _pendingPanelRoute;

        public event Action RouteTargetChanged;

        public bool IsRouteTargetOpen => (_activeTarget != null && _activeTarget.IsOpen) || _activePanelData != null;

        public MainMenuRoutePanelData ActivePanelData => _activePanelData;

        // Playtest 0.2.4: right click is Back on the Progression screen too (Settings keeps it for
        // stepping a value back).
        public bool IsProgressionOpen => _activeTarget != null && _activeTarget.IsOpen && ReferenceEquals(_activeTarget, MetaProgressionTarget);

        private ISaveManager SaveManager => SaveManagerResolver.Resolve(_saveManagerSource);

        private IMainMenuInteractiveRouteTarget SettingsTarget => _settingsTargetSource as IMainMenuInteractiveRouteTarget;

        private IMainMenuInteractiveRouteTarget MetaProgressionTarget => _metaProgressionTargetSource as IMainMenuInteractiveRouteTarget;

        public bool TryHandleNavigation(Vector2 navigationInput)
        {
            if (_profileRenaming)
            {
                if (_profileRenameByPad)
                {
                    MoveNameKey(navigationInput);
                }

                return true;
            }

            if (_activeTarget != null && _activeTarget.IsOpen)
            {
                return _activeTarget.TryHandleNavigation(navigationInput);
            }

            if (_activePanelData != null && _pendingPanelRoute == MainMenuRoute.Records)
            {
                return TryNavigateRecords(navigationInput);
            }

            if (GuidedQuestionShown)
            {
                return Mathf.Abs(navigationInput.x) >= 0.5f && TrySetGuidedFocus(navigationInput.x > 0f);
            }

            // The premise page has nothing to move between.
            if (_showingPremise && _pendingPanelRoute == MainMenuRoute.NewRun)
            {
                return false;
            }

            // MAIN_MENU_2026-10-26: New Run, Profiles and Quit are cards and buttons now, moved
            // between in both directions.
            if (_activePanelData != null && _pendingPanelRoute == MainMenuRoute.NewRun)
            {
                return TryNavigateNewRun(navigationInput);
            }

            if (_activePanelData != null && _pendingPanelRoute == MainMenuRoute.Profile)
            {
                return TryNavigateProfiles(navigationInput);
            }

            if (_activePanelData != null && _pendingPanelRoute == MainMenuRoute.Quit)
            {
                return TryNavigateQuit(navigationInput);
            }

            // Every other panel the route panel shows is static text.
            return false;
        }

        private int _profileRowIndex;

        public bool TrySelectPanelRow(int index)
        {
            if (_activePanelData == null || index < 0)
            {
                return false;
            }

            if (_pendingPanelRoute == MainMenuRoute.Profile)
            {
                return TrySelectProfileCard(index);
            }

            if (_pendingPanelRoute == MainMenuRoute.Records && _recordsTab == 2)
            {
                return TrySelectRecordsLog(index);
            }

            if (_pendingPanelRoute == MainMenuRoute.NewRun && !_showingPremise)
            {
                if (index >= _startWeaponOptions.Count || index == _startWeaponRowIndex)
                {
                    return false;
                }

                _startWeaponRowIndex = index;
                RouteTargetChanged?.Invoke();
                return true;
            }

            return false;
        }

        public int ActivePanelSelectedIndex
        {
            get
            {
                if (_activePanelData == null)
                {
                    return -1;
                }

                if (_pendingPanelRoute == MainMenuRoute.Profile)
                {
                    return _profileRowIndex;
                }

                if (_pendingPanelRoute == MainMenuRoute.Records)
                {
                    return _recordsTab == 2 ? _recordsLogIndex : -1;
                }

                return _pendingPanelRoute == MainMenuRoute.NewRun && !_showingPremise && _startWeaponOptions.Count > 0 ? _startWeaponRowIndex : -1;
            }
        }

        // Deleting a profile is two presses on purpose: the first arms it, the second does it, and
        // moving the selection disarms it again.
        public bool TryHandleTabSwitch(int direction)
        {
            // Deleting a profile is its own row now, held for two seconds (P3-1), not a shoulder
            // button pressed twice; the shoulder buttons do nothing on the profile cards.
            if (_activePanelData != null && _pendingPanelRoute == MainMenuRoute.Profile)
            {
                return true;
            }

            if (_activePanelData != null && _pendingPanelRoute == MainMenuRoute.Records)
            {
                TrySelectRecordsTab(_recordsTab + (direction < 0 ? -1 : 1));
                return true;
            }

            if (_activePanelData != null && _pendingPanelRoute == MainMenuRoute.NewRun && !_showingPremise)
            {
                return TryCycleCharacter(direction < 0 ? -1 : 1);
            }

            if (_activeTarget is Heartforge.Settings.SettingsRouteTargetController settings && settings.IsOpen)
            {
                settings.SwitchTab(direction);
                return true;
            }

            if (_activeTarget is MetaProgression.MetaProgressionRouteTargetController progression && progression.IsOpen)
            {
                progression.SwitchTab(direction);
                return true;
            }

            return false;
        }

        // B11: the starting-weapon list, plus the overwrite warning when there is a run to lose.
        private string[] BuildStartWeaponLines()
        {
            if (_startWeaponOptions.Count == 0)
            {
                RefreshStartWeaponOptions();
            }

            var warning = HasContinueRun() ? 1 : 0;
            var lines = new string[_startWeaponOptions.Count + warning];

            for (var index = 0; index < _startWeaponOptions.Count; index++)
            {
                var weapon = _startWeaponOptions[index];
                // Name plus one short stat line: the full summary wrapped into three lines per
                // weapon and the rows ran into each other (playtest 2026-09-22, "New Run window not
                // readable").
                lines[index] = weapon != null ? weapon.DisplayName + "   " + DescribeStartWeapon(weapon) : "?";
            }

            if (warning > 0)
            {
                lines[lines.Length - 1] = LocalizationService.Resolve(
                    "Starting a new run overwrites the run you can continue.",
                    "Ein neuer Run überschreibt den fortsetzbaren Run.");
            }

            return lines;
        }

        // The Records screen (run history D7-1) reuses the route panel; its Runs tab is the
        // dashboard RecordsDashboardView draws since MAIN_MENU_2026-10-26 P6-1.

        // ---- Records: card collection (playtest 2026-09-29) -----------------------------------
        //
        // "I would like to have in Records an overview of all cards - blurred if not collected,
        // clear if collected once." Two tabs: the run history as before, and a grid of every card
        // in the pool. The state lives here so controller, keyboard and mouse agree about it; the
        // route panel presenter only draws it.

        public const int RecordsCardColumns = 11;

        private readonly System.Collections.Generic.List<RecordsCardEntry> _recordsCards =
            new System.Collections.Generic.List<RecordsCardEntry>();

        private int _recordsTab;
        private int _recordsCardIndex;

        public MainMenuRoute? ActivePanelRoute => _activePanelData != null ? _pendingPanelRoute : null;

        public int RecordsTab => _recordsTab;

        public System.Collections.Generic.IReadOnlyList<RecordsCardEntry> RecordsCards => _recordsCards;

        public int RecordsSelectedCard => _recordsTab == 1 && _recordsShown.Count > 0 ? _recordsCardIndex : -1;

        public int RecordsCollectedCount
        {
            get
            {
                var count = 0;

                for (var index = 0; index < _recordsCards.Count; index++)
                {
                    if (_recordsCards[index].Collected && _recordsCards[index].Card.CountsForCollection)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool TrySelectRecordsTab(int tab)
        {
            var clamped = Mathf.Clamp(tab, 0, RecordsTabCount - 1);

            if (_activePanelData == null || _pendingPanelRoute != MainMenuRoute.Records || clamped == _recordsTab)
            {
                return false;
            }

            _recordsTab = clamped;
            _recordsCardOpen = false;
            UpdateCreditsMusic();

            if (clamped == RecordsEndlessTab)
            {
                Heartforge.Platform.SteamPlatform.RefreshEndlessBoard();
            }

            RouteTargetChanged?.Invoke();
            return true;
        }

        // ---- Records > Endless (ENDLESS_RUN_2026-11-17, playtest Q9) ----------------------------
        private const int RecordsEndlessTab = 4;
        private const int RecordsEndlessViewCount = 3;
        private int _recordsEndlessView;

        public int RecordsEndlessView => _recordsEndlessView;

        public bool TrySelectRecordsEndlessView(int view)
        {
            var clamped = Mathf.Clamp(view, 0, RecordsEndlessViewCount - 1);

            if (_activePanelData == null || _pendingPanelRoute != MainMenuRoute.Records || _recordsTab != RecordsEndlessTab || clamped == _recordsEndlessView)
            {
                return false;
            }

            _recordsEndlessView = clamped;
            Heartforge.Platform.SteamPlatform.RefreshEndlessBoard();
            RouteTargetChanged?.Invoke();
            return true;
        }

        private void OnLeaderboardChanged()
        {
            if (_activePanelData != null && _pendingPanelRoute == MainMenuRoute.Records && _recordsTab == RecordsEndlessTab)
            {
                RouteTargetChanged?.Invoke();
            }
        }

        // ---- Records: Core Logs and credits (STORY_2026-09-30, S1-2) ---------------------------------

        private const int RecordsTabCount = 5;
        private int _recordsLogIndex;

        private Heartforge.Story.StoryData Story
        {
            get
            {
                var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
                return definition != null ? definition.Story : null;
            }
        }

        public int RecordsLogCount => Story != null && Story.CoreLogs != null ? Story.CoreLogs.Length : 0;

        public int RecordsLogUnlockedCount
        {
            get
            {
                var count = 0;

                for (var index = 0; index < RecordsLogCount; index++)
                {
                    if (IsLogUnlocked(index))
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public string RecordsSelectedLogText
        {
            get
            {
                if (_recordsTab != 2 || _recordsLogIndex < 0 || _recordsLogIndex >= RecordsLogCount)
                {
                    return string.Empty;
                }

                var entry = Story.CoreLogs[_recordsLogIndex];

                return IsLogUnlocked(_recordsLogIndex)
                    ? "<b>" + entry.Title.Text + "</b>   ·   " + entry.Text.Text
                    : LocalizationService.Resolve("Locked - ", "Gesperrt - ") + entry.UnlockHint.Text;
            }
        }

        private SaveSystem.MetaProgressionSaveData _logSave;
        private SaveSystem.StatisticsSaveData _logStatistics;

        // The save is read once when Records opens, not per row per frame.
        private void RefreshLogState()
        {
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            _logSave = SaveManager != null && definition != null ? SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData()) : null;
            _logStatistics = SaveManager != null ? SaveManager.LoadStatisticsSaveData(new SaveSystem.StatisticsSaveData()) : null;
        }

        private bool IsLogUnlocked(int index)
        {
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            return Story != null && index >= 0 && index < RecordsLogCount
                && Heartforge.Story.CoreLogRules.IsUnlocked(Story.CoreLogs[index], _logSave, _logStatistics, definition);
        }

        private bool TrySelectRecordsLog(int index)
        {
            if (_recordsTab != 2 || index < 0 || index >= RecordsLogCount || index == _recordsLogIndex)
            {
                return false;
            }

            _recordsLogIndex = index;
            RouteTargetChanged?.Invoke();
            return true;
        }

        private string[] BuildCoreLogLines()
        {
            var lines = new string[RecordsLogCount];

            for (var index = 0; index < lines.Length; index++)
            {
                lines[index] = IsLogUnlocked(index) ? Story.CoreLogs[index].Title.Text : "???";
            }

            return lines;
        }

        private string[] BuildCreditLines()
        {
            var credits = Story != null ? Story.Credits : null;

            if (credits == null)
            {
                return System.Array.Empty<string>();
            }

            var lines = new string[credits.Length];

            for (var index = 0; index < credits.Length; index++)
            {
                lines[index] = credits[index] != null ? credits[index].Text : string.Empty;
            }

            return lines;
        }

        // Audio 25 plays while the credits are open, and the menu music comes back when they close.
        private void UpdateCreditsMusic()
        {
            var showing = _activePanelData != null && _pendingPanelRoute == MainMenuRoute.Records && _recordsTab == 3;

            if (showing && Story != null && Story.CreditsLoop != null)
            {
                Heartforge.Audio.MusicStateController.PlayOverride(Story.CreditsLoop, Story.CreditsVolume);
            }
            else
            {
                Heartforge.Audio.MusicStateController.ClearOverride();
            }
        }

        public bool TrySelectRecordsCard(int index)
        {
            if (_recordsTab != 1 || index < 0 || index >= _recordsShown.Count || (index == _recordsCardIndex && _recordsFilterRow == 0))
            {
                return false;
            }

            _recordsCardIndex = index;
            _recordsFilterRow = 0;
            RouteTargetChanged?.Invoke();
            return true;
        }

        private bool TryNavigateRecords(Vector2 navigationInput)
        {
            if (_recordsTab == RecordsEndlessTab && Mathf.Abs(navigationInput.x) >= 0.5f)
            {
                return TrySelectRecordsEndlessView(_recordsEndlessView + (navigationInput.x > 0f ? 1 : -1));
            }

            if (_recordsTab == 2 && Mathf.Abs(navigationInput.y) >= 0.5f)
            {
                return TrySelectRecordsLog(Mathf.Clamp(_recordsLogIndex + (navigationInput.y > 0f ? -1 : 1), 0, Mathf.Max(0, RecordsLogCount - 1)));
            }

            if (_recordsTab != 1)
            {
                return false;
            }

            if (_recordsCardOpen)
            {
                return Mathf.Abs(navigationInput.x) >= 0.5f && TryStepRecordsCard(navigationInput.x > 0f ? 1 : -1);
            }

            if (_recordsFilterRow > 0 || _recordsShown.Count == 0)
            {
                return TryNavigateRecordsFilter(navigationInput);
            }

            var step = 0;

            if (Mathf.Abs(navigationInput.x) >= 0.5f)
            {
                step = navigationInput.x > 0f ? 1 : -1;
            }
            else if (Mathf.Abs(navigationInput.y) >= 0.5f)
            {
                step = navigationInput.y > 0f ? -RecordsCardColumns : RecordsCardColumns;
            }

            var next = Mathf.Abs(step) == RecordsCardColumns ? ResolveRecordsRowStep(_recordsCardIndex, step > 0 ? 1 : -1) : _recordsCardIndex + step;

            // Up from the top row leads to the filters above it.
            if (step == -RecordsCardColumns && next < 0)
            {
                return FocusRecordsFilterRow(2);
            }

            return step != 0 && next >= 0 && next < _recordsShown.Count && TrySelectRecordsCard(next);
        }

        // The class cards start a fresh row, so the grid has a gap before them; Up and Down move by
        // grid slot, not by list index, and land on the nearest card in the row above or below.
        public static int RecordsSlotOf(System.Collections.Generic.IReadOnlyList<RecordsCardEntry> cards, int index)
        {
            var firstClass = -1;

            for (var cursor = 0; cursor < cards.Count; cursor++)
            {
                if (cards[cursor].Card.IsClassCard)
                {
                    firstClass = cursor;
                    break;
                }
            }

            if (firstClass < 0 || index < firstClass)
            {
                return index;
            }

            var gap = (RecordsCardColumns - firstClass % RecordsCardColumns) % RecordsCardColumns;
            return index + gap;
        }

        private int ResolveRecordsRowStep(int index, int direction)
        {
            var targetSlot = RecordsSlotOf(_recordsShown, index) + direction * RecordsCardColumns;
            var best = -1;
            var bestDistance = int.MaxValue;

            // Integer division rounds towards zero, so a slot above the grid would read as its first row.
            if (targetSlot < 0)
            {
                return -1;
            }

            for (var candidate = 0; candidate < _recordsShown.Count; candidate++)
            {
                var slot = RecordsSlotOf(_recordsShown, candidate);

                if (slot / RecordsCardColumns != targetSlot / RecordsCardColumns)
                {
                    continue;
                }

                var distance = Mathf.Abs(slot - targetSlot);

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            return best;
        }

        // "Collected" comes from CardCollectionRecord, the same source the "collect every card"
        // quest reads, so the grid and the quest can never disagree.
        private void RefreshRecordsCards()
        {
            _recordsCards.Clear();
            _recordsShown.Clear();
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            var pool = definition != null ? definition.CardCollection : null;

            if (pool == null || pool.Cards == null)
            {
                return;
            }

            var collected = new System.Collections.Generic.HashSet<string>();
            CardCollectionRecord.ResolveCollectedIds(SaveManager, collected);

            for (var index = 0; index < pool.Cards.Length; index++)
            {
                var card = pool.Cards[index];

                if (card != null)
                {
                    _recordsCards.Add(new RecordsCardEntry(card, collected.Contains(card.CardId)));
                }
            }

            // Rarity bands read as rows of one colour; the name inside a band is stable. Class cards
            // (Open Topics 5 (a), 2026-10-07) come last, on a row of their own, and are counted
            // apart from the ones the collection quest counts.
            _recordsCards.Sort((left, right) =>
            {
                var byClass = left.Card.IsClassCard.CompareTo(right.Card.IsClassCard);

                if (byClass != 0)
                {
                    return byClass;
                }

                if (left.Card.IsClassCard && left.Card.RequiredCharacterId != right.Card.RequiredCharacterId)
                {
                    return string.CompareOrdinal(left.Card.RequiredCharacterId, right.Card.RequiredCharacterId);
                }

                var byRarity = left.Card.Rarity.CompareTo(right.Card.Rarity);
                return byRarity != 0 ? byRarity : string.CompareOrdinal(left.Card.DisplayName, right.Card.DisplayName);
            });
            FilterRecordsCards();
        }

        // The rows the route panel draws while the profile panel is open; null for every other
        // panel, which keeps showing its authored text.
        public string[] ActivePanelDetailLinesOverride
        {
            get
            {
                if (_activePanelData == null)
                {
                    return null;
                }

                if (_pendingPanelRoute == MainMenuRoute.NewRun)
                {
                    return _showingPremise ? BuildPremiseLines() : BuildStartWeaponLines();
                }

                if (_pendingPanelRoute == MainMenuRoute.Records)
                {
                    // The Runs tab is a dashboard and the Cards tab a grid; neither draws rows.
                    switch (_recordsTab)
                    {
                        case 2:
                            return BuildCoreLogLines();
                        case 3:
                            return BuildCreditLines();
                        default:
                            return System.Array.Empty<string>();
                    }
                }

                if (_pendingPanelRoute != MainMenuRoute.Profile)
                {
                    return null;
                }

                var lines = new string[ProfileSelection.ProfileCount];

                for (var index = 0; index < lines.Length; index++)
                {
                    var summary = ProfileSelection.Summarize(index + 1);
    
                    var active = index + 1 == ProfileSelection.ActiveIndex
                        ? LocalizationService.Resolve("  (active)", "  (aktiv)")
                        : string.Empty;

                    var detail = !summary.IsUsed
                        ? LocalizationService.Resolve("empty", "leer")
                        : summary.ProgressLabel
                            + "  ·  " + summary.Alloy + LocalizationService.Resolve(" Alloy", " Legierung")
                            + "  ·  " + summary.SkillPoints + " SP"
                            + (summary.HasRun
                                ? LocalizationService.Resolve("  ·  run in stage ", "  ·  Run in Stage ") + summary.RunStageIndex
                                : string.Empty);

                    lines[index] = ProfileSelection.DisplayName(index + 1) + active + "  -  " + detail;
                }

                return lines;
            }
        }

        // Debug-only: F9/F10 cycle the stage a fresh "New Run" starts on. Deliberately raw
        // Keyboard polling instead of the InputReader/Input Actions pipeline - this is a
        // development aid that must never consume or compete with real gameplay/menu input
        // bindings, and must compile out cleanly on the rare chance UnityEngine.InputSystem isn't
        // present, which a raw Keyboard check does not risk.
        //
        // Was [ and ] until 2026-09-19, which made this feature effectively non-existent for this
        // project's own developer: Keyboard.leftBracketKey/rightBracketKey address a US-layout
        // *physical* key position, which on the German QWERTZ keyboard actually in use is the "ü"
        // and "+" keys - so the advertised "[ / ]" hint named keys that are not on the keyboard.
        // Function keys occupy the same physical position on every layout, so F9/F10 are reachable
        // and printable regardless of locale.
        // Run end "Try again" (playtest 0.2.4): the next main menu starts a new run at once - the
        // profile's selected class, the same Heat and mode.
        private static bool s_retry;
        private static bool s_retryEndless;
        private static int s_retryHeat;

        public static void RequestRetry(bool endless, int heat)
        {
            s_retry = true;
            s_retryEndless = endless;
            s_retryHeat = heat;
        }

        private void Update()
        {
            if (s_retry)
            {
                s_retry = false;
                _endlessSelected = s_retryEndless;
                _coopHeat = s_retryEndless ? -1 : Mathf.Max(0, s_retryHeat);
                StartNewRun(MainMenuRoute.NewRun);
                _coopHeat = -1;
                return;
            }

            TickProfileDeleteHold();
            TickProfileRename();
            TickFirstStartName();

            if (!IsDebugModeAvailable || _activeTarget != null)
            {
                return;
            }

            var keyboard = UnityEngine.InputSystem.Keyboard.current;

            if (keyboard == null)
            {
                return;
            }

            if (keyboard.f9Key.wasPressedThisFrame)
            {
                SetDebugStartStageIndex(_debugStartStageIndex - 1);
            }
            else if (keyboard.f10Key.wasPressedThisFrame)
            {
                SetDebugStartStageIndex(_debugStartStageIndex + 1);
            }
        }

        // The Main Menu scene has no NotificationPresenter in it (that lives in the gameplay
        // scene), so the toast this used to rely on silently did nothing here - the debug mode gave
        // no feedback at all and read as "not available". Drawing the state directly makes it
        // self-evident that the mode exists, which key changes it, and what it is currently set to.
        private void OnGUI()
        {
            if (!IsDebugModeAvailable || Heartforge.DebugOverlay.Hidden)
            {
                return;
            }

            const float width = 430f;
            const float height = 24f;
            var rect = new Rect(8f, Screen.height - height - 8f, width, height);
            var previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.Box(rect, GUIContent.none);
            GUI.color = previousColor;
            GUI.Label(
                new Rect(rect.x + 8f, rect.y + 3f, width - 16f, height),
                "DEBUG  ·  New Run starts on Stage " + _debugStartStageIndex + " of " + DebugMaxStageIndex + "  ·  F9 / F10 to change");
        }

#if UNITY_EDITOR
        // Editor-only seam for DebugAutopilot, which cannot press F9/F10 because synthetic OS
        // input does not reach Unity's Input System. Sets exactly the same static the keys set.
        public static int DebugStartStageIndex => _debugStartStageIndex;

        public static void DebugSelectStartStageIndex(int stageIndex)
        {
            SetDebugStartStageIndex(stageIndex);
        }

        // Autopilot: open a route exactly as confirming its menu entry would.
        public void DebugOpenRoute(MainMenuRoute route)
        {
            OnRouteConfirmed(route);
        }
#endif

        private static void SetDebugStartStageIndex(int stageIndex)
        {
            _debugStartStageIndex = ((stageIndex - 1 + DebugMaxStageIndex) % DebugMaxStageIndex) + 1;
            NotificationPresenter.Show("Debug: New Run will start on Stage " + _debugStartStageIndex + " (F9 / F10 to change)");
        }

        private void OnEnable()
        {
            if (_mainMenuController == null)
            {
                enabled = false;
                return;
            }

            HookTarget(SettingsTarget);

            if (SettingsTarget is Heartforge.Settings.SettingsRouteTargetController settings)
            {
                settings.PlayTutorial = () => BeginNewRunRoute(MainMenuRoute.Tutorial);
            }

            HookTarget(MetaProgressionTarget);
            _mainMenuController.RouteConfirmed += OnRouteConfirmed;
            Heartforge.Platform.SteamPlatform.LeaderboardChanged += OnLeaderboardChanged;
        }

        private void OnDisable()
        {
            EndProfileRename(false);

            if (_mainMenuController == null)
            {
                return;
            }

            _mainMenuController.RouteConfirmed -= OnRouteConfirmed;
            Heartforge.Platform.SteamPlatform.LeaderboardChanged -= OnLeaderboardChanged;
            UnhookTarget(SettingsTarget);
            UnhookTarget(MetaProgressionTarget);
        }

        // The frame a page that waits for its own answer opened: the click or press that opened it
        // reaches this panel a second time in that frame and must not answer it as well.
        private int _pageOpenedFrame = -1;

        public bool TryHandleConfirm()
        {
            if (Time.frameCount == _pageOpenedFrame)
            {
                return true;
            }

            if (_activeTarget != null && _activeTarget.IsOpen)
            {
                return _activeTarget.TryHandleConfirm();
            }

            if (_activePanelData == null || !_pendingPanelRoute.HasValue)
            {
                return false;
            }

            var route = _pendingPanelRoute.Value;

            // Records is read-only: Confirm must not close it the way it closes a confirmation
            // panel, or a mouse click on a card would throw the player back to the menu.
            if (route == MainMenuRoute.Records)
            {
                TryOpenRecordsCard();
                return true;
            }

            if (route == MainMenuRoute.Profile)
            {
                if (_profileRenaming)
                {
                    if (_profileRenameByPad)
                    {
                        PressNameKey();
                    }
                    else
                    {
                        EndProfileRename(true);
                    }

                    return true;
                }

                // The delete row is held, not confirmed (TickProfileDeleteHold).
                if (_profileDeleteFocused)
                {
                    return true;
                }

                ProfileSelection.SetActive(_profileRowIndex + 1);

                // Owner 2026-11-30: a new profile asks for its name before it is used.
                if (TryAskNameForFreshProfile())
                {
                    return true;
                }

                CloseActivePanel();
                return true;
            }

            if (route == MainMenuRoute.Quit && _quitStayFocused)
            {
                CloseActivePanel();
                return true;
            }

            if (route == MainMenuRoute.NewRun)
            {
                if (_showingPremise)
                {
                    if (!_askingGuided && AsksGuidedRun)
                    {
                        _askingGuided = true;
                        _guidedDirectFocused = false;
                        _pageOpenedFrame = Time.frameCount;
                        RouteTargetChanged?.Invoke();
                        return true;
                    }

                    var guided = _askingGuided && !_guidedDirectFocused;
                    _showingPremise = false;
                    _askingGuided = false;
                    MarkPremiseSeen();

                    if (guided)
                    {
                        CloseActivePanel();
                        BeginNewRunRoute(MainMenuRoute.Tutorial);
                        return true;
                    }

                    RouteTargetChanged?.Invoke();
                    ShowScreenHint("newrun");
                    return true;
                }

                // Q16: Confirm on the Sets view goes back to the run setup, it does not start a run.
                if (NewRunShowsSets)
                {
                    return TryToggleNewRunSets();
                }

                // A locked class is shown for its unlock condition; it cannot be started.
                if (!_randomClass && !IsCharacterOptionUnlocked(SelectedCharacterOption))
                {
                    return true;
                }

                SavePreferredStartWeapon();
            }

            CloseActivePanel();
            ExecuteImmediateRoute(route);
            return true;
        }

        public bool TryHandleCancel()
        {
            if (_profileRenaming)
            {
                if (_profileRenameByPad && _profileRenameText.Length > 0)
                {
                    DeleteNameCharacter();
                }
                else
                {
                    EndProfileRename(false);
                }

                return true;
            }

            // The full-size card closes first, the Records screen stays.
            if (TryCloseRecordsCard())
            {
                return true;
            }

            if (_activeTarget != null && _activeTarget.IsOpen)
            {
                return _activeTarget.TryHandleCancel();
            }

            if (NewRunShowsSets)
            {
                return TryToggleNewRunSets();
            }

            return TryCloseActivePanel();
        }

        private void OnRouteConfirmed(MainMenuRoute route)
        {
            switch (route)
            {
                case MainMenuRoute.Continue:
                    // A co-op save: the lobby with the saved seats first.
                    if (SavedCoopClassIds.Count > 0)
                    {
                        OpenCoopLobby(true);
                        return;
                    }

                    EndOnlineSessionForSolo();
                    TryLoadContinueScene();
                    return;
                case MainMenuRoute.Coop:
                    OpenCoopLobby(false);
                    return;
                case MainMenuRoute.NewRun:
                case MainMenuRoute.Tutorial:
                    _endlessSelected = false;
                    BeginNewRunRoute(route);
                    return;
                case MainMenuRoute.Endless:
                    // Q17: greyed with its hint until the first won run; Q47: the New Run page,
                    // headed Endless.
                    if (!IsEndlessUnlocked)
                    {
                        NotificationPresenter.Show(LocalizationService.Resolve(
                            "Win a run to unlock Endless.", "Gewinne einen Run, um Endless freizuschalten."));
                        return;
                    }

                    BeginNewRunRoute(MainMenuRoute.NewRun);
                    _endlessSelected = true;
                    RouteTargetChanged?.Invoke();
                    return;
                case MainMenuRoute.Settings:
                    OpenTarget(SettingsTarget);
                    ShowScreenHint("settings");
                    return;
                case MainMenuRoute.MetaProgression:
                    OpenTarget(MetaProgressionTarget);
                    ShowScreenHint("progression");
                    return;
                case MainMenuRoute.Records:
                    _recordsTab = 0;
                    _recordsEndlessView = 0;
                    _recordsCardIndex = 0;
                    _recordsLogIndex = 0;
                    ResetRecordsCardView();
                    RefreshRecordsCards();
                    RefreshLogState();
                    OpenPanel(_executionData != null ? _executionData.RecordsPanelData : null, MainMenuRoute.Records);
                    ShowScreenHint("records");
                    return;
                case MainMenuRoute.Profile:
                    _profileNameAskedFor = -1;
                    _profileRowIndex = ProfileSelection.ActiveIndex - 1;
                    _profileDeleteFocused = false;
                    _profileDeleteHold = 0f;
                    OpenPanel(_executionData != null ? _executionData.ProfilePanelData : null, MainMenuRoute.Profile);
                    ShowScreenHint("profiles");
                    return;
                case MainMenuRoute.Quit:
                    BeginQuitRoute();
                    return;
            }
        }

        // STORY_2026-09-30, S5-1: before a profile's first run the New Run panel opens on the
        // story's premise; Confirm turns the page to the usual weapon choice and marks it seen.
        // Replayable any time as the first Core Log in Records.
        private bool _showingPremise;

        // 0.4.4 G14: that same first New Run then asks once, guided run or start directly. The answer
        // marks the premise seen, so the question goes with it; Cancel leaves both for the next New Run.
        private bool _askingGuided;
        private bool _guidedDirectFocused;

        private bool AsksGuidedRun => !_endlessSelected && _metaProgressionService != null && !_metaProgressionService.HasSeenTutorial;

        public bool GuidedQuestionShown => _activePanelData != null && _pendingPanelRoute == MainMenuRoute.NewRun && _askingGuided;

        public bool GuidedDirectFocused => _guidedDirectFocused;

        public bool TrySetGuidedFocus(bool direct)
        {
            if (!GuidedQuestionShown || direct == _guidedDirectFocused)
            {
                return false;
            }

            _guidedDirectFocused = direct;
            RouteTargetChanged?.Invoke();
            return true;
        }

        public bool ActivePanelShowsPremise => _activePanelData != null && _pendingPanelRoute == MainMenuRoute.NewRun && _showingPremise;

        public string ActivePanelTitleOverride => _activePanelData != null && _pendingPanelRoute == MainMenuRoute.NewRun && _showingPremise && Story != null
            ? Story.PremiseTitle.Text
            : _endlessSelected && _activePanelData != null && _pendingPanelRoute == MainMenuRoute.NewRun ? "ENDLESS" : null;

        // ---- Co-op (Specs/Coop.md, the lobby) -----------------------------------

        private void OpenCoopLobby(bool resume)
        {
            gameObject.GetOrAdd<CoopLobby>().Open(this, resume);
        }

#if UNITY_EDITOR
        // Autopilot `coopmenuN`: the lobby as the Co-op row opens it.
        public void DebugOpenCoopLobby(bool resume = false)
        {
            OpenCoopLobby(resume);
        }
#endif

        public string SelectedClassId => LoadMetaSave()?.SelectedCharacterId ?? string.Empty;

        public string PreferredStartWeaponId => LoadMetaSave()?.PreferredStartWeaponId ?? string.Empty;

        public SaveSystem.MetaProgressionSaveData MetaSave => LoadMetaSave();

        // B1 (PLAYTEST_2026-12-17): the co-op lobby's P1 row is remembered like the New Run panel's pick,
        // and StartNewRun's ApplyPreferredStartWeapon puts it into P1's slot 0.
        public void SavePreferredStartWeaponId(string weaponId)
        {
            var save = LoadMetaSave();

            if (save == null || string.IsNullOrEmpty(weaponId) || save.PreferredStartWeaponId == weaponId)
            {
                return;
            }

            save.SetPreferredStartWeaponId(weaponId);
            SaveManager.SaveMetaProgressionSaveData(save);
        }

        public IReadOnlyList<string> SavedCoopClassIds
        {
            get
            {
                var run = SaveManager != null ? SaveManager.LoadRunSaveData() : null;
                return run != null && run.HasActiveRun ? run.CoopClassIds : (IReadOnlyList<string>)System.Array.Empty<string>();
            }
        }

        public bool SavedRunIsEndless
        {
            get
            {
                var run = SaveManager != null ? SaveManager.LoadRunSaveData() : null;
                return run != null && run.IsEndless;
            }
        }

        public MetaProgressionDefinitionData MetaDefinition => _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;

        public int HeatUnlockedFor(string classId)
        {
            var save = LoadMetaSave();
            return save != null ? save.HighestHeatUnlocked(classId) : 0;
        }

        public void SelectClassById(string classId)
        {
            var options = CharacterOptions;

            for (var index = 0; options != null && index < options.Length; index++)
            {
                if (options[index] != null && options[index].CharacterId == classId)
                {
                    TryCycleCharacter(index - _characterIndex);
                    return;
                }
            }
        }

        private int _coopHeat = -1;

        // The lobby's Start: CoopSession already holds the seats.
        public void StartCoopRun(bool endless, int heat, bool resume, IReadOnlyList<string> guestClassIds)
        {
            if (resume)
            {
                TryLoadContinueScene();
                return;
            }

            _endlessSelected = endless;
            _coopHeat = endless ? 0 : Mathf.Max(0, heat);
            StartNewRun(MainMenuRoute.NewRun);
            _coopHeat = -1;
        }

        // ---- Endless (Specs/Endless_and_Heat.md) ----------------------------------------
        private bool _endlessSelected;

        public bool IsEndlessSelected => _endlessSelected;

        public bool IsEndlessUnlocked
        {
            get
            {
                var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
                var save = SaveManager != null && definition != null ? SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData()) : null;
                return save != null && save.HasCompletedFullRun;
            }
        }

        // "best: round 3 · Stage 2" for the menu row, or null before the first Endless run.
        public string EndlessBestLine
        {
            get
            {
                var best = SaveManager != null ? SaveManager.LoadRunHistorySaveData()?.BestEndless : null;
                return best == null ? null : LocalizationService.Resolve("best: round ", "Rekord: Runde ") + best.EndlessRound + " · Stage " + best.StageReached;
            }
        }

        public string ActivePanelSubtitleOverride
        {
            get
            {
                if (ActivePanelTitleOverride != null)
                {
                    return string.Empty;
                }

                return IsNewRunClassPage ? BuildCharacterLine() : null;
            }
        }

        public string ActivePanelSummaryOverride
        {
            get
            {
                if (_activePanelData != null && _pendingPanelRoute == MainMenuRoute.NewRun && _showingPremise)
                {
                    return LocalizationService.Resolve("Confirm to go on.", "Bestätigen, um fortzufahren.");
                }

                return IsNewRunClassPage ? BuildCharacterSummary() : null;
            }
        }

        // ---- Class select (CHARACTER_CLASSES_2026-09-30) ------------------------------------------
        // The class is picked on the New Run panel with the tab keys, next to the start weapon picked
        // with Up / Down. A locked class can be looked at - its unlock condition is the reason to
        // show it - but not started. An unlocked class becomes the profile's selection as soon as it
        // is shown, so the Progression screen already opens on that class's tree.
        private int _characterIndex;

        // Owner 2026-11-23: "Pick a Random Char" - a card after the classes; the class is rolled from
        // the unlocked ones when the run starts. _characterIndex keeps the class shown before.
        private bool _randomClass;

        private bool IsNewRunClassPage => _activePanelData != null && _pendingPanelRoute == MainMenuRoute.NewRun && !_showingPremise
            && CharacterOptions != null && CharacterOptions.Length > 0;

        private Heartforge.MetaProgression.CharacterData[] CharacterOptions
        {
            get
            {
                var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
                return definition != null ? definition.Characters : null;
            }
        }

        private Heartforge.MetaProgression.CharacterData SelectedCharacterOption
        {
            get
            {
                var options = CharacterOptions;
                return options != null && options.Length > 0 ? options[Mathf.Clamp(_characterIndex, 0, options.Length - 1)] : null;
            }
        }

        private SaveSystem.MetaProgressionSaveData LoadMetaSave()
        {
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            return SaveManager != null && definition != null ? SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData()) : null;
        }

        // No class catalogue at all means the old single-character game: always startable.
        private bool IsCharacterOptionUnlocked(Heartforge.MetaProgression.CharacterData character)
        {
            return character == null
                || Heartforge.MetaProgression.CharacterUnlockRules.IsUnlocked(character, LoadMetaSave(), _metaProgressionService != null ? _metaProgressionService.DefinitionData : null);
        }

        private void ResolveSelectedCharacterIndex()
        {
            var options = CharacterOptions;
            var save = LoadMetaSave();
            _characterIndex = 0;
            _randomClass = false;

            for (var index = 0; options != null && save != null && index < options.Length; index++)
            {
                if (options[index] != null && options[index].CharacterId == save.SelectedCharacterId)
                {
                    _characterIndex = index;
                    break;
                }
            }

            MarkShownCharacterSeen();
        }

        // The class for a Random run, from every unlocked one; Heat then clamps to its own ladder.
        private void RollRandomClass()
        {
            var options = CharacterOptions;
            var unlocked = new List<int>();

            for (var index = 0; options != null && index < options.Length; index++)
            {
                if (options[index] != null && IsCharacterOptionUnlocked(options[index]))
                {
                    unlocked.Add(index);
                }
            }

            _randomClass = false;

            if (unlocked.Count == 0)
            {
                return;
            }

            _characterIndex = unlocked[UnityEngine.Random.Range(0, unlocked.Count)];
            var save = LoadMetaSave();

            if (save != null)
            {
                save.SetSelectedCharacterId(options[_characterIndex].CharacterId);
                SaveManager.SaveMetaProgressionSaveData(save);
            }

            Debug.Log("[Menu] random class: " + options[_characterIndex].CharacterId);
        }

        private bool TryCycleCharacter(int direction)
        {
            var options = CharacterOptions;

            if (options == null || options.Length < 2)
            {
                return false;
            }

            // The Random card sits after the last class: stepping past either end lands on it.
            if (_randomClass)
            {
                _randomClass = false;
                _characterIndex = direction > 0 ? 0 : options.Length - 1;
            }
            else if ((direction > 0 && _characterIndex + direction >= options.Length) || (direction < 0 && _characterIndex + direction < 0))
            {
                _randomClass = true;
                RouteTargetChanged?.Invoke();
                return true;
            }
            else
            {
                _characterIndex += direction;
            }

            var character = SelectedCharacterOption;
            var save = LoadMetaSave();

            if (character != null && save != null && IsCharacterOptionUnlocked(character) && save.SelectedCharacterId != character.CharacterId)
            {
                save.SetSelectedCharacterId(character.CharacterId);
                SaveManager.SaveMetaProgressionSaveData(save);
            }

            MarkShownCharacterSeen();
            RouteTargetChanged?.Invoke();
            return true;
        }

        // Looking at an unlocked class on this panel is what "announced" means; the Main Menu's
        // status line stops calling it new from then on.
        private void MarkShownCharacterSeen()
        {
            var character = SelectedCharacterOption;
            var save = LoadMetaSave();

            if (character != null && save != null && IsCharacterOptionUnlocked(character) && save.MarkCharacterSeen(character.CharacterId))
            {
                SaveManager.SaveMetaProgressionSaveData(save);
            }
        }

        private string BuildCharacterLine()
        {
            var options = CharacterOptions;
            var character = SelectedCharacterOption;

            if (character == null)
            {
                return null;
            }

            var state = IsCharacterOptionUnlocked(character) ? string.Empty : LocalizationService.Resolve("   [locked]", "   [gesperrt]");
            return "<   " + character.DisplayName + "   >" + "     " + character.Role
                + "     (" + (_characterIndex + 1) + " / " + options.Length + ")" + state;
        }

        private string BuildCharacterSummary()
        {
            var character = SelectedCharacterOption;

            if (character == null)
            {
                return null;
            }

            if (!IsCharacterOptionUnlocked(character))
            {
                return LocalizationService.Resolve("Unlock: ", "Freischalten: ") + character.UnlockHint + "\n" + character.Summary;
            }

            return character.Summary;
        }

        // For the Main Menu's status line: unlocked classes the player has not looked at yet.
        public string NewlyUnlockedCharacterNames
        {
            get
            {
                var options = CharacterOptions;
                var save = LoadMetaSave();

                if (options == null || save == null)
                {
                    return string.Empty;
                }

                var names = string.Empty;

                foreach (var character in options)
                {
                    if (character != null && character.Unlock != Heartforge.MetaProgression.CharacterUnlock.Start
                        && !save.HasSeenCharacter(character.CharacterId) && IsCharacterOptionUnlocked(character))
                    {
                        names += (names.Length > 0 ? ", " : string.Empty) + character.DisplayName;
                    }
                }

                return names;
            }
        }

        private string[] BuildPremiseLines()
        {
            var premise = Story != null ? Story.Premise : null;

            if (premise == null)
            {
                return System.Array.Empty<string>();
            }

            var lines = new string[premise.Length];

            for (var index = 0; index < premise.Length; index++)
            {
                lines[index] = premise[index] != null ? premise[index].Text : string.Empty;
            }

            return lines;
        }

        private bool ShouldShowPremise()
        {
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;

            if (definition == null || definition.Story == null || SaveManager == null)
            {
                return false;
            }

            var save = SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
            return save != null && !save.HasSeenPremise;
        }

        private void MarkPremiseSeen()
        {
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            var save = SaveManager != null && definition != null ? SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData()) : null;

            if (save == null)
            {
                return;
            }

            save.MarkPremiseSeen();
            SaveManager.SaveMetaProgressionSaveData(save);
        }

        private void BeginNewRunRoute(MainMenuRoute route)
        {
            // B11: the New Run panel is where the starting weapon is picked, so it opens whether or
            // not there is a run to overwrite. The Tutorial keeps its old straight-to-scene path -
            // a guided first run should not start with a loadout decision.
            if (route == MainMenuRoute.NewRun)
            {
                _startWeaponRowIndex = ResolvePreferredStartWeaponRow();
                ForgetNewRunProgression();
                _showingPremise = ShouldShowPremise();
                ResolveSelectedCharacterIndex();
                OpenPanel(_executionData != null ? _executionData.NewRunConfirmationPanelData : null, route);

                // After the premise page instead, when there is one (TryHandleConfirm).
                if (!_showingPremise)
                {
                    ShowScreenHint("newrun");
                }

                return;
            }

            if (HasContinueRun())
            {
                _pageOpenedFrame = Time.frameCount;
                OpenPanel(_executionData != null ? _executionData.NewRunConfirmationPanelData : null, route);
                return;
            }

            ExecuteImmediateRoute(route);
        }

        private readonly System.Collections.Generic.List<Heartforge.Gameplay.Weapons.WeaponData> _startWeaponOptions =
            new System.Collections.Generic.List<Heartforge.Gameplay.Weapons.WeaponData>();

        private int _startWeaponRowIndex;

        private void RefreshStartWeaponOptions()
        {
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            var catalog = definition != null ? definition.UpgradeWeapons : null;
            var saveData = SaveManager != null && definition != null
                ? SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData())
                : null;
            StartWeaponOptions.Collect(catalog, saveData, definition, _startWeaponOptions);
        }

        // "3.4 dmg · 0.85 s · 4 rounds" - enough to compare, short enough for one line.
        private static string DescribeStartWeapon(Heartforge.Gameplay.Weapons.WeaponData weapon)
        {
            var damage = weapon.DamageProfile != null ? weapon.DamageProfile.BaseDamage : 0f;
            var pattern = weapon.AttackPattern;

            if (pattern == null)
            {
                return damage.ToString("0.##") + LocalizationService.Resolve(" dmg", " Sch");
            }

            return damage.ToString("0.##") + LocalizationService.Resolve(" dmg  ·  every ", " Sch  ·  alle ")
                + pattern.FireIntervalSeconds.ToString("0.##") + "s  ·  "
                + pattern.MagazineSize + LocalizationService.Resolve(" rounds", " Schuss");
        }

        private int ResolvePreferredStartWeaponRow()
        {
            RefreshStartWeaponOptions();
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            var saveData = SaveManager != null && definition != null
                ? SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData())
                : null;
            var preferred = saveData != null ? saveData.PreferredStartWeaponId : string.Empty;

            for (var index = 0; index < _startWeaponOptions.Count; index++)
            {
                if (_startWeaponOptions[index] != null && _startWeaponOptions[index].WeaponId == preferred)
                {
                    return index;
                }
            }

            return 0;
        }

        private void SavePreferredStartWeapon()
        {
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;

            if (SaveManager == null || definition == null)
            {
                return;
            }

            var saveData = SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());

            if (saveData == null)
            {
                return;
            }

            var weaponIndex = _startWeaponRowIndex;

            if (weaponIndex < 0 || weaponIndex >= _startWeaponOptions.Count)
            {
                return;
            }

            var weapon = _startWeaponOptions[weaponIndex];
            saveData.SetPreferredStartWeaponId(weapon != null ? weapon.WeaponId : string.Empty);
            SaveManager.SaveMetaProgressionSaveData(saveData);
        }

        private void BeginQuitRoute()
        {
            _quitStayFocused = false;
            OpenPanel(_executionData != null ? _executionData.QuitConfirmationPanelData : null, MainMenuRoute.Quit);
        }

        private void TryLoadContinueScene()
        {
            var continueSceneName = _executionData != null ? _executionData.ContinueSceneName : string.Empty;
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;

            if (runSaveData != null && runSaveData.HasActiveRun && !string.IsNullOrWhiteSpace(runSaveData.SceneName))
            {
                continueSceneName = runSaveData.SceneName;
            }

            if (string.IsNullOrWhiteSpace(continueSceneName))
            {
                return;
            }

            SceneManager.LoadScene(continueSceneName);
        }

        // Playtest 2026-11-18 (Q21): the first-open card of a menu screen; it goes when the screen does.
        private System.Func<bool> _routeOpen;

        private void ShowScreenHint(string id)
        {
            _routeOpen ??= () => IsRouteTargetOpen;
            ScreenHints.Show(id, _routeOpen);
        }

        private void OpenPanel(MainMenuRoutePanelData panelData, MainMenuRoute pendingRoute)
        {
            if (panelData == null)
            {
                ExecuteImmediateRoute(pendingRoute);
                return;
            }

            if (_activeTarget != null && _activeTarget.IsOpen)
            {
                _activeTarget.Close();
                _activeTarget = null;
            }

            _activePanelData = panelData;
            _pendingPanelRoute = pendingRoute;
            RouteTargetChanged?.Invoke();
        }

        private void OpenTarget(IMainMenuInteractiveRouteTarget target)
        {
            if (target == null)
            {
                return;
            }

            if (_activeTarget != null && _activeTarget != target)
            {
                _activeTarget.Close();
            }

            _activePanelData = null;
            _activeTarget = target;
            target.Open();
            RouteTargetChanged?.Invoke();
        }

        private bool TryCloseActivePanel()
        {
            if (_activePanelData == null)
            {
                return false;
            }

            CloseActivePanel();
            return true;
        }

        private void CloseActivePanel()
        {
            _newRunSets = false;
            _activePanelData = null;
            _pendingPanelRoute = null;
            _showingPremise = false;
            _askingGuided = false;
            UpdateCreditsMusic();
            RouteTargetChanged?.Invoke();
        }

        private void HookTarget(IMainMenuInteractiveRouteTarget target)
        {
            if (target != null)
            {
                target.TargetChanged += OnTargetChanged;
            }
        }

        private void UnhookTarget(IMainMenuInteractiveRouteTarget target)
        {
            if (target != null)
            {
                target.TargetChanged -= OnTargetChanged;
            }
        }

        private void OnTargetChanged()
        {
            if (_activeTarget != null && !_activeTarget.IsOpen)
            {
                _activeTarget = null;
            }

            RouteTargetChanged?.Invoke();
        }

        // A run from here is played alone: a friend still connected from the last run would count for its difficulty.
        // Runs together start from the lobby.
        private static void EndOnlineSessionForSolo()
        {
            if (Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
            {
                Heartforge.Gameplay.Coop.Online.NetSession.Stop();
                NotificationPresenter.Show(LocalizationService.Resolve("The online session ended.", "Die Online-Sitzung ist beendet."));
            }
        }

        private void ExecuteImmediateRoute(MainMenuRoute route)
        {
            switch (route)
            {
                case MainMenuRoute.NewRun:
                case MainMenuRoute.Tutorial:
                    EndOnlineSessionForSolo();
                    StartNewRun(route);
                    return;
                case MainMenuRoute.Quit:
                    QuitApplication();
                    return;
            }
        }

        private void StartNewRun(MainMenuRoute route)
        {
            if (route == MainMenuRoute.NewRun && _randomClass)
            {
                RollRandomClass();
            }

            if (SaveManager != null)
            {
                SaveManager.ResetRunSaveDataToBootstrap();
                // A new profile keeps the settings it starts its first run with (its file is not written before).
                SaveManager.SaveSettingsSaveData(SaveManager.LoadSettingsSaveData(new SettingsSaveData()));
                ApplyUnlockedStartLoadout();

                if (route == MainMenuRoute.Tutorial)
                {
                    var runSaveData = SaveManager.LoadRunSaveData();

                    if (runSaveData != null)
                    {
                        runSaveData.SetTutorialRun(true);
                        SaveManager.SaveRunSaveData(runSaveData);
                    }
                }
                else if (route == MainMenuRoute.NewRun)
                {
                    ApplyPreferredStartWeapon();

                    if (_endlessSelected)
                    {
                        var endlessRun = SaveManager.LoadRunSaveData();

                        if (endlessRun != null)
                        {
                            endlessRun.SetEndless(true);
                            SaveManager.SaveRunSaveData(endlessRun);
                        }
                    }
                    else if (ResolveNewRunHeat() > 0)
                    {
                        // HEAT_LEVELS: the run keeps its level in its save (Continue plays on it).
                        var heatRun = SaveManager.LoadRunSaveData();

                        if (heatRun != null)
                        {
                            heatRun.SetHeatLevel(ResolveNewRunHeat());
                            SaveManager.SaveRunSaveData(heatRun);
                        }
                    }

                    // Co-op: the guests' classes go into the run save (Continue rebuilds the seats).
                    if (Heartforge.Gameplay.Coop.CoopSession.IsActive)
                    {
                        var coopRun = SaveManager.LoadRunSaveData();

                        if (coopRun != null)
                        {
                            var guests = new List<string>();

                            for (var seat = 1; seat < Heartforge.Gameplay.Coop.CoopSession.Seats.Count; seat++)
                            {
                                guests.Add(Heartforge.Gameplay.Coop.CoopSession.Seats[seat].ClassId);
                            }

                            coopRun.SetCoopSeats(guests);
                            SaveManager.SaveRunSaveData(coopRun);
                        }
                    }

                    // Online, a client starts on the host's start stage (B4 of COOP_ONLINE section 13).
                    var startStage = Heartforge.Gameplay.Coop.Online.NetSession.IsFollower
                        ? Heartforge.Gameplay.Coop.Online.NetSession.HostStartStage
                        : NewRunStartStage;

                    if (startStage > 1)
                    {
                        ApplyDebugStageOverride(startStage);
                    }
                }

                RecordRunStarted(route);
            }

            var sceneName = ResolveNewRunSceneName(route);

            if (string.IsNullOrWhiteSpace(sceneName))
            {
                return;
            }

            SceneManager.LoadScene(sceneName);
        }

        // Playtest 2026-09-29, third report: "choosing the start weapon still does not work".
        //
        // The 2026-09-28 fix stopped a purchased start loadout from overwriting the choice, and was
        // correct as far as it went - but RunSaveBootstrap_Default itself carries
        // _equippedWeaponId: weapon_rapid, so every fresh run save already had Rapid in slot 0
        // before any loadout was considered. PlayerCombatController only consults the preferred
        // weapon when no slot is filled, so the choice was never read at all.
        //
        // The menu is where the choice is made, so the menu now writes it into the run save
        // directly instead of hoping the combat controller's fallback is reached. The bootstrap
        // weapon stays as the default for a profile that has never picked one.
        private void ApplyPreferredStartWeapon()
        {
            if (!HasPreferredStartWeapon())
            {
                return;
            }

            var definition = _metaProgressionService.DefinitionData;
            var saveData = SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
            var runSaveData = SaveManager.LoadRunSaveData();

            if (saveData == null || runSaveData == null)
            {
                return;
            }

            runSaveData.SetEquippedWeaponId(saveData.PreferredStartWeaponId);
            SaveManager.SaveRunSaveData(runSaveData);
        }

        // Records showed "runs started: 0" on every profile - RecordRunStarted existed and nothing
        // called it. The tutorial is excluded for the same reason it is excluded from the history.
        private void RecordRunStarted(MainMenuRoute route)
        {
            if (route == MainMenuRoute.Tutorial)
            {
                return;
            }

            var statistics = SaveManager.LoadStatisticsSaveData(new SaveSystem.StatisticsSaveData());

            if (statistics != null)
            {
                statistics.RecordRunStarted();
                SaveManager.SaveStatisticsSaveData(statistics);
            }
        }

        // See the class-level comment on _debugStartStageIndex. WaveManager.ResolveStageDataForSave()
        // does the actual index->StageData resolution (against StageProgressionData.Stages) once
        // the gameplay scene loads; this just stamps the chosen index onto the fresh save so that
        // resolution has something other than the bootstrap default (always 1) to work with.
        // The stage a new run starts on: above 1 only through the debug stage select (F9 / F10).
        public static int NewRunStartStage => IsDebugModeAvailable ? _debugStartStageIndex : 1;

        private void ApplyDebugStageOverride(int stageIndex)
        {
            var runSaveData = SaveManager.LoadRunSaveData();

            if (runSaveData == null)
            {
                return;
            }

            runSaveData.SetStageIndex(stageIndex);
            SaveManager.SaveRunSaveData(runSaveData);
        }

        // Picks the last (most recently unlocked) start loadout the player has purchased, if
        // any, and seeds the fresh RunSaveData with it - otherwise a new run always used the
        // static RunSaveBootstrapData regardless of what the player had unlocked in the Meta
        // Progression menu.
        // True when the profile has chosen a starting weapon that it is actually allowed to use.
        // Mirrors PlayerCombatController.ResolveWeaponFromMetaProgressionSave so the menu and the
        // run agree about what "the player chose something" means.
        private bool HasPreferredStartWeapon()
        {
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            var catalog = definition != null ? definition.UpgradeWeapons : null;

            if (SaveManager == null || definition == null || catalog == null)
            {
                return false;
            }

            var saveData = SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
            var preferred = saveData != null ? catalog.FindById(saveData.PreferredStartWeaponId) : null;
            return preferred != null && MetaProgression.StartWeaponOptions.IsAvailable(preferred, saveData, definition);
        }

        private void ApplyUnlockedStartLoadout()
        {
            if (_metaProgressionService == null)
            {
                return;
            }

            // P1's class: the package is the profile's, and its card goes into P1's hand (co-op guests keep theirs).
            var loadout = StartLoadoutData.PickFor(_metaProgressionService.GetUnlockedStartLoadouts(), SelectedClassId);

            if (loadout == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData();

            if (runSaveData == null)
            {
                return;
            }

            // Playtest 2026-09-28: "New Run -> select weapon. The selected weapon is not in the
            // player's hand, it is always Rapid."
            //
            // A purchased start loadout used to stamp its own weapon into the fresh run save here,
            // which fills slot 0 - and PlayerCombatController.LoadLoadout only consults the
            // player's preferred start weapon when *no* slot is filled. So the moment any start
            // loadout was unlocked, the New Run choice became decorative. B11 already settled that
            // the player's own choice wins and licences only widen the pool; this makes the two
            // paths agree. The loadout's cards and towers still apply - only the weapon defers.
            if (!string.IsNullOrWhiteSpace(loadout.StartingWeaponId) && !HasPreferredStartWeapon())
            {
                runSaveData.SetEquippedWeaponId(loadout.StartingWeaponId);
            }

            if (loadout.StartingCardIds != null && loadout.StartingCardIds.Length > 0)
            {
                runSaveData.SetSelectedCardIds(loadout.StartingCardIds);
            }

            if (loadout.StartingTowerIds != null && loadout.StartingTowerIds.Length > 0)
            {
                var upgradeLevels = new int[loadout.StartingTowerIds.Length];
                runSaveData.SetBuiltTowerIds(loadout.StartingTowerIds);
                runSaveData.SetBuiltTowerUpgradeLevels(upgradeLevels);
            }

            SaveManager.SaveRunSaveData(runSaveData);
        }

        private string ResolveNewRunSceneName(MainMenuRoute route)
        {
            if (_executionData == null)
            {
                return string.Empty;
            }

            if (route == MainMenuRoute.Tutorial && !string.IsNullOrWhiteSpace(_executionData.TutorialSceneName))
            {
                return _executionData.TutorialSceneName;
            }

            if (!string.IsNullOrWhiteSpace(_executionData.NewRunSceneName))
            {
                return _executionData.NewRunSceneName;
            }

            return _executionData.ContinueSceneName;
        }

        private bool HasContinueRun()
        {
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;
            return runSaveData != null && runSaveData.HasActiveRun;
        }

        private static void QuitApplication()
        {
            Heartforge.UI.QuitScreen.Begin();
        }
    }
}