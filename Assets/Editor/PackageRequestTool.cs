using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Heartforge.EditorTools
{
    // Agents add a package without the Package Manager window: write "add <package name>" into
    // PackageRequest.txt in the project root (no version: Unity picks the one this Editor
    // recommends). The result goes to Editor.log behind [Packages]. Added for COOP_ONLINE step 1
    // (Netcode for GameObjects, owner's go 2026-11-23).
    [InitializeOnLoad]
    internal static class PackageRequestTool
    {
        private const string RequestFile = "PackageRequest.txt";
        private const double PollSeconds = 1.0;

        private static AddRequest s_add;
        private static double s_nextPoll;

        static PackageRequestTool()
        {
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (s_add != null)
            {
                if (!s_add.IsCompleted)
                {
                    return;
                }

                Debug.Log(s_add.Status == StatusCode.Success
                    ? "[Packages] added " + s_add.Result.packageId
                    : "[Packages] failed: " + (s_add.Error != null ? s_add.Error.message : "unknown"));
                s_add = null;
                return;
            }

            if (EditorApplication.timeSinceStartup < s_nextPoll)
            {
                return;
            }

            s_nextPoll = EditorApplication.timeSinceStartup + PollSeconds;
            var path = Path.Combine(Directory.GetCurrentDirectory(), RequestFile);

            if (!File.Exists(path))
            {
                return;
            }

            var request = File.ReadAllText(path).Trim();
            File.Delete(path);

            if (request.StartsWith("add "))
            {
                var name = request.Substring(4).Trim();
                Debug.Log("[Packages] adding " + name);
                s_add = Client.Add(name);
            }
            else
            {
                Debug.LogWarning("[Packages] unknown request: " + request);
            }
        }
    }
}
