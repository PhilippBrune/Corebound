using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop.Online;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Arena
{
    // Decides whether a wave gets an arena objective, where it goes, how long it lives, and what
    // claiming it pays out. Owner decisions of 2026-09-25 against
    // the 2026-09-25 OPEN_TOPICS (git history): D1 "1 and 3" (Scrap lump *and* a timed buff),
    // D2 (since 0.4.4: at least 10 m from every player), D3 1 (walk over it), D4 2 (computed lifetime),
    // D6 3 (per-wave chance rising with stage), D7 1 (ignored means gone).
    //
    // A plain class rather than a MonoBehaviour: it owns only per-wave decision state, WaveManager
    // already drives it every frame, and it has to be constructible in isolation to reason about.
    public sealed class ArenaObjectiveService
    {
        private readonly List<Vector2> _candidatePositions = new List<Vector2>();
        private readonly List<Vector2> _players = new List<Vector2>();

        private ArenaObjectiveRuntime _live;
        private NetCache _ended;
        private bool _waveHasObjective;
        private bool _objectiveSpawned;
        private int _waveScrapBudget;
        private int _waveEnemyTotal;

        // Rolled at wave start, spent when the wave's spawn progress crosses the data's threshold.
        // Deciding up front rather than per frame keeps the roll honest: a per-frame chance would
        // effectively guarantee one in a long wave and never fire in a short one.
        public void BeginWave(ArenaObjectiveData data, StageData stageData, WaveData waveData, int enemyTotal, bool isBossWave)
        {
            DismissLive();
            _ended = default;
            _waveHasObjective = false;
            _objectiveSpawned = false;
            _waveScrapBudget = 0;
            _waveEnemyTotal = 0;

            if (data == null || stageData == null || waveData == null || isBossWave)
            {
                return;
            }

            // The wave's real size: its bursts and the co-op and Endless head count, not the one authored burst.
            _waveScrapBudget = ScaledBudget(ResolveWaveScrapBudget(waveData), ResolveWaveEnemyTotal(waveData), enemyTotal);
            _waveEnemyTotal = enemyTotal;

            if (_waveScrapBudget <= 0 || _waveEnemyTotal <= 0)
            {
                return;
            }

            _waveHasObjective = Random.value < data.ResolveSpawnChance(stageData.StageIndex);
        }

        // Called every combat frame by WaveManager. spawnedEnemyCount is how many of the wave's
        // enemies have been put into the arena so far - the trigger is wave *progress*, not a
        // clock, so a build fast enough to delete a wave in six seconds still sees one.
        public void TickCombat(
            ArenaObjectiveData data,
            StageArenaArtPresenter arena,
            Transform playerTarget,
            Transform parent,
            int spawnedEnemyCount)
        {
            if (!_waveHasObjective || _objectiveSpawned || data == null || arena == null)
            {
                return;
            }

            var progress = _waveEnemyTotal > 0 ? spawnedEnemyCount / (float)_waveEnemyTotal : 1f;

            if (progress < data.SpawnAtWaveProgress)
            {
                return;
            }

            _objectiveSpawned = true;
            Spawn(data, arena, playerTarget, parent);
        }

        // The wave ended before the objective did. Neither claimed nor expired: nothing is paid
        // out and no toast fires, because the player did not make a decision about it.
        public void EndWave()
        {
            DismissLive();
            _waveHasObjective = false;
            _objectiveSpawned = false;
        }

        // The host's cache for its clients (NetAvatar.SetCache). A claim or a loss stands until the next wave, so
        // one in the wave's last moment still reaches them.
        public NetCache Published => _live != null
            ? NetCache.Live(_live.transform.position, _live.RemainingSeconds, _live.LifetimeSeconds)
            : _ended;

        // A client's copy shows the host's cache; the host's word ends it (default: no cache for this wave).
        public void FollowHost(ArenaObjectiveData data, Transform parent, NetCache host)
        {
            if (data == null)
            {
                return;
            }

            switch (host.For(_live != null))
            {
                case NetCache.Step.Show:
                    Place(data, host.At, host.Lifetime, null, parent);
                    _live.FollowHostClock(host.SecondsLeft);
                    Debug.Log("[Net] CACHE shown at " + host.At.ToString("0.0"));
                    break;
                case NetCache.Step.Sync:
                    _live.FollowHostClock(host.SecondsLeft);
                    break;
                case NetCache.Step.Claimed:
                    DismissLive();
                    ReceiveClaim(data, host);
                    break;
                case NetCache.Step.Lost:
                    DismissLive();
                    AnnounceLost(data);
                    break;
                case NetCache.Step.Dismiss:
                    DismissLive();
                    break;
            }
        }

        private static void ReceiveClaim(ArenaObjectiveData data, NetCache host)
        {
            var mine = NetAvatar.Local != null && NetAvatar.Local.Seat == host.Seat;
            var label = "P" + (host.Seat + 1);
            var claimer = NetAvatar.All.Find(avatar => avatar != null && avatar.Seat == host.Seat);
            Debug.Log("[Net] CACHE claimed by " + label + " mine=" + mine);
            PayOut(data, mine ? PlayerCombatController.Primary : null, label,
                mine ? string.Empty : (claimer != null ? claimer.DisplayNameOrSeat() : label) + " ", host.Scrap);
        }

        private void Spawn(ArenaObjectiveData data, StageArenaArtPresenter arena, Transform playerTarget, Transform parent)
        {
            var position = ResolvePosition(arena);
            Place(data, position, ResolveLifetimeSeconds(data, arena, position, playerTarget), playerTarget, parent);
            Debug.Log("[Arena] CACHE spawned at " + position.ToString("0.0") + " lifetime=" + _live.RemainingSeconds.ToString("0.0") + "s");
        }

        private void Place(ArenaObjectiveData data, Vector2 position, float lifetimeSeconds, Transform playerTarget, Transform parent)
        {
            var gameObject = new GameObject("ArenaObjective_" + data.ObjectiveId);
            gameObject.transform.SetParent(parent, false);
            _live = gameObject.AddComponent<ArenaObjectiveRuntime>();
            _live.Initialize(
                data,
                position,
                lifetimeSeconds,
                playerTarget,
                OnClaimed,
                OnExpired);

            Heartforge.Audio.AudioManager.PlayCueStatic(data.SpawnCue);
            NotificationPresenter.Show(LocalizationService.Resolve(
                data.DisplayName + " sighted",
                data.DisplayName + " gesichtet"));
        }

        // 0.4.4 G2 (replaces D2 "uniformly random"): the cache is the reason to leave a gate, so it lies well away
        // from everyone. Walkable cells only - props and blockers have colliders, and a cache you can see but
        // not reach is the "enemies outside the boundary" bug again.
        public const float MinPlayerDistance = 10f;

        private Vector2 ResolvePosition(StageArenaArtPresenter arena)
        {
            _candidatePositions.Clear();

            foreach (var cell in arena.WalkableInteriorPositions)
            {
                if (!ArenaLayoutRuntime.NearAnyGate(cell))
                {
                    _candidatePositions.Add(cell);
                }
            }

            // A stage with no maze cells authored: spots inside the arena bounds, clamped the same way spawns are.
            if (_candidatePositions.Count == 0)
            {
                var halfExtents = Vector2.Max(arena.ArenaSize * 0.5f - Vector2.one, Vector2.one * 0.5f);

                for (var index = 0; index < 32; index++)
                {
                    _candidatePositions.Add(new Vector2(
                        Random.Range(-halfExtents.x, halfExtents.x),
                        Random.Range(-halfExtents.y, halfExtents.y)));
                }
            }

            EnemyMarks.LivingPlayers(_players);
            return PickSpot(_candidatePositions, _players, Random.value);
        }

        // One of the spots at least MinPlayerDistance from every player, else the one farthest from them all.
        public static Vector2 PickSpot(IReadOnlyList<Vector2> spots, IReadOnlyList<Vector2> players, float roll)
        {
            var far = new List<Vector2>();
            var farthest = spots[0];

            foreach (var spot in spots)
            {
                var distance = ArenaLayoutRuntime.NearestDistance(players, spot);

                if (distance >= MinPlayerDistance)
                {
                    far.Add(spot);
                }

                if (distance > ArenaLayoutRuntime.NearestDistance(players, farthest))
                {
                    farthest = spot;
                }
            }

            return far.Count > 0 ? far[Mathf.Min((int)(roll * far.Count), far.Count - 1)] : farthest;
        }

        // D4 option 2: crossing time at base move speed plus slack, never a fixed number, so a
        // window that works in Stage 1's 16x10 arena still works in Stage 5's larger one.
        //
        // The trip is measured from where the player actually is, floored at half the arena
        // diagonal so a cache that lands near them is not over before it registers. Crossing time
        // is then scaled by a detour factor, because nobody walks the straight line: the player is
        // mid-fight, has to disengage, and steers around props and the maze. Without that factor
        // the raw straight-line time in Stage 1 came out at 1.5s and the whole lifetime collapsed
        // onto the minimum, which is the fixed duration D4 rejected wearing a different hat.
        private float ResolveLifetimeSeconds(ArenaObjectiveData data, StageArenaArtPresenter arena, Vector2 position, Transform playerTarget)
        {
            var moveSpeed = ResolveBaseMoveSpeed();
            var distance = playerTarget != null
                ? Vector2.Distance(position, playerTarget.position)
                : arena.ArenaSize.magnitude * 0.5f;

            // In local co-op the nearest living player's trip (0.4.1 T3: any of them may claim it). Online
            // friends are left out though they may claim it too: a nearer friend could only shorten the window.
            foreach (var player in Heartforge.Gameplay.Coop.CoopPlayers.All)
            {
                if (player != null && player.IsAlive)
                {
                    distance = Mathf.Min(distance, Vector2.Distance(position, player.transform.position));
                }
            }

            distance = Mathf.Max(distance, arena.ArenaSize.magnitude * 0.5f);
            var crossingSeconds = distance / Mathf.Max(0.5f, moveSpeed) * data.TravelDetourFactor;
            return Mathf.Max(data.MinLifetimeSeconds, crossingSeconds + data.LifetimeSlackSeconds);
        }

        private static float ResolveBaseMoveSpeed()
        {
            var player = Object.FindFirstObjectByType<Player.PlayerController>();
            return player != null ? player.CurrentMoveSpeed : 4f;
        }

        private void OnClaimed(ArenaObjectiveRuntime runtime)
        {
            var data = runtime != null ? runtime.Data : null;
            _live = null;

            if (data == null)
            {
                return;
            }

            var scrap = Mathf.RoundToInt(_waveScrapBudget * data.ScrapFractionOfWaveBudget);
            // 0.4.1 T3: the Scrap goes into the shared wallet, the buff to whoever claimed it. Online every PC has
            // its own wallet, so a friend on another PC gets both there (ReceiveClaim).
            var friend = runtime.ClaimedByFriend;
            var claimer = friend != null ? null : runtime.ClaimedBy != null ? runtime.ClaimedBy : Heartforge.Gameplay.Combat.PlayerCombatController.FindPrimary();
            var claimerLabel = friend != null ? "P" + (friend.Seat + 1) : claimer != null && claimer.Seat != null ? claimer.Seat.Label : "P1";
            Debug.Log("[Arena] CACHE claimed by " + claimerLabel + " scrap=" + scrap);
            // Online the host is always seat 0.
            _ended = NetCache.ClaimedBy(friend != null ? friend.Seat : 0, scrap);
            // In co-op the toast names who got it.
            var who = friend != null ? friend.DisplayNameOrSeat() + " "
                : Heartforge.Gameplay.Coop.CoopPlayers.All.Count > 1 ? claimerLabel + " " : string.Empty;
            PayOut(data, claimer, claimerLabel, who, scrap);
        }

        // claimer null: a friend on another PC got it; this one only says so.
        private static void PayOut(ArenaObjectiveData data, PlayerCombatController claimer, string claimerLabel, string who, int scrap)
        {
            Heartforge.Audio.AudioManager.PlayCueStatic(data.ClaimedCue);
            var message = string.Empty;

            if (claimer != null && scrap > 0)
            {
                var wallet = Object.FindFirstObjectByType<ResourceWalletService>();

                if (wallet != null)
                {
                    // AddReward, not AddFlat: this is income and should scale with the player's
                    // Scrap-gain cards and skills exactly as an enemy drop does.
                    var gained = wallet.AddReward(Mathf.RoundToInt(scrap * CharacterEffects.CacheScrapMultiplier));
                    message += gained > 0 ? "+" + gained + " " + wallet.DisplayLabel : string.Empty;
                }
            }

            if (data.BuffDurationSeconds > 0f && data.FireIntervalMultiplier < 1f)
            {
                if (claimer != null)
                {
                    claimer.ApplyTimedFireIntervalBuff(data.FireIntervalMultiplier, data.BuffDurationSeconds);
                    Debug.Log("[Arena] CACHE buff on " + claimerLabel + " x" + data.FireIntervalMultiplier.ToString("0.00") + " for " + data.BuffDurationSeconds.ToString("0") + "s");
                }

                var percent = Mathf.RoundToInt((1f / data.FireIntervalMultiplier - 1f) * 100f);
                message += (message.Length > 0 ? " · " : string.Empty)
                    + who + LocalizationService.Resolve("+" + percent + "% fire rate", "+" + percent + "% Feuerrate");
            }

            if (message.Length > 0)
            {
                NotificationPresenter.Show(message);
            }
        }

        // D7 option 1: a missed opportunity is a missed opportunity. Nothing is credited, nothing
        // is punished; the toast exists only so the player knows the choice they made had a cost.
        private void OnExpired(ArenaObjectiveRuntime runtime)
        {
            var data = runtime != null ? runtime.Data : null;
            _live = null;
            _ended = NetCache.Lost;

            if (data != null)
            {
                AnnounceLost(data);
            }
        }

        private static void AnnounceLost(ArenaObjectiveData data)
        {
            Heartforge.Audio.AudioManager.PlayCueStatic(data.LostCue);
            NotificationPresenter.Show(LocalizationService.Resolve(
                data.DisplayName + " lost",
                data.DisplayName + " verloren"));
        }

        private void DismissLive()
        {
            if (_live != null)
            {
                _live.Dismiss();
                Object.Destroy(_live.gameObject);
                _live = null;
            }
        }

        public static int ScaledBudget(int authoredBudget, int authoredEnemies, int enemyTotal)
        {
            return authoredEnemies > 0 ? Mathf.RoundToInt(authoredBudget * (enemyTotal / (float)authoredEnemies)) : 0;
        }

        private static int ResolveWaveScrapBudget(WaveData waveData)
        {
            var total = 0;
            var spawnGroups = waveData.SpawnGroups;

            if (spawnGroups == null)
            {
                return 0;
            }

            for (var index = 0; index < spawnGroups.Length; index++)
            {
                var spawnGroup = spawnGroups[index];
                var enemyData = spawnGroup != null ? spawnGroup.EnemyData : null;
                var rewardData = enemyData != null ? enemyData.RewardData : null;

                if (rewardData != null)
                {
                    total += spawnGroup.Count * rewardData.ResourceRewardAmount;
                }
            }

            return total;
        }

        private static int ResolveWaveEnemyTotal(WaveData waveData)
        {
            var total = 0;
            var spawnGroups = waveData.SpawnGroups;

            if (spawnGroups == null)
            {
                return 0;
            }

            for (var index = 0; index < spawnGroups.Length; index++)
            {
                if (spawnGroups[index] != null)
                {
                    total += spawnGroups[index].Count;
                }
            }

            return total;
        }
    }
}

