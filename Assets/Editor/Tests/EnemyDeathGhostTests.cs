using Heartforge.Gameplay.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-17 O5 (D9): the procedural enemy death - its curve, its spark count per quality level,
    // the spark colour taken from the sprite, and that the pool reuses a finished ghost instead of building one.
    public sealed class EnemyDeathGhostTests
    {
        [Test]
        public void Curve_FlashesFirst_ThenShrinksTipsAndFadesOut_InThreeTenths()
        {
            Assert.That(EnemyDeathGhosts.Seconds, Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(EnemyDeathGhosts.IsFlashing(0f), Is.True);
            Assert.That(EnemyDeathGhosts.IsFlashing(EnemyDeathGhosts.FlashSeconds), Is.False);
            Assert.That(EnemyDeathGhosts.AlphaAt(0f), Is.EqualTo(1f));
            Assert.That(EnemyDeathGhosts.AlphaAt(EnemyDeathGhosts.Seconds), Is.EqualTo(0f).Within(0.0001f));
            Assert.That(EnemyDeathGhosts.ScaleAt(EnemyDeathGhosts.Seconds), Is.EqualTo(EnemyDeathGhosts.EndScale).Within(0.0001f));
            Assert.That(EnemyDeathGhosts.TiltAt(EnemyDeathGhosts.Seconds), Is.EqualTo(EnemyDeathGhosts.TipDegrees).Within(0.0001f));

            var lastAlpha = 1f;
            var lastScale = float.MaxValue;

            for (var age = EnemyDeathGhosts.FlashSeconds; age <= EnemyDeathGhosts.Seconds; age += 0.01f)
            {
                Assert.That(EnemyDeathGhosts.AlphaAt(age), Is.LessThanOrEqualTo(lastAlpha), "fade at " + age);
                Assert.That(EnemyDeathGhosts.ScaleAt(age), Is.LessThanOrEqualTo(lastScale), "shrink at " + age);
                lastAlpha = EnemyDeathGhosts.AlphaAt(age);
                lastScale = EnemyDeathGhosts.ScaleAt(age);
            }
        }

        [Test]
        public void Sparks_NoneOnLow_HalfOnMedium_AllOnHigh()
        {
            Assert.That(EnemyDeathGhosts.SparkCountFor(0), Is.EqualTo(0));
            Assert.That(EnemyDeathGhosts.SparkCountFor(1), Is.EqualTo(EnemyDeathGhosts.MaxSparks / 2));
            Assert.That(EnemyDeathGhosts.SparkCountFor(2), Is.EqualTo(EnemyDeathGhosts.MaxSparks));
        }

        [Test]
        public void SparkColour_IsTheFiguresHue_AtFullBrightness_IgnoringTransparentPixels()
        {
            var pixels = new[]
            {
                new Color32(100, 20, 0, 255),
                new Color32(0, 255, 0, 0),
                new Color32(110, 22, 0, 255),
            };

            var colour = EnemyDeathGhosts.VividAverage(pixels);
            Assert.That(colour.r, Is.EqualTo(1f).Within(0.001f));
            Assert.That(colour.g, Is.EqualTo(0.2f).Within(0.02f));
            Assert.That(colour.b, Is.EqualTo(0f).Within(0.001f));
            Assert.That(EnemyDeathGhosts.VividAverage(new[] { new Color32(0, 0, 0, 0) }), Is.EqualTo(Color.white));
        }

        [Test]
        public void Pool_ReusesAFinishedGhost_AndCopiesTheSprite()
        {
            EnemyDeathGhosts.DebugReset();
            var source = new GameObject("EnemyDeathGhostTests").AddComponent<SpriteRenderer>();
            source.sprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.CreateSquare(32f);

            try
            {
                EnemyDeathGhosts.Spawn(source, Color.white, Vector2.right, Color.red, 1f, 2);
                EnemyDeathGhosts.Spawn(source, Color.white, Vector2.left, Color.red, 1f, 2);
                Assert.That(EnemyDeathGhosts.DebugCreated, Is.EqualTo(2));
                Assert.That(EnemyDeathGhosts.DebugActive, Is.EqualTo(2));

                EnemyDeathGhosts.Tick(EnemyDeathGhosts.Seconds + 0.01f);
                Assert.That(EnemyDeathGhosts.DebugActive, Is.EqualTo(0));

                EnemyDeathGhosts.Spawn(source, Color.white, Vector2.zero, Color.red, 1f, 0);
                Assert.That(EnemyDeathGhosts.DebugCreated, Is.EqualTo(2), "a finished ghost is reused");
                Assert.That(EnemyDeathGhosts.DebugActive, Is.EqualTo(1));
                Assert.That(EnemyDeathGhosts.DebugDeaths, Is.EqualTo(3));

                // A Nova ring's worth in one frame: the pool grows once, then the same ghosts come back.
                for (var index = 0; index < 40; index++)
                {
                    EnemyDeathGhosts.Spawn(source, Color.white, Vector2.zero, Color.red, 1f, 2);
                }

                var built = EnemyDeathGhosts.DebugCreated;
                EnemyDeathGhosts.Tick(EnemyDeathGhosts.Seconds + 0.01f);
                var clock = System.Diagnostics.Stopwatch.StartNew();

                for (var index = 0; index < 40; index++)
                {
                    EnemyDeathGhosts.Spawn(source, Color.white, Vector2.zero, Color.red, 1f, 2);
                }

                EnemyDeathGhosts.Tick(0.016f);
                clock.Stop();
                Assert.That(EnemyDeathGhosts.DebugCreated, Is.EqualTo(built), "40 deaths after 41 finished ghosts build nothing");
                Debug.Log("[Tests] EnemyDeathGhosts: 40 pooled deaths and one animation step took " + clock.Elapsed.TotalMilliseconds.ToString("0.000") + " ms");
            }
            finally
            {
                Object.DestroyImmediate(source.gameObject);
                EnemyDeathGhosts.DebugReset();
            }
        }
    }
}
