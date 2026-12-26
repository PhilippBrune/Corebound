using System.Collections.Generic;
using System.Reflection;
using Heartforge.Gameplay.Combat;
using Heartforge.SaveSystem;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Heartforge.Editor.Tests
{
    // R1.6 (PLAYTEST_2026-12-22): a lost run's save was cleared, then a hit in the beat before the run-end
    // screen wrote it back as active, and the main menu offered Continue. Drives the real
    // RunPersistenceController (no OnEnable in Edit Mode, so it is called by reflection) on an in-memory save.
    public sealed class RunSaveAfterEndTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        private readonly List<Object> _created = new List<Object>();
        private TowerUpgradeSaveTests.FakeSaveManager _save;
        private RunPersistenceController _controller;
        private PlayerCombatController _player;

        [SetUp]
        public void SetUp()
        {
            _save = Track(ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>());
            _player = Track(new GameObject("RunSaveAfterEndTests_Player")).AddComponent<PlayerCombatController>();
            var core = Track(new GameObject("RunSaveAfterEndTests_Core")).AddComponent<CombatHitReceiver>();
            _controller = Track(new GameObject("RunSaveAfterEndTests_Controller")).AddComponent<RunPersistenceController>();
            SetField("_saveManagerSource", _save);
            SetField("_playerCombatController", _player);
            SetField("_checkpointData", Track(ScriptableObject.CreateInstance<RunProgressionCheckpointData>()));
            _controller.SetCoreHitReceiver(core);
        }

        [TearDown]
        public void TearDown()
        {
            Call("OnDisable");

            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void HitAfterTheRunSaveWasCleared_LeavesItInactive()
        {
            Call("OnEnable");
            HitPlayer();
            Assert.IsTrue(_save.Run.HasActiveRun, "a hit in a living run keeps its save (Continue after a quit)");

            _save.ClearRunSaveData();
            HitPlayer();

            Assert.IsFalse(_save.Run.HasActiveRun);
        }

        [Test]
        public void HitAfterAContinuedRunWasCleared_LeavesItInactive()
        {
            _save.Run = JsonUtility.FromJson<RunSaveData>("{\"_saveFormatVersion\":2,\"_hasActiveRun\":true,\"_stageIndex\":2,\"_waveIndex\":3}");
            Call("OnEnable");

            _save.ClearRunSaveData();
            HitPlayer();

            Assert.IsFalse(_save.Run.HasActiveRun);
        }

        private void HitPlayer()
        {
            var hit = new DamageEventArgs(null, _player.gameObject, new DamageContext(DamageSourceType.Enemy, default, 1f, Vector2.zero, Vector2.down, null), 0.9f);
            typeof(RunPersistenceController).GetMethod("OnDamageTaken", Private).Invoke(_controller, new object[] { hit });
        }

        private void Call(string method)
        {
            if (_controller != null)
            {
                typeof(RunPersistenceController).GetMethod(method, Private).Invoke(_controller, null);
            }
        }

        private void SetField(string name, object value)
        {
            typeof(RunPersistenceController).GetField(name, Private).SetValue(_controller, value);
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
