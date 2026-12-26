using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-17 D10 (O6): the side that fires a shot decides its look, not its asset.
    public sealed class ShotLookTests
    {
        private static readonly Color AssetBlue = new Color(0.38f, 0.94f, 1f, 1f);

        [Test]
        public void EnemyShotsTakeTheHostileTint_OwnShotsTheirOwnColourSeeThrough()
        {
            Assert.AreEqual(CombatProjectile.HostileShotTint, CombatProjectile.ResolveShotColor(DamageSourceType.Enemy, AssetBlue, false));
            Assert.AreEqual(CombatProjectile.HostileShotTint, CombatProjectile.ResolveShotColor(DamageSourceType.Enemy, AssetBlue, true), "a boss shot has no solid exception");

            foreach (var own in new[] { DamageSourceType.Player, DamageSourceType.Tower })
            {
                var color = CombatProjectile.ResolveShotColor(own, AssetBlue, false);
                Assert.AreEqual(AssetBlue.r, color.r, 0.0001f, own.ToString());
                Assert.AreEqual(CombatProjectile.OwnShotAlpha, color.a, 0.0001f, own.ToString());
                Assert.AreEqual(1f, CombatProjectile.ResolveShotColor(own, AssetBlue, true).a, 0.0001f, own + ": mines and the Glaive stay solid");
            }
        }

        [Test]
        public void OnlyAnEnemyShotDrawsTheDarkOutline_AndOnePooledShotSwitchesIt()
        {
            var data = ScriptableObject.CreateInstance<ProjectileData>();
            var serialized = new SerializedObject(data);
            serialized.FindProperty("_speed").floatValue = 7f;
            serialized.FindProperty("_lifetimeSeconds").floatValue = 1f;
            serialized.FindProperty("_radius").floatValue = 0.3f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var owner = new GameObject("Owner");
            var shot = new GameObject("TestShot").AddComponent<CombatProjectile>();

            try
            {
                // Tower, not Player: OnDisable does not run in Edit Mode, so a player shot would keep its budget slot.
                shot.Launch(owner, data, Vector2.zero, Vector2.right, Context(DamageSourceType.Enemy));
                var body = shot.GetComponent<SpriteRenderer>();
                Assert.IsTrue(shot.HasHostileOutline);
                Assert.AreEqual(CombatProjectile.HostileShotTint, body.color);
                var outline = shot.transform.Find("HostileOutline").GetComponent<SpriteRenderer>();
                var edge = shot.transform.Find("HostileEdge").GetComponent<SpriteRenderer>();
                Assert.IsNotNull(outline.sprite);
                Assert.AreEqual(outline.sprite, edge.sprite, "both rims draw the same white copy of the figure");
                Assert.Less(edge.sortingOrder, body.sortingOrder, "the hot edge draws behind the bullet");
                Assert.Less(outline.sortingOrder, edge.sortingOrder, "the dark rim draws behind the hot edge");
                Assert.Greater(outline.transform.localScale.x, edge.transform.localScale.x);

                shot.Launch(owner, data, Vector2.zero, Vector2.right, Context(DamageSourceType.Tower));
                Assert.IsFalse(shot.HasHostileOutline, "the same pooled object as a tower shot");
                Assert.AreEqual(CombatProjectile.OwnShotAlpha, body.color.a, 0.0001f);

                shot.Launch(owner, data, Vector2.zero, Vector2.right, Context(DamageSourceType.Enemy));
                Assert.AreEqual(2, shot.transform.childCount, "the rims are made once and reused");
            }
            finally
            {
                Object.DestroyImmediate(shot.gameObject);
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(data);
            }
        }

        // B2b (owner 2026-12-17, "Größer zeichnen, Trefferzone gleich"): the enemy arrow draws 1.8x what it drew
        // before, and the collider's world radius stays the Q28 one, radius x 1.5.
        // A plain [Test] looping the assets: TestRequest.txt's runner skips parameterised tests.
        [Test]
        public void EnemyShotDrawsItsArrowLarger_TheHitboxStaysTheSame()
        {
            DrawsLargerWithTheSameHitbox("Projectile_EnemyBolt");
            DrawsLargerWithTheSameHitbox("Projectile_BossBurst");
        }

        private static void DrawsLargerWithTheSameHitbox(string assetName)
        {
            var data = AssetDatabase.LoadAssetAtPath<ProjectileData>("Assets/ScriptableObjects/Gameplay/Combat/" + assetName + ".asset");
            Assert.IsNotNull(data, assetName);
            var owner = new GameObject("Owner");
            var shot = new GameObject("TestShot").AddComponent<CombatProjectile>();

            try
            {
                // The friendly path draws the untrimmed canvas fitted to 2 x radius; scaled by HostileDrawScale that
                // is the enemy bolt as drawn before B2b, and the arrow is its trimmed share of that canvas.
                shot.Launch(owner, data, Vector2.zero, Vector2.right, Context(DamageSourceType.Tower));
                var canvas = data.ResolveSprite();
                var trimmed = DebugSpriteFactory.LoadProjectSpriteTrimmed(data.ProjectSpritePath, 1f);
                var friendlyCanvasLength = canvas.bounds.size.x * shot.transform.localScale.x;
                var arrowBefore = friendlyCanvasLength * CombatProjectile.HostileDrawScale * trimmed.rect.width / canvas.rect.width;

                shot.Launch(owner, data, Vector2.zero, Vector2.right, Context(DamageSourceType.Enemy));
                var body = shot.GetComponent<SpriteRenderer>();
                var arrowNow = body.sprite.bounds.size.x * shot.transform.localScale.x;
                var collider = shot.GetComponent<CircleCollider2D>();
                var hitWorldRadius = collider.radius * Mathf.Max(shot.transform.localScale.x, shot.transform.localScale.y);

                Assert.AreEqual(trimmed.rect.width, body.sprite.rect.width, 0.5f, "the enemy shot draws the trimmed figure");
                Assert.AreEqual(CombatProjectile.HostileVisualScale, arrowNow / arrowBefore, 0.01f, "drawn 1.8x");
                Assert.AreEqual(data.Radius * CombatProjectile.HostileDrawScale, hitWorldRadius, 0.0001f, "hitbox unchanged");
            }
            finally
            {
                Object.DestroyImmediate(shot.gameObject);
                Object.DestroyImmediate(owner);
            }
        }

        private static DamageContext Context(DamageSourceType source)
        {
            return new DamageContext(source, DamageKind.Direct, 1f, Vector2.zero, Vector2.right, null);
        }
    }
}
