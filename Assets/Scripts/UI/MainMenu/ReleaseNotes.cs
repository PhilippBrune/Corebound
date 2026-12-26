using System;
using System.IO;
using UnityEngine;

namespace Heartforge.UI.MainMenu
{
    // Playtest 2026-11-18 (Q7, Q19, Q20): "What's new" - every version's notes, newest first, from
    // StreamingAssets/ReleaseNotes.json so a new version is one entry in a text file. Opened from the
    // button beside the profile chip or with the View button / I; marked unread until opened once
    // after a new version arrives. Static, because the input handler and the presenter both need it.
    public static class ReleaseNotes
    {
        private const string FileName = "ReleaseNotes.json";
        private const string SeenKey = "Heartforge.ReleaseNotesSeen";

        [Serializable]
        public sealed class Version
        {
            public string version = string.Empty;
            public string date = string.Empty;
            public string[] en = Array.Empty<string>();
            public string[] de = Array.Empty<string>();
        }

        [Serializable]
        private sealed class NotesFile
        {
            public Version[] versions = Array.Empty<Version>();
        }

        private static Version[] _versions;

        public static event Action Changed;

        public static bool IsOpen { get; private set; }

        public static int Scroll { get; private set; }

        // Playtest 0.2.0: a tab per version on the left; ▲ ▼ picks one, the panel shows only its lines.
        public static int Selected { get; private set; }

        public static void SelectBy(int direction) => Select(Selected + direction);

        public static void Select(int index)
        {
            var next = Mathf.Clamp(index, 0, Mathf.Max(0, Versions.Length - 1));

            if (next != Selected)
            {
                Selected = next;
                Scroll = 0;
                Changed?.Invoke();
            }
        }

        public static Version[] Versions => _versions ??= Load();

        public static bool HasUnread
        {
            get
            {
                var newest = Versions.Length > 0 ? Versions[0].version : null;
                return !string.IsNullOrEmpty(newest) && ReadSeen() != newest;
            }
        }

        public static void Open()
        {
            if (IsOpen)
            {
                return;
            }

            IsOpen = true;
            Scroll = 0;
            Selected = 0;

            if (Versions.Length > 0)
            {
                WriteSeen(Versions[0].version);
            }

            Changed?.Invoke();
        }

        public static void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            Changed?.Invoke();
        }

        public static void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        // Lines, three per step: 0.1.5 alone is longer than the panel. The view sets MaxScroll.
        public static int MaxScroll { get; set; }

        // Wheel input to scroll steps, one per notch (UIScrollUtility.WheelToPixels): a touchpad's small
        // per-frame values add up in carry instead of each scrolling a whole step. Wheel up scrolls up (-1).
        public static int WheelSteps(ref float carry, float rawScroll)
        {
            carry += Heartforge.UI.UIScrollUtility.WheelToPixels(rawScroll) / Heartforge.UI.UIScrollUtility.PixelsPerNotch;
            var notches = (int)carry;
            carry -= notches;
            return -notches;
        }

        public static void ScrollBy(int direction)
        {
            var next = Mathf.Clamp(Scroll + direction * 3, 0, Mathf.Max(0, MaxScroll));

            if (next != Scroll)
            {
                Scroll = next;
                Changed?.Invoke();
            }
        }

        private static Version[] Load()
        {
            try
            {
                var path = Path.Combine(Application.streamingAssetsPath, FileName);

                if (File.Exists(path))
                {
                    var file = JsonUtility.FromJson<NotesFile>(File.ReadAllText(path));

                    if (file != null && file.versions != null)
                    {
                        return file.versions;
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[ReleaseNotes] could not read " + FileName + ": " + exception.Message);
            }

            return Array.Empty<Version>();
        }

        // Per install, not per profile: a version is new to the machine, whoever plays on it.
        private static string ReadSeen()
        {
            try
            {
                return PlayerPrefs.GetString(SeenKey, string.Empty);
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static void WriteSeen(string version)
        {
            PlayerPrefs.SetString(SeenKey, version ?? string.Empty);
            PlayerPrefs.Save();
        }
    }
}
