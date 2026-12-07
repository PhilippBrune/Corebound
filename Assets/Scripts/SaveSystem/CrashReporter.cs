using System;
using System.IO;
using UnityEngine;

namespace Heartforge.SaveSystem
{
    // Roadmap 0.3 (owner 2026-12-01): no network, no Unity reporting. A session leaves a lock file
    // that a clean quit deletes; finding it at the next start means the game died (crash, kill, power),
    // so the previous log is copied into CrashReports/ and the main menu says where it is. Exceptions
    // are written there as they happen, because a soft-lock ends with a clean Alt+F4 and no crash.
    // Player builds only: the Editor stops Play all the time and the autopilot must not see notices.
    public static class CrashReporter
    {
        private const string FolderName = "CrashReports";
        private const string LockFileName = "session.lock";
        private const int MaxExceptionsPerSession = 20;
        private const int MaxReportFiles = 10;

        private static readonly object Gate = new object();
        private static string s_errorsPath;
        private static int s_exceptions;

        public static string Folder => Path.Combine(SaveRoot.Path, FolderName);

        // The report of the session that died, until the player has seen the notice.
        public static string PendingReport { get; private set; }

        public static bool NoticeOpen { get; private set; }

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            if (Application.isEditor)
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(Folder);
                var lockPath = Path.Combine(SaveRoot.Path, LockFileName);
                var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

                if (File.Exists(lockPath))
                {
                    PendingReport = WriteCrashReport(lockPath, stamp);
                }

                File.WriteAllText(lockPath, "version " + Application.version + "\nstarted " + DateTime.UtcNow.ToString("u") + "\n");
                s_errorsPath = Path.Combine(Folder, "errors_" + stamp + ".txt");
                PruneOldReports();
                Application.quitting += () => TryDelete(lockPath);
                Application.logMessageReceivedThreaded += OnLog;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[CrashReporter] disabled: " + exception.Message);
            }
        }

        public static void OpenNotice()
        {
            if (PendingReport == null || NoticeOpen)
            {
                return;
            }

            NoticeOpen = true;
            Changed?.Invoke();
        }

        public static void CloseNotice(bool openFolder)
        {
            if (!NoticeOpen)
            {
                return;
            }

            if (openFolder)
            {
                Application.OpenURL(new Uri(Folder).AbsoluteUri);
            }

            NoticeOpen = false;
            PendingReport = null;
            Changed?.Invoke();
        }

        private static string WriteCrashReport(string lockPath, string stamp)
        {
            var reportPath = Path.Combine(Folder, "crash_" + stamp + ".txt");
            var previousLog = Path.Combine(Path.GetDirectoryName(Application.consoleLogPath) ?? string.Empty, "Player-prev.log");
            var log = File.Exists(previousLog) ? File.ReadAllText(previousLog) : "(Player-prev.log not found)";
            File.WriteAllText(reportPath,
                "Heartforge ended without quitting.\n" + File.ReadAllText(lockPath)
                + "found " + DateTime.UtcNow.ToString("u") + " by version " + Application.version + "\n"
                + "OS " + SystemInfo.operatingSystem + " | GPU " + SystemInfo.graphicsDeviceName + " | RAM " + SystemInfo.systemMemorySize + " MB\n"
                + "Unity's own crash dump, if any: %TEMP%\\" + Application.companyName + "\\" + Application.productName + "\\Crashes\n"
                + "\n----- previous log -----\n" + log);
            return reportPath;
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Exception)
            {
                return;
            }

            lock (Gate)
            {
                if (s_exceptions >= MaxExceptionsPerSession)
                {
                    return;
                }

                s_exceptions++;

                try
                {
                    File.AppendAllText(s_errorsPath, DateTime.Now.ToString("HH:mm:ss") + " " + message + "\n" + stackTrace + "\n");
                }
                catch (Exception)
                {
                    // Logging here would re-enter this handler; a lost line is the lesser harm.
                }
            }
        }

        private static void PruneOldReports()
        {
            var files = new DirectoryInfo(Folder).GetFiles("*.txt");
            Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));

            for (var index = MaxReportFiles; index < files.Length; index++)
            {
                TryDelete(files[index].FullName);
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception)
            {
                // A report or lock that cannot be deleted is harmless; the next start tries again.
            }
        }
    }
}
