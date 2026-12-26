using Heartforge.Gameplay.Cards;
using UnityEngine;

namespace Heartforge.Gameplay.Relics
{
    // Cards_and_Relics.md: "Relics nutzen dieselbe Modifier- und Event-Architektur wie Cards" - _effects
    // deliberately reuses CardEffectData (the same asset type Cards use) instead of a parallel
    // RelicEffectData class, so a Relic applies through the exact same CardModifierSnapshot pass
    // as a Card, just tracked in its own selected-list so Relic count doesn't affect Card-specific
    // UI/counting logic (e.g. CardOfferData.LegendaryMinimumSelectedCards).
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Relics/Relic Data", fileName = "RelicData")]
    public sealed class RelicData : ScriptableObject
    {
        [SerializeField] private string _relicId = "relic_default";
        [SerializeField] private string _displayName = "Relic";
        [SerializeField] private string _displayNameDe = string.Empty;
        [SerializeField] [TextArea(2, 3)] private string _description = string.Empty;
        [SerializeField] [TextArea(2, 3)] private string _descriptionDe = string.Empty;
        [SerializeField] private CardEffectData[] _effects;
        [SerializeField] private string _requiredUnlockId = string.Empty;

        // 0.4.2 D1 (PLAYTEST_2026-12-22 U7): a status relic that brings no source of its own is offered only while the
        // hand has _needsStatusCount of these (0 = all), CardData's rule (StatusSources.Satisfies).
        [SerializeField] private StatusSourceFlags _needsStatuses;
        [SerializeField] private int _needsStatusCount;

        // Same hook CardData carries, so a relic reaches Crit/Multishot without a special case -
        // Weapons.md: "Card- und Tower-Effekte können Weapons ohne Sonderfälle modifizieren."
        [SerializeField] private Heartforge.Gameplay.Weapons.WeaponModifierData[] _weaponModifiers;

        // Evolving relics: _effects above is the starting effect set. Once CardService's tracked
        // counter for _evolutionCondition reaches _evolutionThreshold, the relic permanently
        // switches to _evolvedEffects instead (CardService.RebuildModifierSnapshot picks one or
        // the other per relic, keyed by RelicId in RunSaveData's EvolvedRelicIds). Leaving
        // _evolutionCondition at None (the default) makes a relic non-evolving, exactly like the
        // first 10 relics shipped before this field existed.
        [SerializeField] private RelicEvolutionCondition _evolutionCondition = RelicEvolutionCondition.None;
        [SerializeField] private int _evolutionThreshold;
        [SerializeField] private string _evolvedDisplayName = string.Empty;
        [SerializeField] private string _evolvedDisplayNameDe = string.Empty;
        [SerializeField] [TextArea(2, 3)] private string _evolvedDescription = string.Empty;
        [SerializeField] [TextArea(2, 3)] private string _evolvedDescriptionDe = string.Empty;
        [SerializeField] private CardEffectData[] _evolvedEffects;

        public string RelicId => _relicId;

        // CLOSED_TOPICS §C 3.0b: German beside each text (set in every relic asset; empty falls back).
        public string DisplayName => Heartforge.UI.LocalizationService.Resolve(_displayName, _displayNameDe);

        public string Description => Heartforge.UI.LocalizationService.Resolve(_description, _descriptionDe);

        public CardEffectData[] Effects => _effects;

        public string RequiredUnlockId => _requiredUnlockId;

        public StatusSourceFlags NeedsStatuses => _needsStatuses;

        public int NeedsStatusCount => _needsStatusCount;

        public Heartforge.Gameplay.Weapons.WeaponModifierData[] WeaponModifiers => _weaponModifiers;

        public RelicEvolutionCondition EvolutionCondition => _evolutionCondition;

        public int EvolutionThreshold => _evolutionThreshold;

        public string EvolvedDisplayName => !string.IsNullOrWhiteSpace(_evolvedDisplayName)
            ? Heartforge.UI.LocalizationService.Resolve(_evolvedDisplayName, _evolvedDisplayNameDe)
            : DisplayName;

        public string EvolvedDescription => !string.IsNullOrWhiteSpace(_evolvedDescription)
            ? Heartforge.UI.LocalizationService.Resolve(_evolvedDescription, _evolvedDescriptionDe)
            : Description;

        public CardEffectData[] EvolvedEffects => _evolvedEffects;

        public bool IsEvolving => _evolutionCondition != RelicEvolutionCondition.None && _evolvedEffects != null && _evolvedEffects.Length > 0;
    }
}
