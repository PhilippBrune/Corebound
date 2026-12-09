using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    public sealed class CombatProjectile : MonoBehaviour
    {
        private readonly HashSet<GameObject> _hitTargets = new HashSet<GameObject>();

        private float _remainingLifetime;
        private float _speed;
        private Vector2 _direction;
        private DamageContext _damageContext;
        private GameObject _owner;
        private SpriteRenderer _spriteRenderer;
        private CircleCollider2D _circleCollider2D;
        private Rigidbody2D _rigidbody2D;
        private int _remainingPierceCount;
        private bool _explodeOnExpire;
        private bool _explodeOnImpact;

        // COOP_ONLINE step 4: a shot the host flies, drawn on a client. It stops where the real one
        // would and harms nothing.
        private bool _drawnOnly;

        // A boss shot whose marked field already hit the players (BossRuntimeController): it flies
        // through them and still hits the Core and towers.
        private bool _sparesPlayers;

        public void SparePlayers()
        {
            _sparesPlayers = true;
        }

        private enum NetRole
        {
            Local,
            ForRemotePlayer,
            Drawn
        }

        // Playtest 2026-11-17 (Q28 B): an enemy shot fired at the Core that the player steps into
        // costs the player half - standing in the line becomes a choice instead of a penalty.
        private const float InterceptDamageShare = 0.5f;

        // Q44: with bolts at their drawn size the autopilot took about ten times the damage it took
        // before (mortal runs, Stages 1-2, 2026-11-18); the owner's rule brings enemy bolt damage
        // on the player down until that fits again (within +25 %): 5 %, owner 2026-11-18. Core and
        // towers are unchanged.
        // shortcut: one factor for every enemy and boss bolt, measured by autopilot, not by a human
        // who dodges - revisit after a played session.
        private const float PlayerBoltDamageShare = 0.05f;

        // Playtest 2026-11-18 (Q3): enemy and boss bolts drawn 1.5x so they read in a busy wave;
        // the hitbox follows the drawn size (Q28), the 5 % above keeps the cost to the player low.
        private const float HostileDrawScale = 1.5f;
        private bool _aimedAtCore;

#if UNITY_EDITOR
        public static int DebugInterceptedShots;

        // Autopilot (Slice 17 P8, Fused Rounds): shots that hit nothing and burst on expiry.
        public static int DebugExpiryBursts;
#endif

        // Autopilot `legacyhit` (Q44): the hitboxes as they were before Q28, for a before/after
        // measurement of the damage the player takes. Never in a build.
        public const string DebugLegacyHitboxSessionKey = "Heartforge.Autopilot.LegacyHit";
#if UNITY_EDITOR
        public static bool DebugLegacyHitboxes => UnityEditor.SessionState.GetBool(DebugLegacyHitboxSessionKey, false);
#else
        public const bool DebugLegacyHitboxes = false;
#endif

        public void MarkAimedAtCore()
        {
            _aimedAtCore = true;
        }
        private bool _countsTowardPlayerBudget;

        // WeaponLoadout.md readability rules. Player shots draw below enemy shots and below boss
        // telegraphs (sorting -2), so a wall of friendly fire can never hide what kills you.
        private const int PlayerProjectileSortingOrder = -3;
        private const int HostileProjectileSortingOrder = 2;
        private const float ExpireExplosionRadius = 1.1f;
        private const float ExpireExplosionDamageScale = 0.75f;

        private static readonly Collider2D[] ExplosionBuffer = new Collider2D[24];

        // Live player projectiles, for the loadout's projectile budget. Counted on launch and
        // uncounted on release or disable, so a scene unload cannot leave the count inflated.
        public static int ActivePlayerProjectileCount { get; private set; }

        private void Awake()
        {
            EnsureComponents();
            gameObject.SetActive(false);
        }

        private void FixedUpdate()
        {
            if (!gameObject.activeSelf || _rigidbody2D == null)
            {
                return;
            }

            _rigidbody2D.MovePosition(_rigidbody2D.position + _direction * (_speed * Time.fixedDeltaTime));
            _remainingLifetime -= Time.fixedDeltaTime;

            if (_remainingLifetime <= 0f)
            {
                if ((_explodeOnExpire || _explodeOnImpact) && _hitTargets.Count == 0)
                {
#if UNITY_EDITOR
                    if (_explodeOnExpire)
                    {
                        DebugExpiryBursts++;
                    }
#endif
                    Explode();
                }

                Release();
            }
        }

        private void OnDisable()
        {
            if (_countsTowardPlayerBudget)
            {
                _countsTowardPlayerBudget = false;
                ActivePlayerProjectileCount = Mathf.Max(0, ActivePlayerProjectileCount - 1);
            }
        }

        // Spread Synchronised: a shot that flew its whole lifetime without hitting anything bursts,
        // so a wide spread that missed still converts into damage at the end of its reach.
        private void Explode()
        {
            // Drawn at the real radius so the player can learn the weapon's reach from what they
            // see. Until 2026-09-27 splash damage was dealt with nothing on screen at all.
            CombatVfxSpawner.SpawnSplashBurst(transform.position, ExpireExplosionRadius);

            var count = Physics2D.OverlapCircleNonAlloc(transform.position, ExpireExplosionRadius, ExplosionBuffer);
            var explosionContext = new DamageContext(
                _damageContext.SourceType,
                _damageContext.DamageKind,
                _damageContext.Amount * ExpireExplosionDamageScale,
                transform.position,
                _direction,
                _damageContext.StatusEffect,
                _damageContext.IsCritical,
                _damageContext.SourceId,
                _damageContext.HitEffects,
                _damageContext.SourceSlot,
                _damageContext.FrozenCritMultiplier,
                _damageContext.RemoteOwner);

            for (var index = 0; index < count; index++)
            {
                var other = ExplosionBuffer[index];

                if (other == null)
                {
                    continue;
                }

                var targetObject = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;

                if (targetObject == _owner || !_hitTargets.Add(targetObject))
                {
                    continue;
                }

                var receiver = (other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<ICombatHitReceiver>() : null)
                    ?? other.GetComponent<ICombatHitReceiver>()
                    ?? other.GetComponentInParent<ICombatHitReceiver>();

                if (IsFriendlyFire(receiver))
                {
                    continue;
                }

                receiver?.ReceiveHit(_owner, explosionContext);
            }
        }

        private bool IsFriendlyFire(ICombatHitReceiver receiver)
        {
            return _damageContext.SourceType == DamageSourceType.Player && (receiver is PlayerCombatController || receiver is Heartforge.Gameplay.Coop.Online.NetAvatar);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!gameObject.activeSelf)
            {
                return;
            }

            var hitTargetObject = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;
            var hitbox = (other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<ICombatHitReceiver>() : null)
                ?? other.GetComponent<ICombatHitReceiver>()
                ?? other.GetComponentInParent<ICombatHitReceiver>();

            // Co-op: a player's shot passes through every player, not only its own shooter.
            if (hitTargetObject == _owner || IsFriendlyFire(hitbox))
            {
                return;
            }

            if (hitbox == null)
            {
                if (!other.isTrigger)
                {
                    Release();
                }

                return;
            }

            if (!_hitTargets.Add(hitTargetObject))
            {
                // Already hit this target during this flight (its trigger can linger across
                // more than one physics step) - do not apply the same hit twice.
                return;
            }

            if (_sparesPlayers && (hitbox is Heartforge.Gameplay.Coop.Online.NetAvatar || hitTargetObject.GetComponent<Heartforge.Gameplay.Player.PlayerController>() != null))
            {
                return;
            }

            if (_drawnOnly)
            {
                // A friendly shot stops on the host's enemies, an enemy shot on everything else.
                if ((hitbox is Heartforge.Gameplay.Coop.Online.NetEnemy) == (_damageContext.SourceType == DamageSourceType.Enemy))
                {
                    return;
                }

                if (_remainingPierceCount-- <= 0)
                {
                    Release();
                }

                return;
            }

            // Playtest feedback (2026-09-17): "the hit effect is shown on the enemy when it hits
            // the player or core - should be on player or core depending what was hit". Root
            // cause: _damageContext.HitPoint is baked in at Launch() time from the shooter's own
            // position (see EnemyRuntimeController.FireProjectileBurst/PlayerCombatController's
            // fire methods) and never updated as the projectile travels, so CombatVfxSpawner's
            // hit-spark/core-flare - which reads HitPoint, not the victim's current position -
            // rendered at the shooter's position instead of the actual impact point. Rebuilding
            // with the projectile's real position at the moment of collision fixes this for every
            // projectile (enemy and player alike) without needing to touch the VFX spawner itself.
            var impactContext = _damageContext.WithHitPoint(transform.position);

            // Online, a remote player on the host is its avatar: the same share (0.2.2 sent it full bolts).
            if (!DebugLegacyHitboxes && _damageContext.SourceType != DamageSourceType.Player
                && (hitTargetObject.GetComponent<Heartforge.Gameplay.Player.PlayerController>() != null || hitbox is Heartforge.Gameplay.Coop.Online.NetAvatar))
            {
                var share = PlayerBoltDamageShare * (_aimedAtCore ? InterceptDamageShare : 1f);
                impactContext = impactContext.WithAmount(impactContext.Amount * share);
#if UNITY_EDITOR
                DebugInterceptedShots += _aimedAtCore ? 1 : 0;
#endif
            }

            hitbox.ReceiveHit(_owner, impactContext);

            if (_explodeOnImpact)
            {
                // The direct target is already in _hitTargets, so the burst only reaches the
                // enemies around it - no double hit on the one that was struck.
                Explode();
                Release();
                return;
            }

            if (_remainingPierceCount > 0)
            {
                _remainingPierceCount -= 1;
                return;
            }

            Release();
        }

        public void Launch(GameObject owner, ProjectileData projectileData, Vector2 origin, Vector2 direction, DamageContext damageContext, float speedMultiplier = 1f)
        {
            Launch(owner, projectileData, origin, direction, damageContext, speedMultiplier, 0, false);
        }

        public void Launch(GameObject owner, ProjectileData projectileData, Vector2 origin, Vector2 direction, DamageContext damageContext, float speedMultiplier, int extraPierce, bool explodeOnExpire, bool explodeOnImpact = false)
        {
            LaunchAs(NetRole.Local, owner, projectileData, origin, direction, damageContext, speedMultiplier, extraPierce, explodeOnExpire, explodeOnImpact);
        }

        // On the host: a client player's shot, flown from its avatar. It does not count against this
        // copy's projectile budget - the client's own copy keeps that.
        public void LaunchForRemotePlayer(GameObject avatar, ProjectileData projectileData, Vector2 origin, Vector2 direction, DamageContext damageContext, float speedMultiplier, int extraPierce, bool explodeOnExpire, bool explodeOnImpact)
        {
            LaunchAs(NetRole.ForRemotePlayer, avatar, projectileData, origin, direction, damageContext, speedMultiplier, extraPierce, explodeOnExpire, explodeOnImpact);
        }

        // On a client: a shot of the host's, drawn. Friendly shots (players, towers) keep the player
        // shots' place under enemy fire.
        public void LaunchDrawn(ProjectileData projectileData, Vector2 origin, Vector2 direction, float speedMultiplier, int extraPierce, bool friendly)
        {
            var context = new DamageContext(friendly ? DamageSourceType.Tower : DamageSourceType.Enemy, DamageKind.Direct, 0f, origin, direction, null);
            LaunchAs(NetRole.Drawn, null, projectileData, origin, direction, context, speedMultiplier, extraPierce, false, false);

            if (friendly)
            {
                _spriteRenderer.sortingOrder = PlayerProjectileSortingOrder;
            }
        }

        private void LaunchAs(NetRole role, GameObject owner, ProjectileData projectileData, Vector2 origin, Vector2 direction, DamageContext damageContext, float speedMultiplier, int extraPierce, bool explodeOnExpire, bool explodeOnImpact)
        {
            _drawnOnly = role == NetRole.Drawn;
            _sparesPlayers = false;
            _explodeOnImpact = explodeOnImpact;
            _aimedAtCore = false;
            EnsureComponents();
            _owner = owner;
            _direction = direction.sqrMagnitude < Mathf.Epsilon ? Vector2.right : direction.normalized;
            _speed = (projectileData != null ? projectileData.Speed : 10f) * Mathf.Max(0.05f, speedMultiplier);
            _remainingLifetime = projectileData != null ? projectileData.LifetimeSeconds : 1f;
            _remainingPierceCount = (projectileData != null ? projectileData.PierceCount : 0) + Mathf.Max(0, extraPierce);
            _explodeOnExpire = explodeOnExpire;
            _damageContext = damageContext;
            _hitTargets.Clear();

            var isPlayerShot = damageContext.SourceType == DamageSourceType.Player;

            if (isPlayerShot && role == NetRole.Local && !_countsTowardPlayerBudget)
            {
                _countsTowardPlayerBudget = true;
                ActivePlayerProjectileCount++;
            }

            _spriteRenderer.sortingOrder = isPlayerShot ? PlayerProjectileSortingOrder : HostileProjectileSortingOrder;

            transform.position = origin;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg);

            if (projectileData != null)
            {
                var sprite = projectileData.ResolveSprite();

                _spriteRenderer.sprite = sprite != null ? sprite : DebugSpriteFactory.CreateSquare(32f);
                _circleCollider2D.radius = projectileData.Radius;
                _spriteRenderer.color = projectileData.DebugColor;

                var drawnRadius = projectileData.Radius
                    * (damageContext.SourceType == DamageSourceType.Enemy && !DebugLegacyHitboxes ? HostileDrawScale : 1f);

                if (sprite != null)
                {
                    DebugSpriteFactory.FitTransformToSprite(transform, sprite, Vector2.one * (drawnRadius * 2f));
                }
                else
                {
                    transform.localScale = Vector3.one * (drawnRadius * 2f);
                }

                // Playtest 2026-11-17 (Q28): the collider radius is in local units, so after the
                // fit above an enemy bolt's hitbox was a tenth of what is drawn (~0.016 world) and
                // the player could not body-block a shot it visibly stood in. Hostile shots now hit
                // at their drawn size; the player's own keep the radius they are balanced on.
                if (!isPlayerShot && !DebugLegacyHitboxes)
                {
                    var scale = Mathf.Max(Mathf.Abs(transform.localScale.x), Mathf.Abs(transform.localScale.y));
                    _circleCollider2D.radius = drawnRadius / Mathf.Max(0.0001f, scale);
                }
            }
            else
            {
                _spriteRenderer.sprite = DebugSpriteFactory.CreateSquare(32f);
                _spriteRenderer.color = Color.white;
                transform.localScale = Vector3.one * 0.28f;
            }

            if (role != NetRole.Drawn)
            {
                Heartforge.Gameplay.Coop.Online.NetShots.OnLaunched(owner, projectileData, origin, _direction, damageContext, speedMultiplier, extraPierce, explodeOnExpire, explodeOnImpact);
            }

            gameObject.SetActive(true);
        }

        private void Release()
        {
            gameObject.SetActive(false);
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
                _spriteRenderer.sprite = DebugSpriteFactory.CreateSquare(32f);
            }

            _circleCollider2D = GetComponent<CircleCollider2D>();

            if (_circleCollider2D == null)
            {
                _circleCollider2D = gameObject.AddComponent<CircleCollider2D>();
            }

            _circleCollider2D.isTrigger = true;

            var rigidbody2D = GetComponent<Rigidbody2D>();

            if (rigidbody2D == null)
            {
                rigidbody2D = gameObject.AddComponent<Rigidbody2D>();
            }

            rigidbody2D.bodyType = RigidbodyType2D.Kinematic;
            rigidbody2D.simulated = true;
            rigidbody2D.gravityScale = 0f;
            rigidbody2D.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _rigidbody2D = rigidbody2D;
        }
    }
}