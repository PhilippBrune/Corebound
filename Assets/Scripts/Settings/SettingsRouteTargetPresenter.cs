using System.Collections.Generic;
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
        private Text _moreAbove;
        private Text _moreBelow;
        private int _scroll;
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

            _moreAbove = MenuKit.AddText(_content, _font, 18, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Dim, Side + RowWidth + 6f, RowsTop, 34f, RowHeight);
            _moreBelow = MenuKit.AddText(_content, _font, 18, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Dim, Side + RowWidth + 6f, RowsTop + (VisibleRows - 1) * (RowHeight + RowGap), 34f, RowHeight);
            _moreAbove.text = "▲";
            _moreBelow.text = "▼";

            MenuKit.AddWell(_content, DetailLeft, RowsTop, DetailWidth, 420f, out _);
            _detailTitle = MenuKit.AddText(_content, _font, 26, FontStyle.Bold, TextAnchor.UpperLeft, MenuKit.Ink, DetailLeft + 30f, RowsTop + 26f, DetailWidth - 60f, 36f);
            _detailText = MenuKit.AddText(_content, _font, 20, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Secondary, DetailLeft + 30f, RowsTop + 76f, DetailWidth - 60f, 220f);
            _detailText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _detailDefault = MenuKit.AddText(_content, _font, 19, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Dim, DetailLeft + 30f, RowsTop + 360f, DetailWidth - 60f, 30f);

            _reset = new Button(this, _content, Side, BottomTop, 470f);
            _apply = new Button(this, _content, DetailLeft, BottomTop, 255f);
            _cancel = new Button(this, _content, DetailLeft + 270f, BottomTop, 255f);
            _glyphs = MenuKit.AddText(_content, _font, 20, FontStyle.Normal, TextAnchor.MiddleLeft, MenuKit.Ink, Side, BottomTop, RowWidth, 56f);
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

            _moreAbove.gameObject.SetActive(_scroll > 0);
            _moreBelow.gameObject.SetActive(_scroll + VisibleRows < rows.Count);

            _detailTitle.text = _controller.SelectedTitle;
            _detailText.text = _controller.SelectedDescription;
            _detailDefault.text = _controller.SelectedDefault;

            var resetTop = RowsTop + Mathf.Clamp(rows.Count, 1, VisibleRows) * (RowHeight + RowGap) + 14f;
            _reset.Show(LocalizationService.Resolve("Reset this tab to defaults", "Diesen Tab auf Standard setzen"), _controller.ResetFocused, MenuKit.Secondary, resetTop);
            _apply.Show(CardScreenGlyphs.Key(_inputReader, "Confirm", "A", "Enter") + "  " + LocalizationService.Resolve("Apply", "Übernehmen"), !_controller.ResetFocused, MenuKit.Ink, BottomTop);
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
        // selects; a click on an arrow steps that way, on On / Off sets it, anywhere else on a row
        // steps forward - and a right click steps back.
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
            var rightClick = mouse.rightButton.wasPressedThisFrame;
            _apply.Hover(pointer);
            _cancel.Hover(pointer);

            if (!moved && !leftClick && !rightClick)
            {
                return;
            }

            if (leftClick && _apply.Contains(pointer))
            {
                _controller.TryHandleConfirm();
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

                if (rightClick)
                {
                    _controller.TryAdjustSelected(-1);
                }
                else if (leftClick)
                {
                    ClickRow(_rows[index], pointer);
                }

                return;
            }
        }

        private void ClickRow(Row row, Vector2 pointer)
        {
            if (row.OnChipContains(pointer) || row.OffChipContains(pointer))
            {
                _controller.TrySetSelectedToggle(row.OnChipContains(pointer));
                return;
            }

            _controller.TryAdjustSelected(row.LeftArrowContains(pointer) ? -1 : 1);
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
            }

            public bool Contains(Vector2 pointer) => _root.gameObject.activeSelf && MenuKit.Contains(_plate.rectTransform, pointer);

            public bool LeftArrowContains(Vector2 pointer) => _left.gameObject.activeSelf && MenuKit.Contains(_left.rectTransform, pointer);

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
