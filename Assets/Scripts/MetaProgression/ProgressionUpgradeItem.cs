using System.Collections.Generic;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Weapons;

namespace Heartforge.MetaProgression
{
    // One weapon or tower on the Upgrades tab (0.4.4 G10). Row is its own row in the controller's list; its
    // TrackCount tracks are the rows right after it.
    public readonly struct ProgressionUpgradeItem
    {
        public ProgressionUpgradeItem(string name, WeaponData weapon, TowerData tower, int row, int trackCount, int bought, int total, int buyable, bool unlocked)
        {
            Name = name;
            Weapon = weapon;
            Tower = tower;
            Row = row;
            TrackCount = trackCount;
            Bought = bought;
            Total = total;
            Buyable = buyable;
            Unlocked = unlocked;
        }

        public string Name { get; }

        public WeaponData Weapon { get; }

        public TowerData Tower { get; }

        public int Row { get; }

        public int TrackCount { get; }

        // Ranks over all tracks.
        public int Bought { get; }

        public int Total { get; }

        // Tracks whose next rank can be paid right now.
        public int Buyable { get; }

        public bool Unlocked { get; }

        // The item a row belongs to, -1 for none.
        public static int IndexAt(IReadOnlyList<ProgressionUpgradeItem> items, int row)
        {
            for (var index = 0; index < items.Count; index++)
            {
                if (row >= items[index].Row && row <= items[index].Row + items[index].TrackCount)
                {
                    return index;
                }
            }

            return -1;
        }

        // The row one push away: up/down inside the list or inside the tracks (both wrap), right into the
        // tracks, left back to the item. -1 when that direction leads nowhere.
        public static int Step(IReadOnlyList<ProgressionUpgradeItem> items, int row, int dx, int dy)
        {
            var current = IndexAt(items, row);

            if (current < 0)
            {
                return -1;
            }

            var item = items[current];

            if (row == item.Row)
            {
                return dy != 0 ? items[(current + dy + items.Count) % items.Count].Row
                    : dx > 0 && item.TrackCount > 0 ? item.Row + 1
                    : -1;
            }

            return dy != 0 ? item.Row + 1 + (row - item.Row - 1 + dy + item.TrackCount) % item.TrackCount
                : dx < 0 ? item.Row
                : -1;
        }
    }
}
