using Unity.Netcode;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // The host's Salvage Cache as the clients see it (0.4.3 R4), one NetworkVariable on the host's avatar: a
    // player who joins mid-wave gets it too, and a claim cannot overtake the spawn or the wave's end. The host
    // decides the claim from where each avatar stands (ArenaObjectiveRuntime); a client never asks for it.
    // Only 4-byte fields: Netcode compares this struct by its bytes, so it must have no padding.
    public struct NetCache : INetworkSerializeByMemcpy
    {
        public enum Phase { None, Live, Claimed, Lost }

        public enum Step { Nothing, Show, Sync, Claimed, Lost, Dismiss }

        public Phase State;
        public Vector2 At;
        public int SecondsLeft;
        public float Lifetime;
        public int Seat;
        public int Scrap;

        // Whole seconds, so it goes out once a second and not every frame.
        public static NetCache Live(Vector2 at, float secondsLeft, float lifetime) => new NetCache
        {
            State = Phase.Live, At = at, SecondsLeft = Mathf.Max(1, Mathf.CeilToInt(secondsLeft)), Lifetime = lifetime,
        };

        public static NetCache ClaimedBy(int seat, int scrap) => new NetCache { State = Phase.Claimed, Seat = seat, Scrap = scrap };

        public static NetCache Lost => new NetCache { State = Phase.Lost };

        // What a client does with the host's cache. An end counts only while it shows here: Claimed and Lost stand
        // until the next wave, and a player who rejoins after the claim must not be paid (again).
        public Step For(bool shown)
        {
            switch (State)
            {
                case Phase.Live:
                    return shown ? Step.Sync : Step.Show;
                case Phase.Claimed:
                    return shown ? Step.Claimed : Step.Nothing;
                case Phase.Lost:
                    return shown ? Step.Lost : Step.Nothing;
                default:
                    return shown ? Step.Dismiss : Step.Nothing;
            }
        }
    }
}
