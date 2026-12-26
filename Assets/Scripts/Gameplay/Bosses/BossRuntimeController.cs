using System;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using UnityEngine;

namespace Heartforge.Gameplay.Bosses
{
    public sealed class BossRuntimeController : MonoBehaviour
    {
        private const string BossStage1SpritePath = "Assets/Art/Characters/Bosses/boss_stage1_topdown.png";
        private const string BossStage2SpritePath = "Assets/Art/Characters/Bosses/boss_stage2_topdown.png";
        private const string BossStage3SpritePath = "Assets/Art/Characters/Bosses/boss_stage3_topdown.png";
        private const string BossStage4SpritePath = "Assets/Art/Characters/Bosses/boss_stage4_topdown.png";
        private const string BossStage5SpritePath = "Assets/Art/Characters/Bosses/boss_stage5_topdown.png";
        private static readonly Color BossAttackWarningColor = new Color(1f, 0.3f, 0.28f, 1f);

        private const float HelperAngleJitterDegrees = 14f;
        private const float HelperMinRadius = 1.4f;
        private const float HelperMaxRadius = 2.6f;
        private const float HelperMinPlayerDistance = 3.5f; // WaveSpawnPlacement.EnemyMinPlayerDistance

        private float _phaseSpawnAngleOffsetDegrees;
        private float _spiralOffsetDegrees;

        // Mirrors WaveManager.WaveStartSpawnDelaySeconds - gives the player the same beat to
        // reposition/prepare before the boss engages that a normal wave's spawn delay gives
        // before its first enemy appears. Applied unconditionally in Initialize() (fresh start
        // and save-restore alike), matching how StartCurrentWave() re-arms its own delay on
        // every call regardless of path.
        private const float BossEngageDelaySeconds = 2f;

        private BossData _bossData;
        private Transform _playerTarget;
        private Transform _coreTarget;
        private CombatProjectile _projectilePrototype;
        private Transform _projectileParent;
        private EnemyPool _enemyPool;

        private CombatHitReceiver _hitReceiver;
        private Rigidbody2D _rigidbody2D;
        private SpriteRenderer _spriteRenderer;

        // Shape-specific wind-up art (Assets 96-98, 2026-09-21). Before these existed the only tell
        // was the boss sprite tinting toward BossAttackWarningColor, which says "an attack is
        // coming" but not which one - and since 2026-09-21 each boss fires a different shape.
        // A sibling, not a child: the boss transform is scale-fitted to its sprite, so a child
        // would inherit that scale and every telegraph would be sized per boss by accident.
        private const string RingTelegraphPath = "Assets/Art/Combat/VFX/vfx_boss_telegraph_ring.png";
        private const string LanceTelegraphPath = "Assets/Art/Combat/VFX/vfx_boss_telegraph_lance.png";
        private const string VolleyTelegraphPath = "Assets/Art/Combat/VFX/vfx_boss_telegraph_volley.png";
        // R1 (0.4.3): the field of a Ring and a Spiral; the windup must last long enough to walk out of it (test pins it).
        public const float RingFieldRadius = 3.25f;

        // The art's ring ends short of its canvas, so the drawn rim is the rim that hits.
        private const float RingArtFill = 0.95f;
        private Vector2 _windupAim;
        private const float LanceTelegraphLength = 9f;
        private const float VolleyTelegraphDepth = 5.5f;
        private SpriteRenderer _shapeTelegraphRenderer;
        private Sprite _ringTelegraphSprite;
        private Sprite _lanceTelegraphSprite;
        private Sprite _volleyTelegraphSprite;
        private ProjectilePool _projectilePool;
        private bool[] _helperPhaseTriggered;

        // BOSS_HELPERS §3.2: everything this boss called (phase start and reinforcements), for the cap.
        private readonly System.Collections.Generic.List<EnemyRuntimeController> _helpers = new System.Collections.Generic.List<EnemyRuntimeController>();
        private float _phaseSeconds;
        private float _lastReinforceAt;
        private int _reinforceStep;
        private float _attackCooldownTimer;
        private float _attackWindupTimer;
        // Where the boss stood when the windup began: the field of a standing windup stays there even
        // if a body shoves the boss.
        private Vector2 _windupOrigin;
        private float _targetSwapTimer;
        private int _currentPhaseIndex;
        private bool _preferPlayerTarget = true;
        private float _engageDelayTimer;

        // The phase's signature attack beside its base pattern (BOSS_ATTACKS_2026-11-04).
        private BossSignatureRunner _signature;
        private Color? _tintOverride;

        // Autopilot `tough`: four times the health, so a god-mode fight lasts long enough for every
        // signature attack to come round. Set and cleared by DebugAutopilot; never in a build.
        public const string DebugToughSessionKey = "Heartforge.Autopilot.ToughBoss";
#if UNITY_EDITOR
        private static float DebugHealthMultiplier => UnityEditor.SessionState.GetBool(DebugToughSessionKey, false) ? 4f : 1f;
#else
        private const float DebugHealthMultiplier = 1f;
#endif

        public event Action<int> PhaseChanged;

        // Relayed by WaveManager, which is the only place that holds the stage/wave context
        // BossEventArgs needs - same shape as PhaseChanged above.
        public event Action<int> HeavyAttackStarted;

        public bool IsAlive => _hitReceiver != null && _hitReceiver.IsAlive;

        public int CurrentPhaseIndex => _currentPhaseIndex;

        public int PhaseCount => _bossData != null && _bossData.Phases != null ? _bossData.Phases.Length : 0;

        public string BossName => _bossData != null ? _bossData.DisplayName : string.Empty;

        // Echoes names the earlier boss's attack instead of the phase; every reader (boss bar, HUD wave
        // block, autopilot) goes through here, so they all agree.
        public string CurrentPhaseLabel => !string.IsNullOrEmpty(_attackLabel)
            ? _attackLabel
            : (ResolvePhase() != null ? ResolvePhase().PhaseLabel : string.Empty);

        private string _attackLabel;

        public void SetAttackLabel(string label)
        {
            _attackLabel = label;
        }

        public float CurrentHealthNormalized => _hitReceiver != null ? _hitReceiver.CurrentHealthNormalized : 1f;

        // Enrage (BOSS_ATTACKS 8, owner 2026-12-06): fight time counts in this physics step after the
        // arrival, so a pause or a menu that stops time stops it too. Only the host runs a boss.
        // shortcut: not saved, a Continue starts the count again; save it if Continues mid-boss matter.
        public float FightSeconds { get; private set; }

        public bool IsEnraged { get; private set; }

        public float EnrageDamageMultiplier => IsEnraged ? BossSignatureMath.EnrageDamageMultiplier : 1f;

        private float AttackRate => IsEnraged ? BossSignatureMath.EnrageAttackRateMultiplier : 1f;

        public BossRewardData BossRewardData => _bossData != null ? _bossData.BossRewardData : null;

        public void Initialize(BossData bossData, Transform playerTarget, Transform coreTarget, CombatProjectile projectilePrototype, Transform projectileParent, EnemyPool enemyPool, int restoredPhaseIndex)
        {
            _bossData = bossData;
            _playerTarget = playerTarget;
            _coreTarget = coreTarget;
            _projectilePrototype = projectilePrototype;
            _projectileParent = projectileParent;
            _enemyPool = enemyPool;
            _attackCooldownTimer = 0f;
            // The next stage's boss reuses this component: a windup the last one died in must not go on at its old place.
            _attackWindupTimer = 0f;
            _targetSwapTimer = 1.8f;
            _preferPlayerTarget = true;
            _engageDelayTimer = BossEngageDelaySeconds;
            FightSeconds = 0f;
            IsEnraged = false;

            EnsureComponents();

            if (_hitReceiver != null && _bossData != null)
            {
                _hitReceiver.InitializeRuntime(_bossData.CombatTargetData, _bossData.HitReactionData, _bossData.StatusDefinitions, DebugHealthMultiplier * Heartforge.Gameplay.Waves.EndlessRules.CurrentHealthMultiplier * Heartforge.Gameplay.Waves.HeatRules.BossHealthMultiplier, true, _bossData.Sprite != null ? Color.white : _bossData.DebugColor);

                // Owner 2026-12-14 (was 90 % less from every tower since 2026-09-22): the Ballista
                // hits a boss in full, every other tower at 35 %, so the player's own build still
                // decides the fight but a boss-aimed tower choice counts.
                _hitReceiver.SetTowerDamageMultiplier(0.35f);
            }

            _projectilePool = _projectileParent != null ? new ProjectilePool(_projectileParent) : null;
            _tintOverride = null;
            _signature = gameObject.GetOrAdd<BossSignatureRunner>();
            _signature.Initialize(this, playerTarget, coreTarget, projectilePrototype, projectileParent, enemyPool);
            _helperPhaseTriggered = _bossData != null && _bossData.Phases != null ? new bool[_bossData.Phases.Length] : Array.Empty<bool>();
            _helpers.Clear();
            _currentPhaseIndex = Mathf.Clamp(restoredPhaseIndex, 0, Mathf.Max(0, (_bossData != null && _bossData.Phases != null ? _bossData.Phases.Length : 1) - 1));
            TriggerPhase(_currentPhaseIndex);
        }

        private void OnEnable()
        {
            CombatEvents.DamageTaken += OnDamageTaken;
            CombatEvents.CombatantDied += OnCombatantDied;
        }

        private void OnDisable()
        {
            CombatEvents.DamageTaken -= OnDamageTaken;
            CombatEvents.CombatantDied -= OnCombatantDied;
            HideShapeTelegraph();
        }

        private void OnDestroy()
        {
            if (_shapeTelegraphRenderer != null)
            {
                Destroy(_shapeTelegraphRenderer.gameObject);
            }
        }

        private void FixedUpdate()
        {
            if (_bossData == null || _rigidbody2D == null || !IsAlive)
            {
                return;
            }

            if (_engageDelayTimer > 0f)
            {
                // Q35: the boss's arrival line is part of its arrival - it engages once both are done.
                if (!(Heartforge.Story.StoryDirector.HoldsBossArrival && _engageDelayTimer <= BossLineHoldFloor))
                {
                    _engageDelayTimer = Mathf.Max(0f, _engageDelayTimer - Time.fixedDeltaTime);
                }

                _rigidbody2D.linearVelocity = Vector2.zero;
                ApplyMaterialisation();
                return;
            }

            if (_isMaterialising)
            {
                EndMaterialisation();
            }

            TickEnrage();
            TickHelpers();
            _attackCooldownTimer = Mathf.Max(0f, _attackCooldownTimer - Time.fixedDeltaTime * AttackRate);
            _targetSwapTimer = Mathf.Max(0f, _targetSwapTimer - Time.fixedDeltaTime);

            if (_targetSwapTimer <= 0f)
            {
                _preferPlayerTarget = !_preferPlayerTarget;
                _targetSwapTimer = 1.8f;
            }

            var phase = ResolvePhase();
            var attackPattern = phase != null ? phase.AttackPatternData : null;

            if (_signature != null)
            {
                _signature.Tick(phase, attackPattern, Time.fixedDeltaTime * AttackRate);

                // Forge Charge and Containment Beam move (or hold) the boss themselves.
                if (_signature.ControlsMovement)
                {
                    CancelBaseWindup();
                    return;
                }
            }

            var target = ResolvePrimaryTarget(attackPattern);
            var secondaryTarget = ResolveSecondaryTarget(target);

            if (target == null)
            {
                _rigidbody2D.linearVelocity = Vector2.zero;
                return;
            }

            var direction = (Vector2)target.position - _rigidbody2D.position;
            var distance = direction.magnitude;
            var preferredDistance = attackPattern != null ? attackPattern.PreferredDistance : 3.5f;

            if (distance > preferredDistance * 0.55f)
            {
                _rigidbody2D.linearVelocity = direction.normalized * (_bossData.MoveSpeed * 1.15f);
            }
            else
            {
                var strafeDirection = new Vector2(-direction.y, direction.x).normalized;
                _rigidbody2D.linearVelocity = strafeDirection * (_bossData.MoveSpeed * 0.35f);
            }

            KeepOffBlockedFloor();

            if (_signature != null && _signature.SuppressesBaseAttack)
            {
                CancelBaseWindup();
            }
            else if (attackPattern != null && (distance <= attackPattern.AttackRange || _attackWindupTimer > 0f))
            {
                TryFireProjectiles(target, secondaryTarget, attackPattern);
            }

            // R2.8 (owner 2026-12-22): the boss stands still while a Volley winds up, so the field hits
            // where it was shown; walking, it carried the field after a player who stepped out.
            // R1 (0.4.3): a Ring and a Spiral too.
            if (_attackWindupTimer > 0f && attackPattern != null && StandsForWindup(attackPattern.AttackShape))
            {
                _rigidbody2D.linearVelocity = Vector2.zero;
            }
        }

        private static bool StandsForWindup(BossAttackShape shape)
        {
            return shape == BossAttackShape.Volley || shape == BossAttackShape.Ring || shape == BossAttackShape.Spiral;
        }

        private Vector2 FieldOrigin(BossAttackShape shape) => StandsForWindup(shape) ? _windupOrigin : (Vector2)transform.position;

        private void TickEnrage()
        {
            FightSeconds += Time.fixedDeltaTime;

            if (IsEnraged || !BossSignatureMath.IsEnraged(FightSeconds))
            {
                return;
            }

            IsEnraged = true;
            Debug.Log("[Boss] ENRAGE " + BossName + " after " + FightSeconds.ToString("0") + " s of fight, hp " + CurrentHealthNormalized.ToString("0.00")
                + ": damage x" + BossSignatureMath.EnrageDamageMultiplier + ", attack rate x" + BossSignatureMath.EnrageAttackRateMultiplier);
            BossEvents.RaiseBossEnraged();

            if (Heartforge.Gameplay.Coop.Online.NetSession.IsHost && Heartforge.Gameplay.Coop.Online.NetAvatar.Local != null)
            {
                Heartforge.Gameplay.Coop.Online.NetAvatar.Local.BossEnragedRpc();
            }
        }

        private void CancelBaseWindup()
        {
            if (_attackWindupTimer <= 0f)
            {
                return;
            }

            _attackWindupTimer = 0f;
            ResetTelegraphColor();
            HideShapeTelegraph();
        }

        // Echoes wears the earlier boss's colour, a staggered boss glows; null returns to normal.
        public void SetTintOverride(Color? tint)
        {
            _tintOverride = tint;

            if (_attackWindupTimer <= 0f)
            {
                ResetTelegraphColor();
            }
        }

        private void OnDamageTaken(DamageEventArgs eventArgs)
        {
            if (eventArgs.Target != gameObject || _bossData == null || _bossData.Phases == null)
            {
                return;
            }

            var nextPhaseIndex = _currentPhaseIndex + 1;

            if (nextPhaseIndex >= _bossData.Phases.Length)
            {
                return;
            }

            var nextPhase = _bossData.Phases[nextPhaseIndex];

            if (nextPhase != null && CurrentHealthNormalized <= nextPhase.TriggerHealthNormalized)
            {
                TriggerPhase(nextPhaseIndex);
            }
        }

        private void OnCombatantDied(DeathEventArgs eventArgs)
        {
            if (eventArgs.Victim != gameObject || _rigidbody2D == null)
            {
                return;
            }

            _rigidbody2D.linearVelocity = Vector2.zero;
            gameObject.SetActive(false);
        }

        private void TriggerPhase(int phaseIndex)
        {
            _attackLabel = null;

            _currentPhaseIndex = Mathf.Clamp(phaseIndex, 0, Mathf.Max(0, (_bossData != null && _bossData.Phases != null ? _bossData.Phases.Length : 1) - 1));

            // The phase's helpers come on the first engaged step (TickHelpers), not during the arrival
            // scene, where the camera is on the boss and they would reach the player unseen.
            _phaseSeconds = 0f;
            _lastReinforceAt = 0f;
            _reinforceStep = 0;
            PhaseChanged?.Invoke(_currentPhaseIndex);
        }

        private void TickHelpers()
        {
            // WaveManager clears the encounter when the run is lost or ended: the fail screen leaves the arena running.
            if (_enemyPool == null || !BossEncounterState.IsActive)
            {
                return;
            }

            var phase = ResolvePhase();

            if (phase == null)
            {
                return;
            }

            if (_helperPhaseTriggered.Length > _currentPhaseIndex && !_helperPhaseTriggered[_currentPhaseIndex])
            {
                _helperPhaseTriggered[_currentPhaseIndex] = true;
                SpawnPhaseHelpers(phase);
            }

            _phaseSeconds += Time.fixedDeltaTime;
            _helpers.RemoveAll(helper => helper == null || !helper.gameObject.activeSelf || !helper.IsAlive);
            var groups = phase.ReinforcementGroups;

            if (groups == null || groups.Length == 0
                || !BossReinforcementRules.ShouldSpawn(_phaseSeconds, _lastReinforceAt, phase.ReinforcementIntervalSeconds, IsEnraged, _helpers.Count, phase.ReinforcementCap))
            {
                return;
            }

            _lastReinforceAt = _phaseSeconds;
            var group = groups[BossReinforcementRules.NextGroupIndex(_reinforceStep++, groups.Length)];
            var spawned = SpawnGroup(group, 0, true);
            Debug.Log("[Boss] REINFORCE t=" + _phaseSeconds.ToString("0") + " group=" + (group != null ? group.name : "none")
                + " spawned=" + spawned + " alive=" + _helpers.Count + (spawned > 0 && PlayerTarget != null
                    ? " at=" + (Vector2)_helpers[_helpers.Count - 1].transform.position + " fromPlayer=" + Vector2.Distance(_helpers[_helpers.Count - 1].transform.position, PlayerTarget.position).ToString("0.0")
                    : string.Empty));
            AnnounceHelpers(spawned);
        }

        private void SpawnPhaseHelpers(BossPhaseData phase)
        {
            _phaseSpawnAngleOffsetDegrees = UnityEngine.Random.Range(0f, 360f);
            var helperGroups = phase.HelperSpawnGroups;
            var spawned = 0;

            for (var groupIndex = 0; helperGroups != null && groupIndex < helperGroups.Length; groupIndex++)
            {
                spawned += SpawnGroup(helperGroups[groupIndex], groupIndex, false);
            }

            if (spawned > 0)
            {
                Debug.Log("[Boss] HELPERS phase=" + (_currentPhaseIndex + 1) + " spawned=" + spawned);
                AnnounceHelpers(spawned);
            }
        }

        // Phase-start helpers stand around the boss; reinforcements walk in from the open gate
        // farthest from the player (around the boss when there is no layout). Counts scale with co-op.
        private int SpawnGroup(SpawnGroupData group, int groupIndex, bool atGate)
        {
            if (group == null || group.EnemyData == null)
            {
                return 0;
            }

            var count = BossReinforcementRules.ScaledCount(group.Count, Heartforge.Gameplay.Coop.CoopRules.CountMultiplier);
            var player = PlayerTarget;

            for (var spawnIndex = 0; spawnIndex < count; spawnIndex++)
            {
                var enemy = _enemyPool.Get();
                var gateSpawn = atGate && player != null ? ArenaLayoutRuntime.FarthestOpenGateSpawn(player.position) : null;

                // The only open gate can be the one the player stands in; then around the boss, as without a layout.
                // shortcut: checks the player nearest the boss only, check every co-op player if a guest gets spawned on.
                enemy.transform.position = gateSpawn is Vector2 gate && (gate - (Vector2)player.position).sqrMagnitude >= HelperMinPlayerDistance * HelperMinPlayerDistance ? (Vector3)gate : transform.position + (Vector3)ResolveHelperOffset(groupIndex, spawnIndex);
                enemy.Initialize(group.EnemyData, group.EliteModifierData, _playerTarget, _coreTarget, _projectilePrototype, _projectileParent);
                _helpers.Add(enemy);
            }

            return count;
        }

        private static void AnnounceHelpers(int spawned)
        {
            if (spawned <= 0)
            {
                return;
            }

            BossEvents.RaiseBossHelpersCalled();

            if (Heartforge.Gameplay.Coop.Online.NetSession.IsHost && Heartforge.Gameplay.Coop.Online.NetAvatar.Local != null)
            {
                Heartforge.Gameplay.Coop.Online.NetAvatar.Local.BossHelpersCalledRpc();
            }
        }

        private void TryFireProjectiles(Transform primaryTarget, Transform secondaryTarget, BossAttackPatternData attackPattern)
        {
            if (_projectilePrototype == null || _projectilePool == null || attackPattern == null || attackPattern.ProjectileData == null)
            {
                return;
            }

            // The aim is locked when the windup starts (0.2.5): since the marked field itself hits, a
            // telegraph that kept re-aiming would follow the player and could only be escaped by
            // distance. Locked, the whole windup is the window to step out of the mark.
            if (_attackWindupTimer > 0f)
            {
                var windupSeconds = attackPattern.WindupSeconds;
                _attackWindupTimer = Mathf.Max(0f, _attackWindupTimer - Time.fixedDeltaTime);
                var windupProgress = windupSeconds > Mathf.Epsilon ? 1f - (_attackWindupTimer / windupSeconds) : 1f;
                ApplyAttackTelegraphColor(windupProgress);
                UpdateShapeTelegraph(attackPattern, primaryTarget, windupProgress);

                if (_attackWindupTimer > 0f)
                {
                    return;
                }

                FireLockedBurst(primaryTarget, secondaryTarget, attackPattern);
                ResetTelegraphColor();
                HideShapeTelegraph();
                return;
            }

            if (_attackCooldownTimer > 0f)
            {
                return;
            }

            _windupOrigin = transform.position;

            if (attackPattern.WindupSeconds <= Mathf.Epsilon)
            {
                FireLockedBurst(primaryTarget, secondaryTarget, attackPattern);
                return;
            }

            _attackWindupTimer = attackPattern.WindupSeconds;
            _windupAim = primaryTarget != null ? (Vector2)primaryTarget.position - _rigidbody2D.position : Vector2.zero;
            _windupAim = _windupAim.sqrMagnitude > 0.0001f ? _windupAim.normalized : Vector2.zero;
            ApplyAttackTelegraphColor(0f);
            HeavyAttackStarted?.Invoke(_currentPhaseIndex);
        }

        private void FireLockedBurst(Transform primaryTarget, Transform secondaryTarget, BossAttackPatternData attackPattern)
        {
            var didFire = false;

            if (primaryTarget != null)
            {
                var direction = _windupAim != Vector2.zero ? _windupAim : ((Vector2)primaryTarget.position - _rigidbody2D.position).normalized;
                _windupAim = Vector2.zero;
                var marked = HitMarkedField(direction, attackPattern);
                FireProjectileBurst(direction, attackPattern.ProjectileCount, attackPattern.SpreadAngleDegrees, attackPattern, marked);
                didFire = true;
            }

            if (secondaryTarget != null)
            {
                var secondaryDirection = ((Vector2)secondaryTarget.position - _rigidbody2D.position);

                if (secondaryDirection.sqrMagnitude > Mathf.Epsilon)
                {
                    FireProjectileBurst(secondaryDirection.normalized, 1, 0f, attackPattern);
                    didFire = true;
                }
            }

            if (didFire)
            {
                _attackCooldownTimer = attackPattern.FireIntervalSeconds;
            }
        }

        private void ApplyAttackTelegraphColor(float progress)
        {
            if (_spriteRenderer == null)
            {
                return;
            }

            _spriteRenderer.color = Color.Lerp(ResolveIdleColor(), BossAttackWarningColor, Mathf.Clamp01(progress));
        }

        private void UpdateShapeTelegraph(BossAttackPatternData attackPattern, Transform primaryTarget, float progress)
        {
            var shape = attackPattern != null ? attackPattern.AttackShape : BossAttackShape.Fan;
            var sprite = ResolveShapeTelegraphSprite(shape);

            if (sprite == null)
            {
                HideShapeTelegraph();
                return;
            }

            var renderer = EnsureShapeTelegraphRenderer();
            renderer.sprite = sprite;
            renderer.gameObject.SetActive(true);

            var origin = FieldOrigin(shape);
            var direction = _windupAim != Vector2.zero ? _windupAim : primaryTarget != null ? (Vector2)primaryTarget.position - origin : Vector2.down;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.down;
            var angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            var spriteSize = sprite.bounds.size;
            var telegraphTransform = renderer.transform;

            // Fades in over the wind-up, so the moment of firing is readable from the art alone. Drawn at
            // its full size from the start: a ring that grew showed a way out that was not there (R1, 0.4.3).
            var alpha = Mathf.Lerp(0.25f, 0.85f, Mathf.Clamp01(progress));
            renderer.color = new Color(1f, 1f, 1f, alpha);

            switch (shape)
            {
                case BossAttackShape.Lance:
                {
                    // The lance art runs corner to corner at 45 degrees, base bottom-left.
                    var diagonal = Mathf.Sqrt(spriteSize.x * spriteSize.x + spriteSize.y * spriteSize.y);
                    var scale = diagonal > Mathf.Epsilon ? LanceTelegraphLength / diagonal : 1f;
                    telegraphTransform.position = origin + direction * (LanceTelegraphLength * 0.5f);
                    telegraphTransform.rotation = Quaternion.Euler(0f, 0f, angle - 45f);
                    telegraphTransform.localScale = new Vector3(scale, scale, 1f);
                    break;
                }
                case BossAttackShape.Volley:
                {
                    // Lanes run along the art's x axis, which is the firing direction. Its height is stretched to the
                    // wall's real width (as the hit test measures it), so the ends shown are the ends that hit
                    // (Asset 98b, 2026-12-15, is 16:9 and would otherwise show a 3 m wall for a 5-7 m one).
                    var scale = spriteSize.x > Mathf.Epsilon ? VolleyTelegraphDepth / spriteSize.x : 1f;
                    var wallWidth = 2f * VolleyFieldHalfWidth(attackPattern);
                    var scaleY = spriteSize.y > Mathf.Epsilon ? wallWidth / spriteSize.y : scale;
                    telegraphTransform.position = origin + direction * (VolleyTelegraphDepth * 0.5f);
                    telegraphTransform.rotation = Quaternion.Euler(0f, 0f, angle);
                    telegraphTransform.localScale = new Vector3(scale, scaleY, 1f);
                    break;
                }
                default:
                {
                    var scale = spriteSize.x > Mathf.Epsilon ? RingFieldRadius * 2f / (spriteSize.x * RingArtFill) : 1f;
                    telegraphTransform.position = origin;
                    telegraphTransform.rotation = Quaternion.Euler(0f, 0f, shape == BossAttackShape.Spiral ? _spiralOffsetDegrees : 0f);
                    telegraphTransform.localScale = new Vector3(scale, scale, 1f);
                    break;
                }
            }
        }

        // Fan has no dedicated art: its cone is already legible from the boss facing the player,
        // and a wrong-shaped telegraph is worse than none.
        private Sprite ResolveShapeTelegraphSprite(BossAttackShape shape)
        {
            switch (shape)
            {
                case BossAttackShape.Ring:
                case BossAttackShape.Spiral:
                    return _ringTelegraphSprite != null ? _ringTelegraphSprite : (_ringTelegraphSprite = DebugSpriteFactory.LoadProjectSprite(RingTelegraphPath));
                case BossAttackShape.Lance:
                    return _lanceTelegraphSprite != null ? _lanceTelegraphSprite : (_lanceTelegraphSprite = DebugSpriteFactory.LoadProjectSprite(LanceTelegraphPath));
                case BossAttackShape.Volley:
                    return _volleyTelegraphSprite != null ? _volleyTelegraphSprite : (_volleyTelegraphSprite = DebugSpriteFactory.LoadProjectSprite(VolleyTelegraphPath));
                default:
                    return null;
            }
        }

        private SpriteRenderer EnsureShapeTelegraphRenderer()
        {
            if (_shapeTelegraphRenderer != null)
            {
                return _shapeTelegraphRenderer;
            }

            var telegraphObject = new GameObject("BossShapeTelegraph");
            telegraphObject.transform.SetParent(transform.parent, false);
            _shapeTelegraphRenderer = telegraphObject.AddComponent<SpriteRenderer>();

            // Under the boss, over the arena floor and props (-10..-6), and never under the
            // player's own projectiles (WeaponLoadout.md: telegraphs are never hidden by friendly fire).
            _shapeTelegraphRenderer.sortingOrder = (_spriteRenderer != null ? _spriteRenderer.sortingOrder : 0) - 1;
            return _shapeTelegraphRenderer;
        }

        private void HideShapeTelegraph()
        {
            if (_shapeTelegraphRenderer != null)
            {
                _shapeTelegraphRenderer.gameObject.SetActive(false);
            }
        }

        private void ResetTelegraphColor()
        {
            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = ResolveIdleColor();
            }
        }

        private Color ResolveIdleColor()
        {
            if (_tintOverride.HasValue)
            {
                return _tintOverride.Value;
            }

            return _bossData != null && _bossData.Sprite != null ? Color.white : (_bossData != null ? _bossData.DebugColor : Color.white);
        }

        // Playtest 0.2.4 (owner): "the marked field hits". A ring, lance or volley hits every player
        // standing in its telegraph once, with the attack's damage, when it fires; its shots then pass the
        // players (they still hit the Core and towers), so nobody is hit twice. The fan has no marked
        // field and stays a volley of shots. False when the shape has none.
        private const float LanceFieldHalfWidth = 0.6f;
        private const float VolleyFieldMargin = 0.5f;

        // Half the Volley's marked field across its aim: the shots abreast plus a margin each side.
        // R2.8: a player in its middle must be able to walk out of it within the windup (test pins it).
        public static float VolleyFieldHalfWidth(BossAttackPatternData attackPattern)
        {
            return (Mathf.Max(1, attackPattern.ProjectileCount) - 1) * attackPattern.VolleySpacing * 0.5f + VolleyFieldMargin;
        }

        private bool HitMarkedField(Vector2 direction, BossAttackPatternData attackPattern)
        {
            var shape = attackPattern != null ? attackPattern.AttackShape : BossAttackShape.Fan;

            if (_signature == null || (shape != BossAttackShape.Ring && shape != BossAttackShape.Spiral && shape != BossAttackShape.Lance && shape != BossAttackShape.Volley))
            {
                return false;
            }

            var origin = FieldOrigin(shape);
            var across = new Vector2(-direction.y, direction.x);
            var volleyHalfWidth = VolleyFieldHalfWidth(attackPattern);

            bool Inside(Vector2 point)
            {
                var offset = point - origin;

                switch (shape)
                {
                    case BossAttackShape.Lance:
                        return Vector2.Dot(offset, direction) is var along && along >= 0f && along <= LanceTelegraphLength
                            && Mathf.Abs(Vector2.Dot(offset, across)) <= LanceFieldHalfWidth;
                    case BossAttackShape.Volley:
                        return Vector2.Dot(offset, direction) is var depth && depth >= 0f && depth <= VolleyTelegraphDepth
                            && Mathf.Abs(Vector2.Dot(offset, across)) <= volleyHalfWidth;
                    default:
                        return offset.sqrMagnitude <= RingFieldRadius * RingFieldRadius;
                }
            }

            var struck = _signature.HitPlayersWhere(Inside, origin, attackPattern.DamageAmount * EnrageDamageMultiplier, "base " + shape);
#if UNITY_EDITOR
            var moved = ((Vector2)transform.position - _windupOrigin).magnitude;

            if (shape == BossAttackShape.Volley)
            {
                Debug.Log("[Boss] VOLLEY windup=" + attackPattern.WindupSeconds.ToString("0.00") + " moved=" + moved.ToString("0.00")
                    + " hit=" + (struck ? 1 : 0) + " halfWidth=" + volleyHalfWidth.ToString("0.00"));
            }
            else if (shape != BossAttackShape.Lance)
            {
                DebugLogRing(shape.ToString(), attackPattern.WindupSeconds, moved, RingFieldRadius, _playerTarget, struck);
            }
#endif
            return true;
        }

#if UNITY_EDITOR
        // needed = the walk from the ring's middle to its rim at P1's speed right now (slows included).
        public static void DebugLogRing(string attack, float windup, float moved, float radius, Transform player, bool struck)
        {
            var controller = player != null ? player.GetComponentInParent<Heartforge.Gameplay.Player.PlayerController>() : null;
            Debug.Log("[Boss] RING attack=" + attack + " windup=" + windup.ToString("0.00") + " moved=" + moved.ToString("0.00") + " radius=" + radius.ToString("0.00")
                + " needed=" + (controller != null ? (radius / Mathf.Max(0.01f, controller.CurrentMoveSpeed)).ToString("0.00") : "?") + " hit=" + (struck ? 1 : 0));
        }
#endif

        private void FireProjectileBurst(Vector2 direction, int projectileCount, float spreadAngleDegrees, BossAttackPatternData attackPattern, bool sparePlayers = false)
        {
            if (_projectilePrototype == null || _projectilePool == null || attackPattern == null || attackPattern.ProjectileData == null)
            {
                return;
            }

            projectileCount = Mathf.Max(1, projectileCount);

            // A full ring divides by count, not count - 1: dividing by count - 1 puts the first
            // and last shot on the same bearing, leaving a doubled shot and a gap opposite it.
            // Same correction the AreaControl enemy needed.
            var shape = attackPattern.AttackShape;
            var isRing = shape == BossAttackShape.Ring;
            var effectiveSpread = isRing ? 360f : spreadAngleDegrees;
            var startAngle = isRing ? 0f : -effectiveSpread * 0.5f;
            var angleStep = isRing
                ? effectiveSpread / projectileCount
                : (projectileCount > 1 ? effectiveSpread / (projectileCount - 1) : 0f);

            if (shape == BossAttackShape.Spiral)
            {
                // Accumulated across volleys, so consecutive bursts sweep rather than repeat.
                _spiralOffsetDegrees += attackPattern.SpiralStepDegrees;
                startAngle += _spiralOffsetDegrees;
            }

            // Lance puts every shot on one bearing; the spread collapses to zero and the shots
            // are separated in space along the firing line instead.
            if (shape == BossAttackShape.Lance)
            {
                startAngle = 0f;
                angleStep = 0f;
            }

            var perpendicular = new Vector2(-direction.y, direction.x);

            for (var index = 0; index < projectileCount; index++)
            {
                var shotDirection = CombatMath.Rotate(direction, startAngle + angleStep * index);
                var projectile = _projectilePool.Get(_projectilePrototype);
                var damageContext = new DamageContext(DamageSourceType.Enemy, DamageKind.Direct, attackPattern.DamageAmount * EnrageDamageMultiplier, transform.position, shotDirection, null);
                // Volley fans out in space rather than in angle: parallel shots abreast, which
                // reads as a wall to dodge around instead of a cone to step out of. Lance
                // staggers along the firing line so the shots arrive as a stream.
                var spawnPosition = (Vector2)transform.position;

                if (shape == BossAttackShape.Volley)
                {
                    var offset = (index - (projectileCount - 1) * 0.5f) * attackPattern.VolleySpacing;
                    spawnPosition += perpendicular * offset;
                }
                else if (shape == BossAttackShape.Lance)
                {
                    spawnPosition += direction * (index * attackPattern.VolleySpacing);
                }

                projectile.Launch(gameObject, attackPattern.ProjectileData, spawnPosition, shotDirection, damageContext);

                if (sparePlayers)
                {
                    projectile.SparePlayers();
                }

                if (_signature != null)
                {
                    _signature.OnBaseShot(spawnPosition, shotDirection);
                }
            }

            if (_signature != null)
            {
                _signature.OnBaseBurstEnd();
            }
        }

        // Co-op (MULTIPLAYER step 1): the nearest living player; P1 in a solo run.
        private Transform PlayerTarget => Heartforge.Gameplay.Coop.CoopPlayers.NearestAlive(transform.position, _playerTarget);

        private Transform ResolvePrimaryTarget(BossAttackPatternData attackPattern)
        {
            var player = PlayerTarget;

            if (player == null)
            {
                return _coreTarget;
            }

            if (_coreTarget == null)
            {
                return player;
            }

            var playerDistance = Vector2.Distance(transform.position, player.position);
            var coreDistance = Vector2.Distance(transform.position, _coreTarget.position);

            if (Mathf.Abs(playerDistance - coreDistance) > 1.25f)
            {
                return playerDistance < coreDistance ? player : _coreTarget;
            }

            if (attackPattern != null && attackPattern.TrackPlayer)
            {
                return _preferPlayerTarget ? player : _coreTarget;
            }

            return _preferPlayerTarget ? _coreTarget : player;
        }

        private Transform ResolveSecondaryTarget(Transform primaryTarget)
        {
            if (primaryTarget == null)
            {
                return null;
            }

            var player = PlayerTarget;

            if (primaryTarget == _coreTarget)
            {
                return player;
            }

            if (primaryTarget == player || primaryTarget.GetComponent<Heartforge.Gameplay.Combat.PlayerCombatController>() != null)
            {
                return _coreTarget;
            }

            return _coreTarget != null ? _coreTarget : player;
        }

        private BossPhaseData ResolvePhase()
        {
            if (_bossData == null || _bossData.Phases == null || _bossData.Phases.Length == 0)
            {
                return null;
            }

            return _bossData.Phases[Mathf.Clamp(_currentPhaseIndex, 0, _bossData.Phases.Length - 1)];
        }

        // The 2 s arrival warning (2026-09-25): the boss exists and is visible, but does not move
        // or attack until the delay has run, matching the wave-start spawn delay.
        public void SetSpawnDelay(float seconds)
        {
            // Reuses the existing engage delay rather than adding a second timer: it already holds
            // the boss still and silent, which is exactly the warning window.
            _engageDelayTimer = Mathf.Max(_engageDelayTimer, seconds);
            BeginMaterialisation(_engageDelayTimer);
        }

        // Playtest 2026-09-28: "boss still spawns directly and can be hit - now he is just AFK for
        // 5 seconds. Make him spawn later too."
        //
        // The engage delay held the boss still but left it fully present: visible, solid, and
        // damageable. That reads as a bug rather than a warning, and it let the player open with
        // five seconds of free hits on a stationary target. During the delay the boss is now an
        // arrival rather than a statue - intangible, fading up from nothing and settling to its
        // real size - so the window tells the truth about what it is: the boss is not here yet.
        private bool _isMaterialising;
        private Collider2D[] _bossColliders;

        // Playtest 0.2.4: the Stage 2 boss walked over the landmark. Its body is kinematic (the hit
        // receiver's), so nothing physical stops it: a step that would end on blocked floor keeps only
        // the part of the move along the obstacle, or none.
        private const float BossFloorMargin = 0.6f;

        private void KeepOffBlockedFloor()
        {
            var velocity = _rigidbody2D.linearVelocity;
            var position = _rigidbody2D.position;
            var lookAhead = Mathf.Max(Time.fixedDeltaTime, 0.1f);

            if (velocity.sqrMagnitude < 1e-6f || Heartforge.Gameplay.Shared.ArenaLayoutRuntime.IsOpenFloor(position + velocity * lookAhead, BossFloorMargin))
            {
                return;
            }

            var alongX = new Vector2(velocity.x, 0f);
            var alongY = new Vector2(0f, velocity.y);
            _rigidbody2D.linearVelocity = Heartforge.Gameplay.Shared.ArenaLayoutRuntime.IsOpenFloor(position + alongX * lookAhead, BossFloorMargin) ? alongX
                : Heartforge.Gameplay.Shared.ArenaLayoutRuntime.IsOpenFloor(position + alongY * lookAhead, BossFloorMargin) ? alongY
                : Vector2.zero;
        }

        private const float BossLineHoldFloor = 0.05f;

        // A skipped arrival scene (BossIntroDirector) moves the landing forward.
        public void ShortenSpawnDelay(float seconds)
        {
            if (seconds > 0f && _engageDelayTimer > 0f)
            {
                _engageDelayTimer = Mathf.Max(0f, _engageDelayTimer - seconds);
                ApplyMaterialisation();
            }
        }

        // The boss is fully visible at this share of the window - the landing in its arrival scene
        // (BossIntroDirector, 3.4 s of 5 s) - and stays intangible and still for the rest.
        private const float MaterialiseVisibleShare = 0.68f;
        private float _materialiseDuration = 1f;
        private Vector3 _materialiseBaseScale = Vector3.one;

        private void BeginMaterialisation(float seconds)
        {
            if (seconds <= 0f)
            {
                return;
            }

            _isMaterialising = true;
            _materialiseDuration = seconds;
            _materialiseBaseScale = transform.localScale;
            _bossColliders = GetComponentsInChildren<Collider2D>(true);

            for (var index = 0; index < _bossColliders.Length; index++)
            {
                if (_bossColliders[index] != null)
                {
                    _bossColliders[index].enabled = false;
                }
            }

            ApplyMaterialisation();
        }

        private void ApplyMaterialisation()
        {
            if (!_isMaterialising || _spriteRenderer == null)
            {
                return;
            }

            // 0 at the start of the window, 1 at the landing.
            var progress = Mathf.Clamp01((1f - _engageDelayTimer / Mathf.Max(0.01f, _materialiseDuration)) / MaterialiseVisibleShare);
            var color = _spriteRenderer.color;
            _spriteRenderer.color = new Color(color.r, color.g, color.b, Mathf.Lerp(0.05f, 1f, progress * progress));
            transform.localScale = _materialiseBaseScale * Mathf.Lerp(0.72f, 1f, progress);
        }

        private void EndMaterialisation()
        {
            _isMaterialising = false;
            transform.localScale = _materialiseBaseScale;

            if (_spriteRenderer != null)
            {
                var color = _spriteRenderer.color;
                _spriteRenderer.color = new Color(color.r, color.g, color.b, 1f);
            }

            if (_bossColliders == null)
            {
                return;
            }

            for (var index = 0; index < _bossColliders.Length; index++)
            {
                if (_bossColliders[index] != null)
                {
                    _bossColliders[index].enabled = true;
                }
            }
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

            // Several Boss_StageN.asset's serialized _sprite guids point at the wrong (often
            // boss_stage1_topdown.png's own) sprite - same "sprite reference silently broke" class
            // of bug as Mortar/Sentinel towers elsewhere in this project - so BossId is resolved
            // against its known art path first and loads that directly instead of trusting the
            // asset reference. Falls through to the asset's own _sprite for any future boss that
            // isn't in this table and does have a correctly wired reference.
            var sprite = ResolveBossIdSpritePath(_bossData != null ? _bossData.BossId : null) is string bossSpritePath
                ? Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(bossSpritePath)
                : (_bossData != null ? _bossData.Sprite : null);

            if (sprite != null)
            {
                _spriteRenderer.sprite = sprite;
                var targetSize = _bossData != null && _bossData.CombatTargetData != null ? _bossData.CombatTargetData.Size * 1.8f : new Vector2(2.4f, 2.4f);
                Heartforge.Gameplay.Shared.DebugSpriteFactory.FitTransformToSprite(transform, sprite, targetSize);
            }
            else if (_spriteRenderer.sprite == null)
            {
                _spriteRenderer.sprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.CreateSquare(32f);
            }
        }

        private static string ResolveBossIdSpritePath(string bossId)
        {
            switch (bossId)
            {
                case "boss_stage1":
                    return BossStage1SpritePath;
                case "boss_stage2":
                    return BossStage2SpritePath;
                case "boss_stage3":
                    return BossStage3SpritePath;
                case "boss_stage4":
                    return BossStage4SpritePath;
                case "boss_stage5":
                    return BossStage5SpritePath;
                default:
                    return null;
            }
        }

        // Phase helpers used to land on a fixed lattice around the boss - group 0 always at
        // 0 degrees, each extra helper exactly 30 degrees further round, always 1.6 units out -
        // so every phase change produced the same picture and the same safe gap. Same treatment
        // as the regular wave spawn fan: keep the deterministic arc as the skeleton so helpers
        // still arrive spread out rather than clumped, and jitter the angle and radius so the
        // arrangement is never twice the same.
        //
        // _phaseSpawnAngleOffsetDegrees is rolled once per phase, not per helper, so a single
        // phase's helpers stay evenly spaced relative to each other while the whole ring sits
        // somewhere new.
        private Vector2 ResolveHelperOffset(int groupIndex, int spawnIndex)
        {
            var jitterDegrees = UnityEngine.Random.Range(-HelperAngleJitterDegrees, HelperAngleJitterDegrees);
            var angle = (groupIndex * 90f + spawnIndex * 30f + _phaseSpawnAngleOffsetDegrees + jitterDegrees) * Mathf.Deg2Rad;
            var radius = UnityEngine.Random.Range(HelperMinRadius, HelperMaxRadius);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

    }
}