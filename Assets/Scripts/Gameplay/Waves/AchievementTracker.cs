using System.Collections.Generic;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Relics;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Weapons;
using Heartforge.MetaProgression;
using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // The Steam achievements that happen inside a run (Docs/STEAM_PAGE.md section 1, the ones
    // marked "new"): a full arsenal, a set bonus at its top tier, a Legendary weapon in hand, four
    // tower types, a status trio, a Scrap hoard, five relics, a stage without towers, a boss beaten
    // with the Core nearly gone. It also asks AchievementLedger to re-check the state rules after a
    // quest completes or a stage is cleared, which is when bosses, quests and classes change.
    //
    // Added to the WaveManager's object at runtime, like GameplayQuestTracker. Nothing counts in a
    // tutorial run. Every award waits for the next frame: these events fire in the middle of other
    // systems' work, some of which hold a loaded meta save they write afterwards - writing ours in
    // between would be overwritten and the achievement lost from the save.
    public sealed class AchievementTracker : MonoBehaviour
    {
        private readonly HashSet<string> _pending = new HashSet<string>();
        private readonly HashSet<string> _earnedThisSession = new HashSet<string>();
        private readonly HashSet<string> _distinct = new HashSet<string>();
        private WaveManager _waveManager;
        private PlayerCombatController _player;
        private ResourceWalletService _wallet;
        private TowerService _towers;
        private CardService _cards;
        private bool _evaluateRequested;
        private float _nextServiceSearch;
        private bool _towerBuiltThisStage;
        private int? _isTutorialRun;

        public void Bind(WaveManager waveManager)
        {
            _waveManager = waveManager;
        }

        private void OnEnable()
        {
            StageEvents.StageStarted += OnStageStarted;
            StageEvents.StageCompleted += OnStageCompleted;
            QuestLedger.QuestCompleted += OnQuestCompleted;
            RelicEvents.RelicGranted += OnRelicGranted;
            BossEvents.OnBossDefeated += OnBossDefeated;
            CombatHitReceiver.StatusTrioLanded += OnStatusTrio;
        }

        private void OnDisable()
        {
            StageEvents.StageStarted -= OnStageStarted;
            StageEvents.StageCompleted -= OnStageCompleted;
            QuestLedger.QuestCompleted -= OnQuestCompleted;
            RelicEvents.RelicGranted -= OnRelicGranted;
            BossEvents.OnBossDefeated -= OnBossDefeated;
            CombatHitReceiver.StatusTrioLanded -= OnStatusTrio;
            Unbind();
            Flush();
        }

        private void Update()
        {
            BindServices();

            if (_pending.Count > 0 || _evaluateRequested)
            {
                Flush();
            }
        }

        // ---- Moments ---------------------------------------------------------------------------

        private void OnStageStarted(StageEventArgs eventArgs)
        {
            _towerBuiltThisStage = _towers != null && _towers.BuiltTowerCount > 0;
        }

        // "Hands-On": the stage was won with no tower standing at any point of it.
        private void OnStageCompleted(StageEventArgs eventArgs)
        {
            if (!_towerBuiltThisStage && (_towers == null || _towers.BuiltTowerCount == 0))
            {
                Queue(AchievementLedger.NoTowers);
            }

            _evaluateRequested = true;
        }

        private void OnQuestCompleted(QuestDefinition quest)
        {
            _evaluateRequested = true;
        }

        private void OnRelicGranted(RelicGrantedEventArgs eventArgs)
        {
            Queue(AchievementLedger.FirstRelic);

            if (_cards != null && _cards.SelectedRelics != null && _cards.SelectedRelics.Count >= AchievementLedger.RelicsFiveCount)
            {
                Queue(AchievementLedger.RelicsFive);
            }
        }

        // "Hairline Crack": the boss falls while the Core is below 5 %. Read at the kill itself;
        // the stage clear that follows may already have restored it.
        private void OnBossDefeated(BossEventArgs eventArgs)
        {
            var core = CoreController.Active != null ? CoreController.Active.HitReceiver : null;

            if (core != null && core.IsAlive && core.CurrentHealthNormalized < AchievementLedger.CoreCloseHealth)
            {
                Queue(AchievementLedger.CoreClose);
            }
        }

        private void OnStatusTrio()
        {
            Queue(AchievementLedger.StatusTrio);
        }

        private void OnLoadoutChanged()
        {
            var loadout = _player != null ? _player.Loadout : null;

            if (loadout == null)
            {
                return;
            }

            if (loadout.IsArsenalActive)
            {
                Queue(AchievementLedger.FullArsenal);
            }

            // The top tier is the one with nothing after it.
            var bonuses = loadout.ActiveSetBonuses;

            for (var index = 0; bonuses != null && index < bonuses.Count; index++)
            {
                if (bonuses[index].Tier != null && bonuses[index].NextTier == null)
                {
                    Queue(AchievementLedger.SetTier3);
                }
            }

            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = loadout.GetSlot(index);

                if (slot != null && !slot.IsEmpty && slot.Tier >= WeaponTierRules.MaxTier)
                {
                    Queue(AchievementLedger.LegendaryWeapon);
                }
            }
        }

        private void OnTowersChanged()
        {
            if (_towers == null)
            {
                return;
            }

            if (_towers.BuiltTowerCount > 0)
            {
                _towerBuiltThisStage = true;
            }

            _distinct.Clear();
            var ids = _towers.BuiltTowerIds;

            for (var index = 0; ids != null && index < ids.Count; index++)
            {
                if (!string.IsNullOrEmpty(ids[index]))
                {
                    _distinct.Add(ids[index]);
                }
            }

            if (_distinct.Count >= AchievementLedger.FourTowerTypesCount)
            {
                Queue(AchievementLedger.FourTowerTypes);
            }
        }

        private void OnWalletChanged()
        {
            if (_wallet != null && _wallet.CurrentAmount >= AchievementLedger.ScrapHoardAmount)
            {
                Queue(AchievementLedger.ScrapHoard);
            }
        }

        // ---- Plumbing ----------------------------------------------------------------------------

        private void Queue(string apiName)
        {
            if (!_earnedThisSession.Contains(apiName))
            {
                _pending.Add(apiName);
            }
        }

        private void Flush()
        {
            if (_pending.Count == 0 && !_evaluateRequested)
            {
                return;
            }

            var saveManager = _waveManager != null ? _waveManager.SaveManagerSource : null;
            var definition = _waveManager != null ? _waveManager.MetaProgressionDefinition : null;

            if (saveManager == null || definition == null || IsTutorialRun(saveManager))
            {
                _pending.Clear();
                _evaluateRequested = false;
                return;
            }

            // Endless earns only its own five, which WaveManager awards (Q25, Q26).
            if (EndlessRules.IsActive)
            {
                _pending.Clear();
                _evaluateRequested = false;
                return;
            }

            var save = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
            var changed = false;

            foreach (var apiName in _pending)
            {
                changed |= AchievementLedger.Award(save, apiName);
                _earnedThisSession.Add(apiName);
            }

            _pending.Clear();

            if (_evaluateRequested)
            {
                _evaluateRequested = false;
                changed |= AchievementLedger.Evaluate(save, saveManager, definition);
            }

            if (changed)
            {
                saveManager.SaveMetaProgressionSaveData(save);
            }
        }

        private bool IsTutorialRun(Heartforge.SaveSystem.ISaveManager saveManager)
        {
            if (!_isTutorialRun.HasValue)
            {
                var run = saveManager.LoadRunSaveData();
                _isTutorialRun = run != null && run.IsTutorialRun ? 1 : 0;
            }

            return _isTutorialRun.Value == 1;
        }

        // The services live in the gameplay scene and are found once they exist - looked for once a
        // second at most, since a search walks every object in the scene.
        private void BindServices()
        {
            if ((_player != null && _wallet != null && _towers != null && _cards != null) || Time.unscaledTime < _nextServiceSearch)
            {
                return;
            }

            _nextServiceSearch = Time.unscaledTime + 1f;

            if (_player == null)
            {
                _player = Heartforge.Gameplay.Combat.PlayerCombatController.FindPrimary();

                if (_player != null && _player.Loadout != null)
                {
                    _player.Loadout.Changed += OnLoadoutChanged;
                    OnLoadoutChanged();
                }
            }

            if (_wallet == null)
            {
                _wallet = FindFirstObjectByType<ResourceWalletService>();

                if (_wallet != null)
                {
                    _wallet.WalletChanged += OnWalletChanged;
                }
            }

            if (_towers == null)
            {
                _towers = FindFirstObjectByType<TowerService>();

                if (_towers != null)
                {
                    _towers.TowersChanged += OnTowersChanged;
                }
            }

            if (_cards == null)
            {
                _cards = FindFirstObjectByType<CardService>();
            }
        }

        private void Unbind()
        {
            if (_player != null && _player.Loadout != null)
            {
                _player.Loadout.Changed -= OnLoadoutChanged;
            }

            if (_wallet != null)
            {
                _wallet.WalletChanged -= OnWalletChanged;
            }

            if (_towers != null)
            {
                _towers.TowersChanged -= OnTowersChanged;
            }

            _player = null;
            _wallet = null;
            _towers = null;
            _cards = null;
        }
    }
}
