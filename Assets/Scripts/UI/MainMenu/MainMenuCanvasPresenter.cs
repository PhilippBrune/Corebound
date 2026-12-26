using Heartforge.Input;
using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.MainMenu
{
    // MAIN_MENU_2026-10-26 P1-1: Continue first with the run it continues, New Run under it, the
    // other routes as a quiet column with live hints, one profile chip top right (◄ ► switches),
    // the in-game glyph bar along the bottom, and "Press Start" only on the attract screen. The
    // menu is built here in code - MainMenu.unity only carries this component and its references.
    public sealed class MainMenuCanvasPresenter : MonoBehaviour
    {
        private const float HeaderLeft = 92f;
        private const float HeaderTop = 42f;
        private const float LogoWidth = 620f;
        private const float LogoHeight = 220f;
        private const float PressStartTop = 300f;
        private const float ColumnTop = 292f;
        private const float LargeWidth = 720f;
        private const float QuietWidth = 440f;
        private const float ContinueHeight = 124f;
        private const float LargeHeight = 84f;
        private const float QuietHeight = 52f;
        private const float LargeGap = 16f;
        private const float TierGap = 30f;
        private const float QuietGap = 8f;
        private const float ChipTop = 52f;
        private const float ChipWidth = 440f;
        private const float ChipHeight = 76f;
        private const float GlyphBarBottom = 28f;
        private const float GlyphBarHeight = 56f;
        private const float GlyphBarWidth = 760f;
        private const float NotesButtonWidth = 210f;
        private static readonly Vector2 NotesPanelSize = new Vector2(1240f, 820f);

        // Room the column leaves above the glyph bar. A short canvas (21:9 at 3440 x 1440 gives
        // about 930 units of height) scales the column down instead of running it under the bar.
        private const float ColumnBottomReserve = GlyphBarBottom + GlyphBarHeight + 24f;

        private readonly List<MainMenuEntryView> _entryViews = new List<MainMenuEntryView>();
        private readonly List<Sprite> _continueIcons = new List<Sprite>();
        private readonly Dictionary<string, Sprite> _portraits = new Dictionary<string, Sprite>();

        [SerializeField] private MainMenuController _mainMenuController;
        [SerializeField] private IntroFlowData _introFlowData;
        [SerializeField] private ContinueStateData _continueStateData;
        [SerializeField] private MainMenuSkinData _skinData;
        [SerializeField] private UnityEngine.Object _inputReaderSource;
        [SerializeField] private MainMenuInputHandler _inputHandler;

        private MainMenuRouteTargetController _routeTargetController;

        private Canvas _canvas;
        private RectTransform _rootRect;
        private Image _logoImage;
        private Text _pressStartText;
        private RectTransform _column;
        private RectTransform _chipRect;
        private Image _chipOutline;
        private Image _chipPortrait;
        private Text _chipTitle;
        private Text _chipSub;
        private Text _chipArrows;
        private Text _versionText;
        private RectTransform _glyphBar;
        private Text _glyphText;
        private CanvasGroup _glyphGroup;
        private RectTransform _notesButton;
        private Image _notesButtonOutline;
        private Text _notesButtonLabel;
        private Text _notesUnreadDot;
        private RectTransform _notesPanel;
        private Text _notesTitle;
        private Text _notesBody;
        private Text _notesFooter;
        private RectTransform _notesFrame;
        private MenuKit.Chip _notesCloseChip;
        private Image _notesTrack;
        private Image _notesThumb;
        private float _notesWheelCarry;
        private int _notesOpenedFrame = -1;
        private bool _notesWereOpen;
        private RectTransform _crashPanel;
        private Text _crashBody;
        private Text _crashFooter;
        private readonly List<(RectTransform rect, Image outline, Text label)> _notesTabs = new List<(RectTransform, Image, Text)>();
        private int _notesTabOffset;
        private const float NotesTabLeft = 40f;
        private const float NotesTabTop = 112f;
        private const float NotesTabWidth = 240f;
        private const float NotesTabHeight = 58f;
        private const float NotesTabStep = 66f;
        private const int NotesVisibleTabs = 9;
        private const float NotesBodyLeft = NotesTabLeft + NotesTabWidth + 40f;
        private const float NotesBodyTop = 112f;
        private const float NotesThumbWidth = 6f;
        private const float NotesThumbMinHeight = 48f;
        private Font _font;
        private Sprite _backgroundSprite;
        private Sprite _logoSprite;
        private UIManagedPanel _managedPanel;

        // Hints read files (the run, the Progression counts, the card collection), so they are
        // read again only when something can have changed them: another profile, or a route
        // panel closing (a purchase, a delete, a finished settings change).
        private bool _hintsDirty = true;
        private int _hintsProfile = -1;
        private bool _wasRouteOpen;
        private int _routeClosedFrame = -1;
        private MainMenuRouteTargetController.ContinueSummary _continue;
        private string _newRunHint;
        private int _buyable;
        private string _recordsHint;
        private bool? _glyphsForGamepad;

        private IInputReader InputReader => _inputReaderSource as IInputReader;

        private MainMenuRouteTargetController RouteTarget
        {
            get
            {
                if (_routeTargetController == null)
                {
                    _routeTargetController = FindFirstObjectByType<MainMenuRouteTargetController>();
                }

                return _routeTargetController;
            }
        }

        private void Awake()
        {
            if (_mainMenuController == null)
            {
                enabled = false;
                return;
            }

            _font = UIFontResolver.Resolve();
            CreateRuntimeSprites();
            BuildCanvas();
            RegisterWithUIManager();
            RebuildEntries();
            Refresh();
        }

        // Start, not Awake: MainMenuController decides IsIntroVisible in its own Awake, and the order
        // of two Awakes is not fixed - read here first, the title looked hidden and the intro never
        // played (autopilot `hints`, 2026-11-22).
        private void Start()
        {
            if (_mainMenuController != null && MainMenuLogoIntro.ShouldPlay(_mainMenuController.IsIntroVisible))
            {
                _logoIntro = new MainMenuLogoIntro(_rootRect, _logoSprite, gameObject,
                    _skinData != null && _skinData.AudioCueData != null ? _skinData.AudioCueData.LogoIntroClip : null);
            }
        }

        private MainMenuLogoIntro _logoIntro;

        private void OnEnable()
        {
            if (_mainMenuController == null)
            {
                return;
            }

            _mainMenuController.StateChanged += Refresh;
            ReleaseNotes.Changed += RefreshReleaseNotes;
            CrashReporter.Changed += RefreshCrashNotice;
            Refresh();
        }

        private void OnDisable()
        {
            if (_mainMenuController == null)
            {
                return;
            }

            _mainMenuController.StateChanged -= Refresh;
            ReleaseNotes.Changed -= RefreshReleaseNotes;
            CrashReporter.Changed -= RefreshCrashNotice;
            ReleaseNotes.Close();
        }

        private void OnDestroy()
        {
            DestroyRuntimeSprites();
            UIManager.UnregisterPanel(_managedPanel);
        }

        private void BuildCanvas()
        {
            _canvas = gameObject.GetOrAdd<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            if (gameObject.GetComponent<CanvasScaler>() == null)
            {
                var scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            // The entries take hover and click through this raycaster and the scene's EventSystem.
            gameObject.GetOrAdd<GraphicRaycaster>();
            _rootRect = gameObject.GetOrAdd<RectTransform>();
            MenuKit.Stretch(_rootRect);

            var background = ProceduralUIBuilder.CreateImage("Background", _rootRect, _backgroundSprite, ResolveBackgroundTint(), Image.Type.Simple);
            MenuKit.Stretch(background.rectTransform);
            var shade = ProceduralUIBuilder.CreateImage("Shade", _rootRect, null, ResolveBackgroundShadeColor(), Image.Type.Simple);
            MenuKit.Stretch(shade.rectTransform);

            _logoImage = ProceduralUIBuilder.CreateImage("Logo", _rootRect, _logoSprite, Color.white, Image.Type.Simple);
            _logoImage.preserveAspect = true;
            MenuKit.Place(_logoImage.rectTransform, HeaderLeft, HeaderTop, LogoWidth, LogoHeight);

            _pressStartText = MenuKit.AddText(_rootRect, _font, 34, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Accent,
                HeaderLeft, PressStartTop, LogoWidth, 60f);

            _column = MenuKit.AddGroup(_rootRect, "MenuColumn");
            MenuKit.Place(_column, HeaderLeft, ColumnTop, LargeWidth, 10f);

            BuildProfileChip();
            BuildGlyphBar();
            BuildReleaseNotes();
            BuildCrashNotice();
        }

        // Playtest 2026-11-18 (Q7): "What's new" left of the profile chip, a dot while the newest
        // version is unread; the panel it opens lists every version (ReleaseNotes).
        private void BuildReleaseNotes()
        {
            _notesButton = MenuKit.AddGroup(_rootRect, "ReleaseNotesButton");
            _notesButton.anchorMin = new Vector2(1f, 1f);
            _notesButton.anchorMax = new Vector2(1f, 1f);
            _notesButton.pivot = new Vector2(1f, 1f);
            _notesButton.anchoredPosition = new Vector2(-HeaderLeft - ChipWidth - 16f, -ChipTop);
            _notesButton.sizeDelta = new Vector2(NotesButtonWidth, ChipHeight);
            var plate = MenuKit.AddImage(_notesButton, CardFaceSprites.Plate, MenuKit.PlateColor);
            MenuKit.Stretch(plate.rectTransform);
            _notesButtonOutline = MenuKit.AddImage(_notesButton, CardFaceSprites.Outline, MenuKit.EdgeColor);
            MenuKit.Stretch(_notesButtonOutline.rectTransform);
            _notesButtonLabel = MenuKit.AddText(_notesButton, _font, 21, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, 0f, 0f, NotesButtonWidth, ChipHeight);
            _notesUnreadDot = MenuKit.AddText(_notesButton, _font, 20, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Accent, NotesButtonWidth - 34f, 4f, 28f, 28f);
            _notesUnreadDot.text = "●";

            _notesPanel = MenuKit.AddGroup(_rootRect, "ReleaseNotes");
            MenuKit.Stretch(_notesPanel);
            var scrim = MenuKit.AddImage(_notesPanel, null, new Color(0.02f, 0.03f, 0.06f, 0.78f));
            MenuKit.Stretch(scrim.rectTransform);
            var frame = MenuKit.AddGroup(_notesPanel, "Frame");
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = Vector2.zero;
            frame.sizeDelta = NotesPanelSize;
            _notesFrame = frame;
            MenuKit.AddWell(frame, 0f, 0f, NotesPanelSize.x, NotesPanelSize.y, out _);
            _notesTitle = MenuKit.AddText(frame, _font, 40, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, 60f, 36f, NotesPanelSize.x - 120f, 56f);
            for (var index = 0; index < NotesVisibleTabs; index++)
            {
                var top = NotesTabTop + index * NotesTabStep;
                var tab = MenuKit.AddGroup(frame, "VersionTab");
                MenuKit.Place(tab, NotesTabLeft, top, NotesTabWidth, NotesTabHeight);
                var tabPlate = MenuKit.AddImage(tab, CardFaceSprites.Plate, MenuKit.PlateColor);
                MenuKit.Stretch(tabPlate.rectTransform);
                var tabOutline = MenuKit.AddImage(tab, CardFaceSprites.Outline, MenuKit.EdgeColor);
                MenuKit.Stretch(tabOutline.rectTransform);
                var tabLabel = MenuKit.AddText(tab, _font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, 18f, 0f, NotesTabWidth - 30f, NotesTabHeight);
                tabLabel.supportRichText = true;
                _notesTabs.Add((tab, tabOutline, tabLabel));
            }

            _notesBody = MenuKit.AddText(frame, _font, 21, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Ink, NotesBodyLeft, NotesBodyTop, NotesPanelSize.x - NotesBodyLeft - 60f, NotesPanelSize.y - 200f);

            // Playtest 2026-12-09 D-6: a thin scrollbar right of the body, and a Close chip for the mouse.
            _notesTrack = MenuKit.AddImage(frame, null, MenuKit.WithAlpha(MenuKit.EdgeColor, 0.5f));
            MenuKit.Place(_notesTrack.rectTransform, NotesPanelSize.x - 44f, NotesBodyTop, NotesThumbWidth, NotesPanelSize.y - 200f);
            _notesThumb = MenuKit.AddImage(frame, null, MenuKit.Secondary);
            _notesCloseChip = new MenuKit.Chip(frame, _font, 20);
            _notesBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _notesBody.verticalOverflow = VerticalWrapMode.Truncate;
            _notesBody.supportRichText = true;
            _notesFooter = MenuKit.AddText(frame, _font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 60f, NotesPanelSize.y - 72f, NotesPanelSize.x - 120f, 40f);
            RefreshReleaseNotes();
        }

        private void RefreshReleaseNotes()
        {
            if (_notesPanel == null)
            {
                return;
            }

            _notesButtonLabel.text = LocalizationService.Resolve("What's new", "Neu");
            _notesUnreadDot.gameObject.SetActive(ReleaseNotes.HasUnread);
            _notesPanel.gameObject.SetActive(ReleaseNotes.IsOpen);

            if (!ReleaseNotes.IsOpen)
            {
                return;
            }

            _notesPanel.SetAsLastSibling();
            _notesTitle.text = LocalizationService.Resolve("WHAT'S NEW IN HEARTFORGE", "NEU IN HEARTFORGE");
            var versions = ReleaseNotes.Versions;
            var rows = new List<string>();
            var selected = Mathf.Clamp(ReleaseNotes.Selected, 0, Mathf.Max(0, versions.Length - 1));
            _notesTabOffset = Mathf.Clamp(_notesTabOffset, Mathf.Max(0, selected - NotesVisibleTabs + 1), Mathf.Min(selected, Mathf.Max(0, versions.Length - NotesVisibleTabs)));

            for (var index = 0; index < _notesTabs.Count; index++)
            {
                var version = _notesTabOffset + index;
                var tab = _notesTabs[index];
                tab.rect.gameObject.SetActive(version < versions.Length);

                if (version < versions.Length)
                {
                    var isSelected = version == selected;
                    tab.outline.color = isSelected ? MenuKit.Accent : MenuKit.EdgeColor;
                    tab.label.color = isSelected ? MenuKit.Accent : MenuKit.Ink;
                    tab.label.text = "<b>" + versions[version].version + "</b>   <size=16><color=#8FA0B8>" + versions[version].date + "</color></size>";
                }
            }

            if (versions.Length > 0)
            {
                var version = versions[selected];
                var lines = LocalizationService.IsGerman && version.de != null && version.de.Length > 0 ? version.de : version.en;
                rows.Add("<size=28><b><color=#FFC759>" + version.version + "</color></b></size>   <color=#8FA0B8>" + version.date + "</color>");
                rows.Add(string.Empty);

                for (var line = 0; lines != null && line < lines.Length; line++)
                {
                    rows.Add("•  " + lines[line]);
                }
            }

            ReleaseNotes.MaxScroll = Mathf.Max(0, rows.Count - 6);
            var body = new System.Text.StringBuilder(2048);

            for (var index = Mathf.Min(ReleaseNotes.Scroll, ReleaseNotes.MaxScroll); index < rows.Count; index++)
            {
                body.Append(rows[index]).Append('\n');
            }

            _notesBody.text = versions.Length > 0
                ? body.ToString()
                : LocalizationService.Resolve("No release notes found.", "Keine Versionshinweise gefunden.");
            PlaceNotesThumb(rows.Count);
            _notesCloseChip.ShowRight("✕  " + LocalizationService.Resolve("Close", "Schließen"), MenuKit.Secondary, NotesPanelSize.x - 40f, 46f);
            var reader = InputReader;
            _notesFooter.text = CardScreenGlyphs.Join(
                CardScreenGlyphs.Paint("▲ ▼") + " " + LocalizationService.Resolve("Version", "Version"),
                CardScreenGlyphs.Paint("◄ ►") + " " + LocalizationService.Resolve("Scroll", "Blättern"),
                CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc") + " " + LocalizationService.Resolve("Close", "Schließen"));
        }

        // Roadmap 0.3: the last session died; say where its report is (CrashReporter).
        private void BuildCrashNotice()
        {
            var size = new Vector2(1100f, 440f);
            _crashPanel = MenuKit.AddGroup(_rootRect, "CrashNotice");
            MenuKit.Stretch(_crashPanel);
            var scrim = MenuKit.AddImage(_crashPanel, null, new Color(0.02f, 0.03f, 0.06f, 0.78f));
            MenuKit.Stretch(scrim.rectTransform);
            var frame = MenuKit.AddGroup(_crashPanel, "Frame");
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = Vector2.zero;
            frame.sizeDelta = size;
            MenuKit.AddWell(frame, 0f, 0f, size.x, size.y, out _);
            var title = MenuKit.AddText(frame, _font, 36, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, 60f, 36f, size.x - 120f, 56f);
            title.text = LocalizationService.Resolve("HEARTFORGE CLOSED UNEXPECTEDLY", "HEARTFORGE WURDE UNERWARTET BEENDET");
            _crashBody = MenuKit.AddText(frame, _font, 22, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Ink, 60f, 112f, size.x - 120f, size.y - 200f);
            _crashBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _crashFooter = MenuKit.AddText(frame, _font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 60f, size.y - 72f, size.x - 120f, 40f);
            _crashFooter.supportRichText = true;
            RefreshCrashNotice();
        }

        private void RefreshCrashNotice()
        {
            if (_crashPanel == null)
            {
                return;
            }

            _crashPanel.gameObject.SetActive(CrashReporter.NoticeOpen);

            if (!CrashReporter.NoticeOpen)
            {
                return;
            }

            _crashPanel.SetAsLastSibling();
            _crashBody.text = LocalizationService.Resolve(
                "Last time the game ended without quitting. A report with the game's log was saved here:\n\n",
                "Beim letzten Mal wurde das Spiel nicht normal beendet. Ein Bericht mit dem Spiel-Log liegt hier:\n\n")
                + CrashReporter.PendingReport
                + LocalizationService.Resolve(
                    "\n\nSend it to us on Discord or in the Steam discussions and we can look for the cause.",
                    "\n\nSchick ihn uns auf Discord oder in den Steam-Diskussionen, dann suchen wir die Ursache.");
            var reader = InputReader;
            _crashFooter.text = CardScreenGlyphs.Join(
                CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter") + " " + LocalizationService.Resolve("Open folder", "Ordner öffnen"),
                CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc") + " " + LocalizationService.Resolve("Close", "Schließen"));
        }

        // The thumb's length is the share of rows that stays in view at the end, its place the scroll.
        private void PlaceNotesThumb(int rowCount)
        {
            var scrolls = ReleaseNotes.MaxScroll > 0 && rowCount > 0;
            _notesTrack.gameObject.SetActive(scrolls);
            _notesThumb.gameObject.SetActive(scrolls);

            if (!scrolls)
            {
                return;
            }

            var track = NotesPanelSize.y - 200f;
            var height = Mathf.Max(NotesThumbMinHeight, track * (rowCount - ReleaseNotes.MaxScroll) / rowCount);
            var top = NotesBodyTop + (track - height) * Mathf.Min(ReleaseNotes.Scroll, ReleaseNotes.MaxScroll) / ReleaseNotes.MaxScroll;
            MenuKit.Place(_notesThumb.rectTransform, NotesPanelSize.x - 44f, top, NotesThumbWidth, height);
        }

        // Playtest 2026-12-09 D-6: a left click inside the frame picks a version tab (or the Close chip) and
        // never closes; outside the frame or a right click closes - not the click that opened it.
        private void HandleNotesPointer(bool blocked)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;

            if (ReleaseNotes.IsOpen)
            {
                if (!_notesWereOpen)
                {
                    _notesOpenedFrame = Time.frameCount;
                    _notesWheelCarry = 0f;
                }

                _notesWereOpen = true;

                if (mouse == null)
                {
                    return;
                }

                var steps = ReleaseNotes.WheelSteps(ref _notesWheelCarry, mouse.scroll.ReadValue().y);

                if (steps != 0)
                {
                    ReleaseNotes.ScrollBy(steps);
                }

                if (Time.frameCount <= _notesOpenedFrame)
                {
                    return;
                }

                var pointer = mouse.position.ReadValue();

                if (mouse.rightButton.wasPressedThisFrame
                    || (mouse.leftButton.wasPressedThisFrame && (!MenuKit.Contains(_notesFrame, pointer) || _notesCloseChip.Contains(pointer))))
                {
                    _inputHandler?.RequestCloseNotes();
                    return;
                }

                if (mouse.leftButton.wasPressedThisFrame)
                {
                    for (var index = 0; index < _notesTabs.Count; index++)
                    {
                        if (_notesTabs[index].rect.gameObject.activeSelf && MenuKit.Contains(_notesTabs[index].rect, pointer))
                        {
                            ReleaseNotes.Select(_notesTabOffset + index);
                        }
                    }
                }

                return;
            }

            _notesWereOpen = false;

            var inside = !blocked && mouse != null && MenuKit.Contains(_notesButton, mouse.position.ReadValue());
            _notesButtonOutline.color = inside ? MenuKit.Ink : ReleaseNotes.HasUnread ? MenuKit.Accent : MenuKit.EdgeColor;

            if (inside && mouse.leftButton.wasPressedThisFrame && Time.frameCount > _routeClosedFrame + 1)
            {
                ReleaseNotes.Open();
            }
        }

        // ① Which profile you play on, its last class and how far it has come; ◄ ► switches, a
        // click opens Profiles. Replaces the Paragon medallion and the centre pill.
        private void BuildProfileChip()
        {
            _chipRect = MenuKit.AddGroup(_rootRect, "ProfileChip");
            _chipRect.anchorMin = new Vector2(1f, 1f);
            _chipRect.anchorMax = new Vector2(1f, 1f);
            _chipRect.pivot = new Vector2(1f, 1f);
            _chipRect.anchoredPosition = new Vector2(-HeaderLeft, -ChipTop);
            _chipRect.sizeDelta = new Vector2(ChipWidth, ChipHeight);

            var plate = MenuKit.AddImage(_chipRect, CardFaceSprites.Plate, MenuKit.PlateColor);
            MenuKit.Stretch(plate.rectTransform);
            _chipOutline = MenuKit.AddImage(_chipRect, CardFaceSprites.Outline, MenuKit.Accent);
            MenuKit.Stretch(_chipOutline.rectTransform);
            _chipPortrait = MenuKit.AddImage(_chipRect, null, Color.white);
            _chipPortrait.preserveAspect = true;
            MenuKit.Place(_chipPortrait.rectTransform, 16f, 8f, 60f, 60f);
            _chipTitle = MenuKit.AddText(_chipRect, _font, 24, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, 92f, 8f, 280f, 32f);
            _chipSub = MenuKit.AddText(_chipRect, _font, 17, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, 92f, 40f, 280f, 26f);
            _chipArrows = MenuKit.AddText(_chipRect, _font, 22, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Accent, ChipWidth - 90f, 0f, 70f, ChipHeight);
            _chipArrows.text = "◄ ►";

            // The build's version under the chip, so a screenshot or bug report names its build.
            _versionText = MenuKit.AddText(_rootRect, _font, 17, FontStyle.Normal, TextAnchor.MiddleRight, MenuKit.Secondary, 0f, 0f, ChipWidth, 26f);
            var versionRect = _versionText.rectTransform;
            versionRect.anchorMin = new Vector2(1f, 1f);
            versionRect.anchorMax = new Vector2(1f, 1f);
            versionRect.pivot = new Vector2(1f, 1f);
            versionRect.anchoredPosition = new Vector2(-HeaderLeft - 8f, -(ChipTop + ChipHeight + 8f));
            _versionText.text = "Version " + Application.version;
        }

        // ④ The in-game glyph bar (CardScreenGlyphs), keys from the active device's bindings.
        private void BuildGlyphBar()
        {
            _glyphBar = MenuKit.AddGroup(_rootRect, "GlyphBar");
            _glyphBar.anchorMin = Vector2.zero;
            _glyphBar.anchorMax = Vector2.zero;
            _glyphBar.pivot = Vector2.zero;
            _glyphBar.anchoredPosition = new Vector2(HeaderLeft, GlyphBarBottom);
            _glyphBar.sizeDelta = new Vector2(GlyphBarWidth, GlyphBarHeight);
            _glyphGroup = _glyphBar.gameObject.GetOrAdd<CanvasGroup>();

            var plate = MenuKit.AddImage(_glyphBar, CardFaceSprites.Plate, MenuKit.WithAlpha(MenuKit.PlateColor, 0.85f));
            MenuKit.Stretch(plate.rectTransform);
            _glyphText = MenuKit.AddText(_glyphBar, _font, 21, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, 28f, 0f, GlyphBarWidth - 40f, GlyphBarHeight);
        }

        private void Update()
        {
            if (_logoIntro != null && !_logoIntro.Tick())
            {
                _logoIntro = null;
            }

            // Playtest 2026-12-09 A4: the co-op lobby covers the menu too - no hover or click reaches it.
            var routeOpen = (UIManager.Instance != null && UIManager.Instance.HasBlockingPanelVisible) || CoopLobby.IsOpen;

            if (_wasRouteOpen && !routeOpen)
            {
                _routeClosedFrame = Time.frameCount;
                _hintsDirty = true;
                Refresh();
            }

            _wasRouteOpen = routeOpen;
            var introVisible = _mainMenuController.IsIntroVisible;

            // Step back behind route panels: they have their own glyph bar (PROGRESSION_SCREEN P5-1).
            if (_glyphGroup != null)
            {
                _glyphGroup.alpha = routeOpen || introVisible ? 0f : 1f;
            }

            if (introVisible && _pressStartText != null)
            {
                _pressStartText.color = MenuKit.WithAlpha(MenuKit.Accent, 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.2f)));
            }

            var gamepad = InputReader != null && InputReader.IsUsingGamepad;

            if (_glyphsForGamepad != gamepad)
            {
                _glyphsForGamepad = gamepad;
                RefreshGlyphBar();
            }

            LayoutColumn();

            if (CrashReporter.PendingReport != null && !CrashReporter.NoticeOpen && !routeOpen && !introVisible && _logoIntro == null && !ReleaseNotes.IsOpen)
            {
                CrashReporter.OpenNotice();
            }

            HandleChipPointer(routeOpen || introVisible || ReleaseNotes.IsOpen || CrashReporter.NoticeOpen);
            HandleNotesPointer(routeOpen || introVisible || CrashReporter.NoticeOpen);
        }

        // Hover outlines the chip, a click opens Profiles exactly as its menu entry would. The
        // frame a panel closed is skipped, or the click that closed it would open Profiles.
        private void HandleChipPointer(bool blocked)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var inside = !blocked && mouse != null && MenuKit.Contains(_chipRect, mouse.position.ReadValue());
            _chipOutline.color = inside ? MenuKit.Ink : MenuKit.Accent;

            if (!inside || !mouse.leftButton.wasPressedThisFrame || Time.frameCount <= _routeClosedFrame + 1)
            {
                return;
            }

            var entries = _mainMenuController.VisibleEntries;

            for (var index = 0; index < entries.Count; index++)
            {
                if (entries[index] != null && entries[index].Route == MainMenuRoute.Profile)
                {
                    _inputHandler?.RequestSelectIndex(index);
                    _inputHandler?.RequestConfirm();
                    return;
                }
            }
        }

        private Vector2 _laidOutFor;

        private void LayoutColumn()
        {
            var canvasSize = _rootRect.rect.size;

            if (canvasSize == _laidOutFor || _entryViews.Count == 0)
            {
                return;
            }

            _laidOutFor = canvasSize;
            var scale = ColumnScale(canvasSize.y, _mainMenuController.AllEntries);
            _column.localScale = new Vector3(scale, scale, 1f);
        }

        // From every entry the menu can show, not from the rows this profile has: with and without
        // Continue the menu keeps one size (0.4.4 G13, Profile 1 stood at 1.0 and Profile 2 at 0.85).
        public static float ColumnScale(float canvasHeight, IReadOnlyList<MenuEntryData> allEntries)
        {
            var available = canvasHeight - ColumnTop - ColumnBottomReserve;
            var needed = ColumnHeight(allEntries);
            return needed > available && available > 1f ? available / needed : 1f;
        }

        public static float ColumnHeight(IReadOnlyList<MenuEntryData> entries)
        {
            var height = 0f;
            var primary = MainMenuController.CountPrimary(entries);

            for (var index = 0; index < entries.Count; index++)
            {
                height += GapAbove(index, primary) + EntrySize(entries[index], index < primary).y;
            }

            return height;
        }

        private static float GapAbove(int index, int primary)
        {
            return index == 0 ? 0f : index == primary ? TierGap : index < primary ? LargeGap : QuietGap;
        }

        private static Vector2 EntrySize(MenuEntryData entry, bool primary)
        {
            return !primary ? new Vector2(QuietWidth, QuietHeight)
                : new Vector2(LargeWidth, entry != null && entry.Route == MainMenuRoute.Continue ? ContinueHeight : LargeHeight);
        }

        private void RebuildEntries()
        {
            _entryViews.Clear();

            for (var index = _column.childCount - 1; index >= 0; index--)
            {
                var child = _column.GetChild(index);

                // Detached first: Destroy is deferred, and the doomed row would still be found
                // and counted for the rest of the frame.
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }

            foreach (var entry in _mainMenuController.VisibleEntries)
            {
                var entryObject = new GameObject(entry != null ? "Entry_" + entry.Route : "Entry", typeof(RectTransform), typeof(MainMenuEntryView));
                var entryView = entryObject.GetComponent<MainMenuEntryView>();
                entryView.Initialize(_column, _font, _entryViews.Count, OnEntryPointerEnter, OnEntryPointerClick);
                _entryViews.Add(entryView);
            }

            _laidOutFor = Vector2.zero;
            _hintsDirty = true;
        }

        private bool EntryViewsMatch()
        {
            var entries = _mainMenuController.VisibleEntries;

            for (var index = 0; index < _entryViews.Count && index < entries.Count; index++)
            {
                if (_entryViews[index] == null || _entryViews[index].AppliedEntry != entries[index])
                {
                    return false;
                }
            }

            return true;
        }

        private void Refresh()
        {
            if (_mainMenuController == null || _column == null)
            {
                return;
            }

            // Count alone is not enough: a profile swap can trade one row for another and keep the
            // count, which would leave the previous profile's rows on screen.
            if (_entryViews.Count != _mainMenuController.VisibleEntries.Count || !EntryViewsMatch())
            {
                RebuildEntries();
            }

            if (_hintsProfile != ProfileSelection.ActiveIndex)
            {
                _hintsProfile = ProfileSelection.ActiveIndex;
                _hintsDirty = true;
            }

            if (_hintsDirty)
            {
                _hintsDirty = false;
                ReadHints();
                RefreshProfileChip();
                // Another profile can bring another language (0.4.4 G13).
                RefreshReleaseNotes();
            }

            var introVisible = _mainMenuController.IsIntroVisible;
            _logoImage.enabled = _logoSprite != null && (!introVisible || _introFlowData == null || _introFlowData.ShowLogoOnIntro);
            _pressStartText.gameObject.SetActive(introVisible);
            _pressStartText.text = _introFlowData != null && !string.IsNullOrWhiteSpace(_introFlowData.PromptText)
                ? _introFlowData.PromptText
                : LocalizationService.Resolve("Press Start", "Start drücken");
            _column.gameObject.SetActive(!introVisible);
            ApplyEntries();
            RefreshGlyphBar();
            UIManager.NotifyPanelChanged(_managedPanel);
        }

        private void ApplyEntries()
        {
            var entries = _mainMenuController.VisibleEntries;
            var primary = _mainMenuController.PrimaryEntryCount;
            var top = 0f;

            for (var index = 0; index < _entryViews.Count; index++)
            {
                var entry = entries[index];
                var size = EntrySize(entry, index < primary);
                top += GapAbove(index, primary);
                MenuKit.Place((RectTransform)_entryViews[index].transform, 0f, top, size.x, size.y);
                top += size.y;
                DescribeEntry(entry, out var subLine, out var hint, out var hintTone, out var icons, out var rightText);
                // Endless before the first won run: drawn greyed with its hint (spec Q17), not hidden.
                var locked = entry != null && entry.Route == MainMenuRoute.Endless && !_endlessUnlocked;
                _entryViews[index].Apply(entry, index == _mainMenuController.SelectedIndex, size, index < primary, subLine, hint, hintTone, icons, rightText, locked);
            }
        }

        // ② and ③: what each row says besides its name.
        private void DescribeEntry(MenuEntryData entry, out string subLine, out string hint, out Color hintTone, out IReadOnlyList<Sprite> icons, out string rightText)
        {
            subLine = null;
            hint = null;
            hintTone = MenuKit.Secondary;
            icons = null;
            rightText = null;

            switch (entry != null ? entry.Route : MainMenuRoute.Quit)
            {
                case MainMenuRoute.Continue:
                    subLine = _continue.Exists ? _continue.Line : (_continueStateData != null ? _continueStateData.ContinueLabel : null);
                    rightText = _continue.Exists && _continue.Seconds > 0f ? Heartforge.Gameplay.Waves.RunTimerService.Format(_continue.Seconds) : null;
                    icons = _continueIcons;
                    break;
                case MainMenuRoute.NewRun:
                    if (!string.IsNullOrEmpty(_newRunHint))
                    {
                        hint = LocalizationService.Resolve("New class: ", "Neue Klasse: ") + _newRunHint;
                        hintTone = MenuKit.Better;
                    }
                    else
                    {
                        rightText = LocalizationService.Resolve("choose a class and a weapon", "Klasse und Waffe wählen");
                    }

                    break;
                case MainMenuRoute.Endless:
                    if (!_endlessUnlocked)
                    {
                        hint = LocalizationService.Resolve("win a run to unlock", "einen Run gewinnen zum Freischalten");
                        hintTone = MenuKit.Dim;
                    }
                    else if (!string.IsNullOrEmpty(_endlessBest))
                    {
                        hint = _endlessBest;
                        hintTone = MenuKit.Accent;
                    }

                    break;
                case MainMenuRoute.Coop:
                    hint = LocalizationService.Resolve("early access", "Early Access");
                    hintTone = MenuKit.Info;
                    rightText = LocalizationService.Resolve("2-3 players · local or Remote Play", "2-3 Spieler · lokal oder Remote Play");
                    break;
                case MainMenuRoute.MetaProgression:
                    if (_buyable > 0)
                    {
                        hint = _buyable + LocalizationService.Resolve(_buyable == 1 ? " thing to buy" : " things to buy", " kaufbar");
                        hintTone = MenuKit.Better;
                    }

                    break;
                case MainMenuRoute.Records:
                    hint = _recordsHint;
                    break;
            }
        }

        private bool _endlessUnlocked;
        private string _endlessBest;

        private void ReadHints()
        {
            var route = RouteTarget;
            _continueIcons.Clear();

            if (route == null)
            {
                _continue = default;
                _newRunHint = null;
                _buyable = 0;
                _recordsHint = null;
                return;
            }

            _continue = route.DescribeContinue();

            for (var index = 0; _continue.Weapons != null && index < _continue.Weapons.Count; index++)
            {
                var weapon = _continue.Weapons[index];
                var icon = weapon != null && weapon.Presentation != null ? weapon.Presentation.ResolveIconSprite() : null;

                if (icon != null)
                {
                    _continueIcons.Add(icon);
                }
            }

            // K4 (CHARACTER_CLASSES_2026-09-30): a class the last run unlocked is announced until the
            // player has looked at it on the New Run panel.
            _newRunHint = route.NewlyUnlockedCharacterNames;
            _endlessUnlocked = route.IsEndlessUnlocked;
            _endlessBest = route.EndlessBestLine;
            _buyable = route.ProgressionBuyableTotal;
            _recordsHint = route.RecordsCardsLabel;
        }

        private void RefreshProfileChip()
        {
            var index = ProfileSelection.ActiveIndex;
            var summary = ProfileSelection.Summarize(index);
            var character = summary.IsUsed && RouteTarget != null ? RouteTarget.FindCharacter(summary.CharacterId) : null;
            _chipTitle.text = ProfileSelection.DisplayName(index);
            _chipSub.text = summary.IsUsed
                ? (character != null ? character.DisplayName + "  ·  " : string.Empty) + summary.ProgressLabel
                : LocalizationService.Resolve("empty - a new start", "leer - ein neuer Anfang");
            _chipPortrait.sprite = Portrait(character);
            _chipPortrait.enabled = _chipPortrait.sprite != null;
        }

        private void RefreshGlyphBar()
        {
            if (_glyphText == null)
            {
                return;
            }

            var reader = InputReader;
            _glyphText.text = CardScreenGlyphs.Join(
                CardScreenGlyphs.CompareKey() + " " + LocalizationService.Resolve("Profile", "Profil"),
                CardScreenGlyphs.Paint("▲ ▼") + " " + LocalizationService.Resolve("Choose", "Wählen"),
                CardScreenGlyphs.ConfirmKey(reader) + " " + LocalizationService.Resolve("Select", "Auswählen"),
                CardScreenGlyphs.Key(reader, "System", "Loadout", "View", "I") + " " + LocalizationService.Resolve("What's new", "Neu"));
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

        private void OnEntryPointerEnter(int index)
        {
            _inputHandler?.RequestSelectIndex(index);
        }

        private void OnEntryPointerClick(int index)
        {
            _inputHandler?.RequestSelectIndex(index);
            _inputHandler?.RequestConfirm();
        }

        private void CreateRuntimeSprites()
        {
            _backgroundSprite = CreateRuntimeSprite(_skinData != null ? _skinData.BackgroundTexture : null);
            _logoSprite = CreateRuntimeSprite(_skinData != null ? _skinData.LogoTexture : null);
        }

        private void DestroyRuntimeSprites()
        {
            DestroyRuntimeSprite(_backgroundSprite);
            DestroyRuntimeSprite(_logoSprite);
        }

        private static Sprite CreateRuntimeSprite(Texture2D texture)
        {
            if (texture == null)
            {
                return null;
            }

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.DontSaveInEditor;
            return sprite;
        }

        private static void DestroyRuntimeSprite(Sprite sprite)
        {
            if (sprite == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(sprite);
            }
            else
            {
                DestroyImmediate(sprite);
            }
        }

        private Color ResolveBackgroundTint()
        {
            return _skinData != null ? _skinData.BackgroundTint : Color.white;
        }

        private Color ResolveBackgroundShadeColor()
        {
            return _skinData != null ? _skinData.BackgroundShadeColor : new Color(0.03f, 0.05f, 0.08f, 0.45f);
        }

        private void RegisterWithUIManager()
        {
            // Background, not Menu: this is the main menu's own base screen, and Settings/Meta/
            // the route confirmation dialog all register as BlockingOverlay on top of it - at
            // Menu (which sorts above BlockingOverlay) this canvas drew over all of them, making
            // every sub-panel open correctly but render fully hidden behind the menu artwork.
            _managedPanel = UIManager.RegisterPanel(_rootRect, "main_menu", UIPanelLayer.Background, false, false);
        }
    }
}
