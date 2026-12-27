using System.Collections.Generic;
using Heartforge.Audio;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Gameplay.Waves
{
    // ARENA_EVENTS_2026-12-09 §3.3: the stage's arena event in the wave it rolled for. BeginWave runs on
    // every copy (banner line and warning cue); Tick only on the host, which decides damage and drops -
    // marks and crates hang under EnemyMarks.Root with "BossMark"/"BossJunkCrate" names, so NetBossMarks
    // draws them on the friends' PCs. EndWave clears everything: wave end, boss start, stage end, run end.
    public static class ArenaEventRuntime
    {
        // Editor only: the autopilot's `event` token forces the stage's event into this wave (1-based; 0 rolls).
        public const string DebugForceWaveSessionKey = "Heartforge.Autopilot.ArenaEventWave";

        private const int CrateHits = 3;
        private const float CrateSize = 0.9f;
        private const float CoreClearance = 2.5f;
        private const float PadClearance = 1.2f;
        private const float SpotJitter = 0.6f;
        private static readonly Color CrateFallbackColor = new Color(0.55f, 0.38f, 0.22f, 1f);

        private enum Phase
        {
            Idle,
            Waiting,
            Running
        }

        // A telegraphed circle that lands once (Containment Breach pulse, Scrap Rain crate).
        private sealed class Strike
        {
            public Vector2 Spot;
            public SpriteRenderer Fill;
            public Transform Rim;
            public float LandAt;
        }

        private static readonly List<Strike> Strikes = new List<Strike>();
        private static readonly List<Strike> Pools = new List<Strike>();
        private static readonly List<GameObject> Crates = new List<GameObject>();
        private static readonly Collider2D[] Buffer = new Collider2D[48];

        private static Phase _phase;
        private static ArenaEventData _data;
        private static WaveManager _waves;
        private static System.Random _draws;
        private static int _stage;
        private static int _wave;
        private static float _elapsed;
        private static float _startDelay;
        private static float _nextAction;
        private static int _dropped;
        private static int _hits;
        private static int _enemyHits;
        private static int _drops;
        private static int _pulls;
        private static float _pullUnits;
        private static int _pullsBlocked;
        private static int _coreHits;

        // The event this wave announced (null when none): the wave banner names it.
        public static ArenaEventData Announced { get; private set; }

        // Containment Breach: towers fire this much faster (TowerRuntimeController divides by it). 1 when idle.
        public static float TowerRateFactor { get; private set; } = 1f;

        // Whiteout: the frost conduits reach this much further (StageFeatureRuntime). 1 when idle.
        public static float ConduitReachFactor { get; private set; } = 1f;

        // Core Flux: the Core takes this share of its damage (CombatHitReceiver). 1 when idle.
        public static float CoreDamageFactor { get; private set; } = 1f;

        // A Core hit that CoreDamageFactor eased, for the event's end line.
        public static void NoteCoreHit()
        {
            if (CoreDamageFactor < 1f)
            {
                _coreHits++;
            }
        }

        // Seconds since the event started, -1 while none runs (the autopilot's shot).
        public static float RunningSeconds => _phase == Phase.Running ? _elapsed : -1f;

        // Editor only: a forced event (autopilot `event`) holds its wave open until it has run, because a
        // god-mode wave can end in 5 s. Played and rolled events end with their wave.
        public static bool DebugHoldsWave
        {
            get
            {
#if UNITY_EDITOR
                return _phase != Phase.Idle && UnityEditor.SessionState.GetInt(DebugForceWaveSessionKey, 0) > 0;
#else
                return false;
#endif
            }
        }

#if UNITY_EDITOR
        // The autopilot's SUMMARY: one entry per event that ran.
        public static readonly List<string> DebugEnded = new List<string>();

        // Crates broken, also those broken after the event's own end line.
        public static int DebugCrateDrops;

        // Off-floor rescues and stuck bursts when the event started: the end line shows what it added.
        private static int _rescuesAtStart;
        private static int _stuckAtStart;
#endif

        // The factors are statics: an Editor session without a domain reload must not start on the last one's.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAtSessionStart()
        {
            TowerRateFactor = ConduitReachFactor = CoreDamageFactor = 1f;
            Announced = null;
            _phase = Phase.Idle;
        }

        public static void BeginWave(WaveManager waves, StageData stage, int waveIndex)
        {
            EndWave();
            var data = stage != null ? stage.ArenaEvent : null;

            if (data == null || data.Kind == ArenaEventKind.None)
            {
                return;
            }

            var seed = ArenaLayoutRuntime.GatePlanSeed;
            var round = waves.EndlessRound;
            var chance = ArenaEventRules.Chance(data.Chance, stage.StageIndex, waves.IsTutorialRun, waves.IsEndless, HeatRules.ActiveLevel, waves.HasClearedAnyStageAtRunStart);
            var rolls = ArenaEventRules.Rolls(seed, stage.StageIndex, round, waveIndex, EliteWaves(stage, waves.HeatEliteWaveIndex), chance);
#if UNITY_EDITOR
            var forced = UnityEditor.SessionState.GetInt(DebugForceWaveSessionKey, 0);

            if (forced > 0)
            {
                rolls = waveIndex + 1 == forced;
            }
#endif
            var forcedStart = false;
#if UNITY_EDITOR
            // A forced event starts 1 s in, while the wave's enemies are still there (DebugHoldsWave keeps it open).
            forcedStart = forced > 0;
#endif
            // Online the host's roll stands: a client's own profile (the first-run rule) or an Editor-forced wave
            // would roll otherwise, and its banner would disagree with the marks the host draws on it.
            var host = Heartforge.Gameplay.Coop.Online.NetSession.IsFollower ? Heartforge.Gameplay.Coop.Online.NetAvatar.Host : null;

            if (host != null)
            {
                rolls = host.RunEventWave == waveIndex + 1 && host.RunStage == stage.StageIndex && host.RunRound == round;
            }

            Debug.Log("[Event] roll stage=" + stage.StageIndex + " wave=" + (waveIndex + 1) + (round > 0 ? " round=" + round : string.Empty)
                + " chance=" + chance.ToString("0.00") + " -> " + (rolls ? data.EventId : "none") + (host != null ? " (host's)" : string.Empty));

            if (!rolls)
            {
                return;
            }

            Announced = data;
            AudioManager.PlayWarningStatic(data.WarningCue);

            // A follower only announces; the host's marks and crates reach it through NetBossMarks.
            if (Heartforge.Gameplay.Coop.Online.NetSession.IsFollower)
            {
                return;
            }

            _data = data;
            _waves = waves;
            _stage = stage.StageIndex;
            _wave = waveIndex + 1;
            _startDelay = forcedStart ? 1f : ArenaEventRules.StartDelay(seed, stage.StageIndex, round, waveIndex, data.StartWindowMin, data.StartWindowMax);

            // The roll and the delay are its first two draws; spots come after them.
            _draws = ArenaEventRules.Draws(seed, stage.StageIndex, round, waveIndex);
            _draws.NextDouble();
            _draws.NextDouble();
            _elapsed = 0f;
            _phase = Phase.Waiting;
        }

        // The stage's elite waves, the one Heat makes elite included (heatElite, -1 for none).
        private static bool[] EliteWaves(StageData stage, int heatElite)
        {
            var waves = stage.Waves ?? System.Array.Empty<WaveData>();
            var elite = new bool[waves.Length];

            for (var index = 0; index < waves.Length; index++)
            {
                elite[index] = index == heatElite || WaveEncounterLabelResolver.ResolveEncounterIsElite(waves[index]);
            }

            return elite;
        }

        // Host only, from WaveManager's combat update (after the wave-start delay).
        public static void Tick(float deltaTime)
        {
            if (_phase == Phase.Idle)
            {
                return;
            }

            _elapsed += deltaTime;

            if (_phase == Phase.Waiting)
            {
                if (_elapsed >= _startDelay)
                {
                    Begin();
                }

                return;
            }

            switch (_data.Kind)
            {
                case ArenaEventKind.SlagSpill:
                    TickSlagSpill();
                    break;
                case ArenaEventKind.ContainmentBreach:
                    TickContainmentBreach();
                    break;
                case ArenaEventKind.ScrapRain:
                    TickScrapRain();
                    break;
                case ArenaEventKind.Whiteout:
                    TickWhiteout();
                    break;
                case ArenaEventKind.CoreFlux:
                    TickCoreFlux();
                    break;
                default:
                    Finish();
                    return;
            }

            TickStrikes();
        }

        private static void Begin()
        {
            _phase = Phase.Running;
            _elapsed = 0f;
            _nextAction = 0f;
            _dropped = _hits = _enemyHits = _drops = _pulls = _pullsBlocked = _coreHits = 0;
            _pullUnits = 0f;
#if UNITY_EDITOR
            _rescuesAtStart = EnemyMarks.DebugOffFloorRescues;
            _stuckAtStart = EnemyMarks.DebugStuckBursts;
#endif
            Debug.Log("[Event] start " + _data.EventId + " stage=" + _stage + " wave=" + _wave + " after " + _startDelay.ToString("0.0") + "s");

            if (_data.Kind == ArenaEventKind.SlagSpill)
            {
                foreach (var spot in PickSpots(_data.Count + _draws.Next(2), _data.Radius))
                {
                    Pools.Add(Mark(spot, BossArenaMarks.HeatColor, 0f));
                }
            }
            else if (_data.Kind == ArenaEventKind.ContainmentBreach)
            {
                TowerRateFactor = Mathf.Max(1f, _data.Strength);
            }
            else if (_data.Kind == ArenaEventKind.Whiteout)
            {
                // The conduits' longer reach, drawn as a frost ring round each (only Stage 4's layouts have them).
                ConduitReachFactor = Mathf.Max(1f, _data.Strength);

                if (ArenaLayoutRuntime.IsActive && ArenaLayoutRuntime.FeatureKind == StageFeatureKind.FrostConduits)
                {
                    var reach = StageFeatureRuntime.ConduitRadius * ConduitReachFactor * Heartforge.Gameplay.Coop.CoopRules.ArenaScale;

                    foreach (var conduit in ArenaLayoutRuntime.Variant.FeaturePositions)
                    {
                        Pools.Add(new Strike { Spot = conduit, Rim = BossArenaMarks.Outline(EnemyMarks.Root, conduit, reach, BossArenaMarks.FrostColor, false) });
                    }
                }
            }
            else if (_data.Kind == ArenaEventKind.CoreFlux)
            {
                CoreDamageFactor = Mathf.Clamp(_data.CoreDamageFactor, 0.1f, 1f);
                var core = CorePosition();
                Pools.Add(new Strike { Spot = core, Rim = BossArenaMarks.Outline(EnemyMarks.Root, core, _data.Radius, BossArenaMarks.SiphonColor, true) });
            }
        }

        // Every interval: the Freeze (x0.6, 3 s, and the frozen-crit cards) on every enemy and every player.
        private static void TickWhiteout()
        {
            if (_elapsed >= _data.DurationSeconds)
            {
                Finish();
                return;
            }

            if (_elapsed < _nextAction)
            {
                return;
            }

            _nextAction += Mathf.Max(0.5f, _data.IntervalSeconds);
            _dropped++;
            var enemies = EnemyRuntimeController.Alive;

            // By index: a status can end an enemy, and the list must not change under a foreach.
            for (var index = enemies.Count - 1; index >= 0; index--)
            {
                var receiver = index < enemies.Count && enemies[index] != null ? enemies[index].GetComponent<CombatHitReceiver>() : null;

                if (receiver != null && receiver.IsAlive)
                {
                    receiver.ApplyStatusEffect(StatusEffectType.Freeze);
                    _enemyHits++;
                }
            }

            _hits += EnemyMarks.SlowPlayersWhere(_ => true, "whiteout");
        }

        // Every interval: enemies (bosses are no EnemyRuntimeController) within the radius step towards the
        // Core - only as far as open floor and the way allow (EnemyRuntimeController.Displace).
        private static void TickCoreFlux()
        {
            if (_elapsed >= _data.DurationSeconds)
            {
                Finish();
                return;
            }

            if (_elapsed < _nextAction)
            {
                return;
            }

            _nextAction += Mathf.Max(0.5f, _data.IntervalSeconds);
            _dropped++;
            var core = CorePosition();
            var enemies = EnemyRuntimeController.Alive;

            for (var index = enemies.Count - 1; index >= 0; index--)
            {
                var enemy = index < enemies.Count ? enemies[index] : null;

                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }

                var offset = core - (Vector2)enemy.transform.position;
                var distance = offset.magnitude;

                if (distance > _data.Radius || distance < EnemyRuntimeController.MinPull)
                {
                    continue;
                }

                var moved = enemy.Displace(offset / distance * Mathf.Min(_data.Strength, distance));

                if (moved > 0f)
                {
                    _pulls++;
                    _pullUnits += moved;
                }
                else
                {
                    _pullsBlocked++;
                }
            }
        }

        private static Vector2 CorePosition()
        {
            if (ArenaLayoutRuntime.IsActive)
            {
                return ArenaLayoutRuntime.Variant.CorePosition;
            }

            var core = GameObject.Find(CombatHitReceiver.CoreAnchorObjectName);
            return core != null ? (Vector2)core.transform.position : Vector2.zero;
        }

        private static void TickSlagSpill()
        {
            var telegraph = _data.TelegraphSeconds;

            if (_elapsed < telegraph)
            {
                foreach (var pool in Pools)
                {
                    BossArenaMarks.SetAlpha(pool.Fill, Mathf.Lerp(0.1f, 0.45f, _elapsed / telegraph));
                }

                return;
            }

            if (_elapsed >= telegraph + _data.DurationSeconds)
            {
                Finish();
                return;
            }

            if (_elapsed < telegraph + _nextAction)
            {
                return;
            }

            _nextAction += Mathf.Max(0.1f, _data.IntervalSeconds);

            foreach (var pool in Pools)
            {
                BossArenaMarks.SetAlpha(pool.Fill, 0.45f);
                var centre = pool.Spot;
                var radius = _data.Radius;
                _enemyHits += BurnEnemiesWithin(centre, radius);

                if (EnemyMarks.HitPlayersWhere(pool.Fill != null ? pool.Fill.gameObject : null, point => (point - centre).sqrMagnitude <= radius * radius,
                        _data.Damage, StatusEffectType.Burn, "slag spill"))
                {
                    _hits++;
                }
            }
        }

        private static void TickContainmentBreach()
        {
            if (_elapsed >= _data.DurationSeconds)
            {
                Finish();
                return;
            }

            if (_elapsed < _nextAction)
            {
                return;
            }

            _nextAction += Mathf.Max(_data.TelegraphSeconds + 0.2f, _data.IntervalSeconds);
            _dropped++;

            foreach (var spot in PickSpots(_data.Count, _data.Radius))
            {
                Strikes.Add(Mark(spot, BossArenaMarks.ReactorColor, _elapsed + _data.TelegraphSeconds));
            }
        }

        private static void TickScrapRain()
        {
            var count = Mathf.Max(1, _data.Count);
            var spacing = _data.DurationSeconds / count;

            if (_dropped < count && _elapsed >= _dropped * spacing)
            {
                _dropped++;
                var taken = new List<Vector2>();

                foreach (var crate in Crates)
                {
                    if (crate != null)
                    {
                        taken.Add(crate.transform.position);
                    }
                }

                foreach (var strike in Strikes)
                {
                    taken.Add(strike.Spot);
                }

                foreach (var spot in PickSpots(1, _data.Radius, taken))
                {
                    Strikes.Add(Mark(spot, BossArenaMarks.HeatColor, _elapsed + _data.TelegraphSeconds));
                }
            }

            if (_dropped >= count && Strikes.Count == 0)
            {
                Finish();
            }
        }

        private static void TickStrikes()
        {
            for (var index = Strikes.Count - 1; index >= 0; index--)
            {
                var strike = Strikes[index];

                if (_elapsed < strike.LandAt)
                {
                    BossArenaMarks.SetAlpha(strike.Fill, Mathf.Lerp(0.1f, 0.5f, 1f - (strike.LandAt - _elapsed) / Mathf.Max(0.01f, _data.TelegraphSeconds)));
                    continue;
                }

                Strikes.RemoveAt(index);
                Land(strike);
            }
        }

        // Pulse (Containment Breach) or crate landing (Scrap Rain): players and enemies inside take the hit.
        private static void Land(Strike strike)
        {
            // A hit that kills the wave's last enemy ends the wave, and EndWave clears _data inside this call
            // (Checkpoint B `progression 1`, Containment Breach: NullReferenceException on the crate check).
            var data = _data;
            var centre = strike.Spot;
            var radius = data.Radius;
            CombatVfxSpawner.SpawnSplashBurst(centre, radius);

            if (EnemyMarks.HitPlayersWhere(strike.Fill != null ? strike.Fill.gameObject : null, point => (point - centre).sqrMagnitude <= radius * radius,
                    data.Damage, null, data.EventId))
            {
                _hits++;
            }

            BossArenaMarks.Remove(strike.Fill);
            BossArenaMarks.Remove(strike.Rim);
            _enemyHits += CoreShockwave.Release(EnemyMarks.Root.gameObject, centre, radius, data.Damage, 0f, "arena_event_" + data.EventId, false);

            if (_data != null && data.Kind == ArenaEventKind.ScrapRain)
            {
                Crates.Add(CreateCrate(centre));
            }
        }

        private static int BurnEnemiesWithin(Vector2 centre, float radius)
        {
            var count = Physics2D.OverlapCircleNonAlloc(centre, radius, Buffer);
            var burned = 0;

            for (var index = 0; index < count; index++)
            {
                var owner = Buffer[index].attachedRigidbody != null ? Buffer[index].attachedRigidbody.gameObject : Buffer[index].gameObject;
                var receiver = owner.GetComponent<EnemyRuntimeController>() != null ? owner.GetComponent<CombatHitReceiver>() : null;

                if (receiver != null && receiver.IsAlive)
                {
                    receiver.ApplyStatusEffect(StatusEffectType.Burn);
                    burned++;
                }
            }

            return burned;
        }

        // The event's spots: lane points (not the gates, not the Core), away from the Core, the pads and
        // each other, jittered - all drawn from the event's own hash.
        private static List<Vector2> PickSpots(int count, float radius, List<Vector2> taken = null)
        {
            var spots = new List<Vector2>();
            var variant = ArenaLayoutRuntime.Variant;

            if (variant == null)
            {
                return spots;
            }

            var candidates = new List<Vector2>();

            for (var node = 0; node < variant.Nodes.Length; node++)
            {
                if (node != variant.CoreNode && System.Array.IndexOf(variant.GateNodes, node) < 0)
                {
                    candidates.Add(variant.Nodes[node]);
                }
            }

            // Fisher-Yates with the event's draws.
            for (var index = candidates.Count - 1; index > 0; index--)
            {
                var swap = _draws.Next(index + 1);
                (candidates[index], candidates[swap]) = (candidates[swap], candidates[index]);
            }

            foreach (var node in candidates)
            {
                if (spots.Count >= count)
                {
                    break;
                }

                var jitter = new Vector2((float)_draws.NextDouble() * 2f - 1f, (float)_draws.NextDouble() * 2f - 1f) * SpotJitter;
                var spot = ArenaLayoutRuntime.IsOpenFloor(node + jitter, radius * 0.5f) ? node + jitter : node;

                if (IsFree(spot, radius, spots) && (taken == null || IsFree(spot, radius, taken)))
                {
                    spots.Add(spot);
                }
            }

            return spots;
        }

        private static bool IsFree(Vector2 spot, float radius, List<Vector2> others)
        {
            var variant = ArenaLayoutRuntime.Variant;

            if (!ArenaLayoutRuntime.IsOpenFloor(spot, radius * 0.5f) || Vector2.Distance(spot, variant.CorePosition) < CoreClearance
                || ArenaLayoutRuntime.NearAnyGate(spot))
            {
                return false;
            }

            foreach (var pad in variant.Pads)
            {
                if (Vector2.Distance(pad, spot) < PadClearance)
                {
                    return false;
                }
            }

            foreach (var pad in variant.CorePads)
            {
                if (Vector2.Distance(pad, spot) < PadClearance)
                {
                    return false;
                }
            }

            foreach (var other in others)
            {
                if (Vector2.Distance(other, spot) < radius * 2f)
                {
                    return false;
                }
            }

            return true;
        }

        private static Strike Mark(Vector2 spot, Color color, float landAt)
        {
            return new Strike
            {
                Spot = spot,
                Fill = BossArenaMarks.Disc(EnemyMarks.Root, spot, _data.Radius, new Color(color.r, color.g, color.b, 0.1f), BossArenaMarks.ZoneOrder),
                Rim = BossArenaMarks.Outline(EnemyMarks.Root, spot, _data.Radius, color, true),
                LandAt = landAt
            };
        }

        // A solid crate like Junk Rain's (named so NetBossMarks draws it online); three player hits break it for Scrap.
        private static GameObject CreateCrate(Vector2 spot)
        {
            var renderer = new GameObject("BossJunkCrate").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(EnemyMarks.Root, false);
            renderer.transform.position = spot;
            renderer.sortingOrder = -6;

            // The stage's own maze prop, as Junk Rain draws its crate.
            var root = GameObject.Find("MazeBlockersRoot");
            var prop = root != null ? root.GetComponentInChildren<SpriteRenderer>() : null;
            var scale = CrateSize;

            if (prop != null && prop.sprite != null)
            {
                renderer.sprite = prop.sprite;
                var longer = Mathf.Max(prop.sprite.bounds.size.x, prop.sprite.bounds.size.y);
                scale = longer > Mathf.Epsilon ? CrateSize * 1.15f / longer : 1f;
            }
            else
            {
                renderer.sprite = BossArenaMarks.ResolveUnit();
                renderer.color = CrateFallbackColor;
            }

            renderer.transform.localScale = Vector3.one * scale;
            var box = renderer.gameObject.AddComponent<BoxCollider2D>();
            box.size = Vector2.one * (CrateSize / Mathf.Max(0.01f, scale));
            renderer.gameObject.AddComponent<ArenaEventCrate>().Initialize(CrateHits, OnCrateBroken);
            return renderer.gameObject;
        }

        private static void OnCrateBroken(ArenaEventCrate crate)
        {
            var position = (Vector2)crate.transform.position;
            CombatVfxSpawner.SpawnSplashBurst(position, CrateSize * 0.6f);

            if (_waves != null && _data != null)
            {
                _waves.SpawnResourcePickup(_data.ScrapPerCrate, position);
                _drops++;
                Debug.Log("[Event] crate broken stage=" + _stage + " wave=" + _wave + " -> " + _data.ScrapPerCrate + " Scrap at " + position.ToString("0.0")
                    + " (drops=" + _drops + ")");
#if UNITY_EDITOR
                DebugCrateDrops++;
#endif
            }

            Crates.Remove(crate.gameObject);
            BossArenaMarks.Remove(crate.gameObject);
        }

        // The event's own time is up; landed crates stay until EndWave.
        private static void Finish()
        {
            // _dropped counts crates (Scrap Rain) or pulse rounds (Containment Breach).
            var line = _data.EventId + " stage=" + _stage + " wave=" + _wave + " hits=" + _hits + " enemyHits=" + _enemyHits
                + " drops=" + _drops + " pulls=" + _pulls + (_data.Kind == ArenaEventKind.ScrapRain ? " crates=" + _dropped : string.Empty)
                + (_data.Kind == ArenaEventKind.ContainmentBreach ? " rounds=" + _dropped : string.Empty)
                + (_data.Kind == ArenaEventKind.SlagSpill ? " pools=" + Pools.Count : string.Empty)
                + (_data.Kind == ArenaEventKind.Whiteout ? " pulses=" + _dropped + " conduitRings=" + Pools.Count : string.Empty)
                + (_data.Kind == ArenaEventKind.CoreFlux ? " rounds=" + _dropped + " pullUnits=" + _pullUnits.ToString("0.0") + " blocked=" + _pullsBlocked
                    + " coreHitsEased=" + _coreHits : string.Empty);
#if UNITY_EDITOR
            line += " offFloorRescues+" + (EnemyMarks.DebugOffFloorRescues - _rescuesAtStart) + " stuckBursts+" + (EnemyMarks.DebugStuckBursts - _stuckAtStart);
#endif

            foreach (var mark in Pools)
            {
                BossArenaMarks.Remove(mark.Fill);
                BossArenaMarks.Remove(mark.Rim);
            }

            foreach (var mark in Strikes)
            {
                BossArenaMarks.Remove(mark.Fill);
                BossArenaMarks.Remove(mark.Rim);
            }

            Pools.Clear();
            Strikes.Clear();
            TowerRateFactor = ConduitReachFactor = CoreDamageFactor = 1f;
            Debug.Log("[Event] end " + line + " after " + _elapsed.ToString("0.0") + "s");
#if UNITY_EDITOR
            DebugEnded.Add(line);
#endif
            _phase = Phase.Idle;
        }

        // Wave end, boss start, stage end, run end (and the next BeginWave): nothing of the event survives.
        // A broken crate's drop on the floor is the wave's to collect.
        public static void EndWave()
        {
            if (_phase == Phase.Running)
            {
                Finish();
            }
            else if (_phase == Phase.Waiting)
            {
                Debug.Log("[Event] " + _data.EventId + " stage=" + _stage + " wave=" + _wave + " not started: the wave ended after "
                    + _elapsed.ToString("0.0") + "s, before " + _startDelay.ToString("0.0") + "s");
            }

            foreach (var crate in Crates)
            {
                BossArenaMarks.Remove(crate);
            }

            Crates.Clear();
            Pools.Clear();
            Strikes.Clear();
            TowerRateFactor = ConduitReachFactor = CoreDamageFactor = 1f;
            Announced = null;
            _phase = Phase.Idle;
            _data = null;
            _waves = null;
        }
    }
}
