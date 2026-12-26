using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Waves;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.Gameplay.Resources
{
    public sealed class ResourceWalletService : MonoBehaviour
    {
        [SerializeField] private ResourceData _resourceData;
        [SerializeField] private UnityEngine.Object _saveManagerSource;
        [SerializeField] private CardService _cardService;

        private int _currentAmount;
        private int _earnedThisRun;

        // The part of a gain below one Scrap, paid with the next one: most gains are 1 Scrap, which any factor
        // would otherwise round away. Not saved: a Continue loses less than one Scrap.
        private float _carry;
        private bool _isDirty;

        // F2 (0.4.3): the income of the last waves that paid any, newest last - the shop's price basis. Income after a
        // fight counts to that fight. A wave without income makes no entry, so it cannot pull the prices to nothing.
        public const int IncomeWaves = 3;
        private readonly List<int> _waveIncomes = new List<int>();
        private int _waveIncomeKey;

        public event Action WalletChanged;

        public int CurrentAmount => _currentAmount;

        // Income only (AddReward, AddIncome), for the run history; AddFlat's refunds and grants are not earned.
        public int EarnedThisRun => _earnedThisRun;

        // -1 while no wave has paid yet (or the save is from before 0.4.3).
        public float MeanWaveIncome
        {
            get
            {
                var sum = 0;
                _waveIncomes.ForEach(income => sum += income);
                return _waveIncomes.Count > 0 ? (float)sum / _waveIncomes.Count : -1f;
            }
        }

        // waveKey names the fight; a wave replayed after a Continue keeps its entry, as the wallet keeps its Scrap.
        public void BookWaveIncome(int waveKey, int amount)
        {
            if (_waveIncomes.Count == 0 || waveKey != _waveIncomeKey)
            {
                _waveIncomeKey = waveKey;
                _waveIncomes.Add(0);

                if (_waveIncomes.Count > IncomeWaves)
                {
                    _waveIncomes.RemoveAt(0);
                }
            }

            _waveIncomes[_waveIncomes.Count - 1] += amount;
        }

        public string DisplayLabel => _resourceData != null ? _resourceData.DisplayName : "Resource";

        // Skill Tree "Magnetise" (Industry key node): adds to the auto-pickup range, far enough
        // that Scrap comes to the player instead of the player walking the arena for it.
        public float AutoPickupRange => (_resourceData != null ? _resourceData.AutoPickupRange : 1.8f)
            + Heartforge.MetaProgression.RunProgressionSnapshot.Current.Skills[Heartforge.MetaProgression.SkillEffectTarget.PickupMagnetRange]
            + Heartforge.Gameplay.Combat.CharacterEffects.MagnetRangeBonus;

        public float PickupMoveSpeed => _resourceData != null ? _resourceData.PickupMoveSpeed : 4.5f;

        private ISaveManager SaveManager => SaveManagerResolver.Resolve(_saveManagerSource);

#if UNITY_EDITOR
        // Autopilot only (Slice 17): all Scrap income since this wallet woke, Factory included, so a
        // FACTORY line can state a chain's share. Refunds and AddFlat grants are not income.
        public static int DebugRewardTotal;
        public static int DebugFlatTotal;
        public static int DebugSpentTotal;
        public static float DebugUnscaledTotal; // income before the stage and co-op factor
#endif

        private void Awake()
        {
#if UNITY_EDITOR
            DebugRewardTotal = 0;
            DebugFlatTotal = 0;
            DebugSpentTotal = 0;
            DebugUnscaledTotal = 0f;
#endif
            LoadFromSave();
        }

        // Wallet changes (resource pickups especially) can fire many times per frame; writing
        // the save file synchronously on every single one caused a disk write per pickup. Instead
        // we mark dirty and flush once per frame, plus on disable/quit so nothing is lost.
        private void LateUpdate()
        {
            FlushIfDirty();
        }

        private void OnDisable()
        {
            FlushIfDirty();
        }

        private void OnApplicationQuit()
        {
            FlushIfDirty();
        }

        // Refunds, sell value and skill-tree starting Scrap are not income and must not be scaled
        // by Scrap-gain modifiers (Refund used to go through AddReward and was inflated by them).
        public void AddFlat(int amount)
        {
            if (amount > 0)
            {
#if UNITY_EDITOR
                DebugFlatTotal += amount;
#endif
                SetCurrentAmount(_currentAmount + amount);
            }
        }

        // What arrived, which can be 0 while the carry fills up.
        public int AddReward(int baseAmount)
        {
            return AddScaled(baseAmount, (_cardService != null ? _cardService.ResourceGainMultiplier : 1f)
                * Mathf.Max(0f, Heartforge.MetaProgression.RunProgressionSnapshot.Current.Skills[Heartforge.MetaProgression.SkillEffectTarget.ScrapGainMultiplier]));
        }

        // D2b (owner 2026-12-21): income that never had a card bonus (Bounty Split, the Core's untouched and
        // Intercepted Scrap, the Magnet crane, Endless's relic fallback) follows the stage and co-op curve only.
        public int AddIncome(int amount)
        {
            return AddScaled(amount, 1f);
        }

        private int AddScaled(int baseAmount, float multiplier)
        {
            var stageFactor = TryGetComponent<WaveManager>(out var waves) ? waves.ScrapMultiplier : 1f;
            var exact = Mathf.Max(0f, baseAmount * multiplier * stageFactor) + _carry;
            var gainedAmount = Mathf.FloorToInt(exact + 0.0001f); // float sums of 0.7 or 0.45 stop just below the whole number
            _carry = exact - gainedAmount;
#if UNITY_EDITOR
            DebugRewardTotal += gainedAmount;
            DebugUnscaledTotal += baseAmount * multiplier;
#endif

            if (gainedAmount <= 0)
            {
                return 0;
            }

            _earnedThisRun += gainedAmount;
            BookWaveIncome(waves != null ? waves.StageIndex * 100 + waves.CurrentWaveNumber : 0, gainedAmount);
            SetCurrentAmount(_currentAmount + gainedAmount);
            return gainedAmount;
        }

        public bool TrySpend(int amount)
        {
            if (amount <= 0 || _currentAmount < amount)
            {
                return false;
            }

#if UNITY_EDITOR
            DebugSpentTotal += amount;
#endif
            SetCurrentAmount(_currentAmount - amount);
            return true;
        }

        public void LoadFromSave()
        {
            if (SaveManager == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData();
            _currentAmount = runSaveData != null ? runSaveData.WalletAmount : 0;
            _earnedThisRun = runSaveData != null ? runSaveData.ScrapEarned : 0;
            _waveIncomes.Clear();
            _waveIncomes.AddRange(runSaveData != null ? runSaveData.WaveIncomes : Array.Empty<int>());
            _waveIncomeKey = runSaveData != null ? runSaveData.WaveIncomeKey : 0;
            _carry = 0f;
            WalletChanged?.Invoke();
        }

        private void SetCurrentAmount(int nextAmount)
        {
            _currentAmount = Mathf.Max(0, nextAmount);
            _isDirty = true;
            WalletChanged?.Invoke();
        }

        private void FlushIfDirty()
        {
            if (!_isDirty || SaveManager == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData() ?? new RunSaveData();
            runSaveData.SetWalletAmount(_currentAmount);
            runSaveData.SetScrapEarned(_earnedThisRun);
            runSaveData.SetWaveIncomes(_waveIncomes, _waveIncomeKey);
            SaveManager.SaveRunSaveData(runSaveData);
            _isDirty = false;
        }
    }
}