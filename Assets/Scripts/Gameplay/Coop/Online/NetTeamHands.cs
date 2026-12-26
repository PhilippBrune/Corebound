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
    // Slice 17 P8b (owner 2026-12-08, "it must not matter who holds them"): also the 0.3.0 cards the
    // host's hit receivers and elite deaths read (Shared), and the unique cards held (a Factory chain
    // card installs its chain on every copy, CardService.AnyHandHolds).
    public sealed class NetTeamHands : MonoBehaviour
    {
        private const float CheckSeconds = 0.5f;
        private const float ResendSeconds = 5f;

        // Read on the host for a friend's card. War Chest (60), Reinvestment (62) and Market Insider (63)
        // are not here on purpose: Scrap and the shop are each player's own online, so they act on the
        // holder's copy alone.
        private static readonly CardEffectTarget[] Shared =
        {
            CardEffectTarget.FrozenCritDamageBonus, CardEffectTarget.ThermalShockBonus, CardEffectTarget.PlagueConductor,
            CardEffectTarget.HaemorrhageTickRate, CardEffectTarget.CascadeRadius, CardEffectTarget.EliteScrapCache,
            // 0.4.2 D1, the status relics: they act on the host's enemies like the status cards.
            CardEffectTarget.BurnPower, CardEffectTarget.BurnBonusSeconds, CardEffectTarget.FreezePower, CardEffectTarget.FreezeBonusSeconds,
            CardEffectTarget.BleedBurstBonus, CardEffectTarget.ShockExtraTargets, CardEffectTarget.StatusTickPower,
            CardEffectTarget.StatusDurationBonus, CardEffectTarget.StatusContagionRadius,
        };

        // Every CardEffectTarget whose name starts with "Team", and Shared (declared above: the type
        // initializer reads it), in enum order. Both PCs need the same build: the layout is not sent, and
        // TeamTotalsRpc's signature changed in 0.3.0, so an older copy's message never arrives.
        public static readonly CardEffectTarget[] Targets = ResolveTargets();

        // FixedString512Bytes holds 509 bytes; card ids are ASCII.
        private const int MaxCardsLength = 500;

        private static readonly Dictionary<ulong, float[]> s_remote = new Dictionary<ulong, float[]>();
        private static readonly Dictionary<ulong, string[]> s_remoteCards = new Dictionary<ulong, string[]>();
        private float[] _sent;
        private string _sentCards;
        private float _nextCheck;
        private float _nextResend;

        public static int RemoteCount => s_remote.Count;

        private static CardEffectTarget[] ResolveTargets()
        {
            var list = new List<CardEffectTarget>();

            foreach (CardEffectTarget target in Enum.GetValues(typeof(CardEffectTarget)))
            {
                if (target.ToString().StartsWith("Team", StringComparison.Ordinal) || Array.IndexOf(Shared, target) >= 0)
                {
                    list.Add(target);
                }
            }

            return list.ToArray();
        }

        private static int IndexOf(CardEffectTarget target) => Array.IndexOf(Targets, target);

        // A friend's values and unique cards (comma-separated ids) arrived (NetAvatar.TeamTotalsRpc).
        public static void Store(ulong clientId, float[] totals, string uniqueCards = null)
        {
            // A broken number must not reach the host's hit receivers (as NetShots.FireForRemote).
            if (totals == null || totals.Length != Targets.Length || Array.Exists(totals, value => float.IsNaN(value) || float.IsInfinity(value)))
            {
                return;
            }

            var cards = string.IsNullOrEmpty(uniqueCards) ? Array.Empty<string>() : uniqueCards.Split(',');
            var changed = !s_remote.TryGetValue(clientId, out var before) || !Same(before, totals)
                || !s_remoteCards.TryGetValue(clientId, out var beforeCards) || string.Join(",", beforeCards) != string.Join(",", cards);
            s_remote[clientId] = totals;
            s_remoteCards[clientId] = cards;

            if (changed)
            {
                Debug.Log("[Net] team totals from client " + clientId + ": " + Describe(totals) + (cards.Length > 0 ? " cards=" + uniqueCards : string.Empty));
                // The host's hit receivers read the status cards from statics: a friend's new card counts from now.
                CardService.RepublishTeamStatics();
            }
        }

        public static void Forget(ulong clientId)
        {
            s_remote.Remove(clientId);
            s_remoteCards.Remove(clientId);
            CardService.RepublishTeamStatics();
        }

        public static void Clear()
        {
            s_remote.Clear();
            s_remoteCards.Clear();
            CardService.RepublishTeamStatics();
        }

        // Whether any friend holds this unique card (CardService.AnyHandHolds).
        public static bool RemoteHolds(string cardId)
        {
            foreach (var cards in s_remoteCards.Values)
            {
                if (Array.IndexOf(cards, cardId) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        // Slice 17 P8c: the friend who gets a chain's host-only Scrap - of several holders the lowest client
        // id, so every payout goes to the same one.
        public static bool RemoteHolder(string cardId, out ulong clientId)
        {
            clientId = ulong.MaxValue;

            foreach (var pair in s_remoteCards)
            {
                if (pair.Key < clientId && Array.IndexOf(pair.Value, cardId) >= 0)
                {
                    clientId = pair.Key;
                }
            }

            return clientId != ulong.MaxValue;
        }

        // The largest value any friend holds (the status cards that do not add up: Haemorrhage, Cascade).
        public static float RemoteMax(CardEffectTarget target)
        {
            var index = IndexOf(target);
            var max = 0f;

            if (index < 0)
            {
                return 0f;
            }

            foreach (var totals in s_remote.Values)
            {
                max = Mathf.Max(max, totals[index]);
            }

            return max;
        }

        // The ids of the unique cards in a hand, comma-separated, as long as they fit one message.
        public static string UniqueCards(IReadOnlyList<CardData> selected)
        {
            var text = new System.Text.StringBuilder();

            for (var index = 0; selected != null && index < selected.Count; index++)
            {
                var card = selected[index];

                if (card == null || card.Stackable || string.IsNullOrEmpty(card.CardId) || text.Length + card.CardId.Length + 1 > MaxCardsLength)
                {
                    continue;
                }

                text.Append(text.Length > 0 ? "," : string.Empty).Append(card.CardId);
            }

            return text.ToString();
        }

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

            var cards = UniqueCards(hand.SelectedCards);

            if (_sent != null && Time.unscaledTime < _nextResend && Same(_sent, totals) && cards == _sentCards)
            {
                return;
            }

            _sent = totals;
            _sentCards = cards;
            _nextResend = Time.unscaledTime + ResendSeconds;
            avatar.TeamTotalsRpc(totals, new Unity.Collections.FixedString512Bytes(cards));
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
