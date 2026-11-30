using System.IO;
using Heartforge.Gameplay.Coop.Online;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace Heartforge.EditorTools
{
    // COOP_ONLINE step 1 from outside the Editor UI: write into NetRequest.txt in the project root
    //   prefab           (Edit Mode) builds Assets/Resources/Net/NetAvatar.prefab
    //   host             (Play Mode) hosts over Unity Transport on port 7777
    //   join <address>   (Play Mode) joins a host over Unity Transport
    //   stop             (Play Mode) ends the session
    // Results go to Editor.log behind [Net].
    [InitializeOnLoad]
    internal static class NetRequestTool
    {
        private const string RequestFile = "NetRequest.txt";
        private const string PrefabFolder = "Assets/Resources/Net";
        private const string PrefabPath = PrefabFolder + "/NetAvatar.prefab";
        private const double PollSeconds = 1.0;

        private static double s_nextPoll;

        static NetRequestTool()
        {
            EditorApplication.update += Tick;
        }

        [MenuItem("Heartforge/Online/Build Net Prefabs")]
        private static void BuildAvatarPrefab()
        {
            BuildPrefab<NetAvatar>(PrefabPath);
            BuildPrefab<NetEnemy>(PrefabFolder + "/NetEnemy.prefab");
        }

        private static void BuildPrefab<T>(string path) where T : Component
        {
            Directory.CreateDirectory(PrefabFolder);
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            root.AddComponent<NetworkObject>();
            root.AddComponent<T>();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);

            // The NetworkObject's prefab hash is written when the saved asset validates.
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log("[Net] prefab written: " + path + " hash " + asset.GetComponent<NetworkObject>().PrefabIdHash);
        }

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

            var request = File.ReadAllText(path).Trim();
            File.Delete(path);
            Debug.Log("[Net] request: " + request);

            if (request == "prefab")
            {
                BuildAvatarPrefab();
            }
            else if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Net] " + request + " needs Play Mode");
            }
            else if (request == "host")
            {
                NetSession.StartDevHost();
            }
            else if (request.StartsWith("join "))
            {
                NetSession.StartDevClient(request.Substring(5).Trim());
            }
            else if (request == "stop")
            {
                NetSession.Stop();
            }
            else if (request == "status")
            {
                Debug.Log("[Net] " + NetSession.Describe());
            }
        }
    }
}
