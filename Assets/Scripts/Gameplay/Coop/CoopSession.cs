using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Heartforge.Gameplay.Coop
{
    // Specs/DIY/MULTIPLAYER_2026-11-22.md, Path 1 (local co-op; online through Steam Remote Play
    // Together). Who plays: one seat per player with their devices, class and colour. Set by the
    // lobby before a run starts and read by the run scene; static because it crosses the scene load.
    // Hidden until the whole spec is built (owner, 2026-11-23): nothing in a player build sets it yet.
    public static class CoopSession
    {
        public const int MaxPlayers = 3;

        public static readonly Color[] Colours =
        {
            new Color(1f, 0.72f, 0.28f, 1f),
            new Color(0.35f, 0.85f, 1f, 1f),
            new Color(0.95f, 0.45f, 0.9f, 1f),
        };

        public sealed class Seat
        {
            public Seat(int index, IReadOnlyList<InputDevice> devices, string classId)
            {
                Index = index;
                Devices = devices;
                ClassId = classId;
            }

            public int Index { get; }

            public IReadOnlyList<InputDevice> Devices { get; }

            public string ClassId { get; }

            public Color Colour => Colours[Mathf.Clamp(Index, 0, Colours.Length - 1)];

            // The weapon a guest starts with; empty for the default weapon.
            public string StartWeaponId { get; set; } = string.Empty;

            public string Label => "P" + (Index + 1);

            // Set in the run scene: the reader that hears this seat's devices.
            public Heartforge.Input.HeartforgeInputReader Reader { get; set; }

            // A local guest's own profile (owner 2026-11-23), 1-3 like ProfileSelection; 0 or less for none,
            // and then the host's profile pays.
            public int ProfileIndex { get; set; } = -1;

            private Heartforge.SaveSystem.GuestProfileSave _save;

            // The guest's meta save, or null when the seat plays without a profile of its own.
            public Heartforge.SaveSystem.GuestProfileSave Save => ProfileIndex > 0 && Index > 0
                ? _save ??= new Heartforge.SaveSystem.GuestProfileSave(ProfileIndex, Heartforge.SaveSystem.LocalProfileSaveManager.Instance)
                : null;
        }

        // The autopilot plays Profile 2 only: its co-op seats never take another profile (CLAUDE.md).
        public static bool GuestProfilesBlocked { get; set; }

        private static readonly List<Seat> SeatList = new List<Seat>();

        public static bool IsActive => SeatList.Count > 1;

        public static int PlayerCount => Mathf.Max(1, SeatList.Count);

        public static IReadOnlyList<Seat> Seats => SeatList;

        // While a guest's objects are instantiated: their Awake reads which seat they belong to.
        public static Seat SpawningGuest { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAtSessionStart()
        {
            SeatList.Clear();
            SpawningGuest = null;
        }

        // At least one of the seat's devices is still plugged in.
        public static bool HasLiveDevice(Seat seat)
        {
            for (var index = 0; seat != null && seat.Devices != null && index < seat.Devices.Count; index++)
            {
                if (seat.Devices[index] != null && seat.Devices[index].added)
                {
                    return true;
                }
            }

            return false;
        }

        public static void Begin(IEnumerable<Seat> seats)
        {
            SeatList.Clear();

            foreach (var seat in seats)
            {
                if (seat != null && SeatList.Count < MaxPlayers)
                {
                    SeatList.Add(seat);
                }
            }
        }

        public static void End()
        {
            SeatList.Clear();
            SpawningGuest = null;
        }
    }
}
