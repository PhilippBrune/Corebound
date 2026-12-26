using System.IO;
using Heartforge.Audio;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // STAGE_AUDIO §3.1: Calm and Combat per stage, the shared loops as fallback, the boss clip untouched.
    public sealed class MusicClipRulesTests
    {
        private AudioClip _shared;
        private AudioClip _stage2;
        private AudioClip _stage3;

        [SetUp]
        public void SetUp()
        {
            _shared = AudioClip.Create("shared", 1, 1, 44100, false);
            _stage2 = AudioClip.Create("stage2", 1, 1, 44100, false);
            _stage3 = AudioClip.Create("stage3", 1, 1, 44100, false);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_shared);
            Object.DestroyImmediate(_stage2);
            Object.DestroyImmediate(_stage3);
        }

        private AudioClip[] StageClips()
        {
            return new[] { null, _stage2, _stage3, null, null };
        }

        [Test]
        public void StageClipWinsOverShared()
        {
            Assert.AreSame(_stage2, MusicClipRules.Pick(MusicState.Calm, 2, StageClips(), _shared));
            Assert.AreSame(_stage3, MusicClipRules.Pick(MusicState.Combat, 3, StageClips(), _shared));
        }

        [Test]
        public void EmptyStageSlotFallsBackToShared()
        {
            Assert.AreSame(_shared, MusicClipRules.Pick(MusicState.Calm, 1, StageClips(), _shared));
            Assert.AreSame(_shared, MusicClipRules.Pick(MusicState.Combat, 4, StageClips(), _shared));
            Assert.AreSame(_shared, MusicClipRules.Pick(MusicState.Calm, 0, StageClips(), _shared), "the menu has no stage");
            Assert.AreSame(_shared, MusicClipRules.Pick(MusicState.Calm, 9, StageClips(), _shared));
            Assert.AreSame(_shared, MusicClipRules.Pick(MusicState.Calm, 2, null, _shared));
        }

        [Test]
        public void BossKeepsItsStageClip()
        {
            Assert.AreSame(_shared, MusicClipRules.Pick(MusicState.Boss, 2, StageClips(), _shared));
        }

        // Stage completed -> Calm, then the next stage's intermission -> Calm again: the clip differs,
        // which is what MusicStateController.SwitchToState compares before it returns early.
        [Test]
        public void NewStageSameStateStillSwitches()
        {
            var finished = MusicClipRules.Pick(MusicState.Calm, 2, StageClips(), _shared);
            var next = MusicClipRules.Pick(MusicState.Calm, 3, StageClips(), _shared);

            Assert.AreNotSame(finished, next);
        }

        [Test]
        public void EveryStageLoopIsNamedRight()
        {
            const string folder = "Assets/Audio/Music";

            foreach (var state in new[] { "calm", "combat" })
            {
                for (var stage = 2; stage <= 5; stage++)
                {
                    var path = folder + "/music_" + state + "_stage" + stage + "_loop.mp3";
                    Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(path), path);
                }
            }

            Assert.IsEmpty(Directory.GetFiles(folder, "*.mp3.mp3*"), "a doubled extension is left");
        }
    }
}
