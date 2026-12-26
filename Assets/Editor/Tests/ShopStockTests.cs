using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Economy;
using Heartforge.Gameplay.Resources;
using Heartforge.Gameplay.Shop;
using Heartforge.Gameplay.Waves;
using Heartforge.Gameplay.Weapons;
using Heartforge.SaveSystem;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // RELEASE_0_4_3 S1-S3: a new shop is always full, its prices follow the income of the last three waves and Heat,
    // and a reroll redraws what is left at a rising price.
    public sealed class ShopStockTests
    {
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            HeatRules.SetActiveLevel(0);
            _made.ForEach(Object.DestroyImmediate);
            _made.Clear();
        }

        private sealed class Holder : IWeaponGrantHandler
        {
            public bool Pending;

            public bool TryGrantWeapon(WeaponData weapon, int tier, int purchasePrice) => !Pending;

            public bool HasPendingWeapon => Pending;

            public readonly List<WeaponData> Held = new List<WeaponData>();

            public bool HoldsWeapon(WeaponData weapon) => Held.Contains(weapon);

            public bool HoldsCritCapableWeapon => true;

            public StatusSourceFlags HeldStatusSources => (StatusSourceFlags)0;
        }

        private static void Set(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private T Asset<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        // A shop with the real card pool and P1's hand. offers: the table's assets by name, all of them without any.
        private ShopService Shop(Holder holder, out ResourceWalletService wallet, params string[] offers)
        {
            var host = new GameObject("Shop");
            _made.Add(host);
            var save = Asset<TowerUpgradeSaveTests.FakeSaveManager>();
            var hand = host.AddComponent<CardService>();
            Set(hand, "_saveManagerSource", save);
            Set(hand, "_cardPoolData", AssetDatabase.LoadAssetAtPath<CardPoolData>("Assets/ScriptableObjects/Gameplay/Cards/CardPool_Default.asset"));
            Set(hand, "_cardOfferData", AssetDatabase.LoadAssetAtPath<CardOfferData>("Assets/ScriptableObjects/Gameplay/Cards/CardOffer_Default.asset"));
            hand.WeaponGrantHandler = holder;
            wallet = host.AddComponent<ResourceWalletService>();
            Set(wallet, "_saveManagerSource", save);
            var economy = host.AddComponent<EconomyService>();
            Set(economy, "_resourceWalletService", wallet);
            var shop = host.AddComponent<ShopService>();
            Set(shop, "_saveManagerSource", save);
            Set(shop, "_cardService", hand);
            Set(shop, "_resourceWalletService", wallet);
            Set(shop, "_economyService", economy);

            const string folder = "Assets/ScriptableObjects/Gameplay/Shop/";
            var table = AssetDatabase.LoadAssetAtPath<ShopOfferTableData>(folder + "ShopOfferTable_Stage1.asset");

            if (offers.Length > 0)
            {
                table = Asset<ShopOfferTableData>();
                var serialized = new SerializedObject(table);
                var list = serialized.FindProperty("_offers");
                list.arraySize = offers.Length;

                for (var index = 0; index < offers.Length; index++)
                {
                    list.GetArrayElementAtIndex(index).objectReferenceValue = AssetDatabase.LoadAssetAtPath<ShopOfferData>(folder + "ShopOffer_" + offers[index] + ".asset");
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            var shopData = Asset<ShopData>();
            Set(shopData, "_offerTableData", table);
            Set(shop, "_fallbackShopData", shopData);
            return shop;
        }

        private static void Open(ShopService shop)
        {
            Assert.IsTrue(shop.TryOpenForIntermission(null, 3));
            // Edit Mode never advances the frame the shop opened in, and that frame takes no press.
            typeof(ShopService).GetField("_openedFrame", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(shop, -1);
        }

        private static void AssertSixDifferentTakeable(ShopService shop)
        {
            Assert.AreEqual(6, shop.CurrentOffers.Count);
            Assert.AreEqual(6, shop.CurrentOffers.Select(offer => offer.OfferId).Distinct().Count(), "no offer twice");
            Assert.IsTrue(shop.CurrentOffers.All(offer => shop.Cards.CanOfferCard(offer.CardData)), "nothing the hand could not take");
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4, 5 }, shop.OfferSlots());
        }

        [Test]
        public void ShortTable_IsToppedUpFromTheCardPool_AtTheRaritysPrice_WithoutAnEpicOnStage1()
        {
            var shop = Shop(new Holder(), out _, "CoolingArray", "Weapon_Rapid");
            Open(shop);

            AssertSixDifferentTakeable(shop);
            Assert.AreEqual(3, shop.CurrentOffers.Count(ShopService.IsWeaponOffer), "the pool's unlocked weapons fill the weapon row");

            foreach (var offer in shop.CurrentOffers.Where(offer => offer.FromPool))
            {
                Assert.AreEqual(ShopOfferData.PoolCost(offer.CardData.Rarity), offer.Cost);
                Assert.IsTrue(offer.CardData.IsWeaponCard || offer.CardData.Rarity < CardRarity.Epic, offer.OfferId + " breaks the stage's rarity rule");
            }
        }

        [Test]
        public void AWeaponWaitingForASlot_LeavesNoWeaponToOffer_AndOthersFillTheRow()
        {
            var shop = Shop(new Holder { Pending = true }, out _);
            Open(shop);

            AssertSixDifferentTakeable(shop);
            Assert.AreEqual(0, shop.CurrentOffers.Count(ShopService.IsWeaponOffer));
        }

        [Test]
        public void IncomePrice_IsTheOffersShareOf36_TimesOneAndAHalfTheMeanPerSeat_AndHasAFloor()
        {
            Assert.AreEqual(150f, ShopService.IncomePrice(36, 100f, 1), 1e-3f, "a normal card");
            Assert.AreEqual(250f, ShopService.IncomePrice(60, 100f, 1), 1e-3f, "keeps its ratio");
            Assert.AreEqual(150f, ShopService.IncomePrice(36, 300f, 3), 1e-3f, "three seats on one wallet");
            Assert.AreEqual(25.5f, ShopService.IncomePrice(36, 17f, 1), 1e-3f, "the first shop's income is above the floor");
            Assert.AreEqual(12f, ShopService.IncomePrice(36, 1f, 1), 1e-3f, "the floor");
            Assert.AreEqual(12f, ShopService.IncomePrice(36, 15f, 3), 1e-3f, "the floor counts per seat");
        }

        [Test]
        public void Prices_FollowTheIncomeOnRecord_ElseTheWave_AndRiseWithHeat()
        {
            var shop = Shop(new Holder(), out var wallet);
            var normal = AssetDatabase.LoadAssetAtPath<ShopOfferData>("Assets/ScriptableObjects/Gameplay/Shop/ShopOffer_CoolingArray.asset");
            Assert.AreEqual(ShopService.NormalCardCost, normal.Cost);

            Open(shop);
            Assert.AreEqual(ShopService.OfferPrice(36, 1f, 3, 1f), shop.ResolveOfferCost(normal), "no income yet: the price by wave");

            wallet.BookWaveIncome(101, 80);
            wallet.BookWaveIncome(102, 120);
            Open(shop);
            Assert.AreEqual(150, shop.ResolveOfferCost(normal), "two waves: their mean");

            wallet.BookWaveIncome(103, 500);
            Assert.AreEqual(150, shop.ResolveOfferCost(normal), "an open shop keeps its prices");

            HeatRules.SetActiveLevel(2);
            Assert.AreEqual(165, shop.ResolveOfferCost(normal), "Heat 2: +10 %");
            HeatRules.SetActiveLevel(4);
            Assert.AreEqual(207, shop.ResolveOfferCost(normal), "Heat 4: x1.2, and its rule's x1.15 on top");
            HeatRules.SetActiveLevel(10);
            Assert.AreEqual(1.5f, HeatRules.ShopPriceMultiplier, 1e-4f);
        }

        [Test]
        public void WaveIncome_KeepsTheLastThreePayingWaves_AndSurvivesAContinue_ButNotANewRun()
        {
            var shop = Shop(new Holder(), out var wallet);
            Assert.AreEqual(-1f, wallet.MeanWaveIncome);
            wallet.BookWaveIncome(101, 1000);
            wallet.BookWaveIncome(102, 10);
            wallet.BookWaveIncome(102, 20);
            wallet.BookWaveIncome(103, 60);
            wallet.BookWaveIncome(104, 90);
            Assert.AreEqual(60f, wallet.MeanWaveIncome, 1e-3f, "30, 60 and 90");

            wallet.AddFlat(40);
            Assert.AreEqual(60f, wallet.MeanWaveIncome, 1e-3f, "a refund is not income");
            typeof(ResourceWalletService).GetMethod("FlushIfDirty", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(wallet, null);
            var save = (TowerUpgradeSaveTests.FakeSaveManager)new SerializedObject(shop).FindProperty("_saveManagerSource").objectReferenceValue;
            save.Run = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(save.Run));
            wallet.LoadFromSave();
            Assert.AreEqual(60f, wallet.MeanWaveIncome, 1e-3f, "after Continue");
            wallet.BookWaveIncome(104, 30);
            Assert.AreEqual(70f, wallet.MeanWaveIncome, 1e-3f, "the replayed wave keeps its entry");

            save.Run.SetInactive();
            wallet.LoadFromSave();
            Assert.AreEqual(-1f, wallet.MeanWaveIncome, "a new run starts without");
        }

        [Test]
        public void RerollPrice_StartsAtAQuarterOfANormalCard_AndGrowsByHalf()
        {
            CollectionAssert.AreEqual(new[] { 15, 22, 34, 51 }, Enumerable.Range(0, 4).Select(rerolls => ShopService.RerollPriceFor(60, rerolls)));
            Assert.AreEqual(1, ShopService.RerollPriceFor(0, 0), "never free");
        }

        [Test]
        public void Reroll_RedrawsOnlyTheOffersLeft_IsPaid_AndIsRefusedWithoutScrap()
        {
            var shop = Shop(new Holder(), out var wallet);
            wallet.BookWaveIncome(103, 100);
            wallet.AddFlat(400);
            Open(shop);
            shop.SelectIndex(5);
            shop.TryPurchaseSelectedOffer();
            Assert.AreEqual(5, shop.CurrentOffers.Count, "one other card bought");
            Assert.AreEqual(1, shop.Bought(shop.Cards, false));

            var shown = shop.CurrentOffers.Where(offer => !ShopService.IsWeaponOffer(offer)).ToArray();
            var scrap = wallet.CurrentAmount;
            Assert.AreEqual(38, shop.RerollPrice);
            Assert.IsTrue(shop.TryReroll());
            Assert.AreEqual(scrap - 38, wallet.CurrentAmount);
            Assert.AreEqual(5, shop.CurrentOffers.Count, "the bought slot stays empty");
            Assert.AreEqual(3, shop.CurrentOffers.Count(ShopService.IsWeaponOffer));
            Assert.IsEmpty(shop.CurrentOffers.Intersect(shown), "the other row brings new cards");
            Assert.AreEqual(1, shop.Bought(shop.Cards, false), "the limit stays used");
            Assert.AreEqual(56, shop.RerollPrice);
            Assert.IsFalse(shop.TryReroll(), "one per frame");

            Open(shop);
            Assert.AreEqual(38, shop.RerollPrice, "the next shop starts over");
            Assert.AreEqual(6, shop.CurrentOffers.Count, "and is full");
        }

        [Test]
        public void Reroll_WithoutTheScrap_ChangesNothing_AndSaysSo()
        {
            var shop = Shop(new Holder(), out var wallet);
            wallet.BookWaveIncome(103, 100);
            wallet.AddFlat(14);
            Open(shop);
            var offers = shop.CurrentOffers.ToArray();

            Assert.IsFalse(shop.TryReroll());
            StringAssert.Contains("reroll", shop.Seats[0].Refusal);
            Assert.AreEqual(14, wallet.CurrentAmount);
            CollectionAssert.AreEqual(offers, shop.CurrentOffers);
        }

        // G7: six of a kind need a held weapon to come back at once; anything else just shown must not.
        [Test]
        public void Reroll_CanReturnAHeldWeapon_ButNotAnUnheldOneJustShown()
        {
            var holder = new Holder();
            var shop = Shop(holder, out _, "Weapon_Rapid");
            Open(shop);
            var seat = shop.Seats[0];
            var rapid = seat.Offers.First(ShopService.IsWeaponOffer);
            seat = shop.DebugAddSeat(shop.Cards, rapid);

            shop.DebugDraw(seat, 1, 0);
            Assert.AreNotSame(rapid, seat.Offers.Single(), "not held: another weapon while the pool has one");

            holder.Held.Add(rapid.CardData.GrantedWeapon);
            seat = shop.DebugAddSeat(shop.Cards, rapid);
            shop.DebugDraw(seat, 1, 0);
            Assert.AreSame(rapid, seat.Offers.Single(), "held: the table's only weapon comes straight back");
        }

        // G8: each seat's offers follow its own hand.
        [Test]
        public void Seats_DrawForTheirOwnHand()
        {
            var shop = Shop(new Holder(), out _);
            Open(shop);
            var before = shop.CurrentOffers.ToArray();
            var guest = new GameObject("P2").AddComponent<CardService>();
            _made.Add(guest.gameObject);
            Set(guest, "_saveManagerSource", Asset<TowerUpgradeSaveTests.FakeSaveManager>());
            Set(guest, "_cardPoolData", AssetDatabase.LoadAssetAtPath<CardPoolData>("Assets/ScriptableObjects/Gameplay/Cards/CardPool_Default.asset"));
            Set(guest, "_cardOfferData", AssetDatabase.LoadAssetAtPath<CardOfferData>("Assets/ScriptableObjects/Gameplay/Cards/CardOffer_Default.asset"));
            guest.WeaponGrantHandler = new Holder { Pending = true };

            var seat = shop.DebugAddSeat(guest);
            shop.DebugDraw(seat, 2, 2);
            Assert.AreEqual(4, seat.Offers.Count);
            Assert.AreEqual(0, seat.Offers.Count(ShopService.IsWeaponOffer), "P2 has a weapon waiting, so four other cards");
            CollectionAssert.AreEqual(before, shop.CurrentOffers, "P1's column is untouched");
        }

        // G21: a quit in the shop comes back to it; one that was closed does not open again.
        [Test]
        public void ShopLeftOpen_ComesBackTheSame_AfterContinue_AndAClosedOneDoesNot()
        {
            var shop = Shop(new Holder(), out var wallet);
            wallet.BookWaveIncome(103, 100);
            wallet.AddFlat(1000);
            Open(shop);
            Assert.IsTrue(shop.DebugBuy(shop.Seats[0], shop.CurrentOffers[0]), "a weapon bought");
            Assert.IsTrue(shop.TryReroll());
            var offers = shop.CurrentOffers.Select(offer => offer.OfferId).ToArray();
            var reroll = shop.RerollPrice;

            var save = (TowerUpgradeSaveTests.FakeSaveManager)new SerializedObject(shop).FindProperty("_saveManagerSource").objectReferenceValue;
            save.Run = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(save.Run));
            Assert.IsTrue(save.Run.HasOpenShop);
            wallet.BookWaveIncome(103, 900);

            Assert.IsTrue(shop.TryOpenForIntermission(null, 3, false, true));
            CollectionAssert.AreEqual(offers, shop.CurrentOffers.Select(offer => offer.OfferId));
            Assert.AreEqual(1, shop.Seats[0].WeaponsBought);
            Assert.AreEqual(1, shop.Rerolls);
            Assert.AreEqual(reroll, shop.RerollPrice, "at the prices it opened with");

            shop.DebugLeave(shop.Seats[0]);
            Assert.IsFalse(save.Run.HasOpenShop);
            Assert.IsFalse(shop.TryOpenForIntermission(null, 3, false, true), "closed: no second one");
            Assert.IsTrue(shop.TryOpenForIntermission(null, 3), "a run that was not resumed gets its shop");
        }

        [Test]
        public void Continue_GoesOnFromTheWaveJustBeaten_AndNeverSkipsOne()
        {
            var run = new RunSaveData();
            Assert.AreEqual(0, WaveManager.ResumeWaveIndex(null, "boss"));

            // Wave 3 (index 2) beaten: the save counts from wave 4.
            run.SetPendingReward("wave", "Card");
            run.SetIntermissionOpen(true, 1, 4);
            Assert.AreEqual(2, WaveManager.ResumeWaveIndex(run, "boss"), "its card is open");

            run.ClearPendingReward();
            run.SetIntermissionOpen(false, 1, 4);
            Assert.AreEqual(3, WaveManager.ResumeWaveIndex(run, "boss"), "in wave 4");

            // A 0.4.3 save: a shop pending, nothing recorded about it.
            run.SetShopPending("shop", "Shop");
            Assert.AreEqual(3, WaveManager.ResumeWaveIndex(run, "boss"));

            run.Shop = new RunSaveData.ShopState { Wave = 3 };
            Assert.AreEqual(2, WaveManager.ResumeWaveIndex(run, "boss"), "in the shop after wave 3");

            // The boss after six waves has number 7.
            run.ClearShopPending();
            run.SetIntermissionOpen(false, 1, 7);
            run.SetPendingReward("boss", "Card");
            run.SetAfterBoss(true);
            Assert.AreEqual(6, WaveManager.ResumeWaveIndex(run, "boss"));
            run.ClearPendingReward();
            Assert.AreEqual(6, WaveManager.ResumeWaveIndex(run, "boss"), "in the build phase after it");
        }

        [Test]
        public void CardChoiceLeftOpen_ComesBackTheSame_WithItsRaritiesAndRerolls()
        {
            var shop = Shop(new Holder(), out _);
            var hand = shop.Cards;
            hand.BuildRewardOffer();
            var saved = hand.DescribeOffer();
            var ids = hand.CurrentOffer.Select(card => card.CardId).ToArray();
            Assert.IsNotEmpty(ids);

            var run = new RunSaveData();
            run.SetPendingReward("wave", "Card");
            run.SetRewardOffer(1, saved);
            run = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(run));
            Assert.IsFalse(hand.RestoreOffer(run.RewardOffer(0)), "nothing saved for P1");
            hand.BuildRewardOffer();

            Assert.IsTrue(hand.RestoreOffer(run.RewardOffer(1)));
            CollectionAssert.AreEqual(ids, hand.CurrentOffer.Select(card => card.CardId));
            Assert.AreEqual(saved, hand.DescribeOffer());
            run.ClearPendingReward();
            Assert.AreEqual(string.Empty, run.RewardOffer(1));
        }
    }
}
