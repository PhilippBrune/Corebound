using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Towers;
using System;
using Heartforge.Gameplay.Weapons;
using Heartforge.Settings;
using Heartforge.SaveSystem;
using UnityEngine;

namespace Heartforge.MetaProgression
{
    [CreateAssetMenu(menuName = "Heartforge/Meta Progression/Meta Progression Definition Data", fileName = "MetaProgressionDefinitionData")]
    public sealed class MetaProgressionDefinitionData : ScriptableObject
    {
        // Upgrades.md: the meta currency is Alloy. The label field is kept (not renamed) so the
        // asset keeps deserializing; its value is now "Alloy".
        [SerializeField] private string _metaCurrencyLabel = "Alloy";
        [SerializeField] private string _metaCurrencyLabelDe = "Legierung";
        [SerializeField] private int _startingCurrencyAmount;
        [SerializeField] private bool _startingTutorialSeen;

        // Owner decision 2026-09-22: Alloy comes from bosses and elites only, more for deeper
        // bosses. Skill Points no longer come from bosses at all (P3-2, 2026-09-29): every SP is paid
        // by a level or a quest, so the tree's 212 SP can be reached exactly and never exceeded. A
        // boss's first kill is a quest worth 1 SP; every kill pays an XP lump.
        //
        // Indexed by stage index - 1; stages beyond the array use its last entry.
        [SerializeField] private int[] _bossAlloyByStage = { 6, 8, 10, 12, 14 };
        [SerializeField] private int _bossFirstKillAlloy = 10;
        [SerializeField] private int _eliteKillAlloy = 1;

        [SerializeField] private UnlockDefinition[] _unlocks = Array.Empty<UnlockDefinition>();

        // Upgrades.md stat tracks and SkillTree.md's per-character trees. Hung off this asset
        // because it is the one progression asset both the main menu and the gameplay scene
        // already reference (PlayerCombatData, WaveManager, MetaProgressionService).
        [SerializeField] private UpgradeCatalogData _upgradeCatalog;
        [SerializeField] private SkillTreeDefinitionData[] _skillTrees = Array.Empty<SkillTreeDefinitionData>();

        // The items the Upgrades tab lists (Upgrades.md: "weapons then towers").
        [SerializeField] private WeaponCatalogData _upgradeWeapons;
        [SerializeField] private TowerCatalogData _upgradeTowers;

        // Every card the Records collection lists, collected or not (playtest 2026-09-29). Lives
        // here for the same reason as the catalogues above: it is the one asset the main menu
        // already holds, and the menu otherwise has no route to the gameplay card pool.
        [SerializeField] private Heartforge.Gameplay.Cards.CardPoolData _cardCollection;

        // The stages, for the boss quests: one per stage boss, titled by stage and boss name.
        [SerializeField] private Heartforge.Gameplay.Waves.StageProgressionData _stageProgression;

        // The enemy types and elite affixes the Alloy kill quests are about (A2, 2026-09-29).
        [SerializeField] private Heartforge.Gameplay.Enemies.EnemyData[] _questEnemies = Array.Empty<Heartforge.Gameplay.Enemies.EnemyData>();
        [SerializeField] private Heartforge.Gameplay.Enemies.EnemyEliteModifierData[] _questEliteAffixes = Array.Empty<Heartforge.Gameplay.Enemies.EnemyEliteModifierData>();

        public Heartforge.Gameplay.Enemies.EnemyData[] QuestEnemies => _questEnemies;

        // STORY_2026-09-30. Hung off this asset because both the main menu (premise, Core Logs,
        // credits) and the run (the Core's lines, the ending) already reference it.
        [SerializeField] private Heartforge.Story.StoryData _story;

        public Heartforge.Story.StoryData Story => _story;

        // CHARACTER_CLASSES_2026-09-30: the playable classes, in the order the class select shows.
        [SerializeField] private CharacterData[] _characters = Array.Empty<CharacterData>();

        public CharacterData[] Characters => _characters;

        public CharacterData FindCharacter(string characterId)
        {
            for (var index = 0; _characters != null && index < _characters.Length; index++)
            {
                if (_characters[index] != null && _characters[index].CharacterId == characterId)
                {
                    return _characters[index];
                }
            }

            return _characters != null && _characters.Length > 0 ? _characters[0] : null;
        }

        public Heartforge.Gameplay.Enemies.EnemyEliteModifierData[] QuestEliteAffixes => _questEliteAffixes;

        public string MetaCurrencyLabel => Heartforge.UI.LocalizationService.Resolve(_metaCurrencyLabel, _metaCurrencyLabelDe);

        public Heartforge.Gameplay.Waves.StageProgressionData StageProgression => _stageProgression;

        public int BossFirstKillAlloy => Mathf.Max(0, _bossFirstKillAlloy);

        public int EliteKillAlloy => Mathf.Max(0, _eliteKillAlloy);

        public UnlockDefinition[] Unlocks => _unlocks;

        public UpgradeCatalogData UpgradeCatalog => _upgradeCatalog;

        public SkillTreeDefinitionData[] SkillTrees => _skillTrees;

        public WeaponCatalogData UpgradeWeapons => _upgradeWeapons;

        public Heartforge.Gameplay.Cards.CardPoolData CardCollection => _cardCollection;

        public TowerCatalogData UpgradeTowers => _upgradeTowers;

        // A weapon is locked only if some unlock grants it and that unlock is not bought.
        // One definition of "owned", shared with the New Run panel: a weapon is available when
        // nothing gates it, or when its licence has been bought. Licences added 2026-09-22 carry no
        // WeaponReward reference and are matched by id convention instead, which the old
        // reward-only lookup here missed - it reported Railgun, Nova and Launcher as unlocked and
        // offered their upgrade tracks before the weapon could appear in a run.
        public bool IsWeaponUnlocked(MetaProgressionSaveData saveData, WeaponData weapon)
        {
            return StartWeaponOptions.IsAvailable(weapon, saveData, this);
        }

        public UnlockDefinition FindUnlock(string unlockId)
        {
            return _unlocks == null || string.IsNullOrEmpty(unlockId) ? null : Array.Find(_unlocks, unlock => unlock != null && unlock.UnlockId == unlockId);
        }

        public UnlockDefinition FindUnlockFor(WeaponData weapon, TowerData tower)
        {
            if (_unlocks == null)
            {
                return null;
            }

            for (var index = 0; index < _unlocks.Length; index++)
            {
                var unlock = _unlocks[index];

                var weaponByConvention = weapon != null && unlock != null && unlock.UnlockId == "unlock_" + weapon.WeaponId;

                if (unlock != null && ((weapon != null && unlock.WeaponReward == weapon) || weaponByConvention || (tower != null && unlock.TowerReward == tower)))
                {
                    return unlock;
                }
            }

            return null;
        }

        public SkillTreeDefinitionData FindSkillTree(string characterId)
        {
            if (_skillTrees == null || _skillTrees.Length == 0)
            {
                return null;
            }

            for (var index = 0; index < _skillTrees.Length; index++)
            {
                if (_skillTrees[index] != null && _skillTrees[index].CharacterId == characterId)
                {
                    return _skillTrees[index];
                }
            }

            return _skillTrees[0];
        }

        public int ResolveBossAlloy(int stageIndex)
        {
            return ResolveByStage(_bossAlloyByStage, stageIndex);
        }

        // Weapon slots 5 and 6 (WeaponLoadout.md) are Alloy unlocks; this counts how many the
        // save has bought.
        public int CountPurchasedWeaponSlots(MetaProgressionSaveData saveData)
        {
            if (saveData == null || _unlocks == null)
            {
                return 0;
            }

            var count = 0;

            for (var index = 0; index < _unlocks.Length; index++)
            {
                if (_unlocks[index] != null && _unlocks[index].WeaponSlotReward > 0 && saveData.HasPurchased(_unlocks[index].UnlockId))
                {
                    count += _unlocks[index].WeaponSlotReward;
                }
            }

            return count;
        }

        public MetaProgressionSaveData CreateDefaultSaveData()
        {
            var saveData = new MetaProgressionSaveData();
            saveData.SetStartingAlloy(_startingCurrencyAmount);
            saveData.SetHasSeenTutorial(_startingTutorialSeen);
            return saveData;
        }

        private static int ResolveByStage(int[] values, int stageIndex)
        {
            if (values == null || values.Length == 0)
            {
                return 0;
            }

            return Mathf.Max(0, values[Mathf.Clamp(stageIndex - 1, 0, values.Length - 1)]);
        }

        [Serializable]
        public sealed class UnlockDefinition
        {
            [SerializeField] private string _unlockId;
            [SerializeField] private string _title;
            [SerializeField] private string _summary;

            // German per entry (round 4, 2026-11-30: the shelf showed English titles in German), set in the asset.
            [SerializeField] private string _titleDe;
            [SerializeField] private string _summaryDe;
            [SerializeField] private int _cost = 3;
            [SerializeField] private string _targetSystem = "Cards";
            [SerializeField] private WeaponData _weaponReward;
            [SerializeField] private TowerData _towerReward;
            [SerializeField] private CardData _cardReward;
            [SerializeField] private StartLoadoutData _startLoadoutReward;

            // Number of extra weapon slots this unlock grants (WeaponLoadout.md slots 5 and 6).
            [SerializeField] private int _weaponSlotReward;

            // Playtest 0.2.4 (Status I / Status II): an unlock that can only be bought after another.
            [SerializeField] private string _requiresUnlockId;

            public string RequiresUnlockId => _requiresUnlockId ?? string.Empty;

            public string UnlockId => _unlockId;

            public string Title => Heartforge.UI.LocalizationService.Resolve(_title, _titleDe);

            public string Summary => Heartforge.UI.LocalizationService.Resolve(_summary, _summaryDe);

            public int Cost => _cost;

            public string TargetSystem => Heartforge.UI.LocalizationService.Resolve(_targetSystem, TargetSystemDe(_targetSystem));

            private static string TargetSystemDe(string system)
            {
                switch (system)
                {
                    case "Weapons": return "Waffen";
                    case "Towers": return "Türme";
                    case "Cards": return "Karten";
                    case "Start Loadout": return "Startausrüstung";
                    default: return null;
                }
            }

            public WeaponData WeaponReward => _weaponReward;

            public TowerData TowerReward => _towerReward;

            public CardData CardReward => _cardReward;

            public StartLoadoutData StartLoadoutReward => _startLoadoutReward;

            public int WeaponSlotReward => Mathf.Max(0, _weaponSlotReward);
        }
    }
}