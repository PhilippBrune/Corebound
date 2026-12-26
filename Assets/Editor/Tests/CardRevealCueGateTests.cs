using Heartforge.Gameplay.Cards;
using Heartforge.UI.Cards;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-09 R2: co-op bands rang the same reveal cue up to three times at once; solo must
    // sound as before.
    public sealed class CardRevealCueGateTests
    {
        private static readonly object RareCue = new object();
        private static readonly object LegendaryCue = new object();

        [Test]
        public void SameCue_InTheSameMoment_Stacks()
        {
            Assert.IsTrue(CardFaceView.StacksOnLastReveal(RareCue, 10f, RareCue, 10f));
            Assert.IsTrue(CardFaceView.StacksOnLastReveal(RareCue, 10.017f, RareCue, 10f));
        }

        [Test]
        public void OtherCue_LaterCue_NewSession_DoNotStack()
        {
            Assert.IsFalse(CardFaceView.StacksOnLastReveal(LegendaryCue, 10f, RareCue, 10f));
            Assert.IsFalse(CardFaceView.StacksOnLastReveal(RareCue, 10.09f, RareCue, 10f));
            Assert.IsFalse(CardFaceView.StacksOnLastReveal(RareCue, 0.1f, RareCue, 500f));
            Assert.IsFalse(CardFaceView.StacksOnLastReveal(null, 10f, null, 10f));
        }

        // The gate only holds while solo's same-cue reveals stay a full slot step (0.12 s) apart; a
        // RevealDelay change that brings them closer would start silencing solo cards.
        [Test]
        public void SoloSlots_SameCueReveals_StayClearOfTheGate()
        {
            for (var a = 0; a < 3; a++)
            {
                for (var b = a + 1; b < 3; b++)
                {
                    for (var rarity = CardRarity.Rare; rarity <= CardRarity.Legendary; rarity++)
                    {
                        for (var other = CardRarity.Rare; other <= CardRarity.Legendary; other++)
                        {
                            if ((rarity == CardRarity.Legendary) != (other == CardRarity.Legendary))
                            {
                                continue;
                            }

                            var gap = System.Math.Abs(CardFaceView.RevealDelay(b, other) - CardFaceView.RevealDelay(a, rarity));
                            Assert.GreaterOrEqual(gap, 0.119f, "slots " + a + "/" + b + " " + rarity + "/" + other);
                        }
                    }
                }
            }
        }
    }
}
