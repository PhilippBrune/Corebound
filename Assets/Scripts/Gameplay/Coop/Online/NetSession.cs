using System;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using Heartforge.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // Specs/DIY/COOP_ONLINE_2026-11-23.md, step 1 (owner's go 2026-11-23, hidden until the later
    // steps exist): two copies of the game connect - over Steam (a Steam lobby, Valve's relay, the
    // host's Steam ID as the address) in a Steam start, or over Unity Transport on an address for
    // development - and each sees the other's player as a ghost walking where they walk. Nothing of the
    // run is shared yet: each copy runs its own waves until step 3 makes the host own them.
    //
    // Started from NetRequest.txt in the Editor ("host", "join <address>", "stop") or the command line
    // (-nethost, -netjoin <address>, Steam's +connect_lobby <id>). Never offered in the menus.
    public sealed class NetSession : MonoBehaviour
    {
        public const ushort DevPort = 7777;
        private const string AvatarPrefabPath = "Net/NetAvatar";
        private const string EnemyPrefabPath = "Net/NetEnemy";

        private static NetSession s_instance;
        private NetworkManager _manager;

        public static bool IsRunning => s_instance != null && s_instance._manager != null && s_instance._manager.IsListening;

        public static bool IsHost => IsRunning && s_instance._manager.IsHost;

        // A client follows the host's run (step 3): its waves, enemies and bosses come from the host.
        public static bool IsFollower => IsRunning && !s_instance._manager.IsHost;

        // Players on other PCs, for the co-op scaling of the run. Counted from the avatars, which every
        // copy has: a client sized its arena for one player in 0.2.2 and saw other walls than the host.
        public static int RemotePlayerCount => IsRunning ? Mathf.Max(0, NetAvatar.All.Count - 1) : 0;

        // This copy has joined someone else's session: the main menu opens the lobby as a client.
        public static event Action JoinedAsClient;

        // The host started the run: endless, Heat.
        public static event Action<bool, int> RunStarted;

        // The host left or the connection to it dropped (a client only).
        public static event Action HostLost;

        // The host let this player back into its running run (step 8): endless, Heat, the run's seed.
        public static event Action<bool, int, int> RejoinRequested;

        // Between the rejoin and the run starting the main menu must not open the lobby.
        public static bool Rejoining { get; private set; }

        internal static void RaiseRejoin(bool endless, int heat, int seed)
        {
            Rejoining = true;
            RejoinRequested?.Invoke(endless, heat, seed);
        }

        // Clients that connected while the host's run plays: told to start their copy once their avatar exists.
        private static readonly System.Collections.Generic.List<ulong> s_rejoining = new System.Collections.Generic.List<ulong>();

        // This copy stops on purpose: its own disconnect is not the host leaving.
        private static bool s_leaving;

        // This client got in; a connection that ends before that was refused.
        private static bool s_joined;

        internal static void RaiseRunStarted(bool endless, int heat) => RunStarted?.Invoke(endless, heat);

        // The stage the host's run started on (NetAvatar.StartRunRpc); a client's new run starts there too.
        public static int HostStartStage { get; internal set; } = 1;

        // Unity Transport's default is 30 s before a crashed peer counts as gone; a friend should know
        // sooner. Steam's connection timeout is already 10 s by default.
        private const int DisconnectTimeoutMs = 10000;

        public static string Describe()
        {
            if (!IsRunning)
            {
                return "off";
            }

            var manager = s_instance._manager;
            return (manager.IsHost ? "host" : "client") + " clients=" + manager.ConnectedClientsIds.Count + " transport=" + manager.NetworkConfig.NetworkTransport.GetType().Name;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
            JoinedAsClient = null;
            RunStarted = null;
            HostLost = null;
            RejoinRequested = null;
            Rejoining = false;
            HostStartStage = 1;
            s_rejoining.Clear();
            s_leaving = false;
            NetAvatar.All.Clear();
            NetTeamHands.Clear();
            ArenaLayoutRuntime.SharedSeed = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ReadCommandLine()
        {
            var args = Environment.GetCommandLineArgs();

            for (var index = 0; index < args.Length; index++)
            {
                if (args[index] == "-nethost")
                {
                    StartDevHost();
                }
                else if (args[index] == "-netjoin" && index + 1 < args.Length)
                {
                    StartDevClient(args[index + 1]);
                }
            }
        }

        // Development: Unity Transport on this machine's network.
        public static bool StartDevHost()
        {
            var session = Ensure(useSteam: false);
            ((UnityTransport)session._manager.NetworkConfig.NetworkTransport).SetConnectionData("0.0.0.0", DevPort);
            return session.Begin(host: true);
        }

        public static bool StartDevClient(string address)
        {
            var session = Ensure(useSteam: false);
            ((UnityTransport)session._manager.NetworkConfig.NetworkTransport).SetConnectionData(address, DevPort);
            return session.Begin(host: false);
        }

        // Steam: the host behind a Steam lobby; a client connects to the lobby owner's Steam ID.
        public static bool StartSteamHost()
        {
            return Ensure(useSteam: true).Begin(host: true);
        }

        public static bool StartSteamClient(ulong hostSteamId)
        {
            var session = Ensure(useSteam: true);
            Heartforge.Platform.SteamPlatform.SetNetTarget(session._manager.NetworkConfig.NetworkTransport, hostSteamId);
            return session.Begin(host: false);
        }

        public static void Stop()
        {
            if (s_instance != null && s_instance._manager != null && s_instance._manager.IsListening)
            {
                s_leaving = true;
                s_instance._manager.Shutdown();
                Debug.Log("[Net] stopped");
            }

            ArenaLayoutRuntime.SharedSeed = 0;
            GameplayTimeScaleGuard.Release(GameplayTimeScaleGuard.RemoteHolder);
        }

        // A Steam lobby whose host has another build: say so without connecting.
        public static void RefuseJoin(string reason)
        {
            if (s_instance == null)
            {
                Ensure(useSteam: true);
            }

            Debug.Log("[Net] version: not joining, " + reason + ", this copy " + NetRoster.Version);
            NetChat.Notice(NetRoster.DescribeRefusal(reason), NetChat.NoticeSeconds);
        }

        private static NetSession Ensure(bool useSteam)
        {
            if (s_instance != null && s_instance._manager != null)
            {
                if (s_instance._manager.IsListening)
                {
                    s_instance._manager.Shutdown();
                }

                Destroy(s_instance.gameObject);
            }

            var root = new GameObject("NetSession");
            DontDestroyOnLoad(root);
            root.SetActive(false);
            s_instance = root.AddComponent<NetSession>();
            NetworkTransport transport = useSteam
                ? Heartforge.Platform.SteamPlatform.CreateNetTransport(root)
                : root.AddComponent<UnityTransport>();
            if (transport is UnityTransport unityTransport)
            {
                unityTransport.DisconnectTimeoutMS = DisconnectTimeoutMs;
            }

            var manager = root.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                // Step 1: each copy keeps its own scenes; the host owns them from step 3 on.
                EnableSceneManagement = false,
                // Step 8: while a run plays, only its own players may come back in (NetRoster).
                ConnectionApproval = true,
                // Up to 0.4.3 this was 0: Netcode itself turns away a build without the version check, as host and
                // as client (an old host lets anyone into its lobby). Leave it at 1: later builds are told apart
                // by NetRoster, which can name both versions.
                ProtocolVersion = 1,
            };
            manager.ConnectionApprovalCallback = NetRoster.Approve;
            var avatar = UnityEngine.Resources.Load<GameObject>(AvatarPrefabPath);

            if (avatar != null)
            {
                manager.NetworkConfig.PlayerPrefab = avatar;
            }
            else
            {
                Debug.LogError("[Net] the avatar prefab is missing: Resources/" + AvatarPrefabPath);
            }

            // Step 3: the host's enemies as proxies; both ends must know the prefab.
            var enemy = UnityEngine.Resources.Load<GameObject>(EnemyPrefabPath);

            if (enemy != null)
            {
                manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = enemy });
                root.AddComponent<NetEnemyHost>().Configure(enemy);
                root.AddComponent<NetBossMarks>();
                root.AddComponent<NetTeamHands>();
                root.AddComponent<NetSpectate>();
                root.AddComponent<NetCheck>();
            }
            else
            {
                Debug.LogError("[Net] the enemy proxy prefab is missing: Resources/" + EnemyPrefabPath);
            }

            root.SetActive(true);
            s_instance._manager = manager;
            NetChat.Ensure(root.transform);
            manager.OnClientConnectedCallback += id =>
            {
                Debug.Log("[Net] client " + id + " connected (" + Describe() + ")");

                if (!manager.IsHost && id == manager.LocalClientId)
                {
                    s_joined = true;
                    JoinedAsClient?.Invoke();
                }
                else if (manager.IsHost && id != NetworkManager.ServerClientId && NetRoster.RunPlaying)
                {
                    s_rejoining.Add(id);
                }
            };
            manager.OnClientDisconnectCallback += id =>
            {
                Debug.Log("[Net] client " + id + " disconnected");

                // A client only hears of its own disconnect: the host is gone.
                if (!manager.IsServer)
                {
                    OnHostLost();
                }
            };
            return s_instance;
        }

        private void OnEnable()
        {
            CombatEvents.DamageTaken += NetShots.OnDamageTaken;
            CombatEvents.CombatantDied += NetShots.OnCombatantDied;
            WaveEvents.WaveCompleted += StandUpAfterWave;
            Heartforge.Gameplay.Bosses.BossEvents.OnBossDefeated += StandUpAfterBoss;
        }

        private void OnDisable()
        {
            CombatEvents.DamageTaken -= NetShots.OnDamageTaken;
            CombatEvents.CombatantDied -= NetShots.OnCombatantDied;
            WaveEvents.WaveCompleted -= StandUpAfterWave;
            Heartforge.Gameplay.Bosses.BossEvents.OnBossDefeated -= StandUpAfterBoss;
            GameplayTimeScaleGuard.Release(GameplayTimeScaleGuard.RemoteHolder);
        }

        private void LateUpdate()
        {
            NetShots.Flush();
        }

        // This copy's own screens that the other copies wait for, and that this copy does not wait over:
        // the card reward, the shop and the Endless round market, the choices that hold the next wave or round, and the end of a stage
        // after its boss (relic, a weapon waiting for a slot, "boss defeated"). Without them a client
        // still choosing missed the host's next waves, or its next stage (online test, 2026-11-24). The
        // weapon menu between waves is left out: it never freezes a solo run either, and a weapon still
        // waiting for a slot when the wave starts simply waits for the next intermission.
        private static Heartforge.Gameplay.Shop.ShopService s_shop;
        private static WaveManager s_waves;
        private static float s_nextShopLookup;

        public static bool LocalScreenOpen => LocalScreenName != null;

        private static string LocalScreenName
        {
            get
            {
                if ((s_shop == null || s_waves == null) && Time.unscaledTime >= s_nextShopLookup)
                {
                    s_nextShopLookup = Time.unscaledTime + 1f;
                    s_shop = FindFirstObjectByType<Heartforge.Gameplay.Shop.ShopService>();
                    s_waves = FindFirstObjectByType<WaveManager>();
                }

                return Heartforge.Gameplay.Cards.CardRewardController.AnyOpen ? "reward"
                    : Heartforge.UI.Gameplay.EndlessMarketPresenter.IsOpen ? "market"
                    : s_shop != null && s_shop.IsOpen ? "shop"
                    : s_waves != null && s_waves.IsFinishingStage ? "stage end"
                    : null;
            }
        }

        // "Freeze for all" (owner, 2026-11-24): a tutorial beat or run end on any copy - or its card reward
        // or shop - stops the other copies' time until it closes; a copy's own screen still opens over the
        // wait, and a copy with its own screen open does not wait. The pause (NetPause) holds every copy the
        // same way until its own pause menu takes the freeze over.
        private static void FollowRemoteFreeze()
        {
            NetAvatar holder = null;

            // Left the run, still in the session: the others' screens must not freeze this copy's main menu.
            var inRun = PlayerCombatController.Primary != null;
            // The boss's arrival runs on game time and locks the input: it plays out first, or nobody could confirm.
            var paused = inRun && NetPause.IsOpen;
            var pauseHolds = paused && !Heartforge.Gameplay.Bosses.BossIntroDirector.IsAnyPlaying;

            foreach (var avatar in NetAvatar.All)
            {
                if (inRun && IsRunning && avatar != null && !avatar.IsOwner && avatar.InRun && avatar.IsHolding)
                {
                    holder = avatar;
                    break;
                }
            }

            if ((holder != null || pauseHolds) && !LocalScreenOpen)
            {
                GameplayTimeScaleGuard.TryAcquire(GameplayTimeScaleGuard.RemoteHolder);
            }
            else
            {
                GameplayTimeScaleGuard.Release(GameplayTimeScaleGuard.RemoteHolder);
            }

            NetChat.SetBanner(paused
                ? (WaveStatePresenter.OnlinePauseShown ? string.Empty : NetPause.Title())
                : holder != null && GameplayTimeScaleGuard.IsHeldByRemote
                ? LocalizationService.Resolve("Waiting for ", "Warte auf ") + holder.DisplayNameOrSeat() + " ..."
                : NetSpectate.Label);
        }

        // Owner, 2026-11-24: a player down on this PC watches a teammate (NetSpectate) until the wave or
        // the boss is beaten, then stands up at 10 % - the rule CoopDirector keeps for two or more players
        // on one PC. Everyone down loses the run (WaveManager, CoopPlayers.AnyAlive).
        private static void StandUpAfterWave(WaveProgressEventArgs eventArgs) => StandUpFallen("wave " + eventArgs.WaveIndex);

        private static void StandUpAfterBoss(Heartforge.Gameplay.Bosses.BossEventArgs eventArgs) => StandUpFallen("the boss");

        private static void StandUpFallen(string beaten)
        {
            var player = PlayerCombatController.Primary;

            if (IsRunning && !CoopSession.IsActive && player != null && !player.IsAlive)
            {
                player.Revive(CoopDirector.StandUpHealth(player));
                Debug.Log("[Net] this player stands up after " + beaten);
            }
        }

        // A follower's view, every five seconds, for testing; with -netshots also a screenshot.
        private float _nextFollowerLog;
        private ArenaEventData _shotEvent;
        private Heartforge.Gameplay.Arena.ArenaObjectiveRuntime _shotCache;
        private int _shot;

        // -netautofire (testing, beside -netautoready): a client without hands fires its first weapon at
        // the nearest of the host's enemies four times a second, and jumps onto a Salvage Cache that has shown
        // for CacheJumpSeconds (it has no way around the walls), so the host sees it stand there and claims for it.
        private static readonly bool s_autoFire = Array.IndexOf(Environment.GetCommandLineArgs(), "-netautofire") >= 0;
        private static readonly bool s_autoReady = Array.IndexOf(Environment.GetCommandLineArgs(), "-netautoready") >= 0;
        private const float AutoChoiceSeconds = 2f;
        private float _screenOpenedAt = -1f;

        // -netautoready also dismisses a first-open hint, takes the first card, skips the shop, declines a
        // weapon waiting for a slot and moves past "boss defeated" (two seconds apart), or the host would
        // wait for a client without hands forever.
        private void TickAutoChoice()
        {
            if (!s_autoReady || !IsFollower || !LocalScreenOpen)
            {
                _screenOpenedAt = -1f;
                return;
            }

            if (_screenOpenedAt < 0f)
            {
                _screenOpenedAt = Time.unscaledTime;
            }

            if (Time.unscaledTime - _screenOpenedAt < AutoChoiceSeconds)
            {
                return;
            }

            _screenOpenedAt = Time.unscaledTime;

            // A first-open hint card over the screen blocks its choice until it is dismissed.
            if (ScreenHints.IsShowing)
            {
                ScreenHints.Hide();
                return;
            }

            var reward = FindFirstObjectByType<Heartforge.Gameplay.Cards.CardRewardController>();

            if (reward != null && reward.IsOpen && !reward.PrimaryPicked)
            {
                // -netteamcard (0.2.8 test): a team card when one is offered.
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-netteamcard") >= 0)
                {
                    var offer = reward.GetCurrentOffer();

                    for (var index = 0; offer != null && index < offer.Count; index++)
                    {
                        if (offer[index] != null && offer[index].HasTag(Heartforge.Gameplay.Cards.CardTagType.Team))
                        {
                            reward.SelectIndex(index);
                            Debug.Log("[Net] test client takes the team card " + offer[index].DisplayName);
                            break;
                        }
                    }
                }

                reward.ConfirmSelection();
            }
            else if (Heartforge.UI.Gameplay.EndlessMarketPresenter.IsOpen)
            {
                Heartforge.UI.Gameplay.EndlessMarketPresenter.LeaveOpenMarket();
            }
            else if (Heartforge.Gameplay.Relics.RelicChoicePresenter.IsOpen)
            {
                Heartforge.Gameplay.Relics.RelicChoicePresenter.TakeFirstOpenOffer();
            }
            else if (s_shop != null && s_shop.IsOpen)
            {
                s_shop.RequestSkip();
            }
            else if (PlayerCombatController.Primary != null && PlayerCombatController.Primary.HasPendingWeapon)
            {
                PlayerCombatController.Primary.DeclinePendingWeapon();
            }
            else
            {
                Heartforge.Story.StoryDirector.ContinuePanel();
            }
        }

        // -netautoready also confirms a pause, two seconds in. -netpause: this test client pauses the run
        // itself, once, in a fight from wave 2.
        private static readonly bool s_testPause = Array.IndexOf(Environment.GetCommandLineArgs(), "-netpause") >= 0;
        private bool _testPaused;
        private float _pauseSeenAt = -1f;

        private void TickTestPause()
        {
            if (!IsFollower || PlayerCombatController.Primary == null)
            {
                return;
            }

            if (!NetPause.IsOpen)
            {
                _pauseSeenAt = -1f;

                if (s_testPause && !_testPaused && NetAvatar.Host != null && NetAvatar.Host.RunState == (int)WaveState.Combat && NetAvatar.Host.RunWave >= 2)
                {
                    _testPaused = true;
                    Debug.Log("[Net] pause asked for by this test client");
                    NetPause.RequestOpen();
                }

                return;
            }

            if (_pauseSeenAt < 0f)
            {
                _pauseSeenAt = Time.unscaledTime;
                Debug.Log("[Net] pause here: " + NetPause.Title() + "  " + NetPause.Describe(false));
            }

            if (s_autoReady && Time.unscaledTime - _pauseSeenAt >= AutoChoiceSeconds)
            {
                NetPause.SetReady(true);
            }
        }

        // The host counts every hit; each friend's copy gets its own player's damage split every few seconds
        // and once more when the run ends (its run-end page opens 0.3 s later).
        // shortcut: a page already open is not redrawn, so on a worse connection it can miss the last seconds.
        private const float SplitSeconds = 5f;
        private float _nextSplit;
        private bool _splitRunEnded;

        private void TickDamageSplit()
        {
            var host = NetAvatar.Local;

            if (!IsHost || host == null || !host.InRun)
            {
                return;
            }

            var ended = host.RunState == (int)WaveState.Failed || host.RunState == (int)WaveState.Completed;

            if (Time.unscaledTime < _nextSplit && ended == _splitRunEnded)
            {
                return;
            }

            _nextSplit = Time.unscaledTime + SplitSeconds;
            var last = ended && !_splitRunEnded;
            _splitRunEnded = ended;

            foreach (var avatar in NetAvatar.All)
            {
                if (avatar == null || avatar.IsOwner || !avatar.InRun)
                {
                    continue;
                }

                var parts = RunDamageLedger.SeatSplit(avatar.Seat, out var weaponIds);
                avatar.DamageSplitRpc(parts, new Unity.Collections.FixedString512Bytes(weaponIds), last);

                if (last)
                {
                    Debug.Log("[Net] damage split to P" + (avatar.Seat + 1) + " (run end): " + weaponIds);
                }
            }
        }

        // -netgrant Card_A,Card_B (testing): this copy's player holds those cards from the run's start, so a
        // test proves a team effect without waiting for the card to be offered (COOP_ONLINE 13, B5).
        private static readonly string s_grant = ArgAfter("-netgrant");
        private bool _granted;

        private static string ArgAfter(string name)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private void TickGrant()
        {
            var hand = PlayerCombatController.Primary != null ? PlayerCombatController.Primary.Cards : null;

            if (_granted || s_grant == null || !IsRunning || hand == null)
            {
                return;
            }

            _granted = true;

            foreach (var name in s_grant.Split(','))
            {
                var card = Array.Find(UnityEngine.Resources.FindObjectsOfTypeAll<Heartforge.Gameplay.Cards.CardData>(), data => data != null && data.name == name.Trim());
                Debug.Log("[Net] test grant " + name + ": " + (card != null && hand.TryApplyCard(card) ? "held" : "not found or refused"));
            }
        }

        private const float AutoFireSeconds = 0.25f;
        private const float CacheJumpSeconds = 1.5f;
        private float _nextAutoFire;

        private void TickAutoFire()
        {
            var player = PlayerCombatController.Primary;

            if (!s_autoFire || !IsFollower || player == null || !player.IsAlive || Time.time < _nextAutoFire)
            {
                return;
            }

            _nextAutoFire = Time.time + AutoFireSeconds;
            var cache = Heartforge.Gameplay.Arena.ArenaObjectiveRuntime.Live;

            if (cache != null && cache.LifetimeSeconds - cache.RemainingSeconds > CacheJumpSeconds)
            {
                player.Teleport(cache.transform.position);
            }

            Transform nearest = null;
            var best = float.MaxValue;

            foreach (var enemy in FindObjectsByType<NetEnemy>(FindObjectsSortMode.None))
            {
                var distance = (enemy.transform.position - player.transform.position).sqrMagnitude;

                if (distance < best)
                {
                    best = distance;
                    nearest = enemy.transform;
                }
            }

            if (nearest != null)
            {
                player.FireCopy(player.transform.position, ((Vector2)(nearest.position - player.transform.position)).normalized);
            }
        }

        // The host: a rejoined player's avatar is there - tell its copy to start the run.
        private static void TickRejoins()
        {
            for (var index = s_rejoining.Count - 1; index >= 0 && IsHost; index--)
            {
                var avatar = NetAvatar.All.Find(candidate => candidate != null && candidate.OwnerClientId == s_rejoining[index]);
                var host = NetAvatar.Local;

                if (avatar != null && host != null)
                {
                    avatar.RejoinRunRpc(host.Endless, host.Heat, ArenaLayoutRuntime.SharedSeed);
                    s_rejoining.RemoveAt(index);
                }
            }
        }

        private float _nextStripCheck;

        // Every other player's name and health in the HUD's team strip (beside the head bars).
        private void TickTeamStrip()
        {
            if (!IsRunning || Time.unscaledTime < _nextStripCheck || PlayerCombatController.Primary == null)
            {
                return;
            }

            _nextStripCheck = Time.unscaledTime + 0.5f;
            var waves = FindFirstObjectByType<WaveManager>();

            if (waves == null)
            {
                return;
            }

            var strip = waves.gameObject.GetOrAdd<CoopTeamStrip>();

            foreach (var avatar in NetAvatar.All)
            {
                if (avatar != null && !avatar.IsOwner && avatar.InRun && !strip.Has(avatar))
                {
                    strip.AddRemote(avatar);
                }
            }
        }

        private void Update()
        {
            NetPause.Tick();
            FollowRemoteFreeze();
            TickAutoFire();
            TickAutoChoice();
            TickTestPause();
            TickDamageSplit();
            TickGrant();
            TickRejoins();
            TickTeamStrip();
            NetRelics.Tick();

            if (Rejoining && PlayerCombatController.Primary != null)
            {
                Rejoining = false;
            }

            // An announced arena event: the next line and shot 0.5 s into the wave, while its banner shows.
            if (IsFollower && ArenaEventRuntime.Announced != _shotEvent)
            {
                _shotEvent = ArenaEventRuntime.Announced;
                _nextFollowerLog = _shotEvent != null ? Mathf.Min(_nextFollowerLog, Time.unscaledTime + 0.5f) : _nextFollowerLog;
            }

            // And for a Salvage Cache, before the test client jumps onto it.
            if (IsFollower && Heartforge.Gameplay.Arena.ArenaObjectiveRuntime.Live != _shotCache)
            {
                _shotCache = Heartforge.Gameplay.Arena.ArenaObjectiveRuntime.Live;
                _nextFollowerLog = _shotCache != null ? Mathf.Min(_nextFollowerLog, Time.unscaledTime + 0.5f) : _nextFollowerLog;
            }

            if (!IsFollower || Time.unscaledTime < _nextFollowerLog)
            {
                return;
            }

            _nextFollowerLog = Time.unscaledTime + 5f;
            var waves = FindFirstObjectByType<Heartforge.Gameplay.Waves.WaveManager>();

            if (waves == null)
            {
                return;
            }

            Debug.Log("[Net] follower: stage " + waves.StageIndex + " wave " + waves.CurrentWaveNumber + " " + waves.State
                + " proxies=" + FindObjectsByType<NetEnemy>(FindObjectsSortMode.None).Length
                + " own enemies=" + FindObjectsByType<Heartforge.Gameplay.Enemies.EnemyRuntimeController>(FindObjectsSortMode.None).Length
                + " host " + (NetAvatar.Host != null ? (Heartforge.Gameplay.Waves.WaveState)NetAvatar.Host.RunState + " wave " + NetAvatar.Host.RunWave : "none")
                + " " + NetShots.Describe() + " " + DescribeArena() + " mismatches=" + NetCheck.Mismatches);

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-netshots") >= 0)
            {
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Heartforge.SaveSystem.SaveRoot.Path, "net_client_" + (_shot++ % 8) + ".png"));
            }
        }

        // Both copies' arena and economy, for comparing the two logs.
        public static string DescribeArena()
        {
            var wallet = FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>();
            return "layout=" + (ArenaLayoutRuntime.VariantIndex + 1) + " mirrored=" + ArenaLayoutRuntime.Mirrored + " barricades=" + (ArenaLayoutRuntime.IsActive ? ArenaLayoutRuntime.DescribeBarricades() : "-")
                + " towers=" + FindObjectsByType<Heartforge.Gameplay.Towers.TowerRuntimeController>(FindObjectsSortMode.None).Length
                + " scrap=" + (wallet != null ? wallet.CurrentAmount : -1)
                + " freeze=" + GameplayTimeScaleGuard.HolderName + " screen=" + (LocalScreenName ?? "-")
                + " bossMarks=" + NetBossMarks.DrawnCount + " freezesDrawn=" + NetEnemy.FreezesDrawn
                + (Heartforge.Gameplay.Combat.DebugGodMode.NetGodActive ? " netgod" : string.Empty);
        }

        // Beta pack (owner, 2026-11-24): the host left. A friend's copy cannot play the host's run on
        // alone: it says so and goes back to the main menu (the run stays saved, as after "Leave the run").
        private static void OnHostLost()
        {
            if (s_leaving)
            {
                return;
            }

            s_leaving = true;
            Rejoining = false;
            var refusal = s_instance != null && s_instance._manager != null ? NetRoster.DescribeRefusal(s_instance._manager.DisconnectReason) : null;
            Debug.Log("[Net] the host left" + (refusal != null ? " (refused: " + s_instance._manager.DisconnectReason + ")" : string.Empty));
            NetChat.Notice(refusal ?? (s_joined
                ? LocalizationService.Resolve("The connection to the host has ended. Back to the main menu.", "Die Verbindung zum Gastgeber ist beendet. Zurück zum Hauptmenü.")
                : LocalizationService.Resolve("Could not join. Check that you both have the same game version.", "Beitritt nicht möglich. Prüft, ob ihr beide dieselbe Spielversion habt.")),
                NetChat.NoticeSeconds);
            GameplayTimeScaleGuard.Release(GameplayTimeScaleGuard.RemoteHolder);
            NetRelics.HostLost();
            HostLost?.Invoke();

            if (PlayerCombatController.Primary != null)
            {
                WaveStatePresenter.LeaveRunToMainMenu();
            }
        }

        private bool Begin(bool host)
        {
            // The player is built with runInBackground off: a copy that lost focus (a friend alt-tabs, or
            // a test client behind the Editor) stopped ticking and its connection timed out.
            Application.runInBackground = true;
            s_leaving = false;
            Rejoining = false;
            // Who this is, so the host can let a player of its running run back in.
            _manager.NetworkConfig.ConnectionData = NetRoster.Payload(NetRoster.Version, NetRoster.Key);
            s_joined = false;
            Debug.Log("[Net] version " + NetRoster.Version);
            var started = host ? _manager.StartHost() : _manager.StartClient();
            Debug.Log("[Net] " + (host ? "host" : "client") + (started ? " started" : " failed to start") + " (" + _manager.NetworkConfig.NetworkTransport.GetType().Name + ")");
            return started;
        }
    }
}
