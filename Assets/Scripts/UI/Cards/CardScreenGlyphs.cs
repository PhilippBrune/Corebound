using Heartforge.Input;

namespace Heartforge.UI.Cards
{
    // The glyph bar under the reward and shop cards (suggestion 15: "A take / B skip / ◄► compare",
    // replacing the hint sentence that ran over the panel edge, Open Topics 3.0). Keys come from the
    // active device's real bindings, so a rebind or a switch to the pad shows the right button.
    public static class CardScreenGlyphs
    {
        private const string KeyColor = "#FFD27A";
        private const string Gap = "          ";

        public static string ConfirmKey(IInputReader reader)
        {
            var key = Key(reader, "Confirm", "A", "Enter");
            return IsGamepad(reader) ? key : key + Muted(LocalizationService.Resolve(" / click", " / Klick"));
        }

        public static string CancelKey(IInputReader reader)
        {
            var key = Key(reader, "Cancel", "B", "Esc");
            return IsGamepad(reader) ? key : key + Muted(LocalizationService.Resolve(" / right-click", " / Rechtsklick"));
        }

        public static string CompareKey()
        {
            return Paint("◄ ►");
        }

        public static string Key(IInputReader reader, string action, string gamepadFallback, string keyboardFallback)
        {
            return Key(reader, "UI", action, gamepadFallback, keyboardFallback);
        }

        // For actions outside the UI map: the intermission's build (Gameplay/Interact) and weapons
        // (System/Loadout) keys.
        public static string Key(IInputReader reader, string map, string action, string gamepadFallback, string keyboardFallback)
        {
            var gamepad = IsGamepad(reader);
            var concrete = reader as HeartforgeInputReader;
            var label = concrete != null ? concrete.GetBindingDisplayString(map, action, gamepad ? "Gamepad" : "Keyboard&Mouse") : null;

            if (string.IsNullOrWhiteSpace(label))
            {
                label = gamepad ? gamepadFallback : keyboardFallback;
            }

            return Paint(ShortKeyName(label).ToUpperInvariant());
        }

        // The Input System names keys in the keyboard layout's language ("Eingabe" on a German
        // keyboard, first HUD capture 2026-10-21); the game's text is English or German by its own
        // setting, so the common keys get one short name.
        private static string ShortKeyName(string label)
        {
            switch (label.Trim().ToLowerInvariant())
            {
                case "eingabe":
                case "return":
                    return "Enter";
                case "escape":
                    return "Esc";
                case "tabulator":
                    return "Tab";
                case "leertaste":
                case "space":
                    return "Space";
                default:
                    return label;
            }
        }

        // Empty parts are dropped, so an action that is not available (no rerolls left) just
        // leaves the bar.
        public static string Join(params string[] parts)
        {
            var result = string.Empty;

            for (var index = 0; index < parts.Length; index++)
            {
                if (string.IsNullOrEmpty(parts[index]))
                {
                    continue;
                }

                result += (result.Length > 0 ? Gap : string.Empty) + parts[index];
            }

            return result;
        }

        private static bool IsGamepad(IInputReader reader)
        {
            return reader != null && reader.IsUsingGamepad;
        }

        public static string Paint(string key)
        {
            return "<color=" + KeyColor + "><b>" + key + "</b></color>";
        }

        private static string Muted(string text)
        {
            return "<color=#B9B2A6>" + text + "</color>";
        }
    }
}
