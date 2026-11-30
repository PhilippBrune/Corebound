using System.Reflection;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Coop;
using Heartforge.Gameplay.Coop.Online;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Team cards online (0.2.8): the friends' hands count in TeamSum, and the cards that cannot work
    // across PCs are not offered online.
    public sealed class OnlineTeamCardTests
    {
        private static float[] Totals(CardEffectTarget target, float value)
        {
            var totals = new float[NetTeamHands.Targets.Length];
            totals[System.Array.IndexOf(NetTeamHands.Targets, target)] = value;
            return totals;
        }

        [Test]
        public void FriendsHands_AddUpPerClientAndInTeamSum()
        {
            NetTeamHands.Clear();

            try
            {
                NetTeamHands.Store(5, Totals(CardEffectTarget.TeamScrapTithe, 0.1f));
                NetTeamHands.Store(6, Totals(CardEffectTarget.TeamScrapTithe, 0.2f));
                NetTeamHands.Store(7, new float[3]);

                Assert.AreEqual(0.1f, NetTeamHands.For(5, CardEffectTarget.TeamScrapTithe), 1e-5f);
                Assert.AreEqual(0f, NetTeamHands.For(7, CardEffectTarget.TeamScrapTithe), 1e-5f, "a wrong-length array is ignored");
                Assert.AreEqual(0.3f, NetTeamHands.RemoteSum(CardEffectTarget.TeamScrapTithe), 1e-5f);
                Assert.AreEqual(0.3f, CardService.TeamSum(CardEffectTarget.TeamScrapTithe), 1e-5f, "no hand here in Edit Mode: only the friends'");

                NetTeamHands.Forget(5);
                Assert.AreEqual(0.2f, NetTeamHands.RemoteSum(CardEffectTarget.TeamScrapTithe), 1e-5f);
            }
            finally
            {
                NetTeamHands.Clear();
            }
        }

        [Test]
        public void OfferedOnline_HidesOnlyTheCardsThatCannotCrossPCs()
        {
            Assert.IsTrue(TeamPlay.OfferedOnline(CardWith(CardEffectTarget.TeamSwapStep)), "online since 0.2.10");
            Assert.IsTrue(TeamPlay.OfferedOnline(CardWith(CardEffectTarget.TeamEchoFire)), "online since 0.2.10");
            Assert.IsFalse(TeamPlay.OfferedOnline(CardWith(CardEffectTarget.TeamOneHeart)));
            Assert.IsTrue(TeamPlay.OfferedOnline(CardWith(CardEffectTarget.TeamCheer)));
            Assert.IsTrue(TeamPlay.OfferedOnline(CardWith(CardEffectTarget.TeamBuddySystem)));
        }

        private static CardData CardWith(CardEffectTarget target)
        {
            var effect = ScriptableObject.CreateInstance<CardEffectData>();
            typeof(CardEffectData).GetField("_target", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(effect, target);
            var card = ScriptableObject.CreateInstance<CardData>();
            typeof(CardData).GetField("_effects", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(card, new[] { effect });
            return card;
        }
    }
}
