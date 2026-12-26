using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Waves;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // COOP_ONLINE: one per connected copy of the game (the Netcode player object). Its owner writes
    // who it is (Steam name, class, the sprite of that class), whether it is ready in the lobby, and -
    // in a run - where its player stands, its health, whether it holds the freeze; every other copy
    // draws it (step 2: a remote player with its class sprite, name and health bar). The host's avatar
    // also carries the lobby's mode and Heat, starts the run for everyone and publishes the run (step 3),
    // its towers and barricades (step 5). Shots, hits, pickups, chat lines and a client's requests to
    // the host go through it too (NetShots, step 4).
    public sealed class NetAvatar : NetworkBehaviour, ICombatHitReceiver
    {
        private const float Smoothing = 15f;
        private const float BarricadeSeconds = 0.25f;
        private const float BarWidth = 0.8f;
        private const float BarHeight = 0.62f;

        public static readonly List<NetAvatar> All = new List<NetAvatar>();

        private readonly NetworkVariable<Vector2> _position = new NetworkVariable<Vector2>(Vector2.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> _inRun = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<float> _health = new NetworkVariable<float>(1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> _alive = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString64Bytes> _name = new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString32Bytes> _classId = new NetworkVariable<FixedString32Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString128Bytes> _spritePath = new NetworkVariable<FixedString128Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> _ready = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> _endless = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<int> _heat = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Step 3: the host's run as the clients follow it.
        private readonly NetworkVariable<int> _runState = new NetworkVariable<int>(-1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<int> _runStage = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<int> _runWave = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<int> _runRound = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<float> _coreHealth = new NetworkVariable<float>(1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // The wave whose arena event the host announced (0 none); written with the run state, so it arrives with the wave.
        private readonly NetworkVariable<int> _runEventWave = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // The host's last gate warning (WaveManager.ShowGateCue; 0 none this wave).
        private readonly NetworkVariable<int> _runGateCue = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // The host's Salvage Cache (NetCache).
        private readonly NetworkVariable<NetCache> _cache = new NetworkVariable<NetCache>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // "Freeze for all" (owner, 2026-11-24): this copy's tutorial beat or run end, or its card reward or
        // shop (NetSession.LocalScreenOpen). The pause has its own state (_pause).
        private readonly NetworkVariable<bool> _holding = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Step 5, the host's: its tower board (TowerService.Online) and its barricades.
        private readonly NetworkVariable<FixedString4096Bytes> _towers = new NetworkVariable<FixedString4096Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString128Bytes> _barricades = new NetworkVariable<FixedString128Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Step 8: who this is across reconnects (NetRoster), the seat the host gives it (a player who
        // rejoins gets their seat back), and the host's digest of its run for the mismatch check.
        private readonly NetworkVariable<FixedString64Bytes> _key = new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<int> _seat = new NetworkVariable<int>(-1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<FixedString512Bytes> _digest = new NetworkVariable<FixedString512Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // 0.4.4, the host's: the pause everyone waits in (NetPauseRule.Packed), 0 for none.
        private readonly NetworkVariable<int> _pause = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private float _nextBarricadePublish;

        private SpriteRenderer _body;
        private SpriteRenderer _barBack;
        private SpriteRenderer _barFill;
        private WorldBadge _badge;
        private string _loadedSprite;

        public static NetAvatar Local { get; private set; }

        // The host's avatar (client 0): where a follower reads the run from.
        public static NetAvatar Host => All.Find(avatar => avatar != null && avatar.OwnerClientId == NetworkManager.ServerClientId);

        public int RunState => _runState.Value;

        public int RunStage => _runStage.Value;

        public int RunWave => _runWave.Value;

        // The host's Endless round (0 outside Endless): the stage index repeats every round.
        public int RunRound => _runRound.Value;

        public float CoreHealth => _coreHealth.Value;

        public int RunEventWave => _runEventWave.Value;

        public int RunGateCue => _runGateCue.Value;

        public NetCache Cache => _cache.Value;

        public void SetCache(NetCache cache)
        {
            if (IsOwner)
            {
                _cache.Value = cache;
            }
        }

        public bool IsHolding => _holding.Value;

        public int PauseState => _pause.Value;

        public void SetPause(int packed)
        {
            if (IsOwner)
            {
                _pause.Value = packed;
            }
        }

        // A client's player pauses (id 0), or confirms the pause `id` or takes that back (NetPause).
        [Rpc(SendTo.Server)]
        public void PauseRpc(int id, bool ready, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId)
            {
                NetPause.Receive(this, id, ready);
            }
        }

        // From the host, which counts every hit: this player's own damage split (RunDamageLedger.SeatSplit).
        [Rpc(SendTo.Owner)]
        public void DamageSplitRpc(float[] parts, FixedString512Bytes weaponIds, bool runEnded)
        {
            var taken = RunDamageLedger.ReceiveOwn(parts, weaponIds.ToString());

            if (!taken || runEnded || s_splits++ % SplitLogEvery == 0)
            {
                Debug.Log("[Net] damage split from the host" + (taken ? (runEnded ? " (run end)" : string.Empty) + ": total="
                    + RunDamageLedger.Total.ToString("0") + " drones=" + RunDamageLedger.DroneTotal.ToString("0") + " weapons=" + weaponIds : ": refused, broken"));
            }
        }

        private const int SplitLogEvery = 4;
        private static int s_splits;

        public string TowerBoard => _towers.Value.ToString();

        public string PlayerKey => _key.Value.ToString();

        public string Digest => _digest.Value.ToString();

        public void SetDigest(string digest)
        {
            if (IsOwner)
            {
                _digest.Value = new FixedString512Bytes(digest.Length <= 500 ? digest : digest.Substring(0, 500));
            }
        }

        // The host: a player of this run came back - start their copy of it.
        [Rpc(SendTo.Owner)]
        public void RejoinRunRpc(bool endless, int heat, int seed)
        {
            Debug.Log("[Net] the host lets this player back into its run (seed " + seed + ")");
            ArenaLayoutRuntime.SharedSeed = seed;
            NetSession.RaiseRejoin(endless, heat, seed);
        }

        public string Barricades => _barricades.Value.ToString();

        // The host's WaveManager writes its run every frame. Scrap is each player's own (owner,
        // 2026-11-24), so it is not part of the run.
        public void SetRunState(int state, int stage, int wave, float coreHealth, int round, int eventWave, int gateCue)
        {
            if (!IsOwner)
            {
                return;
            }

            _runState.Value = state;
            _runStage.Value = stage;
            _runWave.Value = wave;
            _runRound.Value = round;
            _coreHealth.Value = coreHealth;
            _runEventWave.Value = eventWave;
            _runGateCue.Value = gateCue;
        }

        public void SetTowerBoard(string board)
        {
            if (IsOwner)
            {
                _towers.Value = new FixedString4096Bytes(board);
            }
        }

        // On the host, a remote player is a target: an enemy's hit on it is sent to its own copy.
        public void ReceiveHit(GameObject source, DamageContext damageContext)
        {
            if (IsServer && !IsOwner && damageContext.SourceType == DamageSourceType.Enemy && damageContext.Amount > 0f)
            {
                HurtRpc(damageContext.Amount, damageContext.HitPoint);
            }
        }

        // The host: a boss attack struck this remote player (BossSignatureRunner.Players).
        private static int s_killCredits;

        // Host (0.2.7): a friend's shot finished an enemy; the weapon quest counts on that friend's PC.
        public static void CreditKill(ulong clientId, string weaponId, string enemyId, string eliteKey)
        {
            foreach (var avatar in All)
            {
                if (avatar != null && !avatar.IsOwner && avatar.OwnerClientId == clientId)
                {
                    avatar.KillCreditRpc(new FixedString64Bytes(weaponId ?? string.Empty), new FixedString64Bytes(enemyId ?? string.Empty),
                        new FixedString64Bytes(eliteKey ?? string.Empty));
                    return;
                }
            }
        }

        [Rpc(SendTo.Owner)]
        private void KillCreditRpc(FixedString64Bytes weaponId, FixedString64Bytes enemyId, FixedString64Bytes eliteKey)
        {
            var waves = FindFirstObjectByType<WaveManager>();

            if (waves == null)
            {
                return;
            }

            string Text(FixedString64Bytes value) => value.Length > 0 ? value.ToString() : null;
            waves.RecordFriendKillCredit(Text(weaponId), Text(enemyId), Text(eliteKey));
            s_killCredits++;

            if (s_killCredits == 1 || s_killCredits % 10 == 0)
            {
                Debug.Log("[Net] kill credit " + s_killCredits + " (last " + weaponId + ")");
            }
        }

        public void HurtRemote(float amount, Vector2 hitPoint)
        {
            HurtRpc(amount, hitPoint);
        }

        // The host: frost lanes or Flash Freeze caught this remote player.
        [Rpc(SendTo.Owner)]
        public void SlowRpc()
        {
            var player = PlayerCombatController.Primary;

            if (player != null)
            {
                player.ApplyStatusEffect(StatusEffectType.Freeze);
                Debug.Log("[Net] the host slowed this player" + (DebugGodMode.NetGodActive ? " (netgod: ignored)" : string.Empty));
            }
        }

        // The host's boss enraged (BOSS_ATTACKS 8): the banner on every copy.
        [Rpc(SendTo.NotServer)]
        public void BossEnragedRpc()
        {
            Debug.Log("[Net] the host's boss enraged");
            Heartforge.Gameplay.Bosses.BossEvents.RaiseBossEnraged();
        }

        // The host's boss called helpers (BOSS_HELPERS §3.3): the call sound on every copy; the helpers
        // themselves arrive through NetEnemyHost like any host enemy.
        [Rpc(SendTo.NotServer)]
        public void BossHelpersCalledRpc()
        {
            Heartforge.Gameplay.Bosses.BossEvents.RaiseBossHelpersCalled();
        }

        // The host's boss changed phase: only the flash, not RaiseBossPhaseChanged - that would also drive
        // this copy's boss HUD and phase sound, which TRANSITION_VFX §3.1 leaves out.
        [Rpc(SendTo.NotServer)]
        public void BossPhaseChangedRpc(Vector2 position)
        {
            CombatVfxSpawner.SpawnBossPhaseChange(position);
        }

        // The host's boss warnings, drawn here (NetBossMarks).
        [Rpc(SendTo.NotServer)]
        public void BossMarksRpc(NetMark[] marks, int[] gone)
        {
            NetBossMarks.Draw(marks, gone);
        }

        [Rpc(SendTo.Owner)]
        private void HurtRpc(float amount, Vector2 hitPoint)
        {
            var player = PlayerCombatController.Primary;
            player?.ReceiveHit(null, new DamageContext(DamageSourceType.Enemy, DamageKind.Direct, amount, hitPoint, Vector2.zero, null));
        }

        public string DisplayName => _name.Value.ToString();

        public string ClassId => _classId.Value.ToString();

        public bool IsReady => _ready.Value;

        public bool InRun => _inRun.Value;

        public bool IsAlive => _alive.Value;

        public float Health => _health.Value;

        public Vector2 Position => _position.Value;

        public bool Endless => _endless.Value;

        public int Heat => _heat.Value;

        // The seat this connection plays: the host is P1, the others get the lowest free seat - a player
        // who rejoins the one they left (they would have counted on as P3 with a new connection id).
        public int Seat => _seat.Value >= 0 ? _seat.Value : (int)Mathf.Min(OwnerClientId, CoopSession.MaxPlayers - 1);

        public Color Colour => CoopSession.Colours[Mathf.Clamp(Seat, 0, CoopSession.Colours.Length - 1)];

        public override void OnNetworkSpawn()
        {
            // The avatars live beside the scenes: each copy loads its own scenes.
            NetworkObject.DestroyWithScene = false;
            DontDestroyOnLoad(gameObject);
            All.Add(this);
            _body = gameObject.GetOrAdd<SpriteRenderer>();
            _body.sortingOrder = 500;
            _barBack = Bar("NetBarBack", new Color(0.08f, 0.1f, 0.14f, 0.85f), 501);
            _barFill = Bar("NetBarFill", new Color(0.41f, 0.86f, 0.5f, 1f), 502);
            // Under the avatar, which outlives scene loads; a scene object would not. Only for the others:
            // the own avatar never moves, and its empty badge sat as a white square in the middle of the
            // arena (owner's playtest of 0.2.4).
            _badge = IsOwner ? null : new WorldBadge(transform, "NetName_" + OwnerClientId);

            if (IsServer)
            {
                _seat.Value = FreeSeat();
            }

            if (IsOwner)
            {
                Local = this;
                // The Steam name; outside Steam the profile's name (owner, 2026-11-24: "show the Steam or profile names").
                _name.Value = new FixedString64Bytes(Truncate(Heartforge.Platform.SteamPlatform.IsReady
                    ? Heartforge.Platform.SteamPlatform.PersonaName
                    : Heartforge.SaveSystem.ProfileSelection.DisplayName(Heartforge.SaveSystem.ProfileSelection.ActiveIndex), 30));
                _key.Value = new FixedString64Bytes(NetRoster.Key);
            }
            else if (IsServer)
            {
                // The host's enemies hit remote players here.
                var body = gameObject.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                var hitbox = gameObject.AddComponent<CircleCollider2D>();
                hitbox.isTrigger = true;
                hitbox.radius = 0.35f;
            }

            Debug.Log("[Net] avatar of client " + OwnerClientId + (IsOwner ? " (mine)" : " (remote)"));
            NetChat.Post(null, DisplayNameOrSeat() + " joined", DisplayNameOrSeat() + " ist beigetreten");
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            NetTeamHands.Forget(OwnerClientId);
            _badge?.Destroy();

            // Beta pack: a friend leaving mid-run is said where everyone looks; the run goes on.
            if (!IsOwner && InRun && OwnerClientId != NetworkManager.ServerClientId)
            {
                NetChat.Notice(Heartforge.UI.LocalizationService.Resolve(DisplayNameOrSeat() + " left the run", DisplayNameOrSeat() + " hat den Run verlassen"), NetChat.NoticeSeconds);
            }

            if (Local == this)
            {
                Local = null;
            }

            NetChat.Post(null, DisplayNameOrSeat() + " left", DisplayNameOrSeat() + " ist gegangen");
        }

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        private int FreeSeat()
        {
            for (var seat = 0; seat < CoopSession.MaxPlayers; seat++)
            {
                if (!All.Exists(avatar => avatar != null && avatar != this && avatar._seat.Value == seat))
                {
                    return seat;
                }
            }

            return CoopSession.MaxPlayers - 1;
        }

        // The name alone where the colour already says the seat (head badge, team strip); "P2" only without one.
        public string DisplayNameOrSeat()
        {
            var name = DisplayName;
            return string.IsNullOrEmpty(name) ? "P" + (Seat + 1) : name;
        }

        // Drawn on the characters' sorting layer, above them - the default layer sits under the floor art.
        public static void MatchCharacterLayer(SpriteRenderer renderer, int above)
        {
            var player = PlayerCombatController.Primary != null ? PlayerCombatController.Primary.GetComponent<SpriteRenderer>() : null;

            if (player != null && renderer.sortingLayerID != player.sortingLayerID)
            {
                renderer.sortingLayerID = player.sortingLayerID;
                renderer.sortingOrder = player.sortingOrder + above;
            }
        }

        private static string Truncate(string text, int length) => string.IsNullOrEmpty(text) ? "Player" : text.Length <= length ? text : text.Substring(0, length);

        private SpriteRenderer Bar(string name, Color colour, int order)
        {
            var part = new GameObject(name);
            part.transform.SetParent(transform, false);
            var renderer = part.AddComponent<SpriteRenderer>();
            renderer.sprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);
            renderer.color = colour;
            renderer.sortingOrder = order;
            return renderer;
        }

        // ---- Owner: who I am, in the lobby -------------------------------------------------------

        public void SetLobbyChoice(string classId, string spritePath, bool ready)
        {
            if (!IsOwner)
            {
                return;
            }

            _classId.Value = new FixedString32Bytes(classId ?? string.Empty);
            _spritePath.Value = new FixedString128Bytes(spritePath ?? string.Empty);
            _ready.Value = ready;
        }

        public void SetMode(bool endless, int heat)
        {
            if (IsOwner)
            {
                _endless.Value = endless;
                _heat.Value = heat;
            }
        }

        // ---- The run starts for every copy ---------------------------------------------------------

        // The host's lobby starts the run; each client starts its own copy as a follower of the host.
        // The seed makes every copy roll the same arena (ArenaLayoutRuntime.SharedSeed); the stage is the
        // host's start stage (above 1 only through the debug stage select, for tests).
        [Rpc(SendTo.NotServer)]
        public void StartRunRpc(bool endless, int heat, int seed, int stage)
        {
            Debug.Log("[Net] the host starts the run (endless " + endless + ", heat " + heat + ", seed " + seed + ", stage " + stage + ")");
            ArenaLayoutRuntime.SharedSeed = seed;
            NetSession.HostStartStage = Mathf.Max(1, stage);
            NetSession.RaiseRunStarted(endless, heat);
        }

        // ---- Chat ---------------------------------------------------------------------------------

        [Rpc(SendTo.Everyone)]
        public void ChatRpc(FixedString128Bytes text)
        {
            NetChat.Post(this, text.ToString(), null);
        }

        // ---- Step 4: shots, hits and pickups (NetShots) ---------------------------------------------

        // A client's shots, flown on the host from this avatar.
        [Rpc(SendTo.Server)]
        public void ShotsRpc(NetShot[] shots, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || !InRun)
            {
                return;
            }

            foreach (var shot in shots)
            {
                NetShots.FireForRemote(this, shot);
            }
        }

        [Rpc(SendTo.NotServer)]
        public void DrawShotsRpc(NetDrawnShot[] shots)
        {
            NetShots.Draw(shots, NetworkManager.LocalClientId);
        }

        [Rpc(SendTo.NotServer)]
        public void DrawHitsRpc(NetHit[] hits)
        {
            NetShots.DrawHits(hits);
        }

        // A pickup of the host's run, drawn on the clients; the host pays whoever reaches it.
        [Rpc(SendTo.NotServer)]
        public void DrawPickupRpc(int amount, Vector2 position)
        {
            var waves = FindFirstObjectByType<WaveManager>();

            if (waves != null)
            {
                waves.SpawnDrawnPickup(amount, position);
            }
        }

        // From the host: this avatar's player picked up Scrap, which goes into that player's own wallet.
        [Rpc(SendTo.Owner)]
        public void GrantScrapRpc(int amount)
        {
            var wallet = FindFirstObjectByType<ResourceWalletService>();

            if (wallet != null && amount > 0)
            {
                wallet.AddReward(amount);
            }
        }

        // From the host: it could not do what this player paid for (a slot or socket taken a moment earlier).
        [Rpc(SendTo.Owner)]
        public void RefundRpc(int amount)
        {
            var wallet = FindFirstObjectByType<ResourceWalletService>();

            if (wallet != null && amount > 0)
            {
                wallet.AddFlat(amount);
            }
        }

        // ---- Step 5: a client's towers and barricades, done by the host -------------------------------

        [Rpc(SendTo.Server)]
        public void RequestTowerRpc(int slot, FixedString32Bytes towerId, int cost, bool upgrade, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId)
            {
                return;
            }

            var towers = FindFirstObjectByType<TowerService>();
            var done = towers != null && (upgrade ? towers.UpgradeForClient(slot) : towers.BuildForClient(slot, towerId.ToString(), cost == 0));
            Debug.Log("[Net] " + DisplayNameOrSeat() + (upgrade ? " upgrades slot " : " builds " + towerId + " on slot ") + slot
                + (done ? string.Empty : " - refused, " + cost + " Scrap back"));

            if (!done)
            {
                TowerRefundRpc(cost);
            }
        }

        // From the host: a build or upgrade it could not do. Through TowerService, so the Scrap also leaves
        // the Reinvestment count (Slice 17 P8b), which the client's copy keeps for its own wallet.
        [Rpc(SendTo.Owner)]
        private void TowerRefundRpc(int amount)
        {
            var towers = FindFirstObjectByType<TowerService>();

            if (towers != null)
            {
                towers.RefundFromHost(amount);
            }
        }

        // A friend restarts a tower the boss's surge shut down.
        [Rpc(SendTo.Server)]
        public void RequestTowerRestartRpc(int slot, RpcParams rpcParams = default)
        {
            var towers = rpcParams.Receive.SenderClientId == OwnerClientId ? FindFirstObjectByType<TowerService>() : null;
            var tower = towers != null ? towers.GetSlotOccupant(slot) : null;

            if (tower == null || !tower.IsRestartable)
            {
                return;
            }

            var runner = FindFirstObjectByType<Heartforge.Gameplay.Bosses.BossSignatureRunner>();

            if (runner != null)
            {
                runner.RestartTower(tower);
            }
            else
            {
                tower.Restart();
            }

            Debug.Log("[Net] " + DisplayNameOrSeat() + " restarts the tower on slot " + slot);
        }

        [Rpc(SendTo.Server)]
        public void RequestBarricadeRpc(int socket, bool raise, int cost, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || !ArenaLayoutRuntime.IsActive)
            {
                return;
            }

            if (!raise)
            {
                ArenaLayoutRuntime.Lower(socket);
                return;
            }

            if (ArenaLayoutRuntime.CanRaise(socket) == ArenaLayoutRuntime.RaiseRefusal.None)
            {
                ArenaLayoutRuntime.Raise(socket, cost > 0);
                Debug.Log("[Net] " + DisplayNameOrSeat() + " raises the barricade on socket " + socket);
                return;
            }

            RefundRpc(cost);
        }

        // ---- S3: a client's boss relic, rolled by the host (NetRelics) ---------------------------------

        [Rpc(SendTo.Server)]
        public void RelicOfferRequestRpc(FixedString4096Bytes eligibleIds, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId)
            {
                NetRelics.OfferTo(this, eligibleIds.ToString());
            }
        }

        [Rpc(SendTo.Owner)]
        public void RelicOfferRpc(FixedString512Bytes offer)
        {
            NetRelics.ReceiveOffer(offer.ToString());
        }

        [Rpc(SendTo.Server)]
        public void RelicPickRpc(FixedString64Bytes relicId, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId)
            {
                NetRelics.Picked(OwnerClientId, relicId.ToString());
            }
        }

        [Rpc(SendTo.Owner)]
        public void RelicTimeoutRpc()
        {
            NetRelics.TakeFirstAfterTimeout();
        }

        // ---- Every frame ----------------------------------------------------------------------------

        // Team cards online (0.2.9): what a team card does to a player on another PC. Any copy asks the host,
        // and the host hands it to that player's copy (or applies it to its own player).
        // Swap (0.2.10, Swap Step): the target's player moves to `at`, where the holder stood.
        public enum TeamEffect : byte { Heal, Shield, Refill, Hurt, Scrap, Swap }

        public static void SendTeamEffect(ulong target, TeamEffect effect, float value, Vector2 at = default)
        {
            if (Local != null && Local.IsSpawned && value > 0f)
            {
                Local.TeamEffectRpc(target, (byte)effect, value, at);
            }
        }

        [Rpc(SendTo.Server)]
        private void TeamEffectRpc(ulong target, byte effect, float value, Vector2 at, RpcParams rpcParams = default)
        {
            // Only through one's own avatar, like the other requests: otherwise a client could send Hurt as anyone.
            if (rpcParams.Receive.SenderClientId != OwnerClientId || !float.IsFinite(value) || value <= 0f || !float.IsFinite(at.x) || !float.IsFinite(at.y))
            {
                return;
            }

            if (target == NetworkManager.ServerClientId)
            {
                ApplyTeamEffect((TeamEffect)effect, value, at);
                return;
            }

            foreach (var avatar in All)
            {
                if (avatar != null && avatar.OwnerClientId == target)
                {
                    avatar.ApplyTeamEffectRpc(effect, value, at);
                    return;
                }
            }
        }

        [Rpc(SendTo.Owner)]
        private void ApplyTeamEffectRpc(byte effect, float value, Vector2 at)
        {
            ApplyTeamEffect((TeamEffect)effect, value, at);
        }

        private static void ApplyTeamEffect(TeamEffect effect, float value, Vector2 at)
        {
            var player = PlayerCombatController.Primary;

            if (player == null || (!player.IsAlive && effect != TeamEffect.Scrap))
            {
                return;
            }

            switch (effect)
            {
                case TeamEffect.Heal:
                    player.TryHealAmount(player.MaxHealth * value);
                    break;
                case TeamEffect.Shield:
                    player.AddTeamShield(player.MaxHealth * value, Heartforge.Gameplay.Coop.TeamCardDriver.SupplySeconds);
                    break;
                case TeamEffect.Refill:
                    Heartforge.Gameplay.Coop.TeamCardDriver.RefillMagazines(player, value);
                    break;
                case TeamEffect.Hurt:
                    player.TakeSharedDamage(value);
                    break;
                case TeamEffect.Scrap:
                    var wallet = FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>();

                    if (wallet != null)
                    {
                        wallet.AddIncome(Mathf.RoundToInt(value)); // Bounty Split: income (D2b)
                    }

                    break;
                case TeamEffect.Swap:
                    player.Teleport(at);
                    break;
            }

            // Counted per effect, so a Refill or a Swap is not hidden behind the first few Heals.
            Heartforge.Gameplay.Coop.TeamCardDriver.Count("received " + effect + " " + value.ToString("0.##"));
        }

        // Echo Fire online (0.2.10): this copy's player fired; every other copy's Echo Fire holders may
        // copy the shot as their own (TeamCardDriver.OnFriendFired).
        // shortcut: at most one signal per FiredSeconds, so a very fast weapon echoes a little less
        // often online than in local co-op; send every shot if a playtest notices.
        private const float FiredSeconds = 0.1f;
        private float _nextFired;

        public static event System.Action<Vector2> FriendFired;

        public static void SendFired(Vector2 aim)
        {
            if (Local == null || !Local.IsSpawned || Time.unscaledTime < Local._nextFired)
            {
                return;
            }

            Local._nextFired = Time.unscaledTime + FiredSeconds;
            Local.FiredRpc(aim);
        }

        [Rpc(SendTo.NotMe)]
        private void FiredRpc(Vector2 aim)
        {
            if (InRun && IsAlive && float.IsFinite(aim.x) && float.IsFinite(aim.y) && aim.sqrMagnitude > 1e-6f)
            {
                FriendFired?.Invoke(aim.normalized);
            }
        }

        // Guardian Angel online (0.2.10): the copy whose player a friend's Guardian Angel saved tells every
        // copy, so each keeps the same "saved someone this stage" list.
        public static void SendGuardianUsed(ulong guardian, int stageKey)
        {
            if (Local != null && Local.IsSpawned)
            {
                Local.GuardianUsedRpc(guardian, stageKey);
            }
        }

        [Rpc(SendTo.NotMe)]
        private void GuardianUsedRpc(ulong guardian, int stageKey)
        {
            Heartforge.Gameplay.Coop.CoopPlayers.FriendGuardiansUsed[guardian] = stageKey;
            Debug.Log("[Net] Guardian Angel of client " + guardian + " used (stage key " + stageKey + ")");
        }

        // Team cards online (0.2.9): the Rally Banner a friend's card planted, drawn on this copy.
        [Rpc(SendTo.NotServer)]
        public void BannerRpc(Vector2 at)
        {
            Heartforge.Gameplay.Coop.TeamCardDriver.Instance?.PlantBannerAt(at);
        }

        // Team cards online (0.2.8): this copy's team-card values, to every other copy (NetTeamHands);
        // since 0.3.0 also its unique cards' ids.
        [Rpc(SendTo.NotMe)]
        public void TeamTotalsRpc(float[] totals, FixedString512Bytes uniqueCards)
        {
            NetTeamHands.Store(OwnerClientId, totals, uniqueCards.ToString());
        }

        // Which way this avatar walks, from its position - Lockstep reads it for a friend. Positions come
        // in network ticks, so a still frame keeps the last direction for a moment.
        private const float MoveHoldSeconds = 0.25f;
        private Vector2 _lastPosition;
        private float _lastMoveAt;

        public Vector2 MoveDirection { get; private set; }

        private void TrackMove()
        {
            var moved = (Vector2)transform.position - _lastPosition;
            _lastPosition = transform.position;

            if (moved.sqrMagnitude > 1e-6f)
            {
                MoveDirection = moved.normalized;
                _lastMoveAt = Time.time;
            }
            else if (Time.time - _lastMoveAt > MoveHoldSeconds)
            {
                MoveDirection = Vector2.zero;
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            TrackMove();

            if (IsOwner)
            {
                var player = PlayerCombatController.Primary;
                _inRun.Value = player != null;

                if (player != null)
                {
                    _position.Value = player.transform.position;
                    _health.Value = player.CurrentHealthNormalized;
                    _alive.Value = player.IsAlive;
                }

                _holding.Value = (GameplayTimeScaleGuard.IsHeldLocally && !WaveStatePresenter.OnlinePauseShown) || NetSession.LocalScreenOpen;

                if (IsServer && Time.unscaledTime >= _nextBarricadePublish)
                {
                    _nextBarricadePublish = Time.unscaledTime + BarricadeSeconds;
                    _barricades.Value = new FixedString128Bytes(ArenaLayoutRuntime.IsActive ? ArenaLayoutRuntime.DescribeBarricades() : string.Empty);
                }

                _body.enabled = _barBack.enabled = _barFill.enabled = false;
                return;
            }

            var shown = _inRun.Value && PlayerCombatController.Primary != null;
            _body.enabled = _barBack.enabled = _barFill.enabled = shown;

            if (!shown)
            {
                _badge.Hide();
                return;
            }

            var path = _spritePath.Value.ToString();

            if (path != _loadedSprite)
            {
                _loadedSprite = path;
                // Cropped to the figure at the player's size (PlayerController); the whole PNG at its own
                // size drew a remote player about twelve times too big (owner's screenshot, 2026-11-24).
                var figure = !string.IsNullOrEmpty(path) ? DebugSpriteFactory.LoadProjectSpriteTrimmed(path, Heartforge.Gameplay.Player.PlayerController.FigureWorldSize) : null;
                _body.sprite = figure != null ? figure : DebugSpriteFactory.ResolveRingSprite();
            }

            _body.color = _alive.Value ? Color.white : new Color(0.45f, 0.45f, 0.5f, 0.8f);
            MatchCharacterLayer(_body, 1);
            MatchCharacterLayer(_barBack, 20);
            MatchCharacterLayer(_barFill, 21);
            transform.position = Vector2.Lerp(transform.position, _position.Value, 1f - Mathf.Exp(-Smoothing * Time.unscaledDeltaTime));
            var health = _alive.Value ? Mathf.Clamp01(_health.Value) : 0f;
            _barBack.transform.localPosition = new Vector3(0f, BarHeight, 0f);
            _barBack.transform.localScale = new Vector3(BarWidth, 0.07f, 1f);
            _barFill.transform.localPosition = new Vector3(-BarWidth * 0.5f * (1f - health), BarHeight, 0f);
            _barFill.transform.localScale = new Vector3(BarWidth * health, 0.07f, 1f);
            _badge.Show(transform.position + Vector3.up * 0.85f, DisplayNameOrSeat(), Colour);
        }
    }
}
