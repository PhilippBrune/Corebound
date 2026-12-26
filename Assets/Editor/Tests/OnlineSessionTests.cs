using System.Linq;
using System.Text;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop;
using Heartforge.Gameplay.Coop.Online;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // 0.4.4 G20: the version check, the pause for everyone, a client's damage split and drones, One Heart.
    public sealed class OnlineSessionTests
    {
        // ---- Version ----

        [Test]
        public void Payload_CarriesVersionAndKey()
        {
            var (version, key) = NetRoster.Parse(NetRoster.Payload("0.4.4", "abc123"));
            Assert.AreEqual("0.4.4", version);
            Assert.AreEqual("abc123", key);
        }

        [Test]
        public void Payload_OfAnOlderBuildOrBroken_HasNoVersion()
        {
            Assert.IsNull(NetRoster.Parse(Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef")).Version, "0.4.3 sent the key alone");
            Assert.IsNull(NetRoster.Parse(null).Version);
            Assert.IsNull(NetRoster.Parse(new byte[0]).Version);
            Assert.IsNull(NetRoster.Parse(new byte[5000]).Version);
            Assert.IsNull(NetRoster.Parse(Encoding.UTF8.GetBytes("hf1|0.4.4\n[Net] fake|key")).Version, "no line break into the log");
        }

        [Test]
        public void Refusal_NamesBothVersions_AndSurvivesAnyHostText()
        {
            var text = NetRoster.DescribeRefusal(NetRoster.OtherVersion + "9.8.7");
            StringAssert.Contains("9.8.7", text);
            StringAssert.Contains(NetRoster.Version, text);
            StringAssert.DoesNotContain("<size", NetRoster.DescribeRefusal(NetRoster.OtherVersion + "<size=99>"));
            Assert.IsNotNull(NetRoster.DescribeRefusal(NetRoster.OtherVersion), "a Steam lobby without a version");
            Assert.IsNull(NetRoster.DescribeRefusal("something else"));
        }

        // ---- Pause ----

        [Test]
        public void Pause_EndsOnceEveryoneInTheRunConfirmed()
        {
            var rule = new NetPauseRule();
            Assert.AreEqual(0, rule.Packed);
            Assert.IsTrue(rule.Open(1));
            Assert.IsFalse(rule.Open(0), "already paused");
            Assert.AreEqual(1, NetPauseRule.OpenerOf(rule.Packed));
            rule.Confirm(rule.Id, 1, true);
            Assert.IsFalse(rule.Tick(seat => seat < 2), "P1 is missing");
            Assert.IsTrue(NetPauseRule.ReadyIn(rule.Packed, 1));
            Assert.IsFalse(NetPauseRule.ReadyIn(rule.Packed, 0));
            rule.Confirm(rule.Id, 0, true);
            Assert.IsTrue(rule.Tick(seat => seat < 2));
            Assert.AreEqual(0, rule.Packed);
        }

        [Test]
        public void Pause_ALeavingSeatNoLongerCounts_AndItsConfirmIsDropped()
        {
            var rule = new NetPauseRule();
            rule.Open(2);
            rule.Confirm(rule.Id, 2, true);
            Assert.IsFalse(rule.Tick(seat => seat == 0), "P3 left, P1 has not confirmed");
            Assert.IsFalse(rule.Tick(seat => seat != 1), "someone is back on P3's seat");
            rule.Confirm(rule.Id, 0, true);
            Assert.IsFalse(rule.Tick(seat => seat != 1), "whoever rejoined confirms anew");
            Assert.IsTrue(rule.Tick(seat => seat == 0), "gone again: P1 alone is enough");
        }

        [Test]
        public void Pause_ALateConfirmDoesNotCountForTheNextPause()
        {
            var rule = new NetPauseRule();
            rule.Open(0);
            var old = rule.Id;
            rule.Close();
            rule.Open(0);
            Assert.IsFalse(rule.Confirm(old, 1, true));
            Assert.IsFalse(NetPauseRule.ReadyIn(rule.Packed, 1));
            Assert.AreEqual(rule.Id, NetPauseRule.IdOf(rule.Packed));
            Assert.AreNotEqual(old, rule.Id);
        }

        // ---- A client's damage split ----

        [Test]
        public void SeatSplit_ReachesTheClientAsItsOwnLines()
        {
            RunDamageLedger.Begin();

            try
            {
                Record(10f, "weapon_rapid", 0, 0, DamageKind.Direct);
                Record(4f, "weapon_cryo", 1, 1, DamageKind.Direct);
                Record(2f, "weapon_cryo", 1, 1, DamageKind.Burn);
                Record(3f, "sentry_drone", -1, 1, DamageKind.Direct);
                Record(7f, "sentry_drone", -1, 0, DamageKind.Direct);
                Assert.AreEqual(10f, RunDamageLedger.DroneTotal, 0.001f, "the host's page keeps one drones line");
                var split = RunDamageLedger.SeatSplit(1, out var weapons);

                Assert.IsTrue(RunDamageLedger.ReceiveOwn(split, weapons));
                var lines = RunDamageLedger.Lines(null);
                Assert.AreEqual(2, lines.Count);
                Assert.AreEqual(0, lines[0].Seat);
                StringAssert.EndsWith("weapon_cryo", lines[0].Label);
                Assert.AreEqual(6f, lines[0].Amount, 0.001f);
                Assert.AreEqual(2f, lines[0].Parts[(int)RunDamageLedger.Part.Burn], 0.001f);
                Assert.AreEqual(3f, lines[1].Amount, 0.001f, "its own drones");
                Assert.AreEqual(1, RunDamageLedger.SeatCount(lines));
            }
            finally
            {
                RunDamageLedger.Begin();
            }
        }

        [Test]
        public void ABrokenSplit_ChangesNothing()
        {
            RunDamageLedger.Begin();

            try
            {
                Record(10f, "weapon_rapid", 0, 0, DamageKind.Direct);
                var split = new float[RunDamageLedger.SeatSplitLength];
                Assert.IsFalse(RunDamageLedger.ReceiveOwn(null, ",,,,,"));
                Assert.IsFalse(RunDamageLedger.ReceiveOwn(new float[3], ",,,,,"));
                Assert.IsFalse(RunDamageLedger.ReceiveOwn(split, "weapon_rapid"));
                split[0] = float.NaN;
                Assert.IsFalse(RunDamageLedger.ReceiveOwn(split, ",,,,,"));
                split[0] = -1f;
                Assert.IsFalse(RunDamageLedger.ReceiveOwn(split, ",,,,,"));
                Assert.AreEqual(10f, RunDamageLedger.Total, 0.001f);
            }
            finally
            {
                RunDamageLedger.Begin();
            }
        }

        private static void Record(float amount, string source, int slot, int seat, DamageKind kind)
        {
            RunDamageLedger.Record(new DamageEventArgs(null, null, new DamageContext(DamageSourceType.Player, kind, amount, Vector2.zero, Vector2.right,
                null, false, source, CombatHitEffects.None, slot, 0f, 0, seat), 0f));
        }

        // ---- Drones ----

        [Test]
        public void Drones_AimAtTheHostsEnemiesOnAClient_ButNotAtAnythingElse()
        {
            var copy = new GameObject("NetEnemyTest");
            var wall = new GameObject("WallTest");

            try
            {
                copy.AddComponent<NetEnemy>();
                Assert.IsTrue(PlayerSupportEffects.IsDroneTarget(copy));
                Assert.IsFalse(PlayerSupportEffects.IsDroneTarget(wall));
                Assert.IsFalse(PlayerSupportEffects.IsDroneTarget(null));
            }
            finally
            {
                Object.DestroyImmediate(copy);
                Object.DestroyImmediate(wall);
            }
        }

        // ---- Towers ----

        [Test]
        public void OnlyATowerSurgeOutage_CanBeRestarted_OnHostAndClient()
        {
            var tower = new GameObject("Tower").AddComponent<Heartforge.Gameplay.Towers.TowerRuntimeController>();

            try
            {
                tower.TakeOffline(4f, false);
                Assert.IsTrue(tower.IsOffline);
                Assert.IsFalse(tower.IsRestartable, "a Saboteur's outage");

                tower.TakeOffline(4f, true);
                tower.TakeOffline(4f, false);
                Assert.IsTrue(tower.IsRestartable, "a Saboteur does not lock a surged tower");

                tower.Restart();
                Assert.IsFalse(tower.IsRestartable);
            }
            finally
            {
                Object.DestroyImmediate(tower.gameObject);
            }

            var parse = typeof(Heartforge.Gameplay.Towers.TowerService).GetMethod("ParseBoardEntry", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

            foreach (var (entry, offline, restartable) in new[] { ("t:1", false, false), ("t:1:off", true, false), ("t:1:surge", true, true) })
            {
                var values = new object[] { entry, null, null, null, null };
                parse.Invoke(null, values);
                Assert.AreEqual(offline, values[3], entry);
                Assert.AreEqual(restartable, values[4], entry);
            }
        }

        // ---- One Heart ----

        [Test]
        public void OneHeart_TicksHitsAndHealsShareOnePool()
        {
            // Three players with 10 each: a hit of 3, then a burn tick of 1.5 on one of them.
            var max = new[] { 10f, 10f, 10f };
            var share = CoopRules.OneHeartShare(30f, max.Sum(), 3f);
            Assert.AreEqual(0.9f, share, 0.001f);
            share = CoopRules.OneHeartShare(max.Sum(value => value * share), max.Sum(), 1.5f);
            Assert.AreEqual(0.85f, share, 0.001f, "the tick lowers everyone, not one player by 15 %");

            // One player heals 3: the pool gains it.
            Assert.AreEqual(0.95f, CoopRules.OneHeartShare(25.5f + 3f, 30f, 0f), 0.001f);
            Assert.AreEqual(0f, CoopRules.OneHeartShare(2f, 30f, 5f), "empty: everyone falls");
        }

        [Test]
        public void OneHeart_TheSharedHealthKeepsAHitPlayersGraceTime()
        {
            var runtime = new PlayerCombatRuntime(10f);
            runtime.GrantInvulnerability(0.35f);
            runtime.SetHealthShare(0.6f);
            Assert.AreEqual(6f, runtime.CurrentHealth, 0.001f);
            Assert.IsTrue(runtime.IsInvulnerable);
        }
    }
}
