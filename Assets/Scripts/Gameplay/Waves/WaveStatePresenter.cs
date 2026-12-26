using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Shop;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Towers;
using Heartforge.Input;
using Heartforge.Settings;
using Heartforge.UI;
using Heartforge.UI.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Heartforge.Gameplay.Waves
{
    // Known debt: this single [ExecuteAlways] class mixes four separable concerns - runtime
    // procedural HUD construction, #if UNITY_EDITOR scene-authoring scaffolding, live data
    // binding/formatting, and pause/scene-transition game-flow control. 2026-09-08: the pure
    // banner-color lookup was extracted into WaveHudColorPalette since it had zero dependency on
    // this presenter's live/procedural/editor state. The remaining three concerns are each wired
    // into _service/_waveManager/scene UI object references, and this is the main gameplay HUD
    // running in the editor too via [ExecuteAlways] - a mis-split breaks visibly in the editor
    // immediately, so the rest needs Editor access to verify before splitting further.
    [ExecuteAlways]
    public sealed class WaveStatePresenter : MonoBehaviour
    {
        // Shrunk from 980x158 per playtest feedback ("HUD with player % etc should be smaller and
        // more decent") - scaled to ~65% and all the internal fixed-pixel margins below scaled by
        // the same factor so the layout stays proportional instead of the margins swallowing a
        // smaller box.
        private const float StatusPanelWidth = 640f;
        private const float StatusPanelHeight = 102f;
        // Playtest 2026-09-22 ("wave_banner.png still not in use", screenshot of two spear shapes):
        // the art WAS in use, but 9-sliced into a 760 x 84 rect. With 220/140 px borders on a
        // frame whose visible part is 943 x 387, slicing removed the whole middle and left only the
        // metal end caps. The banner now shows the cropped art unsliced at its own aspect (2.44),
        // with the text inside the art's dark screen.
        private const float BannerWidth = 520f;
        private const float BannerHeight = 213f;
        private static readonly Rect WaveBannerArtRect = new Rect(85f, 110f, 944f, 388f);

        // The art's inner dark screen, as insets from the banner edges (measured on the art).
        private static readonly Vector2 BannerTextInsetMin = new Vector2(108f, 56f);
        private static readonly Vector2 BannerTextInsetMax = new Vector2(-104f, -50f);
        private const float BannerDisplaySeconds = 1.85f;
        // The frame art (button_primary_frame.png) has a huge fixed 220px/140px (horiz/vert)
        // 9-slice border baked into its texture - any panel using it needs to be comfortably
        // bigger than 2x that border in both dimensions, or the border graphics themselves eat
        // the space text insets were leaving for content. The previous 760x260/920x320 sizes
        // left as little as 40px of clean vertical space, which is why title/body overlapped.
        private const float PausePanelWidth = 1000f;
        private const float PausePanelHeight = 500f;
        private const float FrameBorderHorizontal = 230f;
        private const float FrameBorderTop = 165f;
        private const float FrameBorderBottom = 140f;
        private const string GameplayModalTexturePath = "Assets/Art/UI/HUD/gameplay_modal_frame.png";

        [SerializeField] private WaveManager _waveManager;
        [SerializeField] private SettingsManager _settingsManager;
        [SerializeField] private Texture2D _statusPanelTexture;
        [SerializeField] private Texture2D _waveBannerTexture;
        [SerializeField] private Texture2D _modalPanelTexture;
        [SerializeField] private Vector4 _statusPanelBorder = new Vector4(220f, 140f, 220f, 140f);
        [SerializeField] private Vector4 _waveBannerBorder = new Vector4(220f, 140f, 220f, 140f);
        [SerializeField] private Vector4 _modalPanelBorder = new Vector4(220f, 140f, 220f, 140f);
        [SerializeField] private string _mainMenuSceneName = "MainMenu";
        // Deliberately NOT [SerializeField] - see CardRewardPresenter's identical fields for why:
        // cross-scene references (HUDCanvas.unity is a separate scene), always re-resolved fresh
        // via GameObject.Find() in TryBindAuthoredHud(), and [SerializeField] made Unity log
        // "Cross scene references are not supported" and null the field out on domain reload/exit
        // Play Mode.
        private RectTransform _authoredHudRoot;
        private Image _authoredStatusPanelImage;
        private Text _authoredCurrencyText;
        private Text _authoredPlayerHealthText;
        private Text _authoredCoreHealthText;
        private Text _authoredWaveText;
        private Text _authoredTowerText;
        private Text _authoredStateText;

        private Canvas _canvas;
        private RectTransform _statusPanelRect;
        private Image _bannerImage;
        private Text _bannerText;
        private Text _currencyText;
        private Text _playerHealthText;
        private Text _coreHealthText;
        private Text _towerText;
        private Text _waveText;
        private Text _stateText;
        private Image _pausePanel;
        private Text _pauseTitleText;
        private Text _pauseBodyText;
        private Font _font;
        private Sprite _statusPanelSprite;
        private Sprite _waveBannerSprite;
        private bool _builtProceduralFallback;
        private Sprite _modalPanelSprite;
        private float _bannerTimer;
        private Texture2D _runtimeLoadedModalTexture;
        private UIManagedPanel _managedPanel;

        // NOT #if UNITY_EDITOR-gated: TryBindAuthoredHud() (used by Awake()/OnEnable()/Start() at
        // real runtime, not just in-Editor) reads these. They were incorrectly gated before,
        // which would have failed to compile in an actual Standalone build despite compiling fine
        // in the Editor (UNITY_EDITOR is always defined there) - caught while adding
        // RepairAuthoredLayoutForEditorTool() below, which needed the same names.
        private const string HudCanvasName = "HUDCanvas";
        private const string HudRootName = "HUD";
        private const string HudFrameName = "HUD_Frame_Panel";
        private const string CurrencyName = "Currency";
        private const string PlayerHealthName = "PlayerHealth";
        private const string CoreHealthName = "CoreHealth";
        private const string WaveName = "Wave";
        private const string WaveBannerBackingName = "WaveLabelBanner";
        private const string CurrencyIconName = "CurrencyIcon";
        private const string CurrencyIconPath = "Assets/Art/Resources/resource_primary_icon.png";
        private const float CurrencyIconSize = 22f;
        private const string TowerInfoName = "TowerInfo";
        private const string StateInfoName = "StateInfo";

        // Entry point for Assets/Editor/AuthoredCanvasRepairTool.cs - see
        // CardRewardPresenter.RepairAuthoredLayoutForEditorTool() for why this exists. Also runs
        // EnsureOverlayWidgets() so WaveBanner/PausePanel get correctly re-parented onto the full
        // canvas (not left nested under the small HUD status box) and that gets baked into the
        // saved scene too.
        //
        // Unlike CardRewardPresenter/ShopPresenter (which build their own sprites directly inside
        // TryBindAuthoredLayout via DebugSpriteFactory), TryBindAuthoredHud() unconditionally
        // assigns _authoredStatusPanelImage.sprite = _statusPanelSprite - a field only populated
        // by CreateRuntimeSprites(), a separate step normally run earlier by EnsureInitialized().
        // Calling TryBindAuthoredHud() alone left _statusPanelSprite null and actively overwrote
        // the panel's sprite with null (the exact white-box bug this tool exists to fix) -
        // CreateRuntimeSprites() must run first.
        public bool RepairAuthoredLayoutForEditorTool()
        {
            if (_font == null)
            {
                _font = ResolveFont();
            }

            ResolveRuntimeReferences();
            CreateRuntimeSprites();
            var bound = TryBindAuthoredHud();

            if (bound)
            {
                EnsureOverlayWidgets();
            }

            return bound;
        }

        private ResourceWalletService _resourceWalletService;
        private PlayerCombatController _playerCombatController;
        private CombatHitReceiver _coreHitReceiver;
        private ShopService _shopService;
        private TowerService _towerService;
        private CardRewardController _cardRewardController;
        private CardService _cardService;
        private IInputReader _inputReader;
        private bool _hasShownStartOverlay;
        private OverlayMode _overlayMode;
        private int _pauseOverlayClosedFrame = -1;
        private InputContextData _contextBeforeOverlay;

        private enum OverlayMode
        {
            None,
            Start,
            Pause,

            // "Leave the run?" over the pause menu (OTHER_MENUS P1-1).
            Leave,

            // The run's summary, lost or won (OTHER_MENUS P2-1).
            RunEnd,

            // Story_and_Tutorial.md / playtest feedback (2026-09-16): a paused, dismiss-on-Confirm explanation
            // beat shown once per Tutorial step, owned here rather than by a second component so
            // there is still only one thing in the game that ever touches Time.timeScale.
            Tutorial,

            // D1 (PLAYTEST_2026-12-09): "End this run?" - reached from "Leave the run?" with View / I.
            EndRun
        }

        private System.Action _tutorialBeatDismissed;

        private IInputReader InputReader
        {
            get
            {
                if (_inputReader == null)
                {
                    _inputReader = Heartforge.Input.HeartforgeInputReader.FindPrimary();
                }

                return _inputReader;
            }
        }

        // See CardRewardPresenter.Awake() for the full root-cause writeup (2026-09-16 playtest:
        // HUD showed as a blank white box via MainMenu -> New Run, fine when opening SampleScene
        // directly). Calling the fallback-capable EnsureInitialized() from Awake() let
        // ResolveOrBuildHud()'s local-build fallback (BuildCanvas()) run before HUDCanvas.unity's
        // additive load completes, permanently satisfying EnsureInitialized()'s "_pausePanel !=
        // null" guard and defeating Start()'s later retry. Awake() now only attempts a bind (safe
        // no-op if the canvas is not yet loaded).
        private void Awake()
        {
            TryBindAuthoredHud();
            ApplyHudScale();
            Refresh();
        }

        // The one place guaranteed to run after HUDCanvas.unity's additive load has completed -
        // see the Awake() comment above for why the fallback-capable EnsureInitialized() must not
        // be called any earlier than this.
        private void Start()
        {
            EnsureInitialized();
            ApplyHudScale();
            Refresh();

            // COMBAT_HUD_READABILITY (2026-10-21): the vitals, wave block, Scrap feed and
            // intermission glyph bar, and the world rings at the Core and the player. Play only:
            // this presenter also runs in Edit Mode.
            if (Application.isPlaying)
            {
                gameObject.GetOrAdd<Heartforge.UI.Gameplay.CombatHudPresenter>();
                gameObject.GetOrAdd<Heartforge.UI.Gameplay.VitalsRingPresenter>();
            }
        }

        // See CardRewardPresenter.EnsureInitialized() / ShopPresenter.EnsureInitialized() for why
        // this guard exists: _pausePanel and the other runtime fields built here are plain
        // (non-serialized) fields, reset by any domain reload (script recompile, or entering Play
        // Mode with "Reload Domain" enabled). Unity's backup/restore cycle re-invokes OnEnable() on
        // already-existing scene objects without calling Awake() again, so without this guard the
        // first OnEnable()->Refresh() after a reload ran against null HUD widget references - this
        // is the same root cause already traced (2026-09-15) to EnsureOverlayWidgets() resolving a
        // stale cached _canvas and building orphaned duplicate PausePanel/WaveBanner objects; this
        // closes the same gap for every other field Awake() used to populate exactly once.
        private void EnsureInitialized()
        {
            if (_pausePanel != null)
            {
                return;
            }

            _font = ResolveFont();
            ResolveRuntimeReferences();
            CreateRuntimeSprites();
            ResolveOrBuildHud();
            RegisterWithUIManager();
        }

        private void ApplyHudScale()
        {
            // [ExecuteAlways] also runs Awake in the Editor outside Play mode; only rescale the
            // authored HUD once actually playing so editing the scene never shows a resized HUD.
            if (!Application.isPlaying || _authoredHudRoot == null)
            {
                return;
            }

            var hudScale = _settingsManager != null && _settingsManager.RuntimeSettings != null
                ? _settingsManager.RuntimeSettings.HudScale
                : 1f;

            var scale = Vector3.one * Mathf.Clamp(hudScale, 0.5f, 2f);

            // The new layout's root spans the screen; scaled whole it would pull the corner groups
            // toward the middle. Each group scales around its own anchor instead.
            if (Heartforge.UI.Gameplay.CombatHudPresenter.HasNewLayout(_authoredHudRoot))
            {
                _authoredHudRoot.localScale = Vector3.one;

                foreach (var groupName in Heartforge.UI.Gameplay.CombatHudPresenter.GroupNames)
                {
                    var group = _authoredHudRoot.Find(groupName);

                    if (group != null)
                    {
                        group.localScale = scale;
                    }
                }

                return;
            }

            _authoredHudRoot.localScale = scale;
        }

#if UNITY_EDITOR
        // HUDCanvas.unity is a separate authored scene now (Assets/Scenes/HUDCanvas.unity), not
        // something this presenter creates - OnValidate no longer builds anything. It only retries
        // the bind, a no-op once EnsureInitialized() already succeeded, and picks the canvas up if
        // the user opens HUDCanvas.unity additively alongside this scene later.
        private void OnValidate()
        {
            if (Application.isPlaying)
            {
                return;
            }

            UnityEditor.EditorApplication.delayCall += DeferredEnsureInitialized;
        }

        private void DeferredEnsureInitialized()
        {
            if (this == null || Application.isPlaying)
            {
                return;
            }

            EnsureInitialized();
            ApplyHudScale();
            Refresh();
        }
#endif

        private void OnEnable()
        {
            // Same reasoning as Awake() above - OnEnable() runs in the same early phase, before
            // HUDCanvas.unity's additive load can complete on the MainMenu-transition path.
            TryBindAuthoredHud();
            ApplyHudScale();

            // HUDCanvas.unity only exists from the end of the frame the gameplay scene loaded in,
            // which is after Start(). This is the first point at which binding can actually work
            // on the MainMenu -> New Run path.
            AdditiveCanvasSceneLoader.CanvasSceneReady += OnCanvasSceneReady;

            if (_waveManager != null)
            {
                _waveManager.StateChanged += Refresh;
            }

            if (_settingsManager != null)
            {
                _settingsManager.SettingsApplied += ApplyHudScale;
            }

            WaveEvents.WaveStarted += OnWaveStarted;
            WaveEvents.WaveCompleted += OnWaveCompleted;
            WaveEvents.IntermissionStarted += OnIntermissionStarted;
            StageEvents.StageStarted += OnStageStarted;
            StageEvents.StageCompleted += OnStageCompleted;
            StageEvents.StageTransitioned += OnStageTransitioned;

            if (InputReader != null)
            {
                InputReader.PausePressed += OnPausePressed;
                InputReader.LoadoutPressed += OnInventoryPressed;
                InputReader.ConfirmPressed += OnConfirmPressed;
                InputReader.CancelPressed += OnCancelPressed;
                InputReader.PreviousPressed += OnPausePreviousPressed;
                InputReader.NextPressed += OnPauseNextPressed;
                InputReader.NavigatePerformed += OnPauseNavigate;
                InputReader.PreviousTowerTypePressed += OnPausePreviousTabPressed;
                InputReader.NextTowerTypePressed += OnPauseNextTabPressed;
            }

            Refresh();
        }

        private void OnCanvasSceneReady(string sceneName)
        {
            if (sceneName != AdditiveCanvasSceneLoader.HudCanvasSceneName)
            {
                return;
            }

            // Must go through the full EnsureInitialized() sequence rather than binding directly:
            // HUDCanvas.unity's WaveBanner, PausePanel and HUD_Frame_Panel Images are all saved
            // with no sprite assigned and get theirs at runtime from CreateRuntimeSprites(), which
            // EnsureInitialized() runs *before* the bind. An earlier version of this method called
            // TryBindAuthoredHud()/EnsureOverlayWidgets() on their own, which skipped that step and
            // left every one of those panels rendering as a plain white box (playtest 2026-09-19).
            EnsureInitialized();
            ApplyHudScale();
            Refresh();
        }

        private void OnDisable()
        {
            AdditiveCanvasSceneLoader.CanvasSceneReady -= OnCanvasSceneReady;

            if (_waveManager != null)
            {
                _waveManager.StateChanged -= Refresh;
            }

            if (_settingsManager != null)
            {
                _settingsManager.SettingsApplied -= ApplyHudScale;
            }

            WaveEvents.WaveStarted -= OnWaveStarted;
            WaveEvents.WaveCompleted -= OnWaveCompleted;
            WaveEvents.IntermissionStarted -= OnIntermissionStarted;
            StageEvents.StageStarted -= OnStageStarted;
            StageEvents.StageCompleted -= OnStageCompleted;
            StageEvents.StageTransitioned -= OnStageTransitioned;

            if (InputReader != null)
            {
                InputReader.PausePressed -= OnPausePressed;
                InputReader.LoadoutPressed -= OnInventoryPressed;
                InputReader.PreviousPressed -= OnPausePreviousPressed;
                InputReader.NextPressed -= OnPauseNextPressed;
                InputReader.NavigatePerformed -= OnPauseNavigate;
                InputReader.ConfirmPressed -= OnConfirmPressed;
                InputReader.CancelPressed -= OnCancelPressed;
                InputReader.PreviousTowerTypePressed -= OnPausePreviousTabPressed;
                InputReader.NextTowerTypePressed -= OnPauseNextTabPressed;
            }

            UnhookGuestPauseReaders();

            if (_overlayMode != OverlayMode.None)
            {
                CloseOverlay();
            }
        }

        private void OnDestroy()
        {
            DestroyRuntimeSprites();
            CleanupTexture(_runtimeLoadedModalTexture);
            UIManager.UnregisterPanel(_managedPanel);
        }

        private void Update()
        {
            HookGuestPauseReaders();
            TickCoopPauseConfirm();
            TickOnlinePause();

            // The one mouse acts for the seat that holds it while the pause menu is open (D10).
            _inputSeat = PauseMenuOpen ? MouseSeat() : 0;

            try
            {
                UpdateOverlayPointer();
            }
            finally
            {
                _inputSeat = 0;
            }

            TickScreenHints();

            if (_overlayMode == OverlayMode.RunEnd)
            {
                _overlayView?.TickXp(Time.unscaledDeltaTime);
            }

            if (_bannerTimer > 0f)
            {
                _bannerTimer = Mathf.Max(0f, _bannerTimer - Time.deltaTime);

                if (_bannerTimer <= 0f)
                {
                    HideBanner();
                }
            }

            Refresh();
        }

        private void BuildCanvas()
        {
            if (TryBindAuthoredHud())
            {
                DiscardProceduralFallbackHud();
                EnsureOverlayWidgets();
                EnsureHudDecorations();
                return;
            }

            _builtProceduralFallback = true;

            _canvas = gameObject.GetComponent<Canvas>();

            if (_canvas == null)
            {
                _canvas = gameObject.AddComponent<Canvas>();
            }

            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            if (gameObject.GetComponent<CanvasScaler>() == null)
            {
                var scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            if (gameObject.GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }

            var rectTransform = gameObject.GetComponent<RectTransform>();

            if (rectTransform == null)
            {
                rectTransform = gameObject.AddComponent<RectTransform>();
            }

            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;

            var statusPanel = CreateImage("StatusPanel", rectTransform, _statusPanelSprite, new Color(1f, 1f, 1f, 0.98f), ResolvePanelType(_statusPanelSprite));
            _statusPanelRect = statusPanel.rectTransform;
            _statusPanelRect.anchorMin = new Vector2(1f, 1f);
            _statusPanelRect.anchorMax = new Vector2(1f, 1f);
            _statusPanelRect.pivot = new Vector2(1f, 1f);
            // Pulled off the literal corner by the golden ratio (margin * phi, phi=1.618) instead of
            // sitting flush against it - a small, tasteful inset instead of edge-to-edge placement.
            _statusPanelRect.anchoredPosition = new Vector2(-45f, -32f);
            _statusPanelRect.sizeDelta = new Vector2(StatusPanelWidth, StatusPanelHeight);

            _currencyText = CreateText("CurrencyText", _statusPanelRect, 14, TextAnchor.MiddleLeft, new Color(0.95f, 0.97f, 1f, 1f));
            StretchToParent(_currencyText.rectTransform, new Vector2(0f, 0.56f), new Vector2(0.22f, 1f), new Vector2(27f, 9f), new Vector2(-5f, -10f));
            ConfigureResponsiveHudText(_currencyText, 10, 14);

            _playerHealthText = CreateText("PlayerHealthText", _statusPanelRect, 14, TextAnchor.MiddleCenter, new Color(0.95f, 0.97f, 1f, 1f));
            StretchToParent(_playerHealthText.rectTransform, new Vector2(0.22f, 0.56f), new Vector2(0.42f, 1f), new Vector2(5f, 9f), new Vector2(-5f, -10f));
            ConfigureResponsiveHudText(_playerHealthText, 10, 14);

            _coreHealthText = CreateText("CoreHealthText", _statusPanelRect, 14, TextAnchor.MiddleCenter, new Color(0.95f, 0.97f, 1f, 1f));
            StretchToParent(_coreHealthText.rectTransform, new Vector2(0.42f, 0.56f), new Vector2(0.58f, 1f), new Vector2(5f, 9f), new Vector2(-5f, -10f));
            ConfigureResponsiveHudText(_coreHealthText, 10, 14);

            _waveText = CreateText("WaveText", _statusPanelRect, 18, TextAnchor.MiddleRight, Color.white);
            StretchToParent(_waveText.rectTransform, new Vector2(0.58f, 0.56f), new Vector2(1f, 1f), new Vector2(12f, 9f), new Vector2(-27f, -10f));
            ConfigureResponsiveHudText(_waveText, 12, 18);

            _towerText = CreateText("TowerText", _statusPanelRect, 12, TextAnchor.MiddleLeft, new Color(0.95f, 0.97f, 1f, 1f));
            StretchToParent(_towerText.rectTransform, new Vector2(0f, 0f), new Vector2(0.65f, 0.56f), new Vector2(27f, 12f), new Vector2(-12f, -12f));
            ConfigureResponsiveHudText(_towerText, 8, 12);

            _stateText = CreateText("StateText", _statusPanelRect, 14, TextAnchor.MiddleRight, new Color(1f, 0.92f, 0.72f, 1f));
            StretchToParent(_stateText.rectTransform, new Vector2(0.65f, 0f), new Vector2(1f, 0.56f), new Vector2(12f, 12f), new Vector2(-27f, -12f));
            ConfigureResponsiveHudText(_stateText, 10, 14);

            // Run clock and account level, both behind the ShowRunTimer setting (run timer D2,
            // levelling L4). Drawn under the wave label rather than inside the crowded status row,
            // and hidden entirely when the setting is off so the default HUD is unchanged.
            _runTimerText = CreateText("RunTimerText", _statusPanelRect, 13, TextAnchor.MiddleRight, new Color(0.88f, 0.92f, 1f, 0.92f));
            StretchToParent(_runTimerText.rectTransform, new Vector2(0.45f, 0f), new Vector2(1f, 0.44f), new Vector2(12f, -6f), new Vector2(-27f, -20f));
            ConfigureResponsiveHudText(_runTimerText, 9, 13);
            _runTimerText.gameObject.SetActive(false);

            var bannerPanel = CreateImage("WaveBanner", rectTransform, _waveBannerSprite != null ? _waveBannerSprite : _statusPanelSprite, new Color(1f, 1f, 1f, 0.98f), ResolveBannerImageType());
            var bannerRect = bannerPanel.rectTransform;
            bannerRect.anchorMin = new Vector2(0.5f, 1f);
            bannerRect.anchorMax = new Vector2(0.5f, 1f);
            bannerRect.pivot = new Vector2(0.5f, 1f);
            bannerRect.anchoredPosition = new Vector2(0f, -28f);
            bannerRect.sizeDelta = new Vector2(BannerWidth, BannerHeight);
            bannerRect.gameObject.SetActive(false);
            _bannerImage = bannerPanel;

            _bannerText = CreateText("WaveBannerText", bannerRect, 30, TextAnchor.MiddleCenter, new Color(0.1f, 0.12f, 0.16f, 0.95f));
            StretchToParent(_bannerText.rectTransform, Vector2.zero, Vector2.one, BannerTextInsetMin, BannerTextInsetMax);

            var modalSprite = _modalPanelSprite != null ? _modalPanelSprite : _statusPanelSprite;
            _pausePanel = CreateImage("PausePanel", rectTransform, modalSprite, new Color(1f, 1f, 1f, 0.98f), ResolvePanelType(modalSprite));
            var pauseRect = _pausePanel.rectTransform;
            pauseRect.anchorMin = new Vector2(0.5f, 0.5f);
            pauseRect.anchorMax = new Vector2(0.5f, 0.5f);
            pauseRect.pivot = new Vector2(0.5f, 0.5f);
            pauseRect.anchoredPosition = Vector2.zero;
            pauseRect.sizeDelta = new Vector2(PausePanelWidth, PausePanelHeight);
            pauseRect.gameObject.SetActive(false);

            // Non-overlapping bands inside the safe zone (FrameBorderBottom to
            // PausePanelHeight - FrameBorderTop = 140 to 335): title takes the top 80px, body
            // takes a 100px band below it with a gap in between.
            _pauseTitleText = CreateText("PauseTitle", pauseRect, 30, TextAnchor.UpperCenter, new Color(0.08f, 0.12f, 0.17f, 0.98f));
            StretchToParent(_pauseTitleText.rectTransform, Vector2.zero, Vector2.one, new Vector2(FrameBorderHorizontal, 255f), new Vector2(-FrameBorderHorizontal, -FrameBorderTop));
            _pauseTitleText.text = LocalizationService.Resolve("Paused", "Pausiert");

            _pauseBodyText = CreateText("PauseBody", pauseRect, 18, TextAnchor.MiddleCenter, new Color(0.1f, 0.12f, 0.16f, 0.96f));
            StretchToParent(_pauseBodyText.rectTransform, Vector2.zero, Vector2.one, new Vector2(FrameBorderHorizontal, FrameBorderBottom), new Vector2(-FrameBorderHorizontal, -260f));
            _pauseBodyText.text = LocalizationService.Resolve(
                "Press Pause or Cancel to resume.\nPress Confirm to return to the Main Menu.",
                "Pause oder Abbrechen zum Fortsetzen.\nBestätigen kehrt zum Hauptmenü zurück.");
        }

        private void Refresh()
        {
            if (_waveManager == null || _waveText == null || _stateText == null)
            {
                return;
            }

            var isRewardOpen = _cardRewardController != null && _cardRewardController.IsOpen;

            if (_statusPanelRect != null)
            {
                _statusPanelRect.gameObject.SetActive(!isRewardOpen);
            }

            if (isRewardOpen)
            {
                return;
            }

            // The run's end: lost at once; won once the first win's ending card has been read (Confirm
            // moves past it). Before this, a won run had no screen at all - only Pause led out.
            // A beat after the end, so the Core's last line has been chosen for the summary to quote.
            var runEnded = _waveManager.State == WaveState.Failed
                || (_waveManager.State == WaveState.Completed && !Heartforge.Story.StoryDirector.IsEndingShowing
                    && !Heartforge.Story.StoryDirector.CreditsHolding);
            _runEndPendingSince = runEnded ? (_runEndPendingSince < 0f ? Time.unscaledTime : _runEndPendingSince) : -1f;

            if (!_runEndShown && _overlayMode != OverlayMode.Tutorial && runEnded && Time.unscaledTime - _runEndPendingSince >= 0.3f)
            {
                _runEndShown = true;

                if (_overlayMode != OverlayMode.None)
                {
                    CloseOverlay();
                }

                OpenOverlay(OverlayMode.RunEnd, string.Empty, string.Empty);
            }

            _waveText.text = _waveManager.StageLabel + " | " + ResolveHeaderLabel();
            if (_currencyText != null)
            {
                _currencyText.text = ResolveCurrencyText();
            }

            if (_playerHealthText != null)
            {
                _playerHealthText.text = ResolvePlayerHealthText();
            }

            if (_coreHealthText != null)
            {
                _coreHealthText.text = ResolveCoreHealthText();
            }

            UpdateHealthBars();
            UpdateRunTimerReadout();

            // Tower placement/upgrade info only matters while the player can actually act on it
            // (Intermission); showing stale slot-selection text during Combat cluttered the HUD
            // with information that wasn't currently relevant, per playtest feedback that the HUD
            // "should contain HP player and HP core, Scrap, stage and wave" with tower info visible
            // only during intermission.
            var showTowerText = _waveManager.State == WaveState.Intermission;
            // The new HUD layout says all of this beside the tower and in the build browser
            // (TOWERS_AND_MAP P2-1); the line is still written for the autopilot's probe.
            _towerText.gameObject.SetActive(showTowerText && !Heartforge.UI.Gameplay.CombatHudPresenter.HasNewLayout(_authoredHudRoot));

            if (showTowerText)
            {
                _towerText.text = ResolveTowerText();
            }

            switch (_waveManager.State)
            {
                case WaveState.Combat:
                    _stateText.text = LocalizationService.Resolve("Combat | Remaining Enemies: ", "Kampf | Verbleibende Gegner: ") + _waveManager.RemainingAliveEnemies;
                    return;
                case WaveState.BossCombat:
                    _stateText.text = "Boss | " + _waveManager.BossLabel + " | " + _waveManager.BossPhaseLabel + " | " + (_waveManager.BossHealthNormalized * 100f).ToString("0") + "%";
                    return;
                case WaveState.Reward:
                    _stateText.text = LocalizationService.Resolve("Reward | Choose a Card to continue.", "Belohnung | Wähle eine Karte, um fortzufahren.");
                    return;
                case WaveState.Intermission:
                    // Playtest feedback (2026-09-17): Confirm now always ends Intermission
                    // (WaveManager.OnConfirmPressed no longer gates on RequiresIntermissionTowerAction
                    // - building is optional), so this no longer claims a tower action is required.
                    _stateText.text = _waveManager.RequiresIntermissionShopAction
                        ? LocalizationService.Resolve("Shop | Confirm or click buys. Cancel or right-click skips.", "Shop | Bestätigen oder Klick kauft. Abbrechen oder Rechtsklick überspringt.")
                        : _waveManager.RequiresIntermissionTowerAction
                        ? LocalizationService.Resolve("Intermission | Optionally place or upgrade a tower. Confirm to continue.", "Zwischenphase | Optional einen Turm bauen oder verbessern. Bestätigen zum Fortfahren.")
                        : LocalizationService.Resolve("Intermission | ", "Zwischenphase | ") + _waveManager.IntermissionSecondsRemaining.ToString("0.0") + LocalizationService.Resolve("s or Confirm to continue.", "s oder Bestätigen zum Fortfahren.");

                    _stateText.text += ResolveLoadoutHint();
                    return;
                case WaveState.Failed:
                    _stateText.text = LocalizationService.Resolve("Run Failed | ", "Run gescheitert | ") + _waveManager.FailureCauseLabel + ".";
                    return;
                default:
                    _stateText.text = LocalizationService.Resolve("Stage Complete", "Stage abgeschlossen");
                    UIManager.NotifyPanelChanged(_managedPanel);
                    return;
            }
        }

        // ---- The run's screens (OTHER_MENUS_2026-11-03) ------------------------------------------
        //
        // The pause menu, "Leave the run?", the run's end and the start of a stage are drawn by
        // RunOverlayView in the route-panel family. This class keeps what it always owned: which
        // overlay is open, the time freeze, and the input routing with its frame guards. Confirm on
        // the pause menu opens "Leave the run?" - it never leaves on its own (it used to).

        private const float OverlayInputGraceSeconds = 0.6f;
        private RunOverlayView _overlayView;
        private readonly List<StatLine> _pauseStatLines = new List<StatLine>();
        private readonly List<RunOverlayView.PerkEntry> _pausePerks = new List<RunOverlayView.PerkEntry>();
        private PauseTab _pauseTab;
        private int _pauseSelectedEffect;
        private int _pauseStatRow;
        private float _overlayOpenedAt;
        private int _overlayInputFrame = -1;
        private Vector2 _lastPausePointer;
        private bool _runEndShown;
        private Heartforge.Settings.SettingsRouteTargetController _pauseSettings;

        private enum PauseTab
        {
            Perks,
            Player,
            Towers,

            // The main menu's Settings screen itself (one settings screen in the game), opened over
            // the pause menu; Apply or Cancel comes back to Perks.
            Settings
        }

        // The pause menu or the run's summary is up: notifications and the Core's voice wait
        // (OTHER_MENUS P1-1, P2-1), as they do for the weapon menu.
        public static bool HoldsScreen { get; private set; }

        // Online a panel over the running game stops this player's input instead of time (step 7).
        private bool _lockedInputForOverlay;

        private float _runEndPendingSince = -1f;

        private bool PauseSettingsOpen => _pauseSettings != null && _pauseSettings.IsOpen;

        private RunOverlayView OverlayView
        {
            get
            {
                if (_overlayView == null && _pausePanel != null)
                {
                    _overlayView = new RunOverlayView(_pausePanel.rectTransform.parent as RectTransform);
                }

                return _overlayView;
            }
        }

        // Playtest 2026-11-17 (Q15): on the card reward and the shop, I / the gamepad's View button
        // opens the pause menu's Player tab (weapons, numbers, multipliers) over the choice, and
        // the same key, Confirm or Cancel closes it. The reward and the shop ignore input meanwhile
        // (they check HoldsScreen).
        private bool _pausePeek;

        // The press that opens or closes the peek must not also pick a card or buy an offer.
        public static int InputConsumedFrame { get; private set; } = -1;

        // A screen hint over the reward or the shop holds their clicks too (ScreenHints).
        public static bool BlocksChoiceInput => HoldsScreen || InputConsumedFrame == Time.frameCount || ScreenHints.IsShowing;

        // ---- Pause for everyone (PLAYTEST_2026-12-09 D10) -----------------------------------------
        //
        // In local co-op every seat's Start opens the pause menu, and whoever opened it steers it: the
        // other seats' presses are dropped until it closes. Its Perks and Player tabs open on that player,
        // LB/RB show the next player there and the triggers turn the tabs. Online and solo stay as before.
        //
        // PLAYTEST_2026-12-17 D2 (replaces D10's "the opener resumes alone"): the opener still steers the menu,
        // but its Resume is only its own confirm. Every other seat confirms with its own Start or A (again:
        // not ready), and the game runs on once every seat with a live device has confirmed.
        // Online (0.4.4) the same rule across the copies: the host keeps the pause (NetPause), every copy shows its
        // own menu, steered by its own player, whose Resume is the confirm.

        // The seat whose press is being handled: 0 for P1's reader (and the mouse), a guest's index while
        // their reader's event runs.
        private int _inputSeat;
        private int _pauseOwnerSeat;
        private int _pauseSeat;
        private int _pauseOpenedFrame = -1;
        private float _pauseOpenedAt;
        private readonly Heartforge.Gameplay.Coop.CoopPauseConfirm _pauseConfirm = new Heartforge.Gameplay.Coop.CoopPauseConfirm();
        private static readonly System.Func<int, bool> PauseSeatPresent = SeatHasLiveDevice;
        private readonly List<HeartforgeInputReader> _guestPauseReaders = new List<HeartforgeInputReader>();
        private readonly List<System.Action> _guestPauseUnhooks = new List<System.Action>();

        private bool PauseMenuOpen => _overlayMode == OverlayMode.Pause || _overlayMode == OverlayMode.Leave || _overlayMode == OverlayMode.EndRun;

        private static bool LocalCoop => Heartforge.Gameplay.Coop.CoopSession.IsActive && !Heartforge.Gameplay.Coop.Online.NetSession.IsRunning;

        private bool ShowsPlayerTab => _pauseTab == PauseTab.Perks || _pauseTab == PauseTab.Player;

        // While the pause menu is open only its opener counts; otherwise P1, plus anyone's Pause press.
        public static bool PauseInputAccepted(bool pauseMenuOpen, int ownerSeat, int fromSeat, bool opensPause)
        {
            return pauseMenuOpen ? fromSeat == ownerSeat : fromSeat == 0 || opensPause;
        }

        public static int CyclePauseSeat(int seat, int direction, int players)
        {
            return players <= 1 ? 0 : ((seat + direction) % players + players) % players;
        }

        private bool Steers(bool opensPause = false)
        {
            // A friend's pause opens in the middle of play: whatever is being pressed must not hit its buttons.
            if (OnlinePauseShown && !_pauseMine && Time.unscaledTime - _pauseOpenedAt < OverlayInputGraceSeconds)
            {
                return false;
            }

            return PauseInputAccepted(PauseMenuOpen, _pauseOwnerSeat, _inputSeat, opensPause);
        }

        // P1 is the host's own keyboard and pad, always there; a guest counts while one of its devices is plugged in.
        private static bool SeatHasLiveDevice(int index)
        {
            if (index == 0)
            {
                return true;
            }

            var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;
            var seat = index < seats.Count ? seats[index] : null;
            return seat != null && seat.Reader != null && Heartforge.Gameplay.Coop.CoopSession.HasLiveDevice(seat);
        }

        private bool CoopPauseConfirming => LocalCoop && PauseMenuOpen && !_pausePeek;

        // The online pause menu is up on this copy; it holds the freeze for that pause, not for a screen of its own.
        public static bool OnlinePauseShown { get; private set; }

        private bool _pauseMine;
        private string _onlinePauseLine;

        // Opens and closes this copy's pause menu with the host's pause (NetPause). A choice that is open here - a
        // card, the shop, a relic, the weapon menu - is finished first; the banner says who paused meanwhile.
        private void TickOnlinePause()
        {
            var open = Heartforge.Gameplay.Coop.Online.NetPause.IsOpen;

            if (!OnlinePauseShown)
            {
                if (open && CanShowOnlinePause)
                {
                    ShowOnlinePause();
                }

                return;
            }

            if (!open)
            {
                _overlayInputFrame = Time.frameCount;
                InputConsumedFrame = Time.frameCount;
                CloseOverlay();
                return;
            }

            // Whoever opens Settings or "Leave the run?" after confirming is not ready any more.
            if (_overlayMode != OverlayMode.Pause || PauseSettingsOpen)
            {
                Heartforge.Gameplay.Coop.Online.NetPause.SetReady(false);
                return;
            }

            if (_onlinePauseLine != Heartforge.Gameplay.Coop.Online.NetPause.Describe(false))
            {
                ShowPauseScreen();
            }
        }

        private bool CanShowOnlinePause => _overlayMode == OverlayMode.None && !_runEndShown
            && !GameplayTimeScaleGuard.IsHeldLocally
            && !Heartforge.Gameplay.Bosses.BossIntroDirector.IsAnyPlaying
            && !Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen
            && (_cardRewardController == null || !_cardRewardController.IsOpen)
            && (_shopService == null || !_shopService.IsOpen);

        private void ShowOnlinePause()
        {
            OnlinePauseShown = true;
            _pauseMine = Heartforge.Gameplay.Coop.Online.NetPause.OpenedByMe;
            _overlayInputFrame = Time.frameCount;
            _pauseOwnerSeat = 0;
            _pauseSeat = 0;
            _pauseTab = PauseTab.Perks;
            _pauseOpenedFrame = Time.frameCount;
            _pauseOpenedAt = Time.unscaledTime;
            Heartforge.Gameplay.Coop.Online.NetPause.SetReady(false);
            OpenOverlay(OverlayMode.Pause, string.Empty, string.Empty);
        }

        // A non-opener's Start or A on the open pause menu: its ready toggle. True when the press was used.
        private bool TryToggleSeatConfirm()
        {
            if (!CoopPauseConfirming || _inputSeat == _pauseOwnerSeat)
            {
                return false;
            }

            // The press that opened the menu (any seat's, same frame) is not also a confirm.
            if (_pauseOpenedFrame != Time.frameCount)
            {
                ConfirmResume(_inputSeat);
            }

            return true;
        }

        // The opener's Resume, or another seat's confirm. Solo and the reward peek close at once, as before.
        private void ConfirmResume(int seat)
        {
            if (OnlinePauseShown)
            {
                Heartforge.Gameplay.Coop.Online.NetPause.SetReady(!Heartforge.Gameplay.Coop.Online.NetPause.MineReady);
                return;
            }

            if (!CoopPauseConfirming)
            {
                CloseOverlay();
                return;
            }

            _pauseConfirm.Toggle(seat, Time.frameCount);
#if UNITY_EDITOR
            Debug.Log("[Pause] confirm P" + (seat + 1) + " ready=" + _pauseConfirm.IsReady(seat) + " " + DescribePauseConfirms());
#endif
            ResumeIfAllConfirmed();
        }

        private void ResumeIfAllConfirmed()
        {
            // "Leave the run?" and "End this run?" stay up; the menu resumes once the opener is back on it.
            if (_overlayMode != OverlayMode.Pause || !_pauseConfirm.AllConfirmed(PauseSeatPresent))
            {
                if (_overlayMode == OverlayMode.Pause)
                {
                    ShowPauseScreen();
                }

                return;
            }

#if UNITY_EDITOR
            Debug.Log("[Pause] resume, all confirmed after " + (Time.unscaledTime - _pauseOpenedAt).ToString("0.0") + "s");
#endif
            // The last confirm's press must not reach gameplay or a screen behind the menu this frame.
            _overlayInputFrame = Time.frameCount;
            InputConsumedFrame = Time.frameCount;
            CloseOverlay();
        }

        // "P1 ✓  P2 …" for the log; the menu draws the same in seat colours.
        public string DescribePauseConfirms(bool coloured = false)
        {
            var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;
            var line = new System.Text.StringBuilder(48);

            for (var index = 0; index < _pauseConfirm.Seats; index++)
            {
                var label = "P" + (index + 1) + (_pauseConfirm.Confirmed(index, PauseSeatPresent(index)) ? " ✓" : " …");
                line.Append(index > 0 ? "  " : string.Empty);
                line.Append(coloured && index < seats.Count && seats[index] != null
                    ? "<color=#" + ColorUtility.ToHtmlStringRGB(seats[index].Colour) + "><b>" + label + "</b></color>"
                    : label);
            }

            return line.ToString();
        }

        // A pad that drops while the menu waits: its seat now counts as confirmed, and an absent opener hands the
        // menu to P1, so no run waits on a missing player.
        private void TickCoopPauseConfirm()
        {
            if (!CoopPauseConfirming)
            {
                return;
            }

            if (!PauseSeatPresent(_pauseOwnerSeat))
            {
                _pauseOwnerSeat = 0;
            }

            if (_overlayMode == OverlayMode.Pause && _pauseOpenedFrame != Time.frameCount && _pauseConfirm.AllConfirmed(PauseSeatPresent))
            {
                ResumeIfAllConfirmed();
            }
        }

        // The steering seat's reader, for the key glyphs.
        private IInputReader PauseReader
        {
            get
            {
                var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;
                var reader = _pauseOwnerSeat > 0 && _pauseOwnerSeat < seats.Count ? seats[_pauseOwnerSeat].Reader : null;
                return reader != null ? reader : InputReader;
            }
        }

        // The player the Perks and Player tabs show: P1 or a local guest.
        private PlayerCombatController PausePlayer
        {
            get
            {
                if (_pauseSeat > 0)
                {
                    foreach (var player in Heartforge.Gameplay.Coop.CoopPlayers.All)
                    {
                        if (player != null && player.Seat != null && player.Seat.Index == _pauseSeat)
                        {
                            return player;
                        }
                    }
                }

                return _playerCombatController;
            }
        }

        // Guests spawn after this presenter is enabled (CoopDirector), so their readers are picked up here.
        private void HookGuestPauseReaders()
        {
            if (!Application.isPlaying || !LocalCoop)
            {
                return;
            }

            var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;

            for (var index = 1; index < seats.Count; index++)
            {
                var reader = seats[index] != null ? seats[index].Reader : null;

                if (reader == null || _guestPauseReaders.Contains(reader))
                {
                    continue;
                }

                var seat = seats[index].Index;
                System.Action pause = () => FromSeat(seat, OnPausePressed);
                System.Action confirm = () => FromSeat(seat, OnConfirmPressed);
                System.Action cancel = () => FromSeat(seat, OnCancelPressed);
                System.Action previous = () => FromSeat(seat, OnPausePreviousPressed);
                System.Action next = () => FromSeat(seat, OnPauseNextPressed);
                System.Action previousTab = () => FromSeat(seat, OnPausePreviousTabPressed);
                System.Action nextTab = () => FromSeat(seat, OnPauseNextTabPressed);
                System.Action<Vector2> navigate = input => FromSeat(seat, () => OnPauseNavigate(input));

                // View / I: "End run…" from "Leave the run?" (Steers() keeps the reward peek P1's).
                System.Action loadout = () => FromSeat(seat, OnInventoryPressed);
                reader.PausePressed += pause;
                reader.ConfirmPressed += confirm;
                reader.CancelPressed += cancel;
                reader.PreviousPressed += previous;
                reader.NextPressed += next;
                reader.PreviousTowerTypePressed += previousTab;
                reader.NextTowerTypePressed += nextTab;
                reader.NavigatePerformed += navigate;
                reader.LoadoutPressed += loadout;
                _guestPauseReaders.Add(reader);
                _guestPauseUnhooks.Add(() =>
                {
                    reader.PausePressed -= pause;
                    reader.ConfirmPressed -= confirm;
                    reader.CancelPressed -= cancel;
                    reader.PreviousPressed -= previous;
                    reader.NextPressed -= next;
                    reader.PreviousTowerTypePressed -= previousTab;
                    reader.NextTowerTypePressed -= nextTab;
                    reader.NavigatePerformed -= navigate;
                    reader.LoadoutPressed -= loadout;
                });
            }
        }

        private void UnhookGuestPauseReaders()
        {
            foreach (var unhook in _guestPauseUnhooks)
            {
                unhook();
            }

            _guestPauseUnhooks.Clear();
            _guestPauseReaders.Clear();
        }

        private void FromSeat(int seat, System.Action handler)
        {
            _inputSeat = seat;

            try
            {
                handler();
            }
            finally
            {
                _inputSeat = 0;
            }
        }

        // The seat whose devices include the mouse; P1 when none does (solo, the autopilot's virtual mouse).
        private static int MouseSeat()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;

            if (mouse == null || !LocalCoop)
            {
                return 0;
            }

            foreach (var seat in Heartforge.Gameplay.Coop.CoopSession.Seats)
            {
                for (var index = 0; seat != null && seat.Devices != null && index < seat.Devices.Count; index++)
                {
                    if (seat.Devices[index] == mouse)
                    {
                        return seat.Index;
                    }
                }
            }

            return 0;
        }

        private void OnPausePreviousTabPressed()
        {
            SwitchPauseTabByTrigger(-1);
        }

        private void OnPauseNextTabPressed()
        {
            SwitchPauseTabByTrigger(1);
        }

        private void SwitchPauseTabByTrigger(int direction)
        {
            if (LocalCoop && Steers() && _overlayMode == OverlayMode.Pause && !PauseSettingsOpen)
            {
                SelectPauseTab(((int)_pauseTab + direction + RunOverlayView.TabCount) % RunOverlayView.TabCount);
            }
        }

        private void OnInventoryPressed()
        {
            if (_overlayInputFrame == Time.frameCount || !Steers())
            {
                return;
            }

            if (_overlayMode == OverlayMode.Leave && CanEndRun)
            {
                _overlayInputFrame = Time.frameCount;
                ShowEndRunDialog();
                return;
            }

            // Playtest 2026-11-22: on the run-end screen View / I turns the pages (damage split, rewards).
            if (_overlayMode == OverlayMode.RunEnd)
            {
                _overlayInputFrame = Time.frameCount;
                _overlayView?.CycleSummaryPage();
                return;
            }

            if (_overlayMode == OverlayMode.Pause && _pausePeek)
            {
                _overlayInputFrame = Time.frameCount;
                InputConsumedFrame = Time.frameCount;
                CloseOverlay();
                return;
            }

            var choiceOpen = (_cardRewardController != null && _cardRewardController.IsOpen) || (_shopService != null && _shopService.IsOpen);

            if (_overlayMode != OverlayMode.None || !choiceOpen)
            {
                return;
            }

            _overlayInputFrame = Time.frameCount;
            InputConsumedFrame = Time.frameCount;
            _pausePeek = true;
            _pauseTab = PauseTab.Player;
            _pauseOwnerSeat = 0;
            _pauseSeat = 0;
            OpenOverlay(OverlayMode.Pause, string.Empty, string.Empty);
        }

        private void OnPausePressed()
        {
            // Escape is Pause and Cancel at once: whichever handler acted this frame, the other waits.
            if (TryToggleSeatConfirm() || _overlayInputFrame == Time.frameCount || !Steers(opensPause: true))
            {
                return;
            }

            if (_overlayMode == OverlayMode.Start || _overlayMode == OverlayMode.RunEnd || _overlayMode == OverlayMode.Tutorial)
            {
                return;
            }

            if (PauseSettingsOpen)
            {
                _overlayInputFrame = Time.frameCount;
                _pauseSettings.TryHandleCancel();
                return;
            }

            if (_overlayMode == OverlayMode.Leave || _overlayMode == OverlayMode.EndRun)
            {
                _overlayInputFrame = Time.frameCount;
                ShowPauseScreen();
                return;
            }

            // Escape is both UI Cancel (closes the loadout panel) and System Pause.
            if (Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen || Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.LastToggleFrame == Time.frameCount)
            {
                return;
            }

            if (_cardRewardController != null && _cardRewardController.IsOpen)
            {
                return;
            }

            // Shop's own Cancel handler also lives on Escape - without this check, skipping a shop
            // offer with Escape would pop the pause menu open on top of the closing Shop panel.
            if (_shopService != null && _shopService.IsOpen)
            {
                return;
            }

            if (_overlayMode == OverlayMode.Pause)
            {
                _overlayInputFrame = Time.frameCount;
                ConfirmResume(_inputSeat);
                return;
            }

            // Cancel may have closed the menu earlier this frame; Pause must not reopen it.
            if (_pauseOverlayClosedFrame == Time.frameCount)
            {
                return;
            }

            // Online the host opens it for everyone; on the host's own copy that is this frame.
            if (Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
            {
                _overlayInputFrame = Time.frameCount;
                Heartforge.Gameplay.Coop.Online.NetPause.RequestOpen();
                TickOnlinePause();
                return;
            }

            // The opener's same press must not reach what it just opened (another seat's Cancel this frame).
            _overlayInputFrame = Time.frameCount;
            _pauseOwnerSeat = _inputSeat;
            _pauseSeat = _inputSeat;
            _pauseTab = PauseTab.Perks;
            _pauseOpenedFrame = Time.frameCount;
            _pauseOpenedAt = Time.unscaledTime;
            _pauseConfirm.Open(LocalCoop ? Heartforge.Gameplay.Coop.CoopSession.PlayerCount : 1);
            OpenOverlay(OverlayMode.Pause, string.Empty, string.Empty);
        }

        private void OnConfirmPressed()
        {
            if (TryToggleSeatConfirm() || !Steers())
            {
                return;
            }

            if (PauseSettingsOpen)
            {
                _pauseSettings.TryHandleConfirm();
                return;
            }

            switch (_overlayMode)
            {
                case OverlayMode.None:
                    // The first win's ending card holds the run's summary until the player moves on.
                    if (_waveManager != null && _waveManager.State == WaveState.Completed && Heartforge.Story.StoryDirector.IsEndingShowing)
                    {
                        Heartforge.Story.StoryDirector.DismissEnding();
                    }

                    return;
                case OverlayMode.Start:
                    CloseOverlay();
                    return;
                case OverlayMode.Tutorial:
                    CloseOverlay();
                    var callback = _tutorialBeatDismissed;
                    _tutorialBeatDismissed = null;
                    callback?.Invoke();
                    return;
                case OverlayMode.Pause:
                    if (_pausePeek)
                    {
                        InputConsumedFrame = Time.frameCount;
                        CloseOverlay();
                        return;
                    }

                    ShowLeaveDialog();
                    return;
                case OverlayMode.Leave:
                    LeaveToMainMenu();
                    return;
                case OverlayMode.EndRun:
                    // The run end's summary replaces this dialog a beat later (Refresh), as after a death.
                    _waveManager?.EndRunVoluntarily();
                    return;
                case OverlayMode.RunEnd:
                    // Q5: the first Confirm during the XP fill shows its end; the next one leaves.
                    if (_overlayView != null && _overlayView.IsXpAnimating)
                    {
                        _overlayView.FinishXp();
                        return;
                    }

                    // The summary opens the moment the run ends, often mid-press; it waits a beat.
                    if (Time.unscaledTime - _overlayOpenedAt >= OverlayInputGraceSeconds)
                    {
                        TryAgain();
                    }

                    return;
            }
        }

        private void OnCancelPressed()
        {
            if (_overlayInputFrame == Time.frameCount || !Steers())
            {
                return;
            }

            if (PauseSettingsOpen)
            {
                _overlayInputFrame = Time.frameCount;
                _pauseSettings.TryHandleCancel();
                return;
            }

            if (_overlayMode == OverlayMode.Leave || _overlayMode == OverlayMode.EndRun)
            {
                _overlayInputFrame = Time.frameCount;
                ShowPauseScreen();
                return;
            }

            // Run end: Cancel is "Main Menu" beside Confirm's "Try again".
            if (_overlayMode == OverlayMode.RunEnd)
            {
                if (Time.unscaledTime - _overlayOpenedAt >= OverlayInputGraceSeconds)
                {
                    _overlayInputFrame = Time.frameCount;
                    LeaveToMainMenu();
                }

                return;
            }

            if (_overlayMode == OverlayMode.Pause)
            {
                _overlayInputFrame = Time.frameCount;
                InputConsumedFrame = Time.frameCount;
                ConfirmResume(_inputSeat);
            }
        }

        private void OnPausePreviousPressed()
        {
            SwitchPauseTab(-1);
        }

        private void OnPauseNextPressed()
        {
            SwitchPauseTab(1);
        }

        private void SwitchPauseTab(int direction)
        {
            if (!Steers())
            {
                return;
            }

            // T13: LB / RB switch the run end's tabs. Frame guard: two readers (P1's and a guest's) can
            // raise the same press in one frame.
            if (_overlayMode == OverlayMode.RunEnd)
            {
                if (_overlayInputFrame != Time.frameCount)
                {
                    _overlayInputFrame = Time.frameCount;
                    _overlayView?.StepSummaryTab(direction);
                }

                return;
            }

            if (PauseSettingsOpen)
            {
                _pauseSettings.SwitchTab(direction);
                return;
            }

            if (_overlayMode == OverlayMode.Pause && LocalCoop && ShowsPlayerTab)
            {
                _pauseSeat = CyclePauseSeat(_pauseSeat, direction, Heartforge.Gameplay.Coop.CoopSession.PlayerCount);
                _pauseStatRow = 0;
                _pauseSelectedEffect = 0;
                ShowPauseScreen();
                return;
            }

            if (_overlayMode == OverlayMode.Pause)
            {
                SelectPauseTab(((int)_pauseTab + direction + RunOverlayView.TabCount) % RunOverlayView.TabCount);
            }
        }

        private void SelectPauseTab(int tab)
        {
            _pauseTab = (PauseTab)tab;
            _pauseStatRow = 0;

            if (_pauseTab == PauseTab.Settings && EnsurePauseSettings() != null)
            {
                _pauseSettings.Open();
            }

            ShowPauseScreen();
        }

        private void OnPauseNavigate(Vector2 input)
        {
            if (!Steers())
            {
                return;
            }

            if (PauseSettingsOpen)
            {
                _pauseSettings.TryHandleNavigation(input);
                return;
            }

            if (_overlayMode == OverlayMode.Pause && (_pauseTab == PauseTab.Player || _pauseTab == PauseTab.Towers))
            {
                var rowStep = input.y > 0.5f ? -1 : input.y < -0.5f ? 1 : 0;

                if (rowStep != 0)
                {
                    _pauseStatRow += rowStep;
                    ShowPauseScreen();
                }

                return;
            }

            if (_overlayMode != OverlayMode.Pause || _pauseTab != PauseTab.Perks || _pausePerks.Count == 0)
            {
                return;
            }

            var columns = OverlayView != null ? OverlayView.PerkColumns : 3;
            var step = Mathf.Abs(input.x) >= Mathf.Abs(input.y)
                ? (input.x > 0.5f ? 1 : input.x < -0.5f ? -1 : 0)
                : (input.y > 0.5f ? -columns : input.y < -0.5f ? columns : 0);

            if (step != 0)
            {
                _pauseSelectedEffect = Mathf.Clamp(_pauseSelectedEffect + step, 0, _pausePerks.Count - 1);
                ShowPauseScreen();
            }
        }

        // The mouse on the run's screens. The gameplay scene has no EventSystem (MainMenu owns the
        // only one), so the view hit-tests; hover selects a perk, a right click goes back, and the
        // start and the run's end take a click anywhere - after a short grace, because they open
        // in the middle of combat while the same button fires.
        private void UpdateOverlayPointer()
        {
            var view = _overlayView;

            if (view == null || _overlayMode == OverlayMode.None || _overlayMode == OverlayMode.Tutorial || PauseSettingsOpen)
            {
                return;
            }

            view.Tick();
            var mouse = UnityEngine.InputSystem.Mouse.current;

            if (mouse == null || !Steers())
            {
                return;
            }

            var pointer = mouse.position.ReadValue();
            var moved = (pointer - _lastPausePointer).sqrMagnitude > 1f;
            _lastPausePointer = pointer;
            view.Hover(pointer);
            var hit = view.HitTest(pointer, out var index);

            if (moved && hit == RunOverlayView.Hit.Perk && _overlayMode == OverlayMode.Pause && index != _pauseSelectedEffect)
            {
                _pauseSelectedEffect = index;
                ShowPauseScreen();
            }

            // The wheel moves the perk selection or the stat cards' window a row, so the mouse reaches
            // what the row windows hide as the stick does.
            var wheel = mouse.scroll.ReadValue().y;

            if (_overlayMode == OverlayMode.Pause && !Mathf.Approximately(wheel, 0f))
            {
                OnPauseNavigate(new Vector2(0f, Mathf.Sign(wheel)));
            }

            var leftClick = mouse.leftButton.wasPressedThisFrame;
            var rightClick = mouse.rightButton.wasPressedThisFrame;

            if ((!leftClick && !rightClick) || Time.unscaledTime - _overlayOpenedAt < OverlayInputGraceSeconds)
            {
                return;
            }

            // The run end takes clicks on its buttons only (playtest 0.2.4: a click anywhere closed it).
            if (_overlayMode == OverlayMode.RunEnd)
            {
                if (!leftClick)
                {
                    return;
                }

                switch (hit)
                {
                    case RunOverlayView.Hit.Primary:
                        OnConfirmPressed();
                        break;
                    case RunOverlayView.Hit.Secondary:
                        OnCancelPressed();
                        break;
                    case RunOverlayView.Hit.NextPage:
                        _overlayView?.CycleSummaryPage();
                        break;
                    case RunOverlayView.Hit.Tab:
                        _overlayView?.ShowSummaryTab(index);
                        break;
                    case RunOverlayView.Hit.News:
                        _overlayView?.ShowNewsPage();
                        break;
                }

                return;
            }

            if (rightClick)
            {
                OnCancelPressed();
                return;
            }

            if (_overlayMode == OverlayMode.Start)
            {
                OnConfirmPressed();
                return;
            }

            switch (hit)
            {
                case RunOverlayView.Hit.Tab:
                    SelectPauseTab(index);
                    break;
                case RunOverlayView.Hit.Primary:
                    OnConfirmPressed();
                    break;
                case RunOverlayView.Hit.Secondary:
                    OnCancelPressed();
                    break;
                case RunOverlayView.Hit.Tertiary:
                    if (_overlayMode == OverlayMode.Leave && CanEndRun)
                    {
                        ShowEndRunDialog();
                    }

                    break;
            }
        }

        // Playtest 2026-11-18 (Q21): the five run screens that get a first-open card. Not in the
        // guided tutorial run, which explains them itself. The checks are cached delegates, asked
        // every frame while a card shows.
        private System.Func<bool> _rewardOpen;
        private System.Func<bool> _shopOpen;
        private System.Func<bool> _buildOpen;
        private System.Func<bool> _loadoutOpen;
        private System.Func<bool> _pauseOpen;

        private void TickScreenHints()
        {
            if (_waveManager == null || _waveManager.IsTutorialRun || ScreenHints.IsShowing)
            {
                return;
            }

            _rewardOpen ??= () => _cardRewardController != null && _cardRewardController.IsOpen;
            _shopOpen ??= () => _shopService != null && _shopService.IsOpen;
            _buildOpen ??= () => _towerService != null && _towerService.IsBuildBrowserActive;
            _loadoutOpen ??= () => Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen;
            _pauseOpen ??= () => _overlayMode == OverlayMode.Pause;

            if (_rewardOpen())
            {
                ScreenHints.Show("reward", _rewardOpen);
                ScreenHints.ShowTeamCards(_cardRewardController.GetCurrentOffer(), _rewardOpen);
            }
            else if (_shopOpen())
            {
                ScreenHints.Show("shop", _shopOpen);
            }
            else if (_loadoutOpen())
            {
                ScreenHints.Show("loadout", _loadoutOpen);
            }
            else if (_pauseOpen())
            {
                ScreenHints.Show("pause", _pauseOpen);
            }
            else if (_buildOpen())
            {
                ScreenHints.Show("towerbuild", _buildOpen);
            }
        }

        private void ShowPauseScreen()
        {
            var view = OverlayView;

            if (view == null)
            {
                return;
            }

            _overlayMode = OverlayMode.Pause;
            var tabs = new[]
            {
                LocalizationService.Resolve("Perks", "Perks"),
                LocalizationService.Resolve("Player", "Spieler"),
                LocalizationService.Resolve("Towers", "Türme"),
                LocalizationService.Resolve("Settings", "Einstellungen"),
            };
            var reader = PauseReader;
            var footer = _pauseTab == PauseTab.Perks ? Heartforge.UI.Cards.CardScreenGlyphs.Paint("◄ ► ▲ ▼") + " " + LocalizationService.Resolve("Select", "Auswählen") : string.Empty;

            // D2: who has confirmed, on the one shared screen; the opener's confirm is its Resume button.
            if (CoopPauseConfirming)
            {
                footer += (footer.Length > 0 ? "\n" : string.Empty) + LocalizationService.Resolve("Resume when all are ready (A / Start):  ", "Weiter, wenn alle bereit sind (A / Start):  ")
                    + DescribePauseConfirms(coloured: true);
            }
            else if (OnlinePauseShown)
            {
                _onlinePauseLine = Heartforge.Gameplay.Coop.Online.NetPause.Describe(false);
                footer = Heartforge.Gameplay.Coop.Online.NetPause.Title() + ".  " + LocalizationService.Resolve("Resume when all are ready:", "Weiter, wenn alle bereit sind:")
                    + "\n" + Heartforge.Gameplay.Coop.Online.NetPause.Describe(coloured: true);
            }

            view.ShowPause(ResolvePauseSubtitle() + ResolvePausePlayerLabel(), tabs, (int)_pauseTab, footer,
                Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter") + "  " + LocalizationService.Resolve("Leave run…", "Run verlassen…"),
                Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc") + "  " + LocalizationService.Resolve("Resume", "Weiter"),
                ResolveCoopTabKeys(reader));

            switch (_pauseTab)
            {
                case PauseTab.Perks:
                    CollectPausePerks();
                    view.ShowPerks(_pausePerks, _pauseSelectedEffect);
                    break;
                case PauseTab.Player:
                    _pauseStatLines.Clear();
                    var player = PausePlayer;

                    if (player != null)
                    {
                        player.CollectStatLines(_pauseStatLines);
                        AddSetEffectLines(player.Loadout);
                    }

                    // O1 (PLAYTEST_2026-12-17): the shown player's class, in the class screen's own words.
                    var character = player != null ? player.Character : null;
                    var classNote = character != null
                        ? "<b>" + character.DisplayName + "</b>  ·  " + character.Role + "\n" + character.Summary
                        : string.Empty;
                    _pauseStatRow = view.ShowStats(_pauseStatLines, LocalizationService.Resolve("damage per second", "Schaden pro Sekunde"), _pauseStatRow, classNote);
                    break;
                case PauseTab.Towers:
                    _pauseStatLines.Clear();

                    if (_towerService != null)
                    {
                        _towerService.CollectStatLines(_pauseStatLines);
                    }

                    _pauseStatRow = view.ShowStats(_pauseStatLines, LocalizationService.Resolve("DPS (one target)", "SPS (ein Ziel)"), _pauseStatRow);
                    break;
            }
        }

        // Playtest 0.2.4: the Player tab names the set effects active right now - the weapon, its copies,
        // the tier in force and the next one.
        private void AddSetEffectLines(Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime loadout)
        {
            var bonuses = loadout != null ? loadout.ActiveSetBonuses : null;

            if (bonuses == null || bonuses.Count == 0)
            {
                return;
            }

            _pauseStatLines.Add(StatLine.Header(LocalizationService.Resolve("Set effects", "Set-Effekte")));

            foreach (var bonus in bonuses)
            {
                // A stat row holds a short value: the tier's description ran across the next card (720p, 2026-12-05).
                // "×2/5": two copies, the next tier at five.
                var name = (bonus.Weapon != null ? bonus.Weapon.DisplayName : "?") + " ×" + bonus.Copies
                    + (bonus.NextTier != null ? "/" + bonus.NextTier.RequiredCopies : string.Empty);
                _pauseStatLines.Add(StatLine.Plain(name, bonus.Tier != null ? bonus.Tier.DisplayName : "-"));
            }
        }

        // D10: which player the Perks and Player tabs show, in the seat's colour; nothing outside local co-op.
        private string ResolvePausePlayerLabel()
        {
            var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;

            if (!LocalCoop || !ShowsPlayerTab || _pauseSeat >= seats.Count || seats[_pauseSeat] == null)
            {
                return string.Empty;
            }

            var seat = seats[_pauseSeat];
            return "  ·  <color=#" + ColorUtility.ToHtmlStringRGB(seat.Colour) + "><b>" + seat.Label + "</b></color>";
        }

        // Local co-op: the triggers turn the tabs, LB/RB the player on Perks and Player. Null keeps the usual line.
        private string ResolveCoopTabKeys(IInputReader reader)
        {
            if (!LocalCoop)
            {
                return null;
            }

            var tabs = Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "Build", "PreviousTowerType", "LT", "Z") + " / "
                + Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "Build", "NextTowerType", "RT", "X") + " " + LocalizationService.Resolve("Tab", "Tab");
            return !ShowsPlayerTab ? tabs : tabs + "   " + Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "UI", "Previous", "LB", "Q") + " / "
                + Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "UI", "Next", "RB", "E") + " " + LocalizationService.Resolve("Player", "Spieler");
        }

        private string ResolvePauseSubtitle()
        {
            if (_waveManager == null)
            {
                return string.Empty;
            }

            if (_runTimerService == null)
            {
                _runTimerService = FindFirstObjectByType<Heartforge.Gameplay.Waves.RunTimerService>();
            }

            var where = _waveManager.State == WaveState.BossCombat || WaveManager.IsBossNumber(_waveManager.CurrentWaveNumber, _waveManager.TotalWaveCount)
                ? _waveManager.BossLabel
                : LocalizationService.Resolve("wave ", "Welle ") + _waveManager.CurrentWaveNumber + LocalizationService.Resolve(" of ", " von ") + _waveManager.TotalWaveCount;
            return _waveManager.StageLabel + "  ·  " + where
                + (_runTimerService != null ? "  ·  " + Heartforge.Gameplay.Waves.RunTimerService.Format(_runTimerService.ElapsedActiveSeconds) : string.Empty);
        }

        // Cards first, then relics (playtest 2026-09-28: a relic was owned but shown nowhere after
        // its reveal); both with the card face's effect lines.
        private void CollectPausePerks()
        {
            _pausePerks.Clear();
            var player = _pauseSeat > 0 ? PausePlayer : null;
            var hand = player != null && player.Cards != null ? player.Cards : _cardService;
            var cards = hand != null ? hand.SelectedCards : null;
            var relics = hand != null ? hand.SelectedRelics : null;

            foreach (var group in GroupPerkCards(cards))
            {
                var card = group.Key;
                var icons = new List<Sprite>(2);

                for (var tag = 0; card.Tags != null && tag < card.Tags.Length && icons.Count < 2; tag++)
                {
                    var icon = CardTagIconAtlas.ResolveIcon(card.Tags[tag]);

                    if (icon != null)
                    {
                        icons.Add(icon);
                    }
                }

                _pausePerks.Add(new RunOverlayView.PerkEntry(card.DisplayName + (group.Value > 1 ? " ×" + group.Value : string.Empty), card.Description, false, icons,
                    DescribePerkLines(card, hand)));
            }

            for (var index = 0; relics != null && index < relics.Count; index++)
            {
                var relic = relics[index];

                if (relic != null)
                {
                    _pausePerks.Add(new RunOverlayView.PerkEntry(relic.DisplayName, relic.Description, true, null,
                        CardEffectDescriber.DescribeEffectLines(relic.Effects, relic.WeaponModifiers)));
                }
            }

            _pauseSelectedEffect = Mathf.Clamp(_pauseSelectedEffect, 0, Mathf.Max(0, _pausePerks.Count - 1));
        }

        // P1 (PLAYTEST_2026-12-22): one entry per card with its copies, sorted by the card's first tag (the
        // face's first chip, in CardTagType order), then by name; cards without a tag last.
        public static List<KeyValuePair<CardData, int>> GroupPerkCards(IReadOnlyList<CardData> cards)
        {
            var groups = new List<KeyValuePair<CardData, int>>();

            for (var index = 0; cards != null && index < cards.Count; index++)
            {
                var card = cards[index];

                if (card == null)
                {
                    continue;
                }

                var found = groups.FindIndex(each => each.Key.CardId == card.CardId);

                if (found < 0)
                {
                    groups.Add(new KeyValuePair<CardData, int>(card, 1));
                }
                else
                {
                    groups[found] = new KeyValuePair<CardData, int>(groups[found].Key, groups[found].Value + 1);
                }
            }

            groups.Sort((a, b) =>
            {
                var byTag = FirstTagOrder(a.Key).CompareTo(FirstTagOrder(b.Key));
                return byTag != 0 ? byTag : string.Compare(a.Key.DisplayName, b.Key.DisplayName, System.StringComparison.CurrentCultureIgnoreCase);
            });
            return groups;
        }

        private static int FirstTagOrder(CardData card)
        {
            return card.Tags != null && card.Tags.Length > 0 ? (int)card.Tags[0] : int.MaxValue;
        }

        // R3.1 (E6): Reactive Plating's line reads the recharge for every copy the hand holds, not one card's.
        public static List<CardEffectLine> DescribePerkLines(CardData card, CardService hand)
        {
            var lines = CardEffectDescriber.DescribeLines(card);

            for (var index = 0; hand != null && index < lines.Count; index++)
            {
                if (lines[index].Key.Kind == CardEffectKey.CardEffectKind && lines[index].Key.Target == (int)CardEffectTarget.ShieldStacks)
                {
                    lines[index] = CardEffectDescriber.DescribeTotal(lines[index].Key, hand.ShieldStacks);
                }
            }

            return lines;
        }

        private void ShowLeaveDialog()
        {
            var view = OverlayView;

            if (view == null || _waveManager == null)
            {
                return;
            }

            _overlayMode = OverlayMode.Leave;
            var reader = PauseReader;
            var where = _waveManager.StageLabel + ", " + WaveReachedLabel(_waveManager.CurrentWaveNumber);
            view.ShowDialog(
                LocalizationService.Resolve("Leave the run?", "Run verlassen?"),
                LocalizationService.Resolve("It is saved - Continue in the main menu picks it up at " + where + ".",
                    "Er ist gespeichert - Weiter im Hauptmenü setzt ihn bei " + where + " fort."),
                Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter") + "  " + LocalizationService.Resolve("Leave", "Verlassen"),
                Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc") + "  " + LocalizationService.Resolve("Stay", "Bleiben"),
                true,
                true,
                CanEndRun ? Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "System", "Loadout", "View", "I") + "  " + LocalizationService.Resolve("End run…", "Run beenden…") : null);
        }

        // D1: online only the host ends the run (a friend's copy follows it); in local co-op whoever has the pause.
        private bool CanEndRun => _waveManager != null && !Heartforge.Gameplay.Coop.Online.NetSession.IsFollower
            && _waveManager.State != WaveState.Failed && _waveManager.State != WaveState.Completed;

        private void ShowEndRunDialog()
        {
            var view = OverlayView;

            if (view == null)
            {
                return;
            }

            _overlayMode = OverlayMode.EndRun;
            var reader = PauseReader;
            view.ShowDialog(
                LocalizationService.Resolve("End this run?", "Diesen Run beenden?"),
                LocalizationService.Resolve("It counts as finished, without the death penalty.", "Er zählt als beendet, ohne die Strafe für den Tod."),
                Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "Confirm", "A", "Enter") + "  " + LocalizationService.Resolve("End run", "Run beenden"),
                Heartforge.UI.Cards.CardScreenGlyphs.Key(reader, "Cancel", "B", "Esc") + "  " + LocalizationService.Resolve("Stay", "Bleiben"),
                true,
                true);
        }

        // Online: the host left, so a friend's copy leaves the run it was following (NetSession).
        public static void LeaveRunToMainMenu()
        {
            var presenter = FindFirstObjectByType<WaveStatePresenter>();

            if (presenter != null)
            {
                presenter.LeaveToMainMenu();
            }
        }

        // Run end "Try again": the main menu starts a new run at once with the same class, Heat and mode.
        private void TryAgain()
        {
            if (!Heartforge.Gameplay.Coop.Online.NetSession.IsRunning && _waveManager != null)
            {
                Heartforge.UI.MainMenu.MainMenuRouteTargetController.RequestRetry(_waveManager.IsEndless, HeatRules.ActiveLevel);
            }

            LeaveToMainMenu();
        }

        private void LeaveToMainMenu()
        {
            CloseOverlay();

            // The host leaves its running run: the friends cannot play it on, so the session ends for them too.
            // After the run's end it stays, for the next run together.
            if (Heartforge.Gameplay.Coop.Online.NetSession.IsHost && _waveManager != null
                && _waveManager.State != WaveState.Failed && _waveManager.State != WaveState.Completed)
            {
                Heartforge.Gameplay.Coop.Online.NetSession.Stop();
            }

            if (!string.IsNullOrWhiteSpace(_mainMenuSceneName))
            {
                SceneManager.LoadScene(_mainMenuSceneName);
            }
        }

        // The pause menu's Settings tab is the main menu's Settings screen: the same controller and
        // presenter, hosted on this canvas and fed this run's SettingsManager.
        private Heartforge.Settings.SettingsRouteTargetController EnsurePauseSettings()
        {
            if (_pauseSettings != null)
            {
                return _pauseSettings;
            }

            var manager = ResolveSettingsManager();

            if (manager == null || _pausePanel == null)
            {
                return null;
            }

            var host = new GameObject("PauseSettings", typeof(RectTransform));
            host.transform.SetParent(_pausePanel.rectTransform.parent, false);
            MenuKit.Stretch((RectTransform)host.transform);
            _pauseSettings = host.AddComponent<Heartforge.Settings.SettingsRouteTargetController>();
            _pauseSettings.Bind(manager);
            host.AddComponent<Heartforge.Settings.SettingsRouteTargetPresenter>().Bind(_pauseSettings);
            _pauseSettings.TargetChanged += OnPauseSettingsChanged;
            return _pauseSettings;
        }

        private void OnPauseSettingsChanged()
        {
            if (!_pauseSettings.IsOpen && _overlayMode == OverlayMode.Pause && _pauseTab == PauseTab.Settings)
            {
                _pauseTab = PauseTab.Perks;
                ShowPauseScreen();
            }
        }

        private Heartforge.Settings.SettingsManager ResolveSettingsManager()
        {
            if (_settingsManager == null)
            {
                _settingsManager = FindFirstObjectByType<Heartforge.Settings.SettingsManager>();
            }

            return _settingsManager;
        }

        // OTHER_MENUS P2-1: the run's end as the Records row - tiles, the loadout, what the run paid
        // (banked the moment it was earned, so a lost run keeps it), and the best run.
        private RunOverlayView.Summary BuildRunSummary(bool won)
        {
            if (_waveManager != null && _waveManager.IsTutorialRun)
            {
                return BuildTutorialSummary(won);
            }

            if (_waveManager != null && _waveManager.IsEndless)
            {
                return BuildEndlessSummary();
            }

            var summary = new RunOverlayView.Summary
            {
                Title = (won ? LocalizationService.Resolve("RUN WON", "RUN GEWONNEN")
                        : _waveManager != null && _waveManager.EndedVoluntarily ? LocalizationService.Resolve("RUN ENDED", "RUN BEENDET")
                        : LocalizationService.Resolve("RUN LOST", "RUN VERLOREN"))
                    + (Heartforge.Gameplay.Waves.HeatRules.ActiveLevel > 0 ? "  ·  " + Heartforge.Gameplay.Waves.HeatRules.Label(Heartforge.Gameplay.Waves.HeatRules.ActiveLevel) : string.Empty),
                TitleColor = won ? MenuKit.Better : MenuKit.Worse,
            };
            var saveManager = _waveManager != null ? _waveManager.SaveManagerSource : null;
            var history = saveManager != null ? saveManager.LoadRunHistorySaveData() : null;
            Heartforge.SaveSystem.RunHistoryEntry entry = null;

            for (var index = 0; history != null && index < history.Entries.Count; index++)
            {
                if (entry == null || history.Entries[index].StartedUtcTicks > entry.StartedUtcTicks)
                {
                    entry = history.Entries[index];
                }
            }

            var stage = entry != null ? entry.StageReached : _waveManager != null ? _waveManager.StageIndex : 1;
            var wave = entry != null ? entry.WaveReached : _waveManager != null ? _waveManager.CurrentWaveNumber : 1;
            summary.Subtitle = won
                ? LocalizationService.Resolve("Every stage cleared - the Core holds.", "Jede Stage geschafft - der Kern hält.")
                : (_waveManager != null ? _waveManager.FailureCauseLabel + "  ·  " + _waveManager.StageLabel + ", " + WaveReachedLabel(wave) : string.Empty);
            summary.Tiles.Add(("Stage " + stage + "  ·  " + WaveReachedLabel(wave), LocalizationService.Resolve("reached", "erreicht")));
            summary.Tiles.Add((Heartforge.Gameplay.Waves.RunTimerService.Format(entry != null ? entry.ElapsedActiveSeconds : 0f), LocalizationService.Resolve("time", "Zeit")));
            summary.Tiles.Add(((entry != null ? entry.EnemiesKilled : 0).ToString(), LocalizationService.Resolve("enemies defeated", "Gegner besiegt")));
            // A won run is not "ended by - Run completed" (2026-12-05): it names the final boss it beat.
            var finalBoss = _waveManager != null && _waveManager.StageDataAsset != null && _waveManager.StageDataAsset.BossData != null
                ? _waveManager.StageDataAsset.BossData.DisplayName : null;
            summary.Tiles.Add(won
                ? (LocalizationService.Resolve("Victory", "Sieg"), string.IsNullOrEmpty(finalBoss) ? LocalizationService.Resolve("final boss defeated", "Endboss besiegt")
                    : finalBoss + LocalizationService.Resolve(" defeated", " besiegt"))
                : (entry != null ? entry.EndedByLabel : string.Empty, LocalizationService.Resolve("ended by", "Ende durch")));

            AddLoadoutCells(summary, entry != null ? entry.WeaponIds : null, entry != null ? entry.WeaponTiers : null);

            summary.Earnings.Add(("+" + Heartforge.MetaProgression.MetaRewardLedger.RunExperience + LocalizationService.Resolve(" XP", " EP"), MenuKit.Accent));
            AddEarning(summary, Heartforge.MetaProgression.MetaRewardLedger.RunLevelsGained, " level", " levels", " Stufe", " Stufen", MenuKit.Accent);
            AddEarning(summary, Heartforge.MetaProgression.MetaRewardLedger.RunSkillPoints, " Skill Point", " Skill Points", " Skillpunkt", " Skillpunkte", MenuKit.Info);
            AddEarning(summary, Heartforge.MetaProgression.MetaRewardLedger.RunAlloy, " Alloy", " Alloy", " Legierung", " Legierung", new Color(0.77f, 0.55f, 1f, 1f));

            AddExperienceBar(summary, saveManager);
            AddNews(summary, saveManager);
            AddDamageSplit(summary);
            summary.Rewards.AddRange(Heartforge.MetaProgression.MetaRewardLedger.SourceRows());
            summary.Quote = Heartforge.Story.StoryDirector.RunEndLine;
            var best = history != null ? history.BestRun : null;

            if (best != null)
            {
                summary.Best = "Stage " + best.StageReached + ", " + WaveReachedLabel(best.WaveReached)
                    + LocalizationService.Resolve(" in ", " in ") + Heartforge.Gameplay.Waves.RunTimerService.Format(best.ElapsedActiveSeconds)
                    + (best == entry ? LocalizationService.Resolve("   - this run", "   - dieser Run") : string.Empty);
            }

            var statistics = saveManager != null ? saveManager.LoadStatisticsSaveData(new Heartforge.SaveSystem.StatisticsSaveData()) : null;

            if (statistics != null)
            {
                summary.Totals = statistics.TotalRunsStarted + LocalizationService.Resolve(" runs, ", " Runs, ") + statistics.TotalRunsCompleted
                    + LocalizationService.Resolve(" won", " gewonnen");
            }

            return summary;
        }

        // Endless (ENDLESS_RUN_2026-11-17): it only ends at death - round, stage and wave reached, the
        // bosses beaten, what it paid (XP only) and the best Endless run.
        private RunOverlayView.Summary BuildEndlessSummary()
        {
            var round = _waveManager.EndlessRound;
            var summary = new RunOverlayView.Summary
            {
                Title = LocalizationService.Resolve("ENDLESS  ·  ROUND ", "ENDLESS  ·  RUNDE ") + round,
                TitleColor = MenuKit.Accent,
                Subtitle = _waveManager.FailureCauseLabel + "  ·  " + _waveManager.StageLabel + ", " + WaveReachedLabel(_waveManager.CurrentWaveNumber),
            };
            summary.Tiles.Add((LocalizationService.Resolve("Round ", "Runde ") + round + "  ·  Stage " + _waveManager.StageIndex, LocalizationService.Resolve("reached", "erreicht")));
            summary.Tiles.Add((Heartforge.Gameplay.Waves.RunTimerService.Format(_waveManager.RunElapsedActiveSeconds), LocalizationService.Resolve("time", "Zeit")));
            summary.Tiles.Add((_waveManager.RunEnemiesKilled.ToString(), LocalizationService.Resolve("enemies defeated", "Gegner besiegt")));
            summary.Tiles.Add((_waveManager.EndlessBossesBeaten.ToString(), LocalizationService.Resolve("bosses beaten", "Bosse besiegt")));

            var loadout = _playerCombatController != null ? _playerCombatController.Loadout : null;
            var ids = new List<string>();
            var tiers = new List<int>();

            for (var index = 0; loadout != null && index < Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);

                if (slot != null && !slot.IsEmpty)
                {
                    ids.Add(slot.Weapon.WeaponId);
                    tiers.Add(slot.Tier);
                }
            }

            AddLoadoutCells(summary, ids, tiers);
            summary.Earnings.Add(("+" + Heartforge.MetaProgression.MetaRewardLedger.RunExperience + LocalizationService.Resolve(" XP", " EP"), MenuKit.Accent));
            AddEarning(summary, Heartforge.MetaProgression.MetaRewardLedger.RunLevelsGained, " level", " levels", " Stufe", " Stufen", MenuKit.Accent);

            if (Heartforge.Gameplay.Waves.EndlessMarket.LastBankedExperience > 0)
            {
                summary.Earnings.Add((LocalizationService.Resolve("Scrap banked: +", "Schrott eingelöst: +") + Heartforge.Gameplay.Waves.EndlessMarket.LastBankedExperience
                    + LocalizationService.Resolve(" XP", " EP"), MenuKit.Accent));
            }

            var saveManager = _waveManager.SaveManagerSource;
            AddExperienceBar(summary, saveManager);
            AddNews(summary, saveManager);
            AddDamageSplit(summary);
            summary.Rewards.AddRange(Heartforge.MetaProgression.MetaRewardLedger.SourceRows());

            var best = saveManager != null ? saveManager.LoadRunHistorySaveData()?.BestEndless : null;

            if (best != null)
            {
                summary.Best = LocalizationService.Resolve("round ", "Runde ") + best.EndlessRound + ", Stage " + best.StageReached
                    + ", " + WaveReachedLabel(best.WaveReached) + LocalizationService.Resolve(" in ", " in ")
                    + Heartforge.Gameplay.Waves.RunTimerService.Format(best.ElapsedActiveSeconds);
            }

            return summary;
        }

        private void AddDamageSplit(RunOverlayView.Summary summary)
        {
            var catalog = _waveManager != null && _waveManager.MetaProgressionDefinition != null ? _waveManager.MetaProgressionDefinition.UpgradeWeapons : null;
            var lines = RunDamageLedger.Lines(id =>
            {
                var weapon = catalog != null && id != null ? catalog.FindById(id) : null;
                return weapon != null ? weapon.DisplayName : id ?? "?";
            });

            foreach (var line in lines)
            {
                summary.Damage.Add((line.Label, line.Amount, line.IsTower, line.Seat, line.Parts));
            }

            // An online client's ledger holds what the host sent of its own player (RunDamageLedger.ReceiveOwn).
            summary.OwnDamageOnly = Heartforge.Gameplay.Coop.Online.NetSession.IsFollower;
            summary.DamagePlayers = RunDamageLedger.SeatCount(lines);
        }

        // Playtest 2026-11-18 (Q22): classes, weapons, the slot, cards, Core Logs and achievements
        // in green, completed quests with their reward in blue.
        private void AddNews(RunOverlayView.Summary summary, Heartforge.SaveSystem.ISaveManager saveManager)
        {
            var definition = _waveManager != null ? _waveManager.MetaProgressionDefinition : null;
            var meta = saveManager != null && definition != null ? saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData()) : null;
            var statistics = saveManager != null ? saveManager.LoadStatisticsSaveData(new Heartforge.SaveSystem.StatisticsSaveData()) : null;
            var news = Heartforge.MetaProgression.RunNews.Collect(meta, statistics, definition);

            // HEAT_LEVELS: "Heat 5 unlocked for the Vanguard".
            if (Heartforge.Gameplay.Waves.HeatRules.UnlockedThisRun > 0)
            {
                var classId = Heartforge.MetaProgression.RunProgressionSnapshot.Current.CharacterId;
                var className = definition != null && definition.Characters != null ? FindClassName(definition, classId) : classId;
                summary.News.Add((Heartforge.Gameplay.Waves.HeatRules.Label(Heartforge.Gameplay.Waves.HeatRules.UnlockedThisRun)
                    + LocalizationService.Resolve(" unlocked for the ", " freigeschaltet für ") + className, MenuKit.Accent));
            }

            for (var index = 0; index < news.Count; index++)
            {
                summary.News.Add((news[index].Label, news[index].IsQuest ? MenuKit.Info : MenuKit.Better));
            }
        }

        private static string FindClassName(Heartforge.MetaProgression.MetaProgressionDefinitionData definition, string classId)
        {
            foreach (var character in definition.Characters)
            {
                if (character != null && character.CharacterId == classId)
                {
                    return character.DisplayName;
                }
            }

            return classId;
        }

        // Playtest 2026-11-17 (Q5, Q38): the bar runs from the run's start (MetaRewardLedger) to the
        // save as it is now. A run that reached the level cap on the way has no common track to fill
        // along, so it shows its end without the fill.
        private void AddExperienceBar(RunOverlayView.Summary summary, Heartforge.SaveSystem.ISaveManager saveManager)
        {
            var definition = _waveManager != null ? _waveManager.MetaProgressionDefinition : null;
            var meta = saveManager != null && definition != null ? saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData()) : null;

            if (meta == null)
            {
                return;
            }

            var atCap = meta.IsAtLevelCap;
            var sameTrack = Heartforge.MetaProgression.MetaRewardLedger.RunStartAtCap == atCap;
            var gained = atCap ? Heartforge.MetaProgression.MetaRewardLedger.RunTemperGained : Heartforge.MetaProgression.MetaRewardLedger.RunLevelsGained;
            summary.ShowXp = true;
            summary.XpPrefix = atCap ? LocalizationService.Resolve("TEMPER", "HÄRTUNG") : LocalizationService.Resolve("LEVEL", "STUFE");
            summary.XpEndProgress = meta.ExperienceForNextLevel > 0 ? Mathf.Clamp01(meta.Experience / (float)meta.ExperienceForNextLevel) : 1f;
            summary.XpLevelsGained = sameTrack ? gained : 0;
            summary.XpStartLevel = (atCap ? meta.ParagonLevel : meta.Level) - summary.XpLevelsGained;
            summary.XpStartProgress = sameTrack ? Heartforge.MetaProgression.MetaRewardLedger.RunStartProgress : summary.XpEndProgress;
            summary.XpDetail = meta.Experience + " / " + meta.ExperienceForNextLevel
                + LocalizationService.Resolve(" XP to the next", " EP bis zur nächsten");

            var collected = new HashSet<string>();
            Heartforge.SaveSystem.CardCollectionRecord.ResolveCollectedIds(saveManager, collected);
            summary.NextGoal = Heartforge.MetaProgression.NextGoalRules.Resolve(meta, definition, collected);
#if UNITY_EDITOR
            Debug.Log("[RunEnd] next goal: " + (summary.NextGoal ?? "none"));
#endif
        }

        // Playtest 2026-11-17: the guided run now ends after its boss, and it keeps no history entry
        // (it is not a performance), so the normal summary showed the previous run's numbers. This
        // one reads the live run and leaves out what a guided run does not earn or rank.
        // The boss fight counts as the wave after the stage's last (history stores it so, and depth ranks by it), which
        // read "Stage 5 · wave 7" of 6 on the won summary (0.4.2 B8 report): past the last wave it is the boss.
        private string WaveReachedLabel(int wave)
        {
            return WaveManager.WaveLabel(wave, _waveManager != null ? _waveManager.TotalWaveCount : 0);
        }

        private RunOverlayView.Summary BuildTutorialSummary(bool won)
        {
            var summary = new RunOverlayView.Summary
            {
                Title = won ? LocalizationService.Resolve("TUTORIAL COMPLETE", "TUTORIAL ABGESCHLOSSEN") : LocalizationService.Resolve("RUN LOST", "RUN VERLOREN"),
                TitleColor = won ? MenuKit.Better : MenuKit.Worse,
                Subtitle = won
                    ? LocalizationService.Resolve("You know the basics - New Run starts a real run.", "Du kennst die Grundlagen - New Run startet einen echten Run.")
                    : _waveManager.FailureCauseLabel + "  ·  " + _waveManager.StageLabel + ", " + WaveReachedLabel(_waveManager.CurrentWaveNumber),
            };
            summary.Tiles.Add(("Stage " + _waveManager.StageIndex + "  ·  " + WaveReachedLabel(_waveManager.CurrentWaveNumber), LocalizationService.Resolve("reached", "erreicht")));
            summary.Tiles.Add((Heartforge.Gameplay.Waves.RunTimerService.Format(_waveManager.RunElapsedActiveSeconds), LocalizationService.Resolve("time", "Zeit")));
            summary.Tiles.Add((_waveManager.RunEnemiesKilled.ToString(), LocalizationService.Resolve("enemies defeated", "Gegner besiegt")));
            summary.Tiles.Add((won ? LocalizationService.Resolve("Boss defeated", "Boss besiegt") : _waveManager.FailureCauseLabel, LocalizationService.Resolve("ended by", "Ende durch")));

            var loadout = _playerCombatController != null ? _playerCombatController.Loadout : null;
            var ids = new List<string>();
            var tiers = new List<int>();

            for (var index = 0; loadout != null && index < Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);

                if (slot != null && !slot.IsEmpty)
                {
                    ids.Add(slot.Weapon.WeaponId);
                    tiers.Add(slot.Tier);
                }
            }

            AddLoadoutCells(summary, ids, tiers);
            return summary;
        }

        // One cell per weapon: copies count up ("Twin SMG ×2") at the best tier among them.
        private void AddLoadoutCells(RunOverlayView.Summary summary, IReadOnlyList<string> weaponIds, IReadOnlyList<int> weaponTiers)
        {
            var catalog = _waveManager != null && _waveManager.MetaProgressionDefinition != null ? _waveManager.MetaProgressionDefinition.UpgradeWeapons : null;
            var cells = new List<(Heartforge.Gameplay.Weapons.WeaponData Weapon, int Copies, int Tier)>();

            for (var index = 0; weaponIds != null && index < weaponIds.Count; index++)
            {
                var weapon = catalog != null ? catalog.FindById(weaponIds[index]) : null;

                if (weapon == null)
                {
                    continue;
                }

                var tier = Mathf.Clamp(weaponTiers != null && index < weaponTiers.Count ? weaponTiers[index] : 0, 0, 3);
                var found = cells.FindIndex(cell => cell.Weapon == weapon);

                if (found >= 0)
                {
                    cells[found] = (weapon, cells[found].Copies + 1, Mathf.Max(cells[found].Tier, tier));
                }
                else
                {
                    cells.Add((weapon, 1, tier));
                }
            }

            for (var index = 0; index < cells.Count && summary.Loadout.Count < 6; index++)
            {
                var cell = cells[index];
                var rarity = (CardRarity)cell.Tier;
                summary.Loadout.Add((cell.Weapon.Presentation != null ? cell.Weapon.Presentation.ResolveIconSprite() : null,
                    cell.Weapon.DisplayName + (cell.Copies > 1 ? "  ×" + cell.Copies : string.Empty),
                    Heartforge.UI.Cards.CardFacePresentation.RarityLabel(rarity), Heartforge.UI.Cards.CardRarityPalette.Resolve(rarity)));
            }
        }

        private static void AddEarning(RunOverlayView.Summary summary, int amount, string one, string many, string oneDe, string manyDe, Color tone)
        {
            if (amount > 0)
            {
                summary.Earnings.Add(("+" + amount + LocalizationService.Resolve(amount == 1 ? one : many, amount == 1 ? oneDe : manyDe), tone));
            }
        }

        private string ResolveHeaderLabel()
        {
            if (_waveManager.State == WaveState.BossCombat)
            {
                return LocalizationService.Resolve("Boss Encounter", "Boss-Begegnung");
            }

            if (_waveManager.State == WaveState.Failed)
            {
                return LocalizationService.Resolve("Run Failed", "Run gescheitert");
            }

            if (WaveManager.IsBossNumber(_waveManager.CurrentWaveNumber, _waveManager.TotalWaveCount))
            {
                return LocalizationService.Resolve("Boss Encounter", "Boss-Begegnung");
            }

            return LocalizationService.Resolve("Wave ", "Welle ") + _waveManager.CurrentWaveNumber + "/" + _waveManager.TotalWaveCount;
        }

        private void OnWaveStarted(WaveProgressEventArgs eventArgs)
        {
            var label = string.IsNullOrWhiteSpace(eventArgs.Label) ? LocalizationService.Resolve("Wave ", "Welle ") + eventArgs.WaveIndex : eventArgs.Label;

            // CORE_PROTECTION_FEEL D11: what the Core carried out of the last stage, on the first
            // banner of the new one - the transition's own banner is replaced by this one in the
            // same frame, so this is the one the player actually sees.
            var enteredByTransition = _stageEnteredByTransition;

            if (enteredByTransition && eventArgs.WaveIndex == 1 && _coreHitReceiver != null)
            {
                label += "   ·   " + LocalizationService.Resolve("Core ", "Kern ") + Mathf.RoundToInt(_coreHitReceiver.CurrentHealthNormalized * 100f) + "%";
            }

            _stageEnteredByTransition = false;

            // Endless Q46: a new round is announced on the banner instead of a story line.
            if (_waveManager != null && _waveManager.IsEndless && eventArgs.WaveIndex == 1 && _waveManager.StageIndex == 1 && _waveManager.EndlessRound > 1)
            {
                var round = _waveManager.EndlessRound;
                label = LocalizationService.Resolve("ROUND ", "RUNDE ") + round + "   ·   "
                    + LocalizationService.Resolve("enemies +", "Gegner +") + Mathf.RoundToInt((EndlessRules.HealthMultiplier(round) - 1f) * 100f) + " %"
                    + (EndlessRules.ExtraBursts(round) > 0 ? LocalizationService.Resolve("  ·  one more burst", "  ·  ein Schub mehr") : string.Empty);
            }

            // ARENA_EVENTS: the wave's event is announced on its banner (with the warning cue).
            if (ArenaEventRuntime.Announced != null)
            {
                label += "   ·   " + ArenaEventRuntime.Announced.DisplayName.ToUpperInvariant();
            }

            ShowBanner(label, ResolveBannerColor(eventArgs.IsEliteEncounter, false));

            // The "Confirm begins the encounter" gate belongs to the start of a session. When the
            // presenter bound after the first wave had started, it used to open at Stage 2's first
            // wave instead - mid-run, frozen, right after the boss (autopilot 2026-11-17).
            if (enteredByTransition)
            {
                _hasShownStartOverlay = true;
            }

            // Online, the host's gate starts the encounter for everyone (and freezes every copy until then);
            // a client's own gate would only hold the others.
            if (!_hasShownStartOverlay && eventArgs.WaveIndex == 1 && _overlayMode != OverlayMode.Tutorial
                && !Heartforge.Gameplay.Coop.Online.NetSession.IsFollower)
            {
                _hasShownStartOverlay = true;
                OpenOverlay(OverlayMode.Start, label, LocalizationService.Resolve("Confirm begins the encounter.", "Bestätigen startet die Begegnung."));
            }
        }

        // The XP a wave pays, on the banner that announces it (playtest 2026-09-29: "I want to get
        // EXP per wave") - the one moment the player is already looking at the result of the wave.
        private void OnWaveCompleted(WaveProgressEventArgs eventArgs)
        {
            var experience = Heartforge.MetaProgression.MetaRewardLedger.ResolveWaveExperience(_waveManager != null ? _waveManager.StageIndex : 1);

            // CORE_PROTECTION_FEEL D10: a whole Core takes the banner's headline in place of "Wave
            // Clear" - the banner's text area holds one short line (664 px at 30 pt), and "Wave Clear
            // +25 XP · Core untouched" wrapped onto a second line under the plate (probe 2026-10-12).
            // The Scrap it paid and the streak go to the notification line.
            var defense = _waveManager != null ? _waveManager.CoreDefense : null;
            var headline = defense != null && defense.LastWaveClear.Untouched
                ? LocalizationService.Resolve("Core untouched", "Kern unversehrt")
                : LocalizationService.Resolve("Wave cleared", "Welle geschafft");
            ShowBanner(headline + "   +" + experience + " XP", new Color(0.84f, 0.97f, 0.9f, 0.98f));
        }

        private void OnIntermissionStarted(WaveProgressEventArgs eventArgs)
        {
            if (_waveManager != null && _waveManager.IsBuildPhaseAfterBoss)
            {
                ShowBanner(LocalizationService.Resolve("Stage cleared - build before the next one", "Stage geschafft - bauen vor der nächsten"), new Color(0.84f, 0.97f, 0.9f, 0.98f));
                return;
            }

            var isBossIncoming = !string.IsNullOrWhiteSpace(eventArgs.Label) && eventArgs.Label.IndexOf("Boss", System.StringComparison.OrdinalIgnoreCase) >= 0;
            ShowBanner(isBossIncoming ? LocalizationService.Resolve("Boss Incoming", "Boss naht") : LocalizationService.Resolve("Intermission", "Zwischenphase"), ResolveBannerColor(eventArgs.IsEliteEncounter, isBossIncoming));
        }

        private void OnStageStarted(StageEventArgs eventArgs)
        {
            var detailLabel = string.IsNullOrWhiteSpace(eventArgs.DetailLabel) ? eventArgs.StageLabel : eventArgs.DetailLabel;
            ShowBanner(eventArgs.StageLabel + " | " + detailLabel, new Color(0.9f, 0.94f, 1f, 0.98f));
        }

        private void OnStageCompleted(StageEventArgs eventArgs)
        {
            var detailLabel = string.IsNullOrWhiteSpace(eventArgs.DetailLabel) ? LocalizationService.Resolve("Stage Complete", "Stage abgeschlossen") : eventArgs.DetailLabel;
            ShowBanner(detailLabel, new Color(0.95f, 0.96f, 1f, 0.98f));
        }

        private bool _stageEnteredByTransition;
        private int _bannerBaseFontSize;

        private void OnStageTransitioned(StageEventArgs eventArgs)
        {
            _stageEnteredByTransition = !eventArgs.IsFinalStage;

            if (string.IsNullOrWhiteSpace(eventArgs.DetailLabel))
            {
                return;
            }

            ShowBanner(
                eventArgs.DetailLabel,
                eventArgs.IsFinalStage ? new Color(1f, 0.93f, 0.72f, 0.98f) : new Color(0.88f, 0.96f, 1f, 0.98f));
        }

        // OTHER_MENUS P3-1: with the new HUD the ornate plate goes - it said what the wave block
        // already says, in grey on grey. Its message becomes the wave block's line for as long as
        // the plate stood (CombatHudPresenter pulses it).
        public string Announcement => _bannerTimer > 0f ? _announcement : string.Empty;

        public float AnnouncementAge => BannerDisplaySeconds - _bannerTimer;

        private string _announcement = string.Empty;

        private void ShowBanner(string message, Color tint)
        {
            if (Heartforge.UI.Gameplay.CombatHudPresenter.HasNewLayout(_authoredHudRoot))
            {
                _announcement = message;
                _bannerTimer = BannerDisplaySeconds;
                HideBanner();
                return;
            }

            if (_bannerImage == null || _bannerText == null)
            {
                return;
            }

            _bannerImage.color = tint;

            // The plate shows one line, and a longer message - "Core untouched +25 XP", many German
            // ones - wrapped its last word under the plate (core probe 2026-10-12). Best Fit cannot
            // catch it: the text rect is taller than the plate, so two lines "fit". The one-line
            // width is measured instead and the font shrinks just enough, never above the scene's
            // size; position and size stay the scene's.
            if (_bannerBaseFontSize <= 0)
            {
                _bannerBaseFontSize = _bannerText.fontSize;
            }

            _bannerText.fontSize = _bannerBaseFontSize;
            _bannerText.text = message;
            var available = _bannerText.rectTransform.rect.width;
            var needed = _bannerText.preferredWidth;

            if (available > 1f && needed > available)
            {
                _bannerText.fontSize = Mathf.Max(16, Mathf.FloorToInt(_bannerBaseFontSize * available / needed));
            }

            _bannerImage.gameObject.SetActive(true);

            // Playtest 2026-09-28: "wave banner is behind the HUD". Draw order inside a canvas is
            // sibling order, and the banner is created before the HUD panels around it, so it was
            // permanently underneath them. Raised on show rather than at build time because other
            // things (the pause overlay) also claim the top and must keep it.
            _bannerImage.rectTransform.SetAsLastSibling();
            _bannerTimer = BannerDisplaySeconds;
        }

        // CombatHudPresenter hides its wave block while this is up: the banner sits over it and says
        // the same thing in larger letters.
        public bool IsBannerShowing => _bannerImage != null && _bannerImage.gameObject.activeInHierarchy;

        private void HideBanner()
        {
            if (_bannerImage != null)
            {
                _bannerImage.gameObject.SetActive(false);
            }
        }

        // Playtest 2026-09-22: "unclear how to enter the weapon upgrade menu; figured out it is bound
        // to I - make this bind visible." Shown in every Intermission line, with the active device's
        // binding (I on keyboard, the Select/View button on a pad).
        private string ResolveLoadoutHint()
        {
            var reader = InputReader as HeartforgeInputReader;
            var key = reader != null
                ? reader.GetBindingDisplayString("System", "Loadout", reader.IsUsingGamepad ? "Gamepad" : "Keyboard&Mouse")
                : string.Empty;

            if (string.IsNullOrWhiteSpace(key))
            {
                key = reader != null && reader.IsUsingGamepad ? "Select" : "I";
            }

            return LocalizationService.Resolve("  |  " + key.ToUpperInvariant() + ": Weapons", "  |  " + key.ToUpperInvariant() + ": Waffen");
        }

        private string ResolveCurrencyText()
        {
            return _resourceWalletService != null
                ? _resourceWalletService.DisplayLabel + ": " + _resourceWalletService.CurrentAmount
                : LocalizationService.Resolve("Resources: --", "Ressourcen: --");
        }

        // Open Topics 3.3: the bars themselves live in HudHealthBars; this only feeds them.
        private HudHealthBars _healthBars;

        private void UpdateHealthBars()
        {
            if (_healthBars == null || !_healthBars.IsAlive)
            {
                _healthBars = HudHealthBars.TryCreate(_playerHealthText, _coreHealthText);

                if (_healthBars == null)
                {
                    return;
                }
            }

            _healthBars.Show(
                _playerCombatController != null ? _playerCombatController.CurrentHealthNormalized : 1f,
                ResolveCoreHealthNormalized());
        }

        private Text _runTimerText;
        private Heartforge.Gameplay.Waves.RunTimerService _runTimerService;

        // One line: elapsed unpaused time, then the profile level and its XP progress. Active time
        // rather than wall clock, because a clock that ticks while the game is paused feels broken;
        // both are still stored, and the run-end record carries the pair.
        private void UpdateRunTimerReadout()
        {
            if (_runTimerText == null)
            {
                return;
            }

            var manager = ResolveSettingsManager();
            var show = manager != null && manager.RuntimeSettings != null && manager.RuntimeSettings.ShowRunTimer;

            if (_runTimerText.gameObject.activeSelf != show)
            {
                _runTimerText.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            if (_runTimerService == null)
            {
                _runTimerService = FindFirstObjectByType<Heartforge.Gameplay.Waves.RunTimerService>();
            }

            var elapsed = _runTimerService != null
                ? Heartforge.Gameplay.Waves.RunTimerService.Format(_runTimerService.ElapsedActiveSeconds)
                : "0:00";

            // Read live from the save, not from RunProgressionSnapshot: that snapshot is frozen at
            // run start by design, and the level is the one thing here that moves during a run.
            // LoadMetaProgressionSaveData returns the manager's cached instance, so this is a field
            // read rather than a file read.
            var saveManager = _waveManager != null ? _waveManager.SaveManagerSource : null;
            var definition = _waveManager != null ? _waveManager.MetaProgressionDefinition : null;
            var metaSaveData = saveManager != null && definition != null
                ? saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData())
                : null;

            if (metaSaveData == null)
            {
                _runTimerText.text = elapsed;
                return;
            }

            metaSaveData.EnsureLevelFloor();
            // Past the cap the bar is the next Temper level (levelling v3).
            _runTimerText.text = elapsed + (metaSaveData.IsAtLevelCap ? "   " + LocalizationService.Resolve("Temper ", "Härtung ") + metaSaveData.ParagonLevel : "   Lv " + metaSaveData.Level)
                + "  " + metaSaveData.Experience + "/" + metaSaveData.ExperienceForNextLevel;
        }

        private string ResolvePlayerHealthText()
        {
            return _playerCombatController != null
                ? LocalizationService.Resolve("Player ", "Spieler ") + (_playerCombatController.CurrentHealthNormalized * 100f).ToString("0") + "%"
                : LocalizationService.Resolve("Player --", "Spieler --");
        }

        private float ResolveCoreHealthNormalized()
        {
            return _coreHitReceiver != null ? _coreHitReceiver.CurrentHealthNormalized : 1f;
        }

        private string ResolveCoreHealthText()
        {
            return _coreHitReceiver != null
                ? Heartforge.UI.LocalizationService.Resolve("Core ", "Kern ") + (_coreHitReceiver.CurrentHealthNormalized * 100f).ToString("0") + "%"
                : "Core --";
        }

        private void ResolveOrBuildHud()
        {
            if (TryBindAuthoredHud())
            {
                EnsureOverlayWidgets();
                return;
            }

            // HUDCanvas.unity's additive load completes at the end of this frame, after Start().
            // Building the procedural fallback HUD here is what produced the playtest report
            // "Player %, Core % and currency are shown shortly in white but disappear after some
            // seconds" (2026-09-19): the white placeholder rendered for a frame or so and was then
            // covered by the real HUDCanvas arriving on top of it. Wait for CanvasSceneReady
            // instead - OnCanvasSceneReady() drives the real bind once the objects exist.
            if (AdditiveCanvasSceneLoader.IsScenePending(AdditiveCanvasSceneLoader.HudCanvasSceneName))
            {
                return;
            }

            BuildCanvas();
        }

        // HUDCanvas.unity (Assets/Scenes/HUDCanvas.unity) is loaded additively by
        // AdditiveCanvasSceneLoader, so it is never a child of this presenter's own GameObject -
        // GameObject.Find() searches every loaded scene, which transform.Find() (own-children-only)
        // cannot do. Re-resolved fresh on every call rather than trusting the cached _authored*
        // fields, matching CardRewardPresenter/ShopPresenter's identical fix.
        private bool TryBindAuthoredHud()
        {
            var canvasObject = GameObject.Find(HudCanvasName);
            var canvasRect = canvasObject != null ? canvasObject.transform as RectTransform : null;
            _authoredHudRoot = canvasRect != null ? canvasRect.Find(HudRootName) as RectTransform : null;

            if (_authoredHudRoot == null)
            {
                return false;
            }

            _authoredStatusPanelImage = _authoredHudRoot.Find(HudFrameName) != null ? _authoredHudRoot.Find(HudFrameName).GetComponent<Image>() : null;
            _authoredCurrencyText = _authoredHudRoot.Find(CurrencyName) != null ? _authoredHudRoot.Find(CurrencyName).GetComponent<Text>() : null;
            _authoredPlayerHealthText = _authoredHudRoot.Find(PlayerHealthName) != null ? _authoredHudRoot.Find(PlayerHealthName).GetComponent<Text>() : null;
            _authoredCoreHealthText = _authoredHudRoot.Find(CoreHealthName) != null ? _authoredHudRoot.Find(CoreHealthName).GetComponent<Text>() : null;
            _authoredWaveText = _authoredHudRoot.Find(WaveName) != null ? _authoredHudRoot.Find(WaveName).GetComponent<Text>() : null;
            _authoredTowerText = _authoredHudRoot.Find(TowerInfoName) != null ? _authoredHudRoot.Find(TowerInfoName).GetComponent<Text>() : null;
            _authoredStateText = _authoredHudRoot.Find(StateInfoName) != null ? _authoredHudRoot.Find(StateInfoName).GetComponent<Text>() : null;

            if (_authoredStatusPanelImage != null)
            {
                // The scene's authored reference to hud_frame_panel.png's sprite sub-asset was
                // saved back when that texture's Sprite Editor import was broken (rect outside
                // texture bounds - fixed earlier, but fixing the import doesn't repair a reference
                // already baked into the scene as pointing at a since-regenerated/missing sprite).
                // Reassigning from the runtime-built sprite (made directly from the raw Texture2D,
                // bypassing the Sprite Editor sub-asset system entirely) sidesteps that permanently
                // instead of depending on the scene's on-disk reference happening to still resolve.
                _authoredStatusPanelImage.sprite = _statusPanelSprite;
            }

            _statusPanelRect = _authoredStatusPanelImage != null ? _authoredStatusPanelImage.rectTransform : null;
            _currencyText = _authoredCurrencyText;
            _playerHealthText = _authoredPlayerHealthText;
            _coreHealthText = _authoredCoreHealthText;
            _waveText = _authoredWaveText;
            _towerText = _authoredTowerText;
            _stateText = _authoredStateText;

            // GetComponentInParent<Canvas>() includes the object it's called on, not just true
            // ancestors - "HUD" (_authoredHudRoot) carries its own nested Canvas (m_OverrideSorting
            // so the small status box gets a local sort order), so this used to resolve to that
            // nested Canvas instead of HUDCanvas's true root. .rootCanvas walks the rest of the way
            // up regardless of how many nested Canvases sit in between.
            var nearestHudCanvas = _authoredHudRoot.GetComponentInParent<Canvas>();
            _canvas = nearestHudCanvas != null ? nearestHudCanvas.rootCanvas : null;
            return _statusPanelRect != null && _waveText != null && _stateText != null;
        }

        // Playtest 2026-09-21: "HUD information are still not consistent there. I started at stage 5
        // and they are not visible."
        //
        // The procedural fallback HUD is built on this component's own GameObject when HUDCanvas has
        // not arrived yet. Once the authored HUD does arrive, TryBindAuthoredHud repoints every text
        // field at the authored labels - but the fallback's own StatusPanel and its now-orphaned
        // child texts were left in the scene, in the same screen corner, frozen at whatever they last
        // displayed. The player sees that stale panel; every diagnostic that reads the authored
        // labels sees correct values. Both are true at once, which is why this read as "sporadic".
        //
        // Starting on a later stage through the debug stage-select makes it far more likely, because
        // the extra save-resolution work delays HUDCanvas past the frame this presenter first runs.
        private void DiscardProceduralFallbackHud()
        {
            if (!_builtProceduralFallback)
            {
                return;
            }

            _builtProceduralFallback = false;

            var fallbackPanel = transform.Find("StatusPanel");

            if (fallbackPanel != null)
            {
                // Renamed and deactivated before Destroy: Destroy is deferred to end of frame and
                // the object stays findable by name until then, which has already caused a rebuild
                // to parent new content under a doomed object once in this project.
                fallbackPanel.name = "StatusPanel_Discarded";
                fallbackPanel.gameObject.SetActive(false);
                Destroy(fallbackPanel.gameObject);
            }

            // The fallback also added a Canvas to this GameObject. Leaving it enabled keeps an empty
            // screen-space canvas alive on CombatRuntime for the rest of the run.
            var localCanvas = gameObject.GetComponent<Canvas>();

            if (localCanvas != null && _canvas != localCanvas)
            {
                localCanvas.enabled = false;
            }
        }

        // Two art requests from the 2026-09-21 playtest, both additive so they respect the rule
        // that scene-authored canvas layout is never reasserted by code:
        //
        //   "wave_banner.png is not in use for the WAVE text. I want wave_banner.png"
        //   "resource_primary_icon.png - use it for the resource"
        //
        // Both are inserted as siblings of the label they decorate, copying that label's rect rather
        // than positioning themselves, and pushed behind it in the hierarchy so the text stays on
        // top. If the authored layout moves, they move with it.
        private void EnsureHudDecorations()
        {
            EnsureWaveBannerBacking();
            EnsureCurrencyIcon();
        }

        private void EnsureWaveBannerBacking()
        {
            if (_waveText == null || _waveBannerSprite == null)
            {
                return;
            }

            var parent = _waveText.rectTransform.parent as RectTransform;

            if (parent == null || parent.Find(WaveBannerBackingName) != null)
            {
                return;
            }

            // Retired 2026-09-22: 9-slicing wave_banner.png behind the one-line HUD wave text had
            // the same squash problem as the announcement banner (end caps only, no frame), and at
            // that size the art cannot be shown whole. The art now lives on the announcement banner.
            if (_waveBannerSprite != null)
            {
                return;
            }

            var backing = CreateImage(WaveBannerBackingName, parent, _waveBannerSprite, new Color(1f, 1f, 1f, 0.92f), ResolvePanelType(_waveBannerSprite));
            var source = _waveText.rectTransform;
            var rect = backing.rectTransform;

            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.anchoredPosition = source.anchoredPosition;

            // A little wider and taller than the text it sits behind, so the banner frames the label
            // instead of being clipped to it.
            rect.sizeDelta = source.sizeDelta + new Vector2(18f, 6f);
            rect.offsetMin = source.offsetMin - new Vector2(9f, 3f);
            rect.offsetMax = source.offsetMax + new Vector2(9f, 3f);

            backing.raycastTarget = false;

            // Behind the text, and behind it specifically rather than at index 0, so it does not
            // slide under an unrelated sibling that is meant to be further back.
            rect.SetSiblingIndex(source.GetSiblingIndex());
        }

        private void EnsureCurrencyIcon()
        {
            // The new layout's Economy group carries its own Scrap icon beside the hidden label.
            if (_currencyText == null || Heartforge.UI.Gameplay.CombatHudPresenter.HasNewLayout(_authoredHudRoot))
            {
                return;
            }

            var parent = _currencyText.rectTransform.parent as RectTransform;

            if (parent == null || parent.Find(CurrencyIconName) != null)
            {
                return;
            }

            var sprite = DebugSpriteFactory.LoadProjectSprite(CurrencyIconPath);

            if (sprite == null)
            {
                return;
            }

            var icon = CreateImage(CurrencyIconName, parent, sprite, Color.white, Image.Type.Simple);
            var source = _currencyText.rectTransform;
            var rect = icon.rectTransform;

            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMin;
            rect.pivot = new Vector2(1f, 0.5f);

            // Sits immediately left of the currency label, vertically centred on it.
            rect.anchoredPosition = source.anchoredPosition + new Vector2(-4f, 0f);
            rect.sizeDelta = new Vector2(CurrencyIconSize, CurrencyIconSize);

            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }

        private void EnsureOverlayWidgets()
        {
            if (_authoredHudRoot == null)
            {
                return;
            }

            // Overlays (wave banner, pause/failed modal) must be screen-centered, not confined to
            // the small top-right HUD status box - parent them on the full-screen HUD canvas
            // instead of _authoredHudRoot. Falls back to _authoredHudRoot only if the canvas
            // somehow can't be resolved, so overlays never end up unparented.
            //
            // Root cause of the recurring "WaveBanner/PausePanel duplicated under HUD" bug
            // (2026-09-15, again 2026-09-17): _authoredHudRoot ("HUD") carries its own nested
            // Canvas (m_OverrideSorting, for the status box's local sort order).
            // GetComponentInParent<Canvas>() includes the object it's called on, not just true
            // ancestors, so this always resolved to that nested Canvas on "HUD" itself -
            // overlayParent silently collapsed to _authoredHudRoot every time. WaveBanner/
            // PausePanel actually live one level up, under HUDCanvas's true root, so
            // overlayParent.Find(...) below always missed and created fresh duplicates inside
            // "HUD" instead of reusing them. .rootCanvas walks the rest of the way up past any
            // number of nested Canvases to the real outermost one.
            var nearestCanvas = _authoredHudRoot.GetComponentInParent<Canvas>();
            var canvasRect = nearestCanvas != null
                ? nearestCanvas.rootCanvas.transform as RectTransform
                : null;
            var overlayParent = canvasRect != null ? canvasRect : _authoredHudRoot;

            if (_bannerImage == null)
            {
                // Look for an already-authored WaveBanner before creating one - this method runs on
                // every Awake() (including edit-mode ExecuteAlways passes), and blindly creating a
                // new GameObject each time left dozens of orphaned duplicates in the scene, one of
                // which could be stuck active from an interrupted session with no live script
                // reference left to hide it again.
                var existingBannerRect = overlayParent.Find("WaveBanner") as RectTransform;

                // Older scenes may still have the banner parented under the HUD status box from
                // before this fix - reparent it onto the full-screen canvas instead of leaving a
                // second, differently-parented copy behind.
                if (existingBannerRect == null && overlayParent != _authoredHudRoot)
                {
                    existingBannerRect = _authoredHudRoot.Find("WaveBanner") as RectTransform;

                    if (existingBannerRect != null)
                    {
                        existingBannerRect.SetParent(overlayParent, false);
                    }
                }

                if (existingBannerRect != null)
                {
                    _bannerImage = existingBannerRect.GetComponent<Image>();
                    var existingBannerTextTransform = existingBannerRect.Find("WaveBannerText");
                    _bannerText = existingBannerTextTransform != null ? existingBannerTextTransform.GetComponent<Text>() : null;
                }

                if (_bannerImage == null || _bannerText == null)
                {
                    var bannerPanel = CreateImage("WaveBanner", overlayParent, _waveBannerSprite != null ? _waveBannerSprite : _statusPanelSprite, new Color(1f, 1f, 1f, 0.98f), ResolveBannerImageType());
                    var bannerRect = bannerPanel.rectTransform;
                    bannerRect.anchorMin = new Vector2(0.5f, 1f);
                    bannerRect.anchorMax = new Vector2(0.5f, 1f);
                    bannerRect.pivot = new Vector2(0.5f, 1f);
                    bannerRect.anchoredPosition = new Vector2(0f, -28f);
                    bannerRect.sizeDelta = new Vector2(BannerWidth, BannerHeight);
                    _bannerImage = bannerPanel;

                    _bannerText = CreateText("WaveBannerText", bannerRect, 30, TextAnchor.MiddleCenter, new Color(0.1f, 0.12f, 0.16f, 0.95f));
                    StretchToParent(_bannerText.rectTransform, Vector2.zero, Vector2.one, BannerTextInsetMin, BannerTextInsetMax);
                }

                // Re-apply the sprite/layout unconditionally, even when reusing an existing banner
                // found by name above - a banner Image left over from before the runtime sprites
                // loaded correctly would otherwise keep a stale/null sprite forever (rendering as
                // a blank white rectangle) since the create-new branch above only runs when no
                // existing banner was found at all.
                var reusedBannerSprite = _waveBannerSprite != null ? _waveBannerSprite : _statusPanelSprite;
                _bannerImage.sprite = reusedBannerSprite;
                _bannerImage.type = ResolveBannerImageType();
                _bannerImage.preserveAspect = _waveBannerSprite != null;
                var reusedBannerRect = _bannerImage.rectTransform;
                reusedBannerRect.anchorMin = new Vector2(0.5f, 1f);
                reusedBannerRect.anchorMax = new Vector2(0.5f, 1f);
                reusedBannerRect.pivot = new Vector2(0.5f, 1f);

                // The height below the screen top is the scene's (CLAUDE.md: canvas layout is
                // scene-driven). Since 2026-10-21 HudLayoutTool puts it under the wave block and the
                // notification strip; reasserting 28 here put it back on top of both.
                reusedBannerRect.anchoredPosition = new Vector2(0f, Mathf.Min(-28f, reusedBannerRect.anchoredPosition.y));
                reusedBannerRect.sizeDelta = new Vector2(BannerWidth, BannerHeight);

                if (_bannerText != null)
                {
                    StretchToParent(_bannerText.rectTransform, Vector2.zero, Vector2.one, BannerTextInsetMin, BannerTextInsetMax);
                }

                // _bannerTimer starts at 0 (no countdown restored across a domain reload), so
                // whichever banner we ended up bound to must start hidden regardless of whatever
                // active state it was left in.
                _bannerImage.gameObject.SetActive(false);
            }

            if (_pausePanel == null)
            {
                var existingPausePanel = overlayParent.Find("PausePanel") as RectTransform;

                // Same reparent-if-found-in-the-old-location handling as the wave banner above.
                if (existingPausePanel == null && overlayParent != _authoredHudRoot)
                {
                    existingPausePanel = _authoredHudRoot.Find("PausePanel") as RectTransform;

                    if (existingPausePanel != null)
                    {
                        existingPausePanel.SetParent(overlayParent, false);
                    }
                }

                var existingPauseImage = existingPausePanel != null ? existingPausePanel.GetComponent<Image>() : null;

                if (existingPauseImage != null)
                {
                    _pausePanel = existingPauseImage;
                    var existingTitleTransform = existingPausePanel.Find("PauseTitle");
                    var existingBodyTransform = existingPausePanel.Find("PauseBody");
                    _pauseTitleText = existingTitleTransform != null ? existingTitleTransform.GetComponent<Text>() : null;
                    _pauseBodyText = existingBodyTransform != null ? existingBodyTransform.GetComponent<Text>() : null;
                }

                if (_pausePanel == null || _pauseTitleText == null || _pauseBodyText == null)
                {
                    var modalSprite = _modalPanelSprite != null ? _modalPanelSprite : _statusPanelSprite;
                    _pausePanel = CreateImage("PausePanel", overlayParent, modalSprite, new Color(1f, 1f, 1f, 0.98f), ResolvePanelType(modalSprite));

                    _pauseTitleText = CreateText("PauseTitle", _pausePanel.rectTransform, 30, TextAnchor.UpperCenter, new Color(0.08f, 0.12f, 0.17f, 0.98f));
                    _pauseBodyText = CreateText("PauseBody", _pausePanel.rectTransform, 18, TextAnchor.MiddleCenter, new Color(0.1f, 0.12f, 0.16f, 0.96f));
                }

                // Re-apply sprite and layout unconditionally, even when reusing an existing panel
                // found by name above - an old panel from before this fix would otherwise keep its
                // stale (too-small, or null-sprite) state forever, since the block above only runs
                // when creating fresh.
                var reusedModalSprite = _modalPanelSprite != null ? _modalPanelSprite : _statusPanelSprite;
                _pausePanel.sprite = reusedModalSprite;
                _pausePanel.type = ResolvePanelType(reusedModalSprite);
                var reusedPauseRect = _pausePanel.rectTransform;
                reusedPauseRect.anchorMin = new Vector2(0.5f, 0.5f);
                reusedPauseRect.anchorMax = new Vector2(0.5f, 0.5f);
                reusedPauseRect.pivot = new Vector2(0.5f, 0.5f);
                reusedPauseRect.anchoredPosition = Vector2.zero;
                reusedPauseRect.sizeDelta = new Vector2(PausePanelWidth, PausePanelHeight);
                StretchToParent(_pauseTitleText.rectTransform, Vector2.zero, Vector2.one, new Vector2(FrameBorderHorizontal, 255f), new Vector2(-FrameBorderHorizontal, -FrameBorderTop));
                StretchToParent(_pauseBodyText.rectTransform, Vector2.zero, Vector2.one, new Vector2(FrameBorderHorizontal, FrameBorderBottom), new Vector2(-FrameBorderHorizontal, -260f));

                // Pause visibility is driven explicitly elsewhere (not by a timer), so only force it
                // closed here if we just bound to a pre-existing panel left open from a stuck state.
                _pausePanel.gameObject.SetActive(false);
            }
        }

        private string ResolveTowerText()
        {
            // The shop's own footer carries the selected offer since 2026-10-20 (card faces); the
            // HUD repeating it in small print behind the overlay was noise.
            if (_shopService != null && _shopService.IsOpen)
            {
                return string.Empty;
            }

            return _towerService != null ? _towerService.SelectedSlotSummary : string.Empty;
        }

        private void ResolveRuntimeReferences()
        {
            _resourceWalletService = GetComponent<ResourceWalletService>();
            _shopService = GetComponent<ShopService>();
            _towerService = GetComponent<TowerService>();
            _cardRewardController = GetComponent<CardRewardController>();
            _cardService = GetComponent<CardService>();
            _playerCombatController = Heartforge.Gameplay.Combat.PlayerCombatController.FindPrimary();

            if (_coreHitReceiver == null)
            {
                var coreObject = GameObject.Find(CombatHitReceiver.CoreAnchorObjectName);
                _coreHitReceiver = coreObject != null ? coreObject.GetComponent<CombatHitReceiver>() : null;
            }
        }

        // Called by TutorialService. Returns false (and shows nothing) if another overlay already
        // owns the screen - the caller is expected to retry later rather than force its way in,
        // since only one overlay may ever hold Time.timeScale at a time.
        public bool TryShowTutorialBeat(string title, string body, System.Action onDismissed)
        {
            if (_overlayMode != OverlayMode.None)
            {
                return false;
            }

            // A beat opened over the card reward or the shop covers the choice the player is making
            // (tutorial run 2026-10-07: beats 6 and 7 opened on the reward screen). The tutorial
            // retries every frame, so refusing here only holds the beat until the screen closes.
            if ((_waveManager != null && _waveManager.State == WaveState.Reward)
                || (_cardRewardController != null && _cardRewardController.IsOpen)
                || (_shopService != null && _shopService.IsOpen))
            {
                return false;
            }

            _tutorialBeatDismissed = onDismissed;
            OpenOverlay(OverlayMode.Tutorial, title, body);
            return true;
        }

        private void OpenOverlay(OverlayMode overlayMode, string title, string body)
        {
            _overlayMode = overlayMode;
            _overlayOpenedAt = Time.unscaledTime;
            HoldsScreen = overlayMode == OverlayMode.Pause || overlayMode == OverlayMode.RunEnd;

            // Ownership of the freeze lives in GameplayTimeScaleGuard (god-object refactor step 1).
            // Online the pause stops every copy (NetPause); the Player tab over a card choice and tutorial lines
            // are panels over a running game: nobody waits, and that player stands still instead. The
            // encounter's start gate and the run's end still stop time.
            if (!Heartforge.Gameplay.Coop.Online.NetSession.IsRunning || OnlinePauseShown || overlayMode == OverlayMode.Start || overlayMode == OverlayMode.RunEnd)
            {
                GameplayTimeScaleGuard.TryAcquire(this);
            }
            else
            {
                InputHold.ActionsLocked = true;
                _lockedInputForOverlay = true;
            }
#if UNITY_EDITOR
            // Which overlay froze the game, for the autopilot's evidence (a frozen run logs nothing else).
            Debug.Log("[Overlay] open " + overlayMode + " state=" + (_waveManager != null ? _waveManager.State.ToString() : "?")
                + " stage=" + (_waveManager != null ? _waveManager.StageIndex : 0) + " frame=" + Time.frameCount);
#endif

            switch (overlayMode)
            {
                case OverlayMode.Tutorial:
                    // A tutorial beat draws in its own panel (Open Topics 2.1); the old parchment
                    // panel is only the fallback for a scene without the overlay canvas.
                    if (!Heartforge.Gameplay.Tutorial.TutorialBeatPresenter.TryShow(title, body) && _pausePanel != null)
                    {
                        _pausePanel.rectTransform.sizeDelta = new Vector2(PausePanelWidth, PausePanelHeight);
                        _pausePanel.gameObject.SetActive(true);
                        _pausePanel.rectTransform.SetAsLastSibling();
                        _pauseTitleText.text = title;
                        _pauseBodyText.text = body;
                    }

                    return;
                case OverlayMode.Start:
                    OverlayView?.ShowDialog(title, body,
                        Heartforge.UI.Cards.CardScreenGlyphs.Key(InputReader, "Confirm", "A", "Enter") + "  " + LocalizationService.Resolve("Begin", "Los"),
                        null, false, false);
                    return;
                case OverlayMode.Pause:
                    ShowPauseScreen();
                    return;
                case OverlayMode.RunEnd:
                    // Playtest 0.2.4: "Try again" beside Main Menu, and the damage split as a button.
                    // Online there is no solo retry: Confirm goes to the main menu as before.
                    var retry = !Heartforge.Gameplay.Coop.Online.NetSession.IsRunning;
                    var summary = BuildRunSummary(_waveManager != null && _waveManager.State == WaveState.Completed);

                    // D9: Steam has no call that ends a Remote Play session, so a local co-op run's end opens
                    // Steam's Remote Play window (once: this screen opens once a run) and says where to end it.
                    if (Heartforge.Gameplay.Coop.CoopSession.IsActive && Heartforge.Platform.SteamPlatform.OfferRemotePlayEnd())
                    {
                        summary.Note = LocalizationService.Resolve(
                            "Remote Play is still on: the host can end it in the Steam window that just opened.",
                            "Remote Play läuft noch: Der Host kann es im eben geöffneten Steam-Fenster beenden.");
                    }

                    OverlayView?.ShowSummary(summary,
                        Heartforge.UI.Cards.CardScreenGlyphs.Key(InputReader, "Confirm", "A", "Enter") + "  "
                            + (retry ? LocalizationService.Resolve("Try Again", "Nochmal") : LocalizationService.Resolve("Main Menu", "Hauptmenü")),
                        retry ? Heartforge.UI.Cards.CardScreenGlyphs.Key(InputReader, "Cancel", "B", "Esc") + "  " + LocalizationService.Resolve("Main Menu", "Hauptmenü") : null,
                        Heartforge.UI.Cards.CardScreenGlyphs.Key(InputReader, "System", "Loadout", "View", "I"));
                    return;
            }
        }

        private void CloseOverlay()
        {
            _pausePeek = false;
            OnlinePauseShown = false;
            _pauseOwnerSeat = 0;
            _pauseSeat = 0;

            if (_overlayMode == OverlayMode.Pause || _overlayMode == OverlayMode.Leave || _overlayMode == OverlayMode.EndRun)
            {
                _pauseOverlayClosedFrame = Time.frameCount;
            }

            if (PauseSettingsOpen)
            {
                _pauseSettings.TryHandleCancel();
            }

            _overlayMode = OverlayMode.None;
            HoldsScreen = false;
            GameplayTimeScaleGuard.Release(this);

            if (_lockedInputForOverlay)
            {
                _lockedInputForOverlay = false;
                InputHold.ActionsLocked = false;
            }
            Heartforge.Gameplay.Tutorial.TutorialBeatPresenter.Hide();
            _overlayView?.Hide();

            if (_pausePanel != null)
            {
                _pausePanel.gameObject.SetActive(false);
            }

            UIManager.NotifyPanelChanged(_managedPanel);
        }

        private Color ResolveBannerColor(bool isEliteEncounter, bool forceWarning)
        {
            return WaveHudColorPalette.ResolveBannerColor(isEliteEncounter, forceWarning);
        }

        private Text CreateText(string name, RectTransform parent, int fontSize, TextAnchor anchor, Color color)
        {
            return ProceduralUIBuilder.CreateText(name, parent, fontSize, FontStyle.Normal, anchor, color, _font);
        }

        private static void ConfigureResponsiveHudText(Text text, int minSize, int maxSize)
        {
            if (text == null)
            {
                return;
            }

            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = minSize;
            text.resizeTextMaxSize = maxSize;
        }

        private static Image CreateImage(string name, RectTransform parent, Sprite sprite, Color color, Image.Type imageType)
        {
            return ProceduralUIBuilder.CreateImage(name, parent, sprite, color, imageType);
        }

        private void CreateRuntimeSprites()
        {
            _statusPanelSprite = CreateRuntimeSpriteRect(_statusPanelTexture, HudFrameContentRect, ResolveStatusPanelBorder());
            _waveBannerSprite = _waveBannerTexture != null && _waveBannerTexture.width >= WaveBannerArtRect.xMax && _waveBannerTexture.height >= WaveBannerArtRect.yMax
                ? CreateRuntimeSpriteRect(_waveBannerTexture, WaveBannerArtRect, Vector4.zero)
                : CreateRuntimeSprite(_waveBannerTexture, ResolveWaveBannerBorder());
            _modalPanelSprite = ResolveModalSprite();
        }

        // hud_frame_panel.png is a 1088x606 canvas but the actual hollow-frame artwork only
        // occupies a 960x454 content rect inside it (measured directly: alpha bbox (64,69)-
        // (1024,523)). The border values below were already correctly measured against that real
        // artwork ("~30-35px sides, ~36-60px top/bottom" per the comment on ResolveStatusPanelBorder)
        // but were being applied against the FULL PADDED CANVAS (DebugSpriteFactory.CreateSprite
        // always slices the whole texture, not a cropped rect) - so even a correctly-sized border
        // landed entirely inside the transparent margin around the real frame, sampling empty space
        // at every corner (same bug class as the main menu button frame, playtest 2026-09-15 "size
        // adjust hud_frame_panel.png to the current content"). Slicing from this content rect
        // instead fixes it the same way.
        private static readonly Rect HudFrameContentRect = new Rect(64f, 83f, 960f, 454f);

        private void DestroyRuntimeSprites()
        {
            DestroyRuntimeSprite(_statusPanelSprite);
            DestroyRuntimeSprite(_waveBannerSprite);
            DestroyRuntimeSprite(_modalPanelSprite);
        }

        private Vector4 ResolveStatusPanelBorder()
        {
            // hud_frame_panel.png is a hollow outline frame, not a filled panel like the card/shop
            // art. Re-measured directly against the cropped HudFrameContentRect (960x454, not the
            // padded 1088x606 canvas): left ~37px, right ~35px, top ~61px, bottom ~38px.
            return _statusPanelBorder.sqrMagnitude > 0f ? _statusPanelBorder : new Vector4(37f, 38f, 35f, 61f);
        }

        private Vector4 ResolveWaveBannerBorder()
        {
            return _waveBannerBorder.sqrMagnitude > 0f ? _waveBannerBorder : new Vector4(220f, 140f, 220f, 140f);
        }

        // The wave banner art is shown whole; only the status-panel fallback is a 9-slice frame.
        private Image.Type ResolveBannerImageType()
        {
            return _waveBannerSprite != null ? Image.Type.Simple : ResolvePanelType(_statusPanelSprite);
        }

        private static Image.Type ResolvePanelType(Sprite sprite)
        {
            return sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        }

        private static Sprite CreateRuntimeSprite(Texture2D texture, Vector4 border)
        {
            return DebugSpriteFactory.CreateSprite(texture, 100f, border);
        }

        private static Sprite CreateRuntimeSpriteRect(Texture2D texture, Rect pixelRect, Vector4 border)
        {
            if (texture == null)
            {
                return null;
            }

            var sprite = Sprite.Create(texture, pixelRect, new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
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

        private Sprite ResolveModalSprite()
        {
            if (_modalPanelTexture != null)
            {
                return CreateRuntimeSprite(_modalPanelTexture, _modalPanelBorder);
            }

            _runtimeLoadedModalTexture = DebugSpriteFactory.LoadTextureFromProjectFile(GameplayModalTexturePath);
            return CreateRuntimeSprite(_runtimeLoadedModalTexture, _modalPanelBorder);
        }

        private static void CleanupTexture(Texture2D texture)
        {
            if (texture == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(texture);
            }
            else
            {
                DestroyImmediate(texture);
            }
        }

        private static void StretchToParent(RectTransform rectTransform, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.offsetMin = offsetMin;
            rectTransform.offsetMax = offsetMax;
        }

        private static Font ResolveFont()
        {
            return Heartforge.UI.UIFontResolver.Resolve();
        }

        private void RegisterWithUIManager()
        {
            var root = _authoredHudRoot != null ? _authoredHudRoot : gameObject.GetComponent<RectTransform>();
            _managedPanel = UIManager.RegisterPanel(root, "gameplay_hud", UIPanelLayer.HUD, false, false);
        }

#if UNITY_EDITOR
        private void EnsureSceneHudLayout()
        {
            if (_authoredHudRoot != null && _authoredStatusPanelImage != null && _authoredWaveText != null && _authoredStateText != null)
            {
                return;
            }

            var canvasTransform = transform.Find(HudCanvasName) as RectTransform;

            if (canvasTransform == null)
            {
                var canvasObject = new GameObject(HudCanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasObject.transform.SetParent(transform, false);
                canvasTransform = canvasObject.GetComponent<RectTransform>();
                StretchToParent(canvasTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = canvasObject.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.matchWidthOrHeight = 0.5f;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
            }

            var hudRoot = EnsureEditorUiChild(canvasTransform, HudRootName, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-45f, -32f), new Vector2(StatusPanelWidth, StatusPanelHeight));
            _authoredHudRoot = hudRoot;
            _authoredStatusPanelImage = EnsureEditorImage(hudRoot, HudFrameName, "Assets/Art/UI/HUD/hud_frame_panel.png", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(StatusPanelWidth, StatusPanelHeight));
            _authoredCurrencyText = EnsureEditorText(hudRoot, CurrencyName, new Vector2(0f, 0.56f), new Vector2(0.22f, 1f), new Vector2(0f, 0.5f), new Vector2(27f, 9f), new Vector2(-12f, -10f), TextAnchor.MiddleLeft);
            _authoredPlayerHealthText = EnsureEditorText(hudRoot, PlayerHealthName, new Vector2(0.22f, 0.56f), new Vector2(0.42f, 1f), new Vector2(0.5f, 0.5f), new Vector2(5f, 9f), new Vector2(-5f, -10f), TextAnchor.MiddleCenter);
            _authoredCoreHealthText = EnsureEditorText(hudRoot, CoreHealthName, new Vector2(0.42f, 0.56f), new Vector2(0.58f, 1f), new Vector2(0.5f, 0.5f), new Vector2(5f, 9f), new Vector2(-5f, -10f), TextAnchor.MiddleCenter);
            _authoredWaveText = EnsureEditorText(hudRoot, WaveName, new Vector2(0.58f, 0.56f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(12f, 9f), new Vector2(-27f, -10f), TextAnchor.MiddleRight);
            _authoredTowerText = EnsureEditorText(hudRoot, TowerInfoName, new Vector2(0f, 0f), new Vector2(0.65f, 0.56f), new Vector2(0f, 0.5f), new Vector2(27f, 12f), new Vector2(-12f, -12f), TextAnchor.MiddleLeft);
            _authoredStateText = EnsureEditorText(hudRoot, StateInfoName, new Vector2(0.65f, 0f), new Vector2(1f, 0.56f), new Vector2(1f, 0.5f), new Vector2(12f, 12f), new Vector2(-27f, -12f), TextAnchor.MiddleRight);
            EditorUtility.SetDirty(this);
        }

        private static RectTransform EnsureEditorUiChild(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            var child = parent.Find(name) as RectTransform;

            if (child == null)
            {
                var childObject = new GameObject(name, typeof(RectTransform));
                childObject.layer = 5;
                childObject.transform.SetParent(parent, false);
                child = childObject.GetComponent<RectTransform>();
            }

            child.anchorMin = anchorMin;
            child.anchorMax = anchorMax;
            child.pivot = pivot;
            child.anchoredPosition = anchoredPosition;
            child.sizeDelta = sizeDelta;
            return child;
        }

        private Image EnsureEditorImage(RectTransform parent, string name, string spritePath, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            var child = EnsureEditorUiChild(parent, name, anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);
            var renderer = child.gameObject.GetOrAdd<CanvasRenderer>();
            var image = child.gameObject.GetOrAdd<Image>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        private Text EnsureEditorText(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 offsetMin, Vector2 offsetMax, TextAnchor alignment)
        {
            var child = EnsureEditorUiChild(parent, name, anchorMin, anchorMax, pivot, Vector2.zero, Vector2.zero);
            StretchToParent(child, anchorMin, anchorMax, offsetMin, offsetMax);
            var renderer = child.gameObject.GetOrAdd<CanvasRenderer>();
            var text = child.gameObject.GetOrAdd<Text>();
            text.font = _font != null ? _font : ResolveFont();
            text.fontSize = 22;
            text.alignment = alignment;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = 28;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = name;
            return text;
        }
#endif
    }
}

