using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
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

        // 0.4.4: both players need the same build, or their copies read each other's messages wrong.
        private const string PayloadMark = "hf1";
        private const int MaxPayloadBytes = 256;
        public const string OtherVersion = "version:";

        private static readonly HashSet<string> s_roster = new HashSet<string>();
        private static string s_key;

        public static string Key => s_key ??= LoadKey();

        // -netversion 0.0.1 (testing): this copy says it is another build.
        public static string Version
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                var index = Array.IndexOf(args, "-netversion");
                return index >= 0 && index + 1 < args.Length ? args[index + 1] : Application.version;
            }
        }

        public static byte[] Payload(string version, string key) => Encoding.UTF8.GetBytes(PayloadMark + "|" + version + "|" + key);

        // What a client sent: up to 0.4.3 only its player key, then Version is null.
        public static (string Version, string Key) Parse(byte[] payload)
        {
            if (payload == null || payload.Length > MaxPayloadBytes)
            {
                return (null, string.Empty);
            }

            var text = Encoding.UTF8.GetString(payload);
            var parts = text.Split('|');
            return parts.Length == 3 && parts[0] == PayloadMark && IsVersion(parts[1]) ? (parts[1], parts[2]) : (null, text);
        }

        // The other side's text goes into the log and on screen.
        private static bool IsVersion(string text) => Regex.IsMatch(text, @"\A[0-9A-Za-z._-]{1,32}\z");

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

            var (version, key) = Parse(request.Payload);

            if (version != Version)
            {
                response.Approved = false;
                response.Reason = OtherVersion + Version;
                Debug.Log("[Net] version: refused client " + request.ClientNetworkId + ", it has " + (version ?? "0.4.3 or older") + ", the host " + Version);
                return;
            }

            Debug.Log("[Net] version: client " + request.ClientNetworkId + " has " + version + ", same as the host");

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
            if (reason != null && reason.StartsWith(OtherVersion, StringComparison.Ordinal))
            {
                var host = reason.Substring(OtherVersion.Length);
                var known = IsVersion(host);
                return LocalizationService.Resolve("The host plays " + (known ? "version " + host : "another version") + ", you have " + Version + ". Update the game so both match.",
                    "Der Gastgeber spielt " + (known ? "Version " + host : "eine andere Version") + ", du hast " + Version + ". Aktualisiert das Spiel, bis beide gleich sind.");
            }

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
