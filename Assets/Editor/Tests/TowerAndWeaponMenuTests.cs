using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // TOWERS_AND_MAP and WEAPON_MENU (implemented 2026-10-25/26): the rules that are plain C#.
    public sealed class TowerAndWeaponMenuTests
    {
        [Test]
        public void Overclocked_FiresTenPercentMoreShots()
        {
            var interval = TowerSlotTraitRules.FireIntervalMultiplier(TowerSlotTrait.Overclocked);

            Assert.AreEqual(1.1f, 1f / interval, 0.0001f);
            Assert.AreEqual(1f, TowerSlotTraitRules.FireIntervalMultiplier(TowerSlotTrait.Standard));
            Assert.AreEqual(1f, TowerSlotTraitRules.FireIntervalMultiplier(TowerSlotTrait.Elevated));
        }

        [Test]
        public void EveryTrait_HasABadgeLabel()
        {
            Assert.IsEmpty(TowerSlotTraitRules.ShortLabel(TowerSlotTrait.Standard));
            Assert.IsNotEmpty(TowerSlotTraitRules.ShortLabel(TowerSlotTrait.Elevated));
            Assert.IsNotEmpty(TowerSlotTraitRules.ShortLabel(TowerSlotTrait.Overclocked));
            Assert.IsNotEmpty(TowerSlotTraitRules.ShortLabel(TowerSlotTrait.Cramped));
        }

        [Test]
        public void StatSheet_DamagePerSecond_IsEveryPelletOfEveryShot()
        {
            // Nova Pulse: 1.3 damage, 8 pellets, one volley every 0.75 s; no magazine, so no reload.
            var sheet = new WeaponStatSheet(1.3f, 8, 0.75f, 0, 1.5f, 0, 3.5f, 0f, null);

            Assert.IsTrue(sheet.IsValid);
            Assert.AreEqual(1f / 0.75f, sheet.ShotsPerSecond, 0.0001f);
            Assert.AreEqual(1.3f * 8f / 0.75f, sheet.DamagePerSecond, 0.0001f);
        }

        // T17 (PLAYTEST_2026-12-17): 10 rounds at 0.1 s fire for 1 s, then 1 s of reload - half the burst.
        [Test]
        public void StatSheet_DamagePerSecond_IsSustained_WithTheReload()
        {
            var sheet = new WeaponStatSheet(2f, 1, 0.1f, 10, 1f, 0, 5f, 0f, null);
            var burst = 2f * 1f / 0.1f;

            Assert.AreEqual(burst * 1f / 2f, sheet.DamagePerSecond, 0.0001f);
        }

        // The replace view rates the offered weapon on the loadout after the swap: a second copy
        // completes its pair there, though today's loadout has no set for it.
        [Test]
        public void ReplacePreview_CountsTheSetTheOfferedWeaponWouldComplete()
        {
            var paired = Weapon("test_paired");
            var other = Weapon("test_other");
            var loadout = new WeaponLoadoutRuntime();
            loadout.SetSlot(0, paired, 0, 10);
            loadout.SetSlot(1, other, 0, 10);
            var effects = new System.Collections.Generic.List<WeaponBonusEffect>();

            loadout.CollectLoadoutEffects(paired.WeaponId, effects);
            Assert.AreEqual(0, effects.Count, "one copy: no set yet");

            loadout.CollectLoadoutEffectsIfReplaced(1, paired, paired.WeaponId, effects);
            Assert.AreEqual(1, effects.Count, "a second copy in slot 1 completes the pair");
            Assert.AreEqual(WeaponModifierTarget.DamageMultiplier, effects[0].Target);

            loadout.CollectLoadoutEffects(paired.WeaponId, effects);
            Assert.AreEqual(0, effects.Count, "the preview leaves the real loadout alone");

            Object.DestroyImmediate(paired);
            Object.DestroyImmediate(other);
        }

        private static WeaponData Weapon(string id)
        {
            var weapon = ScriptableObject.CreateInstance<WeaponData>();
            var serialized = new SerializedObject(weapon);
            serialized.FindProperty("_weaponId").stringValue = id;
            var bonuses = serialized.FindProperty("_setBonuses");
            bonuses.arraySize = 1;
            var tier = bonuses.GetArrayElementAtIndex(0);
            tier.FindPropertyRelative("_requiredCopies").intValue = 2;
            var effects = tier.FindPropertyRelative("_effects");
            effects.arraySize = 1;
            effects.GetArrayElementAtIndex(0).FindPropertyRelative("_target").intValue = (int)WeaponModifierTarget.DamageMultiplier;
            effects.GetArrayElementAtIndex(0).FindPropertyRelative("_value").floatValue = 1.15f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return weapon;
        }

        // R2.1 (playtest 2026-12-22): the New Run screen shows the magazine, reload and crit upgrades.
        [Test]
        public void StatSheet_FromData_TakesMagazineReloadAndCritUpgrades()
        {
            var weapon = Weapon("test_mag");
            var pattern = ScriptableObject.CreateInstance<WeaponAttackPatternData>();
            var serialized = new SerializedObject(pattern);
            serialized.FindProperty("_magazineSize").intValue = 10;
            serialized.FindProperty("_reloadSeconds").floatValue = 2f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            serialized = new SerializedObject(weapon);
            serialized.FindProperty("_attackPattern").objectReferenceValue = pattern;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var plain = WeaponStatSheet.FromData(weapon);
            var upgraded = WeaponStatSheet.FromData(weapon, 0, 1f, 1f, 3, 0.8f, 0.05f);

            Assert.AreEqual(10, plain.Magazine);
            Assert.AreEqual(2f, plain.ReloadSeconds, 0.0001f);
            Assert.AreEqual(0f, plain.CritChance, 0.0001f);
            Assert.AreEqual(13, upgraded.Magazine);
            Assert.AreEqual(1.6f, upgraded.ReloadSeconds, 0.0001f);
            Assert.AreEqual(0.05f, upgraded.CritChance, 0.0001f);
            Assert.Greater(upgraded.DamagePerSecond, plain.DamagePerSecond, "a bigger magazine and a faster reload raise the sustained DPS");

            Object.DestroyImmediate(weapon);
            Object.DestroyImmediate(pattern);
        }

        [Test]
        public void StatSheet_Default_IsNotAWeapon()
        {
            var sheet = default(WeaponStatSheet);

            Assert.IsFalse(sheet.IsValid);
            Assert.AreEqual(0f, sheet.DamagePerSecond);
        }
    }
}
