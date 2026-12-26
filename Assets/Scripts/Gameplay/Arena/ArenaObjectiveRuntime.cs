using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Shared;
using UnityEngine;

namespace Heartforge.Gameplay.Arena
{
    // The world object for one arena objective: a body that pulses, a ring that drains as the
    // lifetime runs out, and a walk-over claim (owner chose D3 option 1 - no channel, no button).
    //
    // Deliberately NOT built on ResourcePickupRuntime, and deliberately not registered with
    // ResourcePickupPool. That pool's ForceCollectAll() vacuums every live pickup into the player
    // when a wave ends, which would hand the player every cache they ignored - silently, and only
    // in a full playthrough (D8). An objective that expires has to actually be lost.
    public sealed class ArenaObjectiveRuntime : MonoBehaviour
    {
        private const string BodySpritePath = "Assets/Art/Environment/Arena/arena_salvage_cache.png";
        private const string RingSpritePath = "Assets/Art/Environment/Arena/arena_objective_ring.png";
        private const float PulseBeatsPerSecond = 1.1f;
        private const float UrgentBeatsPerSecond = 3.2f;
        private const float RingOuterScale = 1.85f;
        private static readonly Color UrgentColor = new Color(1f, 0.38f, 0.3f, 1f);

        // 0.4.1 T5: three rings at the cache as it appears, half a second apart.
        private const int SpawnPings = 3;
        private const float SpawnPingGapSeconds = 0.5f;

        // Reused every frame by the claim check; no allocation per frame.
        private static readonly List<Vector2> s_positions = new List<Vector2>();
        private static readonly List<bool> s_alive = new List<bool>();
        private static readonly List<Heartforge.Gameplay.Coop.Online.NetAvatar> s_friends = new List<Heartforge.Gameplay.Coop.Online.NetAvatar>();

        private ArenaObjectiveData _data;
        private Transform _playerTarget;
        private int _pingsLeft;
        private float _nextPingIn;
        private Action<ArenaObjectiveRuntime> _claimed;
        private Action<ArenaObjectiveRuntime> _expired;

        private SpriteRenderer _body;
        private SpriteRenderer _ring;
        private Vector3 _bodyBaseScale;
        private float _ringBaseScale = 1f;
        private float _remainingSeconds;
        private float _lifetimeSeconds;
        private bool _isLive;
        private int _hostSecondsLeft;

        public ArenaObjectiveData Data => _data;

        public float RemainingSeconds => _remainingSeconds;

        public float LifetimeSeconds => _lifetimeSeconds;

        // The player who walked over it (set just before the claim callback); the timed buff goes to them.
        public Heartforge.Gameplay.Combat.PlayerCombatController ClaimedBy { get; private set; }

        // Online, on the host: the friend on another PC who walked over it instead (ClaimedBy is null then).
        public Heartforge.Gameplay.Coop.Online.NetAvatar ClaimedByFriend { get; private set; }

        // The cache on the field now, or null: the edge arrow (CoreThreatPresenter) and the autopilot read it.
        public static ArenaObjectiveRuntime Live { get; private set; }

        // 0.4.1 T3: the nearest living player inside the radius claims it; -1 when nobody does. A downed
        // player standing on it does not.
        public static int ClaimerIndex(IReadOnlyList<Vector2> positions, IReadOnlyList<bool> alive, Vector2 at, float radius)
        {
            var best = -1;
            var bestDistance = radius * radius;

            for (var index = 0; index < positions.Count; index++)
            {
                var distance = (positions[index] - at).sqrMagnitude;

                if (alive[index] && distance <= bestDistance)
                {
                    best = index;
                    bestDistance = distance;
                }
            }

            return best;
        }

        public void Initialize(
            ArenaObjectiveData data,
            Vector2 position,
            float lifetimeSeconds,
            Transform playerTarget,
            Action<ArenaObjectiveRuntime> onClaimed,
            Action<ArenaObjectiveRuntime> onExpired)
        {
            _data = data;
            _playerTarget = playerTarget;
            _claimed = onClaimed;
            _expired = onExpired;
            _lifetimeSeconds = Mathf.Max(0.5f, lifetimeSeconds);
            _remainingSeconds = _lifetimeSeconds;
            _isLive = true;
            _hostSecondsLeft = 0;
            ClaimedBy = null;
            ClaimedByFriend = null;
            Live = this;
            _pingsLeft = SpawnPings;
            _nextPingIn = 0f;

            EnsureVisuals();
            transform.position = position;
            gameObject.SetActive(true);
        }

        // A client's copy of the host's cache (NetCache): it follows the host's clock, and only the host ends it.
        public void FollowHostClock(int secondsLeft)
        {
            if (secondsLeft != _hostSecondsLeft)
            {
                _hostSecondsLeft = secondsLeft;
                _remainingSeconds = secondsLeft;
            }
        }

        // Called when the wave ends before the objective did. Silent: this is neither a claim nor
        // an expiry, so neither callback fires and nothing is credited.
        public void Dismiss()
        {
            _isLive = false;
            gameObject.SetActive(false);
        }

        private void EnsureVisuals()
        {
            if (_body != null)
            {
                return;
            }

            var size = _data != null ? _data.WorldSize : 1.1f;
            var tint = _data != null ? _data.Tint : Color.yellow;

            _body = gameObject.GetComponent<SpriteRenderer>();

            if (_body == null)
            {
                _body = gameObject.AddComponent<SpriteRenderer>();
            }

            // Both files are a ~515px subject on a 1422x702 canvas, so they are fitted by their
            // opaque region - fitting the file would scale the padding and render the cache at
            // roughly a third of the intended size, which is the same trap the Core fell into.
            var bodyTexture = DebugSpriteFactory.LoadTextureFromProjectFile(BodySpritePath);
            var bodySprite = bodyTexture != null ? DebugSpriteFactory.CreateSprite(bodyTexture, 100f) : null;

            if (bodySprite != null)
            {
                _body.sprite = bodySprite;
                _body.color = Color.white;
                DebugSpriteFactory.FitTransformToSpriteContent(transform, bodySprite, bodyTexture, Vector2.one * size);
            }
            else
            {
                _body.sprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);
                _body.color = tint;
                transform.localScale = new Vector3(size, size, 1f);
            }

            // Above the arena floor and props, below projectiles and the player.
            _body.sortingOrder = -3;
            _bodyBaseScale = transform.localScale;

            var ringObject = new GameObject("ClaimRing");
            ringObject.transform.SetParent(transform, false);
            _ring = ringObject.AddComponent<SpriteRenderer>();
            var ringTexture = DebugSpriteFactory.LoadTextureFromProjectFile(RingSpritePath);
            var ringSprite = ringTexture != null ? DebugSpriteFactory.CreateSprite(ringTexture, 100f) : null;
            _ring.sprite = ringSprite != null ? ringSprite : DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);
            _ring.color = new Color(1f, 1f, 1f, 0.85f);
            _ring.sortingOrder = -4;

            // The ring is a child, so its scale multiplies the body's fit. Normalising by the body
            // scale keeps the ring's world size independent of how the cache art happened to be
            // padded, which is what lets RingOuterScale stay a readable "how much bigger" number.
            var bodyScale = Mathf.Max(0.0001f, transform.localScale.x);
            var ringFit = ringSprite != null && ringTexture != null
                ? size / Mathf.Max(0.0001f, DebugSpriteFactory.GetOpaqueSizePixels(ringTexture).x / 100f) / bodyScale
                : 1f;
            ringObject.transform.localScale = new Vector3(ringFit * RingOuterScale, ringFit * RingOuterScale, 1f);
            _ringBaseScale = ringFit;
        }

        private void Update()
        {
            if (!_isLive || _data == null)
            {
                return;
            }

            // Unscaled would keep running under a pause overlay; this must not. Scaled delta is
            // correct here precisely because a paused game should not burn the cache's lifetime.
            _remainingSeconds -= Time.deltaTime;
            var isHosts = _hostSecondsLeft > 0;

            if (_remainingSeconds <= 0f && !isHosts)
            {
                _isLive = false;
                gameObject.SetActive(false);
                _expired?.Invoke(this);
                return;
            }

            UpdatePresentation();
            TickSpawnPings();

            if (!isHosts && FindClaimer())
            {
                _isLive = false;
                gameObject.SetActive(false);
                _claimed?.Invoke(this);
            }
        }

        private void OnDisable()
        {
            if (Live == this)
            {
                Live = null;
            }
        }

        // Every player on this PC (local co-op seats included) and, on an online host, the friends' avatars: the
        // host alone decides, from where it has them standing. Sets ClaimedBy or ClaimedByFriend.
        private bool FindClaimer()
        {
            var players = Heartforge.Gameplay.Coop.CoopPlayers.All;

            if (players.Count == 0)
            {
                // No registered player (an Edit Mode scene): the transform the wave handed over, as before.
                if (_playerTarget == null
                    || ((Vector2)_playerTarget.position - (Vector2)transform.position).sqrMagnitude > _data.ClaimRadius * _data.ClaimRadius)
                {
                    return false;
                }

                ClaimedBy = _playerTarget.GetComponent<Heartforge.Gameplay.Combat.PlayerCombatController>();
                return ClaimedBy != null;
            }

            s_positions.Clear();
            s_alive.Clear();
            s_friends.Clear();

            for (var index = 0; index < players.Count; index++)
            {
                var player = players[index];
                s_positions.Add(player != null ? (Vector2)player.transform.position : new Vector2(float.MaxValue, float.MaxValue));
                s_alive.Add(player != null && player.IsAlive);
            }

            if (Heartforge.Gameplay.Coop.Online.NetSession.IsHost)
            {
                foreach (var avatar in Heartforge.Gameplay.Coop.Online.NetAvatar.All)
                {
                    if (avatar != null && !avatar.IsOwner && avatar.InRun)
                    {
                        s_friends.Add(avatar);
                        s_positions.Add(avatar.Position);
                        s_alive.Add(avatar.IsAlive);
                    }
                }
            }

            var claimer = ClaimerIndex(s_positions, s_alive, transform.position, _data.ClaimRadius);

            if (claimer >= players.Count)
            {
                ClaimedByFriend = s_friends[claimer - players.Count];
            }
            else if (claimer >= 0)
            {
                ClaimedBy = players[claimer];
            }

            return claimer >= 0;
        }

        private void TickSpawnPings()
        {
            if (_pingsLeft <= 0)
            {
                return;
            }

            _nextPingIn -= Time.deltaTime;

            if (_nextPingIn > 0f)
            {
                return;
            }

            _pingsLeft--;
            _nextPingIn = SpawnPingGapSeconds;
            Heartforge.Gameplay.Combat.CombatVfxSpawner.SpawnObjectivePing(transform.position, _data.Tint);
        }

        private void UpdatePresentation()
        {
            var isUrgent = _remainingSeconds <= _data.UrgentSeconds;
            var beats = isUrgent ? UrgentBeatsPerSecond : PulseBeatsPerSecond;
            var beat = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f * beats);
            var tint = _data.Tint;

            if (_body != null)
            {
                _body.color = isUrgent ? Color.Lerp(tint, UrgentColor, beat) : tint;
                var scale = 1f + 0.08f * beat;
                transform.localScale = _bodyBaseScale * scale;
            }

            if (_ring != null)
            {
                // The ring closes in as the lifetime drains, so "how long have I got" is readable
                // at arena scale, where a digit would not be.
                var normalized = Mathf.Clamp01(_remainingSeconds / _lifetimeSeconds);
                var ringScale = _ringBaseScale * Mathf.Lerp(1.05f, RingOuterScale, normalized);
                _ring.transform.localScale = new Vector3(ringScale, ringScale, 1f);
                var ringColor = isUrgent ? UrgentColor : tint;
                _ring.color = new Color(ringColor.r, ringColor.g, ringColor.b, 0.18f + 0.2f * beat);
            }
        }
    }
}
