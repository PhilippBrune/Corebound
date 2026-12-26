using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Shared;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // COOP_ONLINE step 3: an enemy or boss of the host's run, drawn on every client. The host writes
    // where it is, its sprite, tint and health, and sends the statuses it takes. On a client a shot stops
    // on it and does nothing more: since step 4 the host flies that client's shot itself and decides the
    // hit (NetShots). shortcut: the sprite is found by name among the client's loaded sprites, a ring
    // when it is not; upgrade with the enemy's own presentation.
    public sealed class NetEnemy : NetworkBehaviour, ICombatHitReceiver
    {
        private const float Smoothing = 18f;

        private readonly NetworkVariable<Vector2> _position = new NetworkVariable<Vector2>();
        private readonly NetworkVariable<float> _health = new NetworkVariable<float>(1f);
        private readonly NetworkVariable<float> _scale = new NetworkVariable<float>(1f);
        private readonly NetworkVariable<bool> _flip = new NetworkVariable<bool>();
        // The art file the host's enemy was loaded from (a name for imported sprites). Until 0.2.5 only
        // the name went across, which is empty for art loaded at runtime: a friend over Steam saw no
        // enemies and no boss at all (owner's playtest of 0.2.4).
        private readonly NetworkVariable<FixedString128Bytes> _sprite = new NetworkVariable<FixedString128Bytes>();
        private readonly NetworkVariable<Color> _tint = new NetworkVariable<Color>(Color.white);
        private readonly NetworkVariable<bool> _boss = new NetworkVariable<bool>();

        private Transform _source;
        private ICombatHitReceiver _sourceReceiver;
        private SpriteRenderer _sourceRenderer;
        private SpriteRenderer _body;
        private string _shownSprite;

        // Host: which real enemy this proxy follows.
        public void Bind(Transform source, bool boss)
        {
            _source = source;
            _sourceReceiver = source.GetComponent<ICombatHitReceiver>();
            _sourceRenderer = source.GetComponentInChildren<SpriteRenderer>();
            _boss.Value = boss;
        }

        public Transform Source => _source;

        public override void OnNetworkSpawn()
        {
            NetworkObject.DestroyWithScene = true;

            if (IsServer)
            {
                CombatEvents.StatusApplied += OnStatusApplied;
                return;
            }

            if (_boss.Value)
            {
                s_boss = this;
            }

            _body = gameObject.AddComponent<SpriteRenderer>();
            _body.sortingOrder = 300;
            var body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            _hitbox = gameObject.AddComponent<CircleCollider2D>();
            _hitbox.isTrigger = true;
            _hitbox.radius = 0.45f;

            if (!_boss.Value)
            {
                ClientEnemies.Add(this);
            }
        }

        // ---- O5: a host enemy's death on this client ----

        private const float DyingMatchRadius = 1.5f;
        // The host despawns a dead enemy's copy on its next scan (0.2 s); a copy hidden by a wrong match
        // (two enemies on one spot) shows again after this.
        private const float DyingHiddenSeconds = 0.6f;
        private static readonly System.Collections.Generic.List<NetEnemy> ClientEnemies = new System.Collections.Generic.List<NetEnemy>();
        private CircleCollider2D _hitbox;
        private float _hiddenUntil = -1f;

        // The nearest shown copy to where the host's enemy died, hidden here at once (no hitbox either, so
        // this client's shots pass) and handed back for the death ghost; null when none is near.
        public static SpriteRenderer TakeDyingBody(Vector2 point)
        {
            NetEnemy nearest = null;
            var best = DyingMatchRadius * DyingMatchRadius;

            foreach (var enemy in ClientEnemies)
            {
                if (enemy == null || enemy._body == null || !enemy._body.enabled)
                {
                    continue;
                }

                var distance = ((Vector2)enemy.transform.position - point).sqrMagnitude;

                if (distance < best)
                {
                    best = distance;
                    nearest = enemy;
                }
            }

            if (nearest == null)
            {
                return null;
            }

            nearest.SetShown(false);
            nearest._hiddenUntil = Time.time + DyingHiddenSeconds;
            return nearest._body;
        }

        private void SetShown(bool shown)
        {
            _body.enabled = shown;
            _hitbox.enabled = shown;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                if (_source == null)
                {
                    return;
                }

                _position.Value = _source.position;
                _scale.Value = _source.lossyScale.x;

                if (_sourceReceiver is CombatHitReceiver receiver)
                {
                    _health.Value = receiver.CurrentHealthNormalized;
                }

                if (_sourceRenderer != null)
                {
                    _flip.Value = _sourceRenderer.flipX;
                    _tint.Value = _sourceRenderer.color;
                    var sprite = _sourceRenderer.sprite;
                    var path = sprite != null ? DebugSpriteFactory.PathOf(sprite) : null;
                    _sprite.Value = new FixedString128Bytes(path ?? (sprite != null ? Truncate(sprite.name) : string.Empty));
                }

                return;
            }

            if (_hiddenUntil >= 0f && Time.time >= _hiddenUntil)
            {
                _hiddenUntil = -1f;
                SetShown(true);
            }

            transform.position = Vector2.Lerp(transform.position, _position.Value, 1f - Mathf.Exp(-Smoothing * Time.deltaTime));

            if (s_boss == this)
            {
                LastBossPosition = transform.position;
            }
            transform.localScale = Vector3.one * Mathf.Max(0.1f, _scale.Value);
            var name = _sprite.Value.ToString();

            if (name != _shownSprite)
            {
                _shownSprite = name;
                var sprite = name.StartsWith("Assets/", System.StringComparison.Ordinal) ? DebugSpriteFactory.LoadProjectSprite(name) : NetLookup<Sprite>.Find(name);
                _body.sprite = sprite != null ? sprite : DebugSpriteFactory.ResolveRingSprite();
            }

            _body.flipX = _flip.Value;
            _body.color = _tint.Value;
            NetAvatar.MatchCharacterLayer(_body, 10);
        }

        private static string Truncate(string text) => text.Length <= 120 ? text : text.Substring(0, 120);

        // A client: the host's boss, for the boss bar (WaveManager.BossHealthNormalized); -1 without one.
        private static NetEnemy s_boss;

        public static float BossHealth => s_boss != null ? s_boss._health.Value : -1f;

        // TRANSITION_VFX: where a client draws the boss's eruption and enrage pulse. The position outlives
        // the proxy, which the host may despawn before this client raises the defeat.
        public static Transform BossBody => s_boss != null ? s_boss.transform : null;

        public static Vector2 LastBossPosition { get; private set; }

        // A client's own shot stops here; the hit is the host's to decide.
        public void ReceiveHit(GameObject source, DamageContext damageContext)
        {
        }

        // ---- Statuses: the host's burn, freeze, poison or bleed on this enemy, drawn on the clients ----

        public override void OnNetworkDespawn()
        {
            CombatEvents.StatusApplied -= OnStatusApplied;
            ClientEnemies.Remove(this);

            if (s_boss == this)
            {
                s_boss = null;
            }
        }

        public override void OnDestroy()
        {
            CombatEvents.StatusApplied -= OnStatusApplied;
            ClientEnemies.Remove(this);
            base.OnDestroy();
        }

        private void OnStatusApplied(StatusAppliedEventArgs eventArgs)
        {
            if (_source != null && eventArgs.Target == _source.gameObject)
            {
                StatusRpc((byte)eventArgs.EffectType);
            }
        }

        // For the follower line: the host's freezes drawn on this copy (Whiteout, Cryo).
        public static int FreezesDrawn { get; private set; }

        [Rpc(SendTo.NotServer)]
        private void StatusRpc(byte effect)
        {
            FreezesDrawn += (StatusEffectType)effect == StatusEffectType.Freeze ? 1 : 0;
            CombatVfxSpawner.DrawRemoteStatus(gameObject, (StatusEffectType)effect);
        }
    }
}
