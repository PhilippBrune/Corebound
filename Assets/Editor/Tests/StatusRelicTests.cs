using System.Collections.Generic;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Relics;
using Heartforge.Gameplay.Weapons;
using Heartforge.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // 0.4.2 D1 (PLAYTEST_2026-12-22 U7, owner pick E9): the six status relics - their §2b values, the effect targets
    // they added, and the offer rule (Ember Heart and Contagion Engine only with a source).
    public sealed class StatusRelicTests
    {
        private const string RelicFolder = "Assets/ScriptableObjects/Gameplay/Relics/";
        private const string StatusFolder = "Assets/Resources/StatusEffects/";
        private readonly List<Object> _made = new List<Object>();

        public static readonly string[] StatusRelicIds =
        {
            "relic_ember_heart", "relic_glacier_core", "relic_bloodletters_reliquary",
            "relic_plague_censer", "relic_storm_lattice", "relic_contagion_engine"
        };

        [TearDown]
        public void TearDown()
        {
            RunCombatEffects.SetStatusRelics(0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);

            foreach (var made in _made)
            {
                if (made != null)
                {
                    Object.DestroyImmediate(made);
                }
            }

            _made.Clear();
        }

        private static RelicData Relic(string name)
        {
            var relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "Relic_" + name + ".asset");
            Assert.IsNotNull(relic, name);
            return relic;
        }

        private static StatusEffectData Status(string name)
        {
            var data = AssetDatabase.LoadAssetAtPath<StatusEffectData>(StatusFolder + "StatusEffect_" + name + ".asset");
            Assert.IsNotNull(data, name);
            return data;
        }

        private static float Effect(RelicData relic, CardEffectTarget target)
        {
            foreach (var effect in relic.Effects)
            {
                if (effect != null && effect.Target == target)
                {
                    Assert.AreEqual(CardEffectOperation.Add, effect.Operation, relic.name + " " + target);
                    return effect.Value;
                }
            }

            Assert.Fail(relic.name + " has no " + target);
            return 0f;
        }

        private static float Modifier(RelicData relic, WeaponModifierTarget target)
        {
            foreach (var modifier in relic.WeaponModifiers ?? new WeaponModifierData[0])
            {
                if (modifier != null && modifier.Target == target && string.IsNullOrEmpty(modifier.RequiredWeaponId))
                {
                    return modifier.Value;
                }
            }

            Assert.Fail(relic.name + " has no " + target + " on every weapon");
            return 0f;
        }

        [Test]
        public void StatusRelics_CarryTheirSection2bValues_AndSitInThePool()
        {
            var pool = AssetDatabase.LoadAssetAtPath<RelicPoolData>(RelicFolder + "RelicPool_Default.asset");

            foreach (var id in StatusRelicIds)
            {
                Assert.IsTrue(System.Array.Exists(pool.Relics, relic => relic != null && relic.RelicId == id), id + " in the pool");
            }

            var ember = Relic("EmberHeart");
            Assert.AreEqual(0.6f, Effect(ember, CardEffectTarget.BurnPower), 1e-4f);
            Assert.AreEqual(2f, Effect(ember, CardEffectTarget.BurnBonusSeconds), 1e-4f);

            var glacier = Relic("GlacierCore");
            Assert.AreEqual(0.12f, Modifier(glacier, WeaponModifierTarget.FreezeChance), 1e-4f);
            Assert.AreEqual(1.5f, Effect(glacier, CardEffectTarget.FreezeBonusSeconds), 1e-4f);
            // 40 % -> 55 % slow, in Status Power's rule (the slow share times 1 + power).
            Assert.AreEqual(0.45f, StatusEffectRuntime.SlowedSpeed(Status("Freeze").MoveSpeedMultiplier, Effect(glacier, CardEffectTarget.FreezePower)), 1e-4f);

            var blood = Relic("BloodlettersReliquary");
            Assert.AreEqual(0.2f, Modifier(blood, WeaponModifierTarget.BleedChance), 1e-4f);
            Assert.AreEqual(0.5f, Effect(blood, CardEffectTarget.BleedBurstBonus), 1e-4f);

            var censer = Relic("PlagueCenser");
            Assert.AreEqual(0.15f, Modifier(censer, WeaponModifierTarget.PoisonChance), 1e-4f);
            Assert.AreEqual(2f, Effect(censer, CardEffectTarget.PoisonSpreadRadius), 1e-4f);

            var lattice = Relic("StormLattice");
            Assert.AreEqual(0.2f, Modifier(lattice, WeaponModifierTarget.ShockChance), 1e-4f);
            Assert.AreEqual(1f, Effect(lattice, CardEffectTarget.ShockExtraTargets), 1e-4f);

            var engine = Relic("ContagionEngine");
            Assert.AreEqual(0.3f, Effect(engine, CardEffectTarget.StatusTickPower), 1e-4f);
            Assert.AreEqual(0.4f, Effect(engine, CardEffectTarget.StatusDurationBonus), 1e-4f);
            Assert.AreEqual(2.5f, Effect(engine, CardEffectTarget.StatusContagionRadius), 1e-4f);
        }

        [Test]
        public void StatusRelics_HaveGermanTextsAndAFaceLinePerEffect()
        {
            var wasGerman = LocalizationService.IsGerman;

            try
            {
                foreach (var german in new[] { false, true })
                {
                    LocalizationService.IsGerman = german;

                    foreach (var name in new[] { "EmberHeart", "GlacierCore", "BloodlettersReliquary", "PlagueCenser", "StormLattice", "ContagionEngine" })
                    {
                        var relic = Relic(name);
                        Assert.IsFalse(string.IsNullOrWhiteSpace(relic.DisplayName), name);
                        Assert.IsFalse(string.IsNullOrWhiteSpace(relic.Description), name);
                        var lines = CardEffectDescriber.DescribeEffectLines(relic.Effects, relic.WeaponModifiers);
                        Assert.AreEqual(relic.Effects.Length + (relic.WeaponModifiers?.Length ?? 0), lines.Count, name + " lines");
                    }
                }

                foreach (var target in new[] { CardEffectTarget.BurnPower, CardEffectTarget.BurnBonusSeconds, CardEffectTarget.FreezePower,
                             CardEffectTarget.FreezeBonusSeconds, CardEffectTarget.BleedBurstBonus, CardEffectTarget.ShockExtraTargets,
                             CardEffectTarget.StatusTickPower, CardEffectTarget.StatusDurationBonus, CardEffectTarget.StatusContagionRadius })
                {
                    LocalizationService.IsGerman = false;
                    var english = CardEffectDescriber.ReleaseSentence(target, 0.5f);
                    LocalizationService.IsGerman = true;
                    var deutsch = CardEffectDescriber.ReleaseSentence(target, 0.5f);
                    Assert.IsNotNull(english, target.ToString());
                    Assert.AreNotEqual(english, deutsch, target + " is not translated");
                }

                LocalizationService.IsGerman = false;
                Assert.AreEqual("Freeze slows 55% instead of 40%", CardEffectDescriber.ReleaseSentence(CardEffectTarget.FreezePower, 0.375f));
            }
            finally
            {
                LocalizationService.IsGerman = wasGerman;
            }
        }

        [Test]
        public void EmberHeart_BurnTicksHarderAndLonger()
        {
            var burn = Status("Burn");
            RunCombatEffects.SetStatusRelics(0.6f, 2f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);

            // G21 (0.4.4): the loadout panel's and the pause's numbers, 0.5 x 1.4 (ranks) x 1.6 and 4 + 1 + 2 s.
            StringAssert.Contains(" 1.12 ", StatusEffectText.NumbersInRun(StatusEffectType.Burn, 0.5f, 0.4f, 1f));
            Assert.AreEqual(7f, StatusEffectText.SecondsInRun(StatusEffectType.Burn, 1f), 1e-4f);
            Assert.AreEqual(0.6f, RunCombatEffects.RelicPower(StatusEffectType.Burn), 1e-4f);
            Assert.AreEqual(0f, RunCombatEffects.RelicPower(StatusEffectType.Poison), 1e-4f, "Ember Heart is Burn's alone");

            var plain = new StatusEffectRuntime(burn, 1f, null, 0f);
            var hot = new StatusEffectRuntime(burn, 1f, null, 0f, RunCombatEffects.CombinedPower(0f, RunCombatEffects.RelicPower(StatusEffectType.Burn)),
                RunCombatEffects.RelicBonusSeconds(StatusEffectType.Burn));
            Assert.AreEqual(plain.Advance(burn.TickIntervalSeconds) * 1.6f, hot.Advance(burn.TickIntervalSeconds), 1e-4f, "+60 % per tick");
            Assert.AreEqual(burn.DurationSeconds + 2f, new StatusEffectRuntime(burn, 1f, null, 0f, 0f, 2f).RemainingSeconds, 1e-4f, "4 s -> 6 s");

            // A weapon's Status Power ranks and the relic multiply.
            Assert.AreEqual(1.8f * 1.6f - 1f, RunCombatEffects.CombinedPower(0.8f, 0.6f), 1e-4f);
        }

        [Test]
        public void GlacierCore_FreezeSlowsMoreAndLasts()
        {
            var freeze = Status("Freeze");
            RunCombatEffects.SetStatusRelics(0f, 0f, 0.375f, 1.5f, 0f, 0f, 0.3f, 0f, 0f);
            Assert.AreEqual(0.375f, RunCombatEffects.RelicPower(StatusEffectType.Freeze), 1e-4f, "Contagion's tick power leaves the slow alone");
            var frozen = new StatusEffectRuntime(freeze, 1f, null, 0f, RunCombatEffects.RelicPower(StatusEffectType.Freeze), RunCombatEffects.RelicBonusSeconds(StatusEffectType.Freeze));
            Assert.AreEqual(0.45f, frozen.MoveSpeedMultiplier, 1e-4f);
            Assert.AreEqual(freeze.DurationSeconds + 1.5f, frozen.RemainingSeconds, 1e-4f);
        }

        [Test]
        public void Bloodletter_ClosingHitIsHalfAgainAsStrong()
        {
            var bleed = Status("Bleed");
            var plain = new StatusEffectRuntime(bleed, 1f, null, 10f);
            var raised = new StatusEffectRuntime(bleed, 1f, null, 10f, 0f, 0f, 1.5f);
            var plainBurst = 0f;
            var raisedBurst = 0f;

            for (var tick = 0; tick < StatusEffectRuntime.BleedTicks; tick++)
            {
                plain.Advance(bleed.TickIntervalSeconds);
                raised.Advance(bleed.TickIntervalSeconds);
                plainBurst += plain.TakeBurst();
                raisedBurst += raised.TakeBurst();
            }

            Assert.Greater(plainBurst, 0f);
            Assert.AreEqual(plainBurst * 1.5f, raisedBurst, 1e-4f);
        }

        [Test]
        public void StormLattice_ArcsStrikeOneMore_AndContagionEngineSpreadsAtTwoStatuses()
        {
            var hit = new DamageContext(DamageSourceType.Player, DamageKind.Direct, 5f, Vector2.zero, Vector2.right, null);
            Assert.AreEqual(RunCombatEffects.ShockTargets, RunCombatEffects.ShockTargetsFor(hit));
            RunCombatEffects.SetStatusRelics(0f, 0f, 0f, 0f, 0f, 1f, 0.3f, 0.4f, 2.5f);
            Assert.AreEqual(RunCombatEffects.ShockTargets + 1, RunCombatEffects.ShockTargetsFor(hit));

            Assert.AreEqual(0.3f, RunCombatEffects.RelicPower(StatusEffectType.Poison), 1e-4f);
            Assert.AreEqual(0.3f, RunCombatEffects.RelicPower(StatusEffectType.Bleed), 1e-4f);
            Assert.AreEqual(0.4f, RunCombatEffects.StatusDurationBonus, 1e-4f);
            Assert.IsTrue(RunCombatEffects.SpreadsOnDeath(RunCombatEffects.RelicContagionRadius, 2, RunCombatEffects.ContagionMinStatuses));
            Assert.IsFalse(RunCombatEffects.SpreadsOnDeath(RunCombatEffects.RelicContagionRadius, 1, RunCombatEffects.ContagionMinStatuses));
        }

        private sealed class Holder : IWeaponGrantHandler
        {
            public StatusSourceFlags Sources;

            public bool TryGrantWeapon(WeaponData weapon, int tier, int purchasePrice) => true;

            public bool HasPendingWeapon => false;

            public bool HoldsWeapon(WeaponData weapon) => false;

            public bool HoldsCritCapableWeapon => true;

            public StatusSourceFlags HeldStatusSources => Sources;
        }

        [Test]
        public void EmberHeartAndContagionEngine_AreOfferedOnlyWithASource_TheOthersToAnyone()
        {
            var hand = Track(new GameObject("Hand")).AddComponent<CardService>();
            var serialized = new SerializedObject(hand);
            serialized.FindProperty("_saveManagerSource").objectReferenceValue = Track(ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>());
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var holder = new Holder();
            hand.WeaponGrantHandler = holder;

            foreach (var name in new[] { "GlacierCore", "BloodlettersReliquary", "PlagueCenser", "StormLattice" })
            {
                Assert.IsTrue(hand.IsRelicEligible(Relic(name)), name + " brings its own source");
            }

            Assert.IsFalse(hand.IsRelicEligible(Relic("EmberHeart")), "Ember Heart without a burn source");
            Assert.IsFalse(hand.IsRelicEligible(Relic("ContagionEngine")), "Contagion Engine without a source");

            holder.Sources = StatusSourceFlags.Shock;
            Assert.IsFalse(hand.IsRelicEligible(Relic("ContagionEngine")), "Shock never stays on an enemy");
            Assert.IsFalse(hand.IsRelicEligible(Relic("EmberHeart")));

            holder.Sources = StatusSourceFlags.Bleed;
            Assert.IsTrue(hand.IsRelicEligible(Relic("ContagionEngine")), "any one lasting status");
            Assert.IsFalse(hand.IsRelicEligible(Relic("EmberHeart")));

            holder.Sources = StatusSourceFlags.Burn;
            Assert.IsTrue(hand.IsRelicEligible(Relic("EmberHeart")));
        }

        private T Track<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }
    }
}
