using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Economy;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Shop;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // 0.4.4 G8: a co-op seat has a shop of its own - own offers, limits and rerolls - paid from the shared wallet, into
    // its own hand and loadout.
    public sealed class CoopShopTests
    {
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var made in _made)
            {
                if (made != null)
                {
                    Object.DestroyImmediate(made);
                }
            }

            _made.Clear();
        }

        private sealed class GrantRecorder : IWeaponGrantHandler
        {
            public readonly List<WeaponData> Granted = new List<WeaponData>();

            public bool TryGrantWeapon(WeaponData weapon, int tier, int purchasePrice)
            {
                Granted.Add(weapon);
                return true;
            }

            public bool HasPendingWeapon => false;

            public bool HoldsWeapon(WeaponData weapon) => Granted.Contains(weapon);

            public bool HoldsCritCapableWeapon => true;

            // Every status, so the R1.4 source rule (B6) leaves this test as it was.
            public StatusSourceFlags HeldStatusSources => (StatusSourceFlags)~0;
        }

        private T Track<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }

        private static void Set(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private CardService Hand(string name, GrantRecorder grants)
        {
            var hand = Track(new GameObject(name)).AddComponent<CardService>();
            Set(hand, "_saveManagerSource", Track(ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>()));
            hand.WeaponGrantHandler = grants;
            return hand;
        }

        private ShopService Shop(int scrap, CardService p1Hand, out ResourceWalletService wallet)
        {
            var host = Track(new GameObject("Shop"));
            wallet = host.AddComponent<ResourceWalletService>();
            wallet.AddFlat(scrap);
            var economy = host.AddComponent<EconomyService>();
            Set(economy, "_resourceWalletService", wallet);
            var shop = host.AddComponent<ShopService>();
            Set(shop, "_resourceWalletService", wallet);
            Set(shop, "_economyService", economy);
            Set(shop, "_cardService", p1Hand);
            Set(shop, "_saveManagerSource", Track(ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>()));
            return shop;
        }

        private ShopOfferData Offer(string id, int cost, WeaponData weapon = null)
        {
            var card = Track(ScriptableObject.CreateInstance<CardData>());
            var serializedCard = new SerializedObject(card);
            serializedCard.FindProperty("_cardId").stringValue = id;
            serializedCard.FindProperty("_displayName").stringValue = id;
            serializedCard.FindProperty("_grantedWeapon").objectReferenceValue = weapon;
            serializedCard.ApplyModifiedPropertiesWithoutUndo();

            var offer = Track(ScriptableObject.CreateInstance<ShopOfferData>());
            var serialized = new SerializedObject(offer);
            serialized.FindProperty("_offerId").stringValue = "offer_" + id;
            serialized.FindProperty("_cardData").objectReferenceValue = card;
            serialized.FindProperty("_cost").intValue = cost;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return offer;
        }

        [Test]
        public void P2sPurchase_LandsInP2sHandAndLoadout_AndDebitsTheSharedWallet()
        {
            var p1Grants = new GrantRecorder();
            var p2Grants = new GrantRecorder();
            var p1 = Hand("P1Hand", p1Grants);
            var p2 = Hand("P2Hand", p2Grants);
            var shop = Shop(100, p1, out var wallet);
            var weapon = Track(ScriptableObject.CreateInstance<WeaponData>());
            var card = Offer("card_test_shop", 10);
            var weaponCard = Offer("card_test_weapon", 20, weapon);
            var p1Card = Offer("card_test_p1", 10);
            shop.DebugOpen(p1Card);
            var seat = shop.DebugAddSeat(p2, card, weaponCard);
            var cardCost = shop.ResolveOfferCost(card);
            var weaponCost = shop.ResolveOfferCost(weaponCard);

            Assert.IsTrue(shop.DebugBuy(seat, card), "P2 bought the card");
            Assert.AreEqual(1, p2.CountSelected("card_test_shop"), "in P2's hand");
            Assert.AreEqual(0, p1.CountSelected("card_test_shop"), "not in P1's");
            Assert.AreEqual(100 - cardCost, wallet.CurrentAmount, "paid from the shared wallet");

            Assert.IsTrue(shop.DebugBuy(seat, weaponCard), "P2 bought the weapon card");
            CollectionAssert.AreEqual(new[] { weapon }, p2Grants.Granted, "the weapon went to P2's loadout");
            Assert.IsEmpty(p1Grants.Granted, "not to P1's");
            Assert.AreEqual(100 - cardCost - weaponCost, wallet.CurrentAmount);
            Assert.IsTrue(seat.Left, "a seat with nothing left is done");
            Assert.IsTrue(shop.IsOpen, "but P1 still shops");
            CollectionAssert.AreEqual(new[] { p1Card }, shop.CurrentOffers, "and lost nothing");

            shop.DebugLeave(shop.Seats[0]);
            Assert.IsFalse(shop.IsOpen, "the shop closes when every seat is done");
        }

        [Test]
        public void SeatThatCannotPay_IsRefused_AndNothingChanges()
        {
            var p2 = Hand("P2Hand", new GrantRecorder());
            var shop = Shop(5, Hand("P1Hand", new GrantRecorder()), out var wallet);
            var offer = Offer("card_test_dear", 40);
            shop.DebugOpen();
            var seat = shop.DebugAddSeat(p2, offer);

            Assert.Greater(shop.ResolveOfferCost(offer), 5);
            Assert.IsFalse(shop.DebugBuy(seat, offer));
            Assert.AreEqual(5, wallet.CurrentAmount);
            Assert.AreEqual(0, p2.CountSelected("card_test_dear"));
            Assert.AreEqual(1, seat.Offers.Count, "the offer stays");
        }

        [Test]
        public void TwoSeatsOfferedTheSameCard_BothGetIt_AndPayOnceEach()
        {
            var p2 = Hand("P2Hand", new GrantRecorder());
            var p3 = Hand("P3Hand", new GrantRecorder());
            var shop = Shop(200, Hand("P1Hand", new GrantRecorder()), out var wallet);
            var same = Offer("card_test_same", 10);
            var other = Offer("card_test_other", 10);
            shop.DebugOpen();
            var seatP2 = shop.DebugAddSeat(p2, same, other);
            var seatP3 = shop.DebugAddSeat(p3, other, same);

            Assert.IsTrue(shop.DebugBuy(seatP2, same));
            CollectionAssert.AreEqual(new[] { other, same }, seatP3.Offers, "P3's column keeps it");
            Assert.IsTrue(shop.DebugBuy(seatP3, same));
            Assert.AreEqual(1, p2.CountSelected("card_test_same"));
            Assert.AreEqual(1, p3.CountSelected("card_test_same"));
            Assert.AreEqual(200 - 2 * shop.ResolveOfferCost(same), wallet.CurrentAmount);
        }

        // PLAYTEST_2026-12-22 C2 (S1, E4, E15): three weapon and three other offers, one of each per seat, Market Insider
        // one more of either kind, and the price by wave.
        private ShopOfferData[] Offers(string prefix, int count, bool weapons)
        {
            var offers = new ShopOfferData[count];

            for (var index = 0; index < count; index++)
            {
                offers[index] = Offer(prefix + index, 10, weapons ? Track(ScriptableObject.CreateInstance<WeaponData>()) : null);
            }

            return offers;
        }

        [Test]
        public void Draw_GivesThreeWeaponOffersOnTop_AndThreeOthersBelow()
        {
            var shop = Shop(500, Hand("P1Hand", new GrantRecorder()), out _);
            Set(shop, "_saveManagerSource", Track(ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>()));
            var all = new List<ShopOfferData>(Offers("card_test_w", 5, true));
            all.AddRange(Offers("card_test_o", 5, false));
            var table = Track(ScriptableObject.CreateInstance<ShopOfferTableData>());
            var serializedTable = new SerializedObject(table);
            var list = serializedTable.FindProperty("_offers");
            list.arraySize = all.Count;

            for (var index = 0; index < all.Count; index++)
            {
                list.GetArrayElementAtIndex(index).objectReferenceValue = all[index];
            }

            serializedTable.ApplyModifiedPropertiesWithoutUndo();
            var shopData = Track(ScriptableObject.CreateInstance<ShopData>());
            Set(shopData, "_offerTableData", table);
            Set(shop, "_fallbackShopData", shopData);

            Assert.IsTrue(shop.TryOpenForIntermission(null, 3));
            Assert.AreEqual(6, shop.CurrentOffers.Count);
            Assert.AreEqual(3, shop.PriceWave);

            for (var index = 0; index < 6; index++)
            {
                Assert.AreEqual(index < 3, ShopService.IsWeaponOffer(shop.CurrentOffers[index]), "weapons first, offer " + index);
            }

            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, shop.OfferSlots());
        }

        [Test]
        public void EachSeat_BuysOneWeaponAndOneOther_ASecondOfAKindIsRefused()
        {
            var p2 = Hand("P2Hand", new GrantRecorder());
            var p3 = Hand("P3Hand", new GrantRecorder());
            var shop = Shop(500, Hand("P1Hand", new GrantRecorder()), out var wallet);
            var weapons = Offers("card_test_w", 3, true);
            var others = Offers("card_test_o", 3, false);
            shop.DebugOpen();
            var seatP2 = shop.DebugAddSeat(p2, weapons[0], weapons[1], others[0], others[1]);
            var seatP3 = shop.DebugAddSeat(p3, weapons[1], weapons[2], others[1], others[2]);

            Assert.IsTrue(shop.DebugBuy(seatP2, weapons[0]), "P2's weapon");
            Assert.IsFalse(shop.CanPurchaseOffer(seatP2, weapons[1]), "a second weapon is not buyable for P2");
            Assert.IsTrue(shop.CanPurchaseOffer(seatP3, weapons[1]), "but is for P3");

            var scrap = wallet.CurrentAmount;
            Assert.IsFalse(shop.DebugBuy(seatP2, weapons[1]), "P2's second weapon is refused");
            StringAssert.Contains("weapon", seatP2.Refusal);
            Assert.IsNull(seatP3.Refusal, "said in P2's column only");
            Assert.AreEqual(scrap, wallet.CurrentAmount, "and costs nothing");
            CollectionAssert.Contains(seatP2.Offers, weapons[1], "and stays on offer");

            Assert.IsTrue(shop.DebugBuy(seatP2, others[0]), "P2's other card");
            Assert.IsFalse(shop.DebugBuy(seatP2, others[1]), "P2's second other card is refused");
            StringAssert.Contains("other card", seatP2.Refusal);
            Assert.IsTrue(shop.DebugBuy(seatP3, weapons[1]), "P3 still buys its weapon");
            Assert.AreEqual(1, shop.Bought(p2, true));
            Assert.AreEqual(1, shop.Bought(p2, false));
            Assert.AreEqual(1, shop.Bought(p3, true));
        }

        [Test]
        public void MarketInsider_GivesOneExtraPurchase_OfEitherKind()
        {
            Assert.IsTrue(ShopService.MayBuy(0, 0, true, 0));
            Assert.IsFalse(ShopService.MayBuy(1, 0, true, 0), "a second weapon without the card");
            Assert.IsTrue(ShopService.MayBuy(1, 0, false, 0), "the other card is still free");
            Assert.IsTrue(ShopService.MayBuy(1, 0, true, 1), "the extra on a weapon");
            Assert.IsTrue(ShopService.MayBuy(2, 0, false, 1), "the other card is still free after it");
            Assert.IsFalse(ShopService.MayBuy(2, 1, true, 1), "a third weapon");
            Assert.IsFalse(ShopService.MayBuy(2, 1, false, 1), "the extra is spent");
            Assert.IsTrue(ShopService.MayBuy(1, 1, false, 1), "the extra on an other card");
            Assert.IsTrue(ShopService.MayBuy(2, 1, true, 2), "two copies, two extras");

            var p2 = Hand("P2Hand", new GrantRecorder());
            var insider = AssetDatabase.LoadAssetAtPath<CardData>("Assets/ScriptableObjects/Gameplay/Cards/Card_MarketInsider.asset");
            Assert.IsTrue(p2.TryApplyCard(insider, 0), "P2 holds Market Insider");
            var shop = Shop(500, Hand("P1Hand", new GrantRecorder()), out _);
            var weapons = Offers("card_test_w", 3, true);
            var others = Offers("card_test_o", 2, false);
            shop.DebugOpen();
            var seat = shop.DebugAddSeat(p2, weapons[0], weapons[1], weapons[2], others[0], others[1]);

            Assert.IsTrue(shop.DebugBuy(seat, weapons[0]));
            Assert.IsTrue(shop.DebugBuy(seat, weapons[1]), "the extra purchase: a second weapon");
            Assert.IsFalse(shop.DebugBuy(seat, weapons[2]), "no third weapon");
            Assert.IsTrue(shop.DebugBuy(seat, others[0]), "its other card");
            Assert.IsFalse(shop.DebugBuy(seat, others[1]), "and no more");
        }

        [Test]
        public void Price_RisesFifteenPercentPerWave_TimesStageAndCoopShare()
        {
            Assert.AreEqual(40, ShopService.OfferPrice(40, 1f, 1, 1f));
            Assert.AreEqual(52, ShopService.OfferPrice(40, 1f, 3, 1f), "wave 3: x1.3");
            Assert.AreEqual(110, ShopService.OfferPrice(40, 1.45f, 7, 1f), "Stage 5 after its boss: x1.45 x1.9");
            Assert.AreEqual(78, ShopService.OfferPrice(40, 1f, 3, 1.5f), "three players on Stage 1: the co-op Scrap share x1.5");
            Assert.AreEqual(40, ShopService.OfferPrice(40, 1f, 0, 1f), "no wave below 1");

            // Owner 2026-12-25: each seat buys like a solo player - share x enemies / seats.
            Assert.AreEqual(1f, ShopService.CoopPriceShareFor(1, 3), 1e-4f, "solo");
            Assert.AreEqual(1.5f * 2.3f / 3f, ShopService.CoopPriceShareFor(3, 1), 1e-4f, "three players, Stage 1");
            Assert.AreEqual(0.8f * 1.7f / 2f, ShopService.CoopPriceShareFor(2, 5), 1e-4f, "two players, Stage 5");
        }

        // PLAYTEST_2026-12-22 C1 (S1): six slots in two rows - weapons on top, the rest below - and a pad cursor over both.
        [Test]
        public void Offers_FillWeaponRowOnTop_OthersBelow_AndSpillWhenARowIsFull()
        {
            CollectionAssert.AreEqual(new[] { 3, 0, 4, 1, 5, 2 }, ShopService.SlotsFor(new[] { false, true, false, true, false, true }));
            CollectionAssert.AreEqual(new[] { 3, 4, 5, 0 }, ShopService.SlotsFor(new[] { false, false, false, false }), "a fourth other offer takes a free top slot");
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, ShopService.SlotsFor(new[] { true, true, false, false }, ShopService.CoopRowLength), "a co-op column: two over two");
            Assert.AreEqual(2, ShopService.Step(new[] { 0, 1, 2, 3 }, 0, Vector2.down, ShopService.CoopRowLength));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, ShopService.SlotsFor(new[] { true, true, true, true }));
        }

        [Test]
        public void PadStep_WalksBothRowsInReadingOrder_AndJumpsToTheNearestCardOfTheOtherRow()
        {
            // Offers 0-2 on top (slots 0-2), offers 3-4 below (slots 3-4); the bottom row is drawn centred under the top.
            var slots = new[] { 0, 1, 2, 3, 4 };

            Assert.AreEqual(3, ShopService.Step(slots, 2, Vector2.right), "right from the top row's end goes on to the bottom row");
            Assert.AreEqual(0, ShopService.Step(slots, 4, Vector2.right), "and from the last card wraps to the first");
            Assert.AreEqual(4, ShopService.Step(slots, 0, Vector2.left));
            Assert.AreEqual(3, ShopService.Step(slots, 0, Vector2.down), "left top card -> left bottom card");
            Assert.AreEqual(4, ShopService.Step(slots, 2, Vector2.down), "right top card -> right bottom card");
            Assert.AreEqual(3, ShopService.Step(slots, 1, Vector2.down), "the middle is a tie, the left card wins");
            Assert.AreEqual(1, ShopService.Step(slots, 4, Vector2.up), "right bottom card sits between top middle and right: the left one");
            Assert.AreEqual(1, ShopService.Step(new[] { 0, 1, 2 }, 1, Vector2.up), "an empty other row leaves the cursor");
            Assert.AreEqual(1, ShopService.Step(new[] { 3, 0 }, 0, Vector2.up), "slot order, not offer order");
            Assert.AreEqual(0, ShopService.Step(new[] { 3, 0 }, 1, Vector2.right));
        }

        [Test]
        public void Columns_FitThreeSeats_At1080p_720p_AndUltrawide()
        {
            Assert.LessOrEqual(CoopShopColumns.FooterTop + 164f, CoopShopColumns.ColumnHeight, "cards, numbers, reroll and keys fit the height");

            // 1080 units high at every size: 16:9 (1920 x 1080, 1280 x 720), 21:9, 16:10, 4:3.
            foreach (var width in new[] { 1920f, 2560f, 1728f, 1440f })
            {
                var column = CoopShopColumns.ColumnWidth(width, 3);
                Assert.LessOrEqual(3f * column + 2f * CoopShopColumns.ColumnGap + 2f * CoopShopColumns.Side, width + 0.01f);
                Assert.LessOrEqual(2f * 360f * CoopShopColumns.CardScale(column) + CoopShopColumns.CardGap, column);
            }

            Assert.GreaterOrEqual(CoopShopColumns.CardScale(CoopShopColumns.ColumnWidth(1920f, 3)), ShopPresenter.CardScale, "no smaller than the solo shop's cards");
        }

        // Found in C2 (PLAYTEST_2026-12-22): a guest hand has no save manager of its own, so it read every unlock as
        // locked and never got a gated card (Mine Layer, Glaive, Shredder ...) in shop or reward. It reads P1's now.
        [Test]
        public void GuestHand_ReadsUnlocksThroughP1sSave()
        {
            var p1 = Hand("P1", new GrantRecorder());
            var save = Track(ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>());
            save.Meta = new Heartforge.SaveSystem.MetaProgressionSaveData();
            Assert.IsTrue(save.Meta.TryPurchase("unlock_test", 0));
            Set(p1, "_saveManagerSource", save);

            var guest = Track(new GameObject("P2")).AddComponent<CardService>();
            guest.WeaponGrantHandler = new GrantRecorder();

            try
            {
                guest.ConfigureGuest(p1, string.Empty);
                Assert.IsTrue(guest.CanOfferCard(Gated("unlock_test")), "P1 owns the unlock");
                Assert.IsFalse(guest.CanOfferCard(Gated("unlock_missing")), "P1 does not own this one");
            }
            finally
            {
                // The guest list is static, and OnDestroy does not run in Edit Mode.
                typeof(CardService).GetMethod("ResetHands", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
            }
        }

        private CardData Gated(string unlockId)
        {
            var card = Track(ScriptableObject.CreateInstance<CardData>());
            var serialized = new SerializedObject(card);
            serialized.FindProperty("_cardId").stringValue = "card_" + unlockId;
            serialized.FindProperty("_requiredUnlockId").stringValue = unlockId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return card;
        }
    }
}
