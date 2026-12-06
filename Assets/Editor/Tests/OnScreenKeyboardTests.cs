using Heartforge.UI.MainMenu;
using NUnit.Framework;
using UnityEngine;

namespace Heartforge.Editor.Tests
{
    // The gamepad's profile-name grid (owner 2026-11-30).
    public sealed class OnScreenKeyboardTests
    {
        [Test]
        public void Press_TypesLettersAndStopsAtMaxLength()
        {
            var keyboard = new OnScreenKeyboard();
            var text = string.Empty;

            keyboard.Press(ref text, 2);
            keyboard.Move(new Vector2Int(1, 0));
            keyboard.Press(ref text, 2);
            keyboard.Press(ref text, 2);

            Assert.AreEqual("AB", text);
        }

        [Test]
        public void Shift_SwitchesToLowerCase()
        {
            var keyboard = new OnScreenKeyboard();
            var text = string.Empty;

            keyboard.ToggleCase();
            keyboard.Press(ref text, 16);

            Assert.AreEqual("a", text);
        }

        [Test]
        public void Move_WrapsAndKeepsHorizontalPositionOnTheActionRow()
        {
            var keyboard = new OnScreenKeyboard();

            // Up from the first row wraps to the action row; the last column there is OK.
            keyboard.Move(new Vector2Int(-1, 0));
            Assert.AreEqual(9, keyboard.Column);
            keyboard.Move(new Vector2Int(0, 1));

            Assert.AreEqual(OnScreenKeyboard.RowCount - 1, keyboard.Row);
            Assert.AreEqual(OnScreenKeyboard.DoneKey, keyboard.KeyAt(keyboard.Row, keyboard.Column));
        }

        [Test]
        public void ActionKeys_SpaceDeleteAndDone()
        {
            var keyboard = new OnScreenKeyboard();
            var text = "Ab";

            keyboard.Move(new Vector2Int(0, -4));
            keyboard.Move(new Vector2Int(1, 0));
            Assert.AreEqual(OnScreenKeyboard.SpaceKey, keyboard.KeyAt(keyboard.Row, keyboard.Column));
            keyboard.Press(ref text, 16);
            Assert.AreEqual("Ab ", text);

            keyboard.Move(new Vector2Int(1, 0));
            keyboard.Press(ref text, 16);
            Assert.AreEqual("Ab", text);

            keyboard.Move(new Vector2Int(1, 0));
            Assert.IsTrue(keyboard.Press(ref text, 16));
            Assert.AreEqual("Ab", text);
        }
    }
}
