using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // Team cards online (0.2.8): every copy sends the team-card values of its own hand, and keeps the
    // friends' so CardService.TeamSum and the host's per-shooter cards (Covering Fire, Spotter, Crossfire,
    // Core Bond) count them. Sent when they change and every few seconds, so a friend who joins or
    // rejoins late has them within moments.
    public sealed class NetTeamHands : MonoBehaviour
    {
        private const float CheckSeconds = 0.5f;
        private const float ResendSeconds = 5f;

        // Every CardEffectTarget whose name starts with "Team", in enum order - the same on every copy.
        public static readonly CardEffectTarget[] Targets = ResolveTargets();

        private static readonly Dictionary<ulong, float[]> s_remote = new Dictionary<ulong, float[]>();
        private float[] _sent;
        private float _nextCheck;
        private float _nextResend;

        public static int RemoteCount => s_remote.Count;

        private static CardEffectTarget[] ResolveTargets()
        {
            var list = new List<CardEffectTarget>();

            foreach (CardEffectTarget target in Enum.GetValues(typeof(CardEffectTarget)))
            {
                if (target.ToString().StartsWith("Team", StringComparison.Ordinal))
                {
                    list.Add(target);
                }
            }

            return list.ToArray();
        }

        private static int IndexOf(CardEffectTarget target) => Array.IndexOf(Targets, target);

        // A friend's values arrived (NetAvatar.TeamTotalsRpc).
        public static void Store(ulong clientId, float[] totals)
        {
            if (totals == null || totals.Length != Targets.Length)
            {
                return;
            }

            var changed = !s_remote.TryGetValue(clientId, out var before) || !Same(before, totals);
            s_remote[clientId] = totals;

            if (changed)
            {
                Debug.Log("[Net] team totals from client " + clientId + ": " + Describe(totals));
            }
        }

        public static void Forget(ulong clientId) => s_remote.Remove(clientId);

        public static void Clear() => s_remote.Clear();

        // One friend's value for a team card; 0 when nothing is known.
        public static float For(ulong clientId, CardEffectTarget target)
        {
            var index = IndexOf(target);
            return index >= 0 && s_remote.TryGetValue(clientId, out var totals) ? totals[index] : 0f;
        }

        // Every friend's value added up (CardService.TeamSum).
        public static float RemoteSum(CardEffectTarget target)
        {
            var index = IndexOf(target);
            var sum = 0f;

            if (index < 0)
            {
                return 0f;
            }

            foreach (var totals in s_remote.Values)
            {
                sum += totals[index];
            }

            return sum;
        }

        private void Update()
        {
            var avatar = NetAvatar.Local;
            var hand = PlayerCombatController.Primary != null ? PlayerCombatController.Primary.Cards : null;

            if (!NetSession.IsRunning || avatar == null || !avatar.IsSpawned || hand == null || Time.unscaledTime < _nextCheck)
            {
                return;
            }

            _nextCheck = Time.unscaledTime + CheckSeconds;
            var totals = new float[Targets.Length];

            for (var index = 0; index < Targets.Length; index++)
            {
                totals[index] = hand.Total(Targets[index]);
            }

            if (_sent != null && Time.unscaledTime < _nextResend && Same(_sent, totals))
            {
                return;
            }

            _sent = totals;
            _nextResend = Time.unscaledTime + ResendSeconds;
            avatar.TeamTotalsRpc(totals);
        }

        private static bool Same(float[] a, float[] b)
        {
            for (var index = 0; index < a.Length; index++)
            {
                if (!Mathf.Approximately(a[index], b[index]))
                {
                    return false;
                }
            }

            return true;
        }

        private static string Describe(float[] totals)
        {
            var text = new System.Text.StringBuilder();

            for (var index = 0; index < totals.Length; index++)
            {
                if (totals[index] != 0f)
                {
                    text.Append(Targets[index]).Append('=').Append(totals[index].ToString("0.##")).Append(' ');
                }
            }

            return text.Length > 0 ? text.ToString() : "none";
        }
    }
}
