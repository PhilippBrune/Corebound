using System.Text;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Weapons;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-22 U3 (0.4.2 B4): status weapons trade the crit tracks for Status Power and Status
    // Duration; the ranks reach the tick, the slow and the duration; saved crit ranks on them move over once.
    public sealed class StatusTrackUpgradeTests
    {
        private const string DefinitionPath = "Assets/ScriptableObjects/MetaProgression/MetaProgressionDefinition_Default.asset";
        private const string StatusFolder = "Assets/Resources/StatusEffects/";
        private const int CritChance = (int)UpgradableStat.CriticalChance;
        private const int CritDamage = (int)UpgradableStat.CriticalDamage;
        private const int Power = (int)UpgradableStat.StatusPower;
        private const int Duration = (int)UpgradableStat.StatusDuration;

        private static MetaProgressionDefinitionData Definition()
        {
            var definition = AssetDatabase.LoadAssetAtPath<MetaProgressionDefinitionData>(DefinitionPath);
            Assert.IsNotNull(definition, DefinitionPath);
            return definition;
        }

        private static StatusEffectData Status(string name)
        {
            var data = AssetDatabase.LoadAssetAtPath<StatusEffectData>(StatusFolder + "StatusEffect_" + name + ".asset");
            Assert.IsNotNull(data, name);
            return data;
        }

        private static string Rank(string itemId, int stat, int rank)
        {
            return "{\"ItemId\":\"" + itemId + "\",\"Stat\":" + stat + ",\"Rank\":" + rank + "}";
        }

        private static MetaProgressionSaveData Save(string extraFields, string ranksJson)
        {
            var save = new MetaProgressionSaveData();
            JsonUtility.FromJsonOverwrite("{\"_saveFormatVersion\":3,\"_alloyEarned\":700,\"_alloySpent\":630," + extraFields
                + "\"_upgradeRanks\":[" + ranksJson + "]}", save);
            return save;
        }

        [Test]
        public void StatusTracks_MatchTheCritTracksTheyReplace()
        {
            var catalog = Definition().UpgradeCatalog;
            var power = catalog.FindTrack(UpgradeTargetKind.Weapon, UpgradableStat.StatusPower);
            var duration = catalog.FindTrack(UpgradeTargetKind.Weapon, UpgradableStat.StatusDuration);
            var crit = catalog.FindTrack(UpgradeTargetKind.Weapon, UpgradableStat.CriticalDamage);

            foreach (var track in new[] { power, duration })
            {
                Assert.IsNotNull(track);
                Assert.AreEqual(crit.MaxRank, track.MaxRank, track.TrackId);
                Assert.AreEqual(crit.BaseCost, track.BaseCost, track.TrackId);
                Assert.AreEqual(MetaProgressionSaveData.StatusTrackMaxRank, track.MaxRank, "the migration caps at the track's max");
            }

            Assert.AreEqual(0.8f, power.TotalValueAtRank(10), 1e-4f, "+80 % at rank 10");
            Assert.AreEqual(2.5f, duration.TotalValueAtRank(10), 1e-4f, "+2.5 s at rank 10");
        }

        [Test]
        public void CritTracks_OnlyForCritWeapons_StatusTracks_OnlyForStatusWeapons()
        {
            var definition = Definition();
            var catalog = definition.UpgradeCatalog;
            var statusWeapons = 0;

            foreach (var weapon in definition.UpgradeWeapons.Weapons)
            {
                if (weapon == null)
                {
                    continue;
                }

                statusWeapons += weapon.IsStatusWeapon ? 1 : 0;
                Assert.IsTrue(UpgradeRules.IsTrackApplicable(catalog.FindTrack(UpgradeTargetKind.Weapon, UpgradableStat.Damage), weapon), weapon.WeaponId + " Damage (E18)");

                foreach (var stat in new[] { UpgradableStat.CriticalChance, UpgradableStat.CriticalDamage })
                {
                    Assert.AreEqual(!weapon.IsStatusWeapon, UpgradeRules.IsTrackApplicable(catalog.FindTrack(UpgradeTargetKind.Weapon, stat), weapon), weapon.WeaponId + " " + stat);
                }

                foreach (var stat in new[] { UpgradableStat.StatusPower, UpgradableStat.StatusDuration })
                {
                    Assert.AreEqual(weapon.IsStatusWeapon, UpgradeRules.IsTrackApplicable(catalog.FindTrack(UpgradeTargetKind.Weapon, stat), weapon), weapon.WeaponId + " " + stat);
                }
            }

            Assert.AreEqual(4, statusWeapons, "Scorcher, Cryo Lance, Shredder, Arc Caster");
        }

        // The save layer names the status weapons by id; they must be the ones the data calls status weapons.
        [Test]
        public void MigrationIds_AreTheStatusWeapons()
        {
            var found = new StringBuilder();

            foreach (var guid in AssetDatabase.FindAssets("t:WeaponData"))
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(guid));

                if (weapon != null && weapon.IsStatusWeapon != (System.Array.IndexOf(MetaProgressionSaveData.StatusWeaponIds, weapon.WeaponId) >= 0))
                {
                    found.Append(weapon.WeaponId).Append(' ');
                }
            }

            Assert.AreEqual(string.Empty, found.ToString());
        }

        // The Scorcher's hit sits under the burn's floor, so the tick is the 0.5 floor; Power must still raise it.
        [Test]
        public void BurnTick_GrowsWithPower_AboveTheFloor()
        {
            var burn = Status("Burn");
            var floored = new StatusEffectRuntime(burn, 1f, null, 0.5f).Advance(burn.TickIntervalSeconds);
            var powered = new StatusEffectRuntime(burn, 1f, null, 0.5f, 0.4f).Advance(burn.TickIntervalSeconds);

            Assert.AreEqual(burn.TickDamage, floored, 1e-4f, "the floor");
            Assert.AreEqual(burn.TickDamage * 1.4f, powered, 1e-4f, "+40 % on the floored tick");
        }

        [Test]
        public void Duration_AddsSeconds_AndTicks()
        {
            var burn = Status("Burn");
            var plain = new StatusEffectRuntime(burn, 1f, null, 1f);
            var longer = new StatusEffectRuntime(burn, 1f, null, 1f, 0f, 1f);

            Assert.AreEqual(burn.DurationSeconds + 1f, longer.RemainingSeconds, 1e-4f);
            Assert.AreEqual(TicksOverLife(plain) + 2, TicksOverLife(longer), "1 s more is two more 0.5 s ticks");
        }

        [Test]
        public void Bleed_GetsATickPerIntervalOfBonus_BeforeItsClosingHit()
        {
            var bleed = Status("Bleed");
            var status = new StatusEffectRuntime(bleed, 1f, null, 1f, 0f, 1f);

            Assert.AreEqual(StatusEffectRuntime.BleedTicks + 2, status.BleedTickCount);
            Assert.AreEqual(StatusEffectRuntime.BleedTicks + 2, TicksOverLife(status));
            Assert.Greater(status.TakeBurst(), 0f, "the closing hit after the last tick");
            Assert.AreEqual(StatusEffectRuntime.BleedTicks, StatusEffectRuntime.BleedTicksFor(0.25f, bleed.TickIntervalSeconds), "half an interval adds nothing yet");
        }

        [Test]
        public void Freeze_SlowsMoreWithPower_NeverBelowTheFloor()
        {
            var freeze = Status("Freeze");
            var slow = 1f - freeze.MoveSpeedMultiplier;

            Assert.AreEqual(freeze.MoveSpeedMultiplier, new StatusEffectRuntime(freeze).MoveSpeedMultiplier, 1e-4f);
            Assert.AreEqual(1f - slow * 1.8f, new StatusEffectRuntime(freeze, 1f, null, 0f, 0.8f).MoveSpeedMultiplier, 1e-4f, "rank 10");
            Assert.AreEqual(StatusEffectRuntime.MinSlowedSpeed, new StatusEffectRuntime(freeze, 1f, null, 0f, 10f).MoveSpeedMultiplier, 1e-4f);
            Assert.AreEqual(1f, new StatusEffectRuntime(Status("Burn"), 1f, null, 0f, 0.8f).MoveSpeedMultiplier, 1e-4f, "a burn does not slow");
        }

        [Test]
        public void Reapplied_ByAnUnupgradedSource_KeepsTheUpgrades()
        {
            var burn = Status("Burn");
            var weapon = new StatusEffectRuntime(burn, 1f, null, 0.5f, 0.4f, 1f);
            var tower = new StatusEffectRuntime(burn, 1f, weapon, 0.5f);

            Assert.AreEqual(0.4f, tower.Power, 1e-4f);
            Assert.AreEqual(burn.DurationSeconds + 1f, tower.RemainingSeconds, 1e-4f);
        }

        [Test]
        public void StatusText_ShowsTheUpgradedNumbers()
        {
            var wasGerman = LocalizationService.IsGerman;

            try
            {
                LocalizationService.IsGerman = false;
                StringAssert.StartsWith("Burn 0.7 every 0.5 s for 5 s", StatusEffectText.Numbers(StatusEffectType.Burn, 0.5f, 1f, 0.4f, 1f));
                StringAssert.StartsWith("Slow 72 % for 5.5 s", StatusEffectText.Numbers(StatusEffectType.Freeze, 1f, 1f, 0.8f, 2.5f));
            }
            finally
            {
                LocalizationService.IsGerman = wasGerman;
            }
        }

        [Test]
        public void Migration_MovesCritRanksOnStatusWeapons_Once_Capped_AlloyUnchanged()
        {
            var save = Save(string.Empty, string.Join(",",
                Rank("weapon_scorcher", CritChance, 4),
                Rank("weapon_scorcher", CritDamage, 12),
                Rank("weapon_arc_caster", CritDamage, 3),
                Rank("weapon_rapid", CritChance, 5),
                Rank("weapon_rapid", CritDamage, 2)));

            Assert.IsTrue(save.MigrateToCurrentFormat());
            Assert.AreEqual(4, save.GetUpgradeRank("weapon_scorcher", Power));
            Assert.AreEqual(10, save.GetUpgradeRank("weapon_scorcher", Duration), "12 capped at the new max");
            Assert.AreEqual(0, save.GetUpgradeRank("weapon_scorcher", CritChance));
            Assert.AreEqual(0, save.GetUpgradeRank("weapon_scorcher", CritDamage));
            Assert.AreEqual(3, save.GetUpgradeRank("weapon_arc_caster", Duration));
            Assert.AreEqual(5, save.GetUpgradeRank("weapon_rapid", CritChance), "a crit weapon keeps its crit");
            Assert.AreEqual(2, save.GetUpgradeRank("weapon_rapid", CritDamage));
            Assert.AreEqual(0, save.GetUpgradeRank("weapon_rapid", Power));
            Assert.AreEqual(630, save.AlloySpent, "no Alloy comes back");
            Assert.AreEqual(70, save.AlloyBalance);

            // Written and read back: nothing moves twice.
            var reloaded = JsonUtility.FromJson<MetaProgressionSaveData>(JsonUtility.ToJson(save));
            Assert.IsFalse(reloaded.MigrateToCurrentFormat());
            Assert.AreEqual(4, reloaded.GetUpgradeRank("weapon_scorcher", Power));
            Assert.AreEqual(10, reloaded.GetUpgradeRank("weapon_scorcher", Duration));
        }

        // A save B2 already migrated (track version 1) still moves its crit ranks, and its Fire Speed is not halved again.
        [Test]
        public void Migration_FromTrackVersionOne_MovesCritOnly()
        {
            var save = Save("\"_upgradeTrackVersion\":1,", string.Join(",",
                Rank("weapon_cryo", CritChance, 6),
                Rank("weapon_cryo", (int)UpgradableStat.FireSpeed, 4)));

            Assert.IsTrue(save.MigrateToCurrentFormat());
            Assert.AreEqual(6, save.GetUpgradeRank("weapon_cryo", Power));
            Assert.AreEqual(4, save.GetUpgradeRank("weapon_cryo", (int)UpgradableStat.FireSpeed));
        }

        private static int TicksOverLife(StatusEffectRuntime status)
        {
            var ticks = 0;

            for (var step = 0; step < 2000 && !status.IsExpired; step++)
            {
                ticks += status.Advance(0.25f) > 0f ? 1 : 0;
            }

            return ticks;
        }
    }
}
