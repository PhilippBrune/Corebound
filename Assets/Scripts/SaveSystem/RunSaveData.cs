using System.Collections.Generic;
using System;
using UnityEngine;

namespace Heartforge.SaveSystem
{
    [Serializable]
    public sealed class RunSaveData
    {
        // v2 (2026-09-22): Weapons.md replaces the single EquippedWeaponId with six slots,
        // each carrying its weapon id, in-run tier and purchase price (the sell value's basis).
        public const int CurrentSaveFormatVersion = 2;
        public const int WeaponSlotCapacity = 6;

        [SerializeField] private int _saveFormatVersion = CurrentSaveFormatVersion;
        [SerializeField] private bool _hasActiveRun;
        [SerializeField] private string _sceneName = string.Empty;
        [SerializeField] private int _stageIndex;
        [SerializeField] private int _waveIndex;
        [SerializeField] private float _playerHealthNormalized = 1f;
        [SerializeField] private float _coreHealthNormalized = 1f;
        [SerializeField] private int _walletAmount;
        [SerializeField] private string _equippedWeaponId = string.Empty;
        [SerializeField] private bool _hasPendingReward;
        [SerializeField] private string _pendingRewardId = string.Empty;
        [SerializeField] private string _pendingRewardLabel = string.Empty;
        [SerializeField] private bool _isIntermissionOpen;
        [SerializeField] private List<string> _selectedCardIds = new List<string>();
        [SerializeField] private List<string> _selectedRelicIds = new List<string>();
        [SerializeField] private List<string> _evolvedRelicIds = new List<string>();

        // RELIC_CHOICE: the boss's offer until one is taken, so a quit re-offers the same relics.
        [SerializeField] private List<string> _pendingRelicOfferIds = new List<string>();
        [SerializeField] private int _rangedEnemiesKilledCount;
        [SerializeField] private int _wavesClearedCount;
        [SerializeField] private List<string> _builtTowerIds = new List<string>();
        [SerializeField] private List<int> _builtTowerUpgradeLevels = new List<int>();
        [SerializeField] private bool _isShopPending;
        [SerializeField] private string _pendingShopId = string.Empty;
        [SerializeField] private string _pendingShopLabel = string.Empty;
        [SerializeField] private bool _isBossEncounterActive;
        [SerializeField] private int _bossPhaseIndex;
        [SerializeField] private bool _isTutorialRun;
        [SerializeField] private long _lastUpdatedUtcTicks;

        // Run clocks, persisted so a run resumed across sessions reports its whole length
        // rather than only the current sitting. Appended, never inserted.
        [SerializeField] private float _elapsedActiveSeconds;
        [SerializeField] private float _elapsedRealSeconds;
        [SerializeField] private long _runStartedUtcTicks;

        [SerializeField] private List<string> _equippedWeaponIds = new List<string>();
        [SerializeField] private List<int> _equippedWeaponTiers = new List<int>();
        [SerializeField] private List<int> _equippedWeaponPrices = new List<int>();

        // Skill-tree starting bonuses (Starting Scrap, starting relics) are paid once per run and
        // stage-start Scrap once per stage; both are remembered here so a resumed run is not paid
        // a second time.
        [SerializeField] private bool _runStartBonusesApplied;
        [SerializeField] private int _stageStartBonusPaidStageIndex;

        // Endless Run (Specs/Endless_and_Heat.md). Appended; an older save loads as a normal run.
        [SerializeField] private bool _isEndless;
        [SerializeField] private int _endlessRound = 1;
        [SerializeField] private int _endlessBossesBeaten;

        // The most players any wave of this run had, online friends included, so a friend who left before the
        // end still makes it a co-op run in the history and on the leaderboard. An older save reads 1.
        [SerializeField] private int _mostPlayers;

        // TOWERS_AND_MAP (reworked 2026-11-22): the layout rolled for the current stage (and Endless
        // round), its gate plan's seed and the barricades standing. Appended; an older save rolls anew.
        [SerializeField] private int _arenaLayoutStage = -1;
        [SerializeField] private int _arenaLayoutRound;
        [SerializeField] private int _arenaLayoutIndex = -1;
        [SerializeField] private int _gatePlanSeed;

        // ARENA_LAYOUT_MIRROR (0.4.0): the layout is played reflected left-right. Appended; a save without it
        // loads as false (JsonUtility keeps the default), which is how every layout was played before.
        [SerializeField] private bool _arenaLayoutMirrored;

        // COOP_ONLINE step 8: the host's run seed of the online run this save belongs to (0 = none); a
        // player who rejoins that run continues from this save.
        [SerializeField] private int _netRunSeed;
        [SerializeField] private List<int> _raisedSockets = new List<int>();
        [SerializeField] private int _paidBarricades;

        // The most tower slots a stage of this run has had: no later stage offers fewer.
        [SerializeField] private int _arenaPadFloor;

        // ENDLESS_SCRAP_2026-11-22: the round market's lasting buys, one entry per step (EndlessMarket).
        [SerializeField] private List<string> _marketTempers = new List<string>();
        [SerializeField] private List<string> _marketOverclocks = new List<string>();
        [SerializeField] private int _coreFortifySteps;

        // HEAT_LEVELS_2026-11-22: the run's Heat level, 0 for none. Appended; an older save is Heat 0.
        [SerializeField] private int _heatLevel;

        // MULTIPLAYER (owner, 2026-11-23: co-op runs can be continued): the guests' classes, and per
        // guest six loadout slots and the health share. Empty for a solo run. Appended.
        [SerializeField] private List<string> _coopClassIds = new List<string>();
        [SerializeField] private List<string> _coopWeaponIds = new List<string>();
        [SerializeField] private List<int> _coopWeaponTiers = new List<int>();
        [SerializeField] private List<int> _coopWeaponPrices = new List<int>();
        [SerializeField] private List<float> _coopHealth = new List<float>();

        // A guest's own hand (COOP_CARDS C3): one entry per guest, card and relic ids ("r:" relics)
        // joined with ','.
        [SerializeField] private List<string> _coopHands = new List<string>();
        private const int CoopSlots = 6;

        // The run's identity (0.3.0 R1): set by the gameplay scene the first time it sees this save,
        // kept by Continue, empty again for every New Run (the bootstrap reset is a new object). Per-run
        // records kept here carry the id they were written under and are discarded when it differs.
        // Not _runStartedUtcTicks: that is 0 until the first checkpoint and restarts with a Continue
        // whose save never counted a second.
        [SerializeField] private string _runId = string.Empty;

        // PLAYTEST_2026-12-17 D2: the Scrap earned this run, for the run history. Appended; -1 is a save from before it.
        [SerializeField] private int _scrapEarned = -1;

        // F2 (0.4.3): the Scrap income of the run's last waves, newest last, and the wave the newest belongs to.
        [SerializeField] private List<int> _waveIncomes = new List<int>();
        [SerializeField] private int _waveIncomeKey;

        // 0.4.4 G21: the card choice on offer (CardService.DescribeOffer), P1's first, then each guest's; the shop that is
        // open or was the last to close; and whether the stage's boss is beaten while the stage goes on.
        [SerializeField] private List<string> _rewardOffers = new List<string>();
        [SerializeField] private ShopState _shop = new ShopState();
        [SerializeField] private bool _isAfterBoss;
        [SerializeField] private NewsData _news = new NewsData();
        [SerializeField] private RewardData _rewards = new RewardData();

        // One shop as it stands. Wave: the wave it followed, 0 for none.
        [Serializable]
        public sealed class ShopState
        {
            public int Wave;
            public bool Closed;
            public float MeanIncome = -1f;
            public List<ShopSeatState> Seats = new List<ShopSeatState>();
        }

        [Serializable]
        public sealed class ShopSeatState
        {
            public List<string> OfferIds = new List<string>();
            public int WeaponsBought;
            public int OthersBought;
            public int Rerolls;
            public bool Left;
        }

        // The run-end "New this run" row (RunNews), so a Continue keeps what was earned before the quit.
        [Serializable]
        public sealed class NewsData
        {
            public string RunId = string.Empty;
            public List<string> Weapons = new List<string>();
            public List<string> Achievements = new List<string>();
            public List<string> Quests = new List<string>();
            public int NewCards;
            public bool HasSnapshot;
            public bool SlotAtStart;
            public List<string> ClassesAtStart = new List<string>();
            public List<string> LogsAtStart = new List<string>();
        }

        // The run's XP, Alloy and Skill Points by source (MetaRewardLedger, 0.3.0 R2), so a Continue keeps
        // the run-end earnings and the Rewards page whole. Columns are indexed by MetaRewardLedger.RewardSource.
        [Serializable]
        public sealed class RewardData
        {
            public string RunId = string.Empty;
            public int[] Experience = new int[0];
            public int[] Alloy = new int[0];
            public int[] SkillPoints = new int[0];
            public int LevelsGained;
            public int TemperGained;
            public float StartProgress;
            public bool StartAtCap;

            // A save written with fewer sources (or none, from before 0.3.0) grows to the current count.
            public void Fit(int count)
            {
                Experience = Grow(Experience, count);
                Alloy = Grow(Alloy, count);
                SkillPoints = Grow(SkillPoints, count);
            }

            private static int[] Grow(int[] column, int count)
            {
                column ??= new int[0];

                if (column.Length < count)
                {
                    Array.Resize(ref column, count);
                }

                return column;
            }

            public RewardData Clone()
            {
                var copy = (RewardData)MemberwiseClone();
                copy.Experience = (int[])Experience.Clone();
                copy.Alloy = (int[])Alloy.Clone();
                copy.SkillPoints = (int[])SkillPoints.Clone();
                return copy;
            }
        }

        public string RunId => _runId ?? string.Empty;

        public string EnsureRunId()
        {
            if (string.IsNullOrEmpty(_runId))
            {
                _runId = Guid.NewGuid().ToString("N");
                Touch();
            }

            return _runId;
        }

        public NewsData News
        {
            get => _news ??= new NewsData();
            set
            {
                _news = value ?? new NewsData();
                Touch();
            }
        }

        public RewardData Rewards
        {
            get => _rewards ??= new RewardData();
            set
            {
                _rewards = value ?? new RewardData();
                Touch();
            }
        }

        public IReadOnlyList<string> CoopClassIds => _coopClassIds ??= new List<string>();

        public bool IsCoop => CoopClassIds.Count > 0;

        public void SetCoopSeats(IEnumerable<string> guestClassIds)
        {
            (_coopClassIds ??= new List<string>()).Clear();
            _coopClassIds.AddRange(guestClassIds);
            (_coopWeaponIds ??= new List<string>()).Clear();
            (_coopWeaponTiers ??= new List<int>()).Clear();
            (_coopWeaponPrices ??= new List<int>()).Clear();
            (_coopHealth ??= new List<float>()).Clear();
            (_coopHands ??= new List<string>()).Clear();
            Touch();
        }

        public void SetCoopGuestState(int guest, IList<string> weaponIds, IList<int> tiers, IList<int> prices, float health)
        {
            if (guest < 0 || guest >= CoopClassIds.Count)
            {
                return;
            }

            _coopWeaponIds ??= new List<string>();
            _coopWeaponTiers ??= new List<int>();
            _coopWeaponPrices ??= new List<int>();
            _coopHealth ??= new List<float>();

            while (_coopWeaponIds.Count < (guest + 1) * CoopSlots)
            {
                _coopWeaponIds.Add(string.Empty);
                _coopWeaponTiers.Add(0);
                _coopWeaponPrices.Add(0);
            }

            while (_coopHealth.Count <= guest)
            {
                _coopHealth.Add(1f);
            }

            for (var slot = 0; slot < CoopSlots; slot++)
            {
                _coopWeaponIds[guest * CoopSlots + slot] = slot < weaponIds.Count ? weaponIds[slot] ?? string.Empty : string.Empty;
                _coopWeaponTiers[guest * CoopSlots + slot] = slot < tiers.Count ? tiers[slot] : 0;
                _coopWeaponPrices[guest * CoopSlots + slot] = slot < prices.Count ? prices[slot] : 0;
            }

            _coopHealth[guest] = Mathf.Clamp01(health);
            Touch();
        }

        public void SetCoopGuestHand(int guest, IList<string> ids)
        {
            if (guest < 0 || guest >= CoopClassIds.Count)
            {
                return;
            }

            _coopHands ??= new List<string>();

            while (_coopHands.Count <= guest)
            {
                _coopHands.Add(string.Empty);
            }

            _coopHands[guest] = string.Join(",", ids);
            Touch();
        }

        public string[] CoopGuestHand(int guest)
        {
            return _coopHands != null && guest >= 0 && guest < _coopHands.Count && !string.IsNullOrEmpty(_coopHands[guest])
                ? _coopHands[guest].Split(',')
                : new string[0];
        }

        public bool TryGetCoopGuestState(int guest, List<string> weaponIds, List<int> tiers, List<int> prices, out float health)
        {
            health = 1f;

            if (guest < 0 || _coopWeaponIds == null || _coopWeaponIds.Count < (guest + 1) * CoopSlots)
            {
                return false;
            }

            for (var slot = 0; slot < CoopSlots; slot++)
            {
                weaponIds.Add(_coopWeaponIds[guest * CoopSlots + slot]);
                tiers.Add(_coopWeaponTiers[guest * CoopSlots + slot]);
                prices.Add(_coopWeaponPrices[guest * CoopSlots + slot]);
            }

            health = _coopHealth != null && guest < _coopHealth.Count ? _coopHealth[guest] : 1f;
            return true;
        }

        public IReadOnlyList<string> MarketTempers => _marketTempers ??= new List<string>();

        public IReadOnlyList<string> MarketOverclocks => _marketOverclocks ??= new List<string>();

        public int CoreFortifySteps => _coreFortifySteps;

        // RepairState: how often the run has repaired.
        [SerializeField] private int _coreRepairs;
        [SerializeField] private int _playerRepairs;
        [SerializeField] private bool _classFreeRepairUsed;
        [SerializeField] private int _fieldRepairStage;

        public int CoreRepairs => _coreRepairs;

        public int PlayerRepairs => _playerRepairs;

        public bool ClassFreeRepairUsed => _classFreeRepairUsed;

        public int FieldRepairStage => _fieldRepairStage;

        public void SetHealth(float playerNormalized, float coreNormalized)
        {
            _playerHealthNormalized = Mathf.Clamp01(playerNormalized);
            _coreHealthNormalized = Mathf.Clamp01(coreNormalized);
        }

        public void SetRepairs(int core, int player, bool classFreeUsed, int fieldRepairStage)
        {
            _coreRepairs = Mathf.Max(0, core);
            _playerRepairs = Mathf.Max(0, player);
            _classFreeRepairUsed = classFreeUsed;
            _fieldRepairStage = Mathf.Max(0, fieldRepairStage);
            Touch();
        }

        public int HeatLevel => _heatLevel;

        public void SetMarket(IEnumerable<string> tempers, IEnumerable<string> overclocks, int fortifySteps)
        {
            (_marketTempers ??= new List<string>()).Clear();
            _marketTempers.AddRange(tempers);
            (_marketOverclocks ??= new List<string>()).Clear();
            _marketOverclocks.AddRange(overclocks);
            _coreFortifySteps = Mathf.Max(0, fortifySteps);
            Touch();
        }

        public void SetHeatLevel(int heatLevel)
        {
            _heatLevel = Mathf.Max(0, heatLevel);
            Touch();
        }

        public int ArenaPadFloor => _arenaPadFloor;

        public void RaiseArenaPadFloor(int pads)
        {
            if (pads > _arenaPadFloor)
            {
                _arenaPadFloor = pads;
                Touch();
            }
        }

        public int ArenaLayoutStage => _arenaLayoutStage;

        public int ArenaLayoutRound => _arenaLayoutRound;

        public int ArenaLayoutIndex => _arenaLayoutIndex;

        public int GatePlanSeed => _gatePlanSeed;

        public bool ArenaLayoutMirrored => _arenaLayoutMirrored;

        public int NetRunSeed => _netRunSeed;

        public void SetNetRunSeed(int seed)
        {
            _netRunSeed = seed;
            Touch();
        }

        public IReadOnlyList<int> RaisedSockets => _raisedSockets ??= new List<int>();

        public int PaidBarricades => _paidBarricades;

        public void SetArenaLayout(int stageIndex, int round, int layoutIndex, int gatePlanSeed, bool mirrored)
        {
            _arenaLayoutStage = stageIndex;
            _arenaLayoutRound = round;
            _arenaLayoutIndex = layoutIndex;
            _gatePlanSeed = gatePlanSeed;
            _arenaLayoutMirrored = mirrored;
            (_raisedSockets ??= new List<int>()).Clear();
            _paidBarricades = 0;
            Touch();
        }

        public void SetBarricades(IEnumerable<int> raisedSockets, int paidBarricades)
        {
            (_raisedSockets ??= new List<int>()).Clear();
            _raisedSockets.AddRange(raisedSockets);
            _paidBarricades = Mathf.Max(0, paidBarricades);
            Touch();
        }

        public int SaveFormatVersion => _saveFormatVersion;

        public bool HasActiveRun => _hasActiveRun;

        public string SceneName => _sceneName;

        public int StageIndex => _stageIndex;

        public int WaveIndex => _waveIndex;

        public float PlayerHealthNormalized => _playerHealthNormalized;

        public float CoreHealthNormalized => _coreHealthNormalized;

        public int WalletAmount => _walletAmount;

        // An older save counts on from what it still holds, the least that run can have earned.
        public int ScrapEarned => _scrapEarned >= 0 ? _scrapEarned : _walletAmount;

        public void SetScrapEarned(int amount)
        {
            _scrapEarned = Mathf.Max(0, amount);
            Touch();
        }

        public IReadOnlyList<int> WaveIncomes => _waveIncomes ??= new List<int>();

        public int WaveIncomeKey => _waveIncomeKey;

        public void SetWaveIncomes(IEnumerable<int> incomes, int newestKey)
        {
            _waveIncomes = new List<int>(incomes);
            _waveIncomeKey = newestKey;
            Touch();
        }

        public string EquippedWeaponId => _equippedWeaponId;

        public bool HasPendingReward => _hasPendingReward;

        public string PendingRewardId => _pendingRewardId;

        public string PendingRewardLabel => _pendingRewardLabel;

        public bool IsIntermissionOpen => _isIntermissionOpen;

        public IReadOnlyList<string> SelectedCardIds => _selectedCardIds;

        public IReadOnlyList<string> SelectedRelicIds => _selectedRelicIds;

        public IReadOnlyList<string> EvolvedRelicIds => _evolvedRelicIds;

        public IReadOnlyList<string> PendingRelicOfferIds => _pendingRelicOfferIds ??= new List<string>();

        public int RangedEnemiesKilledCount => _rangedEnemiesKilledCount;

        public int WavesClearedCount => _wavesClearedCount;

        public IReadOnlyList<string> BuiltTowerIds => _builtTowerIds;

        public IReadOnlyList<int> BuiltTowerUpgradeLevels => _builtTowerUpgradeLevels;

        public bool IsShopPending => _isShopPending;

        public string PendingShopId => _pendingShopId;

        public string PendingShopLabel => _pendingShopLabel;

        public bool IsBossEncounterActive => _isBossEncounterActive;

        public int BossPhaseIndex => _bossPhaseIndex;

        public bool IsTutorialRun => _isTutorialRun;

        public bool IsEndless => _isEndless;

        public int EndlessRound => Mathf.Max(1, _endlessRound);

        public int EndlessBossesBeaten => Mathf.Max(0, _endlessBossesBeaten);

        public void SetEndless(bool isEndless)
        {
            _isEndless = isEndless;
            _endlessRound = 1;
            _endlessBossesBeaten = 0;
            Touch();
        }

        public int MostPlayers => Mathf.Max(1, _mostPlayers);

        public void SetMostPlayers(int players)
        {
            _mostPlayers = Mathf.Max(MostPlayers, players);
            Touch();
        }

        public void SetEndlessProgress(int round, int bossesBeaten)
        {
            _endlessRound = Mathf.Max(1, round);
            _endlessBossesBeaten = Mathf.Max(0, bossesBeaten);
            Touch();
        }

        public long LastUpdatedUtcTicks => _lastUpdatedUtcTicks;

        public float ElapsedActiveSeconds => _elapsedActiveSeconds;

        public float ElapsedRealSeconds => _elapsedRealSeconds;

        public long RunStartedUtcTicks => _runStartedUtcTicks;

        public void SetRunClocks(float activeSeconds, float realSeconds, long startedUtcTicks)
        {
            _elapsedActiveSeconds = Mathf.Max(0f, activeSeconds);
            _elapsedRealSeconds = Mathf.Max(0f, realSeconds);
            _runStartedUtcTicks = startedUtcTicks;
            Touch();
        }

        public IReadOnlyList<string> EquippedWeaponIds => _equippedWeaponIds;

        public IReadOnlyList<int> EquippedWeaponTiers => _equippedWeaponTiers;

        public IReadOnlyList<int> EquippedWeaponPrices => _equippedWeaponPrices;

        public bool RunStartBonusesApplied => _runStartBonusesApplied;

        public int StageStartBonusPaidStageIndex => _stageStartBonusPaidStageIndex;

        // v1 -> v2: the old single weapon becomes slot 0 (Weapons.md acceptance criterion).
        public bool MigrateToCurrentFormat()
        {
            _equippedWeaponIds ??= new List<string>();
            _equippedWeaponTiers ??= new List<int>();
            _equippedWeaponPrices ??= new List<int>();

            if (_saveFormatVersion >= CurrentSaveFormatVersion)
            {
                return false;
            }

            if (_equippedWeaponIds.Count == 0 && !string.IsNullOrWhiteSpace(_equippedWeaponId))
            {
                _equippedWeaponIds.Add(_equippedWeaponId);
                _equippedWeaponTiers.Add(0);
                _equippedWeaponPrices.Add(0);
            }

            // A v1 run already had its (nonexistent) start bonuses, so do not pay them now.
            _runStartBonusesApplied = _hasActiveRun;
            _stageStartBonusPaidStageIndex = _hasActiveRun ? _stageIndex : 0;
            _saveFormatVersion = CurrentSaveFormatVersion;
            return true;
        }

        public void SetEquippedWeapons(IReadOnlyList<string> weaponIds, IReadOnlyList<int> tiers, IReadOnlyList<int> prices)
        {
            _equippedWeaponIds.Clear();
            _equippedWeaponTiers.Clear();
            _equippedWeaponPrices.Clear();

            if (weaponIds != null)
            {
                for (var index = 0; index < weaponIds.Count && index < WeaponSlotCapacity; index++)
                {
                    _equippedWeaponIds.Add(weaponIds[index] ?? string.Empty);
                    _equippedWeaponTiers.Add(tiers != null && index < tiers.Count ? tiers[index] : 0);
                    _equippedWeaponPrices.Add(prices != null && index < prices.Count ? prices[index] : 0);
                }
            }

            // Slot 0 mirrors into the v1 field so anything still reading the single id sees the
            // primary weapon.
            _equippedWeaponId = _equippedWeaponIds.Count > 0 ? _equippedWeaponIds[0] : string.Empty;
            Touch();
        }

        public void MarkRunStartBonusesApplied()
        {
            _runStartBonusesApplied = true;
            Touch();
        }

        public void MarkStageStartBonusPaid(int stageIndex)
        {
            _stageStartBonusPaidStageIndex = stageIndex;
            Touch();
        }

        public static RunSaveData CreateBootstrap(RunSaveBootstrapData bootstrapData)
        {
            var saveData = new RunSaveData();

            if (bootstrapData == null || !bootstrapData.SeedContinueRun)
            {
                saveData.SetInactive();
                return saveData;
            }

            saveData._hasActiveRun = true;
            saveData._sceneName = bootstrapData.SceneName;
            saveData._stageIndex = bootstrapData.StageIndex;
            saveData._waveIndex = bootstrapData.WaveIndex;
            saveData._playerHealthNormalized = bootstrapData.PlayerHealthNormalized;
            saveData._coreHealthNormalized = bootstrapData.CoreHealthNormalized;
            saveData._walletAmount = bootstrapData.WalletAmount;
            saveData._equippedWeaponId = bootstrapData.EquippedWeaponId;
            saveData._equippedWeaponIds.Add(bootstrapData.EquippedWeaponId ?? string.Empty);
            saveData._equippedWeaponTiers.Add(0);
            saveData._equippedWeaponPrices.Add(0);
            saveData.Touch();
            return saveData;
        }

        public void UpdateCombatCheckpoint(string sceneName, int stageIndex, int waveIndex, float playerHealthNormalized, float coreHealthNormalized, int walletAmount, string equippedWeaponId)
        {
            _hasActiveRun = true;
            _sceneName = sceneName;
            _stageIndex = Mathf.Max(1, stageIndex);
            _waveIndex = Mathf.Max(1, waveIndex);
            _playerHealthNormalized = Mathf.Clamp01(playerHealthNormalized);
            _coreHealthNormalized = Mathf.Clamp01(coreHealthNormalized);
            _walletAmount = Mathf.Max(0, walletAmount);
            _equippedWeaponId = equippedWeaponId ?? string.Empty;
            Touch();
        }

        // Used by MainMenuRouteTargetController's debug stage-select (development/testing only -
        // see MainMenuRouteTargetController.ApplyDebugStageOverride) to start a fresh run directly
        // on a chosen stage instead of always Stage 1, so Stage 2+ content can be reached without
        // playing through everything before it every time.
        public void SetStageIndex(int stageIndex)
        {
            _stageIndex = Mathf.Max(1, stageIndex);
            Touch();
        }

        public ShopState Shop
        {
            get => _shop ??= new ShopState();
            set
            {
                _shop = value ?? new ShopState();
                Touch();
            }
        }

        // A save from before 0.4.4 can say "pending" with no shop recorded; that shop is gone.
        public bool HasOpenShop => _isShopPending && Shop.Wave > 0 && !Shop.Closed;

        public bool IsAfterBoss => _isAfterBoss;

        public void SetAfterBoss(bool isAfterBoss)
        {
            _isAfterBoss = isAfterBoss;
            Touch();
        }

        public string RewardOffer(int hand)
        {
            return _rewardOffers != null && hand >= 0 && hand < _rewardOffers.Count ? _rewardOffers[hand] : string.Empty;
        }

        public void SetRewardOffer(int hand, string offer)
        {
            _rewardOffers ??= new List<string>();

            while (_rewardOffers.Count <= hand)
            {
                _rewardOffers.Add(string.Empty);
            }

            _rewardOffers[hand] = offer;
            Touch();
        }

        public void SetPendingReward(string rewardId, string rewardLabel)
        {
            (_rewardOffers ??= new List<string>()).Clear();
            _hasPendingReward = !string.IsNullOrWhiteSpace(rewardId);
            _pendingRewardId = rewardId ?? string.Empty;
            _pendingRewardLabel = rewardLabel ?? string.Empty;
            Touch();
        }

        public void ClearPendingReward()
        {
            (_rewardOffers ??= new List<string>()).Clear();
            _hasPendingReward = false;
            _pendingRewardId = string.Empty;
            _pendingRewardLabel = string.Empty;
            Touch();
        }

        public void SetIntermissionOpen(bool isIntermissionOpen, int stageIndex, int waveIndex)
        {
            _isIntermissionOpen = isIntermissionOpen;
            _stageIndex = Mathf.Max(1, stageIndex);
            _waveIndex = Mathf.Max(1, waveIndex);
            Touch();
        }

        public void SetTutorialRun(bool isTutorialRun)
        {
            _isTutorialRun = isTutorialRun;
            Touch();
        }

        // A new run's starting weapon: the whole loadout becomes that one weapon in slot 0.
        public void SetEquippedWeaponId(string weaponId)
        {
            _equippedWeaponId = weaponId ?? string.Empty;
            _equippedWeaponIds.Clear();
            _equippedWeaponTiers.Clear();
            _equippedWeaponPrices.Clear();

            if (!string.IsNullOrWhiteSpace(_equippedWeaponId))
            {
                _equippedWeaponIds.Add(_equippedWeaponId);
                _equippedWeaponTiers.Add(0);
                _equippedWeaponPrices.Add(0);
            }

            Touch();
        }

        public void SetWalletAmount(int walletAmount)
        {
            _walletAmount = Mathf.Max(0, walletAmount);
            Touch();
        }

        public void SetSelectedCardIds(IEnumerable<string> cardIds)
        {
            _selectedCardIds.Clear();

            if (cardIds != null)
            {
                _selectedCardIds.AddRange(cardIds);
            }

            Touch();
        }

        public void SetSelectedRelicIds(IEnumerable<string> relicIds)
        {
            _selectedRelicIds.Clear();

            if (relicIds != null)
            {
                _selectedRelicIds.AddRange(relicIds);
            }

            Touch();
        }

        public void SetEvolvedRelicIds(IEnumerable<string> relicIds)
        {
            _evolvedRelicIds.Clear();

            if (relicIds != null)
            {
                _evolvedRelicIds.AddRange(relicIds);
            }

            Touch();
        }

        public void SetPendingRelicOfferIds(IEnumerable<string> relicIds)
        {
            (_pendingRelicOfferIds ??= new List<string>()).Clear();

            if (relicIds != null)
            {
                _pendingRelicOfferIds.AddRange(relicIds);
            }

            Touch();
        }

        public void SetRangedEnemiesKilledCount(int count)
        {
            _rangedEnemiesKilledCount = Mathf.Max(0, count);
            Touch();
        }

        public void SetWavesClearedCount(int count)
        {
            _wavesClearedCount = Mathf.Max(0, count);
            Touch();
        }

        public void SetBuiltTowerIds(IEnumerable<string> towerIds)
        {
            _builtTowerIds.Clear();

            if (towerIds != null)
            {
                _builtTowerIds.AddRange(towerIds);
            }

            Touch();
        }

        public void SetBuiltTowerUpgradeLevels(IEnumerable<int> towerUpgradeLevels)
        {
            _builtTowerUpgradeLevels.Clear();

            if (towerUpgradeLevels != null)
            {
                _builtTowerUpgradeLevels.AddRange(towerUpgradeLevels);
            }

            Touch();
        }

        public void SetShopPending(string shopId, string shopLabel)
        {
            _isShopPending = !string.IsNullOrWhiteSpace(shopId);
            _pendingShopId = shopId ?? string.Empty;
            _pendingShopLabel = shopLabel ?? string.Empty;
            Touch();
        }

        public void ClearShopPending()
        {
            _isShopPending = false;
            _pendingShopId = string.Empty;
            _pendingShopLabel = string.Empty;
            Touch();
        }

        public void SetBossEncounterState(bool isBossEncounterActive, int bossPhaseIndex)
        {
            _isBossEncounterActive = isBossEncounterActive;
            _bossPhaseIndex = Mathf.Max(0, bossPhaseIndex);
            Touch();
        }

        public void SetInactive()
        {
            _hasActiveRun = false;
            _sceneName = string.Empty;
            _stageIndex = 0;
            _waveIndex = 0;
            _playerHealthNormalized = 1f;
            _coreHealthNormalized = 1f;
            _walletAmount = 0;
            _equippedWeaponId = string.Empty;
            _hasPendingReward = false;
            _pendingRewardId = string.Empty;
            _pendingRewardLabel = string.Empty;
            _isIntermissionOpen = false;
            _selectedCardIds.Clear();
            _selectedRelicIds.Clear();
            _evolvedRelicIds.Clear();
            (_pendingRelicOfferIds ??= new List<string>()).Clear();
            _rangedEnemiesKilledCount = 0;
            _wavesClearedCount = 0;
            _builtTowerIds.Clear();
            _builtTowerUpgradeLevels.Clear();
            _isShopPending = false;
            _pendingShopId = string.Empty;
            _pendingShopLabel = string.Empty;
            _isBossEncounterActive = false;
            _bossPhaseIndex = 0;
            _isTutorialRun = false;
            _isEndless = false;
            _endlessRound = 1;
            _endlessBossesBeaten = 0;
            _mostPlayers = 0;
            _equippedWeaponIds.Clear();
            _equippedWeaponTiers.Clear();
            _equippedWeaponPrices.Clear();
            _runStartBonusesApplied = false;
            _arenaLayoutStage = -1;
            _arenaLayoutRound = 0;
            _arenaLayoutIndex = -1;
            _gatePlanSeed = 0;
            _arenaLayoutMirrored = false;
            (_raisedSockets ??= new List<int>()).Clear();
            _paidBarricades = 0;
            _arenaPadFloor = 0;
            (_marketTempers ??= new List<string>()).Clear();
            (_marketOverclocks ??= new List<string>()).Clear();
            _coreFortifySteps = 0;
            SetRepairs(0, 0, false, 0);
            _heatLevel = 0;
            (_coopClassIds ??= new List<string>()).Clear();
            (_coopWeaponIds ??= new List<string>()).Clear();
            (_coopWeaponTiers ??= new List<int>()).Clear();
            (_coopWeaponPrices ??= new List<int>()).Clear();
            (_coopHealth ??= new List<float>()).Clear();
            (_coopHands ??= new List<string>()).Clear();
            _stageStartBonusPaidStageIndex = 0;
            _runId = string.Empty;
            _scrapEarned = -1;
            (_waveIncomes ??= new List<int>()).Clear();
            _waveIncomeKey = 0;
            (_rewardOffers ??= new List<string>()).Clear();
            _shop = new ShopState();
            _isAfterBoss = false;
            _news = new NewsData();
            _rewards = new RewardData();
            Touch();
        }

        public void Touch()
        {
            _lastUpdatedUtcTicks = DateTime.UtcNow.Ticks;
        }
    }
}