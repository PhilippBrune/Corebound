using Corebound.Gameplay.Cards;
using Corebound.Gameplay.Combat;
using Corebound.Gameplay.Resources;
using Corebound.Gameplay.Shared;
using Corebound.Gameplay.Shop;
using Corebound.Gameplay.Waves;
using Corebound.Input;
using Corebound.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Corebound.UI.Gameplay
{
    // The combat HUD of COMBAT_HUD_READABILITY_2026-10-20 (owner: all recommendations). Four groups
    // in HUDCanvas.unity, written there by HudLayoutTool and found here by name:
    //   Vitals (top-left)        player and Core as large bars, green / amber / red        P1-1
    //   WaveBlock (top-centre)   stage, wave, a bar of the wave's enemies                  P2-1
    //   Economy (top-right)      Scrap with its crystal, factory payouts as a quiet feed   P3-1
    //   IntermissionBar (bottom) the controls as a glyph bar with a countdown ring         P5-1
    // WaveStatePresenter still writes the old status labels (hidden in the scene, read by the
    // autopilot's HUD probe); this presenter draws what the player sees. The world rings around the
    // Core and under the player are VitalsRingPresenter's.
    public sealed class CombatHudPresenter : MonoBehaviour
    {
        public static readonly string[] GroupNames = { "Vitals", "WaveBlock", "Economy", "IntermissionBar" };

        private const string HudCanvasName = "HUDCanvas";
        private const string HudRootName = "HUD";
        private const float RebindIntervalSeconds = 1f;

        // Missing services (between stages, in a scene without a shop or factory) are searched for
        // at this rate rather than every frame; found ones are kept.
        private const float ServiceResolveIntervalSeconds = 0.5f;
        private const float HitFlashSeconds = 0.35f;
        private const float ScrapPulseSeconds = 0.3f;

        private static readonly Color HealthyColor = new Color(0.4f, 0.84f, 0.47f, 1f);
        private static readonly Color CoreHealthyColor = new Color(0.45f, 0.72f, 1f, 1f);
        private static readonly Color AmberColor = new Color(1f, 0.7f, 0.28f, 1f);
        private static readonly Color RedColor = new Color(0.94f, 0.33f, 0.29f, 1f);
        private static readonly Color HitFlashColor = new Color(1f, 0.96f, 0.9f, 1f);
        private static readonly Color WaveBarColor = new Color(0.47f, 0.67f, 1f, 1f);
        private static readonly Color BossBarColor = new Color(0.94f, 0.42f, 0.3f, 1f);
        private static readonly Color ClearedBarColor = new Color(0.4f, 0.84f, 0.47f, 1f);
        private static readonly Color FeedColor = new Color(0.88f, 0.82f, 0.66f, 1f);

        private readonly PayoutFeedModel _feed = new PayoutFeedModel();
        private readonly VitalBar _player = new VitalBar();
        private readonly VitalBar _core = new VitalBar();

        private RectTransform _root;
        private RectTransform _vitals;
        private RectTransform _waveBlock;
        private CanvasGroup _waveBlockGroup;
        private RectTransform _economy;
        private RectTransform _intermissionBar;
        private Text _playerLabel;
        private Text _coreLabel;
        private Text _waveTitle;
        private Text _waveLeft;
        private Image _waveFill;
        private Text _scrapText;
        private Image _scrapIcon;
        private Text[] _feedLines = new Text[0];
        private Text _glyphs;
        private Text _factoryLine;
        private Image _countdownRing;

        private WaveManager _waveManager;
        private WaveStatePresenter _wavePresenter;
        private PlayerCombatController _playerController;
        private CombatHitReceiver _coreReceiver;
        private ResourceWalletService _wallet;
        private CardRewardController _reward;
        private ShopService _shop;
        private IInputReader _inputReader;
        private Corebound.Gameplay.Factory.FactoryService _factory;

        private float _nextBind;
        private float _nextResolve;
        private bool _feedListening;
        private bool _warnedIncomplete;
        private int _shownScrap = -1;
        private float _scrapPulse;
        private float _intermissionLength;
        private bool _wasIntermission;

        // True once HUDCanvas carries the new groups; WaveStatePresenter asks before it applies the
        // HUD scale (per group then, so the corners stay corners).
        public static bool HasNewLayout(Transform hudRoot)
        {
            return hudRoot != null && hudRoot.Find(GroupNames[0]) != null;
        }

        private void OnEnable()
        {
            AdditiveCanvasSceneLoader.CanvasSceneReady += OnCanvasSceneReady;
            _nextBind = 0f;
        }

        private void OnDisable()
        {
            SetFeedListening(false);
            AdditiveCanvasSceneLoader.CanvasSceneReady -= OnCanvasSceneReady;
        }

        private void OnCanvasSceneReady(string sceneName)
        {
            if (sceneName == AdditiveCanvasSceneLoader.HudCanvasSceneName)
            {
                _root = null;
                _nextBind = 0f;
                SetFeedListening(false);
            }
        }

        // Listening means "can draw it": FactoryNoticePresenter keeps its old toast whenever nobody
        // listens, so a HUD that is not bound must not swallow the payouts.
        private void SetFeedListening(bool listening)
        {
            if (listening == _feedListening)
            {
                return;
            }

            _feedListening = listening;

            if (listening)
            {
                HudPayoutFeed.Reported += OnPayout;
            }
            else
            {
                HudPayoutFeed.Reported -= OnPayout;
            }
        }

        private void OnPayout(string source, int amount, float multiplier)
        {
            _feed.Report(source, amount, multiplier, Time.unscaledTime);
        }

        private void Update()
        {
            if (_root == null && Time.unscaledTime >= _nextBind)
            {
                _nextBind = Time.unscaledTime + RebindIntervalSeconds;
                TryBind();
            }

            if (_root == null)
            {
                // The canvas scene went away under a bound HUD (its objects are fake-null now).
                SetFeedListening(false);
                return;
            }

            if (Time.unscaledTime >= _nextResolve)
            {
                _nextResolve = Time.unscaledTime + ServiceResolveIntervalSeconds;
                ResolveServices();
            }

            UpdateVitals();
            UpdateWaveBlock();
            UpdateEconomy();
            UpdateIntermissionBar();
        }

        private bool TryBind()
        {
            var canvas = GameObject.Find(HudCanvasName);
            var root = canvas != null ? canvas.transform.Find(HudRootName) as RectTransform : null;

            if (!HasNewLayout(root))
            {
                return false;
            }

            _vitals = root.Find("Vitals") as RectTransform;
            _waveBlock = root.Find("WaveBlock") as RectTransform;
            _economy = root.Find("Economy") as RectTransform;
            _intermissionBar = root.Find("IntermissionBar") as RectTransform;

            _playerLabel = FindText(_vitals, "PlayerLabel");
            _coreLabel = FindText(_vitals, "CoreLabel");
            _player.Bind(FindText(_vitals, "PlayerValue"), FindImage(_vitals, "PlayerBar/Fill"), HealthyColor);
            _core.Bind(FindText(_vitals, "CoreValue"), FindImage(_vitals, "CoreBar/Fill"), CoreHealthyColor);

            _waveTitle = FindText(_waveBlock, "Title");
            _waveLeft = FindText(_waveBlock, "Left");
            _waveFill = FindImage(_waveBlock, "Bar/Fill");
            _waveBlockGroup = _waveBlock != null ? _waveBlock.gameObject.GetOrAdd<CanvasGroup>() : null;

            _scrapText = FindText(_economy, "ScrapText");
            _scrapIcon = FindImage(_economy, "ScrapIcon");
            _feedLines = new[] { FindText(_economy, "Feed0"), FindText(_economy, "Feed1") };

            _glyphs = FindText(_intermissionBar, "Glyphs");
            _factoryLine = FindText(_intermissionBar, "Factory");
            _countdownRing = FindImage(_intermissionBar, "Ring");

            // Every element the update methods write to, or none: a half-applied or hand-edited
            // canvas would otherwise throw every frame and stop the whole HUD. Run
            // Corebound > UI > Apply Combat HUD Layout to repair it.
            if (_vitals == null || _waveBlock == null || _economy == null || _intermissionBar == null
                || _playerLabel == null || _coreLabel == null || _waveTitle == null || _waveLeft == null
                || _scrapText == null || _glyphs == null || _factoryLine == null || _countdownRing == null)
            {
                if (!_warnedIncomplete)
                {
                    _warnedIncomplete = true;
                    Debug.LogWarning("[CombatHud] HUDCanvas has the new groups but not all of their elements; the combat HUD stays unbound. Re-apply the layout (HudLayoutRequest.txt \"apply\").");
                }

                return false;
            }

            AssignPlate(_vitals);
            AssignPlate(_waveBlock);
            AssignPlate(_economy);
            AssignPlate(_intermissionBar);

            if (_scrapIcon != null && _scrapIcon.sprite == null)
            {
                _scrapIcon.sprite = CardStatIconAtlas.CurrencyIcon;
            }

            if (_countdownRing != null)
            {
                _countdownRing.sprite = CardFaceSprites.Disc;
                _countdownRing.type = Image.Type.Filled;
                _countdownRing.fillMethod = Image.FillMethod.Radial360;
                _countdownRing.fillOrigin = (int)Image.Origin360.Top;
                _countdownRing.fillClockwise = false;
            }

            _root = root;
            _nextResolve = 0f;
            SetFeedListening(true);
            return true;
        }

        private void ResolveServices()
        {
            if (_waveManager == null)
            {
                _waveManager = FindFirstObjectByType<WaveManager>();
            }

            if (_wavePresenter == null)
            {
                _wavePresenter = GetComponent<WaveStatePresenter>();
            }

            if (_playerController == null)
            {
                _playerController = FindFirstObjectByType<PlayerCombatController>();
            }

            if (_coreReceiver == null)
            {
                var core = GameObject.Find(CombatHitReceiver.CoreAnchorObjectName);
                _coreReceiver = core != null ? core.GetComponent<CombatHitReceiver>() : null;
            }

            if (_wallet == null)
            {
                _wallet = FindFirstObjectByType<ResourceWalletService>();
            }

            if (_reward == null)
            {
                _reward = FindFirstObjectByType<CardRewardController>();
            }

            if (_shop == null)
            {
                _shop = FindFirstObjectByType<ShopService>();
            }

            if (_inputReader == null)
            {
                _inputReader = ResolveInputReader();
            }

            if (_factory == null)
            {
                _factory = FindFirstObjectByType<Corebound.Gameplay.Factory.FactoryService>();
            }
        }

        // MainMenu and the gameplay scene each carry a reader (CLAUDE.md); the one beside this HUD
        // is the one whose device decides the glyphs.
        private IInputReader ResolveInputReader()
        {
            var readers = FindObjectsByType<CoreboundInputReader>(FindObjectsSortMode.None);

            foreach (var reader in readers)
            {
                if (reader.gameObject.scene == gameObject.scene)
                {
                    return reader;
                }
            }

            return readers.Length > 0 ? readers[0] : null;
        }

        private void UpdateVitals()
        {
            if (_vitals == null)
            {
                return;
            }

            _playerLabel.text = LocalizationService.Resolve("PLAYER", "SPIELER");
            _coreLabel.text = LocalizationService.Resolve("CORE", "KERN");
            var tuning = CoreController.Tuning;
            _player.Apply(_playerController != null ? _playerController.CurrentHealthNormalized : 1f, HealthyColor, tuning);
            _core.Apply(_coreReceiver != null ? _coreReceiver.CurrentHealthNormalized : 1f, CoreHealthyColor, tuning);
        }

        private void UpdateWaveBlock()
        {
            if (_waveBlock == null || _waveManager == null)
            {
                return;
            }

            // The announcement banner ("Wave 2", "Intermission") is drawn over this block at the
            // top centre; both at once read as a collision (capture 2026-10-22).
            if (_waveBlockGroup != null)
            {
                _waveBlockGroup.alpha = _wavePresenter != null && _wavePresenter.IsBannerShowing ? 0f : 1f;
            }

            var state = _waveManager.State;
            var stage = string.IsNullOrEmpty(_waveManager.StageLabel) ? string.Empty : _waveManager.StageLabel.ToUpperInvariant() + "  ·  ";

            if (state == WaveState.BossCombat)
            {
                _waveTitle.text = stage + LocalizationService.Resolve("BOSS", "BOSS");
                SetBar(_waveFill, _waveManager.BossHealthNormalized, BossBarColor);
                _waveLeft.text = _waveManager.BossLabel + (string.IsNullOrEmpty(_waveManager.BossPhaseLabel) ? string.Empty : "  ·  " + _waveManager.BossPhaseLabel);
                return;
            }

            _waveTitle.text = stage + LocalizationService.Resolve("WAVE ", "WELLE ") + _waveManager.CurrentWaveNumber + " / " + _waveManager.TotalWaveCount;

            if (state == WaveState.Combat)
            {
                var total = Mathf.Max(1, _waveManager.WaveEnemyTotal);
                var left = _waveManager.RemainingAliveEnemies + _waveManager.PendingSpawnCount;
                SetBar(_waveFill, 1f - left / (float)total, WaveBarColor);
                _waveLeft.text = left + LocalizationService.Resolve(" left", " übrig");
                return;
            }

            SetBar(_waveFill, 1f, ClearedBarColor);
            _waveLeft.text = ResolveStateWord(state);
        }

        private string ResolveStateWord(WaveState state)
        {
            switch (state)
            {
                case WaveState.Reward:
                    return LocalizationService.Resolve("Wave cleared  ·  choose a card", "Welle geschafft  ·  wähle eine Karte");
                case WaveState.Intermission:
                    return LocalizationService.Resolve("Intermission", "Zwischenphase");
                case WaveState.Failed:
                    return _waveManager.FailureCauseLabel;
                default:
                    return LocalizationService.Resolve("Stage complete", "Stage abgeschlossen");
            }
        }

        private void UpdateEconomy()
        {
            if (_economy == null)
            {
                return;
            }

            var scrap = _wallet != null ? _wallet.CurrentAmount : 0;

            if (_shownScrap >= 0 && scrap > _shownScrap)
            {
                _scrapPulse = ScrapPulseSeconds;
            }

            _shownScrap = scrap;
            _scrapText.text = scrap.ToString();

            // The payout lands in the counter: a short swell when the number goes up.
            if (_scrapPulse > 0f)
            {
                _scrapPulse = Mathf.Max(0f, _scrapPulse - Time.unscaledDeltaTime);
            }

            var swell = 1f + 0.18f * Mathf.Sin(_scrapPulse / ScrapPulseSeconds * Mathf.PI);
            _scrapText.rectTransform.localScale = Vector3.one * swell;

            // The reward and shop screens show the wallet themselves; the feed would only show
            // through their overlay.
            var screenOpen = (_reward != null && _reward.IsOpen) || (_shop != null && _shop.IsOpen);
            _feed.Expire(Time.unscaledTime);

            for (var index = 0; index < _feedLines.Length; index++)
            {
                var line = _feedLines[index];

                if (line == null)
                {
                    continue;
                }

                var alpha = screenOpen ? 0f : _feed.LineAlpha(index, Time.unscaledTime) * (index == 0 ? 1f : 0.7f);
                line.text = _feed.LineText(index);
                line.color = new Color(FeedColor.r, FeedColor.g, FeedColor.b, alpha);
            }
        }

        private void UpdateIntermissionBar()
        {
            if (_intermissionBar == null || _waveManager == null)
            {
                return;
            }

            var isIntermission = _waveManager.State == WaveState.Intermission;
            var show = isIntermission && !_waveManager.RequiresIntermissionShopAction
                && (_shop == null || !_shop.IsOpen) && (_reward == null || !_reward.IsOpen);

            if (_intermissionBar.gameObject.activeSelf != show)
            {
                _intermissionBar.gameObject.SetActive(show);
            }

            if (isIntermission && !_wasIntermission)
            {
                _intermissionLength = 0f;
            }

            _wasIntermission = isIntermission;

            // The countdown's full length is whatever it was when the intermission started - taken
            // while the bar is still hidden behind the reward or shop as well, or the disc would
            // open part-empty once they close.
            var remaining = isIntermission ? _waveManager.IntermissionSecondsRemaining : 0f;
            _intermissionLength = Mathf.Max(_intermissionLength, remaining);

            if (!show)
            {
                return;
            }

            var counting = remaining > 0.01f && _intermissionLength > 0.01f;
            _countdownRing.gameObject.SetActive(counting);
            _countdownRing.fillAmount = counting ? remaining / _intermissionLength : 0f;

            var proceed = CardScreenGlyphs.Key(_inputReader, "Build", "Confirm", "A", "Enter")
                + LocalizationService.Resolve(" Continue", " Weiter")
                + (counting ? " (" + Mathf.CeilToInt(remaining) + " s)" : string.Empty);
            var build = CardScreenGlyphs.Key(_inputReader, "Gameplay", "Interact", "Y", "E")
                + LocalizationService.Resolve(" Build at a slot", " Am Platz bauen");
            var weapons = CardScreenGlyphs.Key(_inputReader, "System", "Loadout", "Select", "I")
                + LocalizationService.Resolve(" Weapons", " Waffen");
            _glyphs.text = CardScreenGlyphs.Join(proceed, build, weapons);
            _factoryLine.text = _factory != null ? _factory.DescribeActiveProduction() : string.Empty;
        }

        private static void SetBar(Image fill, float value, Color color)
        {
            if (fill == null)
            {
                return;
            }

            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
            fill.color = color;
        }

        private static void AssignPlate(RectTransform group)
        {
            var plate = group != null ? FindImage(group, "Plate") : null;

            if (plate != null && plate.sprite == null)
            {
                plate.sprite = CardFaceSprites.Plate;
            }
        }

        private static Text FindText(Transform parent, string path)
        {
            var child = parent != null ? parent.Find(path) : null;
            return child != null ? child.GetComponent<Text>() : null;
        }

        private static Image FindImage(Transform parent, string path)
        {
            var child = parent != null ? parent.Find(path) : null;
            return child != null ? child.GetComponent<Image>() : null;
        }

        // One vitals bar: the fill drains toward the real value instead of snapping, flashes on any
        // drop so a sliver of damage is still seen, and takes the Core's danger colours - amber and
        // red at CoreData's thresholds, the same moment the edge pulse changes (P1-1).
        private sealed class VitalBar
        {
            private Text _value;
            private Image _fill;
            private float _shown = 1f;
            private float _target = 1f;
            private float _flash;

            public void Bind(Text value, Image fill, Color color)
            {
                _value = value;
                _fill = fill;

                if (_fill != null)
                {
                    _fill.color = color;
                }
            }

            public void Apply(float target, Color healthy, CoreData tuning)
            {
                if (_fill == null || _value == null)
                {
                    return;
                }

                target = Mathf.Clamp01(target);

                // On a new drop only. Comparing with the drained bar restarted the flash every
                // frame until the bar caught up, so a big drop stayed white (capture 2026-10-21).
                if (target < _target - 0.0005f)
                {
                    _flash = HitFlashSeconds;
                }

                _target = target;

                _shown = Mathf.MoveTowards(_shown, target, Mathf.Max(0.35f, Mathf.Abs(_shown - target) * 6f) * Time.unscaledDeltaTime);
                _fill.rectTransform.anchorMax = new Vector2(_shown, 1f);
                var stateColor = target <= tuning.DangerRedThreshold ? RedColor : target <= tuning.DangerAmberThreshold ? AmberColor : healthy;

                if (_flash > 0f)
                {
                    _flash = Mathf.Max(0f, _flash - Time.unscaledDeltaTime);
                    stateColor = Color.Lerp(stateColor, HitFlashColor, _flash / HitFlashSeconds);
                }

                _fill.color = stateColor;
                _value.text = Mathf.CeilToInt(target * 100f) + "%";
                _value.color = target <= tuning.DangerRedThreshold ? RedColor : target <= tuning.DangerAmberThreshold ? AmberColor : Color.white;
            }
        }
    }
}
