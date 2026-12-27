using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Shop;
using Heartforge.Gameplay.Towers;
using Heartforge.Input;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // Known debt: this class has grown past its core wave/boss-state-machine job to also own
    // statistics/meta-currency persistence, core-target construction, player positioning, and
    // stage-transition orchestration (~12 responsibilities in one MonoBehaviour). 2026-09-08: the
    // statistics/meta-currency slice was extracted into WaveStatisticsRecorder (a plain, zero
    // Unity-dependency class) since it was fully self-contained and safe to move without a
    // compiler. 2026-09-09: the HUD/event label-resolution slice (current/next encounter label,
    // elite flag, stage start/completion/transition label) was likewise extracted into
    // WaveEncounterLabelResolver - it was a read-only, side-effect-free cluster, so every extracted
    // method's field reads became explicit parameters at each call site with no behavior change.
    // Core-target construction and player-positioning are still tangled with this class's own
    // instance fields and this is the single most load-bearing class in the game - nearly every
    // gameplay system holds a reference into it - so extracting those remaining, side-effecting
    // groups needs Editor access to compile and playtest against before every call site can be
    // re-verified by hand.
    public sealed class WaveManager : MonoBehaviour
    {
        [SerializeField] private StageData _stageData;
        [SerializeField] private ResourceWalletService _resourceWalletService;
        [SerializeField] private CardRewardController _cardRewardController;
        [SerializeField] private RunPersistenceController _runPersistenceController;
        [SerializeField] private UnityEngine.Object _saveManagerSource;
        [SerializeField] private UnityEngine.Object _inputReaderSource;
        [SerializeField] private Transform _playerTarget;
        [SerializeField] private Transform _coreTarget;
        [SerializeField] private CombatTargetData _coreTargetData;
        [SerializeField] private HitReactionData _coreHitReactionData;
        [SerializeField] private CoreData _coreData;
        [SerializeField] private Transform _enemyParent;
        [SerializeField] private CombatProjectile _sharedProjectilePrototype;
        [SerializeField] private Transform _projectileParent;
        [SerializeField] private MetaProgressionDefinitionData _metaProgressionDefinitionData;

        // Leave empty to turn arena objectives off entirely - the service treats a null as "this
        // wave has none", so no scene needs changing to disable the feature.
        [SerializeField] private Arena.ArenaObjectiveData _arenaObjectiveData;

        // Playtest feedback (2026-09-19): "Enemies spawns are still to static - it should be more
        // random" / "Enemies per Wave should be more random but ballenced". Both knobs are
        // deliberately bounded so a wave still reads as the encounter its data authored: enemies
        // keep entering from the stage's authored spawn points, and a wave's total enemy count
        // still averages out to the authored total rather than drifting.
        [SerializeField] [Range(0f, 0.5f)] private float _spawnCountVariance = 0.25f;

        // Fraction of one fan-angle step a spawn may be nudged by. At 0 the old exactly-repeating
        // geometry comes back, which is useful for A/B checks.
        [SerializeField] [Range(0f, 1f)] private float _spawnAngleJitter = 0.5f;

        private readonly List<SpawnGroupRuntime> _spawnGroups = new List<SpawnGroupRuntime>();

        // Re-rolled per wave. The spawn counter is what actually fixes the "all enemies of a group
        // appear on the exact same tile" problem: spawn placement used to be handed the
        // spawn *group* index, so a group of six enemies produced six identical positions and a
        // whole wave only ever used as many distinct points as it had groups.
        // Where things are placed now lives in WaveSpawnPlacement. Extracted 2026-09-20: it is
        // pure geometry with no wave state, and it is where the worst bug of the week hid.
        private readonly WaveSpawnPlacement _spawnPlacement = new WaveSpawnPlacement();
        private readonly List<int> _upcomingGateIndices = new List<int>();

        // Timed arena objectives (owner 2026-09-25, OPEN_TOPICS of that day in git history).
        // The service owns every decision about them; WaveManager only tells it when a wave starts,
        // how far the wave has got, and when it ends.
        private readonly Arena.ArenaObjectiveService _arenaObjectiveService = new Arena.ArenaObjectiveService();
        private int _spawnedEnemiesThisWave;

        // Counted here rather than read back from statistics.json, which holds a lifetime total
        // across every run on the profile - a history entry wants what *this* run killed.
        private int _runEnemiesKilled;
        private RunTimerService _runTimer;


        private EnemyPool _enemyPool;
        private ResourcePickupPool _resourcePickupPool;
        private BossRuntimeController _bossRuntimeController;
        private ShopService _shopService;
        private TowerService _towerService;
        private CardService _cardService;
        // Playtest feedback (2026-09-14): enemies started spawning the instant a wave began, with
        // no beat for the player to register the WaveStarted banner/HUD update before combat was
        // already underway. A short grace window before the first spawn group is allowed to tick
        // gives that beat without touching spawn cadence itself.
        private const float WaveStartSpawnDelaySeconds = 5f;

        private WaveState _state;
        private int _currentWaveIndex;
        private int _remainingAliveEnemies;
        private StageArenaArtPresenter _arenaArtPresenter;

        private StageArenaArtPresenter ArenaArtPresenter =>
            _arenaArtPresenter != null ? _arenaArtPresenter : (_arenaArtPresenter = FindFirstObjectByType<StageArenaArtPresenter>());
        private float _intermissionTimer;
        private float _waveStartSpawnDelayTimer;
        private bool _completeStageAfterReward;
        private bool _hasRaisedStageStarted;
        private bool _requiresIntermissionShopAction;
        private bool _requiresIntermissionTowerAction;

        // Several systems subscribe to the same IInputReader.ConfirmPressed event, so one physical
        // Enter/A press is delivered to all of them in subscription order. When that press is what
        // completed a mandatory Intermission gate (buying in the Shop, or committing a tower
        // build), the gate flag flips to false *during* that same event - and if this component's
        // own handler happens to run afterwards, it sees an already-satisfied gate and ends the
        // Intermission on the very press the player meant as "buy this"/"build this" (playtest
        // 2026-09-19: "Intermission phase should not end when pressing the btn for placing a
        // tower"). Recording the frame a gate was satisfied lets OnConfirmPressed ignore the
        // remainder of that frame regardless of subscription order, which is not otherwise
        // guaranteed. Same pattern as WaveStatePresenter's _pauseOverlayClosedFrame.
        private int _intermissionGateResolvedFrame = -1;
        private int _intermissionStartedFrame = -1;
        private bool _wasCoreDestroyedOnFailure;

        // D1 (PLAYTEST_2026-12-09): "End run" from the pause menu - a lost run without the death malus.
        private bool _endedVoluntarily;

        // Online: the host's run ended with its Core standing (End run, or the host's team down); this copy
        // follows it without a malus of its own.
        private bool _hostEndedRun;

        public event Action StateChanged;

        public WaveState State => _state;

        public int CurrentWaveNumber => _currentWaveIndex + 1;

        public int TotalWaveCount => _stageData != null && _stageData.Waves != null ? _stageData.Waves.Length : 0;

        // R3 (0.4.3): the boss takes the number after the last wave, and the reward and completion after it keep that
        // number - "WAVE 7 / 6" on the HUD.
        public static bool IsBossNumber(int wave, int totalWaves) => totalWaves > 0 && wave > totalWaves;

        // For the menus, which show a stage and a wave from a save without the stage's data. Every stage has six (test pins it).
        public const int WavesPerStage = 6;

        // "wave 4", or "boss" for the number after a stage's last wave (history, run save and leaderboard store the boss so).
        public static string WaveLabel(int wave, int totalWaves = WavesPerStage)
        {
            return IsBossNumber(wave, totalWaves) ? LocalizationService.Resolve("boss", "Boss") : LocalizationService.Resolve("wave ", "Welle ") + wave;
        }

        public int RemainingAliveEnemies => _remainingAliveEnemies;

        // The wave's whole headcount: spawned so far plus every spawn still queued. With the two
        // counts below it gives the HUD's wave bar (COMBAT_HUD_READABILITY P2-1).
        public int WaveEnemyTotal => _spawnedEnemiesThisWave + PendingSpawnCount + _upcomingBurstEnemies;

        // Enemies of the bursts still to come this wave (authored counts), for the HUD's "left".
        public int UpcomingBurstEnemies => _upcomingBurstEnemies;

        // The bursts of the wave in play, Endless and Heat extras included (the autopilot's ENDLESS WAVE line).
        public int BurstCount => _burstCount;

        // Playtest 2026-11-17 (Q11): "more enemies on higher stages, one after another - 10, 10, 10".
        // A wave is one to four bursts of its authored groups; the next burst comes when at most
        // three of the last are alive, or 12 s after it finished spawning. Elites come only with the
        // last burst, so a wave keeps the one elite it was designed around.
        private const int BurstNextAtAlive = 3;
        private const float BurstNextAfterSeconds = 12f;
        private int _burstCount = 1;
        private int _burstIndex;
        private float _burstWaitTimer;
        private int _upcomingBurstEnemies;

        // ---- Gates (0.4.4 G2): nobody can camp at one gate ----
        // Every burst after a wave's first closes one gate and opens another, announced this long before.
        private const float GateWarningSeconds = 3f;
        private const int SplitFromEnemies = 3;
        private readonly GateBackdraft _backdraft = new GateBackdraft();
        private readonly List<Vector2> _livingPlayers = new List<Vector2>();
        private readonly List<SpawnGroupRuntime> _splitRest = new List<SpawnGroupRuntime>();
        private bool _burstWarned;
        private int _flankGate = -1;
        private int _gateCue;
        private float _gateWarningUntil;
        private string _gateWarning = string.Empty;

        private bool RollsGates => ArenaLayoutRuntime.IsActive && !_isTutorialRun;

        // The HUD's "West → North" while a warning runs, empty otherwise.
        public string GateWarning => _state == WaveState.Combat && Time.time < _gateWarningUntil ? _gateWarning : string.Empty;

        private bool HasNextGateOrder => _state == WaveState.Intermission && ArenaLayoutRuntime.IsActive && CurrentWaveNumber < TotalWaveCount;

        // The next wave's whole gate order for the intermission, empty when no wave follows.
        public string NextGateOrder => HasNextGateOrder
            ? ArenaLayoutRuntime.DescribeGateOrder(CurrentWaveNumber + 1, ResolveWaveBursts(CurrentWaveNumber, out _))
            : string.Empty;

        // The wave's bursts, Endless and Heat extras included. A wave that would come in one burst is split in two
        // when it has the enemies for it, so Stage 1's gates roll as well.
        private int ResolveWaveBursts(int waveIndex, out bool isSplit)
        {
            var bursts = ResolveBurstCount(StageIndex, waveIndex + 1, TotalWaveCount) + EndlessRules.CurrentExtraBursts + HeatRules.ExtraBursts(StageIndex);
            isSplit = bursts == 1 && RollsGates && CountBurstEnemies(_stageData.Waves[waveIndex], true) >= SplitFromEnemies;
            return isSplit ? 2 : bursts;
        }

        // A split wave's first burst takes this many of group `groupIndex`; odd groups round down so the halves even out.
        public static int FirstHalf(int count, int groupIndex) => (count + (groupIndex % 2 == 0 ? 1 : 0)) / 2;

        // Stage 1: 1 then 2, Stage 2: 2, Stage 3: 2 then 3, Stage 4: 3, Stage 5: 3 then 4 - the
        // second number from the second half of the stage's waves on.
        public static int ResolveBurstCount(int stageIndex, int waveNumber, int waveCount)
        {
            var stage = Mathf.Clamp(stageIndex, 1, 5);
            var early = stage == 1 ? 1 : stage <= 3 ? 2 : 3;
            var late = stage == 2 ? 2 : stage == 4 ? 3 : early + 1;
            return waveNumber * 2 > Mathf.Max(1, waveCount) ? late : early;
        }

        // Not yet spawned this wave; the bar's "left" counts them with the living.
        public int PendingSpawnCount
        {
            get
            {
                var pending = 0;

                for (var index = 0; index < _spawnGroups.Count; index++)
                {
                    pending += Mathf.Max(0, _spawnGroups[index].RemainingCount);
                }

                return pending;
            }
        }

        public float IntermissionSecondsRemaining => _intermissionTimer;

        public bool RequiresIntermissionShopAction => _requiresIntermissionShopAction;

        public bool RequiresIntermissionTowerAction => _requiresIntermissionTowerAction;

        public bool EndedVoluntarily => _endedVoluntarily;

        public string FailureCauseLabel => _endedVoluntarily ? LocalizationService.Resolve("Run ended", "Run beendet")
            : _wasCoreDestroyedOnFailure
            ? LocalizationService.Resolve("Core Destroyed", "Kern zerstört")
            : LocalizationService.Resolve("Player Died", "Spieler gestorben");

        public StageData StageDataAsset => _stageData;

        public int StageIndex => _stageData != null ? _stageData.StageIndex : 1;

        // Exposed for the HUD's level readout, which needs live save data rather than the
        // run-start snapshot - the level is the one progression value that moves mid-run.
        public MetaProgressionDefinitionData MetaProgressionDefinition => _metaProgressionDefinitionData;

        // Online (0.2.7), on a friend's PC: the host says this player's weapon finished an enemy there.
        public void RecordFriendKillCredit(string weaponId, string enemyId, string eliteKey)
        {
            MetaRewardLedger.RecordEnemyKill(SaveManager, _metaProgressionDefinitionData, weaponId, null, enemyId, eliteKey);
        }

        public ISaveManager SaveManagerSource => SaveManager;

        public bool IsTutorialRun => _isTutorialRun;

        // The guided run keeps no history entry, so its summary reads these live values.
        public int RunEnemiesKilled => _runEnemiesKilled;

        public float RunElapsedActiveSeconds => _runTimer != null ? _runTimer.ElapsedActiveSeconds : 0f;

        // So sibling services (PlayerRepairService) can share the reader this component was
        // wired with, rather than each one hunting for the right HeartforgeInputReader - the
        // MainMenu and gameplay scenes each carry one.
        public UnityEngine.Object InputReaderSource => _inputReaderSource;

        // PLAYTEST_2026-12-17 D2: what the wallet multiplies every Scrap gain by.
        public float ScrapMultiplier => ScrapMultiplierFor(_stageData, _isEndless, Heartforge.Gameplay.Coop.CoopSession.PlayerCount, Heartforge.Gameplay.Coop.Online.NetSession.IsRunning);

        // Endless keeps 1 (its market has its own prices); online every player has a wallet of their own, so no co-op share.
        public static float ScrapMultiplierFor(StageData stage, bool isEndless, int players, bool isOnline)
        {
            return isEndless || stage == null || stage.StageRewardData == null
                ? 1f
                : stage.StageRewardData.ScrapMultiplier * Heartforge.Gameplay.Coop.CoopRules.ScrapMultiplierFor(isOnline ? 1 : players, stage.StageIndex);
        }

        public string StageId => _stageData != null ? _stageData.StageId : string.Empty;

        public string StageLabel => _stageData != null ? _stageData.DisplayName : string.Empty;

        public string BossLabel => _bossRuntimeController != null ? _bossRuntimeController.BossName : string.Empty;

        public string BossPhaseLabel => _bossRuntimeController != null ? _bossRuntimeController.CurrentPhaseLabel : string.Empty;

        // Online a friend's copy has no boss of its own: its bar shows the host's (NetEnemy).
        public float BossHealthNormalized => _bossRuntimeController != null ? _bossRuntimeController.CurrentHealthNormalized
            : Heartforge.Gameplay.Coop.Online.NetSession.IsFollower && Heartforge.Gameplay.Coop.Online.NetEnemy.BossHealth >= 0f ? Heartforge.Gameplay.Coop.Online.NetEnemy.BossHealth
            : 1f;

        private ISaveManager SaveManager => SaveManagerResolver.Resolve(_saveManagerSource);

        private StageTransitionCoordinator _stageTransition;

        // Lazy: OnEnable (InitializeFromSave) can need it before Awake-order guarantees anything.
        private StageTransitionCoordinator StageTransition => _stageTransition ??= new StageTransitionCoordinator(
            () => SaveManager,
            () => _resourceWalletService,
            () => _towerService,
            () => _runPersistenceController);

        // Internal: StoryDirector, attached by this class, reads Confirm through it.
        internal IInputReader InputReader => _inputReaderSource as IInputReader;

        private void Awake()
        {
            // Static registry, so a Transform from the previous scene would otherwise survive
            // a scene load and buff the next run from a destroyed object.
            EnemySupportAuraRegistry.Clear();
            BossEncounterState.SetActive(false);
            MetaRewardLedger.ResetRunTotals();

            // Skill tree and upgrades, frozen for this run (idempotent per scene load).
            RunProgressionSnapshot.Capture(SaveManager, _metaProgressionDefinitionData);
            var runStartMeta = SaveManager != null && _metaProgressionDefinitionData != null
                ? SaveManager.LoadMetaProgressionSaveData(_metaProgressionDefinitionData.CreateDefaultSaveData())
                : null;
            MetaRewardLedger.NoteRunStart(runStartMeta, SaveManager);
            HasClearedAnyStageAtRunStart = runStartMeta == null || runStartMeta.HasClearedAnyStage;
            RunDamageLedger.Begin();
            gameObject.GetOrAdd<EconomyCardDriver>();
            gameObject.GetOrAdd<ScrapCardDriver>();
            RunNews.Begin(runStartMeta, SaveManager != null ? SaveManager.LoadStatisticsSaveData(new StatisticsSaveData()) : null, _metaProgressionDefinitionData, SaveManager);

            _shopService = GetComponent<ShopService>();

            if (_shopService == null)
            {
                _shopService = gameObject.AddComponent<ShopService>();
            }

            _towerService = GetComponent<TowerService>();
            _cardService = GetComponent<CardService>();
            EnsureCoreTarget();
            EnsureEnemyParent();
            EnsurePlayerStagePosition();

            if (_enemyPool == null)
            {
                _enemyPool = new EnemyPool(_enemyParent);
            }

            if (_resourcePickupPool == null)
            {
                _resourcePickupPool = new ResourcePickupPool(_enemyParent);
            }

            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;
            RestoreCoreHealthFromSave(runSaveData);

            if (GetComponent<GameplayQuestTracker>() == null)
            {
                gameObject.AddComponent<GameplayQuestTracker>().Bind(this);
            }

            // Steam achievements that happen inside a run (Docs/STEAM_PAGE.md section 1).
            gameObject.GetOrAdd<AchievementTracker>().Bind(this);

            // RELIC_CHOICE: the boss's relics to choose from.
            gameObject.GetOrAdd<Heartforge.Gameplay.Relics.RelicChoicePresenter>().Bind(this);

            if (GetComponent<Heartforge.Story.StoryDirector>() == null)
            {
                gameObject.AddComponent<Heartforge.Story.StoryDirector>().Bind(this);
            }

            // Protecting the Core (CORE_PROTECTION_FEEL_2026-10-07): the bonuses and the hit sound,
            // and what the player sees of the threat.
            _coreDefense = gameObject.GetOrAdd<CoreDefenseDirector>();
            _coreDefense.Bind(_resourceWalletService);
            gameObject.GetOrAdd<Heartforge.UI.Gameplay.CoreThreatPresenter>().Bind(this);
            gameObject.GetOrAdd<HitStopDirector>();
            // The player's health lives in PlayerCombatController; PlayerRoot carries no CombatHitReceiver,
            // so binding that left the edge unbound and never shown (round 4, 2026-11-30).
            gameObject.GetOrAdd<Heartforge.UI.Gameplay.LowHealthVignette>().Bind(
                _playerTarget != null ? _playerTarget.GetComponentInParent<PlayerCombatController>() : null);

            // Captured now because the run save is wiped the moment the run is lost, before the
            // history is written (see RunHistoryRecorder.RunBuild).
            _isTutorialRun = runSaveData != null && runSaveData.IsTutorialRun;
            _isEndless = runSaveData != null && runSaveData.IsEndless && !_isTutorialRun;
            _endlessRound = _isEndless ? runSaveData.EndlessRound : 0;
            _endlessBossesBeaten = _isEndless ? runSaveData.EndlessBossesBeaten : 0;
            _mostPlayers = runSaveData != null ? runSaveData.MostPlayers : 1;
            EndlessRules.SetActiveRound(_endlessRound);

            // ENDLESS_SCRAP: the round market's lasting buys, and the market itself between rounds.
            EndlessMarket.Load(_isEndless ? runSaveData : null);
            EndlessMarket.LastBankedExperience = 0;

            // MULTIPLAYER step 1: a co-op run builds the guests' bodies beside P1. Online it runs the team
            // cards for this PC's player (TeamCardDriver) - until 0.2.10 it was never added online, so no
            // team effect that acts on its own (Cheer, Supply Drop, Tether, banners ...) fired there.
            if (Heartforge.Gameplay.Coop.CoopSession.IsActive || Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
            {
                gameObject.GetOrAdd<Heartforge.Gameplay.Coop.CoopDirector>();
            }

            // HEAT_LEVELS: never in the guided run or Endless (H7, H8).
            HeatRules.SetActiveLevel(runSaveData != null && !_isEndless && !_isTutorialRun ? runSaveData.HeatLevel : 0);
            HeatRules.UnlockedThisRun = 0;

            if (_isEndless)
            {
                gameObject.GetOrAdd<Heartforge.UI.Gameplay.EndlessMarketPresenter>().Bind(this);
            }
        }

        private bool _isTutorialRun;

        // Endless (Specs/Endless_and_Heat.md): the five stages on a loop until death.
        private bool _isEndless;
        private int _endlessRound;
        private int _endlessBossesBeaten;
        private int _mostPlayers = 1;

        public bool IsEndless => _isEndless;

        // ARENA_EVENTS: no event in Stage 1 before the first cleared stage (a profile's first run). Online the
        // host's profile decides: a follower takes the host's roll (NetAvatar.RunEventWave).
        public bool HasClearedAnyStageAtRunStart { get; private set; } = true;

        public int EndlessRound => _endlessRound;

        public int EndlessBossesBeaten => _endlessBossesBeaten;
        private CoreDefenseDirector _coreDefense;

        // This wave's "Core untouched" result, for the wave banner.
        public CoreDefenseDirector CoreDefense => _coreDefense;

        private void OnEnable()
        {
            s_live = this;
            CombatEvents.CombatantDied += OnCombatantDied;

            if (InputReader != null)
            {
                InputReader.ConfirmPressed += OnConfirmPressed;
            }

            if (_cardRewardController != null)
            {
                _cardRewardController.StateChanged += OnRewardStateChanged;
            }

            if (_towerService != null)
            {
                _towerService.IntermissionBuildCommitted += OnIntermissionBuildCommitted;
            }

            if (_shopService != null)
            {
                _shopService.ShopResolved += OnShopResolved;
            }

            if (_bossRuntimeController != null)
            {
                _bossRuntimeController.PhaseChanged -= OnBossPhaseChanged;
                _bossRuntimeController.PhaseChanged += OnBossPhaseChanged;
                _bossRuntimeController.HeavyAttackStarted -= OnBossHeavyAttackStarted;
                _bossRuntimeController.HeavyAttackStarted += OnBossHeavyAttackStarted;
            }

            // A scene change or domain reload can destroy an overlay without it releasing the
            // freeze, which would strand the new run at timeScale 0 with no way back.
            GameplayTimeScaleGuard.ForceRelease();
            EnsureRunTimer();
            MetaRewardLedger.LevelGained -= OnLevelGained;
            MetaRewardLedger.LevelGained += OnLevelGained;
            MetaRewardLedger.ParagonLevelGained -= OnParagonLevelGained;
            MetaRewardLedger.ParagonLevelGained += OnParagonLevelGained;
            CardService.CardCollectedFirstTime -= OnCardCollectedFirstTime;
            CardService.CardCollectedFirstTime += OnCardCollectedFirstTime;
            InitializeFromSave();
        }

        // Lives on this GameObject so it shares WaveManager's lifetime: the run timer must survive
        // the additive canvas scene loads and die with the run, which is exactly this object.
        private void EnsureRunTimer()
        {
            if (_runTimer != null)
            {
                return;
            }

            _runTimer = gameObject.GetOrAdd<RunTimerService>();
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;

            // A resumed run continues its clocks instead of restarting them, so a run played across
            // three sessions still reports its whole length rather than only the last sitting.
            if (runSaveData != null && runSaveData.HasActiveRun && runSaveData.ElapsedRealSeconds > 0f)
            {
                _runTimer.Restore(
                    runSaveData.ElapsedActiveSeconds,
                    runSaveData.ElapsedRealSeconds,
                    runSaveData.RunStartedUtcTicks > 0
                        ? new System.DateTime(runSaveData.RunStartedUtcTicks, System.DateTimeKind.Utc)
                        : System.DateTime.UtcNow);
                return;
            }

            _runTimer.BeginRun();
        }

        // Run- and stage-start bonuses are paid here, not in InitializeFromSave (OnEnable): every
        // Awake and OnEnable has run by Start, so ResourceWalletService has already loaded the
        // wallet from the save and cannot overwrite the bonus with the older amount afterwards.
        private void Start()
        {
            ApplyRunStartBonuses(SaveManager != null ? SaveManager.LoadRunSaveData() : null);
            StageTransition.PayStageStartBonus(StageIndex);
        }

        private void OnDestroy()
        {
            ArenaEventRuntime.EndWave();
            RunNews.End();
            MetaRewardLedger.End();
        }

        private void OnDisable()
        {
            MetaRewardLedger.LevelGained -= OnLevelGained;
            MetaRewardLedger.ParagonLevelGained -= OnParagonLevelGained;
            CardService.CardCollectedFirstTime -= OnCardCollectedFirstTime;
            CombatEvents.CombatantDied -= OnCombatantDied;

            if (InputReader != null)
            {
                InputReader.ConfirmPressed -= OnConfirmPressed;
            }

            if (_cardRewardController != null)
            {
                _cardRewardController.StateChanged -= OnRewardStateChanged;
            }

            if (_towerService != null)
            {
                _towerService.IntermissionBuildCommitted -= OnIntermissionBuildCommitted;
            }

            if (_shopService != null)
            {
                _shopService.ShopResolved -= OnShopResolved;
            }

            if (_bossRuntimeController != null)
            {
                _bossRuntimeController.PhaseChanged -= OnBossPhaseChanged;
            }
        }

        private void Update()
        {
            UpdateGateCounters();

            if (_state != WaveState.Combat)
            {
                _backdraft.Clear();
            }

            // COOP_ONLINE step 3: a client's copy follows the host's waves instead of running its own.
            if (Heartforge.Gameplay.Coop.Online.NetSession.IsFollower)
            {
                FollowHost();

                if (_state == WaveState.Reward)
                {
                    TickClearBeat();
                    TryLeaveReward();
                }

                return;
            }

            PublishToFollowers();

            switch (_state)
            {
                case WaveState.Combat:
                    UpdateCombatSpawning(Time.deltaTime);
                    break;
                case WaveState.Intermission:
                    UpdateIntermission(Time.deltaTime);
                    break;
                case WaveState.Reward:
                    TickClearBeat();
                    TryLeaveReward();
                    break;
                case WaveState.BossCombat:
                    SpawnPendingSplits();
                    StateChanged?.Invoke();
                    break;
            }
        }

        // D1: the run ends as a lost one - summary, statistics and history (endedBy "abandoned") - but with no
        // death malus, and the run save is cleared so Continue does not resume it. Online the host's only.
        public void EndRunVoluntarily()
        {
            if (_state == WaveState.Failed || _state == WaveState.Completed || Heartforge.Gameplay.Coop.Online.NetSession.IsFollower)
            {
                return;
            }

            _endedVoluntarily = true;
            _arenaObjectiveService.EndWave();
            ArenaEventRuntime.EndWave();
            _state = WaveState.Failed;
            BossEncounterState.SetActive(false); // a lost run stops boss reinforcements (BOSS_HELPERS)
            CombatProjectile.ReleaseMines(); // and its mines leave the floor (slice 18 C3)
            RecordRunOutcomeStatistic(false);
            SaveManager?.ClearRunSaveData();
            StateChanged?.Invoke();
        }

        private void InitializeFromSave()
        {
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;
            var resolvedStageData = ResolveStageDataForSave(runSaveData);

            if (resolvedStageData != _stageData)
            {
                _stageData = resolvedStageData;

                // StageArenaArtPresenter.Awake() and TowerService's initial slots run before this
                // OnEnable in Unity's activation order, so both were built for the scene's default
                // Stage 1. Rebuilt at once, not crossfaded: nothing has been on screen yet.
                StageTransition.RebuildWorld(false);
            }

            if (_stageData == null || _stageData.Waves == null || _stageData.Waves.Length == 0)
            {
                _state = WaveState.Completed;
                StateChanged?.Invoke();
                return;
            }

            RestoreCoreHealthFromSave(runSaveData);
            _currentWaveIndex = ResumeWaveIndex(runSaveData, _stageData.BossData != null && _stageData.BossData.BossRewardData != null ? _stageData.BossData.BossRewardData.RewardId : null);
            _resumesShop = runSaveData != null;
            StageTransition.BeginStage(StageIndex);
            ApplyPersistenceContext();
            RaiseStageStartedIfNeeded(WaveEncounterLabelResolver.ResolveStageStartDetail(_stageData, _currentWaveIndex, TotalWaveCount, _state, _bossRuntimeController, runSaveData));

            if (runSaveData != null && runSaveData.HasPendingReward)
            {
                _completeStageAfterReward = _stageData.BossData != null && runSaveData.PendingRewardId == _stageData.BossData.BossRewardData.RewardId;
                _state = WaveState.Reward;
                StateChanged?.Invoke();
                WaveEvents.RaiseRewardPending(CreateEventArgs(CurrentWaveNumber, WaveEncounterLabelResolver.ResolveCurrentEncounterLabel(_stageData, _currentWaveIndex, _state, _bossRuntimeController), WaveEncounterLabelResolver.ResolveCurrentEncounterIsElite(_stageData, _currentWaveIndex, _state)));
                return;
            }

            // RELIC_CHOICE: a quit after the boss's card but before its relic (P1's or, D11, a guest's). The
            // boss's reward state comes back, the same relics are offered, and the stage finishes from there. So does a
            // quit any later before the next stage (G21): the build phase after the boss, with its shop.
            if (Heartforge.Gameplay.Cards.CardService.HasSavedRelicOffer(runSaveData) || (runSaveData != null && runSaveData.IsAfterBoss))
            {
                _completeStageAfterReward = true;
                _state = WaveState.Reward;
                StateChanged?.Invoke();
                return;
            }

            if (runSaveData != null && runSaveData.IsBossEncounterActive && _stageData.BossData != null)
            {
                StartBossEncounter(runSaveData.BossPhaseIndex);
                return;
            }

            // The co-op guests' bodies and hands exist only after every Start, so the first Update opens it.
            if (runSaveData != null && (runSaveData.HasOpenShop || runSaveData.IsIntermissionOpen))
            {
                _state = WaveState.Intermission;
                _requiresIntermissionShopAction = true;
                _resumesIntermission = true;
                StateChanged?.Invoke();
                return;
            }

            // Every wave is beaten: the boss is next, not the last wave again.
            if (_currentWaveIndex >= _stageData.Waves.Length && _stageData.BossData != null)
            {
                StartBossEncounter(0);
                return;
            }

            _currentWaveIndex = Mathf.Clamp(_currentWaveIndex, 0, _stageData.Waves.Length - 1);
            StartCurrentWave();
        }

        // Continue's wave index. A wave's end saves the next wave's number, but its card choice, intermission and shop
        // belong to the wave just beaten - counting on from the next one skipped a wave (G21). A boss's card is saved
        // with the boss's own number.
        public static int ResumeWaveIndex(RunSaveData run, string bossRewardId)
        {
            if (run == null)
            {
                return 0;
            }

            if (run.HasPendingReward ? run.PendingRewardId == bossRewardId : run.IsAfterBoss)
            {
                return Mathf.Max(0, run.WaveIndex - 1);
            }

            if (!run.HasPendingReward && run.HasOpenShop)
            {
                return run.Shop.Wave - 1;
            }

            return Mathf.Max(0, run.WaveIndex - (run.HasPendingReward || run.IsIntermissionOpen ? 2 : 1));
        }

        // Continue: the first intermission of a resumed run may take up its saved shop; and the one waiting for Update.
        private bool _resumesShop;
        private bool _resumesIntermission;

        // Resolves Waves_and_Arena.md's "Bekannte Grenze": a fresh app start resuming mid-Stage-2+ used to
        // always fall back to whatever StageData is serialized on this component in the scene
        // (always Stage 1), because there was no way to turn RunSaveData.StageIndex back into the
        // matching StageData asset. StageProgressionData.Stages - already referenced by every
        // StageData's _progressionData field, and already the list AdvanceToNextStage() walks at
        // runtime - is exactly that registry, so resolving StageIndex against it needs no new data,
        // just this lookup. Falls back to the scene's own _stageData (today's behavior) whenever the
        // save, the progression asset, or the index itself is missing/out of range.
        private StageData ResolveStageDataForSave(RunSaveData runSaveData)
        {
            if (runSaveData == null || _stageData == null || _stageData.ProgressionData == null)
            {
                return _stageData;
            }

            var stages = _stageData.ProgressionData.Stages;

            if (stages == null || stages.Length == 0)
            {
                return _stageData;
            }

            var targetIndex = runSaveData.StageIndex - 1;

            if (targetIndex < 0 || targetIndex >= stages.Length || stages[targetIndex] == null)
            {
                return _stageData;
            }

            return stages[targetIndex];
        }

        private void StartCurrentWave()
        {
            if (_stageData == null || _stageData.Waves == null || _currentWaveIndex < 0 || _currentWaveIndex >= _stageData.Waves.Length)
            {
                CompleteStage();
                return;
            }

            _spawnGroups.Clear();
            _remainingAliveEnemies = 0;
            _completeStageAfterReward = false;
            _state = WaveState.Combat;
            NotePlayers();
            _waveStartSpawnDelayTimer = WaveStartSpawnDelaySeconds;

            // Re-rolled once per wave rather than per enemy, so a single wave still reads as one
            // coherent attack from a consistent direction set - it is the wave-to-wave repetition
            // that felt static, not the spread within a wave.
            _spawnPlacement.BeginWave();

            // TOWERS_AND_MAP Q18: the groups of this wave come out of its open gates only.
            ArenaLayoutRuntime.EnsureFor(_stageData);
            ArenaLayoutRuntime.BeginWave(_currentWaveIndex + 1);

            var waveData = _stageData.Waves[_currentWaveIndex];
            _burstCount = ResolveWaveBursts(_currentWaveIndex, out var isSplit);
            _heatEliteWave = HeatRules.AddsEliteWave && _currentWaveIndex == ResolveHeatEliteWaveIndex();
            _heatEliteSpawned = false;
            _burstIndex = 0;
            _burstWaitTimer = 0f;
            _burstWarned = false;
            _flankGate = -1;
            _gateCue = 0;
            _gateWarningUntil = 0f;
            _shownPendingTotal = -1;
            _splitRest.Clear();
            _upcomingBurstEnemies = _burstCount > 1 && !isSplit
                ? (_burstCount - 2) * CountBurstEnemies(waveData, false) + CountBurstEnemies(waveData, true)
                : 0;
            AddSpawnGroups(waveData, isSplit || _burstCount == 1);

            for (var index = 0; isSplit && index < _spawnGroups.Count; index++)
            {
                _splitRest.Add(_spawnGroups[index].TakeSecondHalf(index));
                _upcomingBurstEnemies += _splitRest[index].RemainingCount;
            }

            // Rolled once here rather than per frame: a per-frame chance would effectively
            // guarantee an objective in a long wave and never fire in a short one. Boss encounters
            // run through StartBossEncounter and never reach this method, which is how they stay
            // excluded.
            _spawnedEnemiesThisWave = 0;
            _arenaObjectiveService.BeginWave(_arenaObjectiveData, _stageData, waveData, PendingSpawnCount + _upcomingBurstEnemies, false);

            PulseUpcomingSpawnGates();

            if (!Heartforge.Gameplay.Coop.Online.NetSession.IsFollower)
            {
                LogBurst();
            }

            ApplyPersistenceContext();

            // ARENA_EVENTS: every copy rolls the wave's event from the stage's gate-plan seed (before the banner).
            ArenaEventRuntime.BeginWave(this, _stageData, _currentWaveIndex);
            WaveEvents.RaiseWaveStarted(CreateEventArgs(CurrentWaveNumber, WaveEncounterLabelResolver.ResolveCurrentEncounterLabel(_stageData, _currentWaveIndex, _state, _bossRuntimeController), WaveEncounterLabelResolver.ResolveCurrentEncounterIsElite(_stageData, _currentWaveIndex, _state)));
            StateChanged?.Invoke();
        }

        private void AddSpawnGroups(WaveData waveData, bool includeElites)
        {
            var modifierData = waveData != null ? waveData.ModifierData : null;

            for (var index = 0; waveData != null && waveData.SpawnGroups != null && index < waveData.SpawnGroups.Length; index++)
            {
                var spawnGroup = waveData.SpawnGroups[index];

                if (spawnGroup == null || spawnGroup.EnemyData == null || (!includeElites && spawnGroup.EliteModifierData != null))
                {
                    continue;
                }

                _spawnGroups.Add(new SpawnGroupRuntime(spawnGroup, modifierData, _spawnCountVariance));
            }
        }

        private static int CountBurstEnemies(WaveData waveData, bool includeElites)
        {
            var count = 0;

            for (var index = 0; waveData != null && waveData.SpawnGroups != null && index < waveData.SpawnGroups.Length; index++)
            {
                var spawnGroup = waveData.SpawnGroups[index];

                if (spawnGroup != null && spawnGroup.EnemyData != null && (includeElites || spawnGroup.EliteModifierData == null))
                {
                    count += Mathf.Max(0, Mathf.RoundToInt(spawnGroup.Count * EndlessRules.CurrentCountMultiplier * Heartforge.Gameplay.Coop.CoopRules.CountMultiplier));
                }
            }

            return count;
        }

        // True while the wave has a burst still to come; starts it when its moment has come.
        private bool TickBursts(float deltaTime)
        {
            if (_burstIndex >= _burstCount - 1)
            {
                return false;
            }

            _burstWaitTimer += deltaTime;
            var warning = RollsGates ? GateWarningSeconds : 0f;

            if (!_burstWarned)
            {
                if (_remainingAliveEnemies > BurstNextAtAlive && _burstWaitTimer < BurstNextAfterSeconds - warning)
                {
                    return true;
                }

                _burstWarned = true;
                _burstWaitTimer = 0f;

                if (RollsGates)
                {
                    WarnNextBurst();
                }
            }

            if (_burstWaitTimer < warning)
            {
                return true;
            }

            _burstIndex++;
            _burstWaitTimer = 0f;
            _burstWarned = false;
            var waveData = _stageData.Waves[_currentWaveIndex];
            var isLast = _burstIndex == _burstCount - 1;
            _spawnGroups.Clear();
            ArenaLayoutRuntime.BeginBurst(_burstIndex);

            if (_splitRest.Count > 0)
            {
                _spawnGroups.AddRange(_splitRest);
                _splitRest.Clear();
                _upcomingBurstEnemies = 0;
            }
            else
            {
                AddSpawnGroups(waveData, isLast);
                _upcomingBurstEnemies = Mathf.Max(0, _upcomingBurstEnemies - CountBurstEnemies(waveData, isLast));
            }

            if (_flankGate >= 0)
            {
                SendFlankers();
            }

            if (!RollsGates)
            {
                PulseUpcomingSpawnGates();
            }

            LogBurst();
            return true;
        }

        private void WarnNextBurst()
        {
            var next = _burstIndex + 1;

            // The flanker pack: only with the last burst, from Stage 2, in a wave that has Chasers of its own.
            if (next == _burstCount - 1 && StageIndex >= 2 && HasChasers(_stageData.Waves[_currentWaveIndex]))
            {
                EnemyMarks.LivingPlayers(_livingPlayers);
                _flankGate = ArenaLayoutRuntime.FarthestGate(_livingPlayers, false);
            }

            _gateCue = next * GateCueBase + _flankGate + 1;
            ShowGateCue(_gateCue);
        }

        // One number for the online followers: which burst is announced and the flankers' gate (+1, 0 none), the only
        // part they cannot work out from the seed.
        private const int GateCueBase = 16;

        private void ShowGateCue(int cue)
        {
            var burst = cue / GateCueBase;
            var flank = cue % GateCueBase - 1;
            var before = ArenaLayoutRuntime.BurstGates(CurrentWaveNumber, burst - 1);
            var opens = ArenaLayoutRuntime.BurstGates(CurrentWaveNumber, burst)[0];
            var closes = before[before.Count - 1];
            _gateWarning = (closes != opens ? ArenaLayoutRuntime.GateName(closes) + " → " : string.Empty) + ArenaLayoutRuntime.GateName(opens)
                + (flank >= 0 ? LocalizationService.Resolve("  ·  Flank: ", "  ·  Flanke: ") + ArenaLayoutRuntime.GateName(flank) : string.Empty);
            _gateWarningUntil = Time.time + GateWarningSeconds;
            _upcomingGateIndices.Clear();
            _upcomingGateIndices.Add(opens);
            _upcomingGateIndices.Add(flank);

            if (ArenaArtPresenter != null)
            {
                ArenaArtPresenter.PulseSpawnGates(_upcomingGateIndices, GateWarningSeconds);
            }
        }

        private static bool HasChasers(WaveData waveData)
        {
            foreach (var group in waveData.SpawnGroups)
            {
                if (SpawnGroupRuntime.IsChaserPack(group))
                {
                    return true;
                }
            }

            return false;
        }

        // Taken from the wave's own Chasers, so its count, Scrap and XP stay the data's.
        private void SendFlankers()
        {
            foreach (var group in _spawnGroups)
            {
                if (!SpawnGroupRuntime.IsChaserPack(group.Source) || group.RemainingCount <= 0)
                {
                    continue;
                }

                var flankers = group.TakeFlankers(StageIndex >= 4 ? 4 : 3, _flankGate);
                _spawnGroups.Add(flankers);

                // An empty group would leave the gate that just opened (the first group's) without an enemy.
                if (group.RemainingCount == 0)
                {
                    _spawnGroups.Remove(group);
                }

                Debug.Log("[Gates] flankers stage=" + StageIndex + " wave=" + CurrentWaveNumber + " gate=" + ArenaLayoutRuntime.GateName(_flankGate)
                    + " count=" + flankers.RemainingCount);
                return;
            }
        }

        private void LogBurst()
        {
            if (!ArenaLayoutRuntime.IsActive)
            {
                return;
            }

            EnemyMarks.LivingPlayers(_livingPlayers);
            var gates = ArenaLayoutRuntime.CurrentOpenGates;
            Debug.Log("[Gates] stage=" + StageIndex + " wave=" + CurrentWaveNumber + " burst=" + (_burstIndex + 1) + "/" + _burstCount + " "
                + (_burstIndex > 0 ? ArenaLayoutRuntime.DescribeGates(ArenaLayoutRuntime.BurstGates(CurrentWaveNumber, _burstIndex - 1)) + " -> " : string.Empty)
                + ArenaLayoutRuntime.DescribeGates(gates) + " spawns=" + PendingSpawnCount + " alive=" + _remainingAliveEnemies + " playerDistance="
                + (_livingPlayers.Count > 0 ? ArenaLayoutRuntime.NearestDistance(_livingPlayers, ArenaLayoutRuntime.Variant.GatePosition(gates[0])).ToString("0.0") : "-"));
        }

        private int GateOfGroup(int index)
        {
            return _spawnGroups[index].FlankGate >= 0 ? _spawnGroups[index].FlankGate : _spawnPlacement.ResolveGateForGroup(_stageData, index);
        }

        // UI proposal 3: the gates the wave is about to come out of pulse for the wave-start spawn
        // delay, so the rotating spawn fan finally has a visible tell instead of reading as noise.
        private void PulseUpcomingSpawnGates()
        {
            var arena = ArenaArtPresenter;

            if (arena == null)
            {
                return;
            }

            // One gate per spawn group, not per enemy: the gates that light are the ones the wave's
            // groups are actually assigned to.
            var groupCount = 0;

            for (var index = 0; index < _spawnGroups.Count; index++)
            {
                if (_spawnGroups[index].RemainingCount > 0)
                {
                    groupCount++;
                }
            }

            _spawnPlacement.CollectUpcomingGateIndices(_stageData, groupCount, _upcomingGateIndices);
            arena.PulseSpawnGates(_upcomingGateIndices, WaveStartSpawnDelaySeconds);
        }

        private readonly List<int> _pendingByGate = new List<int>();
        private int _shownPendingTotal = -1;
        private const int GateOrderShown = -2;

        // TOWERS_AND_MAP P5-1: the enemies each gate still has to let out. A group keeps its gate for
        // the whole burst (GateOfGroup), so its remaining count belongs to that gate. Sent to
        // the arena only when the total changes - between waves it is zero and the badges go; in the
        // intermission they number the bursts of the next wave. A follower spawns nothing, so it has no count.
        private void UpdateGateCounters()
        {
            var total = _state == WaveState.Combat && !Heartforge.Gameplay.Coop.Online.NetSession.IsFollower ? PendingSpawnCount
                : HasNextGateOrder ? GateOrderShown : 0;

            if (total == _shownPendingTotal)
            {
                return;
            }

            // Kept only once the arena took it: a wave that starts before the arena exists gets its
            // badges as soon as it does, not after the next spawn.
            var arena = ArenaArtPresenter;

            if (arena == null)
            {
                return;
            }

            _shownPendingTotal = total;

            if (total == GateOrderShown)
            {
                arena.SetSpawnGateOrder(ArenaLayoutRuntime.GateBurstLabels(CurrentWaveNumber + 1, ResolveWaveBursts(CurrentWaveNumber, out _)));
                return;
            }

            _pendingByGate.Clear();

            for (var index = 0; total > 0 && index < _spawnGroups.Count; index++)
            {
                var remaining = _spawnGroups[index].RemainingCount;

                if (remaining <= 0)
                {
                    continue;
                }

                var gate = GateOfGroup(index);

                while (_pendingByGate.Count <= gate)
                {
                    _pendingByGate.Add(0);
                }

                _pendingByGate[gate] += remaining;
            }

            arena.SetSpawnGatePending(_pendingByGate);
        }

        // The gate closest to where the boss will appear, so the warning points at the right place.
        private void PulseGateNearest(Vector2 position)
        {
            var arena = ArenaArtPresenter;

            if (arena == null || _stageData == null)
            {
                return;
            }

            _spawnPlacement.CollectNearestGateIndex(_stageData, position, _upcomingGateIndices);
            arena.PulseSpawnGates(_upcomingGateIndices, WaveStartSpawnDelaySeconds);
        }

        private void StartBossEncounter(int restoredPhaseIndex)
        {
            if (_stageData == null || _stageData.BossData == null)
            {
                CompleteStage();
                return;
            }

            _currentWaveIndex = Mathf.Max(TotalWaveCount, _currentWaveIndex);
            _completeStageAfterReward = false;

            // Boss waves get no arena objective: the fight already dictates where the player
            // stands, so one would compete with the encounter rather than shape it. Clearing here
            // also covers an objective still live when the last wave rolled into the boss.
            _arenaObjectiveService.EndWave();
            ArenaEventRuntime.EndWave();
            _state = WaveState.BossCombat;
            BossEncounterState.SetActive(true);

            // A follower's boss is the host's, drawn by its proxy.
            if (Heartforge.Gameplay.Coop.Online.NetSession.IsFollower)
            {
                WaveEvents.RaiseWaveStarted(CreateEventArgs(CurrentWaveNumber, WaveEncounterLabelResolver.ResolveCurrentEncounterLabel(_stageData, _currentWaveIndex, _state, null), false));
                StateChanged?.Invoke();
                return;
            }

            if (_bossRuntimeController == null)
            {
                var bossObject = new GameObject("BossRuntime");
                bossObject.transform.SetParent(_enemyParent, false);
                _bossRuntimeController = bossObject.AddComponent<BossRuntimeController>();
            }
            else if (!_bossRuntimeController.gameObject.activeSelf)
            {
                _bossRuntimeController.gameObject.SetActive(true);
            }

            _bossRuntimeController.PhaseChanged -= OnBossPhaseChanged;
            var bossSpawnPosition = _spawnPlacement.ResolveBossSpawnPosition(_stageData, ArenaArtPresenter, _playerTarget, _coreTarget);
            _bossRuntimeController.transform.position = bossSpawnPosition;

            // Owner 2026-09-25: the boss gets the same 2 s warning an ordinary wave gets. Its
            // arrival used to be instant, which is the one spawn in the game that most deserves a
            // tell. The boss holds still and takes no action for the delay; the nearest gate pulses.
            PulseGateNearest(bossSpawnPosition);
            _bossRuntimeController.Initialize(_stageData.BossData, _playerTarget, _coreTarget, _sharedProjectilePrototype, _projectileParent, _enemyPool,
                HeatRules.BossStartPhase(StageIndex, restoredPhaseIndex));

            // AFTER Initialize, not before. Initialize assigns _engageDelayTimer outright, so the
            // call sitting above it was silently overwritten and the boss engaged on its own 2 s
            // default no matter what was asked for - reported twice (2026-09-27, 2026-09-28) as
            // "boss spawn is still not delayed". SetSpawnDelay only ever raises the timer, so
            // running it afterwards is what actually applies the wave's longer delay.
            _bossRuntimeController.SetSpawnDelay(WaveStartSpawnDelaySeconds);
            gameObject.GetOrAdd<BossIntroDirector>().Play(_bossRuntimeController.transform, BossLabel,
                "STAGE " + StageIndex + "  ·  " + _stageData.DisplayName.ToUpperInvariant(), WaveStartSpawnDelaySeconds);
            _bossRuntimeController.PhaseChanged += OnBossPhaseChanged;
            ApplyPersistenceContext();
            WaveEvents.RaiseWaveStarted(CreateEventArgs(CurrentWaveNumber, WaveEncounterLabelResolver.ResolveCurrentEncounterLabel(_stageData, _currentWaveIndex, _state, _bossRuntimeController), false));
            BossEvents.RaiseBossSpawned(CreateBossEventArgs());
            StateChanged?.Invoke();
        }

        private void UpdateCombatSpawning(float deltaTime)
        {
            if (_waveStartSpawnDelayTimer > 0f)
            {
                _waveStartSpawnDelayTimer = Mathf.Max(0f, _waveStartSpawnDelayTimer - deltaTime);
                return;
            }

            // Playtest 2026-11-17 (Q35): a stage's arrival line ran into the first spawns; the first
            // wave of a stage now waits until it has been spoken (Confirm skips it).
            if (_currentWaveIndex == 0 && Heartforge.Story.StoryDirector.HoldsFirstSpawn)
            {
                return;
            }

            if (_enemyPool == null)
            {
                _enemyPool = new EnemyPool(_enemyParent);
            }

            SpawnPendingSplits();
            var hasPendingSpawns = false;
            EnemyMarks.LivingPlayers(_livingPlayers);

            for (var index = 0; index < _spawnGroups.Count; index++)
            {
                var spawnGroup = _spawnGroups[index];

                if (!spawnGroup.HasRemaining)
                {
                    continue;
                }

                hasPendingSpawns = true;
                spawnGroup.Tick(deltaTime);

                if (!spawnGroup.ShouldSpawn)
                {
                    continue;
                }

                var enemy = _enemyPool.Get();

                // Two arguments that look interchangeable and are not. The spawn index is a running
                // per-wave counter, NOT the group index: passing the group index here made every
                // enemy in a group resolve to the identical position. The group index picks the
                // gate, so a group stays one stream from one side of the arena.
                var gate = GateOfGroup(index);
                enemy.transform.position = _spawnPlacement.ResolveEnemySpawnPosition(
                    _stageData, ArenaArtPresenter, _spawnPlacement.NextSpawnIndex(), _spawnAngleJitter, _livingPlayers, ref gate);
                var isFlanker = spawnGroup.FlankGate >= 0;
                enemy.Initialize(spawnGroup.EnemyData, isFlanker ? null : ResolveEliteFor(spawnGroup), _playerTarget, _coreTarget, _sharedProjectilePrototype, _projectileParent, isFlanker);

                // TOWERS_AND_MAP Q16: it walks its gate's lane, around the barricades standing; a flanker the lanes to the player.
                enemy.SetLanePath(isFlanker
                    ? ArenaLayoutRuntime.PathToward(gate, Heartforge.Gameplay.Coop.CoopPlayers.NearestAlive(enemy.transform.position, _coreTarget).position)
                    : ArenaLayoutRuntime.GatePath(gate));
                _remainingAliveEnemies += 1;
                _spawnedEnemiesThisWave += 1;
                spawnGroup.ConsumeSpawn();
            }

            // After the wave-start delay's early return above, so an objective can never compete
            // with the gate pulse that tells the player where the wave is coming from.
            _arenaObjectiveService.TickCombat(
                _arenaObjectiveData, ArenaArtPresenter, _playerTarget, _enemyParent, _spawnedEnemiesThisWave);
            ArenaEventRuntime.Tick(deltaTime);

            if (RollsGates && _state == WaveState.Combat)
            {
                _backdraft.Tick(deltaTime, ArenaLayoutRuntime.CurrentOpenGates, _livingPlayers);
            }

            // A hit of the event or the Backdraft can have ended the wave or the run.
            if (_state != WaveState.Combat)
            {
                return;
            }

            if (!hasPendingSpawns && TickBursts(deltaTime))
            {
                hasPendingSpawns = true;
            }

            if (!hasPendingSpawns && _remainingAliveEnemies <= 0 && !ArenaEventRuntime.DebugHoldsWave)
            {
                CompleteCurrentWave();
            }

            StateChanged?.Invoke();
        }

        // ENEMY_REWORK E6: a Splitter breaks into its children where it died. They count toward the wave
        // at once, so it cannot end in between, and spawn on the next tick: the pool must not hand back
        // the dying body while its own death handler is still to run.
        private readonly List<(EnemyData data, Vector2 position)> _pendingSplits = new List<(EnemyData, Vector2)>();

        private void QueueSplitChildren(EnemyRuntimeController parent)
        {
            var data = parent.Data;

            if (data == null || data.SplitsInto == null)
            {
                return;
            }

            var origin = (Vector2)parent.transform.position;

            for (var index = 0; index < data.SplitCount; index++)
            {
                var side = Quaternion.Euler(0f, 0f, 360f * index / Mathf.Max(1, data.SplitCount)) * Vector3.right;
                _pendingSplits.Add((data.SplitsInto, origin + (Vector2)side * 0.45f));

                // A boss fight ends with the boss, whoever is left.
                if (_state == WaveState.Combat)
                {
                    _remainingAliveEnemies += 1;
                    _spawnedEnemiesThisWave += 1;
                }
            }
#if UNITY_EDITOR
            EnemyMarks.DebugSplits++;
#endif
        }

        private void SpawnPendingSplits()
        {
            if (_pendingSplits.Count == 0)
            {
                return;
            }

            _enemyPool ??= new EnemyPool(_enemyParent);

            for (var index = 0; index < _pendingSplits.Count; index++)
            {
                var child = _enemyPool.Get();
                child.transform.position = _pendingSplits[index].position;
                child.Initialize(_pendingSplits[index].data, null, _playerTarget, _coreTarget, _sharedProjectilePrototype, _projectileParent);
            }

            _pendingSplits.Clear();
        }

        private void CompleteCurrentWave()
        {
            var waveData = _stageData.Waves[_currentWaveIndex];
            _state = WaveState.Reward;

            // Before ForceCollectAll, and pointedly not part of it. The vacuum exists so the player
            // does not have to walk over every last drop; handing them an arena objective they
            // chose not to go for would delete the decision the objective exists to create (D7).
            _arenaObjectiveService.EndWave();
            ArenaEventRuntime.EndWave();
            _resourcePickupPool?.ForceCollectAll();
            _cardService?.NotifyWaveCleared();
            MetaRewardLedger.GrantExperience(SaveManager, _metaProgressionDefinitionData, MetaRewardLedger.ResolveWaveExperience(StageIndex), MetaRewardLedger.RewardSource.Waves);

            // Before the event, so the banner that announces the clear already knows (D10), and
            // before the snapshot below, so the bonus Scrap is in the save.
            if (_coreDefense != null)
            {
                _coreDefense.ResolveWaveClear();
            }

            WaveEvents.RaiseWaveCompleted(CreateEventArgs(CurrentWaveNumber, WaveEncounterLabelResolver.ResolveCurrentEncounterLabel(_stageData, _currentWaveIndex, _state, _bossRuntimeController), WaveEncounterLabelResolver.ResolveCurrentEncounterIsElite(_stageData, _currentWaveIndex, _state)));

            if (_runPersistenceController != null)
            {
                _runPersistenceController.WriteWaveCompletionSnapshot(_currentWaveIndex + 1, waveData != null ? waveData.WaveRewardData : null);
            }
            else if (SaveManager != null)
            {
                var runSaveData = SaveManager.LoadRunSaveData() ?? new RunSaveData();
                var nextWaveIndex = _currentWaveIndex + 2;
                runSaveData.SetIntermissionOpen(true, StageIndex, nextWaveIndex);

                if (waveData != null && waveData.WaveRewardData != null)
                {
                    runSaveData.SetPendingReward(waveData.WaveRewardData.RewardId, waveData.WaveRewardData.RewardLabel);
                }

                runSaveData.SetBossEncounterState(false, 0);
                SaveManager.SaveRunSaveData(runSaveData);
            }

            BeginClearBeat(false, CreateEventArgs(CurrentWaveNumber, WaveEncounterLabelResolver.ResolveCurrentEncounterLabel(_stageData, _currentWaveIndex, _state, _bossRuntimeController), WaveEncounterLabelResolver.ResolveCurrentEncounterIsElite(_stageData, _currentWaveIndex, _state)));
            StateChanged?.Invoke();
        }

        // ---- T16 (PLAYTEST_2026-12-17): a beat between the end of a wave and its card ----
        // The card used to open in the frame the wave ended: no "wave done" moment, and the boss eruption played
        // behind the card screen. Every reward - solo, local co-op, an online host's and follower's (each copy runs
        // its own beat from its own CompleteCurrentWave/CompleteBossEncounter), Endless, the guided run, the last
        // boss before the ending, a wave with no card - passes here. Time runs (the eruption and the pickups move);
        // enemy damage to the players is ignored (PlayerCombatController). A resumed run's reward opens at once.
        public const float WaveClearBeatSeconds = 1.2f;
        public const float BossClearBeatMinSeconds = 2.5f;

        public static float ClearBeatSeconds(bool afterBoss) =>
            afterBoss ? Mathf.Max(BossClearBeatMinSeconds, CombatVfxSpawner.EruptionSeconds) : WaveClearBeatSeconds;

        // Read off the live manager, so a run that fails or ends mid-beat leaves nothing behind.
        private static WaveManager s_clearBeat;

        public static bool ClearBeatPlaying => s_clearBeat != null && s_clearBeat._state == WaveState.Reward && s_clearBeat._clearBeatTimer > 0f;

        public bool ClearBeatAfterBoss { get; private set; }

        // R1.5 (PLAYTEST_2026-12-22): the Stage 1 boss fell and the Core fell after it, failing a won run - the beat
        // above guards only the players. Enemies hurt the Core only while a wave or a boss is fought; from the
        // moment one is won until the next fight starts, a shot, shell or burn they left behind is ignored
        // (CombatHitReceiver), so a Core death there cannot happen.
        private static WaveManager s_live;

        public static bool CoreOpenToEnemies(WaveState state) => state == WaveState.Combat || state == WaveState.BossCombat;

        public static bool CoreSheltered => s_live != null && !CoreOpenToEnemies(s_live._state);

        // R3.2: after the boss that ends the run there is nothing left to spend a card on, so its beat ends in the
        // stage completion. Endless and the guided run keep their card.
        public static bool BossOffersCard(bool isTutorialRun, bool isEndless, bool isFinalStage) => isTutorialRun || isEndless || !isFinalStage;

        private float _clearBeatTimer;
        private WaveProgressEventArgs _clearBeatRewardArgs;

        private void BeginClearBeat(bool afterBoss, WaveProgressEventArgs rewardArgs)
        {
            s_clearBeat = this;
            ClearBeatAfterBoss = afterBoss;
            _clearBeatRewardArgs = rewardArgs;
            _clearBeatTimer = ClearBeatSeconds(afterBoss);
        }

        private void TickClearBeat()
        {
            if (s_clearBeat != this || !ClearBeatPlaying)
            {
                return;
            }

            // Drops that land after the wave's vacuum (the boss's, the last kill's) fly in too.
            _resourcePickupPool?.ForceCollectAll();

            // Online, another copy's card holds this one's time ("freeze for all"); its own beat still ends, so
            // its own card opens beside the host's instead of after it.
            _clearBeatTimer -= GameplayTimeScaleGuard.IsHeldByRemote && !Heartforge.Gameplay.Coop.Online.NetPause.IsOpen ? Time.unscaledDeltaTime : Time.deltaTime;

            if (_clearBeatTimer > 0f)
            {
                return;
            }

            _clearBeatTimer = 0f;

            // With no card, TryLeaveReward (next in this Update) completes the stage and so the run.
            if (!ClearBeatAfterBoss || BossOffersCard(_isTutorialRun, _isEndless, _stageData == null || _stageData.IsFinalStage))
            {
                WaveEvents.RaiseRewardPending(_clearBeatRewardArgs);
            }

            StateChanged?.Invoke();
        }

        private void CompleteBossEncounter()
        {
            BossDeathTimings.Begin();
            BossEncounterState.SetActive(false);
            _state = WaveState.Reward;
            _completeStageAfterReward = true;

            // Playtest 2026-09-21: "if a boss dies, all remaining enemies die with him".
            // Leaving the boss's summoned adds alive after the fight is decided turns a victory
            // into a cleanup chore, and the reward screen opens over a field that is still
            // shooting at the player.
            DespawnRemainingEnemies();
            _resourcePickupPool?.ForceCollectAll();
            BossDeathTimings.Mark("adds");

            if (_runPersistenceController != null)
            {
                _runPersistenceController.WriteBossCompletionSnapshot(_bossRuntimeController != null ? _bossRuntimeController.BossRewardData : null);
            }

            BossDeathTimings.Mark("runSave");
            BossEvents.RaiseBossDefeated(CreateBossEventArgs());
            if (_isEndless)
            {
                _endlessBossesBeaten += 1;
                SaveEndlessProgress();
            }

            GrantBossDefeatRelic();
            BossDeathTimings.Mark("relicOffer");
            AnnounceMetaReward(MetaRewardLedger.GrantBossDefeat(
                SaveManager,
                _metaProgressionDefinitionData,
                StageIndex,
                _stageData != null && _stageData.BossData != null ? _stageData.BossData.BossId : string.Empty));
            BossDeathTimings.Mark("metaSave");
            BeginClearBeat(true, CreateEventArgs(CurrentWaveNumber, WaveEncounterLabelResolver.ResolveCurrentEncounterLabel(_stageData, _currentWaveIndex, _state, _bossRuntimeController), false));
            StateChanged?.Invoke();
            BossDeathTimings.Mark("stateChanged");
        }

        private void GrantBossDefeatRelic()
        {
            // Owner 2026-12-15: the run ends after this boss (last stage, guided run), so a relic has nothing left to do.
            if (ShouldEndRunOnCompletion())
            {
                return;
            }

            // RELIC_CHOICE (owner 2026-12-05): up to three relics to choose from. RelicChoicePresenter
            // opens them once the card is chosen, and TryLeaveReward holds the stage until one is taken.
            if (_cardService != null && _cardService.OfferBossRelics() > 0)
            {
                return;
            }

            // Endless Q22: when every relic is held, the boss pays Scrap and XP instead.
            if (_isEndless)
            {
                var scrap = EndlessRules.RelicFallbackScrapPerStage * Mathf.Max(1, StageIndex);
                scrap = _resourceWalletService != null ? _resourceWalletService.AddIncome(scrap) : scrap;
                MetaRewardLedger.GrantExperience(SaveManager, _metaProgressionDefinitionData, EndlessRules.RelicFallbackExperiencePerStage * Mathf.Max(1, StageIndex), MetaRewardLedger.RewardSource.Endless);
                Heartforge.UI.NotificationPresenter.Show(LocalizationService.Resolve(
                    "Every relic is yours - the boss pays " + scrap + " Scrap instead",
                    "Alle Relikte sind deine - der Boss zahlt stattdessen " + scrap + " Schrott"));
                return;
            }

            // Playtest 2026-09-28: "defeating a boss should give a relic, currently I don't get
            // any." A silent null here is indistinguishable from the feature not existing, and the
            // three ways it can happen are all configuration rather than logic: no CardService on
            // this object, an empty relic pool, or every relic already held / gated behind an
            // unmet unlock. Saying which one it was turns an invisible miss into a fixable report.
            Debug.LogWarning(_cardService == null
                ? "[Relic] Boss defeated but no CardService is attached to WaveManager - no relic granted."
                : "[Relic] Boss defeated but no relic was eligible: the pool is empty, every relic is already held, or all remaining ones are gated behind unmet unlocks.");
        }

        private void StartIntermission()
        {
            _state = WaveState.Intermission;
            _intermissionStartedFrame = Time.frameCount;
            _intermissionTimer = _stageData != null ? _stageData.IntermissionDurationSeconds : 20f;
            _requiresIntermissionShopAction = _shopService != null && _shopService.TryOpenForIntermission(_stageData, CurrentWaveNumber, _stageEndsAfterIntermission, _resumesShop);
            _resumesShop = false;

            // Playtest 2026-09-20: "intermission phase to build towers should be in each rotation
            // between enemy spawn after reward screen". The build gate used to be suppressed on
            // any wave the shop opened on, so the one rotation that offered the most to spend
            // resources on was also the only one that skipped building. The two are independent
            // now: the shop resolves first, then the build gate holds the intermission open, so
            // every rotation ends with a chance to place a tower.
            _requiresIntermissionTowerAction = _towerService != null && _towerService.HasAvailableIntermissionAction;
            MovePlayerToPostRewardPosition();

            // TOWERS_AND_MAP Q18: the gates the next wave opens glow through the whole intermission
            // (the HUD names them), so the build can answer the plan.
            if (ArenaLayoutRuntime.IsActive && CurrentWaveNumber < TotalWaveCount && ArenaArtPresenter != null)
            {
                ArenaArtPresenter.PulseSpawnGates(ArenaLayoutRuntime.OpenGates(CurrentWaveNumber + 1), _intermissionTimer + 30f);
            }
            WaveEvents.RaiseIntermissionStarted(CreateEventArgs(CurrentWaveNumber + 1, WaveEncounterLabelResolver.ResolveNextEncounterLabel(_stageData, _currentWaveIndex, TotalWaveCount), WaveEncounterLabelResolver.ResolveNextEncounterIsElite(_stageData, _currentWaveIndex, TotalWaveCount)));
            StateChanged?.Invoke();
        }

        private void UpdateIntermission(float deltaTime)
        {
            if (_resumesIntermission)
            {
                _resumesIntermission = false;
                StartIntermission();
                return;
            }

            if (_requiresIntermissionShopAction || _requiresIntermissionTowerAction)
            {
                StateChanged?.Invoke();
                return;
            }

            // Playtest 2026-09-22: "don't start the countdown when in the weapon upgrade menu".
            // Managing the loadout is part of the Intermission, not time taken from it.
            if (Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen)
            {
                StateChanged?.Invoke();
                return;
            }

            _intermissionTimer = Mathf.Max(0f, _intermissionTimer - deltaTime);

            if (_intermissionTimer <= 0f)
            {
                AdvanceEncounter();
            }

            StateChanged?.Invoke();
        }

        private void AdvanceEncounter()
        {
            if (_stageEndsAfterIntermission)
            {
                _stageEndsAfterIntermission = false;
                CompleteStage();
                return;
            }

            _currentWaveIndex += 1;

            if (_currentWaveIndex >= TotalWaveCount)
            {
                StartBossEncounter(0);
                return;
            }

            StartCurrentWave();
        }

        private void CompleteStage()
        {
            ArenaEventRuntime.EndWave();
            _state = WaveState.Completed;
            _completeStageAfterReward = false;

            var stageRewardData = _stageData != null ? _stageData.StageRewardData : null;

            if (_resourceWalletService != null && stageRewardData != null && stageRewardData.CompletionResourceBonus > 0)
            {
                _resourceWalletService.AddReward(stageRewardData.CompletionResourceBonus);
            }

            WaveEvents.RaiseStageCompleted(CreateEventArgs(CurrentWaveNumber, WaveEncounterLabelResolver.ResolveStageCompletionLabel(_stageData), false));
            StageEvents.RaiseStageCompleted(CreateStageEventArgs(WaveEncounterLabelResolver.ResolveStageCompletionLabel(_stageData)));
            StageEvents.RaiseStageTransitioned(CreateStageEventArgs(WaveEncounterLabelResolver.ResolveStageTransitionLabel(_stageData)));
            CombatProjectile.ReleaseMines(); // the old arena's mines do not wait in the next one (slice 18 C3)

            // The guided run ends here too, but it is not a cleared game (ending, unlocks, Endless).
            if (!_isEndless)
            {
                MetaRewardLedger.RecordStageCleared(SaveManager, _metaProgressionDefinitionData, ShouldEndRunOnCompletion() && !_isTutorialRun, CaptureLoadoutSlots());
            }

            if (ShouldEndRunOnCompletion())
            {
                RecordRunOutcomeStatistic(true);

                if (SaveManager != null)
                {
                    SaveManager.ClearRunSaveData();
                }

                StateChanged?.Invoke();
                return;
            }

            AdvanceToNextStage();
        }

        // The stage-asset lookup this comment used to say was missing now exists:
        // ResolveStageDataForSave() indexes StageProgressionData.Stages by the saved StageIndex, so
        // resuming mid-Stage-2+ loads the right StageData. What was actually broken until
        // 2026-09-28 was the *write* side - nothing checkpointed the save when a new stage began,
        // so the newest record on disk was still the previous stage's last wave.
        private void AdvanceToNextStage()
        {
            var nextStageData = StageTransitionCoordinator.ResolveNextStage(_stageData);

            if (nextStageData == null && _isEndless)
            {
                nextStageData = ResolveFirstStage();

                if (nextStageData != null)
                {
                    BeginNextEndlessRound();
                }
            }

            if (nextStageData == null)
            {
                StateChanged?.Invoke();
                return;
            }

            _stageData = nextStageData;
            _currentWaveIndex = 0;
            _stageEndsAfterIntermission = false;
            StageTransition.BeginStage(StageIndex);
            StageTransition.PayStageStartBonus(StageIndex);
            _remainingAliveEnemies = 0;
            _spawnGroups.Clear();
            _burstCount = 1;
            _upcomingBurstEnemies = 0;
            _intermissionTimer = 0f;
            _requiresIntermissionShopAction = false;
            _requiresIntermissionTowerAction = false;

            StageTransition.RebuildWorld(true);
            ApplyHeatCoreCap();
            StartCurrentWave();

            // After StartCurrentWave, which has pushed the new stage and wave into persistence.
            StageTransition.CheckpointStageEntry();
        }

        private StageData ResolveFirstStage()
        {
            var stages = _stageData != null && _stageData.ProgressionData != null ? _stageData.ProgressionData.Stages : null;
            return stages != null && stages.Length > 0 ? stages[0] : null;
        }

        // A new round: enemies grow (EndlessRules), the round is saved with the stage checkpoint,
        // and reaching one of EndlessRules.AchievementRounds earns its achievement (Q26).
        private void BeginNextEndlessRound()
        {
            _endlessRound += 1;
            EndlessRules.SetActiveRound(_endlessRound);
            SaveEndlessProgress();
            AwardEndlessAchievement();
            EndlessRoundStarted?.Invoke(_endlessRound);
#if UNITY_EDITOR
            Debug.Log("[Endless] round " + _endlessRound + " health x" + EndlessRules.CurrentHealthMultiplier.ToString("0.00")
                + " damage x" + EndlessRules.CurrentDamageMultiplier.ToString("0.00") + " enemies x" + EndlessRules.CurrentCountMultiplier.ToString("0.00")
                + " extra bursts " + EndlessRules.CurrentExtraBursts
                + " xp x" + EndlessRules.CurrentExperienceMultiplier.ToString("0.00") + " bosses " + _endlessBossesBeaten);
#endif
        }

        public event Action<int> EndlessRoundStarted;

        private void SaveEndlessProgress()
        {
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;

            if (runSaveData != null)
            {
                runSaveData.SetEndlessProgress(_endlessRound, _endlessBossesBeaten);
                SaveManager.SaveRunSaveData(runSaveData);
            }
        }

        // Local seats and the friends who are in the run: one still connected but back in the menu does not count.
        private static int PlayersInRun()
        {
            var players = Heartforge.Gameplay.Coop.CoopSession.PlayerCount;

            foreach (var avatar in Heartforge.Gameplay.Coop.Online.NetAvatar.All)
            {
                players += avatar != null && avatar != Heartforge.Gameplay.Coop.Online.NetAvatar.Local && avatar.InRun ? 1 : 0;
            }

            return players;
        }

        private void NotePlayers()
        {
            var players = PlayersInRun();

            if (players <= _mostPlayers)
            {
                return;
            }

            _mostPlayers = players;
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;

            if (runSaveData != null)
            {
                runSaveData.SetMostPlayers(players);
                SaveManager.SaveRunSaveData(runSaveData);
            }
        }

        private void AwardEndlessAchievement()
        {
            if (System.Array.IndexOf(EndlessRules.AchievementRounds, _endlessRound) < 0 || SaveManager == null || _metaProgressionDefinitionData == null)
            {
                return;
            }

            var save = SaveManager.LoadMetaProgressionSaveData(_metaProgressionDefinitionData.CreateDefaultSaveData());

            if (Heartforge.MetaProgression.AchievementLedger.Award(save, EndlessRules.AchievementId(_endlessRound)))
            {
                SaveManager.SaveMetaProgressionSaveData(save);
            }
        }

        private void OnConfirmPressed()
        {
            // The loadout panel owns Confirm while it is open, and the frame it opens or closes
            // in (single-frame event consumption).
            if (Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen || Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.LastToggleFrame == Time.frameCount)
            {
                return;
            }

            // A frozen game belongs to the screen that froze it. Confirm on the pause menu opens
            // "Leave the run?" since 2026-11-04 (it used to leave the scene), and the same press
            // ended the intermission underneath (autopilot pause probe, 2026-11-04).
            // Online the Player tab over a choice does not freeze (step 7), so it is asked directly too.
            if (GameplayTimeScaleGuard.IsHeld || WaveStatePresenter.HoldsScreen)
            {
                return;
            }

            // Playtest feedback (2026-09-17): "Intermission should be ended via btn press 'Enter'
            // even if nothing was built" - the mandatory build-a-tower gate (below,
            // _requiresIntermissionTowerAction) used to block Confirm entirely until the player
            // placed or upgraded something. Building a tower is now purely optional during
            // Intermission; only the Shop's own mandatory buy/skip gate still blocks Confirm.
            // Playtest 2026-09-20: "intermission phase to build towers should be in each rotation
            // between enemy spawn after reward screen." It already was, on paper - the state machine
            // really did enter Intermission every rotation. It just left again in the same frame, so
            // no human ever saw it.
            //
            // Confirming the card reward closes the reward screen, which synchronously raises
            // StateChanged -> OnRewardStateChanged -> StartIntermission. All of that runs inside the
            // ConfirmPressed invocation list, so by the time this handler is reached the state is
            // already Intermission and the very same press ended it. The existing
            // _intermissionGateResolvedFrame guard did not help: it covers a gate being cleared, not
            // the intermission being started.
            //
            // _intermissionStartedFrame closes that hole, mirroring the identical fix in
            // ShopService.OnConfirmPressed - the shop was being opened and consumed by a single
            // press for exactly the same reason.
            if (_state == WaveState.Intermission
                && !_requiresIntermissionShopAction
                && _intermissionGateResolvedFrame != Time.frameCount
                && _intermissionStartedFrame != Time.frameCount
                && (_cardRewardController == null || !_cardRewardController.IsOpen))
            {
                AdvanceEncounter();
            }
        }

        private void OnRewardStateChanged()
        {
            TryLeaveReward();
        }

        private void TryLeaveReward()
        {
            if (_state != WaveState.Reward || ClearBeatPlaying || _cardRewardController == null || _cardRewardController.IsOpen)
            {
                return;
            }

            if (!_completeStageAfterReward)
            {
                StartIntermission();
                return;
            }

            if (IsHoldingForLoadout || Heartforge.Story.StoryDirector.HoldsStage || (_cardService != null && _cardService.HasPendingRelicOffer)
                || Heartforge.Gameplay.Cards.CardService.AnyGuestRelicOfferPending)
            {
                return;
            }

            // Playtest 0.2.4: after the boss comes a build phase in its arena - towers, the shop, the
            // weapon menu - and the next stage then starts straight with wave 1. Not after the last
            // stage: the run ends there.
            if (!ShouldEndRunOnCompletion())
            {
                _completeStageAfterReward = false;
                _stageEndsAfterIntermission = true;
                StartIntermission();
                return;
            }

            CompleteStage();
        }

        // The intermission after a boss: when it ends, the stage completes (CompleteStage).
        private bool _stageEndsAfterIntermission;

        public bool IsBuildPhaseAfterBoss => _state == WaveState.Intermission && _stageEndsAfterIntermission;

        // Playtest 2026-11-17: a boss weapon taken with six full slots had no swap screen before the
        // next stage - the loadout panel opens only between waves, and none comes between a boss
        // reward and the next stage. The stage now waits here until the weapon is placed or declined
        // (WeaponLoadoutPanelPresenter opens for it). Not on the last stage: the run ends anyway.
        public bool IsHoldingForLoadout => _state == WaveState.Reward
            && !ClearBeatPlaying
            && _completeStageAfterReward
            && _cardRewardController != null
            && !_cardRewardController.IsOpen
            && !ShouldEndRunOnCompletion()
            && ResolveHistoryPlayer() != null
            && _historyPlayer.Loadout != null
            && _historyPlayer.Loadout.HasPendingWeapon;

        // After a boss: the card is chosen, the stage not yet complete - the relic, a weapon waiting for a
        // slot or the "boss defeated" line still holds it. Online, the other copies wait for this - not for the
        // beat before the card (T16), which every copy plays on its own.
        public bool IsFinishingStage => _state == WaveState.Reward
            && !ClearBeatPlaying
            && _completeStageAfterReward
            && _cardRewardController != null
            && !_cardRewardController.IsOpen;

        private PlayerCombatController ResolveHistoryPlayer()
        {
            if (_historyPlayer == null && _playerTarget != null)
            {
                _historyPlayer = _playerTarget.GetComponentInParent<PlayerCombatController>();
            }

            return _historyPlayer;
        }

        private void OnIntermissionBuildCommitted()
        {
            if (_state != WaveState.Intermission || !_requiresIntermissionTowerAction)
            {
                return;
            }

            // Placing/upgrading a tower only satisfies the mandatory build requirement - it must
            // not end the intermission by itself (playtest feedback: "intermission phase should end
            // on player input... currently it ends with placing a tower"). Clearing the flag lets
            // OnConfirmPressed's normal Intermission check succeed, the same way OnShopResolved
            // already does for the shop's mandatory-action gate, so the player explicitly confirms
            // when they're done instead of the phase ending the instant they build one tower.
            _requiresIntermissionTowerAction = false;
            _intermissionGateResolvedFrame = Time.frameCount;
            StateChanged?.Invoke();
        }

        private void OnShopResolved()
        {
            if (_state != WaveState.Intermission || !_requiresIntermissionShopAction)
            {
                return;
            }

            _requiresIntermissionShopAction = false;
            _requiresIntermissionTowerAction = _towerService != null && _towerService.HasAvailableIntermissionAction;
            _intermissionGateResolvedFrame = Time.frameCount;
            StateChanged?.Invoke();
        }

        // No ApplyPersistenceContext here, unlike the phase change: a windup is not a state
        // transition worth writing to the save file every couple of seconds.
        private void OnBossHeavyAttackStarted(int phaseIndex)
        {
            BossEvents.RaiseBossHeavyAttack(CreateBossEventArgs());
        }

        private void OnBossPhaseChanged(int phaseIndex)
        {
            ApplyPersistenceContext();
            var phaseArgs = CreateBossEventArgs();
            BossEvents.RaiseBossPhaseChanged(phaseArgs);

            // A follower has no boss controller and never raises this; it only draws the effect (TRANSITION_VFX).
            if (Heartforge.Gameplay.Coop.Online.NetSession.IsHost && Heartforge.Gameplay.Coop.Online.NetAvatar.Local != null)
            {
                Heartforge.Gameplay.Coop.Online.NetAvatar.Local.BossPhaseChangedRpc(phaseArgs.Position);
            }

            StateChanged?.Invoke();
        }

        private void OnCombatantDied(DeathEventArgs eventArgs)
        {
            if (eventArgs.Victim == null)
            {
                return;
            }

            var victimIsPlayer = eventArgs.Victim.GetComponent<PlayerCombatController>() != null;

            // Co-op (build step 2): a player who falls is down, not out, while a teammate stands - online
            // too, where the teammate is on another PC (a friend's death ended their run until 2026-11-24).
            if (victimIsPlayer && (Heartforge.Gameplay.Coop.CoopSession.IsActive || Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
                && Heartforge.Gameplay.Coop.CoopPlayers.AnyAlive)
            {
                return;
            }

            if ((_playerTarget != null && eventArgs.Victim == _playerTarget.gameObject)
                || (victimIsPlayer && Heartforge.Gameplay.Coop.CoopSession.IsActive)
                || (_coreTarget != null && eventArgs.Victim == _coreTarget.gameObject))
            {
                // Playtest feedback (2026-09-17): "Run Failed should contain 'player Died' or 'core
                // destroyed'" - the generic message didn't say which. Captured here since this is
                // the one place that already distinguishes the two victims.
                _wasCoreDestroyedOnFailure = _coreTarget != null && eventArgs.Victim == _coreTarget.gameObject;
                _arenaObjectiveService.EndWave();
                ArenaEventRuntime.EndWave();
                _state = WaveState.Failed;
                BossEncounterState.SetActive(false); // a lost run stops boss reinforcements (BOSS_HELPERS)
                CombatProjectile.ReleaseMines(); // and its mines leave the floor (slice 18 C3)
                ApplyDeathMalus();
                RecordRunOutcomeStatistic(false);
                StateChanged?.Invoke();
                return;
            }

            if (_state == WaveState.BossCombat)
            {
                var boss = eventArgs.Victim.GetComponent<BossRuntimeController>();

                if (boss != null)
                {
                    CompleteBossEncounter();
                    return;
                }

                var helperEnemy = eventArgs.Victim.GetComponent<EnemyRuntimeController>();

                if (helperEnemy != null)
                {
                    SpawnResourcePickup(ResolveKillScrap(helperEnemy), eventArgs.Victim.transform.position);
                    RecordEnemyKillStatistic(eventArgs.DamageContext, helperEnemy);
                    GrantEliteKillReward(helperEnemy);

                    if (helperEnemy.IsRangedPressureRole)
                    {
                        _cardService?.NotifyRangedEnemyKilled();
                    }

                    QueueSplitChildren(helperEnemy);
                    StateChanged?.Invoke();
                }

                return;
            }

            if (_state != WaveState.Combat)
            {
                return;
            }

            var enemy = eventArgs.Victim.GetComponent<EnemyRuntimeController>();

            if (enemy == null)
            {
                return;
            }

            SpawnResourcePickup(ResolveKillScrap(enemy), eventArgs.Victim.transform.position);
            RecordEnemyKillStatistic(eventArgs.DamageContext, enemy);
            GrantEliteKillReward(enemy);

            if (enemy.IsRangedPressureRole)
            {
                _cardService?.NotifyRangedEnemyKilled();
            }

            QueueSplitChildren(enemy);
            _remainingAliveEnemies = Mathf.Max(0, _remainingAliveEnemies - 1);

            if (!HasPendingSpawns() && _remainingAliveEnemies <= 0 && !ArenaEventRuntime.DebugHoldsWave)
            {
                CompleteCurrentWave();
            }

            StateChanged?.Invoke();
        }

#if UNITY_EDITOR
        // Open Topics 4, owner decision (a): the autopilot's bossN variant goes straight into the
        // stage's boss fight, so boss phases are reached in seconds instead of after six waves.
        // Only from Combat, so it cannot cut into a reward, shop or intermission.
        public bool DebugSkipToBoss()
        {
            if (_state != WaveState.Combat)
            {
                return false;
            }

            DespawnRemainingEnemies();
            StartBossEncounter(0);
            return true;
        }

        public BossRuntimeController DebugBoss => _bossRuntimeController;
#endif

        // Kills rather than merely despawns, so every enemy still pays its reward and its kill
        // statistic - a player who cleared the wave down to two adds should not lose that Scrap
        // because the boss happened to die first.
        private void DespawnRemainingEnemies()
        {
            var enemies = FindObjectsByType<EnemyRuntimeController>(FindObjectsSortMode.None);

            for (var index = 0; index < enemies.Length; index++)
            {
                var enemy = enemies[index];

                if (enemy == null || !enemy.isActiveAndEnabled || !enemy.IsAlive)
                {
                    continue;
                }

                SpawnResourcePickup(enemy.ResourceRewardAmount, enemy.transform.position);

                // No weapon landed these; they fell with the boss, so no kill quest advances.
                RecordEnemyKillStatistic(default);
                enemy.gameObject.SetActive(false);
            }

            _remainingAliveEnemies = 0;
            _pendingSplits.Clear();
            _spawnGroups.Clear();
            _burstCount = 1;
            _upcomingBurstEnemies = 0;
        }

        private bool HasPendingSpawns()
        {
            // A wave shot empty during the warning before its next burst is not over.
            if (_burstIndex < _burstCount - 1)
            {
                return true;
            }

            for (var index = 0; index < _spawnGroups.Count; index++)
            {
                if (_spawnGroups[index].HasRemaining)
                {
                    return true;
                }
            }

            return false;
        }

        internal void SpawnResourcePickup(int amount, Vector2 position)
        {
            if (amount <= 0 || _resourceWalletService == null)
            {
                return;
            }

            if (_resourcePickupPool == null)
            {
                _resourcePickupPool = new ResourcePickupPool(_enemyParent);
            }

            var pickup = _resourcePickupPool.Get();
            pickup.Initialize(amount, position, _playerTarget, _resourceWalletService);

            if (Heartforge.Gameplay.Coop.Online.NetSession.IsHost && Heartforge.Gameplay.Coop.Online.NetAvatar.Local != null)
            {
                Heartforge.Gameplay.Coop.Online.NetAvatar.Local.DrawPickupRpc(amount, position);
            }
        }

        // COOP_ONLINE step 4: a pickup of the host's run, drawn on this client. It flies to the nearest
        // player as the host's does; the host pays whoever reached it there (NetAvatar.GrantScrapRpc).
        public void SpawnDrawnPickup(int amount, Vector2 position)
        {
            _resourcePickupPool ??= new ResourcePickupPool(_enemyParent);
            _resourcePickupPool.Get().Initialize(amount, position, _playerTarget, null);
        }

        private void RecordEnemyKillStatistic(DamageContext killingBlow, EnemyRuntimeController enemy = null)
        {
            // Endless counts no kills for the main game (Q25); the run's own count still goes up.
            if (!_isEndless)
            {
                WaveStatisticsRecorder.RecordEnemyKill(SaveManager);
            }

            _runEnemiesKilled += 1;

            // The weapon-kill quests count only what a player weapon finished, the tower-kill quests
            // only what a tower finished; the Core counts for neither.
            var weaponId = killingBlow.SourceType == DamageSourceType.Player ? killingBlow.SourceId : null;
            var towerId = killingBlow.SourceType == DamageSourceType.Tower ? killingBlow.SourceId : null;

            // TOWERS_AND_MAP Q52, the Magnet crane: kills of the tower beside it pay a Scrap.
            if (killingBlow.SourceType == DamageSourceType.Tower && _resourceWalletService != null)
            {
                var craneScrap = StageFeatureRuntime.ScrapPerKill(killingBlow.SourceSlot);

                if (craneScrap > 0)
                {
                    StageFeatureRuntime.DebugCraneScrap += _resourceWalletService.AddIncome(craneScrap);
                }
            }
            var enemyId = enemy != null && enemy.Data != null ? enemy.Data.EnemyId : null;
            var eliteKey = enemy != null && enemy.EliteModifier != null ? QuestLedger.EliteAffixKey(enemy.EliteModifier) : null;

            // Online (0.2.7): a friend's shot finished it - the weapon quest counts on the friend's PC.
            if (killingBlow.RemoteOwner != 0)
            {
                Heartforge.Gameplay.Coop.Online.NetAvatar.CreditKill(killingBlow.RemoteOwner - 1, weaponId, enemyId, eliteKey);
                weaponId = null;
            }

            MetaRewardLedger.RecordEnemyKill(SaveManager, _metaProgressionDefinitionData, weaponId, towerId, enemyId, eliteKey);
        }

        // A toast, never an overlay: levelling up mid-combat must not touch Time.timeScale
        // (levelling L4, and Vision section 19's readability boundary).
        private void OnLevelGained(int newLevel, int skillPoints)
        {
            Heartforge.UI.NotificationPresenter.Show(LocalizationService.Resolve(
                "Level " + newLevel + " - +" + skillPoints + " Skill Points",
                "Level " + newLevel + " - +" + skillPoints + " Skillpunkte")
                + (newLevel >= MetaProgressionSaveData.MaxLevel
                    ? LocalizationService.Resolve(" - level cap reached, Ascension unlocked", " - Höchststufe erreicht, Aufstieg freigeschaltet")
                    : string.Empty));
        }

        private void OnCardCollectedFirstTime(string cardId)
        {
            if (SaveManager == null || _metaProgressionDefinitionData == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData();

            if (runSaveData != null && runSaveData.IsTutorialRun)
            {
                return;
            }

            var saveData = SaveManager.LoadMetaProgressionSaveData(_metaProgressionDefinitionData.CreateDefaultSaveData());
            QuestLedger.EvaluateCardCollection(saveData, _metaProgressionDefinitionData, SaveManager);
            SaveManager.SaveMetaProgressionSaveData(saveData);
        }

        private void OnParagonLevelGained(int paragonLevel)
        {
            Heartforge.UI.NotificationPresenter.Show(LocalizationService.Resolve(
                "Temper " + paragonLevel + " - +1 Ascension Point",
                "Härtung " + paragonLevel + " - +1 Aufstiegspunkt")
                + (paragonLevel % MetaProgressionSaveData.MilestoneLevelInterval == 0
                    ? LocalizationService.Resolve(" - a Keystone is ready", " - ein Schlüsselstein ist bereit")
                    : string.Empty));
        }

        // D1: before the history and the co-op guests' pay, which read the run's XP. Heat is 0 in Endless and the
        // guided run, so neither pays one.
        private void ApplyDeathMalus()
        {
            if (_hostEndedRun)
            {
                return;
            }

            var taken = MetaRewardLedger.ApplyDeathMalus(SaveManager, _metaProgressionDefinitionData, HeatRules.ActiveLevel);

            if (taken > 0)
            {
                Debug.Log("[Heat] death penalty -" + taken + " XP on Heat " + HeatRules.ActiveLevel);
            }
        }

        private void RecordRunOutcomeStatistic(bool completed)
        {
            // A finished guided run is no won run in the statistics (it never was before it ended
            // after Stage 1); a lost one still counts as before.
            if (!(completed && _isTutorialRun) && !_isEndless)
            {
                WaveStatisticsRecorder.RecordRunOutcome(SaveManager, StageIndex, completed);
            }

            if (_isEndless)
            {
                BankEndlessScrap();
            }

            RecordRunHistory(completed);
        }

        // ENDLESS_SCRAP E4: the Scrap left when an Endless run ends becomes XP, 4 to 1 - before the
        // summary is built, so its XP bar includes it.
        private void BankEndlessScrap()
        {
            var scrap = _resourceWalletService != null ? _resourceWalletService.CurrentAmount : 0;
            var experience = EndlessMarket.BankedExperience(scrap);
            EndlessMarket.LastBankedExperience = experience;

            if (experience > 0)
            {
                MetaRewardLedger.GrantExperience(SaveManager, _metaProgressionDefinitionData, experience, MetaRewardLedger.RewardSource.Endless, false);
            }
#if UNITY_EDITOR
            Debug.Log("[Endless] banked " + scrap + " Scrap as " + experience + " XP");
#endif
        }

        // Both run-end paths already funnel through RecordRunOutcomeStatistic, so the history write
        // sits here rather than being repeated in the victory and death branches - the same
        // single-chokepoint shape MetaRewardLedger uses, for the same reason.
        private void RecordRunHistory(bool completed)
        {
            _runTimer?.StopRun();

            // A key, resolved when shown (RunHistoryEntry.DescribeEndedBy).
            var endedBy = completed ? "completed"
                : _endedVoluntarily ? "abandoned"
                : _wasCoreDestroyedOnFailure ? "core"
                : Heartforge.Gameplay.Coop.CoopSession.IsActive ? "team"
                : "player";

            _historyCardIds.Clear();
            _historyRelicIds.Clear();

            if (_cardService != null)
            {
                var cards = _cardService.SelectedCards;

                for (var index = 0; cards != null && index < cards.Count; index++)
                {
                    if (cards[index] != null)
                    {
                        _historyCardIds.Add(cards[index].CardId);
                    }
                }

                var relics = _cardService.SelectedRelics;

                for (var index = 0; relics != null && index < relics.Count; index++)
                {
                    if (relics[index] != null)
                    {
                        _historyRelicIds.Add(relics[index].RelicId);
                    }
                }
            }

            MetaRewardLedger.PayCoopGuests(_metaProgressionDefinitionData);
            RunHistoryRecorder.RecordRunEnded(
                SaveManager,
                _metaProgressionDefinitionData,
                completed ? RunOutcome.Completed : RunOutcome.Died,
                StageIndex,
                CurrentWaveNumber,
                endedBy,
                _runTimer != null ? _runTimer.ElapsedActiveSeconds : 0f,
                _runTimer != null ? _runTimer.ElapsedRealSeconds : 0f,
                _runTimer != null ? _runTimer.StartedUtc : System.DateTime.UtcNow,
                _runEnemiesKilled,
                _resourceWalletService != null ? _resourceWalletService.EarnedThisRun : 0,
                _historyCardIds,
                _historyRelicIds,
                CaptureRunBuild(),
                Mathf.Max(_mostPlayers, PlayersInRun()),
                _endlessRound,
                _endlessBossesBeaten);
        }

        private readonly List<string> _historyWeaponIds = new List<string>();
        private readonly List<int> _historyWeaponTiers = new List<int>();
        private PlayerCombatController _historyPlayer;

        // Every slot's weapon id, empty ones included, for the "clear the game carrying six" quests.
        private readonly List<string> _slotWeaponIds = new List<string>();

        private IReadOnlyList<string> CaptureLoadoutSlots()
        {
            _slotWeaponIds.Clear();
            var loadout = ResolveHistoryPlayer() != null ? _historyPlayer.Loadout : null;

            for (var index = 0; loadout != null && index < Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);
                _slotWeaponIds.Add(slot != null && !slot.IsEmpty ? slot.Weapon.WeaponId : string.Empty);
            }

            return _slotWeaponIds;
        }

        // The loadout and towers as they are at the moment the run ends, from the live objects.
        private RunHistoryRecorder.RunBuild CaptureRunBuild()
        {
            _historyWeaponIds.Clear();
            _historyWeaponTiers.Clear();

            if (_historyPlayer == null && _playerTarget != null)
            {
                _historyPlayer = _playerTarget.GetComponentInParent<PlayerCombatController>();
            }

            var loadout = _historyPlayer != null ? _historyPlayer.Loadout : null;

            for (var index = 0; loadout != null && index < Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);

                if (slot != null && !slot.IsEmpty)
                {
                    _historyWeaponIds.Add(slot.Weapon.WeaponId);
                    _historyWeaponTiers.Add(slot.Tier);
                }
            }

            return new RunHistoryRecorder.RunBuild(
                _isTutorialRun,
                _historyWeaponIds,
                _historyWeaponTiers,
                _towerService != null ? _towerService.BuiltTowerIds : null,
                _towerService != null ? _towerService.BuiltTowerUpgradeLevels : null);
        }

        private readonly List<string> _historyCardIds = new List<string>();
        private readonly List<string> _historyRelicIds = new List<string>();

        // Salvage Instinct: elites drop (1 + value) times their Scrap.
        private static int ResolveKillScrap(EnemyRuntimeController enemy)
        {
            // Salvager (CHARACTER_CLASSES_2026-09-30): every kill drops half as much again.
            var amount = Mathf.RoundToInt(enemy.ResourceRewardAmount * CharacterEffects.ScrapDropMultiplier);

            if (!enemy.IsElite)
            {
                return amount;
            }

            var bonus = RunProgressionSnapshot.Current.Skills[SkillEffectTarget.EliteScrapMultiplier];
            return bonus > 0f ? Mathf.RoundToInt(amount * (1f + bonus)) : amount;
        }

        // Playtest 2026-11-17 (Q30): a fresh profile started with 0 Scrap and had 5-8 after wave 1,
        // short of the cheapest tower (14) at the first build gate. With 10 it can build one.
        private const int BaseStartingScrap = 10;

        // Once per run: Starting Scrap and starting relics from the skill tree. Remembered in the
        // run save so a resumed run is not paid twice; a tutorial run gets nothing.
        private void ApplyRunStartBonuses(RunSaveData runSaveData)
        {
            if (runSaveData == null || runSaveData.RunStartBonusesApplied || runSaveData.IsTutorialRun || SaveManager == null)
            {
                return;
            }

            var skills = RunProgressionSnapshot.Current.Skills;
            var character = RunProgressionSnapshot.Current.Character;
            var startingScrap = BaseStartingScrap + Mathf.RoundToInt(skills[SkillEffectTarget.StartingScrap]) + (character != null ? character.StartingScrapBonus : 0);

            // Engineer kit: one tower already standing in the slot nearest the Core.
            if (character != null && !string.IsNullOrEmpty(character.StartingTowerId) && _towerService != null && _coreTarget != null)
            {
                _towerService.TryPlaceKitTower(character.StartingTowerId, _coreTarget.position);
            }

            if (startingScrap > 0 && _resourceWalletService != null)
            {
                _resourceWalletService.AddFlat(startingScrap);
            }

            var relics = Mathf.RoundToInt(skills[SkillEffectTarget.StartingRelic]);

            for (var index = 0; index < relics; index++)
            {
                _cardService?.TryGrantRandomRelic();
            }

            // Re-read: the grants above write their own changes into the run save.
            var latest = SaveManager.LoadRunSaveData() ?? runSaveData;
            latest.MarkRunStartBonusesApplied();
            SaveManager.SaveRunSaveData(latest);

            if (startingScrap > 0 || relics > 0)
            {
                Debug.Log("[Progression] Run start bonuses: +" + startingScrap + " Scrap, " + relics + " relic(s).");
            }
        }

        private void GrantEliteKillReward(EnemyRuntimeController enemy)
        {
            if (enemy != null && enemy.IsElite)
            {
                AnnounceMetaReward(MetaRewardLedger.GrantEliteKill(SaveManager, _metaProgressionDefinitionData));
            }
        }

        private static void AnnounceMetaReward(MetaRewardGrant grant)
        {
            if (grant.IsEmpty)
            {
                return;
            }

            var parts = string.Empty;

            if (grant.SkillPoints > 0)
            {
                parts += "+" + grant.SkillPoints + LocalizationService.Resolve(" Skill Points", " Fertigkeitspunkte");
            }

            if (grant.Alloy > 0)
            {
                parts += (parts.Length > 0 ? "  ·  " : string.Empty) + "+" + grant.Alloy + LocalizationService.Resolve(" Alloy", " Legierung");
            }

            if (grant.IsFirstKill)
            {
                parts += LocalizationService.Resolve("  (first kill)", "  (Erstbesiegung)");
            }

            NotificationPresenter.Show(parts);
        }

        private void EnsureCoreTarget()
        {
            if (_coreTarget == null)
            {
                var coreGameObject = new GameObject(CombatHitReceiver.CoreAnchorObjectName);
                coreGameObject.transform.position = Vector3.zero;
                _coreTarget = coreGameObject.transform;
            }

            var coreHitReceiver = _coreTarget.GetComponent<CombatHitReceiver>();

            if (coreHitReceiver == null)
            {
                coreHitReceiver = _coreTarget.gameObject.AddComponent<CombatHitReceiver>();
            }

            coreHitReceiver.InitializeRuntime(_coreTargetData, _coreHitReactionData, null, 1f, true, Color.white, true);
            coreHitReceiver.SetIncomingDamageMultiplierSource(_cardService);

            if (_runPersistenceController != null)
            {
                _runPersistenceController.SetCoreHitReceiver(coreHitReceiver);
            }

            var coreGuardController = GetComponent<CoreGuardController>();

            if (coreGuardController == null)
            {
                coreGuardController = gameObject.AddComponent<CoreGuardController>();
            }

            coreGuardController.Configure(_playerTarget, coreHitReceiver, InputReader);

            var coreController = _coreTarget.GetComponent<CoreController>();

            if (coreController == null)
            {
                coreController = _coreTarget.gameObject.AddComponent<CoreController>();
            }

            coreController.Configure(_coreData, coreHitReceiver);
        }

        private void RestoreCoreHealthFromSave(RunSaveData runSaveData)
        {
            if (_coreTarget == null)
            {
                return;
            }

            var coreHitReceiver = _coreTarget.GetComponent<CombatHitReceiver>();

            if (coreHitReceiver == null)
            {
                return;
            }

            if (runSaveData != null && runSaveData.HasActiveRun)
            {
                coreHitReceiver.RestoreHealthNormalized(runSaveData.CoreHealthNormalized);
                return;
            }

            coreHitReceiver.RestoreHealthNormalized(HeatRules.CoreStageStartCap);
        }

        // ---- Heat (HEAT_LEVELS_2026-11-22) -----------------------------------------------------------

        private bool _heatEliteWave;
        private bool _heatEliteSpawned;

        // Heat 3: a stage begins with the Core at no more than 85 %.
        private void ApplyHeatCoreCap()
        {
            var cap = HeatRules.CoreStageStartCap;
            var core = _coreTarget != null ? _coreTarget.GetComponent<CombatHitReceiver>() : null;

            if (cap < 1f && core != null && core.CurrentHealthNormalized > cap)
            {
                core.RestoreHealthNormalized(cap);
            }
        }

        // Heat 1: the stage's first wave without an elite becomes an elite wave - wave 2 at the
        // earliest, so the opening wave stays a warm-up.
        // ARENA_EVENTS: no event in the wave Heat makes elite (-1 without that Heat rule).
        internal int HeatEliteWaveIndex => HeatRules.AddsEliteWave ? ResolveHeatEliteWaveIndex() : -1;

        private int ResolveHeatEliteWaveIndex()
        {
            var waves = _stageData != null ? _stageData.Waves : null;

            for (var index = 1; waves != null && index < waves.Length; index++)
            {
                if (!HasEliteGroup(waves[index]))
                {
                    return index;
                }
            }

            return -1;
        }

        private static bool HasEliteGroup(WaveData wave)
        {
            for (var index = 0; wave != null && wave.SpawnGroups != null && index < wave.SpawnGroups.Length; index++)
            {
                if (wave.SpawnGroups[index] != null && wave.SpawnGroups[index].EliteModifierData != null)
                {
                    return true;
                }
            }

            return false;
        }

        // The Heat elite: the first enemy of the wave's last burst wears the stage's elite modifier.
        private EnemyEliteModifierData ResolveEliteFor(SpawnGroupRuntime spawnGroup)
        {
            if (spawnGroup.EliteModifierData != null || !_heatEliteWave || _heatEliteSpawned || _burstIndex < _burstCount - 1)
            {
                return spawnGroup.EliteModifierData;
            }

            var waves = _stageData != null ? _stageData.Waves : null;

            for (var waveIndex = 0; waves != null && waveIndex < waves.Length; waveIndex++)
            {
                var groups = waves[waveIndex] != null ? waves[waveIndex].SpawnGroups : null;

                for (var index = 0; groups != null && index < groups.Length; index++)
                {
                    if (groups[index] != null && groups[index].EliteModifierData != null)
                    {
                        _heatEliteSpawned = true;
                        return groups[index].EliteModifierData;
                    }
                }
            }

            return null;
        }

        private void EnsureEnemyParent()
        {
            if (_enemyParent != null)
            {
                return;
            }

            var enemyParentObject = new GameObject("EnemyRuntimeRoot");
            enemyParentObject.transform.SetParent(transform, false);
            _enemyParent = enemyParentObject.transform;
        }

        private void EnsurePlayerStagePosition()
        {
            if (_playerTarget == null || _stageData == null)
            {
                return;
            }

            ArenaLayoutRuntime.EnsureFor(_stageData);
            _playerTarget.position = ArenaLayoutRuntime.IsActive ? (Vector3)ArenaLayoutRuntime.PlayerSpot() : (Vector3)_stageData.PlayerStartPosition;
        }

        private void MovePlayerToPostRewardPosition()
        {
            if (_playerTarget == null || _stageData == null)
            {
                return;
            }

            _playerTarget.position = ArenaLayoutRuntime.IsActive ? (Vector3)ArenaLayoutRuntime.PlayerSpot() : (Vector3)_stageData.PostRewardPlayerPosition;
        }

        private void ApplyPersistenceContext()
        {
            if (_runPersistenceController == null)
            {
                return;
            }

            var waveNumber = _state == WaveState.BossCombat ? TotalWaveCount + 1 : CurrentWaveNumber;
            var bossPhaseIndex = _bossRuntimeController != null ? _bossRuntimeController.CurrentPhaseIndex : 0;
            _runPersistenceController.ApplyWaveContext(StageIndex, waveNumber, _state == WaveState.BossCombat, bossPhaseIndex);

            // Pushed alongside the wave context so every checkpoint that writes the run also
            // carries its clocks; without this a resumed run restarts from zero.
            if (_runTimer != null)
            {
                _runPersistenceController.ApplyRunClocks(
                    _runTimer.ElapsedActiveSeconds, _runTimer.ElapsedRealSeconds, _runTimer.StartedUtc.Ticks);
            }
        }

        private void RaiseStageStartedIfNeeded(string detailLabel)
        {
            if (_hasRaisedStageStarted)
            {
                return;
            }

            _hasRaisedStageStarted = true;
            StageEvents.RaiseStageStarted(CreateStageEventArgs(detailLabel));
        }

        // Playtest 2026-11-17: the guided run ends after its first boss instead of going on to Stage 2.
        private bool ShouldEndRunOnCompletion()
        {
            if (_isTutorialRun)
            {
                return true;
            }

            // Endless never ends at a stage: after Stage 5 the next round starts at Stage 1.
            return !_isEndless && (_stageData == null || _stageData.IsFinalStage);
        }

        private WaveProgressEventArgs CreateEventArgs(int waveNumber, string label, bool isEliteEncounter)
        {
            return new WaveProgressEventArgs(StageIndex, waveNumber, label, isEliteEncounter);
        }

        private StageEventArgs CreateStageEventArgs(string detailLabel)
        {
            return new StageEventArgs(
                StageIndex,
                StageId,
                StageLabel,
                detailLabel,
                ShouldEndRunOnCompletion());
        }

        // ---- COOP_ONLINE step 3 ---------------------------------------------------------------------
        // The host publishes its run on its avatar every frame; a client's copy takes the same steps
        // when the host does: a wave starts, the boss arrives, the wave or boss ends (the client then
        // picks its own card), the Core falls. It never spawns enemies of its own - the host's come as
        // proxies - and its Core shows the host's. Scrap is each player's own (owner, 2026-11-24): kill
        // Scrap goes to whoever picks it up. The next stage follows from the client's own boss reward,
        // as on the host.
        private void PublishToFollowers()
        {
            var avatar = Heartforge.Gameplay.Coop.Online.NetAvatar.Local;

            if (avatar == null || !Heartforge.Gameplay.Coop.Online.NetSession.IsHost)
            {
                return;
            }

            StampNetRunSeed();

            var core = _coreTarget != null ? _coreTarget.GetComponent<CombatHitReceiver>() : null;
            avatar.SetRunState((int)_state, StageIndex, CurrentWaveNumber, core != null ? core.CurrentHealthNormalized : 1f, _endlessRound,
                ArenaEventRuntime.Announced != null ? CurrentWaveNumber : 0, _gateCue);
            avatar.SetCache(_arenaObjectiveService.Published);
        }

        private void FollowHost()
        {
            var host = Heartforge.Gameplay.Coop.Online.NetAvatar.Host;

            if (host == null || host.RunState < 0 || !host.InRun)
            {
                return;
            }

            StampNetRunSeed();
            MirrorHost(host);

            // This copy stands still under the pause menu: a step that starts the boss's arrival now would lock the
            // input this player has to confirm with (someone who rejoins during the pause).
            if (WaveStatePresenter.OnlinePauseShown)
            {
                return;
            }

            // Before the steps below, so a claim in the wave's last moment is paid before this copy ends the wave.
            var sameWave = _state == WaveState.Combat && host.RunStage == StageIndex && host.RunRound == _endlessRound && host.RunWave == CurrentWaveNumber;
            _arenaObjectiveService.FollowHost(_arenaObjectiveData, _enemyParent, sameWave ? host.Cache : default);

            if (sameWave && host.RunGateCue != _gateCue)
            {
                _gateCue = host.RunGateCue;

                if (_gateCue > 0 && RollsGates)
                {
                    ShowGateCue(_gateCue);
                }
            }

            // A player who rejoined (step 8), or a copy left behind, catches up with the host's stage one
            // stage at a time: a boss the host has moved past is beaten here too. In Endless the round
            // counts first (the stage index repeats every round); the last stage's advance starts the next.
            var behind = host.RunRound > _endlessRound || (host.RunRound == _endlessRound && host.RunStage > StageIndex);

            if (behind)
            {
                if (_state == WaveState.BossCombat)
                {
                    CompleteBossEncounter();
                }
                else if (_state == WaveState.Intermission && _stageEndsAfterIntermission)
                {
                    _stageEndsAfterIntermission = false;
                    CompleteStage();
                }
                else if (_state == WaveState.Intermission || _state == WaveState.Combat)
                {
                    Debug.Log("[Net] catching up with the host's stage " + host.RunStage + " from " + StageIndex);
                    AdvanceToNextStage();
                }

                return;
            }

            if (host.RunStage != StageIndex || host.RunRound != _endlessRound)
            {
                return;
            }

            switch ((WaveState)host.RunState)
            {
                case WaveState.Combat:
                    if (_state == WaveState.Intermission || (_state == WaveState.Combat && CurrentWaveNumber != host.RunWave))
                    {
                        _currentWaveIndex = Mathf.Max(0, host.RunWave - 1);
                        StartCurrentWave();
                    }

                    break;
                case WaveState.BossCombat:
                    if (_state == WaveState.Intermission || _state == WaveState.Combat)
                    {
                        StartBossEncounter(0);
                    }

                    break;
                case WaveState.Reward:
                case WaveState.Intermission:
                case WaveState.Completed:
                    if (_state == WaveState.Combat)
                    {
                        CompleteCurrentWave();
                    }
                    else if (_state == WaveState.BossCombat)
                    {
                        CompleteBossEncounter();
                    }

                    break;
            }
        }

        // The save of an online run carries its seed, so a player who drops can rejoin from it (step 8).
        private bool _netRunSeedStamped;

        private void StampNetRunSeed()
        {
            var seed = ArenaLayoutRuntime.SharedSeed;

            if (_netRunSeedStamped || seed == 0 || SaveManager == null)
            {
                return;
            }

            _netRunSeedStamped = true;
            var run = SaveManager.LoadRunSaveData();

            if (run != null && run.NetRunSeed != seed)
            {
                run.SetNetRunSeed(seed);
                SaveManager.SaveRunSaveData(run);
            }
        }

        // The host's Core on this copy; the host's Core falling ends this run too.
        private void MirrorHost(Heartforge.Gameplay.Coop.Online.NetAvatar host)
        {
            var core = _coreTarget != null ? _coreTarget.GetComponent<CombatHitReceiver>() : null;

            if (core != null && core.IsAlive)
            {
                if (host.CoreHealth <= 0f || (WaveState)host.RunState == WaveState.Failed)
                {
                    _hostEndedRun = host.CoreHealth > 0f;
                    // Core, not Enemy: the host may end its run between fights, where enemy hits are ignored (R1.5).
                    core.ReceiveHit(null, new DamageContext(DamageSourceType.Core, DamageKind.Direct, float.MaxValue / 4f, _coreTarget.position, Vector2.zero, null));
                }
                else if (Mathf.Abs(core.CurrentHealthNormalized - host.CoreHealth) > 0.001f)
                {
                    core.RestoreHealthNormalized(host.CoreHealth);
                }
            }
        }

        private BossEventArgs CreateBossEventArgs()
        {
            var bossData = _stageData != null ? _stageData.BossData : null;
            var bossId = bossData != null ? bossData.BossId : string.Empty;
            var bossName = BossLabel;
            if (string.IsNullOrEmpty(bossName) && bossData != null)
            {
                bossName = bossData.DisplayName;
            }

            var phaseIndex = _bossRuntimeController != null ? _bossRuntimeController.CurrentPhaseIndex : 0;
            var phaseLabel = BossPhaseLabel;
            var healthNormalized = BossHealthNormalized;

            return new BossEventArgs(
                StageIndex,
                TotalWaveCount + 1,
                bossId,
                bossName,
                phaseIndex,
                phaseLabel,
                healthNormalized,
                _bossRuntimeController != null ? (Vector2)_bossRuntimeController.transform.position : Heartforge.Gameplay.Coop.Online.NetEnemy.LastBossPosition
            );
        }

        private sealed class SpawnGroupRuntime
        {
            private int _remainingCount;
            private float _timer;

            private readonly WaveModifierData _modifierData;

            public SpawnGroupRuntime(SpawnGroupData spawnGroupData, WaveModifierData modifierData, float countVariance)
            {
                Source = spawnGroupData;
                _modifierData = modifierData;
                _remainingCount = ResolveStartingCount(spawnGroupData, countVariance);
                _timer = spawnGroupData != null ? spawnGroupData.InitialDelaySeconds * ResolveInitialDelayMultiplier(modifierData) : 0f;
            }

            // Varies the authored count symmetrically, so the expected total for a wave is exactly
            // what the data authored - this changes the shape of an encounter, not its difficulty
            // budget. A group that authored any enemies at all always spawns at least one, so
            // variance can never delete a threat type the wave was designed around.
            private static int ResolveStartingCount(SpawnGroupData spawnGroupData, float countVariance)
            {
                var authoredCount = spawnGroupData != null ? Mathf.RoundToInt(spawnGroupData.Count * EndlessRules.CurrentCountMultiplier * Heartforge.Gameplay.Coop.CoopRules.CountMultiplier) : 0;

                if (authoredCount <= 0 || countVariance <= 0f)
                {
                    return Mathf.Max(0, authoredCount);
                }

                var spread = authoredCount * countVariance;
                return Mathf.Max(1, Mathf.RoundToInt(authoredCount + UnityEngine.Random.Range(-spread, spread)));
            }

            private SpawnGroupRuntime(SpawnGroupRuntime source, int count, int flankGate)
            {
                Source = source.Source;
                _modifierData = source._modifierData;
                _remainingCount = count;
                _timer = flankGate >= 0 ? 0f : source._timer;
                FlankGate = flankGate;
            }

            // A split wave's second burst; elites come with the last burst, so they go there whole.
            public SpawnGroupRuntime TakeSecondHalf(int groupIndex)
            {
                var first = EliteModifierData != null ? 0 : FirstHalf(_remainingCount, groupIndex);
                var rest = new SpawnGroupRuntime(this, _remainingCount - first, -1);
                _remainingCount = first;
                return rest;
            }

            public SpawnGroupRuntime TakeFlankers(int count, int gate)
            {
                count = Mathf.Min(count, _remainingCount);
                _remainingCount -= count;
                return new SpawnGroupRuntime(this, count, gate);
            }

            // The gate a flanker pack comes out of; -1 for an ordinary group.
            public int FlankGate { get; } = -1;

            public SpawnGroupData Source { get; }

            public EnemyData EnemyData => Source != null ? Source.EnemyData : null;

            public EnemyEliteModifierData EliteModifierData => Source != null ? Source.EliteModifierData : null;

            public bool HasRemaining => _remainingCount > 0;

            public int RemainingCount => _remainingCount;

            public bool ShouldSpawn => _remainingCount > 0 && _timer <= 0f;

            public void Tick(float deltaTime)
            {
                _timer -= deltaTime;
            }

            // ENEMY_REWORK E5: plain Chasers come out in packs of 3-5 close together; the pause after a
            // pack is as long as its spawns would have taken, so the wave's rate and count stay the data's.
            private const float PackGapSeconds = 0.15f;
            private int _packSize;
            private int _packLeft;

            public static bool IsChaserPack(SpawnGroupData group) => group != null && group.EliteModifierData == null && group.EnemyData != null
                && group.EnemyData.BehaviourData != null && group.EnemyData.BehaviourData.Role == EnemyRoleType.Chaser;

            public void ConsumeSpawn()
            {
                _remainingCount = Mathf.Max(0, _remainingCount - 1);

                if (_remainingCount <= 0)
                {
                    return;
                }

                var interval = Source != null ? Source.SpawnIntervalSeconds * ResolveSpawnIntervalMultiplier(_modifierData) : 0.35f;

                if (!IsChaserPack(Source))
                {
                    _timer += interval;
                    return;
                }

                if (FlankGate >= 0)
                {
                    _timer += PackGapSeconds;
                    return;
                }

                if (_packSize == 0)
                {
                    _packSize = _packLeft = UnityEngine.Random.Range(3, 6);
                }

                if (--_packLeft > 0)
                {
                    _timer += PackGapSeconds;
                    return;
                }

                _timer += Mathf.Max(PackGapSeconds, interval * _packSize - PackGapSeconds * (_packSize - 1));
                _packSize = _packLeft = UnityEngine.Random.Range(3, 6);
            }

            private static float ResolveInitialDelayMultiplier(WaveModifierData modifierData)
            {
                return modifierData != null ? modifierData.InitialDelayMultiplier : 1f;
            }

            private static float ResolveSpawnIntervalMultiplier(WaveModifierData modifierData)
            {
                return modifierData != null ? modifierData.SpawnIntervalMultiplier : 1f;
            }
        }
    }
}
