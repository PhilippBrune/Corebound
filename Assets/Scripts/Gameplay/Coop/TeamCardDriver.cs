using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop.Online;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Coop
{
    // Specs/DIY/COOP_TEAM_CARDS_2026-11-23.md: the team cards that act on their own rather than on a
    // number someone reads - the Tether beam, Relay Ammo, Swap Step, the Rally Banner, Echo Fire,
    // Convergence, Lockstep, Last Light, Cheer, Bounty Split, Supply Drop and One Heart. Added by
    // CoopDirector in co-op runs and online (since 0.2.10); every value comes from the holders' own hands.
    public sealed class TeamCardDriver : MonoBehaviour
    {
        private const float TetherTick = 0.25f;
        private const float TetherHalfWidth = 0.6f;
        private const float RelayRadius = 6f;
        private const float SwapRadius = 8f;
        private const float SwapCooldown = 8f;
        private const float BannerRadius = 5f;
        private const float BannerSeconds = 10f;
        public const float SupplySeconds = 10f;
        private const float ConvergenceSeconds = 20f;
        private const float LastLightSeconds = 6f;
        private const float LastLightFactor = 0.7f;
        private const float LockstepAngle = 30f;

        private sealed class Holder
        {
            public PlayerCombatController Player;
            public LineRenderer Beam;
            public bool[] Reloading = new bool[Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime.Capacity];
            public bool InteractHeld;
            public float SwapReadyAt;
            public float NextConvergence;
            public bool ConvergenceArmed;
            public bool FellThisWave;
            public System.Action OnFired;
        }

        private readonly List<Holder> _holders = new List<Holder>();
        private readonly List<(Vector2 At, float Until, GameObject Marker)> _banners = new List<(Vector2, float, GameObject)>();
        private float _nextTether;
        private WaveManager _waveManager;
        private bool _lastLightUsed;
        private bool _someoneFell;
        private static Material s_beamMaterial;

        public static TeamCardDriver Instance { get; private set; }

        // One Heart: the team's shared health, live while any player holds the card.
        public static bool OneHeartActive => CoopSession.IsActive && CardService.TeamSum(CardEffectTarget.TeamOneHeart) > 0f;

        private void Awake()
        {
            Instance = this;
            Counts.Clear();
        }

        private void OnEnable()
        {
            WaveEvents.WaveStarted += OnWaveStarted;
            CombatEvents.CombatantDied += OnCombatantDied;
            StageEvents.StageCompleted += OnStageCompleted;
            NetAvatar.FriendFired += OnFriendFired;
        }

        // Guardian Angel saves once per stage.
        private static void OnStageCompleted(StageEventArgs eventArgs)
        {
            CoopPlayers.GuardiansUsed.Clear();
        }

        private void OnDisable()
        {
            WaveEvents.WaveStarted -= OnWaveStarted;
            CombatEvents.CombatantDied -= OnCombatantDied;
            StageEvents.StageCompleted -= OnStageCompleted;
            NetAvatar.FriendFired -= OnFriendFired;

            foreach (var holder in _holders)
            {
                if (holder.Player != null && holder.OnFired != null)
                {
                    holder.Player.WeaponFired -= holder.OnFired;
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Add(PlayerCombatController player)
        {
            var holder = new Holder { Player = player };
            holder.OnFired = () => OnPlayerFired(holder);
            player.WeaponFired += holder.OnFired;
            _holders.Add(holder);
        }

        private static float Total(PlayerCombatController player, CardEffectTarget target) => player != null && player.Cards != null ? player.Cards.Total(target) : 0f;

        private void Update()
        {
            EvenOutOneHeart();
            var lockstep = ResolveLockstep();

            if (lockstep && !CoopPlayers.LockstepActive)
            {
                Count("Lockstep on");
            }

            CoopPlayers.LockstepActive = lockstep;

            for (var index = _banners.Count - 1; index >= 0; index--)
            {
                if (Time.time >= _banners[index].Until)
                {
                    Destroy(_banners[index].Marker);
                    _banners.RemoveAt(index);
                }
            }

            // Rally and Quick Hands act at the next wave's start for whoever fell in this one.
            _someoneFell |= CoopPlayers.AnyDown;
            var tetherTick = Time.time >= _nextTether;

            if (tetherTick)
            {
                _nextTether = Time.time + TetherTick;
            }

            foreach (var holder in _holders)
            {
                if (holder.Player == null)
                {
                    continue;
                }

                holder.FellThisWave |= !holder.Player.IsAlive;
                UpdateTether(holder, tetherTick);
                UpdateRelayAmmo(holder);
                UpdateSwap(holder);
                UpdatePhoenixOnline(holder);

                if (Total(holder.Player, CardEffectTarget.TeamConvergence) > 0f && Time.time >= holder.NextConvergence)
                {
                    holder.ConvergenceArmed = true;
                }
            }

            UpdateFriendTethers(tetherTick);
            UpdateLastLight();
        }

        // Online, true where the host's world is: the enemies, so damage, slows and elite deaths.
        private static bool IsWorldHere => !NetSession.IsRunning || NetSession.IsHost;

        // ---- Lockstep: everyone moving the same way ------------------------------------------------

        private static bool ResolveLockstep()
        {
            if (CardService.TeamSum(CardEffectTarget.TeamLockstep) <= 0f)
            {
                return false;
            }

            Vector2? first = null;

            foreach (var player in CoopPlayers.All)
            {
                if (player == null || !player.IsAlive)
                {
                    continue;
                }

                var move = player.Input != null ? player.Input.Move : Vector2.zero;

                if (move.sqrMagnitude < 0.04f)
                {
                    return false;
                }

                if (first == null)
                {
                    first = move;
                }
                else if (Vector2.Angle(first.Value, move) > LockstepAngle)
                {
                    return false;
                }
            }

            foreach (var friend in CoopPlayers.Friends())
            {
                if (!friend.IsAlive)
                {
                    continue;
                }

                if (friend.MoveDirection.sqrMagnitude < 0.04f || (first != null && Vector2.Angle(first.Value, friend.MoveDirection) > LockstepAngle))
                {
                    return false;
                }

                first ??= friend.MoveDirection;
            }

            return first != null && CoopPlayers.LivingCount > 1;
        }

        // ---- Tether: a beam to the nearest teammate that burns what crosses it ---------------------

        private void UpdateTether(Holder holder, bool tick)
        {
            var dps = Total(holder.Player, CardEffectTarget.TeamTether);
            // Online a friend's copy draws nothing itself: the host's lane for it arrives (UpdateFriendTethers).
            var partner = dps > 0f && holder.Player.IsAlive && IsWorldHere ? CoopPlayers.NearestMate(holder.Player.transform, float.MaxValue) : null;

            if (partner == null || NetSession.IsRunning)
            {
                if (holder.Beam != null)
                {
                    holder.Beam.enabled = false;
                }
            }

            if (partner == null)
            {
                RemoveLane(holder.Player.GetInstanceID());
                return;
            }

            Vector2 from = holder.Player.transform.position;
            Vector2 to = partner.position;

            if (NetSession.IsRunning)
            {
                PlaceLane(holder.Player.GetInstanceID(), from, to);
            }
            else
            {
                if (holder.Beam == null)
                {
                    holder.Beam = CreateBeam(holder.Player);
                }

                holder.Beam.enabled = true;
                holder.Beam.SetPosition(0, from);
                holder.Beam.SetPosition(1, to);
            }

            if (tick && BurnAlong(from, to, dps, holder.Player.gameObject, 0) > 0)
            {
                Count("Tether burns");
            }
        }

        private static int BurnAlong(Vector2 from, Vector2 to, float dps, GameObject source, ulong remoteOwner)
        {
            var burnt = 0;

            foreach (var enemy in FindObjectsByType<EnemyRuntimeController>(FindObjectsSortMode.None))
            {
                Vector2 point = enemy.transform.position;

                if (DistanceToSegment(point, from, to) > TetherHalfWidth)
                {
                    continue;
                }

                var receiver = enemy.GetComponent<ICombatHitReceiver>();
                receiver?.ReceiveHit(source, new DamageContext(DamageSourceType.Player, DamageKind.Burn, dps * TetherTick, point, (to - from).normalized,
                    StatusEffectType.Burn, false, null, CombatHitEffects.None, -1, 0f, remoteOwner));
                burnt++;
            }

            return burnt;
        }

        // Online (0.2.9), on the host: the friends' tethers - to their nearest teammate, burning the host's
        // enemies, drawn as a lane under EnemyMarks so NetBossMarks shows it on every copy.
        private readonly Dictionary<int, SpriteRenderer> _lanes = new Dictionary<int, SpriteRenderer>();
        private readonly HashSet<int> _lanesSeen = new HashSet<int>();

        private void UpdateFriendTethers(bool tick)
        {
            if (!NetSession.IsHost)
            {
                return;
            }

            foreach (var friend in CoopPlayers.Friends())
            {
                var dps = NetTeamHands.For(friend.OwnerClientId, CardEffectTarget.TeamTether);
                var partner = dps > 0f && friend.IsAlive ? CoopPlayers.NearestMate(friend.transform, float.MaxValue) : null;
                var key = friend.GetInstanceID();

                if (partner == null)
                {
                    RemoveLane(key);
                    continue;
                }

                PlaceLane(key, friend.transform.position, partner.position);

                if (tick)
                {
                    BurnAlong(friend.transform.position, partner.position, dps, friend.gameObject, friend.OwnerClientId + 1);
                    Count("a friend's tether burns");
                }
            }
        }

        private void PlaceLane(int key, Vector2 from, Vector2 to)
        {
            var offset = to - from;

            if (!_lanes.TryGetValue(key, out var lane) || lane == null)
            {
                lane = Heartforge.Gameplay.Bosses.BossArenaMarks.Lane(EnemyMarks.Root, from, offset, offset.magnitude, 0.12f,
                    new Color(1f, 0.55f, 0.2f, 0.75f), Heartforge.Gameplay.Bosses.BossArenaMarks.TelegraphOrder);
                _lanes[key] = lane;
            }

            Heartforge.Gameplay.Bosses.BossArenaMarks.PlaceLane(lane, from, offset, offset.magnitude, 0.12f);
        }

        private void RemoveLane(int key)
        {
            if (_lanes.TryGetValue(key, out var lane))
            {
                Heartforge.Gameplay.Bosses.BossArenaMarks.Remove(lane);
                _lanes.Remove(key);
            }
        }

        private static LineRenderer CreateBeam(PlayerCombatController player)
        {
            var beamObject = new GameObject("TeamTether");
            beamObject.transform.SetParent(player.transform, false);
            var beam = beamObject.AddComponent<LineRenderer>();
            s_beamMaterial ??= new Material(Shader.Find("Sprites/Default"));
            beam.material = s_beamMaterial;
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.widthMultiplier = 0.12f;
            beam.startColor = beam.endColor = new Color(1f, 0.55f, 0.2f, 0.75f);
            beam.sortingOrder = 450;
            return beam;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(point, a + ab * t);
        }

        private static PlayerCombatController NearestTeammate(PlayerCombatController self, float radius)
        {
            PlayerCombatController best = null;
            var bestDistance = radius * radius;

            foreach (var player in CoopPlayers.All)
            {
                if (player == null || player == self || !player.IsAlive)
                {
                    continue;
                }

                var distance = ((Vector2)player.transform.position - (Vector2)self.transform.position).sqrMagnitude;

                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = player;
                }
            }

            return best;
        }

        // ---- Relay Ammo: a reload tops up the teammates nearby -------------------------------------

        private void UpdateRelayAmmo(Holder holder)
        {
            var share = Total(holder.Player, CardEffectTarget.TeamRelayAmmo);
            var loadout = holder.Player.Loadout;

            for (var index = 0; loadout != null && index < holder.Reloading.Length; index++)
            {
                var slot = loadout.GetSlot(index);
                var reloading = slot != null && !slot.IsEmpty && slot.IsReloading;

                if (reloading && !holder.Reloading[index] && share > 0f)
                {
                    RefillTeammates(holder.Player, share);
                }

                holder.Reloading[index] = reloading;
            }
        }

        private static void RefillTeammates(PlayerCombatController giver, float share)
        {
            foreach (var player in CoopPlayers.All)
            {
                if (player == null || player == giver || !player.IsAlive
                    || ((Vector2)player.transform.position - (Vector2)giver.transform.position).sqrMagnitude > RelayRadius * RelayRadius)
                {
                    continue;
                }

                RefillMagazines(player, share);
                Count("Relay Ammo refills a teammate");
            }

            // Online (0.2.9): a friend nearby, on their copy.
            foreach (var friend in CoopPlayers.Friends())
            {
                if (friend.IsAlive && ((Vector2)friend.transform.position - (Vector2)giver.transform.position).sqrMagnitude <= RelayRadius * RelayRadius)
                {
                    NetAvatar.SendTeamEffect(friend.OwnerClientId, NetAvatar.TeamEffect.Refill, share);
                    Count("Relay Ammo refills a friend");
                }
            }
        }

        public static void RefillMagazines(PlayerCombatController player, float share)
        {
            for (var index = 0; player.Loadout != null && index < Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = player.Loadout.GetSlot(index);

                if (slot != null && !slot.IsEmpty && slot.HasMagazine)
                {
                    slot.Ammo = Mathf.Min(slot.MagazineSize, slot.Ammo + Mathf.CeilToInt(slot.MagazineSize * share));
                }
            }
        }

        // ---- Phoenix Link online: going down heals the nearest friend --------------------------------
        // Local co-op does this in CoopDirector (its markers see a guest fall); online this PC's player is
        // the only holder here.
        private readonly HashSet<PlayerCombatController> _downOnline = new HashSet<PlayerCombatController>();

        private void UpdatePhoenixOnline(Holder holder)
        {
            if (CoopSession.IsActive || !TeamPlay.IsOnline)
            {
                return;
            }

            if (holder.Player.IsAlive)
            {
                _downOnline.Remove(holder.Player);
                return;
            }

            if (!_downOnline.Add(holder.Player))
            {
                return;
            }

            var heal = Total(holder.Player, CardEffectTarget.TeamPhoenixLink);
            var mate = heal > 0f ? CoopPlayers.NearestMate(holder.Player.transform, float.MaxValue) : null;
            var friend = mate != null ? mate.GetComponent<NetAvatar>() : null;

            if (friend != null)
            {
                NetAvatar.SendTeamEffect(friend.OwnerClientId, NetAvatar.TeamEffect.Heal, heal);
                Count("Phoenix Link heals a friend");
            }
        }

        // ---- Swap Step: Interact swaps places with a teammate in a fight ---------------------------

        private void UpdateSwap(Holder holder)
        {
            var held = holder.Player.Input != null && holder.Player.Input.IsInteractHeld;
            var pressed = held && !holder.InteractHeld;
            holder.InteractHeld = held;

            if (!pressed || Total(holder.Player, CardEffectTarget.TeamSwapStep) <= 0f || Time.time < holder.SwapReadyAt || !holder.Player.IsAlive)
            {
                return;
            }

            // Interact also builds: a swap only in a fight.
            var manager = _waveManager != null ? _waveManager : _waveManager = FindFirstObjectByType<WaveManager>();

            if (manager == null || (manager.State != WaveState.Combat && manager.State != WaveState.BossCombat))
            {
                return;
            }

            var here = holder.Player.transform.position;
            var partner = NearestTeammate(holder.Player, SwapRadius);
            var friend = NearestFriend(holder.Player, SwapRadius);

            // Online (2026-11-29): a friend nearer than any player here moves on their own copy.
            if (friend != null && (partner == null || ((Vector2)friend.transform.position - (Vector2)here).sqrMagnitude
                < ((Vector2)partner.transform.position - (Vector2)here).sqrMagnitude))
            {
                holder.Player.Teleport(friend.transform.position);
                NetAvatar.SendTeamEffect(friend.OwnerClientId, NetAvatar.TeamEffect.Swap, 1f, here);
                holder.SwapReadyAt = Time.time + SwapCooldown;
                Count("Swap Step swaps with a friend");
                return;
            }

            if (partner == null)
            {
                return;
            }

            holder.Player.Teleport(partner.transform.position);
            partner.Teleport(here);
            holder.SwapReadyAt = Time.time + SwapCooldown;
            Count("Swap Step swaps with a teammate");
        }

        private static NetAvatar NearestFriend(PlayerCombatController self, float radius)
        {
            NetAvatar best = null;
            var bestDistance = radius * radius;

            foreach (var friend in CoopPlayers.Friends())
            {
                var distance = ((Vector2)friend.transform.position - (Vector2)self.transform.position).sqrMagnitude;

                if (friend.IsAlive && distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = friend;
                }
            }

            return best;
        }

        // ---- Echo Fire and Convergence: shots copied from other places -----------------------------

        private void OnPlayerFired(Holder shooter)
        {
            var aim = shooter.Player.AimDirection;

            // Online (2026-11-29): a friend's Echo Fire copies this shot on their own copy.
            if (NetTeamHands.RemoteSum(CardEffectTarget.TeamEchoFire) > 0f && shooter.Player == PlayerCombatController.Primary)
            {
                NetAvatar.SendFired(aim);
            }

            foreach (var holder in _holders)
            {
                if (holder == shooter || holder.Player == null || !holder.Player.IsAlive)
                {
                    continue;
                }

                var echo = Total(holder.Player, CardEffectTarget.TeamEchoFire);

                if (echo > 0f && Random.value < echo)
                {
                    holder.Player.FireCopy(holder.Player.transform.position, aim);
                    Count("Echo Fire copies a shot");
                }
            }

            // Convergence: the armed volley also leaves from every teammate's place.
            if (shooter.ConvergenceArmed)
            {
                shooter.ConvergenceArmed = false;
                shooter.NextConvergence = Time.time + ConvergenceSeconds;
                Count("Convergence volley");

                foreach (var player in CoopPlayers.All)
                {
                    if (player != null && player != shooter.Player && player.IsAlive)
                    {
                        shooter.Player.FireCopy(player.transform.position, aim);
                    }
                }

                // Online: from the friends' places too - still this player's shots, sent like any other.
                foreach (var friend in CoopPlayers.Friends())
                {
                    if (friend.IsAlive)
                    {
                        shooter.Player.FireCopy(friend.transform.position, aim);
                    }
                }
            }
        }

        // A friend fired (NetAvatar.FiredRpc): this copy's Echo Fire holders may copy the shot as their own.
        private void OnFriendFired(Vector2 aim)
        {
            foreach (var holder in _holders)
            {
                var echo = holder.Player != null && holder.Player.IsAlive ? Total(holder.Player, CardEffectTarget.TeamEchoFire) : 0f;

                if (echo > 0f && Random.value < echo)
                {
                    holder.Player.FireCopy(holder.Player.transform.position, aim);
                    Count("echo of a friend's shot");
                }
            }
        }

        // ---- Last Light: the last one standing slows the enemies once per wave ---------------------

        private void UpdateLastLight()
        {
            if (_lastLightUsed || CoopPlayers.LivingCount != 1 || !IsWorldHere)
            {
                return;
            }

            var lit = false;

            foreach (var player in CoopPlayers.All)
            {
                lit |= player != null && player.IsAlive && Total(player, CardEffectTarget.TeamLastLight) > 0f;
            }

            foreach (var friend in CoopPlayers.Friends())
            {
                lit |= friend.IsAlive && NetTeamHands.For(friend.OwnerClientId, CardEffectTarget.TeamLastLight) > 0f;
            }

            if (lit)
            {
                _lastLightUsed = true;
                CoopPlayers.LastLightThisWave = true;
                CoopPlayers.EnemySlowUntil = Time.time + LastLightSeconds;
                CoopPlayers.EnemySlowFactor = LastLightFactor;
                Count("Last Light slows the enemies");
                NotificationPresenter.Show(LocalizationService.Resolve("Last Light!", "Letztes Licht!"));
            }
        }

        // ---- Wave start: Supply Drop, the Rally Banner -----------------------------------------------

        private void OnWaveStarted(WaveProgressEventArgs eventArgs)
        {
            _lastLightUsed = false;
            CoopPlayers.LastLightThisWave = false;

            // Rally (2026-11-29): someone fell last wave - the team fires faster as this one opens.
            if (_someoneFell)
            {
                CoopPlayers.RallyUntil = Time.time + CoopRules.RallySeconds;
                var rally = CardService.TeamSum(CardEffectTarget.TeamRally);

                if (rally > 0f)
                {
                    Count("Rally: fire rate +" + Mathf.RoundToInt(rally * 100f) + " % for " + CoopRules.RallySeconds + " s");
                }
            }

            _someoneFell = false;
            var quickHands = CardService.TeamSum(CardEffectTarget.TeamQuickHands);

            foreach (var holder in _holders)
            {
                var player = holder.Player;

                // Quick Hands: whoever fell is untouchable as this wave opens.
                if (holder.FellThisWave && quickHands > 0f && player != null && player.IsAlive)
                {
                    player.GrantInvulnerability(quickHands);
                    Count("Quick Hands: untouchable " + quickHands + " s");
                }

                holder.FellThisWave = false;

                if (player == null || !player.IsAlive)
                {
                    continue;
                }

                var supply = Total(player, CardEffectTarget.TeamSupplyDrop);

                if (supply > 0f)
                {
                    foreach (var mate in CoopPlayers.All)
                    {
                        if (mate != null && mate != player && mate.IsAlive)
                        {
                            mate.AddTeamShield(mate.MaxHealth * supply, SupplySeconds);
                            Count("Supply Drop shields a teammate");
                        }
                    }
                }

                if (Total(player, CardEffectTarget.TeamRallyBanner) > 0f)
                {
                    PlantBanner(player.transform.position, player);
                    Count("Rally Banner planted");
                }
            }

            WaveStartForFriends();
        }

        // Online (0.2.9), on the host: Supply Drop between this PC's players and the friends, and the
        // friends' Rally Banners - planted here and on every friend's copy.
        private void WaveStartForFriends()
        {
            if (!NetSession.IsHost)
            {
                return;
            }

            foreach (var holder in _holders)
            {
                var supply = holder.Player != null && holder.Player.IsAlive ? Total(holder.Player, CardEffectTarget.TeamSupplyDrop) : 0f;

                foreach (var friend in CoopPlayers.Friends())
                {
                    if (supply > 0f && friend.IsAlive)
                    {
                        NetAvatar.SendTeamEffect(friend.OwnerClientId, NetAvatar.TeamEffect.Shield, supply);
                    }
                }

                if (holder.Player != null && holder.Player.IsAlive && Total(holder.Player, CardEffectTarget.TeamRallyBanner) > 0f && NetAvatar.Local != null)
                {
                    NetAvatar.Local.BannerRpc(holder.Player.transform.position);
                }
            }

            foreach (var giver in CoopPlayers.Friends())
            {
                if (!giver.IsAlive)
                {
                    continue;
                }

                var supply = NetTeamHands.For(giver.OwnerClientId, CardEffectTarget.TeamSupplyDrop);

                if (supply > 0f)
                {
                    Count("a friend's Supply Drop shields this PC's player");

                    foreach (var player in CoopPlayers.All)
                    {
                        if (player != null && player.IsAlive)
                        {
                            player.AddTeamShield(player.MaxHealth * supply, SupplySeconds);
                        }
                    }

                    foreach (var friend in CoopPlayers.Friends())
                    {
                        if (friend != giver && friend.IsAlive)
                        {
                            NetAvatar.SendTeamEffect(friend.OwnerClientId, NetAvatar.TeamEffect.Shield, supply);
                        }
                    }
                }

                if (NetTeamHands.For(giver.OwnerClientId, CardEffectTarget.TeamRallyBanner) > 0f && NetAvatar.Local != null)
                {
                    PlantBanner(giver.transform.position, null);
                    NetAvatar.Local.BannerRpc(giver.transform.position);
                }
            }
        }

        // A banner a friend's card planted, sent by the host (NetAvatar.BannerRpc).
        public void PlantBannerAt(Vector2 at)
        {
            PlantBanner(at, null);
            Count("a friend's Rally Banner");
        }

        // Test lines (COOP_ONLINE section 13, B5): every team effect that acted this run, by name - the
        // autopilot's TEAM line reads them; a log line the first time, then every 20th.
        public static readonly SortedDictionary<string, int> Counts = new SortedDictionary<string, int>();

        public static void Count(string what)
        {
            Counts.TryGetValue(what, out var count);
            Counts[what] = ++count;

            if (count == 1 || count % 20 == 0)
            {
                Debug.Log((NetSession.IsRunning ? "[Net] team " : "[Coop] team ") + what + " (" + count + ")");
            }
        }

        private void PlantBanner(Vector2 at, PlayerCombatController owner)
        {
            var marker = new GameObject("RallyBanner");
            marker.transform.position = at;
            marker.transform.localScale = Vector3.one * BannerRadius * 2f;
            var ring = marker.AddComponent<SpriteRenderer>();
            ring.sprite = DebugSpriteFactory.ResolveRingSprite();
            ring.color = new Color(1f, 0.8f, 0.3f, 0.35f);
            ring.sortingOrder = -5;
            _banners.Add((at, Time.time + BannerSeconds, marker));
        }

        // The Rally Banner's bonus for a player standing in one - every holder's copy counts.
        public static float BannerBonusFor(PlayerCombatController player)
        {
            if (Instance == null || player == null || Instance._banners.Count == 0)
            {
                return 0f;
            }

            foreach (var banner in Instance._banners)
            {
                if (((Vector2)player.transform.position - banner.At).sqrMagnitude <= BannerRadius * BannerRadius)
                {
                    return CardService.TeamSum(CardEffectTarget.TeamRallyBanner);
                }
            }

            return 0f;
        }

        // ---- Deaths: Cheer and Bounty Split on an elite ----------------------------------------------

        private void OnCombatantDied(DeathEventArgs eventArgs)
        {
            var enemy = eventArgs.Victim != null ? eventArgs.Victim.GetComponent<EnemyRuntimeController>() : null;

            if (enemy == null || !enemy.IsElite)
            {
                return;
            }

            foreach (var player in CoopPlayers.All)
            {
                var cheer = Total(player, CardEffectTarget.TeamCheer);

                if (cheer > 0f && player.IsAlive)
                {
                    player.TryHealAmount(player.MaxHealth * cheer);
                    Count("Cheer heals");
                }
            }

            // Online (0.2.9): a friend's Cheer heals them on their copy.
            foreach (var friend in CoopPlayers.Friends())
            {
                var friendCheer = NetTeamHands.For(friend.OwnerClientId, CardEffectTarget.TeamCheer);

                if (friend.IsAlive && friendCheer > 0f)
                {
                    NetAvatar.SendTeamEffect(friend.OwnerClientId, NetAvatar.TeamEffect.Heal, friendCheer);
                    Count("Cheer heals a friend");
                }
            }

            var bounty = CardService.TeamSum(CardEffectTarget.TeamBountySplit);

            if (bounty <= 0f)
            {
                return;
            }

            var wallet = FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>();
            Count("Bounty Split Scrap");

            if (TeamPlay.IsOnline)
            {
                // Online every player has a wallet: each gets the elite's Scrap again.
                var pile = enemy.ResourceRewardAmount * bounty;
                wallet?.AddIncome(Mathf.RoundToInt(pile));

                foreach (var friend in CoopPlayers.Friends())
                {
                    NetAvatar.SendTeamEffect(friend.OwnerClientId, NetAvatar.TeamEffect.Scrap, pile);
                }
            }
            else
            {
                // shortcut: one team wallet in local co-op, so the "pile for every player" goes into it.
                wallet?.AddIncome(Mathf.RoundToInt(enemy.ResourceRewardAmount * bounty * (CoopSession.PlayerCount - 1)));
            }
        }

        // ---- One Heart: one health pool for the whole team -------------------------------------------

        // Takes a hit into the pool; every player shows the pool's share. False when One Heart is off.
        public bool TryAbsorbOneHeart(float amount)
        {
            if (!OneHeartActive)
            {
                return false;
            }

            Count("One Heart takes a hit");
            ShareHealth(amount);
            return true;
        }

        // The pool is the living players' own health, read anew each time, so a heal counts for the team too.
        private static void ShareHealth(float damage)
        {
            var health = 0f;
            var max = 0f;

            foreach (var player in CoopPlayers.All)
            {
                if (player != null && player.IsAlive)
                {
                    max += player.MaxHealth;
                    health += player.MaxHealth * player.CurrentHealthNormalized;
                }
            }

            var share = CoopRules.OneHeartShare(health, max, damage);

            foreach (var player in CoopPlayers.All)
            {
                if (player == null || !player.IsAlive)
                {
                    continue;
                }

                if (share <= 0f)
                {
                    player.FallWithTeam();
                }
                else
                {
                    player.SetHealthNormalized(share);
                }
            }
        }

        // A heal, a stand-up or the card itself changes one player: everyone shows the pool's share again.
        private static void EvenOutOneHeart()
        {
            if (!OneHeartActive)
            {
                return;
            }

            var lowest = 1f;
            var highest = 0f;

            foreach (var player in CoopPlayers.All)
            {
                if (player != null && player.IsAlive)
                {
                    lowest = Mathf.Min(lowest, player.CurrentHealthNormalized);
                    highest = Mathf.Max(highest, player.CurrentHealthNormalized);
                }
            }

            if (highest - lowest > 0.002f)
            {
                ShareHealth(0f);
            }
        }
    }
}
