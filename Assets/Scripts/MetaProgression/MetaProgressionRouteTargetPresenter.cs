using System.Collections.Generic;
using Heartforge.UI;
using Heartforge.UI.MainMenu;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.MetaProgression
{
    public sealed class MetaProgressionRouteTargetPresenter : MonoBehaviour
    {
        // Playtest 2026-09-29 widened the panel again: a branch tab is now the skill graph with a
        // details column beside it, and a radial graph needs height as much as width. The frame's
        // border is drawn thinner (RecordsFrameScale-style multiplier) so the art does not eat the
        // extra room.
        private const float PanelWidth = 1800f;
        private const float PanelHeight = 1020f;
        private const float FrameScale = 1.6f;
        private const float SideInset = 165f;
        // PROGRESSION_SCREEN P2-1: the tree gets the width the details need least.
        private const float DetailsColumnWidth = 410f;
        private const int TabFontSize = 22;
        private const float TabSpacing = 26f;

        private static readonly Color UnaffordableRowColor = new Color(0.95f, 0.55f, 0.45f, 1f);
        private static readonly Color LockedRowColor = new Color(0.5f, 0.52f, 0.57f, 1f);
        private static readonly Color HeaderRowColor = new Color(1f, 0.82f, 0.45f, 1f);
        private static readonly Color ActiveTabColor = new Color(1f, 0.78f, 0.35f, 1f);
        private static readonly Color RespecIdleTint = new Color(0.16f, 0.2f, 0.26f, 0.92f);
        private static readonly Color RespecSelectedTint = new Color(0.45f, 0.3f, 0.12f, 0.95f);
        private const int TitleFontSize = 42;
        private const int CurrencyFontSize = 26;
        private const int SummaryFontSize = 22;
        private const int RowFontSize = 24;

        private readonly List<Text> _rowTexts = new List<Text>();
        private readonly List<Text> _tabLabels = new List<Text>();

        [SerializeField] private MainMenuSkinData _skinData;
        [SerializeField] private MetaProgressionRouteTargetController _controller;

        private RectTransform _presenterRoot;
        private CanvasGroup _canvasGroup;
        private RectTransform _overlayRect;
        private RectTransform _panelRect;
        private VerticalLayoutGroup _rowLayout;
        private ScrollRect _scrollRect;
        private RectTransform _tabsRoot;
        private Image _tabUnderline;
        private RectTransform _graphArea;
        private RectTransform _detailsColumn;
        private Text _detailTitle;
        private Text _detailStatus;
        private Text _detailBody;
        private Image _detailIcon;
        private Text _detailRank;
        private Text _detailNextLabel;
        private Text _detailNext;
        private Text _detailTotalLabel;
        private Text _detailTotal;
        private Image _costChip;
        private Image _costChipFill;
        private Text _costText;
        private Text _costMissing;
        private Text _actionText;
        private readonly List<HeaderChip> _chips = new List<HeaderChip>();
        private Image _levelBarFill;
        private Heartforge.Input.IInputReader _inputReader;

        private static readonly Color ChipPlateColor = new Color(0.04f, 0.06f, 0.1f, 0.9f);
        private static readonly Color AffordableColor = new Color(0.42f, 0.88f, 0.48f, 1f);
        private static readonly Color MissingColor = new Color(1f, 0.42f, 0.36f, 1f);
        private static readonly Color BadgeColor = new Color(0.42f, 0.86f, 0.5f, 1f);

        private sealed class HeaderChip
        {
            public Text Value;
            public Text Caption;
            public RectTransform Root;
        }
        private Image _respecButton;
        private Text _respecLabel;
        private Vector2 _lastPointer;

        private Text _titleText;
        private Image _branchEmblem;

        // Assets 89, 92, 93 (delivered 2026-09-22). The branch sheet is a 2 x 2 of Combat,
        // Construction, Industry, Command; rects measured on the 911 px sheet (bottom-left origin).
        private const string AlloyIconPath = "Assets/Art/Resources/resource_alloy_icon.png";
        private const string SkillPointIconPath = "Assets/Art/Resources/resource_skill_point_icon.png";
        private const string BranchSheetPath = "Assets/Art/UI/SkillTree/skill_branch_icon_sheet.png";
        private const float HeaderIconSize = 34f;
        private const float HeaderY = -238f;
        private static readonly Rect[] BranchIconRects =
        {
            new Rect(55f, 485f, 370f, 370f),
            new Rect(510f, 485f, 320f, 365f),
            new Rect(75f, 70f, 330f, 350f),
            new Rect(545f, 70f, 260f, 350f),
        };
        private readonly Sprite[] _branchSprites = new Sprite[4];
        private Text _summaryText;
        private Text _footerText;
        private Font _font;
        private Sprite _frameSprite;
        private UIManagedPanel _managedPanel;
        private SkillTree.SkillTreeGraphPresenter _skillGraph;

        // The Map's camera, the Unlocks shelf (owner decision 2026-11-30) and the Upgrades list (0.4.4 G10).
        private readonly ProgressionMapView _mapView = new ProgressionMapView();
        private ProgressionCardShelf _shelf;
        private ProgressionUpgradesView _upgrades;
        private bool _mapShown;
        private bool _selectionFromPointer;
        private bool _mapPressed;
        private bool _mapDragging;
        private Vector2 _pressPointer;
        private const float DragThresholdPixels = 8f;

        // PLAYTEST_2026-12-22 M3: one chip per class above the Map.
        private RectTransform _classRow;
        private readonly List<Image> _classChips = new List<Image>();
        private static readonly Color SelectedClassPlate = new Color(0.32f, 0.22f, 0.07f, 0.95f);

        // E13: a refused node shakes sideways and its red reason flashes, like the shop's price shake.
        private const float RefusalSeconds = 0.25f;
        private const float RefusalShakePixels = 6f;
        private float _refusedAt = -1f;
        private float _refusedPressedAt = -1f;
        private int _refusedBranch;
        private int _refusedKey;
        private int _refusedSub;
        private Vector2 _refusedRest;
        private AudioSource _cueSource;
        private AudioClip _refusedClip;
        private bool _refusedClipIsTone;
        private Heartforge.Audio.AudioManager _audioManager;

        public static float RefusalShakeOffset(float elapsed)
        {
            return elapsed < 0f || elapsed >= RefusalSeconds ? 0f : Mathf.Sin(elapsed * 70f) * RefusalShakePixels * (1f - elapsed / RefusalSeconds);
        }

        // 1 at the press, 0 when the shake ends: how far the red reason is lifted to white.
        public static float RefusalFlash(float elapsed)
        {
            return elapsed < 0f || elapsed >= RefusalSeconds ? 0f : 1f - elapsed / RefusalSeconds;
        }

        // The menu scene's EventSystem never reaches this canvas (no raycaster on it), so every
        // pointer interaction here is a manual hit-test, as on the pause menu and route panel.
        private void Update()
        {
            if (_controller == null || !_controller.IsOpen)
            {
                return;
            }

            UIPanelFit.Fit(_panelRect, new Vector2(PanelWidth, PanelHeight));
            _mapView.Tick(Time.unscaledDeltaTime);
            TickRefusal();

            // The triggers step the class row; LB/RB already step the regions and tabs.
            var pad = UnityEngine.InputSystem.Gamepad.current;

            if (pad != null && _controller.IsSkillBranchTabActive)
            {
                if (pad.leftTrigger.wasPressedThisFrame)
                {
                    _controller.StepMapClass(-1);
                }
                else if (pad.rightTrigger.wasPressedThisFrame)
                {
                    _controller.StepMapClass(1);
                }
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;

            if (mouse == null)
            {
                return;
            }

            var pointer = mouse.position.ReadValue();

            if (_controller.IsSkillBranchTabActive)
            {
                HandleMapPointer(mouse, pointer);
                _lastPointer = pointer;
                return;
            }

            _mapPressed = false;
            HandleWheel(mouse.scroll.ReadValue().y, pointer);

            var moved = (pointer - _lastPointer).sqrMagnitude > 4f;
            _lastPointer = pointer;
            var clicked = mouse.leftButton.wasPressedThisFrame;

            if (!moved && !clicked)
            {
                return;
            }

            if (clicked && TryClickTab(pointer))
            {
                return;
            }

            if (_controller.IsUpgradesTabActive)
            {
                HandleUpgradesPointer(pointer, clicked);
                return;
            }

            var row = _controller.IsShelfTabActive ? _shelf.HitRow(pointer) : HitListRow(pointer);

            if (row < 0)
            {
                return;
            }

            _controller.TrySelectRow(row);

            if (clicked && _controller.SelectedRow == row)
            {
                _controller.TryHandleConfirm();
            }
        }

        // Upgrades: no hover selection, or crossing the list towards the tracks would swap them. A click picks an
        // item or a track, a second click on the track or a click on the price buys.
        private void HandleUpgradesPointer(Vector2 pointer, bool clicked)
        {
            if (!clicked)
            {
                return;
            }

            var row = _upgrades.HitRow(pointer);
            var buy = row >= 0
                ? row == _controller.SelectedRow && _controller.IsUpgradeTrackSelected
                : MenuKit.Contains(_costChip.rectTransform, pointer) || MenuKit.Contains(_actionText.rectTransform, pointer);

            if (buy)
            {
                _controller.TryHandleConfirm();
                return;
            }

            _controller.TrySelectRow(row);
        }

        // The Map: the wheel zooms about the cursor, a press that moves drags the map, a press
        // that does not is a click (select and buy, as before), and hover selects. A click buys on
        // release here, not on press, so a drag that starts on a node never buys it.
        private void HandleMapPointer(UnityEngine.InputSystem.Mouse mouse, Vector2 pointer)
        {
            var overMap = RectTransformUtility.RectangleContainsScreenPoint(_graphArea, pointer, null);
            var scroll = mouse.scroll.ReadValue().y;

            if (overMap && Mathf.Abs(scroll) > 0.001f)
            {
                _mapView.ZoomAt(UIScrollUtility.WheelToPixels(scroll) / UIScrollUtility.PixelsPerNotch, MapPoint(pointer));
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (TryClickTab(pointer) || TryClickClass(pointer))
                {
                    return;
                }

                _mapPressed = true;
                _mapDragging = false;
                _pressPointer = pointer;
            }

            if (_mapPressed && mouse.leftButton.isPressed)
            {
                if (!_mapDragging && (pointer - _pressPointer).sqrMagnitude > DragThresholdPixels * DragThresholdPixels
                    && RectTransformUtility.RectangleContainsScreenPoint(_graphArea, _pressPointer, null))
                {
                    _mapDragging = true;
                }

                if (_mapDragging)
                {
                    _mapView.PanBy(MapPoint(pointer) - MapPoint(_lastPointer));
                }

                return;
            }

            if (_mapPressed)
            {
                _mapPressed = false;

                if (!_mapDragging)
                {
                    SelectFromPointer(HitGraphRow(pointer), true);
                }

                _mapDragging = false;
                return;
            }

            if ((pointer - _lastPointer).sqrMagnitude > 4f)
            {
                SelectFromPointer(HitGraphRow(pointer), false);
            }
        }

        // A node the mouse picked is not re-centred: the map would slide away under the cursor.
        private void SelectFromPointer(int row, bool buy)
        {
            if (row < 0)
            {
                return;
            }

            _selectionFromPointer = true;
            _controller.TrySelectRow(row);

            if (buy && _controller.SelectedRow == row)
            {
                _controller.TryHandleConfirm();
            }

            _selectionFromPointer = false;
        }

        private Vector2 MapPoint(Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_graphArea, screenPoint, null, out var local);
            return local;
        }

        private ScrollRect ActiveScroll => _shelf != null && _shelf.IsVisible ? _shelf.Scroll : _scrollRect;

#if UNITY_EDITOR
        // Autopilot: a wheel event without a real mouse, raw value as the Input System reports it.
        public void DebugScrollWheel(float rawScroll)
        {
            UIScrollUtility.ScrollBy(ActiveScroll, UIScrollUtility.WheelToPixels(rawScroll));
        }

        // Autopilot: the Map's zoom, as wheel notches about the view's middle would set it.
        public void DebugSetMapZoom(float zoom)
        {
            _mapView.SetZoom(zoom);
        }

        public float DebugMapZoom => _mapView.Zoom;
#endif

        private void HandleWheel(float scroll, Vector2 pointer)
        {
            var scrollRect = ActiveScroll;

            if (scrollRect == null || !scrollRect.gameObject.activeInHierarchy || scrollRect.viewport == null
                || !RectTransformUtility.RectangleContainsScreenPoint(scrollRect.viewport, pointer, null))
            {
                return;
            }

            UIScrollUtility.ScrollBy(scrollRect, UIScrollUtility.WheelToPixels(scroll));
        }

        private bool TryClickTab(Vector2 pointer)
        {
            for (var index = 0; index < _tabLabels.Count; index++)
            {
                if (_tabLabels[index] != null && _tabLabels[index].gameObject.activeSelf
                    && RectTransformUtility.RectangleContainsScreenPoint(_tabLabels[index].rectTransform, pointer, null))
                {
                    _controller.SelectTab(index);
                    return true;
                }
            }

            return false;
        }

        // A locked class is not picked; it answers with the decline cue.
        private bool TryClickClass(Vector2 pointer)
        {
            for (var index = 0; _classRow != null && _classRow.gameObject.activeSelf && index < _classChips.Count; index++)
            {
                if (_classChips[index].gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(_classChips[index].rectTransform, pointer, null))
                {
                    if (!_controller.SelectMapClass(index) && !_controller.IsMapClassUnlocked(index))
                    {
                        PlayRefusedCue();
                    }

                    return true;
                }
            }

            return false;
        }

        private void OnNodeRefused()
        {
            if (!_controller.TryGetSelectedGraphNode(out _refusedBranch, out _refusedKey, out _refusedSub))
            {
                return;
            }

            var node = _skillGraph != null ? _skillGraph.FindNode(_refusedBranch, _refusedKey, _refusedSub) : null;
            _refusedRest = node != null ? node.anchoredPosition : Vector2.zero;
            _refusedAt = Time.unscaledTime;
            _refusedPressedAt = _refusedAt;
            PlayRefusedCue();
        }

        // Unscaled: the menu can run at timeScale 0.
        private void TickRefusal()
        {
            if (_refusedAt < 0f)
            {
                return;
            }

            var elapsed = Time.unscaledTime - _refusedAt;
            var node = _skillGraph != null ? _skillGraph.FindNode(_refusedBranch, _refusedKey, _refusedSub) : null;

            if (node != null)
            {
                node.anchoredPosition = _refusedRest + new Vector2(RefusalShakeOffset(elapsed), 0f);
            }

            _detailBody.text = ComposeBody(Color.Lerp(MenuKit.Worse, Color.white, RefusalFlash(elapsed)));

            if (elapsed >= RefusalSeconds)
            {
                _refusedAt = -1f;
            }
        }

        // The shop's decline cue (ShopAudioCueData, referenced from the menu's cue data).
        private void PlayRefusedCue()
        {
            var cue = _skinData != null && _skinData.AudioCueData != null ? _skinData.AudioCueData.RefusedCue : null;

            if (cue == null)
            {
                return;
            }

            if (_refusedClip == null)
            {
                _refusedClipIsTone = cue.PurchaseDeclinedClip == null;
                _refusedClip = _refusedClipIsTone
                    ? Heartforge.Audio.ProceduralToneFactory.BuildToneClip("MapRefusedCue", cue.PurchaseDeclinedFrequency, cue.PurchaseDeclinedDurationSeconds)
                    : cue.PurchaseDeclinedClip;
            }

            _cueSource = _cueSource != null ? _cueSource : gameObject.GetOrAdd<AudioSource>();
            _audioManager = _audioManager != null ? _audioManager : FindAnyObjectByType<Heartforge.Audio.AudioManager>();
            _cueSource.PlayOneShot(_refusedClip, cue.PurchaseDeclinedVolume * (_audioManager != null ? _audioManager.UiVolume : 1f));
#if UNITY_EDITOR
            DebugRefusedCue = _refusedClip.name;
#endif
        }

#if UNITY_EDITOR
        // Autopilot: the clip the last refusal played.
        public string DebugRefusedCue { get; private set; } = "none";

        // Autopilot: an Editor frame that rebuilds the Map can outlast the 0.25 s shake, so the shot pins its
        // clock at `elapsed`. Returns how old the real refusal was (-1 when none ran).
        public float DebugPinRefusal(float elapsed)
        {
            if (_refusedPressedAt < 0f)
            {
                return -1f;
            }

            var realAge = Time.unscaledTime - _refusedPressedAt;
            _refusedAt = Time.unscaledTime - elapsed;
            TickRefusal();
            return realAge;
        }
#endif

        private int HitGraphRow(Vector2 pointer)
        {
            if (_respecButton != null && _respecButton.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(_respecButton.rectTransform, pointer, null))
            {
                return _controller.RespecRowIndex;
            }

            return _skillGraph != null && _skillGraph.TryHitNode(pointer, out var branchIndex, out var keyIndex, out var subIndex)
                ? _controller.FindGraphRow(branchIndex, keyIndex, subIndex)
                : -1;
        }

        private int HitListRow(Vector2 pointer)
        {
            // Rows scrolled out of the viewport are still laid out; only the visible ones count.
            if (_scrollRect == null || _scrollRect.viewport == null
                || !RectTransformUtility.RectangleContainsScreenPoint(_scrollRect.viewport, pointer, null))
            {
                return -1;
            }

            for (var index = 0; index < _rowTexts.Count; index++)
            {
                if (_rowTexts[index] != null && RectTransformUtility.RectangleContainsScreenPoint(_rowTexts[index].rectTransform, pointer, null))
                {
                    return index;
                }
            }

            return -1;
        }

        private void Awake()
        {
            _font = ResolveFont();
            _frameSprite = CreateRuntimeSprite(_skinData != null ? _skinData.ButtonFrameTexture : null, _skinData != null ? _skinData.ButtonFrameBorder : Vector4.zero);
            BuildPanel();
            RegisterWithUIManager();
            Refresh();
        }

        private void OnEnable()
        {
            if (_controller != null)
            {
                _controller.TargetChanged += Refresh;
                _controller.NodeRefused += OnNodeRefused;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (_controller != null)
            {
                _controller.TargetChanged -= Refresh;
                _controller.NodeRefused -= OnNodeRefused;
            }
        }

        private void OnDestroy()
        {
            if (_refusedClipIsTone)
            {
                Heartforge.Audio.ProceduralToneFactory.DestroyClip(_refusedClip);
            }

            if (_frameSprite == null)
            {
                UIManager.UnregisterPanel(_managedPanel);
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(_frameSprite);
            }
            else
            {
                DestroyImmediate(_frameSprite);
            }

            UIManager.UnregisterPanel(_managedPanel);
        }

        private void BuildPanel()
        {
            _presenterRoot = EnsurePresenterRoot("MetaProgressionPresenterRoot");
            _canvasGroup = _presenterRoot.GetComponent<CanvasGroup>();

            if (_canvasGroup == null)
            {
                _canvasGroup = _presenterRoot.gameObject.AddComponent<CanvasGroup>();
            }

            var overlay = CreateImage("Overlay", _presenterRoot, null, new Color(0.02f, 0.04f, 0.06f, 0.78f), Image.Type.Simple);
            _overlayRect = overlay.rectTransform;
            StretchToParent(_overlayRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var panel = CreateImage("Panel", _presenterRoot, _frameSprite, _skinData != null ? _skinData.SelectedFrameTint : Color.white, ResolvePanelType(_frameSprite));
            panel.pixelsPerUnitMultiplier = FrameScale;
            _panelRect = panel.rectTransform;
            SetAnchoredBox(_panelRect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelWidth, PanelHeight));

            _titleText = CreateText("Title", _panelRect, TitleFontSize, FontStyle.Bold, _skinData != null ? _skinData.SelectedLabelColor : Color.white, TextAnchor.UpperLeft);
            StretchToParent(_titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(SideInset, -160f), new Vector2(-SideInset, -102f));

            var tabsObject = new GameObject("Tabs", typeof(RectTransform));
            tabsObject.transform.SetParent(_panelRect, false);
            _tabsRoot = tabsObject.GetComponent<RectTransform>();
            StretchToParent(_tabsRoot, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(SideInset, -206f), new Vector2(-SideInset, -168f));
            _tabUnderline = CreateImage("TabUnderline", _tabsRoot, null, ActiveTabColor, Image.Type.Simple);
            _tabUnderline.raycastTarget = false;

            // PROGRESSION_SCREEN P4-1: the four currencies as one row of chips - icon, number, and
            // what it is in words under it (AP was never spelt out, the SP label wrapped).
            BuildChip("AlloyChip", SideInset, 220f, AlloyIconPath);
            BuildChip("SkillChip", SideInset + 232f, 320f, SkillPointIconPath);
            var levelChip = BuildChip("LevelChip", SideInset + 564f, 300f, null);
            var levelTrack = CreateImage("LevelBar", levelChip.Root, null, new Color(0.15f, 0.17f, 0.22f, 1f), Image.Type.Simple);
            levelTrack.raycastTarget = false;
            var trackRect = levelTrack.rectTransform;
            trackRect.anchorMin = new Vector2(0f, 0f);
            trackRect.anchorMax = new Vector2(1f, 0f);
            trackRect.pivot = new Vector2(0.5f, 0f);
            trackRect.offsetMin = new Vector2(16f, 9f);
            trackRect.offsetMax = new Vector2(-16f, 15f);
            _levelBarFill = CreateImage("Fill", trackRect, null, new Color(1f, 0.8f, 0.42f, 1f), Image.Type.Simple);
            _levelBarFill.raycastTarget = false;
            StretchToParent(_levelBarFill.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            BuildChip("AscensionChip", SideInset + 876f, 240f, null);

            for (var index = 0; index < BranchIconRects.Length; index++)
            {
                _branchSprites[index] = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSpriteRect(BranchSheetPath, BranchIconRects[index]);
            }

            _branchEmblem = CreateImage("BranchEmblem", _panelRect, null, Color.white, Image.Type.Simple);
            _branchEmblem.preserveAspect = true;
            _branchEmblem.raycastTarget = false;
            var emblemRect = _branchEmblem.rectTransform;
            emblemRect.anchorMin = new Vector2(1f, 1f);
            emblemRect.anchorMax = new Vector2(1f, 1f);
            emblemRect.pivot = new Vector2(1f, 1f);
            emblemRect.anchoredPosition = new Vector2(-SideInset, -96f);
            emblemRect.sizeDelta = new Vector2(96f, 96f);

            // Kept for older references; the details column took over what it said (P1-1).
            _summaryText = CreateText("Summary", _panelRect, SummaryFontSize, FontStyle.Normal, _skinData != null ? _skinData.StatusLabelColor : Color.white, TextAnchor.UpperLeft);
            _summaryText.supportRichText = true;
            StretchToParent(_summaryText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(SideInset, -345f), new Vector2(-SideInset, -266f));

            _footerText = CreateText("Footer", _panelRect, 19, FontStyle.Normal, _skinData != null ? _skinData.PromptLabelColor : Color.white, TextAnchor.MiddleLeft);
            _footerText.supportRichText = true;
            StretchToParent(_footerText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(SideInset, 100f), new Vector2(-SideInset, 136f));

            BuildRowList();
            BuildGraphArea();
            _shelf = new ProgressionCardShelf(_panelRect, _font, new Vector2(SideInset, 150f), new Vector2(-(SideInset + DetailsColumnWidth + 24f), -280f));
            _upgrades = new ProgressionUpgradesView(_panelRect, _font, new Vector2(SideInset, 146f), new Vector2(-(SideInset + DetailsColumnWidth + 24f), -278f));
        }

        // Viewport (RectMask2D, clips) + ScrollRect wrapping a content object that's allowed to
        // grow (ContentSizeFitter), so the list keeps working as more entries get added.
        private void BuildRowList()
        {
            var viewportObject = new GameObject("RowsViewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObject.transform.SetParent(_panelRect, false);
            var viewportRect = viewportObject.GetComponent<RectTransform>();
            // Beside the details column, from under the header row (P1-1: one column on every tab).
            StretchToParent(viewportRect, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(SideInset, 150f), new Vector2(-(SideInset + DetailsColumnWidth + 24f), -280f));

            var listObject = new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            listObject.transform.SetParent(viewportRect, false);
            var listRect = listObject.GetComponent<RectTransform>();
            listRect.anchorMin = new Vector2(0f, 1f);
            listRect.anchorMax = new Vector2(1f, 1f);
            listRect.pivot = new Vector2(0.5f, 1f);
            listRect.anchoredPosition = Vector2.zero;
            listRect.sizeDelta = Vector2.zero;

            _rowLayout = listObject.GetComponent<VerticalLayoutGroup>();
            _rowLayout.spacing = 12f;
            _rowLayout.childAlignment = TextAnchor.UpperLeft;
            _rowLayout.childControlHeight = true;
            _rowLayout.childControlWidth = true;
            _rowLayout.childForceExpandHeight = false;
            _rowLayout.childForceExpandWidth = true;

            var contentSizeFitter = listObject.GetComponent<ContentSizeFitter>();
            contentSizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            contentSizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            _scrollRect = viewportObject.AddComponent<ScrollRect>();
            _scrollRect.content = listRect;
            _scrollRect.viewport = viewportRect;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 24f;
        }

        // Branch tabs: the graph on the left, what the selected node is and costs on the right,
        // Respec as a button under it.
        private void BuildGraphArea()
        {
            var areaObject = new GameObject("GraphArea", typeof(RectTransform));
            areaObject.transform.SetParent(_panelRect, false);
            _graphArea = areaObject.GetComponent<RectTransform>();
            // Under the header chips (they end at -268) and the class row: a panned map used to slide over them.
            StretchToParent(_graphArea, new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(SideInset, 150f), new Vector2(-(SideInset + DetailsColumnWidth + 24f), -344f));

            var classRowObject = new GameObject("ClassRow", typeof(RectTransform));
            classRowObject.transform.SetParent(_panelRect, false);
            _classRow = classRowObject.GetComponent<RectTransform>();
            StretchToParent(_classRow, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(SideInset, -338f), new Vector2(-(SideInset + DetailsColumnWidth + 24f), -282f));

            var columnObject = new GameObject("NodeDetails", typeof(RectTransform));
            columnObject.transform.SetParent(_panelRect, false);
            _detailsColumn = columnObject.GetComponent<RectTransform>();
            _detailsColumn.anchorMin = new Vector2(1f, 0f);
            _detailsColumn.anchorMax = new Vector2(1f, 1f);
            _detailsColumn.pivot = new Vector2(1f, 0.5f);
            _detailsColumn.offsetMin = new Vector2(-(SideInset + DetailsColumnWidth), 150f);
            _detailsColumn.offsetMax = new Vector2(-SideInset, -262f);

            var backing = CreateImage("Backing", _detailsColumn, null, new Color(0.03f, 0.05f, 0.08f, 0.6f), Image.Type.Simple);
            backing.raycastTarget = false;
            StretchToParent(backing.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var secondary = _skinData != null ? _skinData.StatusLabelColor : Color.white;

            _detailIcon = CreateImage("StatIcon", _detailsColumn, null, Color.white, Image.Type.Simple);
            _detailIcon.preserveAspect = true;
            _detailIcon.raycastTarget = false;
            var iconRect = _detailIcon.rectTransform;
            iconRect.anchorMin = new Vector2(0f, 1f);
            iconRect.anchorMax = new Vector2(0f, 1f);
            iconRect.pivot = new Vector2(0f, 1f);
            iconRect.anchoredPosition = new Vector2(18f, -18f);
            iconRect.sizeDelta = new Vector2(44f, 44f);

            _detailTitle = CreateText("NodeTitle", _detailsColumn, 28, FontStyle.Bold, _skinData != null ? _skinData.SelectedLabelColor : Color.white, TextAnchor.UpperLeft);
            _detailTitle.supportRichText = true;
            _detailTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            StretchToParent(_detailTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(72f, -92f), new Vector2(-18f, -18f));

            _detailRank = CreateText("NodeRank", _detailsColumn, 19, FontStyle.Normal, secondary, TextAnchor.MiddleLeft);
            _detailRank.supportRichText = true;
            StretchToParent(_detailRank.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -126f), new Vector2(-20f, -98f));

            // Kept as the state word ("Owned", "Locked") under the rank.
            _detailStatus = CreateText("NodeStatus", _detailsColumn, 21, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            StretchToParent(_detailStatus.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -156f), new Vector2(-20f, -128f));

            _detailNextLabel = CreateText("NextLabel", _detailsColumn, 16, FontStyle.Normal, secondary, TextAnchor.MiddleLeft);
            StretchToParent(_detailNextLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -184f), new Vector2(-20f, -162f));
            _detailNext = CreateText("NextValue", _detailsColumn, 24, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            StretchToParent(_detailNext.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -218f), new Vector2(-20f, -186f));

            _detailTotalLabel = CreateText("TotalLabel", _detailsColumn, 16, FontStyle.Normal, secondary, TextAnchor.MiddleLeft);
            StretchToParent(_detailTotalLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -246f), new Vector2(-20f, -224f));
            _detailTotal = CreateText("TotalValue", _detailsColumn, 21, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            StretchToParent(_detailTotal.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -276f), new Vector2(-20f, -248f));

            _detailBody = CreateText("NodeBody", _detailsColumn, 19, FontStyle.Normal, secondary, TextAnchor.UpperLeft);
            _detailBody.supportRichText = true;
            _detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _detailBody.verticalOverflow = VerticalWrapMode.Truncate;
            StretchToParent(_detailBody.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 166f), new Vector2(-20f, -288f));

            // The price as a chip, as in the shop: green when it can be paid, red with what is missing.
            _costChip = CreateImage("CostChip", _detailsColumn, null, AffordableColor, Image.Type.Sliced);
            _costChip.raycastTarget = false;
            var chipRect = _costChip.rectTransform;
            chipRect.anchorMin = new Vector2(0f, 0f);
            chipRect.anchorMax = new Vector2(0f, 0f);
            chipRect.pivot = new Vector2(0f, 0f);
            chipRect.anchoredPosition = new Vector2(20f, 104f);
            chipRect.sizeDelta = new Vector2(190f, 50f);
            _costChipFill = CreateImage("Fill", chipRect, null, ChipPlateColor, Image.Type.Sliced);
            _costChipFill.raycastTarget = false;
            StretchToParent(_costChipFill.rectTransform, Vector2.zero, Vector2.one, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            _costText = CreateText("Cost", chipRect, 24, FontStyle.Bold, AffordableColor, TextAnchor.MiddleCenter);
            StretchToParent(_costText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _costMissing = CreateText("Missing", _detailsColumn, 16, FontStyle.Bold, MissingColor, TextAnchor.MiddleLeft);
            StretchToParent(_costMissing.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 84f), new Vector2(-20f, 104f));
            _actionText = CreateText("Action", _detailsColumn, 21, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            _actionText.supportRichText = true;
            StretchToParent(_actionText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(224f, 104f), new Vector2(-20f, 154f));

            _respecButton = CreateImage("RespecButton", _detailsColumn, null, RespecIdleTint, Image.Type.Simple);
            _respecButton.raycastTarget = false;
            StretchToParent(_respecButton.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 18f), new Vector2(-20f, 82f));
            _respecLabel = CreateText("RespecLabel", _respecButton.rectTransform, 19, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            _respecLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            StretchToParent(_respecLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(10f, 4f), new Vector2(-10f, -4f));
        }

        private void Refresh()
        {
            // A rebuild puts every node back in place; a shake started after it (NodeRefused follows the redraw).
            _refusedAt = -1f;
            var isVisible = _controller != null && _controller.IsOpen;
            _canvasGroup.alpha = isVisible ? 1f : 0f;
            _canvasGroup.blocksRaycasts = isVisible;
            _canvasGroup.interactable = isVisible;

            if (!isVisible)
            {
                return;
            }

            if (_overlayRect != null)
            {
                _overlayRect.SetAsLastSibling();
            }

            _panelRect.SetAsLastSibling();
            _titleText.text = _controller.Title;
            RefreshChips();
            // The emblem is the only thing that differs between a branch tab and the other three.
            // An early return here (2026-09-22) skipped the tab strip and every row below it, which
            // is why Unlocks, Upgrades and Ascension rendered empty (playtest 2026-09-23).
            var iconPath = _controller.ActiveTabIconPath;
            Sprite emblem;

            if (!string.IsNullOrWhiteSpace(iconPath))
            {
                // The weapon sheet's grid lives on its asset now; the emblem is its first cell.
                var weaponSheet = _controller.ActiveTabIconIsWeaponSheet
                    ? Heartforge.Gameplay.Shared.SpriteSheetData.Find("SpriteSheet_WeaponIcons")
                    : null;
                emblem = weaponSheet != null
                    ? weaponSheet.LoadCell(0)
                    : Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(iconPath);
            }
            else
            {
                var branch = _controller.ActiveBranchIndex;
                emblem = branch >= 0 && branch < _branchSprites.Length ? _branchSprites[branch] : null;
            }

            _branchEmblem.sprite = emblem;
            _branchEmblem.enabled = emblem != null;
            RefreshTabs();

            if (_inputReader == null)
            {
                _inputReader = ResolveInputReader();
            }

            _footerText.text = _controller.FooterGlyphs(_inputReader);

            // Four views, one details column: the Map, the card shelf on Unlocks, the item list on
            // Upgrades, the plain list on Ascension and Quests.
            var graphTab = _controller.IsSkillBranchTabActive;
            var shelfTab = _controller.IsShelfTabActive;
            var upgradesTab = _controller.IsUpgradesTabActive;
            _scrollRect.gameObject.SetActive(!graphTab && !shelfTab && !upgradesTab);
            _upgrades.SetVisible(upgradesTab);
            _shelf.SetVisible(shelfTab);
            _summaryText.gameObject.SetActive(false);
            _graphArea.gameObject.SetActive(graphTab);
            _detailsColumn.gameObject.SetActive(true);
            RefreshClassRow(graphTab);

            if (graphTab)
            {
                ClearRows();
                RefreshSkillGraph();
            }
            else
            {
                _skillGraph?.Clear();
                _mapShown = false;

                if (upgradesTab)
                {
                    ClearRows();
                    _upgrades.Refresh(_controller);
                }
                else if (shelfTab)
                {
                    ClearRows();
                    _shelf.Refresh(_controller.Rows, ResolveStateColor);
                }
                else
                {
                    RebuildRows();
                }
            }

            RefreshNodeDetails();

            UIManager.NotifyPanelChanged(_managedPanel);
        }

        // One label per tab, laid out by its own width, so each is a click target (playtest
        // 2026-09-29: "the Progression tabs are not clickable").
        private void RefreshTabs()
        {
            var names = _controller.TabNames;

            while (_tabLabels.Count < names.Count)
            {
                var label = CreateText("Tab" + _tabLabels.Count, _tabsRoot, TabFontSize, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
                var rect = label.rectTransform;
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 0.5f);
                _tabLabels.Add(label);
            }

            var x = 0f;
            var idle = _skinData != null ? _skinData.IdleLabelColor : Color.white;

            for (var index = 0; index < _tabLabels.Count; index++)
            {
                var label = _tabLabels[index];
                var visible = index < names.Count;
                label.gameObject.SetActive(visible);

                if (!visible)
                {
                    continue;
                }

                var active = index == _controller.ActiveTabIndex;
                label.text = names[index];
                label.color = active ? ActiveTabColor : idle;
                var width = label.preferredWidth + 8f;
                label.rectTransform.sizeDelta = new Vector2(width, 0f);
                label.rectTransform.anchoredPosition = new Vector2(x, 0f);

                // P4-1: a green count where something can be bought right now.
                var count = _controller.BuyableCount(index);
                var badge = EnsureTabBadge(label);
                badge.gameObject.SetActive(count > 0);

                if (count > 0)
                {
                    badge.GetComponentInChildren<Text>().text = count.ToString();
                    width += 22f;
                }

                if (active)
                {
                    var underline = _tabUnderline.rectTransform;
                    underline.anchorMin = new Vector2(0f, 0f);
                    underline.anchorMax = new Vector2(0f, 0f);
                    underline.pivot = new Vector2(0f, 0f);
                    underline.sizeDelta = new Vector2(width - 8f, 3f);
                    underline.anchoredPosition = new Vector2(x, -2f);
                }

                x += width + TabSpacing;
            }
        }

        private Image EnsureTabBadge(Text label)
        {
            var existing = label.transform.Find("Badge");

            if (existing != null)
            {
                return existing.GetComponent<Image>();
            }

            var badge = CreateImage("Badge", label.rectTransform, Heartforge.UI.Cards.CardFaceSprites.Disc, BadgeColor, Image.Type.Simple);
            badge.raycastTarget = false;
            var rect = badge.rectTransform;
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 8f);
            rect.sizeDelta = new Vector2(22f, 22f);
            var text = CreateText("Count", rect, 14, FontStyle.Bold, new Color(0.04f, 0.16f, 0.07f, 1f), TextAnchor.MiddleCenter);
            StretchToParent(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return badge;
        }

        private void RefreshSkillGraph()
        {
            if (_skillGraph == null)
            {
                _skillGraph = gameObject.AddComponent<SkillTree.SkillTreeGraphPresenter>();
            }

            var tree = _controller.ActiveSkillTree;
            _controller.TryGetSelectedGraphNode(out var selectedBranch, out var selectedKey, out var selectedSub);
            _skillGraph.Build(_graphArea, tree, _controller.SkillSaveData, selectedBranch, selectedKey, selectedSub);
            _mapView.Bind(_skillGraph.Root, _skillGraph.MeasureTree(tree));

            // The stick's selection is followed; the mouse's is not. Opening the Map snaps.
            var snap = !_mapShown;
            _mapShown = true;

            if (!_selectionFromPointer && _controller.TryGetSelectedGraphPosition(out var position))
            {
                _mapView.Follow(position, snap);
            }
            else if (snap)
            {
                _mapView.Follow(Vector2.zero, true);
            }
        }

        // PROGRESSION_SCREEN P1-1: the same column on every tab - name, rank, what the next rank
        // gives, what the tree adds up to, the price as a chip, and the button.
        private void RefreshNodeDetails()
        {
            var detail = _controller.SelectedDetail;
            var state = _controller.SelectedState;
            _detailTitle.text = detail.Title.Length > 0 ? detail.Title : _controller.SelectedLabel;
            _detailIcon.sprite = detail.HasStat ? Heartforge.UI.Cards.CardStatIconAtlas.Resolve(detail.Stat) : null;
            _detailIcon.enabled = _detailIcon.sprite != null;
            _detailTitle.rectTransform.offsetMin = new Vector2(_detailIcon.enabled ? 72f : 20f, _detailTitle.rectTransform.offsetMin.y);

            _detailRank.text = detail.MaxRank > 0
                ? BuildRankPips(detail.Rank, detail.MaxRank) + "   " + LocalizationService.Resolve("rank ", "Rang ") + detail.Rank + " / " + detail.MaxRank
                : detail.MaxRank < 0 ? LocalizationService.Resolve("rank ", "Rang ") + detail.Rank + LocalizationService.Resolve("  ·  repeatable", "  ·  wiederholbar") : string.Empty;

            // The state word only when it says something the price does not.
            var showState = !detail.CanBuy && state != MetaProgressionRouteTargetController.RowState.Header;
            _detailStatus.text = showState ? _controller.SelectedStatus : string.Empty;
            _detailStatus.color = ResolveStateColor(state, true, false);

            var hasNext = detail.HasNext && detail.EffectLabel.Length > 0;
            _detailNextLabel.text = hasNext ? LocalizationService.Resolve("Next rank", "Nächster Rang") : string.Empty;
            _detailNext.text = hasNext ? Capitalize(detail.EffectLabel) + "  " + detail.Now + "  →  " + detail.Next : (detail.Now.Length > 0 && detail.EffectLabel.Length > 0 ? Capitalize(detail.EffectLabel) + "  " + detail.Now : string.Empty);
            _detailTotalLabel.text = detail.HasTotal ? detail.TotalLabel : string.Empty;
            _detailTotal.text = detail.HasTotal
                ? Capitalize(detail.EffectLabel) + "  " + detail.TotalNow + (detail.TotalNext.Length > 0 ? "  →  " + detail.TotalNext : string.Empty)
                : string.Empty;

            _detailBody.text = ComposeBody(MenuKit.Worse);

            // The description follows the last line that holds something: an Unlock has no rank or
            // totals, and at a fixed height its sentence sat half a column below its name (first
            // capture, 2026-10-22).
            var bodyTop = _detailTotal.text.Length > 0 ? -288f
                : _detailNext.text.Length > 0 ? -228f
                : _detailStatus.text.Length > 0 ? -166f
                : _detailRank.text.Length > 0 ? -134f
                : -104f;
            _detailBody.rectTransform.offsetMax = new Vector2(_detailBody.rectTransform.offsetMax.x, bodyTop);

            var showCost = detail.HasCost;
            _costChip.gameObject.SetActive(showCost);
            _costMissing.gameObject.SetActive(showCost && !detail.IsAffordable);
            _actionText.gameObject.SetActive(showCost || state == MetaProgressionRouteTargetController.RowState.Action);

            if (_costChip.sprite == null)
            {
                _costChip.sprite = Heartforge.UI.Cards.CardFaceSprites.Plate;
                _costChipFill.sprite = Heartforge.UI.Cards.CardFaceSprites.Plate;
            }

            if (showCost)
            {
                var tone = detail.IsAffordable ? AffordableColor : MissingColor;
                _costChip.color = tone;
                _costText.color = tone;
                _costText.text = detail.Cost + " " + detail.CostUnit;
                _costMissing.text = LocalizationService.Resolve("need " + detail.Missing + " more", "fehlen noch " + detail.Missing);
            }

            _actionText.text = Heartforge.UI.Cards.CardScreenGlyphs.ConfirmKey(_inputReader)
                + (state == MetaProgressionRouteTargetController.RowState.Action
                    ? (_controller.IsUpgradesTabActive ? LocalizationService.Resolve(" Upgrades", " Verbesserungen") : string.Empty) : LocalizationService.Resolve(" Buy", " Kaufen"));
            _actionText.rectTransform.offsetMin = new Vector2(showCost ? 224f : 20f, _actionText.rectTransform.offsetMin.y);

            var respecRow = _controller.RespecRowIndex;
            var rows = _controller.Rows;
            var hasRespec = respecRow >= 0 && respecRow < rows.Count;
            _respecButton.gameObject.SetActive(hasRespec);

            if (!hasRespec)
            {
                return;
            }

            var selected = _controller.SelectedRow == respecRow;
            _respecButton.color = selected ? RespecSelectedTint : RespecIdleTint;
            _respecLabel.text = rows[respecRow].Label + "\n<size=15>" + rows[respecRow].StatusLabel + "</size>";
            _respecLabel.supportRichText = true;
            _respecLabel.color = rows[respecRow].State == MetaProgressionRouteTargetController.RowState.Locked ? LockedRowColor : Color.white;
        }

        // The description, why it cannot be bought in red (M1), and the last purchase message in amber.
        private string ComposeBody(Color reasonColor)
        {
            var reason = _controller.SelectedReason;
            var message = _controller.StatusMessage;
            return _controller.SelectedDescription
                + (reason.Length > 0 ? "\n<color=#" + ColorUtility.ToHtmlStringRGB(reasonColor) + ">" + reason + "</color>" : string.Empty)
                + (string.IsNullOrEmpty(message) ? string.Empty : "\n<color=#FFC75A>" + message + "</color>");
        }

        // One chip per class, the shown one lit; a locked class greyed with how to unlock it.
        private void RefreshClassRow(bool graphTab)
        {
            var classes = _controller.MapClasses;
            var visible = graphTab && classes != null && classes.Length > 1;
            _classRow.gameObject.SetActive(visible);

            if (!visible)
            {
                return;
            }

            while (_classChips.Count < classes.Length)
            {
                var plate = CreateImage("Class" + _classChips.Count, _classRow, Heartforge.UI.Cards.CardFaceSprites.Plate, ChipPlateColor, Image.Type.Sliced);
                plate.raycastTarget = false;
                plate.pixelsPerUnitMultiplier = 1.4f;
                var name = CreateText("Name", plate.rectTransform, 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                StretchToParent(name.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -4f));
                var hint = CreateText("Hint", plate.rectTransform, 12, FontStyle.Normal, LockedRowColor, TextAnchor.LowerCenter);
                hint.horizontalOverflow = HorizontalWrapMode.Wrap;
                hint.resizeTextForBestFit = true;
                hint.resizeTextMinSize = 9;
                hint.resizeTextMaxSize = 12;
                StretchToParent(hint.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 3f), new Vector2(-6f, -26f));
                _classChips.Add(plate);
            }

            var shown = _controller.MapClassIndex;
            var idle = _skinData != null ? _skinData.IdleLabelColor : Color.white;

            for (var index = 0; index < _classChips.Count; index++)
            {
                var chip = _classChips[index];
                var character = index < classes.Length ? classes[index] : null;
                chip.gameObject.SetActive(character != null);

                if (character == null)
                {
                    continue;
                }

                var rect = chip.rectTransform;
                rect.anchorMin = new Vector2(index / (float)classes.Length, 0f);
                rect.anchorMax = new Vector2((index + 1) / (float)classes.Length, 1f);
                rect.offsetMin = new Vector2(4f, 0f);
                rect.offsetMax = new Vector2(-4f, 0f);

                var unlocked = _controller.IsMapClassUnlocked(index);
                var name = chip.transform.Find("Name").GetComponent<Text>();
                var hint = chip.transform.Find("Hint").GetComponent<Text>();
                chip.color = index == shown ? SelectedClassPlate : ChipPlateColor;
                name.text = character.DisplayName;
                name.color = index == shown ? ActiveTabColor : unlocked ? idle : LockedRowColor;
                name.alignment = unlocked ? TextAnchor.MiddleCenter : TextAnchor.UpperCenter;
                hint.text = unlocked ? string.Empty : LocalizationService.Resolve("Unlock: ", "Freischalten: ") + character.UnlockHint;
            }
        }

        private HeaderChip BuildChip(string name, float left, float width, string iconPath)
        {
            var plate = CreateImage(name, _panelRect, Heartforge.UI.Cards.CardFaceSprites.Plate, ChipPlateColor, Image.Type.Sliced);
            plate.raycastTarget = false;
            plate.pixelsPerUnitMultiplier = 1.4f;
            var rect = plate.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(left, HeaderY - 4f);
            rect.sizeDelta = new Vector2(width, 52f);
            var textLeft = 16f;

            if (!string.IsNullOrEmpty(iconPath))
            {
                var icon = CreateImage("Icon", rect, Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(iconPath), Color.white, Image.Type.Simple);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                var iconRect = icon.rectTransform;
                iconRect.anchorMin = new Vector2(0f, 0.5f);
                iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.anchoredPosition = new Vector2(10f, 0f);
                iconRect.sizeDelta = new Vector2(34f, 34f);
                textLeft = 52f;
            }

            var value = CreateText("Value", rect, 23, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            StretchToParent(value.rectTransform, Vector2.zero, Vector2.one, new Vector2(textLeft, 18f), new Vector2(-10f, -3f));
            var caption = CreateText("Caption", rect, 13, FontStyle.Normal, _skinData != null ? _skinData.StatusLabelColor : Color.white, TextAnchor.LowerLeft);
            StretchToParent(caption.rectTransform, Vector2.zero, Vector2.one, new Vector2(textLeft, 3f), new Vector2(-10f, -30f));
            var chip = new HeaderChip { Root = rect, Value = value, Caption = caption };
            _chips.Add(chip);
            return chip;
        }

        private void RefreshChips()
        {
            if (_chips.Count < 4)
            {
                return;
            }

            _chips[0].Value.text = _controller.AlloyBalance.ToString();
            _chips[0].Caption.text = _controller.AlloyName;
            _chips[1].Value.text = _controller.SkillPointBalance.ToString();
            _chips[1].Caption.text = _controller.SkillPointCaption;
            _chips[2].Value.text = _controller.LevelTitle;
            _chips[2].Value.color = new Color(1f, 0.82f, 0.45f, 1f);
            _chips[2].Caption.text = string.Empty;
            _levelBarFill.rectTransform.anchorMax = new Vector2(_controller.LevelProgress, 1f);
            _chips[3].Root.gameObject.SetActive(_controller.HasAscensionPoints);
            _chips[3].Value.text = _controller.AscensionPointBalance.ToString();
            _chips[3].Caption.text = LocalizationService.Resolve("Ascension Points", "Aufstiegspunkte");
        }

        // The menu scene's own reader decides the glyphs (MainMenu and the gameplay scene each carry one).
        private Heartforge.Input.IInputReader ResolveInputReader()
        {
            var readers = FindObjectsByType<Heartforge.Input.HeartforgeInputReader>(FindObjectsSortMode.None);

            foreach (var reader in readers)
            {
                if (reader.gameObject.scene == gameObject.scene)
                {
                    return reader;
                }
            }

            return readers.Length > 0 ? readers[0] : null;
        }

        private static string BuildRankPips(int rank, int maxRank)
        {
            var pips = "<color=#FFC75A>";

            for (var index = 0; index < maxRank && index < 10; index++)
            {
                if (index == rank)
                {
                    pips += "</color><color=#4A5262>";
                }

                pips += "●";
            }

            return pips + "</color>";
        }

        private static string Capitalize(string text)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        private void ClearRows()
        {
            _rowTexts.Clear();

            for (var index = _rowLayout.transform.childCount - 1; index >= 0; index--)
            {
                var child = _rowLayout.transform.GetChild(index);

                if (Application.isPlaying)
                {
                    // Destroy is deferred to the end of the frame, and ProceduralUIFactory reuses a
                    // child it finds by name - so without this the rebuilt rows attach to the doomed
                    // ones and vanish with them (the Progression screen rendered no rows at all).
                    child.name = child.name + "_Discarded";
                    child.gameObject.SetActive(false);
                    child.SetParent(null, false);
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }

        private void RebuildRows()
        {
            ClearRows();

            var rows = _controller.Rows;
            RectTransform selectedRowRect = null;

            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                var color = ResolveStateColor(row.State, row.IsSelected, row.IsUnlocked);
                var rowText = CreateText("Row" + index, _rowLayout.transform as RectTransform, RowFontSize, row.IsUnlocked ? FontStyle.Italic : FontStyle.Normal, color, TextAnchor.MiddleLeft);
                rowText.supportRichText = true;
                rowText.text = (row.IsSelected ? "> " : "   ") + row.Label;
                rowText.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

                // Status (price, rank, Locked/Owned) in its own right-aligned column, so prices
                // line up and a long label can never push the price off the row.
                var statusText = CreateText("Status", rowText.rectTransform, RowFontSize, FontStyle.Bold, color, TextAnchor.MiddleRight);
                StretchToParent(statusText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                statusText.text = row.StatusLabel;
                _rowTexts.Add(rowText);

                if (row.IsSelected)
                {
                    selectedRowRect = rowText.rectTransform;
                }
            }

            if (selectedRowRect != null)
            {
                ScrollToShow(selectedRowRect);
            }
        }

        private void ScrollToShow(RectTransform rowRect)
        {
            UIScrollUtility.ScrollToShow(_scrollRect, rowRect);
        }

        private Color ResolveStateColor(MetaProgressionRouteTargetController.RowState state, bool isSelected, bool isUnlocked)
        {
            // Progression.md UI: "Unaffordable nodes are visibly distinct from locked ones."
            switch (state)
            {
                case MetaProgressionRouteTargetController.RowState.Header:
                    return HeaderRowColor;
                case MetaProgressionRouteTargetController.RowState.Locked:
                    return LockedRowColor;
                case MetaProgressionRouteTargetController.RowState.Unaffordable:
                    return isSelected ? Color.Lerp(UnaffordableRowColor, Color.white, 0.35f) : UnaffordableRowColor;
            }

            if (isUnlocked)
            {
                return _skinData != null ? _skinData.StatusLabelColor : Color.white;
            }

            return isSelected
                ? (_skinData != null ? _skinData.SelectedLabelColor : Color.white)
                : (_skinData != null ? _skinData.IdleLabelColor : Color.white);
        }

        private Text CreateText(string name, RectTransform parent, int fontSize, FontStyle fontStyle, Color color, TextAnchor anchor)
        {
            return ProceduralUIBuilder.CreateText(name, parent, fontSize, fontStyle, anchor, color, _font);
        }

        private static Image CreateImage(string name, RectTransform parent, Sprite sprite, Color color, Image.Type imageType)
        {
            return ProceduralUIBuilder.CreateImage(name, parent, sprite, color, imageType);
        }

        private static Sprite CreateRuntimeSprite(Texture2D texture, Vector4 border)
        {
            if (texture == null)
            {
                return null;
            }

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.DontSaveInEditor;
            return sprite;
        }

        private RectTransform EnsurePresenterRoot(string childName)
        {
            var childTransform = transform.Find(childName);

            if (childTransform == null)
            {
                var childObject = new GameObject(childName, typeof(RectTransform));
                childObject.transform.SetParent(transform, false);
                childTransform = childObject.transform;
            }

            var rectTransform = childTransform as RectTransform;

            if (rectTransform == null)
            {
                rectTransform = childTransform.gameObject.AddComponent<RectTransform>();
            }

            StretchToParent(rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return rectTransform;
        }

        private static Image.Type ResolvePanelType(Sprite sprite)
        {
            return sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        }

        private static Font ResolveFont()
        {
            return Heartforge.UI.UIFontResolver.Resolve();
        }

        private static void StretchToParent(RectTransform rectTransform, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.offsetMin = offsetMin;
            rectTransform.offsetMax = offsetMax;
        }

        private static void SetAnchoredBox(RectTransform rectTransform, Vector2 anchor, Vector2 anchoredPosition, Vector2 size)
        {
            rectTransform.anchorMin = anchor;
            rectTransform.anchorMax = anchor;
            rectTransform.pivot = new Vector2(anchor.x, anchor.y);
            rectTransform.anchoredPosition = anchoredPosition;
            rectTransform.sizeDelta = size;
        }

        private void RegisterWithUIManager()
        {
            _managedPanel = UIManager.RegisterPanel(_presenterRoot, "meta_progression_panel", UIPanelLayer.BlockingOverlay, true, true, _canvasGroup);
        }
    }
}
