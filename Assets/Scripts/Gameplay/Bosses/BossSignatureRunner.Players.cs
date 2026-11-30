using System;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop;
using Heartforge.Gameplay.Coop.Online;
using UnityEngine;

namespace Heartforge.Gameplay.Bosses
{
    // Beta pack (owner, 2026-11-24): a signature attack is fair to every player - this PC's players and,
    // online, the players on the other PCs as their avatars on the host. Each attack aims at the
    // nearest living player when it starts, and its hits and slows reach whoever stands in them. Until
    // then only P1 was aimed at and hurt: local guests and online friends were never struck.
    public sealed partial class BossSignatureRunner
    {
        private Transform _target;

        // The player this attack aims at: the nearest living one when it started.
        private Transform Target => _target != null ? _target : _player;

        private void ChooseTarget()
        {
            _target = CoopPlayers.NearestAlive(transform.position, _player);
#if UNITY_EDITOR
            var remote = _target != null ? _target.GetComponent<NetAvatar>() : null;

            if (remote != null)
            {
                Debug.Log("[Boss] " + DebugCurrentSignature + " aims at " + remote.DisplayNameOrSeat() + " (online)");
            }
#endif
        }

        private bool HitPlayerWithin(Vector2 centre, float radius, float damage)
        {
            return HitPlayersWhere(point => (point - centre).sqrMagnitude <= radius * radius, centre, damage);
        }

        // Also the base attacks' marked fields (BossRuntimeController.HitMarkedField).
        public bool HitPlayersWhere(Func<Vector2, bool> caught, Vector2 from, float damage)
        {
            var struck = false;
            var players = CoopPlayers.All;

            // By index: a hit can end a player, and the list must not change under a foreach.
            for (var index = players.Count - 1; index >= 0; index--)
            {
                var player = index < players.Count ? players[index] : null;

                if (player == null || !player.IsAlive || !caught(player.transform.position))
                {
                    continue;
                }

                var offset = (Vector2)player.transform.position - from;
#if UNITY_EDITOR
                var before = player.CurrentHealthNormalized;
#endif
                player.ReceiveHit(gameObject, new DamageContext(DamageSourceType.Enemy, DamageKind.Direct, damage, player.transform.position,
                    offset.sqrMagnitude > 1e-6f ? offset.normalized : Vector2.up, null));
                struck = true;
#if UNITY_EDITOR
                Debug.Log("[Boss] " + DebugCurrentSignature + " hit the player for " + damage.ToString("0.0")
                    + ": hp " + before.ToString("0.00") + " -> " + player.CurrentHealthNormalized.ToString("0.00"));
#endif
            }

            foreach (var avatar in RemotePlayers())
            {
                if (caught(avatar.transform.position))
                {
                    avatar.HurtRemote(damage, avatar.transform.position);
                    struck = true;
#if UNITY_EDITOR
                    Debug.Log("[Boss] " + DebugCurrentSignature + " hit " + avatar.DisplayNameOrSeat() + " (online) for " + damage.ToString("0.0"));
#endif
                }
            }

            return struck;
        }

        private void SlowPlayersWhere(Func<Vector2, bool> caught, string source)
        {
            var players = CoopPlayers.All;

            for (var index = 0; index < players.Count; index++)
            {
                var player = players[index];

                if (player == null || !player.IsAlive || !caught(player.transform.position))
                {
                    continue;
                }

                player.ApplyStatusEffect(StatusEffectType.Freeze);
#if UNITY_EDITOR
                if (Time.time - _lastSlowLog > 3f)
                {
                    _lastSlowLog = Time.time;
                    Debug.Log("[Boss] " + source + " slowed the player: speed x" + player.MovementSpeedMultiplier.ToString("0.00"));
                }
#endif
            }

            foreach (var avatar in RemotePlayers())
            {
                if (caught(avatar.transform.position))
                {
                    avatar.SlowRpc();
#if UNITY_EDITOR
                    Debug.Log("[Boss] " + source + " slowed " + avatar.DisplayNameOrSeat() + " (online)");
#endif
                }
            }
        }

        // Online, on the host: the living players on the other PCs.
        private static System.Collections.Generic.IEnumerable<NetAvatar> RemotePlayers()
        {
            if (!NetSession.IsHost)
            {
                yield break;
            }

            foreach (var avatar in NetAvatar.All.ToArray())
            {
                if (avatar != null && !avatar.IsOwner && avatar.InRun && avatar.IsAlive)
                {
                    yield return avatar;
                }
            }
        }
    }
}
