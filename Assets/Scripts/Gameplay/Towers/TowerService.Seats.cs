using System;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop;
using Heartforge.Input;

namespace Heartforge.Gameplay.Towers
{
    // Playtest 2026-12-09, D8 / E6: in local co-op every player builds with a menu of their own - their
    // own nearest slot, tower choice and Interact - from the one shared Scrap wallet. One cursor per seat
    // (indexed like CoopSession's seats); TowerService's members answer for the seat being served, which
    // is P1's except while a guest's input or a guest's browser is being handled (ServeSeat). A solo or
    // online run has P1's cursor only, so every answer is the one it was before.
    public sealed partial class TowerService
    {
        private sealed class BuildCursor
        {
            // Null for P1, who keeps _playerTarget / the primary player and _inputReaderSource.
            public PlayerCombatController Player;
            public HeartforgeInputReader Reader;
            public int SlotIndex;
            public int TowerTypeIndex;
            public Action Interact;
            public Action Previous;
            public Action Next;
        }

        private readonly BuildCursor[] _cursors = { new BuildCursor(), null, null };
        private readonly TowerBuildBrowserPresenter[] _seatBrowsers = new TowerBuildBrowserPresenter[CoopSession.MaxPlayers];
        private readonly int[] _claimSlots = new int[CoopSession.MaxPlayers];
        private readonly bool[] _claimNear = new bool[CoopSession.MaxPlayers];
        private readonly bool[] _claims = new bool[CoopSession.MaxPlayers];
        private int _servedSeat;

        private BuildCursor Cursor => _cursors[_servedSeat];

        public bool HasSeat(int seat) => seat >= 0 && seat < _cursors.Length && _cursors[seat] != null;

        // The members answer for `seat` (a seat without a player: P1) until the returned seat is served again.
        public int ServeSeat(int seat)
        {
            var previous = _servedSeat;
            _servedSeat = HasSeat(seat) ? seat : 0;
            return previous;
        }

        // A slot serves one player at a time: who got there first keeps it, a tie goes to the lower seat,
        // and the other player there gets no menu - so two presses cannot build (or build and upgrade) on
        // one slot. `holds` carries last frame's answer in and this frame's out.
        public static void ResolveSlotClaims(int[] slots, bool[] near, bool[] holds)
        {
            for (var seat = 0; seat < slots.Length; seat++)
            {
                var free = near[seat];

                for (var other = 0; free && other < slots.Length; other++)
                {
                    free = other == seat || !holds[other] || slots[other] != slots[seat];
                }

                holds[seat] = free;
            }
        }

        // Guests join after this component woke (CoopDirector.Start), so they are picked up here.
        private void SyncGuestSeats()
        {
            if (!CoopSession.IsActive)
            {
                return;
            }

            for (var seat = 1; seat < _cursors.Length; seat++)
            {
                if (_cursors[seat] != null && _cursors[seat].Player == null)
                {
                    ReleaseSeat(seat);
                }
            }

            var players = CoopPlayers.All;

            for (var index = 0; index < players.Count; index++)
            {
                var player = players[index];
                var seat = player != null ? player.Seat : null;

                if (seat == null || seat.Reader == null || seat.Index <= 0 || seat.Index >= _cursors.Length || _cursors[seat.Index] != null)
                {
                    continue;
                }

                AddGuestSeat(player, seat.Reader, seat.Index);
            }
        }

        private void AddGuestSeat(PlayerCombatController player, HeartforgeInputReader reader, int seat)
        {
            var cursor = new BuildCursor { Player = player, Reader = reader };
            cursor.Interact = () => OnGuestInteract(seat);
            cursor.Previous = () => OnGuestCycle(seat, -1);
            cursor.Next = () => OnGuestCycle(seat, 1);
            reader.InteractPressed += cursor.Interact;
            reader.PreviousTowerTypePressed += cursor.Previous;
            reader.NextTowerTypePressed += cursor.Next;
            _cursors[seat] = cursor;

            if (_seatBrowsers[seat] == null)
            {
                _seatBrowsers[seat] = gameObject.AddComponent<TowerBuildBrowserPresenter>();
                _seatBrowsers[seat].Bind(this, seat);
            }
        }

        private void ReleaseGuestSeats()
        {
            for (var seat = 1; seat < _cursors.Length; seat++)
            {
                ReleaseSeat(seat);
            }
        }

        private void ReleaseSeat(int seat)
        {
            var cursor = _cursors[seat];

            if (cursor == null)
            {
                return;
            }

            if (cursor.Reader != null)
            {
                cursor.Reader.InteractPressed -= cursor.Interact;
                cursor.Reader.PreviousTowerTypePressed -= cursor.Previous;
                cursor.Reader.NextTowerTypePressed -= cursor.Next;
            }

            _cursors[seat] = null;
            _claims[seat] = false;
            _servedSeat = _servedSeat == seat ? 0 : _servedSeat;
        }

        // A guest's press goes straight to its own slot: the InteractRouter ranks P1's handlers only, and a
        // guest has no Core repair or guard to compete with.
        private void OnGuestInteract(int seat)
        {
            var previous = ServeSeat(seat);

            try
            {
                if (_servedSeat == seat && CanHandleInteract)
                {
                    HandleInteract();
                }
            }
            finally
            {
                ServeSeat(previous);
            }
        }

        private void OnGuestCycle(int seat, int direction)
        {
            var previous = ServeSeat(seat);

            try
            {
                if (_servedSeat == seat && CanHandleBuildInput())
                {
                    CycleTowerType(direction);
                }
            }
            finally
            {
                ServeSeat(previous);
            }
        }

        // The first seat whose nearest slot this is; -1 for none.
        private int SeatSelecting(int slotIndex)
        {
            for (var seat = 0; seat < _cursors.Length; seat++)
            {
                if (_cursors[seat] != null && _cursors[seat].SlotIndex == slotIndex)
                {
                    return seat;
                }
            }

            return -1;
        }

        private void UpdateSlotClaims()
        {
            if (!CoopSession.IsActive)
            {
                return;
            }

            for (var seat = 0; seat < _cursors.Length; seat++)
            {
                var cursor = _cursors[seat];
                _claimSlots[seat] = cursor != null ? cursor.SlotIndex : -1;
                _claimNear[seat] = false;

                if (cursor == null || cursor.SlotIndex < 0 || cursor.SlotIndex >= _runtimeSlots.Count)
                {
                    continue;
                }

                var previous = ServeSeat(seat);
                _claimNear[seat] = IsPlayerNearSlot(_runtimeSlots[cursor.SlotIndex].Position);
                ServeSeat(previous);
            }

            ResolveSlotClaims(_claimSlots, _claimNear, _claims);
        }

        // Solo (no other seat) always true, so P1's checks are the ones they were.
        private bool HoldsSelectedSlot()
        {
            for (var seat = 0; seat < _cursors.Length; seat++)
            {
                if (seat != _servedSeat && _cursors[seat] != null && _claims[seat] && _cursors[seat].SlotIndex == Cursor.SlotIndex)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
