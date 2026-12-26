using System.Linq;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop.Online;
using Heartforge.UI;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-12-09, C2: the run-end damage split booked every status tick and the Core's
    // shockwave as the weapons'. A tick now carries whoever started the status, and the shockwave
    // has its own "Core" line.
    public sealed class DamageLedgerAttributionTests
    {
        [SetUp]
        public void ClearLedger()
        {
            RunDamageLedger.Begin();
        }

        [TearDown]
        public void LeaveLedgerEmpty()
        {
            RunDamageLedger.Begin();
        }

        [Test]
        public void TowerAppliedBurnTickCountsForThatTower()
        {
            var towerHit = new DamageContext(DamageSourceType.Tower, DamageKind.Direct, 10f, Vector2.zero, Vector2.right,
                StatusEffectType.Burn, false, "tower_flame", CombatHitEffects.None, 2);
            var tick = CombatHitReceiver.StatusTickContext(towerHit, DamageKind.Burn, 4f, Vector2.zero, "weapon_rapid", 0);

            Assert.AreEqual(DamageSourceType.Tower, tick.SourceType);
            Assert.AreEqual(2, tick.SourceSlot);
            Assert.AreEqual("tower_flame", tick.SourceId);

            RunDamageLedger.Record(new DamageEventArgs(null, null, towerHit, 0f));
            RunDamageLedger.Record(new DamageEventArgs(null, null, tick, 0f));
            var lines = RunDamageLedger.Lines(null);

            Assert.AreEqual(1, lines.Count);
            Assert.IsTrue(lines[0].IsTower);
            Assert.AreEqual(14f, lines[0].Amount, 0.001f);
            StringAssert.EndsWith("#3", lines[0].Label);
        }

        [Test]
        public void PlayerAppliedPoisonTickCountsForItsSlot()
        {
            var weaponHit = new DamageContext(DamageSourceType.Player, DamageKind.Direct, 6f, Vector2.zero, Vector2.right,
                StatusEffectType.Poison, false, "weapon_spread", CombatHitEffects.None, 1);
            var tick = CombatHitReceiver.StatusTickContext(weaponHit, DamageKind.Poison, 3f, Vector2.zero, "weapon_rapid", 0);

            RunDamageLedger.Record(new DamageEventArgs(null, null, tick, 0f));
            var lines = RunDamageLedger.Lines(null);

            Assert.AreEqual(1, lines.Count);
            Assert.IsFalse(lines[0].IsTower);
            StringAssert.EndsWith("weapon_spread", lines[0].Label);
        }

        [Test]
        public void ArenaStatusTickStaysWithTheLastWeaponUnslotted()
        {
            var tick = CombatHitReceiver.StatusTickContext(null, DamageKind.Burn, 2f, Vector2.zero, "weapon_rapid", 7);

            Assert.AreEqual(DamageSourceType.Player, tick.SourceType);
            Assert.AreEqual(-1, tick.SourceSlot);
            Assert.AreEqual("weapon_rapid", tick.SourceId);
            Assert.AreEqual(7ul, tick.RemoteOwner);
        }

        [Test]
        public void CorePulseHasItsOwnLine()
        {
            var pulse = new DamageContext(DamageSourceType.Player, DamageKind.Direct, 5f, Vector2.zero, Vector2.right,
                null, false, "core_guard_pulse", CombatHitEffects.None, RunDamageLedger.CoreSlot);

            RunDamageLedger.Record(new DamageEventArgs(null, null, pulse, 0f));
            var lines = RunDamageLedger.Lines(null);

            Assert.AreEqual(1, lines.Count);
            Assert.IsFalse(lines[0].IsTower);
            Assert.AreEqual(LocalizationService.Resolve("Core", "Kern"), lines[0].Label);
            Assert.AreEqual(5f, RunDamageLedger.Total, 0.001f);
        }

        private static DamageContext SlotHit(float amount, string weapon, int slot, int seat)
        {
            return new DamageContext(DamageSourceType.Player, DamageKind.Direct, amount, Vector2.zero, Vector2.right,
                null, false, weapon, CombatHitEffects.None, slot, 0f, 0, seat);
        }

        // PLAYTEST_2026-12-17 T13: every seat's slot 0 added into one line, named after the last to hit.
        [Test]
        public void TwoSeatsFiringSlotZero_KeepTheirOwnTotalsAndWeapons()
        {
            RunDamageLedger.Record(new DamageEventArgs(null, null, SlotHit(10f, "weapon_rapid", 0, 0), 0f));
            RunDamageLedger.Record(new DamageEventArgs(null, null, SlotHit(4f, "weapon_cryo", 0, 1), 0f));
            RunDamageLedger.Record(new DamageEventArgs(null, null, SlotHit(3f, "weapon_rapid", 0, 0), 0f));
            var lines = RunDamageLedger.Lines(null);

            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual(0, lines[0].Seat);
            Assert.AreEqual(13f, lines[0].Amount, 0.001f);
            StringAssert.EndsWith("weapon_rapid", lines[0].Label);
            Assert.AreEqual(1, lines[1].Seat);
            Assert.AreEqual(4f, lines[1].Amount, 0.001f);
            StringAssert.EndsWith("weapon_cryo", lines[1].Label);
            StringAssert.StartsWith(LocalizationService.Resolve("Slot ", "Platz ") + "1", lines[1].Label);
        }

        [Test]
        public void StatusTickKeepsTheSeatThatStartedIt()
        {
            var tick = CombatHitReceiver.StatusTickContext(SlotHit(6f, "weapon_scorcher", 2, 2), DamageKind.Burn, 3f, Vector2.zero, "weapon_rapid", 0);

            RunDamageLedger.Record(new DamageEventArgs(null, null, tick, 0f));
            var lines = RunDamageLedger.Lines(null);

            Assert.AreEqual(1, lines.Count);
            Assert.AreEqual(2, lines[0].Seat);
            StringAssert.EndsWith("weapon_scorcher", lines[0].Label);
        }

        // 0.4.3 N1: online the host booked a friend's hits into P1's rows.
        [Test]
        public void OnlineFriendsShot_LandsInTheFriendsSeat_WithItsWeaponAndType()
        {
            var shot = new NetShot { Amount = 6f, SourceId = "weapon_scorcher", Status = (sbyte)StatusEffectType.Burn };
            var hit = NetShots.ContextFor(shot, 1, 1);
            shot.Flags = 4; // NetShots.CriticalFlag
            var crit = NetShots.ContextFor(shot, 1, 1);
            var tick = CombatHitReceiver.StatusTickContext(hit, DamageKind.Burn, 2f, Vector2.zero, "weapon_rapid", 0);

            foreach (var context in new[] { SlotHit(10f, "weapon_rapid", 0, 0), hit, crit.WithHitPoint(Vector2.one), tick })
            {
                RunDamageLedger.Record(new DamageEventArgs(null, null, context, 0f));
            }

            var lines = RunDamageLedger.Lines(null);

            Assert.AreEqual(2ul, hit.RemoteOwner, "kill credit still goes to client 1");
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual(0, lines[0].Seat);
            Assert.AreEqual(10f, lines[0].Amount, 0.001f);
            StringAssert.EndsWith("weapon_rapid", lines[0].Label);
            Assert.AreEqual(1, lines[1].Seat);
            StringAssert.EndsWith("weapon_scorcher", lines[1].Label);
            Assert.AreEqual(6f, Part(lines[1], RunDamageLedger.Part.Hit), 0.001f);
            Assert.AreEqual(6f, Part(lines[1], RunDamageLedger.Part.Crit), 0.001f);
            Assert.AreEqual(2f, Part(lines[1], RunDamageLedger.Part.Burn), 0.001f);
            Assert.AreEqual(2, RunDamageLedger.SeatCount(lines), "the friend gets a column");
        }

        [Test]
        public void OnlineShotWithAnImpossibleSlot_IsBookedToTheSharedCardsLine()
        {
            foreach (var slot in new sbyte[] { RunDamageLedger.CoreSlot, -100, RunDamageLedger.SlotCount, sbyte.MaxValue })
            {
                Assert.AreEqual(-1, NetShots.ContextFor(new NetShot { Amount = 1f, Slot = slot }, 1, 1).SourceSlot, "slot " + slot);
            }

            RunDamageLedger.Record(new DamageEventArgs(null, null, NetShots.ContextFor(new NetShot { Amount = 1f, Slot = RunDamageLedger.CoreSlot }, 1, 1), 0f));
            var lines = RunDamageLedger.Lines(null);

            Assert.AreEqual(1, lines.Count);
            Assert.AreEqual(LocalizationService.Resolve("Card and team effects", "Karten- und Teameffekte"), lines[0].Label);
            Assert.AreEqual(1, RunDamageLedger.SeatCount(lines));
        }

        [Test]
        public void NonPlayerSources_StayInTheSharedBlock_WhoeverFired()
        {
            var tower = new DamageContext(DamageSourceType.Tower, DamageKind.Direct, 5f, Vector2.zero, Vector2.right,
                null, false, "tower_ballista", CombatHitEffects.None, 0);
            var drone = new DamageContext(DamageSourceType.Player, DamageKind.Direct, 2f, Vector2.zero, Vector2.right,
                null, false, "sentry_drone", CombatHitEffects.None, -1, 0f, 0, 1);
            var card = new DamageContext(DamageSourceType.Player, DamageKind.Burn, 1f, Vector2.zero, Vector2.right,
                null, false, "team_tether", CombatHitEffects.None, -1, 0f, 0, 2);
            var core = new DamageContext(DamageSourceType.Player, DamageKind.Direct, 7f, Vector2.zero, Vector2.right,
                null, false, "core_guard_pulse", CombatHitEffects.None, RunDamageLedger.CoreSlot, 0f, 0, 1);

            foreach (var context in new[] { tower, drone, card, core })
            {
                RunDamageLedger.Record(new DamageEventArgs(null, null, context, 0f));
            }

            var lines = RunDamageLedger.Lines(null);

            Assert.AreEqual(4, lines.Count);

            foreach (var line in lines)
            {
                Assert.AreEqual(-1, line.Seat, line.Label);
            }

            Assert.AreEqual(15f, RunDamageLedger.Total, 0.001f);
        }

        // Solo: one seat, the lines and totals as before T13 (slot order, "Slot N · weapon", the sum).
        [Test]
        public void Solo_LinesAndTotalsAsBefore()
        {
            RunDamageLedger.Record(new DamageEventArgs(null, null, SlotHit(8f, "weapon_spread", 1, 0), 0f));
            RunDamageLedger.Record(new DamageEventArgs(null, null, SlotHit(5f, "weapon_rapid", 0, 0), 0f));
            RunDamageLedger.Record(new DamageEventArgs(null, null, SlotHit(2f, "weapon_rapid", 0, 0), 0f));
            var lines = RunDamageLedger.Lines(id => id.ToUpperInvariant());

            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual(LocalizationService.Resolve("Slot ", "Platz ") + "1  ·  WEAPON_RAPID", lines[0].Label);
            Assert.AreEqual(7f, lines[0].Amount, 0.001f);
            Assert.AreEqual(LocalizationService.Resolve("Slot ", "Platz ") + "2  ·  WEAPON_SPREAD", lines[1].Label);
            Assert.AreEqual(8f, lines[1].Amount, 0.001f);
            Assert.AreEqual(15f, RunDamageLedger.Total, 0.001f);
        }

        private static float Part(RunDamageLedger.Line line, RunDamageLedger.Part part)
        {
            return line.Parts[(int)part];
        }

        // R2.9 (E11 option B): each kind in its own part, a critical hit whole in Crit, ticks and arcs in their status's.
        [Test]
        public void Split_PutsEachKindInItsPart_AndCritHitsWhole()
        {
            var hit = SlotHit(10f, "weapon_scorcher", 0, 0);
            var crit = new DamageContext(DamageSourceType.Player, DamageKind.Direct, 25f, Vector2.zero, Vector2.right,
                null, true, "weapon_scorcher", CombatHitEffects.None, 0);
            var frozenCrit = new DamageContext(DamageSourceType.Player, DamageKind.Direct, 4f, Vector2.zero, Vector2.right,
                null, false, "weapon_scorcher", CombatHitEffects.None, 0, 2f).AsFrozenCrit();
            var arc = new DamageContext(DamageSourceType.Player, DamageKind.Shock, 3f, Vector2.zero, Vector2.right,
                null, false, "weapon_scorcher", CombatHitEffects.None, 0);
            var contexts = new[]
            {
                hit, crit, frozenCrit, arc,
                CombatHitReceiver.StatusTickContext(hit, DamageKind.Burn, 2f, Vector2.zero, null, 0),
                CombatHitReceiver.StatusTickContext(crit, DamageKind.Poison, 1f, Vector2.zero, null, 0),
                CombatHitReceiver.StatusTickContext(hit, DamageKind.Bleed, 5f, Vector2.zero, null, 0),
                CombatHitReceiver.StatusTickContext(hit, DamageKind.Freeze, 0.5f, Vector2.zero, null, 0),
            };

            foreach (var context in contexts)
            {
                RunDamageLedger.Record(new DamageEventArgs(null, null, context, 0f));
            }

            var lines = RunDamageLedger.Lines(null);

            Assert.AreEqual(1, lines.Count);
            var line = lines[0];
            Assert.AreEqual(10.5f, Part(line, RunDamageLedger.Part.Hit), 0.001f, "the Freeze-kind tick counts as a hit");
            Assert.AreEqual(33f, Part(line, RunDamageLedger.Part.Crit), 0.001f, "the crit and the frozen crit, whole");
            Assert.AreEqual(2f, Part(line, RunDamageLedger.Part.Burn), 0.001f);
            Assert.AreEqual(1f, Part(line, RunDamageLedger.Part.Poison), 0.001f, "a tick from a crit's poison is Poison");
            Assert.AreEqual(5f, Part(line, RunDamageLedger.Part.Bleed), 0.001f);
            Assert.AreEqual(3f, Part(line, RunDamageLedger.Part.Shock), 0.001f);
            Assert.AreEqual(line.Amount, line.Parts.Sum(), 0.001f, "the parts add up to the line");
        }

        // A tower's burn ticks land in that tower's Burn part, a seat's in its own slot; shared lines split too.
        [Test]
        public void Split_StatusTicksLandWithTheirSource()
        {
            var towerHit = new DamageContext(DamageSourceType.Tower, DamageKind.Direct, 10f, Vector2.zero, Vector2.right,
                StatusEffectType.Burn, false, "tower_flame", CombatHitEffects.None, 2);
            RunDamageLedger.Record(new DamageEventArgs(null, null, towerHit, 0f));
            RunDamageLedger.Record(new DamageEventArgs(null, null, CombatHitReceiver.StatusTickContext(towerHit, DamageKind.Burn, 4f, Vector2.zero, "weapon_rapid", 0), 0f));
            RunDamageLedger.Record(new DamageEventArgs(null, null,
                CombatHitReceiver.StatusTickContext(SlotHit(6f, "weapon_shredder", 1, 2), DamageKind.Bleed, 3f, Vector2.zero, "weapon_rapid", 0), 0f));
            RunDamageLedger.Record(new DamageEventArgs(null, null, new DamageContext(DamageSourceType.Player, DamageKind.Burn, 1f, Vector2.zero,
                Vector2.right, null, false, "team_tether", CombatHitEffects.None), 0f));
            var lines = RunDamageLedger.Lines(null);

            Assert.AreEqual(3, lines.Count);
            Assert.AreEqual(2, lines[0].Seat);
            Assert.AreEqual(3f, Part(lines[0], RunDamageLedger.Part.Bleed), 0.001f);
            Assert.AreEqual(1f, Part(lines[1], RunDamageLedger.Part.Burn), 0.001f, "the card line");
            Assert.IsTrue(lines[2].IsTower);
            Assert.AreEqual(10f, Part(lines[2], RunDamageLedger.Part.Hit), 0.001f);
            Assert.AreEqual(4f, Part(lines[2], RunDamageLedger.Part.Burn), 0.001f);
        }

        // A line built without a split (a caller from before R2.9) still carries its total and an empty split; a new run starts clean.
        [Test]
        public void Split_LineWithoutParts_KeepsItsTotal_AndBeginClears()
        {
            var old = new RunDamageLedger.Line("Slot 1", 12f, false, 0);

            Assert.AreEqual(12f, old.Amount, 0.001f);
            Assert.AreEqual(RunDamageLedger.PartCount, old.Parts.Length);
            Assert.AreEqual(0f, old.Parts.Sum(), 0.001f);

            RunDamageLedger.Record(new DamageEventArgs(null, null, SlotHit(8f, "weapon_rapid", 0, 0), 0f));
            RunDamageLedger.Begin();
            RunDamageLedger.Record(new DamageEventArgs(null, null, SlotHit(2f, "weapon_rapid", 0, 0), 0f));

            Assert.AreEqual(2f, Part(RunDamageLedger.Lines(null)[0], RunDamageLedger.Part.Hit), 0.001f);
        }
    }
}
