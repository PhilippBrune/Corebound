using System.Collections;
using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Towers;
using Heartforge.Input;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Bosses
{
    // Plays the current phase's signature attack (Specs/Bosses.md; owner
    // 2026-11-11: build every recommended design). Each attack is one coroutine - telegraph, attack,
    // clean-up - on its own cooldown beside the phase's base pattern. The base pattern keeps firing,
    // except while an attack holds the boss in place (Forge Charge, Containment Beam).
    //
    // shortcut: every attack's numbers are the mockup's values, as constants below; move them onto
    // BossPhaseData once a second boss reuses an attack with other numbers.
    public sealed partial class BossSignatureRunner : MonoBehaviour, IInteractHandler
    {
        private const float FirstSignatureDelaySeconds = 3.5f;
        private const float ArenaMargin = 0.9f;
        private const float StatusRefreshSeconds = 0.25f;

        // Echoes replays earlier bosses' attacks "shortened by a third".
        private const float EchoPace = 2f / 3f;

        // Forge Charge (1-P1 B): a lit lane, a charge; into a wall it is staggered and takes +50 %.
        private const float ChargeWindupSeconds = 0.9f;
        private const float ChargeSpeed = 12f;
        private const float ChargeMaxLength = 12f;
        private const float ChargeLaneWidth = 1.6f;
        private const float ChargeProbeRadius = 0.5f;
        private const float ChargeEmberInterval = 0.12f;
        private const float StaggerSeconds = 1.5f;
        private const float StaggerDamageTakenMultiplier = 1.5f;

        // Hammer and Sparks (1-P2 B): a slam at your spot, a ring of sparks with one gap at the Core.
        private const float SlamWindupSeconds = 1.1f;
        private const float SlamRadius = 1.7f;
        private const int SparkCount = 18;
        private const float SparkGapDegrees = 50f;

        // Containment Beam (2-P1 A): one stream turns once round the boss in 4 s.
        private const float BeamWindupSeconds = 0.8f;
        private const float BeamSweepSeconds = 4f;
        private const float BeamShotInterval = 0.07f;
        private const float BeamStartOffsetDegrees = 120f;
        private const float BeamArcRadius = 4.5f;

        // R2.5 (playtest 2026-12-22): the lit lane is the hit. Every 0.1 s it strikes whoever it swept
        // over since the last tick, at the rate its bolts were meant to land (0.45 x damage per 0.07 s);
        // the bolts stay as its look and for the Core and towers, and pass through players. The width is
        // the player's body (radius 0.35) on either side of the line.
        private const float BeamBoltShare = 0.45f;
        private const float BeamTickSeconds = 0.1f;
        private const float BeamHitWidth = 0.7f;

        // Tower Surge (2-P2 B): towers inside the ring shut down 4 s; Interact restarts one.
        // R1 (0.4.3): long enough to walk out from beside the boss, slowed (1.84 s in the 0.4.3 probe) too (test pins both).
        public const float SurgeWindupSeconds = 1.9f;
        public const float SurgeRadius = 6.5f;
        private const float SurgeOfflineSeconds = 4f;
        private const int SurgeRingShots = 14;

        // R2.5: the ring itself hits at the surge, one full hit - what a ring's bolt was meant to deal.
        private const float SurgeDamageShare = 1f;
        private const float TowerRestartReach = 1.8f;

        // Scrap Golems (3-P1 B): two golems drop on marked spots and walk for the Core.
        private const float GolemWindupSeconds = 1f;
        private const float GolemLandingRadius = 1.1f;
        private const float GolemSideOffset = 2.4f;

        // Junk Rain (3-P2 A): twelve crates land one after another and stay 6 s as cover.
        private const int CrateCount = 12;
        private const float CrateStaggerSeconds = 0.32f;
        private const float CrateWindupSeconds = 0.9f;
        private const float CrateRadius = 0.8f;
        private const float CrateSize = 1f;
        private const float CrateLifetimeSeconds = 6f;

        // Frost Lanes (4-P1 A): the next spiral volley leaves chill lanes for 5 s.
        private const float LaneLength = 9f;
        private const float LaneWidth = 0.9f;
        private const float LaneLifetimeSeconds = 5f;
        private const float LaneArmedSeconds = 4f;

        // Flash Freeze (4-P2 B): frost in 2 s, three heated vents are safe, then a lance volley.
        private const float FreezeWindupSeconds = 2f;
        private const float FreezeHoldSeconds = 1.5f;
        private const int VentCount = 3;
        private const float VentRadius = 1.5f;
        private const int FreezeLanceShots = 4;

        // Core Siphon (5-P1 A): a tether drains the Core and heals the boss 1 % per second for 6 s;
        // standing in it, or bursting the boss for 15 %, breaks it.
        private const float SiphonWindupSeconds = 1f;
        private const float SiphonHoldSeconds = 6f;
        private const float SiphonTickSeconds = 0.5f;
        private const float SiphonHealPerSecond = 0.01f;
        private const float SiphonBreakDamageShare = 0.15f;
        private const float SiphonBreakDistance = 0.55f;

        private static readonly BossSignatureKind[] EchoOrder =
        {
            BossSignatureKind.HammerAndSparks,
            BossSignatureKind.ContainmentBeam,
            BossSignatureKind.JunkRain,
            BossSignatureKind.FlashFreeze
        };

        // The Boss_Stage1-4 colours: each echo wears the colour of the boss it comes from.
        private static readonly Color[] EchoTints =
        {
            new Color(1f, 0.55f, 0.5f, 1f),
            new Color(0.75f, 0.6f, 1f, 1f),
            new Color(1f, 0.7f, 0.45f, 1f),
            new Color(0.65f, 0.88f, 1f, 1f)
        };

        private static readonly Color StaggerTint = new Color(1f, 0.78f, 0.45f, 1f);
        private static readonly Color CrateFallbackColor = new Color(0.55f, 0.38f, 0.22f, 1f);
        private static readonly Collider2D[] OverlapBuffer = new Collider2D[24];
        private static readonly ContactFilter2D AnyCollider = ContactFilter2D.noFilter;

        private BossRuntimeController _boss;
        private Rigidbody2D _body;
        private CombatHitReceiver _receiver;
        private Transform _player;
        private Transform _core;
        private PlayerCombatController _playerCombat;
        private CombatHitReceiver _coreReceiver;
        private CombatProjectile _projectilePrototype;
        private Transform _projectileParent;
        private ProjectilePool _projectilePool;
        private EnemyPool _enemyPool;
        private StageArenaArtPresenter _arena;
        private Transform _marksParent;
        private Sprite _crateSprite;

        private BossPhaseData _phase;
        private BossAttackPatternData _pattern;
        private Coroutine _running;
        private float _cooldown = FirstSignatureDelaySeconds;
        private float _pace = 1f;
        private int _echoIndex;
        private bool _laneArmed;

        private readonly List<GameObject> _marks = new List<GameObject>();
        private readonly List<TowerRuntimeController> _offlineTowers = new List<TowerRuntimeController>();

#if UNITY_EDITOR
        // Autopilot `boss`: which attack is playing and since when, so each one gets photographed.
        public static string DebugCurrentSignature = string.Empty;
        public static float DebugSignatureStartedAt;
#endif

        // Read by BossRuntimeController every physics step.
        public bool ControlsMovement { get; private set; }

        public bool SuppressesBaseAttack { get; private set; }

        public InteractPriority InteractPriority => InteractPriority.TowerRestart;

        public bool CanHandleInteract => FindRestartableTower() != null;

        public void Initialize(BossRuntimeController boss, Transform player, Transform core, CombatProjectile projectilePrototype, Transform projectileParent, EnemyPool enemyPool)
        {
            Stop();
            _boss = boss;
            _body = GetComponent<Rigidbody2D>();
            _receiver = GetComponent<CombatHitReceiver>();
            _player = player;
            _core = core;
            _playerCombat = player != null ? player.GetComponentInParent<PlayerCombatController>() : null;
            _coreReceiver = core != null ? core.GetComponentInParent<CombatHitReceiver>() : null;
            _projectilePrototype = projectilePrototype;
            _projectileParent = projectileParent;
            _projectilePool = projectileParent != null ? new ProjectilePool(projectileParent) : null;
            _enemyPool = enemyPool;
            _arena = FindAnyObjectByType<StageArenaArtPresenter>();
            _marksParent = transform.parent;
            _cooldown = FirstSignatureDelaySeconds;
            _echoIndex = 0;
            InteractRouter.Register(this);
        }

        private void OnEnable()
        {
            if (_boss != null)
            {
                InteractRouter.Register(this);
            }
        }

        private void OnDisable()
        {
            InteractRouter.Unregister(this);
            Stop();
        }

        // Called by BossRuntimeController each physics step once the boss is engaged.
        public void Tick(BossPhaseData phase, BossAttackPatternData pattern, float deltaTime)
        {
            _phase = phase;
            _pattern = pattern;

            if (_running != null || phase == null || phase.SignatureAttack == BossSignatureKind.None)
            {
                return;
            }

            _cooldown -= deltaTime;

            if (_cooldown <= 0f)
            {
                _running = StartCoroutine(Run(phase));
            }
        }

        // Frost Lanes: every shot of the armed volley leaves a lane behind it.
        public void OnBaseShot(Vector2 origin, Vector2 direction)
        {
            if (_laneArmed && isActiveAndEnabled && direction.sqrMagnitude > 1e-6f)
            {
                StartCoroutine(ChillLane(origin, direction.normalized, LaneLifetimeSeconds * _pace));
            }
        }

        public void OnBaseBurstEnd()
        {
            _laneArmed = false;
        }

        public void HandleInteract()
        {
            var tower = FindRestartableTower();

            if (tower != null)
            {
                RestartTower(tower);
            }
        }

        // The host's player beside it, or online a friend beside its copy (TowerService.Online).
        public void RestartTower(TowerRuntimeController tower)
        {
            tower.Restart();
            _offlineTowers.Remove(tower);
            CombatVfxSpawner.SpawnTowerActivationPulse(tower.transform.position);
        }

        private IEnumerator Run(BossPhaseData phase)
        {
            var kind = phase.SignatureAttack;
            _pace = 1f;

            if (kind == BossSignatureKind.Echoes)
            {
                var index = _echoIndex % EchoOrder.Length;
                _echoIndex++;
                kind = EchoOrder[index];
                _pace = EchoPace;
                var label = LocalizationService.Resolve("Echo · ", "Echo · ") + DisplayName(kind);

                if (_boss != null)
                {
                    _boss.SetAttackLabel(label);
                    _boss.SetTintOverride(EchoTints[index]);
                }

                BossEvents.RaiseBossAttackNamed(label);
            }

#if UNITY_EDITOR
            Debug.Log("[Boss] signature " + kind + (_pace < 1f ? " (echo)" : string.Empty)
                + " hp=" + (_receiver != null ? _receiver.CurrentHealthNormalized.ToString("0.00") : "?"));
            DebugCurrentSignature = kind.ToString();
            DebugSignatureStartedAt = Time.time;
#endif

            ChooseTarget();
            yield return Play(kind);

#if UNITY_EDITOR
            DebugCurrentSignature = string.Empty;
#endif
            ControlsMovement = false;
            SuppressesBaseAttack = false;
            _pace = 1f;

            if (_boss != null)
            {
                _boss.SetTintOverride(null);
            }

            // "every 6-9 s": the phase's cooldown, give or take 15 %.
            _cooldown = phase.SignatureCooldownSeconds * Random.Range(0.85f, 1.15f) * Heartforge.Gameplay.Waves.HeatRules.BossSignatureCooldownMultiplier;
            _running = null;
        }

        private IEnumerator Play(BossSignatureKind kind)
        {
            switch (kind)
            {
                case BossSignatureKind.ForgeCharge:
                    return ForgeCharge();
                case BossSignatureKind.HammerAndSparks:
                    return HammerAndSparks();
                case BossSignatureKind.ContainmentBeam:
                    return ContainmentBeam();
                case BossSignatureKind.TowerSurge:
                    return TowerSurge();
                case BossSignatureKind.ScrapGolems:
                    return ScrapGolems();
                case BossSignatureKind.JunkRain:
                    return JunkRain();
                case BossSignatureKind.FrostLanes:
                    return FrostLanes();
                case BossSignatureKind.FlashFreeze:
                    return FlashFreeze();
                case BossSignatureKind.CoreSiphon:
                    return CoreSiphon();
                default:
                    return Nothing();
            }
        }

        private static IEnumerator Nothing()
        {
            yield break;
        }

        // ---- 1-P1 B · Forge Charge -------------------------------------------------------------

        private IEnumerator ForgeCharge()
        {
            if (_body == null || _player == null)
            {
                yield break;
            }

            SuppressesBaseAttack = true;
            ControlsMovement = true;
            _body.linearVelocity = Vector2.zero;

            var origin = _body.position;
            var direction = (Vector2)Target.position - origin;
            direction = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector2.down;

            // The lane ends where the charge will: the first wall, blocker, tower or the arena edge.
            var length = ResolveChargeLength(origin, direction, out var endsAtWall);
            var lane = Track(BossArenaMarks.Lane(_marksParent, origin, direction, length, ChargeLaneWidth, BossArenaMarks.DangerColor, BossArenaMarks.TelegraphOrder));
            yield return Windup(ChargeWindupSeconds, lane, 0.1f, 0.45f);
            Drop(lane);

            var side = new Vector2(-direction.y, direction.x);
            var travelled = 0f;
            var emberTimer = 0f;
            var struckPlayer = false;
            var stalledSteps = 0;

            while (travelled < length && _receiver != null && _receiver.IsAlive)
            {
                var before = _body.position;
                _body.linearVelocity = direction * ChargeSpeed;
                yield return new WaitForFixedUpdate();

                var moved = Vector2.Distance(before, _body.position);
                travelled += moved;

                // Something the cast did not see (a crate, a moving body) stopped it: that is a wall too.
                stalledSteps = moved < ChargeSpeed * Time.fixedDeltaTime * 0.3f ? stalledSteps + 1 : 0;

                if (stalledSteps >= 2)
                {
                    endsAtWall = true;
                    break;
                }

                emberTimer -= Time.fixedDeltaTime;

                if (emberTimer <= 0f)
                {
                    emberTimer = ChargeEmberInterval;
                    Shoot(_body.position, side, BaseDamage * 0.5f);
                    Shoot(_body.position, -side, BaseDamage * 0.5f);
                }

                if (!struckPlayer)
                {
                    struckPlayer = HitPlayerWithin(_body.position, ChargeLaneWidth * 0.5f, BaseDamage * 1.5f);
                }
            }

            _body.linearVelocity = Vector2.zero;

            if (endsAtWall && _receiver != null && _receiver.IsAlive)
            {
                yield return Stagger();
            }
        }

        private IEnumerator Stagger()
        {
            _receiver.SetDamageTakenMultiplier(StaggerDamageTakenMultiplier);
            CombatVfxSpawner.SpawnSplashBurst(_body.position, 1.2f);
#if UNITY_EDITOR
            var staggerStart = _receiver.CurrentHealthNormalized;
            Debug.Log("[Boss] ForgeCharge hit a wall: staggered at hp " + staggerStart.ToString("0.00"));
#endif
            var ring = Track(BossArenaMarks.Outline(_marksParent, _body.position, 1.4f, BossArenaMarks.HeatColor, true));

            if (_boss != null)
            {
                _boss.SetTintOverride(StaggerTint);
            }

            for (var elapsed = 0f; elapsed < StaggerSeconds; elapsed += Time.deltaTime)
            {
                _body.linearVelocity = Vector2.zero;
                yield return null;
            }

            _receiver.SetDamageTakenMultiplier(1f);
            Drop(ring);
#if UNITY_EDITOR
            Debug.Log("[Boss] ForgeCharge stagger over: hp " + staggerStart.ToString("0.00") + " -> " + _receiver.CurrentHealthNormalized.ToString("0.00"));
#endif

            if (_boss != null)
            {
                _boss.SetTintOverride(null);
            }
        }

        private float ResolveChargeLength(Vector2 origin, Vector2 direction, out bool endsAtWall)
        {
            var length = ChargeMaxLength;
            endsAtWall = false;
            var hits = Physics2D.CircleCastAll(origin, ChargeProbeRadius, direction, ChargeMaxLength);

            for (var index = 0; index < hits.Length; index++)
            {
                var hit = hits[index];

                if (hit.collider != null && !hit.collider.isTrigger && IsObstacle(hit.collider) && hit.distance < length)
                {
                    length = hit.distance;
                    endsAtWall = true;
                }
            }

            var edge = DistanceToArenaEdge(origin, direction);

            if (edge < length)
            {
                length = edge;
                endsAtWall = true;
            }

            return Mathf.Max(0.5f, length);
        }

        // ---- 1-P2 B · Hammer and Sparks --------------------------------------------------------

        private IEnumerator HammerAndSparks()
        {
            if (_player == null)
            {
                yield break;
            }

            var centre = (Vector2)Target.position;
            var fill = Track(BossArenaMarks.Disc(_marksParent, centre, SlamRadius, WithAlpha(BossArenaMarks.DangerColor, 0.1f)));
            var rim = Track(BossArenaMarks.Outline(_marksParent, centre, SlamRadius, BossArenaMarks.DangerColor, true));
            yield return Windup(SlamWindupSeconds, fill, 0.1f, 0.45f);
            Drop(fill);
            Drop(rim);

            CombatVfxSpawner.SpawnSplashBurst(centre, SlamRadius);
            HitPlayerWithin(centre, SlamRadius, BaseDamage * 2f);

            // The one gap always faces the Core, so the way out leads home.
            var gap = _core != null ? BossSignatureMath.AngleOf((Vector2)_core.position - centre) : Random.Range(0f, 360f);
            var bearings = BossSignatureMath.RingWithGap(SparkCount, gap, SparkGapDegrees);

            for (var index = 0; index < bearings.Count; index++)
            {
                Shoot(centre, BossSignatureMath.DirectionOf(bearings[index]), BaseDamage * 0.8f);
            }
        }

        // ---- 2-P1 A · Containment Beam ---------------------------------------------------------

        private IEnumerator ContainmentBeam()
        {
            SuppressesBaseAttack = true;
            ControlsMovement = true;
            HoldStill();

            var origin = (Vector2)transform.position;
            var toPlayer = _player != null ? (Vector2)Target.position - origin : Vector2.down;

            // Starts away from the player: the counter is to circle with the beam, behind it.
            var angle = BossSignatureMath.AngleOf(toPlayer) + BeamStartOffsetDegrees;
            var line = Track(BossArenaMarks.Lane(_marksParent, origin, BossSignatureMath.DirectionOf(angle), LaneLength, 0.12f, BossArenaMarks.ReactorColor, BossArenaMarks.TelegraphOrder));
            var arc = Track(BossArenaMarks.Arc(_marksParent, origin, BeamArcRadius, 90f, WithAlpha(BossArenaMarks.ReactorColor, 0.7f)));
            arc.rotation = Quaternion.Euler(0f, 0f, angle);
            yield return Windup(BeamWindupSeconds, line, 0.2f, 0.9f);

            var sweep = BeamSweepSeconds * _pace;
            var degreesPerSecond = 360f / sweep;
            var shotTimer = 0f;
            var tickTimer = BeamTickSeconds;
            var tickFromAngle = angle;

            void HitSweptPlayers()
            {
                var from = tickFromAngle;
                var to = angle;
                var at = origin;
                tickFromAngle = angle;
                HitPlayersWhere(point => BossSignatureMath.IsInBeamSweep(point, at, from, to, LaneLength, BeamHitWidth), at,
                    BaseDamage * BeamBoltShare * BeamTickSeconds / BeamShotInterval);
            }

            for (var elapsed = 0f; elapsed < sweep && _receiver != null && _receiver.IsAlive; elapsed += Time.deltaTime)
            {
                HoldStill();
                angle += degreesPerSecond * Time.deltaTime;
                origin = transform.position;
                var direction = BossSignatureMath.DirectionOf(angle);
                BossArenaMarks.PlaceLane(line, origin, direction, LaneLength, 0.12f);
                arc.position = origin;
                arc.rotation = Quaternion.Euler(0f, 0f, angle);
                shotTimer -= Time.deltaTime;
                tickTimer -= Time.deltaTime;

                while (shotTimer <= 0f)
                {
                    shotTimer += BeamShotInterval;
                    Shoot(origin, direction, BaseDamage * BeamBoltShare, true);
                }

                if (tickTimer <= 0f)
                {
                    tickTimer += BeamTickSeconds;
                    HitSweptPlayers();
                }

                yield return null;
            }

            if (_receiver != null && _receiver.IsAlive)
            {
                HitSweptPlayers();
            }

            Drop(line);
            Drop(arc);
        }

        // ---- 2-P2 B · Tower Surge --------------------------------------------------------------

        private IEnumerator TowerSurge()
        {
            // R1 (0.4.3): the ring stays where it was drawn; following the boss, it kept up with whoever ran from it.
            var centre = (Vector2)transform.position;
            var rim = Track(BossArenaMarks.Outline(_marksParent, centre, SurgeRadius, BossArenaMarks.ReactorColor, true));
            yield return Wait(SurgeWindupSeconds);
            Drop(rim);
            var hit = HitPlayerWithin(centre, SurgeRadius, BaseDamage * SurgeDamageShare);
#if UNITY_EDITOR
            BossRuntimeController.DebugLogRing("TowerSurge", SurgeWindupSeconds * _pace, ((Vector2)transform.position - centre).magnitude, SurgeRadius, _player, hit);
#endif
            var struck = 0;
            var towers = FindObjectsByType<TowerRuntimeController>(FindObjectsSortMode.None);

            for (var index = 0; index < towers.Length; index++)
            {
                var tower = towers[index];

                if (tower == null || !tower.isActiveAndEnabled || Vector2.Distance(tower.transform.position, centre) > SurgeRadius)
                {
                    continue;
                }

                tower.TakeOffline(SurgeOfflineSeconds * _pace, true);
                CombatVfxSpawner.SpawnTowerActivationPulse(tower.transform.position);
                struck++;

                if (!_offlineTowers.Contains(tower))
                {
                    _offlineTowers.Add(tower);
                }
            }

#if UNITY_EDITOR
            Debug.Log("[Boss] TowerSurge took " + struck + " of " + towers.Length + " towers offline");
#endif
            if (struck > 0)
            {
                NotificationPresenter.Show(LocalizationService.Resolve(
                    "Towers overloaded - stand at one and press Interact",
                    "Türme überlastet - an einen herantreten und Interagieren drücken"));
            }

            // Two rings while the towers are down, the second turned half a step.
            for (var ring = 0; ring < 2; ring++)
            {
                var origin = (Vector2)transform.position;

                for (var index = 0; index < SurgeRingShots; index++)
                {
                    Shoot(origin, BossSignatureMath.DirectionOf(360f / SurgeRingShots * (index + ring * 0.5f)), BaseDamage, true);
                }

                yield return Wait(0.5f);
            }
        }

        private TowerRuntimeController FindRestartableTower()
        {
            if (_player == null)
            {
                return null;
            }

            TowerRuntimeController best = null;
            var bestDistance = TowerRestartReach;

            for (var index = _offlineTowers.Count - 1; index >= 0; index--)
            {
                var tower = _offlineTowers[index];

                if (tower == null || !tower.IsRestartable)
                {
                    _offlineTowers.RemoveAt(index);
                    continue;
                }

                var distance = Vector2.Distance(tower.transform.position, _player.position);

                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = tower;
                }
            }

            return best;
        }

        // ---- 3-P1 B · Scrap Golems -------------------------------------------------------------

        private IEnumerator ScrapGolems()
        {
            var group = _phase != null ? _phase.SignatureSpawnGroup : null;

            if (group == null || group.EnemyData == null || _enemyPool == null)
            {
                yield break;
            }

            // Two spots between the boss and the Core, one either side of the line.
            var from = (Vector2)transform.position;
            var to = _core != null ? (Vector2)_core.position : ArenaCentre;
            var along = to - from;
            var middle = from + along * 0.45f;
            var side = along.sqrMagnitude > 1e-4f ? new Vector2(-along.y, along.x).normalized : Vector2.right;
            var spots = new List<Vector2>();
            spots.Add(FindFreeSpot(middle + side * GolemSideOffset, 1.2f, GolemLandingRadius, spots, 2f));
            spots.Add(FindFreeSpot(middle - side * GolemSideOffset, 1.2f, GolemLandingRadius, spots, 2f));

            var fills = new List<SpriteRenderer>();
            var rims = new List<Transform>();

            for (var index = 0; index < spots.Count; index++)
            {
                fills.Add(Track(BossArenaMarks.Disc(_marksParent, spots[index], GolemLandingRadius, WithAlpha(BossArenaMarks.HeatColor, 0.1f))));
                rims.Add(Track(BossArenaMarks.Outline(_marksParent, spots[index], GolemLandingRadius, BossArenaMarks.HeatColor, true)));
            }

            yield return Windup(GolemWindupSeconds, fills, 0.1f, 0.45f);

            for (var index = 0; index < spots.Count; index++)
            {
                Drop(fills[index]);
                Drop(rims[index]);
                CombatVfxSpawner.SpawnSplashBurst(spots[index], GolemLandingRadius);
                HitPlayerWithin(spots[index], GolemLandingRadius, BaseDamage * 1.5f);

                var enemy = _enemyPool.Get();
                enemy.transform.position = spots[index];
                enemy.Initialize(group.EnemyData, group.EliteModifierData, _player, _core, _projectilePrototype, _projectileParent);
            }
        }

        // ---- 3-P2 A · Junk Rain ----------------------------------------------------------------

        private IEnumerator JunkRain()
        {
            var taken = new List<Vector2>();
            var half = ArenaHalfExtents;

            for (var index = 0; index < CrateCount; index++)
            {
                var wanted = ArenaCentre + new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));
#if UNITY_EDITOR
                // Autopilot `tough`: the first crate falls where the target stands, so its landing hit is seen.
                if (index == 0 && Target != null && UnityEditor.SessionState.GetBool(BossRuntimeController.DebugToughSessionKey, false))
                {
                    wanted = Target.position;
                }
#endif
                var spot = FindFreeSpot(wanted, 1.5f, CrateRadius, taken, 1.6f);
                taken.Add(spot);
                StartCoroutine(DropCrate(spot, CrateWindupSeconds * _pace, CrateLifetimeSeconds * _pace));
                yield return Wait(CrateStaggerSeconds);
            }

            yield return Wait(CrateWindupSeconds);
        }

        private IEnumerator DropCrate(Vector2 spot, float windup, float lifetime)
        {
            var fill = Track(BossArenaMarks.Disc(_marksParent, spot, CrateRadius, WithAlpha(BossArenaMarks.HeatColor, 0.1f)));
            var rim = Track(BossArenaMarks.Outline(_marksParent, spot, CrateRadius, BossArenaMarks.HeatColor, true));

            for (var elapsed = 0f; elapsed < windup; elapsed += Time.deltaTime)
            {
                BossArenaMarks.SetAlpha(fill, Mathf.Lerp(0.1f, 0.5f, elapsed / windup));
                yield return null;
            }

            Drop(fill);
            Drop(rim);
            CombatVfxSpawner.SpawnSplashBurst(spot, CrateRadius);
            HitPlayerWithin(spot, CrateRadius, BaseDamage * 1.2f, nameof(BossSignatureKind.JunkRain));

            // Fired from outside the crate's box: a shot that starts inside a solid collider is
            // released on its first physics step.
            for (var index = 0; index < 4; index++)
            {
                var direction = BossSignatureMath.DirectionOf(45f + 90f * index);
                Shoot(spot + direction * (CrateRadius + 0.2f), direction, BaseDamage * 0.6f);
            }

            var crate = Track(CreateCrate(spot));

            for (var elapsed = 0f; elapsed < lifetime; elapsed += Time.deltaTime)
            {
                yield return null;
            }

            Drop(crate);
        }

        // A solid prop for 6 s: it blocks movement and projectiles like the maze blockers do.
        private SpriteRenderer CreateCrate(Vector2 spot)
        {
            var renderer = new GameObject("BossJunkCrate").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(_marksParent, false);
            renderer.transform.position = spot;
            renderer.sortingOrder = -6;

            var sprite = ResolveCrateSprite();
            var scale = 1f;

            if (sprite != null)
            {
                renderer.sprite = sprite;
                var longer = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
                scale = longer > Mathf.Epsilon ? (CrateSize * 1.15f) / longer : 1f;
            }
            else
            {
                renderer.sprite = BossArenaMarks.ResolveUnit();
                renderer.color = CrateFallbackColor;
                scale = CrateSize;
            }

            renderer.transform.localScale = Vector3.one * scale;
            var box = renderer.gameObject.AddComponent<BoxCollider2D>();
            box.size = Vector2.one * (CrateSize / Mathf.Max(0.01f, scale));
            return renderer;
        }

        // The stage's own maze prop, so a crate looks like part of the Salvage Fields.
        private Sprite ResolveCrateSprite()
        {
            if (_crateSprite != null)
            {
                return _crateSprite;
            }

            var root = GameObject.Find("MazeBlockersRoot");
            var prop = root != null ? root.GetComponentInChildren<SpriteRenderer>() : null;
            _crateSprite = prop != null ? prop.sprite : null;
            return _crateSprite;
        }

        // ---- 4-P1 A · Frost Lanes --------------------------------------------------------------

        private IEnumerator FrostLanes()
        {
            // The lanes come from the next base volley (OnBaseShot); out of range there is none.
            _laneArmed = true;

            for (var elapsed = 0f; elapsed < LaneArmedSeconds && _laneArmed; elapsed += Time.deltaTime)
            {
                yield return null;
            }

            var laid = !_laneArmed;
            _laneArmed = false;

            // The attack lasts while its lanes are fresh, so the next one does not start on top of them.
            if (laid)
            {
                yield return Wait(1.5f);
            }
        }

        private IEnumerator ChillLane(Vector2 origin, Vector2 direction, float lifetime)
        {
            var lane = Track(BossArenaMarks.Lane(_marksParent, origin, direction, LaneLength, LaneWidth, WithAlpha(BossArenaMarks.FrostColor, 0f)));
            var refresh = 0f;

            for (var elapsed = 0f; elapsed < lifetime; elapsed += Time.deltaTime)
            {
                // A white trail first, then the lane; it fades in over 0.4 s and out over the last 0.6 s.
                var alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.4f), Mathf.Clamp01((lifetime - elapsed) / 0.6f)) * 0.4f;
                BossArenaMarks.SetAlpha(lane, alpha);
                refresh -= Time.deltaTime;

                if (refresh <= 0f)
                {
                    refresh = StatusRefreshSeconds;
                    SlowPlayersWhere(point => BossSignatureMath.IsInLane(point, origin, direction, LaneLength, LaneWidth), "FrostLanes");
                }

                yield return null;
            }

            Drop(lane);
        }

        // ---- 4-P2 B · Flash Freeze -------------------------------------------------------------

        // Owner 2026-12-05: the Warden calls the phase's signature group beside it as the veil starts,
        // clear of the vents - its own adds, so the freeze has something to catch (no Stage 4 phase has
        // helpers, and phase adds died long before the first cast).
        private void SummonFrostAdds(List<Vector2> vents)
        {
            var group = _phase != null ? _phase.SignatureSpawnGroup : null;

            if (group == null || group.EnemyData == null || _enemyPool == null)
            {
                return;
            }

            var taken = new List<Vector2>(vents);

            for (var index = 0; index < group.Count; index++)
            {
                var wanted = (Vector2)transform.position + BossSignatureMath.DirectionOf(index * 360f / group.Count) * 2f;
                var spot = FindFreeSpot(wanted, 1.5f, 0.5f, taken, VentRadius + 0.6f);
                taken.Add(spot);
                var enemy = _enemyPool.Get();
                enemy.transform.position = spot;
                enemy.Initialize(group.EnemyData, group.EliteModifierData, _player, _core, _projectilePrototype, _projectileParent);
            }
        }

        private IEnumerator FlashFreeze()
        {
            var half = ArenaHalfExtents;
            var vents = new List<Vector2>();

            for (var index = 0; index < VentCount; index++)
            {
                var wanted = ArenaCentre + new Vector2(Random.Range(-half.x, half.x) * 0.75f, Random.Range(-half.y, half.y) * 0.75f);
                vents.Add(FindFreeSpot(wanted, 2f, VentRadius * 0.6f, vents, 4.5f));
            }

            var frost = Track(BossArenaMarks.Lane(_marksParent, ArenaCentre - new Vector2(half.x + ArenaMargin, 0f), Vector2.right,
                (half.x + ArenaMargin) * 2f, (half.y + ArenaMargin) * 2f, WithAlpha(BossArenaMarks.FrostColor, 0f)));
            var fills = new List<SpriteRenderer>();
            var rims = new List<Transform>();

            for (var index = 0; index < vents.Count; index++)
            {
                fills.Add(Track(BossArenaMarks.Disc(_marksParent, vents[index], VentRadius, WithAlpha(BossArenaMarks.HeatColor, 0.3f))));
                rims.Add(Track(BossArenaMarks.Outline(_marksParent, vents[index], VentRadius, BossArenaMarks.HeatColor, false)));
            }

            SummonFrostAdds(vents);
            var windup = FreezeWindupSeconds * _pace;

            for (var elapsed = 0f; elapsed < windup; elapsed += Time.deltaTime)
            {
                BossArenaMarks.SetAlpha(frost, Mathf.Lerp(0f, 0.32f, elapsed / windup));
                yield return null;
            }

            // Everything outside a vent freezes - every player and the Warden's own adds alike.
            SlowPlayersWhere(point => !IsInsideAny(vents, point, VentRadius), "FlashFreeze");
#if UNITY_EDITOR
            if (_player != null && IsInsideAny(vents, _player.position, VentRadius))
            {
                Debug.Log("[Boss] FlashFreeze: the player was inside a vent");
            }

            var frozenAdds = 0;
#endif

            var enemies = FindObjectsByType<EnemyRuntimeController>(FindObjectsSortMode.None);

            for (var index = 0; index < enemies.Length; index++)
            {
                var enemy = enemies[index];
                var receiver = enemy != null && enemy.isActiveAndEnabled ? enemy.GetComponent<CombatHitReceiver>() : null;

                if (receiver != null && receiver.IsAlive && !IsInsideAny(vents, enemy.transform.position, VentRadius))
                {
                    receiver.ApplyStatusEffect(StatusEffectType.Freeze);
#if UNITY_EDITOR
                    frozenAdds++;
#endif
                }
            }
#if UNITY_EDITOR
            Debug.Log("[Boss] FlashFreeze froze " + frozenAdds + " of " + enemies.Length + " adds");
#endif

            // Then a lance volley at the frozen player.
            if (_player != null)
            {
                var origin = (Vector2)transform.position;
                var direction = ((Vector2)Target.position - origin).normalized;

                for (var index = 0; index < FreezeLanceShots; index++)
                {
                    Shoot(origin + direction * (0.85f * index), direction, BaseDamage);
                }
            }

            var hold = FreezeHoldSeconds * _pace;

            for (var elapsed = 0f; elapsed < hold; elapsed += Time.deltaTime)
            {
                BossArenaMarks.SetAlpha(frost, Mathf.Lerp(0.32f, 0f, elapsed / hold));
                yield return null;
            }

            Drop(frost);

            for (var index = 0; index < vents.Count; index++)
            {
                Drop(fills[index]);
                Drop(rims[index]);
            }
        }

        // ---- 5-P1 A · Core Siphon --------------------------------------------------------------

        private IEnumerator CoreSiphon()
        {
            if (_core == null || _coreReceiver == null || _receiver == null)
            {
                yield break;
            }

            var castStartHealth = _receiver.CurrentHealthNormalized;
            var line = Track(BossArenaMarks.Lane(_marksParent, transform.position, (Vector2)_core.position - (Vector2)transform.position, 1f, 0.1f, BossArenaMarks.SiphonColor, BossArenaMarks.TelegraphOrder));
            var windup = SiphonWindupSeconds * _pace;

            for (var elapsed = 0f; elapsed < windup; elapsed += Time.deltaTime)
            {
                PlaceTether(line, 0.1f);
                BossArenaMarks.SetAlpha(line, Mathf.Repeat(elapsed * 10f, 1f) < 0.5f ? 0.9f : 0.25f);
                yield return null;
            }

            var startHealth = _receiver.CurrentHealthNormalized;
            var hold = SiphonHoldSeconds * _pace;
            var tick = 0f;
            var broken = false;

            for (var elapsed = 0f; elapsed < hold; elapsed += Time.deltaTime)
            {
                PlaceTether(line, 0.35f);
                BossArenaMarks.SetAlpha(line, 0.6f + 0.2f * Mathf.Sin(elapsed * 8f));

                if (!_receiver.IsAlive || !_coreReceiver.IsAlive)
                {
                    break;
                }

                // Burst the boss for 15 %, or stand on the line and take a chip of damage.
                if (startHealth - _receiver.CurrentHealthNormalized >= SiphonBreakDamageShare)
                {
                    broken = true;
                    break;
                }

                if (HitPlayersWhere(point => BossSignatureMath.DistanceToSegment(point, transform.position, _core.position) <= SiphonBreakDistance,
                    transform.position, BaseDamage * 0.4f))
                {
                    broken = true;
                    break;
                }

                tick -= Time.deltaTime;

                if (tick <= 0f)
                {
                    tick = SiphonTickSeconds;
                    _receiver.TryRepairFraction(BossSignatureMath.SiphonHeal(castStartHealth, _receiver.CurrentHealthNormalized, SiphonHealPerSecond * SiphonTickSeconds));
                    var toCore = ((Vector2)_core.position - (Vector2)transform.position).normalized;
                    _coreReceiver.ReceiveHit(gameObject, new DamageContext(DamageSourceType.Enemy, DamageKind.Direct, BaseDamage * 0.5f * SiphonTickSeconds, _core.position, toCore, null));
                }

                yield return null;
            }

            if (broken)
            {
                CombatVfxSpawner.SpawnSplashBurst(((Vector2)transform.position + (Vector2)_core.position) * 0.5f, 0.9f);
            }
#if UNITY_EDITOR
            Debug.Log("[Boss] CoreSiphon ended " + (broken ? "broken" : "held") + ": boss hp " + startHealth.ToString("0.00") + " -> "
                + _receiver.CurrentHealthNormalized.ToString("0.00") + ", Core " + _coreReceiver.CurrentHealthNormalized.ToString("0.00"));
#endif

            Drop(line);
        }

        private void PlaceTether(SpriteRenderer line, float width)
        {
            var from = (Vector2)transform.position;
            var to = (Vector2)_core.position;
            BossArenaMarks.PlaceLane(line, from, to - from, Vector2.Distance(from, to), width);
        }

        // ---- shared ----------------------------------------------------------------------------

        private float BaseDamage => (_pattern != null ? _pattern.DamageAmount : 2f) * (_boss != null ? _boss.EnrageDamageMultiplier : 1f);

        private WaitForSeconds Wait(float seconds)
        {
            return new WaitForSeconds(seconds * _pace);
        }

        // Ramps the telegraph's fill over the wind-up, so the moment of the hit reads from the art.
        private IEnumerator Windup(float seconds, SpriteRenderer fill, float fromAlpha, float toAlpha)
        {
            var duration = seconds * _pace;

            for (var elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                BossArenaMarks.SetAlpha(fill, Mathf.Lerp(fromAlpha, toAlpha, elapsed / duration));
                yield return null;
            }
        }

        private IEnumerator Windup(float seconds, List<SpriteRenderer> fills, float fromAlpha, float toAlpha)
        {
            var duration = seconds * _pace;

            for (var elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                for (var index = 0; index < fills.Count; index++)
                {
                    BossArenaMarks.SetAlpha(fills[index], Mathf.Lerp(fromAlpha, toAlpha, elapsed / duration));
                }

                yield return null;
            }
        }

#if UNITY_EDITOR
        private float _lastSlowLog = -10f;
#endif

        private void HoldStill()
        {
            if (_body != null)
            {
                _body.linearVelocity = Vector2.zero;
            }
        }

        // sparePlayers: the attack's shape already hit the players, so its bolts only reach the Core and towers.
        private void Shoot(Vector2 origin, Vector2 direction, float damage, bool sparePlayers = false)
        {
            if (_projectilePool == null || _projectilePrototype == null || _pattern == null || _pattern.ProjectileData == null || direction.sqrMagnitude < 1e-6f)
            {
                return;
            }

            direction.Normalize();
            var projectile = _projectilePool.Get(_projectilePrototype);
            projectile.Launch(gameObject, _pattern.ProjectileData, origin, direction,
                new DamageContext(DamageSourceType.Enemy, DamageKind.Direct, damage, origin, direction, null));
            if (sparePlayers)
            {
                projectile.SparePlayers();
            }
#if UNITY_EDITOR
            projectile.DebugSignature = DebugCurrentSignature;
#endif
        }

        private T Track<T>(T mark) where T : Component
        {
            if (mark != null)
            {
                _marks.Add(mark.gameObject);
            }

            return mark;
        }

        private void Drop(Component mark)
        {
            if (mark == null)
            {
                return;
            }

            _marks.Remove(mark.gameObject);
            BossArenaMarks.Remove(mark);
        }

        // The boss died, was disabled or re-initialised: no mark, offline tower or stagger outlives it.
        private void Stop()
        {
#if UNITY_EDITOR
            DebugCurrentSignature = string.Empty;
#endif
            StopAllCoroutines();
            _running = null;
            _laneArmed = false;
            ControlsMovement = false;
            SuppressesBaseAttack = false;
            _pace = 1f;

            for (var index = 0; index < _marks.Count; index++)
            {
                BossArenaMarks.Remove(_marks[index]);
            }

            _marks.Clear();

            for (var index = 0; index < _offlineTowers.Count; index++)
            {
                if (_offlineTowers[index] != null)
                {
                    _offlineTowers[index].Restart();
                }
            }

            _offlineTowers.Clear();

            if (_receiver != null)
            {
                _receiver.SetDamageTakenMultiplier(1f);
            }

            if (_boss != null)
            {
                _boss.SetTintOverride(null);
            }
        }

        private Vector2 ArenaCentre => _arena != null ? (Vector2)_arena.transform.position : Vector2.zero;

        private Vector2 ArenaHalfExtents => _arena != null && _arena.ArenaSize.x > 0f && _arena.ArenaSize.y > 0f
            ? _arena.ArenaSize * 0.5f - Vector2.one * ArenaMargin
            : new Vector2(8f, 4.5f);

        private Vector2 ClampToArena(Vector2 point)
        {
            var centre = ArenaCentre;
            var half = ArenaHalfExtents;
            return new Vector2(Mathf.Clamp(point.x, centre.x - half.x, centre.x + half.x), Mathf.Clamp(point.y, centre.y - half.y, centre.y + half.y));
        }

        // How far a ray from origin travels before it leaves the arena.
        private float DistanceToArenaEdge(Vector2 origin, Vector2 direction)
        {
            var centre = ArenaCentre;
            var half = ArenaHalfExtents;
            var distance = float.MaxValue;

            if (direction.x > 1e-4f)
            {
                distance = Mathf.Min(distance, (centre.x + half.x - origin.x) / direction.x);
            }
            else if (direction.x < -1e-4f)
            {
                distance = Mathf.Min(distance, (centre.x - half.x - origin.x) / direction.x);
            }

            if (direction.y > 1e-4f)
            {
                distance = Mathf.Min(distance, (centre.y + half.y - origin.y) / direction.y);
            }
            else if (direction.y < -1e-4f)
            {
                distance = Mathf.Min(distance, (centre.y - half.y - origin.y) / direction.y);
            }

            return Mathf.Max(0f, distance);
        }

        private Vector2 FindFreeSpot(Vector2 wanted, float spread, float clearance, List<Vector2> taken, float separation)
        {
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var jitter = attempt == 0 ? Vector2.zero : Random.insideUnitCircle * spread * (1f + attempt * 0.15f);
                var candidate = ClampToArena(wanted + jitter);

                if (IsOccupied(candidate, clearance) || IsTooClose(candidate, taken, separation)
                    || (_core != null && Vector2.Distance(candidate, _core.position) < 2f))
                {
                    continue;
                }

                return candidate;
            }

            return ClampToArena(wanted);
        }

        private bool IsOccupied(Vector2 point, float radius)
        {
            var count = Physics2D.OverlapCircle(point, radius, AnyCollider, OverlapBuffer);

            for (var index = 0; index < count; index++)
            {
                var collider = OverlapBuffer[index];

                if (collider != null && !collider.isTrigger && IsObstacle(collider))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsTooClose(Vector2 point, List<Vector2> taken, float separation)
        {
            for (var index = 0; index < taken.Count; index++)
            {
                if (Vector2.Distance(point, taken[index]) < separation)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsInsideAny(List<Vector2> centres, Vector2 point, float radius)
        {
            for (var index = 0; index < centres.Count; index++)
            {
                if (Vector2.Distance(point, centres[index]) <= radius)
                {
                    return true;
                }
            }

            return false;
        }

        // Walls, blockers, crates, towers and the Core - anything solid that is not a fighter.
        private bool IsObstacle(Collider2D collider)
        {
            var owner = collider.attachedRigidbody != null ? collider.attachedRigidbody.gameObject : collider.gameObject;

            return owner != gameObject
                && owner.GetComponent<PlayerCombatController>() == null
                && owner.GetComponent<EnemyRuntimeController>() == null
                && owner.GetComponent<BossRuntimeController>() == null;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        private static string DisplayName(BossSignatureKind kind)
        {
            switch (kind)
            {
                case BossSignatureKind.HammerAndSparks:
                    return LocalizationService.Resolve("Hammer and Sparks", "Hammer und Funken");
                case BossSignatureKind.ContainmentBeam:
                    return LocalizationService.Resolve("Containment Beam", "Eindämmungsstrahl");
                case BossSignatureKind.JunkRain:
                    return LocalizationService.Resolve("Junk Rain", "Schrottregen");
                case BossSignatureKind.FlashFreeze:
                    return LocalizationService.Resolve("Flash Freeze", "Schockfrost");
                default:
                    return kind.ToString();
            }
        }
    }
}
