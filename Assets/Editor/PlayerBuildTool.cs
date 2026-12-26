using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Heartforge.EditorTools
{
    // The Windows player build, from the menu or without a dialog (2026-10-12: the frameless window
    // only exists in a player, and SteamPipe uploads exactly this folder - Docs/Steam/STEAMWORKS_GUIDE.md).
    // Writing "windows" into BuildRequest.txt in the project root builds Builds/Windows/Heartforge.exe
    // from the Editor's update loop; the result goes to Editor.log behind [Build].
    //
    // The StreamingAssets art mirror is synced first: the player reads its art from there, so an
    // unmirrored file would look right in the Editor and ship missing (CLAUDE.md).
    [InitializeOnLoad]
    public static class PlayerBuildTool
    {
        public const string OutputFolder = "Builds/Windows";
        public const string ExecutableName = "Heartforge.exe";
        private const string RequestFilePath = "BuildRequest.txt";
        private static double _nextPoll;

        // Owner 2026-11-23: the studio name, not Unity's placeholder (GAME_NAME P3). It decides the save
        // folder (LocalLow/Kratossos/Heartforge) for the Editor and every build; the owner chose a fresh
        // start, so nothing is copied over from LocalLow/DefaultCompany/Heartforge.
        public const string CompanyName = "Kratossos";

        static PlayerBuildTool()
        {
            EditorApplication.update -= PollRequestFile;
            EditorApplication.update += PollRequestFile;

            if (PlayerSettings.companyName != CompanyName)
            {
                PlayerSettings.companyName = CompanyName;
                Debug.Log("[Build] company name set to " + CompanyName);
            }
        }

        [MenuItem("Heartforge/Build/Windows Player")]
        public static void BuildWindowsPlayer()
        {
            Debug.Log("[Build] " + StreamingArtMirrorTool.SyncMirror(applyChanges: true));
            AssetDatabase.Refresh();

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(OutputFolder, ExecutableName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            Debug.Log("[Build] Windows player " + PlayerSettings.bundleVersion + ": " + scenes.Length + " scenes, active target " + EditorUserBuildSettings.activeBuildTarget
                + ", to " + options.locationPathName);

            // Playtest 2026-11-18 (Q12, Q23): HDR output on a Windows HDR display (DisplayOutput). Set
            // here as well as in ProjectSettings, so an Editor that saved older Player Settings over
            // the file cannot ship a build without it.
            PlayerSettings.allowHDRDisplaySupport = true;
            PlayerSettings.useHDRDisplay = true;
            // 0.4.3 (F5): Direct3D 11 only. Under Auto (DX12) the Editor hung four times on a D3D12 fence that was
            // never signalled, twice the frame after a ScreenCapture, and the game captures too (RunMoments, QuitScreen).
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            DisableUnityServices();
            ApplyGameIcon();
            var report = BuildPipeline.BuildPlayer(options);

            // The build switches Unity Connect on again; leave the settings file as it was.
            DisableUnityServices();
            var summary = report.summary;
            Debug.Log("[Build] " + summary.result + " in " + summary.totalTime.TotalSeconds.ToString("0") + " s, "
                + (summary.totalSize / (1024f * 1024f)).ToString("0.0") + " MB, " + summary.totalErrors + " errors, "
                + summary.totalWarnings + " warnings -> " + Path.GetFullPath(options.locationPathName));

            if (summary.result != BuildResult.Succeeded)
            {
                foreach (var step in report.steps)
                {
                    foreach (var message in step.messages.Where(message => message.type == LogType.Error || message.type == LogType.Exception))
                    {
                        Debug.LogError("[Build] " + step.name + ": " + message.content);
                    }
                }
            }
        }

        // CLOSED_TOPICS §C 1.7 (owner, 2026-11-23: off): no Unity Analytics, Insights, performance or crash
        // reporting and no engine diagnostics in a player build - players' session data stays with them.
        private static void DisableUnityServices()
        {
            UnityEditor.Analytics.AnalyticsSettings.enabled = false;
            UnityEditor.Analytics.PerformanceReportingSettings.enabled = false;
            UnityEditor.CrashReporting.CrashReportingSettings.enabled = false;
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/UnityConnectSettings.asset");

            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning("[Build] UnityConnectSettings not found - Unity services not checked.");
                return;
            }

            var settings = new SerializedObject(assets[0]);

            foreach (var path in new[] { "m_Enabled", "InsightsSettings.m_Enabled", "InsightsSettings.m_EngineDiagnosticsEnabled" })
            {
                var property = settings.FindProperty(path);

                if (property != null && property.propertyType == SerializedPropertyType.Boolean)
                {
                    property.boolValue = false;
                }
                else if (property != null)
                {
                    property.intValue = 0;
                }
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        // CLOSED_TOPICS §C 2: the exe's icon is the delivered game icon (Asset 116), not Unity's default.
        public const string GameIconPath = "Assets/Art/UI/Icons/heartforge_game_icon.png";

        private static void ApplyGameIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(GameIconPath);

            if (icon == null)
            {
                Debug.LogWarning("[Build] " + GameIconPath + " missing - the exe keeps its old icon.");
                return;
            }

            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        private static void PollRequestFile()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < _nextPoll)
            {
                return;
            }

            _nextPoll = EditorApplication.timeSinceStartup + 1.0;

            if (!File.Exists(RequestFilePath))
            {
                return;
            }

            string command;

            try
            {
                command = File.ReadAllText(RequestFilePath).Trim().ToLowerInvariant();

                if (command.Length == 0)
                {
                    return;
                }

                File.WriteAllText(RequestFilePath, string.Empty);
            }
            catch (IOException)
            {
                return;
            }

            var parts = command.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length >= 1 && parts[0] == "windows")
            {
                // "windows 0.1.0" sets the version first. Through PlayerSettings and SaveAssets, so
                // the Editor writes ProjectSettings.asset itself - editing that file by hand while
                // the Editor is open gets overwritten by its next save.
                if (parts.Length >= 2 && !SetVersion(parts[1]))
                {
                    return;
                }

                // After this update tick: a build started inside the poll would block it.
                EditorApplication.delayCall += BuildWindowsPlayer;
            }
            else
            {
                Debug.LogWarning("[Build] unknown request '" + command + "' in " + RequestFilePath + " - use 'windows' or 'windows <version>'");
            }
        }

        // The main menu shows Application.version, so this is what players and bug reports see.
        private static bool SetVersion(string version)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(version, @"^\d+(\.\d+){1,3}$"))
            {
                Debug.LogError("[Build] '" + version + "' is not a version like 0.1.0 - nothing built");
                return false;
            }

            PlayerSettings.bundleVersion = version;
            AssetDatabase.SaveAssets();
            Debug.Log("[Build] version set to " + PlayerSettings.bundleVersion);
            return true;
        }
    }
}
