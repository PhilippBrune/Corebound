using System.Collections.Generic;
using System.Linq;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Slice 17 P8: the five weapon-modifier cards, Ring Discharge's every-Nth rule, Heat Sink's
    // capped card ramp (owner 2026-12-08: the set-bonus ramp stays uncapped) and M1's weapon filter.
    public sealed class WeaponModifierCardTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created)
            {
                Object.DestroyImmediate(item);
            }

            _created.Clear();
        }

        [Test]
        public void RequiredWeaponId_ChangesOnlyItsWeapon()
        {
            var beamOnly = Modifier(WeaponModifierTarget.AdditionalPierce, 2f, "weapon_beam");
            var everyWeapon = Modifier(WeaponModifierTarget.AdditionalPierce, 1f);
            var modifiers = new[] { beamOnly, everyWeapon };
            var beam = new WeaponModifierState();
            var rapid = new WeaponModifierState();

            beam.Rebuild("weapon_beam", 1f, 1f, 1f, modifiers);
            rapid.Rebuild("weapon_rapid", 1f, 1f, 1f, modifiers);

            Assert.AreEqual(3, beam.AdditionalPierce);
            Assert.AreEqual(1, rapid.AdditionalPierce, "the Beam-only pierce must not reach the Rapid");
            Assert.AreEqual(2, beam.ActiveModifiers.Count);
            Assert.AreEqual(1, rapid.ActiveModifiers.Count);
        }

        [Test]
        public void FullRing_OneRingsEveryVolley_SixEverySixth()
        {
            var setBonus = new WeaponModifierState();
            setBonus.Rebuild("weapon_nova", 1f, 1f, 1f, null, new[] { new WeaponBonusEffect(WeaponModifierTarget.FullRing, 1f) });

            var card = new WeaponModifierState();
            card.Rebuild("weapon_rapid", 1f, 1f, 1f, new[] { Modifier(WeaponModifierTarget.FullRing, 6f) });

            for (var volley = 1; volley <= 12; volley++)
            {
                Assert.IsTrue(setBonus.FiresFullRing(volley), "value 1 = every volley, volley " + volley);
                Assert.AreEqual(volley % 6 == 0, card.FiresFullRing(volley), "value 6, volley " + volley);
            }

            Assert.IsFalse(card.FullRing);
            Assert.AreEqual(6, card.FullRingEveryNth);

            var both = new WeaponModifierState();
            both.Rebuild("weapon_nova", 1f, 1f, 1f, new[] { Modifier(WeaponModifierTarget.FullRing, 6f) }, new[] { new WeaponBonusEffect(WeaponModifierTarget.FullRing, 1f) });
            Assert.IsTrue(both.FiresFullRing(1) && both.FiresFullRing(5), "a set bonus ring still rings every volley beside the card");

            var key = CardEffectKey.ForWeaponModifier(WeaponModifierTarget.FullRing, string.Empty);
            Assert.AreEqual(CardEffectCombine.Min, key.Combine);
            Assert.AreEqual(5f, key.Apply(key.Apply(key.Identity, 6f), 6f), "two copies ring every 5th (R2.7)");
            Assert.AreEqual(1f, key.Apply(6f, 1f), "a set bonus's every-volley ring still wins");
        }

        // PLAYTEST_2026-12-22 R2.7: a second Ring Discharge did nothing; each copy now lowers N by one, down to 3.
        [Test]
        public void RingDischargeCopies_LowerNByOne_DownToThree()
        {
            var expected = new[] { 6, 5, 4, 3, 3 };
            var modifiers = new List<WeaponModifierData>();

            for (var copies = 1; copies <= expected.Length; copies++)
            {
                modifiers.AddRange(LoadModifiers("Card_RingDischarge"));
                var state = new WeaponModifierState();
                state.Rebuild("weapon_rapid", 1f, 1f, 1f, modifiers);
                Assert.AreEqual(expected[copies - 1], state.FullRingEveryNth, copies + " copies");
            }
        }

        [Test]
        public void HeatSink_CardRampStopsAtEightSeconds_SetBonusRampDoesNot()
        {
            var card = new WeaponModifierState();
            card.Rebuild("weapon_rapid", 1f, 1f, 1f, new[] { Modifier(WeaponModifierTarget.HeldDamageRamp, 0.06f) });

            Assert.AreEqual(1.24f, card.HeldDamageRampFactor(4f), 1e-4f);
            Assert.AreEqual(1.48f, card.HeldDamageRampFactor(8f), 1e-4f);
            Assert.AreEqual(1.48f, card.HeldDamageRampFactor(20f), 1e-4f, "capped after 8 s");

            var beamPerfected = new WeaponModifierState();
            beamPerfected.Rebuild("weapon_beam", 1f, 1f, 1f, null, new[] { new WeaponBonusEffect(WeaponModifierTarget.HeldDamageRamp, 0.25f) });
            Assert.AreEqual(6f, beamPerfected.HeldDamageRampFactor(20f), 1e-4f, "the set-bonus ramp is uncapped");

            var both = new WeaponModifierState();
            both.Rebuild("weapon_beam", 1f, 1f, 1f, new[] { Modifier(WeaponModifierTarget.HeldDamageRamp, 0.06f) }, new[] { new WeaponBonusEffect(WeaponModifierTarget.HeldDamageRamp, 0.25f) });
            Assert.AreEqual(1f + 5f + 0.48f, both.HeldDamageRampFactor(20f), 1e-4f);
            Assert.AreEqual(1f, both.HeldDamageRampFactor(0f));
        }

        [Test]
        public void TheFiveCardAssets_ResolveToTheirNumbers()
        {
            var state = new WeaponModifierState();
            state.Rebuild("weapon_rapid", 1f, 1f, 1f, LoadModifiers("Card_RailAccelerator", "Card_Choke", "Card_HeatSink", "Card_FusedRounds", "Card_RingDischarge"));

            Assert.AreEqual(1.35f, state.ProjectileSpeedMultiplier, 1e-4f);
            Assert.AreEqual(1, state.AdditionalPierce);
            Assert.AreEqual(0.6f, state.SpreadAngleMultiplier, 1e-4f);
            Assert.AreEqual(0.06f, state.CardHeldDamageRampPerSecond, 1e-4f);
            Assert.AreEqual(0f, state.HeldDamageRampPerSecond);
            Assert.IsTrue(state.ExplodeOnExpire);
            Assert.AreEqual(6, state.FullRingEveryNth);
            Assert.IsFalse(state.FullRing);
        }

        // E19 (PLAYTEST_2026-12-22 U5): status weapons do not burst; the slot says the card is blocked.
        [Test]
        public void FusedRounds_StatusWeaponsDoNotBurst_RapidKeepsIt()
        {
            var fused = LoadModifiers("Card_FusedRounds");

            foreach (var name in new[] { "Weapon_Scorcher", "Weapon_Cryo", "Weapon_Shredder", "Weapon_ArcCaster", "Weapon_Rapid" })
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/ScriptableObjects/Gameplay/Weapons/" + name + ".asset");
                var state = new WeaponModifierState();
                state.Rebuild(weapon.WeaponId, 1f, 1f, 1f, fused, weapon.InnateEffects, weapon.IsStatusWeapon);

                var bursts = name == "Weapon_Rapid";
                Assert.AreEqual(bursts, state.ExplodeOnExpire, name);
                Assert.AreEqual(!bursts, state.ExplodeOnExpireBlocked, name);
            }
        }

        private List<WeaponModifierData> LoadModifiers(params string[] cardNames)
        {
            var modifiers = new List<WeaponModifierData>();

            foreach (var name in cardNames)
            {
                var card = AssetDatabase.LoadAssetAtPath<CardData>("Assets/ScriptableObjects/Gameplay/Cards/" + name + ".asset");
                Assert.IsNotNull(card, name);
                Assert.IsNotEmpty(card.WeaponModifiers, name);
                Assert.IsTrue(card.WeaponModifiers.All(modifier => modifier != null), name + " has a missing modifier reference");
                modifiers.AddRange(card.WeaponModifiers);
            }

            return modifiers;
        }

        // Playtest 2026-12-17 T14: "narrower spread" must narrow the fan that extra projectiles open
        // on a weapon authored without spread (Rapid, Railgun), with and without a pattern asset.
        [Test]
        public void SpreadMultiplier_NarrowsTheExtraProjectileFan()
        {
            var singleShot = ScriptableObject.CreateInstance<WeaponAttackPatternData>();
            _created.Add(singleShot);
            Assert.AreEqual(1, singleShot.ProjectileCount);
            Assert.AreEqual(0f, singleShot.SpreadAngleDegrees);

            Assert.AreEqual(18f, FanWidth(singleShot, 1f), 0.01f, "+2 projectiles open a 2 x 9 degree fan");
            Assert.AreEqual(9f, FanWidth(singleShot, 0.5f), 0.01f, "spread x0.5 halves it");
            Assert.AreEqual(9f, FanWidth(null, 0.5f), 0.01f, "the path without a pattern halves it too");
        }

        // Playtest 2026-12-22 W1: an even volley keeps a shot on the aim line.
        [Test]
        public void TwoShots_FlyParallel_OneGapApart()
        {
            foreach (var shots in new[] { Volley(Pattern(2, 6f), 0), Volley(null, 1) })
            {
                Assert.AreEqual(2, shots.Count);
                Assert.IsTrue(shots.All(shot => shot.angle == 0f), "both fly along the aim");
                Assert.AreEqual(-WeaponPatternResolver.ParallelShotGap * 0.5f, shots.Min(shot => shot.offset), 0.0001f);
                Assert.AreEqual(WeaponPatternResolver.ParallelShotGap * 0.5f, shots.Max(shot => shot.offset), 0.0001f);
            }
        }

        [Test]
        public void ThreeShots_KeepTheirFan_CentreOnTheLine()
        {
            var shots = Volley(Pattern(3, 24f), 0);
            Assert.AreEqual(3, shots.Count);
            Assert.IsTrue(shots.All(shot => shot.offset == 0f));
            Assert.AreEqual(1, shots.Count(shot => Mathf.Abs(shot.angle) < 0.01f));
            Assert.AreEqual(0f, shots[0].angle, 0.01f, "the centre shot comes first, so a budget-cut volley keeps it");
            Assert.AreEqual(24f, shots.Max(shot => shot.angle) - shots.Min(shot => shot.angle), 0.01f);
        }

        [Test]
        public void FourShots_FanOfThree_PlusOneParallelBesideTheCentre()
        {
            var shots = Volley(Pattern(3, 24f), 1, 0.5f);
            Assert.AreEqual(4, shots.Count);
            Assert.AreEqual(1, shots.Count(shot => Mathf.Abs(shot.angle) < 0.01f && shot.offset == 0f), "one on the line");
            Assert.AreEqual(1, shots.Count(shot => Mathf.Abs(shot.angle) < 0.01f && Mathf.Approximately(shot.offset, WeaponPatternResolver.ParallelShotGap)), "one beside it");
            Assert.AreEqual(12f, shots.Max(shot => shot.angle) - shots.Min(shot => shot.angle), 0.01f, "spread x0.5 still narrows the fan");
        }

        [Test]
        public void FullRing_IsUnchanged()
        {
            var shots = new List<(float angle, float offset)>();
            new WeaponPatternResolver().ForEachShot(Vector2.right, Pattern(2, 6f), 0, 1f, true,
                (direction, offset) => shots.Add((Vector2.SignedAngle(Vector2.right, direction), offset)));
            Assert.AreEqual(WeaponPatternResolver.MinRingShots, shots.Count);
            Assert.IsTrue(shots.All(shot => shot.offset == 0f));
            Assert.AreEqual(60f, Mathf.Abs(Mathf.DeltaAngle(shots[0].angle, shots[1].angle)), 0.01f);
        }

        private List<(float angle, float offset)> Volley(WeaponAttackPatternData pattern, int additional, float spreadMultiplier = 1f)
        {
            var shots = new List<(float angle, float offset)>();
            new WeaponPatternResolver().ForEachShot(Vector2.right, pattern, additional, spreadMultiplier, false,
                (direction, offset) => shots.Add((Mathf.Round(Vector2.SignedAngle(Vector2.right, direction) * 1000f) / 1000f, offset)));
            return shots;
        }

        private WeaponAttackPatternData Pattern(int projectileCount, float spreadDegrees)
        {
            var pattern = ScriptableObject.CreateInstance<WeaponAttackPatternData>();
            _created.Add(pattern);
            var serialized = new SerializedObject(pattern);
            serialized.FindProperty("_projectileCount").intValue = projectileCount;
            serialized.FindProperty("_spreadAngleDegrees").floatValue = spreadDegrees;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return pattern;
        }

        private static float FanWidth(WeaponAttackPatternData pattern, float spreadMultiplier)
        {
            var angles = new List<float>();
            new WeaponPatternResolver().ForEachShotDirection(Vector2.right, pattern, 2, spreadMultiplier, false,
                direction => angles.Add(Vector2.SignedAngle(Vector2.right, direction)));
            Assert.AreEqual(3, angles.Count);
            return angles.Max() - angles.Min();
        }

        private WeaponModifierData Modifier(WeaponModifierTarget target, float value, string requiredWeaponId = "")
        {
            var modifier = ScriptableObject.CreateInstance<WeaponModifierData>();
            _created.Add(modifier);
            var serialized = new SerializedObject(modifier);
            serialized.FindProperty("_target").intValue = (int)target;
            serialized.FindProperty("_value").floatValue = value;
            serialized.FindProperty("_requiredWeaponId").stringValue = requiredWeaponId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return modifier;
        }
    }
}
