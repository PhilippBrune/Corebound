using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-11-17 (Q12): every "+X % damage" adds to one pool instead of multiplying -
    // the card preview and the weapon's modifier state must both add.
    public sealed class DamagePoolTests
    {
        [Test]
        public void CardDamageBonusesAddUp()
        {
            var key = CardEffectKey.ForCardEffect(CardEffectTarget.WeaponDamageMultiplier, CardEffectOperation.Multiply);
            var total = key.Apply(key.Apply(key.Identity, 1.25f), 1.6f);

            Assert.AreEqual(CardEffectCombine.Pool, key.Combine);
            Assert.AreEqual(1.85f, total, 0.0001f);
        }

        [Test]
        public void SetBonusDamageJoinsTheCardsPool()
        {
            var state = new WeaponModifierState();
            state.Rebuild("weapon_test", 1.5f, 1f, 1f, null, new[] { new WeaponBonusEffect(WeaponModifierTarget.DamageMultiplier, 1.2f) });

            Assert.AreEqual(1.7f, state.DamageMultiplier, 0.0001f);
        }

        [Test]
        public void OtherMultipliersStillMultiply()
        {
            var key = CardEffectKey.ForCardEffect(CardEffectTarget.WeaponFireIntervalMultiplier, CardEffectOperation.Multiply);

            Assert.AreEqual(CardEffectCombine.Multiply, key.Combine);
            Assert.AreEqual(0.81f, key.Apply(key.Apply(key.Identity, 0.9f), 0.9f), 0.0001f);
        }
    }
}
