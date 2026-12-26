using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Heartforge.SaveSystem
{
    // Save_and_Architecture.md, "Drei Profile" (owner decision 2026-09-22): the game has three profiles, each
    // with its own completely separate save state - meta progression, settings, statistics and the
    // continuable run. This class owns which one is active and how the folders are named; every
    // path in LocalProfileSaveManager is built from it.
    //
    // The choice itself lives in profile.json *next to* the profile folders, never inside one of
    // them, so switching profiles can never be lost with the profile it points at.
    public static class ProfileSelection
    {
        public const int ProfileCount = 3;
        public const int MaxNameLength = 16;
        private const string SelectionFileName = "profile.json";

        private static readonly JsonFileSaveStore Store = new JsonFileSaveStore();

        private static int _activeIndex = -1;

        // Playtest 2026-11-18 (Q8): a name per profile, empty = "Profile N". Kept here rather than in
        // the profile folder, so renaming an inactive profile never opens its save files.
        private static string[] _names = new string[ProfileCount];

        [Serializable]
        private sealed class SelectionFile
        {
            public int ActiveProfileIndex = 1;
            public string[] Names = new string[0];
        }

        public static event Action ActiveProfileChanged;

        // Fired before the active profile changes, before a profile's files are deleted and before
        // they are read directly, so batched save writes (LocalProfileSaveManager) reach the disk
        // first. A delete that ran before the flush would have its files written straight back.
        public static event Action FlushPendingWritesRequested;

        // Every save manager writes what it has queued, now (the quit screen, before it closes).
        public static void FlushAllWrites() => FlushPendingWritesRequested?.Invoke();

        // 1-based, so it matches the folder name and what the player sees.
        public static int ActiveIndex
        {
            get
            {
                if (_activeIndex < 1)
                {
                    LoadSelection();
                }

                return _activeIndex;
            }
        }

        // 1-based like ActiveIndex.
        public static string DisplayName(int index)
        {
            var name = CustomName(index);
            return name.Length > 0 ? name : Heartforge.UI.LocalizationService.Resolve("Profile ", "Profil ") + Mathf.Clamp(index, 1, ProfileCount);
        }

        public static string CustomName(int index)
        {
            _ = ActiveIndex;
            var slot = Mathf.Clamp(index, 1, ProfileCount) - 1;
            return _names[slot] ?? string.Empty;
        }

        public static void Rename(int index, string name)
        {
            _ = ActiveIndex;
            _names[Mathf.Clamp(index, 1, ProfileCount) - 1] = SanitizeName(name);
            Save();
        }

        // Printable characters only, without the < > that rich text would read as a tag; trimmed and
        // cut to MaxNameLength.
        public static string SanitizeName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            var builder = new System.Text.StringBuilder(MaxNameLength);

            foreach (var character in name)
            {
                if (!char.IsControl(character) && character != '<' && character != '>')
                {
                    builder.Append(character);
                }
            }

            var result = builder.ToString().Trim();
            return result.Length > MaxNameLength ? result.Substring(0, MaxNameLength).TrimEnd() : result;
        }

        public static string ActiveFolderName => FolderName(ActiveIndex);

        // ScreenHints keeps the screens a profile has seen here, beside the profile rather than in its
        // settings file, which the Settings screen rewrites from its own copy.
        public static string ScreenHintsKey(int index) => "Heartforge.ScreenHints." + FolderName(index);

        public static string FolderName(int index)
        {
            return "Profile_" + Mathf.Clamp(index, 1, ProfileCount).ToString("00", CultureInfo.InvariantCulture);
        }

        public static void SetActive(int index)
        {
            index = Mathf.Clamp(index, 1, ProfileCount);

            if (index == ActiveIndex)
            {
                return;
            }

            FlushPendingWritesRequested?.Invoke();
            _activeIndex = index;
            Save();
            ActiveProfileChanged?.Invoke();
        }

        // What the menu shows per row, so three profiles are told apart without opening them.
        public readonly struct ProfileSummary
        {
            public ProfileSummary(bool isUsed, int ascensionRank, int alloy, int skillPoints, bool hasRun, int runStageIndex, int level = 1, int paragonLevel = 0,
                int runWaveIndex = 0, string characterId = null, double playtimeSeconds = 0d, float levelProgress = 0f)
            {
                IsUsed = isUsed;
                RunWaveIndex = runWaveIndex;
                CharacterId = characterId ?? string.Empty;
                PlaytimeSeconds = playtimeSeconds;
                LevelProgress = levelProgress;
                AscensionRank = ascensionRank;
                Level = level;
                ParagonLevel = paragonLevel;
                Alloy = alloy;
                SkillPoints = skillPoints;
                HasRun = hasRun;
                RunStageIndex = runStageIndex;
            }

            public bool IsUsed { get; }

            public int AscensionRank { get; }

            public int Alloy { get; }

            public int SkillPoints { get; }

            public bool HasRun { get; }

            public int RunStageIndex { get; }

            public int Level { get; }

            public int ParagonLevel { get; }

            // MAIN_MENU_2026-10-26 P3-1, the profile cards: the run's wave, the class last
            // played, the time played and how far into the current level (or Paragon level).
            public int RunWaveIndex { get; }

            public string CharacterId { get; }

            public double PlaytimeSeconds { get; }

            public float LevelProgress { get; }

            // "Level 12", or "Temper 3" past the cap - how far a profile has come, which is what
            // the old "Ascension N" label stood for before Ascension moved behind the cap.
            public string ProgressLabel => Level >= MetaProgressionSaveData.MaxLevel
                ? Heartforge.UI.LocalizationService.Resolve("Temper ", "Härtung ") + ParagonLevel
                : Heartforge.UI.LocalizationService.Resolve("Level ", "Stufe ") + Level;
        }

        // Wipes a profile's four save files. The folder is kept so the next run writes into a
        // clean profile rather than recreating a half-state; the active profile can be deleted too,
        // and simply comes back empty.
        public static void DeleteProfile(int index)
        {
            FlushPendingWritesRequested?.Invoke();

            var folder = Path.Combine(SaveRoot.Path, FolderName(index));

            try
            {
                if (Directory.Exists(folder))
                {
                    // *.json* takes the .bak, .tmp and .broken copies too: TryLoad falls back to .bak when
                    // the main file is gone, so a leftover backup would bring the deleted profile back.
                    foreach (var file in Directory.GetFiles(folder, "*.json*"))
                    {
                        File.Delete(file);
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[ProfileSelection] could not delete profile " + index + ": " + exception.Message);
                return;
            }

            // A deleted profile is "Profile N" again, and shows its screen hints again.
            PlayerPrefs.DeleteKey(ScreenHintsKey(index));
            _ = ActiveIndex;
            _names[Mathf.Clamp(index, 1, ProfileCount) - 1] = string.Empty;
            Save();

            // Anything holding cached data for this profile has to drop it, exactly as on a switch.
            ActiveProfileChanged?.Invoke();
        }

        public static ProfileSummary Summarize(int index)
        {
            // Summaries read the files directly, so anything still queued has to land first.
            FlushPendingWritesRequested?.Invoke();

            var folder = Path.Combine(SaveRoot.Path, FolderName(index));

            if (!Directory.Exists(folder))
            {
                return new ProfileSummary(false, 0, 0, 0, false, 0);
            }

            var meta = ReadJson<MetaProgressionSaveData>(Path.Combine(folder, "meta.json"));
            var run = ReadJson<RunSaveData>(Path.Combine(folder, "run.json"));
            var statistics = ReadJson<StatisticsSaveData>(Path.Combine(folder, "statistics.json"));
            var used = meta != null || run != null;

            // An inactive run file is "no run": every profile has one since its first load, and
            // counting the file read as "run in stage 0" on the Profile panel (2026-10-26).
            var hasRun = run != null && run.HasActiveRun;
            var progress = meta != null && meta.ExperienceForNextLevel > 0 ? Mathf.Clamp01(meta.Experience / (float)meta.ExperienceForNextLevel) : 0f;

            return new ProfileSummary(
                used,
                meta != null ? meta.AscensionRank : 0,
                meta != null ? meta.AlloyBalance : 0,
                meta != null ? meta.SkillPointsAvailable : 0,
                hasRun,
                hasRun ? run.StageIndex : 0,
                meta != null ? meta.Level : 1,
                meta != null ? meta.ParagonLevel : 0,
                hasRun ? run.WaveIndex : 0,
                meta != null ? meta.SelectedCharacterId : null,
                statistics != null ? statistics.TotalPlaytimeSeconds : 0d,
                progress);
        }

        // A corrupt file must not stop the menu from listing the other profiles; TryLoad never throws.
        private static T ReadJson<T>(string path) where T : class => Store.TryLoad<T>(path, out var data) ? data : null;

        private static void LoadSelection()
        {
            _activeIndex = 1;
            _names = new string[ProfileCount];

            // Without a readable file or backup: profile 1, the same profile every install started with.
            if (Store.TryLoad<SelectionFile>(Path.Combine(SaveRoot.Path, SelectionFileName), out var selection))
            {
                _activeIndex = Mathf.Clamp(selection.ActiveProfileIndex, 1, ProfileCount);

                for (var index = 0; selection.Names != null && index < selection.Names.Length && index < ProfileCount; index++)
                {
                    _names[index] = SanitizeName(selection.Names[index]);
                }
            }
        }

        private static void Save()
        {
            // Through the store's tmp + Replace swap: a crash mid-write used to leave an empty file, and the
            // next start opened Profile 1 with every name gone. A failure is logged there.
            Store.Save(Path.Combine(SaveRoot.Path, SelectionFileName), new SelectionFile { ActiveProfileIndex = _activeIndex, Names = _names });
        }
    }
}
