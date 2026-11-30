using System.Collections.Generic;
using Heartforge.Gameplay.Towers;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // Playtest 2026-11-22: the run-end screen splits the damage dealt - each weapon slot, each tower,
    // the sentry drones and what status effects and chains dealt without a slot behind them. Fed by
    // every hit (CombatEvents.DamageTaken); WaveManager starts it with the run's scene.
    // shortcut: a Continue starts the sums again, like RunNews - keep them in RunSaveData if missed.
    public static class RunDamageLedger
    {
        public const int SlotCount = 6;

        public readonly struct Line
        {
            public Line(string label, float amount, bool isTower)
            {
                Label = label;
                Amount = amount;
                IsTower = isTower;
            }

            public string Label { get; }

            public float Amount { get; }

            public bool IsTower { get; }
        }

        private static readonly float[] Slots = new float[SlotCount];
        private static readonly string[] SlotWeaponIds = new string[SlotCount];
        private static readonly SortedDictionary<int, (string Name, float Amount)> Towers = new SortedDictionary<int, (string, float)>();
        private static float s_drones;
        private static float s_unslotted;

        static RunDamageLedger()
        {
            CombatEvents.DamageTaken += Record;
        }

        public static void Begin()
        {
            System.Array.Clear(Slots, 0, Slots.Length);
            System.Array.Clear(SlotWeaponIds, 0, SlotWeaponIds.Length);
            Towers.Clear();
            s_drones = 0f;
            s_unslotted = 0f;
        }

        public static float Total
        {
            get
            {
                var total = s_drones + s_unslotted;

                for (var index = 0; index < SlotCount; index++)
                {
                    total += Slots[index];
                }

                foreach (var tower in Towers.Values)
                {
                    total += tower.Amount;
                }

                return total;
            }
        }

        // Slots in order with their weapon's name, then drones and the rest, then towers in build order.
        public static List<Line> Lines(System.Func<string, string> weaponName)
        {
            var lines = new List<Line>();

            for (var index = 0; index < SlotCount; index++)
            {
                if (Slots[index] > 0f)
                {
                    var name = weaponName != null ? weaponName(SlotWeaponIds[index]) : SlotWeaponIds[index];
                    lines.Add(new Line(Heartforge.UI.LocalizationService.Resolve("Slot ", "Platz ") + (index + 1) + "  ·  " + name, Slots[index], false));
                }
            }

            if (s_drones > 0f)
            {
                lines.Add(new Line(Heartforge.UI.LocalizationService.Resolve("Sentry drones", "Wächterdrohnen"), s_drones, false));
            }

            if (s_unslotted > 0f)
            {
                lines.Add(new Line(Heartforge.UI.LocalizationService.Resolve("Status effects and chains", "Statuseffekte und Ketten"), s_unslotted, false));
            }

            foreach (var pair in Towers)
            {
                lines.Add(new Line(pair.Value.Name + "  #" + (pair.Key + 1), pair.Value.Amount, true));
            }

            return lines;
        }

        private static void Record(DamageEventArgs args)
        {
            var context = args.DamageContext;
            var amount = context.Amount;

            if (amount <= 0f)
            {
                return;
            }

            switch (context.SourceType)
            {
                case DamageSourceType.Player:
                    if (context.SourceSlot >= 0 && context.SourceSlot < SlotCount)
                    {
                        Slots[context.SourceSlot] += amount;
                        SlotWeaponIds[context.SourceSlot] = context.SourceId;
                    }
                    else if (context.SourceId == "sentry_drone")
                    {
                        s_drones += amount;
                    }
                    else
                    {
                        s_unslotted += amount;
                    }

                    return;
                case DamageSourceType.Tower:
                    var tower = args.Source != null ? args.Source.GetComponent<TowerRuntimeController>() : null;
                    var key = tower != null ? Mathf.Max(0, tower.BuiltIndex) : 99;
                    var name = tower != null && tower.Data != null ? tower.Data.DisplayName : Heartforge.UI.LocalizationService.Resolve("Tower", "Turm");
                    Towers[key] = (name, (Towers.TryGetValue(key, out var sum) ? sum.Amount : 0f) + amount);
                    return;
            }
        }
    }
}
