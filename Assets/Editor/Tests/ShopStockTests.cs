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

            public bool HoldsWeapon(WeaponData weapon) => false;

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
        public void IncomePrice_IsTheOffersShareOf36_TimesSixTenthsOfTheMeanPerSeat_AndHasAFloor()
        {
            Assert.AreEqual(60f, ShopService.IncomePrice(36, 100f, 1), 1e-3f, "a normal card");
            Assert.AreEqual(100f, ShopService.IncomePrice(60, 100f, 1), 1e-3f, "keeps its ratio");
            Assert.AreEqual(60f, ShopService.IncomePrice(36, 300f, 3), 1e-3f, "three seats on one wallet");
            Assert.AreEqual(12f, ShopService.IncomePrice(36, 1f, 1), 1e-3f, "the floor");
            Assert.AreEqual(12f, ShopService.IncomePrice(36, 30f, 3), 1e-3f, "the floor counts per seat");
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
            Assert.AreEqual(60, shop.ResolveOfferCost(normal), "two waves: their mean");

            wallet.BookWaveIncome(103, 500);
            Assert.AreEqual(60, shop.ResolveOfferCost(normal), "an open shop keeps its prices");

            HeatRules.SetActiveLevel(2);
            Assert.AreEqual(66, shop.ResolveOfferCost(normal), "Heat 2: +10 %");
            HeatRules.SetActiveLevel(4);
            Assert.AreEqual(83, shop.ResolveOfferCost(normal), "Heat 4: x1.2, and its rule's x1.15 on top");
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
            wallet.AddFlat(100);
            Open(shop);
            shop.SelectIndex(5);
            shop.TryPurchaseSelectedOffer();
            Assert.AreEqual(5, shop.CurrentOffers.Count, "one other card bought");
            Assert.AreEqual(1, shop.Bought(shop.Cards, false));

            var shown = shop.CurrentOffers.Where(offer => !ShopService.IsWeaponOffer(offer)).ToArray();
            var scrap = wallet.CurrentAmount;
            Assert.AreEqual(15, shop.RerollPrice);
            Assert.IsTrue(shop.TryReroll());
            Assert.AreEqual(scrap - 15, wallet.CurrentAmount);
            Assert.AreEqual(5, shop.CurrentOffers.Count, "the bought slot stays empty");
            Assert.AreEqual(3, shop.CurrentOffers.Count(ShopService.IsWeaponOffer));
            Assert.IsEmpty(shop.CurrentOffers.Intersect(shown), "the other row brings new cards");
            Assert.AreEqual(1, shop.Bought(shop.Cards, false), "the limit stays used");
            Assert.AreEqual(22, shop.RerollPrice);
            Assert.IsFalse(shop.TryReroll(), "one per frame");

            Open(shop);
            Assert.AreEqual(15, shop.RerollPrice, "the next shop starts over");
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
            StringAssert.Contains("reroll", shop.DebugRefusal);
            Assert.AreEqual(14, wallet.CurrentAmount);
            CollectionAssert.AreEqual(offers, shop.CurrentOffers);
        }
    }
}
