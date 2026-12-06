using System.IO;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Heartforge.Demo3D.EditorTools
{
    // Writes everything the demo needs under Assets/Demo3D: its own forward URP pipeline and renderer,
    // a post-processing profile (bloom for the Core, tonemapping), four base materials and the scene
    // with its bootstrap. Only ever creates files there; nothing outside the folder is touched.
    internal static class Demo3DAssets
    {
        public const string Root = "Assets/Demo3D";
        public const string ScenePath = Root + "/Demo3D.unity";
        private const string PipelinePath = Root + "/Settings/Demo3D_URP.asset";
        private const string RendererPath = Root + "/Settings/Demo3D_Renderer.asset";
        private const string VolumePath = Root + "/Settings/Demo3D_Volume.asset";
        private const string PostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";
        private const string ThemePath = "Assets/ScriptableObjects/Gameplay/Waves/StageTheme_Stage1.asset";
        private const string LayoutPath = "Assets/ScriptableObjects/Gameplay/Waves/ArenaLayout_Stage1.asset";

        public static bool Exist => File.Exists(ScenePath) && File.Exists(PipelinePath);

        [MenuItem("Heartforge/3D Demo/Rebuild Assets")]
        public static void Rebuild()
        {
            var pipeline = CreatePipeline();
            var volume = CreateVolume();
            var lit = CreateMaterial("Demo3D_Lit", "Universal Render Pipeline/Lit", false, false);
            var billboard = CreateMaterial("Demo3D_Billboard", "Universal Render Pipeline/Unlit", true, false);
            var glow = CreateMaterial("Demo3D_Glow", "Universal Render Pipeline/Unlit", false, false);
            var soft = CreateMaterial("Demo3D_Soft", "Universal Render Pipeline/Unlit", false, true);
            CreateScene(pipeline, volume, lit, billboard, glow, soft);
            AssetDatabase.SaveAssets();
            Debug.Log("[Demo3D] assets rebuilt under " + Root);
        }

        private static UniversalRenderPipelineAsset CreatePipeline()
        {
            AssetDatabase.DeleteAsset(PipelinePath);
            AssetDatabase.DeleteAsset(RendererPath);

            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
            renderer.renderingMode = RenderingMode.Forward;
            AssetDatabase.CreateAsset(renderer, RendererPath);

            var pipeline = UniversalRenderPipelineAsset.Create(renderer);
            pipeline.supportsHDR = false;
            pipeline.shadowDistance = 45f;
            pipeline.msaaSampleCount = 4;
            AssetDatabase.CreateAsset(pipeline, PipelinePath);

            // Fields without a public setter.
            var serialized = new SerializedObject(pipeline);
            SetBool(serialized, "m_MainLightShadowsSupported", true);
            SetBool(serialized, "m_SoftShadowsSupported", true);
            SetInt(serialized, "m_MainLightShadowmapResolution", 2048);
            SetInt(serialized, "m_AdditionalLightsRenderingMode", 1);
            SetBool(serialized, "m_AdditionalLightShadowsSupported", false);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            return pipeline;
        }

        private static void SetBool(SerializedObject serialized, string name, bool value)
        {
            var property = serialized.FindProperty(name);

            if (property == null)
            {
                Debug.LogWarning("[Demo3D] pipeline field not found: " + name);
                return;
            }

            property.boolValue = value;
        }

        private static void SetInt(SerializedObject serialized, string name, int value)
        {
            var property = serialized.FindProperty(name);

            if (property == null)
            {
                Debug.LogWarning("[Demo3D] pipeline field not found: " + name);
                return;
            }

            property.intValue = value;
        }

        private static VolumeProfile CreateVolume()
        {
            AssetDatabase.DeleteAsset(VolumePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.82f);
            bloom.intensity.Override(1.1f);
            bloom.scatter.Override(0.6f);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.28f);

            foreach (var component in profile.components)
            {
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }

            EditorUtility.SetDirty(profile);
            return profile;
        }

        // clip: alpha-tested, two-sided (billboards). transparent: alpha-blended, no depth write.
        private static Material CreateMaterial(string name, string shaderName, bool clip, bool transparent)
        {
            var path = Root + "/Materials/" + name + ".mat";
            AssetDatabase.DeleteAsset(path);
            var material = new Material(Shader.Find(shaderName)) { name = name };

            if (clip)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.45f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetFloat("_Cull", 0f);
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }

            if (transparent)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_Cull", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void CreateScene(RenderPipelineAsset pipeline, VolumeProfile volume, Material lit, Material billboard, Material glow, Material soft)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var host = new GameObject("Demo3D");
            SceneManager.MoveGameObjectToScene(host, scene);
            var bootstrap = host.AddComponent<Demo3DBootstrap>();
            var serialized = new SerializedObject(bootstrap);
            serialized.FindProperty("_pipeline").objectReferenceValue = pipeline;
            serialized.FindProperty("_volumeProfile").objectReferenceValue = volume;
            serialized.FindProperty("_litMaterial").objectReferenceValue = lit;
            serialized.FindProperty("_billboardMaterial").objectReferenceValue = billboard;
            serialized.FindProperty("_glowMaterial").objectReferenceValue = glow;
            serialized.FindProperty("_softMaterial").objectReferenceValue = soft;
            serialized.FindProperty("_theme").objectReferenceValue = AssetDatabase.LoadAssetAtPath<StageThemeData>(ThemePath);
            serialized.FindProperty("_layout").objectReferenceValue = AssetDatabase.LoadAssetAtPath<StageArenaLayoutData>(LayoutPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
