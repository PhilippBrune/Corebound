using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Shop;
using Heartforge.Gameplay.Weapons;
using Heartforge.MetaProgression;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // NEW_WEAPONS_2026-12-09 §5 (slice 18 C1, C2, C3): the new weapons' rules and data.
    public sealed class NewWeaponRuleTests
    {
        private static readonly string[] NewWeaponIds = { "weapon_arc_caster", "weapon_shredder", "weapon_glaive", "weapon_mine_layer" };

        private static DamageContext Hit(string weaponId, bool critical)
        {
            return new DamageContext(DamageSourceType.Player, DamageKind.Direct, 1f, Vector2.zero, Vector2.right, null, critical, weaponId);
        }

        private static T Load<T>(string name) where T : Object
        {
            var guid = AssetDatabase.FindAssets(name + " t:" + typeof(T).Name).First(found => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(found)) == name);
            return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
        }

        [Test]
        public void ArcCasterCritArcsToThree()
        {
            Assert.AreEqual(3, RunCombatEffects.ShockTargetsFor(Hit("weapon_arc_caster", true)));
            Assert.AreEqual(2, RunCombatEffects.ShockTargetsFor(Hit("weapon_arc_caster", false)));
            Assert.AreEqual(2, RunCombatEffects.ShockTargetsFor(Hit("weapon_rapid", true)), "only the Arc Caster's crit arcs further");
        }

        [Test]
        public void ShredderBleedChanceComesFromItsInnateEffect()
        {
            var shredder = Load<WeaponData>("Weapon_Shredder");
            var state = new WeaponModifierState();
            state.Rebuild(shredder.WeaponId, 1f, 1f, 1f, null, shredder.InnateEffects);
            Assert.AreEqual(0.35f, state.BleedChance, 0.0001f);

            var arcCaster = Load<WeaponData>("Weapon_ArcCaster");
            state.Rebuild(arcCaster.WeaponId, 1f, 1f, 1f, null, arcCaster.InnateEffects);
            Assert.AreEqual(1f, state.ShockChance, 0.0001f);
            Assert.AreEqual(0f, state.BleedChance);
        }

        [Test]
        public void NewWeaponsAreCompleteData()
        {
            var catalog = Load<WeaponCatalogData>("WeaponCatalog_Default");
            var pool = Load<CardPoolData>("CardPool_Default");
            var shop = Load<ShopOfferTableData>("ShopOfferTable_Stage1");
            var meta = Load<MetaProgressionDefinitionData>("MetaProgressionDefinition_Default");

            foreach (var id in NewWeaponIds)
            {
                var weapon = catalog.FindById(id);
                Assert.IsNotNull(weapon, id + " in the catalog");
                Assert.AreEqual(id == "weapon_glaive" || id == "weapon_mine_layer" ? CardRarity.Epic : CardRarity.Rare, weapon.Rarity, id);

                var card = pool.Cards.FirstOrDefault(entry => entry != null && entry.GrantedWeapon == weapon);
                Assert.IsNotNull(card, id + " card in the pool");
                Assert.AreEqual("unlock_" + id, card.RequiredUnlockId, id);
                Assert.IsTrue(shop.Offers.Any(offer => offer != null && offer.CardData == card), id + " shop offer");
                Assert.IsTrue(meta.Unlocks.Any(unlock => unlock.UnlockId == "unlock_" + id), id + " unlock");
                Assert.AreEqual(id == "weapon_glaive" ? "unlock_weapon_arc_caster" : id == "weapon_mine_layer" ? "unlock_weapon_shredder" : string.Empty,
                    meta.Unlocks.First(unlock => unlock.UnlockId == "unlock_" + id).RequiresUnlockId, id + " requires");

                var presentation = weapon.Presentation;
                Assert.IsNotNull(presentation, id);
                Assert.IsNotNull(presentation.ResolveIconSprite(), id + " icon cell");
                Assert.IsTrue(presentation.HasRealFireClip && presentation.HasRealCriticalClip, id + " fire and crit clips");
            }

            var blade = catalog.FindById("weapon_glaive").Projectile;
            Assert.IsTrue(blade.ReturnsToOwner, "the Glaive's projectile returns");
            Assert.IsNotNull(blade.ResolveSprite(), "player_glaive_blade.png resolves");
            Assert.IsFalse(catalog.FindById("weapon_rapid").Projectile.ReturnsToOwner, "the older projectiles stay one-way");

            var mine = catalog.FindById("weapon_mine_layer").Projectile;
            Assert.IsTrue(mine.Stationary, "the Mine Layer's projectile lies still");
            Assert.IsNotNull(mine.ResolveSprite(), "player_mine.png unarmed cell resolves");
            Assert.IsNotNull(mine.ResolveArmedSprite(), "player_mine.png armed cell resolves");
            Assert.AreNotEqual(mine.ResolveSprite(), mine.ResolveArmedSprite(), "armed and unarmed are different cells");
            Assert.IsFalse(catalog.FindById("weapon_rapid").Projectile.Stationary, "the older projectiles still fly");
        }

        // Slice 18 T: the Glaive's blade hits at its drawn size; every other projectile keeps its hitbox.
        [Test]
        public void OnlyTheGlaiveHitsAtDrawnSize()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:ProjectileData"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<ProjectileData>(path);
                Assert.AreEqual(path.EndsWith("Projectile_PlayerGlaive.asset"), data.HitsAtDrawnSize, path);
            }

            var owner = new GameObject("Owner");
            var plain = Blade(false);
            var wide = Blade(true);
            var serialized = new SerializedObject(wide);
            serialized.FindProperty("_hitsAtDrawnSize").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var shot = new GameObject("TestShot").AddComponent<CombatProjectile>();
            var playerShot = new DamageContext(DamageSourceType.Player, DamageKind.Direct, 1f, Vector2.zero, Vector2.right, null);
            var release = typeof(CombatProjectile).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance);

            try
            {
                shot.Launch(owner, plain, Vector2.zero, Vector2.right, playerShot);
                var collider = shot.GetComponent<CircleCollider2D>();
                Assert.AreEqual(0.35f, collider.radius, 0.0001f, "a player shot keeps its radius in sprite-local units");
                release.Invoke(shot, null);

                shot.Launch(owner, wide, Vector2.zero, Vector2.right, playerShot);
                Assert.AreEqual(0.35f, collider.radius * shot.transform.lossyScale.x, 0.001f, "the flagged blade hits at its drawn size");
            }
            finally
            {
                // OnDisable does not run in Edit Mode: give the budget slot back by hand.
                release.Invoke(shot, null);
                Object.DestroyImmediate(shot.gameObject);
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(plain);
                Object.DestroyImmediate(wide);
            }
        }

        // ---- C2: the returning projectile, driven through CombatProjectile's own FixedUpdate ----

        private static readonly MethodInfo FixedStep = typeof(CombatProjectile).GetMethod("FixedUpdate", BindingFlags.NonPublic | BindingFlags.Instance);

        private static T Field<T>(CombatProjectile projectile, string name)
        {
            return (T)typeof(CombatProjectile).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(projectile);
        }

        private static ProjectileData Blade(bool returns, int pierce = 0)
        {
            var data = ScriptableObject.CreateInstance<ProjectileData>();
            var serialized = new SerializedObject(data);
            serialized.FindProperty("_speed").floatValue = 9f;
            serialized.FindProperty("_lifetimeSeconds").floatValue = 1.2f;
            serialized.FindProperty("_radius").floatValue = 0.35f;
            serialized.FindProperty("_pierceCount").intValue = pierce;
            serialized.FindProperty("_returnsToOwner").boolValue = returns;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return data;
        }

        // A Tower source keeps the test out of the player projectile budget (OnDisable does not run in Edit Mode).
        private static CombatProjectile Throw(ProjectileData data, GameObject owner)
        {
            var projectile = new GameObject("TestBlade").AddComponent<CombatProjectile>();
            projectile.Launch(owner, data, Vector2.zero, Vector2.right,
                new DamageContext(DamageSourceType.Tower, DamageKind.Direct, 1f, Vector2.zero, Vector2.right, null));
            return projectile;
        }

        private static void Step(CombatProjectile projectile, int steps)
        {
            for (var index = 0; index < steps; index++)
            {
                FixedStep.Invoke(projectile, null);
            }
        }

        private static int StepsFor(float seconds) => Mathf.RoundToInt(seconds / Time.fixedDeltaTime);

        // ---- C3: the stationary projectile ----

        private static ProjectileData Mine()
        {
            var data = ScriptableObject.CreateInstance<ProjectileData>();
            var serialized = new SerializedObject(data);
            serialized.FindProperty("_speed").floatValue = 0f;
            serialized.FindProperty("_lifetimeSeconds").floatValue = 12f;
            serialized.FindProperty("_radius").floatValue = 0.3f;
            serialized.FindProperty("_stationary").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return data;
        }

        // Explode draws a splash burst, which in Edit Mode stays in the scene.
        private static void DestroyBursts()
        {
            foreach (var burst in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (burst.gameObject.name == "CombatVfxBurst")
                {
                    Object.DestroyImmediate(burst.gameObject);
                }
            }
        }

        [Test]
        public void MineDoesNotCollideBeforeArming()
        {
            var owner = new GameObject("Owner");
            var data = Mine();
            var mine = Throw(data, owner);
            var collider = mine.GetComponent<CircleCollider2D>();

            try
            {
                Assert.IsFalse(collider.enabled, "unarmed on the frame it is laid");
                Assert.AreEqual(Quaternion.identity, mine.transform.rotation, "lies upright whatever the aim");
                Assert.AreEqual(0.3f, collider.radius * mine.transform.lossyScale.x, 0.001f, "triggers at its drawn size, not sprite-local units");

                Step(mine, StepsFor(0.4f) - 2);
                Assert.IsFalse(collider.enabled, "still unarmed just before its arm time");
                Assert.AreEqual(Vector3.zero, mine.transform.position, "a mine does not move");

                Step(mine, 3);
                Assert.IsTrue(collider.enabled, "armed after its arm time");
                Assert.IsTrue(mine.gameObject.activeSelf);

                // The pooled object, reused for an ordinary shot, gets its collider back on the launch.
                var bolt = Blade(false);
                mine.Launch(owner, bolt, Vector2.zero, Vector2.up, new DamageContext(DamageSourceType.Tower, DamageKind.Direct, 1f, Vector2.zero, Vector2.up, null));
                Assert.IsTrue(collider.enabled, "a one-way shot after a mine collides from the start");
                Object.DestroyImmediate(bolt);
            }
            finally
            {
                Object.DestroyImmediate(mine.gameObject);
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void SeventhMineBurstsTheOldest()
        {
            var owner = new GameObject("Owner");
            var friend = new GameObject("Friend");
            var data = Mine();
            var mines = new List<CombatProjectile>();

            try
            {
                var friendsMine = Throw(data, friend);
                mines.Add(friendsMine);

                for (var index = 0; index < 6; index++)
                {
                    mines.Add(Throw(data, owner));
                }

                Assert.IsTrue(mines.TrueForAll(mine => mine.gameObject.activeSelf), "six of one owner lie together");

                var seventh = Throw(data, owner);
                mines.Add(seventh);
                Assert.IsFalse(mines[1].gameObject.activeSelf, "the oldest of that owner burst");
                Assert.IsTrue(mines.GetRange(2, 6).TrueForAll(mine => mine.gameObject.activeSelf), "the five others and the new one stay");
                Assert.IsTrue(friendsMine.gameObject.activeSelf, "another owner's mine is not part of the cap");

                CombatProjectile.ReleaseMines();
                Assert.IsTrue(mines.TrueForAll(mine => !mine.gameObject.activeSelf), "a stage change takes every mine off the floor");
            }
            finally
            {
                mines.ForEach(mine => Object.DestroyImmediate(mine.gameObject));
                DestroyBursts();
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(friend);
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void ReturningBladeTurnsAtHalfLifetime()
        {
            var owner = new GameObject("Owner");
            owner.transform.position = new Vector3(10f, 0f, 0f);
            var returning = Blade(true);
            var plain = Blade(false);
            var blade = Throw(returning, owner);
            var bolt = Throw(plain, owner);

            try
            {
                Step(blade, StepsFor(0.6f) - 1);
                Step(bolt, StepsFor(0.6f) - 1);
                Assert.IsFalse(Field<bool>(blade, "_returning"), "still on the way out just before half its lifetime");

                Step(blade, 2);
                Assert.IsTrue(Field<bool>(blade, "_returning"), "turned at half its lifetime");
                Assert.IsTrue(blade.gameObject.activeSelf, "a turn is not a release");

                // The old path is untouched: a one-way shot flies its whole lifetime, then is released.
                Step(bolt, StepsFor(0.6f) - 1);
                Assert.IsTrue(bolt.gameObject.activeSelf, "one-way shot still flying just before its lifetime");
                Step(bolt, 3);
                Assert.IsFalse(bolt.gameObject.activeSelf, "one-way shot released at its lifetime");
                Assert.IsFalse(Field<bool>(bolt, "_returning"));
            }
            finally
            {
                Object.DestroyImmediate(blade.gameObject);
                Object.DestroyImmediate(bolt.gameObject);
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(returning);
                Object.DestroyImmediate(plain);
            }
        }

        [Test]
        public void ReturningBladeIsCaughtNearItsOwner()
        {
            Assert.IsTrue(ProjectileFlightRules.IsCaught(Vector2.zero, new Vector2(0.3f, 0f), 0.35f, 0.18f));
            Assert.IsFalse(ProjectileFlightRules.IsCaught(Vector2.zero, new Vector2(1f, 0f), 0.35f, 0.18f));
            Assert.IsTrue(ProjectileFlightRules.IsCaught(Vector2.zero, new Vector2(0.5f, 0f), 0.6f, 0.1f), "a wide blade is caught at its radius");
            Assert.IsTrue(ProjectileFlightRules.IsCaught(Vector2.zero, new Vector2(0.5f, 0f), 0.1f, 0.6f), "a fast blade cannot step over its owner");

            var owner = new GameObject("Owner");
            owner.transform.position = new Vector3(3f, 4f, 0f);
            var origin = new Vector2(-2f, 1f);
            Assert.AreEqual(new Vector2(3f, 4f), ProjectileFlightRules.ReturnTarget(owner, origin));
            Assert.AreEqual(origin, ProjectileFlightRules.ReturnTarget(null, origin), "a drawn shot returns to its launch point");
            owner.SetActive(false);
            Assert.AreEqual(origin, ProjectileFlightRules.ReturnTarget(owner, origin), "an inactive owner is not chased");

            // Through CombatProjectile: the owner stands at the launch point, so the first step home catches it.
            owner.SetActive(true);
            owner.transform.position = Vector3.zero;
            var data = Blade(true);
            var blade = Throw(data, owner);

            try
            {
                Step(blade, StepsFor(0.6f) + 1);
                Assert.IsTrue(Field<bool>(blade, "_returning"));
                Step(blade, 1);
                Assert.IsFalse(blade.gameObject.activeSelf, "caught and released");
            }
            finally
            {
                Object.DestroyImmediate(blade.gameObject);
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void TurnClearsTheHitList()
        {
            var owner = new GameObject("Owner");
            owner.transform.position = new Vector3(10f, 0f, 0f);
            var enemy = new GameObject("Enemy");
            var data = Blade(true, 2);
            var blade = Throw(data, owner);

            try
            {
                Field<HashSet<GameObject>>(blade, "_hitTargets").Add(enemy);
                typeof(CombatProjectile).GetField("_remainingPierceCount", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(blade, 0);

                Step(blade, StepsFor(0.6f) + 1);

                Assert.IsTrue(Field<bool>(blade, "_returning"));
                Assert.AreEqual(0, Field<HashSet<GameObject>>(blade, "_hitTargets").Count, "every enemy can be hit again on the way back");
                Assert.AreEqual(2, Field<int>(blade, "_remainingPierceCount"), "pierce starts over");
            }
            finally
            {
                Object.DestroyImmediate(blade.gameObject);
                Object.DestroyImmediate(enemy);
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(data);
            }
        }
    }
}
