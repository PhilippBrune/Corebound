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
            var hitbox = gameObject.AddComponent<CircleCollider2D>();
            hitbox.isTrigger = true;
            hitbox.radius = 0.45f;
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

            transform.position = Vector2.Lerp(transform.position, _position.Value, 1f - Mathf.Exp(-Smoothing * Time.deltaTime));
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

        // A client's own shot stops here; the hit is the host's to decide.
        public void ReceiveHit(GameObject source, DamageContext damageContext)
        {
        }

        // ---- Statuses: the host's burn, freeze, poison or bleed on this enemy, drawn on the clients ----

        public override void OnNetworkDespawn()
        {
            CombatEvents.StatusApplied -= OnStatusApplied;

            if (s_boss == this)
            {
                s_boss = null;
            }
        }

        public override void OnDestroy()
        {
            CombatEvents.StatusApplied -= OnStatusApplied;
            base.OnDestroy();
        }

        private void OnStatusApplied(StatusAppliedEventArgs eventArgs)
        {
            if (_source != null && eventArgs.Target == _source.gameObject)
            {
                StatusRpc((byte)eventArgs.EffectType);
            }
        }

        [Rpc(SendTo.NotServer)]
        private void StatusRpc(byte effect)
        {
            CombatVfxSpawner.DrawRemoteStatus(gameObject, (StatusEffectType)effect);
        }
    }
}
