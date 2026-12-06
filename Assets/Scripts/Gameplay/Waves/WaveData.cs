using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Waves/Wave Data", fileName = "WaveData")]
    public sealed class WaveData : ScriptableObject
    {
        [SerializeField] private string _waveId = "wave_01";
        [SerializeField] private string _displayLabel = "Wave 1";
        [SerializeField] private string _displayLabelDe = "Welle 1";
        [SerializeField] private SpawnGroupData[] _spawnGroups;
        [SerializeField] private WaveModifierData _modifierData;
        [SerializeField] private WaveRewardData _waveRewardData;

        public string WaveId => _waveId;

        // CLOSED_TOPICS §C 3.0b: the wave plate in German too.
        public string DisplayLabel => Heartforge.UI.LocalizationService.Resolve(_displayLabel, _displayLabelDe);

        public SpawnGroupData[] SpawnGroups => _spawnGroups;

        public WaveModifierData ModifierData => _modifierData;

        public WaveRewardData WaveRewardData => _waveRewardData;
    }
}