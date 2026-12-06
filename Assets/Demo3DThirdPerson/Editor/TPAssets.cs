using System.Collections.Generic;
using System.IO;
using System.Linq;
using Heartforge.Demo3DTP;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Waves;
using Heartforge.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Heartforge.Demo3DTP.EditorTools
{
    // Writes everything the third-person demo needs under Assets/Demo3DThirdPerson: its own forward
    // URP pipeline and renderer, a post-processing profile, four base materials and the scene with its
    // bootstrap, which references the real weapons, cards, towers, the Stage 1 boss and the player's
    // combat data (read only). A copy of the small
    // part of Demo3DAssets it needs, so the top-down demo stays untouched. Creates files only there.
    internal static class TPAssets
    {
        public const string Root = "Assets/Demo3DThirdPerson";
        public const string ScenePath = Root + "/Demo3DThirdPerson.unity";
        private const string PipelinePath = Root + "/Settings/Demo3DTP_URP.asset";
        private const string RendererPath = Root + "/Settings/Demo3DTP_Renderer.asset";
        private const string VolumePath = Root + "/Settings/Demo3DTP_Volume.asset";
        private const string PostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";
        private const string ThemePath = "Assets/ScriptableObjects/Gameplay/Waves/StageTheme_Stage1.asset";
        private const string LayoutPath = "Assets/ScriptableObjects/Gameplay/Waves/ArenaLayout_Stage1.asset";
        private const string WeaponFolder = "Assets/ScriptableObjects/Gameplay/Weapons/";
        private const string TowerFolder = "Assets/ScriptableObjects/Gameplay/Towers/";
        private const string BossPath = "Assets/ScriptableObjects/Gameplay/Bosses/Boss_Stage1.asset";
        private const string PlayerCombatPath = "Assets/ScriptableObjects/Gameplay/Combat/PlayerCombat_Default.asset";

        // Rapid first: the start weapon.
        private static readonly string[] WeaponNames = { "Weapon_Rapid", "Weapon_Spread", "Weapon_Beam", "Weapon_Launcher" };
        private static readonly string[] TowerNames = { "Tower_Sentinel", "Tower_Ballista", "Tower_Mortar" };

        public static bool Exist => File.Exists(ScenePath) && File.Exists(PipelinePath);

        [MenuItem("Heartforge/3D Demo TP/Rebuild Assets")]
        public static void Rebuild()
        {
            Directory.CreateDirectory(Root + "/Settings");
            Directory.CreateDirectory(Root + "/Materials");
            AssetDatabase.Refresh();
            var pipeline = CreatePipeline();
            var volume = CreateVolume();
            var lit = CreateMaterial("Demo3DTP_Lit", "Universal Render Pipeline/Lit", false, false);
            var billboard = CreateMaterial("Demo3DTP_Billboard", "Universal Render Pipeline/Unlit", true, false);
            var glow = CreateMaterial("Demo3DTP_Glow", "Universal Render Pipeline/Unlit", false, false);
            var soft = CreateMaterial("Demo3DTP_Soft", "Universal Render Pipeline/Unlit", false, true);
            CreateScene(pipeline, volume, lit, billboard, glow, soft);
            AssetDatabase.SaveAssets();
            Debug.Log("[Demo3DTP] assets rebuilt under " + Root);
        }

        public static WeaponData[] LoadWeapons() => WeaponNames.Select(name => AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponFolder + name + ".asset")).Where(weapon => weapon != null).ToArray();

        public static CardData[] LoadCards() => AssetDatabase.FindAssets("t:CardData").Select(guid => AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(card => card != null).OrderBy(card => card.name).ToArray();

        private static TowerData[] LoadTowers() => TowerNames.Select(name => AssetDatabase.LoadAssetAtPath<TowerData>(TowerFolder + name + ".asset")).Where(tower => tower != null).ToArray();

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
            SetProperty(serialized, "m_MainLightShadowsSupported", property => property.boolValue = true);
            SetProperty(serialized, "m_SoftShadowsSupported", property => property.boolValue = true);
            SetProperty(serialized, "m_MainLightShadowmapResolution", property => property.intValue = 2048);
            SetProperty(serialized, "m_AdditionalLightsRenderingMode", property => property.intValue = 1);
            SetProperty(serialized, "m_AdditionalLightShadowsSupported", property => property.boolValue = false);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            return pipeline;
        }

        private static void SetProperty(SerializedObject serialized, string name, System.Action<SerializedProperty> set)
        {
            var property = serialized.FindProperty(name);

            if (property == null)
            {
                Debug.LogWarning("[Demo3DTP] pipeline field not found: " + name);
                return;
            }

            set(property);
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
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral);
            profile.Add<Vignette>(true).intensity.Override(0.25f);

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
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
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
            var host = new GameObject("Demo3DThirdPerson");
            SceneManager.MoveGameObjectToScene(host, scene);
            var bootstrap = host.AddComponent<TPBootstrap>();
            var serialized = new SerializedObject(bootstrap);
            serialized.FindProperty("_pipeline").objectReferenceValue = pipeline;
            serialized.FindProperty("_volumeProfile").objectReferenceValue = volume;
            serialized.FindProperty("_litMaterial").objectReferenceValue = lit;
            serialized.FindProperty("_billboardMaterial").objectReferenceValue = billboard;
            serialized.FindProperty("_glowMaterial").objectReferenceValue = glow;
            serialized.FindProperty("_softMaterial").objectReferenceValue = soft;
            serialized.FindProperty("_theme").objectReferenceValue = AssetDatabase.LoadAssetAtPath<StageThemeData>(ThemePath);
            serialized.FindProperty("_layout").objectReferenceValue = AssetDatabase.LoadAssetAtPath<StageArenaLayoutData>(LayoutPath);
            SetArray(serialized.FindProperty("_weapons"), LoadWeapons());
            SetArray(serialized.FindProperty("_cards"), LoadCards());
            SetArray(serialized.FindProperty("_towers"), LoadTowers());
            serialized.FindProperty("_boss").objectReferenceValue = AssetDatabase.LoadAssetAtPath<BossData>(BossPath);
            serialized.FindProperty("_playerCombat").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PlayerCombatData>(PlayerCombatPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
        }

        private static void SetArray(SerializedProperty property, IList<Object> values)
        {
            property.arraySize = values.Count;

            for (var index = 0; index < values.Count; index++)
            {
                property.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            }
        }
    }
}
