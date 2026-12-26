#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System.Collections.Generic;
using Heartforge.MetaProgression;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Heartforge.Platform
{
    // The one class that talks to Steam (Steamworks.NET, Packages/manifest.json). It starts the
    // Steam API and turns what AchievementLedger records into Steam achievements; nothing else in
    // the game references Steamworks.
    //
    // Player builds only. The Editor never starts it: autopilot and test runs would otherwise
    // unlock achievements on the owner's real Steam account. Started outside Steam (no
    // steam_appid.txt, Steam not running), Init fails, this logs once and the game plays on as
    // before - the achievements stay in the save and reach Steam on the next start through Steam.
    //
    // No RestartAppIfNecessary: the game is not DRM-wrapped, and relaunching through Steam would
    // break starting the exe straight from Builds/Windows for a test.
    public sealed partial class SteamPlatform : MonoBehaviour
    {
        public const uint AppId = 5420920;

        private readonly HashSet<string> _pending = new HashSet<string>();
        private readonly HashSet<string> _unknown = new HashSet<string>();
        private bool _storeRequested;
        private float _nextRetry;

        public static bool IsReady { get; private set; }

        // The Steam name online co-op shows on a player's seat (COOP_ONLINE, owner 2026-11-23); outside
        // Steam a neutral "Player" - never the Windows account name, which may be a real name.
        public static string PersonaName
        {
            get
            {
#if !DISABLESTEAMWORKS
                if (IsReady)
                {
                    return SteamFriends.GetPersonaName();
                }
#endif
                return "Player";
            }
        }

        // ---- Endless leaderboard (playtest 2026-11-17 Q9): the best Endless run per player, as
        // EndlessRules.Score, with the active seconds and bosses beaten as details. Global top 10,
        // the player's own place, and the friends who have an entry.
        public const string EndlessBoardName = "ENDLESS_FURTHEST";

        // Co-op Endless (owner, 2026-11-23) has its own board; only uploaded to for now.
        public const string EndlessCoopBoardName = "ENDLESS_FURTHEST_COOP";
        private static int[] s_pendingCoopUpload;

        // MULTIPLAYER: "Invite Steam friends" in the co-op lobby. False when Steam is off.
        public static bool ShowRemotePlayInvite()
        {
#if !DISABLESTEAMWORKS
            if (!IsReady)
            {
                return false;
            }

            try
            {
                if (!SteamRemotePlay.ShowRemotePlayTogetherUI())
                {
                    SteamFriends.ActivateGameOverlayRemotePlayTogetherInviteDialog(CSteamID.Nil);
                }

                return true;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[Steam] Remote Play Together invite failed: " + exception.Message);
                return false;
            }
#else
            return false;
#endif
        }

        // Playtest 2026-12-09 (D9): Steam has no call that ends a Remote Play Together session. At a co-op run's
        // end this opens Steam's Remote Play UI, where the host can end it; true when it did (Steam runs and a
        // session is live), false otherwise - the caller then shows nothing.
        public static bool OfferRemotePlayEnd()
        {
#if !DISABLESTEAMWORKS
            if (!IsReady)
            {
                return false;
            }

            try
            {
                if (SteamRemotePlay.GetSessionCount() == 0)
                {
                    return false;
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[Steam] Remote Play session count failed: " + exception.Message);
                return false;
            }

            return ShowRemotePlayInvite();
#else
            return false;
#endif
        }

        // While the Steam overlay is up, and the frame it closes on, the game ignores its own pad and keys: the
        // press that closes the overlay (B, Esc) must not also act in the screen behind it.
        private static bool s_overlayActive;
        private static int s_overlayClosedFrame = -10;

        public static bool OverlayBlocksInput => s_overlayActive || Time.frameCount <= s_overlayClosedFrame + 1;

        private void OnOverlayActivated(bool active)
        {
            if (s_overlayActive && !active)
            {
                s_overlayClosedFrame = Time.frameCount;
            }

            s_overlayActive = active;
        }

        private const int BoardTop = 10;
        private const float BoardRefreshSeconds = 10f;

        public enum BoardState { SteamOff, Loading, Empty, Ready }

        public readonly struct LeaderboardRow
        {
            public LeaderboardRow(int rank, ulong steamId, int score, int seconds, int bosses, bool isSelf)
            {
                Rank = rank;
                SteamId = steamId;
                Score = score;
                Seconds = seconds;
                Bosses = bosses;
                IsSelf = isSelf;
            }

            public int Rank { get; }

            public ulong SteamId { get; }

            public int Score { get; }

            public int Seconds { get; }

            public int Bosses { get; }

            public bool IsSelf { get; }

            // Read on every draw: Steam fills in a stranger's name a moment after the download.
            public string Name => ResolveName(SteamId);
        }

        private static readonly List<LeaderboardRow> s_globalRows = new List<LeaderboardRow>();
        private static readonly List<LeaderboardRow> s_friendRows = new List<LeaderboardRow>();
        private static LeaderboardRow? s_ownRow;
        private static int s_loadsPending;
        private static bool s_boardLoaded;
        private static float s_lastRefresh = -BoardRefreshSeconds;
        private static int[] s_pendingUpload;
        private static SteamPlatform s_instance;

        // Raised when a download arrives or a name resolves; Records redraws on it.
        public static event System.Action LeaderboardChanged;

        public static IReadOnlyList<LeaderboardRow> EndlessRows(bool friends) => friends ? s_friendRows : s_globalRows;

        public static LeaderboardRow? EndlessOwnRow => s_ownRow;

        public static BoardState EndlessBoardState(bool friends)
        {
            if (!IsReady)
            {
                return BoardState.SteamOff;
            }

            if (!s_boardLoaded || s_loadsPending > 0)
            {
                return BoardState.Loading;
            }

            return EndlessRows(friends).Count == 0 ? BoardState.Empty : BoardState.Ready;
        }

        // Called when Records > Endless opens; at most every few seconds, the rest is the cache.
        public static void RefreshEndlessBoard()
        {
#if !DISABLESTEAMWORKS
            if (s_instance != null && IsReady && Time.unscaledTime - s_lastRefresh >= BoardRefreshSeconds)
            {
                s_lastRefresh = Time.unscaledTime;
                s_instance.DownloadBoard();
            }
#endif
        }

        // Playtest 2026-11-18 (Q8): renaming a profile with a gamepad opens Steam's on-screen keyboard.
        // False outside a Steam build, where the caller keeps its own keyboard entry. The callback
        // gets null when the player cancels.
        public static bool TryShowTextInput(string description, string existing, int maxLength, System.Action<string> onDismissed)
        {
#if !DISABLESTEAMWORKS
            if (s_instance == null || !IsReady)
            {
                return false;
            }

            s_instance._textDismissed ??= Callback<GamepadTextInputDismissed_t>.Create(s_instance.OnTextDismissed);
            s_instance._textCallback = onDismissed;
            return SteamUtils.ShowGamepadTextInput(EGamepadTextInputMode.k_EGamepadTextInputModeNormal,
                EGamepadTextInputLineMode.k_EGamepadTextInputLineModeSingleLine, description, (uint)maxLength, existing ?? string.Empty);
#else
            return false;
#endif
        }

        private static string ResolveName(ulong steamId)
        {
#if !DISABLESTEAMWORKS
            if (IsReady)
            {
                var name = SteamFriends.GetFriendPersonaName(new CSteamID(steamId));

                if (!string.IsNullOrEmpty(name) && name != "[unknown]")
                {
                    return name;
                }
            }
#endif
            return "...";
        }

#if !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var host = new GameObject("SteamPlatform");
            DontDestroyOnLoad(host);
            host.AddComponent<SteamPlatform>();
        }
#endif

        private void Awake()
        {
            AchievementLedger.Earned += OnEarned;
            AchievementLedger.Evaluated += OnEvaluated;
            Heartforge.SaveSystem.RunHistoryRecorder.EndlessRecorded += OnEndlessRecorded;
            s_instance = this;
#if !DISABLESTEAMWORKS
            if (!Packsize.Test() || !DllCheck.Test())
            {
                Debug.LogWarning("[Steam] Steamworks.NET packsize or DLL check failed - Steam stays off");
                return;
            }

            try
            {
                var result = SteamAPI.InitEx(out var message);
                IsReady = result == ESteamAPIInitResult.k_ESteamAPIInitResult_OK;
                Debug.Log(IsReady
                    ? "[Steam] ready, app " + SteamUtils.GetAppID() + ", user " + SteamUser.GetSteamID().m_SteamID
                    : "[Steam] not started (" + result + ": " + message + ") - achievements stay in the save until a start through Steam");

                if (IsReady)
                {
                    FindBoard();
                    _overlayActivated = Callback<GameOverlayActivated_t>.Create(result => OnOverlayActivated(result.m_bActive != 0));

                    // COOP_ONLINE step 1, hidden: invites and the launch options that start a session.
                    HookLobbyCallbacks();
                    ReadNetCommandLine();
                }
            }
            catch (System.DllNotFoundException exception)
            {
                Debug.LogWarning("[Steam] steam_api64.dll missing - Steam stays off: " + exception.Message);
            }
#endif
        }

        private void OnDestroy()
        {
            AchievementLedger.Earned -= OnEarned;
            AchievementLedger.Evaluated -= OnEvaluated;
            Heartforge.SaveSystem.RunHistoryRecorder.EndlessRecorded -= OnEndlessRecorded;

            if (s_instance == this)
            {
                s_instance = null;
            }
#if !DISABLESTEAMWORKS
            if (IsReady)
            {
                StoreIfRequested();
                SteamAPI.Shutdown();
                IsReady = false;
            }
#endif
        }

        private void Update()
        {
#if !DISABLESTEAMWORKS
            if (!IsReady)
            {
                return;
            }

            SteamAPI.RunCallbacks();

            // Steam refuses an API name it does not know - until the achievements are published in
            // Steamworks, every one. Kept and retried, so publishing later needs no new build.
            if (_pending.Count > 0 && Time.unscaledTime >= _nextRetry)
            {
                _nextRetry = Time.unscaledTime + 30f;
                var names = new List<string>(_pending);

                for (var index = 0; index < names.Count; index++)
                {
                    TryUnlock(names[index]);
                }
            }

            StoreIfRequested();
#endif
        }

        // Kept until the board is found, so a run that ends while Steam is still answering uploads too.
        private void OnEndlessRecorded(Heartforge.SaveSystem.RunHistoryEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            var upload = new[] { entry.EndlessScore, Mathf.RoundToInt(entry.ElapsedActiveSeconds), entry.BossesBeaten };

            if (entry.CoopPlayers > 1)
            {
                s_pendingCoopUpload = upload;
            }
            else
            {
                s_pendingUpload = upload;
            }
#if !DISABLESTEAMWORKS
            UploadIfReady();
#endif
        }

        private void OnEarned(string apiName)
        {
            _pending.Add(apiName);
            _nextRetry = 0f;
        }

        // The profile's whole list: whatever Steam does not show as unlocked yet gets unlocked.
        private void OnEvaluated(IReadOnlyList<string> apiNames)
        {
            for (var index = 0; apiNames != null && index < apiNames.Count; index++)
            {
                _pending.Add(apiNames[index]);
            }

            _nextRetry = 0f;
        }

#if !DISABLESTEAMWORKS
        private void TryUnlock(string apiName)
        {
            if (!SteamUserStats.GetAchievement(apiName, out var achieved))
            {
                if (_unknown.Add(apiName))
                {
                    Debug.Log("[Steam] achievement " + apiName + " is not known to Steam yet (not published?) - will retry");
                }

                return;
            }

            _pending.Remove(apiName);

            if (achieved)
            {
                return;
            }

            if (SteamUserStats.SetAchievement(apiName))
            {
                _storeRequested = true;
                Debug.Log("[Steam] unlocked " + apiName);
            }
        }

        private SteamLeaderboard_t _board;
        private bool _boardFound;
        private CallResult<LeaderboardFindResult_t> _findCall;
        private CallResult<LeaderboardScoreUploaded_t> _uploadCall;
        private CallResult<LeaderboardScoresDownloaded_t> _globalCall;
        private CallResult<LeaderboardScoresDownloaded_t> _ownCall;
        private CallResult<LeaderboardScoresDownloaded_t> _friendsCall;
        private Callback<PersonaStateChange_t> _personaChanged;
        private Callback<GamepadTextInputDismissed_t> _textDismissed;
        private Callback<GameOverlayActivated_t> _overlayActivated;
        private System.Action<string> _textCallback;

        private void OnTextDismissed(GamepadTextInputDismissed_t result)
        {
            var callback = _textCallback;
            _textCallback = null;
            string text = null;

            if (result.m_bSubmitted)
            {
                SteamUtils.GetEnteredGamepadTextInput(out text, SteamUtils.GetEnteredGamepadTextLength() + 1);
            }

            callback?.Invoke(text);
        }

        // FindOrCreate: the board needs no entry in Steamworks first; it appears there after the
        // first call and only needs a display name set on the Steamworks page.
        private void FindBoard()
        {
            _findCall = CallResult<LeaderboardFindResult_t>.Create(OnBoardFound);
            _uploadCall = CallResult<LeaderboardScoreUploaded_t>.Create(OnScoreUploaded);
            _globalCall = CallResult<LeaderboardScoresDownloaded_t>.Create((result, failed) => OnDownloaded(result, failed, s_globalRows, false));
            _ownCall = CallResult<LeaderboardScoresDownloaded_t>.Create(OnOwnDownloaded);
            _friendsCall = CallResult<LeaderboardScoresDownloaded_t>.Create((result, failed) => OnDownloaded(result, failed, s_friendRows, true));
            _personaChanged = Callback<PersonaStateChange_t>.Create(_ => LeaderboardChanged?.Invoke());
            _findCall.Set(SteamUserStats.FindOrCreateLeaderboard(EndlessBoardName,
                ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending, ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric));
            _coopFindCall = CallResult<LeaderboardFindResult_t>.Create((result, failed) =>
            {
                _coopBoardFound = !failed && result.m_bLeaderboardFound != 0;
                _coopBoard = result.m_hSteamLeaderboard;
                UploadIfReady();
            });
            _coopUploadCall = CallResult<LeaderboardScoreUploaded_t>.Create((result, failed) =>
                Debug.Log("[Steam] co-op Endless score " + result.m_nScore + (failed || result.m_bSuccess == 0 ? " not uploaded" : " uploaded")));
            _coopFindCall.Set(SteamUserStats.FindOrCreateLeaderboard(EndlessCoopBoardName,
                ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending, ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric));
        }

        private void OnBoardFound(LeaderboardFindResult_t result, bool failed)
        {
            _boardFound = !failed && result.m_bLeaderboardFound != 0;
            _board = result.m_hSteamLeaderboard;
            Debug.Log(_boardFound ? "[Steam] leaderboard " + EndlessBoardName + " ready" : "[Steam] leaderboard " + EndlessBoardName + " not found (failed=" + failed + ")");

            if (_boardFound)
            {
                UploadIfReady();
            }
        }

        private SteamLeaderboard_t _coopBoard;
        private bool _coopBoardFound;
        private CallResult<LeaderboardFindResult_t> _coopFindCall;
        private CallResult<LeaderboardScoreUploaded_t> _coopUploadCall;

        private void UploadIfReady()
        {
            if (IsReady && _coopBoardFound && s_pendingCoopUpload != null)
            {
                var coop = s_pendingCoopUpload;
                s_pendingCoopUpload = null;
                var coopDetails = new[] { coop[1], coop[2] };
                _coopUploadCall.Set(SteamUserStats.UploadLeaderboardScore(_coopBoard, ELeaderboardUploadScoreMethod.k_ELeaderboardUploadScoreMethodKeepBest, coop[0], coopDetails, coopDetails.Length));
            }

            if (!IsReady || !_boardFound || s_pendingUpload == null)
            {
                return;
            }

            var upload = s_pendingUpload;
            s_pendingUpload = null;
            var details = new[] { upload[1], upload[2] };
            _uploadCall.Set(SteamUserStats.UploadLeaderboardScore(_board, ELeaderboardUploadScoreMethod.k_ELeaderboardUploadScoreMethodKeepBest, upload[0], details, details.Length));
        }

        private void OnScoreUploaded(LeaderboardScoreUploaded_t result, bool failed)
        {
            Debug.Log("[Steam] Endless score " + result.m_nScore + (failed || result.m_bSuccess == 0 ? " not uploaded" : result.m_bScoreChanged != 0 ? " is a new best, rank " + result.m_nGlobalRankNew : " uploaded, the old best stays"));
            s_lastRefresh = Time.unscaledTime;
            DownloadBoard();
        }

        private void DownloadBoard()
        {
            if (!_boardFound)
            {
                return;
            }

            s_loadsPending = 3;
            _globalCall.Set(SteamUserStats.DownloadLeaderboardEntries(_board, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, 1, BoardTop));
            _ownCall.Set(SteamUserStats.DownloadLeaderboardEntries(_board, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobalAroundUser, 0, 0));
            _friendsCall.Set(SteamUserStats.DownloadLeaderboardEntries(_board, ELeaderboardDataRequest.k_ELeaderboardDataRequestFriends, 0, 0));
        }

        private static void OnDownloaded(LeaderboardScoresDownloaded_t result, bool failed, List<LeaderboardRow> into, bool friends)
        {
            into.Clear();

            if (!failed)
            {
                ReadEntries(result, into, friends);
            }

            FinishLoad();
        }

        private static void OnOwnDownloaded(LeaderboardScoresDownloaded_t result, bool failed)
        {
            var rows = new List<LeaderboardRow>();

            if (!failed)
            {
                ReadEntries(result, rows, false);
            }

            s_ownRow = null;

            for (var index = 0; index < rows.Count; index++)
            {
                if (rows[index].IsSelf)
                {
                    s_ownRow = rows[index];
                }
            }

            FinishLoad();
        }

        // Friends are ranked among themselves (the download returns all of them, the player too).
        private static void ReadEntries(LeaderboardScoresDownloaded_t result, List<LeaderboardRow> into, bool friends)
        {
            var self = SteamUser.GetSteamID();
            var details = new int[2];
            var count = friends ? Mathf.Min(result.m_cEntryCount, BoardTop) : result.m_cEntryCount;

            for (var index = 0; index < count; index++)
            {
                if (!SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, index, out var entry, details, details.Length))
                {
                    continue;
                }

                SteamFriends.RequestUserInformation(entry.m_steamIDUser, true);
                into.Add(new LeaderboardRow(friends ? index + 1 : entry.m_nGlobalRank, entry.m_steamIDUser.m_SteamID, entry.m_nScore,
                    entry.m_cDetails > 0 ? details[0] : 0, entry.m_cDetails > 1 ? details[1] : 0, entry.m_steamIDUser == self));
            }
        }

        private static void FinishLoad()
        {
            s_loadsPending = Mathf.Max(0, s_loadsPending - 1);
            s_boardLoaded |= s_loadsPending == 0;
            LeaderboardChanged?.Invoke();
        }

        // One StoreStats per frame however many unlocked: it is what shows the Steam toast and
        // sends them to the server, and Valve rate-limits it.
        private void StoreIfRequested()
        {
            if (_storeRequested)
            {
                _storeRequested = false;
                SteamUserStats.StoreStats();
            }
        }
#endif
    }
}
