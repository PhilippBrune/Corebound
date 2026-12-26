using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Weapons;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.MetaProgression
{
    public sealed class MetaProgressionService : MonoBehaviour
    {
        [SerializeField] private MetaProgressionDefinitionData _definitionData;
        [SerializeField] private UnityEngine.Object _saveManagerSource;

        private MetaProgressionSaveData _saveData;
        private MetaProgressionSaveData _followDefaults;

        public event Action ProgressionChanged;

        public MetaProgressionDefinitionData DefinitionData => _definitionData;

        public int CurrencyAmount => EnsureLoaded().MetaCurrencyAmount;

        public bool HasSeenTutorial => EnsureLoaded().HasSeenTutorial;

        public bool IsMetaProgressionUnlocked => _definitionData != null && _definitionData.Unlocks != null && _definitionData.Unlocks.Length > 0;

        private ISaveManager SaveManager => SaveManagerResolver.Resolve(_saveManagerSource);

        private void OnEnable()
        {
            // Playtest 2026-09-22: switching to an empty profile still showed the old profile's
            // progression. The service cached the save data from whichever profile was active when
            // it first loaded and never dropped it.
            Heartforge.SaveSystem.ProfileSelection.ActiveProfileChanged += OnActiveProfileChanged;
        }

        private void OnDisable()
        {
            Heartforge.SaveSystem.ProfileSelection.ActiveProfileChanged -= OnActiveProfileChanged;
        }

        private void OnActiveProfileChanged()
        {
            _saveData = null;
            EnsureLoaded();
            EvaluateAchievements();
            ProgressionChanged?.Invoke();
        }

        private void Awake()
        {
            EnsureLoaded();
        }

        private void Start()
        {
            EvaluateAchievements();
        }

        // Steam achievements (AchievementLedger): the state rules are checked on the save this
        // service holds, not on a fresh load, because this cached copy is written back on every
        // purchase and would otherwise drop what a separate copy recorded. Then the profile's whole
        // list goes to Steam, which is how achievements earned before Steam ran arrive there.
        private void EvaluateAchievements()
        {
            var saveData = EnsureLoaded();

            if (AchievementLedger.Evaluate(saveData, SaveManager, _definitionData) && SaveManager != null)
            {
                SaveManager.SaveMetaProgressionSaveData(saveData);
            }

            AchievementLedger.Announce(saveData);
        }

        public bool IsUnlocked(string unlockId)
        {
            return EnsureLoaded().HasPurchased(unlockId);
        }

        public bool IsCardUnlocked(CardData cardData)
        {
            return cardData != null && (string.IsNullOrWhiteSpace(cardData.RequiredUnlockId) || IsUnlocked(cardData.RequiredUnlockId));
        }

        public bool IsTowerUnlocked(TowerData towerData)
        {
            return towerData != null && (string.IsNullOrWhiteSpace(towerData.RequiredUnlockId) || IsUnlocked(towerData.RequiredUnlockId));
        }

        // Shared by CardService/TowerService so the "prefer the live service, else read the
        // save file directly" fallback chain exists in exactly one place.
        public static bool IsUnlockSatisfied(MetaProgressionService service, ISaveManager saveManager, string requiredUnlockId)
        {
            if (string.IsNullOrWhiteSpace(requiredUnlockId))
            {
                return true;
            }

            if (service != null)
            {
                return service.IsUnlocked(requiredUnlockId);
            }

            if (saveManager == null)
            {
                return false;
            }

            var metaSaveData = saveManager.LoadMetaProgressionSaveData(new MetaProgressionSaveData());
            return metaSaveData != null && metaSaveData.HasPurchased(requiredUnlockId);
        }

        public WeaponData ResolvePreferredWeapon(WeaponData fallbackWeapon)
        {
            EnsureLoaded();

            if (_definitionData == null || _definitionData.Unlocks == null)
            {
                return fallbackWeapon;
            }

            for (var index = _definitionData.Unlocks.Length - 1; index >= 0; index--)
            {
                var unlockDefinition = _definitionData.Unlocks[index];

                if (!_saveData.HasPurchased(unlockDefinition.UnlockId) || unlockDefinition.WeaponReward == null)
                {
                    continue;
                }

                return unlockDefinition.WeaponReward;
            }

            return fallbackWeapon;
        }

        public IReadOnlyList<StartLoadoutData> GetUnlockedStartLoadouts()
        {
            EnsureLoaded();
            var loadouts = new List<StartLoadoutData>();

            if (_definitionData == null || _definitionData.Unlocks == null)
            {
                return loadouts;
            }

            for (var index = 0; index < _definitionData.Unlocks.Length; index++)
            {
                var unlockDefinition = _definitionData.Unlocks[index];

                if (_saveData.HasPurchased(unlockDefinition.UnlockId) && unlockDefinition.StartLoadoutReward != null)
                {
                    loadouts.Add(unlockDefinition.StartLoadoutReward);
                }
            }

            return loadouts;
        }

        // Status II needs Status I first, and so on (UnlockDefinition.RequiresUnlockId).
        public bool CanBuyAfterRequirement(MetaProgressionDefinitionData.UnlockDefinition unlock)
        {
            return unlock != null && (string.IsNullOrEmpty(unlock.RequiresUnlockId) || IsUnlocked(unlock.RequiresUnlockId));
        }

        public bool TryPurchase(int index)
        {
            if (_definitionData == null || _definitionData.Unlocks == null || index < 0 || index >= _definitionData.Unlocks.Length)
            {
                return false;
            }

            var unlockDefinition = _definitionData.Unlocks[index];

            if (!CanBuyAfterRequirement(unlockDefinition) || !_saveData.TryPurchase(unlockDefinition.UnlockId, unlockDefinition.Cost))
            {
                return false;
            }

            if (SaveManager != null)
            {
                SaveManager.SaveMetaProgressionSaveData(_saveData);
            }

            ProgressionChanged?.Invoke();
            return true;
        }

        // ---- Skill tree, Ascension and Upgrades (2026-09-22) -------------------------------------
        // The Progression screen mutates the save through SkillTreeRules / UpgradeRules and then
        // calls Commit, so every rule lives in one place and this service only persists and
        // notifies.

        public MetaProgressionSaveData SaveData => EnsureLoaded();

        public int AlloyBalance => EnsureLoaded().AlloyBalance;

        public int SkillPointsAvailable => EnsureLoaded().SkillPointsAvailable;

        public int AscensionRank => EnsureLoaded().AscensionRank;

        public int ParagonLevel => EnsureLoaded().ParagonLevel;

        public SkillTreeDefinitionData ActiveSkillTree => _definitionData != null ? _definitionData.FindSkillTree(EnsureLoaded().SelectedCharacterId) : null;

        // Every card id this profile has taken at least once, for the collection quests' progress.
        public void ResolveCollectedCardIds(HashSet<string> into)
        {
            CardCollectionRecord.ResolveCollectedIds(SaveManager, into);
        }

        // Cards of the pool this profile has taken at least once.
        public int CountCollectedCards()
        {
            var cards = _definitionData != null && _definitionData.CardCollection != null ? _definitionData.CardCollection.Cards : null;

            if (cards == null)
            {
                return 0;
            }

            var collected = new HashSet<string>();
            CardCollectionRecord.ResolveCollectedIds(SaveManager, collected);
            var count = 0;

            for (var index = 0; index < cards.Length; index++)
            {
                if (cards[index] != null && collected.Contains(cards[index].CardId))
                {
                    count++;
                }
            }

            return count;
        }

        public void Commit()
        {
            var saveData = EnsureLoaded();

            // An upgrade purchase can finish a weapon's mastery quest; every purchase path ends
            // here, so this is the one check it needs.
            QuestLedger.EvaluateMastery(saveData, _definitionData);

            if (SaveManager != null)
            {
                SaveManager.SaveMetaProgressionSaveData(saveData);
            }

            ProgressionChanged?.Invoke();
        }

#if UNITY_EDITOR
        // Editor-only: lets an agent verify purchases without playing runs to earn the currency.
        public void DebugGrant(int skillPoints, int alloy)
        {
            var saveData = EnsureLoaded();
            saveData.GrantSkillPoints(skillPoints);
            saveData.GrantAlloy(alloy);
            Commit();
        }

        // Editor-only: XP as a run would pay it, so the level cap, Paragon and the Ascension ring
        // can be reached without seventy hours of play.
        public void DebugGrantExperience(int amount)
        {
            EnsureLoaded().GrantExperience(amount);
            Commit();
        }
#endif

        public void SetHasSeenTutorial(bool hasSeenTutorial)
        {
            var saveData = EnsureLoaded();

            if (saveData.HasSeenTutorial == hasSeenTutorial)
            {
                return;
            }

            saveData.SetHasSeenTutorial(hasSeenTutorial);

            if (SaveManager != null)
            {
                SaveManager.SaveMetaProgressionSaveData(saveData);
            }

            ProgressionChanged?.Invoke();
        }

        private MetaProgressionSaveData EnsureLoaded()
        {
            if (_saveData != null)
            {
                // The save manager keeps a copy of whatever was saved last, and New Run, the quest and reward
                // ledgers write through it directly; holding the first copy let a Map purchase write the class picked
                // on New Run back to the old one (0.4.2 Checkpoint B). Both managers clone the defaults, so one instance serves.
                _followDefaults ??= _definitionData != null ? _definitionData.CreateDefaultSaveData() : new MetaProgressionSaveData();
                var current = SaveManager != null ? SaveManager.LoadMetaProgressionSaveData(_followDefaults) : null;

                if (current != null)
                {
                    _saveData = current;
                }

                return _saveData;
            }

            var defaults = _definitionData != null ? _definitionData.CreateDefaultSaveData() : new MetaProgressionSaveData();
            _saveData = SaveManager != null ? SaveManager.LoadMetaProgressionSaveData(defaults) : defaults;

            // Progression.md: a content update that changes the tree grants a free respec.
            // Every class's tree, not only the selected one: a class that is not played this session
            // still gets its free respec the day its tree changes.
            var changed = false;

            for (var index = 0; _definitionData != null && _definitionData.SkillTrees != null && index < _definitionData.SkillTrees.Length; index++)
            {
                changed |= SkillTreeRules.ApplyTreeVersion(_saveData, _definitionData.SkillTrees[index]);
            }

            // Quests that can be judged from what the profile already has: bosses killed before the
            // quests existed (done, not paid again), weapons already fully upgraded and a card
            // collection already complete (both paid now - they never were).
            changed |= QuestLedger.MigrateLegacy(_saveData, _definitionData);
            changed |= QuestLedger.EvaluateMastery(_saveData, _definitionData);
            changed |= QuestLedger.EvaluateCardCollection(_saveData, _definitionData, SaveManager);

            if (changed && SaveManager != null)
            {
                SaveManager.SaveMetaProgressionSaveData(_saveData);
            }

            return _saveData;
        }
    }
}