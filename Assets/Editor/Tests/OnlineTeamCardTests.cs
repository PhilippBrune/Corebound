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

        // Slice 17 P8b: the 0.3.0 cards the host reads for a friend travel with the team cards; the ones
        // that act on the holder's own Scrap or shop do not.
        [Test]
        public void Targets_CarryTheHostReadReleaseCards_AndNotTheHoldersOwn()
        {
            foreach (var shared in new[] { CardEffectTarget.FrozenCritDamageBonus, CardEffectTarget.ThermalShockBonus, CardEffectTarget.PlagueConductor,
                         CardEffectTarget.HaemorrhageTickRate, CardEffectTarget.CascadeRadius, CardEffectTarget.EliteScrapCache })
            {
                Assert.Contains(shared, NetTeamHands.Targets);
            }

            foreach (var own in new[] { CardEffectTarget.WarChestPerHundred, CardEffectTarget.TowerSpendRefund, CardEffectTarget.ShopExtraOffers })
            {
                CollectionAssert.DoesNotContain(NetTeamHands.Targets, own);
            }

            // 0.4.2 D1: and the nine status-relic targets.
            Assert.AreEqual(15, System.Array.FindAll(NetTeamHands.Targets, target => !target.ToString().StartsWith("Team")).Length);
        }

        [Test]
        public void FriendsStatusCards_SumOrMax_AndTheirUniqueCardsCountForTheRun()
        {
            NetTeamHands.Clear();

            try
            {
                var first = Totals(CardEffectTarget.ThermalShockBonus, 0.6f);
                first[System.Array.IndexOf(NetTeamHands.Targets, CardEffectTarget.CascadeRadius)] = 2.5f;
                NetTeamHands.Store(5, first, "card_reclaimer_rig,card_plague_conductor");
                var second = Totals(CardEffectTarget.ThermalShockBonus, 0.6f);
                second[System.Array.IndexOf(NetTeamHands.Targets, CardEffectTarget.CascadeRadius)] = 1f;
                NetTeamHands.Store(6, second);

                Assert.AreEqual(1.2f, NetTeamHands.RemoteSum(CardEffectTarget.ThermalShockBonus), 1e-5f);
                Assert.AreEqual(2.5f, NetTeamHands.RemoteMax(CardEffectTarget.CascadeRadius), 1e-5f);
                Assert.AreEqual(0f, NetTeamHands.RemoteMax(CardEffectTarget.WarChestPerHundred), 1e-5f, "not synced");
                Assert.IsTrue(CardService.AnyHandHolds("card_reclaimer_rig"), "no hand here in Edit Mode: only the friend's");
                Assert.IsFalse(CardService.AnyHandHolds("card_pressure_manifold"));
                Assert.IsFalse(CardService.AnyHandHolds("card_reclaimer"), "whole ids only");

                var broken = Totals(CardEffectTarget.ThermalShockBonus, float.PositiveInfinity);
                NetTeamHands.Store(7, broken, "card_pressure_manifold");
                Assert.AreEqual(1.2f, NetTeamHands.RemoteSum(CardEffectTarget.ThermalShockBonus), 1e-5f, "a non-finite value is refused");
                Assert.IsFalse(CardService.AnyHandHolds("card_pressure_manifold"), "with the whole message");

                NetTeamHands.Store(5, first, string.Empty);
                Assert.IsFalse(CardService.AnyHandHolds("card_reclaimer_rig"), "a card the friend no longer holds");
            }
            finally
            {
                NetTeamHands.Clear();
            }
        }

        // Slice 17 P8c: a host-only chain payout goes to one friend, the lowest client id among the holders.
        [Test]
        public void RemoteHolder_IsTheLowestClientHoldingTheCard()
        {
            NetTeamHands.Clear();

            try
            {
                var none = new float[NetTeamHands.Targets.Length];
                Assert.IsFalse(NetTeamHands.RemoteHolder("card_reclaimer_rig", out _));

                NetTeamHands.Store(7, none, "card_reclaimer_rig");
                NetTeamHands.Store(3, none, "card_precision_assay,card_reclaimer_rig");
                NetTeamHands.Store(2, none, "card_precision_assay");

                Assert.IsTrue(NetTeamHands.RemoteHolder("card_reclaimer_rig", out var holder));
                Assert.AreEqual(3UL, holder);
                Assert.IsTrue(NetTeamHands.RemoteHolder("card_precision_assay", out holder));
                Assert.AreEqual(2UL, holder);
                Assert.IsFalse(CardService.LocalHolds("card_reclaimer_rig"), "no hand here in Edit Mode");

                NetTeamHands.Forget(3);
                Assert.IsTrue(NetTeamHands.RemoteHolder("card_reclaimer_rig", out holder));
                Assert.AreEqual(7UL, holder, "the next holder once the first leaves");
            }
            finally
            {
                NetTeamHands.Clear();
            }
        }

        [Test]
        public void UniqueCards_ListsOnlyUniqueIds()
        {
            var unique = CardWith(CardEffectTarget.PlagueConductor);
            typeof(CardData).GetField("_cardId", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(unique, "card_a");
            typeof(CardData).GetField("_unique", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(unique, true);
            var stackable = CardWith(CardEffectTarget.ThermalShockBonus);
            typeof(CardData).GetField("_cardId", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(stackable, "card_b");
            var chain = CardWith(CardEffectTarget.PlagueConductor);
            typeof(CardData).GetField("_cardId", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(chain, "card_c");
            typeof(CardData).GetField("_unique", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(chain, true);

            Assert.AreEqual("card_a,card_c", NetTeamHands.UniqueCards(new[] { unique, stackable, null, chain }));
            Assert.AreEqual(string.Empty, NetTeamHands.UniqueCards(null));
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
