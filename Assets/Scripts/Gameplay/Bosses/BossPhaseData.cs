using Heartforge.Gameplay.Waves;
using UnityEngine;

namespace Heartforge.Gameplay.Bosses
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Bosses/Boss Phase Data", fileName = "BossPhaseData")]
    public sealed class BossPhaseData : ScriptableObject
    {
        // Shown on the boss bar, so it is a name, not an id (Stages 2-5 read "ReactorSentinel P1"
        // until 2026-10-07).
        [SerializeField] private string _phaseLabel = "Phase";
        [SerializeField] private string _phaseLabelDe = "Phase";
        [SerializeField] [Range(0f, 1f)] private float _triggerHealthNormalized = 1f;
        [SerializeField] private BossAttackPatternData _attackPatternData;
        [SerializeField] private SpawnGroupData[] _helperSpawnGroups;

        // The phase's signature move beside its base pattern (BOSS_ATTACKS_2026-11-04).
        [SerializeField] private BossSignatureKind _signatureAttack = BossSignatureKind.None;
        [SerializeField] private float _signatureCooldownSeconds = 7.5f;

        // Scrap Golems: who drops on the marked spots. Flash Freeze: the adds it calls as the veil starts.
        [SerializeField] private SpawnGroupData _signatureSpawnGroup;

        // BOSS_HELPERS §3.2: one group per step, rotating, at the farthest open gate; 0 s = off.
        [SerializeField] private SpawnGroupData[] _reinforcementGroups;
        [SerializeField] private float _reinforcementIntervalSeconds = 20f;
        [SerializeField] private int _reinforcementCap = 8;

        public SpawnGroupData[] ReinforcementGroups => _reinforcementGroups;

        public float ReinforcementIntervalSeconds => _reinforcementIntervalSeconds;

        public int ReinforcementCap => _reinforcementCap;

        public BossSignatureKind SignatureAttack => _signatureAttack;

        public float SignatureCooldownSeconds => Mathf.Max(2f, _signatureCooldownSeconds);

        public SpawnGroupData SignatureSpawnGroup => _signatureSpawnGroup;

        public string PhaseLabel => Heartforge.UI.LocalizationService.Resolve(_phaseLabel, _phaseLabelDe);

        public float TriggerHealthNormalized => _triggerHealthNormalized;

        public BossAttackPatternData AttackPatternData => _attackPatternData;

        public SpawnGroupData[] HelperSpawnGroups => _helperSpawnGroups;
    }
}