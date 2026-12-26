using System.Collections.Generic;
using System.Reflection;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Waves;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Heartforge.Editor.Tests
{
    // R1.5 (PLAYTEST_2026-12-22): the Stage 1 boss fell and the Core fell after it, failing a won run. Enemies hurt the
    // Core only while a wave or a boss is fought. Drives the real Core receiver against a WaveManager whose state is
    // set by reflection (no OnEnable in Edit Mode). R3.2: the boss that ends the run offers no card.
    public sealed class CoreShelterTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;

        private readonly List<Object> _created = new List<Object>();
        private WaveManager _waves;
        private CombatHitReceiver _core;
        private bool _godModeWas;

        [SetUp]
        public void SetUp()
        {
            // A god-mode probe leaves the flag on until the next script reload; these tests need the Core mortal.
            _godModeWas = DebugGodMode.IsEnabled;
            DebugGodMode.SetEnabled(false);

            _waves = Track(new GameObject("CoreShelterTests_Waves")).AddComponent<WaveManager>();
            typeof(WaveManager).GetField("s_live", PrivateStatic).SetValue(null, _waves);
            _core = Track(new GameObject(CombatHitReceiver.CoreAnchorObjectName)).AddComponent<CombatHitReceiver>();
            _core.InitializeRuntime(Track(ScriptableObject.CreateInstance<CombatTargetData>()), null, null);
        }

        [TearDown]
        public void TearDown()
        {
            typeof(WaveManager).GetField("s_live", PrivateStatic).SetValue(null, null);
            DebugGodMode.SetEnabled(_godModeWas);

            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void EnemyHitOnTheCoreLandsOnlyInAFight()
        {
            foreach (WaveState state in System.Enum.GetValues(typeof(WaveState)))
            {
                _core.RestoreHealthNormalized(1f);
                SetState(state);
                _core.ReceiveHit(null, Hit(DamageSourceType.Enemy, 3f));
                var landed = _core.CurrentHealthNormalized < 1f;
                Assert.AreEqual(state == WaveState.Combat || state == WaveState.BossCombat, landed, state.ToString());
            }
        }

        [Test]
        public void LethalEnemyHitAfterTheBossLeavesTheCoreStanding()
        {
            SetState(WaveState.Reward);
            _core.ReceiveHit(null, Hit(DamageSourceType.Enemy, 1000f));
            Assert.IsTrue(_core.IsAlive);
            Assert.AreEqual(1f, _core.CurrentHealthNormalized, 1e-4f);
        }

        // The online follower's mirror of the host's lost run uses the Core source, so it still ends the run between fights.
        [Test]
        public void HostMirrorKillIsNotAnEnemyHit()
        {
            Assert.IsFalse(CombatHitReceiver.CoreIgnores(true, DamageSourceType.Core, true));
            Assert.IsFalse(CombatHitReceiver.CoreIgnores(false, DamageSourceType.Enemy, true));
            Assert.IsTrue(CombatHitReceiver.CoreIgnores(true, DamageSourceType.Enemy, true));
        }

        [Test]
        public void OnlyTheBossThatEndsTheRunSkipsTheCard()
        {
            Assert.IsFalse(WaveManager.BossOffersCard(false, false, true), "last stage");
            Assert.IsTrue(WaveManager.BossOffersCard(false, false, false), "earlier stage");
            Assert.IsTrue(WaveManager.BossOffersCard(false, true, true), "Endless");
            Assert.IsTrue(WaveManager.BossOffersCard(true, false, true), "guided run");
        }

        private void SetState(WaveState state)
        {
            typeof(WaveManager).GetField("_state", Private).SetValue(_waves, state);
        }

        private static DamageContext Hit(DamageSourceType source, float amount)
        {
            return new DamageContext(source, DamageKind.Direct, amount, Vector2.zero, Vector2.zero, null);
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created is Component component ? component.gameObject : created);
            return created;
        }
    }
}
