using System.Collections.Generic;
using Heartforge.Gameplay.Coop;
using Heartforge.Gameplay.Economy;
using Heartforge.Gameplay.Resources;
using Heartforge.Input;
using Heartforge.UI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-17 C3 (T2, D5): every co-op seat's loadout panel hears its own reader, the three panels
    // never overlap, and the one shared wallet cannot be overspent by two seats buying in the same frame.
    public sealed class CoopLoadoutPanelTests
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

        private T Make<T>(string name) where T : Component
        {
            var gameObject = new GameObject(name);
            _made.Add(gameObject);
            return gameObject.AddComponent<T>();
        }

        [Test]
        public void GuestPanel_BindsTheSeatsOwnReader_P1sNeverAGuests()
        {
            var primary = Make<HeartforgeInputReader>("P1Reader");
            var guest = Make<HeartforgeInputReader>("GuestReader");
            guest.ConfigureGuest(null, new InputDevice[0]);
            var seat = new CoopSession.Seat(1, new InputDevice[0], "vanguard") { Reader = guest };

            Assert.AreSame(guest, WeaponLoadoutPanelPresenter.ResolveReader(seat, primary.gameObject.scene));

            var p1 = WeaponLoadoutPanelPresenter.ResolveReader(null, primary.gameObject.scene);
            Assert.IsNotNull(p1);
            Assert.IsFalse(p1.IsGuest, "P1's panel bound a guest's reader");
        }

        private ResourceWalletService MakeWallet(int scrap, out EconomyService economy)
        {
            var wallet = Make<ResourceWalletService>("Wallet");
            wallet.AddFlat(scrap);
            economy = Make<EconomyService>("Economy");
            var serialized = new SerializedObject(economy);
            serialized.FindProperty("_resourceWalletService").objectReferenceValue = wallet;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return wallet;
        }

        [Test]
        public void SharedWallet_RefusesABuyItCannotPay_AndKeepsTheScrap()
        {
            var wallet = MakeWallet(40, out var economy);

            Assert.IsFalse(economy.TryPurchase(41));
            Assert.AreEqual(40, wallet.CurrentAmount);
        }

        [Test]
        public void SharedWallet_TwoSeatsBuyingInOneFrame_CannotOverspend()
        {
            var wallet = MakeWallet(100, out var economy);

            // P2's and P3's upgrades land in the same frame: the check and the debit are one call, so the second sees the first's.
            var p2 = economy.TryPurchase(70);
            var p3 = economy.TryPurchase(70);

            Assert.IsTrue(p2);
            Assert.IsFalse(p3);
            Assert.AreEqual(30, wallet.CurrentAmount);
        }

        // Canvas sizes: 1920 x 1080 and 1280 x 720 (both 1920 x 1080 units), 2560 x 1080 (match 0.5: ~2217 x 935),
        // 1440 x 1080 (4:3: ~1663 x 1247).
        private static readonly Vector2[] Canvases = { new Vector2(1920f, 1080f), new Vector2(2217f, 935.4f), new Vector2(1662.8f, 1247f) };

        [Test]
        public void ThreeSeatPanels_NeverOverlap_AndStayOnScreen()
        {
            foreach (var canvas in Canvases)
            {
                var screen = new Rect(-canvas * 0.5f, canvas);
                var rects = new Rect[3];

                for (var seat = 0; seat < 3; seat++)
                {
                    rects[seat] = WeaponMenuView.SeatRect(seat, canvas, out var scale);
                    Assert.LessOrEqual(scale, WeaponMenuView.CoopScale);
                    Assert.Greater(scale, 0.4f, "seat " + seat + " on " + canvas + " is too small to read");
                    Assert.IsTrue(screen.Contains(rects[seat].min) && screen.Contains(rects[seat].max), "seat " + seat + " off " + canvas);

                    for (var other = 0; other < seat; other++)
                    {
                        Assert.IsFalse(rects[seat].Overlaps(rects[other]), "seats " + other + " and " + seat + " overlap on " + canvas);
                    }
                }
            }
        }
    }
}
