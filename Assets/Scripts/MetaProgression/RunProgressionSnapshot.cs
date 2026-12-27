using System.Collections.Generic;
using Heartforge.SaveSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Heartforge.MetaProgression
{
    // Everything permanent that shapes a run, resolved once when the run's scene starts and then
    // frozen (Progression.md: "read at run start and frozen for the run's duration"; Progression.md: the
    // same). Gameplay code reads this and never the save, so nothing bought in a menu - and
    // nothing earned mid-run, like the Skill Points from a boss kill - can change a run in
    // progress.
    //
    // Composition order (Progression.md, Progression.md): base -> skills and upgrades (here) -> weapon
    // set bonuses -> in-run cards. Callers multiply these in before the card modifiers.
    public sealed class RunProgressionSnapshot
    {
        public const int MaxWeaponSlots = 6;

        private static RunProgressionSnapshot _current;
        private static int _capturedSceneHandle = int.MinValue;

        private RunProgressionSnapshot(SkillModifierSnapshot skills, UpgradeSnapshot upgrades, int weaponSlotCount, string characterId, CharacterData character = null)
        {
            Skills = skills;
            Upgrades = upgrades;
            WeaponSlotCount = weaponSlotCount;
            CharacterId = characterId;
            Character = character;
        }

        public static RunProgressionSnapshot Empty { get; } = new RunProgressionSnapshot(new SkillModifierSnapshot(), UpgradeSnapshot.Empty, 1, MetaProgressionSaveData.DefaultCharacterId);

        // Falls back to an empty snapshot, never null: an isolated test scene without a save
        // manager simply plays with no permanent progression.
        // A snapshot from the previous run's scene is never handed out: until this scene captures
        // its own, readers get Empty.
        public static RunProgressionSnapshot Current =>
            _current != null && _capturedSceneHandle == SceneManager.GetActiveScene().handle ? _current : Empty;

        public SkillModifierSnapshot Skills { get; }

        public UpgradeSnapshot Upgrades { get; }

        public int WeaponSlotCount { get; }

        public string CharacterId { get; }

        // The class this run is played as (CHARACTER_CLASSES_2026-09-30); null in a scene without
        // a class catalogue, where everything behaves as the Vanguard always did.
        public CharacterData Character { get; }

        // Several skill rules fire "once per stage" (Second Wind, Last Bastion, Forward
        // Foundations, Field Repair). WaveManager reports the stage it is on; each rule asks here
        // whether it may fire, which also consumes it for the rest of that stage.
        private readonly Dictionary<string, int> _ruleConsumedOnStage = new Dictionary<string, int>();

        public int StageIndex { get; private set; } = 1;

        public void SetStage(int stageIndex)
        {
            stageIndex = Mathf.Max(1, stageIndex);

            // Endless plays the same stage numbers again every round: a new stage starts with every rule unused.
            if (stageIndex != StageIndex)
            {
                _ruleConsumedOnStage.Clear();
            }

            StageIndex = stageIndex;

            if (Heartforge.Gameplay.Combat.RepairState.FieldRepairStage != stageIndex)
            {
                Heartforge.Gameplay.Combat.RepairState.FieldRepairStage = 0;
            }
        }

        public bool IsRuleAvailableThisStage(string ruleKey)
        {
            return !_ruleConsumedOnStage.TryGetValue(ruleKey, out var stage) || stage != StageIndex;
        }

        public bool TryConsumeOncePerStage(string ruleKey)
        {
            if (!IsRuleAvailableThisStage(ruleKey))
            {
                return false;
            }

            _ruleConsumedOnStage[ruleKey] = StageIndex;
            return true;
        }

        // Co-op (MULTIPLAYER step 1): a guest's own class from the same profile - that class's skill
        // tree and the shared Upgrades. Never cached: Current stays P1's.
        public static RunProgressionSnapshot CaptureFor(ISaveManager saveManager, MetaProgressionDefinitionData definition, string characterId)
        {
            if (saveManager == null || definition == null)
            {
                return Empty;
            }

            var save = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
            var id = string.IsNullOrEmpty(characterId) ? save.SelectedCharacterId : characterId;
            var skills = SkillTreeRules.BuildSnapshot(save, definition.FindSkillTree(id));
            var slots = 1
                + (save.HasClearedAnyStage ? 1 : 0)
                + Mathf.RoundToInt(skills[SkillEffectTarget.WeaponSlots])
                + definition.CountPurchasedWeaponSlots(save);
            return new RunProgressionSnapshot(skills, UpgradeSnapshot.Build(save, definition.UpgradeCatalog), Mathf.Clamp(slots, 1, MaxWeaponSlots), id, definition.FindCharacter(id));
        }

        // Idempotent per scene load: the first caller in a freshly loaded gameplay scene resolves
        // the snapshot, everyone after it in that scene gets the same one. A new run always loads
        // the scene again, so it always gets a fresh capture.
        public static RunProgressionSnapshot Capture(ISaveManager saveManager, MetaProgressionDefinitionData definition)
        {
            var sceneHandle = SceneManager.GetActiveScene().handle;

            if (_current != null && _capturedSceneHandle == sceneHandle)
            {
                return _current;
            }

            // Without a save or a definition there is nothing to capture - and caching Empty here
            // would freeze the whole scene on it, so a caller that does have the definition (the
            // player, WaveManager) and runs later would be ignored. Which Awake runs first is not
            // something this may depend on.
            if (saveManager == null || definition == null)
            {
                return Empty;
            }

            _capturedSceneHandle = sceneHandle;

            var save = saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
            var tree = definition.FindSkillTree(save.SelectedCharacterId);
            var skills = SkillTreeRules.BuildSnapshot(save, tree);
            var upgrades = UpgradeSnapshot.Build(save, definition.UpgradeCatalog);

            // Weapons.md slot sources: 1 at start, +1 once any stage has ever been cleared,
            // +1 each from two Combat key nodes, +1 each from two Alloy unlocks.
            var slots = 1
                + (save.HasClearedAnyStage ? 1 : 0)
                + Mathf.RoundToInt(skills[SkillEffectTarget.WeaponSlots])
                + definition.CountPurchasedWeaponSlots(save);

            _current = new RunProgressionSnapshot(skills, upgrades, Mathf.Clamp(slots, 1, MaxWeaponSlots), save.SelectedCharacterId, definition.FindCharacter(save.SelectedCharacterId));
            Debug.Log("[Progression] Run snapshot: " + _current.WeaponSlotCount + " weapon slot(s), "
                + save.SkillNodeRanks.Count + " skill node(s), " + save.UpgradeRanks.Count + " upgrade rank(s), ascension " + save.AscensionRank + ".");
            return _current;
        }
    }
}
