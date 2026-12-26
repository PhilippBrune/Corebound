using System;
using System.Collections.Generic;
using System.Text;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Weapons;
using Heartforge.Input;
using Heartforge.MetaProgression.SkillTree;
using Heartforge.SaveSystem;
using Heartforge.UI;
using Heartforge.UI.Cards;
using Heartforge.UI.MainMenu;
using UnityEngine;

namespace Heartforge.MetaProgression
{
    // The main menu's Progression route (2026-09-22). One route, five tabs since 2026-11-30:
    //
    //   Unlocks | Upgrades | Map | Ascension | Quests
    //
    // Progression.md asks for its own route and Progression.md for a route with two tabs; one route
    // with tabs is fewer menu entries. Unlocks is a card shelf (ProgressionShelfLayout), Upgrades a
    // list of items with the chosen item's tracks beside it (ProgressionUpgradesView, 0.4.4 G10),
    // the Map is the whole skill tree with its four branches as regions round the class portrait
    // (owner decision 2026-11-30, replacing one tab per branch). LB/RB switch tab - on the Map they
    // first step through the regions. The stick moves on the shelf and the map, Confirm buys. Nothing here decides whether a
    // purchase is allowed - SkillTreeRules and UpgradeRules do; this only lays out rows and says,
    // in words, why something cannot be bought.
    public sealed class MetaProgressionRouteTargetController : MonoBehaviour, IMainMenuInteractiveRouteTarget
    {
        public enum RowState
        {
            Owned,
            Available,
            Unaffordable,
            Locked,
            Header,
            Action
        }

        private enum Tab
        {
            Unlocks,
            Upgrades,
            Map,
            Ascension,
            Quests
        }

        private readonly List<DisplayRow> _rows = new List<DisplayRow>();
        private readonly List<RowCommand> _commands = new List<RowCommand>();
        private readonly List<string> _tabNames = new List<string>();
        private readonly StringBuilder _builder = new StringBuilder(256);

        [SerializeField] private MetaProgressionService _metaProgressionService;
        [SerializeField] private InputAssistData _inputAssistData;

        private float NavigationThreshold => _inputAssistData != null ? _inputAssistData.MenuNavigateThreshold : InputAssistData.DefaultMenuNavigateThreshold;

        private bool _isOpen;
        private int _tabIndex;
        private int _selectedRow;
        private bool _respecArmed;
        private string _statusMessage = string.Empty;

        // PROGRESSION_SCREEN_2026-10-20, P3-1: owned unlocks fold into one line until opened.
        private bool _showOwnedUnlocks;

        // The Map's region (branch index) the selection is in or was last in; LB/RB step from it.
        private int _mapRegion;

        // P4-1: how many rows can be bought on each tab right now, for the tab badges.
        private int[] _buyableCounts = new int[0];
        private bool _buyableCountsDirty = true;

        public event Action TargetChanged;

        // A Map node that cannot be bought was pressed (PLAYTEST_2026-12-22 E13); raised after the redraw.
        public event Action NodeRefused;

        public bool IsOpen => _isOpen;

        public MainMenuRoute Route => MainMenuRoute.MetaProgression;

        public IReadOnlyList<DisplayRow> Rows => _rows;

        public string Title => LocalizationService.Resolve("Progression", "Fortschritt");

        public string TabStrip => BuildTabStrip();

        public string CurrencyLabel
        {
            get
            {
                if (_metaProgressionService == null)
                {
                    return string.Empty;
                }

                var alloyName = _metaProgressionService.DefinitionData != null ? _metaProgressionService.DefinitionData.MetaCurrencyLabel : "Alloy";
                return alloyName + ": " + _metaProgressionService.AlloyBalance
                    + "     " + SkillPointText
                    + "     " + AscensionText;
            }
        }

        // The header's parts, so the presenter can put the Alloy and Skill Point icons (Assets 92,
        // 93) next to their own numbers.
        public string AlloyText => _metaProgressionService == null ? string.Empty
            : (_metaProgressionService.DefinitionData != null ? _metaProgressionService.DefinitionData.MetaCurrencyLabel : "Alloy") + ": " + _metaProgressionService.AlloyBalance;

        // K3-2 (CHARACTER_CLASSES_2026-09-30): Skill Points are earned by the account but spent per
        // class, so the header names whose tree and whose balance this is. The class is picked on
        // the New Run panel.
        public string SkillPointText => _metaProgressionService == null ? string.Empty
            : LocalizationService.Resolve("Skill Points", "Fertigkeitspunkte") + ActiveClassSuffix + ": " + _metaProgressionService.SkillPointsAvailable;

        private string ActiveClassSuffix
        {
            get
            {
                var definition = _metaProgressionService.DefinitionData;
                var save = _metaProgressionService.SaveData;

                if (definition == null || save == null || definition.Characters == null || definition.Characters.Length < 2)
                {
                    return string.Empty;
                }

                var character = definition.FindCharacter(save.SelectedCharacterId);
                return character != null ? " (" + character.DisplayName + ")" : string.Empty;
            }
        }

        // ---- Header chips (PROGRESSION_SCREEN P4-1) ------------------------------------------------

        public int AlloyBalance => _metaProgressionService != null ? _metaProgressionService.AlloyBalance : 0;

        public string AlloyName => _metaProgressionService != null && _metaProgressionService.DefinitionData != null
            ? _metaProgressionService.DefinitionData.MetaCurrencyLabel
            : "Alloy";

        public int SkillPointBalance => _metaProgressionService != null ? _metaProgressionService.SkillPointsAvailable : 0;

        // Whose tree and whose balance it is, under the number (K3-2: SP are spent per class).
        public string SkillPointCaption
        {
            get
            {
                var suffix = _metaProgressionService != null ? ActiveClassSuffix.Trim().Trim('(', ')') : string.Empty;
                return LocalizationService.Resolve("Skill Points", "Fertigkeitspunkte") + (suffix.Length > 0 ? "  ·  " + suffix : string.Empty);
            }
        }

        public string LevelTitle
        {
            get
            {
                var save = _metaProgressionService != null ? _metaProgressionService.SaveData : null;

                if (save == null)
                {
                    return string.Empty;
                }

                return save.IsAtLevelCap
                    ? LocalizationService.Resolve("Temper ", "Härtung ") + save.ParagonLevel
                    : LocalizationService.Resolve("Level ", "Stufe ") + save.Level + " / " + MetaProgressionSaveData.MaxLevel;
            }
        }

        public float LevelProgress
        {
            get
            {
                var save = _metaProgressionService != null ? _metaProgressionService.SaveData : null;
                return save != null && save.ExperienceForNextLevel > 0 ? Mathf.Clamp01(save.Experience / (float)save.ExperienceForNextLevel) : 0f;
            }
        }

        public bool HasAscensionPoints => _metaProgressionService != null && _metaProgressionService.SaveData != null && _metaProgressionService.SaveData.IsAtLevelCap;

        public int AscensionPointBalance => _metaProgressionService != null && _metaProgressionService.SaveData != null ? _metaProgressionService.SaveData.AscensionPointsAvailable : 0;

        public ProgressionDetail SelectedDetail => _selectedRow >= 0 && _selectedRow < _commands.Count ? _commands[_selectedRow].Detail : ProgressionDetail.Info(string.Empty);

        public string SelectedDescription => _selectedRow >= 0 && _selectedRow < _commands.Count ? _commands[_selectedRow].Description : string.Empty;

        public string SelectedReason => _selectedRow >= 0 && _selectedRow < _commands.Count ? _commands[_selectedRow].Reason : string.Empty;

        public string StatusMessage => _statusMessage;

        public int BuyableCount(int tabIndex)
        {
            if (_buyableCountsDirty)
            {
                RefreshBuyableCounts();
            }

            return tabIndex >= 0 && tabIndex < _buyableCounts.Length ? _buyableCounts[tabIndex] : 0;
        }

        // The main menu's Progression row (MAIN_MENU_2026-10-26 P1-1): everything buyable on the
        // profile that is active now, so recounted on every read - the menu reads it on open and
        // after a profile change, not per frame.
        public int BuyableTotal
        {
            get
            {
                RefreshBuyableCounts();
                var total = 0;

                foreach (var count in _buyableCounts)
                {
                    total += count;
                }

                return total;
            }
        }

        // Builds every tab's rows once into the same list the screen uses, counts what is buyable,
        // and puts the open tab back. Only on open and after a change, never per frame.
        private void RefreshBuyableCounts()
        {
            _buyableCountsDirty = false;

            if (_metaProgressionService == null || _metaProgressionService.DefinitionData == null)
            {
                _buyableCounts = new int[0];
                return;
            }

            var tabCount = ResolveTabCount();
            var counts = new int[tabCount];
            var openTab = _tabIndex;
            var openRow = _selectedRow;

            for (var tab = 0; tab < tabCount; tab++)
            {
                _tabIndex = tab;
                _commands.Clear();
                BuildRowsForTab();

                foreach (var command in _commands)
                {
                    if (command.State == RowState.Available)
                    {
                        counts[tab]++;
                    }
                }
            }

            _tabIndex = openTab;
            _selectedRow = openRow;
            _buyableCounts = counts;
            RebuildRows();
        }

        // Level until the cap, then Paragon level and the Ascension Points it has paid.
        public string AscensionText
        {
            get
            {
                var save = _metaProgressionService != null ? _metaProgressionService.SaveData : null;

                if (save == null)
                {
                    return string.Empty;
                }

                return save.IsAtLevelCap
                    ? LocalizationService.Resolve("Temper ", "Härtung ") + save.ParagonLevel + "   " + save.AscensionPointsAvailable + LocalizationService.Resolve(" AP", " AP")
                    : LocalizationService.Resolve("Level ", "Stufe ") + save.Level + " / " + MetaProgressionSaveData.MaxLevel;
            }
        }

        // 0-3 while a skill branch tab is shown (the branch icon sheet's order), otherwise -1.
        // Every tab shows an emblem, not only the four branches (playtest 2026-09-22). Unlocks,
        // Upgrades and Ascension borrow icons that already exist rather than waiting for new art.
        public string ActiveTabIconPath
        {
            get
            {
                switch (ResolveTab())
                {
                    case Tab.Unlocks:
                        return "Assets/Art/Resources/resource_alloy_icon.png";
                    case Tab.Upgrades:
                        return "Assets/Art/UI/HUD/weapon_icon_sheet.png";
                    case Tab.Ascension:
                        return "Assets/Art/UI/SkillTree/ascension_rank_badge.png";
                    case Tab.Quests:
                        return "Assets/Art/Resources/resource_skill_point_icon.png";
                    default:
                        return string.Empty;
                }
            }
        }

        // True while the Map shows the node graph. Exposed so SkillTreeGraphPresenter can follow
        // the tab without owning it - selection and purchasing stay here, where they already work.
        public bool IsSkillBranchTabActive => ResolveTab() == Tab.Map;

        // Unlocks: the card shelf.
        public bool IsShelfTabActive => ResolveTab() == Tab.Unlocks;

        // ---- Upgrades (0.4.4 G10): every item is one row followed by its tracks, so the selected row says both
        // which item is open and whether the list or a track has the focus.

        private readonly List<ProgressionUpgradeItem> _upgradeItems = new List<ProgressionUpgradeItem>();
        private int _lastUpgradeItem;

        public bool IsUpgradesTabActive => ResolveTab() == Tab.Upgrades;

        public IReadOnlyList<ProgressionUpgradeItem> UpgradeItems => _upgradeItems;

        public int SelectedUpgradeItem => IsUpgradesTabActive ? ProgressionUpgradeItem.IndexAt(_upgradeItems, _selectedRow) : -1;

        public bool IsUpgradeTrackSelected => SelectedUpgradeItem >= 0 && _upgradeItems[SelectedUpgradeItem].Row != _selectedRow;

        public ProgressionDetail DetailAt(int row) => _commands[row].Detail;

        // The save the graph reads node state from. Exposed rather than re-loaded so the graph
        // and the rows can never disagree about what is bought.
        public SaveSystem.MetaProgressionSaveData SkillSaveData =>
            _metaProgressionService != null ? _metaProgressionService.SaveData : null;

        public SkillTreeDefinitionData ActiveSkillTree =>
            _metaProgressionService != null ? _metaProgressionService.ActiveSkillTree : null;

        // The Upgrades icon is one cell of the weapon sheet; everything else is a whole file.
        public bool ActiveTabIconIsWeaponSheet => ResolveTab() == Tab.Upgrades;

        // On the Map, the region the selection is in (its emblem shows in the header); else -1.
        public int ActiveBranchIndex => _metaProgressionService != null && _metaProgressionService.ActiveSkillTree != null && ResolveTab() == Tab.Map
            ? _mapRegion
            : -1;

        private int BranchCount
        {
            get
            {
                var tree = _metaProgressionService != null ? _metaProgressionService.ActiveSkillTree : null;
                return tree != null && tree.Branches != null ? tree.Branches.Length : 0;
            }
        }

        public string Summary
        {
            get
            {
                var description = _selectedRow >= 0 && _selectedRow < _commands.Count ? _commands[_selectedRow].Description : string.Empty;
                var status = string.IsNullOrEmpty(_statusMessage) ? string.Empty : "\n<color=#FFC75A>" + _statusMessage + "</color>";
                return description + status;
            }
        }

        // The controls as a glyph bar (P5-1): the active device's real keys, as on the card screens.
        public string FooterGlyphs(Heartforge.Input.IInputReader reader)
        {
            var tabs = Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "UI", "Previous", "LB", "Q") + " / "
                + Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "UI", "Next", "RB", "Tab");
            var map = IsSkillBranchTabActive;

            if (IsUpgradesTabActive)
            {
                var track = IsUpgradeTrackSelected;
                return Heartforge.UI.Cards.CardScreenGlyphs.Join(
                    tabs + LocalizationService.Resolve(" Tab", " Reiter"),
                    Heartforge.UI.Cards.CardScreenGlyphs.Paint("▲ ▼") + LocalizationService.Resolve(" Select", " Wählen"),
                    Heartforge.UI.Cards.CardScreenGlyphs.CompareKey() + LocalizationService.Resolve(" List / upgrades", " Liste / Verbesserungen"),
                    Heartforge.UI.Cards.CardScreenGlyphs.ConfirmKey(reader) + (track ? LocalizationService.Resolve(" Buy", " Kaufen") : LocalizationService.Resolve(" Upgrades", " Verbesserungen")),
                    Heartforge.UI.Cards.CardScreenGlyphs.CancelKey(reader) + (track ? LocalizationService.Resolve(" List", " Liste") : LocalizationService.Resolve(" Back", " Zurück")));
            }

            return Heartforge.UI.Cards.CardScreenGlyphs.Join(
                tabs + LocalizationService.Resolve(map ? " Region / tab" : " Tab", map ? " Region / Reiter" : " Reiter"),
                Heartforge.UI.Cards.CardScreenGlyphs.CompareKey() + LocalizationService.Resolve(map ? " Move on the map" : " Select", map ? " Auf der Karte bewegen" : " Wählen"),
                map ? LocalizationService.Resolve("Drag / wheel: pan, zoom", "Ziehen / Rad: schieben, zoomen") : string.Empty,
                map ? Heartforge.UI.Cards.CardScreenGlyphs.Paint(reader != null && reader.IsUsingGamepad ? "LT / RT" : LocalizationService.Resolve("Click", "Klick"))
                    + LocalizationService.Resolve(" Class", " Klasse") : string.Empty,
                Heartforge.UI.Cards.CardScreenGlyphs.ConfirmKey(reader) + LocalizationService.Resolve(" Buy", " Kaufen"),
                Heartforge.UI.Cards.CardScreenGlyphs.CancelKey(reader) + LocalizationService.Resolve(" Back", " Zurück"));
        }

        // ---- Presenter surface (playtest 2026-09-29) ----------------------------------------------
        //
        // "Check that I can click with the mouse everywhere. The Progression tabs are not
        // clickable." The tab strip was one rich-text string, so there was nothing to click. The
        // presenter now draws one label per tab and asks for these.

        public IReadOnlyList<string> TabNames
        {
            get
            {
                BuildTabStrip();
                return _tabNames;
            }
        }

        public int ActiveTabIndex => _tabIndex;

        public int SelectedRow => _selectedRow;

        public bool SelectTab(int tabIndex)
        {
            if (!_isOpen || tabIndex < 0 || tabIndex >= ResolveTabCount() || tabIndex == _tabIndex)
            {
                return false;
            }

            GoToTab(tabIndex, false);
            return true;
        }

        // Mouse hover on a row or node. Headers are information, not choices, so they are skipped
        // exactly as the keyboard skips them.
        public bool TrySelectRow(int rowIndex)
        {
            if (!_isOpen || rowIndex < 0 || rowIndex >= _commands.Count || rowIndex == _selectedRow)
            {
                return false;
            }

            if (_commands[rowIndex].State == RowState.Header)
            {
                return false;
            }

            _selectedRow = rowIndex;
            _respecArmed = false;
            _statusMessage = string.Empty;
            RebuildRows();
            TargetChanged?.Invoke();
            return true;
        }

        // The node in the region the selection is in (the old one-branch-per-tab meaning).
        public int FindGraphRow(int keyIndex, int subIndex)
        {
            return FindGraphRow(Mathf.Max(0, _mapRegion), keyIndex, subIndex);
        }

        public int FindGraphRow(int branchIndex, int keyIndex, int subIndex)
        {
            for (var index = 0; index < _commands.Count; index++)
            {
                var command = _commands[index];

                if (keyIndex >= 0 && command.GraphBranch == branchIndex && command.GraphKey == keyIndex && command.GraphSub == subIndex)
                {
                    return index;
                }
            }

            return -1;
        }

        public bool TryGetSelectedGraphNode(out int branchIndex, out int keyIndex, out int subIndex)
        {
            branchIndex = -1;
            keyIndex = -1;
            subIndex = -1;

            if (_selectedRow < 0 || _selectedRow >= _commands.Count || _commands[_selectedRow].GraphKey < 0)
            {
                return false;
            }

            branchIndex = _commands[_selectedRow].GraphBranch;
            keyIndex = _commands[_selectedRow].GraphKey;
            subIndex = _commands[_selectedRow].GraphSub;
            return true;
        }

        // The branch tab's one row that is not a node: Respec. The presenter draws it as a
        // button under the details column.
        public int RespecRowIndex => IsSkillBranchTabActive && _commands.Count > 0 && _commands[_commands.Count - 1].GraphKey < 0
            ? _commands.Count - 1
            : -1;

        public string SelectedLabel => _selectedRow >= 0 && _selectedRow < _commands.Count ? _commands[_selectedRow].Label.Trim() : string.Empty;

        public string SelectedStatus => _selectedRow >= 0 && _selectedRow < _commands.Count ? _commands[_selectedRow].Status : string.Empty;

        public RowState SelectedState => _selectedRow >= 0 && _selectedRow < _commands.Count ? _commands[_selectedRow].State : RowState.Header;

        // Nearest node anywhere on the map in the pushed direction, within a 50 degree cone, so the
        // stick crosses from one branch into the next. Down with nothing below reaches Respec; up
        // from Respec returns to the node the player left.
        private int _lastGraphRow = -1;

        private bool TryNavigateGraph(Vector2 direction)
        {
            var tree = _metaProgressionService.ActiveSkillTree;

            if (tree == null || tree.Branches == null || _commands.Count == 0)
            {
                return false;
            }

            if (_selectedRow == RespecRowIndex)
            {
                var back = _lastGraphRow >= 0 && _lastGraphRow < _commands.Count ? _lastGraphRow : 0;
                return direction.y > 0f && TrySelectRow(back);
            }

            if (!TryResolveGraphPosition(tree, _selectedRow, out var from))
            {
                return false;
            }

            var best = -1;
            var bestScore = float.MaxValue;

            for (var index = 0; index < _commands.Count; index++)
            {
                if (index == _selectedRow || !TryResolveGraphPosition(tree, index, out var to))
                {
                    continue;
                }

                var delta = to - from;
                var along = Vector2.Dot(delta, direction);

                if (along <= 1f)
                {
                    continue;
                }

                var sideways = Mathf.Abs(direction.x * delta.y - direction.y * delta.x);

                if (sideways > along * 1.2f)
                {
                    continue;
                }

                var score = along + sideways * 2f;

                if (score < bestScore)
                {
                    bestScore = score;
                    best = index;
                }
            }

            if (best >= 0)
            {
                _lastGraphRow = best;
                return TrySelectRow(best);
            }

            if (direction.y < 0f && RespecRowIndex >= 0)
            {
                _lastGraphRow = _selectedRow;
                return TrySelectRow(RespecRowIndex);
            }

            return false;
        }

        // Where the selected node sits on the Map, in graph units, for the view to follow.
        public bool TryGetSelectedGraphPosition(out Vector2 position)
        {
            position = Vector2.zero;
            var tree = ActiveSkillTree;
            return tree != null && tree.Branches != null && TryResolveGraphPosition(tree, _selectedRow, out position);
        }

        private bool TryResolveGraphPosition(SkillTreeDefinitionData tree, int rowIndex, out Vector2 position)
        {
            position = Vector2.zero;

            if (rowIndex < 0 || rowIndex >= _commands.Count || _commands[rowIndex].GraphKey < 0)
            {
                return false;
            }

            var branchIndex = _commands[rowIndex].GraphBranch;

            if (branchIndex < 0 || branchIndex >= tree.Branches.Length)
            {
                return false;
            }

            var branch = tree.Branches[branchIndex];
            var keyIndex = _commands[rowIndex].GraphKey;

            if (branch == null || branch.KeyNodes == null || keyIndex > branch.KeyNodes.Length)
            {
                return false;
            }

            // One past the last key node is the Ascension ring.
            if (keyIndex == branch.KeyNodes.Length)
            {
                tree.CollectAscensionBonuses(branch.BranchId, _ringBuffer);
                position = SkillTreeGraphLayout.RingNode(branchIndex, tree.Branches.Length, branch.KeyNodes.Length, _commands[rowIndex].GraphSub, _ringBuffer.Count);
                return true;
            }

            var keyPosition = SkillTreeGraphLayout.KeyNode(branch.KeyNodes[keyIndex], branchIndex, tree.Branches.Length, keyIndex);
            var subIndex = _commands[rowIndex].GraphSub;
            position = subIndex < 0 ? keyPosition : SkillTreeGraphLayout.SubNode(keyPosition, subIndex);
            return true;
        }

        private void OnEnable()
        {
            if (_metaProgressionService != null)
            {
                _metaProgressionService.ProgressionChanged += OnProgressionChanged;
            }
        }

        private void OnDisable()
        {
            if (_metaProgressionService != null)
            {
                _metaProgressionService.ProgressionChanged -= OnProgressionChanged;
            }
        }

        public void Open()
        {
            _isOpen = true;
            _selectedRow = 0;
            _lastUpgradeItem = 0;
            _respecArmed = false;
            _statusMessage = string.Empty;
            _buyableCountsDirty = true;
            RebuildRows();
            SkipToSelectableRow(1);
            TargetChanged?.Invoke();
        }

        public void Close()
        {
            _isOpen = false;
            TargetChanged?.Invoke();
        }

        public bool TryHandleNavigation(Vector2 navigationInput)
        {
            if (!_isOpen || _metaProgressionService == null || _metaProgressionService.DefinitionData == null)
            {
                return false;
            }

            var horizontal = Mathf.Abs(navigationInput.x) >= NavigationThreshold && Mathf.Abs(navigationInput.x) > Mathf.Abs(navigationInput.y);
            var vertical = Mathf.Abs(navigationInput.y) >= NavigationThreshold && Mathf.Abs(navigationInput.y) >= Mathf.Abs(navigationInput.x);

            if (!horizontal && !vertical)
            {
                return false;
            }

            // The Map and the shelf use all four directions to move; there only LB/RB switch tab.
            if (IsSkillBranchTabActive)
            {
                return TryNavigateGraph(horizontal
                    ? new Vector2(Mathf.Sign(navigationInput.x), 0f)
                    : new Vector2(0f, Mathf.Sign(navigationInput.y)));
            }

            if (IsUpgradesTabActive)
            {
                return TrySelectRow(ProgressionUpgradeItem.Step(_upgradeItems, _selectedRow,
                    horizontal ? (navigationInput.x > 0f ? 1 : -1) : 0,
                    vertical ? (navigationInput.y > 0f ? -1 : 1) : 0));
            }

            if (IsShelfTabActive)
            {
                var target = ProgressionShelfLayout.Step(BuildShelfCells(out var selectable), selectable, _selectedRow,
                    horizontal ? (navigationInput.x > 0f ? 1 : -1) : 0,
                    vertical ? (navigationInput.y > 0f ? -1 : 1) : 0);
                return target >= 0 && TrySelectRow(target);
            }

            if (horizontal)
            {
                GoToTab(_tabIndex + (navigationInput.x > 0f ? 1 : -1), navigationInput.x < 0f);
                return true;
            }

            if (_commands.Count == 0)
            {
                return false;
            }

            var direction = navigationInput.y > 0f ? -1 : 1;
            _selectedRow = (_selectedRow + direction + _commands.Count) % _commands.Count;
            SkipToSelectableRow(direction);
            _respecArmed = false;
            _statusMessage = string.Empty;
            RebuildRows();
            TargetChanged?.Invoke();
            return true;
        }

        public bool TryHandleConfirm()
        {
            if (!_isOpen || _metaProgressionService == null || _selectedRow < 0 || _selectedRow >= _commands.Count)
            {
                return false;
            }

            var command = _commands[_selectedRow];
            var result = command.Execute != null && command.Execute();

            if (result)
            {
                _metaProgressionService.Commit();
                _buyableCountsDirty = true;
            }

            RebuildRows();
            TargetChanged?.Invoke();

            // E13: a Map node that cannot be bought answers the press (pad A and click both end here).
            if (!result && command.GraphKey >= 0 && (command.State == RowState.Locked || command.State == RowState.Unaffordable))
            {
                NodeRefused?.Invoke();
            }

            return result;
        }

        // ---- Class row on the Map (PLAYTEST_2026-12-22 M3) ---------------------------------------
        //
        // Every class has its own tree, and the Map shows the selected class's. The row switches the
        // same SelectedCharacterId the New Run screen sets - one choice, not a second "viewed class".

        public CharacterData[] MapClasses => _metaProgressionService != null && _metaProgressionService.DefinitionData != null
            ? _metaProgressionService.DefinitionData.Characters
            : null;

        public int MapClassIndex
        {
            get
            {
                var classes = MapClasses;
                var selected = _metaProgressionService != null ? _metaProgressionService.SaveData.SelectedCharacterId : null;

                for (var index = 0; classes != null && index < classes.Length; index++)
                {
                    if (classes[index] != null && classes[index].CharacterId == selected)
                    {
                        return index;
                    }
                }

                return 0;
            }
        }

        public bool IsMapClassUnlocked(int index)
        {
            var classes = MapClasses;
            return classes != null && index >= 0 && index < classes.Length
                && CharacterUnlockRules.IsUnlocked(classes[index], _metaProgressionService.SaveData, _metaProgressionService.DefinitionData);
        }

        // The Map's nodes for the class shown: key and sub nodes and the Ascension ring.
        public int MapNodeCount(out int owned)
        {
            var count = 0;
            owned = 0;

            foreach (var command in _commands)
            {
                if (command.GraphKey >= 0)
                {
                    count++;
                    owned += command.State == RowState.Owned ? 1 : 0;
                }
            }

            return count;
        }

        // Click on a chip. A locked class cannot be picked.
        public bool SelectMapClass(int index)
        {
            var classes = MapClasses;

            if (!_isOpen || !IsSkillBranchTabActive || classes == null || index == MapClassIndex || !IsMapClassUnlocked(index))
            {
                return false;
            }

            _metaProgressionService.SaveData.SetSelectedCharacterId(classes[index].CharacterId);
            _respecArmed = false;
            _statusMessage = string.Empty;
            _metaProgressionService.Commit();
            _selectedRow = 0;
            RebuildRows();
            TrySelectRegion(0);
            TargetChanged?.Invoke();
            return true;
        }

        // LT / RT: the next unlocked class, round the row.
        public bool StepMapClass(int direction)
        {
            var classes = MapClasses;

            if (classes == null)
            {
                return false;
            }

            var unlocked = new bool[classes.Length];

            for (var index = 0; index < classes.Length; index++)
            {
                unlocked[index] = IsMapClassUnlocked(index);
            }

            return SelectMapClass(StepClass(unlocked, MapClassIndex, direction));
        }

        public static int StepClass(bool[] unlocked, int current, int direction)
        {
            var count = unlocked != null ? unlocked.Length : 0;
            var step = direction < 0 ? -1 : 1;

            for (var offset = 1; offset < count; offset++)
            {
                var index = ((current + step * offset) % count + count) % count;

                if (unlocked[index])
                {
                    return index;
                }
            }

            return current;
        }

        public bool TryHandleCancel()
        {
            if (!_isOpen)
            {
                return false;
            }

            // Out of the tracks first, back to their item in the list.
            if (IsUpgradeTrackSelected)
            {
                return TrySelectRow(_upgradeItems[SelectedUpgradeItem].Row);
            }

            Close();
            return true;
        }

        private void OnProgressionChanged()
        {
            _buyableCountsDirty = true;
            RebuildRows();
            TargetChanged?.Invoke();
        }

        // Tabs: Unlocks, Upgrades, Map, Ascension, Quests - the index is the Tab value.
        private static int ResolveTabCount()
        {
            return (int)Tab.Quests + 1;
        }

        // The shoulder buttons. On the Map they step region by region (Combat, Construction,
        // Industry, Command - clockwise from the top) and only past the last one to the next tab,
        // so every tab stays reachable with LB/RB alone.
        public void SwitchTab(int direction)
        {
            if (!_isOpen)
            {
                return;
            }

            var step = direction < 0 ? -1 : 1;

            if (IsSkillBranchTabActive && _mapRegion + step >= 0 && _mapRegion + step < BranchCount && TrySelectRegion(_mapRegion + step))
            {
                _respecArmed = false;
                _statusMessage = string.Empty;
                TargetChanged?.Invoke();
                return;
            }

            GoToTab(_tabIndex + step, step < 0);
        }

        // enterFromEnd: arriving on the Map from the tab after it lands on its last region.
        private void GoToTab(int tabIndex, bool enterFromEnd)
        {
            var tabCount = ResolveTabCount();
            _tabIndex = (tabIndex % tabCount + tabCount) % tabCount;
            _selectedRow = 0;
            _respecArmed = false;
            _statusMessage = string.Empty;
            RebuildRows();

            if (IsUpgradesTabActive && _lastUpgradeItem < _upgradeItems.Count)
            {
                _selectedRow = _upgradeItems[_lastUpgradeItem].Row;
            }

            if (!IsSkillBranchTabActive || !TrySelectRegion(enterFromEnd ? BranchCount - 1 : 0))
            {
                SkipToSelectableRow(1);
            }

            TargetChanged?.Invoke();
        }

        // Selects the region's first key node; the presenter centres the view on it.
        private bool TrySelectRegion(int branchIndex)
        {
            var row = FindGraphRow(branchIndex, 0, -1);

            if (row < 0)
            {
                return false;
            }

            _selectedRow = row;
            _mapRegion = branchIndex;
            RebuildRows();
            return true;
        }

        private ProgressionShelfLayout.Cell[] BuildShelfCells(out List<bool> selectable)
        {
            var isCard = new List<bool>(_commands.Count);
            selectable = new List<bool>(_commands.Count);

            foreach (var command in _commands)
            {
                isCard.Add(command.Card != null);
                selectable.Add(command.State != RowState.Header);
            }

            return ProgressionShelfLayout.Layout(isCard, ProgressionShelfLayout.Columns);
        }

        private Tab ResolveTab()
        {
            _tabIndex = Mathf.Clamp(_tabIndex, 0, ResolveTabCount() - 1);
            return (Tab)_tabIndex;
        }

        private string BuildTabStrip()
        {
            if (_metaProgressionService == null)
            {
                return string.Empty;
            }

            _tabNames.Clear();
            _tabNames.Add(LocalizationService.Resolve("Unlocks", "Freischaltungen"));
            _tabNames.Add(LocalizationService.Resolve("Upgrades", "Verbesserungen"));
            _tabNames.Add(LocalizationService.Resolve("Map", "Karte"));
            _tabNames.Add(LocalizationService.Resolve("Ascension", "Aufstieg"));
            _tabNames.Add(LocalizationService.Resolve("Quests", "Quests"));
            _builder.Clear();

            for (var index = 0; index < _tabNames.Count; index++)
            {
                if (index > 0)
                {
                    _builder.Append("   ");
                }

                _builder.Append(index == _tabIndex ? "<color=#FFC75A>[" + _tabNames[index] + "]</color>" : _tabNames[index]);
            }

            return _builder.ToString();
        }

        private void SkipToSelectableRow(int direction)
        {
            for (var guard = 0; guard < _commands.Count; guard++)
            {
                if (_selectedRow >= 0 && _selectedRow < _commands.Count && _commands[_selectedRow].State != RowState.Header)
                {
                    break;
                }

                _selectedRow = (_selectedRow + direction + _commands.Count) % _commands.Count;
            }

            RebuildRows();
        }

        private void RebuildRows()
        {
            _commands.Clear();

            if (_metaProgressionService == null || _metaProgressionService.DefinitionData == null)
            {
                _rows.Clear();
                return;
            }

            BuildRowsForTab();
            _selectedRow = Mathf.Clamp(_selectedRow, 0, Mathf.Max(0, _commands.Count - 1));
            _rows.Clear();

            for (var index = 0; index < _commands.Count; index++)
            {
                var command = _commands[index];
                _rows.Add(new DisplayRow(command.Label, command.Status, index == _selectedRow, command.State == RowState.Owned, command.State, command.Card));
            }

            if (IsUpgradesTabActive)
            {
                _lastUpgradeItem = Mathf.Max(0, SelectedUpgradeItem);
            }

            if (IsSkillBranchTabActive && _selectedRow < _commands.Count && _commands[_selectedRow].GraphBranch >= 0)
            {
                _mapRegion = _commands[_selectedRow].GraphBranch;
            }
        }

        private void BuildRowsForTab()
        {
            switch (ResolveTab())
            {
                case Tab.Unlocks:
                    BuildUnlockRows();
                    break;
                case Tab.Upgrades:
                    BuildUpgradeRows();
                    break;
                case Tab.Map:
                    BuildMapRows();
                    break;
                case Tab.Ascension:
                    BuildAscensionRows();
                    break;
                default:
                    BuildQuestRows();
                    break;
            }
        }

        // ---- Unlocks (Alloy) --------------------------------------------------------------------

        private void BuildUnlockRows()
        {
            var unlocks = _metaProgressionService.DefinitionData.Unlocks;

            if (unlocks == null)
            {
                return;
            }

            // PROGRESSION_SCREEN P3-1: what can be bought first, then what costs more than you have,
            // then what is earned elsewhere, and everything owned folded into one line at the end -
            // on a long-played profile the owned rows used to fill the top of the list.
            var all = new System.Collections.Generic.List<RowCommand>(unlocks.Length + 3);
            AddWeaponSlotSourceRows();
            all.AddRange(_commands);
            _commands.Clear();

            static string RequirementTitle(MetaProgressionDefinitionData.UnlockDefinition[] all, string id)
            {
                foreach (var candidate in all)
                {
                    if (candidate != null && candidate.UnlockId == id)
                    {
                        var title = candidate.Title;
                        var colon = title.IndexOf(':');
                        return colon > 0 ? title.Substring(0, colon) : title;
                    }
                }

                return id;
            }

            for (var index = 0; index < unlocks.Length; index++)
            {
                var unlock = unlocks[index];
                var unlockIndex = index;
                var owned = _metaProgressionService.IsUnlocked(unlock.UnlockId);
                var reachable = _metaProgressionService.CanBuyAfterRequirement(unlock);
                var affordable = reachable && _metaProgressionService.AlloyBalance >= unlock.Cost;
                var weapon = ResolveUnlockWeapon(unlock);
                all.Add(new RowCommand(
                    unlock.Title + "  ·  " + unlock.TargetSystem,
                    owned ? LocalizationService.Resolve("Owned", "Besessen")
                        : !reachable ? LocalizationService.Resolve("needs ", "braucht ") + RequirementTitle(unlocks, unlock.RequiresUnlockId)
                        : unlock.Cost + LocalizationService.Resolve(" Alloy", " Legierung"),
                    owned ? RowState.Owned : (affordable ? RowState.Available : RowState.Unaffordable),
                    unlock.Summary,
                    () => !owned && _metaProgressionService.TryPurchase(unlockIndex),
                    detail: new ProgressionDetail(unlock.Title, owned ? 1 : 0, 0, unlock.TargetSystem, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty,
                        unlock.Cost, AlloyName, _metaProgressionService.AlloyBalance, !owned && reachable, Heartforge.Gameplay.Cards.CardStat.Scrap, false),
                    card: CardFacePresentation.BuildUnlock(unlock.Title, unlock.TargetSystem, unlock.Summary, UnlockIcon(unlock, weapon), unlock.Cost,
                        _metaProgressionService.AlloyBalance, owned, reachable ? string.Empty : RequirementTitle(unlocks, unlock.RequiresUnlockId), weapon)));
            }

            var ownedCount = 0;

            foreach (var state in new[] { RowState.Available, RowState.Unaffordable, RowState.Header })
            {
                foreach (var command in all)
                {
                    if (command.State == state)
                    {
                        _commands.Add(command);
                    }
                }
            }

            foreach (var command in all)
            {
                if (command.State == RowState.Owned)
                {
                    ownedCount++;
                }
            }

            if (ownedCount == 0)
            {
                return;
            }

            _commands.Add(new RowCommand(
                (_showOwnedUnlocks ? "▾  " : "▸  ") + ownedCount + LocalizationService.Resolve(" owned", " besessen"),
                _showOwnedUnlocks ? LocalizationService.Resolve("hide", "ausblenden") : LocalizationService.Resolve("show", "zeigen"),
                RowState.Action,
                LocalizationService.Resolve("Everything already unlocked on this profile.", "Alles, was auf diesem Profil schon freigeschaltet ist."),
                () =>
                {
                    _showOwnedUnlocks = !_showOwnedUnlocks;
                    return false;
                },
                detail: ProgressionDetail.Info(ownedCount + LocalizationService.Resolve(" owned", " besessen"))));

            if (_showOwnedUnlocks)
            {
                foreach (var command in all)
                {
                    if (command.State == RowState.Owned)
                    {
                        _commands.Add(command);
                    }
                }
            }
        }

        // The weapon an unlock adds, for its card: the authored reward, else the "unlock_<weaponId>"
        // convention FindUnlockFor also accepts.
        private WeaponData ResolveUnlockWeapon(MetaProgressionDefinitionData.UnlockDefinition unlock)
        {
            if (unlock.WeaponReward != null)
            {
                return unlock.WeaponReward;
            }

            var catalog = _metaProgressionService.DefinitionData.UpgradeWeapons;
            var weapons = catalog != null ? catalog.Weapons : null;

            for (var index = 0; weapons != null && index < weapons.Length; index++)
            {
                if (weapons[index] != null && unlock.UnlockId == "unlock_" + weapons[index].WeaponId)
                {
                    return weapons[index];
                }
            }

            return null;
        }

        // The stat icon in an unlock card's hero slot, from what the unlock grants.
        private static Heartforge.Gameplay.Cards.CardStat UnlockIcon(MetaProgressionDefinitionData.UnlockDefinition unlock, WeaponData weapon)
        {
            return weapon != null ? Heartforge.Gameplay.Cards.CardStat.Damage
                : unlock.TowerReward != null ? Heartforge.Gameplay.Cards.CardStat.TowerDamage
                : unlock.CardReward != null ? Heartforge.Gameplay.Cards.CardStat.Status
                : unlock.StartLoadoutReward != null ? Heartforge.Gameplay.Cards.CardStat.Drone
                : unlock.WeaponSlotReward > 0 ? Heartforge.Gameplay.Cards.CardStat.Projectiles
                : Heartforge.Gameplay.Cards.CardStat.Scrap;
        }

        // Playtest 2026-09-22: "I can see how to unlock the 5th and 6th weapon slot, but how do I
        // unlock the 2nd, 3rd and 4th?" Slots 2-4 are not bought here, so they had no row at all.
        // They are listed as information (not selectable) above the Alloy unlocks, each with its
        // source and whether it is already earned.
        private void AddWeaponSlotSourceRows()
        {
            var save = _metaProgressionService.SaveData;
            var tree = _metaProgressionService.ActiveSkillTree;

            AddSlotSourceRow(
                LocalizationService.Resolve("Second Weapon Mount", "Zweite Waffenhalterung"),
                save.HasClearedAnyStage,
                LocalizationService.Resolve("Clear any stage once (beat its boss).", "Schließe einmal eine beliebige Stage ab (besiege ihren Boss)."));
            AddSlotSourceRow(
                LocalizationService.Resolve("Third Weapon Mount", "Dritte Waffenhalterung"),
                tree != null && save.GetSkillNodeRank(tree.CharacterId, "combat_armory") > 0,
                LocalizationService.Resolve("Skill tree, Combat branch: Armory.", "Fertigkeitsbaum, Zweig Kampf: Waffenkammer."));
            AddSlotSourceRow(
                LocalizationService.Resolve("Fourth Weapon Mount", "Vierte Waffenhalterung"),
                tree != null && save.GetSkillNodeRank(tree.CharacterId, "combat_full_arsenal") > 0,
                LocalizationService.Resolve("Skill tree, Combat branch: Full Arsenal.", "Fertigkeitsbaum, Zweig Kampf: Volles Arsenal."));
        }

        private void AddSlotSourceRow(string name, bool owned, string source)
        {
            _commands.Add(new RowCommand(
                name + "  ·  " + source,
                owned ? LocalizationService.Resolve("Owned", "Besessen") : LocalizationService.Resolve("Not yet", "Noch nicht"),
                owned ? RowState.Owned : RowState.Header,
                source,
                null,
                detail: ProgressionDetail.Info(name),
                card: CardFacePresentation.BuildUnlock(name, LocalizationService.Resolve("Weapons", "Waffen"), source,
                    Heartforge.Gameplay.Cards.CardStat.Projectiles, 0, 0, owned)));
        }

        // ---- Upgrades (Alloy, per weapon and per tower) -------------------------------------------

        private void BuildUpgradeRows()
        {
            var definition = _metaProgressionService.DefinitionData;
            var catalog = definition.UpgradeCatalog;
            var save = _metaProgressionService.SaveData;
            _upgradeItems.Clear();

            if (catalog == null)
            {
                return;
            }

            var weapons = definition.UpgradeWeapons != null ? definition.UpgradeWeapons.Weapons : null;

            if (weapons != null)
            {
                for (var index = 0; index < weapons.Length; index++)
                {
                    var weapon = weapons[index];

                    if (weapon == null)
                    {
                        continue;
                    }

                    var unlocked = definition.IsWeaponUnlocked(save, weapon);
                    var firstTrack = _commands.Count;
                    AddTrackRows(catalog, UpgradeTargetKind.Weapon, weapon.WeaponId, unlocked, stat => DescribeWeaponValue(weapon, stat), weapon);
                    AddUpgradeItem(weapon.DisplayName, weapon, null, unlocked, definition.FindUnlockFor(weapon, null), firstTrack);
                }
            }

            var towers = definition.UpgradeTowers != null ? definition.UpgradeTowers.Towers : null;

            if (towers != null)
            {
                for (var index = 0; index < towers.Length; index++)
                {
                    var tower = towers[index];

                    if (tower == null)
                    {
                        continue;
                    }

                    var unlocked = string.IsNullOrWhiteSpace(tower.RequiredUnlockId) || save.HasPurchased(tower.RequiredUnlockId);
                    var firstTrack = _commands.Count;
                    AddTrackRows(catalog, UpgradeTargetKind.Tower, tower.TowerId, unlocked, stat => DescribeTowerValue(tower, stat));
                    AddUpgradeItem(tower.DisplayName, null, tower, unlocked, definition.FindUnlock(tower.RequiredUnlockId), firstTrack);
                }
            }
        }

        // The item's own row, put in front of the tracks just added; pressing it goes to the first of them.
        private void AddUpgradeItem(string name, WeaponData weapon, TowerData tower, bool unlocked, MetaProgressionDefinitionData.UnlockDefinition unlock, int row)
        {
            var trackCount = _commands.Count - row;
            var bought = 0;
            var total = 0;
            var buyable = 0;

            for (var index = row; index < _commands.Count; index++)
            {
                bought += _commands[index].Detail.Rank;
                total += _commands[index].Detail.MaxRank;
                buyable += _commands[index].State == RowState.Available ? 1 : 0;
            }

            _upgradeItems.Add(new ProgressionUpgradeItem(name, weapon, tower, row, trackCount, bought, total, buyable, unlocked));

            var reason = unlocked ? string.Empty
                : unlock != null ? LocalizationService.Resolve("Locked. Unlock it on the Unlocks tab: ", "Gesperrt. Im Reiter Freischaltungen: ")
                    + unlock.Title + " (" + unlock.Cost + LocalizationService.Resolve(" Alloy).", " Legierung).")
                : LocalizationService.Resolve("Locked. Carry it once in a run first.", "Gesperrt. Trage es zuerst einmal in einem Run.");
            _commands.Insert(row, new RowCommand(
                name,
                bought + " / " + total + LocalizationService.Resolve(" ranks", " Ränge"),
                RowState.Action,
                buyable > 0
                    ? buyable + LocalizationService.Resolve(buyable == 1 ? " upgrade you can pay for now." : " upgrades you can pay for now.",
                        buyable == 1 ? " Verbesserung kannst du jetzt bezahlen." : " Verbesserungen kannst du jetzt bezahlen.")
                    : bought >= total ? LocalizationService.Resolve("Every upgrade bought.", "Jede Verbesserung gekauft.") : string.Empty,
                () =>
                {
                    _selectedRow = row + 1;
                    return false;
                },
                reason: reason));
        }

        private void AddTrackRows(UpgradeCatalogData catalog, UpgradeTargetKind kind, string itemId, bool unlocked, Func<UpgradableStat, float> baseValue,
            WeaponData weapon = null)
        {
            var save = _metaProgressionService.SaveData;

            for (var index = 0; index < catalog.Tracks.Length; index++)
            {
                var track = catalog.Tracks[index];

                if (track == null || track.AppliesTo != kind)
                {
                    continue;
                }

                // A track that cannot change anything would be a trap for Alloy (Accuracy without spread, crit on a
                // status weapon, the status tracks on the others). Same rule as the mastery quest.
                if (kind == UpgradeTargetKind.Weapon && !UpgradeRules.IsTrackApplicable(track, weapon))
                {
                    continue;
                }

                var arcs = weapon != null && weapon.WeaponId == Heartforge.Gameplay.Combat.RunCombatEffects.ArcCasterWeaponId;
                var trackName = TrackName(track, arcs);

                var rank = save.GetUpgradeRank(itemId, (int)track.Stat);
                var result = UpgradeRules.Evaluate(save, track, itemId, unlocked);
                var pips = BuildPips(rank, track.MaxRank);
                var current = FormatTrackValue(track, baseValue(track.Stat), rank, arcs);
                var next = FormatTrackValue(track, baseValue(track.Stat), Mathf.Min(rank + 1, track.MaxRank), arcs);
                var values = rank >= track.MaxRank ? current : current + " → " + next;
                var status = result == UpgradePurchaseResult.MaxRank
                    ? LocalizationService.Resolve("Max", "Max")
                    : track.CostForRank(rank + 1) + LocalizationService.Resolve(" Alloy", " Legierung");
                var state = result == UpgradePurchaseResult.MaxRank ? RowState.Owned
                    : result == UpgradePurchaseResult.Purchased ? RowState.Available
                    : result == UpgradePurchaseResult.Locked ? RowState.Locked
                    : RowState.Unaffordable;
                var reason = result == UpgradePurchaseResult.Locked
                    ? LocalizationService.Resolve("Unlock this item first.", "Schalte diesen Gegenstand zuerst frei.")
                    : result == UpgradePurchaseResult.InsufficientAlloy
                        ? LocalizationService.Resolve("Not enough Alloy.", "Nicht genug Legierung.")
                        : string.Empty;

                var canBuy = result != UpgradePurchaseResult.MaxRank && result != UpgradePurchaseResult.Locked;
                var cost = rank >= track.MaxRank ? 0 : track.CostForRank(rank + 1);
                _commands.Add(new RowCommand(
                    "    " + trackName + "  " + pips + "  " + values,
                    status,
                    state,
                    TrackHint(track.Stat, arcs)
                    + LocalizationService.Resolve("Permanent - upgrades are never refunded.", "Dauerhaft - Verbesserungen werden nie erstattet.")
                        + (reason.Length > 0 ? "\n" + reason : string.Empty),
                    () => UpgradeRules.TryPurchase(save, track, itemId, unlocked) == UpgradePurchaseResult.Purchased,
                    detail: new ProgressionDetail(trackName, rank, track.MaxRank, trackName,
                        current, rank >= track.MaxRank ? string.Empty : next,
                        string.Empty, string.Empty, string.Empty,
                        cost, AlloyName, _metaProgressionService.AlloyBalance, canBuy,
                        UpgradeStatIcon(track.Stat), true)));
            }
        }

        // PLAYTEST_2026-12-22 U3: the Arc Caster's shock has no ticks and no clock, so its two status tracks
        // strengthen and widen its arcs (StatusUpgrades) and are named for that.
        private static string TrackName(UpgradeTrackData track, bool arcs)
        {
            if (arcs && track.Stat == UpgradableStat.StatusPower)
            {
                return LocalizationService.Resolve("Arc Damage", "Bogenschaden");
            }

            return arcs && track.Stat == UpgradableStat.StatusDuration ? LocalizationService.Resolve("Arc Reach", "Bogenreichweite") : track.DisplayName;
        }

        private static string TrackHint(UpgradableStat stat, bool arcs)
        {
            switch (stat)
            {
                case UpgradableStat.StatusPower:
                    return arcs
                        ? LocalizationService.Resolve("Arcs deal more of the hit.\n", "Bögen machen mehr vom Treffer.\n")
                        : LocalizationService.Resolve("Burn, poison and bleed tick harder; Freeze slows more.\n",
                            "Brand, Gift und Blutung ticken stärker; Frost verlangsamt mehr.\n");
                case UpgradableStat.StatusDuration:
                    return arcs
                        ? LocalizationService.Resolve("Arcs reach further.\n", "Bögen reichen weiter.\n")
                        : LocalizationService.Resolve("Statuses last longer; a bleed ticks more often before its final hit.\n",
                            "Statuseffekte halten länger; eine Blutung tickt öfter vor ihrem Schlusstreffer.\n");
                default:
                    return string.Empty;
            }
        }

        private static Heartforge.Gameplay.Cards.CardStat UpgradeStatIcon(UpgradableStat stat)
        {
            switch (stat)
            {
                case UpgradableStat.StatusPower:
                case UpgradableStat.StatusDuration:
                    return Heartforge.Gameplay.Cards.CardStat.Status;
                case UpgradableStat.FireSpeed:
                    return Heartforge.Gameplay.Cards.CardStat.FireRate;
                case UpgradableStat.Magazine:
                case UpgradableStat.ReloadSpeed:
                    return Heartforge.Gameplay.Cards.CardStat.Reload;
                case UpgradableStat.CriticalChance:
                    return Heartforge.Gameplay.Cards.CardStat.CritChance;
                case UpgradableStat.CriticalDamage:
                    return Heartforge.Gameplay.Cards.CardStat.CritDamage;
                case UpgradableStat.Accuracy:
                    return Heartforge.Gameplay.Cards.CardStat.Projectiles;
                case UpgradableStat.BuildDiscount:
                    return Heartforge.Gameplay.Cards.CardStat.ShopCost;
                case UpgradableStat.Range:
                    return Heartforge.Gameplay.Cards.CardStat.TowerDamage;
                default:
                    return Heartforge.Gameplay.Cards.CardStat.Damage;
            }
        }

        internal static string BuildPips(int rank, int maxRank)
        {
            var builder = new StringBuilder(maxRank + 24);
            builder.Append("<color=#FFC75A>");

            for (var index = 0; index < maxRank; index++)
            {
                if (index == rank)
                {
                    builder.Append("</color><color=#5C6470>");
                }

                builder.Append('■');
            }

            builder.Append("</color>");
            return builder.ToString();
        }

        // Progression.md shows the resulting number, except for Damage and Fire Speed: a 6-8 % step on a
        // small base rounds to the same text (Scorcher 0.09s -> 0.09s, PLAYTEST_2026-12-22 U1), so
        // those two show the track's total so far in percent ("+16%"). Fire Speed shows the shots-per-second
        // gain, not the interval cut: -40 % interval is +67 % fire rate (owner 2026-12-22).
        // Status Power shows its percent too, Status Duration the seconds it adds (the Arc Caster: metres of arc reach).
        public static string FormatTrackValue(UpgradeTrackData track, float baseValue, int rank, bool arcs = false)
        {
            if (track.Stat == UpgradableStat.StatusDuration)
            {
                var added = track.TotalValueAtRank(rank) * (arcs ? Heartforge.Gameplay.Combat.StatusUpgrades.ArcReachPerBonusSecond : 1f);
                return "+" + added.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + (arcs ? " m" : " s");
            }

            if (track.Stat == UpgradableStat.Damage || track.Stat == UpgradableStat.FireSpeed || track.Stat == UpgradableStat.StatusPower)
            {
                var total = Mathf.Abs(track.TotalValueAtRank(rank));
                var gain = track.Stat == UpgradableStat.FireSpeed ? 1f / (1f - total) - 1f : total;
                return "+" + Mathf.RoundToInt(gain * 100f) + LocalizationService.Resolve("%", " %");
            }

            return FormatValue(track.Stat, ApplyTrack(track, baseValue, rank));
        }

        private static float ApplyTrack(UpgradeTrackData track, float baseValue, int rank)
        {
            var total = track.TotalValueAtRank(rank);

            switch (track.Stat)
            {
                case UpgradableStat.Magazine:
                    return baseValue + total;
                case UpgradableStat.CriticalChance:
                    return baseValue + total * 100f;
                default:
                    return baseValue * (1f + total);
            }
        }

        private static string FormatValue(UpgradableStat stat, float value)
        {
            switch (stat)
            {
                case UpgradableStat.Magazine:
                    return Mathf.RoundToInt(value).ToString();
                case UpgradableStat.CriticalChance:
                    return value.ToString("0.#") + "%";
                case UpgradableStat.CriticalDamage:
                    return "x" + value.ToString("0.00");
                case UpgradableStat.FireSpeed:
                case UpgradableStat.ReloadSpeed:
                    return value.ToString("0.00") + "s";
                case UpgradableStat.Accuracy:
                    return value.ToString("0.#") + "°";
                case UpgradableStat.BuildDiscount:
                    return Mathf.RoundToInt(value).ToString();
                default:
                    return value.ToString("0.#");
            }
        }

        public static float DescribeWeaponValue(WeaponData weapon, UpgradableStat stat)
        {
            var pattern = weapon.AttackPattern;

            switch (stat)
            {
                case UpgradableStat.Damage:
                    return weapon.DamageProfile != null ? weapon.DamageProfile.BaseDamage : 1f;
                case UpgradableStat.FireSpeed:
                    return pattern != null ? pattern.FireIntervalSeconds : 0.2f;
                case UpgradableStat.Magazine:
                    return pattern != null ? pattern.MagazineSize : 0f;
                case UpgradableStat.ReloadSpeed:
                    return pattern != null ? pattern.ReloadSeconds : 1f;
                case UpgradableStat.Accuracy:
                    return pattern != null ? pattern.SpreadAngleDegrees : 0f;
                case UpgradableStat.CriticalChance:
                    return 0f;
                case UpgradableStat.CriticalDamage:
                    return 2f;
                default:
                    return 0f;
            }
        }

        public static float DescribeTowerValue(TowerData tower, UpgradableStat stat)
        {
            switch (stat)
            {
                case UpgradableStat.Damage:
                    return tower.DamageProfile != null ? tower.DamageProfile.BaseDamage : 1f;
                case UpgradableStat.FireSpeed:
                    return tower.FireIntervalSeconds;
                case UpgradableStat.Range:
                    return tower.Range;
                case UpgradableStat.BuildDiscount:
                    return tower.BuildCost;
                default:
                    return 0f;
            }
        }

        // ---- Skill tree branches (Skill Points) ----------------------------------------------------

        // The Map: every branch's nodes and Ascension ring, region by region, then Respec.
        private void BuildMapRows()
        {
            var tree = _metaProgressionService.ActiveSkillTree;

            if (tree == null || tree.Branches == null)
            {
                return;
            }

            for (var branchIndex = 0; branchIndex < tree.Branches.Length; branchIndex++)
            {
                BuildBranchRows(branchIndex);
            }

            AddRespecRow(tree, _metaProgressionService.SaveData);
        }

        private void BuildBranchRows(int branchIndex)
        {
            var tree = _metaProgressionService.ActiveSkillTree;
            var save = _metaProgressionService.SaveData;
            var branch = tree.Branches[branchIndex];

            if (branch == null || branch.KeyNodes == null)
            {
                return;
            }

            var branchSpend = SkillTreeRules.ResolveBranchSpend(save, tree, branch);
            var snapshot = SkillTreeRules.BuildSnapshot(save, tree);

            for (var keyIndex = 0; keyIndex < branch.KeyNodes.Length; keyIndex++)
            {
                var keyNode = branch.KeyNodes[keyIndex];

                if (keyNode == null)
                {
                    continue;
                }

                var keyState = SkillTreeRules.ResolveKeyNodeState(save, tree, branch, keyNode);
                var capturedKey = keyNode;
                _commands.Add(new RowCommand(
                    "<b>" + keyNode.DisplayName + "</b>",
                    DescribeNodeStatus(keyState, keyNode.Cost),
                    ToRowState(keyState),
                    keyNode.Description,
                    () => SkillTreeRules.TryPurchaseKeyNode(save, tree, branch, capturedKey),
                    keyIndex,
                    -1,
                    NodeDetail(keyNode.DisplayName, keyNode.Effects, keyState == SkillNodeState.Purchased ? 1 : 0, 1, keyNode.Cost, keyState, snapshot),
                    branchIndex,
                    reason: DescribeKeyNodeLock(keyState, keyNode, tree, branchSpend)));

                if (keyNode.SubNodes == null)
                {
                    continue;
                }

                for (var subIndex = 0; subIndex < keyNode.SubNodes.Length; subIndex++)
                {
                    var subNode = keyNode.SubNodes[subIndex];

                    if (subNode == null)
                    {
                        continue;
                    }

                    var rank = save.GetSkillNodeRank(tree.CharacterId, subNode.NodeId);
                    var subState = SkillTreeRules.ResolveSubNodeState(save, tree, keyNode, subNode);
                    var capturedSub = subNode;
                    _commands.Add(new RowCommand(
                        "    " + subNode.DisplayName + "  " + rank + "/" + subNode.MaxRank,
                        DescribeNodeStatus(subState, subNode.CostPerRank),
                        ToRowState(subState),
                        subNode.Description,
                        () => SkillTreeRules.TryPurchaseSubNode(save, tree, capturedKey, capturedSub),
                        keyIndex,
                        subIndex,
                        NodeDetail(subNode.DisplayName, subNode.Effects, rank, subNode.MaxRank, subNode.CostPerRank, subState, snapshot),
                        branchIndex,
                        reason: subState == SkillNodeState.LockedParent
                            ? LocalizationService.Resolve("Requires ", "Benötigt ") + keyNode.DisplayName + "."
                            : subState == SkillNodeState.Unaffordable ? NotEnoughSkillPoints : string.Empty));
                }
            }

            AddAscensionRingRows(tree, branch, save, branchIndex);
        }

        private void AddRespecRow(SkillTreeDefinitionData tree, MetaProgressionSaveData save)
        {
            // Respec: full only, from the main menu only, confirm twice (Progression.md).
            var refund = SkillTreeRules.ResolveTotalTreeSpend(save, tree);
            var respecFree = SkillTreeRules.IsNextRespecFree(save, tree);
            var respecPrice = respecFree ? LocalizationService.Resolve("free", "gratis") : tree.PaidRespecAlloyCost + LocalizationService.Resolve(" Alloy", " Legierung");
            _commands.Add(new RowCommand(
                _respecArmed
                    ? LocalizationService.Resolve("Confirm again to reset the whole tree", "Zum Zurücksetzen des ganzen Baums erneut bestätigen")
                    : LocalizationService.Resolve("Respec tree", "Baum zurücksetzen"),
                LocalizationService.Resolve("Refund ", "Erstattung ") + refund + " SP  ·  " + respecPrice,
                refund > 0 ? RowState.Action : RowState.Locked,
                LocalizationService.Resolve(
                    "Refunds every Skill Point spent in the tree, across all branches. Ascension ranks stay. The first respec per tree version is free; after that it costs ",
                    "Erstattet alle im Baum ausgegebenen Fertigkeitspunkte, über alle Zweige. Aufstiegsränge bleiben. Der erste Reset pro Baumversion ist gratis, danach kostet er ")
                    + tree.PaidRespecAlloyCost + " Alloy.",
                () =>
                {
                    if (refund <= 0)
                    {
                        return false;
                    }

                    if (!_respecArmed)
                    {
                        _respecArmed = true;
                        return false;
                    }

                    _respecArmed = false;

                    if (!SkillTreeRules.TryPlayerRespec(save, tree, out _))
                    {
                        _statusMessage = LocalizationService.Resolve("Not enough Alloy for a respec.", "Nicht genug Legierung für einen Reset.");
                        return false;
                    }

                    _statusMessage = LocalizationService.Resolve("Tree reset. ", "Baum zurückgesetzt. ") + refund + LocalizationService.Resolve(" SP refunded.", " FP erstattet.");
                    return true;
                }));
        }

        // A node's detail: its first effect now and at the next rank, and the whole tree's total for
        // that stat now and after the purchase (P1-1). A rule node (first volley crits) reads off/on.
        private ProgressionDetail NodeDetail(string title, SkillEffectData[] effects, int rank, int maxRank, int cost, SkillNodeState state, SkillModifierSnapshot snapshot)
        {
            var canBuy = state == SkillNodeState.Available || state == SkillNodeState.Unaffordable;
            var balance = _metaProgressionService.SkillPointsAvailable;

            if (effects == null || effects.Length == 0 || effects[0] == null)
            {
                return new ProgressionDetail(title, rank, maxRank, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty,
                    cost, "SP", balance, canBuy, Heartforge.Gameplay.Cards.CardStat.Damage, false);
            }

            var effect = effects[0];
            var target = effect.Target;
            var atMax = maxRank > 0 && rank >= maxRank;
            var total = snapshot[target];
            return new ProgressionDetail(title, rank, maxRank, SkillEffectText.Label(target),
                SkillEffectText.Format(target, SkillEffectText.AtRank(effect, rank)),
                atMax ? string.Empty : SkillEffectText.Format(target, SkillEffectText.AtRank(effect, rank + 1)),
                LocalizationService.Resolve("Your tree", "Dein Baum"),
                SkillEffectText.Format(target, total),
                atMax ? string.Empty : SkillEffectText.Format(target, SkillEffectText.Next(effect, total)),
                cost, "SP", balance, canBuy, SkillEffectText.Stat(target), true);
        }

        private static RowState ToRowState(SkillNodeState state)
        {
            switch (state)
            {
                case SkillNodeState.Purchased:
                    return RowState.Owned;
                case SkillNodeState.Available:
                    return RowState.Available;
                case SkillNodeState.Unaffordable:
                    return RowState.Unaffordable;
                default:
                    return RowState.Locked;
            }
        }

        // "You cannot afford this" and "this is not available yet" must never look the same
        // (Progression.md UI) - they get different words here and different colours in the presenter.
        private static string DescribeNodeStatus(SkillNodeState state, int cost)
        {
            switch (state)
            {
                case SkillNodeState.Purchased:
                    return LocalizationService.Resolve("Owned", "Besessen");
                case SkillNodeState.Available:
                case SkillNodeState.Unaffordable:
                    return cost + " SP";
                default:
                    return LocalizationService.Resolve("Locked", "Gesperrt");
            }
        }

        private static string NotEnoughSkillPoints => LocalizationService.Resolve("Not enough Skill Points.", "Nicht genug Fertigkeitspunkte.");

        private static string DescribeKeyNodeLock(SkillNodeState state, SkillKeyNodeData keyNode, SkillTreeDefinitionData tree, int branchSpend)
        {
            switch (state)
            {
                case SkillNodeState.LockedPrerequisite:
                    return LocalizationService.Resolve("Requires ", "Benötigt ") + ResolveNodeName(tree, keyNode.PrerequisiteNodeId) + ".";
                case SkillNodeState.LockedBranchSpend:
                    return LocalizationService.Resolve("Spend ", "Gib ") + (keyNode.BranchSpendRequirement - branchSpend)
                        + LocalizationService.Resolve(" more SP in this branch first.", " FP mehr in diesem Zweig aus.");
                case SkillNodeState.Unaffordable:
                    return NotEnoughSkillPoints;
                default:
                    return string.Empty;
            }
        }

        private static string ResolveNodeName(SkillTreeDefinitionData tree, string nodeId)
        {
            if (tree.Branches == null)
            {
                return nodeId;
            }

            for (var branchIndex = 0; branchIndex < tree.Branches.Length; branchIndex++)
            {
                var keyNodes = tree.Branches[branchIndex] != null ? tree.Branches[branchIndex].KeyNodes : null;

                if (keyNodes == null)
                {
                    continue;
                }

                for (var index = 0; index < keyNodes.Length; index++)
                {
                    if (keyNodes[index] != null && keyNodes[index].NodeId == nodeId)
                    {
                        return keyNodes[index].DisplayName;
                    }
                }
            }

            return nodeId;
        }

        // ---- Ascension (P7-3, 2026-09-29) -------------------------------------------------------
        //
        // Unlocked at the level cap. XP past it fills Paragon levels, each paying one Ascension
        // Point, spent on the ring of repeatable bonuses (here and on each branch's graph). Every
        // tenth Paragon level also grants a Keystone: a choice of three, applied KeystoneStrength
        // times.

        private readonly List<AscensionBonusData> _ringBuffer = new List<AscensionBonusData>();

        private void BuildAscensionRows()
        {
            var tree = _metaProgressionService.ActiveSkillTree;
            var save = _metaProgressionService.SaveData;

            if (tree == null)
            {
                return;
            }

            if (!SkillTreeRules.IsAscensionUnlocked(save))
            {
                _commands.Add(new RowCommand(
                    LocalizationService.Resolve("Ascension unlocks at level ", "Aufstieg wird freigeschaltet auf Stufe ") + MetaProgressionSaveData.MaxLevel,
                    LocalizationService.Resolve("Level ", "Stufe ") + save.Level,
                    RowState.Header,
                    string.Empty,
                    null));
                // Playtest 0.2.10: the whole explanation used to be the row label, which also became the
                // details title (28 pt bold) and ran over the body line under it. Short label, the
                // explanation in the body.
                _commands.Add(new RowCommand(
                    LocalizationService.Resolve("How Ascension works", "So funktioniert der Aufstieg"),
                    string.Empty,
                    RowState.Locked,
                    LocalizationService.Resolve(
                        "Past the cap, experience keeps filling Temper levels. Each pays one Ascension Point for the ring below; every tenth pays a Keystone.\nEvery Skill Point comes from levels and quests - see the Quests tab.",
                        "Nach der Höchststufe füllt Erfahrung Härtungsstufen. Jede zahlt einen Aufstiegspunkt für den Ring unten; jede zehnte einen Schlüsselstein.\nJeder Skillpunkt kommt aus Stufen und Quests - siehe den Reiter Quests."),
                    null));
            }
            else
            {
                _commands.Add(new RowCommand(
                    LocalizationService.Resolve("Temper ", "Härtung ") + save.ParagonLevel + "   " + save.Experience + " / " + save.ExperienceForNextLevel + " XP",
                    save.AscensionPointsAvailable + LocalizationService.Resolve(" Ascension Points", " Aufstiegspunkte"),
                    RowState.Header,
                    string.Empty,
                    null));

                var keystones = save.KeystonesAvailable;
                var nextKeystone = (save.ParagonLevel / MetaProgressionSaveData.MilestoneLevelInterval + 1) * MetaProgressionSaveData.MilestoneLevelInterval;
                _commands.Add(new RowCommand(
                    keystones > 0
                        ? LocalizationService.Resolve("Keystone ready - choose one", "Schlüsselstein bereit - wähle einen")
                        : LocalizationService.Resolve("Next Keystone at Temper ", "Nächster Schlüsselstein bei Härtung ") + nextKeystone,
                    LocalizationService.Resolve("taken: ", "gewählt: ") + save.AscensionRank,
                    RowState.Header,
                    string.Empty,
                    null));

                if (keystones > 0)
                {
                    var offer = SkillTreeRules.EnsureAscensionOffer(save, tree);

                    for (var index = 0; index < offer.Count; index++)
                    {
                        var bonus = tree.FindAscensionBonus(offer[index]);
                        var offerIndex = index;
                        _commands.Add(new RowCommand(
                            "    " + (bonus != null ? bonus.DisplayName : offer[index]) + "  x" + tree.KeystoneStrength,
                            LocalizationService.Resolve("Keystone", "Schlüsselstein"),
                            RowState.Available,
                            LocalizationService.Resolve(
                                "Take this bonus " + tree.KeystoneStrength + " times over. The other two are rerolled for the next Keystone.",
                                "Nimm diesen Bonus " + tree.KeystoneStrength + "-fach. Die anderen beiden werden für den nächsten Schlüsselstein neu gewürfelt."),
                            () => SkillTreeRules.TryPurchaseAscension(save, tree, offerIndex)));
                    }
                }
            }

            _commands.Add(new RowCommand(
                "<b>" + LocalizationService.Resolve("Ascension ring", "Aufstiegsring") + "</b>",
                string.Empty,
                RowState.Header,
                string.Empty,
                null));

            for (var branchIndex = 0; tree.Branches != null && branchIndex < tree.Branches.Length; branchIndex++)
            {
                var branch = tree.Branches[branchIndex];

                if (branch != null)
                {
                    // P3-1: one sub-header per branch instead of "Combat: Ascension: ..." on every row.
                    _commands.Add(new RowCommand("  <b>" + branch.DisplayName + "</b>", string.Empty, RowState.Header, string.Empty, null,
                        detail: ProgressionDetail.Info(branch.DisplayName)));
                    AddAscensionRingRows(tree, branch, save, -1, "      ");
                }
            }
        }

        // The ring bonuses of one branch. On the Map they are graph nodes past the last key node
        // (graphBranch is the branch's index); on the Ascension tab (-1) the same rows are a list.
        private void AddAscensionRingRows(SkillTreeDefinitionData tree, SkillBranchData branch, MetaProgressionSaveData save, int graphBranch, string prefix = "")
        {
            var asGraphNodes = graphBranch >= 0;
            tree.CollectAscensionBonuses(branch.BranchId, _ringBuffer);
            SkillModifierSnapshot ringSnapshotCache = null;

            for (var index = 0; index < _ringBuffer.Count; index++)
            {
                var bonus = _ringBuffer[index];
                var rank = save.GetAscensionNodeRank(bonus.BonusId);
                var state = SkillTreeRules.ResolveAscensionNodeState(save, bonus);
                var cost = SkillTreeDefinitionData.AscensionNodeCost(rank);
                var captured = bonus;
                var reason = state == SkillNodeState.LockedPrerequisite
                    ? LocalizationService.Resolve("Unlocks at level " + MetaProgressionSaveData.MaxLevel + " (you are level " + save.Level + ").",
                        "Wird auf Stufe " + MetaProgressionSaveData.MaxLevel + " freigeschaltet (du bist Stufe " + save.Level + ").")
                    : state == SkillNodeState.Unaffordable
                        ? LocalizationService.Resolve("Not enough Ascension Points - each Temper level pays one.", "Nicht genug Aufstiegspunkte - jede Härtungsstufe zahlt einen.")
                        : string.Empty;

                var ringSnapshot = ringSnapshotCache ?? (ringSnapshotCache = SkillTreeRules.BuildSnapshot(save, tree));
                var effect = bonus.Effect;
                var canBuy = state == SkillNodeState.Available || state == SkillNodeState.Unaffordable;
                var ringDetail = effect == null
                    ? ProgressionDetail.Info(bonus.DisplayName)
                    : new ProgressionDetail(bonus.DisplayName, rank, -1, SkillEffectText.Label(effect.Target),
                        SkillEffectText.Format(effect.Target, SkillEffectText.AtRank(effect, rank)),
                        SkillEffectText.Format(effect.Target, SkillEffectText.AtRank(effect, rank + 1)),
                        LocalizationService.Resolve("Your tree", "Dein Baum"),
                        SkillEffectText.Format(effect.Target, ringSnapshot[effect.Target]),
                        SkillEffectText.Format(effect.Target, SkillEffectText.Next(effect, ringSnapshot[effect.Target])),
                        cost, "AP", save.AscensionPointsAvailable, canBuy, SkillEffectText.Stat(effect.Target), true);
                _commands.Add(new RowCommand(
                    prefix + bonus.DisplayName + "  ·  " + LocalizationService.Resolve("rank ", "Rang ") + rank,
                    state == SkillNodeState.LockedPrerequisite ? LocalizationService.Resolve("Level ", "Stufe ") + MetaProgressionSaveData.MaxLevel : cost + " AP",
                    state == SkillNodeState.LockedPrerequisite ? RowState.Locked : ToRowState(state),
                    bonus.DisplayName + LocalizationService.Resolve(" per rank, repeatable. The price rises by one every ten ranks.", " pro Rang, wiederholbar. Der Preis steigt alle zehn Ränge um eins."),
                    () => SkillTreeRules.TryPurchaseAscensionNode(save, captured),
                    asGraphNodes ? branch.KeyNodes.Length : -1,
                    asGraphNodes ? index : -1,
                    ringDetail,
                    graphBranch,
                    reason: reason));
            }
        }

        // ---- Quests (P8-1 and A4-1, 2026-09-29) --------------------------------------------------
        //
        // The Skill Point quests, then the Alloy quests below them on the same tab (A4-1). Information
        // only: a quest completes by playing, never by pressing Confirm here.
        private readonly HashSet<string> _collectedCards = new HashSet<string>();

        private void BuildQuestRows()
        {
            var definition = _metaProgressionService.DefinitionData;
            var save = _metaProgressionService.SaveData;
            var catalog = QuestLedger.BuildCatalog(definition);
            _metaProgressionService.ResolveCollectedCardIds(_collectedCards);

            AddQuestSection(definition, save, catalog, false,
                LocalizationService.Resolve("Skill Point quests", "Skillpunkt-Quests"), " SP");
            AddQuestSection(definition, save, catalog, true,
                LocalizationService.Resolve("Alloy quests", "Legierungs-Quests"), LocalizationService.Resolve(" Alloy", " Legierung"));
        }

        private void AddQuestSection(MetaProgressionDefinitionData definition, MetaProgressionSaveData save,
            IReadOnlyList<QuestDefinition> catalog, bool alloy, string title, string unit)
        {
            var count = 0;
            var done = 0;
            var earned = 0;
            var total = 0;

            for (var index = 0; index < catalog.Count; index++)
            {
                var quest = catalog[index];

                if (quest.PaysAlloy != alloy)
                {
                    continue;
                }

                var reward = alloy ? quest.RewardAlloy : quest.RewardSkillPoints;
                count++;
                total += reward;

                if (save.IsQuestCompleted(QuestLedger.QuestOwnerId, quest.QuestId))
                {
                    done++;
                    earned += reward;
                }
            }

            _commands.Add(new RowCommand(
                "<b>" + title + "</b>   " + done + " / " + count,
                earned + " / " + total + unit,
                RowState.Header,
                string.Empty,
                null));

            QuestGroup? group = null;

            for (var index = 0; index < catalog.Count; index++)
            {
                var quest = catalog[index];

                if (quest.PaysAlloy != alloy)
                {
                    continue;
                }

                if (group != quest.Group)
                {
                    group = quest.Group;
                    _commands.Add(new RowCommand("  " + DescribeQuestGroup(quest.Group), string.Empty, RowState.Header, string.Empty, null));
                }

                var completed = save.IsQuestCompleted(QuestLedger.QuestOwnerId, quest.QuestId);
                var target = quest.Group == QuestGroup.WeaponMastery ? QuestLedger.ResolveMasteryTarget(definition, quest) : quest.Target;
                var progress = QuestLedger.ResolveProgress(save, definition, quest, _collectedCards);

                _commands.Add(new RowCommand(
                    "    " + quest.Title + "  " + BuildProgressBar(progress, target) + "  " + progress + " / " + target,
                    completed ? LocalizationService.Resolve("Done", "Erledigt") : quest.RewardLabel,
                    completed ? RowState.Owned : RowState.Locked,
                    DescribeQuest(quest, progress, target),
                    null));
            }
        }

        private static string DescribeQuestGroup(QuestGroup group)
        {
            switch (group)
            {
                case QuestGroup.WeaponKills:
                    return LocalizationService.Resolve("Weapon kills - 1 SP each", "Waffen-Kills - je 1 SP");
                case QuestGroup.WeaponArsenal:
                    return LocalizationService.Resolve("Arsenal - clear the game with six of one weapon - 1 SP each", "Arsenal - schließe das Spiel mit sechs gleichen Waffen ab - je 1 SP");
                case QuestGroup.WeaponMastery:
                    return LocalizationService.Resolve("Weapon mastery - every Alloy upgrade - 3 SP each", "Waffenmeisterschaft - jede Legierungs-Verbesserung - je 3 SP");
                case QuestGroup.Collection:
                    return LocalizationService.Resolve("Collection - 1 SP", "Sammlung - 1 SP");
                case QuestGroup.Bosses:
                    return LocalizationService.Resolve("Bosses - first kill - 1 SP each", "Bosse - erster Sieg - je 1 SP");
                case QuestGroup.TowerMastery:
                    return LocalizationService.Resolve("Towers - highest level in one run - 150 Alloy each", "Türme - höchste Stufe in einem Run - je 150 Legierung");
                case QuestGroup.TowerKills:
                    return LocalizationService.Resolve("Tower kills - 100 Alloy each", "Turm-Kills - je 100 Legierung");
                case QuestGroup.EnemyKills:
                    return LocalizationService.Resolve("Enemy types - 150 Alloy each", "Gegnerarten - je 150 Legierung");
                case QuestGroup.EliteKills:
                    return LocalizationService.Resolve("Elites - 100 Alloy each", "Elite-Gegner - je 100 Legierung");
                case QuestGroup.ScrapIncome:
                    return LocalizationService.Resolve("Scrap income - 200 Alloy", "Schrott-Einkommen - 200 Legierung");
                case QuestGroup.RarityCollection:
                    return LocalizationService.Resolve("Card sets by rarity - 100 to 300 Alloy", "Kartensätze nach Seltenheit - 100 bis 300 Legierung");
                case QuestGroup.StageUntouchedCore:
                    return LocalizationService.Resolve("Untouched Core - 100 Alloy each", "Unversehrter Kern - je 100 Legierung");
                default:
                    return LocalizationService.Resolve("One weapon type - 100 Alloy each", "Eine Waffenart - je 100 Legierung");
            }
        }

        private static string DescribeQuest(QuestDefinition quest, int progress, int target)
        {
            var weaponName = quest.Weapon != null ? quest.Weapon.DisplayName : string.Empty;

            switch (quest.Group)
            {
                case QuestGroup.WeaponKills:
                    return LocalizationService.Resolve(
                        "Kills by " + weaponName + "'s shots, burns and freezes count. Towers do not.",
                        "Es zählen Kills durch Schüsse, Brand und Frost von " + weaponName + ". Türme zählen nicht.");
                case QuestGroup.WeaponArsenal:
                    return LocalizationService.Resolve(
                        "Win the final stage with all six weapon slots holding " + weaponName + ". Needs all six slots unlocked.",
                        "Gewinne die letzte Stage, während alle sechs Waffenplätze " + weaponName + " tragen. Braucht alle sechs Plätze.");
                case QuestGroup.WeaponMastery:
                    return LocalizationService.Resolve(
                        "Buy every Alloy upgrade for " + weaponName + " on the Upgrades tab: " + progress + " of " + target + " ranks.",
                        "Kaufe jede Legierungs-Verbesserung für " + weaponName + " im Reiter Verbesserungen: " + progress + " von " + target + " Rängen.");
                case QuestGroup.Collection:
                case QuestGroup.RarityCollection:
                    return LocalizationService.Resolve(
                        "Take every card at least once, from a reward or the shop. Class and co-op cards do not count. Records shows which are still missing.",
                        "Nimm jede Karte mindestens einmal, aus einer Belohnung oder dem Shop. Klassen- und Koop-Karten zählen nicht. Die Aufzeichnungen zeigen, welche fehlen.");
                case QuestGroup.Bosses:
                    return LocalizationService.Resolve("The first defeat of this boss, on any run.", "Der erste Sieg über diesen Boss, in irgendeinem Run.");
                case QuestGroup.TowerMastery:
                    return LocalizationService.Resolve(
                        "Build it and buy every upgrade level within one run.",
                        "Baue ihn und kaufe in einem Run jede Verbesserungsstufe.");
                case QuestGroup.TowerKills:
                    return LocalizationService.Resolve("Kills landed by this tower's shots.", "Kills durch die Schüsse dieses Turms.");
                case QuestGroup.EnemyKills:
                case QuestGroup.EliteKills:
                    return LocalizationService.Resolve("Every kill counts, whoever lands it.", "Jeder Kill zählt, egal wer ihn landet.");
                case QuestGroup.ScrapIncome:
                    return LocalizationService.Resolve(
                        "All Scrap you earn in one run counts, refunds do not. It also counts if the run is lost. The bar shows your best run.",
                        "Es zählt aller Schrott, den du in einem Run verdienst, Erstattungen nicht. Auch ein verlorener Run zählt. Der Balken zeigt deinen besten Run.");
                case QuestGroup.StageUntouchedCore:
                    return LocalizationService.Resolve("From the stage's first wave to its boss, not a single hit on the Core.", "Von der ersten Welle bis zum Boss kein einziger Treffer auf den Kern.");
                default:
                    return LocalizationService.Resolve(
                        "Clear the stage while every weapon you carry is the same type - at every moment of it.",
                        "Schließe die Stage ab, während jede getragene Waffe dieselbe Art ist - die ganze Stage lang.");
            }
        }

        private static string BuildProgressBar(int progress, int target)
        {
            const int Segments = 10;
            var filled = target > 0 ? Mathf.Clamp(Mathf.FloorToInt(Segments * (float)progress / target), 0, Segments) : 0;
            return BuildPips(filled, Segments);
        }

        private readonly struct RowCommand
        {
            public RowCommand(string label, string status, RowState state, string description, Func<bool> execute, int graphKey = -1, int graphSub = -1, ProgressionDetail detail = default,
                int graphBranch = -1, CardFaceModel card = null, string reason = null)
            {
                GraphBranch = graphBranch;
                Reason = reason ?? string.Empty;
                Card = card;
                Detail = detail.Title == null ? ProgressionDetail.Info(StripTags(label)) : detail;
                Label = label;
                Status = status;
                State = state;
                Description = description;
                Execute = execute;
                GraphKey = graphKey;
                GraphSub = graphSub;
            }

            // Where this row sits in the skill graph: the branch (Map region), key-node index in the
            // branch, and sub-node index under it (-1 for the key node itself). GraphKey is -1 for
            // every non-node row.
            public int GraphBranch { get; }

            public int GraphKey { get; }

            // The row's face on the Unlocks shelf; null draws it as a label line.
            public CardFaceModel Card { get; }

            public int GraphSub { get; }

            public string Label { get; }

            public string Status { get; }

            public RowState State { get; }

            public string Description { get; }

            // Why it cannot be bought now; drawn in red under the description (PLAYTEST_2026-12-22 M1).
            public string Reason { get; }

            public Func<bool> Execute { get; }

            public ProgressionDetail Detail { get; }

            private static string StripTags(string text)
            {
                return System.Text.RegularExpressions.Regex.Replace(text ?? string.Empty, "<.*?>", string.Empty).Trim();
            }
        }

        public readonly struct DisplayRow
        {
            public DisplayRow(string label, string statusLabel, bool isSelected, bool isUnlocked, RowState state = RowState.Available, CardFaceModel card = null)
            {
                Card = card;
                Label = label;
                StatusLabel = statusLabel;
                IsSelected = isSelected;
                IsUnlocked = isUnlocked;
                State = state;
            }

            public string Label { get; }

            public string StatusLabel { get; }

            public bool IsSelected { get; }

            public bool IsUnlocked { get; }

            public RowState State { get; }

            public CardFaceModel Card { get; }
        }
    }
}
