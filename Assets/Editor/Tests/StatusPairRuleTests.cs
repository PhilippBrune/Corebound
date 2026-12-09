using System.Reflection;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Slice 17 P5: the five status cards' rules (RunCombatEffects statics, WeaponModifierState).
    public sealed class StatusPairRuleTests
    {
        [Test]
        public void ThermalShock_OnlyOnABurnHitOnAFrozenEnemy()
        {
            Assert.AreEqual(1.6f, RunCombatEffects.ThermalShockFactor(true, true, 0.6f), 1e-4f);
            Assert.AreEqual(1f, RunCombatEffects.ThermalShockFactor(false, true, 0.6f), "not frozen");
            Assert.AreEqual(1f, RunCombatEffects.ThermalShockFactor(true, false, 0.6f), "not a Burn hit");
            Assert.AreEqual(1f, RunCombatEffects.ThermalShockFactor(true, true, 0f), "no card");
        }

        [Test]
        public void BrittleFrost_OnlyOnACritOnAFrozenEnemy()
        {
            Assert.AreEqual(1.15f, RunCombatEffects.FrozenCritFactor(true, true, 0.15f), 1e-4f);
            Assert.AreEqual(1f, RunCombatEffects.FrozenCritFactor(false, true, 0.15f));
            Assert.AreEqual(1f, RunCombatEffects.FrozenCritFactor(true, false, 0.15f));
        }

        [Test]
        public void Haemorrhage_HalvesTheTimeToTheBleedBurst_OnlyWhenBurning()
        {
            Assert.AreEqual(1f, RunCombatEffects.BleedTimeScale(false, 2f), "not burning");
            Assert.AreEqual(1f, RunCombatEffects.BleedTimeScale(true, 0f), "no card");

            var normal = SecondsToBurst(RunCombatEffects.BleedTimeScale(true, 0f));
            var hastened = SecondsToBurst(RunCombatEffects.BleedTimeScale(true, 2f));

            Assert.AreEqual(2.5f, normal, 0.06f, "five ticks of 0.5 s");
            Assert.AreEqual(normal * 0.5f, hastened, 0.06f);
        }

        [Test]
        public void Cascade_NeedsThreeStatuses_TheCatalystTwo()
        {
            Assert.IsTrue(RunCombatEffects.SpreadsOnDeath(2f, 2, RunCombatEffects.ContagionMinStatuses));
            Assert.IsFalse(RunCombatEffects.SpreadsOnDeath(2.5f, 2, RunCombatEffects.CascadeMinStatuses));
            Assert.IsTrue(RunCombatEffects.SpreadsOnDeath(2.5f, 3, RunCombatEffects.CascadeMinStatuses));
            Assert.IsFalse(RunCombatEffects.SpreadsOnDeath(0f, 4, RunCombatEffects.CascadeMinStatuses), "no card, no radius");
        }

        [Test]
        public void FreezeChance_AddsUpClampsAndResets_ThroughRebuild()
        {
            var state = new WeaponModifierState();
            var freeze = new WeaponBonusEffect(WeaponModifierTarget.FreezeChance, 0.12f);

            Assert.IsTrue(state.Rebuild("weapon_test", 1f, 1f, 1f, null, new[] { freeze, freeze }), "a new chance is a change");
            Assert.AreEqual(0.24f, state.FreezeChance, 1e-4f);

            state.Rebuild("weapon_test", 1f, 1f, 1f, null, new[] { new WeaponBonusEffect(WeaponModifierTarget.FreezeChance, 3f) });
            Assert.AreEqual(1f, state.FreezeChance, 1e-4f);

            state.Rebuild("weapon_test", 1f, 1f, 1f, null, null);
            Assert.AreEqual(0f, state.FreezeChance);
        }

        private static float SecondsToBurst(float timeScale)
        {
            var data = ScriptableObject.CreateInstance<StatusEffectData>();
            Set(data, "_effectType", StatusEffectType.Bleed);
            Set(data, "_durationSeconds", 2.5f);
            Set(data, "_tickIntervalSeconds", 0.5f);
            Set(data, "_tickDamage", 1f);
            var bleed = new StatusEffectRuntime(data);
            const float step = 0.05f;

            for (var elapsed = step; elapsed < 10f; elapsed += step)
            {
                bleed.Advance(step * timeScale);

                if (bleed.TakeBurst() > 0f)
                {
                    Object.DestroyImmediate(data);
                    return elapsed;
                }
            }

            Object.DestroyImmediate(data);
            return float.MaxValue;
        }

        private static void Set(object target, string field, object value)
        {
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        }
    }
}
