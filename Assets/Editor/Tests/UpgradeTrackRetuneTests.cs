using System.Text;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-22 U1 (0.4.2 B2): weapon Fire Speed is 5 ranks at -8 % (11 Alloy x rank), tower
    // Build Discount 3 ranks at -6 % (21 x rank), both the same total as before; old saves halve
    // those ranks once, rounded up; and no rank step of any track shows the same text twice.
    public sealed class UpgradeTrackRetuneTests
    {
        private const string DefinitionPath = "Assets/ScriptableObjects/MetaProgression/MetaProgressionDefinition_Default.asset";
        private const int FireSpeed = (int)UpgradableStat.FireSpeed;
        private const int BuildDiscount = (int)UpgradableStat.BuildDiscount;

        private static MetaProgressionDefinitionData Definition()
        {
            var definition = AssetDatabase.LoadAssetAtPath<MetaProgressionDefinitionData>(DefinitionPath);
            Assert.IsNotNull(definition, DefinitionPath);
            return definition;
        }

        // A pre-0.4.2 meta.json: format 3, no _upgradeTrackVersion.
        private static MetaProgressionSaveData OldSave(string ranksJson)
        {
            var save = new MetaProgressionSaveData();
            JsonUtility.FromJsonOverwrite("{\"_saveFormatVersion\":3,\"_alloyEarned\":700,\"_alloySpent\":630,\"_upgradeRanks\":[" + ranksJson + "]}", save);
            return save;
        }

        private static string Rank(string itemId, int stat, int rank)
        {
            return "{\"ItemId\":\"" + itemId + "\",\"Stat\":" + stat + ",\"Rank\":" + rank + "}";
        }

        [Test]
        public void RetunedTracks_KeepTheirTotalCostAndCeiling()
        {
            var catalog = Definition().UpgradeCatalog;
            var fire = catalog.FindTrack(UpgradeTargetKind.Weapon, UpgradableStat.FireSpeed);
            var discount = catalog.FindTrack(UpgradeTargetKind.Tower, UpgradableStat.BuildDiscount);

            Assert.AreEqual(5, fire.MaxRank);
            Assert.AreEqual(11, fire.CostForRank(1));
            Assert.AreEqual(165, fire.CostForRank(1) + fire.CostForRank(2) + fire.CostForRank(3) + fire.CostForRank(4) + fire.CostForRank(5));
            Assert.AreEqual(-0.40f, fire.TotalValueAtRank(5), 1e-4f);
            Assert.AreEqual(3, discount.MaxRank);
            Assert.AreEqual(126, discount.CostForRank(1) + discount.CostForRank(2) + discount.CostForRank(3));
            Assert.AreEqual(-0.18f, discount.TotalValueAtRank(3), 1e-4f);
            Assert.AreEqual(10, catalog.FindTrack(UpgradeTargetKind.Tower, UpgradableStat.FireSpeed).MaxRank, "tower Fire Speed keeps 10 ranks");
        }

        [Test]
        public void OldRanksZeroToTen_HalveRoundedUp_WhenTheFlagIsMissing()
        {
            var json = new StringBuilder();

            for (var old = 0; old <= 10; old++)
            {
                json.Append(Rank("weapon_old" + old, FireSpeed, old)).Append(',');
            }

            json.Append(Rank("tower_ballista", BuildDiscount, 5)).Append(',');
            json.Append(Rank("tower_ballista", FireSpeed, 7)).Append(',');
            json.Append(Rank("weapon_rapid", (int)UpgradableStat.Damage, 10));
            var save = OldSave(json.ToString());

            Assert.IsTrue(save.MigrateToCurrentFormat());

            int[] expected = { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5 };

            for (var old = 0; old <= 10; old++)
            {
                Assert.AreEqual(expected[old], save.GetUpgradeRank("weapon_old" + old, FireSpeed), "old rank " + old);
            }

            Assert.AreEqual(3, save.GetUpgradeRank("tower_ballista", BuildDiscount), "Build Discount 5 -> 3");
            Assert.AreEqual(7, save.GetUpgradeRank("tower_ballista", FireSpeed), "tower Fire Speed untouched");
            Assert.AreEqual(10, save.GetUpgradeRank("weapon_rapid", (int)UpgradableStat.Damage), "other tracks untouched");
            Assert.AreEqual(630, save.AlloySpent, "no Alloy comes back");
            Assert.AreEqual(70, save.AlloyBalance);
        }

        [Test]
        public void Migration_RunsOnce()
        {
            var save = OldSave(Rank("weapon_rapid", FireSpeed, 10));

            Assert.IsTrue(save.MigrateToCurrentFormat());
            Assert.AreEqual(5, save.GetUpgradeRank("weapon_rapid", FireSpeed));
            Assert.IsFalse(save.MigrateToCurrentFormat(), "a second load changes nothing");
            Assert.AreEqual(5, save.GetUpgradeRank("weapon_rapid", FireSpeed));

            // Written and read back, as the next session would load it.
            var reloaded = JsonUtility.FromJson<MetaProgressionSaveData>(JsonUtility.ToJson(save));
            Assert.IsFalse(reloaded.MigrateToCurrentFormat());
            Assert.AreEqual(5, reloaded.GetUpgradeRank("weapon_rapid", FireSpeed));
        }

        [Test]
        public void NewProfile_BuysUnderTheNewTracks_AndIsNeverHalved()
        {
            var save = new MetaProgressionSaveData();
            save.MigrateToCurrentFormat();
            save.SetUpgradeRank("weapon_rapid", FireSpeed, 3);

            Assert.IsFalse(save.MigrateToCurrentFormat());
            Assert.AreEqual(3, save.GetUpgradeRank("weapon_rapid", FireSpeed));
        }

        [Test]
        public void WeaponMastery_FollowsTheMigratedRanks()
        {
            var definition = Definition();
            var rapid = System.Array.Find(definition.UpgradeWeapons.Weapons, weapon => weapon != null && weapon.WeaponId == "weapon_rapid");
            Assert.IsNotNull(rapid);

            UpgradeRules.ResolveWeaponMastery(new MetaProgressionSaveData(), definition.UpgradeCatalog, rapid, out _, out var total);
            var save = OldSave(Rank("weapon_rapid", FireSpeed, 9));
            save.MigrateToCurrentFormat();
            UpgradeRules.ResolveWeaponMastery(save, definition.UpgradeCatalog, rapid, out var bought, out var totalAfter);

            Assert.AreEqual(total, totalAfter);
            Assert.AreEqual(5, bought, "old rank 9 counts as the full 5 of the Fire Speed track");
        }

        // The U1 finding: Scorcher Fire Speed "0.09s -> 0.09s". Every weapon and tower on the Upgrades
        // tab, every track, every rank step, in both languages.
        [Test]
        public void EveryRankStep_ChangesTheShownValue()
        {
            var definition = Definition();
            var catalog = definition.UpgradeCatalog;
            var wasGerman = LocalizationService.IsGerman;
            var failures = new StringBuilder();

            try
            {
                foreach (var german in new[] { false, true })
                {
                    LocalizationService.IsGerman = german;

                    foreach (var track in catalog.Tracks)
                    {
                        if (track.AppliesTo == UpgradeTargetKind.Weapon)
                        {
                            foreach (var weapon in definition.UpgradeWeapons.Weapons)
                            {
                                if (weapon != null && UpgradeRules.IsTrackApplicable(track, weapon))
                                {
                                    CheckSteps(track, weapon.WeaponId, MetaProgressionRouteTargetController.DescribeWeaponValue(weapon, track.Stat), failures);
                                }
                            }
                        }
                        else
                        {
                            foreach (var tower in definition.UpgradeTowers.Towers)
                            {
                                if (tower != null)
                                {
                                    CheckSteps(track, tower.TowerId, MetaProgressionRouteTargetController.DescribeTowerValue(tower, track.Stat), failures);
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                LocalizationService.IsGerman = wasGerman;
            }

            Assert.AreEqual(string.Empty, failures.ToString());
        }

        [Test]
        public void FireSpeed_ShowsPercentSoFar()
        {
            var track = Definition().UpgradeCatalog.FindTrack(UpgradeTargetKind.Weapon, UpgradableStat.FireSpeed);
            var wasGerman = LocalizationService.IsGerman;

            try
            {
                LocalizationService.IsGerman = false;
                Assert.AreEqual("+0%", MetaProgressionRouteTargetController.FormatTrackValue(track, 0.09f, 0));
                // The real fire-rate gain of an 8 % shorter interval per rank, not the interval cut.
                Assert.AreEqual("+9%", MetaProgressionRouteTargetController.FormatTrackValue(track, 0.09f, 1));
                Assert.AreEqual("+67%", MetaProgressionRouteTargetController.FormatTrackValue(track, 0.09f, 5));
                LocalizationService.IsGerman = true;
                Assert.AreEqual("+19 %", MetaProgressionRouteTargetController.FormatTrackValue(track, 0.09f, 2));
            }
            finally
            {
                LocalizationService.IsGerman = wasGerman;
            }
        }

        private static void CheckSteps(UpgradeTrackData track, string itemId, float baseValue, StringBuilder failures)
        {
            for (var rank = 0; rank < track.MaxRank; rank++)
            {
                var now = MetaProgressionRouteTargetController.FormatTrackValue(track, baseValue, rank);
                var next = MetaProgressionRouteTargetController.FormatTrackValue(track, baseValue, rank + 1);

                if (now == next)
                {
                    failures.Append(itemId + " " + track.TrackId + " " + rank + "->" + (rank + 1) + ": " + now + "; ");
                }
            }
        }
    }
}
