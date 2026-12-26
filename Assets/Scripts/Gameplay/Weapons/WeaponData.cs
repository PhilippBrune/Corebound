using System;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using UnityEngine;

namespace Heartforge.Gameplay.Weapons
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Weapons/Weapon Data", fileName = "WeaponData")]
    public sealed class WeaponData : ScriptableObject
    {
        [SerializeField] private string _weaponId = "weapon_default";
        [SerializeField] private string _displayName = "Weapon";

        // One or two characters for the HUD slot tile when the weapon has no icon. With nine
        // weapons the first letter is no longer unique (Spread / Scorcher / Scatter Launcher).
        [SerializeField] private string _shortLabel = string.Empty;
        [SerializeField] [TextArea(2, 3)] private string _summary = string.Empty;
        [SerializeField] private WeaponAttackPatternData _attackPattern;
        [SerializeField] private DamageProfileData _damageProfile;
        [SerializeField] private ProjectileData _projectile;
        [SerializeField] private WeaponAimAssistProfile _aimAssistProfile = WeaponAimAssistProfile.Medium;

        // Optional. When unset the weapon still fires; it just has no distinct fire/crit cue and
        // no icon, which is exactly how every weapon behaved before WeaponPresentationData existed.
        [SerializeField] private WeaponPresentationData _presentation;

        // WeaponLoadout.md: shop pricing, the sell value's basis, and the Set Bonus ladder that
        // gives this archetype its own identity when duplicated. Authored per weapon; never
        // defined centrally in code.
        [SerializeField] private CardRarity _rarity = CardRarity.Common;
        [SerializeField] private int _basePurchaseCost = 14;
        [SerializeField] private WeaponSetBonusData[] _setBonuses = Array.Empty<WeaponSetBonusData>();

        // Rules that define the archetype itself rather than reward duplicates - Nova's ring,
        // the Launcher's burst, the Railgun's crit chance. Same targets and stacking as Set Bonus
        // effects, applied to every copy from the first.
        [SerializeField] private WeaponBonusEffect[] _innateEffects = Array.Empty<WeaponBonusEffect>();

        // Localised name and summary, for the weapons added 2026-09-22 (older assets carry only
        // English and keep resolving to it).
        [SerializeField] private string _displayNameDe = string.Empty;
        [SerializeField] [TextArea(2, 3)] private string _summaryDe = string.Empty;

        public string WeaponId => _weaponId;

        public string DisplayName => Heartforge.UI.LocalizationService.Resolve(_displayName, _displayNameDe);

        public string ShortLabel => !string.IsNullOrWhiteSpace(_shortLabel)
            ? _shortLabel
            : (string.IsNullOrEmpty(_displayName) ? "?" : _displayName.Substring(0, 1));

        public string Summary => Heartforge.UI.LocalizationService.Resolve(_summary, _summaryDe);

        public WeaponAttackPatternData AttackPattern => _attackPattern;

        public DamageProfileData DamageProfile => _damageProfile;

        public ProjectileData Projectile => _projectile;

        public WeaponAimAssistProfile AimAssistProfile => _aimAssistProfile;

        public WeaponPresentationData Presentation => _presentation;

        public CardRarity Rarity => _rarity;

        public int BasePurchaseCost => Mathf.Max(1, _basePurchaseCost);

        public WeaponSetBonusData[] SetBonuses => _setBonuses;

        public WeaponBonusEffect[] InnateEffects => _innateEffects;

        // PLAYTEST_2026-12-22 U4/U6: a weapon that applies a status by itself (Scorcher, Cryo Lance, Shredder,
        // Arc Caster) never crits; its strength is the status. A class or card chance does not count.
        public bool IsStatusWeapon
        {
            get
            {
                return (_damageProfile != null && _damageProfile.ApplyStatusEffect) || InnateStatus.HasValue;
            }
        }

        // The status chance built into the weapon (Shredder: BleedChance, Arc Caster: ShockChance).
        public WeaponModifierTarget? InnateStatus
        {
            get
            {
                for (var index = 0; _innateEffects != null && index < _innateEffects.Length; index++)
                {
                    var target = _innateEffects[index].Target;

                    if (_innateEffects[index].Value > 0f && (target == WeaponModifierTarget.BleedChance
                        || target == WeaponModifierTarget.ShockChance || target == WeaponModifierTarget.PoisonChance))
                    {
                        return target;
                    }
                }

                return null;
            }
        }
    }
}