using System.Collections.Generic;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Enemies;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // COOP_ONLINE step 4: the host decides every hit.
    // - A client's own shots fly on the client - they stop on the host's enemies there but hurt
    //   nothing - and are sent to the host, which flies them for real from the client's avatar.
    // - Every shot the host flies (its player's, its towers', its enemies', a client's) is drawn on the
    //   other copies; the copy that fired a shot already draws it.
    // - Every hit, crit and kill on the host's enemies is drawn on the clients as a spark, a crit
    //   number or a burst.
    // Collected during a frame and sent from NetSession.LateUpdate in batches.
    public static class NetShots
    {
        private const int MaxPerMessage = 48;
        private const float MaxSpeedMultiplier = 10f;
        private const byte ExplodeOnExpireFlag = 1;
        private const byte ExplodeOnImpactFlag = 2;
        private const byte CriticalFlag = 4;

        private static readonly List<NetShot> s_toHost = new List<NetShot>();
        private static readonly List<NetDrawnShot> s_toDraw = new List<NetDrawnShot>();
        private static readonly List<NetHit> s_hits = new List<NetHit>();
        private static readonly List<CombatProjectile> s_pool = new List<CombatProjectile>();
        private static Transform s_poolRoot;

        // For the test logs (NetSession's follower line, the autopilot's ONLINE line).
        private static int s_flownForRemote;
        private static int s_drawn;
        private static int s_hitsDrawn;
        private static int s_sentToHost;

        public static string Describe() => "sent=" + s_sentToHost + " flownForClients=" + s_flownForRemote + " drawn=" + s_drawn + " hitsDrawn=" + s_hitsDrawn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            s_toHost.Clear();
            s_toDraw.Clear();
            s_hits.Clear();
            s_pool.RemoveAll(projectile => projectile == null);
        }

        // From CombatProjectile for every shot this copy flies for real.
        public static void OnLaunched(GameObject owner, ProjectileData data, Vector2 origin, Vector2 direction, DamageContext context,
            float speedMultiplier, int extraPierce, bool explodeOnExpire, bool explodeOnImpact, int mineCap)
        {
            if (!NetSession.IsRunning)
            {
                return;
            }

            if (NetSession.IsFollower)
            {
                var player = PlayerCombatController.Primary;

                if (context.SourceType == DamageSourceType.Player && player != null && owner == player.gameObject)
                {
                    s_toHost.Add(new NetShot
                    {
                        Origin = origin,
                        Direction = direction,
                        SpeedMultiplier = speedMultiplier,
                        ExtraPierce = (byte)Mathf.Clamp(extraPierce, 0, byte.MaxValue),
                        Flags = (byte)((explodeOnExpire ? ExplodeOnExpireFlag : 0) | (explodeOnImpact ? ExplodeOnImpactFlag : 0) | (context.IsCritical ? CriticalFlag : 0)),
                        Projectile = NameOf(data),
                        Amount = context.Amount,
                        Kind = (byte)context.DamageKind,
                        Status = context.StatusEffect.HasValue ? (sbyte)context.StatusEffect.Value : (sbyte)-1,
                        SourceId = new FixedString64Bytes(Truncate(context.SourceId)),
                        HitEffects = (byte)context.HitEffects,
                        Slot = (sbyte)Mathf.Clamp(context.SourceSlot, sbyte.MinValue, sbyte.MaxValue),
                        FrozenCrit = context.FrozenCritMultiplier,
                        MineCap = (byte)Mathf.Clamp(mineCap, 0, byte.MaxValue),
                    });
                }

                return;
            }

            var avatar = owner != null ? owner.GetComponent<NetAvatar>() : null;
            s_toDraw.Add(new NetDrawnShot
            {
                Origin = origin,
                Direction = direction,
                SpeedMultiplier = speedMultiplier,
                ExtraPierce = (byte)Mathf.Clamp(extraPierce, 0, byte.MaxValue),
                Projectile = NameOf(data),
                Hostile = context.SourceType == DamageSourceType.Enemy,
                Skip = avatar != null ? avatar.OwnerClientId : ulong.MaxValue,
                MineCap = (byte)Mathf.Clamp(mineCap, 0, byte.MaxValue),
            });
        }

        // Host: a client's shot, flown from its avatar. The client is a friend, not a cheater, but a
        // broken number must not reach the enemies.
        public static void FireForRemote(NetAvatar avatar, NetShot shot)
        {
            if (!IsFinite(shot.Amount) || !IsFinite(shot.Origin.x) || !IsFinite(shot.Origin.y) || !IsFinite(shot.SpeedMultiplier))
            {
                return;
            }

            var context = ContextFor(shot, avatar.OwnerClientId, avatar.Seat);
            s_flownForRemote++;
            Take().LaunchForRemotePlayer(avatar.gameObject, NetLookup<ProjectileData>.Find(shot.Projectile.ToString()), shot.Origin, shot.Direction, context,
                Mathf.Clamp(shot.SpeedMultiplier, 0.05f, MaxSpeedMultiplier), shot.ExtraPierce,
                (shot.Flags & ExplodeOnExpireFlag) != 0, (shot.Flags & ExplodeOnImpactFlag) != 0, shot.MineCap);
        }

        // The hit of a client's shot. Whose it is comes from the avatar it was sent through, never from the
        // message; a slot no loadout has goes to the shared cards line (CoreSlot would book it as the Core's).
        // shortcut: ShockDamageMultiplier (Arc Caster x5, +10 % arc damage) is not sent, so a friend's arcs stay at 1; add it to NetShot when the set bonus shows up online.
        public static DamageContext ContextFor(NetShot shot, ulong clientId, int seat)
        {
            return new DamageContext(DamageSourceType.Player, (DamageKind)shot.Kind, Mathf.Max(0f, shot.Amount), shot.Origin, shot.Direction,
                shot.Status >= 0 ? (StatusEffectType?)shot.Status : null, (shot.Flags & CriticalFlag) != 0, shot.SourceId.ToString(),
                (CombatHitEffects)shot.HitEffects, shot.Slot >= 0 && shot.Slot < RunDamageLedger.SlotCount ? shot.Slot : -1,
                IsFinite(shot.FrozenCrit) ? shot.FrozenCrit : 0f, clientId + 1, seat);
        }

        // Client: the host's shots.
        public static void Draw(NetDrawnShot[] shots, ulong localClientId)
        {
            foreach (var shot in shots)
            {
                if (shot.Skip != localClientId)
                {
                    s_drawn++;
                    Take().LaunchDrawn(NetLookup<ProjectileData>.Find(shot.Projectile.ToString()), shot.Origin, shot.Direction,
                        Mathf.Clamp(shot.SpeedMultiplier, 0.05f, MaxSpeedMultiplier), shot.ExtraPierce, !shot.Hostile, shot.MineCap, shot.Skip);
                }
            }
        }

        // Host: what its enemies took, for the clients' sparks and numbers.
        public static void OnDamageTaken(DamageEventArgs eventArgs)
        {
            if (NetSession.IsHost && IsHostEnemy(eventArgs.Target))
            {
                var context = eventArgs.DamageContext;
                s_hits.Add(new NetHit { Point = context.HitPoint, Amount = context.Amount, Kind = (byte)(context.IsCritical && context.SourceType == DamageSourceType.Player ? 1 : 0) });
            }
        }

        public static void OnCombatantDied(DeathEventArgs eventArgs)
        {
            if (NetSession.IsHost && IsHostEnemy(eventArgs.Victim))
            {
                var enemy = eventArgs.Victim.GetComponentInParent<EnemyRuntimeController>();
                s_hits.Add(new NetHit { Point = eventArgs.Victim.transform.position, Kind = (byte)(enemy != null && enemy.IsRangedPressureRole ? 3 : 2) });
            }
        }

        public static void DrawHits(NetHit[] hits)
        {
            s_hitsDrawn += hits.Length;
            var killed = false;

            foreach (var hit in hits)
            {
                if (hit.Kind >= 2)
                {
                    // 3: a ranged enemy, which a relic of this player's may be counting.
                    if (hit.Kind == 3 && Heartforge.Gameplay.Cards.CardService.PrimaryHand != null)
                    {
                        Heartforge.Gameplay.Cards.CardService.PrimaryHand.NotifyRangedEnemyKilled();
                    }

                    CombatVfxSpawner.DrawRemoteDeath(hit.Point);
                    killed = true;
                }
                else
                {
                    CombatVfxSpawner.DrawRemoteHit(hit.Point, hit.Amount, hit.Kind == 1);
                }
            }

            if (hits.Length > 0)
            {
                Heartforge.Audio.AudioManager.PlayRemoteHitStatic(killed);
            }
        }

        public static void Flush()
        {
            var avatar = NetAvatar.Local;

            if (!NetSession.IsRunning || avatar == null || !avatar.IsSpawned)
            {
                Clear();
                return;
            }

            if (NetSession.IsFollower)
            {
                s_sentToHost += s_toHost.Count;
                Send(s_toHost, batch => avatar.ShotsRpc(batch));
                return;
            }

            Send(s_toDraw, batch => avatar.DrawShotsRpc(batch));
            Send(s_hits, batch => avatar.DrawHitsRpc(batch));
        }

        private static void Send<T>(List<T> pending, System.Action<T[]> rpc)
        {
            for (var start = 0; start < pending.Count; start += MaxPerMessage)
            {
                rpc(pending.GetRange(start, Mathf.Min(MaxPerMessage, pending.Count - start)).ToArray());
            }

            pending.Clear();
        }

        private static bool IsHostEnemy(GameObject target)
        {
            return target != null && (target.GetComponentInParent<EnemyRuntimeController>() != null || target.GetComponentInParent<BossRuntimeController>() != null);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static FixedString64Bytes NameOf(ProjectileData data) => data != null ? new FixedString64Bytes(Truncate(data.name)) : default;

        // FixedString64Bytes holds 61 bytes; asset names and weapon ids are ASCII.
        private static string Truncate(string text) => string.IsNullOrEmpty(text) ? string.Empty : text.Length <= 60 ? text : text.Substring(0, 60);

        // The shots this copy flies for the network: launched on demand, kept across scene loads.
        private static CombatProjectile Take()
        {
            foreach (var pooled in s_pool)
            {
                if (pooled != null && !pooled.gameObject.activeSelf)
                {
                    return pooled;
                }
            }

            if (s_poolRoot == null)
            {
                var root = new GameObject("NetShots");
                Object.DontDestroyOnLoad(root);
                s_poolRoot = root.transform;
            }

            var shot = new GameObject("NetShot");
            shot.transform.SetParent(s_poolRoot, false);
            // Its Awake hides it until it is launched.
            var projectile = shot.AddComponent<CombatProjectile>();
            s_pool.Add(projectile);
            return projectile;
        }
    }

    // A client's shot, sent to the host with everything its hit needs.
    public struct NetShot : INetworkSerializable
    {
        public Vector2 Origin;
        public Vector2 Direction;
        public float SpeedMultiplier;
        public byte ExtraPierce;
        public byte Flags;
        public FixedString64Bytes Projectile;
        public float Amount;
        public byte Kind;
        public sbyte Status;
        public FixedString64Bytes SourceId;
        public byte HitEffects;
        public sbyte Slot;
        public float FrozenCrit;
        // How many mines of this shot's weapon its shooter may have lying (0 for every other shot).
        public byte MineCap;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Origin);
            serializer.SerializeValue(ref Direction);
            serializer.SerializeValue(ref SpeedMultiplier);
            serializer.SerializeValue(ref ExtraPierce);
            serializer.SerializeValue(ref Flags);
            serializer.SerializeValue(ref Projectile);
            serializer.SerializeValue(ref Amount);
            serializer.SerializeValue(ref Kind);
            serializer.SerializeValue(ref Status);
            serializer.SerializeValue(ref SourceId);
            serializer.SerializeValue(ref HitEffects);
            serializer.SerializeValue(ref Slot);
            serializer.SerializeValue(ref FrozenCrit);
            serializer.SerializeValue(ref MineCap);
        }
    }

    // A shot the host flies, to be drawn on the clients.
    public struct NetDrawnShot : INetworkSerializable
    {
        public Vector2 Origin;
        public Vector2 Direction;
        public float SpeedMultiplier;
        public byte ExtraPierce;
        public FixedString64Bytes Projectile;
        public bool Hostile;
        public ulong Skip;
        public byte MineCap;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Origin);
            serializer.SerializeValue(ref Direction);
            serializer.SerializeValue(ref SpeedMultiplier);
            serializer.SerializeValue(ref ExtraPierce);
            serializer.SerializeValue(ref Projectile);
            serializer.SerializeValue(ref Hostile);
            serializer.SerializeValue(ref Skip);
            serializer.SerializeValue(ref MineCap);
        }
    }

    // A hit (0), a crit (1) or a kill (2) on one of the host's enemies.
    public struct NetHit : INetworkSerializable
    {
        public Vector2 Point;
        public float Amount;
        public byte Kind;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Point);
            serializer.SerializeValue(ref Amount);
            serializer.SerializeValue(ref Kind);
        }
    }
}
