using UnityEngine;

namespace Heartforge.Gameplay.Coop
{
    // PLAYTEST_2026-12-17 D2: a local co-op pause resumes only once every seat has confirmed. A seat without a
    // live device counts as confirmed, so a dropped pad can never hold the run (risk §4).
    public sealed class CoopPauseConfirm
    {
        private readonly bool[] _ready = new bool[CoopSession.MaxPlayers];
        private readonly int[] _toggledFrame = new int[CoopSession.MaxPlayers];

        public int Seats { get; private set; } = 1;

        public void Open(int seats)
        {
            Seats = Mathf.Clamp(seats, 1, CoopSession.MaxPlayers);

            for (var index = 0; index < _ready.Length; index++)
            {
                _ready[index] = false;
                _toggledFrame[index] = -1;
            }
        }

        public bool IsReady(int seat)
        {
            return seat >= 0 && seat < Seats && _ready[seat];
        }

        // Ready, or not ready again. One toggle per seat and frame: Start and A of one press burst count once.
        public bool Toggle(int seat, int frame)
        {
            if (seat < 0 || seat >= Seats || _toggledFrame[seat] == frame)
            {
                return false;
            }

            _toggledFrame[seat] = frame;
            _ready[seat] = !_ready[seat];
            return true;
        }

        // Online (NetPause) a seat says what it wants instead, so the same message twice changes nothing.
        public bool Set(int seat, bool ready)
        {
            if (seat < 0 || seat >= Seats || _ready[seat] == ready)
            {
                return false;
            }

            _ready[seat] = ready;
            return true;
        }

        public bool Confirmed(int seat, bool present)
        {
            return !present || IsReady(seat);
        }

        public bool AllConfirmed(System.Func<int, bool> present)
        {
            for (var seat = 0; seat < Seats; seat++)
            {
                if (!Confirmed(seat, present(seat)))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
