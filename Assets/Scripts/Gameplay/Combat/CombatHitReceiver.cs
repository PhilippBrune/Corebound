using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    public sealed class CombatHitReceiver : MonoBehaviour, ICombatHitReceiver
    {
        // Well-known name of the Core's hit-receiver GameObject, authored by WaveManager and
        // looked up by name from several unrelated systems (camera shake, HUD, save/persistence,
        // arena art). Centralized here so those lookups can't silently drift apart.
        public const string CoreAnchorObjectName = "CoreAnchor";

        // This receiver is shared by the Core and by every enemy, so god mode has to tell them
        // apart: vetoing damage for all of them would make enemies unkillable too.
        private bool IsCoreReceiver => gameObject.name == CoreAnchorObjectName;

        // R1.5: an enemy's hit or status tick on the Core between fights is dropped (WaveManager.CoreSheltered).
        public static bool CoreIgnores(bool isCore, DamageSourceType source, bool coreSheltered) =>
            isCore && coreSheltered && source == DamageSourceType.Enemy;

#if UNITY_EDITOR
        // The autopilot's SUMMARY `coreHitsIgnored=`: what would have hit the Core after a won fight.
        public static int DebugCoreHitsIgnored;
#endif

        private static void NoteCoreHitIgnored(GameObject source, DamageContext hit)
        {
#if UNITY_EDITOR
            DebugCoreHitsIgnored++;
            Debug.Log("[Core] ignored an enemy " + hit.DamageKind + " hit of " + hit.Amount.ToString("0.0") + " between fights from "
                + (source != null ? source.name : "?") + " (" + hit.SourceId + ")");
#endif
        }

        [SerializeField] private CombatTargetData _targetData;
        [SerializeField] private HitReactionData _hitReactionData;
        [SerializeField] private StatusEffectData[] _statusDefinitions;

        private readonly Dictionary<StatusEffectType, StatusEffectRuntime> _activeStatuses = new Dictionary<StatusEffectType, StatusEffectRuntime>();

        // Who started each status (playtest 2026-12-09, C2): its ticks are booked to that tower or weapon
        // slot, not to the player's last weapon. Missing for a status from the arena.
        private readonly Dictionary<StatusEffectType, DamageContext> _statusSources = new Dictionary<StatusEffectType, DamageContext>();

        private HealthRuntime _healthRuntime;
        private SpriteRenderer _spriteRenderer;
        private BoxCollider2D _boxCollider2D;
        private float _flashTimer;
        private Color _baseColor;

        // The alive colour before the death tint, for the death ghost (EnemyDeathGhosts).
        public Color RestColor => _baseColor;
        private float _runtimeMaxHealthMultiplier = 1f;
        private bool _hasAliveColorOverride;
        private Color _aliveColorOverride;
        private bool _rejectPlayerAndTowerDamage;
        private float _towerDamageMultiplier = 1f;

        // Bosses set this; nothing else changes it. The Ballista is exempt (BossTowerHitShare).
        public void SetTowerDamageMultiplier(float value)
        {
            _towerDamageMultiplier = Mathf.Clamp01(value);
        }

        public const string BallistaTowerId = "tower_ballista";

        // Owner 2026-12-14: the Ballista is the boss tower ("Reliable damage on Bruisers and bosses")
        // and hits a boss in full; every other tower hits at the boss's reduced share. A tower's hits,
        // splash and status sources all carry its TowerId as SourceId.
        public static float BossTowerHitShare(string towerId, float otherTowersShare)
        {
            return towerId == BallistaTowerId ? 1f : otherTowersShare;
        }

        // Forge Charge (BOSS_ATTACKS 1-P1 B): a boss that ran into a wall takes more from every source
        // while it is staggered. Never applies to the Core.
        private float _damageTakenMultiplier = 1f;

        public void SetDamageTakenMultiplier(float value)
        {
            _damageTakenMultiplier = Mathf.Max(0f, value);
        }

        // ENEMY_REWORK E4: a Warden's shield on an enemy swallows this many direct hits from the
        // player and the towers. EnemyRuntimeController drops it when the Warden dies.
        public int ShieldHits { get; set; }

        // A status from the arena rather than from a hit: Flash Freeze freezes the boss's own adds.
        public void ApplyStatusEffect(StatusEffectType effectType)
        {
            if (IsAlive)
            {
                TryApplyStatus(effectType);
            }
        }

        // Optional and unset for enemy/boss receivers - only WaveManager wires this, onto the
        // Core's receiver, via SetIncomingDamageMultiplierSource(). Read live (not cached) so a
        // mid-run relic grant applies immediately, mirroring CardService.WeaponDamageMultiplier's
        // pull-model usage elsewhere.
        private CardService _incomingDamageMultiplierSource;

        // Set by CoreGuardController while the player actively channels the Core Guard mechanic -
        // separate from _incomingDamageMultiplierSource (a build-defining relic/card effect) since
        // this one flips on and off many times per run as a moment-to-moment player action rather
        // than a persistent run modifier. Defaults to 1 (no reduction) for every receiver that isn't
        // the Core.
        private float _guardDamageMultiplier = 1f;

        public bool IsAlive => _healthRuntime != null && _healthRuntime.IsAlive;

        public float CurrentHealthNormalized => _healthRuntime != null && _healthRuntime.MaxHealth > Mathf.Epsilon
            ? _healthRuntime.CurrentHealth / _healthRuntime.MaxHealth
            : 1f;

        public float MovementSpeedMultiplier
        {
            get
            {
                if (_activeStatuses.Count == 0)
                {
                    return 1f;
                }

                var multiplier = 1f;

                foreach (var pair in _activeStatuses)
                {
                    multiplier *= pair.Value.MoveSpeedMultiplier;
                }

                return multiplier;
            }
        }

        public void InitializeRuntime(
            CombatTargetData targetData,
            HitReactionData hitReactionData,
            StatusEffectData[] statusDefinitions,
            float maxHealthMultiplier = 1f,
            bool useAliveColorOverride = false,
            Color aliveColorOverride = default,
            bool rejectPlayerAndTowerDamage = false)
        {
            _targetData = targetData;
            _hitReactionData = hitReactionData;
            _statusDefinitions = statusDefinitions;
            _runtimeMaxHealthMultiplier = Mathf.Max(0.1f, maxHealthMultiplier);
            _hasAliveColorOverride = useAliveColorOverride;
            _aliveColorOverride = aliveColorOverride;
            _rejectPlayerAndTowerDamage = rejectPlayerAndTowerDamage;
            EnsureComponents();

            if (_boxCollider2D != null)
            {
                _boxCollider2D.enabled = true;
            }

            ResetState();
        }

        public void SetIncomingDamageMultiplierSource(CardService cardService)
        {
            _incomingDamageMultiplierSource = cardService;
        }

        public void SetGuardDamageMultiplier(float multiplier)
        {
            _guardDamageMultiplier = Mathf.Clamp01(multiplier);
        }

        // True while the Core Guard is raised: a hit that lands now was blocked, and charges the
        // guard's counter-pulse (CORE_PROTECTION_FEEL C7).
        public bool IsGuardActive => _guardDamageMultiplier < 1f;

        // Restores a fraction of maximum health. Returns false when nothing could be restored -
        // a full Core, or a destroyed one - so a caller that charged for it can roll the payment
        // back rather than taking money for no effect.
        public bool TryRepairFraction(float fraction)
        {
            if (_healthRuntime == null || fraction <= 0f || !_healthRuntime.IsAlive)
            {
                return false;
            }

            // STATUS_BALANCE B: a poisoned enemy heals no more (the Stage 3 boss's Siphon).
            if (!IsCoreReceiver && IsPoisoned)
            {
                return false;
            }

            var restored = _healthRuntime.Heal(_healthRuntime.MaxHealth * fraction);

            if (restored <= 0f)
            {
                return false;
            }

            return true;
        }

        public void RestoreHealthNormalized(float normalizedHealth)
        {
            EnsureComponents();

            if (_boxCollider2D != null)
            {
                _boxCollider2D.enabled = true;
            }

            ResetState();
            _healthRuntime.SetNormalized(normalizedHealth);

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = _healthRuntime.IsAlive ? _baseColor : (_targetData != null ? _targetData.DeadColor : Color.gray);
            }
        }

        private void Awake()
        {
            EnsureComponents();
            ResetState();
        }

        private void Update()
        {
            UpdateStatuses(Time.deltaTime);
            UpdateFlash(Time.deltaTime);

            if (_markRenderer != null && _markRenderer.gameObject.activeSelf && !IsMarked)
            {
                UpdateMarkVisual();
            }
        }

        // The weapon behind the latest player hit, so a burn or freeze tick that finishes the
        // target is credited to that weapon's kill quest (2026-09-29).
        private string _lastPlayerSourceId;

        // Online (0.2.7): whose shot that was (DamageContext.RemoteOwner), carried with the source id so a
        // status kill is a friend's too.
        private ulong _lastPlayerRemoteOwner;

        public void ReceiveHit(GameObject source, DamageContext damageContext)
        {
            if (_healthRuntime == null || !_healthRuntime.IsAlive)
            {
                return;
            }

            if (_rejectPlayerAndTowerDamage && (damageContext.SourceType == DamageSourceType.Player || damageContext.SourceType == DamageSourceType.Tower))
            {
                return;
            }

            // God mode vetoes incoming damage at the source rather than healing it back, so no
            // damage event, hit reaction or Core-critical warning fires during a timed run. This
            // receiver is used by the Core and by enemies alike; the check only covers non-Player
            // sources, so the player's own shots still kill things.
            if (IsCoreReceiver && DebugGodMode.ShouldIgnoreDamage(damageContext.SourceType))
            {
                return;
            }

            if (CoreIgnores(IsCoreReceiver, damageContext.SourceType, Heartforge.Gameplay.Waves.WaveManager.CoreSheltered))
            {
                NoteCoreHitIgnored(source, damageContext);
                return;
            }

            if (ShieldHits > 0 && damageContext.DamageKind == DamageKind.Direct
                && (damageContext.SourceType == DamageSourceType.Player || damageContext.SourceType == DamageSourceType.Tower))
            {
                ShieldHits--;
#if UNITY_EDITOR
                Heartforge.Gameplay.Enemies.EnemyMarks.DebugShieldAbsorbs++;
#endif
                return;
            }

            var incomingMultiplier = (_incomingDamageMultiplierSource != null ? _incomingDamageMultiplierSource.IncomingDamageTakenMultiplier : 1f) * _guardDamageMultiplier;

            if (Heartforge.Gameplay.Coop.TeamPlay.Active)
            {
                damageContext = ApplyTeamCards(source, damageContext);
            }

            if (!IsCoreReceiver && (damageContext.SourceType == DamageSourceType.Player || damageContext.SourceType == DamageSourceType.Tower))
            {
                incomingMultiplier *= DebugGodMode.PlayerDamageMultiplier;
            }

            if (!Mathf.Approximately(incomingMultiplier, 1f))
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * incomingMultiplier);
            }

            // A boss is a build check for the player's own weapons, so towers chip at it rather than
            // grind it down (owner 2026-09-22: 90 % less). Owner 2026-12-14: the Ballista hits in
            // full, every other tower at 35 %. Set on the boss receiver only. The reduced hit also
            // sets the hit-scaled part of a status it starts.
            if (_towerDamageMultiplier < 1f && damageContext.SourceType == DamageSourceType.Tower)
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * BossTowerHitShare(damageContext.SourceId, _towerDamageMultiplier));
            }

            if (DebugGodMode.TowersSilenced && damageContext.SourceType == DamageSourceType.Tower)
            {
                damageContext = damageContext.WithAmount(0f);
            }

            // Endless: the Core takes the same growing enemy damage as the player (Q21, Q39).
            if (IsCoreReceiver && damageContext.SourceType == DamageSourceType.Enemy && Heartforge.Gameplay.Waves.EndlessRules.IsActive)
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * Heartforge.Gameplay.Waves.EndlessRules.CurrentDamageMultiplier);
            }

            // Heat 9 and co-op's scaling: enemies hit the Core harder too.
            var enemyDamageScale = Heartforge.Gameplay.Waves.HeatRules.EnemyDamageMultiplier * Heartforge.Gameplay.Coop.CoopRules.EnemyDamageMultiplier;

            if (IsCoreReceiver && damageContext.SourceType == DamageSourceType.Enemy && enemyDamageScale > 1f)
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * enemyDamageScale);
            }

            if (!IsCoreReceiver && !Mathf.Approximately(_damageTakenMultiplier, 1f))
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * _damageTakenMultiplier);
            }

            // Skill tree Executioner: the player's shots hit harder on a nearly dead enemy.
            if (!IsCoreReceiver && damageContext.SourceType == DamageSourceType.Player)
            {
                var executeMultiplier = PlayerCombatController.ResolveExecuteMultiplier(CurrentHealthNormalized);

                if (executeMultiplier > 1f)
                {
                    damageContext = damageContext.WithAmount(damageContext.Amount * executeMultiplier);
                }
            }

            // Target Painter's mark and a burn (STATUS_BALANCE B) - the enemy takes more from every
            // source, towers included; the two add up rather than multiply.
            if (!IsCoreReceiver)
            {
                damageContext = ApplyStatusAmplifiers(damageContext);
            }

            // Core Aegis, and Core Flux while it runs (ARENA_EVENTS): the Core itself takes less.
            var coreFactor = Mathf.Min(1f, RunCombatEffects.CoreDamageTakenMultiplier) * Heartforge.Gameplay.Waves.ArenaEventRuntime.CoreDamageFactor;

            if (IsCoreReceiver && coreFactor < 1f)
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * coreFactor);
                Heartforge.Gameplay.Waves.ArenaEventRuntime.NoteCoreHit();
            }

            // Custodian: while the tether holds, the Core takes less again.
            if (IsCoreReceiver && CharacterEffects.IsTethered)
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * (1f - CharacterEffects.TetherCoreReduction));
            }

            if (damageContext.SourceType == DamageSourceType.Player && !string.IsNullOrEmpty(damageContext.SourceId))
            {
                _lastPlayerSourceId = damageContext.SourceId;
                _lastPlayerRemoteOwner = damageContext.RemoteOwner;
            }

            var remainingHealth = _healthRuntime.ApplyDamage(damageContext.Amount);

            // Skill tree Last Bastion: once per stage a lethal hit leaves the Core standing.
            if (remainingHealth <= 0f && IsCoreReceiver)
            {
                var fraction = Heartforge.MetaProgression.RunProgressionSnapshot.Current.Skills[Heartforge.MetaProgression.SkillEffectTarget.CoreContingency];

                if (fraction > 0f && Heartforge.MetaProgression.RunProgressionSnapshot.Current.TryConsumeOncePerStage("skill_last_bastion"))
                {
                    _healthRuntime.Heal(_healthRuntime.MaxHealth * Mathf.Clamp01(fraction));
                    remainingHealth = _healthRuntime.CurrentHealth;
                    Heartforge.UI.NotificationPresenter.Show(Heartforge.UI.LocalizationService.Resolve("Last Bastion holds!", "Letzte Bastion hält!"));
                }
            }

            CombatEvents.RaiseDamageTaken(new DamageEventArgs(source, gameObject, damageContext, remainingHealth));

            ApplyHitFlash();

            if (damageContext.StatusEffect.HasValue)
            {
                TryApplyStatus(damageContext.StatusEffect.Value, damageContext.Amount, damageContext);
            }

            if (!IsCoreReceiver && damageContext.HitEffects != CombatHitEffects.None)
            {
                ApplyHitEffects(source, damageContext);
            }

            // Steam achievement "Bad Day": a shock arc lands on an enemy that is poisoned and
            // marked at that very moment. Shock has no lasting state, so this is the only place the
            // three meet.
            if (!IsCoreReceiver && damageContext.DamageKind == DamageKind.Shock && IsPoisoned && IsMarked)
            {
                StatusTrioLanded?.Invoke();
            }

            if (remainingHealth > 0f)
            {
                return;
            }

            HandleDeath(damageContext);
        }

        // ---- Card mechanics on hit (NEW_CARD_MECHANICS, 2026-09-29) -----------------------------

        public static event System.Action StatusTrioLanded;

        private float _markedUntil;
        private SpriteRenderer _markRenderer;
        private static readonly Collider2D[] ChainBuffer = new Collider2D[16];
        // Art_and_VFX.md's colour rules: green is healing and repair only and orange-red is Burn, so Poison
        // is acid yellow and the Target Painter mark magenta.
        private static readonly Color PoisonTint = new Color(0.85f, 0.95f, 0.3f, 1f);
        private static readonly Color MarkColor = new Color(1f, 0.35f, 0.75f, 0.9f);

        private bool IsMarked => _markedUntil > Time.time;

        private bool IsPoisoned => _activeStatuses.ContainsKey(StatusEffectType.Poison);

        private void ApplyHitEffects(GameObject source, DamageContext damageContext)
        {
            if ((damageContext.HitEffects & CombatHitEffects.Poison) != 0 && IsAlive)
            {
                TryApplyStatus(StatusEffectType.Poison, damageContext.Amount, damageContext);
            }

            if ((damageContext.HitEffects & CombatHitEffects.Burn) != 0 && IsAlive)
            {
                TryApplyStatus(StatusEffectType.Burn, damageContext.Amount, damageContext);
            }

            if ((damageContext.HitEffects & CombatHitEffects.Bleed) != 0 && IsAlive)
            {
                TryApplyStatus(StatusEffectType.Bleed, damageContext.Amount, damageContext);
            }

            if ((damageContext.HitEffects & CombatHitEffects.Vulnerable) != 0 && IsAlive)
            {
                _markedUntil = Time.time + RunCombatEffects.VulnerableSeconds;
                UpdateMarkVisual();
            }

            if ((damageContext.HitEffects & CombatHitEffects.FrostLock) != 0 && IsAlive && _enemy != null && !_isBoss)
            {
                _enemy.FrostLock();
            }

            // A chained hit never chains again - its kind is Shock.
            if ((damageContext.HitEffects & CombatHitEffects.Shock) != 0 && damageContext.DamageKind != DamageKind.Shock)
            {
                ChainShock(source, damageContext);
            }
        }

        // Arc Coil: up to ShockTargets other enemies within ShockRadius take a share of the hit.
        private static readonly List<CombatHitReceiver> ChainCandidates = new List<CombatHitReceiver>();

#if UNITY_EDITOR
        public static int DebugPoisonFirstArcs;
        public static int DebugPoisonReorders;
        // Slice 18 C1: chains that struck a third enemy (an Arc Caster crit).
        public static int DebugCritArcs;
#endif

        private void ChainShock(GameObject source, DamageContext damageContext)
        {
            // The Arc Caster's status upgrades (U3): Duration widens the arcs, Power strengthens them.
            var reach = RunCombatEffects.ShockRadius + StatusUpgrades.BonusSeconds(damageContext) * StatusUpgrades.ArcReachPerBonusSecond;
            var arcDamage = RunCombatEffects.ShockDamageFraction * damageContext.ShockDamageMultiplier * (1f + StatusUpgrades.Power(damageContext));
            var count = Physics2D.OverlapCircleNonAlloc(transform.position, reach, ChainBuffer);
            ChainCandidates.Clear();

            for (var index = 0; index < count; index++)
            {
                var receiver = ResolveHostileReceiver(ChainBuffer[index]);

                if (receiver != null && receiver != this && receiver.IsAlive)
                {
                    ChainCandidates.Add(receiver);
                }
            }

            // The Catalyst's Toxic Conduction: poisoned enemies in range are struck first.
            if (CharacterEffects.ShockSeeksPoison)
            {
#if UNITY_EDITOR
                var firstWasPoisoned = ChainCandidates.Count > 0 && ChainCandidates[0].IsPoisoned;
#endif
                CharacterEffects.PoisonedFirst(ChainCandidates, candidate => candidate.IsPoisoned);
#if UNITY_EDITOR
                if (ChainCandidates.Count > 0 && ChainCandidates[0].IsPoisoned)
                {
                    DebugPoisonFirstArcs++;
                    DebugPoisonReorders += firstWasPoisoned ? 0 : 1;
                }
#endif
            }

            var struck = 0;

            var targets = RunCombatEffects.ShockTargetsFor(damageContext);

            for (var index = 0; index < ChainCandidates.Count && struck < targets; index++)
            {
                var receiver = ChainCandidates[index];

                if (!receiver.IsAlive)
                {
                    continue;
                }

                var direction = ((Vector2)receiver.transform.position - (Vector2)transform.position).normalized;
                var chained = new DamageContext(
                    damageContext.SourceType,
                    DamageKind.Shock,
                    damageContext.Amount * arcDamage,
                    receiver.transform.position,
                    direction,
                    null,
                    false,
                    damageContext.SourceId,
                    CombatHitEffects.None,
                    damageContext.SourceSlot,
                    0f,
                    damageContext.RemoteOwner,
                    damageContext.SourceSeat);
                CombatVfxSpawner.SpawnShockArc(transform.position, receiver.transform.position);
                receiver.ReceiveHit(source, chained);
                struck++;

                // Plague Conductor: the arc carries Poison, scaled like a poison from the arc's hit.
                if (RunCombatEffects.PlagueConductor && receiver.IsAlive)
                {
                    receiver.TryApplyStatus(StatusEffectType.Poison, chained.Amount, chained);
#if UNITY_EDITOR
                    RunCombatEffects.DebugPlagueArcs++;
#endif
                }
            }
#if UNITY_EDITOR
            if (struck > RunCombatEffects.ShockTargets + RunCombatEffects.ShockExtraTargets)
            {
                DebugCritArcs++;
            }

            if (RunCombatEffects.ShockExtraTargets > 0 && struck > RunCombatEffects.ShockTargets)
            {
                RunCombatEffects.DebugLatticeArcs++;
            }
#endif
        }

        // Virulent Strain: a poisoned enemy that dies passes its Poison to the enemies around it.
        private void SpreadPoisonOnDeath()
        {
            var radius = RunCombatEffects.PoisonSpreadRadius;

            if (radius <= 0f || !IsPoisoned)
            {
                return;
            }

            var count = Physics2D.OverlapCircleNonAlloc(transform.position, radius, ChainBuffer);

            for (var index = 0; index < count; index++)
            {
                var receiver = ResolveHostileReceiver(ChainBuffer[index]);

                if (receiver != null && receiver != this && receiver.IsAlive)
                {
                    receiver._lastPlayerSourceId = _lastPlayerSourceId;
                    receiver._lastPlayerRemoteOwner = _lastPlayerRemoteOwner;
                    receiver.TryApplyStatus(StatusEffectType.Poison, AppliedHitOf(StatusEffectType.Poison), StatusSourceOf(StatusEffectType.Poison));
#if UNITY_EDITOR
                    RunCombatEffects.DebugPoisonSpreads++;
#endif
                }
            }
        }

        // Catalyst (CHARACTER_CLASSES_2026-09-30): an enemy that dies with two or more different
        // statuses passes all of them to the enemies around it.
#if UNITY_EDITOR
        public static int DebugContagionSpreads;
#endif

        // Slice 17 P5: one rule for the Catalyst's contagion (2 statuses) and Cascade Failure (3).
        // Returns how many enemies it reached, or -1 when it did not fire.
        private static readonly StatusEffectType[] SpreadStatuses = new StatusEffectType[8];

        private int SpreadStatusesOnDeath(float radius, int minStatuses)
        {
            if (!RunCombatEffects.SpreadsOnDeath(radius, _activeStatuses.Count, minStatuses))
            {
                return -1;
            }

            var statusCount = 0;

            foreach (var status in _activeStatuses.Keys)
            {
                if (statusCount < SpreadStatuses.Length)
                {
                    SpreadStatuses[statusCount++] = status;
                }
            }

            var reached = 0;
            var count = Physics2D.OverlapCircleNonAlloc(transform.position, radius, ChainBuffer);

            for (var index = 0; index < count; index++)
            {
                var receiver = ResolveHostileReceiver(ChainBuffer[index]);

                if (receiver == null || receiver == this || !receiver.IsAlive)
                {
                    continue;
                }

                receiver._lastPlayerSourceId = _lastPlayerSourceId;
                receiver._lastPlayerRemoteOwner = _lastPlayerRemoteOwner;

                for (var status = 0; status < statusCount; status++)
                {
                    receiver.TryApplyStatus(SpreadStatuses[status], AppliedHitOf(SpreadStatuses[status]), StatusSourceOf(SpreadStatuses[status]));
                }

                reached++;
            }

            return reached;
        }

        private void SpreadContagionOnDeath()
        {
            // The Catalyst's contagion or the Contagion Engine relic (0.4.2 D1), the wider of the two.
            var reached = SpreadStatusesOnDeath(Mathf.Max(CharacterEffects.ContagionRadius, RunCombatEffects.RelicContagionRadius), RunCombatEffects.ContagionMinStatuses);
#if UNITY_EDITOR
            DebugContagionSpreads += Mathf.Max(0, reached);
#endif
        }

        // Cascade Failure: the death bursts - statuses only, no damage of its own.
        private void CascadeOnDeath()
        {
            if (SpreadStatusesOnDeath(RunCombatEffects.CascadeRadius, RunCombatEffects.CascadeMinStatuses) < 0)
            {
                return;
            }

            CombatVfxSpawner.SpawnSplashBurst(transform.position, RunCombatEffects.CascadeRadius);
#if UNITY_EDITOR
            RunCombatEffects.DebugCascades++;
#endif
        }

        // ---- STATUS_EFFECTS_2026-11-12 ------------------------------------------------------------

        // S1: a burning enemy that dies passes its burn to the nearest enemy within reach - a full
        // burn, so a line of enemies can burn down in a chain. The Catalyst contagion radius.
        public const float BurnJumpRadius = 3f;
        private static readonly Color PoisonStepColor = new Color(0.85f, 0.95f, 0.3f, 1f);
        private static readonly Color BleedBurstColor = new Color(0.95f, 0.25f, 0.3f, 1f);
        private StatusRowView _statusRow;

#if UNITY_EDITOR
        // Autopilot `cards`: how often each rule fired in a run.
        public static int DebugBurnJumps;
        public static int DebugPoisonSteps;
        public static int DebugBleedBursts;

        // R1.3 (playtest 2026-12-22): SUMMARY `BURN ticks= whileHit= reapplied= dmg=`: burn ticks on
        // enemies, those on a target re-burned within the last tick interval (0 while the re-application
        // restarted the tick timer), and burns re-applied while still running.
        public static int DebugBurnTicks;
        public static int DebugBurnTicksWhileHit;
        private float _debugBurnAppliedAt = -1f;
        public static int DebugBurnReapplied;
        public static float DebugBurnDamage;
#endif

        private static readonly CombatHitReceiver[] JumpCandidates = new CombatHitReceiver[16];
        private static readonly Vector2[] JumpPositions = new Vector2[16];
        private static readonly bool[] JumpEligible = new bool[16];

        // The burn's next target: the closest eligible candidate, or -1 when there is none.
        public static int PickNearest(Vector2 origin, Vector2[] positions, bool[] eligible, int count)
        {
            var best = -1;
            var bestDistance = float.MaxValue;

            for (var index = 0; index < count; index++)
            {
                if (!eligible[index])
                {
                    continue;
                }

                var distance = (positions[index] - origin).sqrMagnitude;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = index;
                }
            }

            return best;
        }

        // Reclaimer Rig's statuses on a kill (ScrapCardDriver). Not TryGetStatus - a killing tick's
        // status has already expired, yet the victim still died carrying it.
        public bool HasStatus(StatusEffectType effectType) => _activeStatuses.ContainsKey(effectType);

        // Every lasting status of these is on it; Shock leaves nothing behind.
        public bool HasStatuses(StatusSourceFlags flags)
        {
            var has = StatusSourceFlags.None;

            foreach (var type in _activeStatuses.Keys)
            {
                has |= StatusSources.Of(type);
            }

            return (flags & ~StatusSourceFlags.Shock & ~has) == StatusSourceFlags.None && _activeStatuses.Count > 0;
        }

        public bool TryGetStatus(StatusEffectType effectType, out StatusEffectRuntime status)
        {
            return _activeStatuses.TryGetValue(effectType, out status) && status != null && !status.IsExpired;
        }

        private static DamageKind ResolveStatusDamageKind(StatusEffectType effectType)
        {
            switch (effectType)
            {
                case StatusEffectType.Burn:
                    return DamageKind.Burn;
                case StatusEffectType.Poison:
                    return DamageKind.Poison;
                case StatusEffectType.Bleed:
                    return DamageKind.Bleed;
                default:
                    return DamageKind.Freeze;
            }
        }

        // S3: the hit worth two ticks after the fifth bleed tick - its own damage event, a red
        // splash and the double sign, so it reads as the payoff it is.
        private float ApplyBleedBurst(float burst, DamageContext tickContext)
        {
            // STATUS_BALANCE B: the closing hit also takes a share of the enemy's maximum health.
            burst += _healthRuntime.MaxHealth * (_isBoss ? BleedBurstMaxHealthShareBoss : BleedBurstMaxHealthShare);
            burst *= 1f + DamageTakenBonus;

            var context = tickContext.WithAmount(burst);
            var remainingHealth = _healthRuntime.ApplyDamage(burst);
            CombatEvents.RaiseDamageTaken(new DamageEventArgs(gameObject, gameObject, context, remainingHealth));
            CombatVfxSpawner.SpawnSplashBurst(transform.position, 0.7f);
            CriticalHitPopup.SpawnLabel((Vector2)transform.position + Vector2.up * 0.8f, "×2", BleedBurstColor, 0.9f, 0.06f);
#if UNITY_EDITOR
            DebugBleedBursts++;
#endif
            return remainingHealth;
        }

        private void JumpBurnOnDeath()
        {
            // Present is enough: a burn whose last tick was the killing one has just run its clock
            // out, and it still jumps. Burns that ran out earlier are already gone from the list.
            if (IsCoreReceiver || !_activeStatuses.ContainsKey(StatusEffectType.Burn))
            {
                return;
            }

            var count = Physics2D.OverlapCircleNonAlloc(transform.position, BurnJumpRadius, ChainBuffer);

            for (var index = 0; index < count; index++)
            {
                // Only living enemies and bosses other than this one; never the Core or a tower.
                var receiver = ResolveHostileReceiver(ChainBuffer[index]);
                JumpCandidates[index] = receiver;
                JumpEligible[index] = receiver != null && receiver != this && receiver.IsAlive;
                JumpPositions[index] = receiver != null ? (Vector2)receiver.transform.position : Vector2.zero;
            }

            var pick = PickNearest(transform.position, JumpPositions, JumpEligible, count);

            if (pick < 0)
            {
                return;
            }

            var nearest = JumpCandidates[pick];

            nearest._lastPlayerSourceId = _lastPlayerSourceId;
            nearest._lastPlayerRemoteOwner = _lastPlayerRemoteOwner;
            nearest.TryApplyStatus(StatusEffectType.Burn, AppliedHitOf(StatusEffectType.Burn), StatusSourceOf(StatusEffectType.Burn));
            CombatVfxSpawner.SpawnBurnJump(transform.position, nearest.transform.position);
#if UNITY_EDITOR
            DebugBurnJumps++;
#endif
        }

        // Only enemies and bosses: a chain or a spread must never reach the Core or a tower.
        private static CombatHitReceiver ResolveHostileReceiver(Collider2D collider)
        {
            if (collider == null)
            {
                return null;
            }

            var owner = collider.attachedRigidbody != null ? collider.attachedRigidbody.gameObject : collider.gameObject;
            var receiver = owner.GetComponent<CombatHitReceiver>();

            if (receiver == null || receiver.IsCoreReceiver)
            {
                return null;
            }

            var isHostile = owner.GetComponent<Heartforge.Gameplay.Enemies.EnemyRuntimeController>() != null
                || owner.GetComponent<Heartforge.Gameplay.Bosses.BossRuntimeController>() != null;
            return isHostile ? receiver : null;
        }

        // C5-1: a poisoned enemy is tinted, a marked one wears a ring. The rest colour is what the
        // hit flash returns to, so the tint survives every flash.
        private Color ResolveRestColor()
        {
            if (_healthRuntime == null || !_healthRuntime.IsAlive)
            {
                return _targetData != null ? _targetData.DeadColor : Color.gray;
            }

            if (!IsPoisoned)
            {
                return _baseColor;
            }

            // STATUS_EFFECTS S2: the acid tint deepens with every step of the poison's growth.
            var steps = _activeStatuses.TryGetValue(StatusEffectType.Poison, out var poison) && poison != null ? poison.PoisonSteps : 0;
            return Color.Lerp(_baseColor, _baseColor * PoisonTint, 0.6f + 0.4f * steps / StatusEffectRuntime.PoisonMaxSteps);
        }

        private void RefreshRestColor()
        {
            if (_spriteRenderer != null && _flashTimer <= 0f)
            {
                _spriteRenderer.color = ResolveRestColor();
            }
        }

        private void UpdateMarkVisual()
        {
            var marked = IsMarked && IsAlive;

            if (!marked && _markRenderer == null)
            {
                return;
            }

            if (_markRenderer == null)
            {
                var markObject = new GameObject("VulnerableMark");
                markObject.transform.SetParent(transform, false);
                _markRenderer = markObject.AddComponent<SpriteRenderer>();
                _markRenderer.sprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.ResolveRingSprite();
                _markRenderer.color = MarkColor;
                _markRenderer.sortingOrder = _spriteRenderer != null ? _spriteRenderer.sortingOrder + 1 : 10;
                var size = _boxCollider2D != null ? Mathf.Max(_boxCollider2D.size.x, _boxCollider2D.size.y) : 0.8f;
                markObject.transform.localScale = Vector3.one * (size * 1.5f);
            }

            if (_markRenderer.gameObject.activeSelf != marked)
            {
                _markRenderer.gameObject.SetActive(marked);
            }
        }

        private void ResetState()
        {
            var maxHealth = _targetData != null ? _targetData.MaxHealth * _runtimeMaxHealthMultiplier : 10f;

            if (IsCoreReceiver)
            {
                maxHealth *= Mathf.Max(0.1f, Heartforge.MetaProgression.RunProgressionSnapshot.Current.Skills[Heartforge.MetaProgression.SkillEffectTarget.CoreMaxHealthMultiplier]);
                // ENDLESS_SCRAP: the round market's Fortify, +5 % a purchase.
                maxHealth *= Heartforge.Gameplay.Waves.EndlessMarket.CoreFortifyMultiplier;
            }
            _healthRuntime = new HealthRuntime(maxHealth);
            _activeStatuses.Clear();
            _damageTakenMultiplier = 1f;
            ShieldHits = 0;
            _markedUntil = 0f;
            UpdateMarkVisual();

            if (_spriteRenderer != null)
            {
                _baseColor = _hasAliveColorOverride ? _aliveColorOverride : (_targetData != null ? _targetData.AliveColor : Color.white);
                _spriteRenderer.color = _baseColor;
            }
        }

        private void HandleDeath(DamageContext damageContext)
        {
            SpreadPoisonOnDeath();
            SpreadContagionOnDeath();
            CascadeOnDeath();
            JumpBurnOnDeath();
            _markedUntil = 0f;
            UpdateMarkVisual();

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = _targetData != null ? _targetData.DeadColor : Color.gray;
            }

            if (_boxCollider2D != null)
            {
                _boxCollider2D.enabled = false;
            }

            CombatEvents.RaiseCombatantDied(new DeathEventArgs(gameObject, damageContext));
        }

        private DamageContext? StatusSourceOf(StatusEffectType effectType)
        {
            return _statusSources.TryGetValue(effectType, out var source) ? source : (DamageContext?)null;
        }

        // A status tick, booked to whoever started the status; without one (an arena status), to the
        // weapon that last hit this target, unslotted, as before C2.
        public static DamageContext StatusTickContext(DamageContext? source, DamageKind kind, float amount, Vector2 at, string lastPlayerSourceId, ulong lastPlayerRemoteOwner)
        {
            return source.HasValue
                ? new DamageContext(source.Value.SourceType, kind, amount, at, Vector2.zero, null, false,
                    source.Value.SourceId, CombatHitEffects.None, source.Value.SourceSlot, 0f, source.Value.RemoteOwner, source.Value.SourceSeat)
                : new DamageContext(DamageSourceType.Player, kind, amount, at, Vector2.zero, null, false,
                    lastPlayerSourceId, CombatHitEffects.None, -1, 0f, lastPlayerRemoteOwner);
        }

        private void TryApplyStatus(StatusEffectType effectType, float appliedHit = 0f, DamageContext? source = null)
        {
            var statusData = StatusEffectData.Find(_statusDefinitions, effectType);

            if (statusData == null)
            {
                return;
            }

            _activeStatuses.TryGetValue(effectType, out var running);

            // A running bleed is not restarted, or its closing hit would never land (STATUS_EFFECTS S3).
            if (effectType == StatusEffectType.Bleed && running != null && !running.IsExpired)
            {
                return;
            }

#if UNITY_EDITOR
            if (effectType == StatusEffectType.Burn && running != null && !running.IsExpired)
            {
                DebugBurnReapplied++;
            }

            if (effectType == StatusEffectType.Burn)
            {
                _debugBurnAppliedAt = Time.time;
            }
#endif

            if (source.HasValue)
            {
                _statusSources[effectType] = source.Value;
            }
            else
            {
                _statusSources.Remove(effectType);
            }

            // A running status hands on its tick timer and stronger hit (R1.3), Poison its growth too (S2);
            // one that has run out starts afresh.
            // The source weapon's Status Power and Duration upgrades (U3); nothing for a tower, an enemy or the arena.
            var power = StatusUpgrades.Power(source);
            var bonusSeconds = StatusUpgrades.BonusSeconds(source);
            var duration = IsCoreReceiver ? 1f : CharacterEffects.StatusDurationMultiplier;
            var burst = 1f;

            // The status relics (0.4.2 D1) on every status a player or a tower puts on an enemy.
            if (!IsCoreReceiver && source.HasValue)
            {
                var relicPower = RunCombatEffects.RelicPower(effectType);
                var relicSeconds = RunCombatEffects.RelicBonusSeconds(effectType);
                var relicBurst = effectType == StatusEffectType.Bleed ? RunCombatEffects.BleedBurstBonus : 0f;
                var relicDuration = effectType == StatusEffectType.Bleed ? 0f : RunCombatEffects.StatusDurationBonus;
                power = RunCombatEffects.CombinedPower(power, relicPower);
                bonusSeconds += relicSeconds;
                duration *= 1f + relicDuration;
                burst += relicBurst;
#if UNITY_EDITOR
                RunCombatEffects.DebugRelicBoosts[(int)effectType] += relicPower + relicSeconds + relicBurst + relicDuration > 0f ? 1 : 0;
#endif
            }

            _activeStatuses[effectType] = new StatusEffectRuntime(statusData, duration,
                running != null && !running.IsExpired ? running : null, appliedHit, power, bonusSeconds, burst);
            CombatEvents.RaiseStatusApplied(new StatusAppliedEventArgs(gameObject, effectType, statusData.DurationSeconds));
            RefreshRestColor();

            if (!IsCoreReceiver && _statusRow == null)
            {
                _statusRow = StatusRowView.Create(this, _spriteRenderer);
            }
        }

        private void UpdateStatuses(float deltaTime)
        {
            if (_activeStatuses.Count == 0 || _healthRuntime == null || !_healthRuntime.IsAlive)
            {
                return;
            }

            List<StatusEffectType> expiredEffects = null;
            // Haemorrhage: a Bleed on a burning enemy runs its clock faster (1 without the card).
            var bleedScale = RunCombatEffects.BleedTimeScale(IsBurning, RunCombatEffects.HaemorrhageRate);

            foreach (var pair in _activeStatuses)
            {
                var hastened = pair.Key == StatusEffectType.Bleed && bleedScale > 1f;
                var tickDamage = pair.Value.Advance(hastened ? deltaTime * bleedScale : deltaTime);
#if UNITY_EDITOR
                if (hastened && tickDamage > 0f)
                {
                    RunCombatEffects.DebugHaemorrhageTicks++;
                }
#endif

                if (tickDamage > 0f && IsCoreReceiver && CoreIgnores(true, StatusSourceOf(pair.Key)?.SourceType ?? DamageSourceType.Player,
                        Heartforge.Gameplay.Waves.WaveManager.CoreSheltered))
                {
                    NoteCoreHitIgnored(gameObject, StatusSourceOf(pair.Key).Value.WithAmount(tickDamage));
                }
                else if (tickDamage > 0f)
                {
                    // The mark and a burn count for damage over time too: "every source".
                    tickDamage *= 1f + DamageTakenBonus;
#if UNITY_EDITOR
                    if (pair.Key == StatusEffectType.Burn)
                    {
                        DebugBurnTicks++;
                        DebugBurnDamage += tickDamage;
                        DebugBurnTicksWhileHit += Time.time - _debugBurnAppliedAt < 0.5f ? 1 : 0;
                    }
#endif

                    // A burn, freeze, poison or bleed kill belongs to the weapon or tower that started it.
                    var context = StatusTickContext(StatusSourceOf(pair.Key), ResolveStatusDamageKind(pair.Key), tickDamage,
                        transform.position, _lastPlayerSourceId, _lastPlayerRemoteOwner);

                    var remainingHealth = _healthRuntime.ApplyDamage(tickDamage);
                    CombatEvents.RaiseDamageTaken(new DamageEventArgs(gameObject, gameObject, context, remainingHealth));

                    if (pair.Value.SteppedThisTick)
                    {
                        // S2: each step of the poison's growth rises off the enemy.
                        CriticalHitPopup.SpawnLabel((Vector2)transform.position + Vector2.up * 0.7f, "+5 %", PoisonStepColor, 0.8f, 0.045f);
                        RefreshRestColor();
#if UNITY_EDITOR
                        DebugPoisonSteps++;
#endif
                    }

                    if (remainingHealth <= 0f)
                    {
                        HandleDeath(context);
                        break;
                    }

                    var burst = pair.Value.TakeBurst();

                    if (burst > 0f)
                    {
#if UNITY_EDITOR
                        RunCombatEffects.DebugBloodletterBursts += RunCombatEffects.BleedBurstBonus > 0f ? 1 : 0;
#endif
                        remainingHealth = ApplyBleedBurst(burst, context);

                        if (remainingHealth <= 0f)
                        {
                            HandleDeath(context);
                            break;
                        }
                    }
                }

                if (!pair.Value.IsExpired)
                {
                    continue;
                }

                if (expiredEffects == null)
                {
                    expiredEffects = new List<StatusEffectType>();
                }

                expiredEffects.Add(pair.Key);
            }

            if (expiredEffects == null)
            {
                return;
            }

            for (var index = 0; index < expiredEffects.Count; index++)
            {
                _activeStatuses.Remove(expiredEffects[index]);
            }

            RefreshRestColor();
        }

        private void ApplyHitFlash()
        {
            if (_spriteRenderer == null)
            {
                return;
            }

            _flashTimer = _hitReactionData != null ? _hitReactionData.FlashDurationSeconds : 0.08f;
            var flashIntensity = _hitReactionData != null ? _hitReactionData.FlashIntensity : 0.7f;
            _spriteRenderer.color = Color.Lerp(_baseColor, Color.white, flashIntensity);
        }

        private void UpdateFlash(float deltaTime)
        {
            if (_flashTimer <= 0f || _spriteRenderer == null)
            {
                return;
            }

            _flashTimer -= deltaTime;

            if (_flashTimer <= 0f)
            {
                _spriteRenderer.color = ResolveRestColor();
            }
        }

        private void EnsureComponents()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();

            if (_spriteRenderer == null)
            {
                _spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            }

            if (_spriteRenderer.sprite == null)
            {
                _spriteRenderer.sprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.CreateSquare(32f);
            }

            _boxCollider2D = GetComponent<BoxCollider2D>();

            if (_boxCollider2D == null)
            {
                _boxCollider2D = gameObject.AddComponent<BoxCollider2D>();
            }

            var rigidbody2D = GetComponent<Rigidbody2D>();

            if (rigidbody2D == null)
            {
                rigidbody2D = gameObject.AddComponent<Rigidbody2D>();
            }

            rigidbody2D.bodyType = RigidbodyType2D.Kinematic;
            rigidbody2D.gravityScale = 0f;
            rigidbody2D.freezeRotation = true;

            if (_targetData != null)
            {
                _boxCollider2D.size = _targetData.Size;
            }

            _enemy = GetComponent<Heartforge.Gameplay.Enemies.EnemyRuntimeController>();
            _isBoss = GetComponent<Heartforge.Gameplay.Bosses.BossRuntimeController>() != null;
        }

        // ---- STATUS_BALANCE_2026-11-22 (B): each status changes the fight ---------------------------

        public const float BurnDamageTakenBonus = 0.15f;
        public const float BleedBurstMaxHealthShare = 0.02f;
        public const float BleedBurstMaxHealthShareBoss = 0.005f;

        private Heartforge.Gameplay.Enemies.EnemyRuntimeController _enemy;
        private bool _isBoss;

        private bool IsBurning => _activeStatuses.ContainsKey(StatusEffectType.Burn);

        private bool IsFrozen => _activeStatuses.ContainsKey(StatusEffectType.Freeze);

        // Vulnerable and Burn in one bonus - additive, the spec's answer to whether they stack.
        // Team cards (COOP_CARDS section 3). Core Bond: the Core takes less from enemies while its holders
        // stand. Covering Fire: an enemy a teammate hit within the window takes more from this shooter.
        private readonly List<(GameObject Shooter, float At)> _playerHits = new List<(GameObject, float)>();

        // A hitter's team-card value: a player on this PC, or online a friend's avatar (0.2.8).
        private static float TeamValue(GameObject hitter, Heartforge.Gameplay.Cards.CardEffectTarget target)
        {
            var player = hitter != null ? hitter.GetComponent<PlayerCombatController>() : null;

            if (player != null)
            {
                return player.Cards != null ? player.Cards.Total(target) : 0f;
            }

            var avatar = hitter != null ? hitter.GetComponent<Heartforge.Gameplay.Coop.Online.NetAvatar>() : null;
            return avatar != null ? Heartforge.Gameplay.Coop.Online.NetTeamHands.For(avatar.OwnerClientId, target) : 0f;
        }

        private DamageContext ApplyTeamCards(GameObject source, DamageContext damageContext)
        {
            if (IsCoreReceiver && damageContext.SourceType == DamageSourceType.Enemy)
            {
                // Core Pact: less again while every player stands near the Core.
                var bond = Heartforge.Gameplay.Coop.CoopPlayers.LivingTeamTotal(Heartforge.Gameplay.Cards.CardEffectTarget.TeamCoreBond);
                var pact = Heartforge.Gameplay.Cards.CardService.TeamSum(Heartforge.Gameplay.Cards.CardEffectTarget.TeamCorePact);

                if (pact > 0f && Heartforge.Gameplay.Coop.CoopPlayers.AllWithin(transform.position, Heartforge.Gameplay.Coop.CoopRules.CorePactRadius))
                {
                    bond += pact;
                }

                return bond > 0f ? damageContext.WithAmount(damageContext.Amount * Mathf.Max(Heartforge.Gameplay.Coop.CoopRules.MinCoreBondFactor, 1f - bond)) : damageContext;
            }

            // A player here, or online a friend's avatar flying their shot (its cards come from NetTeamHands).
            if (damageContext.SourceType != DamageSourceType.Player || source == null
                || (source.GetComponent<PlayerCombatController>() == null && source.GetComponent<Heartforge.Gameplay.Coop.Online.NetAvatar>() == null))
            {
                return damageContext;
            }

            var now = Time.time;
            var bonus = 0f;

            // Covering Fire (the shooter's card, 2 s), Spotter (the other hitter's card, 3 s),
            // Crossfire (either one's card, 1 s).
            for (var index = _playerHits.Count - 1; index >= 0; index--)
            {
                var other = _playerHits[index];
                var age = now - other.At;

                if (other.Shooter == source || age > Heartforge.Gameplay.Coop.CoopRules.SpotterWindow || other.Shooter == null)
                {
                    _playerHits.RemoveAt(index);
                    continue;
                }

                if (age <= Heartforge.Gameplay.Coop.CoopRules.CoveringFireWindow)
                {
                    bonus += TeamValue(source, Heartforge.Gameplay.Cards.CardEffectTarget.TeamCoveringFire);
                }

                bonus += TeamValue(other.Shooter, Heartforge.Gameplay.Cards.CardEffectTarget.TeamSpotter);

                if (age <= Heartforge.Gameplay.Coop.CoopRules.CrossfireWindow)
                {
                    bonus += Mathf.Max(TeamValue(source, Heartforge.Gameplay.Cards.CardEffectTarget.TeamCrossfire),
                        TeamValue(other.Shooter, Heartforge.Gameplay.Cards.CardEffectTarget.TeamCrossfire));
                }
            }

            _playerHits.Add((source, now));
            return bonus > 0f ? damageContext.WithAmount(damageContext.Amount * (1f + bonus)) : damageContext;
        }

        private float DamageTakenBonus => (IsMarked ? RunCombatEffects.VulnerableDamageBonus : 0f) + (IsBurning ? BurnDamageTakenBonus : 0f);

        // Elites have no armour - their toughness is the health multiplier - so "armour halved" is
        // the extra health counting half: a poisoned x1.8 elite takes damage as if it were x1.4.
        public static float PoisonedEliteFactor(float eliteHealthMultiplier)
        {
            return eliteHealthMultiplier <= 1f ? 1f : eliteHealthMultiplier / (1f + (eliteHealthMultiplier - 1f) * 0.5f);
        }

        private DamageContext ApplyStatusAmplifiers(DamageContext damageContext)
        {
            var bonus = DamageTakenBonus;

            if (bonus > 0f)
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * (1f + bonus));
            }

#if UNITY_EDITOR
            if (IsMarked)
            {
                RunCombatEffects.DebugMarkedHits++;
            }
#endif

            if (IsPoisoned && _enemy != null && _enemy.EliteModifier != null)
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * PoisonedEliteFactor(_enemy.EliteModifier.HealthMultiplier));
            }

            if (IsFrozen && damageContext.SourceType == DamageSourceType.Player && !damageContext.IsCritical && damageContext.FrozenCritMultiplier > 0f)
            {
                damageContext = damageContext.AsFrozenCrit();
            }

            if (IsFrozen && (damageContext.HitEffects & CombatHitEffects.FrozenCritEffects) != 0)
            {
                damageContext = damageContext.WithHitEffects(damageContext.HitEffects | CombatHitEffects.CritEffects);
            }

            // Slice 17 P5. Brittle Frost: a crit on a frozen enemy hits harder.
            var brittle = RunCombatEffects.FrozenCritFactor(IsFrozen, damageContext.TriggersCritEffects, RunCombatEffects.FrozenCritBonus);

            if (brittle > 1f)
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * brittle);
#if UNITY_EDITOR
                RunCombatEffects.DebugBrittleCrits++;
#endif
            }

            // Thermal Shock: a Burn hit shatters the Freeze - after the frozen crit, which still counts.
            var burnHit = damageContext.StatusEffect == StatusEffectType.Burn || damageContext.DamageKind == DamageKind.Burn
                || (damageContext.HitEffects & CombatHitEffects.Burn) != 0;
            var thermal = RunCombatEffects.ThermalShockFactor(IsFrozen, burnHit, RunCombatEffects.ThermalShockBonus);

            if (thermal > 1f)
            {
                damageContext = damageContext.WithAmount(damageContext.Amount * thermal);
                // The slow is read live from the status list (MovementSpeedMultiplier), so it ends here too.
                // shortcut: online a client keeps drawing the Freeze it was sent (NetEnemy.StatusRpc has no removal), cosmetic; add one if players notice.
                _activeStatuses.Remove(StatusEffectType.Freeze);
                RefreshRestColor();
#if UNITY_EDITOR
                RunCombatEffects.DebugThermalShocks++;
#endif
            }

            return damageContext;
        }

        // The hit a running status scales with, for passing it on when it spreads or jumps.
        private float AppliedHitOf(StatusEffectType effectType)
        {
            return _activeStatuses.TryGetValue(effectType, out var status) && status != null ? status.AppliedHit : 0f;
        }
    }
}