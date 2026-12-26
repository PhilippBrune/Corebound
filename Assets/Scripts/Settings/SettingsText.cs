using Heartforge.UI;

namespace Heartforge.Settings
{
    // German for SettingsDefinition_Default.asset (Open Topics 3.0b). The asset holds English only
    // and its options are keyed by SettingsOptionKey, so the German sits here beside those keys;
    // the English stays the asset's, where the Inspector edits it.
    public static class SettingsText
    {
        public static string Tab(SettingsDefinitionData.CategoryDefinition category)
        {
            switch (category.CategoryType)
            {
                case SettingsCategoryType.Graphics:
                    return LocalizationService.Resolve(category.Label, "Grafik");
                case SettingsCategoryType.Accessibility:
                    return LocalizationService.Resolve(category.Label, "Barrierefreiheit");
                case SettingsCategoryType.Controls:
                    return LocalizationService.Resolve(category.Label, "Steuerung");
                default:
                    return category.Label;
            }
        }

        public static string Label(SettingsDefinitionData.OptionDefinition option)
        {
            return LocalizationService.Resolve(option.Label, German(option.Key).Label ?? option.Label);
        }

        public static string Description(SettingsDefinitionData.OptionDefinition option)
        {
            return LocalizationService.Resolve(option.Description, German(option.Key).Description ?? option.Description);
        }

        public static string Choice(SettingsDefinitionData.OptionDefinition option, int index)
        {
            var labels = option.ChoiceLabels;

            if (labels == null || labels.Length == 0)
            {
                return string.Empty;
            }

            index = UnityEngine.Mathf.Clamp(index, 0, labels.Length - 1);
            var german = German(option.Key).Choices;
            return LocalizationService.Resolve(labels[index], german != null && index < german.Length ? german[index] : labels[index]);
        }

        // Playtest 2026-12-09 D-1: what the value being previewed does, under the option's general
        // description. Empty for options whose value speaks for itself.
        public static string ValueDetail(SettingsOptionKey key, float value)
        {
            var index = UnityEngine.Mathf.RoundToInt(value);

            switch (key)
            {
                case SettingsOptionKey.QualityPreset:
                    return QualityDetail(index);
                case SettingsOptionKey.ControlProfile:
                    var detail = ControlProfileDetail(index);
                    return detail.Length == 0 ? detail : detail + " " + LocalizationService.Resolve(
                        "Controller only - mouse and keyboard are not affected.",
                        "Nur Controller - Maus und Tastatur bleiben, wie sie sind.");
                case SettingsOptionKey.ControllerAimAssistStrength:
                    return LocalizationService.Resolve("0% turns it off.", "0 % schaltet sie ab.");
                default:
                    return string.Empty;
            }
        }

        // Decision D6: what each preset turns on.
        private static string QualityDetail(int index)
        {
            switch (index)
            {
                case 0:
                    return LocalizationService.Resolve("Low: no glow, 40% effect density.",
                        "Niedrig: kein Leuchten, 40 % Effektdichte.");
                case 1:
                    return LocalizationService.Resolve("Medium: no glow, 70% effect density.",
                        "Mittel: kein Leuchten, 70 % Effektdichte.");
                case 2:
                    return LocalizationService.Resolve("High: glow on bright effects, all effects.",
                        "Hoch: Leuchten auf hellen Effekten, alle Effekte.");
                default:
                    return string.Empty;
            }
        }

        // The order of RebindProfile_* in InputRebindManager._profiles and the asset's choice labels.
        private static string ControlProfileDetail(int index)
        {
            switch (index)
            {
                case 0:
                    return LocalizationService.Resolve("Default: no changes.", "Standard: keine Änderungen.");
                case 1:
                    return LocalizationService.Resolve("Shoulder Fire: fire on RB instead of RT.",
                        "Feuern auf Schultertaste: Feuern auf RB statt RT.");
                case 2:
                    return LocalizationService.Resolve("Swap Confirm/Cancel: A and B swapped in menus and in build mode.",
                        "Bestätigen/Abbrechen getauscht: A und B sind in Menüs und im Baumodus vertauscht.");
                case 3:
                    return LocalizationService.Resolve("Southpaw: move on the right stick, aim on the left.",
                        "Linkshänder: Bewegen mit dem rechten Stick, Zielen mit dem linken.");
                default:
                    return string.Empty;
            }
        }

        public static string OnOff(bool on)
        {
            return on ? LocalizationService.Resolve("On", "An") : LocalizationService.Resolve("Off", "Aus");
        }

        private readonly struct Entry
        {
            public Entry(string label, string description, params string[] choices)
            {
                Label = label;
                Description = description;
                Choices = choices.Length > 0 ? choices : null;
            }

            public string Label { get; }

            public string Description { get; }

            public string[] Choices { get; }
        }

        private static Entry German(SettingsOptionKey key)
        {
            switch (key)
            {
                case SettingsOptionKey.MusicVolume:
                    return new Entry("Musik", "Lautstärke der Musik im Hauptmenü und in Runs.");
                case SettingsOptionKey.SfxVolume:
                    return new Entry("Effekt-Lautstärke", "Lautstärke der Rückmeldungen im Kampf und in Menüs.");
                case SettingsOptionKey.UiVolume:
                    return new Entry("Menü-Lautstärke", "Lautstärke der Töne für Fokus, Bestätigen und Abbrechen.");
                case SettingsOptionKey.QualityPreset:
                    return new Entry("Qualität", "Wechselt zwischen schlanker, ausgewogener und reicherer Darstellung.", "Niedrig", "Mittel", "Hoch");
                case SettingsOptionKey.ResolutionPreset:
                    return new Entry("Auflösung", "Wählt die Fensterauflösung.");
                case SettingsOptionKey.FullscreenMode:
                    return new Entry("Anzeigemodus",
                        "Fenster hat eine Titelleiste; Rahmenloses Fenster hat keine und sitzt mittig in der gewählten Auflösung; die beiden Vollbildmodi füllen den ganzen Bildschirm.",
                        "Fenster", "Randloses Vollbild", "Exklusives Vollbild", "Rahmenloses Fenster");
                case SettingsOptionKey.VSync:
                    return new Entry("VSync", "Bindet die Bildausgabe an die Bildwiederholrate des Monitors - gleichmäßigeres Bildtempo.");
                case SettingsOptionKey.ScreenShakeIntensity:
                    return new Entry("Bildschirmwackeln", "Verringert das Kamerawackeln, ohne Treffer schwerer lesbar zu machen.");
                case SettingsOptionKey.EffectsIntensity:
                    return new Entry("Effektstärke", "Steuert die Dichte der Effekte im Kampf und in der Oberfläche.");
                case SettingsOptionKey.HudScale:
                    return new Entry("HUD-Größe", "Vergrößert oder verkleinert das HUD für bessere Lesbarkeit.");
                case SettingsOptionKey.ShowRunTimer:
                    return new Entry("Run-Uhr anzeigen", "Zeigt die Run-Zeit und den Stufenfortschritt im HUD. Standardmäßig aus.");
                case SettingsOptionKey.ShowLowHealthWarning:
                    return new Entry("Warnung bei wenig Leben", "Ein roter Rand pulsiert am Bildrand, solange du unter 25 % Leben hast.");
                case SettingsOptionKey.HitStopIntensity:
                    return new Entry("Treffer-Stopp", "Wie lange das Bild bei kritischen Treffern und Kills kurz anhält. 0 % schaltet es ab.");
                case SettingsOptionKey.ShowCoreAlerts:
                    return new Entry("Kern-Warnungen",
                        "Bedrohungslinien zum Kern, eine Markierung, wenn er außerhalb des Bildes liegt, und ein Pulsieren am Bildrand, wenn er getroffen wird.");
                case SettingsOptionKey.Language:
                    return new Entry("Sprache", "Schaltet alle Texte im Spiel zwischen Englisch und Deutsch um.");
                case SettingsOptionKey.ShowScreenHints:
                    return new Entry("Bildschirm-Hinweise", "Eine kurze Karte beim ersten Öffnen eines Bildschirms, die sagt, was du dort tust.");
                case SettingsOptionKey.ResetScreenHints:
                    return new Entry("Hinweise wieder zeigen", "Jeder Bildschirm zeigt seine Karte noch einmal, ab dem nächsten Öffnen.");
                case SettingsOptionKey.PlayTutorial:
                    return new Entry("Tutorial spielen", "Ein geführter Run, der das Spiel Schritt für Schritt erklärt. Er zahlt keine Skillpunkte und keine Legierung.");
                case SettingsOptionKey.Brightness:
                    return new Entry("Helligkeit", "Macht das ganze Bild heller oder dunkler. Mit Windows-HDR sind 100 % die Weißhelligkeit aus Windows.");
                case SettingsOptionKey.InputDevice:
                    return new Entry("Eingabegerät", "Automatisch folgt dem zuletzt benutzten Gerät; Controller und Maus legen es fest.",
                        "Automatisch", "Controller", "Maus und Tastatur");
                case SettingsOptionKey.ControllerAimAssistStrength:
                    return new Entry("Zielhilfe (Controller)", "Stellt ein, wie stark die Waffen am Controller sanft zum Ziel ziehen.");
                case SettingsOptionKey.ControlProfile:
                    return new Entry("Steuerungsprofil", "Legt ein vordefiniertes Belegungsprofil auf die Eingabeaktionen.",
                        "Standard", "Feuern auf Schultertaste", "Bestätigen/Abbrechen getauscht", "Linkshänder");
                default:
                    return default;
            }
        }
    }
}
