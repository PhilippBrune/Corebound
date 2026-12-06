using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Heartforge.Demo3DTP.EditorTools
{
    // Starts and stops the third-person demo from the menu or from Demo3DTPRequest.txt in the project
    // root (`play`, `auto`, `stop`, `rebuild`, polled once a second). Same guard as Demo3DTool and the
    // autopilot: entering Play Mode runs the game's global hooks (PlaytimeTracker writes the ACTIVE
    // profile), so it plays on test Profile 2 and puts the owner's profile back afterwards. The scenes
    // open before are reopened; unsaved changes there make it refuse instead.
    [InitializeOnLoad]
    internal static class TPTool
    {
        private const string RequestFile = "Demo3DTPRequest.txt";
        private const double PollSeconds = 1.0;
        private const int TestProfileIndex = 2;
        private const string ActiveKey = "Heartforge.Demo3DTP.Active";
        private const string ScenesKey = "Heartforge.Demo3DTP.PreviousScenes";
        private const string ProfileKey = "Heartforge.Demo3DTP.RestoreProfile";
        private const string PipelineKey = "Heartforge.Demo3DTP.PipelineBefore";

        private static double s_nextPoll;

        static TPTool()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("Heartforge/3D Demo TP/Play")]
        private static void PlayFromMenu() => Play(false);

        [MenuItem("Heartforge/3D Demo TP/Play (auto bot)")]
        private static void AutoFromMenu() => Play(true);

        [MenuItem("Heartforge/3D Demo TP/Stop")]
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
                    TPAssets.Rebuild();
                    break;
                default:
                    Debug.LogWarning("[Demo3DTP] unknown request: " + request + " (play, auto, stop, rebuild)");
                    break;
            }
        }

        private static void Play(bool auto)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Demo3DTP] refused: the Editor is already in Play Mode");
                return;
            }

            if (EditorApplication.isCompiling)
            {
                Debug.LogWarning("[Demo3DTP] refused: scripts are compiling, try again");
                return;
            }

            var scenes = new string[SceneManager.sceneCount];

            for (var index = 0; index < SceneManager.sceneCount; index++)
            {
                var scene = SceneManager.GetSceneAt(index);

                if (scene.isDirty)
                {
                    Debug.LogWarning("[Demo3DTP] refused: scene '" + scene.name + "' has unsaved changes; save or discard them first");
                    return;
                }

                scenes[index] = scene.path;
            }

            if (!TPAssets.Exist)
            {
                TPAssets.Rebuild();
            }

            if (!SessionState.GetBool(ActiveKey, false))
            {
                SessionState.SetString(ScenesKey, string.Join("|", scenes));
            }

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(TPBootstrap.AutoSessionKey, auto);
            SessionState.SetString(PipelineKey, NameOf(QualitySettings.renderPipeline));
            SwitchToTestProfile();
            EditorSceneManager.OpenScene(TPAssets.ScenePath, OpenSceneMode.Single);
            Debug.Log("[Demo3DTP] entering Play" + (auto ? " with the auto bot" : string.Empty) + "; game pipeline before: " + NameOf(QualitySettings.renderPipeline)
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
            SessionState.SetBool(TPBootstrap.AutoSessionKey, false);
            RestoreProfile();

            var before = SessionState.GetString(PipelineKey, string.Empty);
            var now = NameOf(QualitySettings.renderPipeline);
            Debug.Log("[Demo3DTP] PIPELINE CHECK after Play: " + now + " (before Play: " + before + ")" + (now == before ? " - unchanged" : " - CHANGED"));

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

            Debug.Log("[Demo3DTP] stopped; reopened " + (opened ? string.Join(", ", scenes) : "nothing (no saved scene was open)"));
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
            Debug.Log("[Demo3DTP] switched to test Profile " + TestProfileIndex + " (was " + previous + ")");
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
            Debug.Log("[Demo3DTP] restored the active profile to " + restore);
        }

        private static string NameOf(Object asset) => asset != null ? asset.name : "none";
    }
}
