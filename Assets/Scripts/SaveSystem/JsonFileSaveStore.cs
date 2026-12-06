using System;
using System.IO;
using UnityEngine;

namespace Heartforge.SaveSystem
{
    public sealed class JsonFileSaveStore
    {
        public event Action<string, string> SaveFailed;

        // Any store's failure, for the quit screen, which must not say "Saved" after one.
        public static event Action<string, string> AnySaveFailed;

        public event Action<string, string> LoadFailed;

        public bool TryLoad<T>(string path, out T data) where T : class
        {
            data = null;

            if (File.Exists(path) && TryReadFile(path, out data))
            {
                return true;
            }

            // The primary file is corrupt, or missing: a File.Replace that fails halfway (Win32 1176/1177,
            // often a virus scanner) leaves the old data only in .bak. Without this the caller would
            // write defaults over the profile.
            var backupPath = path + ".bak";

            if (File.Exists(backupPath) && TryReadFile(backupPath, out data))
            {
                Debug.LogWarning("Heartforge: recovered save data for '" + path + "' from backup file.");
                return true;
            }

            KeepUnreadableFile(path);
            return false;
        }

        public bool Save<T>(string path, T data) where T : class
        {
            try
            {
                var directoryPath = Path.GetDirectoryName(path);

                if (!string.IsNullOrWhiteSpace(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                var json = JsonUtility.ToJson(data, true);
                var tempPath = path + ".tmp";
                File.WriteAllText(tempPath, json);

                if (File.Exists(path))
                {
                    // Atomic swap: the previous good file becomes the backup, the new file
                    // becomes current, in one filesystem operation. A crash mid-write leaves
                    // either the old file or the new one intact, never a half-written file.
                    var backupPath = path + ".bak";
                    File.Replace(tempPath, path, backupPath);
                }
                else
                {
                    File.Move(tempPath, path);
                }

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("Heartforge: failed to save '" + path + "': " + exception.Message);
                SaveFailed?.Invoke(path, exception.Message);
                AnySaveFailed?.Invoke(path, exception.Message);
                return false;
            }
        }

        // The caller now saves defaults, and two saves later both the file and its .bak are gone; a copy
        // outside that rotation keeps the bytes for a hand repair.
        private static void KeepUnreadableFile(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                File.Copy(path, path + ".broken", true);
                Debug.LogError("Heartforge: '" + path + "' and its backup are unreadable; kept a copy as .broken.");
            }
            catch (Exception exception)
            {
                Debug.LogError("Heartforge: could not keep a copy of unreadable '" + path + "': " + exception.Message);
            }
        }

        private bool TryReadFile<T>(string path, out T data) where T : class
        {
            try
            {
                var json = File.ReadAllText(path);
                data = JsonUtility.FromJson<T>(json);
                return data != null;
            }
            catch (Exception exception)
            {
                Debug.LogError("Heartforge: failed to load '" + path + "': " + exception.Message);
                LoadFailed?.Invoke(path, exception.Message);
                data = null;
                return false;
            }
        }
    }
}
