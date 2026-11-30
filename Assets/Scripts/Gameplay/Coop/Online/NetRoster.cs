using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Heartforge.SaveSystem;
using Heartforge.UI;
using Unity.Netcode;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // COOP_ONLINE step 8, rejoining (owner, 2026-11-24: "rejoin only"). Every install has a player id.
    // When the host starts a run it remembers whose run it is; while the run plays it lets in only those
    // players, so a friend whose game dropped can come back into it - with their own save of this run -
    // and nobody new joins halfway.
    public static class NetRoster
    {
        private const string KeyFileName = "net_player_id.txt";
        private const string RunInProgress = "run in progress";
        private const string StillConnected = "still connected";
        private const string SessionFull = "session full";

        private static readonly HashSet<string> s_roster = new HashSet<string>();
        private static string s_key;

        public static string Key => s_key ??= LoadKey();

        // On the host: its own player is in a run.
        public static bool RunPlaying => NetAvatar.Local != null && NetAvatar.Local.InRun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_roster.Clear();
        }

        // The host's lobby starts the run: these are its players.
        public static void Capture()
        {
            s_roster.Clear();

            foreach (var avatar in NetAvatar.All)
            {
                if (avatar != null && !string.IsNullOrEmpty(avatar.PlayerKey))
                {
                    s_roster.Add(avatar.PlayerKey);
                }
            }

            Debug.Log("[Net] run roster: " + s_roster.Count + " players");
        }

        public static void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = true;
            response.Approved = true;

            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                return;
            }

            // The connecting client is not in the list yet: with the host counted, a full list means
            // no free seat, and a fourth player would share P3's seat.
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClientsIds.Count >= CoopSession.MaxPlayers)
            {
                response.Approved = false;
                response.Reason = SessionFull;
                Debug.Log("[Net] refused client " + request.ClientNetworkId + ": " + response.Reason);
                return;
            }

            if (!RunPlaying)
            {
                return;
            }

            var key = request.Payload != null ? Encoding.UTF8.GetString(request.Payload) : string.Empty;
            var known = key.Length > 0 && s_roster.Contains(key);
            var present = known && NetAvatar.All.Exists(avatar => avatar != null && avatar.PlayerKey == key);

            if (known && !present)
            {
                Debug.Log("[Net] a player of this run rejoins (client " + request.ClientNetworkId + ")");
                return;
            }

            response.Approved = false;
            response.Reason = known ? StillConnected : RunInProgress;
            Debug.Log("[Net] refused client " + request.ClientNetworkId + ": " + response.Reason);
        }

        // On the client that was turned away or dropped: what to say.
        public static string DescribeRefusal(string reason)
        {
            switch (reason)
            {
                case RunInProgress:
                    return LocalizationService.Resolve("A run is already being played. You can join the next one.",
                        "Es läuft schon ein Run. Du kannst beim nächsten mitspielen.");
                case StillConnected:
                    return LocalizationService.Resolve("The host still sees you in the run. Try again in a moment.",
                        "Der Gastgeber sieht dich noch im Run. Versuch es gleich noch einmal.");
                case SessionFull:
                    return LocalizationService.Resolve("This game is full.", "Dieses Spiel ist voll.");
                default:
                    return null;
            }
        }

        private static string LoadKey()
        {
            var path = System.IO.Path.Combine(SaveRoot.Path, KeyFileName);

            try
            {
                if (File.Exists(path))
                {
                    var stored = File.ReadAllText(path).Trim();

                    if (stored.Length > 0)
                    {
                        return stored;
                    }
                }

                var key = Guid.NewGuid().ToString("N");
                File.WriteAllText(path, key);
                return key;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // Without the file this session still has an id; only a rejoin after a restart is lost.
                Debug.LogWarning("[Net] player id not stored: " + exception.Message);
                return Guid.NewGuid().ToString("N");
            }
        }
    }
}
