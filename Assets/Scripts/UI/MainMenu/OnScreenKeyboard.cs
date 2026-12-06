using UnityEngine;

namespace Heartforge.UI.MainMenu
{
    // Owner 2026-11-30: a profile name can be typed with a gamepad, Steam or not. A letter grid the
    // stick walks and A presses; the last row holds Shift, Space, Backspace and OK (plain tokens - the
    // view writes their labels, the UI font has no keyboard symbols). Pure state, so
    // MainMenuCardsView draws it and the Edit Mode tests drive it.
    public sealed class OnScreenKeyboard
    {
        public const string ShiftKey = "SHIFT";
        public const string SpaceKey = "SPACE";
        public const string BackKey = "DEL";
        public const string DoneKey = "OK";

        private static readonly string[] LetterRows = { "ABCDEFGHIJ", "KLMNOPQRST", "UVWXYZÄÖÜ-", "1234567890" };
        private static readonly string[] ActionRow = { ShiftKey, SpaceKey, BackKey, DoneKey };

        public int Row { get; private set; }

        public int Column { get; private set; }

        public bool Lower { get; private set; }

        public static int RowCount => LetterRows.Length + 1;

        public static int RowLength(int row) => row < LetterRows.Length ? LetterRows[row].Length : ActionRow.Length;

        public void ToggleCase() => Lower = !Lower;

        public void Reset()
        {
            Row = 0;
            Column = 0;
            Lower = false;
        }

        public string KeyAt(int row, int column)
        {
            if (row >= LetterRows.Length)
            {
                return ActionRow[Mathf.Clamp(column, 0, ActionRow.Length - 1)];
            }

            var letter = LetterRows[row][Mathf.Clamp(column, 0, LetterRows[row].Length - 1)].ToString();
            return Lower ? letter.ToLowerInvariant() : letter;
        }

        // Columns wrap within a row; rows wrap top to bottom. Moving between a ten-key row and the
        // four-key action row keeps the horizontal position, not the index.
        public void Move(Vector2Int direction)
        {
            if (direction.x != 0)
            {
                var length = RowLength(Row);
                Column = (Column + direction.x + length) % length;
            }

            if (direction.y != 0)
            {
                // Screen up is a smaller row index.
                var next = (Row - direction.y + RowCount) % RowCount;
                var share = (Column + 0.5f) / RowLength(Row);
                Row = next;
                Column = Mathf.Clamp(Mathf.FloorToInt(share * RowLength(Row)), 0, RowLength(Row) - 1);
            }
        }

        // Applies the selected key to the text; true when OK was pressed.
        public bool Press(ref string text, int maxLength)
        {
            var key = KeyAt(Row, Column);

            switch (key)
            {
                case ShiftKey:
                    ToggleCase();
                    return false;
                case DoneKey:
                    return true;
                case BackKey:
                    text = Backspace(text);
                    return false;
                case SpaceKey:
                    key = " ";
                    break;
            }

            if (text.Length < maxLength)
            {
                text += key;
            }

            return false;
        }

        public static string Backspace(string text) => string.IsNullOrEmpty(text) ? string.Empty : text.Substring(0, text.Length - 1);
    }
}
