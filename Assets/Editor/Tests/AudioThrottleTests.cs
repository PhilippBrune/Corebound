using Heartforge.Audio;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // STAGE_AUDIO §3.2: the per-cue throttle. Each test keys its own fresh cue, so the static table
    // carries nothing from one test to the next.
    public sealed class AudioThrottleTests
    {
        [Test]
        public void CueInsideItsWindowIsSkipped()
        {
            var cue = new object();

            Assert.IsTrue(AudioThrottle.Allow(cue, 10f, 0.08f, 0));
            Assert.IsFalse(AudioThrottle.Allow(cue, 10.05f, 0.08f, 0));
            Assert.IsTrue(AudioThrottle.Allow(cue, 10.09f, 0.08f, 0));
        }

        [Test]
        public void MaxPerSecondHolds()
        {
            var cue = new object();
            var allowed = 0;

            // Twenty deaths 0.05 s apart: six in the first second, then the next second opens again.
            for (var index = 0; index < 20; index++)
            {
                allowed += AudioThrottle.Allow(cue, 5f + index * 0.05f, 0f, 6) ? 1 : 0;
            }

            Assert.AreEqual(6, allowed);
            Assert.IsTrue(AudioThrottle.Allow(cue, 6.1f, 0f, 6));
        }

        [Test]
        public void ZeroLimitsPlayEveryTime()
        {
            var cue = new object();

            for (var index = 0; index < 50; index++)
            {
                Assert.IsTrue(AudioThrottle.Allow(cue, 1f, 0f, 0));
            }
        }

        // R2.2: the hit cue's data (0.03 s, 15 a second) turns forty hits in one frame into one play.
        [Test]
        public void HitBurstInOneFramePlaysOnce()
        {
            var cue = new object();
            var allowed = 0;

            for (var index = 0; index < 40; index++)
            {
                allowed += AudioThrottle.Allow(cue, 20f, 0.03f, 15) ? 1 : 0;
            }

            Assert.AreEqual(1, allowed);
        }

        [Test]
        public void HitCueAssetIsThrottled()
        {
            var cue = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioCueData>("Assets/ScriptableObjects/Audio/AudioCue_CombatHit.asset");

            Assert.IsNotNull(cue);
            Assert.Greater(cue.MinIntervalSeconds, 0f);
            Assert.Greater(cue.MaxPerSecond, 0);
        }

        [Test]
        public void OneShotBudgetCapsStartsPerFrame()
        {
            var budget = new OneShotBudget(4, 24);
            var allowed = 0;

            for (var index = 0; index < 10; index++)
            {
                allowed += budget.TryTake(7, 1f, 0.1f) ? 1 : 0;
            }

            Assert.AreEqual(4, allowed);
            Assert.IsTrue(budget.TryTake(8, 1.01f, 0.1f), "the next frame starts again");
        }

        [Test]
        public void OneShotBudgetCapsLiveVoicesUntilTheyEnd()
        {
            var budget = new OneShotBudget(4, 6);
            var allowed = 0;

            // One one-second clip per frame at 60 fps: six may sound, the rest wait until the first ends.
            for (var frame = 0; frame < 30; frame++)
            {
                allowed += budget.TryTake(frame, frame / 60f, 1f) ? 1 : 0;
            }

            Assert.AreEqual(6, allowed);
            Assert.AreEqual(6, budget.Live);
            Assert.IsTrue(budget.TryTake(100, 1.01f, 1f), "the first clip has ended");
        }

        [Test]
        public void StatusTicksPlayNoHitCue()
        {
            Assert.IsTrue(AudioManager.PlaysHitCue(Heartforge.Gameplay.Combat.DamageKind.Direct));
            Assert.IsTrue(AudioManager.PlaysHitCue(Heartforge.Gameplay.Combat.DamageKind.Shock));
            Assert.IsFalse(AudioManager.PlaysHitCue(Heartforge.Gameplay.Combat.DamageKind.Burn));
            Assert.IsFalse(AudioManager.PlaysHitCue(Heartforge.Gameplay.Combat.DamageKind.Freeze));
            Assert.IsFalse(AudioManager.PlaysHitCue(Heartforge.Gameplay.Combat.DamageKind.Poison));
            Assert.IsFalse(AudioManager.PlaysHitCue(Heartforge.Gameplay.Combat.DamageKind.Bleed));
        }

        [Test]
        public void SeparateCuesDoNotThrottleEachOther()
        {
            var first = new object();
            var second = new object();

            Assert.IsTrue(AudioThrottle.Allow(first, 3f, 0.15f, 0));
            Assert.IsTrue(AudioThrottle.Allow(second, 3f, 0.15f, 0));
            Assert.IsFalse(AudioThrottle.Allow(first, 3.01f, 0.15f, 0));
        }
    }
}
