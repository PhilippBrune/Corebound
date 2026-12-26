using UnityEngine;

namespace Heartforge.MetaProgression
{
    [CreateAssetMenu(menuName = "Heartforge/Meta Progression/Start Loadout Data", fileName = "StartLoadoutData")]
    public sealed class StartLoadoutData : ScriptableObject
    {
        [SerializeField] private string _loadoutId = "loadout_default";
        [SerializeField] private string _displayName = "Loadout";
        [SerializeField] [TextArea(2, 3)] private string _summary = string.Empty;
        [SerializeField] private string _startingWeaponId = string.Empty;
        [SerializeField] private string[] _startingTowerIds;
        [SerializeField] private string[] _startingCardIds;

        // R1.1 (PLAYTEST_2026-12-22): the Engineer Start Package predates classes and built its Support
        // Tower in every class's run. Empty = every class.
        [SerializeField] private string _characterId = string.Empty;

        public string LoadoutId => _loadoutId;

        // The last unlocked loadout made for this class (or for every class); null when none is.
        public static StartLoadoutData PickFor(System.Collections.Generic.IReadOnlyList<StartLoadoutData> unlocked, string classId)
        {
            for (var index = unlocked != null ? unlocked.Count - 1 : -1; index >= 0; index--)
            {
                var loadout = unlocked[index];

                if (loadout != null && (string.IsNullOrEmpty(loadout._characterId) || loadout._characterId == classId))
                {
                    return loadout;
                }
            }

            return null;
        }

        public string DisplayName => _displayName;

        public string Summary => _summary;

        public string StartingWeaponId => _startingWeaponId;

        public string[] StartingTowerIds => _startingTowerIds;

        public string[] StartingCardIds => _startingCardIds;
    }
}