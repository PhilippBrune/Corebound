using System;
using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Relics;
using Heartforge.Gameplay.Waves;
using Unity.Collections;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // S3 (playtest 2026-12-09, owner 2026-12-14): online every player picks their own boss relic at the same
    // time, each on their own screen. A client asks the host for its three, naming the relics it may still get
    // (only its copy knows its hand and its unlocks); the host rolls them, so the offer in the host's log is the
    // one shown, and hears the pick back. The host's run already waits for a choosing client (its avatar holds
    // the freeze); once the host has chosen itself, a client gets TimeoutSeconds before the host takes that
    // client's first offer for it. A client that drops stops holding the freeze and is forgotten here.
    public static class NetRelics
    {
        public const float TimeoutSeconds = 30f;

        private sealed class OpenOffer
        {
            public string[] Ids;
            public float Deadline = -1f;
        }

        private static readonly Dictionary<ulong, OpenOffer> s_open = new Dictionary<ulong, OpenOffer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_open.Clear();

        public static string[] Split(string ids) => string.IsNullOrEmpty(ids) ? Array.Empty<string>() : ids.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

        // Up to three of the eligible ids, as a boss offers them.
        public static List<string> Roll(string eligibleIds, Func<int, int> randomBelow) =>
            RelicOfferRules.Roll(Split(eligibleIds), _ => true, RelicOfferRules.OfferSize, randomBelow);

        // ---- Client -------------------------------------------------------------------------------

        public static bool Request(IEnumerable<string> eligibleIds)
        {
            var avatar = NetAvatar.Local;

            if (avatar == null || !avatar.IsSpawned)
            {
                return false;
            }

            avatar.RelicOfferRequestRpc(new FixedString4096Bytes(string.Join(",", eligibleIds)));
            Debug.Log("[Net] Relic offer asked of the host");
            return true;
        }

        internal static void ReceiveOffer(string ids)
        {
            var hand = Hand();
            var taken = hand != null && hand.ReceiveHostRelicOffer(Split(ids));
            Debug.Log("[Net] Relic offer from the host: " + ids + (taken ? string.Empty : " (not waiting for one, ignored)"));
        }

        public static void SendPick(string relicId)
        {
            var avatar = NetAvatar.Local;

            if (avatar != null && avatar.IsSpawned)
            {
                avatar.RelicPickRpc(new FixedString64Bytes(relicId));
                Debug.Log("[Net] Relic pick sent to the host: " + relicId);
            }
        }

        internal static void TakeFirstAfterTimeout()
        {
            Debug.Log("[Net] Relic: the host stopped waiting, the first offer is taken");

            if (RelicChoicePresenter.IsOpen)
            {
                RelicChoicePresenter.TakeFirstOpenOffer();
            }
            else
            {
                Hand()?.TakeRelicOffer(0);
            }
        }

        // The host left while this copy waited for its offer: its own roll is saved for the rejoin.
        internal static void HostLost()
        {
            if (Hand()?.RollOwnRelicOfferIfAwaiting() == true)
            {
                Debug.Log("[Net] Relic: the host left before its offer came; this copy rolled its own and saved it");
            }
        }

        private static CardService Hand()
        {
            var waves = UnityEngine.Object.FindFirstObjectByType<WaveManager>();
            return waves != null ? waves.GetComponent<CardService>() : null;
        }

        // ---- Host ---------------------------------------------------------------------------------

        internal static void OfferTo(NetAvatar avatar, string eligibleIds)
        {
            var offer = Roll(eligibleIds, max => UnityEngine.Random.Range(0, max));
            var text = string.Join(",", offer);
            s_open.Remove(avatar.OwnerClientId);

            if (offer.Count > 0)
            {
                s_open[avatar.OwnerClientId] = new OpenOffer { Ids = offer.ToArray() };
            }

            Debug.Log("[Net] Relic offer to client " + avatar.OwnerClientId + ": " + text);
            avatar.RelicOfferRpc(new FixedString512Bytes(text));
        }

        internal static void Picked(ulong client, string relicId)
        {
            var open = s_open.TryGetValue(client, out var entry) ? entry : null;
            s_open.Remove(client);
            Debug.Log("[Net] Relic pick from client " + client + ": " + relicId
                + (open == null ? " (no open offer: timed out or rejoined)" : Array.IndexOf(open.Ids, relicId) < 0 ? " (not offered)" : string.Empty));
        }

        // The host, every frame. Unscaled time: the host's clock stands still while it waits.
        public static void Tick()
        {
            if (s_open.Count == 0)
            {
                return;
            }

            if (!NetSession.IsHost)
            {
                s_open.Clear();
                return;
            }

            // The clock starts once the host's own relic is chosen; until then it is not waiting for anyone.
            var hostDone = !RelicChoicePresenter.IsPendingOrOpen;

            foreach (var client in new List<ulong>(s_open.Keys))
            {
                var avatar = NetAvatar.All.Find(candidate => candidate != null && candidate.OwnerClientId == client);
                var open = s_open[client];

                // A pause stops the clock too.
                if (NetPause.IsOpen && open.Deadline >= 0f)
                {
                    open.Deadline += Time.unscaledDeltaTime;
                }

                if (avatar == null)
                {
                    s_open.Remove(client);
                    Debug.Log("[Net] Relic pick from client " + client + ": none (disconnected)");
                }
                else if (hostDone && open.Deadline < 0f)
                {
                    open.Deadline = Time.unscaledTime + TimeoutSeconds;
                }
                else if (hostDone && Time.unscaledTime >= open.Deadline)
                {
                    s_open.Remove(client);
                    Debug.Log("[Net] Relic pick from client " + client + ": timeout, first offer " + open.Ids[0]);
                    avatar.RelicTimeoutRpc();
                }
            }
        }
    }
}
