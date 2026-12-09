using System;
using Heartforge.Gameplay.Combat;

namespace Heartforge.Gameplay.Factory
{
    // Slice 17 P2 (FACTORY_CHAINS 2026-12-07): the arithmetic of the node filters, kept free of scene
    // objects so FactoryChainTests can check it in Edit Mode.
    public static class ProductionRules
    {
        // A chain with no card runs always; otherwise some hand must hold the card.
        public static bool IsInstalled(string requiredCardId, Func<string, bool> anyHandHolds)
        {
            return string.IsNullOrWhiteSpace(requiredCardId) || (anyHandHolds != null && anyHandHolds(requiredCardId));
        }

        // How many of the filter's statuses the victim carries.
        public static int MatchingStatusCount(ProductionStatusFilter filter, Func<StatusEffectType, bool> hasStatus)
        {
            if (filter == ProductionStatusFilter.None || hasStatus == null)
            {
                return 0;
            }

            var count = 0;
            count += (filter & ProductionStatusFilter.Burn) != 0 && hasStatus(StatusEffectType.Burn) ? 1 : 0;
            count += (filter & ProductionStatusFilter.Poison) != 0 && hasStatus(StatusEffectType.Poison) ? 1 : 0;
            count += (filter & ProductionStatusFilter.Bleed) != 0 && hasStatus(StatusEffectType.Bleed) ? 1 : 0;
            count += (filter & ProductionStatusFilter.Freeze) != 0 && hasStatus(StatusEffectType.Freeze) ? 1 : 0;
            return count;
        }

        // A kill's pay. A node without a status filter pays its base as before; a filtered one pays
        // nothing for a clean victim, else base + per-extra for every matching status past the first.
        public static int KillAmount(ProductionNodeData node, int statusCount)
        {
            if (node == null)
            {
                return 0;
            }

            if (node.RequiresTargetStatus == ProductionStatusFilter.None)
            {
                return node.ClampAmount(node.BaseAmount);
            }

            return statusCount <= 0 ? 0 : node.ClampAmount(node.BaseAmount + node.AmountPerExtraStatus * (statusCount - 1));
        }

        // Counts one event; true on every Nth (0 or 1: every one), resetting the counter then.
        public static bool IsDue(ref int counter, int everyNth)
        {
            counter++;

            if (everyNth > 1 && counter < everyNth)
            {
                return false;
            }

            counter = 0;
            return true;
        }

        // One tower's weight for a level-counting pulse: its shown level (upgrades + 1), doubled at MAX.
        public static int LevelWeight(int level, int maxLevel)
        {
            if (level <= 0)
            {
                return 0;
            }

            return maxLevel > 0 && level >= maxLevel ? level * 2 : level;
        }
    }
}
