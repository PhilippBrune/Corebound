using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

namespace Heartforge.Editor.Tests
{
    public sealed class InputActionsTests
    {
        // 2026-12-06 (padfire): the reward, shop and loadout panel switch the Gameplay map off and on. A Button
        // action without an initial state check never performs again for a trigger held through that, so fire
        // stayed off until the player let go and pressed again.
        [Test]
        public void PrimaryFire_PicksUpATriggerHeldWhileTheMapWasOff()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            Assert.IsNotNull(asset);
            Assert.IsTrue(asset.FindAction("Gameplay/PrimaryFire", true).wantsInitialStateCheck);
        }
    }
}
