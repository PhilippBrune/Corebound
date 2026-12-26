using Heartforge.Gameplay.Combat;
using UnityEngine;

namespace Heartforge.Gameplay.Enemies
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Enemies/Enemy Data", fileName = "EnemyData")]
    public sealed class EnemyData : ScriptableObject
    {
        [SerializeField] private string _enemyId = "enemy_default";
        [SerializeField] private string _displayName = "Enemy";
        [SerializeField] private Sprite _sprite;
        [SerializeField] private EnemyBehaviourData _behaviourData;
        [SerializeField] private EnemyAttackData _attackData;
        [SerializeField] private EnemyRewardData _rewardData;
        [SerializeField] private CombatTargetData _combatTargetData;
        [SerializeField] private HitReactionData _hitReactionData;
        [SerializeField] private StatusEffectData[] _statusDefinitions;
        // Multiplied into the alive colour even when a real sprite is present, which _debugColor
        // is not - that one only applies to the no-art fallback square. This is how a role that
        // shares placeholder art with another role still reads as a different enemy on screen.
        // White is the neutral value, so every existing asset is unaffected.
        [SerializeField] private Color _spriteTint = Color.white;
        [SerializeField] private Color _debugColor = new Color(1f, 0.4f, 0.4f, 1f);

        // ENEMY_REWORK E6: the Splitter's children, spawned where it died; null for every other enemy.
        [SerializeField] private EnemyData _splitsInto;
        [SerializeField] private int _splitCount = 2;
        // STAGE_AUDIO §3.3: this type's death and attack-start cues; an empty death cue plays the shared one.
        [SerializeField] private Heartforge.Audio.AudioCueData _deathCue;
        [SerializeField] private Heartforge.Audio.AudioCueData _attackCue;

        public string EnemyId => _enemyId;

        public string DisplayName => _displayName;

        public Sprite Sprite => _sprite;

        public EnemyBehaviourData BehaviourData => _behaviourData;

        public EnemyAttackData AttackData => _attackData;

        public EnemyRewardData RewardData => _rewardData;

        public CombatTargetData CombatTargetData => _combatTargetData;

        public HitReactionData HitReactionData => _hitReactionData;

        public StatusEffectData[] StatusDefinitions => _statusDefinitions;

        public Color SpriteTint => _spriteTint;

        public Color DebugColor => _debugColor;

        public EnemyData SplitsInto => _splitsInto;

        public int SplitCount => Mathf.Max(0, _splitCount);

        public Heartforge.Audio.AudioCueData DeathCue => _deathCue;

        public Heartforge.Audio.AudioCueData AttackCue => _attackCue;
    }
}