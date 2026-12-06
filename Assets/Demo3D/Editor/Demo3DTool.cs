using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Heartforge.Demo3D.EditorTools
{
    // Starts and stops the 3D demo from the menu or from Demo3DRequest.txt in the project root
    // (`play`, `auto`, `stop`, polled once a second). Like the autopilot it plays on test Profile 2
    // only: entering Play Mode runs the game's global hooks (PlaytimeTracker writes the ACTIVE
    // profile), so the owner's profile is switched away before Play and back after. The scenes open
    // before the demo are reopened afterwards; unsaved changes there make it refuse instead.
    [InitializeOnLoad]
    internal static class Demo3DTool
    {
        private const string RequestFile = "Demo3DRequest.txt";
        private const double PollSeconds = 1.0;
        private const int TestProfileIndex = 2;
        private const string ActiveKey = "Heartforge.Demo3D.Active";
        private const string ScenesKey = "Heartforge.Demo3D.PreviousScenes";
        private const string ProfileKey = "Heartforge.Demo3D.RestoreProfile";
        private const string PipelineKey = "Heartforge.Demo3D.PipelineBefore";

        private static double s_nextPoll;

        static Demo3DTool()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("Heartforge/3D Demo/Play")]
        private static void PlayFromMenu() => Play(false);

        [MenuItem("Heartforge/3D Demo/Play (auto bot)")]
        private static void AutoFromMenu() => Play(true);

        [MenuItem("Heartforge/3D Demo/Stop")]
        private static void StopFromMenu() => Stop();

        private static void Tick()
        {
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

            var request = File.ReadAllText(path).Trim().ToLowerInvariant();
            File.Delete(path);

            switch (request)
            {
                case "play":
                    Play(false);
                    break;
                case "auto":
                    Play(true);
                    break;
                case "stop":
                    Stop();
                    break;
                case "rebuild":
                    Demo3DAssets.Rebuild();
                    break;
                default:
                    Debug.LogWarning("[Demo3D] unknown request: " + request + " (play, auto, stop, rebuild)");
                    break;
            }
        }

        private static void Play(bool auto)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Demo3D] refused: the Editor is already in Play Mode");
                return;
            }

            if (EditorApplication.isCompiling)
            {
                Debug.LogWarning("[Demo3D] refused: scripts are compiling, try again");
                return;
            }

            var scenes = new string[SceneManager.sceneCount];

            for (var index = 0; index < SceneManager.sceneCount; index++)
            {
                var scene = SceneManager.GetSceneAt(index);

                if (scene.isDirty)
                {
                    Debug.LogWarning("[Demo3D] refused: scene '" + scene.name + "' has unsaved changes; save or discard them first");
                    return;
                }

                scenes[index] = scene.path;
            }

            if (!Demo3DAssets.Exist)
            {
                Demo3DAssets.Rebuild();
            }

            if (!SessionState.GetBool(ActiveKey, false))
            {
                SessionState.SetString(ScenesKey, string.Join("|", scenes));
            }

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(Demo3DBootstrap.AutoSessionKey, auto);
            SessionState.SetString(PipelineKey, NameOf(QualitySettings.renderPipeline));
            SwitchToTestProfile();
            EditorSceneManager.OpenScene(Demo3DAssets.ScenePath, OpenSceneMode.Single);
            Debug.Log("[Demo3D] entering Play" + (auto ? " with the auto bot" : string.Empty) + "; game pipeline before: " + NameOf(QualitySettings.renderPipeline)
                + ", profile " + Heartforge.SaveSystem.ProfileSelection.ActiveIndex);
            EditorApplication.EnterPlaymode();
        }

        private static void Stop()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.ExitPlaymode(); // the rest happens on EnteredEditMode
                return;
            }

            Restore();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ActiveKey, false))
            {
                Restore();
            }
        }

        private static void Restore()
        {
            if (!SessionState.GetBool(ActiveKey, false))
            {
                return;
            }

            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(Demo3DBootstrap.AutoSessionKey, false);
            RestoreProfile();

            var before = SessionState.GetString(PipelineKey, string.Empty);
            var now = NameOf(QualitySettings.renderPipeline);
            Debug.Log("[Demo3D] PIPELINE CHECK after Play: quality level '" + QualitySettings.names[QualitySettings.GetQualityLevel()] + "' uses " + now
                + ", default " + NameOf(UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline) + " (before Play: " + before + ")"
                + (now == before ? " - unchanged" : " - CHANGED"));

            var scenes = SessionState.GetString(ScenesKey, string.Empty).Split('|');
            SessionState.EraseString(ScenesKey);
            var opened = false;

            foreach (var path in scenes)
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    continue;
                }

                if (!opened)
                {
                    EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    opened = true;
                }
                else if (!SceneManager.GetSceneByPath(path).isLoaded)
                {
                    EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                }
            }

            Debug.Log("[Demo3D] stopped; reopened " + (opened ? string.Join(", ", scenes) : "nothing (no saved scene was open)"));
        }

        private static void SwitchToTestProfile()
        {
            var previous = Heartforge.SaveSystem.ProfileSelection.ActiveIndex;

            if (previous == TestProfileIndex)
            {
                return;
            }

            if (SessionState.GetInt(ProfileKey, 0) == 0)
            {
                SessionState.SetInt(ProfileKey, previous);
            }

            Heartforge.SaveSystem.ProfileSelection.SetActive(TestProfileIndex);
            Debug.Log("[Demo3D] switched to test Profile " + TestProfileIndex + " (was " + previous + ")");
        }

        private static void RestoreProfile()
        {
            var restore = SessionState.GetInt(ProfileKey, 0);

            if (restore <= 0)
            {
                return;
            }

            SessionState.SetInt(ProfileKey, 0);
            Heartforge.SaveSystem.ProfileSelection.SetActive(restore);
            Debug.Log("[Demo3D] restored the active profile to " + restore);
        }

        private static string NameOf(Object asset) => asset != null ? asset.name : "none";
    }
}
