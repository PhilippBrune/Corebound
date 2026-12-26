using System.Collections.Generic;
using Heartforge.Audio;
using Heartforge.Gameplay.Arena;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-17 T3/T5: any living player claims the Salvage Cache (the nearest in the radius), and
    // ArenaObjectiveService gives the timed buff to that player; its spawn cue is loud and never throttled.
    public sealed class ArenaObjectiveClaimTests
    {
        private const float Radius = 0.75f;

        [Test]
        public void NearestLivingPlayerInTheRadius_Claims()
        {
            // P1 far away, P2 inside at 0.6, P3 inside at 0.3: P3 claims, so P3 gets the buff.
            var positions = new List<Vector2> { new Vector2(5f, 0f), new Vector2(0.6f, 0f), new Vector2(0f, 0.3f) };
            var alive = new List<bool> { true, true, true };

            Assert.AreEqual(2, ArenaObjectiveRuntime.ClaimerIndex(positions, alive, Vector2.zero, Radius));
        }

        [Test]
        public void DownedPlayer_DoesNotClaim_EvenStandingOnIt()
        {
            var positions = new List<Vector2> { new Vector2(5f, 0f), Vector2.zero, new Vector2(0.5f, 0f) };
            var alive = new List<bool> { true, false, true };

            Assert.AreEqual(2, ArenaObjectiveRuntime.ClaimerIndex(positions, alive, Vector2.zero, Radius), "the living P3, not the downed P2");

            alive[2] = false;
            Assert.AreEqual(-1, ArenaObjectiveRuntime.ClaimerIndex(positions, alive, Vector2.zero, Radius), "nobody living inside");
        }

        [Test]
        public void NobodyInTheRadius_NoClaim()
        {
            var positions = new List<Vector2> { new Vector2(0.76f, 0f) };

            Assert.AreEqual(-1, ArenaObjectiveRuntime.ClaimerIndex(positions, new List<bool> { true }, Vector2.zero, Radius));
        }

        [Test]
        public void CacheSpawnCue_IsLoud_AndNeverThrottled()
        {
            var cache = AssetDatabase.LoadAssetAtPath<ArenaObjectiveData>("Assets/ScriptableObjects/Gameplay/Arena/ArenaObjective_SalvageCache.asset");
            Assert.IsNotNull(cache);
            var cue = cache.SpawnCue;
            Assert.IsNotNull(cue);
            Assert.GreaterOrEqual(cue.Volume, 0.45f);
            Assert.AreEqual(0f, cue.MinIntervalSeconds);
            Assert.AreEqual(0, cue.MaxPerSecond);

            for (var play = 0; play < 5; play++)
            {
                Assert.IsTrue(AudioThrottle.Allow(cue, 0.01f * play, cue.MinIntervalSeconds, cue.MaxPerSecond));
            }
        }
    }
}
