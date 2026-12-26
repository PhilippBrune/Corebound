using System;
using System.Collections.Generic;
using Heartforge.Input;
using Heartforge.SaveSystem;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI
{
    // Playtest 2026-11-18 (Q10, Q21): the first time a profile opens one of ten screens, a small card
    // at the top says in two or three sentences what you do there. Confirm, Cancel or a click on the
    // card closes it; it also goes when its screen closes. Seen per profile, switched off or reset in
    // Settings > Controls; never in the guided tutorial run, which explains itself, and not while the
    // autopilot plays unless its `hints` variant asks for them.
    public static class ScreenHints
    {
        private const float CardWidth = 900f;
        private const float CardHeight = 196f;
        private const float CardTop = 34f;
        private const float EnabledCacheSeconds = 1f;

        private static readonly Dictionary<string, (string TitleEn, string TitleDe, string TextEn, string TextDe)> Texts =
            new Dictionary<string, (string, string, string, string)>
            {
                { "newrun", ("New Run", "Neuer Run",
                    "Pick a class and a start weapon, then start the run. The Sets page shows what several copies of one weapon give you.",
                    "Wähle eine Klasse und eine Startwaffe und starte den Run. Die Set-Seite zeigt, was mehrere Kopien einer Waffe bringen.") },
                { "progression", ("Progression", "Fortschritt",
                    "Spend what your runs earn: Alloy on unlocks and upgrades, Skill Points in your class's tree. Everything here stays from run to run.",
                    "Gib aus, was deine Runs einbringen: Legierung für Freischaltungen und Upgrades, Skillpunkte im Baum deiner Klasse. Alles hier bleibt von Run zu Run.") },
                { "records", ("Records", "Records",
                    "Your past runs, the cards you have found, the Core Logs and the credits. Endless has its own tab with the leaderboard.",
                    "Deine bisherigen Runs, die gefundenen Karten, die Kern-Logs und die Credits. Endless hat einen eigenen Tab mit der Bestenliste.") },
                { "settings", ("Settings", "Einstellungen",
                    "A change shows at once. Apply keeps it, Cancel takes it back, and each tab can go back to its defaults.",
                    "Eine Änderung wirkt sofort. Übernehmen behält sie, Abbrechen nimmt sie zurück, und jeder Tab lässt sich auf Standard setzen.") },
                { "profiles", ("Profiles", "Profile",
                    "Three separate saves, each with its own progress and settings. R or Y renames one; holding Confirm on the delete row deletes it.",
                    "Drei getrennte Spielstände, jeder mit eigenem Fortschritt und eigenen Einstellungen. R oder Y benennt eines um, Halten von Bestätigen auf der Löschen-Zeile löscht es.") },
                { "reward", ("Card reward", "Kartenbelohnung",
                    "Pick one card. It lasts for the rest of the run, and its face shows its rarity and what it changes in numbers.",
                    "Wähle eine Karte. Sie gilt für den Rest des Runs, und ihre Vorderseite zeigt die Seltenheit und in Zahlen, was sie ändert.") },
                { "shop", ("Shop", "Shop",
                    "Spend Scrap on cards and tower upgrades before the next wave. Skip it when you would rather keep the Scrap for new towers.",
                    "Gib Schrott für Karten und Turm-Upgrades aus, bevor die nächste Welle kommt. Überspringe den Shop, wenn du den Schrott lieber für neue Türme behältst.") },
                { "towerbuild", ("Building towers", "Türme bauen",
                    "Stand on a free socket between waves and pick a tower. Standing on a built tower lets you upgrade it.",
                    "Stell dich zwischen den Wellen auf einen freien Sockel und wähle einen Turm. Auf einem gebauten Turm baust du ihn aus.") },
                { "loadout", ("Weapons", "Waffen",
                    "Copies of one weapon form a set and grow stronger together. Here you upgrade, swap or sell what sits in a slot.",
                    "Kopien einer Waffe bilden ein Set und werden gemeinsam stärker. Hier rüstest du auf, tauschst oder verkaufst, was auf einem Platz liegt.") },
                { "teamcards", ("Team cards", "Teamkarten",
                    "A card with the Team tag helps the whole team, not only the one who takes it. Each of you still picks one card.",
                    "Eine Karte mit dem Team-Tag hilft dem ganzen Team, nicht nur dem, der sie nimmt. Jeder von euch wählt trotzdem eine Karte.") },
                { "pause", ("Pause", "Pause",
                    "The run waits while this is open. The tabs list your cards and relics and the numbers of you and your towers.",
                    "Der Run wartet, solange das offen ist. Die Tabs zeigen deine Karten und Relikte und die Werte von dir und deinen Türmen.") },
            };

        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static string s_seenProfile;
        private static float s_enabledCheckedAt = -10f;
        private static bool s_enabled = true;
        private static Func<bool> s_stillOpen;
        private static int s_shownFrame = -1;

        private static GameObject s_root;
        private static RectTransform s_card;
        private static Text s_title;
        private static Text s_text;
        private static Text s_footer;

        public static bool IsShowing => s_root != null && s_root.activeSelf;

        public static int SeenCount
        {
            get
            {
                LoadSeen();
                return Seen.Count;
            }
        }

        // `stillOpen` is asked every frame; the card goes as soon as its screen does.
        public static void Show(string id, Func<bool> stillOpen)
        {
            if (IsShowing || IsSuppressed() || !Texts.TryGetValue(id, out var text))
            {
                return;
            }

            LoadSeen();

            if (Seen.Contains(id) || !IsEnabled())
            {
                return;
            }

            Seen.Add(id);
            SaveSeen();
            EnsureBuilt();
            s_title.text = LocalizationService.Resolve(text.TitleEn, text.TitleDe);
            s_text.text = LocalizationService.Resolve(text.TextEn, text.TextDe);
            var reader = Heartforge.Input.HeartforgeInputReader.FindPrimary();
            s_footer.text = Heartforge.UI.Cards.CardScreenGlyphs.ConfirmKey(reader) + "  " + LocalizationService.Resolve("Got it", "Verstanden");
            s_stillOpen = stillOpen;
            s_shownFrame = Time.frameCount;
            s_root.SetActive(true);
            InputHold.Holder = Hide;
        }

        // PLAYTEST_2026-12-09 E7: the first reward that offers a team card. Called beside the "reward"
        // hint, which goes first because only one card shows at a time.
        public static void ShowTeamCards(IReadOnlyList<Heartforge.Gameplay.Cards.CardData> offer, Func<bool> stillOpen)
        {
            for (var index = 0; offer != null && index < offer.Count; index++)
            {
                if (offer[index] != null && offer[index].HasTag(Heartforge.Gameplay.Cards.CardTagType.Team))
                {
                    Show("teamcards", stillOpen);
                    return;
                }
            }
        }

        public static void Hide()
        {
            if (InputHold.Holder == (Action)Hide)
            {
                InputHold.Holder = null;
            }

            s_stillOpen = null;

            if (s_root != null)
            {
                s_root.SetActive(false);
            }
        }

        public static void ResetAll()
        {
            LoadSeen();
            Seen.Clear();
            SaveSeen();
        }

        private static bool IsSuppressed()
        {
#if UNITY_EDITOR
            return UnityEditor.SessionState.GetBool("Heartforge.DebugAutopilot.ActiveSession", false)
                && !UnityEditor.SessionState.GetBool(DebugHintsSessionKey, false);
#else
            return false;
#endif
        }

        public const string DebugHintsSessionKey = "Heartforge.Autopilot.Hints";

        // Autopilot `hints` also replays the once-per-profile hints kept in the meta save (the shield),
        // because Profile 2 has seen them all.
        public static bool DebugReplayProfileHints
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.SessionState.GetBool(DebugHintsSessionKey, false);
#else
                return false;
#endif
            }
        }

        private static bool IsEnabled()
        {
            if (Time.unscaledTime - s_enabledCheckedAt < EnabledCacheSeconds)
            {
                return s_enabled;
            }

            s_enabledCheckedAt = Time.unscaledTime;
            var manager = UnityEngine.Object.FindFirstObjectByType<Heartforge.Settings.SettingsManager>();
            var settings = manager != null ? manager.RuntimeSettings : null;
            settings ??= LocalProfileSaveManager.Instance != null ? LocalProfileSaveManager.Instance.LoadSettingsSaveData(new SettingsSaveData()) : null;
            s_enabled = settings == null || settings.ShowScreenHints;
            return s_enabled;
        }

        private static void LoadSeen()
        {
            var profile = ProfileSelection.ActiveFolderName;

            if (profile == s_seenProfile)
            {
                return;
            }

            s_seenProfile = profile;
            Seen.Clear();

            foreach (var id in PlayerPrefs.GetString(ProfileSelection.ScreenHintsKey(ProfileSelection.ActiveIndex), string.Empty).Split('|'))
            {
                if (id.Length > 0)
                {
                    Seen.Add(id);
                }
            }
        }

        private static void SaveSeen()
        {
            PlayerPrefs.SetString(ProfileSelection.ScreenHintsKey(ProfileSelection.ActiveIndex), string.Join("|", Seen));
            PlayerPrefs.Save();
        }

        private static void EnsureBuilt()
        {
            if (s_root != null)
            {
                return;
            }

            s_root = new GameObject("ScreenHints");
            UnityEngine.Object.DontDestroyOnLoad(s_root);
            var canvas = s_root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            var scaler = s_root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            s_root.AddComponent<Watcher>();

            var root = s_root.GetComponent<RectTransform>();
            var font = UIFontResolver.Resolve();
            s_card = MenuKit.AddGroup(root, "Card");
            s_card.anchorMin = s_card.anchorMax = new Vector2(0.5f, 1f);
            s_card.pivot = new Vector2(0.5f, 1f);
            s_card.anchoredPosition = new Vector2(0f, -CardTop);
            s_card.sizeDelta = new Vector2(CardWidth, CardHeight);
            var outline = MenuKit.AddWell(s_card, 0f, 0f, CardWidth, CardHeight, out _);
            outline.color = MenuKit.Accent;
            s_title = MenuKit.AddText(s_card, font, 26, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, 34f, 18f, CardWidth - 68f, 36f);
            s_text = MenuKit.AddText(s_card, font, 20, FontStyle.Normal, TextAnchor.UpperLeft, MenuKit.Ink, 34f, 62f, CardWidth - 68f, 84f);
            s_text.horizontalOverflow = HorizontalWrapMode.Wrap;
            s_footer = MenuKit.AddText(s_card, font, 17, FontStyle.Bold, TextAnchor.MiddleRight, MenuKit.Secondary, 34f, CardHeight - 46f, CardWidth - 68f, 30f);
            s_root.SetActive(false);
        }

        // Closes the card when its screen has gone, or on a click on the card itself.
        private sealed class Watcher : MonoBehaviour
        {
            private void Update()
            {
                if (s_stillOpen != null && !s_stillOpen())
                {
                    Hide();
                    return;
                }

                var mouse = UnityEngine.InputSystem.Mouse.current;

                if (mouse != null && mouse.leftButton.wasPressedThisFrame && Time.frameCount > s_shownFrame
                    && MenuKit.Contains(s_card, mouse.position.ReadValue()))
                {
                    Hide();
                }
            }
        }
    }
}
