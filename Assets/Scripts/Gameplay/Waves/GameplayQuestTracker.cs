using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Towers;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // The Alloy quests that are judged over a stretch of play rather than at a single kill
    // (LEVELLING_QUESTS_PARAGON Part 2, A2): a stage cleared without the Core taking damage, a stage
    // cleared with one weapon type, the Scrap earned in one run, and a tower upgraded to its top level.
    // Kills are counted in MetaRewardLedger.RecordEnemyKill, inside the write each kill already makes.
    //
    // Added to the WaveManager's object at runtime. It only listens; every payout goes through
    // QuestLedger, and nothing here runs in a tutorial run.
    public sealed class GameplayQuestTracker : MonoBehaviour
    {
        private const int IncomeStep = 1000;

        private WaveManager _waveManager;
        private PlayerCombatController _player;
        private ResourceWalletService _wallet;
        private int _recordedIncome;
        private bool _coreDamagedThisStage;
        private bool _mixedWeaponsThisStage;
        private readonly HashSet<string> _distinct = new HashSet<string>();

        public void Bind(WaveManager waveManager)
        {
            _waveManager = waveManager;
        }

        private void OnEnable()
        {
            StageEvents.StageStarted += OnStageStarted;
            StageEvents.StageCompleted += OnStageCompleted;
            WaveEvents.WaveCompleted += OnWaveCompleted;
            CombatEvents.DamageTaken += OnDamageTaken;
            TowerRuntimeController.ReachedMaxLevel += OnTowerReachedMaxLevel;
        }

        private void OnDisable()
        {
            StageEvents.StageStarted -= OnStageStarted;
            StageEvents.StageCompleted -= OnStageCompleted;
            WaveEvents.WaveCompleted -= OnWaveCompleted;
            CombatEvents.DamageTaken -= OnDamageTaken;
            TowerRuntimeController.ReachedMaxLevel -= OnTowerReachedMaxLevel;

            if (_player != null && _player.Loadout != null)
            {
                _player.Loadout.Changed -= OnLoadoutChanged;
            }
        }

        private void OnStageStarted(StageEventArgs eventArgs)
        {
            _coreDamagedThisStage = false;
            ResolvePlayer();
            _mixedWeaponsThisStage = CountDistinctWeapons() > 1;
        }

        // A Core hit of any size spoils "without the Core taking damage".
        private void OnDamageTaken(DamageEventArgs eventArgs)
        {
            if (eventArgs.Target != null && eventArgs.Target.name == CombatHitReceiver.CoreAnchorObjectName && eventArgs.DamageContext.Amount > 0f)
            {
                _coreDamagedThisStage = true;
            }
        }

        // Carrying two weapon types at any moment of the stage spoils "one weapon type", so buying
        // a second type and selling it before the boss does not count.
        private void OnLoadoutChanged()
        {
            if (CountDistinctWeapons() > 1)
            {
                _mixedWeaponsThisStage = true;
            }
        }

        // At every full thousand, so a goal counts at once and a run lost in the same wave keeps it. Polled rather
        // than on WalletChanged: Scrap can arrive while another system holds a loaded meta save it writes afterwards.
        private void Update()
        {
            if (_wallet == null && !TryGetComponent(out _wallet))
            {
                return;
            }

            if (_wallet.EarnedThisRun / IncomeStep > _recordedIncome / IncomeStep)
            {
                RecordScrapIncome();
            }
        }

        private void OnWaveCompleted(WaveProgressEventArgs eventArgs)
        {
            RecordScrapIncome();
        }

        private void RecordScrapIncome()
        {
            if (_wallet == null || _wallet.EarnedThisRun <= _recordedIncome)
            {
                return;
            }

            _recordedIncome = _wallet.EarnedThisRun;
            WithSave((save, definition) => QuestLedger.RecordScrapIncome(save, definition, _recordedIncome));
        }

        private void OnStageCompleted(StageEventArgs eventArgs)
        {
            var oneWeapon = !_mixedWeaponsThisStage && CountDistinctWeapons() == 1;
            var coreUntouched = !_coreDamagedThisStage;
            WithSave((save, definition) => QuestLedger.RecordStageCleared(save, definition, eventArgs.StageIndex, coreUntouched, oneWeapon));
        }

        private void OnTowerReachedMaxLevel(TowerData tower)
        {
            if (tower != null)
            {
                WithSave((save, definition) => QuestLedger.RecordTowerMaxed(save, definition, tower.TowerId));
            }
        }

        private void WithSave(System.Action<MetaProgressionSaveData, MetaProgressionDefinitionData> action)
        {
            var saveManager = _waveManager != null ? _waveManager.SaveManagerSource : null;
            var definition = _waveManager != null ? _waveManager.MetaProgressionDefinition : null;

            if (saveManager == null || definition == null)
            {
                return;
            }

            var runSaveData = saveManager.LoadRunSaveData();

            if (runSaveData != null && (runSaveData.IsTutorialRun || runSaveData.IsEndless))
            {
                return;
            }

            var save = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
            action(save, definition);
            saveManager.SaveMetaProgressionSaveData(save);
        }

        private void ResolvePlayer()
        {
            if (_player != null)
            {
                return;
            }

            _player = Heartforge.Gameplay.Combat.PlayerCombatController.FindPrimary();

            if (_player != null && _player.Loadout != null)
            {
                _player.Loadout.Changed += OnLoadoutChanged;
            }
        }

        private int CountDistinctWeapons()
        {
            ResolvePlayer();
            _distinct.Clear();
            var loadout = _player != null ? _player.Loadout : null;

            for (var index = 0; loadout != null && index < Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);

                if (slot != null && !slot.IsEmpty)
                {
                    _distinct.Add(slot.Weapon.WeaponId);
                }
            }

            return _distinct.Count;
        }
    }
}
