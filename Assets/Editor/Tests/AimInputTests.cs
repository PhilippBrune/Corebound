using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Weapons;
using Heartforge.Input;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // PLAYTEST_2026-12-09 A7 (the pad's aim holds its last direction) and A8 (the Aim Assist Strength
    // setting scales the soft-aim pull, 0 turns it off).
    public sealed class AimInputTests
    {
        [Test]
        public void StickAim_KeepsLastDirection_WhenTheStickReturnsToCentre()
        {
            var aim = HeartforgeInputReader.KeepStickAim(Vector2.zero, new Vector2(0f, 1f));
            aim = HeartforgeInputReader.KeepStickAim(aim, new Vector2(0.1f, 0.15f));
            aim = HeartforgeInputReader.KeepStickAim(aim, Vector2.zero);

            Assert.AreEqual(new Vector2(0f, 1f), aim);
        }

        [Test]
        public void StickAim_TakesARealPush()
        {
            var aim = HeartforgeInputReader.KeepStickAim(new Vector2(0f, 1f), new Vector2(-0.6f, 0f));

            Assert.AreEqual(new Vector2(-0.6f, 0f), aim);
        }

        [Test]
        public void AssistStrength_ZeroTurnsTheAssistOff()
        {
            Assert.AreEqual(0f, PlayerAimResolver.ResolveMagnetism(0.65f, WeaponAimAssistProfile.High, 0f), 1e-5f);
        }

        [Test]
        public void AssistStrength_DefaultKeepsTheTunedMagnetism()
        {
            var magnetism = PlayerAimResolver.ResolveMagnetism(0.65f, WeaponAimAssistProfile.Medium, PlayerAimResolver.DefaultAssistStrength);

            Assert.AreEqual(0.65f, magnetism, 1e-5f);
        }

        [Test]
        public void AssistStrength_FullPullsHarderButNeverPastTheTarget()
        {
            var full = PlayerAimResolver.ResolveMagnetism(0.65f, WeaponAimAssistProfile.Medium, 1f);
            var high = PlayerAimResolver.ResolveMagnetism(0.65f, WeaponAimAssistProfile.High, 1f);

            Assert.Greater(full, 0.65f);
            Assert.AreEqual(1f, high, 1e-5f);
        }

        // PLAYTEST_2026-12-17 T15: the cone and the reach follow the setting as well as the pull.
        [Test]
        public void AssistStrength_ConeAndRange_KeepTheTunedValuesAtTheDefault_AndGrowAtFull()
        {
            Assert.AreEqual(25f, PlayerAimResolver.ResolveCone(25f, PlayerAimResolver.DefaultAssistStrength), 1e-4f);
            Assert.AreEqual(9f, PlayerAimResolver.ResolveRange(9f, PlayerAimResolver.DefaultAssistStrength), 1e-4f);
            Assert.AreEqual(40f, PlayerAimResolver.ResolveCone(25f, 1f), 1e-4f);
            Assert.AreEqual(11f, PlayerAimResolver.ResolveRange(9f, 1f), 1e-4f);
            Assert.AreEqual(32.5f, PlayerAimResolver.ResolveCone(25f, 0.825f), 1e-3f);
            Assert.AreEqual(25f, PlayerAimResolver.ResolveCone(25f, 0.3f), 1e-4f);
        }

        [Test]
        public void Lead_PutsTheAimPointAheadOfATargetMovingAcross()
        {
            // Target 6 m to the right, running up at 2 m/s; a 12 m/s shot needs 0.5 s, so aim 1 m above it.
            var aim = PlayerAimResolver.LeadPoint(Vector2.zero, new Vector2(6f, 0f), new Vector2(0f, 2f), 12f);

            Assert.AreEqual(6f, aim.x, 1e-4f);
            Assert.AreEqual(1f, aim.y, 1e-4f);
        }

        [Test]
        public void Lead_IsClamped_AndOffWithoutAProjectileSpeed()
        {
            var far = PlayerAimResolver.LeadPoint(Vector2.zero, new Vector2(10f, 0f), new Vector2(0f, 20f), 5f);
            var none = PlayerAimResolver.LeadPoint(Vector2.zero, new Vector2(10f, 0f), new Vector2(0f, 20f), 0f);

            Assert.AreEqual(PlayerAimResolver.MaxLeadDistance, far.y, 1e-4f);
            Assert.AreEqual(new Vector2(10f, 0f), none);
        }
    }
}
