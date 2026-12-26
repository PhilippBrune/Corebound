using System;
using System.Text;
using Heartforge.Gameplay.Waves;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // 0.4.4 G20: online a pause stops the run for everyone, and it runs on once everyone in the run has
    // confirmed - local co-op's rule (CoopPauseConfirm), kept by the host. Any copy asks the host; the host
    // writes the one state (NetPauseRule.Packed) to its avatar and every copy opens and closes its own pause
    // menu from that (WaveStatePresenter.TickOnlinePause). A player who drops or leaves the run no longer
    // counts; one who rejoins during the pause has to confirm too.
    public static class NetPause
    {
        private const int NameLength = 14;

        private static readonly NetPauseRule s_rule = new NetPauseRule();
        private static readonly Func<int, bool> s_present = seat => InRun(seat) != null;
        private static int s_sentId;
        private static bool s_sentReady;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_rule.Close();
            s_sentId = 0;
            s_sentReady = false;
        }

        private static int State => NetSession.IsRunning && NetAvatar.Host != null ? NetAvatar.Host.PauseState : 0;

        public static bool IsOpen => NetPauseRule.IdOf(State) != 0;

        public static bool OpenedByMe => NetAvatar.Local != null && NetPauseRule.OpenerOf(State) == NetAvatar.Local.Seat;

        // What this copy last told the host about the open pause; the host's answer takes a round trip.
        public static bool MineReady => s_sentReady && s_sentId == NetPauseRule.IdOf(State);

        public static void RequestOpen()
        {
            if (!IsOpen)
            {
                Send(0, false);
            }
        }

        public static void SetReady(bool ready)
        {
            var id = NetPauseRule.IdOf(State);

            if (id == 0 || (s_sentId == id && s_sentReady == ready))
            {
                return;
            }

            s_sentId = id;
            s_sentReady = ready;
            Send(id, ready);
        }

        private static void Send(int id, bool ready)
        {
            var avatar = NetAvatar.Local;

            if (avatar == null || !avatar.IsSpawned)
            {
                return;
            }

            if (NetSession.IsHost)
            {
                Receive(avatar, id, ready);
            }
            else
            {
                avatar.PauseRpc(id, ready);
            }
        }

        // The host: `avatar`'s player pauses (id 0), or confirms that pause or takes it back.
        internal static void Receive(NetAvatar avatar, int id, bool ready)
        {
            var host = NetAvatar.Local;

            if (!NetSession.IsHost || host == null || !avatar.InRun || !RunOn(host))
            {
                return;
            }

            // Not over the boss's arrival (NetSession.FollowRemoteFreeze); the player presses again after it.
            if (id == 0 && Heartforge.Gameplay.Bosses.BossIntroDirector.IsAnyPlaying)
            {
                return;
            }

            if (id == 0 ? !s_rule.Open(avatar.Seat) : !s_rule.Confirm(id, avatar.Seat, ready))
            {
                return;
            }

            host.SetPause(s_rule.Packed);
            Debug.Log("[Net] pause " + (id == 0 ? "opened by P" + (avatar.Seat + 1) : "P" + (avatar.Seat + 1) + " ready=" + ready)
                + " id=" + s_rule.Id + "  " + Describe(false));
        }

        // The host, every frame: whoever is gone no longer counts, and the run goes on once everyone here has confirmed.
        public static void Tick()
        {
            if (!s_rule.IsOpen)
            {
                return;
            }

            var host = NetSession.IsHost ? NetAvatar.Local : null;

            if (host == null || !RunOn(host))
            {
                s_rule.Close();

                if (host != null)
                {
                    host.SetPause(0);
                }

                Debug.Log("[Net] pause ended with the run");
                return;
            }

            if (s_rule.Tick(s_present))
            {
                Debug.Log("[Net] pause over, everyone confirmed");
            }

            host.SetPause(s_rule.Packed);
        }

        private static bool RunOn(NetAvatar host)
        {
            return host.InRun && host.RunState >= 0 && host.RunState != (int)WaveState.Failed && host.RunState != (int)WaveState.Completed;
        }

        private static NetAvatar InRun(int seat) => NetAvatar.All.Find(avatar => avatar != null && avatar.InRun && avatar.Seat == seat);

        // "Anna paused": the banner of a copy whose own screen is still open, and the menu's first line.
        public static string Title()
        {
            var opener = NetPauseRule.OpenerOf(State);
            var avatar = InRun(opener);
            var name = avatar != null ? NameOf(avatar) : "P" + (opener + 1);
            return LocalizationService.Resolve(name + " paused", name + " hat pausiert");
        }

        // "Anna ✓  Ben …"; coloured for the menu.
        public static string Describe(bool coloured)
        {
            var state = State;
            var line = new StringBuilder(64);

            for (var seat = 0; seat < CoopSession.MaxPlayers; seat++)
            {
                var avatar = InRun(seat);

                if (avatar == null)
                {
                    continue;
                }

                var label = NameOf(avatar) + (NetPauseRule.ReadyIn(state, seat) ? " ✓" : " …");
                line.Append(line.Length > 0 ? "  " : string.Empty)
                    .Append(coloured ? "<color=#" + ColorUtility.ToHtmlStringRGB(avatar.Colour) + "><b>" + label + "</b></color>" : label);
            }

            return line.ToString();
        }

        private static string NameOf(NetAvatar avatar)
        {
            var name = avatar.DisplayNameOrSeat();
            return NetChat.Escape(name.Length <= NameLength ? name : name.Substring(0, NameLength));
        }
    }

    // The host's side of the pause without the network, and its state as one number for the clients.
    public sealed class NetPauseRule
    {
        private const int SeatBits = 3;
        private const int OpenerBits = 2;
        private const int MaxId = 1 << 20;

        private readonly CoopPauseConfirm _confirm = new CoopPauseConfirm();
        private int _opener;

        // Counts up, so a confirm that was still on its way when its pause ended does not count for the next one.
        public int Id { get; private set; }

        public bool IsOpen { get; private set; }

        public bool Open(int seat)
        {
            if (IsOpen || seat < 0 || seat >= CoopSession.MaxPlayers)
            {
                return false;
            }

            IsOpen = true;
            Id = Id % MaxId + 1;
            _opener = seat;
            _confirm.Open(CoopSession.MaxPlayers);
            return true;
        }

        public bool Confirm(int id, int seat, bool ready) => IsOpen && id == Id && _confirm.Set(seat, ready);

        public void Close() => IsOpen = false;

        // True when it ends now. A seat that is not in the run loses its confirm, so whoever takes it later confirms anew.
        public bool Tick(Func<int, bool> present)
        {
            if (!IsOpen)
            {
                return false;
            }

            for (var seat = 0; seat < CoopSession.MaxPlayers; seat++)
            {
                if (!present(seat))
                {
                    _confirm.Set(seat, false);
                }
            }

            IsOpen = !_confirm.AllConfirmed(present);
            return !IsOpen;
        }

        // 0 while no pause is open.
        public int Packed
        {
            get
            {
                if (!IsOpen)
                {
                    return 0;
                }

                var packed = (Id << (SeatBits + OpenerBits)) | (_opener << SeatBits);

                for (var seat = 0; seat < CoopSession.MaxPlayers; seat++)
                {
                    packed |= _confirm.IsReady(seat) ? 1 << seat : 0;
                }

                return packed;
            }
        }

        public static int IdOf(int packed) => packed >> (SeatBits + OpenerBits);

        public static int OpenerOf(int packed) => (packed >> SeatBits) & ((1 << OpenerBits) - 1);

        public static bool ReadyIn(int packed, int seat) => (packed & (1 << seat)) != 0;
    }
}
