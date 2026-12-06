using System.Linq;
using Heartforge.Demo3DTP;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// The namespace the project's TestRequest.txt runner scans (EditModeTestRequest.TestNamespace).
namespace Heartforge.Editor.Tests
{
    // The third-person demo's own maths: camera-relative movement, the centre-ray aim distance, the
    // camera pull-in, the beam's hits, the real weapon pattern as the demo fires it, and which real
    // cards the demo honours and what they change.
    public sealed class TPLogicTests
    {
        private const string Cards = "Assets/ScriptableObjects/Gameplay/Cards/";
        private const string Weapons = "Assets/ScriptableObjects/Gameplay/Weapons/";

        private static readonly Vector2[] Square = { new Vector2(-5f, -5f), new Vector2(5f, -5f), new Vector2(5f, 5f), new Vector2(-5f, 5f) };

        [Test]
        public void CameraRelativeMove_ForwardFollowsTheCameraYaw()
        {
            AssertNear(new Vector2(0f, 1f), TPMath.CameraRelativeMove(Vector2.up, 0f));
            AssertNear(new Vector2(1f, 0f), TPMath.CameraRelativeMove(Vector2.up, 90f));
            AssertNear(new Vector2(0f, -1f), TPMath.CameraRelativeMove(Vector2.right, 90f));
            Assert.AreEqual(1f, TPMath.CameraRelativeMove(new Vector2(1f, 1f), 30f).magnitude, 0.001f, "diagonal input must not be faster");
        }

        [Test]
        public void AimDistance_FollowsThePitch_AndPitchForAimDistanceInvertsIt()
        {
            Assert.AreEqual(1.3f, TPMath.AimDistance(45f, 2.2f, 0.9f, 16f), 0.001f);
            Assert.AreEqual(16f, TPMath.AimDistance(0f, 2.2f, 0.9f, 16f), "level aims at the maximum");
            Assert.AreEqual(16f, TPMath.AimDistance(-10f, 2.2f, 0.9f, 16f), "upward aims at the maximum");
            Assert.AreEqual(16f, TPMath.AimDistance(1f, 2.2f, 0.9f, 16f), "past the maximum is clamped");

            foreach (var distance in new[] { 2f, 5f, 9f, 14f })
            {
                Assert.AreEqual(distance, TPMath.AimDistance(TPMath.PitchForAimDistance(distance, 2.2f, 0.9f), 2.2f, 0.9f, 16f), 0.01f);
            }
        }

        [Test]
        public void CameraPullIn_KeepsTheCameraInsideTheArena()
        {
            Assert.AreEqual(3f, TPMath.CameraPullIn(Square, Vector2.zero, Vector2.up, 3f, 1.2f, 0.35f), 0.001f, "room behind: full distance");

            var pulled = TPMath.CameraPullIn(Square, new Vector2(0f, 3f), Vector2.up, 3f, 1.2f, 0.35f);
            Assert.LessOrEqual(pulled, 1.651f);
            Assert.GreaterOrEqual(pulled, 1.2f);
            Assert.AreEqual(1.2f, TPMath.CameraPullIn(Square, new Vector2(0f, 4.8f), Vector2.up, 3f, 1.2f, 0.35f), 0.001f, "never closer than the minimum");
        }

        [Test]
        public void BeamHits_TakesBodiesAlongTheBeam_NearestFirst_UpToItsPierce()
        {
            var positions = new[] { new Vector2(8f, 0f), new Vector2(2f, 0f), new Vector2(3f, 2f), new Vector2(5f, 0.6f), new Vector2(-2f, 0f) };
            var radii = new[] { 0.5f, 0.5f, 0.5f, 0.5f, 0.5f };

            CollectionAssert.AreEqual(new[] { 1, 3 }, TPMath.BeamHits(Vector2.zero, Vector2.right, 10f, 0.3f, positions, radii, 2));
            CollectionAssert.AreEqual(new[] { 1, 3, 0 }, TPMath.BeamHits(Vector2.zero, Vector2.right, 10f, 0.3f, positions, radii, 5));
            CollectionAssert.AreEqual(new[] { 1, 3 }, TPMath.BeamHits(Vector2.zero, Vector2.right, 6f, 0.3f, positions, radii, 5), "the beam ends at its length");
        }

        [Test]
        public void ShotDirections_FollowTheRealWeaponAssets()
        {
            var spread = AssetDatabase.LoadAssetAtPath<WeaponData>(Weapons + "Weapon_Spread.asset");
            var rapid = AssetDatabase.LoadAssetAtPath<WeaponData>(Weapons + "Weapon_Rapid.asset");
            Assert.IsNotNull(spread);
            Assert.IsNotNull(rapid);

            var fan = TPMath.ShotDirections(Vector2.up, spread);
            var half = spread.AttackPattern.SpreadAngleDegrees * 0.5f;
            Assert.AreEqual(spread.AttackPattern.ProjectileCount, fan.Count);
            Assert.AreEqual(half, Vector2.Angle(Vector2.up, fan[0]), 0.01f);
            Assert.AreEqual(0f, Vector2.Angle(Vector2.up, fan[fan.Count / 2]), 0.01f);
            Assert.AreEqual(half, Vector2.Angle(Vector2.up, fan[fan.Count - 1]), 0.01f);

            var single = TPMath.ShotDirections(Vector2.right, rapid);
            Assert.AreEqual(1, single.Count);
            AssertNear(Vector2.right, single[0]);
        }

        [Test]
        public void DemoCardPool_HonoursStatAndDemoWeaponCards_AndSkipsTheRest()
        {
            var weapons = new[] { "Rapid", "Spread", "Beam", "Launcher" }.Select(name => AssetDatabase.LoadAssetAtPath<WeaponData>(Weapons + "Weapon_" + name + ".asset")).ToArray();
            CardData Card(string name) => AssetDatabase.LoadAssetAtPath<CardData>(Cards + name + ".asset");

            Assert.IsTrue(TPMath.IsDemoCard(Card("Card_GlassCannonMatrix"), weapons));
            Assert.IsTrue(TPMath.IsDemoCard(Card("Card_HairTrigger"), weapons));
            Assert.IsTrue(TPMath.IsDemoCard(Card("Card_Weapon_Beam"), weapons));
            Assert.IsFalse(TPMath.IsDemoCard(Card("Card_Weapon_Cryo"), weapons), "not a demo weapon");
            Assert.IsFalse(TPMath.IsDemoCard(Card("Card_ClassFullKit"), weapons), "class card");
            Assert.IsFalse(TPMath.IsDemoCard(Card("Card_SerratedRounds"), weapons), "weapon modifier card");

            var all = AssetDatabase.FindAssets("t:CardData").Select(guid => AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid)));
            Assert.GreaterOrEqual(all.Count(card => TPMath.IsDemoCard(card, weapons)), 8, "the card choice needs a pool to draw three from");
        }

        [Test]
        public void PickingGlassCannon_RaisesDamageAndSlowsFire_ThroughTheRealSnapshot()
        {
            var card = AssetDatabase.LoadAssetAtPath<CardData>(Cards + "Card_GlassCannonMatrix.asset");
            var snapshot = new CardModifierSnapshot();

            foreach (var effect in card.Effects)
            {
                snapshot.Apply(effect);
            }

            Assert.AreEqual(1.55f, snapshot.WeaponDamageMultiplier, 0.001f);
            Assert.AreEqual(1.12f, snapshot.WeaponFireIntervalMultiplier, 0.001f);
            Assert.AreEqual(1f, snapshot.PlayerMovementSpeedMultiplier, 0.001f);
            Assert.AreEqual(12, TPMath.Price(10, 1.15f), "prices round up");
        }

        private static void AssertNear(Vector2 expected, Vector2 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 0.001f, "x of " + actual);
            Assert.AreEqual(expected.y, actual.y, 0.001f, "y of " + actual);
        }
    }
}
