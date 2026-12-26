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
            return IsGamepad(reader) && !SeatsDifferInDevice() ? key : key + Muted(LocalizationService.Resolve(" / click", " / Klick"));
        }

        public static string CancelKey(IInputReader reader)
        {
            var key = Key(reader, "Cancel", "B", "Esc");
            return IsGamepad(reader) && !SeatsDifferInDevice() ? key : key + Muted(LocalizationService.Resolve(" / right-click", " / Rechtsklick"));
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
        // PLAYTEST_2026-12-09 E2: in local co-op the seats can hold different devices while every screen
        // asks P1's reader, so a pad guest read "ENTER". Then both labels show, pad first ("A / ENTER").
        public static string Key(IInputReader reader, string map, string action, string gamepadFallback, string keyboardFallback)
        {
            if (SeatsDifferInDevice())
            {
                return Paint(Label(reader, map, action, true, gamepadFallback) + " / " + Label(reader, map, action, false, keyboardFallback));
            }

            var gamepad = IsGamepad(reader);
            return Paint(Label(reader, map, action, gamepad, gamepad ? gamepadFallback : keyboardFallback));
        }

        // For a co-op column that belongs to one seat and is asked with that seat's own reader: its device only.
        public static string SeatKey(IInputReader reader, string action, string gamepadFallback, string keyboardFallback)
        {
            var gamepad = IsGamepad(reader);
            return Paint(Label(reader, "UI", action, gamepad, gamepad ? gamepadFallback : keyboardFallback));
        }

        private static string Label(IInputReader reader, string map, string action, bool gamepad, string fallback)
        {
            var concrete = reader as HeartforgeInputReader;
            var label = concrete != null ? concrete.GetBindingDisplayString(map, action, gamepad ? "Gamepad" : "Keyboard&Mouse") : null;
            return ShortKeyName(string.IsNullOrWhiteSpace(label) ? fallback : label).ToUpperInvariant();
        }

        // True when two local co-op seats' readers disagree on pad versus keyboard. Single player: false.
        public static bool SeatsDifferInDevice()
        {
            if (!Heartforge.Gameplay.Coop.CoopSession.IsActive)
            {
                return false;
            }

            var seats = Heartforge.Gameplay.Coop.CoopSession.Seats;
            bool? first = null;

            for (var index = 0; index < seats.Count; index++)
            {
                var reader = seats[index] != null ? seats[index].Reader : null;

                if (reader == null)
                {
                    continue;
                }

                if (first.HasValue && first.Value != reader.IsUsingGamepad)
                {
                    return true;
                }

                first = reader.IsUsingGamepad;
            }

            return false;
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
