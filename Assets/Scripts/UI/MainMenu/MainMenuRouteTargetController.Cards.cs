using System.Collections.Generic;
using Heartforge.Gameplay.Weapons;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.UI.MainMenu
{
    // MAIN_MENU_2026-10-26 (owner: all recommendations). The route panels that became cards - New
    // Run, Profiles, Quit, the Records dashboard - and the main menu's live lines read their state
    // here; MainMenuCardsView, RecordsPanelView and MainMenuCanvasPresenter only draw it.
    public sealed partial class MainMenuRouteTargetController
    {
        public const int NewRunWeaponColumns = 3;
        public const float ProfileDeleteHoldSeconds = 2f;

        public bool PanelHandlesPointer => NewRunShowsCards || ProfileShowsCards || QuitShowsDialog
            || (_activePanelData != null && _pendingPanelRoute == MainMenuRoute.Records);

        // ---- New Run (P2-1) ---------------------------------------------------------------------

        public IReadOnlyList<CharacterData> NewRunClasses => CharacterOptions ?? System.Array.Empty<CharacterData>();

        public int NewRunClassIndex => _characterIndex;

        public bool NewRunRandomClass => _randomClass;

        public bool IsNewRunClassUnlocked(CharacterData character) => IsCharacterOptionUnlocked(character);

        public IReadOnlyList<WeaponData> NewRunWeapons
        {
            get
            {
                if (_startWeaponOptions.Count == 0)
                {
                    RefreshStartWeaponOptions();
                }

                return _startWeaponOptions;
            }
        }

        public bool NewRunOffersGuidedRun => OffersTutorialRow;

        public bool NewRunGuidedSelected => OffersTutorialRow && _startWeaponRowIndex == 0;

        // -1 while the guided run button has the focus.
        public int NewRunWeaponIndex => NewRunGuidedSelected ? -1 : _startWeaponRowIndex - (OffersTutorialRow ? 1 : 0);

        public bool NewRunShowsCards => _activePanelData != null && _pendingPanelRoute == MainMenuRoute.NewRun && !_showingPremise;

        // Playtest 0.2.4: New Run says how many weapon slots the run starts with (the highlighted class's
        // skill tree counts; Random uses the profile's own class).
        public string NewRunWeaponSlots
        {
            get
            {
                var options = CharacterOptions;
                var classId = !_randomClass && options != null && _characterIndex >= 0 && _characterIndex < options.Length && options[_characterIndex] != null
                    ? options[_characterIndex].CharacterId
                    : null;
                var snapshot = Heartforge.MetaProgression.RunProgressionSnapshot.CaptureFor(SaveManager, MetaDefinition, classId);
                var slots = snapshot != null ? snapshot.WeaponSlotCount : 1;
                return slots + LocalizationService.Resolve(slots == 1 ? " weapon slot" : " weapon slots", slots == 1 ? " Waffenplatz" : " Waffenplätze")
                    + LocalizationService.Resolve(" of ", " von ") + Heartforge.MetaProgression.RunProgressionSnapshot.MaxWeaponSlots;
            }
        }

        // The overwrite warning goes in the header, and only when there is a run to lose.
        public string NewRunWarning
        {
            get
            {
                var run = SaveManager != null ? SaveManager.LoadRunSaveData() : null;

                return run != null && run.HasActiveRun
                    ? LocalizationService.Resolve("a new run replaces the one you can continue (Stage ", "ein neuer Run ersetzt den fortsetzbaren (Stage ")
                        + run.StageIndex + LocalizationService.Resolve(", wave ", ", Welle ") + run.WaveIndex + ")"
                    : null;
            }
        }

        public bool TrySelectNewRunClass(int index)
        {
            var options = CharacterOptions;

            if (!NewRunShowsCards || options == null || index < 0 || index > options.Length)
            {
                return false;
            }

            // The card after the classes is Random.
            if (index == options.Length)
            {
                if (_randomClass)
                {
                    return false;
                }

                _randomClass = true;
                RouteTargetChanged?.Invoke();
                return true;
            }

            if (index == _characterIndex && !_randomClass)
            {
                return false;
            }

            _randomClass = false;
            return TryCycleCharacter(index - _characterIndex);
        }

        public bool TrySelectNewRunWeapon(int weaponIndex)
        {
            _newRunHeatFocused = false;
            return NewRunShowsCards && TrySelectPanelRow(weaponIndex + (OffersTutorialRow ? 1 : 0));
        }

        public bool TrySelectNewRunGuided()
        {
            _newRunHeatFocused = false;
            return NewRunShowsCards && OffersTutorialRow && TrySelectPanelRow(0);
        }

        // ---- New Run: Heat (Specs/DIY/HEAT_LEVELS_2026-11-22.md) --------------------------------------
        // A chip under the class, reached with Up from the top row of weapons: Left / Right pick the
        // level, Down goes back, Confirm starts the run as it does on a weapon. Only a class that has
        // unlocked Heat 1 shows it; the guided run is never played on Heat.
        private int _newRunHeat;
        private bool _newRunHeatFocused;

        public int NewRunHeatUnlocked
        {
            get
            {
                // Random: only the Heat every unlocked class has reached.
                if (_randomClass)
                {
                    var meta = LoadMetaSave();
                    var lowest = int.MaxValue;

                    foreach (var option in NewRunClasses)
                    {
                        if (option != null && meta != null && IsCharacterOptionUnlocked(option))
                        {
                            lowest = Mathf.Min(lowest, meta.HighestHeatUnlocked(option.CharacterId));
                        }
                    }

                    return lowest == int.MaxValue ? 0 : lowest;
                }

                var character = SelectedCharacterOption;
                var save = character != null && IsCharacterOptionUnlocked(character) ? LoadMetaSave() : null;
                return save != null ? save.HighestHeatUnlocked(character.CharacterId) : 0;
            }
        }

        public int NewRunHeat => Mathf.Clamp(_newRunHeat, 0, NewRunHeatUnlocked);

        public bool NewRunHeatFocused => _newRunHeatFocused && !NewRunShowsSets && NewRunHeatUnlocked > 0;

        public bool TryStepNewRunHeat(int direction, bool wrap = false)
        {
            var unlocked = NewRunHeatUnlocked;

            if (!NewRunShowsCards || unlocked <= 0)
            {
                return false;
            }

            var next = NewRunHeat + direction;
            next = wrap ? (next + unlocked + 1) % (unlocked + 1) : Mathf.Clamp(next, 0, unlocked);
            _newRunHeatFocused = true;
            _newRunHeat = next;
            RouteTargetChanged?.Invoke();
            return true;
        }

#if UNITY_EDITOR
        // Autopilot `heatN`: the level a New Run starts on, past the ladder (a scratch profile).
        public static int DebugNewRunHeat = -1;
#endif

        private int ResolveNewRunHeat()
        {
#if UNITY_EDITOR
            if (DebugNewRunHeat >= 0)
            {
                return Mathf.Clamp(DebugNewRunHeat, 0, Heartforge.Gameplay.Waves.HeatRules.MaxLevel);
            }
#endif
            if (_coopHeat >= 0)
            {
                return _coopHeat;
            }

            return NewRunGuidedSelected ? 0 : NewRunHeat;
        }

        // ---- New Run: Sets (playtest 2026-11-17, Q16) ---------------------------------------------
        // I / the gamepad's View button turns the weapon grid into every weapon that has a set
        // ladder and the stat block into the selected weapon's ladder (2 to 6 copies). The same key,
        // Confirm or Cancel turns it back to the run setup.

        private bool _newRunSets;
        private int _newRunSetIndex;
        private readonly List<WeaponData> _setWeapons = new List<WeaponData>();

        public bool NewRunShowsSets => NewRunShowsCards && _newRunSets;

        public int NewRunSetIndex => _newRunSetIndex;

        public IReadOnlyList<WeaponData> NewRunSetWeapons
        {
            get
            {
                if (_setWeapons.Count == 0)
                {
                    var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
                    var weapons = definition != null && definition.UpgradeWeapons != null ? definition.UpgradeWeapons.Weapons : null;

                    var save = LoadMetaSave();

                    // Owner 2026-11-30: only the sets of weapons this profile can start with.
                    for (var index = 0; weapons != null && index < weapons.Length; index++)
                    {
                        if (weapons[index] != null && weapons[index].SetBonuses != null && weapons[index].SetBonuses.Length > 0
                            && StartWeaponOptions.IsAvailable(weapons[index], save, definition))
                        {
                            _setWeapons.Add(weapons[index]);
                        }
                    }
                }

                return _setWeapons;
            }
        }

        public bool TryToggleNewRunSets()
        {
            if (!NewRunShowsCards)
            {
                return false;
            }

            _newRunSets = !_newRunSets;

            // Rebuilt on every opening: a weapon licensed or found since, or another profile.
            _setWeapons.Clear();
            _newRunSetIndex = Mathf.Clamp(_newRunSetIndex, 0, Mathf.Max(0, NewRunSetWeapons.Count - 1));
            RouteTargetChanged?.Invoke();
            return true;
        }

        public bool TrySelectNewRunSet(int index)
        {
            if (!NewRunShowsSets || index < 0 || index >= NewRunSetWeapons.Count || index == _newRunSetIndex)
            {
                return false;
            }

            _newRunSetIndex = index;
            RouteTargetChanged?.Invoke();
            return true;
        }

        private bool TryNavigateNewRunSets(Vector2 input)
        {
            var count = NewRunSetWeapons.Count;
            var horizontal = Mathf.Abs(input.x) >= 0.5f && Mathf.Abs(input.x) > Mathf.Abs(input.y);
            var vertical = !horizontal && Mathf.Abs(input.y) >= 0.5f;
            var step = horizontal ? (input.x > 0f ? 1 : -1) : vertical ? (input.y > 0f ? -NewRunWeaponColumns : NewRunWeaponColumns) : 0;
            var next = _newRunSetIndex + step;
            return step != 0 && next >= 0 && next < count && TrySelectNewRunSet(next);
        }

        // The weapons are a grid of NewRunWeaponColumns; the guided run is the button under it.
        private bool TryNavigateNewRun(Vector2 input)
        {
            if (NewRunShowsSets)
            {
                return TryNavigateNewRunSets(input);
            }

            var count = NewRunWeapons.Count;

            if (count == 0)
            {
                return false;
            }

            var horizontal = Mathf.Abs(input.x) >= 0.5f && Mathf.Abs(input.x) > Mathf.Abs(input.y);
            var vertical = !horizontal && Mathf.Abs(input.y) >= 0.5f;

            if (NewRunHeatFocused)
            {
                if (horizontal)
                {
                    return TryStepNewRunHeat(input.x > 0f ? 1 : -1);
                }

                if (vertical && input.y < 0f)
                {
                    _newRunHeatFocused = false;
                    RouteTargetChanged?.Invoke();
                    return true;
                }

                return false;
            }

            if (NewRunGuidedSelected)
            {
                return vertical && input.y > 0f && TrySelectNewRunWeapon(Mathf.Min(count - 1, ((count - 1) / NewRunWeaponColumns) * NewRunWeaponColumns));
            }

            var weapon = Mathf.Clamp(NewRunWeaponIndex, 0, count - 1);
            var column = weapon % NewRunWeaponColumns;

            if (horizontal)
            {
                var next = weapon + (input.x > 0f ? 1 : -1);
                var sameRow = next >= 0 && next < count && next / NewRunWeaponColumns == weapon / NewRunWeaponColumns;
                return sameRow && TrySelectNewRunWeapon(next);
            }

            if (!vertical)
            {
                return false;
            }

            if (input.y > 0f)
            {
                if (weapon - NewRunWeaponColumns >= 0)
                {
                    return TrySelectNewRunWeapon(weapon - NewRunWeaponColumns);
                }

                // Up from the top row: the Heat chip, when the class has one.
                if (NewRunHeatUnlocked > 0)
                {
                    _newRunHeatFocused = true;
                    RouteTargetChanged?.Invoke();
                    return true;
                }

                return false;
            }

            var below = weapon + NewRunWeaponColumns;

            if (below < count)
            {
                return TrySelectNewRunWeapon(below);
            }

            // A short last row: Down lands on its last card before it leaves the grid.
            var lastRowStart = ((count - 1) / NewRunWeaponColumns) * NewRunWeaponColumns;

            if (weapon < lastRowStart)
            {
                return TrySelectNewRunWeapon(count - 1);
            }

            return column >= 0 && TrySelectNewRunGuided();
        }

        // ---- New Run: what the permanent progression adds to a start weapon (playtest 2026-11-22) ----
        // The same pool and interval chain PlayerCombatController.ResolveDamageMultiplier /
        // ResolveFireInterval use, from the Upgrades and the selected class's skill tree; cards,
        // relics and the class's own bonus are run things and stay out.
        private SkillModifierSnapshot _newRunSkills;
        private UpgradeSnapshot _newRunUpgrades;
        private string _newRunSnapshotClass;

        public WeaponStatSheet NewRunWeaponSheet(WeaponData weapon, bool withProgression)
        {
            if (!withProgression || weapon == null)
            {
                return WeaponStatSheet.FromData(weapon);
            }

            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            var classId = SelectedCharacterOption != null ? SelectedCharacterOption.CharacterId : string.Empty;

            if (definition != null && (_newRunSkills == null || _newRunSnapshotClass != classId))
            {
                var save = LoadMetaSave();

                if (save != null)
                {
                    _newRunSkills = SkillTreeRules.BuildSnapshot(save, definition.FindSkillTree(classId));
                    _newRunUpgrades = UpgradeSnapshot.Build(save, definition.UpgradeCatalog);
                    _newRunSnapshotClass = classId;
                }
            }

            if (_newRunSkills == null || _newRunUpgrades == null)
            {
                return WeaponStatSheet.FromData(weapon);
            }

            var pool = 1f + (_newRunUpgrades.GetIncreaseMultiplier(weapon.WeaponId, UpgradableStat.Damage) - 1f)
                + (_newRunSkills[SkillEffectTarget.WeaponDamageMultiplier] - 1f);
            var interval = _newRunUpgrades.GetReductionMultiplier(weapon.WeaponId, UpgradableStat.FireSpeed)
                * _newRunSkills[SkillEffectTarget.WeaponFireIntervalMultiplier];
            var magazine = Mathf.RoundToInt(_newRunUpgrades.Get(weapon.WeaponId, UpgradableStat.Magazine))
                + Mathf.RoundToInt(_newRunSkills[SkillEffectTarget.MagazineSize]);
            var reload = _newRunUpgrades.GetReductionMultiplier(weapon.WeaponId, UpgradableStat.ReloadSpeed)
                * _newRunSkills[SkillEffectTarget.ReloadTimeMultiplier];
            var crit = _newRunSkills[SkillEffectTarget.CriticalChance] + _newRunUpgrades.Get(weapon.WeaponId, UpgradableStat.CriticalChance);
            return WeaponStatSheet.FromData(weapon, 0, Mathf.Max(0.1f, pool), interval, magazine, reload, crit,
                _newRunUpgrades.Get(weapon.WeaponId, UpgradableStat.StatusPower), _newRunUpgrades.Get(weapon.WeaponId, UpgradableStat.StatusDuration));
        }

        // A purchase in Progression changes the numbers; the next New Run reads them again.
        private void ForgetNewRunProgression()
        {
            _newRunSkills = null;
            _newRunUpgrades = null;
        }

        // ---- Profiles (P3-1) ----------------------------------------------------------------------

        private bool _profileDeleteFocused;
        private float _profileDeleteHold;
        private bool _profileDeleteNeedsRelease;
        private HeartforgeInputReaderHandle _confirmReader;

        public int ProfileFocusIndex => _profileRowIndex;

        public bool ProfileDeleteFocused => _profileDeleteFocused;

        public float ProfileDeleteProgress => Mathf.Clamp01(_profileDeleteHold / ProfileDeleteHoldSeconds);

        public bool ProfileShowsCards => _activePanelData != null && _pendingPanelRoute == MainMenuRoute.Profile;

        public bool TrySelectProfileCard(int index)
        {
            if (!ProfileShowsCards || _profileRenaming || index < 0 || index >= ProfileSelection.ProfileCount || (index == _profileRowIndex && !_profileDeleteFocused))
            {
                return false;
            }

            _profileRowIndex = index;
            _profileDeleteFocused = false;
            _profileDeleteHold = 0f;
            RouteTargetChanged?.Invoke();
            return true;
        }

        public bool TrySelectProfileDelete()
        {
            if (!ProfileShowsCards || _profileDeleteFocused || _profileRenaming)
            {
                return false;
            }

            _profileDeleteFocused = true;
            _profileDeleteHold = 0f;
            _profileDeleteNeedsRelease = true;
            RouteTargetChanged?.Invoke();
            return true;
        }

        private bool TryNavigateProfiles(Vector2 input)
        {
            if (Mathf.Abs(input.x) >= 0.5f && Mathf.Abs(input.x) > Mathf.Abs(input.y))
            {
                return !_profileDeleteFocused
                    && TrySelectProfileCard(Mathf.Clamp(_profileRowIndex + (input.x > 0f ? 1 : -1), 0, ProfileSelection.ProfileCount - 1));
            }

            if (Mathf.Abs(input.y) < 0.5f)
            {
                return false;
            }

            if (input.y < 0f)
            {
                return TrySelectProfileDelete();
            }

            if (!_profileDeleteFocused)
            {
                return false;
            }

            _profileDeleteFocused = false;
            _profileDeleteHold = 0f;
            RouteTargetChanged?.Invoke();
            return true;
        }

        // Delete is held, not pressed (P3-1): Confirm or the mouse button kept down on the delete
        // row for two seconds. A press that arrived with the focus (the mouse click that moved it
        // there) has to be released first, so nothing is deleted by accident.
        private void TickProfileDeleteHold()
        {
            if (!ProfileShowsCards || !_profileDeleteFocused)
            {
                _profileDeleteHold = 0f;
                return;
            }

            var held = IsConfirmHeld();

            if (!held)
            {
                _profileDeleteNeedsRelease = false;

                if (_profileDeleteHold > 0f)
                {
                    _profileDeleteHold = 0f;
                    RouteTargetChanged?.Invoke();
                }

                return;
            }

            if (_profileDeleteNeedsRelease)
            {
                return;
            }

            _profileDeleteHold += Time.unscaledDeltaTime;

            if (_profileDeleteHold >= ProfileDeleteHoldSeconds)
            {
                ProfileSelection.DeleteProfile(_profileRowIndex + 1);
                _profileDeleteHold = 0f;
                _profileDeleteFocused = false;
                _profileDeleteNeedsRelease = true;
            }

            RouteTargetChanged?.Invoke();
        }

        private bool IsConfirmHeld()
        {
            if (_confirmReader.Reader == null)
            {
                _confirmReader.Resolve(gameObject.scene);
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            return (_confirmReader.Reader != null && _confirmReader.Reader.IsUiConfirmHeld)
                || (mouse != null && mouse.leftButton.isPressed && ProfileDeletePointerInside);
        }

        // Set by MainMenuCardsView while the pointer is over the delete row.
        public bool ProfileDeletePointerInside { get; set; }

        // ---- Renaming a profile (playtest 2026-11-18, Q8) ------------------------------------------
        // R or the gamepad's Y on a profile card; the keyboard types straight into the card. A gamepad
        // gets the game's own letter grid (owner 2026-11-30: works with or without Steam): the stick
        // walks it, A presses a key, B deletes (or cancels when empty), X deletes, Y switches case,
        // Start saves. While a name is typed, every menu key is swallowed (Q, E, I and WASD are bound
        // to menu actions). A fresh profile and the very first start ask for a name by themselves.

        private bool _profileRenaming;
        private bool _profileRenameByPad;
        private int _profileRenameFrame;
        private string _profileRenameText = string.Empty;
        private int _profileNameAskedFor = -1;
        private bool _firstStartChecked;
        private readonly OnScreenKeyboard _nameKeyboard = new OnScreenKeyboard();

        public bool ProfileRenaming => _profileRenaming;

        public bool ProfileKeyboardVisible => _profileRenaming && _profileRenameByPad;

        public OnScreenKeyboard ProfileKeyboard => _nameKeyboard;

        private static bool IsFreshProfile(int index) => !ProfileSelection.Summarize(index).IsUsed && ProfileSelection.CustomName(index).Length == 0;

        // Asked once per opening of the Profiles panel, so Cancel on the name does not loop.
        private bool TryAskNameForFreshProfile()
        {
            var index = _profileRowIndex + 1;

            if (_profileNameAskedFor == index || !IsFreshProfile(index))
            {
                return false;
            }

            _profileNameAskedFor = index;
            BeginProfileRename(IsUsingPad());
            return true;
        }

        private bool IsUsingPad()
        {
            if (_confirmReader.Reader == null)
            {
                _confirmReader.Resolve(gameObject.scene);
            }

            return _confirmReader.Reader != null && _confirmReader.Reader.IsUsingGamepad;
        }

        // The very first start: no profile has been played or named yet. Opens Profiles with the
        // name field once the logo has gone. Never in an autopilot session (it plays Profile 2).
        private void TickFirstStartName()
        {
            if (_firstStartChecked || MainMenuLogoIntro.BlocksInput || _activePanelData != null || (_activeTarget != null && _activeTarget.IsOpen))
            {
                return;
            }

            _firstStartChecked = true;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("Heartforge.DebugAutopilot.ActiveSession", false))
            {
                return;
            }
#endif
            for (var index = 1; index <= ProfileSelection.ProfileCount; index++)
            {
                if (!IsFreshProfile(index))
                {
                    return;
                }
            }

            OnRouteConfirmed(MainMenuRoute.Profile);
            TryAskNameForFreshProfile();
        }

        private void MoveNameKey(Vector2 input)
        {
            var step = Mathf.Abs(input.x) >= Mathf.Abs(input.y)
                ? new Vector2Int(input.x > 0.5f ? 1 : input.x < -0.5f ? -1 : 0, 0)
                : new Vector2Int(0, input.y > 0.5f ? 1 : input.y < -0.5f ? -1 : 0);

            if (step != Vector2Int.zero)
            {
                _nameKeyboard.Move(step);
                RouteTargetChanged?.Invoke();
            }
        }

        private void PressNameKey()
        {
            // The A that opened the field (a fresh profile's Use) must not also type a letter.
            if (Time.frameCount == _profileRenameFrame)
            {
                return;
            }

            if (_nameKeyboard.Press(ref _profileRenameText, ProfileSelection.MaxNameLength))
            {
                EndProfileRename(true);
                return;
            }

            RouteTargetChanged?.Invoke();
        }

        private void DeleteNameCharacter()
        {
            _profileRenameText = OnScreenKeyboard.Backspace(_profileRenameText);
            RouteTargetChanged?.Invoke();
        }

        public string ProfileRenameText => _profileRenameText;

        private void TickProfileRename()
        {
            if (!ProfileShowsCards)
            {
                EndProfileRename(false);
                return;
            }

            var keyboard = UnityEngine.InputSystem.Keyboard.current;

            if (!_profileRenaming)
            {
                var gamepad = UnityEngine.InputSystem.Gamepad.current;
                var byPad = gamepad != null && gamepad.buttonNorth.wasPressedThisFrame;

                if (!_profileDeleteFocused && (byPad || (keyboard != null && keyboard.rKey.wasPressedThisFrame)))
                {
                    BeginProfileRename(byPad);
                }

                return;
            }

            if (keyboard != null && keyboard.backspaceKey.wasPressedThisFrame && _profileRenameText.Length > 0)
            {
                DeleteNameCharacter();
            }

            var pad = UnityEngine.InputSystem.Gamepad.current;

            if (!_profileRenameByPad || pad == null || Time.frameCount == _profileRenameFrame)
            {
                return;
            }

            if (pad.startButton.wasPressedThisFrame)
            {
                EndProfileRename(true);
            }
            else if (pad.buttonWest.wasPressedThisFrame)
            {
                DeleteNameCharacter();
            }
            else if (pad.buttonNorth.wasPressedThisFrame)
            {
                _nameKeyboard.ToggleCase();
                RouteTargetChanged?.Invoke();
            }
        }

        private void BeginProfileRename(bool byGamepad)
        {
            _profileRenaming = true;
            _profileRenameByPad = byGamepad;
            _profileRenameFrame = Time.frameCount;
            _profileRenameText = ProfileSelection.CustomName(_profileRowIndex + 1);
            _nameKeyboard.Reset();
            RouteTargetChanged?.Invoke();

            var keyboard = UnityEngine.InputSystem.Keyboard.current;

            if (keyboard != null)
            {
                keyboard.onTextInput += OnProfileRenameText;
            }
        }

        private void OnProfileRenameText(char character)
        {
            // The R that opened the field arrives as text in the same frame.
            if (!_profileRenaming || Time.frameCount == _profileRenameFrame || char.IsControl(character)
                || _profileRenameText.Length >= ProfileSelection.MaxNameLength)
            {
                return;
            }

            _profileRenameText += character;
            RouteTargetChanged?.Invoke();
        }

        // Confirm saves (an empty name is "Profile N" again), Cancel keeps the old name.
        private void EndProfileRename(bool save)
        {
            if (!_profileRenaming)
            {
                return;
            }

            _profileRenaming = false;
            _profileRenameByPad = false;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;

            if (keyboard != null)
            {
                keyboard.onTextInput -= OnProfileRenameText;
            }

            if (save)
            {
                ProfileSelection.Rename(_profileRowIndex + 1, _profileRenameText);
            }

            RouteTargetChanged?.Invoke();

            // A fresh profile was asked for its name on Use (or on the first start): with the name
            // given or skipped it is used at once, without a second Use.
            if (_profileNameAskedFor == _profileRowIndex + 1 && ProfileShowsCards)
            {
                _profileNameAskedFor = -1;
                CloseActivePanel();
            }
        }

        public ProfileSelection.ProfileSummary SummarizeProfile(int index) => ProfileSelection.Summarize(index + 1);

        public CharacterData FindCharacter(string characterId)
        {
            var options = CharacterOptions;

            for (var index = 0; options != null && index < options.Length; index++)
            {
                if (options[index] != null && options[index].CharacterId == characterId)
                {
                    return options[index];
                }
            }

            return options != null && options.Length > 0 ? options[0] : null;
        }

        // ---- Quit (P5-1) --------------------------------------------------------------------------

        private bool _quitStayFocused;

        public bool QuitShowsDialog => _activePanelData != null && _pendingPanelRoute == MainMenuRoute.Quit;

        public bool QuitStayFocused => _quitStayFocused;

        public string QuitRunLine
        {
            get
            {
                var run = SaveManager != null ? SaveManager.LoadRunSaveData() : null;

                return run != null && run.HasActiveRun
                    ? LocalizationService.Resolve("Your run is saved - Stage ", "Dein Run ist gespeichert - Stage ") + run.StageIndex
                        + LocalizationService.Resolve(", wave ", ", Welle ") + run.WaveIndex + "."
                    : LocalizationService.Resolve("Your progress is saved.", "Dein Fortschritt ist gespeichert.");
            }
        }

        public bool TrySetQuitFocus(bool stay)
        {
            if (!QuitShowsDialog || stay == _quitStayFocused)
            {
                return false;
            }

            _quitStayFocused = stay;
            RouteTargetChanged?.Invoke();
            return true;
        }

        private bool TryNavigateQuit(Vector2 input)
        {
            return Mathf.Abs(input.x) >= 0.5f && TrySetQuitFocus(input.x > 0f);
        }

        // ---- The main menu's live lines (P1-1) ------------------------------------------------------

        public readonly struct ContinueSummary
        {
            public ContinueSummary(bool exists, string line, IReadOnlyList<WeaponData> weapons, float seconds)
            {
                Exists = exists;
                Line = line;
                Weapons = weapons;
                Seconds = seconds;
            }

            public bool Exists { get; }

            public string Line { get; }

            public IReadOnlyList<WeaponData> Weapons { get; }

            public float Seconds { get; }
        }

        private readonly List<WeaponData> _continueWeapons = new List<WeaponData>();

        // "Stage 2 · Reactor Depths · wave 3 of 6 · Engineer", the equipped weapons and the run
        // time - what Continue continues.
        public ContinueSummary DescribeContinue()
        {
            var run = SaveManager != null ? SaveManager.LoadRunSaveData() : null;

            if (run == null || !run.HasActiveRun)
            {
                return new ContinueSummary(false, string.Empty, System.Array.Empty<WeaponData>(), 0f);
            }

            var stages = _executionData != null && _executionData.StageProgression != null ? _executionData.StageProgression.Stages : null;
            var stage = stages != null && run.StageIndex >= 1 && run.StageIndex <= stages.Length ? stages[run.StageIndex - 1] : null;
            var waves = stage != null && stage.Waves != null ? stage.Waves.Length : 0;
            var save = LoadMetaSave();
            var character = save != null ? FindCharacter(save.SelectedCharacterId) : null;

            var line = LocalizationService.Resolve("Stage ", "Stage ") + run.StageIndex
                + (stage != null ? "  ·  " + stage.DisplayName : string.Empty)
                // A run saved on the boss's reward screen is past its last wave ("wave 7 of 6").
                + "  ·  " + (run.IsBossEncounterActive || (waves > 0 && run.WaveIndex > waves)
                    ? LocalizationService.Resolve("boss", "Boss")
                    : LocalizationService.Resolve("wave ", "Welle ") + run.WaveIndex + (waves > 0 ? LocalizationService.Resolve(" of ", " von ") + waves : string.Empty))
                + (character != null ? "  ·  " + character.DisplayName : string.Empty);

            _continueWeapons.Clear();
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            var catalog = definition != null ? definition.UpgradeWeapons : null;

            for (var index = 0; catalog != null && run.EquippedWeaponIds != null && index < run.EquippedWeaponIds.Count; index++)
            {
                var weapon = catalog.FindById(run.EquippedWeaponIds[index]);

                if (weapon != null)
                {
                    _continueWeapons.Add(weapon);
                }
            }

            return new ContinueSummary(true, line, _continueWeapons, run.ElapsedActiveSeconds);
        }

        // "3 things to buy" on the Progression row: the sum of the Progression tabs' green counts.
        public int ProgressionBuyableTotal
        {
            get
            {
                var progression = MetaProgressionTarget as MetaProgressionRouteTargetController;
                return progression != null ? progression.BuyableTotal : 0;
            }
        }

        // "38 / 42 cards" on the Records row; read when the menu refreshes, not per frame.
        public string RecordsCardsLabel
        {
            get
            {
                RefreshRecordsCards();
                var total = 0;

                foreach (var entry in _recordsCards)
                {
                    total += entry.Card.IsClassCard ? 0 : 1;
                }

                return total > 0 ? RecordsCollectedCount + " / " + total + LocalizationService.Resolve(" cards", " Karten") : string.Empty;
            }
        }

        // ---- Records dashboard (P6-1) -----------------------------------------------------------------

        public StatisticsSaveData RecordsStatistics => SaveManager != null ? SaveManager.LoadStatisticsSaveData(new StatisticsSaveData()) : null;

        public RunHistorySaveData RecordsHistory => SaveManager != null ? SaveManager.LoadRunHistorySaveData() : null;

        public WeaponData FindWeapon(string weaponId)
        {
            var definition = _metaProgressionService != null ? _metaProgressionService.DefinitionData : null;
            return definition != null && definition.UpgradeWeapons != null ? definition.UpgradeWeapons.FindById(weaponId) : null;
        }

        // The menu scene carries its own reader; the one beside this controller decides the device.
        private struct HeartforgeInputReaderHandle
        {
            public Heartforge.Input.HeartforgeInputReader Reader;

            public void Resolve(UnityEngine.SceneManagement.Scene scene)
            {
                foreach (var reader in Object.FindObjectsByType<Heartforge.Input.HeartforgeInputReader>(FindObjectsSortMode.None))
                {
                    if (reader.gameObject.scene == scene || Reader == null)
                    {
                        Reader = reader;
                    }
                }
            }
        }
    }
}
