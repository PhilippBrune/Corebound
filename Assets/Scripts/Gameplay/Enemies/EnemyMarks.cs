using System;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop;
using Heartforge.Gameplay.Coop.Online;
using UnityEngine;

namespace Heartforge.Gameplay.Enemies
{
    // ENEMY_REWORK_2026-11-24: the marked lines, shell circles, charge lanes, tethers and shield rings
    // of normal enemies. They hang under one scene object so NetBossMarks can draw them on the friends'
    // PCs the way it draws the boss's, and their names start with "BossMark" for the same reason.
    public static class EnemyMarks
    {
        public const string RootName = "EnemyMarks";

        private static Transform _root;

#if UNITY_EDITOR
        // For the autopilot's ENEMIES line (E7 before/after).
        public static int DebugLineHits;
        public static int DebugShellHits;
        public static int DebugCoreShellHits;
        public static int DebugBruiserStuns;
        public static int DebugShieldsGiven;
        public static int DebugShieldAbsorbs;
        public static int DebugLunges;
        public static int DebugSabotages;
        public static int DebugSplits;
        public static int DebugPushes;
        public static int DebugFrostLocks;

        // Ninth round (2026-12-05): what the obstacle probe in front of a walking enemy hit, per physics
        // step - its own body, a static obstacle it steered round, or a Junk Rain crate.
        public static int DebugProbeSelf;
        public static int DebugProbeSteers;
        public static int DebugProbeCrates;
        public static int DebugStuckBursts;
        public static int DebugStuckNudges;

        // Playtest 2026-12-09 B4: respawns at the next lane waypoint or gate (wall = found inside a wall
        // or landmark before any nudge), and the longest a body stayed stuck, in seconds.
        public static int DebugStuckRespawns;
        public static int DebugStuckWallRespawns;
        public static float DebugStuckMaxSeconds;
        public static int DebugOffFloorRescues;

        // 2026-12-06 (Stage 3 layout 1 stuck enemies): where each stuck burst began (x, y, Time.time) and
        // how many began on a lane rather than in a fight, for the autopilot's STUCK lines and shot.
        public static readonly System.Collections.Generic.List<Vector3> DebugStuckSpots = new System.Collections.Generic.List<Vector3>();
        public static int DebugStuckOnLane;
        public static string DebugLastStuck = string.Empty;

        public static string DebugDescribe()
        {
            return "lineHits=" + DebugLineHits + " shellHits=" + DebugShellHits + " coreShells=" + DebugCoreShellHits
                + " stuns=" + DebugBruiserStuns + " lunges=" + DebugLunges + " shields=" + DebugShieldsGiven
                + " absorbed=" + DebugShieldAbsorbs + " sabotages=" + DebugSabotages + " splits=" + DebugSplits + " pushes=" + DebugPushes + " frostLocks=" + DebugFrostLocks
                + " probeSelf=" + DebugProbeSelf + " probeSteers=" + DebugProbeSteers + " crateSteers=" + DebugProbeCrates
                + " stuckBursts=" + DebugStuckBursts + " stuckOnLane=" + DebugStuckOnLane + " stuckNudges=" + DebugStuckNudges
                + " stuckRespawns=" + DebugStuckRespawns + " stuckWallRespawns=" + DebugStuckWallRespawns + " stuckMax=" + DebugStuckMaxSeconds.ToString("0.0")
                + " offFloorRescues=" + DebugOffFloorRescues;
        }

        public static void DebugReset()
        {
            DebugLineHits = DebugShellHits = DebugCoreShellHits = DebugBruiserStuns = DebugShieldsGiven = 0;
            DebugShieldAbsorbs = DebugLunges = DebugSabotages = DebugSplits = DebugPushes = DebugFrostLocks = 0;
            DebugProbeSelf = DebugProbeSteers = DebugProbeCrates = DebugStuckBursts = DebugStuckNudges = DebugStuckOnLane = 0;
            DebugStuckRespawns = DebugStuckWallRespawns = DebugOffFloorRescues = 0;
            DebugStuckMaxSeconds = 0f;
            DebugStuckSpots.Clear();
        }
#endif

        // A scene change takes the old one with it; the next mark makes a new one.
        public static Transform Root
        {
            get
            {
                if (_root == null)
                {
                    _root = new GameObject(RootName).transform;
                }

                return _root;
            }
        }

        // Null while no enemy has drawn anything, so NetBossMarks does not create the object.
        public static Transform ExistingRoot => _root;

        // Where every living player stands: this PC's and, on the host, the friends' avatars.
        public static void LivingPlayers(System.Collections.Generic.List<Vector2> result)
        {
            result.Clear();

            foreach (var player in CoopPlayers.All)
            {
                if (player != null && player.IsAlive)
                {
                    result.Add(player.transform.position);
                }
            }

            if (!NetSession.IsHost)
            {
                return;
            }

            foreach (var avatar in NetAvatar.All)
            {
                if (avatar != null && !avatar.IsOwner && avatar.InRun && avatar.IsAlive)
                {
                    result.Add(avatar.transform.position);
                }
            }
        }

        // Every player standing where caught says is hit once for damage: this PC's players and, on
        // the host, the friends' avatars. Same rule as the boss's marked fields.
        public static bool HitPlayersWhere(GameObject source, Func<Vector2, bool> caught, float damage, StatusEffectType? status, string what = null)
        {
            var struck = false;
            var players = CoopPlayers.All;
            var from = source != null ? (Vector2)source.transform.position : Vector2.zero;

            // By index: a hit can end a player, and the list must not change under a foreach.
            for (var index = players.Count - 1; index >= 0; index--)
            {
                var player = index < players.Count ? players[index] : null;

                if (player == null || !player.IsAlive || !caught(player.transform.position))
                {
                    continue;
                }

                var offset = (Vector2)player.transform.position - from;
                player.ReceiveHit(source, new DamageContext(DamageSourceType.Enemy, DamageKind.Direct, damage, player.transform.position,
                    offset.sqrMagnitude > 1e-6f ? offset.normalized : Vector2.up, status));
                struck = true;
            }

            if (NetSession.IsHost)
            {
                foreach (var avatar in NetAvatar.All.ToArray())
                {
                    if (avatar != null && !avatar.IsOwner && avatar.InRun && avatar.IsAlive && caught(avatar.transform.position))
                    {
                        avatar.HurtRemote(damage, avatar.transform.position);
                        struck = true;
#if UNITY_EDITOR
                        Debug.Log("[Net] " + (what ?? "an enemy mark") + " hit " + avatar.DisplayNameOrSeat() + " (online) for " + damage.ToString("0.0"));
#endif
                    }
                }
            }

            return struck;
        }

        // Every player standing where caught gets the Freeze: this PC's players and, on the host, the
        // friends' avatars through SlowRpc. Moved here from BossSignatureRunner for the arena events.
        // Returns how many were slowed.
        public static int SlowPlayersWhere(Func<Vector2, bool> caught, string what = null)
        {
            var slowed = 0;
            var players = CoopPlayers.All;

            for (var index = 0; index < players.Count; index++)
            {
                var player = players[index];

                if (player != null && player.IsAlive && caught(player.transform.position))
                {
                    player.ApplyStatusEffect(StatusEffectType.Freeze);
                    slowed++;
                }
            }

            if (NetSession.IsHost)
            {
                foreach (var avatar in NetAvatar.All.ToArray())
                {
                    if (avatar != null && !avatar.IsOwner && avatar.InRun && avatar.IsAlive && caught(avatar.transform.position))
                    {
                        avatar.SlowRpc();
                        slowed++;
#if UNITY_EDITOR
                        Debug.Log("[Net] " + (what ?? "an enemy mark") + " slowed " + avatar.DisplayNameOrSeat() + " (online)");
#endif
                    }
                }
            }

            return slowed;
        }

        // The nearest living player: this PC's (local, may be null) or, on the host, a friend's avatar.
        public static Transform NearestPlayer(Vector2 from, Transform local)
        {
            var best = local;
            var bestDistance = local != null ? ((Vector2)local.position - from).sqrMagnitude : float.MaxValue;

            if (NetSession.IsHost)
            {
                foreach (var avatar in NetAvatar.All)
                {
                    if (avatar != null && !avatar.IsOwner && avatar.InRun && avatar.IsAlive
                        && ((Vector2)avatar.transform.position - from).sqrMagnitude < bestDistance)
                    {
                        best = avatar.transform;
                        bestDistance = ((Vector2)avatar.transform.position - from).sqrMagnitude;
                    }
                }
            }

            return best;
        }

        // Inside the rectangle that starts at from and runs length along direction, halfWidth to each side.
        public static bool InLane(Vector2 point, Vector2 from, Vector2 direction, float length, float halfWidth)
        {
            var offset = point - from;
            var along = Vector2.Dot(offset, direction);
            return along >= 0f && along <= length && Mathf.Abs(Vector2.Dot(offset, new Vector2(-direction.y, direction.x))) <= halfWidth;
        }
    }
}
