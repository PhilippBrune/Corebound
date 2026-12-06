using Heartforge.Demo3D;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Waves;
using Heartforge.Gameplay.Weapons;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Heartforge.Demo3DTP
{
    // The one object in Demo3DThirdPerson.unity. Like Demo3DBootstrap: the game's 2D renderer cannot
    // light 3D, so the demo's own forward pipeline is switched in on Awake and put back on destroy.
    // The arena is Demo3D's (read and called, not changed); the real cards, weapons and towers come in
    // as asset references the editor tool writes into the scene.
    public sealed class TPBootstrap : MonoBehaviour
    {
        public const string AutoSessionKey = "Heartforge.Demo3DTP.Auto";

        // Owner 2026-11-30 (round 2): the arena three times as large, so enemies walk a real distance
        // from the gates to the Core.
        public const float ArenaScale = 3f;

        [SerializeField] private RenderPipelineAsset _pipeline;
        [SerializeField] private VolumeProfile _volumeProfile;
        [SerializeField] private Material _litMaterial;
        [SerializeField] private Material _billboardMaterial;
        [SerializeField] private Material _glowMaterial;
        [SerializeField] private Material _softMaterial;
        [SerializeField] private StageThemeData _theme;
        [SerializeField] private StageArenaLayoutData _layout;
        [SerializeField] private WeaponData[] _weapons;
        [SerializeField] private CardData[] _cards;
        [SerializeField] private TowerData[] _towers;
        [SerializeField] private BossData _boss;
        [SerializeField] private PlayerCombatData _playerCombat;

        private RenderPipelineAsset _previousPipeline;
        private bool _pipelineSwapped;

        private void Awake()
        {
            SwapPipeline();
            Demo3DVisuals.Init(_litMaterial, _billboardMaterial, _glowMaterial, _softMaterial);
            var demoCamera = CreateCamera();
            CreateLighting();

            if (_layout == null || !_layout.HasVariants || _weapons == null || _weapons.Length == 0)
            {
                Debug.LogError("[Demo3DTP] layout or weapons missing - run Heartforge > 3D Demo TP > Rebuild Assets");
                return;
            }

            var variant = _layout.Variants[0].Scaled(ArenaScale);
            var arena = new Demo3DArena();
            arena.Build(transform, _theme, variant);
            Debug.Log("[Demo3DTP] arena built from " + _layout.name + " layout '" + variant.Name + "': " + variant.Pads.Length + " pads, "
                + _weapons.Length + " weapons, " + (_cards != null ? _cards.Length : 0) + " cards, " + (_towers != null ? _towers.Length : 0) + " towers");

            var auto = false;
#if UNITY_EDITOR
            auto = UnityEditor.SessionState.GetBool(AutoSessionKey, false);
#endif
            gameObject.AddComponent<TPGame>().Begin(arena, demoCamera, auto, _weapons, _cards ?? new CardData[0], _towers ?? new TowerData[0], _boss, _playerCombat);
        }

        private void SwapPipeline()
        {
            _previousPipeline = QualitySettings.renderPipeline;

            if (_pipeline == null)
            {
                Debug.LogError("[Demo3DTP] no demo pipeline asset assigned; the 2D renderer cannot light this scene");
                return;
            }

            QualitySettings.renderPipeline = _pipeline;
            _pipelineSwapped = true;
            Debug.Log("[Demo3DTP] PIPELINE demo " + _pipeline.name + " active (was " + NameOf(_previousPipeline) + ")");
        }

        private void OnDestroy() => RestorePipeline();

        private void OnApplicationQuit() => RestorePipeline();

        private void RestorePipeline()
        {
            if (!_pipelineSwapped)
            {
                return;
            }

            _pipelineSwapped = false;
            QualitySettings.renderPipeline = _previousPipeline;
            Debug.Log("[Demo3DTP] PIPELINE restored to " + NameOf(QualitySettings.renderPipeline));
        }

        private static string NameOf(Object asset) => asset != null ? asset.name : "none";

        private Camera CreateCamera()
        {
            var host = new GameObject("ChaseCamera");
            host.transform.SetParent(transform, false);
            host.tag = "MainCamera";
            var demoCamera = host.AddComponent<Camera>();
            demoCamera.fieldOfView = 60f;
            demoCamera.nearClipPlane = 0.2f;
            demoCamera.farClipPlane = 220f;
            demoCamera.clearFlags = CameraClearFlags.SolidColor;
            demoCamera.backgroundColor = new Color(0.03f, 0.035f, 0.05f);
            var data = host.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            host.AddComponent<AudioListener>();
            Billboard.Camera = host.transform;

            if (_volumeProfile != null)
            {
                var volume = gameObject.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 10f;
                volume.sharedProfile = _volumeProfile;
            }

            return demoCamera;
        }

        private static void CreateLighting()
        {
            var host = new GameObject("Sun");
            host.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var sun = host.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.84f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.4f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.24f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.1f, 0.1f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.03f, 0.035f, 0.05f);
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 140f;
        }
    }
}
