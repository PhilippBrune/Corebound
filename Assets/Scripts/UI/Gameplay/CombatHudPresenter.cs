using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Shop;
using Heartforge.Gameplay.Waves;
using Heartforge.Input;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI.Gameplay
{
    // The combat HUD of COMBAT_HUD_READABILITY_2026-10-20 (owner: all recommendations). Four groups
    // in HUDCanvas.unity, written there by HudLayoutTool and found here by name:
    //   Vitals (top-left)        player and Core as large bars, green / amber / red        P1-1
    //                            and since playtest 2026-12-09 (D5) the stage and wave line
    //   WaveBlock (top-centre)   a bar of the wave's enemies and how many are left         P2-1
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
        private Heartforge.Gameplay.Factory.FactoryService _factory;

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
            BuildShieldBadge(_vitals != null ? _vitals.Find("PlayerBar") as RectTransform : null);
            _coreLabel = FindText(_vitals, "CoreLabel");
            _player.Bind(FindText(_vitals, "PlayerValue"), FindImage(_vitals, "PlayerBar/Fill"), HealthyColor);
            _core.Bind(FindText(_vitals, "CoreValue"), FindImage(_vitals, "CoreBar/Fill"), CoreHealthyColor);

            _waveTitle = FindText(_vitals, "WaveTitle");

            // A HUDCanvas not yet re-applied after D5 still has the title in the wave block.
            if (_waveTitle == null)
            {
                _waveTitle = FindText(_waveBlock, "Title");
            }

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
            // Heartforge > UI > Apply Combat HUD Layout to repair it.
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
                _playerController = Heartforge.Gameplay.Combat.PlayerCombatController.FindPrimary();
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
                _factory = FindFirstObjectByType<Heartforge.Gameplay.Factory.FactoryService>();
            }
        }

        // MainMenu and the gameplay scene each carry a reader (CLAUDE.md); the one beside this HUD
        // is the one whose device decides the glyphs.
        private IInputReader ResolveInputReader()
        {
            var readers = FindObjectsByType<HeartforgeInputReader>(FindObjectsSortMode.None);

            foreach (var reader in readers)
            {
                if (reader.gameObject.scene == gameObject.scene)
                {
                    return reader;
                }
            }

            return readers.Length > 0 ? readers[0] : null;
        }

        // Playtest 2026-11-17 (Q27): Reactive Plating was only a ring around the player, with no
        // sign of the recharge. A shield icon at the end of the player's bar, its ring filling as it
        // recharges, bright when the shield is up. Made at runtime and anchored to the bar, so it
        // follows the scene's layout instead of setting one.
        private static readonly Color ShieldReadyColor = new Color(0.45f, 0.85f, 1f, 1f);
        private static readonly Color ShieldChargingColor = new Color(0.45f, 0.6f, 0.75f, 0.85f);
        private RectTransform _shieldBadge;
        private Image _shieldRing;
        private Image _shieldIcon;
        private Heartforge.Gameplay.Combat.PlayerSupportEffects _supportEffects;

        private void BuildShieldBadge(RectTransform playerBar)
        {
            if (playerBar == null || _shieldBadge != null)
            {
                return;
            }

            _shieldBadge = new GameObject("ShieldBadge", typeof(RectTransform)).GetComponent<RectTransform>();
            _shieldBadge.SetParent(playerBar, false);
            _shieldBadge.anchorMin = new Vector2(1f, 0.5f);
            _shieldBadge.anchorMax = new Vector2(1f, 0.5f);
            _shieldBadge.pivot = new Vector2(0f, 0.5f);
            _shieldBadge.anchoredPosition = new Vector2(10f, 0f);
            _shieldBadge.sizeDelta = new Vector2(34f, 34f);

            _shieldRing = new GameObject("Ring", typeof(RectTransform)).AddComponent<Image>();
            _shieldRing.rectTransform.SetParent(_shieldBadge, false);
            MenuKit.Stretch(_shieldRing.rectTransform);
            _shieldRing.sprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.ResolveRingSprite();
            _shieldRing.type = Image.Type.Filled;
            _shieldRing.fillMethod = Image.FillMethod.Radial360;
            _shieldRing.fillOrigin = (int)Image.Origin360.Top;
            _shieldRing.raycastTarget = false;

            _shieldIcon = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
            _shieldIcon.rectTransform.SetParent(_shieldBadge, false);
            MenuKit.Stretch(_shieldIcon.rectTransform);
            _shieldIcon.rectTransform.offsetMin = new Vector2(7f, 7f);
            _shieldIcon.rectTransform.offsetMax = new Vector2(-7f, -7f);
            _shieldIcon.sprite = CardStatIconAtlas.Resolve(CardStat.Shield);
            _shieldIcon.preserveAspect = true;
            _shieldIcon.raycastTarget = false;

            // R3.1 (E6): the copies in the corner, and under the badge the seconds left while it
            // recharges, the full recharge for those copies while it is up.
            var font = _playerLabel != null ? _playerLabel.font : null;
            _shieldCopies = MenuKit.AddText(_shieldBadge, font, 14, FontStyle.Bold, TextAnchor.MiddleLeft, ShieldReadyColor, 26f, -8f, 30f, 16f);
            _shieldSeconds = MenuKit.AddText(_shieldBadge, font, 13, FontStyle.Bold, TextAnchor.UpperCenter, Color.white, -13f, 34f, 60f, 16f);
            _shieldSeconds.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            _shieldBadge.gameObject.SetActive(false);
        }

        private Text _shieldCopies;
        private Text _shieldSeconds;

        private void UpdateShieldBadge()
        {
            if (_shieldBadge == null)
            {
                return;
            }

            if (_supportEffects == null && _playerController != null)
            {
                _supportEffects = _playerController.GetComponent<Heartforge.Gameplay.Combat.PlayerSupportEffects>();
            }

            var owned = _supportEffects != null && _supportEffects.HasShield;
            _shieldBadge.gameObject.SetActive(owned);

            if (!owned)
            {
                return;
            }

            var charge = _supportEffects.ShieldCharge01;
            var ready = _supportEffects.IsShieldReady;
            _shieldRing.fillAmount = charge;
            _shieldRing.color = ready ? ShieldReadyColor : ShieldChargingColor;
            _shieldIcon.color = ready ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            var copies = _supportEffects.ShieldCopies;
            _shieldCopies.text = copies >= 2 ? "×" + copies : string.Empty;
            _shieldSeconds.text = ready
                ? CardEffectDescriber.ShieldRecharge(copies)
                : _supportEffects.ShieldSecondsLeft.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
            _shieldSeconds.color = ready ? ShieldReadyColor : Color.white;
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
            UpdateShieldBadge();
            _core.Apply(_coreReceiver != null ? _coreReceiver.CurrentHealthNormalized : 1f, CoreHealthyColor, tuning);
        }

        private static readonly Color AnnouncementColor = new Color(1f, 0.82f, 0.45f, 1f);
        private const float AnnouncementPulseSeconds = 0.35f;
        private Color _waveLeftColor = Color.clear;

        // The wave block's line carries the announcement that used to be the ornate plate
        // (OTHER_MENUS P3-1): gold, with a short swell when it arrives.
        private void UpdateWaveBlock()
        {
            UpdateWaveBlockContent();

            if (_waveLeft == null)
            {
                return;
            }

            if (_waveLeftColor == Color.clear)
            {
                _waveLeftColor = _waveLeft.color;
            }

            var announcement = _wavePresenter != null ? _wavePresenter.Announcement : string.Empty;

            if (string.IsNullOrEmpty(announcement))
            {
                _waveLeft.color = _waveLeftColor;
                _waveLeft.rectTransform.localScale = Vector3.one;
                return;
            }

            _waveLeft.text = announcement;
            _waveLeft.color = AnnouncementColor;
            var swell = 1f - Mathf.Clamp01(_wavePresenter.AnnouncementAge / AnnouncementPulseSeconds);
            _waveLeft.rectTransform.localScale = Vector3.one * (1f + 0.12f * swell);
        }

        private void UpdateWaveBlockContent()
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

            // Endless: the round leads the wave block ("ROUND 3 · FOUNDRY · WAVE 1 / 6").
            if (_waveManager.IsEndless)
            {
                stage = LocalizationService.Resolve("ROUND ", "RUNDE ") + _waveManager.EndlessRound + "  ·  " + stage;
            }
            else if (Heartforge.Gameplay.Waves.HeatRules.ActiveLevel > 0)
            {
                // HEAT_LEVELS: the level beside the stage name.
                stage = Heartforge.Gameplay.Waves.HeatRules.Label(Heartforge.Gameplay.Waves.HeatRules.ActiveLevel) + "  ·  " + stage;
            }

            if (state == WaveState.BossCombat)
            {
                _waveTitle.text = stage + LocalizationService.Resolve("BOSS", "BOSS");
                SetBar(_waveFill, _waveManager.BossHealthNormalized, BossBarColor);
                _waveLeft.text = _waveManager.BossLabel + (string.IsNullOrEmpty(_waveManager.BossPhaseLabel) ? string.Empty : "  ·  " + _waveManager.BossPhaseLabel);
                return;
            }

            // The build phase after the boss (playtest 0.2.4) said "WAVE 7 / 6".
            if (_waveManager.IsBuildPhaseAfterBoss)
            {
                _waveTitle.text = stage + LocalizationService.Resolve("STAGE CLEARED", "STAGE GESCHAFFT");
                SetBar(_waveFill, 1f, _waveFill.color);
                _waveLeft.text = LocalizationService.Resolve("build, then on to the next stage", "bauen, dann weiter zur nächsten Stage");
                return;
            }

            _waveTitle.text = stage + WaveTitle(_waveManager.CurrentWaveNumber, _waveManager.TotalWaveCount);

            if (state == WaveState.Combat)
            {
                var total = Mathf.Max(1, _waveManager.WaveEnemyTotal);
                var left = _waveManager.RemainingAliveEnemies + _waveManager.PendingSpawnCount + _waveManager.UpcomingBurstEnemies;
                SetBar(_waveFill, 1f - left / (float)total, WaveBarColor);
                _waveLeft.text = left + LocalizationService.Resolve(" left", " übrig");
                return;
            }

            SetBar(_waveFill, 1f, ClearedBarColor);
            _waveLeft.text = ResolveStateWord(state);
        }

        public static string WaveTitle(int wave, int totalWaves) => WaveManager.IsBossNumber(wave, totalWaves)
            ? LocalizationService.Resolve("BOSS", "BOSS")
            : LocalizationService.Resolve("WAVE ", "WELLE ") + wave + " / " + totalWaves;

        private string ResolveStateWord(WaveState state)
        {
            switch (state)
            {
                case WaveState.Reward:
                    // T16: the beat before the card says what happened; "choose a card" once there is one.
                    var cleared = _waveManager.ClearBeatAfterBoss
                        ? LocalizationService.Resolve("Boss defeated", "Boss besiegt")
                        : LocalizationService.Resolve("Wave cleared", "Welle geschafft");
                    return Heartforge.Gameplay.Waves.WaveManager.ClearBeatPlaying
                        ? cleared
                        : cleared + LocalizationService.Resolve("  ·  choose a card", "  ·  wähle eine Karte");
                case WaveState.Intermission:
                    // TOWERS_AND_MAP Q18: the gate plan, one wave ahead.
                    if (Heartforge.Gameplay.Shared.ArenaLayoutRuntime.IsActive && _waveManager.CurrentWaveNumber < _waveManager.TotalWaveCount)
                    {
                        return LocalizationService.Resolve("Next wave: ", "Nächste Welle: ")
                            + Heartforge.Gameplay.Shared.ArenaLayoutRuntime.DescribeGates(
                                Heartforge.Gameplay.Shared.ArenaLayoutRuntime.OpenGates(_waveManager.CurrentWaveNumber + 1));
                    }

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
