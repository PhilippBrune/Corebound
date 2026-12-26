using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Coop.Online;
using Heartforge.Gameplay.Relics;
using Heartforge.SaveSystem;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-12-09, D11 / E4: after a boss every local player chooses a relic, one after another in
    // seat order, and an offer a guest has not chosen yet survives Leave run -> Continue.
    public sealed class CoopRelicChoiceTests
    {
        [Test]
        public void PlayersChooseInSeatOrder()
        {
            Assert.AreEqual(0, RelicChoicePresenter.NextChooser(new[] { true, true, true }));
            Assert.AreEqual(1, RelicChoicePresenter.NextChooser(new[] { false, true, true }));
            Assert.AreEqual(2, RelicChoicePresenter.NextChooser(new[] { false, false, true }));
            Assert.AreEqual(-1, RelicChoicePresenter.NextChooser(new[] { false, false, false }));
        }

        [Test]
        public void APlayerWithNothingOfferedIsSkipped()
        {
            // P1 holds every relic (no offer); the guests still choose.
            Assert.AreEqual(1, RelicChoicePresenter.NextChooser(new[] { false, true }));
            Assert.AreEqual(0, RelicChoicePresenter.NextChooser(new[] { true }), "solo: P1 alone");
            Assert.AreEqual(-1, RelicChoicePresenter.NextChooser(null));
        }

        [Test]
        public void ContinueSeesAGuestsUnchosenOffer()
        {
            var run = new RunSaveData();
            run.SetCoopSeats(new[] { "vanguard", "custodian" });
            run.SetCoopGuestHand(0, new[] { "Card_A", "r:relic_a" });
            Assert.IsFalse(CardService.HasSavedRelicOffer(run), "a held relic is not an offer");

            run.SetCoopGuestHand(1, new[] { "r:relic_a", "o:relic_b", "o:relic_c" });
            Assert.IsTrue(CardService.HasSavedRelicOffer(run));
        }

        // S3: online the host rolls a client's three from the ids that client sent.
        [Test]
        public void TheHostRollsAClientsOfferFromItsEligibleRelics()
        {
            var offer = NetRelics.Roll("relic_a,relic_b,relic_c,relic_d", max => 0);
            CollectionAssert.AreEqual(new[] { "relic_a", "relic_b", "relic_c" }, offer);

            CollectionAssert.AreEqual(new[] { "relic_d" }, NetRelics.Roll("relic_d", max => max - 1), "fewer eligible, fewer offered");
            Assert.IsEmpty(NetRelics.Roll(string.Empty, max => 0));
            Assert.IsEmpty(NetRelics.Roll(null, max => 0));
            CollectionAssert.AreEqual(new[] { "relic_a", "relic_b" }, NetRelics.Split("relic_a,,relic_b"));
        }

        [Test]
        public void ContinueSeesP1sUnchosenOfferSoloToo()
        {
            var run = new RunSaveData();
            Assert.IsFalse(CardService.HasSavedRelicOffer(run));
            Assert.IsFalse(CardService.HasSavedRelicOffer(null));

            run.SetPendingRelicOfferIds(new[] { "relic_a" });
            Assert.IsTrue(CardService.HasSavedRelicOffer(run));
        }
    }
}
