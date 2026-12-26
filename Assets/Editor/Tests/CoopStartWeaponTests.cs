using Heartforge.MetaProgression;
using Heartforge.UI.MainMenu;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-17 C7 (B1): every co-op lobby seat has its own start-weapon row - only the weapons its
    // profile may start with, wrapping both ways - and its pick, not the host's, goes into its session seat.
    public sealed class CoopStartWeaponTests
    {
        private const string DefinitionPath = "Assets/ScriptableObjects/MetaProgression/MetaProgressionDefinition_Default.asset";

        private static MetaProgressionDefinitionData Definition()
        {
            var definition = AssetDatabase.LoadAssetAtPath<MetaProgressionDefinitionData>(DefinitionPath);
            Assert.IsNotNull(definition, DefinitionPath);
            Assert.IsNotNull(definition.UpgradeWeapons, "UpgradeWeapons");
            return definition;
        }

        // Rapid (the default), two discovered unlicensed weapons, and the Railgun discovered but its licence not bought.
        private static SaveSystem.MetaProgressionSaveData Save(MetaProgressionDefinitionData definition, string preferred)
        {
            var save = definition.CreateDefaultSaveData();
            save.RecordWeaponDiscovered("weapon_scorcher");
            save.RecordWeaponDiscovered("weapon_beam");
            save.RecordWeaponDiscovered("weapon_railgun");
            save.SetPreferredStartWeaponId(preferred);
            return save;
        }

        [Test]
        public void Row_ListsOnlyWeaponsTheProfileMayStartWith()
        {
            var definition = Definition();
            var row = new StartWeaponRow();
            row.Fill(definition.UpgradeWeapons, Save(definition, "weapon_railgun"), definition);

            var ids = row.Options.ConvertAll(weapon => weapon.WeaponId);
            CollectionAssert.AreEquivalent(new[] { "weapon_rapid", "weapon_scorcher", "weapon_beam" }, ids);

            // The locked Railgun the save still names is not offered: the row starts on the default weapon.
            Assert.AreEqual("weapon_rapid", row.SelectedId);
        }

        [Test]
        public void Row_StartsOnThePick_AndCyclingWraps()
        {
            var definition = Definition();
            var row = new StartWeaponRow();
            row.Fill(definition.UpgradeWeapons, Save(definition, "weapon_beam"), definition);
            Assert.AreEqual("weapon_beam", row.SelectedId);

            var start = row.Index;
            row.Step(row.Options.Count);
            Assert.AreEqual(start, row.Index, "a full lap comes back");

            row.Step(-(start + 1));
            Assert.AreEqual(row.Options.Count - 1, row.Index, "left past the first goes to the last");

            row.Step(1);
            Assert.AreEqual(0, row.Index, "right past the last goes to the first");
        }

        [Test]
        public void EachSeatsPick_ReachesItsOwnSessionSeat()
        {
            var definition = Definition();
            var hostSave = Save(definition, "weapon_scorcher");
            var rows = new[] { new StartWeaponRow(), new StartWeaponRow(), new StartWeaponRow() };

            foreach (var row in rows)
            {
                row.Fill(definition.UpgradeWeapons, hostSave, definition);
            }

            rows[1].Step(1);
            rows[2].Step(2);

            for (var index = 0; index < rows.Length; index++)
            {
                var seat = CoopLobby.SessionSeat(index, new InputDevice[0], "class", rows[index], index);
                Assert.AreEqual(rows[index].SelectedId, seat.StartWeaponId, "P" + (index + 1));
            }

            Assert.AreEqual("weapon_scorcher", CoopLobby.SessionSeat(0, new InputDevice[0], "class", rows[0], 0).StartWeaponId);
            Assert.AreNotEqual("weapon_scorcher", rows[1].SelectedId);
            Assert.AreNotEqual("weapon_scorcher", rows[2].SelectedId);
            Assert.AreNotEqual(rows[1].SelectedId, rows[2].SelectedId);
        }
    }
}
