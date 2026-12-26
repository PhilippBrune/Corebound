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

        // NEW_WEAPONS §3.3 (Glaive): out for half the lifetime, then back to the owner, every enemy
        // hittable once on each leg. All reset in LaunchAs; only runs when the data asks for it.
        private bool _returnsToOwner;
        private bool _returning;
        private float _returnLegSeconds;
        private float _spinDegreesPerSecond;
        private int _pierceCount;
        private float _radius;
        private Vector2 _launchOrigin;

        // NEW_WEAPONS §3.3 (Mine Layer): a stationary shot's collider is off until it arms (the lifetime left
        // at that moment is _armAtRemaining). LiveMines holds every mine in flight and on the floor, oldest first, for
        // the cap per owner (_drawnShooter tells the shooters apart on an online client, where every owner is null).
        private static readonly List<CombatProjectile> LiveMines = new List<CombatProjectile>();
        private ProjectileData _data;
        private bool _stationary;
        private float _armAtRemaining;
        private int _mineCap;
        private ulong _drawnShooter;

        // 0.4.4 G3: a mine is thrown. It flies an arc from _launchOrigin to _landing and touches nothing until it is down.
        private const float ThrowHeight = 1f;
        private const float ThrowGrowth = 0.35f;
        private float _flightRemaining;
        private Vector2 _landing;
        private Vector3 _restScale;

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
        // the hitbox follows that size (Q28), the 5 % above keeps the cost to the player low.
        public const float HostileDrawScale = 1.5f;

        // B2b (owner 2026-12-17, "Größer zeichnen, Trefferzone gleich"): the enemy arrow fills a third of its canvas and
        // drew ~25 px long at 1080p. It is drawn trimmed and 1.8x as large; the collider is resized against the new
        // scale, so its world radius - the hitbox, legacyhit's too - stays exactly what it was.
        public const float HostileVisualScale = 1.8f;
        private static readonly Dictionary<ProjectileData, Sprite> TrimmedHostileSprites = new Dictionary<ProjectileData, Sprite>();
        private bool _aimedAtCore;

        // D10 (playtest 2026-12-17, O6): own and enemy bullets looked alike (Stage 5). Every enemy and boss shot is
        // one red-orange with a dark rim behind it, whatever its asset says; player and tower shots go a little
        // see-through. Mines lie on the floor and the Glaive comes back to be caught, so both stay solid.
        public static readonly Color HostileShotTint = new Color(1f, 0.4f, 0.18f, 1f);
        public const float OwnShotAlpha = 0.8f;
        // B2b: the rims are a white copy of the figure, so their colour is exact: a wide dark one for the rust
        // floor (Stage 3), and a thin hot edge inside it for the black one (Stage 5), where dark cannot show.
        private static readonly Color HostileOutlineColor = new Color(0.05f, 0.01f, 0.01f, 0.9f);
        private const float HostileOutlineScale = 1.45f;
        private static readonly Color HostileEdgeColor = new Color(1f, 0.82f, 0.5f, 0.95f);
        private const float HostileEdgeScale = 1.12f;
        private SpriteRenderer _outline;
        private SpriteRenderer _edge;

        public static Color ResolveShotColor(DamageSourceType source, Color dataColor, bool staysSolid)
        {
            if (source == DamageSourceType.Enemy)
            {
                return HostileShotTint;
            }

            return staysSolid ? dataColor : new Color(dataColor.r, dataColor.g, dataColor.b, dataColor.a * OwnShotAlpha);
        }

        public bool HasHostileOutline => _outline != null && _outline.gameObject.activeSelf;

#if UNITY_EDITOR
        public static int DebugInterceptedShots;

        // 0.4.2 A6 (R2.5): the boss signature that fired this shot, for its `shot hit the player` line.
        public string DebugSignature;

        // Autopilot (Slice 17 P8, Fused Rounds): shots that hit nothing and burst on expiry.
        public static int DebugExpiryBursts;

        // 0.4.2 B5 (E19): the same per source weapon, so a probe shows no status weapon burst.
        public static readonly Dictionary<string, int> DebugExpiryBurstsBySource = new Dictionary<string, int>();

        // Autopilot `newarms` (slice 18 C2): returning blades that turned, were caught, and their hits per leg.
        public static int DebugReturnTurns;
        public static int DebugReturnCatches;
        public static int DebugOutboundHits;
        public static int DebugReturnHits;

        public bool DebugReturnsToOwner => _returnsToOwner;

        // Slice 18 C3: mines laid, armed, burst by a touch / at expiry / by the cap, the most alive at once for one
        // owner, and the youngest mine a touch set off (never under its arm time).
        public static int DebugMinesLaid;
        public static int DebugMinesArmed;
        public static int DebugMineTouchBursts;
        public static int DebugMineExpiryBursts;
        public static int DebugMineCapBursts;
        public static int DebugMinePeakAlive;
        public static float DebugMineYoungestTouch = float.MaxValue;

        // 0.4.4 G3: mines thrown, the shortest and longest throw, and landings off the open floor (0 is right).
        public static int DebugMinesThrown;
        public static float DebugMineShortestThrow = float.MaxValue;
        public static float DebugMineLongestThrow;
        public static int DebugMineClosedLandings;

        public bool DebugArmedMine => _stationary && _circleCollider2D != null && _circleCollider2D.enabled;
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
        // Internal so CardEffectDescriber names the same numbers on the "misses explode" card.
        internal const float ExpireExplosionRadius = 1.1f;
        internal const float ExpireExplosionDamageScale = 0.75f;
        private float _explosionRadius = ExpireExplosionRadius;
        private float _explosionDamageScale = ExpireExplosionDamageScale;

        // A list, so a burst in a big crowd reaches everyone in it (the array before 0.4.4 held 24).
        private static readonly List<Collider2D> ExplosionBuffer = new List<Collider2D>(64);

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

            if (_flightRemaining > 0f)
            {
                TickThrow();
                return;
            }

            if (_stationary)
            {
                TickMine();
                return;
            }

            if (_returning)
            {
                var target = ProjectileFlightRules.ReturnTarget(_owner, _launchOrigin);

                // W2: caught - by its owner or because the owner walked into it - without a burst.
                if (ProjectileFlightRules.IsCaught(_rigidbody2D.position, target, _radius, _speed * Time.fixedDeltaTime))
                {
#if UNITY_EDITOR
                    DebugReturnCatches++;
#endif
                    Release();
                    return;
                }

                _direction = (target - _rigidbody2D.position).normalized;
            }

            _rigidbody2D.MovePosition(_rigidbody2D.position + _direction * (_speed * Time.fixedDeltaTime));

            if (_spinDegreesPerSecond != 0f)
            {
                _rigidbody2D.MoveRotation(_rigidbody2D.rotation + _spinDegreesPerSecond * Time.fixedDeltaTime);
            }

            _remainingLifetime -= Time.fixedDeltaTime;

            if (_remainingLifetime <= 0f && _returnsToOwner && !_returning)
            {
                BeginReturn();
                return;
            }

            if (_remainingLifetime <= 0f)
            {
                if ((_explodeOnExpire || _explodeOnImpact) && _hitTargets.Count == 0)
                {
#if UNITY_EDITOR
                    if (_explodeOnExpire)
                    {
                        DebugExpiryBursts++;
                        var burstSource = _damageContext.SourceId ?? "?";
                        DebugExpiryBurstsBySource.TryGetValue(burstSource, out var sourceBursts);
                        DebugExpiryBurstsBySource[burstSource] = sourceBursts + 1;
                    }
#endif
                    Explode(_explodeOnExpire);
                }

                Release();
            }
        }

        // The way back is a second pass: every enemy can be hit once more, the pierce count starts over and
        // the clock gets a fresh budget, so a blade that cannot reach its owner still ends.
        private void BeginReturn()
        {
            _returning = true;
            _hitTargets.Clear();
            _remainingPierceCount = _pierceCount;
            _remainingLifetime = _returnLegSeconds;
#if UNITY_EDITOR
            DebugReturnTurns++;
#endif
        }

        private void OnDisable()
        {
            LeavePlayerBudget();

            if (_stationary)
            {
                LiveMines.Remove(this);
            }
        }

        private void LeavePlayerBudget()
        {
            if (_countsTowardPlayerBudget)
            {
                _countsTowardPlayerBudget = false;
                ActivePlayerProjectileCount = Mathf.Max(0, ActivePlayerProjectileCount - 1);
            }
        }

        // Lifetime and arming wait for the landing. The mine grows with its height, so the arc reads as a throw.
        private void TickThrow()
        {
            _flightRemaining -= Time.fixedDeltaTime;

            if (_flightRemaining <= 0f)
            {
                LandMine();
                return;
            }

            var progress = 1f - _flightRemaining / _data.FlightSeconds;
            var height = Mathf.Sin(progress * Mathf.PI) * ThrowHeight;
            transform.position = Vector2.Lerp(_launchOrigin, _landing, progress) + Vector2.up * height;
            transform.localScale = _restScale * (1f + ThrowGrowth * height);
        }

        private void TickMine()
        {
            _remainingLifetime -= Time.fixedDeltaTime;

            if (!_circleCollider2D.enabled && _remainingLifetime <= _armAtRemaining)
            {
                // Enabling the collider also reports an enemy that already stands on the mine.
                _circleCollider2D.enabled = true;
                var armedSprite = _data.ResolveArmedSprite();

                if (armedSprite != null)
                {
                    _spriteRenderer.sprite = armedSprite;
                }
#if UNITY_EDITOR
                DebugMinesArmed++;
#endif
            }

            if (_remainingLifetime <= 0f)
            {
#if UNITY_EDITOR
                DebugMineExpiryBursts++;
#endif
                Burst();
            }
        }

        // Every mine ends in a burst at full damage over its burst radius; a drawn one (online) only shows it.
        private void Burst()
        {
            SetSplash(_data.BurstRadius, 1f);

            if (_drawnOnly)
            {
                CombatVfxSpawner.SpawnSplashBurst(transform.position, _explosionRadius);
            }
            else
            {
                Explode(false);
            }

            Release();
        }

        // Down: at _mineCap lying mines of one owner and weapon the oldest bursts before the new one joins them.
        // shortcut: a volley wider than the cap (Ring Discharge with many extra mines) bursts its own first mines as they
        // land - accepted in NEW_WEAPONS §3.3; cap per volley if a ring build matters.
        private void LandMine()
        {
            _flightRemaining = 0f;
            transform.position = _landing;
            transform.localScale = _restScale;
            // Lying mines have their own cap; 36 of them would fill the projectile budget and silence every weapon.
            LeavePlayerBudget();
            var alive = OlderLyingMines(out var oldest);

            while (alive >= _mineCap && oldest != null)
            {
#if UNITY_EDITOR
                DebugMineCapBursts++;
#endif
                oldest.Burst();
                alive = OlderLyingMines(out oldest);
            }
#if UNITY_EDITOR
            DebugMinesLaid++;
            DebugMinePeakAlive = Mathf.Max(DebugMinePeakAlive, alive + 1);
            DebugMineClosedLandings += _data.ThrowDistance > 0f && !ArenaLayoutRuntime.IsOpenFloor(_landing, 0f) ? 1 : 0;
#endif
        }

        private int OlderLyingMines(out CombatProjectile oldest)
        {
            oldest = null;
            var count = 0;

            foreach (var mine in LiveMines)
            {
                if (mine != null && mine != this && mine.gameObject.activeSelf && mine._flightRemaining <= 0f
                    && mine._owner == _owner && mine._data == _data && mine._drawnShooter == _drawnShooter)
                {
                    oldest = oldest != null ? oldest : mine;
                    count++;
                }
            }

            return count;
        }

        // The data's cap for every copy of the weapon its owner holds.
        private static int MineCapOf(GameObject owner, ProjectileData data)
        {
            var player = owner != null ? owner.GetComponent<PlayerCombatController>() : null;
            return data.MaxAlive * Mathf.Max(1, player != null ? player.CountWeaponsFiring(data) : 1);
        }

        // A mine that carries statuses shows it: the colours of all of them, mixed over the art.
        private static Color MineTint(DamageContext hit)
        {
            var sum = Color.clear;
            var effects = hit.HitEffects;
            sum += hit.StatusEffect == StatusEffectType.Freeze ? new Color(0.45f, 0.8f, 1f, 1f) : Color.clear;
            sum += (effects & CombatHitEffects.Burn) != 0 ? new Color(1f, 0.55f, 0.18f, 1f) : Color.clear;
            sum += (effects & CombatHitEffects.Poison) != 0 ? new Color(0.85f, 0.95f, 0.3f, 1f) : Color.clear;
            sum += (effects & CombatHitEffects.Bleed) != 0 ? new Color(0.86f, 0.12f, 0.24f, 1f) : Color.clear;
            return sum.a > 0f ? Color.Lerp(Color.white, sum / sum.a, 0.7f) : Color.white;
        }

        // Stage change and run end (WaveManager): the old arena's mines leave the floor without a burst.
        public static void ReleaseMines()
        {
            for (var index = LiveMines.Count - 1; index >= 0; index--)
            {
                if (LiveMines[index] != null)
                {
                    LiveMines[index].Release();
                }
            }

            LiveMines.Clear();
        }

        // Spread Synchronised: a shot that flew its whole lifetime without hitting anything bursts,
        // so a wide spread that missed still converts into damage at the end of its reach.
        // fusedRound: the expiry burst (Fused Rounds, Spread Synchronised) has its own pop (Asset 157); a
        // Launcher or Mortar shell keeps the shared splash.
        private void Explode(bool fusedRound)
        {
            // Drawn at the real radius so the player can learn the weapon's reach from what they
            // see. Until 2026-09-27 splash damage was dealt with nothing on screen at all.
            if (fusedRound)
            {
                CombatVfxSpawner.SpawnFusedRoundBurst(transform.position, _explosionRadius);
            }
            else
            {
                CombatVfxSpawner.SpawnSplashBurst(transform.position, _explosionRadius);
            }

            var filter = new ContactFilter2D { useTriggers = Physics2D.queriesHitTriggers };
            filter.SetLayerMask(Physics2D.DefaultRaycastLayers);
            var count = Physics2D.OverlapCircle(transform.position, _explosionRadius, filter, ExplosionBuffer);
            var explosionContext = new DamageContext(
                _damageContext.SourceType,
                _damageContext.DamageKind,
                _damageContext.Amount * _explosionDamageScale,
                transform.position,
                _direction,
                _damageContext.StatusEffect,
                _damageContext.IsCritical,
                _damageContext.SourceId,
                _damageContext.HitEffects,
                _damageContext.SourceSlot,
                _damageContext.FrozenCritMultiplier,
                _damageContext.RemoteOwner,
                _damageContext.SourceSeat,
                _damageContext.ShockDamageMultiplier);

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

        // Tower shots too (2026-12-09): the Mortar's splash would otherwise land on a player beside its target.
        private bool IsFriendlyFire(ICombatHitReceiver receiver)
        {
            return (_damageContext.SourceType == DamageSourceType.Player || _damageContext.SourceType == DamageSourceType.Tower)
                && (receiver is PlayerCombatController || receiver is Heartforge.Gameplay.Coop.Online.NetAvatar);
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

            if (_stationary)
            {
                // Only an enemy sets a mine off: walls and towers carry no hit receiver, and the Core is skipped.
                if (hitbox != null && !(hitbox is CombatHitReceiver receiver && receiver.gameObject.name == CombatHitReceiver.CoreAnchorObjectName))
                {
#if UNITY_EDITOR
                    DebugMineTouchBursts++;
                    DebugMineYoungestTouch = Mathf.Min(DebugMineYoungestTouch, _data.LifetimeSeconds - _remainingLifetime);
#endif
                    Burst();
                }

                return;
            }

            if (hitbox == null)
            {
                if (!other.isTrigger && _returnsToOwner && !_returning)
                {
                    // A blade that meets a wall on the way out comes back instead of breaking.
                    BeginReturn();
                }
                else if (!other.isTrigger)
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
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(DebugSignature) && hitTargetObject.GetComponent<Heartforge.Gameplay.Player.PlayerController>() != null)
            {
                Debug.Log("[Boss] " + DebugSignature + " shot hit the player for " + impactContext.Amount.ToString("0.00"));
            }

            if (_returnsToOwner)
            {
                if (_returning)
                {
                    DebugReturnHits++;
                }
                else
                {
                    DebugOutboundHits++;
                }
            }
#endif

            if (_explodeOnImpact)
            {
                // The direct target is already in _hitTargets, so the burst only reaches the
                // enemies around it - no double hit on the one that was struck.
                Explode(false);

                // A returning blade bursts and flies on (NEW_WEAPONS §3.3).
                if (!_returnsToOwner)
                {
                    Release();
                }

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
        public void LaunchForRemotePlayer(GameObject avatar, ProjectileData projectileData, Vector2 origin, Vector2 direction, DamageContext damageContext, float speedMultiplier, int extraPierce, bool explodeOnExpire, bool explodeOnImpact, int mineCap = 0)
        {
            LaunchAs(NetRole.ForRemotePlayer, avatar, projectileData, origin, direction, damageContext, speedMultiplier, extraPierce, explodeOnExpire, explodeOnImpact, mineCap);
        }

        // On a client: a shot of the host's, drawn. Friendly shots (players, towers) keep the player
        // shots' place under enemy fire. mineCap and shooter keep each player's mines under their own cap.
        public void LaunchDrawn(ProjectileData projectileData, Vector2 origin, Vector2 direction, float speedMultiplier, int extraPierce, bool friendly, int mineCap = 0, ulong shooter = 0)
        {
            var context = new DamageContext(friendly ? DamageSourceType.Tower : DamageSourceType.Enemy, DamageKind.Direct, 0f, origin, direction, null);
            LaunchAs(NetRole.Drawn, null, projectileData, origin, direction, context, speedMultiplier, extraPierce, false, false, mineCap, shooter);

            if (friendly)
            {
                _spriteRenderer.sortingOrder = PlayerProjectileSortingOrder;
            }
        }

        private void LaunchAs(NetRole role, GameObject owner, ProjectileData projectileData, Vector2 origin, Vector2 direction, DamageContext damageContext, float speedMultiplier, int extraPierce, bool explodeOnExpire, bool explodeOnImpact, int mineCap = 0, ulong shooter = 0)
        {
            _drawnOnly = role == NetRole.Drawn;
            _sparesPlayers = false;
            _explodeOnImpact = explodeOnImpact;
            _explosionRadius = ExpireExplosionRadius;
            _explosionDamageScale = ExpireExplosionDamageScale;
            _aimedAtCore = false;
#if UNITY_EDITOR
            DebugSignature = null;
#endif
            EnsureComponents();
            _owner = owner;
            _direction = direction.sqrMagnitude < Mathf.Epsilon ? Vector2.right : direction.normalized;
            _speed = (projectileData != null ? projectileData.Speed : 10f) * Mathf.Max(0.05f, speedMultiplier);
            _remainingLifetime = projectileData != null ? projectileData.LifetimeSeconds : 1f;
            _remainingPierceCount = (projectileData != null ? projectileData.PierceCount : 0) + Mathf.Max(0, extraPierce);
            _pierceCount = _remainingPierceCount;
            _returnsToOwner = projectileData != null && projectileData.ReturnsToOwner;
            _returning = false;
            _returnLegSeconds = _remainingLifetime;
            _spinDegreesPerSecond = projectileData != null ? projectileData.SpinDegreesPerSecond : 0f;
            _radius = projectileData != null ? projectileData.Radius : 0f;
            _launchOrigin = origin;
            LiveMines.Remove(this);
            _data = projectileData;
            _stationary = projectileData != null && projectileData.Stationary;
            _armAtRemaining = _stationary ? _remainingLifetime - projectileData.ArmSeconds : 0f;
            _flightRemaining = 0f;
            _drawnShooter = shooter;
            _mineCap = !_stationary ? 0 : mineCap > 0 ? mineCap : MineCapOf(owner, projectileData);

            if (_stationary)
            {
                _speed = 0f;
            }

            if (_returnsToOwner)
            {
                _remainingLifetime = ProjectileFlightRules.OutboundSeconds(_remainingLifetime);
            }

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
            // A mine lies upright whatever way the player aimed.
            transform.rotation = _stationary ? Quaternion.identity : Quaternion.Euler(0f, 0f, Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg);

            if (projectileData != null)
            {
                var sprite = projectileData.ResolveSprite();

                _spriteRenderer.sprite = sprite != null ? sprite : DebugSpriteFactory.CreateSquare(32f);
                _circleCollider2D.radius = projectileData.Radius;
                _spriteRenderer.color = ResolveShotColor(damageContext.SourceType, projectileData.DebugColor, _stationary || _returnsToOwner)
                    * (_stationary ? MineTint(damageContext) : Color.white);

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
                // A mine too: a trigger in sprite-local units (~0.03 world) would let enemies walk past it.
                // And the Glaive (HitsAtDrawnSize, slice 18 T), whose drawn blade passed over what it did not hit.
                if ((!isPlayerShot && !DebugLegacyHitboxes) || _stationary || projectileData.HitsAtDrawnSize)
                {
                    var scale = Mathf.Max(Mathf.Abs(transform.localScale.x), Mathf.Abs(transform.localScale.y));
                    _circleCollider2D.radius = drawnRadius / Mathf.Max(0.0001f, scale);
                }

                if (damageContext.SourceType == DamageSourceType.Enemy && sprite != null)
                {
                    DrawHostileLarger(projectileData, sprite);
                }
            }
            else
            {
                _spriteRenderer.sprite = DebugSpriteFactory.CreateSquare(32f);
                _spriteRenderer.color = Color.white;
                transform.localScale = Vector3.one * 0.28f;
            }

            ShowHostileOutline(damageContext.SourceType == DamageSourceType.Enemy);

            // Pooled objects carry the last shot's state: every launch sets the collider again.
            _circleCollider2D.enabled = !_stationary;

            if (_stationary)
            {
                _restScale = transform.localScale;
                _landing = ProjectileFlightRules.LandingPoint(origin, _direction, projectileData.ThrowDistance);
                LiveMines.Add(this);
#if UNITY_EDITOR
                var thrown = Vector2.Distance(origin, _landing);
                DebugMinesThrown += thrown > 0f ? 1 : 0;
                DebugMineShortestThrow = Mathf.Min(DebugMineShortestThrow, thrown);
                DebugMineLongestThrow = Mathf.Max(DebugMineLongestThrow, thrown);
#endif

                if (projectileData.ThrowDistance > 0f)
                {
                    _flightRemaining = projectileData.FlightSeconds;
                }
                else
                {
                    LandMine();
                }
            }

            if (role != NetRole.Drawn)
            {
                Heartforge.Gameplay.Coop.Online.NetShots.OnLaunched(owner, projectileData, origin, _direction, damageContext, speedMultiplier, extraPierce, explodeOnExpire, explodeOnImpact, _mineCap);
            }

            gameObject.SetActive(true);
        }

        // A tower's own burst (Tower_Mortar), set right after Launch; every Launch resets it.
        public void SetSplash(float radius, float damageShare)
        {
            _explosionRadius = Mathf.Max(0.1f, radius);
            _explosionDamageScale = Mathf.Max(0f, damageShare);
        }

        // Swaps in the trimmed figure at 1.8x its old drawn size and puts the collider's world radius back.
        private void DrawHostileLarger(ProjectileData data, Sprite sprite)
        {
            var hitWorldRadius = _circleCollider2D.radius * MaxScale();
            var grow = HostileVisualScale;
            var trimmed = TrimmedHostileSprite(data);

            if (trimmed != null)
            {
                // Same figure, other pixels-per-unit: this keeps it at its old drawn size before the 1.8x.
                grow *= trimmed.pixelsPerUnit / sprite.pixelsPerUnit;
                _spriteRenderer.sprite = trimmed;
            }

            transform.localScale = new Vector3(transform.localScale.x * grow, transform.localScale.y * grow, 1f);
            _circleCollider2D.radius = hitWorldRadius / MaxScale();
        }

        private float MaxScale()
        {
            return Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(transform.localScale.x), Mathf.Abs(transform.localScale.y)));
        }

        // Trimmed once per asset. Only file art is trimmed; an asset sprite or a sheet cell keeps its canvas and just grows.
        private static Sprite TrimmedHostileSprite(ProjectileData data)
        {
            if (TrimmedHostileSprites.TryGetValue(data, out var trimmed) && trimmed != null)
            {
                return trimmed;
            }

            trimmed = data.Sprite == null && !string.IsNullOrWhiteSpace(data.ProjectSpritePath)
                ? DebugSpriteFactory.LoadProjectSpriteTrimmed(data.ProjectSpritePath, 1f)
                : null;
            TrimmedHostileSprites[data] = trimmed;
            return trimmed;
        }

        // A wide dark rim and a thin hot edge behind the bullet. Made once per pooled shot and kept.
        private void ShowHostileOutline(bool show)
        {
            if (show && _outline == null)
            {
                _outline = MakeRim("HostileOutline", HostileOutlineScale, HostileOutlineColor);
                _edge = MakeRim("HostileEdge", HostileEdgeScale, HostileEdgeColor);
            }

            if (_outline == null)
            {
                return;
            }

            _outline.gameObject.SetActive(show);
            _edge.gameObject.SetActive(show);

            if (show)
            {
                var silhouette = EnemyDeathGhosts.SilhouetteOf(_spriteRenderer.sprite);
                ShowRim(_outline, silhouette, 2);
                ShowRim(_edge, silhouette, 1);
            }
        }

        private SpriteRenderer MakeRim(string name, float scale, Color color)
        {
            var rim = new GameObject(name).AddComponent<SpriteRenderer>();
            rim.transform.SetParent(transform, false);
            rim.transform.localScale = Vector3.one * scale;
            rim.color = color;
            rim.sharedMaterial = _spriteRenderer.sharedMaterial;
            return rim;
        }

        private void ShowRim(SpriteRenderer rim, Sprite silhouette, int ordersBehind)
        {
            // Without a readable texture there is no white copy; the bullet's own sprite, multiplied, still draws a rim.
            rim.sprite = silhouette != null ? silhouette : _spriteRenderer.sprite;
            rim.sortingLayerID = _spriteRenderer.sortingLayerID;
            rim.sortingOrder = _spriteRenderer.sortingOrder - ordersBehind;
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