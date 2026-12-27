using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Weapons;
using Heartforge.Input;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.MainMenu
{
    // MAIN_MENU_2026-10-26 (owner: all recommendations), the route panels that became cards:
    //   New Run (P2-1)  the classes as portrait cards, the start weapons as cards with their damage
    //                   per second, the selected weapon's numbers
    //   Profiles (P3-1) three profile cards and a delete row that is held for two seconds
    //   Quit (P5-1)     a small confirm with two buttons, also the first New Run's guided question
    // Owned by MainMenuRoutePanelPresenter, which sizes the panel; everything shown comes from
    // MainMenuRouteTargetController, so keyboard, pad and mouse share one selection.
    public sealed class MainMenuCardsView
    {
        // Distances from the panel's top-left, for the large panel (1800 x 1020 at frame scale 1.6).
        private const float Left = 165f;
        private const float ContentWidth = 1470f;
        private const float ClassTop = 236f;
        // Six cards - the classes and Random - in the room five had (owner 2026-11-23).
        private const float ClassSize = 141f;
        private const float ClassGap = 14f;
        private const float WeaponLabelTop = 432f;
        private const float WeaponTop = 462f;
        private const float WeaponWidth = 286f;
        private const float WeaponHeight = 100f;
        private const float WeaponGap = 14f;
        private const float WeaponRowGap = 12f;
        private const float StatLeft = 1085f;
        private const float ProfileTop = 236f;
        private const float ProfileWidth = 470f;
        private const float ProfileHeight = 470f;
        private const float DeleteTop = 730f;
        private const float FooterTop = 892f;
        private const float KeyboardTop = 512f;
        private const float KeyWidth = 72f;
        private const float KeyHeight = 56f;
        private const float KeyGap = 8f;

        private const int MaxWeapons = 15;
        private const int MaxClasses = 6;

        private readonly Font _font;
        private readonly RectTransform _root;
        private readonly RectTransform _newRun;
        private readonly RectTransform _profiles;
        private readonly RectTransform _quit;
        private readonly Text _footer;

        // New Run
        private readonly List<ClassCard> _classCards = new List<ClassCard>();
        private readonly List<WeaponCard> _weaponCards = new List<WeaponCard>();
        private readonly Text _className;
        private readonly Text _classRole;
        private readonly Text _classSummary;
        private readonly MenuKit.Chip _classChip;
        private readonly Text _weaponLabel;
        private readonly Text _statName;
        private readonly Text _statSummary;
        private readonly Text _statLegend;
        private readonly StatLine[] _statLines = new StatLine[5];
        private readonly MenuKit.Chip _statChip;
        // R1.3 / R2.1 (playtest 2026-12-22): the crit beside the status chip, how the status works below.
        private readonly MenuKit.Chip _critChip;
        private readonly Text _statusHow;
        private readonly RectTransform _statGroup;

        // Q16: the selected weapon's set ladder, in the stat block's place.
        private readonly RectTransform _setGroup;
        private readonly Text _setName;
        private readonly Text _setHint;
        private readonly Text[] _setTiers = new Text[5];
        private readonly Text[] _setLines = new Text[5];
        private readonly MenuKit.Chip _setsChip;

        // Profiles
        private readonly ProfileCard[] _profileCards = new ProfileCard[ProfileSelection.ProfileCount];
        private readonly RectTransform _deleteRoot;
        private readonly Image _deleteOutline;
        private readonly Image _deleteFill;
        private readonly Text _deleteTitle;
        private readonly Text _deleteHint;

        // Quit
        private readonly Text _quitTitle;
        private readonly Text _quitLine;
        private readonly Button _quitButton;
        private readonly Button _stayButton;

        private readonly Dictionary<string, Sprite> _portraits = new Dictionary<string, Sprite>();

        public MainMenuCardsView(RectTransform panel)
        {
            _font = UIFontResolver.Resolve();
            _root = MenuKit.AddGroup(panel, "MenuCards");
            _newRun = MenuKit.AddGroup(_root, "NewRun");
            _profiles = MenuKit.AddGroup(_root, "Profiles");
            _quit = MenuKit.AddGroup(_root, "Quit");

            for (var index = 0; index < MaxClasses; index++)
            {
                _classCards.Add(new ClassCard(this, _newRun, Left + index * (ClassSize + ClassGap), ClassTop));
            }

            var infoLeft = Left + MaxClasses * (ClassSize + ClassGap) + 24f;
            _className = Text(_newRun, 30, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, infoLeft, ClassTop, 500f, 38f);
            _classRole = Text(_newRun, 18, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, infoLeft, ClassTop + 40f, 500f, 26f);
            _classSummary = Text(_newRun, 18, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Ink, infoLeft, ClassTop + 72f, Left + ContentWidth - infoLeft, 80f);
            _classSummary.horizontalOverflow = HorizontalWrapMode.Wrap;
            _classChip = new MenuKit.Chip(_newRun, _font, 15);

            _weaponLabel = Text(_newRun, 17, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, Left, WeaponLabelTop, 400f, 24f);

            for (var index = 0; index < MaxWeapons; index++)
            {
                _weaponCards.Add(new WeaponCard(this, _newRun));
            }

            _statGroup = MenuKit.AddGroup(_newRun, "StatBlock");
            MenuKit.AddWell(_statGroup, StatLeft, WeaponTop, Left + ContentWidth - StatLeft, 362f, out _);
            _statName = Text(_statGroup, 28, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, StatLeft + 24f, WeaponTop + 14f, 500f, 36f);
            _statSummary = Text(_statGroup, 16, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, StatLeft + 24f, WeaponTop + 54f, 500f, 48f);
            _statSummary.horizontalOverflow = HorizontalWrapMode.Wrap;
            _statLegend = Text(_statGroup, 14, FontStyle.Normal, TextAnchor.MiddleRight, MenuKit.Better, Left + ContentWidth - 324f, WeaponTop + 14f, 300f, 36f);

            for (var index = 0; index < _statLines.Length; index++)
            {
                _statLines[index] = new StatLine(this, _statGroup, StatLeft + 24f, WeaponTop + 112f + index * 32f, Left + ContentWidth - StatLeft - 48f);
            }

            _statChip = new MenuKit.Chip(_statGroup, _font, 15);
            _critChip = new MenuKit.Chip(_statGroup, _font, 15);
            _statusHow = Text(_statGroup, 14, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, StatLeft + 24f, WeaponTop + 308f, Left + ContentWidth - StatLeft - 48f, 40f);
            _statusHow.horizontalOverflow = HorizontalWrapMode.Wrap;

            _setGroup = MenuKit.AddGroup(_newRun, "SetBlock");
            MenuKit.AddWell(_setGroup, StatLeft, WeaponTop, Left + ContentWidth - StatLeft, 3 * WeaponHeight + 2 * WeaponGap, out _);
            _setName = Text(_setGroup, 26, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, StatLeft + 24f, WeaponTop + 12f, 500f, 34f);
            _setHint = Text(_setGroup, 15, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, StatLeft + 24f, WeaponTop + 46f, 500f, 22f);

            for (var index = 0; index < _setTiers.Length; index++)
            {
                var top = WeaponTop + 76f + index * 48f;
                _setTiers[index] = Text(_setGroup, 16, FontStyle.Bold, TextAnchor.UpperLeft, MenuKit.Accent, StatLeft + 24f, top, 168f, 44f);
                _setLines[index] = Text(_setGroup, 15, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Ink, StatLeft + 196f, top, Left + ContentWidth - StatLeft - 220f, 44f);
                _setLines[index].horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            _setsChip = new MenuKit.Chip(_newRun, _font, 15);
            _heatChip = new MenuKit.Chip(_newRun, _font, 16);
            _heatRules = Text(_newRun, 14, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, Left, 0f, 900f, 22f);

            for (var index = 0; index < _profileCards.Length; index++)
            {
                _profileCards[index] = new ProfileCard(this, _profiles, Left + index * (ProfileWidth + 30f), ProfileTop);
            }

            _deleteRoot = MenuKit.AddGroup(_profiles, "Delete");
            _deleteOutline = MenuKit.AddWell(_deleteRoot, Left, DeleteTop, ContentWidth, 62f, out _);
            _deleteFill = MenuKit.AddImage(_deleteRoot, CardFaceSprites.Plate, MenuKit.WithAlpha(MenuKit.Worse, 0.35f));
            _deleteTitle = Text(_deleteRoot, 21, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Worse, Left + 28f, DeleteTop, 700f, 62f);
            _deleteHint = Text(_deleteRoot, 18, FontStyle.Normal, TextAnchor.MiddleRight, MenuKit.Secondary, Left + 700f, DeleteTop, ContentWidth - 728f, 62f);

            _quitTitle = Text(_quit, 32, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, 0f, 0f, 10f, 10f);
            _quitLine = Text(_quit, 19, FontStyle.Normal, TextAnchor.MiddleCenter, MenuKit.Secondary, 0f, 0f, 10f, 10f);
            _quitLine.horizontalOverflow = HorizontalWrapMode.Wrap;
            _quitButton = new Button(this, _quit);
            _stayButton = new Button(this, _quit);

            _footer = Text(_root, 20, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, Left, FooterTop, ContentWidth, 34f);
            Hide();
        }

        public void Hide()
        {
            _root.gameObject.SetActive(false);
        }

        // ---- Drawing --------------------------------------------------------------------------------

        public void ShowNewRun(MainMenuRouteTargetController source, IInputReader reader)
        {
            Show(_newRun);
            var classes = source.NewRunClasses;
            var selectedClass = classes.Count > 0 ? classes[Mathf.Clamp(source.NewRunClassIndex, 0, classes.Count - 1)] : null;

            var random = source.NewRunRandomClass;

            for (var index = 0; index < _classCards.Count; index++)
            {
                if (index == classes.Count)
                {
                    _classCards[index].ShowRandom(random);
                    continue;
                }

                var character = index < classes.Count ? classes[index] : null;
                _classCards[index].Show(character, character != null && source.IsNewRunClassUnlocked(character), !random && index == source.NewRunClassIndex, Portrait(character));
            }

            var unlocked = random || selectedClass == null || source.IsNewRunClassUnlocked(selectedClass);
            _className.text = random ? LocalizationService.Resolve("Random", "Zufall") : selectedClass != null ? selectedClass.DisplayName : string.Empty;
            _classRole.text = random ? LocalizationService.Resolve("one of your unlocked classes", "eine deiner freigeschalteten Klassen")
                : selectedClass != null ? selectedClass.Role : string.Empty;
            _classSummary.text = random ? LocalizationService.Resolve("Rolled when the run starts - a surprise.", "Wird beim Start des Runs ausgewürfelt - eine Überraschung.")
                : selectedClass != null ? selectedClass.Summary : string.Empty;
            _classSummary.rectTransform.sizeDelta = new Vector2(_classSummary.rectTransform.sizeDelta.x, Mathf.Min(110f, _classSummary.preferredHeight));

            if (!random && selectedClass != null && !unlocked)
            {
                _classChip.Show(LocalizationService.Resolve("Locked - ", "Gesperrt - ") + selectedClass.UnlockHint, MenuKit.Worse, _className.rectTransform.anchoredPosition.x, ClassTop + 76f + _classSummary.rectTransform.sizeDelta.y + 8f);
            }
            else
            {
                _classChip.Hide();
            }

            ShowHeat(source, _className.rectTransform.anchoredPosition.x, ClassTop + 76f + _classSummary.rectTransform.sizeDelta.y + 8f);

            var sets = source.NewRunShowsSets;

            // The unit sits here once: on the cards "GEWÖHNLICH" and "Schaden / s" did not fit side by side.
            _weaponLabel.text = sets
                ? LocalizationService.Resolve("WEAPON SETS  ·  the same weapon in several slots", "WAFFEN-SETS  ·  dieselbe Waffe in mehreren Plätzen")
                : LocalizationService.Resolve("START WEAPON  ·  damage per second", "STARTWAFFE  ·  Schaden pro Sekunde");
            _setsChip.Show(CardScreenGlyphs.Key(reader, "System", "Loadout", "View", "I") + "  " + (sets
                    ? LocalizationService.Resolve("back to the run", "zurück zum Run")
                    : LocalizationService.Resolve("weapon sets", "Waffen-Sets")),
                sets ? MenuKit.Accent : MenuKit.Info, StatLeft, WeaponLabelTop - 4f);
            var weapons = sets ? source.NewRunSetWeapons : source.NewRunWeapons;
            var selectedWeapon = sets ? source.NewRunSetIndex : source.NewRunWeaponIndex;

            // More rows, flatter tiles: with all 13 weapons unlocked the fifth row ran out of the panel.
            var rows = Mathf.Max(1, Mathf.CeilToInt(weapons.Count / (float)MainMenuRouteTargetController.NewRunWeaponColumns));
            var rowPitch = Mathf.Min(WeaponHeight + WeaponRowGap, (FooterTop - WeaponTop) / rows);

            for (var index = 0; index < _weaponCards.Count; index++)
            {
                var weapon = index < weapons.Count ? weapons[index] : null;
                var column = index % MainMenuRouteTargetController.NewRunWeaponColumns;
                var row = index / MainMenuRouteTargetController.NewRunWeaponColumns;
                _weaponCards[index].Show(weapon, index == selectedWeapon, Left + column * (WeaponWidth + WeaponGap), WeaponTop + row * rowPitch, rowPitch - WeaponRowGap,
                    weapon != null ? source.NewRunWeaponSheet(weapon, false).DamagePerSecond : 0f,
                    weapon != null ? source.NewRunWeaponSheet(weapon, true).DamagePerSecond : 0f);
            }

            var shown = selectedWeapon >= 0 && selectedWeapon < weapons.Count ? weapons[selectedWeapon] : null;
            _statGroup.gameObject.SetActive(shown != null && !sets);
            _setGroup.gameObject.SetActive(shown != null && sets);

            if (shown != null && sets)
            {
                ShowSetLadder(shown);
            }

            if (shown != null)
            {
                var baseSheet = source.NewRunWeaponSheet(shown, false);
                var sheet = source.NewRunWeaponSheet(shown, true);
                _statName.text = shown.DisplayName;
                _statSummary.text = shown.Summary;
                _statLines[0].Show(CardStat.Damage, LocalizationService.Resolve("Damage per hit", "Schaden pro Treffer"),
                    WeaponStatText.WithShare(sheet.DamagePerHit, sheet.DamagePerHit - baseSheet.DamagePerHit, 0.01f, "0.##",
                        sheet.Projectiles > 1 ? " ×" + sheet.Projectiles : string.Empty));
                _statLines[1].Show(CardStat.FireRate, LocalizationService.Resolve("Shots per second", "Schüsse pro Sekunde"),
                    WeaponStatText.WithShare(sheet.ShotsPerSecond, sheet.ShotsPerSecond - baseSheet.ShotsPerSecond, 0.1f, "0.0"));
                _statLines[2].Show(CardStat.Projectiles, LocalizationService.Resolve("Magazine", "Magazin"),
                    sheet.Magazine > 0 ? WeaponStatText.WithShare(sheet.Magazine, sheet.Magazine - baseSheet.Magazine, 1f, "0") : "∞");
                _statLines[3].Show(CardStat.Reload, LocalizationService.Resolve("Reload", "Nachladen"),
                    WeaponStatText.WithShare(sheet.ReloadSeconds, sheet.ReloadSeconds - baseSheet.ReloadSeconds, 0.01f, "0.00", " s"));
                _statLines[4].Show(null, LocalizationService.Resolve("Reach", "Reichweite"), WeaponStatText.Number(sheet.Reach, 0.1f, "0.0") + " m");
                _statLegend.text = WeaponStatText.HasShare(sheet, baseSheet)
                    ? LocalizationService.Resolve("in brackets: from progression", "in Klammern: davon aus Fortschritt") : string.Empty;

                var chipTop = WeaponTop + 276f;
                var chipRight = sheet.Status.HasValue
                    ? _statChip.Show(StatusEffectText.Numbers(sheet.Status.Value, sheet.DamagePerHit, 1f, sheet.StatusPower, sheet.StatusSeconds), MenuKit.Info, StatLeft + 24f, chipTop) + 10f
                    : StatLeft + 24f;
                _statusHow.text = sheet.Status.HasValue ? StatusEffectText.How(sheet.Status.Value) : string.Empty;

                if (!sheet.Status.HasValue)
                {
                    _statChip.Hide();
                }

                if (sheet.CritChance > 0.001f)
                {
                    // The long form needs the row to itself; beside a status chip the brackets have the legend.
                    _critChip.Show(WeaponStatText.Crit(sheet.CritChance, sheet.CritChance - baseSheet.CritChance, !sheet.Status.HasValue), MenuKit.Accent, chipRight, chipTop);
                }
                else
                {
                    _critChip.Hide();
                }
            }

            if (sets)
            {
                _footer.text = CardScreenGlyphs.Join(
                    Glyph("◄ ► ▲ ▼", LocalizationService.Resolve("Weapon", "Waffe")),
                    Glyph(CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter") + " / " + CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc"),
                        LocalizationService.Resolve("Back to the run", "Zurück zum Run")));
                return;
            }

            _footer.text = CardScreenGlyphs.Join(
                Glyph(CardScreenGlyphs.Key(reader, "Previous", "LB", "Q") + " / " + CardScreenGlyphs.Key(reader, "Next", "RB", "E"), LocalizationService.Resolve("Class", "Klasse")),
                Glyph("◄ ► ▲ ▼", LocalizationService.Resolve("Weapon", "Waffe")),
                Glyph(CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter"), unlocked
                    ? LocalizationService.Resolve("Start run", "Run starten")
                    : LocalizationService.Resolve("Class locked", "Klasse gesperrt")),
                Glyph(CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc"), LocalizationService.Resolve("Back", "Zurück")));
        }

        // HEAT_LEVELS: "HEAT 4 / 6  ·  ◄ ►  ·  Shop and tower prices +15 %", the rules below it small.
        private readonly MenuKit.Chip _heatChip;
        private readonly Text _heatRules;

        private void ShowHeat(MainMenuRouteTargetController source, float left, float top)
        {
            var unlocked = source.NewRunHeatUnlocked;

            if (unlocked <= 0 || source.NewRunShowsSets)
            {
                _heatChip.Hide();
                _heatRules.gameObject.SetActive(false);
                return;
            }

            var level = source.NewRunHeat;
            var focused = source.NewRunHeatFocused;
            var line = Heartforge.Gameplay.Waves.HeatRules.Label(level) + " / " + unlocked + "   ◄ ►   "
                + (level > 0 ? Heartforge.Gameplay.Waves.HeatRules.RuleText(level) : LocalizationService.Resolve("no Heat", "keine Hitze"));
            _heatChip.Show(line, focused ? MenuKit.Accent : (level > 0 ? MenuKit.Worse : MenuKit.Info), left, top);

            var below = new System.Text.StringBuilder();

            for (var rule = level - 1; rule >= 1; rule--)
            {
                below.Append(below.Length > 0 ? "  ·  " : string.Empty).Append(Heartforge.Gameplay.Waves.HeatRules.RuleText(rule));
            }

            // The rules every level raises: XP and, since 0.4.3 (F6), the shop's prices.
            _heatRules.gameObject.SetActive(level > 0);
            _heatRules.text = (below.Length > 0 ? LocalizationService.Resolve("and: ", "und: ") + below + "   ·   " : string.Empty)
                + "+" + level * 5 + LocalizationService.Resolve(" % XP", " % EP") + "   ·   +"
                + Mathf.RoundToInt(level * Heartforge.Gameplay.Waves.HeatRules.ShopPricePerLevel * 100f) + LocalizationService.Resolve(" % shop prices", " % Shoppreise");
            _heatRules.horizontalOverflow = HorizontalWrapMode.Wrap;
            MenuKit.Place(_heatRules.rectTransform, left, top + 34f, Left + ContentWidth - left, 60f);
        }

        private void ShowSetLadder(WeaponData weapon)
        {
            _setName.text = weapon.DisplayName;
            _setHint.text = LocalizationService.Resolve("copies equipped  ·  bonus", "ausgerüstete Kopien  ·  Bonus");
            var ladder = weapon.SetBonuses;

            for (var index = 0; index < _setTiers.Length; index++)
            {
                var tier = ladder != null && index < ladder.Length ? ladder[index] : null;
                _setTiers[index].text = tier != null ? tier.RequiredCopies + "×  " + tier.DisplayName : string.Empty;
                _setLines[index].text = tier != null ? tier.Description : string.Empty;
            }
        }

        // The gamepad's name grid (OnScreenKeyboard), over the lower half of the cards while a name
        // is typed with a pad. Built on first use.
        private RectTransform _keyboardRoot;
        private readonly System.Collections.Generic.List<Image> _keyOutlines = new System.Collections.Generic.List<Image>();
        private readonly System.Collections.Generic.List<Text> _keyLabels = new System.Collections.Generic.List<Text>();

        private void EnsureKeyboard()
        {
            if (_keyboardRoot != null)
            {
                return;
            }

            _keyboardRoot = MenuKit.AddGroup(_profiles, "NameKeyboard");
            var width = 10f * KeyWidth + 9f * KeyGap;
            var left = Left + (ContentWidth - width) * 0.5f;
            var rows = OnScreenKeyboard.RowCount;
            MenuKit.AddWell(_keyboardRoot, left - 24f, KeyboardTop - 20f, width + 48f, rows * (KeyHeight + KeyGap) - KeyGap + 40f, out _);

            for (var row = 0; row < rows; row++)
            {
                var length = OnScreenKeyboard.RowLength(row);
                var keyWidth = (width - (length - 1) * KeyGap) / length;

                for (var column = 0; column < length; column++)
                {
                    var x = left + column * (keyWidth + KeyGap);
                    var y = KeyboardTop + row * (KeyHeight + KeyGap);
                    _keyOutlines.Add(MenuKit.AddWell(_keyboardRoot, x, y, keyWidth, KeyHeight, out _));
                    _keyLabels.Add(Text(_keyboardRoot, 24, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, x, y, keyWidth, KeyHeight));
                }
            }
        }

        private void ShowKeyboard(OnScreenKeyboard keyboard)
        {
            EnsureKeyboard();
            var index = 0;

            for (var row = 0; row < OnScreenKeyboard.RowCount; row++)
            {
                for (var column = 0; column < OnScreenKeyboard.RowLength(row); column++, index++)
                {
                    var key = keyboard.KeyAt(row, column);
                    var selected = row == keyboard.Row && column == keyboard.Column;
                    _keyLabels[index].text = key == OnScreenKeyboard.SpaceKey ? LocalizationService.Resolve("Space", "Leerzeichen")
                        : key == OnScreenKeyboard.BackKey ? LocalizationService.Resolve("Delete", "Löschen")
                        : key == OnScreenKeyboard.ShiftKey ? (keyboard.Lower ? "ABC" : "abc")
                        : key;
                    _keyLabels[index].color = selected ? MenuKit.Accent : MenuKit.Ink;
                    _keyOutlines[index].color = selected ? MenuKit.Accent : MenuKit.EdgeColor;
                }
            }
        }

        public void ShowProfiles(MainMenuRouteTargetController source, IInputReader reader)
        {
            Show(_profiles);
            var keyboardShown = source.ProfileKeyboardVisible;

            if (keyboardShown)
            {
                ShowKeyboard(source.ProfileKeyboard);
            }

            if (_keyboardRoot != null)
            {
                _keyboardRoot.gameObject.SetActive(keyboardShown);
            }

            _deleteRoot.gameObject.SetActive(!keyboardShown);

            for (var index = 0; index < _profileCards.Length; index++)
            {
                var summary = source.SummarizeProfile(index);
                var character = summary.IsUsed ? source.FindCharacter(summary.CharacterId) : null;
                var renaming = source.ProfileRenaming && index == source.ProfileFocusIndex;
                _profileCards[index].Show(renaming ? source.ProfileRenameText + "_" : ProfileSelection.DisplayName(index + 1), renaming, summary,
                    index + 1 == ProfileSelection.ActiveIndex, index == source.ProfileFocusIndex && !source.ProfileDeleteFocused,
                    character, Portrait(character), reader);
            }

            var focused = source.ProfileDeleteFocused;
            var progress = source.ProfileDeleteProgress;
            _deleteOutline.color = focused ? MenuKit.Worse : MenuKit.WithAlpha(MenuKit.Worse, 0.45f);
            _deleteFill.gameObject.SetActive(progress > 0f);
            MenuKit.Place(_deleteFill.rectTransform, Left, DeleteTop, Mathf.Max(24f, ContentWidth * progress), 62f);
            var focusName = ProfileSelection.DisplayName(source.ProfileFocusIndex + 1);
            _deleteTitle.text = LocalizationService.Resolve("Delete " + focusName, focusName + " löschen");
            _deleteHint.text = focused
                ? LocalizationService.Resolve("hold ", "halte ") + CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter")
                    + LocalizationService.Resolve(" for 2 s - this cannot be undone", " 2 s lang - das lässt sich nicht rückgängig machen")
                : LocalizationService.Resolve("▼ to select", "▼ zum Auswählen");

            if (keyboardShown)
            {
                _footer.text = CardScreenGlyphs.Join(
                    Glyph(CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter"), LocalizationService.Resolve("Type", "Tippen")),
                    Glyph(CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc"), string.IsNullOrEmpty(source.ProfileRenameText)
                        ? LocalizationService.Resolve("Keep the old name", "Alten Namen behalten")
                        : LocalizationService.Resolve("Delete", "Löschen")),
                    Glyph(CardScreenGlyphs.Paint("Y"), "abc / ABC"),
                    Glyph(CardScreenGlyphs.Paint("Start"), LocalizationService.Resolve("Save name", "Namen speichern")));
                return;
            }

            if (source.ProfileRenaming)
            {
                _footer.text = CardScreenGlyphs.Join(
                    Glyph(CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter"), LocalizationService.Resolve("Save name", "Namen speichern")),
                    Glyph(CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc"), LocalizationService.Resolve("Keep the old name", "Alten Namen behalten")));
                return;
            }

            _footer.text = CardScreenGlyphs.Join(
                Glyph("◄ ►", LocalizationService.Resolve("Profile", "Profil")),
                Glyph(CardScreenGlyphs.Key(reader, "Rename", "Y", "R"), LocalizationService.Resolve("Rename", "Umbenennen")),
                Glyph(CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter"), focused
                    ? LocalizationService.Resolve("(hold) Delete", "(halten) Löschen")
                    : LocalizationService.Resolve("Use", "Verwenden")),
                Glyph("▼", LocalizationService.Resolve("Delete", "Löschen")),
                Glyph(CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc"), LocalizationService.Resolve("Back", "Zurück")));
        }

        // The small panel is laid out by its own size, passed in by the presenter.
        public void ShowQuit(MainMenuRouteTargetController source, IInputReader reader, Vector2 panelSize, float inset)
        {
            Show(_quit);
            var width = panelSize.x - inset * 2f;
            MenuKit.Place(_quitTitle.rectTransform, inset, inset + 6f, width, 44f);
            MenuKit.Place(_quitLine.rectTransform, inset, inset + 56f, width, 30f);
            _quitTitle.text = LocalizationService.Resolve("Quit to desktop?", "Zum Desktop beenden?");
            _quitLine.text = source.QuitRunLine;
            var buttonWidth = (width - 24f) * 0.5f;
            var top = panelSize.y - inset - 76f;
            _quitButton.Show(CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter") + "  " + LocalizationService.Resolve("Quit", "Beenden"), !source.QuitStayFocused, inset, top, buttonWidth);
            _stayButton.Show(CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc") + "  " + LocalizationService.Resolve("Stay", "Bleiben"), source.QuitStayFocused, inset + buttonWidth + 24f, top, buttonWidth);
            _footer.text = string.Empty;
        }

        // 0.4.4 G14: the quit dialog's title, text and two buttons, asked once on a profile's first New Run.
        public void ShowGuidedQuestion(MainMenuRouteTargetController source, IInputReader reader, Vector2 panelSize, float inset)
        {
            Show(_quit);
            var width = panelSize.x - inset * 2f;
            MenuKit.Place(_quitTitle.rectTransform, inset, inset + 6f, width, 44f);
            MenuKit.Place(_quitLine.rectTransform, inset, inset + 56f, width, 110f);
            _quitTitle.text = LocalizationService.Resolve("Your first run", "Dein erster Run");
            _quitLine.text = LocalizationService.Resolve(
                "The guided run explains the game step by step. It pays no Skill Points or Alloy. You can play it later under Settings, Controls.",
                "Der geführte Run erklärt das Spiel Schritt für Schritt. Er zahlt keine Skillpunkte und keine Legierung. Du kannst ihn später unter Einstellungen, Steuerung spielen.");
            var buttonWidth = (width - 24f) * 0.5f;
            var top = panelSize.y - inset - 76f;
            var direct = source.GuidedDirectFocused;
            var key = CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter") + "  ";
            _quitButton.Show((direct ? string.Empty : key) + LocalizationService.Resolve("Guided run", "Geführter Run"), !direct, inset, top, buttonWidth);
            _stayButton.Show((direct ? key : string.Empty) + LocalizationService.Resolve("Start directly", "Direkt starten"), direct, inset + buttonWidth + 24f, top, buttonWidth);
            _footer.text = string.Empty;
        }

        // ---- Mouse --------------------------------------------------------------------------------------

        // Hover selects, click confirms - the reward screen's rule - except the class cards, where a
        // click picks the class (choosing it is not starting the run).
        public bool HandlePointer(MainMenuRouteTargetController source, Vector2 pointer, bool moved, bool clicked)
        {
            if (!_root.gameObject.activeSelf)
            {
                return false;
            }

            if (_newRun.gameObject.activeSelf)
            {
                for (var index = 0; index < _classCards.Count; index++)
                {
                    if (_classCards[index].Contains(pointer))
                    {
                        if (clicked)
                        {
                            source.TrySelectNewRunClass(index);
                        }

                        return true;
                    }
                }

                if (_setsChip.Contains(pointer))
                {
                    if (clicked)
                    {
                        source.TryToggleNewRunSets();
                    }

                    return true;
                }

                // A click on the Heat chip steps it up, past the highest back to 0.
                if (_heatChip.Contains(pointer))
                {
                    if (clicked)
                    {
                        source.TryStepNewRunHeat(1, true);
                    }

                    return true;
                }

                for (var index = 0; index < _weaponCards.Count; index++)
                {
                    if (_weaponCards[index].Contains(pointer))
                    {
                        // In the Sets view a click only selects - Confirm there means "back".
                        if (source.NewRunShowsSets)
                        {
                            source.TrySelectNewRunSet(index);
                            return true;
                        }

                        source.TrySelectNewRunWeapon(index);
                        return Click(source, clicked);
                    }
                }

            }

            if (_profiles.gameObject.activeSelf)
            {
                source.ProfileDeletePointerInside = MenuKit.Contains(_deleteOutline.rectTransform, pointer);

                if (source.ProfileDeletePointerInside)
                {
                    if (moved || clicked)
                    {
                        source.TrySelectProfileDelete();
                    }

                    return true;
                }

                for (var index = 0; index < _profileCards.Length; index++)
                {
                    if (_profileCards[index].Contains(pointer))
                    {
                        source.TrySelectProfileCard(index);
                        return Click(source, clicked);
                    }
                }
            }

            if (_quit.gameObject.activeSelf)
            {
                if (_quitButton.Contains(pointer))
                {
                    source.TrySetQuitFocus(false);
                    source.TrySetGuidedFocus(false);
                    return Click(source, clicked);
                }

                if (_stayButton.Contains(pointer))
                {
                    source.TrySetQuitFocus(true);
                    source.TrySetGuidedFocus(true);
                    return Click(source, clicked);
                }
            }

            return false;
        }

        private static bool Click(MainMenuRouteTargetController source, bool clicked)
        {
            if (clicked)
            {
                source.TryHandleConfirm();
            }

            return true;
        }

        // ---- Helpers ---------------------------------------------------------------------------------------

        private void Show(RectTransform page)
        {
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _newRun.gameObject.SetActive(page == _newRun);
            _profiles.gameObject.SetActive(page == _profiles);
            _quit.gameObject.SetActive(page == _quit);
        }

        private Text Text(RectTransform parent, int size, FontStyle style, TextAnchor anchor, Color color, float left, float top, float width, float height)
        {
            return MenuKit.AddText(parent, _font, size, style, anchor, color, left, top, width, height);
        }

        private static string Glyph(string key, string label)
        {
            return "<color=#FFC75A>" + key + "</color> " + label;
        }

        private Sprite Portrait(CharacterData character)
        {
            var path = character != null && !string.IsNullOrWhiteSpace(character.SpritePath)
                ? character.SpritePath
                : "Assets/Art/Characters/Player/player_base_topdown.png";

            if (!_portraits.TryGetValue(path, out var sprite) || sprite == null)
            {
                sprite = DebugSpriteFactory.LoadProjectSprite(path);
                _portraits[path] = sprite;
            }

            return sprite;
        }

        private sealed class ClassCard
        {
            private readonly RectTransform _rect;
            private readonly Image _outline;
            private readonly Image _portrait;
            private readonly Text _name;
            private readonly Text _state;
            private readonly Text _mark;

            public ClassCard(MainMenuCardsView view, RectTransform parent, float left, float top)
            {
                var root = MenuKit.AddGroup(parent, "Class");
                _outline = MenuKit.AddWell(root, left, top, ClassSize, ClassSize, out var plate);
                _rect = plate.rectTransform;
                _portrait = MenuKit.AddImage(root, null, Color.white);
                _portrait.preserveAspect = true;
                MenuKit.Place(_portrait.rectTransform, left + 30f, top + 14f, ClassSize - 60f, ClassSize - 70f);
                _name = view.Text(root, 19, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, left, top + ClassSize - 54f, ClassSize, 26f);
                _state = view.Text(root, 13, FontStyle.Normal, TextAnchor.MiddleCenter, MenuKit.Dim, left, top + ClassSize - 30f, ClassSize, 20f);
                _mark = view.Text(root, 64, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Secondary, left, top + 8f, ClassSize, ClassSize - 62f);
            }

            public void Show(CharacterData character, bool unlocked, bool selected, Sprite portrait)
            {
                _rect.parent.gameObject.SetActive(character != null);
                _mark.text = string.Empty;

                if (character == null)
                {
                    return;
                }

                _outline.color = selected ? MenuKit.Accent : MenuKit.EdgeColor;
                _portrait.sprite = portrait;
                _portrait.color = unlocked ? character.Tint : new Color(0.25f, 0.27f, 0.32f, 0.85f);
                _name.text = character.DisplayName;
                _name.color = selected ? MenuKit.Accent : unlocked ? MenuKit.Ink : MenuKit.Dim;
                _state.text = unlocked ? string.Empty : LocalizationService.Resolve("locked", "gesperrt");
            }

            // The Random card: a large "?" instead of a portrait.
            public void ShowRandom(bool selected)
            {
                _rect.parent.gameObject.SetActive(true);
                _outline.color = selected ? MenuKit.Accent : MenuKit.EdgeColor;
                _portrait.sprite = null;
                _portrait.color = new Color(0f, 0f, 0f, 0f);
                _mark.text = "?";
                _mark.color = selected ? MenuKit.Accent : MenuKit.Secondary;
                _name.text = LocalizationService.Resolve("Random", "Zufall");
                _name.color = selected ? MenuKit.Accent : MenuKit.Ink;
                _state.text = string.Empty;
            }

            public bool Contains(Vector2 pointer) => MenuKit.Contains(_rect, pointer);
        }

        private sealed class WeaponCard
        {
            private readonly RectTransform _root;
            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Image _icon;
            private readonly Text _name;
            private readonly Text _tier;
            private readonly Text _dps;

            public WeaponCard(MainMenuCardsView view, RectTransform parent)
            {
                _root = MenuKit.AddGroup(parent, "Weapon");
                _outline = MenuKit.AddWell(_root, 0f, 0f, WeaponWidth, WeaponHeight, out _plate);
                _icon = MenuKit.AddImage(_root, null, Color.white);
                _icon.preserveAspect = true;
                _name = view.Text(_root, 19, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, 0f, 0f, 10f, 10f);
                _tier = view.Text(_root, 13, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, 0f, 0f, 10f, 10f);
                _tier.horizontalOverflow = HorizontalWrapMode.Wrap;
                _tier.resizeTextForBestFit = true;
                _tier.resizeTextMinSize = 9;
                _tier.resizeTextMaxSize = 13;
                _dps = view.Text(_root, 22, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Ink, 0f, 0f, 10f, 10f);
            }

            public void Show(WeaponData weapon, bool selected, float left, float top, float height, float baseDps, float dps)
            {
                _root.gameObject.SetActive(weapon != null);

                if (weapon == null)
                {
                    return;
                }

                var tone = CardRarityPalette.Resolve(weapon.Rarity);
                MenuKit.Place(_plate.rectTransform, left, top, WeaponWidth, height);
                MenuKit.Place(_outline.rectTransform, left, top, WeaponWidth, height);
                top += (height - WeaponHeight) * 0.5f;
                MenuKit.Place(_icon.rectTransform, left + 14f, top + 20f, 60f, 60f);
                // The name has the top line to itself ("Spread Weapon" ran into the number);
                // tier and damage per second share the line under it.
                MenuKit.Place(_name.rectTransform, left + 84f, top + 16f, WeaponWidth - 100f, 30f);
                MenuKit.Place(_dps.rectTransform, left + WeaponWidth - 86f, top + 50f, 74f, 30f);
                _outline.color = selected ? MenuKit.Accent : tone;
                _icon.sprite = weapon.Presentation != null ? weapon.Presentation.ResolveIconSprite() : null;
                _icon.enabled = _icon.sprite != null;
                _name.text = weapon.DisplayName;
                _name.color = selected ? MenuKit.Accent : MenuKit.Ink;
                _tier.text = RarityName(weapon.Rarity).ToUpperInvariant();
                _tier.color = tone;
                _dps.text = WeaponStatText.WithShare(dps, dps - baseDps, 0.1f, "0.0", string.Empty, 13);
                // The number and its share take what they need, the tier shrinks into the rest.
                MenuKit.Place(_tier.rectTransform, left + 84f, top + 54f, Mathf.Max(40f, WeaponWidth - 100f - _dps.preferredWidth), 26f);
            }

            public bool Contains(Vector2 pointer) => _root.gameObject.activeSelf && MenuKit.Contains(_plate.rectTransform, pointer);
        }

        private sealed class StatLine
        {
            private readonly Image _icon;
            private readonly Text _label;
            private readonly Text _value;

            public StatLine(MainMenuCardsView view, RectTransform parent, float left, float top, float width)
            {
                _icon = MenuKit.AddImage(parent, null, Color.white);
                _icon.preserveAspect = true;
                MenuKit.Place(_icon.rectTransform, left, top + 3f, 26f, 26f);
                _label = view.Text(parent, 17, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, left + 38f, top, 260f, 32f);
                _value = view.Text(parent, 19, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Ink, left + width - 200f, top, 200f, 32f);
            }

            public void Show(CardStat? stat, string label, string value)
            {
                _icon.sprite = stat.HasValue ? CardStatIconAtlas.Resolve(stat.Value) : null;
                _icon.enabled = _icon.sprite != null;
                _label.text = label;
                _value.text = value;
            }
        }

        private sealed class ProfileCard
        {
            private readonly RectTransform _rect;
            private readonly Image _outline;
            private readonly Image _portrait;
            private readonly Text _name;
            private readonly Text _level;
            private readonly Image _barTrack;
            private readonly Image _barFill;
            private readonly Image _alloyIcon;
            private readonly Text _alloy;
            private readonly Text _skill;
            private readonly Text _runLabel;
            private readonly Text _run;
            private readonly Text _playedLabel;
            private readonly Text _played;
            private readonly Text _action;
            private readonly MenuKit.Chip _activeChip;
            private readonly float _left;
            private readonly float _top;

            public ProfileCard(MainMenuCardsView view, RectTransform parent, float left, float top)
            {
                _left = left;
                _top = top;
                var root = MenuKit.AddGroup(parent, "Profile");
                _outline = MenuKit.AddWell(root, left, top, ProfileWidth, ProfileHeight, out var plate);
                _rect = plate.rectTransform;
                _portrait = MenuKit.AddImage(root, null, Color.white);
                _portrait.preserveAspect = true;
                MenuKit.Place(_portrait.rectTransform, left + 26f, top + 30f, 112f, 112f);
                _name = view.Text(root, 30, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, left + 160f, top + 44f, 290f, 38f);
                _level = view.Text(root, 20, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, left + 160f, top + 84f, 290f, 28f);
                _barTrack = MenuKit.AddImage(root, CardFaceSprites.Plate, new Color(0.16f, 0.19f, 0.25f, 1f));
                MenuKit.Place(_barTrack.rectTransform, left + 160f, top + 120f, 270f, 10f);
                _barFill = MenuKit.AddImage(root, CardFaceSprites.Plate, MenuKit.Accent);
                _alloyIcon = MenuKit.AddImage(root, CardStatIconAtlas.CurrencyIcon, Color.white);
                _alloyIcon.preserveAspect = true;
                MenuKit.Place(_alloyIcon.rectTransform, left + 28f, top + 176f, 28f, 28f);
                _alloy = view.Text(root, 21, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, left + 64f, top + 172f, 190f, 36f);
                _skill = view.Text(root, 21, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, left + 250f, top + 172f, 200f, 36f);
                _runLabel = view.Text(root, 15, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, left + 28f, top + 236f, 300f, 22f);
                _run = view.Text(root, 22, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, left + 28f, top + 262f, 420f, 32f);
                _playedLabel = view.Text(root, 15, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, left + 28f, top + 316f, 300f, 22f);
                _played = view.Text(root, 22, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, left + 28f, top + 342f, 420f, 32f);
                _action = view.Text(root, 17, FontStyle.Normal, TextAnchor.MiddleCenter, MenuKit.Accent, left, top + ProfileHeight - 52f, ProfileWidth, 30f);
                _activeChip = new MenuKit.Chip(root, view._font, 14);
            }

            public void Show(string name, bool renaming, ProfileSelection.ProfileSummary summary, bool active, bool focused, CharacterData character, Sprite portrait, IInputReader reader)
            {
                _outline.color = focused ? MenuKit.Accent : active ? MenuKit.WithAlpha(MenuKit.Accent, 0.55f) : MenuKit.EdgeColor;
                _portrait.sprite = portrait;
                _portrait.color = summary.IsUsed && character != null ? character.Tint : new Color(0.3f, 0.33f, 0.4f, 0.6f);
                _name.text = name;
                _name.color = focused ? MenuKit.Accent : MenuKit.Ink;
                _level.text = summary.IsUsed ? summary.ProgressLabel : LocalizationService.Resolve("empty", "leer");
                _level.color = summary.Level >= MetaProgressionSaveData.MaxLevel ? MenuKit.Accent : MenuKit.Secondary;
                MenuKit.Place(_barFill.rectTransform, _left + 160f, _top + 120f, Mathf.Max(10f, 270f * summary.LevelProgress), 10f);
                _barFill.gameObject.SetActive(summary.IsUsed);
                _barTrack.gameObject.SetActive(summary.IsUsed);
                _alloy.text = summary.Alloy + LocalizationService.Resolve("  Alloy", "  Legierung");
                _skill.text = summary.SkillPoints + LocalizationService.Resolve("  Skill Points", "  Skillpunkte");
                _runLabel.text = LocalizationService.Resolve("RUN", "RUN");
                _run.text = summary.HasRun
                    ? LocalizationService.Resolve("Stage ", "Stage ") + summary.RunStageIndex + "  ·  " + Heartforge.Gameplay.Waves.WaveManager.WaveLabel(summary.RunWaveIndex)
                    : LocalizationService.Resolve("no run yet", "noch kein Run");
                _run.color = summary.HasRun ? MenuKit.Ink : MenuKit.Dim;
                _playedLabel.text = LocalizationService.Resolve("PLAYED", "GESPIELT");
                _played.text = Heartforge.Gameplay.Waves.RunTimerService.Format((float)summary.PlaytimeSeconds);
                _action.text = renaming
                    ? LocalizationService.Resolve("type a name (up to ", "Namen tippen (bis ") + ProfileSelection.MaxNameLength + LocalizationService.Resolve(" characters)", " Zeichen)")
                    : active
                    ? LocalizationService.Resolve("in use", "aktiv")
                    : CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter") + LocalizationService.Resolve("  use this profile", "  dieses Profil verwenden");
                _action.color = active ? MenuKit.Secondary : MenuKit.Accent;

                if (active)
                {
                    _activeChip.ShowRight(LocalizationService.Resolve("ACTIVE", "AKTIV"), MenuKit.Accent, _left + ProfileWidth - 18f, _top + 18f);
                }
                else
                {
                    _activeChip.Hide();
                }
            }

            public bool Contains(Vector2 pointer) => MenuKit.Contains(_rect, pointer);
        }

        private sealed class Button
        {
            private readonly RectTransform _root;
            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Text _label;

            public Button(MainMenuCardsView view, RectTransform parent)
            {
                _root = MenuKit.AddGroup(parent, "Button");
                _outline = MenuKit.AddWell(_root, 0f, 0f, 10f, 10f, out _plate);
                _label = view.Text(_root, 22, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, 0f, 0f, 10f, 10f);
            }

            public void Show(string label, bool focused, float left, float top, float width)
            {
                MenuKit.Place(_plate.rectTransform, left, top, width, 66f);
                MenuKit.Place(_outline.rectTransform, left, top, width, 66f);
                MenuKit.Place(_label.rectTransform, left, top, width, 66f);
                _outline.color = focused ? MenuKit.Accent : MenuKit.EdgeColor;
                _label.text = label;
                _label.color = focused ? MenuKit.Accent : MenuKit.Ink;
            }

            public bool Contains(Vector2 pointer) => MenuKit.Contains(_plate.rectTransform, pointer);
        }

        private static string RarityName(CardRarity rarity)
        {
            switch (rarity)
            {
                case CardRarity.Rare:
                    return LocalizationService.Resolve("Rare", "Selten");
                case CardRarity.Epic:
                    return LocalizationService.Resolve("Epic", "Episch");
                case CardRarity.Legendary:
                    return LocalizationService.Resolve("Legendary", "Legendär");
                default:
                    return LocalizationService.Resolve("Common", "Gewöhnlich");
            }
        }
    }
}
