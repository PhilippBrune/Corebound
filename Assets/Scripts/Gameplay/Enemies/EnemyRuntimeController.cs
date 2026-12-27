using System.Collections.Generic;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Waves;
using UnityEngine;

namespace Heartforge.Gameplay.Enemies
{
    public sealed class EnemyRuntimeController : MonoBehaviour
    {
        private const string ChaserSpritePath = "Assets/Art/Characters/Enemies/enemy_chaser_topdown.png";
        private const string RangedSpritePath = "Assets/Art/Characters/Enemies/enemy_ranged_pressure_topdown.png";
        private const string BruiserSpritePath = "Assets/Art/Characters/Enemies/enemy_bruiser_topdown.png";

        // Unused-assets review (2026-09-16/17): these per-stage variants existed on disk but were
        // never referenced by any code path - every stage rendered Stage 1's enemy art. Resolved
        // against the active stage's StageThemeData.ThemeId (same "WaveManager first, live lookup"
        // pattern already used by StageArenaArtPresenter.ResolveStageThemeData()), cached once in
        // Initialize() rather than re-resolved per call - ResolveSprite() is on the hot path via
        // ResolveAliveColor(), which runs every frame during a Bruiser's charge windup.
        private const string ChaserStage2SpritePath = "Assets/Art/Characters/Enemies/enemy_chaser_stage2_topdown.png";
        private const string ChaserStage3SpritePath = "Assets/Art/Characters/Enemies/enemy_chaser_stage3_topdown.png";
        private const string ChaserStage4SpritePath = "Assets/Art/Characters/Enemies/enemy_chaser_stage4_topdown.png";
        private const string ChaserStage5SpritePath = "Assets/Art/Characters/Enemies/enemy_chaser_stage5_topdown.png";
        private const string RangedStage2SpritePath = "Assets/Art/Characters/Enemies/enemy_ranged_pressure_stage2_topdown.png";
        private const string RangedStage3SpritePath = "Assets/Art/Characters/Enemies/enemy_ranged_pressure_stage3_topdown.png";
        private const string RangedStage4SpritePath = "Assets/Art/Characters/Enemies/enemy_ranged_pressure_stage4_topdown.png";
        private const string RangedStage5SpritePath = "Assets/Art/Characters/Enemies/enemy_ranged_pressure_stage5_topdown.png";
        private const string BruiserStage2SpritePath = "Assets/Art/Characters/Enemies/enemy_bruiser_stage2_topdown.png";
        private const string BruiserStage3SpritePath = "Assets/Art/Characters/Enemies/enemy_bruiser_stage3_topdown.png";
        private const string BruiserStage4SpritePath = "Assets/Art/Characters/Enemies/enemy_bruiser_stage4_topdown.png";
        private const string BruiserStage5SpritePath = "Assets/Art/Characters/Enemies/enemy_bruiser_stage5_topdown.png";

        // Assets 75-84: the Zone Denier and Relay Warden art was delivered on 2026-09-21 but never
        // referenced or mirrored, so both roles still rendered a tinted chaser/ranged sheet and
        // 10_OPEN_POINTS called them missing. Same per-stage pattern as the three older roles.
        private const string AreaControlSpritePath = "Assets/Art/Characters/Enemies/enemy_zone_denier_topdown.png";
        private const string AreaControlStage2SpritePath = "Assets/Art/Characters/Enemies/enemy_zone_denier_stage2_topdown.png";
        private const string AreaControlStage3SpritePath = "Assets/Art/Characters/Enemies/enemy_zone_denier_stage3_topdown.png";
        private const string AreaControlStage4SpritePath = "Assets/Art/Characters/Enemies/enemy_zone_denier_stage4_topdown.png";
        private const string AreaControlStage5SpritePath = "Assets/Art/Characters/Enemies/enemy_zone_denier_stage5_topdown.png";
        private const string SupportSpritePath = "Assets/Art/Characters/Enemies/enemy_relay_warden_topdown.png";
        private const string SupportStage2SpritePath = "Assets/Art/Characters/Enemies/enemy_relay_warden_stage2_topdown.png";
        private const string SupportStage3SpritePath = "Assets/Art/Characters/Enemies/enemy_relay_warden_stage3_topdown.png";
        private const string SupportStage4SpritePath = "Assets/Art/Characters/Enemies/enemy_relay_warden_stage4_topdown.png";
        private const string SupportStage5SpritePath = "Assets/Art/Characters/Enemies/enemy_relay_warden_stage5_topdown.png";
        // Assets 150-151 (slice 17 P12): one sprite each for every stage - both appear from Stage 3 on.
        private const string SaboteurSpritePath = "Assets/Art/Characters/Enemies/enemy_saboteur_topdown.png";
        private const string SplitterSpritePath = "Assets/Art/Characters/Enemies/enemy_splitter_topdown.png";
        // The Saboteur's body is a third of its canvas and the long arms make the width, so at the
        // Zone Denier's scale it read small and thin (owner 2026-12-08: draw it larger; 1.4 still did).
        private const float SaboteurDrawScale = 1.6f;
        // Its three-quarter art reaches down-left (225°), not left like the other sheets, so it walked
        // 45° off its arms (p12_s4_saboteur, 2026-12-08).
        private const float SaboteurFacingOffset = -45f;
        // FitTransformToSprite scales the collider with the art. The two keep the hitbox the borrowed
        // 1354 px Chaser/Bruiser sheets gave them (Stage 2-5): only the drawing changed.
        private const float BorrowedSheetHitboxFactor = 911f / 1354f;
        // Asset 152: the shell drawn on each landing circle during the windup (circle = where, shell = when).
        private const string MortarShellSpritePath = "Assets/Art/Combat/Projectiles/enemy_mortar_shell.png";
        // World width of the whole canvas at landing; the finned shell is about half of it, ~40 px at 1080p.
        private const float MortarShellDrawSize = 1f;
        private const float MortarShellStartScale = 1.6f;
        // Playtest request (2026-09-16): use the actual bolt sprite as the telegraph instead of the
        // separate ranged_pressure_telegraph.png art, so the "ghost" that flies toward the target
        // during the windup (see ShowTelegraph()) looks identical to the real shot that follows it,
        // rather than a differently-styled warning icon.
        private const string RangedTelegraphSpritePath = "Assets/Art/Combat/Projectiles/enemy_bolt_projectile.png";
        private const string EliteMarkerSpritePath = "Assets/Art/Combat/VFX/elite_enemy_marker.png";

        private static readonly Color BruiserChargeWarningColor = new Color(1f, 0.92f, 0.35f, 1f);

        private EnemyData _enemyData;
        private EnemyEliteModifierData _eliteModifierData;

        // Elite kills pay Alloy (owner decision 2026-09-22), so WaveManager needs to know.
        public bool IsElite => _eliteModifierData != null;

        // What died, for the enemy-type and elite-affix quests.
        public EnemyData Data => _enemyData;

        public EnemyEliteModifierData EliteModifier => _eliteModifierData;
        private Transform _playerTarget;
        private Transform _coreTarget;
        private CombatProjectile _projectilePrototype;
        private Transform _projectileParent;
        private CombatHitReceiver _hitReceiver;
        private Rigidbody2D _rigidbody2D;
        private SpriteRenderer _spriteRenderer;
        private SpriteRenderer _telegraphRenderer;
        private SpriteRenderer _eliteMarkerRenderer;
        private ProjectilePool _projectilePool;
        private string _activeStageThemeId;

        private bool _hasTakenDamage;

        // A flanker (0.4.4 G2): goes for the nearest player from its gate on, and wears a red tint.
        private bool _huntsPlayers;
        private static readonly Color HunterTint = new Color(1f, 0.38f, 0.45f, 1f);
        private float _contactCooldownTimer;
        private float _attackCooldownTimer;
        private float _telegraphTimer;
        private float _chargeWindupTimer;
        private float _chargeTimer;
        private float _chargeCooldownTimer;
        private Vector2 _chargeDirection;
        private Transform _currentTarget;
        private int _avoidanceSteerSign = 1;
        private float _avoidSide;

        // ENEMY_REWORK_2026-11-24: every enemy one threat, one tell, one counter. The marks are drawn
        // under EnemyMarks.Root (online too) and hit like the boss's marked fields.
        private const float GunnerLineHalfWidth = 0.35f;
        private const float MortarShellRadius = 1.05f;
        private const float MortarPlayerRange = 11f;
        private const float MortarShellSpread = 1.5f;
        private const float MortarFlashSeconds = 0.12f;
        private const float BruiserStunSeconds = 1.5f;
        private const float BruiserStunDamageTaken = 1.5f;
        private const float WardenShieldIntervalSeconds = 5f;
        private const int WardenShieldHits = 3;
        private const int WardenMaxTethers = 8;
        private const float SaboteurReach = 1.4f;
        private const float SaboteurOfflineSeconds = 4f;
        private const float SaboteurCooldownSeconds = 6f;
        private static readonly Color StunColor = new Color(0.6f, 0.72f, 1f, 1f);
        private const float FrostLockSeconds = 1f;
        // After a hold the enemy cannot be held again for this long, so a conduit tower never pins one for good.
        private const float FrostLockImmuneSeconds = 2f;
        private static readonly Color FrostLockColor = new Color(0.55f, 0.9f, 1f, 1f);

        private static readonly List<EnemyRuntimeController> s_alive = new List<EnemyRuntimeController>();

        // Counts lives: the pool reuses a body, and a shield must die with the Warden's life, not its body.
        private int _life;
        private Vector2 _windupAim;
        private float _gunnerLineLength;
        private SpriteRenderer _lineMark;
        private readonly List<SpriteRenderer> _shellMarks = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _shellArt = new List<SpriteRenderer>();
        private readonly List<Vector2> _shellSpots = new List<Vector2>();
        private int _coreShell = -1;
        private float _shellFlashTimer;
        private SpriteRenderer _laneMark;
        private float _stunTimer;
        private float _frostLockReadyAt;
        private EnemyRuntimeController _shieldOwner;
        private int _shieldOwnerLife;
        private Transform _shieldRing;
        private float _shieldTimer;
        private readonly List<SpriteRenderer> _tethers = new List<SpriteRenderer>();
        private TowerRuntimeController _sabotageTarget;
        private float _towerSearchTimer;
        private float _sabotageCooldown;

        public bool IsAlive => _hitReceiver != null && _hitReceiver.IsAlive;

        // Read by the Core-protection layer (CORE_PROTECTION_FEEL_2026-10-07): which enemies are
        // going for the Core (threat lines, A1), since when, and how recently (intercepts, C9 - an
        // enemy the player shoots turns on the player, so "heading for the Core" has to mean
        // "was, a moment ago" by the time it dies).
        public bool IsHeadingForCore => IsAlive && _coreTarget != null && _currentTarget == _coreTarget;

        public Transform CoreTarget => _coreTarget;

        public float CoreApproachStartedAt { get; private set; } = -100f;

        public float LastHeadingForCoreAt { get; private set; } = -100f;

        public int ResourceRewardAmount => _enemyData != null && _enemyData.RewardData != null
            ? Mathf.RoundToInt(_enemyData.RewardData.ResourceRewardAmount * (_eliteModifierData != null ? _eliteModifierData.RewardMultiplier : 1f))
            : 0;

        public bool IsRangedPressureRole => _enemyData != null && _enemyData.BehaviourData != null && _enemyData.BehaviourData.Role == EnemyRoleType.RangedPressure;

        private EnemyRoleType Role => _enemyData != null && _enemyData.BehaviourData != null ? _enemyData.BehaviourData.Role : EnemyRoleType.Chaser;

        public void Initialize(
            EnemyData enemyData,
            EnemyEliteModifierData eliteModifierData,
            Transform playerTarget,
            Transform coreTarget,
            CombatProjectile projectilePrototype,
            Transform projectileParent,
            bool huntsPlayers = false)
        {
            _huntsPlayers = huntsPlayers;
            _enemyData = enemyData;
            _eliteModifierData = eliteModifierData;
            _playerTarget = playerTarget;
            _coreTarget = coreTarget;
            _projectilePrototype = projectilePrototype;
            _projectileParent = projectileParent;
            SetLanePath(null);
            _activeStageThemeId = FindFirstObjectByType<WaveManager>() is WaveManager waveManager
                && waveManager.StageDataAsset != null
                && waveManager.StageDataAsset.ThemeData != null
                    ? waveManager.StageDataAsset.ThemeData.ThemeId
                    : null;
            _hasTakenDamage = false;
            _contactCooldownTimer = 0f;

            // Enemies come from a pool, so the stuck watchdog has to start clean or a reused body
            // inherits the previous life's progress sample and can trip immediately.
            _lastProgressPosition = transform.position;
            _spawnPosition = transform.position;
            _stuckSampleTimer = 0f;
            _stuckSeconds = 0f;
            _stuckBurstTimer = 0f;
            _stuckNudges = 0;
            _progressSeconds = 0f;
            _stuckEpisodeSeconds = 0f;
            _attackCooldownTimer = 0f;
            _telegraphTimer = 0f;
            _chargeTimer = 0f;
            _chargeCooldownTimer = 0f;
            _chargeWindupTimer = 0f;
            _stunTimer = 0f;
            _pushTimer = 0f;
            _pushReadyAt = 0f;
            _frostLockReadyAt = 0f;
            _shieldTimer = WardenShieldIntervalSeconds * 0.5f;
            _sabotageTarget = null;
            _towerSearchTimer = 0f;
            _sabotageCooldown = 0f;
            _life++;
            ClearReworkMarks();
            _currentTarget = null;
            CoreApproachStartedAt = -100f;
            LastHeadingForCoreAt = -100f;
            _avoidanceSteerSign = GetInstanceID() % 2 == 0 ? 1 : -1;
            _avoidSide = 0f;

            EnsureComponents();
            HideTelegraph();
            ApplyEliteMarker();
            _projectilePool = _projectileParent != null ? new ProjectilePool(_projectileParent) : null;

            if (_hitReceiver != null && _enemyData != null)
            {
                _hitReceiver.InitializeRuntime(
                    _enemyData.CombatTargetData,
                    _enemyData.HitReactionData,
                    _enemyData.StatusDefinitions,
                    (_eliteModifierData != null ? _eliteModifierData.HealthMultiplier : 1f) * Heartforge.Gameplay.Waves.EndlessRules.CurrentHealthMultiplier
                        * Heartforge.Gameplay.Waves.HeatRules.EnemyHealthMultiplier * Heartforge.Gameplay.Coop.CoopRules.EnemyHealthMultiplier,
                    true,
                    ResolveAliveColor());

                var hitbox = GetComponent<BoxCollider2D>();

                if (hitbox != null && _enemyData.CombatTargetData != null)
                {
                    hitbox.size = _enemyData.CombatTargetData.Size * 2f * HitboxFactor(_enemyData.EnemyId);
                }

                // CombatHitReceiver.InitializeRuntime() unconditionally sets the Rigidbody2D to
                // Kinematic (correct for the stationary Core and the directly-controlled Player),
                // undoing the Dynamic mode EnsureComponents() just set above. Kinematic bodies are
                // never physically stopped by collisions, so enemies were passing straight through
                // the arena's static boundary walls instead of being blocked by them - re-assert
                // Dynamic here, after InitializeRuntime has had its say.
                if (_rigidbody2D != null)
                {
                    _rigidbody2D.bodyType = RigidbodyType2D.Dynamic;
                }
            }

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = ResolveAliveColor();
            }

            gameObject.name = _eliteModifierData != null
                ? _eliteModifierData.DisplayName + " " + (_enemyData != null ? _enemyData.DisplayName : "Enemy")
                : (_enemyData != null ? _enemyData.DisplayName : "Enemy");

            RefreshSupportAuraRegistration();
            EnemyEvents.RaiseEnemySpawned(new EnemyLifecycleEventArgs(gameObject, _enemyData, _eliteModifierData));
        }

        private void OnEnable()
        {
            CombatEvents.DamageTaken += OnDamageTaken;
            CombatEvents.CombatantDied += OnCombatantDied;
            RefreshSupportAuraRegistration();

            if (!s_alive.Contains(this))
            {
                s_alive.Add(this);
            }
        }

        private void OnDisable()
        {
            CombatEvents.DamageTaken -= OnDamageTaken;
            CombatEvents.CombatantDied -= OnCombatantDied;
            s_alive.Remove(this);
            ClearReworkMarks();

            // Enemies are pooled, so OnDisable is the return-to-pool moment. Unregistering here
            // rather than only on death is what stops a pooled Support enemy from buffing the next
            // wave from inside the pool.
            EnemySupportAuraRegistry.Unregister(transform);
        }

        // A Support enemy only emits while it is alive and enabled; Initialize is what tells it
        // which behaviour asset it is running this time, since the pool reuses instances across
        // enemy types.
        private void RefreshSupportAuraRegistration()
        {
            if (_enemyData == null || _enemyData.BehaviourData == null
                || _enemyData.BehaviourData.Role != EnemyRoleType.Support
                || _enemyData.BehaviourData.SupportAuraRadius <= 0f)
            {
                EnemySupportAuraRegistry.Unregister(transform);
                return;
            }

            EnemySupportAuraRegistry.Register(
                transform,
                _enemyData.BehaviourData.SupportAuraRadius,
                _enemyData.BehaviourData.SupportSpeedMultiplier,
                _enemyData.BehaviourData.SupportDamageMultiplier);
        }

        private void FixedUpdate()
        {
            if (_enemyData == null || _rigidbody2D == null || !IsAlive)
            {
                return;
            }

            _contactCooldownTimer = Mathf.Max(0f, _contactCooldownTimer - Time.fixedDeltaTime);
            _attackCooldownTimer = Mathf.Max(0f, _attackCooldownTimer - Time.fixedDeltaTime);
            _chargeCooldownTimer = Mathf.Max(0f, _chargeCooldownTimer - Time.fixedDeltaTime);
            _sabotageCooldown = Mathf.Max(0f, _sabotageCooldown - Time.fixedDeltaTime);
            UpdateShieldRing();
            UpdateShellFlash();
            RescueIfOffFloor();

            if (_stunTimer > 0f)
            {
                _stunTimer -= Time.fixedDeltaTime;
                _rigidbody2D.linearVelocity = Vector2.zero;

                if (_stunTimer <= 0f)
                {
                    EndStun();
                }

                return;
            }

            if (_pushTimer > 0f)
            {
                _pushTimer -= Time.fixedDeltaTime;
                _rigidbody2D.linearVelocity = _pushVelocity;
                return;
            }

            var target = ResolveTarget();

            if (target != _currentTarget)
            {
                _currentTarget = target;

                if (target != null && target == _coreTarget)
                {
                    CoreApproachStartedAt = Time.time;
                }

                if (target != null)
                {
                    EnemyEvents.RaiseEnemyTargetChanged(new EnemyTargetChangedEventArgs(gameObject, _enemyData, target, target != null && target != _coreTarget));
                }
            }

            if (target != null && target == _coreTarget)
            {
                LastHeadingForCoreAt = Time.time;
            }

            if (target == null)
            {
                _rigidbody2D.linearVelocity = Vector2.zero;
                HideTelegraph();
                return;
            }

            var direction = ((Vector2)target.position - _rigidbody2D.position);
            var attackData = _enemyData.AttackData;
            var isRangedEnemy = attackData != null && attackData.AttackMode == EnemyAttackMode.ProjectileBurst;
            var moveSpeed = _enemyData.BehaviourData != null ? _enemyData.BehaviourData.MoveSpeed : 2f;

            if (_eliteModifierData != null)
            {
                moveSpeed *= _eliteModifierData.MoveSpeedMultiplier;
            }

            if (_hitReceiver != null)
            {
                moveSpeed *= _hitReceiver.MovementSpeedMultiplier;
            }

            moveSpeed *= EnemySupportAuraRegistry.ResolveSpeedMultiplier(_rigidbody2D.position, transform);

            // Last Light (co-op team card): the last one standing slows every enemy for a while.
            moveSpeed *= Heartforge.Gameplay.Coop.CoopPlayers.EnemySpeedFactor;

            // TOWERS_AND_MAP Q16: on the way to the Core it walks its gate's lane; past the last
            // waypoint, or while it fights the player, it behaves as it always did.
            // A flanker walks the lanes too until a player is near, or it would wedge on the landmark.
            if ((target == _coreTarget || (_huntsPlayers && direction.magnitude > PlayerAggroRange)) && TryLaneWaypoint(out var waypoint))
            {
                var toWaypoint = waypoint - _rigidbody2D.position;
                var laneDirection = ApplyObstacleAvoidance(toWaypoint.normalized);
                laneDirection = ApplyStuckRecovery(laneDirection, toWaypoint, moveSpeed);
                _rigidbody2D.linearVelocity = laneDirection * moveSpeed;
                FaceMovementDirection(laneDirection);
                HideTelegraph();
                return;
            }

            _onLane = false;
            TrySabotage(target, direction);

            if (UpdateSupportBehaviour(direction, moveSpeed))
            {
                return;
            }

            if (UpdateAreaControl(direction, attackData, moveSpeed))
            {
                return;
            }

            if (UpdateBruiserPressure(direction, moveSpeed))
            {
                return;
            }

            if (UpdateRangedPressure(direction, attackData, moveSpeed))
            {
                return;
            }

            if (direction.sqrMagnitude <= 0.04f)
            {
                _rigidbody2D.linearVelocity = Vector2.zero;
                return;
            }

            if (isRangedEnemy && direction.magnitude > attackData.AttackRange)
            {
                var avoidingDirection = ApplyObstacleAvoidance(direction.normalized);
                _rigidbody2D.linearVelocity = avoidingDirection * moveSpeed;
                FaceMovementDirection(avoidingDirection);
                return;
            }

            var moveDirection = ApplyObstacleAvoidance(direction.normalized);
            moveDirection = ApplyStuckRecovery(moveDirection, direction, moveSpeed);
            _rigidbody2D.linearVelocity = moveDirection * moveSpeed;
            FaceMovementDirection(moveDirection);
        }

        // Playtest 2026-09-28: "enemies can be stuck - create a way to prevent this."
        //
        // ApplyObstacleAvoidance steers around a single blocker, but it cannot resolve a wedge: two
        // props forming a V, a corner between a blocker and the boundary, or a knot of enemies all
        // pushing the same way. The enemy then sits with a non-zero desired velocity and no actual
        // movement, and because RemainingAliveEnemies never drops the whole wave waits on it - the
        // same shape as the 2026-09-20 bug where spawns landed outside the walls and hung the run
        // forever.
        //
        // Two escalating responses, because the cheap one is usually enough and the expensive one
        // must never be needed twice:
        //   1. After StuckSeconds of no real progress, push perpendicular to the target for a short
        //      burst, alternating side each time, which walks the enemy out of a V.
        //   2. After StuckNudgeSeconds it is genuinely trapped - nudge it bodily toward the
        //      target. Ugly, rare, and strictly better than a run that cannot end.
        //   3. Playtest 2026-12-09 B4: the nudge repeated every 6 s without limit and could push the
        //      body deeper into a wall. Now a second nudge, or a body whose centre sits inside a wall or
        //      landmark, becomes a respawn at its next lane waypoint (else its gate), health kept, so
        //      the wave still counts it.
        private const float StuckSampleSeconds = 0.5f;
        private const float StuckProgressThreshold = 0.12f;
        private const float StuckSeconds = 1.5f;
        private const float StuckBurstSeconds = 0.55f;
        public const float StuckNudgeSeconds = 3.5f;

        public enum StuckAction
        {
            None,
            Nudge,
            Respawn,
        }

        private Vector2 _lastProgressPosition;
        private Vector2 _spawnPosition;
        private float _stuckSampleTimer;
        private float _stuckSeconds;
        private float _stuckBurstTimer;
        private float _stuckBurstSign = 1f;
        private int _stuckNudges;
        private float _progressSeconds;
        private float _stuckEpisodeSeconds;
        private static readonly Collider2D[] OverlapHits = new Collider2D[6];

        // Pure, for StuckRecoveryTests. stuckSeconds is the time without real progress since the last action.
        public static StuckAction DecideStuckAction(float stuckSeconds, int nudgesSoFar, bool insideObstacle)
        {
            if (stuckSeconds <= 0f)
            {
                return StuckAction.None;
            }

            if (insideObstacle)
            {
                return StuckAction.Respawn;
            }

            if (stuckSeconds < StuckNudgeSeconds)
            {
                return StuckAction.None;
            }

            return nudgesSoFar >= 1 ? StuckAction.Respawn : StuckAction.Nudge;
        }

        // A static collider (no Rigidbody2D: walls, props, the landmark) under the body's centre. Towers
        // have none either but are walked up to on purpose, so they do not count.
        private bool IsInsideObstacle()
        {
            var count = Physics2D.OverlapPoint(_rigidbody2D.position, ProbeFilter, OverlapHits);

            for (var index = 0; index < count; index++)
            {
                var hit = OverlapHits[index];

                if (hit != null && hit.attachedRigidbody == null && hit.GetComponentInParent<TowerRuntimeController>() == null)
                {
                    return true;
                }
            }

            return false;
        }

        // Owner 2026-12-15 (emergency rule): spawns already go through InsideFloor, yet enemies still turn up
        // outside the walls or inside the landmark (boss adds, splits, knockback). One that stays off the floor
        // this long is put back on the nearest open floor towards the Core, as the player is since 0.2.4.
        private const float OffFloorRescueSeconds = 1f;
        private const float OffFloorRescueMargin = 0.5f;
        private float _offFloorSeconds;

        private void RescueIfOffFloor()
        {
            var position = _rigidbody2D.position;

            if (Heartforge.Gameplay.Shared.ArenaLayoutRuntime.IsOpenFloor(position, 0f))
            {
                _offFloorSeconds = 0f;
                return;
            }

            _offFloorSeconds += Time.fixedDeltaTime;

            if (_offFloorSeconds < OffFloorRescueSeconds)
            {
                return;
            }

            _offFloorSeconds = 0f;
            _rigidbody2D.position = Heartforge.Gameplay.Shared.ArenaLayoutRuntime.InsideFloor(position, OffFloorRescueMargin);
            _rigidbody2D.linearVelocity = Vector2.zero;
            _lastProgressPosition = _rigidbody2D.position;
            CombatVfxSpawner.SpawnTowerActivationPulse(_rigidbody2D.position);
#if UNITY_EDITOR
            EnemyMarks.DebugOffFloorRescues++;
#endif
        }

        // ARENA_EVENTS §3.2 Core Flux: a position step, never a force (movement sets the velocity every
        // physics step). The body is cast along the step first and stops PullSkin short of the first solid
        // thing - wall, prop, landmark, crate, tower, the Core, another body - so a pull cannot carry it
        // through or into anything; and the end must be open floor, so it cannot leave the arena either.
        // Returns the distance moved (0 when refused). Host only: a client's enemies follow the host's.
        public const float PullSkin = 0.05f;
        public const float MinPull = 0.2f;
        private static readonly RaycastHit2D[] PullHits = new RaycastHit2D[8];

        public float Displace(Vector2 delta)
        {
            var wanted = delta.magnitude;

            if (_rigidbody2D == null || !IsAlive || wanted < MinPull)
            {
                return 0f;
            }

            var direction = delta / wanted;
            var clearance = float.MaxValue;
            var count = _rigidbody2D.Cast(direction, ProbeFilter, PullHits, wanted + PullSkin);

            // A full buffer may have left out the nearest wall: no pull then.
            if (count >= PullHits.Length)
            {
                return 0f;
            }

            for (var index = 0; index < count; index++)
            {
                // What the body only touches beside or behind it (a neighbour, a wall it slides along) does not
                // stand in the way; a contact at distance 0 would otherwise refuse every pull in a crowd.
                if (Vector2.Dot(PullHits[index].normal, direction) < -0.01f)
                {
                    clearance = Mathf.Min(clearance, PullHits[index].distance);
                }
            }

            var length = PullLength(wanted, clearance);
            var start = _rigidbody2D.position;
            var target = start + direction * length;

            if (length <= 0f)
            {
                return 0f;
            }

            // A cast reports one hit per collider, so a wall the body slides along can hide its own corner ahead;
            // and a concave outline can leave both ends on the floor and the way between off it. Every quarter
            // of the way must be open floor with nothing solid under the body's core.
            for (var quarter = 1; quarter <= 4; quarter++)
            {
                var point = start + direction * (length * quarter * 0.25f);

                if (!Heartforge.Gameplay.Shared.ArenaLayoutRuntime.IsOpenFloor(point, OffFloorRescueMargin) || !IsPoseFree(point))
                {
                    return 0f;
                }
            }

            // Progress, not a stuck episode; and the lane carries on from the nearest waypoint ahead.
            _rigidbody2D.position = target;
            _lastProgressPosition = target;
            _stuckSampleTimer = 0f;
            _stuckSeconds = 0f;
            _stuckEpisodeSeconds = 0f;
            _stuckBurstTimer = 0f;
            _onLane = false;
            return length;
        }

        // Nothing solid but other walking enemies inside the body's inner circle at centre: walls, props, the
        // landmark, crates and towers have no Rigidbody2D, the Core and the players a kinematic one.
        private bool IsPoseFree(Vector2 centre)
        {
            var box = GetComponent<BoxCollider2D>();
            var scale = transform.lossyScale;
            var radius = box != null ? 0.45f * Mathf.Min(box.size.x * Mathf.Abs(scale.x), box.size.y * Mathf.Abs(scale.y)) : 0.2f;
            var count = Physics2D.OverlapCircle(centre, Mathf.Max(0.05f, radius), ProbeFilter, OverlapHits);

            if (count >= OverlapHits.Length)
            {
                return false;
            }

            for (var index = 0; index < count; index++)
            {
                var body = OverlapHits[index].attachedRigidbody;

                if (body != _rigidbody2D && (body == null || body.bodyType != RigidbodyType2D.Dynamic))
                {
                    return false;
                }
            }

            return true;
        }

        // Pure, for ArenaEventRollTests: the wanted step, cut PullSkin short of what lies clearance away; 0
        // when that leaves less than MinPull.
        public static float PullLength(float wanted, float clearance)
        {
            var length = Mathf.Min(wanted, clearance - PullSkin);
            return length >= MinPull ? length : 0f;
        }

        public static IReadOnlyList<EnemyRuntimeController> Alive => s_alive;

        private Vector2 ResolveRespawnPoint()
        {
            return _laneIndex < _lanePath.Count ? _lanePath[_laneIndex] : _spawnPosition;
        }

        private const float LaneWaypointRadius = 0.9f;
        private readonly System.Collections.Generic.List<Vector2> _lanePath = new System.Collections.Generic.List<Vector2>();
        private int _laneIndex;
        private bool _onLane;

        // Set right after Initialize by WaveManager; an empty path (no layout) leaves the old
        // straight walk to the Core.
        public void SetLanePath(System.Collections.Generic.IReadOnlyList<Vector2> path)
        {
            _lanePath.Clear();

            for (var index = 0; path != null && index < path.Count; index++)
            {
                _lanePath.Add(path[index]);
            }

            _laneIndex = 0;
            _onLane = false;
        }

        private bool TryLaneWaypoint(out Vector2 waypoint)
        {
            waypoint = default;
            var position = _rigidbody2D.position;

            // Back on the lane after a fight: carry on from the nearest waypoint still ahead.
            if (!_onLane)
            {
                _onLane = true;

                for (var index = _laneIndex + 1; index < _lanePath.Count; index++)
                {
                    if ((position - _lanePath[index]).sqrMagnitude < (position - _lanePath[_laneIndex]).sqrMagnitude)
                    {
                        _laneIndex = index;
                    }
                }
            }

            while (_laneIndex < _lanePath.Count && (position - _lanePath[_laneIndex]).sqrMagnitude <= LaneWaypointRadius * LaneWaypointRadius)
            {
                _laneIndex++;
            }

            if (_laneIndex >= _lanePath.Count)
            {
                return false;
            }

            waypoint = _lanePath[_laneIndex];
            return true;
        }

        private Vector2 ApplyStuckRecovery(Vector2 desiredDirection, Vector2 toTarget, float moveSpeed)
        {
            if (moveSpeed <= 0.01f)
            {
                return desiredDirection;
            }

            _stuckSampleTimer += Time.fixedDeltaTime;

            if (_stuckSampleTimer >= StuckSampleSeconds)
            {
                // Measured against how far it *should* have travelled, so a slowed or aura-damped
                // enemy is not mistaken for a stuck one.
                var expected = moveSpeed * _stuckSampleTimer;
                var travelled = (_rigidbody2D.position - _lastProgressPosition).magnitude;

                if (travelled < expected * StuckProgressThreshold)
                {
                    _stuckSeconds += _stuckSampleTimer;
                    _stuckEpisodeSeconds += _stuckSampleTimer;
                    _progressSeconds = 0f;
                }
                else
                {
                    _stuckSeconds = 0f;
                    _stuckEpisodeSeconds = 0f;
                    _progressSeconds += _stuckSampleTimer;

                    // Walking freely for as long as a nudge takes forgives the earlier nudge.
                    if (_progressSeconds >= StuckNudgeSeconds)
                    {
                        _stuckNudges = 0;
                    }
                }

                _lastProgressPosition = _rigidbody2D.position;
                _stuckSampleTimer = 0f;
#if UNITY_EDITOR
                EnemyMarks.DebugStuckMaxSeconds = Mathf.Max(EnemyMarks.DebugStuckMaxSeconds, _stuckEpisodeSeconds);
#endif
                var action = DecideStuckAction(_stuckSeconds, _stuckNudges, _stuckSeconds > 0f && IsInsideObstacle());

                if (action == StuckAction.Respawn)
                {
#if UNITY_EDITOR
                    EnemyMarks.DebugStuckRespawns++;

                    if (_stuckNudges == 0)
                    {
                        EnemyMarks.DebugStuckWallRespawns++;
                    }
#endif
                    _rigidbody2D.position = ResolveRespawnPoint();
                    _rigidbody2D.linearVelocity = Vector2.zero;
                    _lastProgressPosition = _rigidbody2D.position;
                    _stuckSeconds = 0f;
                    _stuckBurstTimer = 0f;
                    _stuckNudges = 0;
                    _stuckEpisodeSeconds = 0f;
                    _avoidSide = 0f;
                    CombatVfxSpawner.SpawnTowerActivationPulse(_rigidbody2D.position);
                    return desiredDirection;
                }

                if (action == StuckAction.Nudge)
                {
                    // Not back to zero: if the nudge did not free it, the respawn follows 2 s later
                    // (3.5 + 2 = 5.5 s stuck at most, under the 6 s the plan allows).
                    _stuckSeconds = StuckSeconds;
                    _stuckNudges++;
                    _stuckBurstTimer = 0f;
                    var step = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector2.up;
                    _rigidbody2D.position = _rigidbody2D.position + step * 1.25f;
                    _lastProgressPosition = _rigidbody2D.position;
#if UNITY_EDITOR
                    EnemyMarks.DebugStuckNudges++;
#endif
                    return desiredDirection;
                }

                if (_stuckSeconds >= StuckSeconds && _stuckBurstTimer <= 0f)
                {
                    _stuckBurstTimer = StuckBurstSeconds;
                    _stuckBurstSign = -_stuckBurstSign;
                    _avoidSide = -_avoidSide;
#if UNITY_EDITOR
                    EnemyMarks.DebugStuckBursts++;
                    EnemyMarks.DebugStuckSpots.Add(new Vector3(_rigidbody2D.position.x, _rigidbody2D.position.y, Time.time));
                    EnemyMarks.DebugLastStuck = name + " onLane=" + _onLane + " lane=" + _laneIndex + "/" + _lanePath.Count
                        + " wp=" + (_laneIndex < _lanePath.Count ? _lanePath[_laneIndex].ToString() : "-") + " path=" + string.Join(" ", _lanePath)
                        + " pos=" + _rigidbody2D.position + " toTarget=" + toTarget + " desired=" + desiredDirection + " damaged=" + _hasTakenDamage + " steer=" + _avoidanceSteerSign;

                    if (_onLane)
                    {
                        EnemyMarks.DebugStuckOnLane++;
                    }
#endif
                }
            }

            if (_stuckBurstTimer <= 0f)
            {
                return desiredDirection;
            }

            _stuckBurstTimer -= Time.fixedDeltaTime;
            var straight = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : desiredDirection;
            var sideways = new Vector2(-straight.y, straight.x) * _stuckBurstSign;
            return (sideways * 0.85f + straight * 0.35f).normalized;
        }

        // enemy_chaser_topdown.png (and the other top-down enemy art) is drawn nose-pointing-left
        // at its default rotation, not nose-pointing-right like Atan2's 0-degree convention -
        // without the 180-degree offset the sprite would visibly face away from the direction it
        // is actually moving in.
        private void FaceMovementDirection(Vector2 direction)
        {
            if (direction.sqrMagnitude <= 0.0001f || _rigidbody2D == null)
            {
                return;
            }

            var angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 180f
                + (_enemyData != null && _enemyData.EnemyId == "enemy_saboteur" ? SaboteurFacingOffset : 0f);
            _rigidbody2D.MoveRotation(angle);
        }

        // Enemy movement is direct-line-to-target with no real pathfinding. That was masked while
        // every enemy unconditionally chased the moving Player (ResolveTarget's old Chaser
        // shortcut) - a moving target rarely leaves an agent stuck on the same obstacle for long.
        // Now that enemies more often beeline the stationary Core (see ResolveTarget), a straight
        // path crossing one of StageArenaArtPresenter's solid props leaves them pushing into it
        // forever, reading as "enemy just stands there doing nothing". Obstacles/boundary walls are
        // plain BoxCollider2D with no Rigidbody2D, unlike the Player/Core/other enemies, so that
        // presence check reliably tells a static obstacle apart from a legitimate target to reach.
        // Ninth round (owner 2026-12-05): the probe starts inside the enemy's own collider, and with
        // queriesStartInColliders on a plain Raycast only ever returned that body - nothing was ever
        // steered round. Now the own body is skipped, triggers are no obstacles, and towers are not
        // steered round either, so Saboteurs and tower attacks still walk up to them.
        private static readonly RaycastHit2D[] ProbeHits = new RaycastHit2D[6];
        private static readonly ContactFilter2D ProbeFilter = new ContactFilter2D
        {
            useTriggers = false,
            useLayerMask = true,
            layerMask = Physics2D.DefaultRaycastLayers,
        };

        private Vector2 ApplyObstacleAvoidance(Vector2 desiredDirection)
        {
            if (desiredDirection.sqrMagnitude <= Mathf.Epsilon || _rigidbody2D == null)
            {
                return desiredDirection;
            }

            const float probeDistance = 0.9f;
            var count = Physics2D.Raycast(_rigidbody2D.position, desiredDirection, ProbeFilter, ProbeHits, probeDistance);
            var hit = default(RaycastHit2D);

            for (var index = 0; index < count; index++)
            {
                if (ProbeHits[index].rigidbody != _rigidbody2D)
                {
                    hit = ProbeHits[index];
                    break;
                }
#if UNITY_EDITOR
                EnemyMarks.DebugProbeSelf++;
#endif
            }

            if (hit.collider == null || hit.rigidbody != null || hit.collider.GetComponentInParent<TowerRuntimeController>() != null)
            {
                _avoidSide = 0f;
                return desiredDirection;
            }
#if UNITY_EDITOR
            EnemyMarks.DebugProbeSteers++;

            if (hit.collider.name.StartsWith("BossJunkCrate", System.StringComparison.Ordinal))
            {
                EnemyMarks.DebugProbeCrates++;
            }
#endif

            if (_avoidSide == 0f)
            {
                _avoidSide = ChooseAvoidSide(desiredDirection, hit.normal, _avoidanceSteerSign);
            }

            return AvoidanceSteer(desiredDirection, hit.normal, _avoidSide);
        }

        // 2026-12-07 (Stage 3 layout 1, enemies stuck for minutes): the steer was square to the wanted
        // direction, always to the same side - on a slanted face, such as the landmark's north edge with
        // the player south of it, that side points into the obstacle and the enemy pushed into it for
        // good. Now it slides along the face, to the side nearer the wanted direction, chosen once per
        // obstacle and kept while it blocks, so the enemy does not swing to and fro in front of it.
        public static float ChooseAvoidSide(Vector2 desiredDirection, Vector2 hitNormal, int fallbackSign)
        {
            var along = Vector2.Dot(new Vector2(-hitNormal.y, hitNormal.x), desiredDirection);
            return Mathf.Abs(along) > 0.05f ? Mathf.Sign(along) : fallbackSign;
        }

        public static Vector2 AvoidanceSteer(Vector2 desiredDirection, Vector2 hitNormal, float side)
        {
            var along = new Vector2(-hitNormal.y, hitNormal.x) * side;
            return (desiredDirection * 0.35f + along).normalized;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            TryStunOnWall(collision);
        }

        // E2: a charging Bruiser that runs into a wall, a prop or a tower stuns itself and takes more.
        private void TryStunOnWall(Collision2D collision)
        {
            if (Role != EnemyRoleType.Bruiser || _chargeTimer <= 0f || !IsAlive)
            {
                return;
            }

            if (collision.rigidbody != null && collision.collider.GetComponentInParent<TowerRuntimeController>() == null)
            {
                return;
            }

            _chargeTimer = 0f;
            _stunTimer = BruiserStunSeconds;
            _rigidbody2D.linearVelocity = Vector2.zero;
            RemoveMark(ref _laneMark);

            if (_hitReceiver != null)
            {
                _hitReceiver.SetDamageTakenMultiplier(BruiserStunDamageTaken);
            }

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = StunColor;
            }
#if UNITY_EDITOR
            EnemyMarks.DebugBruiserStuns++;
#endif
        }

        // A Frost-conduit tower's hit (CombatHitEffects.FrostLock): the same hold as a Bruiser's wall stun,
        // without its damage-taken bonus. A charge in progress ends.
        public void FrostLock()
        {
            if (!IsAlive || _stunTimer > 0f || Time.time < _frostLockReadyAt)
            {
                return;
            }

            _frostLockReadyAt = Time.time + FrostLockSeconds + FrostLockImmuneSeconds;
            _chargeTimer = 0f;
            _stunTimer = FrostLockSeconds;
            _rigidbody2D.linearVelocity = Vector2.zero;
            RemoveMark(ref _laneMark);

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = FrostLockColor;
            }
#if UNITY_EDITOR
            EnemyMarks.DebugFrostLocks++;
#endif
        }

        private void EndStun()
        {
            _stunTimer = 0f;

            if (_hitReceiver != null)
            {
                _hitReceiver.SetDamageTakenMultiplier(1f);
            }

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = ResolveAliveColor();
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            TryStunOnWall(collision);

            if (_contactCooldownTimer > 0f || _enemyData == null || !IsAlive)
            {
                return;
            }

            if (_enemyData.AttackData != null && _enemyData.AttackData.AttackMode != EnemyAttackMode.Contact)
            {
                return;
            }

            var playerCombatController = collision.rigidbody != null ? collision.rigidbody.GetComponent<PlayerCombatController>() : null;
            var coreHitReceiver = collision.rigidbody != null && _coreTarget != null && collision.rigidbody.transform == _coreTarget
                ? collision.rigidbody.GetComponent<CombatHitReceiver>()
                : null;

            if (playerCombatController == null && coreHitReceiver == null)
            {
                return;
            }

            var hitReceiver = playerCombatController as ICombatHitReceiver ?? coreHitReceiver;
            var hitTarget = playerCombatController != null ? playerCombatController.transform : coreHitReceiver.transform;

            var attackData = _enemyData.AttackData;
            var damageAmount = attackData != null ? attackData.ContactDamage : 1f;

            if (_eliteModifierData != null)
            {
                damageAmount *= _eliteModifierData.DamageMultiplier;
            }

            damageAmount *= EnemySupportAuraRegistry.ResolveDamageMultiplier(transform.position, transform);

            // HitPoint uses the target's position, not this enemy's own - see CombatProjectile's
            // identical fix (2026-09-17 playtest) for the ranged case; contact damage has the same
            // bug (hit-spark/core-flare rendering on the attacker instead of the victim).
            var damageContext = new DamageContext(
                DamageSourceType.Enemy,
                DamageKind.Direct,
                damageAmount,
                hitTarget.position,
                ((Vector2)hitTarget.position - (Vector2)transform.position).normalized,
                attackData != null ? attackData.ResolveStatusEffect() : null);

            hitReceiver.ReceiveHit(gameObject, damageContext);
            _contactCooldownTimer = attackData != null ? attackData.ContactIntervalSeconds : 0.6f;
            EnemyEvents.RaiseAttackStarted(this);
        }

        // Flaechenkontrolle. Advances on its target until it reaches ZoneHoldDistance, then stops
        // dead and fires full rings of projectiles on its normal fire interval. It never closes and
        // never retreats, so the threat it creates is positional: the ground around it becomes
        // expensive to stand on, and the player has to decide whether to spend time removing it or
        // route around it. Deliberately built out of the existing ProjectileBurst attack data - the
        // only new thing is where it chooses to stand.
        private bool UpdateAreaControl(Vector2 targetDirection, EnemyAttackData attackData, float moveSpeed)
        {
            if (Role != EnemyRoleType.AreaControl)
            {
                return false;
            }

            var holdDistance = _enemyData.BehaviourData.ZoneHoldDistance;
            var distance = targetDirection.magnitude;

            if (distance > holdDistance)
            {
                HideTelegraph();
                var approachDirection = ApplyObstacleAvoidance(targetDirection.normalized);
                _rigidbody2D.linearVelocity = approachDirection * moveSpeed;
                FaceMovementDirection(approachDirection);
                return true;
            }

            _rigidbody2D.linearVelocity = Vector2.zero;

            if (attackData == null)
            {
                return true;
            }

            // E3, the Mortar: it stands at its post and lobs shells - three at the player's spot, one at
            // the Core - each a circle on the ground that hits whoever stands in it when it lands.
            if (_telegraphTimer > 0f)
            {
                _telegraphTimer = Mathf.Max(0f, _telegraphTimer - Time.fixedDeltaTime);
                var windupProgress = attackData.WindupSeconds > Mathf.Epsilon ? 1f - (_telegraphTimer / attackData.WindupSeconds) : 1f;
                FadeShells(windupProgress);

                if (_telegraphTimer <= 0f)
                {
                    LandShells(attackData);
                    _attackCooldownTimer = attackData.FireIntervalSeconds;
                }

                return true;
            }

            if (_attackCooldownTimer > 0f)
            {
                return true;
            }

            PlaceShells();
            _telegraphTimer = Mathf.Max(0.05f, attackData.WindupSeconds);
            EnemyEvents.RaiseAttackStarted(this);
            return true;
        }

        private void PlaceShells()
        {
            ClearShells();
            // Online the friends' avatars on the host count too (0.2.7).
            var player = EnemyMarks.NearestPlayer(_rigidbody2D.position, PlayerTarget);

            if (player != null && ((Vector2)player.position - _rigidbody2D.position).sqrMagnitude <= MortarPlayerRange * MortarPlayerRange)
            {
                var centre = (Vector2)player.position;
#if UNITY_EDITOR
                // PlayerTarget counts the friends too (CoopPlayers.NearestAlive), so a friend can be it.
                var friend = player.GetComponent<Heartforge.Gameplay.Coop.Online.NetAvatar>();

                if (friend != null && !friend.IsOwner)
                {
                    Debug.Log("[Net] Mortar shells aimed at " + friend.DisplayNameOrSeat() + " (online)");
                }
#endif
                _shellSpots.Add(centre);
                _shellSpots.Add(centre + Random.insideUnitCircle.normalized * MortarShellSpread);
                _shellSpots.Add(centre + Random.insideUnitCircle.normalized * MortarShellSpread);
            }

            _coreShell = -1;

            if (_coreTarget != null)
            {
                _coreShell = _shellSpots.Count;
                _shellSpots.Add(_coreTarget.position);
            }

            foreach (var spot in _shellSpots)
            {
                _shellMarks.Add(BossArenaMarks.Disc(EnemyMarks.Root, spot, MortarShellRadius, WithAlpha(BossArenaMarks.DangerColor, 0.15f), BossArenaMarks.ZoneOrder));
                AddShellArt(spot);
            }
        }

        // Named BossMark* directly under EnemyMarks.Root with a LoadProjectSprite sprite, so NetBossMarks
        // sends it to the clients by its path like the discs.
        private void AddShellArt(Vector2 spot)
        {
            var sprite = DebugSpriteFactory.LoadProjectSprite(MortarShellSpritePath);

            if (sprite == null)
            {
                return;
            }

            var renderer = new GameObject("BossMarkShell").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(EnemyMarks.Root, false);
            renderer.transform.position = spot;
            renderer.sprite = sprite;
            renderer.sortingOrder = BossArenaMarks.ZoneOrder + 1;
            _shellArt.Add(renderer);
            ScaleShellArt(renderer, 0f);
        }

        private static void ScaleShellArt(SpriteRenderer renderer, float progress)
        {
            var width = Mathf.Max(0.01f, renderer.sprite.bounds.size.x);
            renderer.transform.localScale = Vector3.one * (MortarShellDrawSize * Mathf.Lerp(MortarShellStartScale, 1f, progress) / width);
        }

        private void FadeShells(float progress)
        {
            foreach (var mark in _shellMarks)
            {
                BossArenaMarks.SetAlpha(mark, Mathf.Lerp(0.15f, 0.45f, progress));
            }

            foreach (var shell in _shellArt)
            {
                if (shell != null)
                {
                    ScaleShellArt(shell, progress);
                }
            }
        }

        private void LandShells(EnemyAttackData attackData)
        {
            var damage = ResolveAttackDamage(attackData);
            var spots = _shellSpots;

            if (EnemyMarks.HitPlayersWhere(gameObject, point => InAnyShell(point, spots), damage, null, "Mortar shell"))
            {
#if UNITY_EDITOR
                EnemyMarks.DebugShellHits++;
#endif
            }

            var core = _coreShell >= 0 && _coreTarget != null ? _coreTarget.GetComponent<CombatHitReceiver>() : null;

            if (core != null)
            {
                var offset = (Vector2)_coreTarget.position - _rigidbody2D.position;
                core.ReceiveHit(gameObject, new DamageContext(DamageSourceType.Enemy, DamageKind.Direct, damage, _coreTarget.position,
                    offset.sqrMagnitude > 1e-6f ? offset.normalized : Vector2.down, null));
#if UNITY_EDITOR
                EnemyMarks.DebugCoreShellHits++;
#endif
            }

            // A short bright flash where they landed, then the circles go.
            foreach (var mark in _shellMarks)
            {
                BossArenaMarks.SetAlpha(mark, 0.75f);
            }

            _shellFlashTimer = MortarFlashSeconds;
        }

        private static bool InAnyShell(Vector2 point, List<Vector2> spots)
        {
            foreach (var spot in spots)
            {
                if ((point - spot).sqrMagnitude <= MortarShellRadius * MortarShellRadius)
                {
                    return true;
                }
            }

            return false;
        }

        private void UpdateShellFlash()
        {
            if (_shellFlashTimer > 0f && (_shellFlashTimer -= Time.fixedDeltaTime) <= 0f)
            {
                ClearShells();
            }
        }

        private void ClearShells()
        {
            foreach (var mark in _shellMarks)
            {
                BossArenaMarks.Remove(mark);
            }

            _shellMarks.Clear();

            foreach (var shell in _shellArt)
            {
                BossArenaMarks.Remove(shell);
            }

            _shellArt.Clear();
            _shellSpots.Clear();
            _shellFlashTimer = 0f;
        }

        private float ResolveAttackDamage(EnemyAttackData attackData)
        {
            return attackData.ContactDamage
                * (_eliteModifierData != null ? _eliteModifierData.DamageMultiplier : 1f)
                * EnemySupportAuraRegistry.ResolveDamageMultiplier(transform.position, transform);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        // Support fuer andere Enemies. Never attacks, so it contributes nothing on its own and
        // everything through what it stands next to: it steers toward the enemy group it is
        // reinforcing and keeps its distance from the Player, which makes killing it a real
        // positioning problem rather than a free extra target.
        private bool UpdateSupportBehaviour(Vector2 targetDirection, float moveSpeed)
        {
            if (Role != EnemyRoleType.Support)
            {
                return false;
            }

            HideTelegraph();
            UpdateWarden();

            var anchor = ResolveSupportAnchor();
            var desiredDirection = anchor != null
                ? (Vector2)anchor.position - _rigidbody2D.position
                : targetDirection;

            // Backs away when the Player closes inside the aggro range. A Support that walks into
            // melee is a Support that dies for free, which would make the role pointless.
            var retreatFrom = PlayerTarget;

            if (retreatFrom != null)
            {
                var playerOffset = (Vector2)retreatFrom.position - _rigidbody2D.position;
                var retreatRange = _enemyData.BehaviourData.PlayerAggroRange;

                if (playerOffset.sqrMagnitude <= retreatRange * retreatRange && playerOffset.sqrMagnitude > 0.0001f)
                {
                    desiredDirection = -playerOffset;
                }
            }

            if (desiredDirection.sqrMagnitude <= 0.04f)
            {
                _rigidbody2D.linearVelocity = Vector2.zero;
                return true;
            }

            var moveDirection = ApplyObstacleAvoidance(desiredDirection.normalized);
            _rigidbody2D.linearVelocity = moveDirection * moveSpeed;
            FaceMovementDirection(moveDirection);
            return true;
        }

        // E4, the Warden: a tether to every ally its aura buffs, and every few seconds a shield on the
        // nearest one without - it swallows three hits and drops when the Warden dies.
        private void UpdateWarden()
        {
            _shieldTimer -= Time.fixedDeltaTime;
            var radius = _enemyData.BehaviourData.SupportAuraRadius;
            var position = _rigidbody2D.position;
            var tethers = 0;
            EnemyRuntimeController nearest = null;
            var nearestDistance = radius * radius;

            foreach (var other in s_alive)
            {
                if (other == this || other == null || !other.IsAlive || other.Role == EnemyRoleType.Support)
                {
                    continue;
                }

                var offset = (Vector2)other.transform.position - position;

                if (offset.sqrMagnitude > radius * radius)
                {
                    continue;
                }

                if (tethers < WardenMaxTethers)
                {
                    PlaceTether(tethers++, position, offset);
                }

                if (!other.HasShield && offset.sqrMagnitude < nearestDistance)
                {
                    nearest = other;
                    nearestDistance = offset.sqrMagnitude;
                }
            }

            for (var index = tethers; index < _tethers.Count; index++)
            {
                _tethers[index].enabled = false;
            }

            if (_shieldTimer <= 0f && nearest != null)
            {
                nearest.GrantShield(this);
                _shieldTimer = WardenShieldIntervalSeconds;
                EnemyEvents.RaiseAttackStarted(this);
            }
        }

        private void PlaceTether(int index, Vector2 from, Vector2 offset)
        {
            while (_tethers.Count <= index)
            {
                _tethers.Add(BossArenaMarks.Lane(EnemyMarks.Root, from, offset, offset.magnitude, 0.07f, WithAlpha(BossArenaMarks.SiphonColor, 0.45f)));
            }

            _tethers[index].enabled = true;
            BossArenaMarks.PlaceLane(_tethers[index], from, offset, offset.magnitude, 0.07f);
        }

        private bool HasShield => _hitReceiver != null && _hitReceiver.ShieldHits > 0;

        private void GrantShield(EnemyRuntimeController warden)
        {
            if (_hitReceiver == null)
            {
                return;
            }

            _hitReceiver.ShieldHits = WardenShieldHits;
            _shieldOwner = warden;
            _shieldOwnerLife = warden._life;

            if (_shieldRing == null)
            {
                var size = _enemyData != null && _enemyData.CombatTargetData != null ? _enemyData.CombatTargetData.Size : Vector2.one * 0.5f;
                _shieldRing = BossArenaMarks.Outline(EnemyMarks.Root, transform.position, Mathf.Max(size.x, size.y) * 1.5f + 0.2f,
                    WithAlpha(BossArenaMarks.ReactorColor, 0.85f), false);
            }
#if UNITY_EDITOR
            EnemyMarks.DebugShieldsGiven++;
#endif
        }

        private void UpdateShieldRing()
        {
            if (_shieldRing == null)
            {
                return;
            }

            if (!HasShield || _shieldOwner == null || !_shieldOwner.IsAlive || _shieldOwner._life != _shieldOwnerLife)
            {
                DropShield();
                return;
            }

            _shieldRing.position = transform.position;
        }

        private void DropShield()
        {
            if (_hitReceiver != null)
            {
                _hitReceiver.ShieldHits = 0;
            }

            _shieldOwner = null;

            if (_shieldRing != null)
            {
                BossArenaMarks.Remove(_shieldRing.gameObject);
                _shieldRing = null;
            }
        }

        // E6, the Saboteur: the nearest tower that still runs; a touch takes it offline for a while.
        private Transform ResolveSabotageTarget()
        {
            _towerSearchTimer -= Time.fixedDeltaTime;

            if (_sabotageTarget != null && _sabotageTarget.isActiveAndEnabled && !_sabotageTarget.IsOffline && _towerSearchTimer > 0f)
            {
                return _sabotageTarget.transform;
            }

            _towerSearchTimer = 0.5f;
            _sabotageTarget = null;
            var best = float.MaxValue;

            foreach (var tower in FindObjectsByType<TowerRuntimeController>(FindObjectsSortMode.None))
            {
                var distance = ((Vector2)tower.transform.position - (Vector2)transform.position).sqrMagnitude;

                if (tower.isActiveAndEnabled && !tower.IsOffline && distance < best)
                {
                    best = distance;
                    _sabotageTarget = tower;
                }
            }

            return _sabotageTarget != null ? _sabotageTarget.transform : null;
        }

        private void TrySabotage(Transform target, Vector2 direction)
        {
            if (Role != EnemyRoleType.Saboteur || _sabotageTarget == null || target != _sabotageTarget.transform
                || _sabotageCooldown > 0f || direction.magnitude > SaboteurReach)
            {
                return;
            }

            _sabotageTarget.TakeOffline(SaboteurOfflineSeconds, false);
            _sabotageCooldown = SaboteurCooldownSeconds;
            EnemyEvents.RaiseAttackStarted(this);
            _towerSearchTimer = 0f;
#if UNITY_EDITOR
            EnemyMarks.DebugSabotages++;
#endif
        }

        // Prefers another Support if one exists (two of them stacking auras is the intended
        // escalation), otherwise falls back to the Core so it still advances with the wave instead
        // of idling at the spawn gate.
        private Transform ResolveSupportAnchor()
        {
            var nearestEmitter = EnemySupportAuraRegistry.FindNearestEmitter(_rigidbody2D.position, transform);
            return nearestEmitter != null ? nearestEmitter : _coreTarget;
        }

        private bool ShouldUseRangedAttack(Vector2 targetDirection, EnemyAttackData attackData)
        {
            return attackData != null
                && attackData.AttackMode == EnemyAttackMode.ProjectileBurst
                && attackData.ProjectileData != null
                && _projectilePrototype != null
                && targetDirection.magnitude <= attackData.AttackRange;
        }

        private bool UpdateRangedPressure(Vector2 targetDirection, EnemyAttackData attackData, float moveSpeed)
        {
            if (attackData == null || attackData.AttackMode != EnemyAttackMode.ProjectileBurst)
            {
                return false;
            }

            // E1, the Gunner: the aim is locked when the windup starts and a red line shows it; when it
            // fires, whoever stands on the line takes the full hit, and the bolt then flies past the players.
            if (_telegraphTimer > 0f)
            {
                _telegraphTimer = Mathf.Max(0f, _telegraphTimer - Time.fixedDeltaTime);
                _rigidbody2D.linearVelocity = ResolveRangedPressureVelocity(targetDirection, attackData) * 0.35f;
                var windupProgress = attackData.WindupSeconds > Mathf.Epsilon ? 1f - (_telegraphTimer / attackData.WindupSeconds) : 1f;
                ShowGunnerLine(windupProgress);

                if (_telegraphTimer <= 0f)
                {
                    FireGunnerShot(attackData);
                    _attackCooldownTimer = attackData.FireIntervalSeconds;
                }

                return true;
            }

            if (ShouldUseRangedAttack(targetDirection, attackData) && _attackCooldownTimer <= 0f)
            {
                _windupAim = targetDirection.sqrMagnitude > 1e-6f ? targetDirection.normalized : Vector2.right;
                _gunnerLineLength = ResolveLineLength(_windupAim, attackData.AttackRange);
                _telegraphTimer = attackData.WindupSeconds;
                EnemyEvents.RaiseAttackStarted(this);

                if (_telegraphTimer <= Mathf.Epsilon)
                {
                    FireGunnerShot(attackData);
                    _attackCooldownTimer = attackData.FireIntervalSeconds;
                }
                else
                {
                    ShowGunnerLine(0f);
                }

                _rigidbody2D.linearVelocity = ResolveRangedPressureVelocity(targetDirection, attackData) * 0.35f;
                return true;
            }

            HideTelegraph();
            _rigidbody2D.linearVelocity = ResolveRangedPressureVelocity(targetDirection, attackData, true, moveSpeed);
            return attackData.AttackMode == EnemyAttackMode.ProjectileBurst;
        }

        // The line stops at the first wall or prop, where the bolt would stop too.
        private float ResolveLineLength(Vector2 direction, float range)
        {
            var length = range;

            foreach (var hit in Physics2D.RaycastAll(_rigidbody2D.position, direction, range))
            {
                if (hit.collider != null && !hit.collider.isTrigger && hit.rigidbody == null && hit.distance < length)
                {
                    length = hit.distance;
                }
            }

            return Mathf.Max(0.5f, length);
        }

        private void ShowGunnerLine(float progress)
        {
            HideTelegraph();
            var color = WithAlpha(BossArenaMarks.DangerColor, Mathf.Lerp(0.2f, 0.55f, progress));

            if (_lineMark == null)
            {
                _lineMark = BossArenaMarks.Lane(EnemyMarks.Root, _rigidbody2D.position, _windupAim, _gunnerLineLength, GunnerLineHalfWidth * 2f, color, BossArenaMarks.TelegraphOrder);
            }

            BossArenaMarks.PlaceLane(_lineMark, _rigidbody2D.position, _windupAim, _gunnerLineLength, GunnerLineHalfWidth * 2f);
            _lineMark.color = color;
        }

        private void FireGunnerShot(EnemyAttackData attackData)
        {
            RemoveMark(ref _lineMark);
            var from = _rigidbody2D.position;
            var aim = _windupAim;
            var length = _gunnerLineLength;

            if (EnemyMarks.HitPlayersWhere(gameObject, point => EnemyMarks.InLane(point, from, aim, length, GunnerLineHalfWidth),
                ResolveAttackDamage(attackData), attackData.ResolveStatusEffect()))
            {
#if UNITY_EDITOR
                EnemyMarks.DebugLineHits++;
#endif
            }

            FireProjectileBurst(aim, attackData, true);
        }

        private Vector2 ResolveRangedPressureVelocity(Vector2 targetDirection, EnemyAttackData attackData)
        {
            var moveSpeed = _enemyData != null && _enemyData.BehaviourData != null ? _enemyData.BehaviourData.MoveSpeed : 2f;

            if (_eliteModifierData != null)
            {
                moveSpeed *= _eliteModifierData.MoveSpeedMultiplier;
            }

            if (_hitReceiver != null)
            {
                moveSpeed *= _hitReceiver.MovementSpeedMultiplier;
            }

            return ResolveRangedPressureVelocity(targetDirection, attackData, false, moveSpeed);
        }

        private Vector2 ResolveRangedPressureVelocity(Vector2 targetDirection, EnemyAttackData attackData, bool allowApproach, float moveSpeed)
        {
            if (attackData == null)
            {
                return Vector2.zero;
            }

            var distance = targetDirection.magnitude;
            var preferredDistance = _enemyData != null && _enemyData.BehaviourData != null
                ? _enemyData.BehaviourData.PreferredCombatDistance
                : attackData.AttackRange * 0.72f;
            var direction = distance > Mathf.Epsilon ? targetDirection.normalized : Vector2.right;

            if (distance < preferredDistance * 0.75f)
            {
                return -direction * moveSpeed * 0.85f;
            }

            if (allowApproach && distance > preferredDistance)
            {
                return direction * moveSpeed * 0.55f;
            }

            var strafeDirection = new Vector2(-direction.y, direction.x);
            var strafeMultiplier = _enemyData != null && _enemyData.BehaviourData != null ? _enemyData.BehaviourData.StrafeSpeedMultiplier : 0.6f;
            return strafeDirection * moveSpeed * strafeMultiplier;
        }

        // E2 and E5: the Bruiser's charge shows its lane on the ground; the Chaser lunges the same way
        // from closer in, its tell a short crouch and glow.
        private bool UpdateBruiserPressure(Vector2 targetDirection, float moveSpeed)
        {
            if (_enemyData == null || _enemyData.BehaviourData == null || (Role != EnemyRoleType.Bruiser && Role != EnemyRoleType.Chaser))
            {
                return false;
            }

            if (_chargeWindupTimer > 0f)
            {
                var windupSeconds = _enemyData.BehaviourData.ChargeWindupSeconds;
                _chargeWindupTimer = Mathf.Max(0f, _chargeWindupTimer - Time.fixedDeltaTime);
                var progress = windupSeconds > Mathf.Epsilon ? 1f - (_chargeWindupTimer / windupSeconds) : 1f;
                ApplyChargeTelegraphColor(progress);
                BossArenaMarks.SetAlpha(_laneMark, Mathf.Lerp(0.15f, 0.4f, progress));
                _rigidbody2D.linearVelocity = Vector2.zero;

                if (_chargeWindupTimer <= 0f)
                {
                    _chargeTimer = _enemyData.BehaviourData.ChargeDurationSeconds;

                    if (_spriteRenderer != null)
                    {
                        _spriteRenderer.color = ResolveAliveColor();
                    }
                }

                return true;
            }

            if (_chargeTimer > 0f)
            {
                _chargeTimer = Mathf.Max(0f, _chargeTimer - Time.fixedDeltaTime);
                _rigidbody2D.linearVelocity = _chargeDirection * moveSpeed * _enemyData.BehaviourData.ChargeSpeedMultiplier;

                if (_chargeTimer <= 0f)
                {
                    RemoveMark(ref _laneMark);
                }

                return true;
            }

            if (_chargeCooldownTimer > 0f)
            {
                return false;
            }

            if (targetDirection.magnitude > _enemyData.BehaviourData.PreferredCombatDistance)
            {
                return false;
            }

            _chargeDirection = targetDirection.sqrMagnitude > Mathf.Epsilon ? targetDirection.normalized : Vector2.right;
            _chargeWindupTimer = _enemyData.BehaviourData.ChargeWindupSeconds;
            _chargeCooldownTimer = _enemyData.BehaviourData.ChargeCooldownSeconds;
            EnemyEvents.RaiseAttackStarted(this);

            if (Role == EnemyRoleType.Bruiser)
            {
                var behaviour = _enemyData.BehaviourData;
                var length = moveSpeed * behaviour.ChargeSpeedMultiplier * behaviour.ChargeDurationSeconds + 0.5f;
                var width = _enemyData.CombatTargetData != null ? Mathf.Max(0.9f, _enemyData.CombatTargetData.Size.x * 2f) : 1f;
                RemoveMark(ref _laneMark);
                _laneMark = BossArenaMarks.Lane(EnemyMarks.Root, _rigidbody2D.position, _chargeDirection, length, width, WithAlpha(BossArenaMarks.DangerColor, 0.15f));
            }
#if UNITY_EDITOR
            else
            {
                EnemyMarks.DebugLunges++;
            }
#endif

            if (_chargeWindupTimer <= Mathf.Epsilon)
            {
                _chargeTimer = _enemyData.BehaviourData.ChargeDurationSeconds;
            }

            return true;
        }

        // Bruiser charges telegraph by brightening the body toward the warning color as the
        // windup completes, giving the player a fair, readable window to dodge before the burst
        // of speed lands - matching the visual-warning language the Ranged Pressure telegraph
        // already establishes, without reusing its projectile-specific marker sprite.
        private void ApplyChargeTelegraphColor(float progress)
        {
            if (_spriteRenderer == null)
            {
                return;
            }

            _spriteRenderer.color = Color.Lerp(ResolveAliveColor(), BruiserChargeWarningColor, Mathf.Clamp01(progress));
        }

        private const float ParallelShotGap = 0.4f;

        private void FireProjectileBurst(Vector2 direction, EnemyAttackData attackData, bool sparePlayers = false)
        {
            if (_projectilePool == null || attackData == null)
            {
                return;
            }

            var projectileCount = attackData.ProjectileCount + (_eliteModifierData != null ? _eliteModifierData.ProjectileBonusCount : 0);
            var spreadAngle = attackData.SpreadAngleDegrees;
            var startAngle = -spreadAngle * 0.5f;

            // A 360-degree spread has to divide by the projectile count, not count - 1: dividing by
            // count - 1 places the first and last projectile on the same bearing, so an AreaControl
            // ring visibly fires one doubled-up shot and leaves a gap opposite it.
            var isFullCircle = spreadAngle >= 359f;
            var angleStep = isFullCircle
                ? spreadAngle / projectileCount
                : (projectileCount > 1 ? spreadAngle / (projectileCount - 1) : 0f);

            var damageAmount = attackData.ContactDamage
                * (_eliteModifierData != null ? _eliteModifierData.DamageMultiplier : 1f)
                * EnemySupportAuraRegistry.ResolveDamageMultiplier(transform.position, transform);

            for (var index = 0; index < projectileCount; index++)
            {
                var angleOffset = startAngle + angleStep * index;
                var shotDirection = CombatMath.Rotate(direction, angleOffset);
                var projectile = _projectilePool.Get(_projectilePrototype);
                var damageContext = new DamageContext(DamageSourceType.Enemy, DamageKind.Direct, damageAmount, transform.position, shotDirection, attackData.ResolveStatusEffect());
                // Shots without a spread (the Splitshot elite's two) fly side by side, not inside each other.
                var side = spreadAngle <= 0f ? new Vector2(-shotDirection.y, shotDirection.x) * ((index - (projectileCount - 1) * 0.5f) * ParallelShotGap) : Vector2.zero;
                projectile.Launch(gameObject, attackData.ProjectileData, (Vector2)transform.position + side, shotDirection, damageContext);

                if (sparePlayers)
                {
                    projectile.SparePlayers();
                }

                if (IsHeadingForCore)
                {
                    projectile.MarkAimedAtCore();
                }
            }
        }

        private Transform ResolveTarget()
        {
            if (_enemyData == null || _enemyData.BehaviourData == null)
            {
                return _coreTarget;
            }

            // Chaser used to unconditionally return _playerTarget here, ignoring PlayerAggroRange
            // and _hasTakenDamage entirely - since Chaser is the most common early-wave enemy, this
            // alone made the Core functionally unattackable (Project Vision's entire premise is
            // defending the Core against enemies). All three roles now go through the same
            // aggro-range/damage-taken check, so an enemy spawning far from the player beelines the
            // Core and only breaks off to chase the player once it wanders close or gets shot.
            switch (_enemyData.BehaviourData.Role)
            {
                case EnemyRoleType.Chaser:
                    return ResolvePlayerOrCore(_hasTakenDamage || _huntsPlayers);

                case EnemyRoleType.RangedPressure:
                case EnemyRoleType.Bruiser:
                case EnemyRoleType.Splitter:
                    return ResolvePlayerOrCore(_hasTakenDamage);

                // No tower standing: it fights like a Chaser.
                case EnemyRoleType.Saboteur:
                    var tower = ResolveSabotageTarget();
                    return tower != null ? tower : ResolvePlayerOrCore(_hasTakenDamage);

                // AreaControl and Support both ignore the Player as a target entirely, including
                // after taking damage - that indifference is the point of both roles. Support does
                // still react to the Player by backing away, which UpdateSupportBehaviour handles.
                case EnemyRoleType.AreaControl:
                case EnemyRoleType.Support:
                    return _coreTarget;
                default:
                    return _coreTarget;
            }
        }

        // Co-op (MULTIPLAYER step 1): the nearest living player; P1 in a solo run.
        private Transform PlayerTarget => Heartforge.Gameplay.Coop.CoopPlayers.NearestAlive(transform.position, _playerTarget);

        private float PlayerAggroRange => _enemyData != null && _enemyData.BehaviourData != null ? _enemyData.BehaviourData.PlayerAggroRange : 4f;

        private Transform ResolvePlayerOrCore(bool preferPlayer)
        {
            var player = PlayerTarget;

            if (player == null)
            {
                return _coreTarget;
            }

            var playerDistance = Vector2.Distance(transform.position, player.position);

            if (preferPlayer || playerDistance <= PlayerAggroRange)
            {
                return player;
            }

            return _coreTarget;
        }

        private void OnDamageTaken(DamageEventArgs eventArgs)
        {
            if (eventArgs.Target == gameObject)
            {
                _hasTakenDamage = true;
                TryPushBack(eventArgs.DamageContext);
            }
        }

        // Knockback (0.4.5 D2): a player's direct hit moves a light enemy a little, by velocity, so walls stop it. Rare enough
        // that no fire rate holds a wave in place, and never during a windup, whose marked line would stay behind.
        private const float PushSeconds = 0.08f;
        private const float PushCooldownSeconds = 0.4f;
        private float _pushTimer;
        private float _pushReadyAt;
        private Vector2 _pushVelocity;

        public static bool CanBePushed(EnemyRoleType role, bool isElite)
        {
            return !isElite && (role == EnemyRoleType.Chaser || role == EnemyRoleType.RangedPressure || role == EnemyRoleType.Saboteur);
        }

        private void TryPushBack(DamageContext hit)
        {
            if (hit.SourceType != DamageSourceType.Player || hit.DamageKind != DamageKind.Direct || Time.time < _pushReadyAt
                || _telegraphTimer > 0f || _chargeWindupTimer > 0f || _sabotageTarget != null || _enemyData == null || _enemyData.BehaviourData == null
                || _enemyData.HitReactionData == null || !CanBePushed(_enemyData.BehaviourData.Role, IsElite) || hit.HitDirection.sqrMagnitude < 0.0001f)
            {
                return;
            }

            _pushReadyAt = Time.time + PushCooldownSeconds;
            _pushTimer = PushSeconds;
            _pushVelocity = hit.HitDirection.normalized * (_enemyData.HitReactionData.KnockbackDistance / PushSeconds);
#if UNITY_EDITOR
            EnemyMarks.DebugPushes++;
#endif
        }

        private void OnCombatantDied(DeathEventArgs eventArgs)
        {
            if (eventArgs.Victim != gameObject || _rigidbody2D == null)
            {
                return;
            }

            EnemySupportAuraRegistry.Unregister(transform);
            EnemyEvents.RaiseEnemyKilled(new EnemyLifecycleEventArgs(gameObject, _enemyData, _eliteModifierData));
            _rigidbody2D.linearVelocity = Vector2.zero;
            HideTelegraph();
            ClearReworkMarks();
            gameObject.SetActive(false);
        }

        private void ClearReworkMarks()
        {
            RemoveMark(ref _lineMark);
            RemoveMark(ref _laneMark);
            ClearShells();
            DropShield();

            foreach (var tether in _tethers)
            {
                BossArenaMarks.Remove(tether);
            }

            _tethers.Clear();
        }

        private static void RemoveMark(ref SpriteRenderer mark)
        {
            BossArenaMarks.Remove(mark);
            mark = null;
        }

        private void EnsureComponents()
        {
            _hitReceiver = GetComponent<CombatHitReceiver>();

            if (_hitReceiver == null)
            {
                _hitReceiver = gameObject.AddComponent<CombatHitReceiver>();
            }

            _rigidbody2D = GetComponent<Rigidbody2D>();

            if (_rigidbody2D == null)
            {
                _rigidbody2D = gameObject.AddComponent<Rigidbody2D>();
            }

            _rigidbody2D.bodyType = RigidbodyType2D.Dynamic;
            _rigidbody2D.gravityScale = 0f;
            _rigidbody2D.freezeRotation = true;
            _rigidbody2D.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _rigidbody2D.interpolation = RigidbodyInterpolation2D.Interpolate;

            _spriteRenderer = GetComponent<SpriteRenderer>();

            if (_spriteRenderer == null)
            {
                _spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            }

            var sprite = ResolveSprite();

            if (sprite != null)
            {
                _spriteRenderer.sprite = sprite;
                var targetSize = _enemyData != null && _enemyData.CombatTargetData != null ? _enemyData.CombatTargetData.Size * 1.6f * DrawScale(_enemyData.EnemyId) : Vector2.one;
                Heartforge.Gameplay.Shared.DebugSpriteFactory.FitTransformToSprite(transform, sprite, targetSize);
            }
            else if (_spriteRenderer.sprite == null)
            {
                _spriteRenderer.sprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.CreateSquare(32f);
            }

            EnsureEliteMarkerRenderer();
        }

        private Sprite ResolveSprite()
        {
            if (_enemyData == null)
            {
                return null;
            }

            // Resolved by (EnemyId, active stage theme) before ever trusting _enemyData.Sprite -
            // Enemy_Chaser/Ranged/Bruiser.asset's own _sprite reference always points at Stage 1's
            // art (correctly, just stage-agnostic), so returning it first the way this used to would
            // permanently shadow ResolveStageSpritePath() below and every stage would keep rendering
            // Stage 1's enemies. Same "resolve by known id first" precedent as
            // BossRuntimeController.ResolveBossIdSpritePath().
            var stageSpritePath = ResolveStageSpritePath(_enemyData.EnemyId, _activeStageThemeId);

            if (stageSpritePath != null)
            {
                return Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(stageSpritePath);
            }

            return _enemyData.Sprite;
        }

        private static string ResolveStageSpritePath(string enemyId, string stageThemeId)
        {
            switch (enemyId)
            {
                case "enemy_chaser":
                    switch (stageThemeId)
                    {
                        case "theme_stage_02": return ChaserStage2SpritePath;
                        case "theme_stage_03": return ChaserStage3SpritePath;
                        case "theme_stage_04": return ChaserStage4SpritePath;
                        case "theme_stage_05": return ChaserStage5SpritePath;
                        default: return ChaserSpritePath;
                    }
                case "enemy_ranged":
                    switch (stageThemeId)
                    {
                        case "theme_stage_02": return RangedStage2SpritePath;
                        case "theme_stage_03": return RangedStage3SpritePath;
                        case "theme_stage_04": return RangedStage4SpritePath;
                        case "theme_stage_05": return RangedStage5SpritePath;
                        default: return RangedSpritePath;
                    }
                case "enemy_bruiser":
                    switch (stageThemeId)
                    {
                        case "theme_stage_02": return BruiserStage2SpritePath;
                        case "theme_stage_03": return BruiserStage3SpritePath;
                        case "theme_stage_04": return BruiserStage4SpritePath;
                        case "theme_stage_05": return BruiserStage5SpritePath;
                        default: return BruiserSpritePath;
                    }
                case "enemy_area_control":
                    switch (stageThemeId)
                    {
                        case "theme_stage_02": return AreaControlStage2SpritePath;
                        case "theme_stage_03": return AreaControlStage3SpritePath;
                        case "theme_stage_04": return AreaControlStage4SpritePath;
                        case "theme_stage_05": return AreaControlStage5SpritePath;
                        default: return AreaControlSpritePath;
                    }
                case "enemy_saboteur":
                    return SaboteurSpritePath;
                case "enemy_splitter":
                    return SplitterSpritePath;
                case "enemy_support":
                    switch (stageThemeId)
                    {
                        case "theme_stage_02": return SupportStage2SpritePath;
                        case "theme_stage_03": return SupportStage3SpritePath;
                        case "theme_stage_04": return SupportStage4SpritePath;
                        case "theme_stage_05": return SupportStage5SpritePath;
                        default: return SupportSpritePath;
                    }
                default:
                    return null;
            }
        }

        private static float DrawScale(string enemyId)
        {
            return enemyId == "enemy_saboteur" ? SaboteurDrawScale : 1f;
        }

        private static float HitboxFactor(string enemyId)
        {
            return enemyId == "enemy_saboteur" || enemyId == "enemy_splitter" ? BorrowedSheetHitboxFactor / DrawScale(enemyId) : 1f;
        }

        private Color ResolveAliveColor()
        {
            var hasSprite = ResolveSprite() != null;
            var spriteTint = _enemyData != null ? _enemyData.SpriteTint : Color.white;
            var baseColor = hasSprite ? spriteTint : (_enemyData != null ? _enemyData.DebugColor : Color.red);

            if (_huntsPlayers)
            {
                baseColor *= HunterTint;
            }

            if (_eliteModifierData == null)
            {
                return baseColor;
            }

            return new Color(
                Mathf.Clamp01(baseColor.r * _eliteModifierData.ColorTint.r),
                Mathf.Clamp01(baseColor.g * _eliteModifierData.ColorTint.g),
                Mathf.Clamp01(baseColor.b * _eliteModifierData.ColorTint.b),
                baseColor.a);
        }

        // progress01 is 0 at the start of the windup and 1 the instant the real projectile fires.
        // Previously the telegraph just sat parked at a fixed spot near the enemy for the whole
        // windup, which read as a static "danger zone" rather than a warning about where an
        // incoming shot is actually headed (2026-09-15 playtest: "I would like to see that fly
        // towards the player or core"). It now travels the real distance to the target over the
        // windup so its arrival at the target visually lines up with the shot actually firing.
        private void ShowTelegraph(Vector2 targetDirection, EnemyAttackData attackData, float progress01)
        {
            EnsureTelegraphRenderer();

            if (_telegraphRenderer == null)
            {
                return;
            }

            var totalDistance = targetDirection.magnitude;
            var direction = totalDistance > Mathf.Epsilon ? targetDirection / totalDistance : Vector2.right;
            var traveledDistance = Mathf.Lerp(0f, totalDistance, Mathf.Clamp01(progress01));
            _telegraphRenderer.transform.localPosition = (Vector3)(direction * traveledDistance);
            _telegraphRenderer.transform.up = direction;
            _telegraphRenderer.transform.localScale = Vector3.one * Mathf.Max(0.6f, attackData != null ? attackData.AttackRange * 0.16f : 0.8f);
            // Playtest feedback (2026-09-16): using the real bolt sprite at near-full opacity made
            // the telegraph read as a second, redundant shot ("did it already fire at me?") rather
            // than a warning of the shot to come - the dedicated telegraph art this used to use is
            // gone, so distinguish it by tint/opacity instead: bright warning-yellow (matching
            // BruiserChargeWarningColor's established "this is a warning, not a resolved hit"
            // language) and noticeably translucent, growing more solid as the windup completes.
            var telegraphAlpha = Mathf.Lerp(0.35f, 0.7f, Mathf.Clamp01(progress01));
            _telegraphRenderer.color = new Color(1f, 0.92f, 0.35f, telegraphAlpha);
            _telegraphRenderer.enabled = true;
        }

        private void ApplyEliteMarker()
        {
            EnsureEliteMarkerRenderer();

            if (_eliteMarkerRenderer == null)
            {
                return;
            }

            if (_eliteModifierData == null)
            {
                _eliteMarkerRenderer.enabled = false;
                return;
            }

            var targetSize = _enemyData != null && _enemyData.CombatTargetData != null
                ? _enemyData.CombatTargetData.Size
                : Vector2.one;

            _eliteMarkerRenderer.transform.localPosition = Vector3.zero;

            if (_eliteMarkerRenderer.sprite != null)
            {
                DebugSpriteFactory.FitTransformToSprite(_eliteMarkerRenderer.transform, _eliteMarkerRenderer.sprite, targetSize * 2.2f);
            }
            else
            {
                _eliteMarkerRenderer.transform.localScale = Vector3.one * Mathf.Max(1f, Mathf.Max(targetSize.x, targetSize.y) * 1.8f);
            }

            _eliteMarkerRenderer.color = Color.white;
            _eliteMarkerRenderer.enabled = true;
        }

        private void HideTelegraph()
        {
            if (_telegraphRenderer != null)
            {
                _telegraphRenderer.enabled = false;
            }
        }

        private void EnsureTelegraphRenderer()
        {
            if (_telegraphRenderer != null)
            {
                return;
            }

            var telegraphTransform = transform.Find("RangedTelegraph");

            if (telegraphTransform == null)
            {
                var telegraphObject = new GameObject("RangedTelegraph");
                telegraphObject.transform.SetParent(transform, false);
                telegraphTransform = telegraphObject.transform;
            }

            _telegraphRenderer = telegraphTransform.GetComponent<SpriteRenderer>();

            if (_telegraphRenderer == null)
            {
                _telegraphRenderer = telegraphTransform.gameObject.AddComponent<SpriteRenderer>();
            }

            if (_telegraphRenderer.sprite == null)
            {
                _telegraphRenderer.sprite = DebugSpriteFactory.LoadProjectSprite(RangedTelegraphSpritePath);
            }

            if (_telegraphRenderer.sprite == null)
            {
                _telegraphRenderer.sprite = DebugSpriteFactory.CreateSquare(32f);
            }

            _telegraphRenderer.sortingOrder = (_spriteRenderer != null ? _spriteRenderer.sortingOrder : 0) - 1;
            _telegraphRenderer.enabled = false;
        }

        private void EnsureEliteMarkerRenderer()
        {
            if (_eliteMarkerRenderer != null)
            {
                return;
            }

            var markerTransform = transform.Find("EliteMarker");

            if (markerTransform == null)
            {
                var markerObject = new GameObject("EliteMarker");
                markerObject.transform.SetParent(transform, false);
                markerTransform = markerObject.transform;
            }

            _eliteMarkerRenderer = markerTransform.GetComponent<SpriteRenderer>();

            if (_eliteMarkerRenderer == null)
            {
                _eliteMarkerRenderer = markerTransform.gameObject.AddComponent<SpriteRenderer>();
            }

            if (_eliteMarkerRenderer.sprite == null)
            {
                _eliteMarkerRenderer.sprite = DebugSpriteFactory.LoadProjectSprite(EliteMarkerSpritePath);
            }

            if (_eliteMarkerRenderer.sprite == null)
            {
                _eliteMarkerRenderer.sprite = DebugSpriteFactory.CreateSquare(32f);
                _eliteMarkerRenderer.color = _eliteModifierData != null ? _eliteModifierData.ColorTint : Color.white;
            }

            _eliteMarkerRenderer.sortingOrder = (_spriteRenderer != null ? _spriteRenderer.sortingOrder : 0) - 1;
            _eliteMarkerRenderer.enabled = false;
        }

    }
}
