using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Factory;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // OTHER_MENUS_2026-11-03: the run's own screens in the route-panel family - the pause menu (tabs
    // as chips, perks as wells, the Player and Towers numbers as cards), the "Leave the run?" confirm
    // and the run's end. WaveStatePresenter keeps the overlay state and the input; this only draws
    // and answers what is under the pointer. Registered as a blocking overlay so it sorts above the
    // overlay canvas (boss bar, notifications), which the old parchment panel sat under.
    public sealed partial class RunOverlayView
    {
        public enum Hit
        {
            None,
            Tab,
            Perk,
            Primary,
            Secondary,

            // A run-end page's button to the next page (CycleSummaryPage).
            NextPage,

            // The run end's "+N more" chip: the "New this run" page (C6, PLAYTEST_2026-12-09).
            News,

            // The dialog's third button ("End run…" on "Leave the run?").
            Tertiary
        }

        public readonly struct PerkEntry
        {
            public PerkEntry(string name, string description, bool isRelic, IReadOnlyList<Sprite> icons, IReadOnlyList<CardEffectLine> lines)
            {
                Name = name;
                Description = description;
                IsRelic = isRelic;
                Icons = icons;
                Lines = lines;
            }

            public string Name { get; }

            public string Description { get; }

            public bool IsRelic { get; }

            public IReadOnlyList<Sprite> Icons { get; }

            public IReadOnlyList<CardEffectLine> Lines { get; }
        }

        public sealed class Summary
        {
            public string Title;
            public Color TitleColor;
            public string Subtitle;
            public readonly List<(string Value, string Label)> Tiles = new List<(string, string)>();
            public readonly List<(Sprite Icon, string Name, string Tier, Color Tone)> Loadout = new List<(Sprite, string, string, Color)>();
            public readonly List<(string Label, Color Tone)> Earnings = new List<(string, Color)>();

            // Playtest 2026-11-18 (Q11, Q22): what the run unlocked (RunNews), below what it paid.
            public readonly List<(string Label, Color Tone)> News = new List<(string, Color)>();

            // Playtest 2026-11-22: the damage split page (RunDamageLedger), a tab of the run end since T13.
            // Seat: the player whose slot it is, -1 for the shared lines.
            // Parts: RunDamageLedger.Line.Parts (hit, crit, Burn, Poison, Bleed, Shock), drawn as a thin stacked bar (R2.9).
            public readonly List<(string Label, float Amount, bool IsTower, int Seat, float[] Parts)> Damage = new List<(string, float, bool, int, float[])>();

            // Local co-op (T13): the page draws one column per player and the shared lines below.
            public int DamagePlayers = 1;

            // Slice 17 P4: the Factory page (FactoryService.CollectRows).
            public readonly List<FactoryRow> Factory = new List<FactoryRow>();

            // Slice 17 P10: the Rewards page (MetaRewardLedger.SourceRows), most XP first.
            public readonly List<Heartforge.MetaProgression.MetaRewardLedger.SourceRow> Rewards = new List<Heartforge.MetaProgression.MetaRewardLedger.SourceRow>();
            public string Best;
            public string Totals;
            public string Quote;

            // Playtest 2026-11-17 (Q5, Q38): the XP bar - from where the run started to where it ended.
            public bool ShowXp;
            public string XpPrefix;
            public int XpStartLevel;
            public float XpStartProgress;
            public int XpLevelsGained;
            public float XpEndProgress;
            public string XpDetail;

            // Slice 17 P11 (R3): NextGoalRules' line under the XP bar; null when nothing is reachable.
            public string NextGoal;

            // D9: the footer line beside the buttons; null for none.
            public string Note;
        }

        private static readonly Vector2 PanelSize = new Vector2(1800f, 1020f);
        private static readonly Vector2 DialogSize = new Vector2(780f, 420f);
        private const float DialogTertiaryHeight = 76f;
        private const float Side = 165f;
        private const float ContentWidth = 1470f;
        // The same bands as the Settings screen in this frame: title at 105, buttons at 862.
        private const float ContentTop = 300f;
        private const float FooterTop = 862f;
        private const float DetailTop = 616f;
        private const int PerkColumnsWide = 4;
        private const float MinPerkStep = 44f;
        private const int StatCardRows = 2;
        private static readonly Color RelicTone = new Color(1f, 0.75f, 0.35f, 1f);

        private readonly Font _font;
        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly RectTransform _panel;
        private readonly RectTransform _dialog;
        private readonly RectTransform _pausePage;
        private readonly RectTransform _summaryPage;
        private readonly UIManagedPanel _managed;

        private readonly Text _title;
        private readonly Text _subtitle;
        // Perks, Player, Towers, Factory, Settings (WaveStatePresenter.PauseTab).
        public const int TabCount = 5;
        private readonly MenuKit.Chip[] _tabs = new MenuKit.Chip[TabCount];
        private readonly Text _tabKeys;
        private readonly List<PerkCell> _perks = new List<PerkCell>();
        private readonly RectTransform _perkDetail;
        private readonly Text _detailName;
        private readonly MenuKit.Chip _detailChip;
        private readonly Text _detailText;
        private readonly StatRow[] _detailRows = new StatRow[4];
        private readonly List<StatCard> _cards = new List<StatCard>();
        private readonly Text _moreCards;
        private readonly Text _statNote;
        private readonly Text _footer;
        private readonly Button _primary;
        private readonly Button _secondary;

        private readonly Text _dialogTitle;
        private readonly Text _dialogBody;
        private readonly Button _dialogPrimary;
        private readonly Button _dialogSecondary;
        private readonly Button _dialogTertiary;

        private readonly Text _summaryTitle;
        private readonly Text _summarySubtitle;
        private readonly Tile[] _tiles = new Tile[4];
        private readonly Text _loadoutLabel;
        private readonly LoadoutCell[] _loadout = new LoadoutCell[6];
        private readonly Text _earningsLabel;
        private readonly MenuKit.Chip[] _earnings = new MenuKit.Chip[5];
        private readonly Text _newsLabel;
        private readonly MenuKit.Chip[] _news = new MenuKit.Chip[8];
        private readonly MenuKit.Chip _newsMore;
        private const float NewsTop = 632f;

        // The damage split page: weapons left, towers right, one bar per line.
        private const int DamageRowsPerColumn = 10;
        private const float DamageRowsTop = 240f;
        private const float DamageRowHeight = 50f;
        private const float DamageColumnWidth = 700f;
        private RectTransform _damagePage;
        private Text _damageTitle;
        private Text _damageSubtitle;
        private Text _damageWeaponsLabel;
        private Text _damageTowersLabel;
        private Text _damageEmpty;
        private Text _damageFooter;
        private readonly List<DamageRow> _damageRows = new List<DamageRow>();

        // T13, local co-op: a column of six slot rows per seat, the shared lines below it in three columns.
        private const int SeatColumns = Heartforge.Gameplay.Coop.CoopSession.MaxPlayers;
        private const float CoopColumnWidth = 460f;
        private const float CoopColumnGap = 45f;
        private const float CoopRowHeight = 46f;
        private const float SharedRowsTop = 590f;
        private const int SharedRowsPerColumn = 5;
        private readonly List<DamageRow> _coopDamageRows = new List<DamageRow>();
        private readonly List<DamageRow> _sharedDamageRows = new List<DamageRow>();
        private readonly Text[] _seatDamageLabels = new Text[SeatColumns];
        private Text _sharedDamageLabel;
        // PLAYTEST_2026-12-09 D9: a line in the footer's free left part (the Remote Play note).
        private Text _footerNote;
        private const float NewsMoreWidth = 190f;

        // The XP bar right of the earnings: ~1.5 s fill, a flash per level, a jump from four levels.
        private const float XpLeft = Side + 800f;
        private const float XpWidth = ContentWidth - 800f;
        private const float XpFillSeconds = 1.5f;
        private const float XpFlashSeconds = 0.3f;
        private const int XpJumpLevels = 4;
        private RectTransform _xpGroup;
        private Text _nextGoal;
        private Text _xpLevel;
        private Text _xpDetail;
        private Image _xpFill;
        private Summary _xpSummary;
        private float _xpTime = -1f;
        private float _xpFlashAt = -10f;
        private int _xpShownLevel;
        private readonly RectTransform _bestRow;
        private readonly Text _bestLabel;
        private readonly Text _bestValue;
        private readonly Text _totals;
        private readonly Text _quote;
        private readonly Button _summaryButton;

        // Playtest 0.2.4: the run-end screen closed on a click anywhere and had only "Main Menu". Now
        // three buttons - the damage split, Main Menu, Try again - and only they take a click.
        private readonly Button _summarySecondary;

        // The run end's pages in View / I order; adding a page is one AddSummaryPage line in the constructor.
        private sealed class SummaryPage
        {
            public RectTransform Root;
            public string Name;
            public string NameDe;
            public System.Func<Summary, bool> HasContent;
            public System.Action<Summary> Fill;
            public Button Next;
        }

        private readonly List<SummaryPage> _summaryPages = new List<SummaryPage>();
        private readonly List<SummaryPage> _shownPages = new List<SummaryPage>();

        private int _perkColumns = 3;
        private int _perkCount;
        private bool _dialogOpen;

        public RunOverlayView(RectTransform canvasRoot)
        {
            _font = UIFontResolver.Resolve();
            _root = MenuKit.AddGroup(canvasRoot, "RunOverlay");
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            var scrim = MenuKit.AddImage(_root, null, new Color(0.02f, 0.03f, 0.06f, 0.74f));
            MenuKit.Stretch(scrim.rectTransform);

            _panel = Frame("Panel", PanelSize, 1.6f);
            _pausePage = MenuKit.AddGroup(_panel, "Pause");
            _title = Text(_pausePage, 42, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, Side, 105f, 1200f, 60f);
            _subtitle = Text(_pausePage, 22, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 168f, 1400f, 34f);

            for (var index = 0; index < _tabs.Length; index++)
            {
                _tabs[index] = new MenuKit.Chip(_pausePage, _font, 21);
            }

            _tabKeys = Text(_pausePage, 19, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, 0f, 0f, 200f, 37f);

            _perkDetail = MenuKit.AddGroup(_pausePage, "PerkDetail");
            MenuKit.AddWell(_perkDetail, Side, DetailTop, ContentWidth, 232f, out _);
            _detailName = Text(_perkDetail, 26, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, Side + 32f, DetailTop + 14f, 900f, 38f);
            _detailChip = new MenuKit.Chip(_perkDetail, _font, 15);
            _detailText = Text(_perkDetail, 19, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, Side + 32f, DetailTop + 56f, ContentWidth - 64f, 50f);
            _detailText.horizontalOverflow = HorizontalWrapMode.Wrap;

            for (var index = 0; index < _detailRows.Length; index++)
            {
                _detailRows[index] = new StatRow(this, _perkDetail);
            }

            _moreCards = Text(_pausePage, 17, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side + 600f, FooterTop, 300f, 56f);
            _statNote = Text(_pausePage, 16, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, Side + 16f, ContentTop, 308f, 10f);
            _statNote.horizontalOverflow = HorizontalWrapMode.Wrap;
            _footer = Text(_pausePage, 20, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, Side, FooterTop, 800f, 56f);
            _secondary = new Button(this, _pausePage, 1060f, FooterTop, 270f);
            _primary = new Button(this, _pausePage, 1350f, FooterTop, 285f);

            _summaryPage = MenuKit.AddGroup(_panel, "Summary");
            _summaryTitle = Text(_summaryPage, 46, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, Side, 102f, 1400f, 64f);
            _summarySubtitle = Text(_summaryPage, 23, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 168f, 1400f, 36f);

            for (var index = 0; index < _tiles.Length; index++)
            {
                _tiles[index] = new Tile(this, _summaryPage, Side + index * 372f, 228f, 352f);
            }

            _loadoutLabel = Text(_summaryPage, 17, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 370f, 600f, 26f);

            for (var index = 0; index < _loadout.Length; index++)
            {
                _loadout[index] = new LoadoutCell(this, _summaryPage, Side + index * 245f, 402f);
            }

            _earningsLabel = Text(_summaryPage, 17, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 524f, 600f, 26f);

            for (var index = 0; index < _earnings.Length; index++)
            {
                _earnings[index] = new MenuKit.Chip(_summaryPage, _font, 22);
            }

            _xpGroup = MenuKit.AddGroup(_summaryPage, "Xp");
            _xpLevel = Text(_xpGroup, 20, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, XpLeft, 524f, 330f, 26f);
            _xpDetail = Text(_xpGroup, 17, FontStyle.Normal, TextAnchor.MiddleRight, MenuKit.Secondary, XpLeft + 330f, 524f, XpWidth - 330f, 26f);
            MenuKit.AddWell(_xpGroup, XpLeft, 558f, XpWidth, 30f, out _);
            _xpFill = MenuKit.AddImage(_xpGroup, CardFaceSprites.Plate, MenuKit.Accent);
            MenuKit.Place(_xpFill.rectTransform, XpLeft + 5f, 563f, 0f, 20f);

            // Between the bar (ends 588) and the news chips (632); a long quest title shrinks to stay one line.
            _nextGoal = Text(_xpGroup, 17, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Info, XpLeft, 598f, XpWidth, 28f);
            _nextGoal.horizontalOverflow = HorizontalWrapMode.Wrap;
            _nextGoal.verticalOverflow = VerticalWrapMode.Truncate;
            _nextGoal.resizeTextForBestFit = true;
            _nextGoal.resizeTextMinSize = 13;
            _nextGoal.resizeTextMaxSize = 17;

            _newsLabel = Text(_summaryPage, 17, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, NewsTop - 32f, 600f, 26f);

            for (var index = 0; index < _news.Length; index++)
            {
                _news[index] = new MenuKit.Chip(_summaryPage, _font, 18);
            }

            _newsMore = new MenuKit.Chip(_summaryPage, _font, 18);

            // Moved down 44 px for the "New this run" row (2026-11-18); the quote still ends above the button.
            _bestRow = MenuKit.AddGroup(_summaryPage, "Best");
            MenuKit.AddWell(_bestRow, Side, 690f, ContentWidth, 76f, out _);
            _bestLabel = Text(_bestRow, 20, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side + 30f, 690f, 160f, 76f);
            _bestValue = Text(_bestRow, 22, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, Side + 190f, 690f, 900f, 76f);
            _totals = Text(_bestRow, 18, FontStyle.Normal, TextAnchor.MiddleRight, MenuKit.Secondary, Side + ContentWidth - 430f, 690f, 400f, 76f);
            _quote = Text(_summaryPage, 22, FontStyle.Italic, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 790f, 1100f, 40f);
            _summaryButton = new Button(this, _summaryPage, 1350f, FooterTop, 285f);
            _summarySecondary = new Button(this, _summaryPage, 1060f, FooterTop, 270f);
            _footerNote = Text(_summaryPage, 18, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Info, Side, FooterTop, 520f, 56f);
            _footerNote.horizontalOverflow = HorizontalWrapMode.Wrap;
            _footerNote.resizeTextForBestFit = true;
            _footerNote.resizeTextMinSize = 13;
            _footerNote.resizeTextMaxSize = 18;
            BuildDamagePage();
            // T13: the damage split is the second tab, one LB / RB from the summary.
            AddSummaryPage(_summaryPage, "Summary", "Übersicht", null, null);
            AddSummaryPage(_damagePage, "Damage Split", "Schadensverteilung", summary => summary.Damage.Count > 0, ShowDamage);
            AddSummaryPage(BuildNewsPage(), "New this run", "Neu in diesem Run", summary => summary.News.Count > 0, FillNewsPage);
            AddSummaryPage(BuildFactoryRunEndPage(), "Factory", "Fabrik", summary => summary.Factory.Count > 0, ShowFactoryPage);
            AddSummaryPage(BuildRewardsPage(), "Rewards", "Belohnungen", summary => summary.Rewards.Count > 0, ShowRewardsPage);
            BuildSummaryTabRow();
            _pauseFactory = BuildFactoryPage(_pausePage, ContentTop, 34f);

            _dialog = Frame("Dialog", DialogSize, 2.2f);
            _dialogTitle = Text(_dialog, 36, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, 0f, 70f, DialogSize.x, 50f);
            _dialogBody = Text(_dialog, 20, FontStyle.Normal, TextAnchor.UpperCenter, MenuKit.Secondary, 90f, 136f, DialogSize.x - 180f, 90f);
            _dialogBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _dialogPrimary = new Button(this, _dialog, 76f, 270f, 300f);
            _dialogSecondary = new Button(this, _dialog, DialogSize.x - 376f, 270f, 300f);
            _dialogTertiary = new Button(this, _dialog, (DialogSize.x - 300f) / 2f, 344f, 300f);

            _managed = UIManager.RegisterPanel(_root, "run_overlay", UIPanelLayer.BlockingOverlay, false, true, _group);
            Hide();
        }

        public bool IsVisible => _root != null && _root.gameObject.activeSelf;

        public bool IsDialogOpen => _dialogOpen;

        public int PerkColumns => _perkColumns;

        public void Hide()
        {
            // Leaving Play destroys the overlay canvas before WaveStatePresenter.OnDisable closes it
            // (seen after a 700 s autopilot run, 2026-11-12).
            if (_root == null)
            {
                return;
            }

            _root.gameObject.SetActive(false);
            _dialogOpen = false;
            UIManager.NotifyPanelChanged(_managed);
        }

        // Fit the panel and the dialog to the screen every frame, as the route panels do.
        public void Tick()
        {
            if (!IsVisible)
            {
                return;
            }

            UIPanelFit.Fit(_panel, PanelSize);
            UIPanelFit.Fit(_dialog, DialogSize);
        }

        // ---- Pause -------------------------------------------------------------------------------

        public void ShowPause(string subtitle, IReadOnlyList<string> tabNames, int activeTab, string footer, string primary, string secondary, string tabKeys = null)
        {
            Open(page: _pausePage);
            _title.text = LocalizationService.Resolve("PAUSED", "PAUSE");
            _subtitle.text = subtitle;
            var left = Side;

            for (var index = 0; index < _tabs.Length; index++)
            {
                left = _tabs[index].Show(tabNames[index], index == activeTab ? MenuKit.Accent : MenuKit.Secondary, left, 226f) + 14f;
            }

            var reader = Heartforge.Input.HeartforgeInputReader.FindPrimary();
            _tabKeys.text = tabKeys ?? CardScreenGlyphs.Key(reader, "UI", "Previous", "LB", "Q") + " / " + CardScreenGlyphs.Key(reader, "UI", "Next", "RB", "E")
                + " " + LocalizationService.Resolve("Tab", "Tab");

            // Local co-op adds the player keys (PLAYTEST_2026-12-09 D10), up to the content's right edge.
            MenuKit.Place(_tabKeys.rectTransform, left + 10f, 226f, tabKeys != null ? Mathf.Max(300f, Side + ContentWidth - left - 10f) : 300f, 37f);
            _footer.text = footer;
            _secondary.Show(secondary, true);
            _primary.Show(primary, false);
            ShowPerkCells(0);
            _perkDetail.gameObject.SetActive(false);
            ShowCards(0);
            _pauseFactory.Hide();
            _moreCards.text = string.Empty;
            _statNote.text = string.Empty;
        }

        // Cards and relics in one grid (relics framed in gold), the selected one's prose and
        // effects under it.
        public void ShowPerks(IReadOnlyList<PerkEntry> perks, int selected)
        {
            _perkCount = perks.Count;
            _perkColumns = perks.Count > 18 ? PerkColumnsWide : 3;
            var rows = Mathf.Max(1, Mathf.CeilToInt(perks.Count / (float)_perkColumns));

            // A 49-perk Stage 5 squeezed 13 rows into the grid, 14 px each (2026-12-05); past seven rows the
            // grid shows a window of rows that follows the selection, and the rest are counted.
            var visibleRows = Mathf.Min(rows, Mathf.FloorToInt((DetailTop - ContentTop - 6f) / MinPerkStep));
            var firstRow = Mathf.Clamp(Mathf.Clamp(selected, 0, Mathf.Max(0, perks.Count - 1)) / _perkColumns - visibleRows + 1, 0, rows - visibleRows);
            var step = Mathf.Min(84f, (DetailTop - ContentTop - 6f) / visibleRows);
            var width = (ContentWidth - (_perkColumns - 1) * 16f) / _perkColumns;
            var hidden = 0;

            while (_perks.Count < perks.Count)
            {
                _perks.Add(new PerkCell(this, _pausePage));
            }

            for (var index = 0; index < _perks.Count; index++)
            {
                var row = index / _perkColumns - firstRow;

                if (index >= perks.Count || row < 0 || row >= visibleRows)
                {
                    hidden += index < perks.Count ? 1 : 0;
                    _perks[index].Hide();
                    continue;
                }

                var x = Side + (index % _perkColumns) * (width + 16f);
                var y = ContentTop + row * step;
                _perks[index].Show(perks[index], index == selected, x, y, width, step - 10f);
            }

            _moreCards.text = hidden > 0
                ? Heartforge.UI.Cards.CardScreenGlyphs.Paint("▲ ▼") + "  " + LocalizationService.Resolve("+" + hidden + " more", "+" + hidden + " weitere")
                : string.Empty;
            _perkDetail.gameObject.SetActive(true);

            if (perks.Count == 0)
            {
                _detailName.text = LocalizationService.Resolve("No perks yet", "Noch keine Perks");
                _detailText.text = LocalizationService.Resolve("Card rewards and boss relics add them.", "Kartenbelohnungen und Boss-Relikte fügen sie hinzu.");
                _detailChip.Hide();
                ShowDetailRows(null);
                return;
            }

            var perk = perks[Mathf.Clamp(selected, 0, perks.Count - 1)];
            _detailName.text = perk.Name;

            if (perk.IsRelic)
            {
                _detailChip.Show(LocalizationService.Resolve("RELIC", "RELIKT"), RelicTone, Side + 52f + _detailName.preferredWidth, DetailTop + 20f);
            }
            else
            {
                _detailChip.Hide();
            }

            _detailText.text = perk.Description;
            ShowDetailRows(perk.Lines);
        }

        // Six weapons and their Set effects make a seventh card that could not be reached (2026-12-05): two
        // rows of three show at a time, the stick or the mouse wheel moves the window a row, the rest are
        // counted. Returns the first row actually shown, so the caller keeps a valid window.
        // note: text under the left column's rows (the Player tab's class, O1); empty hides it.
        public int ShowStats(IReadOnlyList<StatLine> lines, string headlineCaption, int firstRow, string note = "")
        {
            var cardCount = -1;

            for (var index = 0; index < lines.Count; index++)
            {
                if (index == 0 || lines[index].IsHeader)
                {
                    cardCount++;
                }
            }

            var rows = Mathf.CeilToInt(Mathf.Max(0, cardCount) / 3f);
            firstRow = Mathf.Clamp(firstRow, 0, Mathf.Max(0, rows - StatCardRows));
            var groups = 0;
            var start = 0;
            var hidden = 0;

            for (var index = 1; index <= lines.Count; index++)
            {
                if (index < lines.Count && !lines[index].IsHeader)
                {
                    continue;
                }

                while (_cards.Count <= groups)
                {
                    _cards.Add(new StatCard(this, _pausePage));
                }

                // The first group (you, all towers) is the tall column on the left; the rest
                // are cards in a grid of three.
                var summary = groups == 0;
                var column = (groups - 1) % 3;
                var row = (groups - 1) / 3 - firstRow;

                if (!summary && (row < 0 || row >= StatCardRows))
                {
                    _cards[groups].Hide();
                    hidden++;
                }
                else
                {
                    _cards[groups].Show(lines, start, index, summary, headlineCaption,
                        summary ? Side : Side + 360f + column * 376f, summary ? ContentTop : ContentTop + row * 282f,
                        summary ? 340f : 356f, summary ? 546f : 266f);
                }

                groups++;
                start = index;
            }

            ShowCards(groups);
            _moreCards.text = hidden > 0
                ? Heartforge.UI.Cards.CardScreenGlyphs.Paint("▲ ▼") + "  " + LocalizationService.Resolve("+" + hidden + " more", "+" + hidden + " weitere")
                : string.Empty;
            ShowStatNote(lines, note);
            return firstRow;
        }

        // Below the left column's last row (StatCard: rows from +52, 44 apart), inside its 546 height;
        // set last so the cards' plates, made later, do not cover it.
        private void ShowStatNote(IReadOnlyList<StatLine> lines, string note)
        {
            var rows = 0;

            for (var index = 1; index < lines.Count && !lines[index].IsHeader; index++)
            {
                rows++;
            }

            var top = ContentTop + 52f + Mathf.Min(rows, 8) * 44f + 12f;
            MenuKit.Place(_statNote.rectTransform, Side + 16f, top, 308f, Mathf.Max(0f, ContentTop + 546f - top - 12f));
            _statNote.text = note ?? string.Empty;
            _statNote.transform.SetAsLastSibling();
        }

        // ---- Dialog ------------------------------------------------------------------------------

        // overPage: the dialog sits on the pause menu ("Leave the run?"); without it (the start of a
        // stage) it stands alone.
        // tertiary: a third button under the two, the dialog growing to hold it.
        public void ShowDialog(string title, string body, string primary, string secondary, bool secondaryFocused, bool overPage, string tertiary = null)
        {
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _panel.gameObject.SetActive(overPage);
            _dialog.gameObject.SetActive(true);
            _dialog.SetAsLastSibling();
            _dialogOpen = true;
            _dialogTitle.text = title;
            _dialogBody.text = body;
            _dialogPrimary.Show(primary, !secondaryFocused);
            _dialogSecondary.Show(secondary, secondaryFocused);
            _dialogSecondary.SetVisible(!string.IsNullOrEmpty(secondary));
            _dialogTertiary.Show(tertiary, false);
            _dialog.sizeDelta = string.IsNullOrEmpty(tertiary) ? DialogSize : DialogSize + new Vector2(0f, DialogTertiaryHeight);
            UIManager.NotifyPanelChanged(_managed);
        }

        public void CloseDialog()
        {
            _dialog.gameObject.SetActive(false);
            _dialogOpen = false;
        }

        // ---- Run end -----------------------------------------------------------------------------

        public bool IsDamagePageOpen => _damagePage != null && _damagePage.gameObject.activeSelf;

        // View / I and the page button on the run end: the next page that has something to show.
        public void CycleSummaryPage()
        {
            if (!IsVisible || _shownPages.Count < 2)
            {
                return;
            }

            var at = _shownPages.FindIndex(page => page.Root.gameObject.activeSelf);

            // The "New this run" page turns its own pages first; coming back to it starts at the first.
            if (at >= 0 && _shownPages[at].Root == _newsPage && _newsFirst + NewsPerPage < _newsEntries.Count)
            {
                _newsFirst += NewsPerPage;
                DrawNewsPage();
                return;
            }

            ShowSummaryTab(at + 1);
        }

        // ---- The run end's tab row (PLAYTEST_2026-12-17 T13) --------------------------------------

        // The pages with content as chips above the title's right end, the open one lit; LB / RB, Q / E
        // or a click switches, View / I and the page button still turn to the next one.
        private RectTransform _summaryTabRow;
        private readonly List<MenuKit.Chip> _summaryTabs = new List<MenuKit.Chip>();
        private Text _summaryTabKeys;
        private const float SummaryTabTop = 112f;

        private void BuildSummaryTabRow()
        {
            _summaryTabRow = MenuKit.AddGroup(_panel, "SummaryTabs");

            foreach (var unused in _summaryPages)
            {
                _summaryTabs.Add(new MenuKit.Chip(_summaryTabRow, _font, 18));
            }

            _summaryTabKeys = Text(_summaryTabRow, 18, FontStyle.Normal, TextAnchor.MiddleRight, MenuKit.Ink, 0f, SummaryTabTop, 200f, 32f);
            _summaryTabRow.gameObject.SetActive(false);
        }

        // LB / RB: one tab left or right, wrapping.
        public void StepSummaryTab(int direction)
        {
            if (!IsVisible || _shownPages.Count < 2)
            {
                return;
            }

            ShowSummaryTab(_shownPages.FindIndex(page => page.Root.gameObject.activeSelf) + direction);
        }

        // Opens the shown page at `index` (wrapping); a page other than "New this run" starts it at its first entries.
        public void ShowSummaryTab(int index)
        {
            if (_shownPages.Count == 0)
            {
                return;
            }

            var next = _shownPages[((index % _shownPages.Count) + _shownPages.Count) % _shownPages.Count];
            _newsFirst = 0;
            DrawNewsPage();

            foreach (var page in _summaryPages)
            {
                page.Root.gameObject.SetActive(page == next);
            }

            DrawSummaryTabs();
        }

        private void DrawSummaryTabs()
        {
            var shown = _shownPages.Count > 1;
            _summaryTabRow.gameObject.SetActive(shown);

            if (!shown)
            {
                return;
            }

            // Measured first, then laid out right-aligned to the content's right edge.
            var width = 0f;

            for (var index = 0; index < _summaryTabs.Count; index++)
            {
                if (index >= _shownPages.Count)
                {
                    _summaryTabs[index].Hide();
                    continue;
                }

                var page = _shownPages[index];
                width += _summaryTabs[index].Show(LocalizationService.Resolve(page.Name, page.NameDe), MenuKit.Secondary, 0f, SummaryTabTop) + 10f;
            }

            var left = Side + ContentWidth - width + 10f;
            _summaryTabKeys.text = CardScreenGlyphs.Key(Heartforge.Input.HeartforgeInputReader.FindPrimary(), "UI", "Previous", "LB", "Q") + " / "
                + CardScreenGlyphs.Key(Heartforge.Input.HeartforgeInputReader.FindPrimary(), "UI", "Next", "RB", "E");
            MenuKit.Place(_summaryTabKeys.rectTransform, left - 214f, SummaryTabTop, 200f, 32f);

            for (var index = 0; index < _shownPages.Count && index < _summaryTabs.Count; index++)
            {
                var page = _shownPages[index];
                left = _summaryTabs[index].Show(LocalizationService.Resolve(page.Name, page.NameDe),
                    page.Root.gameObject.activeSelf ? MenuKit.Accent : MenuKit.Secondary, left, SummaryTabTop) + 10f;
            }
        }

        // The page button is 340 wide: the German pad label "SELECT  Schadensverteilung" ran over 300 (2026-12-07).
        private void AddSummaryPage(RectTransform root, string name, string nameDe, System.Func<Summary, bool> hasContent, System.Action<Summary> fill)
        {
            _summaryPages.Add(new SummaryPage
            {
                Root = root, Name = name, NameDe = nameDe, HasContent = hasContent, Fill = fill, Next = new Button(this, root, 700f, FooterTop, 340f),
            });
        }

        // Fills every page; each shown page's button names the next one (no button when only the summary has content).
        private void ShowSummaryPages(Summary summary, string pageKey)
        {
            _shownPages.Clear();

            foreach (var page in _summaryPages)
            {
                page.Fill?.Invoke(summary);

                if (!string.IsNullOrEmpty(pageKey) && (page.HasContent == null || page.HasContent(summary)))
                {
                    _shownPages.Add(page);
                }
            }

            _pageKey = pageKey;

            foreach (var page in _summaryPages)
            {
                ShowNextButton(page);
            }

            DrawSummaryTabs();
        }

        // The button names the next page - or, on "New this run" with entries still to come, its next page.
        private void ShowNextButton(SummaryPage page)
        {
            var at = _shownPages.IndexOf(page);
            var next = at >= 0 && _shownPages.Count > 1 ? _shownPages[(at + 1) % _shownPages.Count] : null;

            if (at >= 0 && page.Root == _newsPage && _newsFirst + NewsPerPage < _newsEntries.Count)
            {
                page.Next.Show(_pageKey + "  " + LocalizationService.Resolve("More", "Mehr"), false);
            }
            else if (next != null)
            {
                page.Next.Show(_pageKey + "  " + LocalizationService.Resolve(next.Name, next.NameDe), false);
            }
            else
            {
                page.Next.SetVisible(false);
            }
        }

        private void BuildDamagePage()
        {
            _damagePage = MenuKit.AddGroup(_panel, "DamageSplit");
            _damageTitle = Text(_damagePage, 42, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, Side, 102f, 1400f, 64f);
            _damageSubtitle = Text(_damagePage, 22, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 168f, 1400f, 36f);
            _damageWeaponsLabel = Text(_damagePage, 17, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, DamageRowsTop - 34f, 600f, 26f);
            _damageTowersLabel = Text(_damagePage, 17, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, Side + DamageColumnWidth + 70f, DamageRowsTop - 34f, 600f, 26f);
            _damageEmpty = Text(_damagePage, 20, FontStyle.Italic, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, DamageRowsTop + 10f, 1400f, 40f);
            // The type legend (R2.9), above the footer's page button and below the co-op shared rows (590 + 5 × 46).
            _damageFooter = Text(_damagePage, 19, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, FooterTop - 44f, 1400f, 36f);

            for (var index = 0; index < DamageRowsPerColumn * 2; index++)
            {
                var column = index / DamageRowsPerColumn;
                var row = index % DamageRowsPerColumn;
                _damageRows.Add(new DamageRow(this, _damagePage, Side + column * (DamageColumnWidth + 70f), DamageRowsTop + row * DamageRowHeight));
            }

            for (var seat = 0; seat < SeatColumns; seat++)
            {
                var left = Side + seat * (CoopColumnWidth + CoopColumnGap);
                _seatDamageLabels[seat] = Text(_damagePage, 19, FontStyle.Bold, TextAnchor.MiddleLeft,
                    Heartforge.Gameplay.Coop.CoopSession.Colours[seat], left, DamageRowsTop - 36f, CoopColumnWidth, 28f);

                for (var row = 0; row < RunDamageLedger.SlotCount; row++)
                {
                    _coopDamageRows.Add(new DamageRow(this, _damagePage, left, DamageRowsTop + row * CoopRowHeight, true));
                }
            }

            _sharedDamageLabel = Text(_damagePage, 17, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, SharedRowsTop - 34f, 1000f, 26f);

            for (var index = 0; index < SharedRowsPerColumn * SeatColumns; index++)
            {
                _sharedDamageRows.Add(new DamageRow(this, _damagePage, Side + index / SharedRowsPerColumn * (CoopColumnWidth + CoopColumnGap),
                    SharedRowsTop + index % SharedRowsPerColumn * CoopRowHeight, true));
            }

            _damagePage.gameObject.SetActive(false);
        }

        private void ShowDamage(Summary summary)
        {
            _damagePage.gameObject.SetActive(false);
            _damageTitle.text = LocalizationService.Resolve("DAMAGE SPLIT", "SCHADENSVERTEILUNG");
            var total = 0f;
            var largest = 0f;

            foreach (var line in summary.Damage)
            {
                total += line.Amount;
                largest = Mathf.Max(largest, line.Amount);
            }

            _damageSubtitle.text = LocalizationService.Resolve("Everything this run dealt: ", "Alles, was dieser Run ausgeteilt hat: ") + FormatDamage(total);
            _damageWeaponsLabel.text = LocalizationService.Resolve("WEAPONS", "WAFFEN");
            _damageTowersLabel.text = LocalizationService.Resolve("TOWERS", "TÜRME");
            _damageEmpty.text = summary.Damage.Count == 0 ? LocalizationService.Resolve("No damage dealt.", "Kein Schaden ausgeteilt.") : string.Empty;
            _damageFooter.text = summary.Damage.Count > 0 ? DamageLegend() : string.Empty;
            var weaponRow = 0;
            var towerRow = DamageRowsPerColumn;

            for (var index = 0; index < _damageRows.Count; index++)
            {
                _damageRows[index].Hide();
            }

            for (var index = 0; index < _coopDamageRows.Count; index++)
            {
                _coopDamageRows[index].Hide();
            }

            for (var index = 0; index < _sharedDamageRows.Count; index++)
            {
                _sharedDamageRows[index].Hide();
            }

            for (var seat = 0; seat < SeatColumns; seat++)
            {
                _seatDamageLabels[seat].text = string.Empty;
            }

            _sharedDamageLabel.text = string.Empty;

            if (summary.DamagePlayers > 1)
            {
                ShowCoopDamage(summary, total, largest);
                return;
            }

            foreach (var line in summary.Damage)
            {
                var slot = line.IsTower ? towerRow++ : weaponRow++;

                if ((line.IsTower && slot >= _damageRows.Count) || (!line.IsTower && slot >= DamageRowsPerColumn))
                {
                    continue;
                }

                _damageRows[slot].Show(line.Label, line.Amount, total > 0f ? line.Amount / total : 0f, largest > 0f ? line.Amount / largest : 0f,
                    line.IsTower ? MenuKit.Info : MenuKit.Accent, line.Parts);
            }
        }

        // T13, local co-op: one column per player (its slots, in its seat colour), the shared lines below.
        private void ShowCoopDamage(Summary summary, float total, float largest)
        {
            _damageWeaponsLabel.text = string.Empty;
            _damageTowersLabel.text = string.Empty;
            var seatRows = new int[SeatColumns];
            var seatTotals = new float[SeatColumns];
            var sharedRow = 0;

            foreach (var line in summary.Damage)
            {
                var share = total > 0f ? line.Amount / total : 0f;
                var relative = largest > 0f ? line.Amount / largest : 0f;

                if (line.Seat >= 0 && line.Seat < SeatColumns)
                {
                    seatTotals[line.Seat] += line.Amount;
                    var row = seatRows[line.Seat]++;

                    if (row < RunDamageLedger.SlotCount)
                    {
                        _coopDamageRows[line.Seat * RunDamageLedger.SlotCount + row].Show(line.Label, line.Amount, share, relative,
                            Heartforge.Gameplay.Coop.CoopSession.Colours[line.Seat], line.Parts);
                    }

                    continue;
                }

                if (sharedRow < _sharedDamageRows.Count)
                {
                    _sharedDamageRows[sharedRow].Show(line.Label, line.Amount, share, relative, line.IsTower ? MenuKit.Info : MenuKit.Accent, line.Parts);
                }

                sharedRow++;
            }

            for (var seat = 0; seat < Mathf.Min(summary.DamagePlayers, SeatColumns); seat++)
            {
                _seatDamageLabels[seat].text = "P" + (seat + 1) + "  ·  " + FormatDamage(seatTotals[seat])
                    + "  <color=#8FA0B8>" + Mathf.RoundToInt(total > 0f ? 100f * seatTotals[seat] / total : 0f) + "%</color>";
            }

            _sharedDamageLabel.text = sharedRow > 0
                ? LocalizationService.Resolve("SHARED  ·  TOWERS, CORE, DRONES, CARDS", "GEMEINSAM  ·  TÜRME, KERN, DROHNEN, KARTEN")
                : string.Empty;
        }

        // RunDamageLedger.Part order. Hit is MenuKit.Dim, crit the crit spark (CombatVfxSpawner), Burn the burn tick, Poison
        // and Bleed their bursts, Shock the arc (CombatShockArcRuntime).
        private static readonly Color[] DamagePartColours =
        {
            MenuKit.Dim, new Color(1f, 0.82f, 0.25f, 1f), new Color(1f, 0.55f, 0.2f, 1f), new Color(0.85f, 0.95f, 0.3f, 1f),
            new Color(0.86f, 0.12f, 0.24f, 1f), new Color(0.82f, 0.9f, 1f, 1f),
        };

        private static string DamageLegend()
        {
            var names = new[]
            {
                LocalizationService.Resolve("Hit", "Treffer"), LocalizationService.Resolve("Crit", "Krit"), LocalizationService.Resolve("Burn", "Brand"),
                LocalizationService.Resolve("Poison", "Gift"), LocalizationService.Resolve("Bleed", "Blutung"), LocalizationService.Resolve("Shock", "Schock"),
            };
            var builder = new System.Text.StringBuilder();

            for (var part = 0; part < names.Length; part++)
            {
                builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(DamagePartColours[part])).Append(">■</color> ").Append(names[part]).Append("     ");
            }

            return builder.ToString().TrimEnd();
        }

        private static string FormatDamage(float amount)
        {
            return amount >= 10000f ? (amount / 1000f).ToString("0.0") + "k" : Mathf.RoundToInt(amount).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        private sealed class DamageRow
        {
            private readonly float _labelWidth = 300f;
            private readonly float _barWidth = 260f;
            private readonly Text _label;
            private readonly Image _track;
            private readonly Image _fill;
            private readonly Image[] _parts = new Image[RunDamageLedger.PartCount];
            private readonly Text _value;
            private readonly float _left;
            private readonly float _top;

            // narrow: the co-op columns (T13) - a shorter label that shrinks to fit, a shorter bar.
            public DamageRow(RunOverlayView view, RectTransform parent, float left, float top, bool narrow = false)
            {
                _left = left;
                _top = top;

                if (narrow)
                {
                    _labelWidth = 220f;
                    _barWidth = 100f;
                }

                _label = view.Text(parent, 19, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, left, top, _labelWidth, 40f);

                if (narrow)
                {
                    _label.horizontalOverflow = HorizontalWrapMode.Wrap;
                    _label.verticalOverflow = VerticalWrapMode.Truncate;
                    _label.resizeTextForBestFit = true;
                    _label.resizeTextMinSize = 12;
                    _label.resizeTextMaxSize = 19;
                }

                _track = MenuKit.AddImage(parent, CardFaceSprites.Plate, MenuKit.WellColor);
                MenuKit.Place(_track.rectTransform, left + _labelWidth + 10f, top + 12f, _barWidth, 16f);
                _fill = MenuKit.AddImage(parent, CardFaceSprites.Plate, MenuKit.Accent);

                for (var part = 0; part < _parts.Length; part++)
                {
                    _parts[part] = MenuKit.AddImage(parent, null, DamagePartColours[part]);
                }

                _value = view.Text(parent, 18, FontStyle.Normal, TextAnchor.MiddleRight, MenuKit.Secondary, left + _labelWidth + _barWidth + 20f, top, 110f, 40f);
            }

            public void Show(string label, float amount, float share, float relative, Color tone, float[] parts)
            {
                _label.gameObject.SetActive(true);
                _track.gameObject.SetActive(true);
                _fill.gameObject.SetActive(true);
                _value.gameObject.SetActive(true);
                _label.text = label;
                _fill.color = tone;
                var fillWidth = Mathf.Max(4f, _barWidth * Mathf.Clamp01(relative));
                MenuKit.Place(_fill.rectTransform, _left + _labelWidth + 10f, _top + 12f, fillWidth, 16f);
                ShowParts(parts, amount, fillWidth);
                _value.text = FormatDamage(amount) + "  <color=#8FA0B8>" + Mathf.RoundToInt(share * 100f) + "%</color>";
            }

            // R2.9: a thin bar under the fill, as long as it, cut into the damage types in their share.
            private void ShowParts(float[] parts, float amount, float fillWidth)
            {
                var x = _left + _labelWidth + 10f;

                for (var part = 0; part < _parts.Length; part++)
                {
                    var width = parts != null && part < parts.Length && amount > 0f ? fillWidth * parts[part] / amount : 0f;
                    _parts[part].gameObject.SetActive(width >= 0.5f);
                    MenuKit.Place(_parts[part].rectTransform, x, _top + 31f, width, 5f);
                    x += width;
                }
            }

            public void Hide()
            {
                foreach (var part in _parts)
                {
                    part.gameObject.SetActive(false);
                }

                _label.gameObject.SetActive(false);
                _track.gameObject.SetActive(false);
                _fill.gameObject.SetActive(false);
                _value.gameObject.SetActive(false);
            }
        }

        // pageKey: the View / I glyph; each page's button adds the next page's name to it.
        public void ShowSummary(Summary summary, string button, string secondary = null, string pageKey = null)
        {
            Open(page: _summaryPage);
            ShowSummaryPages(summary, pageKey);
            _footerNote.text = summary.Note ?? string.Empty;
            _summarySecondary.SetVisible(!string.IsNullOrEmpty(secondary));

            if (!string.IsNullOrEmpty(secondary))
            {
                _summarySecondary.Show(secondary, false);
            }
            _summaryTitle.text = summary.Title;
            _summaryTitle.color = summary.TitleColor;
            _summarySubtitle.text = summary.Subtitle;

            for (var index = 0; index < _tiles.Length; index++)
            {
                _tiles[index].Show(index < summary.Tiles.Count ? summary.Tiles[index] : (string.Empty, string.Empty));
            }

            _loadoutLabel.text = LocalizationService.Resolve("LOADOUT", "AUSRÜSTUNG");

            for (var index = 0; index < _loadout.Length; index++)
            {
                _loadout[index].Show(index < summary.Loadout.Count ? summary.Loadout[index] : default);
            }

            _earningsLabel.text = LocalizationService.Resolve("KEPT FROM THIS RUN", "AUS DIESEM RUN BEHALTEN");
            var left = Side;

            for (var index = 0; index < _earnings.Length; index++)
            {
                if (index < summary.Earnings.Count)
                {
                    left = _earnings[index].Show(summary.Earnings[index].Label, summary.Earnings[index].Tone, left, 556f) + 14f;
                }
                else
                {
                    _earnings[index].Hide();
                }
            }

            ShowNews(summary.News);
            _xpGroup.gameObject.SetActive(summary.ShowXp);
            _xpSummary = summary.ShowXp ? summary : null;
            _nextGoal.text = summary.NextGoal ?? string.Empty;

            if (_xpSummary != null)
            {
                _xpShownLevel = summary.XpStartLevel;
                _xpFlashAt = -10f;
                _xpTime = summary.XpLevelsGained >= XpJumpLevels ? XpFillSeconds : 0f;
                DrawXp();
            }

            _bestRow.gameObject.SetActive(!string.IsNullOrEmpty(summary.Best));
            _bestLabel.text = LocalizationService.Resolve("Best run", "Bester Run");
            _bestValue.text = summary.Best ?? string.Empty;
            _totals.text = summary.Totals ?? string.Empty;
            _quote.text = string.IsNullOrEmpty(summary.Quote) ? string.Empty
                : "“" + summary.Quote + "”   <size=17><color=#8FA0B8>- " + LocalizationService.Resolve("the Core", "der Kern") + "</color></size>";
            _summaryButton.Show(button, true);
        }

        // One row of chips; what does not fit ends in "+N more".
        private void ShowNews(IReadOnlyList<(string Label, Color Tone)> news)
        {
            _newsLabel.text = news.Count > 0 ? LocalizationService.Resolve("NEW THIS RUN", "NEU IN DIESEM RUN") : string.Empty;
            _newsMore.Hide();
            var left = Side;
            var right = Side + ContentWidth;
            var shown = 0;

            for (var index = 0; index < _news.Length; index++)
            {
                _news[index].Hide();
            }

            for (; shown < news.Count && shown < _news.Length; shown++)
            {
                var edge = _news[shown].Show(news[shown].Label, news[shown].Tone, left, NewsTop);
                var roomNeeded = shown < news.Count - 1 ? NewsMoreWidth : 0f;

                if (edge > right - roomNeeded)
                {
                    _news[shown].Hide();
                    break;
                }

                left = edge + 12f;
            }

            if (shown < news.Count)
            {
                _newsMore.Show("+" + (news.Count - shown) + LocalizationService.Resolve(" more", " weitere"), MenuKit.Secondary, left, NewsTop);
            }
        }

        // ---- "New this run" page (C6, PLAYTEST_2026-12-09) -----------------------------------------

        // Every entry the summary's one row cuts at "+N more", two columns at a time.
        private const int NewsRowsPerColumn = 11;
        private const int NewsPerPage = NewsRowsPerColumn * 2;
        private RectTransform _newsPage;
        private Text _newsPageTitle;
        private Text _newsPageSubtitle;
        private readonly List<Text> _newsRows = new List<Text>();
        private IReadOnlyList<(string Label, Color Tone)> _newsEntries = new List<(string, Color)>();
        private int _newsFirst;
        private string _pageKey;

        private RectTransform BuildNewsPage()
        {
            _newsPage = MenuKit.AddGroup(_panel, "NewThisRun");
            _newsPageTitle = Text(_newsPage, 42, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, Side, 102f, 1400f, 64f);
            _newsPageSubtitle = Text(_newsPage, 22, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 168f, 1400f, 36f);

            for (var index = 0; index < NewsPerPage; index++)
            {
                var column = index / NewsRowsPerColumn;
                var row = index % NewsRowsPerColumn;
                _newsRows.Add(Text(_newsPage, 20, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink,
                    Side + column * (DamageColumnWidth + 70f), DamageRowsTop + row * DamageRowHeight, DamageColumnWidth, 40f));
            }

            _newsPage.gameObject.SetActive(false);
            return _newsPage;
        }

        private void FillNewsPage(Summary summary)
        {
            _newsEntries = summary.News;
            _newsFirst = 0;
            DrawNewsPage();
        }

        // The "+N more" chip's click.
        public void ShowNewsPage()
        {
            if (_newsPage == null || _newsEntries.Count == 0)
            {
                return;
            }

            ShowSummaryTab(_shownPages.FindIndex(page => page.Root == _newsPage));
        }

        private void DrawNewsPage()
        {
            var pages = Mathf.Max(1, Mathf.CeilToInt(_newsEntries.Count / (float)NewsPerPage));
            _newsPageTitle.text = LocalizationService.Resolve("NEW THIS RUN", "NEU IN DIESEM RUN");
            _newsPageSubtitle.text = _newsEntries.Count + LocalizationService.Resolve(" unlocked or completed", " freigeschaltet oder abgeschlossen")
                + (pages > 1 ? "  ·  " + LocalizationService.Resolve("page ", "Seite ") + (_newsFirst / NewsPerPage + 1) + "/" + pages : string.Empty);

            for (var index = 0; index < _newsRows.Count; index++)
            {
                var entry = _newsFirst + index;
                _newsRows[index].gameObject.SetActive(entry < _newsEntries.Count);

                if (entry < _newsEntries.Count)
                {
                    _newsRows[index].text = "•  " + _newsEntries[entry].Label;
                    _newsRows[index].color = _newsEntries[entry].Tone;
                }
            }

            var newsPage = _summaryPages.Find(page => page.Root == _newsPage);

            if (newsPage != null)
            {
                ShowNextButton(newsPage);
            }
        }

        public bool IsXpAnimating => _xpSummary != null && _xpTime >= 0f && _xpTime < XpFillSeconds;

        // Confirm during the fill shows the end at once; the next Confirm leaves.
        public void FinishXp()
        {
            _xpTime = Mathf.Max(_xpTime, XpFillSeconds);
            DrawXp();
        }

        // Unscaled: the summary holds the game at timeScale 0.
        public void TickXp(float unscaledDelta)
        {
            if (_xpSummary == null || _xpTime < 0f || _xpTime > XpFillSeconds + XpFlashSeconds)
            {
                return;
            }

            _xpTime += unscaledDelta;
            DrawXp();
        }

        private void DrawXp()
        {
            var summary = _xpSummary;
            var t = Mathf.Clamp01(_xpTime / XpFillSeconds);
            var eased = 1f - (1f - t) * (1f - t);
            var travelled = summary.XpStartProgress + (summary.XpLevelsGained + summary.XpEndProgress - summary.XpStartProgress) * eased;
            var levelOffset = t >= 1f ? summary.XpLevelsGained : Mathf.Clamp(Mathf.FloorToInt(travelled), 0, summary.XpLevelsGained);
            var fill = t >= 1f ? summary.XpEndProgress : travelled - levelOffset;
            var level = summary.XpStartLevel + levelOffset;

            if (level != _xpShownLevel)
            {
                _xpShownLevel = level;
                _xpFlashAt = _xpTime;
            }

            var flash = Mathf.Clamp01(1f - (_xpTime - _xpFlashAt) / XpFlashSeconds);
            _xpLevel.text = summary.XpPrefix + " " + level;
            _xpLevel.color = Color.Lerp(MenuKit.Ink, MenuKit.Accent, flash);
            _xpFill.color = Color.Lerp(MenuKit.Accent, Color.white, flash);
            _xpDetail.text = t >= 1f ? summary.XpDetail : string.Empty;
            _xpFill.rectTransform.sizeDelta = new Vector2((XpWidth - 10f) * Mathf.Clamp01(fill), 20f);
        }

        // ---- Pointer -----------------------------------------------------------------------------

        public Hit HitTest(Vector2 pointer, out int index)
        {
            index = -1;

            if (!IsVisible)
            {
                return Hit.None;
            }

            if (_dialogOpen)
            {
                return _dialogPrimary.Contains(pointer) ? Hit.Primary : _dialogSecondary.Contains(pointer) ? Hit.Secondary
                    : _dialogTertiary.Contains(pointer) ? Hit.Tertiary : Hit.None;
            }

            for (var tab = 0; _summaryTabRow.gameObject.activeSelf && tab < _shownPages.Count && tab < _summaryTabs.Count; tab++)
            {
                if (_summaryTabs[tab].Contains(pointer))
                {
                    index = tab;
                    return Hit.Tab;
                }
            }

            foreach (var page in _summaryPages)
            {
                if (!page.Root.gameObject.activeSelf)
                {
                    continue;
                }

                return page.Next.Contains(pointer) ? Hit.NextPage
                    : page.Root != _summaryPage ? Hit.None
                    : _summaryButton.Contains(pointer) ? Hit.Primary
                    : _summarySecondary.Contains(pointer) ? Hit.Secondary
                    : _newsMore.Contains(pointer) ? Hit.News
                    : Hit.None;
            }

            if (_primary.Contains(pointer))
            {
                return Hit.Primary;
            }

            if (_secondary.Contains(pointer))
            {
                return Hit.Secondary;
            }

            for (var tab = 0; tab < _tabs.Length; tab++)
            {
                if (_tabs[tab].Contains(pointer))
                {
                    index = tab;
                    return Hit.Tab;
                }
            }

            for (var perk = 0; perk < _perkCount && perk < _perks.Count; perk++)
            {
                if (_perks[perk].Contains(pointer))
                {
                    index = perk;
                    return Hit.Perk;
                }
            }

            return Hit.None;
        }

        public void Hover(Vector2 pointer)
        {
            _primary.Hover(pointer);
            _secondary.Hover(pointer);
            _dialogPrimary.Hover(pointer);
            _dialogSecondary.Hover(pointer);
            _dialogTertiary.Hover(pointer);
            _summaryButton.Hover(pointer);
            _summarySecondary.Hover(pointer);

            foreach (var page in _summaryPages)
            {
                page.Next.Hover(pointer);
            }
        }

        private void Open(RectTransform page)
        {
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _panel.gameObject.SetActive(true);
            _pausePage.gameObject.SetActive(page == _pausePage);

            foreach (var summaryPage in _summaryPages)
            {
                summaryPage.Root.gameObject.SetActive(summaryPage.Root == page);
            }

            _summaryTabRow.gameObject.SetActive(false);
            CloseDialog();
            UIManager.NotifyPanelChanged(_managed);
        }

        private void ShowPerkCells(int count)
        {
            for (var index = count; index < _perks.Count; index++)
            {
                _perks[index].Hide();
            }

            _perkCount = count;
        }

        private void ShowCards(int count)
        {
            for (var index = count; index < _cards.Count; index++)
            {
                _cards[index].Hide();
            }
        }

        private void ShowDetailRows(IReadOnlyList<CardEffectLine> lines)
        {
            for (var index = 0; index < _detailRows.Length; index++)
            {
                if (lines == null || index >= lines.Count)
                {
                    _detailRows[index].Hide();
                    continue;
                }

                var line = lines[index];
                var tone = line.Polarity == CardEffectPolarity.Cost ? MenuKit.Worse : line.Polarity == CardEffectPolarity.Gain ? MenuKit.Better : MenuKit.Ink;
                _detailRows[index].Show(CardStatIconAtlas.Resolve(line.Stat), line.Label, line.Value, null, true, Side + 32f, DetailTop + 110f + index * 29f, 700f, tone);
            }
        }

        private RectTransform Frame(string name, Vector2 size, float scale)
        {
            var image = MenuKit.AddImage(_root, MenuKit.RouteFrame, MenuKit.RouteFrameTint);
            image.name = name;
            image.type = MenuKit.RouteFrame != null ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = scale;

            if (MenuKit.RouteFrame == null)
            {
                image.color = MenuKit.PlateColor;
            }

            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
            return rect;
        }

        private Text Text(RectTransform parent, int size, FontStyle style, TextAnchor anchor, Color color, float left, float top, float width, float height)
        {
            return MenuKit.AddText(parent, _font, size, style, anchor, color, left, top, width, height);
        }

        // ---- Parts -------------------------------------------------------------------------------

        private sealed class Button
        {
            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Text _label;
            private bool _focused;

            public Button(RunOverlayView view, RectTransform parent, float left, float top, float width)
            {
                _outline = MenuKit.AddWell(parent, left, top, width, 56f, out _plate);
                _label = view.Text(parent, 22, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, left, top, width, 56f);
            }

            public void Show(string label, bool focused)
            {
                _focused = focused;
                _label.text = label;
                _label.color = focused ? MenuKit.Accent : MenuKit.Ink;
                _outline.color = focused ? MenuKit.Accent : MenuKit.EdgeColor;
                SetVisible(!string.IsNullOrEmpty(label));
            }

            public void SetVisible(bool visible)
            {
                _plate.gameObject.SetActive(visible);
                _outline.gameObject.SetActive(visible);
                _label.gameObject.SetActive(visible);
            }

            public void Hover(Vector2 pointer)
            {
                if (_plate.gameObject.activeInHierarchy)
                {
                    _outline.color = _focused || Contains(pointer) ? MenuKit.Accent : MenuKit.EdgeColor;
                }
            }

            public bool Contains(Vector2 pointer) => MenuKit.Contains(_plate.rectTransform, pointer);
        }

        private sealed class PerkCell
        {
            private readonly RectTransform _root;
            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Image[] _icons = new Image[2];
            private readonly MenuKit.Chip _relic;
            private readonly Text _name;

            public PerkCell(RunOverlayView view, RectTransform parent)
            {
                _root = MenuKit.AddGroup(parent, "Perk");
                _outline = MenuKit.AddWell(_root, 0f, 0f, 10f, 10f, out _plate);

                for (var index = 0; index < _icons.Length; index++)
                {
                    _icons[index] = MenuKit.AddImage(_root, null, Color.white);
                    _icons[index].preserveAspect = true;
                }

                _relic = new MenuKit.Chip(_root, view._font, 13);
                _name = view.Text(_root, 20, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, 0f, 0f, 10f, 10f);
            }

            public void Show(PerkEntry perk, bool selected, float x, float y, float width, float height)
            {
                _root.gameObject.SetActive(true);
                MenuKit.Place(_plate.rectTransform, x, y, width, height);
                MenuKit.Place(_outline.rectTransform, x, y, width, height);
                // Relics keep a faint amber edge; gold at full strength is the selection.
                _outline.color = selected ? MenuKit.Accent : perk.IsRelic ? MenuKit.WithAlpha(RelicTone, 0.38f) : MenuKit.EdgeColor;
                var iconSize = Mathf.Min(30f, height - 12f);
                var shown = 0;

                for (var index = 0; index < _icons.Length; index++)
                {
                    var sprite = perk.Icons != null && index < perk.Icons.Count ? perk.Icons[index] : null;
                    _icons[index].gameObject.SetActive(sprite != null && !perk.IsRelic);

                    if (sprite != null && !perk.IsRelic)
                    {
                        _icons[index].sprite = sprite;
                        MenuKit.Place(_icons[index].rectTransform, x + 18f + shown * (iconSize + 4f), y + (height - iconSize) * 0.5f, iconSize, iconSize);
                        shown++;
                    }
                }

                var textLeft = x + 18f + 2f * (iconSize + 4f) + 8f;

                // In the four-column grid the icon room shrinks below the chip's width (2026-12-05: the
                // chip covered the relic's first letter), so the name starts after the chip.
                if (perk.IsRelic)
                {
                    textLeft = Mathf.Max(textLeft, _relic.Show(LocalizationService.Resolve("RELIC", "RELIKT"), RelicTone, x + 16f, y + (height - 27f) * 0.5f) + 8f);
                }
                else
                {
                    _relic.Hide();
                }

                _name.text = perk.Name;
                _name.fontSize = height >= 56f ? 20 : 17;
                _name.color = selected ? MenuKit.Accent : MenuKit.Ink;
                MenuKit.Place(_name.rectTransform, textLeft, y, width - (textLeft - x) - 12f, height);
            }

            public void Hide()
            {
                _root.gameObject.SetActive(false);
            }

            public bool Contains(Vector2 pointer) => _root.gameObject.activeSelf && MenuKit.Contains(_plate.rectTransform, pointer);
        }

        private sealed class StatRow
        {
            private readonly Image _icon;
            private readonly Text _label;
            private readonly Text _value;
            private readonly MenuKit.Chip _bonus;

            public StatRow(RunOverlayView view, RectTransform parent)
            {
                _icon = MenuKit.AddImage(parent, null, Color.white);
                _icon.preserveAspect = true;
                _label = view.Text(parent, 16, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 0f, 0f, 10f, 10f);
                _value = view.Text(parent, 17, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Ink, 0f, 0f, 10f, 10f);
                _bonus = new MenuKit.Chip(parent, view._font, 13);
            }

            public void Show(Sprite icon, string label, string value, string bonus, bool isGain, float x, float y, float width, Color valueColor)
            {
                _icon.gameObject.SetActive(icon != null);

                if (icon != null)
                {
                    _icon.sprite = icon;
                    MenuKit.Place(_icon.rectTransform, x, y + 4f, 22f, 22f);
                }

                _label.gameObject.SetActive(true);
                _label.text = label;
                MenuKit.Place(_label.rectTransform, x + 30f, y, width * 0.55f, 30f);
                var right = x + width;

                if (!string.IsNullOrEmpty(bonus))
                {
                    _bonus.ShowRight(bonus, isGain ? MenuKit.Better : MenuKit.Worse, right, y + 1f);
                    right -= _bonus.Width + 8f;
                }
                else
                {
                    _bonus.Hide();
                }

                _value.gameObject.SetActive(true);
                _value.text = value;
                _value.color = valueColor;
                MenuKit.Place(_value.rectTransform, right - 120f, y, 120f, 30f);
            }

            public void Hide()
            {
                _icon.gameObject.SetActive(false);
                _label.gameObject.SetActive(false);
                _value.gameObject.SetActive(false);
                _bonus.Hide();
            }
        }

        private sealed class StatCard
        {
            private const int MaxRows = 8;

            private readonly RectTransform _root;
            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Image _icon;
            private readonly Text _title;
            private readonly Text _detail;
            private readonly Text _headline;
            private readonly Text _caption;
            private readonly StatRow[] _rows = new StatRow[MaxRows];

            public StatCard(RunOverlayView view, RectTransform parent)
            {
                _root = MenuKit.AddGroup(parent, "StatCard");
                _outline = MenuKit.AddWell(_root, 0f, 0f, 10f, 10f, out _plate);
                _icon = MenuKit.AddImage(_root, null, Color.white);
                _icon.preserveAspect = true;
                _title = view.Text(_root, 20, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, 0f, 0f, 10f, 10f);
                _detail = view.Text(_root, 14, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 0f, 0f, 10f, 10f);
                _headline = view.Text(_root, 26, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Ink, 0f, 0f, 10f, 10f);
                _caption = view.Text(_root, 12, FontStyle.Normal, TextAnchor.MiddleRight, MenuKit.Secondary, 0f, 0f, 10f, 10f);

                for (var index = 0; index < _rows.Length; index++)
                {
                    _rows[index] = new StatRow(view, _root);
                }
            }

            public void Show(IReadOnlyList<StatLine> lines, int start, int end, bool summary, string caption, float x, float y, float width, float height)
            {
                _root.gameObject.SetActive(true);
                MenuKit.Place(_plate.rectTransform, x, y, width, height);
                MenuKit.Place(_outline.rectTransform, x, y, width, height);
                var header = lines[start];
                var hasHeader = header.IsHeader;
                _icon.gameObject.SetActive(hasHeader && header.Icon != null);

                if (header.Icon != null)
                {
                    _icon.sprite = header.Icon;
                    MenuKit.Place(_icon.rectTransform, x + 14f, y + 12f, 46f, 46f);
                }

                var titleLeft = header.Icon != null ? x + 70f : x + 18f;
                _title.text = hasHeader ? (summary ? header.Label.ToUpperInvariant() : header.Label) : string.Empty;
                _title.fontSize = summary ? 17 : 20;
                _title.color = summary ? MenuKit.Secondary : MenuKit.Ink;
                MenuKit.Place(_title.rectTransform, titleLeft, y + 10f, width - (titleLeft - x) - 100f, 28f);
                _detail.text = hasHeader ? header.Detail : string.Empty;
                MenuKit.Place(_detail.rectTransform, titleLeft, y + 38f, width - (titleLeft - x) - 100f, 22f);
                _headline.text = hasHeader ? header.Headline : string.Empty;
                MenuKit.Place(_headline.rectTransform, x + width - 116f, y + 8f, 100f, 32f);
                _caption.text = hasHeader && !string.IsNullOrEmpty(header.Headline) ? caption : string.Empty;
                MenuKit.Place(_caption.rectTransform, x + width - 156f, y + 40f, 140f, 18f);

                var row = 0;
                var rowTop = y + (summary ? 52f : 72f);
                var rowHeight = summary ? 44f : 27f;

                for (var index = hasHeader ? start + 1 : start; index < end && row < MaxRows; index++, row++)
                {
                    var line = lines[index];
                    var icon = line.Stat.HasValue ? CardStatIconAtlas.Resolve(line.Stat.Value) : null;
                    var plain = string.IsNullOrEmpty(line.Bonus) && !line.Stat.HasValue && line.Shown == line.Text;
                    _rows[row].Show(icon, line.Label, line.Shown, line.Bonus, line.IsGain, x + 16f, rowTop + row * rowHeight, width - 32f, plain ? MenuKit.Secondary : MenuKit.Ink);
                }

                for (; row < MaxRows; row++)
                {
                    _rows[row].Hide();
                }
            }

            public void Hide()
            {
                _root.gameObject.SetActive(false);
            }
        }

        private sealed class Tile
        {
            private readonly Text _value;
            private readonly Text _label;

            public Tile(RunOverlayView view, RectTransform parent, float x, float y, float width)
            {
                MenuKit.AddWell(parent, x, y, width, 112f, out _);
                _value = view.Text(parent, 30, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, x + 24f, y + 18f, width - 40f, 42f);
                _label = view.Text(parent, 17, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, x + 24f, y + 66f, width - 40f, 26f);
            }

            public void Show((string Value, string Label) tile)
            {
                _value.text = tile.Value;
                _label.text = tile.Label;
            }
        }

        private sealed class LoadoutCell
        {
            private readonly RectTransform _root;
            private readonly Image _outline;
            private readonly Image _icon;
            private readonly Text _name;
            private readonly Text _tier;

            public LoadoutCell(RunOverlayView view, RectTransform parent, float x, float y)
            {
                _root = MenuKit.AddGroup(parent, "Loadout");
                _outline = MenuKit.AddWell(_root, x, y, 230f, 92f, out _);
                _icon = MenuKit.AddImage(_root, null, Color.white);
                _icon.preserveAspect = true;
                MenuKit.Place(_icon.rectTransform, x + 14f, y + 18f, 56f, 56f);
                _name = view.Text(_root, 19, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, x + 80f, y + 18f, 140f, 28f);

                // "Scatter Launcher" ran past the cell's edge at 19 (2026-12-05): long names shrink to fit.
                _name.horizontalOverflow = HorizontalWrapMode.Wrap;
                _name.verticalOverflow = VerticalWrapMode.Truncate;
                _name.resizeTextForBestFit = true;
                _name.resizeTextMinSize = 13;
                _name.resizeTextMaxSize = 19;
                _tier = view.Text(_root, 15, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, x + 80f, y + 48f, 140f, 24f);
            }

            public void Show((Sprite Icon, string Name, string Tier, Color Tone) cell)
            {
                _root.gameObject.SetActive(!string.IsNullOrEmpty(cell.Name));
                _icon.sprite = cell.Icon;
                _icon.enabled = cell.Icon != null;
                _name.text = cell.Name ?? string.Empty;
                _tier.text = cell.Tier ?? string.Empty;
                _tier.color = cell.Tone;
                _outline.color = cell.Tone;
            }
        }
    }
}
