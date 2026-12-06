using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Heartforge.Demo3D
{
    // The one object in Demo3D.unity. The game's pipeline asset uses the URP 2D renderer, which
    // cannot light 3D, so while this scene runs the demo's own forward pipeline is active - set on
    // Awake, put back on destroy, so the game's pipeline is untouched once Play Mode ends.
    public sealed class Demo3DBootstrap : MonoBehaviour
    {
        public const string AutoSessionKey = "Heartforge.Demo3D.Auto";

        // About 55 degrees from above, far enough back to see most of the arena around the player.
        public static readonly Vector3 CameraOffset = Quaternion.Euler(CameraPitch, 0f, 0f) * new Vector3(0f, 0f, -CameraDistance);
        private const float CameraPitch = 55f;
        private const float CameraDistance = 19f;

        [SerializeField] private RenderPipelineAsset _pipeline;
        [SerializeField] private VolumeProfile _volumeProfile;
        [SerializeField] private Material _litMaterial;
        [SerializeField] private Material _billboardMaterial;
        [SerializeField] private Material _glowMaterial;
        [SerializeField] private Material _softMaterial;
        [SerializeField] private StageThemeData _theme;
        [SerializeField] private StageArenaLayoutData _layout;
        [SerializeField] private int _variantIndex;

        private RenderPipelineAsset _previousPipeline;
        private bool _pipelineSwapped;

        private void Awake()
        {
            SwapPipeline();
            Demo3DVisuals.Init(_litMaterial, _billboardMaterial, _glowMaterial, _softMaterial);
            var demoCamera = CreateCamera();
            CreateLighting();

            if (_layout == null || !_layout.HasVariants)
            {
                Debug.LogError("[Demo3D] no Stage 1 layout assigned - run Heartforge > 3D Demo > Rebuild Assets");
                return;
            }

            var variant = _layout.Variants[Mathf.Clamp(_variantIndex, 0, _layout.Variants.Length - 1)];
            var arena = new Demo3DArena();
            arena.Build(transform, _theme, variant);
            Debug.Log("[Demo3D] arena built from " + _layout.name + " layout '" + variant.Name + "': " + variant.Outline.Length + " walls, "
                + variant.GateCount + " gates, " + variant.Pads.Length + " pads");

            var auto = false;
#if UNITY_EDITOR
            auto = UnityEditor.SessionState.GetBool(AutoSessionKey, false);
#endif
            gameObject.AddComponent<Demo3DGame>().Begin(arena, demoCamera, auto);
        }

        private void SwapPipeline()
        {
            _previousPipeline = QualitySettings.renderPipeline;

            if (_pipeline == null)
            {
                Debug.LogError("[Demo3D] no demo pipeline asset assigned; the 2D renderer cannot light this scene");
                return;
            }

            QualitySettings.renderPipeline = _pipeline;
            _pipelineSwapped = true;
            Debug.Log("[Demo3D] PIPELINE demo " + _pipeline.name + " active (was " + NameOf(_previousPipeline) + ")");
        }

        private void OnDestroy()
        {
            RestorePipeline();
        }

        private void OnApplicationQuit()
        {
            RestorePipeline();
        }

        private void RestorePipeline()
        {
            if (!_pipelineSwapped)
            {
                return;
            }

            _pipelineSwapped = false;
            QualitySettings.renderPipeline = _previousPipeline;
            Debug.Log("[Demo3D] PIPELINE restored to " + NameOf(QualitySettings.renderPipeline));
        }

        private static string NameOf(Object asset) => asset != null ? asset.name : "none";

        private Camera CreateCamera()
        {
            var host = new GameObject("Demo3DCamera");
            host.transform.SetParent(transform, false);
            host.tag = "MainCamera";
            host.transform.SetPositionAndRotation(CameraOffset, Quaternion.Euler(CameraPitch, 0f, 0f));
            var demoCamera = host.AddComponent<Camera>();
            demoCamera.fieldOfView = 40f;
            demoCamera.nearClipPlane = 0.5f;
            demoCamera.farClipPlane = 120f;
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
            host.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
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
            RenderSettings.fog = false;
        }
    }
}
