using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using UnityEngine;

namespace Heartforge.Gameplay.Coop
{
    // Every player in the run scene, P1 included, so enemies, bosses and the camera can ask for "the
    // nearest player" or "where the players are" instead of the one player the game used to have.
    // In a solo run it holds exactly one, and every answer is P1's as before.
    public static class CoopPlayers
    {
        private static readonly List<PlayerCombatController> Players = new List<PlayerCombatController>();

        public static IReadOnlyList<PlayerCombatController> All => Players;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAtSessionStart()
        {
            Players.Clear();
        }

        public static void Register(PlayerCombatController player)
        {
            if (player != null && !Players.Contains(player))
            {
                Players.Add(player);
            }
        }

        public static void Unregister(PlayerCombatController player)
        {
            Players.Remove(player);
        }

        // The nearest living player to `from`; `fallback` when nobody is registered (a scene without
        // players, an Edit Mode test).
        public static Transform NearestAlive(Vector2 from, Transform fallback)
        {
            Transform best = null;
            var bestDistance = float.MaxValue;

            for (var index = 0; index < Players.Count; index++)
            {
                var player = Players[index];

                if (player == null || !player.IsAlive)
                {
                    continue;
                }

                var distance = ((Vector2)player.transform.position - from).sqrMagnitude;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = player.transform;
                }
            }

            // Online, the players on the other PCs: the host's enemies go for them, and a pickup flies to
            // them on every copy.
            if (Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
            {
                foreach (var avatar in Heartforge.Gameplay.Coop.Online.NetAvatar.All)
                {
                    if (avatar == null || avatar.IsOwner || !avatar.InRun || !avatar.IsAlive)
                    {
                        continue;
                    }

                    var distance = ((Vector2)avatar.transform.position - from).sqrMagnitude;

                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = avatar.transform;
                    }
                }
            }

            return best != null ? best : fallback;
        }

        public static bool AnyAlive
        {
            get
            {
                foreach (var player in Players)
                {
                    if (player != null && player.IsAlive)
                    {
                        return true;
                    }
                }

                // Online, a friend still standing on another PC keeps the team in the run.
                if (Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
                {
                    foreach (var avatar in Heartforge.Gameplay.Coop.Online.NetAvatar.All)
                    {
                        if (avatar != null && !avatar.IsOwner && avatar.InRun && avatar.IsAlive)
                        {
                            return true;
                        }
                    }
                }

                return false;
            }
        }

        // Team cards online (0.2.8): the friends in the run, as their avatars on this PC - alive or down.
        // The team-card queries below count them as teammates.
        public static IEnumerable<Heartforge.Gameplay.Coop.Online.NetAvatar> Friends()
        {
            if (!Heartforge.Gameplay.Coop.Online.NetSession.IsRunning)
            {
                yield break;
            }

            foreach (var avatar in Heartforge.Gameplay.Coop.Online.NetAvatar.All.ToArray())
            {
                if (avatar != null && !avatar.IsOwner && avatar.InRun)
                {
                    yield return avatar;
                }
            }
        }

        public static int LivingCount
        {
            get
            {
                var count = 0;

                foreach (var player in Players)
                {
                    count += player != null && player.IsAlive ? 1 : 0;
                }

                foreach (var friend in Friends())
                {
                    count += friend.IsAlive ? 1 : 0;
                }

                return count;
            }
        }

        // Living teammates of `self` within `radius` (Linked Barrels), friends online included.
        public static int LivingTeammatesWithin(PlayerCombatController self, float radius)
        {
            var count = 0;

            foreach (var player in Players)
            {
                if (player != null && player != self && player.IsAlive
                    && ((Vector2)player.transform.position - (Vector2)self.transform.position).sqrMagnitude <= radius * radius)
                {
                    count++;
                }
            }

            foreach (var friend in Friends())
            {
                if (friend.IsAlive && ((Vector2)friend.transform.position - (Vector2)self.transform.position).sqrMagnitude <= radius * radius)
                {
                    count++;
                }
            }

            return count;
        }

        // A team card's value over the players standing (Core Bond); a friend's from NetTeamHands.
        public static float LivingTeamTotal(Heartforge.Gameplay.Cards.CardEffectTarget target)
        {
            var sum = 0f;

            foreach (var player in Players)
            {
                if (player != null && player.IsAlive && player.Cards != null)
                {
                    sum += player.Cards.Total(target);
                }
            }

            foreach (var friend in Friends())
            {
                sum += friend.IsAlive ? Heartforge.Gameplay.Coop.Online.NetTeamHands.For(friend.OwnerClientId, target) : 0f;
            }

            return sum;
        }

        // Shared Plating: the living teammate within reach of `hurt` whose plating takes the biggest share.
        public static PlayerCombatController PlatingFor(PlayerCombatController hurt, float radius, out float share)
        {
            PlayerCombatController best = null;
            share = 0f;

            foreach (var player in Players)
            {
                if (player == null || player == hurt || !player.IsAlive || player.Cards == null)
                {
                    continue;
                }

                var plating = player.Cards.Total(Heartforge.Gameplay.Cards.CardEffectTarget.TeamSharedPlating);

                if (plating > share && ((Vector2)player.transform.position - (Vector2)hurt.transform.position).sqrMagnitude <= radius * radius)
                {
                    best = player;
                    share = plating;
                }
            }

            return best;
        }

        // Online (0.2.9): a friend within reach whose Shared Plating takes the biggest share; their copy
        // takes that share of the hit (NetAvatar.TeamEffect.Hurt).
        public static Heartforge.Gameplay.Coop.Online.NetAvatar FriendPlatingFor(PlayerCombatController hurt, float radius, out float share)
        {
            return BestFriend(hurt, radius, Heartforge.Gameplay.Cards.CardEffectTarget.TeamSharedPlating, false, out share);
        }

        // Online (0.2.9): Guardian Angel from a friend; once per stage each. Every copy keeps the same list
        // (0.2.10, NetAvatar.GuardianUsedRpc): guardian -> the stage it last saved someone in.
        public static Heartforge.Gameplay.Coop.Online.NetAvatar FriendGuardianFor(PlayerCombatController hurt, float radius, out float share)
        {
            return BestFriend(hurt, radius, Heartforge.Gameplay.Cards.CardEffectTarget.TeamGuardianAngel, true, out share);
        }

        public static readonly Dictionary<ulong, int> FriendGuardiansUsed = new Dictionary<ulong, int>();

        // The host's stage, Endless rounds apart: the same number on every copy.
        public static int GuardianStageKey
        {
            get
            {
                var host = Heartforge.Gameplay.Coop.Online.NetAvatar.Host;
                return host != null ? host.RunRound * 100 + host.RunStage : 0;
            }
        }

        public static void MarkFriendGuardianUsed(ulong guardian)
        {
            FriendGuardiansUsed[guardian] = GuardianStageKey;
            Heartforge.Gameplay.Coop.Online.NetAvatar.SendGuardianUsed(guardian, GuardianStageKey);
        }

        private static bool GuardianUsedThisStage(ulong guardian) => FriendGuardiansUsed.TryGetValue(guardian, out var key) && key == GuardianStageKey;

        private static Heartforge.Gameplay.Coop.Online.NetAvatar BestFriend(PlayerCombatController hurt, float radius,
            Heartforge.Gameplay.Cards.CardEffectTarget target, bool oncePerStage, out float share)
        {
            Heartforge.Gameplay.Coop.Online.NetAvatar best = null;
            share = 0f;

            foreach (var friend in Friends())
            {
                var value = friend.IsAlive && (!oncePerStage || !GuardianUsedThisStage(friend.OwnerClientId))
                    ? Heartforge.Gameplay.Coop.Online.NetTeamHands.For(friend.OwnerClientId, target) : 0f;

                if (value > share && ((Vector2)friend.transform.position - (Vector2)hurt.transform.position).sqrMagnitude <= radius * radius)
                {
                    best = friend;
                    share = value;
                }
            }

            return best;
        }

        // The nearest living teammate of the player at `self`, a friend's avatar included (Tether, Phoenix Link).
        public static Transform NearestMate(Transform self, float radius)
        {
            Transform best = null;
            var bestDistance = radius * radius;

            foreach (var player in Players)
            {
                if (player != null && player.transform != self && player.IsAlive
                    && ((Vector2)player.transform.position - (Vector2)self.position).sqrMagnitude <= bestDistance)
                {
                    bestDistance = ((Vector2)player.transform.position - (Vector2)self.position).sqrMagnitude;
                    best = player.transform;
                }
            }

            foreach (var friend in Friends())
            {
                if (friend.transform != self && friend.IsAlive
                    && ((Vector2)friend.transform.position - (Vector2)self.position).sqrMagnitude <= bestDistance)
                {
                    bestDistance = ((Vector2)friend.transform.position - (Vector2)self.position).sqrMagnitude;
                    best = friend.transform;
                }
            }

            return best;
        }

        // Rally: the team fires faster until this time, at the start of a wave after someone fell.
        public static float RallyUntil { get; set; } = -1f;

        // Team cards (COOP_TEAM_CARDS), written by TeamCardDriver.
        public static bool LockstepActive { get; set; }

        public static bool LastLightThisWave { get; set; }

        public static float EnemySlowUntil { get; set; } = -1f;

        public static float EnemySlowFactor { get; set; } = 1f;

        // Enemies' speed under Last Light.
        public static float EnemySpeedFactor => Time.time < EnemySlowUntil ? EnemySlowFactor : 1f;

        // Guardian Angel: who has saved a teammate this stage.
        public static readonly HashSet<PlayerCombatController> GuardiansUsed = new HashSet<PlayerCombatController>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTeamCards()
        {
            RallyUntil = -1f;
            LockstepActive = false;
            LastLightThisWave = false;
            EnemySlowUntil = -1f;
            EnemySlowFactor = 1f;
            GuardiansUsed.Clear();
            FriendGuardiansUsed.Clear();
        }

        public static bool AnyDown
        {
            get
            {
                foreach (var player in Players)
                {
                    if (player != null && !player.IsAlive)
                    {
                        return true;
                    }
                }

                foreach (var friend in Friends())
                {
                    if (!friend.IsAlive)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        // Guardian Angel: a living teammate within reach whose card has not saved anyone this stage.
        public static PlayerCombatController GuardianFor(PlayerCombatController hurt, float radius, out float share)
        {
            share = 0f;

            foreach (var player in Players)
            {
                if (player == null || player == hurt || !player.IsAlive || player.Cards == null || GuardiansUsed.Contains(player)
                    || ((Vector2)player.transform.position - (Vector2)hurt.transform.position).sqrMagnitude > radius * radius)
                {
                    continue;
                }

                share = player.Cards.Total(Heartforge.Gameplay.Cards.CardEffectTarget.TeamGuardianAngel);

                if (share > 0f)
                {
                    return player;
                }
            }

            return null;
        }

        // Core Pact: every living player near the Core.
        public static bool AllWithin(Vector2 point, float radius)
        {
            var any = false;

            foreach (var player in Players)
            {
                if (player == null || !player.IsAlive)
                {
                    continue;
                }

                any = true;

                if (((Vector2)player.transform.position - point).sqrMagnitude > radius * radius)
                {
                    return false;
                }
            }

            foreach (var friend in Friends())
            {
                if (!friend.IsAlive)
                {
                    continue;
                }

                any = true;

                if (((Vector2)friend.transform.position - point).sqrMagnitude > radius * radius)
                {
                    return false;
                }
            }

            return any;
        }

        // The middle of the living players, for the camera; `fallback` in a solo run.
        public static Vector3 Centre(Vector3 fallback)
        {
            if (Players.Count < 2)
            {
                return fallback;
            }

            var sum = Vector3.zero;
            var count = 0;

            foreach (var player in Players)
            {
                if (player != null && player.IsAlive)
                {
                    sum += player.transform.position;
                    count++;
                }
            }

            return count > 0 ? new Vector3(sum.x / count, sum.y / count, fallback.z) : fallback;
        }
    }
}
