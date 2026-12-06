using System.IO;
using Heartforge.UI;
using UnityEditor;
using UnityEngine;

namespace Heartforge.EditorTools
{
    // Agents preview the quit screen without closing anything: in Play Mode write "show" into
    // QuitScreenRequest.txt in the project root. It plays with PreviewOnly set (it fades and stays
    // in the game) and photographs itself at 1.2 s (the sweep) and 2.6 s (saved) into
    // Temp/AutopilotShots/quit_screen_*.png. Lines go to Editor.log behind [QuitScreen].
    [InitializeOnLoad]
    internal static class QuitScreenPreview
    {
        private const string RequestFile = "QuitScreenRequest.txt";
        private static double s_nextPoll;
        private static double s_startedAt = -1d;
        private static int s_shots;

        static QuitScreenPreview()
        {
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (s_startedAt >= 0d)
            {
                TickShots();
                return;
            }

            if (EditorApplication.timeSinceStartup < s_nextPoll)
            {
                return;
            }

            s_nextPoll = EditorApplication.timeSinceStartup + 1d;
            var path = Path.Combine(Directory.GetCurrentDirectory(), RequestFile);

            if (!File.Exists(path) || !EditorApplication.isPlaying)
            {
                return;
            }

            var request = File.ReadAllText(path).Trim();
            File.Delete(path);

            if (request != "show")
            {
                Debug.LogWarning("[QuitScreen] unknown request: " + request);
                return;
            }

            QuitScreen.PreviewOnly = true;
            QuitScreen.Begin();
            s_startedAt = EditorApplication.timeSinceStartup;
            s_shots = 0;
            Debug.Log("[QuitScreen] preview started");
        }

        private static void TickShots()
        {
            var elapsed = EditorApplication.timeSinceStartup - s_startedAt;
            var folder = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "AutopilotShots");

            if (s_shots == 0 && elapsed >= 1.2d)
            {
                Directory.CreateDirectory(folder);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "quit_screen_sweep.png"));
                s_shots = 1;
            }
            else if (s_shots == 1 && elapsed >= 2.6d)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "quit_screen_saved.png"));
                s_shots = 2;
            }
            else if (s_shots == 2 && (!QuitScreen.IsShowing || elapsed > 10d))
            {
                Debug.Log("[QuitScreen] preview ended after " + elapsed.ToString("0.0") + " s");
                QuitScreen.PreviewOnly = false;
                s_startedAt = -1d;
            }
        }
    }
}
