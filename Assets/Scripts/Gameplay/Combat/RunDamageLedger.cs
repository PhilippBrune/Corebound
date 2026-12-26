using System.Collections.Generic;
using Heartforge.Gameplay.Towers;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // Playtest 2026-11-22: the run-end screen splits the damage dealt - each weapon slot, each tower,
    // the sentry drones, the Core's shockwave and what cards and team effects dealt without a slot
    // behind them. Status ticks and chains carry the slot or tower that started them (2026-12-09, C2).
    // Fed by every hit (CombatEvents.DamageTaken); WaveManager starts it with the run's scene.
    // shortcut: a Continue starts the sums again, like RunNews - keep them in RunSaveData if missed.
    public static class RunDamageLedger
    {
        public const int SlotCount = 6;

        // SourceSlot of the Core's shockwave (Core Guard pulse, Custodian release): a player hit in every
        // other respect, its own "Core" line here (playtest 2026-12-09, C2).
        public const int CoreSlot = -2;

        // R2.9 (PLAYTEST_2026-12-22, E11 option B): every line split by damage type. Crit holds whole
        // critical hits; Freeze-kind damage (none today) counts as a hit.
        public enum Part
        {
            Hit,
            Crit,
            Burn,
            Poison,
            Bleed,
            Shock
        }

        public const int PartCount = 6;

        public static Part PartOf(DamageContext context)
        {
            switch (context.DamageKind)
            {
                case DamageKind.Burn:
                    return Part.Burn;
                case DamageKind.Poison:
                    return Part.Poison;
                case DamageKind.Bleed:
                    return Part.Bleed;
                case DamageKind.Shock:
                    return Part.Shock;
                default:
                    return context.IsCritical ? Part.Crit : Part.Hit;
            }
        }

        public readonly struct Line
        {
            public Line(string label, float amount, bool isTower, int seat = -1, float[] parts = null)
            {
                Label = label;
                Amount = amount;
                IsTower = isTower;
                Seat = seat;
                Parts = parts ?? new float[PartCount];
            }

            // The amount per Part (Hit, Crit, Burn, Poison, Bleed, Shock); sums to Amount.
            public float[] Parts { get; }

            public string Label { get; }

            public float Amount { get; }

            public bool IsTower { get; }

            // The player whose weapon slot this is (0 = P1); -1 for the shared lines (towers, drones, cards, Core).
            public int Seat { get; }
        }

        // Slots per seat (PLAYTEST_2026-12-17 T13): in co-op every seat fires its own slot 0, and one
        // shared row added them up under whoever hit last.
        private static readonly float[] Slots = new float[Heartforge.Gameplay.Coop.CoopSession.MaxPlayers * SlotCount];
        private static readonly string[] SlotWeaponIds = new string[Heartforge.Gameplay.Coop.CoopSession.MaxPlayers * SlotCount];
        private static readonly SortedDictionary<int, (string Name, float Amount)> Towers = new SortedDictionary<int, (string, float)>();
        private static float s_drones;
        private static float s_unslotted;
        private static float s_core;

        // The type split behind each of those sums: a slot's index, TowerKey + build index, or one of the three below.
        private const int DronesKey = -1;
        private const int CardsKey = -2;
        private const int CoreKey = -3;
        private const int TowerKey = 1000;
        // Each seat's part of the shared drones line (+ seat): online a client is sent its own.
        private const int SeatDronesKey = -10;
        private static readonly Dictionary<int, float[]> PartsOf = new Dictionary<int, float[]>();

        private static void AddPart(int key, DamageContext context, float amount)
        {
            if (!PartsOf.TryGetValue(key, out var parts))
            {
                parts = new float[PartCount];
                PartsOf[key] = parts;
            }

            parts[(int)PartOf(context)] += amount;
        }

        private static float[] PartsCopy(int key)
        {
            return PartsOf.TryGetValue(key, out var parts) ? (float[])parts.Clone() : new float[PartCount];
        }

        static RunDamageLedger()
        {
            CombatEvents.DamageTaken += Record;
        }

        public static void Begin()
        {
            System.Array.Clear(Slots, 0, Slots.Length);
            System.Array.Clear(SlotWeaponIds, 0, SlotWeaponIds.Length);
            Towers.Clear();
            PartsOf.Clear();
            s_drones = 0f;
            s_unslotted = 0f;
            s_core = 0f;
        }

        public static float DroneTotal => s_drones;

        // Online (0.4.4) the host counts everything: one seat's weapon slots and drones, PartCount numbers each,
        // for that player's own copy, and the slots' weapon ids.
        public const int SeatSplitLength = (SlotCount + 1) * PartCount;
        private const int MaxWeaponIdLength = 60;

        public static float[] SeatSplit(int seat, out string weaponIds)
        {
            var split = new float[SeatSplitLength];
            var ids = new string[SlotCount];

            for (var row = 0; row <= SlotCount; row++)
            {
                PartsCopy(row < SlotCount ? seat * SlotCount + row : SeatDronesKey + seat).CopyTo(split, row * PartCount);

                if (row < SlotCount)
                {
                    var id = SlotWeaponIds[seat * SlotCount + row] ?? string.Empty;
                    ids[row] = id.Length <= MaxWeaponIdLength ? id : id.Substring(0, MaxWeaponIdLength);
                }
            }

            weaponIds = string.Join(",", ids);
            return split;
        }

        // On the client: its ledger holds nothing of its own, so the host's numbers replace it, as P1's. False, and
        // nothing changed, for anything but a whole split.
        public static bool ReceiveOwn(float[] split, string weaponIds)
        {
            var ids = weaponIds != null ? weaponIds.Split(',') : System.Array.Empty<string>();

            if (split == null || split.Length != SeatSplitLength || ids.Length != SlotCount
                || System.Array.Exists(split, value => !float.IsFinite(value) || value < 0f))
            {
                return false;
            }

            Begin();

            for (var row = 0; row <= SlotCount; row++)
            {
                var parts = new float[PartCount];
                System.Array.Copy(split, row * PartCount, parts, 0, PartCount);
                var sum = 0f;

                foreach (var part in parts)
                {
                    sum += part;
                }

                PartsOf[row < SlotCount ? row : DronesKey] = parts;

                if (row < SlotCount)
                {
                    Slots[row] = sum;
                    SlotWeaponIds[row] = ids[row];
                }
                else
                {
                    s_drones = sum;
                }
            }

            return true;
        }

        public static float Total
        {
            get
            {
                var total = s_drones + s_unslotted + s_core;

                for (var index = 0; index < Slots.Length; index++)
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

        // Each seat's slots in order with their weapon's name (P1 first), then drones, the rest and the Core, then towers in build order.
        public static List<Line> Lines(System.Func<string, string> weaponName)
        {
            var lines = new List<Line>();

            for (var index = 0; index < Slots.Length; index++)
            {
                if (Slots[index] > 0f)
                {
                    var name = weaponName != null ? weaponName(SlotWeaponIds[index]) : SlotWeaponIds[index];
                    lines.Add(new Line(Heartforge.UI.LocalizationService.Resolve("Slot ", "Platz ") + (index % SlotCount + 1) + "  ·  " + name,
                        Slots[index], false, index / SlotCount, PartsCopy(index)));
                }
            }

            if (s_drones > 0f)
            {
                lines.Add(new Line(Heartforge.UI.LocalizationService.Resolve("Sentry drones", "Wächterdrohnen"), s_drones, false, -1, PartsCopy(DronesKey)));
            }

            if (s_unslotted > 0f)
            {
                lines.Add(new Line(Heartforge.UI.LocalizationService.Resolve("Card and team effects", "Karten- und Teameffekte"), s_unslotted, false, -1, PartsCopy(CardsKey)));
            }

            if (s_core > 0f)
            {
                lines.Add(new Line(Heartforge.UI.LocalizationService.Resolve("Core", "Kern"), s_core, false, -1, PartsCopy(CoreKey)));
            }

            foreach (var pair in Towers)
            {
                lines.Add(new Line(pair.Value.Name + "  #" + (pair.Key + 1), pair.Value.Amount, true, -1, PartsCopy(TowerKey + pair.Key)));
            }

            return lines;
        }

        // How many players the split has a column for. Online every PC has a seat list of one, so a friend's
        // column comes from their rows - which also outlive a friend who left.
        public static int SeatCount(List<Line> lines)
        {
            var count = Heartforge.Gameplay.Coop.CoopSession.PlayerCount;

            foreach (var line in lines)
            {
                count = Mathf.Max(count, line.Seat + 1);
            }

            return count;
        }

        public static void Record(DamageEventArgs args)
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
                        var index = Mathf.Clamp(context.SourceSeat, 0, Heartforge.Gameplay.Coop.CoopSession.MaxPlayers - 1) * SlotCount + context.SourceSlot;
                        Slots[index] += amount;
                        SlotWeaponIds[index] = context.SourceId;
                        AddPart(index, context, amount);
                    }
                    else if (context.SourceSlot == CoreSlot)
                    {
                        s_core += amount;
                        AddPart(CoreKey, context, amount);
                    }
                    else if (context.SourceId == "sentry_drone")
                    {
                        s_drones += amount;
                        AddPart(DronesKey, context, amount);
                        AddPart(SeatDronesKey + Mathf.Clamp(context.SourceSeat, 0, Heartforge.Gameplay.Coop.CoopSession.MaxPlayers - 1), context, amount);
                    }
                    else
                    {
                        s_unslotted += amount;
                        AddPart(CardsKey, context, amount);
                    }

                    return;
                case DamageSourceType.Tower:
                    // A tower's hits carry its build index as SourceSlot; a status tick's source is the burning
                    // enemy, so the tower's name comes from its earlier hits.
                    var tower = args.Source != null ? args.Source.GetComponent<TowerRuntimeController>() : null;
                    var key = Mathf.Max(0, tower != null ? tower.BuiltIndex : context.SourceSlot);
                    var known = Towers.TryGetValue(key, out var sum);
                    var name = tower != null && tower.Data != null ? tower.Data.DisplayName
                        : known ? sum.Name : Heartforge.UI.LocalizationService.Resolve("Tower", "Turm");
                    Towers[key] = (name, (known ? sum.Amount : 0f) + amount);
                    AddPart(TowerKey + key, context, amount);
                    return;
            }
        }
    }
}
