using Heartforge.Gameplay.Combat;
using UnityEngine;

namespace Heartforge.Gameplay.Bosses
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Bosses/Boss Data", fileName = "BossData")]
    public sealed class BossData : ScriptableObject
    {
        [SerializeField] private string _bossId = "boss_stage1";
        [SerializeField] private string _displayName = "Stage Boss";
        // Owner 2026-12-05: boss names are translated like the weapons, not kept as proper names.
        [SerializeField] private string _displayNameDe = "Stage-Boss";
        [SerializeField] private float _moveSpeed = 1.45f;
        [SerializeField] private Sprite _sprite;
        [SerializeField] private CombatTargetData _combatTargetData;
        [SerializeField] private HitReactionData _hitReactionData;
        [SerializeField] private StatusEffectData[] _statusDefinitions;
        [SerializeField] private BossPhaseData[] _phases;
        [SerializeField] private BossRewardData _bossRewardData;
        [SerializeField] private Color _debugColor = new Color(0.9f, 0.25f, 0.25f, 1f);

        public string BossId => _bossId;

        public string DisplayName => Heartforge.UI.LocalizationService.Resolve(_displayName, _displayNameDe);

        public float MoveSpeed => _moveSpeed;

        public Sprite Sprite => _sprite;

        public CombatTargetData CombatTargetData => _combatTargetData;

        public HitReactionData HitReactionData => _hitReactionData;

        public StatusEffectData[] StatusDefinitions => _statusDefinitions;

        public BossPhaseData[] Phases => _phases;

        public BossRewardData BossRewardData => _bossRewardData;

        public Color DebugColor => _debugColor;
    }
}