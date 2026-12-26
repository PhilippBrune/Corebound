using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using Heartforge.Input;
using Heartforge.UI;
using Heartforge.UI.Cards;
using Heartforge.UI.MainMenu;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Settings
{
    // MAIN_MENU_2026-10-26 P4-1, Settings in the shared route panel: the frame and size of New Run,
    // Profiles and Records, tabs as chips, each option a row with a slider, on/off chips or a
    // choice between arrows, what the selected option does and its default beside the list, a
    // reset row, and Apply / Cancel as glyph buttons.
    public sealed class SettingsRouteTargetPresenter : MonoBehaviour
    {
        private static readonly Vector2 PanelSize = new Vector2(1800f, 1020f);
        private const float FrameScale = 1.6f;
        private const float Side = 165f;
        private const float RowsTop = 300f;
        private const float RowWidth = 900f;
        private const float RowHeight = 64f;
        private const float RowGap = 12f;
        private const float ControlLeft = 400f;
        private const float TrackWidth = 300f;
        private const float DetailLeft = 1110f;
        private const float DetailWidth = 525f;
        private const float BottomTop = 862f;
        // Playtest 0.2.0: Accessibility's ninth row ran into the hint bar. Six rows show at once and
        // the window scrolls with the selection; the Reset button stays right under the last one.
        private const int VisibleRows = 6;
        private const float ListHeight = VisibleRows * (RowHeight + RowGap) - RowGap;
        private const float ScrollColumnLeft = Side + RowWidth + 6f;
        private const float ScrollColumnWidth = 34f;
        private const float ScrollTrackWidth = 10f;
        private const float ScrollTrackLeft = ScrollColumnLeft + (ScrollColumnWidth - ScrollTrackWidth) * 0.5f;
        // The sample sits under the description and above the default line of the detail well.
        private const float PreviewTop = RowsTop + 222f;
        private const float PreviewHeight = 126f;
        private const int RampSteps = 9;
        private const string QualityPreviewPath = "Assets/Art/UI/Settings/quality_preview_";
        private static readonly string[] QualityPreviewNames = { "low", "medium", "high" };

        [SerializeField] private MainMenuSkinData _skinData;
        [SerializeField] private SettingsRouteTargetController _controller;

        private readonly List<MenuKit.Chip> _tabs = new List<MenuKit.Chip>();
        private readonly List<Row> _rows = new List<Row>();

        private RectTransform _presenterRoot;
        private CanvasGroup _canvasGroup;
        private RectTransform _overlayRect;
        private RectTransform _panelRect;
        private RectTransform _content;
        private Text _titleText;
        private Text _summaryText;
        private Text _detailTitle;
        private Text _detailText;
        private Text _detailDefault;
        private Button _reset;
        private Button _apply;
        private Button _cancel;
        private Text _glyphs;
        private RectTransform _scrollHit;
        private Image _scrollTrack;
        private Image _scrollThumb;
        private float _wheel;
        private int _scroll;
        private RectTransform _hudSample;
        private Text _hudSampleLabel;
        private RectTransform _brightnessSample;
        private Text _brightnessSampleLabel;
        private Image _qualitySample;
        private int _qualitySampleIndex = -1;
        private Font _font;
        private Sprite _frameSprite;
        private UIManagedPanel _managedPanel;
        private IInputReader _inputReader;
        private Vector2 _lastPointer;

        // The pause menu's Settings tab (OTHER_MENUS P1-1): built at runtime in the run scene, so the
        // controller arrives here rather than through the scene.
        public void Bind(SettingsRouteTargetController controller)
        {
            _controller = controller;
            _controller.TargetChanged += Refresh;
            Refresh();
        }

        private void Awake()
        {
            _font = UIFontResolver.Resolve();
            _frameSprite = _skinData != null && _skinData.RoutePanelFrameTexture != null
                ? CreateRuntimeSprite(_skinData.RoutePanelFrameTexture, _skinData.RoutePanelFrameBorder)
                : _skinData != null ? CreateRuntimeSprite(_skinData.ButtonFrameTexture, _skinData.ButtonFrameBorder) : null;
            BuildPanel();
            RegisterWithUIManager();
            Refresh();
        }

        private void OnEnable()
        {
            if (_controller != null)
            {
                _controller.TargetChanged += Refresh;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (_controller != null)
            {
                _controller.TargetChanged -= Refresh;
            }
        }

        private void OnDestroy()
        {
            if (_frameSprite != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_frameSprite);
                }
                else
                {
                    DestroyImmediate(_frameSprite);
                }
            }

            UIManager.UnregisterPanel(_managedPanel);
        }

        private void BuildPanel()
        {
            _presenterRoot = EnsurePresenterRoot("SettingsRoutePresenterRoot");
            _canvasGroup = _presenterRoot.gameObject.GetOrAdd<CanvasGroup>();

            var overlay = ProceduralUIBuilder.CreateImage("Overlay", _presenterRoot, null, new Color(0.02f, 0.04f, 0.06f, 0.78f), Image.Type.Simple);
            _overlayRect = overlay.rectTransform;
            MenuKit.Stretch(_overlayRect);

            // Without a skin (the run scene) the shared route frame stands in.
            var frame = _frameSprite != null ? _frameSprite : MenuKit.RouteFrame;
            var tint = _skinData == null ? MenuKit.RouteFrameTint : _skinData.RoutePanelFrameTexture != null ? _skinData.RoutePanelFrameTint : _skinData.SelectedFrameTint;
            var panel = ProceduralUIBuilder.CreateImage("Panel", _presenterRoot, frame, tint, frame != null ? Image.Type.Sliced : Image.Type.Simple);
            panel.pixelsPerUnitMultiplier = FrameScale;
            _panelRect = panel.rectTransform;
            _panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRect.pivot = new Vector2(0.5f, 0.5f);
            _panelRect.anchoredPosition = Vector2.zero;
            _panelRect.sizeDelta = PanelSize;
            _content = MenuKit.AddGroup(_panelRect, "SettingsContent");

            var titleColor = _skinData != null ? _skinData.SelectedLabelColor : MenuKit.Accent;
            _titleText = MenuKit.AddText(_content, _font, 42, FontStyle.Bold, TextAnchor.MiddleLeft, titleColor, Side, 105f, 1000f, 60f);
            _summaryText = MenuKit.AddText(_content, _font, 22, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Secondary, Side, 170f, 1400f, 36f);

            for (var index = 0; index < VisibleRows; index++)
            {
                _rows.Add(new Row(this, _content, RowsTop + index * (RowHeight + RowGap)));
            }

            BuildScrollbar();

            MenuKit.AddWell(_content, DetailLeft, RowsTop, DetailWidth, 420f, out _);
            _detailTitle = MenuKit.AddText(_content, _font, 26, FontStyle.Bold, TextAnchor.UpperLeft, MenuKit.Ink, DetailLeft + 30f, RowsTop + 26f, DetailWidth - 60f, 36f);
            _detailText = MenuKit.AddText(_content, _font, 20, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, DetailLeft + 30f, RowsTop + 76f, DetailWidth - 60f, 220f);
            _detailText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _detailDefault = MenuKit.AddText(_content, _font, 19, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Dim, DetailLeft + 30f, RowsTop + 360f, DetailWidth - 60f, 30f);
            BuildPreview();

            _reset = new Button(this, _content, Side, BottomTop, 470f);
            _apply = new Button(this, _content, DetailLeft, BottomTop, 255f);
            _cancel = new Button(this, _content, DetailLeft + 270f, BottomTop, 255f);
            _glyphs = MenuKit.AddText(_content, _font, 20, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, Side, BottomTop, RowWidth, 56f);
        }

        // Playtest 2026-12-09 D-5: a track and thumb where the ▲ / ▼ hints were, so the mouse sees
        // how far the list goes and can page it; the column is the click area.
        private void BuildScrollbar()
        {
            _scrollHit = MenuKit.AddGroup(_content, "SettingsScroll");
            MenuKit.Place(_scrollHit, ScrollColumnLeft, RowsTop, ScrollColumnWidth, ListHeight);
            _scrollTrack = MenuKit.AddImage(_scrollHit, CardFaceSprites.Plate, new Color(0.2f, 0.24f, 0.31f, 1f));
            MenuKit.Place(_scrollTrack.rectTransform, ScrollTrackLeft - ScrollColumnLeft, 0f, ScrollTrackWidth, ListHeight);
            _scrollThumb = MenuKit.AddImage(_scrollHit, CardFaceSprites.Plate, MenuKit.Secondary);
        }

        // Playtest 2026-12-09 D-2: one sample under the description, for the options whose effect
        // is easier seen than read. Built once; only the selected option's sample shows.
        private void BuildPreview()
        {
            var left = DetailLeft + 30f;
            var width = DetailWidth - 60f;

            _hudSample = MenuKit.AddGroup(_content, "HudScaleSample");
            MenuKit.Place(_hudSample, left, PreviewTop, 230f, 80f);
            MenuKit.AddWell(_hudSample, 0f, 0f, 230f, 80f, out _);
            _hudSampleLabel = Text(_hudSample, 18, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, 16f, 8f, 198f, 28f);
            var bar = MenuKit.AddImage(_hudSample, CardFaceSprites.Plate, new Color(0.2f, 0.24f, 0.31f, 1f));
            MenuKit.Place(bar.rectTransform, 16f, 46f, 198f, 14f);
            var fill = MenuKit.AddImage(_hudSample, CardFaceSprites.Plate, MenuKit.Worse);
            MenuKit.Place(fill.rectTransform, 16f, 46f, 198f * 0.8f, 14f);

            _brightnessSample = MenuKit.AddGroup(_content, "BrightnessSample");
            MenuKit.Place(_brightnessSample, left, PreviewTop, width, PreviewHeight);
            var step = width / RampSteps;

            for (var index = 0; index < RampSteps; index++)
            {
                var grey = index / (RampSteps - 1f);
                var swatch = MenuKit.AddImage(_brightnessSample, null, new Color(grey, grey, grey, 1f));
                MenuKit.Place(swatch.rectTransform, index * step, 0f, step, 60f);
            }

            _brightnessSampleLabel = Text(_brightnessSample, 18, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, 0f, 70f, width, 50f);
            _brightnessSampleLabel.horizontalOverflow = HorizontalWrapMode.Wrap;

            _qualitySample = MenuKit.AddImage(_content, null, Color.white);
            _qualitySample.preserveAspect = true;
            MenuKit.Place(_qualitySample.rectTransform, left, PreviewTop, width, PreviewHeight);
        }

        private void RefreshPreview()
        {
            var hasValue = _controller.TryGetSelectedValue(out var key, out var value);
            var hud = hasValue && key == SettingsOptionKey.HudScale;
            var brightness = hasValue && key == SettingsOptionKey.Brightness;
            _hudSample.gameObject.SetActive(hud);
            _brightnessSample.gameObject.SetActive(brightness);

            if (hud)
            {
                _hudSample.localScale = new Vector3(value, value, 1f);
                _hudSampleLabel.text = LocalizationService.Resolve("Health  120 / 150", "Leben  120 / 150");
            }

            if (brightness)
            {
                _brightnessSampleLabel.text = LocalizationService.Resolve(
                    "Set it so the two darkest steps can just be told apart.",
                    "Stell es so ein, dass du die beiden dunkelsten Stufen gerade noch unterscheidest.");
            }

            ShowQualitySample(hasValue && key == SettingsOptionKey.QualityPreset ? Mathf.RoundToInt(value) : -1);
        }

        // Asset 160 (delivered 2026-12-14); a missing file hides the slot and the text carries it.
        private void ShowQualitySample(int index)
        {
            if (index != _qualitySampleIndex)
            {
                _qualitySampleIndex = index;
                _qualitySample.sprite = index >= 0 && index < QualityPreviewNames.Length
                    ? DebugSpriteFactory.LoadProjectSprite(QualityPreviewPath + QualityPreviewNames[index] + ".png")
                    : null;
            }

            _qualitySample.gameObject.SetActive(_qualitySample.sprite != null);
        }

        // Thumb top and height as fractions of the track.
        public static Vector2 ScrollThumb(int scroll, int rows, int visible)
        {
            return rows <= visible ? new Vector2(0f, 1f) : new Vector2((float)scroll / rows, (float)visible / rows);
        }

        // The wheel and the track move the window; the selection follows only as far as it must to
        // stay in view, which is what keeps Refresh from snapping the window back.
        public static int ScrollTarget(int scroll, int rows, int visible) => Mathf.Clamp(scroll, 0, Mathf.Max(0, rows - visible));

        private void ScrollTo(int scroll)
        {
            var rows = _controller.Rows.Count;
            _scroll = ScrollTarget(scroll, rows, VisibleRows);
            var keep = _controller.ResetFocused ? rows - 1 : _controller.SelectedOptionIndex;
            var target = Mathf.Clamp(keep, _scroll, _scroll + VisibleRows - 1);

            if (target == keep || !_controller.TrySelectOption(target))
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            var isVisible = _controller != null && _controller.IsOpen;
            _canvasGroup.alpha = isVisible ? 1f : 0f;
            _canvasGroup.blocksRaycasts = isVisible;
            _canvasGroup.interactable = isVisible;

            if (!isVisible)
            {
                return;
            }

            _overlayRect.SetAsLastSibling();
            _panelRect.SetAsLastSibling();
            if (_inputReader == null)
            {
                _inputReader = ResolveInputReader();
            }

            _titleText.text = _controller.Title;
            _summaryText.text = _controller.Summary;
            RefreshTabs();

            var rows = _controller.Rows;
            var selected = _controller.ResetFocused ? rows.Count - 1 : _controller.SelectedOptionIndex;
            _scroll = Mathf.Clamp(_scroll, Mathf.Max(0, selected - VisibleRows + 1), Mathf.Max(0, Mathf.Min(selected, rows.Count - VisibleRows)));

            for (var index = 0; index < _rows.Count; index++)
            {
                var option = _scroll + index;
                _rows[index].Show(option < rows.Count ? rows[option] : (SettingsRouteTargetController.OptionRow?)null);
            }

            _scrollHit.gameObject.SetActive(rows.Count > VisibleRows);
            var thumb = ScrollThumb(_scroll, rows.Count, VisibleRows);
            MenuKit.Place(_scrollThumb.rectTransform, ScrollTrackLeft - ScrollColumnLeft, ListHeight * thumb.x, ScrollTrackWidth, ListHeight * thumb.y);

            _detailTitle.text = _controller.SelectedTitle;
            _detailText.text = _controller.SelectedDescription;
            _detailDefault.text = _controller.SelectedDefault;
            RefreshPreview();

            var resetTop = RowsTop + Mathf.Clamp(rows.Count, 1, VisibleRows) * (RowHeight + RowGap) + 14f;
            _reset.Show(LocalizationService.Resolve("Reset this tab to defaults", "Diesen Tab auf Standard setzen"), _controller.ResetFocused, MenuKit.Secondary, resetTop);
            _apply.Show((_controller.ActionFocused ? string.Empty : CardScreenGlyphs.Key(_inputReader, "Confirm", "A", "Enter") + "  ") + LocalizationService.Resolve("Apply", "Übernehmen"), !_controller.ResetFocused && !_controller.ActionFocused, MenuKit.Ink, BottomTop);
            _cancel.Show(CardScreenGlyphs.Key(_inputReader, "Cancel", "B", "Esc") + "  " + LocalizationService.Resolve("Cancel", "Abbrechen"), false, MenuKit.Ink, BottomTop);
            _glyphs.text = CardScreenGlyphs.Join(
                CardScreenGlyphs.Key(_inputReader, "Previous", "LB", "Q") + " / " + CardScreenGlyphs.Key(_inputReader, "Next", "RB", "E") + " " + LocalizationService.Resolve("Tab", "Tab"),
                CardScreenGlyphs.Paint("▲ ▼") + " " + LocalizationService.Resolve("Option", "Option"),
                CardScreenGlyphs.CompareKey() + " " + LocalizationService.Resolve("Change", "Ändern"));
            UIManager.NotifyPanelChanged(_managedPanel);
        }

        private void RefreshTabs()
        {
            var names = _controller.TabNames;

            while (_tabs.Count < names.Count)
            {
                _tabs.Add(new MenuKit.Chip(_content, _font, 21));
            }

            var left = Side;

            for (var index = 0; index < _tabs.Count; index++)
            {
                if (index >= names.Count)
                {
                    _tabs[index].Hide();
                    continue;
                }

                var active = index == _controller.ActiveTabIndex;
                left = _tabs[index].Show(names[index], active ? MenuKit.Accent : MenuKit.Secondary, left, 226f) + 14f;
            }
        }

        // Mouse (playtest 2026-09-29: "check that I can click with the mouse everywhere"). The menu
        // canvas has no raycaster reaching this panel, so everything is hit-tested here. Hover
        // selects; a click on an arrow steps that way, on On / Off sets it, on a slider's bar sets the
        // value there. Anywhere else a click only selects the row (PLAYTEST_2026-12-17 O7: "only the
        // arrows should change the value"; the right click that stepped back went with it).
        private void Update()
        {
            if (_controller == null || !_controller.IsOpen)
            {
                return;
            }

            UIPanelFit.Fit(_panelRect, PanelSize);
            var mouse = UnityEngine.InputSystem.Mouse.current;

            if (mouse == null)
            {
                return;
            }

            var pointer = mouse.position.ReadValue();
            var moved = (pointer - _lastPointer).sqrMagnitude > 4f;
            _lastPointer = pointer;
            var leftClick = mouse.leftButton.wasPressedThisFrame;
            _apply.Hover(pointer);
            _cancel.Hover(pointer);

            // Whole notches only, so a touchpad's small per-frame values add up instead of racing.
            _wheel += UIScrollUtility.WheelToPixels(mouse.scroll.ReadValue().y) / UIScrollUtility.PixelsPerNotch;
            var notches = (int)_wheel;

            if (notches != 0)
            {
                _wheel -= notches;
                ScrollTo(_scroll - notches);
                return;
            }

            if (leftClick && MenuKit.Contains(_scrollHit, pointer))
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_scrollThumb.rectTransform, pointer, null, out var local);

                if (local.y > 0f || local.y < -_scrollThumb.rectTransform.rect.height)
                {
                    ScrollTo(_scroll + (local.y > 0f ? -VisibleRows : VisibleRows));
                }

                return;
            }

            if (!moved && !leftClick)
            {
                return;
            }

            if (leftClick && _apply.Contains(pointer))
            {
                _controller.TryApply();
                return;
            }

            if (leftClick && _cancel.Contains(pointer))
            {
                _controller.TryHandleCancel();
                return;
            }

            for (var index = 0; leftClick && index < _tabs.Count; index++)
            {
                if (_tabs[index].Contains(pointer))
                {
                    _controller.SelectTab(index);
                    return;
                }
            }

            if (_reset.Contains(pointer))
            {
                _controller.TrySelectReset();

                if (leftClick)
                {
                    _controller.TryResetTab();
                }

                return;
            }

            for (var index = 0; index < _rows.Count; index++)
            {
                if (!_rows[index].Contains(pointer))
                {
                    continue;
                }

                _controller.TrySelectOption(_scroll + index);

                if (leftClick)
                {
                    ClickRow(_rows[index], pointer);
                }

                return;
            }
        }

        private void ClickRow(Row row, Vector2 pointer)
        {
            if (_controller.ActionFocused)
            {
                if (row.OnChipContains(pointer))
                {
                    _controller.TryHandleConfirm();
                }

                return;
            }

            if (row.OnChipContains(pointer) || row.OffChipContains(pointer))
            {
                _controller.TrySetSelectedToggle(row.OnChipContains(pointer));
                return;
            }

            if (row.LeftArrowContains(pointer) || row.RightArrowContains(pointer))
            {
                _controller.TryAdjustSelected(row.LeftArrowContains(pointer) ? -1 : 1);
                return;
            }

            if (row.TryGetBarFraction(pointer, out var fraction))
            {
                _controller.TrySetSelectedFraction(fraction);
            }
        }

        private IInputReader ResolveInputReader()
        {
            IInputReader found = null;

            foreach (var reader in FindObjectsByType<HeartforgeInputReader>(FindObjectsSortMode.None))
            {
                if (reader.gameObject.scene == gameObject.scene || found == null)
                {
                    found = reader;
                }
            }

            return found;
        }

        private Text Text(RectTransform parent, int size, FontStyle style, TextAnchor anchor, Color color, float left, float top, float width, float height)
        {
            return MenuKit.AddText(parent, _font, size, style, anchor, color, left, top, width, height);
        }

        // One option: label, then a slider between arrows, On / Off chips, or a choice between
        // arrows; the value on the right for a slider.
        private sealed class Row
        {
            private readonly RectTransform _root;
            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Text _label;
            private readonly Text _left;
            private readonly Text _right;
            private readonly Image _track;
            private readonly Image _fill;
            private readonly Text _choice;
            private readonly Text _value;
            private readonly MenuKit.Chip _on;
            private readonly MenuKit.Chip _off;
            private readonly float _top;

            public Row(SettingsRouteTargetPresenter view, RectTransform parent, float top)
            {
                _top = top;
                _root = MenuKit.AddGroup(parent, "SettingRow");
                _outline = MenuKit.AddWell(_root, Side, top, RowWidth, RowHeight, out _plate);
                _label = view.Text(_root, 22, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Ink, Side + 26f, top, ControlLeft - 40f, RowHeight);
                _left = view.Text(_root, 20, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Secondary, Side + ControlLeft, top, 36f, RowHeight);
                _right = view.Text(_root, 20, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Secondary, Side + ControlLeft + TrackWidth + 52f, top, 36f, RowHeight);
                _left.text = "◄";
                _right.text = "►";
                _track = MenuKit.AddImage(_root, CardFaceSprites.Plate, new Color(0.2f, 0.24f, 0.31f, 1f));
                MenuKit.Place(_track.rectTransform, Side + ControlLeft + 44f, top + RowHeight * 0.5f - 5f, TrackWidth, 10f);
                _fill = MenuKit.AddImage(_root, CardFaceSprites.Plate, MenuKit.Secondary);
                _choice = view.Text(_root, 21, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, Side + ControlLeft + 44f, top, TrackWidth, RowHeight);
                _value = view.Text(_root, 21, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Ink, Side + RowWidth - 130f, top, 104f, RowHeight);
                _on = new MenuKit.Chip(_root, view._font, 17);
                _off = new MenuKit.Chip(_root, view._font, 17);
            }

            public void Show(SettingsRouteTargetController.OptionRow? option)
            {
                _root.gameObject.SetActive(option.HasValue);

                if (!option.HasValue)
                {
                    return;
                }

                var row = option.Value;
                var range = row.Kind == SettingsOptionKind.Range;
                var choice = row.Kind == SettingsOptionKind.Choice;
                var toggle = row.Kind == SettingsOptionKind.Toggle;
                _outline.color = row.IsSelected ? MenuKit.Accent : MenuKit.EdgeColor;
                _label.text = row.Label;
                _label.color = row.IsSelected ? MenuKit.Accent : MenuKit.Ink;
                _left.gameObject.SetActive(range || choice);
                _right.gameObject.SetActive(range || choice);
                _left.color = row.IsSelected ? MenuKit.Accent : MenuKit.Secondary;
                _right.color = _left.color;
                _track.gameObject.SetActive(range);
                _fill.gameObject.SetActive(range && row.Fill > 0.001f);
                MenuKit.Place(_fill.rectTransform, Side + ControlLeft + 44f, _top + RowHeight * 0.5f - 5f, Mathf.Max(10f, TrackWidth * row.Fill), 10f);
                _fill.color = row.IsSelected ? MenuKit.Accent : MenuKit.Secondary;
                _value.gameObject.SetActive(range);
                _value.text = row.Value;
                _choice.gameObject.SetActive(choice);
                _choice.text = row.Value;

                if (toggle)
                {
                    var next = _on.Show(SettingsText.OnOff(true), row.IsOn ? MenuKit.Better : MenuKit.Dim, Side + ControlLeft + 44f, _top + 16f);
                    _off.Show(SettingsText.OnOff(false), row.IsOn ? MenuKit.Dim : MenuKit.Worse, next + 12f, _top + 16f);
                }
                else
                {
                    _on.Hide();
                    _off.Hide();
                }

                if (row.Kind == SettingsOptionKind.Action)
                {
                    _on.Show(row.Value, row.IsSelected ? MenuKit.Accent : MenuKit.Secondary, Side + ControlLeft + 44f, _top + 16f);
                }
            }

            public bool Contains(Vector2 pointer) => _root.gameObject.activeSelf && MenuKit.Contains(_plate.rectTransform, pointer);

            public bool LeftArrowContains(Vector2 pointer) => _left.gameObject.activeSelf && MenuKit.Contains(_left.rectTransform, pointer);

            public bool RightArrowContains(Vector2 pointer) => _right.gameObject.activeSelf && MenuKit.Contains(_right.rectTransform, pointer);

            // Where along a slider's bar the pointer is, 0 to 1. The bar's width counts across the row's
            // height (the caller has already found the pointer in the row), so the 10 px track need not be hit.
            public bool TryGetBarFraction(Vector2 pointer, out float fraction)
            {
                fraction = 0f;

                if (!_track.gameObject.activeSelf)
                {
                    return false;
                }

                RectTransformUtility.ScreenPointToLocalPointInRectangle(_track.rectTransform, pointer, null, out var local);
                var rect = _track.rectTransform.rect;
                fraction = (local.x - rect.xMin) / rect.width;
                return fraction >= 0f && fraction <= 1f;
            }

            public bool OnChipContains(Vector2 pointer) => _on.Contains(pointer);

            public bool OffChipContains(Vector2 pointer) => _off.Contains(pointer);
        }

        // A well with a label: the reset row and Apply / Cancel.
        private sealed class Button
        {
            private readonly Image _plate;
            private readonly Image _outline;
            private readonly Text _label;
            private readonly float _left;
            private readonly float _width;
            private bool _focused;

            public Button(SettingsRouteTargetPresenter view, RectTransform parent, float left, float top, float width)
            {
                _left = left;
                _width = width;
                _outline = MenuKit.AddWell(parent, left, top, width, 56f, out _plate);
                _label = view.Text(parent, 21, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Ink, left, top, width, 56f);
            }

            public void Show(string label, bool focused, Color color, float top)
            {
                _focused = focused;
                _label.text = label;
                _label.color = focused ? MenuKit.Accent : color;
                _outline.color = focused ? MenuKit.Accent : MenuKit.EdgeColor;
                MenuKit.Place(_plate.rectTransform, _left, top, _width, 56f);
                MenuKit.Place(_outline.rectTransform, _left, top, _width, 56f);
                MenuKit.Place(_label.rectTransform, _left, top, _width, 56f);
            }

            public void Hover(Vector2 pointer)
            {
                _outline.color = _focused || Contains(pointer) ? MenuKit.Accent : MenuKit.EdgeColor;
            }

            public bool Contains(Vector2 pointer) => MenuKit.Contains(_plate.rectTransform, pointer);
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

            var rectTransform = childTransform.gameObject.GetOrAdd<RectTransform>();
            MenuKit.Stretch(rectTransform);
            return rectTransform;
        }

        private void RegisterWithUIManager()
        {
            _managedPanel = UIManager.RegisterPanel(_presenterRoot, "settings_panel", UIPanelLayer.BlockingOverlay, true, true, _canvasGroup);
        }
    }
}
