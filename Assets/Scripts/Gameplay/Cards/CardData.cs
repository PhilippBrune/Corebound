using Heartforge.Gameplay.Weapons;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Cards
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Cards/Card Data", fileName = "CardData")]
    public sealed class CardData : ScriptableObject
    {
        [SerializeField] private string _cardId = "card_default";
        [SerializeField] private string _displayName = "Card";
        [SerializeField] private string _displayNameDe = string.Empty;
        [SerializeField] [TextArea(2, 3)] private string _description = string.Empty;
        [SerializeField] [TextArea(2, 3)] private string _descriptionDe = string.Empty;
        [SerializeField] private CardRarity _rarity = CardRarity.Common;
        [SerializeField] private string _requiredUnlockId = string.Empty;
        [SerializeField] private CardTagType[] _tags;
        [SerializeField] private CardEffectData[] _effects;

        // Weapons.md's modifier hooks. CardEffectData covers the three flat multipliers that
        // predate it; these assets are how a card reaches Crit, Crit damage, Multishot or Status
        // chance, and how a modifier can be scoped to one weapon id.
        [SerializeField] private WeaponModifierData[] _weaponModifiers;
        [SerializeField] private bool _stackable;

        // Slice 17 (0.3.0): a unique card is held at most once and is no longer offered once held
        // (the Scrap cards, ScrapCardRules). A new field rather than _stackable, which 88 assets author
        // without anyone having meant it.
        [SerializeField] private bool _unique;

        // The face's line for a card whose effect is code, not effect data (the Scrap cards).
        [SerializeField] private string _shortLine = string.Empty;
        [SerializeField] private string _shortLineDe = string.Empty;

        // Weapons.md, Acquisition: weapons are offered the same ways cards are. A card with a
        // weapon here is not a passive - picking it equips the weapon (at this card's rarity as its
        // tier) instead of joining the selected cards.
        [SerializeField] private WeaponData _grantedWeapon;

        // PLAYTEST_2026-12-22 R1.4: offered only while the hand has a source of these statuses (StatusSources),
        // _needsStatusCount of them; 0 means all.
        [SerializeField] private StatusSourceFlags _needsStatuses;
        [SerializeField] private int _needsStatusCount;

        // 0.4.4 G4: offered only while the hand holds this weapon (the mine charges).
        [SerializeField] private WeaponData _requiresWeapon;

        public WeaponData RequiresWeapon => _requiresWeapon;

        // PLAYTEST_2026-12-22 U9 / E10 (0.4.2 D2): a "per card" legendary. Its effects count once per other held
        // card carrying any of these tags (copies count, per-card legendaries never), up to _perCardCap; with none
        // held it does nothing (CardService.PerCardCount).
        [SerializeField] private CardTagType[] _perCardOfTags;
        [SerializeField] private int _perCardCap = 10;

        public string CardId => _cardId;

        public bool ScalesPerCard => _perCardOfTags != null && _perCardOfTags.Length > 0;

        public CardTagType[] PerCardOfTags => _perCardOfTags;

        public int PerCardCap => Mathf.Max(0, _perCardCap);

        public StatusSourceFlags NeedsStatuses => _needsStatuses;

        public int NeedsStatusCount => _needsStatusCount;

        public string DisplayName => LocalizationService.Resolve(_displayName, _displayNameDe);

        public string Description => LocalizationService.Resolve(_description, _descriptionDe);

        public CardRarity Rarity => _rarity;

        public WeaponData GrantedWeapon => _grantedWeapon;

        public bool IsWeaponCard => _grantedWeapon != null;

        public string RequiredUnlockId => _requiredUnlockId;

        // Authored per Docs/Specs/Cards_and_Relics.md's synergy/archetype system. Drawn as icons on the
        // card, and since 2026-09-30 read by CardService's offer weighting
        // (CardOfferData.TagAffinity), so a card's tags are part of how often it is offered.
        public CardTagType[] Tags => _tags;

        public bool HasTag(CardTagType tag) => _tags != null && System.Array.IndexOf(_tags, tag) >= 0;

        // A class card (CHARACTER_CLASSES_2026-09-30) is only ever offered to that class, and does
        // not count towards the collection quests, which one class alone could never finish.
        [SerializeField] private string _requiredCharacterId = string.Empty;

        public string RequiredCharacterId => _requiredCharacterId;

        public bool IsClassCard => !string.IsNullOrEmpty(_requiredCharacterId);

        // Offered in co-op runs only: CardService.CanOfferCard asks this, so a solo profile can never take one.
        public bool IsCoopOnly => HasTag(CardTagType.Team);

        // What the collection quests and the Records counter count.
        public bool CountsForCollection => !IsClassCard && !IsCoopOnly;

        public CardEffectData[] Effects => _effects;

        public WeaponModifierData[] WeaponModifiers => _weaponModifiers;

        // Owner decision 2026-09-21: "all selected cards can stack". The per-card opt-in is kept
        // as data so a future card can deliberately be unique, but it no longer gates anything -
        // every card is stackable unless this is explicitly turned back into a real check. Leaving
        // the field in place rather than deleting it keeps the 30 authored card assets loading
        // unchanged and makes the decision reversible in one line.
        // Since 2026-12-07 the exception is _unique, not _stackable.
        public bool Stackable => !_unique;

        public string ShortLine => LocalizationService.Resolve(_shortLine, _shortLineDe);

        // The authored value, kept for tooling and for a future per-card exception.
        public bool AuthoredStackable => _stackable;
    }
}