using UnityEngine;

namespace Heartforge.Gameplay.Relics
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Relics/Relic Pool Data", fileName = "RelicPoolData")]
    public sealed class RelicPoolData : ScriptableObject
    {
        [SerializeField] private RelicData[] _relics;

        public RelicData[] Relics => _relics;
    }
}
