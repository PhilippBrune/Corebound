#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System.Collections.Generic;
using Corebound.MetaProgression;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Corebound.Platform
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
    public sealed class SteamPlatform : MonoBehaviour
    {
        public const uint AppId = 5420920;

        private readonly HashSet<string> _pending = new HashSet<string>();
        private readonly HashSet<string> _unknown = new HashSet<string>();
        private bool _storeRequested;
        private float _nextRetry;

        public static bool IsReady { get; private set; }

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
