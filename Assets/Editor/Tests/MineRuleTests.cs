using System.Collections.Generic;
using System.Reflection;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Coop.Online;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // 0.4.4 G3, G4, G16: thrown mines, their cap and charges, and crit effects on status weapons.
    public sealed class MineRuleTests
    {
        private const string Data = "Assets/ScriptableObjects/Gameplay/";
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            _made.ForEach(made =>
            {
                if (made != null)
                {
                    Object.DestroyImmediate(made);
                }
            });
            _made.Clear();

            // A receiver that caught a status draws its row as a scene object of its own.
            foreach (var row in Object.FindObjectsByType<StatusRowView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(row.gameObject);
            }

            ArenaLayoutRuntime.DebugUse(null, 1, false);
        }

        private T Track<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }

        private static T Asset<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Data + path + ".asset");
            Assert.IsNotNull(asset, path);
            return asset;
        }

        private static WeaponData MineLayer => Asset<WeaponData>("Weapons/Weapon_MineLayer");

        [Test]
        public void Landing_IsOpenFloorOrTheThrower_InEveryLayout()
        {
            var full = 0;
            var shortened = 0;

            for (var stage = 1; stage <= 5; stage++)
            {
                foreach (var authored in Asset<StageArenaLayoutData>("Waves/ArenaLayout_Stage" + stage).Variants)
                {
                    foreach (var variant in new[] { authored, authored.Mirrored() })
                    {
                        ArenaLayoutRuntime.DebugUse(variant, stage, variant != authored);
                        var origin = ArenaLayoutRuntime.PlayerSpot();

                        for (var step = 0; step < 32; step++)
                        {
                            // Hop from landing to landing, so the throws start all over the arena.
                            var landing = ProjectileFlightRules.LandingPoint(origin, Quaternion.Euler(0f, 0f, step * 77f) * Vector2.right, 4f);
                            Assert.IsTrue(landing == origin || ArenaLayoutRuntime.IsOpenFloor(landing, ProjectileFlightRules.LandingMargin), variant.Name + " " + landing);
                            var isFull = Vector2.Distance(origin, landing) > 3.99f;
                            full += isFull ? 1 : 0;
                            shortened += isFull ? 0 : 1;
                            origin = landing;
                        }
                    }
                }
            }

            Assert.Greater(full, 20);
            Assert.Greater(shortened, 20);
        }

        [Test]
        public void Landing_StopsShortOfSolidCover_NotOfTriggersOrTargets()
        {
            var origin = new Vector2(2000f, 2000f);
            var block = Track(new GameObject("Barricade")).AddComponent<BoxCollider2D>();
            block.transform.position = origin + Vector2.right * 4f;
            Physics2D.SyncTransforms();

            var landing = ProjectileFlightRules.LandingPoint(origin, Vector2.right, 4f);
            Assert.Less(landing.x, origin.x + 3.5f - 0.2f, "outside the block");
            Assert.Greater(landing.x, origin.x + 2.5f, "and no further back than needed");

            block.isTrigger = true;
            Assert.AreEqual(4f, ProjectileFlightRules.LandingPoint(origin, Vector2.right, 4f).x - origin.x, 0.001f, "a pickup is no wall");

            block.isTrigger = false;
            block.gameObject.AddComponent<CombatHitReceiver>();
            Physics2D.SyncTransforms();
            Assert.AreEqual(4f, ProjectileFlightRules.LandingPoint(origin, Vector2.right, 4f).x - origin.x, 0.001f, "an enemy is no wall");
        }

        [Test]
        public void ThrownMine_LiesAndArmsOnlyAfterItsFlight()
        {
            var origin = new Vector2(2000f, 2000f);
            var data = MineLayer.Projectile;
            Assert.AreEqual(4f, data.ThrowDistance);
            Assert.AreEqual(4f, data.ReachAt(0f));
            Assert.AreEqual(4f, WeaponStatSheet.FromData(MineLayer).Reach);

            var owner = Track(new GameObject("Owner"));
            var mine = Track(new GameObject("Mine")).AddComponent<CombatProjectile>();
            mine.Launch(owner, data, origin, Vector2.up, new DamageContext(DamageSourceType.Tower, DamageKind.Direct, 1f, origin, Vector2.up, null));
            var restScale = mine.transform.localScale.x;
            var collider = mine.GetComponent<CircleCollider2D>();
            var fixedUpdate = typeof(CombatProjectile).GetMethod("FixedUpdate", Hidden);
            var flight = Mathf.CeilToInt(data.FlightSeconds / Time.fixedDeltaTime) + 1;

            for (var step = 0; step < flight; step++)
            {
                Assert.IsFalse(collider.enabled, "touches nothing in the air");
                fixedUpdate.Invoke(mine, null);
            }

            Assert.AreEqual(4f, mine.transform.position.y - origin.y, 0.001f);
            Assert.AreEqual(restScale, mine.transform.localScale.x, 0.0001f);
            Assert.IsFalse(collider.enabled, "arming starts at the landing");

            for (var step = 0; step < Mathf.CeilToInt(data.ArmSeconds / Time.fixedDeltaTime) + 1; step++)
            {
                fixedUpdate.Invoke(mine, null);
            }

            Assert.IsTrue(collider.enabled, "armed");
            CombatProjectile.ReleaseMines();
        }

        [Test]
        public void MineCap_IsSixPerHeldCopy()
        {
            var player = Track(new GameObject("Player")).AddComponent<PlayerCombatController>();
            var capOf = typeof(CombatProjectile).GetMethod("MineCapOf", Hidden);
            int Cap() => (int)capOf.Invoke(null, new object[] { player.gameObject, MineLayer.Projectile });

            Assert.AreEqual(6, Cap(), "no copy (a drone's mine): the base cap");
            player.Loadout.SetSlot(0, MineLayer, 0, 0);
            player.Loadout.SetSlot(1, Asset<WeaponData>("Weapons/Weapon_Rapid"), 0, 0);
            Assert.AreEqual(6, Cap());

            for (var slot = 1; slot < WeaponLoadoutRuntime.Capacity; slot++)
            {
                player.Loadout.SetSlot(slot, MineLayer, 0, 0);
            }

            Assert.AreEqual(36, Cap());
        }

        private sealed class Holder : IWeaponGrantHandler
        {
            public WeaponData Held;

            public bool TryGrantWeapon(WeaponData weapon, int tier, int purchasePrice) => true;

            public bool HasPendingWeapon => false;

            public bool HoldsWeapon(WeaponData weapon) => weapon == Held;

            public bool HoldsCritCapableWeapon => true;

            public StatusSourceFlags HeldStatusSources => StatusSourceFlags.None;
        }

        private static readonly string[] Charges = { "Card_ToxicCharge", "Card_CryoCharge", "Card_IncendiaryCharge", "Card_ShrapnelCharge" };

        [Test]
        public void MineCharges_NeedAHeldMineLayer()
        {
            var hand = Track(new GameObject("Hand")).AddComponent<CardService>();
            var serialized = new SerializedObject(hand);
            serialized.FindProperty("_saveManagerSource").objectReferenceValue = Track(ScriptableObject.CreateInstance<TowerUpgradeSaveTests.FakeSaveManager>());
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var holder = new Holder();
            hand.WeaponGrantHandler = holder;
            var pool = Asset<CardPoolData>("Cards/CardPool_Default").Cards;

            foreach (var name in Charges)
            {
                var card = Asset<CardData>("Cards/" + name);
                Assert.AreEqual(MineLayer, card.RequiresWeapon, name);
                Assert.AreEqual("unlock_weapon_mine_layer", card.RequiredUnlockId, name);
                Assert.AreEqual(CardRarity.Rare, card.Rarity, name);
                Assert.Contains(card, pool, name);

                // The same card without its unlock, so only the weapon decides.
                var copy = Track(Object.Instantiate(card));
                var copyData = new SerializedObject(copy);
                copyData.FindProperty("_requiredUnlockId").stringValue = string.Empty;
                copyData.ApplyModifiedPropertiesWithoutUndo();
                holder.Held = null;
                Assert.IsFalse(hand.CanOfferCard(copy), name + " without a Mine Layer");
                holder.Held = MineLayer;
                Assert.IsTrue(hand.CanOfferCard(copy), name + " with one");
                Assert.IsTrue(hand.TryApplyCard(copy));
                Assert.IsTrue(hand.CanOfferCard(copy), name + " at 50 %");
                Assert.IsTrue(hand.TryApplyCard(copy));
                Assert.IsFalse(hand.CanOfferCard(copy), name + " at 100 %");
            }
        }

        private static WeaponModifierState Modifiers(WeaponData weapon, params string[] cards)
        {
            var modifiers = new List<WeaponModifierData>();

            foreach (var card in cards)
            {
                modifiers.AddRange(Asset<CardData>("Cards/" + card).WeaponModifiers);
            }

            var state = new WeaponModifierState();
            state.Rebuild(weapon.WeaponId, 1f, 1f, 1f, modifiers, weapon.InnateEffects, weapon.IsStatusWeapon);
            return state;
        }

        private DamageContext Fire(WeaponData weapon, WeaponModifierState modifiers)
        {
            if (_player == null)
            {
                _player = Track(new GameObject("Shooter")).AddComponent<PlayerCombatController>();
            }

            return (DamageContext)typeof(PlayerCombatController).GetMethod("CreateDamageContext", Hidden)
                .Invoke(_player, new object[] { weapon, modifiers, Vector2.zero, Vector2.right, 1f, false, 0, 0f });
        }

        private PlayerCombatController _player;

        [Test]
        public void MineCharges_StackToCertain_CombineOnOneMine_AndOnlyOnMines()
        {
            Assert.AreEqual(0.5f, Modifiers(MineLayer, "Card_IncendiaryCharge").BurnChance, 1e-4f);
            var both = new List<string>(Charges);
            both.AddRange(Charges);
            var hit = Fire(MineLayer, Modifiers(MineLayer, both.ToArray()));
            Assert.AreEqual(StatusEffectType.Freeze, hit.StatusEffect);
            Assert.AreEqual(CombatHitEffects.Burn | CombatHitEffects.Poison | CombatHitEffects.Bleed, hit.HitEffects);

            var rapid = Asset<WeaponData>("Weapons/Weapon_Rapid");
            Assert.AreEqual(StatusSourceFlags.None, StatusSources.Of(rapid, Modifiers(rapid, both.ToArray())));
            Assert.AreEqual(StatusSourceFlags.Burn, StatusSources.Of(MineLayer, Modifiers(MineLayer, "Card_IncendiaryCharge")));
        }

        [Test]
        public void BurnFlag_SurvivesTheNetAndBurnsTheTarget()
        {
            var context = NetShots.ContextFor(new NetShot { Amount = 1f, Status = -1, HitEffects = (byte)(CombatHitEffects.Burn | CombatHitEffects.FrozenCritEffects) }, 1, 1);
            Assert.AreEqual(CombatHitEffects.Burn | CombatHitEffects.FrozenCritEffects, context.HitEffects);

            var enemy = Track(new GameObject("Enemy")).AddComponent<CombatHitReceiver>();
            enemy.InitializeRuntime(Track(ScriptableObject.CreateInstance<CombatTargetData>()), null, UnityEngine.Resources.LoadAll<StatusEffectData>("StatusEffects"), 100f);
            enemy.ReceiveHit(null, context);
            Assert.IsTrue(enemy.HasStatus(StatusEffectType.Burn));
        }

        [Test]
        public void CritEffects_OnStatusWeapons_FollowTheirStatus_CappedAt35Percent()
        {
            Assert.AreEqual(1f, RunCombatEffects.CritEffectShare(0.2f));
            Assert.AreEqual(0.35f, RunCombatEffects.CritEffectShare(1f), 1e-4f);
            Assert.AreEqual(0.7f, RunCombatEffects.CritEffectShare(0.5f), 1e-4f);

            foreach (var name in new[] { "Weapon_ArcCaster", "Weapon_Scorcher", "Weapon_Cryo", "Weapon_Shredder" })
            {
                var weapon = Asset<WeaponData>("Weapons/" + name);
                var modifiers = Modifiers(weapon);
                var hits = 0;

                for (var shot = 0; shot < 4000; shot++)
                {
                    var hit = Fire(weapon, modifiers);
                    Assert.IsFalse(hit.IsCritical);
                    hits += hit.TriggersCritEffects ? 1 : 0;
                    Assert.IsTrue(!hit.TriggersCritEffects || name != "Weapon_Shredder" || (hit.HitEffects & CombatHitEffects.Bleed) != 0, "the same roll as the bleed");
                }

                Assert.AreEqual(0.35f, hits / 4000f, 0.05f, name);
            }

            Assert.AreEqual(CombatHitEffects.None, Fire(MineLayer, Modifiers(MineLayer)).HitEffects, "a weapon that can crit has no stand-in");
            var arc = new DamageContext(DamageSourceType.Player, DamageKind.Direct, 1f, Vector2.zero, Vector2.right, null, false, "weapon_arc_caster", CombatHitEffects.CritEffects);
            Assert.AreEqual(3, RunCombatEffects.ShockTargetsFor(arc));
        }
    }
}
