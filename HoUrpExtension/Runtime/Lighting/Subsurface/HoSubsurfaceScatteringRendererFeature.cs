using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
// SSS 的输入全部来自 AC 门面（覆盖率吃 OB 身份池、表面数值吃 SB），MB 在这条链上已经没有输入：
using HoUrpExtension.AttributeComposite;

namespace HoUrpExtension.SubsurfaceScattering
{
    [DisallowMultipleRendererFeature(HoVolumeNames.SSS, volumeControlsActivation = true)]
    [Tooltip("根据 Volume 处理材质的次表面散射。")]
    public sealed class HoSubsurfaceScatteringRendererFeature : ScriptableRendererFeature
    {
        [SerializeField, InspectorName("Ho-SSS 设置")]
        private HoSubsurfaceScatteringSettings settings = new HoSubsurfaceScatteringSettings();

        private readonly HoSubsurfaceScatteringSettings resolvedSettings = new HoSubsurfaceScatteringSettings();
        private HoSubsurfaceScatteringSourcePass sourcePass;
#if UNITY_EDITOR
        internal string MissingInput => sourcePass?.MissingInput;
#endif
        private HoSubsurfaceScatteringBlurPass horizontalBlurPass;
        private HoSubsurfaceScatteringBlurPass verticalBlurPass;
        private HoSubsurfaceScatteringTransmissionGatherPass transmissionGatherPass;
        private HoSubsurfaceScatteringTransmissionBlurPass transmissionHorizontalBlurPass;
        private HoSubsurfaceScatteringTransmissionBlurPass transmissionVerticalBlurPass;
        private HoSubsurfaceScatteringCompositePass compositePass;
        private HoSubsurfaceScatteringDebugPass debugPass;
        private Material material;
        private Shader materialShader;
        private Material debugMaterial;
        private Shader debugMaterialShader;
        private bool warnedMissingShader;
        private bool warnedMissingDebugShader;

        public HoSubsurfaceScatteringSettings Settings => settings;

        public override void Create()
        {
            settings?.ClampPassEvents();
            sourcePass = new HoSubsurfaceScatteringSourcePass();
            horizontalBlurPass = new HoSubsurfaceScatteringBlurPass("Ho-SubsurfaceScattering BlurX", new Vector2(1.0f, 0.0f));
            verticalBlurPass = new HoSubsurfaceScatteringBlurPass("Ho-SubsurfaceScattering BlurY", new Vector2(0.0f, 1.0f));
            transmissionGatherPass = new HoSubsurfaceScatteringTransmissionGatherPass();
            transmissionHorizontalBlurPass = new HoSubsurfaceScatteringTransmissionBlurPass("Ho-SubsurfaceScattering TransmissionX", new Vector2(1.0f, 0.0f));
            transmissionVerticalBlurPass = new HoSubsurfaceScatteringTransmissionBlurPass("Ho-SubsurfaceScattering TransmissionY", new Vector2(0.0f, 1.0f));
            compositePass = new HoSubsurfaceScatteringCompositePass();

            debugPass = new HoSubsurfaceScatteringDebugPass();
        }

        private void OnValidate()
        {
            settings?.ClampPassEvents();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Camera camera = renderingData.cameraData.camera;
            HoAttributeCompositeConsumerRegistry.Remove(this, camera);
            HoSubsurfaceScatteringSettings activeSettings = ResolveSettings();
#if UNITY_EDITOR
            if (sourcePass != null) sourcePass.MissingInput = null;
#endif
            if (!ShouldRender(in renderingData, activeSettings))
                return;

            EnsureMaterial();
            if (material == null)
                return;

            HoAttributeCompositeConsumerRegistry.DeclareForCamera(camera, this, "Ho Subsurface Scattering", queries: null,
                resources: HoACDemandResources.MaterialSurface);
            sourcePass?.Setup(activeSettings, material);
            horizontalBlurPass?.Setup(activeSettings, material, false);
            verticalBlurPass?.Setup(activeSettings, material, true);
            transmissionGatherPass?.Setup(activeSettings, material);
            transmissionHorizontalBlurPass?.Setup(activeSettings, material, false);
            transmissionVerticalBlurPass?.Setup(activeSettings, material, true);
            compositePass?.Setup(activeSettings, material);

            renderer.EnqueuePass(sourcePass);
            renderer.EnqueuePass(horizontalBlurPass);
            renderer.EnqueuePass(verticalBlurPass);
            renderer.EnqueuePass(transmissionGatherPass);
            renderer.EnqueuePass(transmissionHorizontalBlurPass);
            renderer.EnqueuePass(transmissionVerticalBlurPass);
            renderer.EnqueuePass(compositePass);

            if (IsDebugEnabled(activeSettings))
            {
                EnsureDebugMaterial();
                if (debugMaterial != null)
                {
                    debugPass?.Setup(activeSettings, debugMaterial);
                    debugPass.Enqueue(renderer, renderingData.cameraData.camera);
                }
            }
            else
            {
                ReleaseDebugMaterial();
            }
        }

        protected override void Dispose(bool disposing)
        {
            HoAttributeCompositeConsumerRegistry.Remove(this);
            CoreUtils.Destroy(material);
            ReleaseDebugMaterial();
            sourcePass = null;
            horizontalBlurPass = null;
            verticalBlurPass = null;
            transmissionGatherPass = null;
            transmissionHorizontalBlurPass = null;
            transmissionVerticalBlurPass = null;
            compositePass = null;

            debugPass = null;
            material = null;
            materialShader = null;
        }

        private HoSubsurfaceScatteringSettings ResolveSettings()
        {
            if (settings == null) return null;
            VolumeStack stack = VolumeManager.instance != null ? VolumeManager.instance.stack : null;
            var volume = stack?.GetComponent<HoSubsurfaceScatteringVolume>();
            if (volume == null || !volume.active || !volume.IsActive()) return null;

            resolvedSettings.CopyFrom(settings);
            volume.ApplyTo(resolvedSettings);
            resolvedSettings.ClampPassEvents();
            return resolvedSettings;
        }

        private static bool ShouldRender(in RenderingData renderingData, HoSubsurfaceScatteringSettings activeSettings)
        {
            if (activeSettings == null)
            {
                return false;
            }

            CameraType cameraType = renderingData.cameraData.cameraType;
            if (cameraType == CameraType.SceneView)
            {
                return activeSettings.renderInSceneView;
            }

            return cameraType == CameraType.Game;
        }

        private void EnsureMaterial()
        {
            Shader shader = settings != null && settings.shader != null
                ? settings.shader
                : Shader.Find(HoSubsurfaceScatteringShaderConstants.ShaderName);

            if (material != null && materialShader == shader)
            {
                return;
            }

            CoreUtils.Destroy(material);
            material = null;
            materialShader = shader;
            if (shader == null)
            {
                if (!warnedMissingShader)
                {
                    warnedMissingShader = true;
                    Debug.LogWarning($"Ho-SSS 不可用：找不到着色器 '{HoSubsurfaceScatteringShaderConstants.ShaderName}'。");
                }

                return;
            }

            material = CoreUtils.CreateEngineMaterial(shader);
        }

        private static bool IsDebugEnabled(HoSubsurfaceScatteringSettings activeSettings)
        {
            return activeSettings != null && activeSettings.debugMode != HoSubsurfaceScatteringDebugMode.Off;
        }

        private void EnsureDebugMaterial()
        {
            Shader shader = Shader.Find(HoSubsurfaceScatteringShaderConstants.DebugShaderName);
            if (debugMaterial != null && debugMaterialShader == shader)
            {
                return;
            }

            CoreUtils.Destroy(debugMaterial);
            debugMaterial = null;
            debugMaterialShader = shader;
            if (shader == null)
            {
                if (!warnedMissingDebugShader)
                {
                    warnedMissingDebugShader = true;
                    Debug.LogWarning($"Ho-SSS debug 已跳过：找不到调试着色器 '{HoSubsurfaceScatteringShaderConstants.DebugShaderName}'。");
                }

                return;
            }

            debugMaterial = CoreUtils.CreateEngineMaterial(shader);
        }

        private void ReleaseDebugMaterial()
        {
            CoreUtils.Destroy(debugMaterial);
            debugMaterial = null;
            debugMaterialShader = null;
        }
    }
}
