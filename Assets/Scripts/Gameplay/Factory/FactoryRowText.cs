using System.Globalization;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Factory
{
    // Slice 17 P4 (FACTORY_DISPLAY 2026-12-07): one line of the Factory page, in the pause menu and at the run's end.
    public struct FactoryRow
    {
        public string Label;
        public string Rate;
        public int Stage;
        public int Run;

        // Null while the node can pay; otherwise why it cannot ("needs tier 2").
        public string DormantReason;

        public bool IsDormant => !string.IsNullOrEmpty(DormantReason);
    }

    // Slice 17 P4: a Factory row's rate and dormant reason, free of scene objects so FactoryChainTests can check them.
    public static class FactoryRowText
    {
        public static string Rate(ProductionNodeData node)
        {
            if (node == null)
            {
                return string.Empty;
            }

            if (node.IsAmplifier)
            {
                return "+" + Mathf.RoundToInt(node.AmplifierOutputBonus * 100f) + " %";
            }

            var amount = Amount(node);

            switch (node.TriggerType)
            {
                case ProductionTriggerType.EnemyKilled:
                    return node.RequiresCriticalEliteKill
                        ? amount + LocalizationService.Resolve(" / elite crit kill", " / Elite-Krit-Kill")
                        : amount + Every(node.TriggerEveryNth, "kill", "kills", "Kill", "Kills");
                case ProductionTriggerType.CriticalHit:
                    return amount + Every(node.TriggerEveryNth, "crit", "crits", "Krit", "Krits");
                case ProductionTriggerType.TowerPulse:
                    return amount + (node.CountsTowerLevels ? LocalizationService.Resolve(" per level", " pro Stufe") : string.Empty)
                        + " / " + node.PulseIntervalSeconds.ToString("0.#", CultureInfo.InvariantCulture) + " s";
                default:
                    return amount + LocalizationService.Resolve(" / wave", " / Welle");
            }
        }

        // The first reason that keeps a node from paying, or null.
        public static string DormantReason(ProductionNodeData node, int chainTier, int producers, string towerName, bool amplifierActive)
        {
            if (node == null)
            {
                return null;
            }

            if (node.RequiredChainTier > chainTier)
            {
                return NeedsTier(node.RequiredChainTier);
            }

            if (node.IsAmplifier)
            {
                return amplifierActive ? null : LocalizationService.Resolve("needs " + node.AmplifierRequiredTowerCount + " towers", "braucht " + node.AmplifierRequiredTowerCount + " Türme");
            }

            if (node.TriggerType == ProductionTriggerType.TowerPulse && producers <= 0)
            {
                return string.IsNullOrEmpty(towerName)
                    ? LocalizationService.Resolve("needs a tower", "braucht einen Turm")
                    : LocalizationService.Resolve("needs a " + towerName, "braucht Turm: " + towerName);
            }

            return null;
        }

        public static string NeedsTier(int tier)
        {
            return LocalizationService.Resolve("needs tier " + tier, "braucht Stufe " + tier);
        }

        public static string NeedsCard(string cardName)
        {
            return LocalizationService.Resolve("needs the " + cardName + " card", "braucht die Karte " + cardName);
        }

        // "1–3" for a status node whose extra statuses raise the pay, else the single amount.
        private static string Amount(ProductionNodeData node)
        {
            var low = node.ClampAmount(node.BaseAmount);

            if (node.RequiresTargetStatus == ProductionStatusFilter.None || node.AmountPerExtraStatus <= 0)
            {
                return low.ToString();
            }

            var statuses = 0;

            for (var bits = (int)node.RequiresTargetStatus; bits != 0; bits &= bits - 1)
            {
                statuses++;
            }

            var high = node.ClampAmount(node.BaseAmount + node.AmountPerExtraStatus * (statuses - 1));
            return high > low ? low + "–" + high : low.ToString();
        }

        private static string Every(int everyNth, string one, string many, string oneDe, string manyDe)
        {
            return everyNth > 1
                ? " / " + everyNth + " " + LocalizationService.Resolve(many, manyDe)
                : " / " + LocalizationService.Resolve(one, oneDe);
        }
    }
}
