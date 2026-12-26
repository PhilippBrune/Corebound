using Heartforge.Gameplay.Coop.Online;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // 0.4.3 R4: what a client does with the host's Salvage Cache. Who claims it stays
    // ArenaObjectiveRuntime.ClaimerIndex (ArenaObjectiveClaimTests), now with the friends' avatars in the list.
    public sealed class OnlineCacheTests
    {
        [Test]
        public void LiveCache_IsShownOnce_ThenOnlySynced()
        {
            var live = NetCache.Live(new Vector2(3f, -2f), 7.2f, 9f);

            Assert.AreEqual(NetCache.Step.Show, live.For(shown: false), "also for a player who joins mid-wave");
            Assert.AreEqual(NetCache.Step.Sync, live.For(shown: true));
        }

        [Test]
        public void AnEnd_CountsOnlyWhileTheCacheShows()
        {
            var claimed = NetCache.ClaimedBy(1, 12);

            Assert.AreEqual(NetCache.Step.Claimed, claimed.For(shown: true));
            Assert.AreEqual(NetCache.Step.Nothing, claimed.For(shown: false), "handled already, or a rejoin after the claim: no second payout");
            Assert.AreEqual(NetCache.Step.Lost, NetCache.Lost.For(shown: true));
            Assert.AreEqual(NetCache.Step.Nothing, NetCache.Lost.For(shown: false));
        }

        [Test]
        public void NoCacheOnTheHost_TakesItAwaySilently()
        {
            Assert.AreEqual(NetCache.Step.Dismiss, default(NetCache).For(shown: true));
            Assert.AreEqual(NetCache.Step.Nothing, default(NetCache).For(shown: false));
        }

        [Test]
        public void LiveCache_CountsInWholeSeconds_AndNeverBelowOne()
        {
            Assert.AreEqual(8, NetCache.Live(Vector2.zero, 7.2f, 9f).SecondsLeft);
            Assert.AreEqual(NetCache.Live(Vector2.zero, 7.9f, 9f), NetCache.Live(Vector2.zero, 7.2f, 9f), "nothing to send within a second");
            Assert.AreEqual(1, NetCache.Live(Vector2.zero, 0f, 9f).SecondsLeft);
        }
    }
}
