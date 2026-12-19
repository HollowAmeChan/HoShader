using HoUrpExtension.Debugging;

using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using HoUrpExtension.GeometryBuffer;
// SSS 的输入全部来自 AC 门面（覆盖率吃 OB 身份池、表面数值吃 SB），MB 在这条链上已经没有输入：
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.SurfaceBuffer;

namespace HoUrpExtension.SubsurfaceScattering
{
    internal static class HoSubsurfaceScatteringProfileShaderData
    {
        private static readonly Vector4[] ProfileIds = new Vector4[HoSubsurfaceScatteringSettings.MaxProfileCount];
        private static readonly Vector4[] ProfileDiffusionParams = new Vector4[HoSubsurfaceScatteringSettings.MaxProfileCount];
        private static readonly Vector4[] ProfileTransmissionParams = new Vector4[HoSubsurfaceScatteringSettings.MaxProfileCount];
        private static readonly Vector4[] ProfileShapeParams = new Vector4[HoSubsurfaceScatteringSettings.MaxProfileCount];

        public static void Set(Material material, HoSubsurfaceScatteringSettings settings)
        {
            Build(settings);
            material.SetVectorArray(HoSubsurfaceScatteringShaderConstants.ProfileIdsId, ProfileIds);
            material.SetVectorArray(HoSubsurfaceScatteringShaderConstants.ProfileDiffusionParamsId, ProfileDiffusionParams);
            material.SetVectorArray(HoSubsurfaceScatteringShaderConstants.ProfileTransmissionParamsId, ProfileTransmissionParams);
            material.SetVectorArray(HoSubsurfaceScatteringShaderConstants.ProfileShapeParamsId, ProfileShapeParams);
        }

        private static void Build(HoSubsurfaceScatteringSettings settings)
        {
            HoSubsurfaceScatteringProfileSettings[] profiles = settings.profiles;
            for (int i = 0; i < HoSubsurfaceScatteringSettings.MaxProfileCount; i++)
            {
                HoSubsurfaceScatteringProfileSettings profile = profiles != null && i < profiles.Length ? profiles[i] : null;
                bool enabled = profile != null && profile.enabled;
                int profileId = profile != null ? profile.profileId : i + 1;
                Color diffusionColor = profile != null ? profile.diffusionColor : settings.color;
                Color transmissionColor = profile != null ? profile.transmissionColor : settings.transmissionColor;

                ProfileIds[i] = new Vector4(
                    enabled ? Mathf.Clamp(profileId, 0, 255) : -1.0f,
                    enabled ? 1.0f : 0.0f,
                    0.0f,
                    0.0f);

                ProfileDiffusionParams[i] = new Vector4(
                    PackRadius(enabled ? profile.diffusionRadius : settings.radius, 24.0f),
                    enabled ? Mathf.Clamp01(profile.sourcePreserve) : Mathf.Clamp01(settings.sourcePreserve),
                    diffusionColor.r,
                    diffusionColor.g);

                ProfileTransmissionParams[i] = new Vector4(
                    enabled ? Mathf.Clamp01(profile.transmissionStrength) : Mathf.Clamp01(settings.transmissionStrength),
                    PackRadius(enabled ? profile.transmissionRadius : settings.transmissionRadius, 24.0f),
                    transmissionColor.r,
                    transmissionColor.g);

                ProfileShapeParams[i] = new Vector4(
                    enabled ? Mathf.Max(0.0f, profile.thicknessScale) : 1.0f,
                    diffusionColor.b,
                    transmissionColor.b,
                    diffusionColor.a);
            }
        }

        private static float PackRadius(float radius, float maxRadius)
        {
            float normalized = Mathf.Clamp01(Mathf.Max(0.0f, radius) / Mathf.Max(0.0001f, maxRadius));
            return normalized * normalized * maxRadius;
        }
    }

    [DisallowMultipleRendererFeature(HoVolumeNames.SSS, volumeControlsActivation = true)]
    [Tooltip("根据 Volume 处理材质的次表面散射。")]
    public sealed class HoSubsurfaceScatteringRendererFeature : ScriptableRendererFeature
    {
        [SerializeField, InspectorName("Ho-SSS 设置")]
        private HoSubsurfaceScatteringSettings settings = new HoSubsurfaceScatteringSettings();

        private readonly HoSubsurfaceScatteringSettings resolvedSettings = new HoSubsurfaceScatteringSettings();
        private HoSubsurfaceScatteringSourcePass sourcePass;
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
            if (!ShouldRender(in renderingData, activeSettings))
            {
                HoSubsurfaceScatteringRuntimeDiagnostics.PublishSkipped(
                    renderingData.cameraData.camera,
                    "RendererFeature",
                    GetSkipReason(in renderingData, activeSettings));
                return;
            }

            EnsureMaterial();
            if (material == null)
            {
                HoSubsurfaceScatteringRuntimeDiagnostics.PublishSkipped(
                    renderingData.cameraData.camera,
                    "RendererFeature",
                    "材质不可用。");
                return;
            }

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

        private static string GetSkipReason(in RenderingData renderingData, HoSubsurfaceScatteringSettings activeSettings)
        {
            if (activeSettings == null)
            {
                return "当前相机的 Volume 未启用 SSS。";
            }

            CameraType cameraType = renderingData.cameraData.cameraType;
            if (cameraType == CameraType.SceneView && !activeSettings.renderInSceneView)
            {
                return "Scene View 渲染已关闭。";
            }

            return "当前 camera type 不支持。";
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

    internal sealed class HoSubsurfaceScatteringSourcePass : ScriptableRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-SubsurfaceScattering Source");
        private HoSubsurfaceScatteringSettings settings;
        private Material material;

        private sealed class PassData
        {
            public TextureHandle source;
            public TextureHandle normalDepthTexture;
            public TextureHandle surfaceDataTexture;
            public TextureHandle sssTexture;
            public Material material;
            public Vector4 sssParams;
            public Vector4 gateParams;
            public Vector4 color;
        }

        public void Setup(
            HoSubsurfaceScatteringSettings settings,
            Material material)
        {
            this.settings = settings;
            this.material = material;
            renderPassEvent = settings.GetSourceRenderPassEvent();
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null)
            {
                return;
            }

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            HoAttributeCompositeRenderGraphResources acResources = frameData.GetOrCreate<HoAttributeCompositeRenderGraphResources>();
            HoGeometryBufferRenderGraphResources geometryResources = frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>();
            HoGeometryMaterialRenderGraphResources surfaceResources = frameData.GetOrCreate<HoGeometryMaterialRenderGraphResources>();
            HoSubsurfaceScatteringRenderGraphResources sssResources = frameData.GetOrCreate<HoSubsurfaceScatteringRenderGraphResources>();
            TextureHandle cameraColor = resourceData.activeColorTexture;
            bool hasCameraColor = cameraColor.IsValid();
            bool hasCoverageSource = acResources.HasIdentityPool;
            bool hasGeometryBuffer = geometryResources.HasRequiredTextures;
            HoSubsurfaceScatteringRuntimeDiagnostics.PublishBufferStatus(
                cameraData.camera,
                "Source",
                hasCameraColor,
                hasCoverageSource,
                hasGeometryBuffer);
            if (!hasCameraColor || !hasCoverageSource || !hasGeometryBuffer)
            {
                return;
            }

            // AC identity/geometry can exist while SB is disabled, filtered out for this
            // camera, or scheduled later. Validate every SB read before creating a pass:
            // disposing a partially recorded raster pass after UseTexture throws can
            // leave the rest of this camera's render graph incomplete.
            if (!surfaceResources.classificationTexture.IsValid()
                || !surfaceResources.colorTexture.IsValid()
                || !surfaceResources.materialTexture.IsValid()
                || !surfaceResources.reflectionTexture.IsValid()
                || !surfaceResources.ownerTexture.IsValid())
            {
                HoSubsurfaceScatteringRuntimeDiagnostics.PublishSkipped(
                    cameraData.camera, "Source", "SurfaceBuffer 输入不可用或尚未在本相机中生成。");
                return;
            }

            TextureHandle source = renderGraph.CreateTexture(HoSubsurfaceScatteringRenderGraphResources.CreateDescriptor(
                cameraData.cameraTargetDescriptor,
                settings,
                HoSubsurfaceScatteringShaderConstants.SourceTextureName));
            sssResources.sourceTexture = source;
            HoSubsurfaceScatteringProfileShaderData.Set(material, settings);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Ho-SubsurfaceScattering Source", out PassData passData, ProfilingSampler))
            {
                passData.source = cameraColor;
                passData.normalDepthTexture = geometryResources.normalDepthTexture;
                // 表面数值改从 SB 拿（AC 的门面读的就是这些全局名）：MB 的 surfaceData / surfaceColor 在
                // SSS 这条链上退役。material / reflection / owner 的全局名由 SB 的 pass 自己绑好
                // （RDG 用 SetGlobalTextureAfterPass），这里只需要**声明读依赖**，别让 RDG 以为没人读。
                passData.surfaceDataTexture = surfaceResources.classificationTexture;
                passData.sssTexture = surfaceResources.colorTexture;
                passData.material = material;
                passData.sssParams = CreateSssParams(settings, cameraData.cameraTargetDescriptor, source.GetDescriptor(renderGraph));
                passData.gateParams = CreateGateParams(settings);
                passData.color = settings.color;

                builder.UseTexture(cameraColor, AccessFlags.Read);
                builder.UseTexture(passData.normalDepthTexture, AccessFlags.Read);
                builder.UseTexture(passData.surfaceDataTexture, AccessFlags.Read);
                builder.UseTexture(passData.sssTexture, AccessFlags.Read);
                builder.UseTexture(surfaceResources.materialTexture, AccessFlags.Read);
                builder.UseTexture(surfaceResources.reflectionTexture, AccessFlags.Read);
                builder.UseTexture(surfaceResources.ownerTexture, AccessFlags.Read);
                builder.SetRenderAttachment(source, 0, AccessFlags.WriteAll);
                builder.SetGlobalTextureAfterPass(source, HoSubsurfaceScatteringShaderConstants.SourceTextureId);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    SetMaterialProperties(data.material, data.sssParams, data.gateParams, data.color);
                    context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.NormalDepthTextureId, data.normalDepthTexture);
                    context.cmd.SetGlobalTexture(HoSurfaceBufferShaderConstants.ClassificationTextureId, data.surfaceDataTexture);
                    context.cmd.SetGlobalTexture(HoSurfaceBufferShaderConstants.ColorTextureId, data.sssTexture);
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, 0);
                });
            }
        }

        private static void SetMaterialProperties(Material material, Vector4 sssParams, Vector4 gateParams, Vector4 color)
        {
            material.SetVector(HoSubsurfaceScatteringShaderConstants.ParamsId, sssParams);
            material.SetVector(HoSubsurfaceScatteringShaderConstants.GateParamsId, gateParams);
            material.SetVector(HoSubsurfaceScatteringShaderConstants.ColorId, color);
        }

        private static Vector4 CreateSssParams(
            HoSubsurfaceScatteringSettings settings,
            RenderTextureDescriptor cameraTextureDescriptor,
            TextureDesc sourceDesc)
        {
            float scaleCompensation = sourceDesc.width > 0
                ? cameraTextureDescriptor.width / (float)sourceDesc.width
                : 1.0f;
            return CreateSssParams(settings, scaleCompensation);
        }

        private static Vector4 CreateSssParams(HoSubsurfaceScatteringSettings settings, float scaleCompensation)
        {
            return new Vector4(
                Mathf.Max(0.0f, settings.strength),
                PackRadius(settings.radius, 24.0f),
                Mathf.Clamp((int)settings.quality, 1.0f, 32.0f),
                Mathf.Max(1.0f, scaleCompensation));
        }

        private static float PackRadius(float radius, float maxRadius)
        {
            float normalized = Mathf.Clamp01(Mathf.Max(0.0f, radius) / Mathf.Max(0.0001f, maxRadius));
            return normalized * normalized * maxRadius;
        }

        private static Vector4 CreateGateParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(
                Mathf.Max(0.0001f, settings.depthTolerance),
                Mathf.Max(0.01f, settings.normalTolerance),
                Mathf.Clamp01(settings.sourcePreserve),
                0.0f);
        }

    }

    internal sealed class HoSubsurfaceScatteringBlurPass : ScriptableRenderPass
    {
        private const int BlurPassIndex = 1;
        private readonly ProfilingSampler blurProfilingSampler;
        private readonly string blurPassName;
        private readonly Vector2 direction;
        private HoSubsurfaceScatteringSettings settings;
        private Material material;
        private bool vertical;

        private sealed class PassData
        {
            public TextureHandle source;
            public TextureHandle destination;
            public TextureHandle normalDepthTexture;
            public TextureHandle surfaceDataTexture;
            public Material material;
            public Vector4 sssParams;
            public Vector4 gateParams;
            public Vector4 direction;
        }

        public HoSubsurfaceScatteringBlurPass(string passName, Vector2 direction)
        {
            blurPassName = passName;
            this.direction = direction;
            blurProfilingSampler = new UnityEngine.Rendering.ProfilingSampler(passName);
        }

        public void Setup(
            HoSubsurfaceScatteringSettings settings,
            Material material,
            bool vertical)
        {
            this.settings = settings;
            this.material = material;
            this.vertical = vertical;
            renderPassEvent = vertical
                ? settings.GetVerticalBlurRenderPassEvent()
                : settings.GetHorizontalBlurRenderPassEvent();
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null)
            {
                return;
            }

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            HoAttributeCompositeRenderGraphResources acResources = frameData.GetOrCreate<HoAttributeCompositeRenderGraphResources>();
            HoGeometryBufferRenderGraphResources geometryResources = frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>();
            HoSubsurfaceScatteringRenderGraphResources sssResources = frameData.GetOrCreate<HoSubsurfaceScatteringRenderGraphResources>();
            TextureHandle source = vertical ? sssResources.diffusionTexture : sssResources.sourceTexture;
            if (!source.IsValid() || !acResources.HasIdentityPool || !geometryResources.HasRequiredTextures)
            {
                return;
            }

            TextureHandle destination = renderGraph.CreateTexture(HoSubsurfaceScatteringRenderGraphResources.CreateDescriptor(
                cameraData.cameraTargetDescriptor,
                settings,
                vertical ? HoSubsurfaceScatteringShaderConstants.SourceTextureName : HoSubsurfaceScatteringShaderConstants.DiffusionTextureName));
            HoSubsurfaceScatteringProfileShaderData.Set(material, settings);

            if (vertical)
            {
                sssResources.sourceTexture = destination;
            }
            else
            {
                sssResources.diffusionTexture = destination;
            }

            using (var builder = renderGraph.AddRasterRenderPass<PassData>(blurPassName, out PassData passData, blurProfilingSampler))
            {
                passData.source = source;
                passData.destination = destination;
                passData.normalDepthTexture = geometryResources.normalDepthTexture;
                passData.surfaceDataTexture = frameData.GetOrCreate<HoGeometryMaterialRenderGraphResources>().classificationTexture;
                passData.material = material;
                passData.sssParams = CreateSssParams(settings, cameraData.cameraTargetDescriptor, destination.GetDescriptor(renderGraph));
                passData.gateParams = CreateGateParams(settings);
                passData.direction = new Vector4(direction.x, direction.y, 0.0f, 0.0f);

                builder.UseTexture(source, AccessFlags.Read);
                builder.UseTexture(passData.normalDepthTexture, AccessFlags.Read);
                builder.UseTexture(passData.surfaceDataTexture, AccessFlags.Read);
                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.SetGlobalTextureAfterPass(destination, vertical ? HoSubsurfaceScatteringShaderConstants.SourceTextureId : HoSubsurfaceScatteringShaderConstants.DiffusionTextureId);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.ParamsId, data.sssParams);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.GateParamsId, data.gateParams);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.DirectionId, data.direction);
                    context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.NormalDepthTextureId, data.normalDepthTexture);
                    context.cmd.SetGlobalTexture(HoSurfaceBufferShaderConstants.ClassificationTextureId, data.surfaceDataTexture);
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, BlurPassIndex);
                });
            }
        }

        private static float PackRadius(float radius, float maxRadius)
        {
            float normalized = Mathf.Clamp01(Mathf.Max(0.0f, radius) / Mathf.Max(0.0001f, maxRadius));
            return normalized * normalized * maxRadius;
        }

        private static Vector4 CreateSssParams(
            HoSubsurfaceScatteringSettings settings,
            RenderTextureDescriptor cameraTextureDescriptor,
            TextureDesc targetDesc)
        {
            float scaleCompensation = targetDesc.width > 0
                ? cameraTextureDescriptor.width / (float)targetDesc.width
                : 1.0f;
            return new Vector4(Mathf.Max(0.0f, settings.strength), PackRadius(settings.radius, 24.0f), Mathf.Clamp((int)settings.quality, 1.0f, 32.0f), Mathf.Max(1.0f, scaleCompensation));
        }

        private static Vector4 CreateGateParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(Mathf.Max(0.0001f, settings.depthTolerance), Mathf.Max(0.01f, settings.normalTolerance), Mathf.Clamp01(settings.sourcePreserve), 0.0f);
        }
    }

    internal sealed class HoSubsurfaceScatteringTransmissionGatherPass : ScriptableRenderPass
    {
        private const int TransmissionGatherPassIndex = 2;
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-SubsurfaceScattering TransmissionGather");
        private HoSubsurfaceScatteringSettings settings;
        private Material material;

        private sealed class PassData
        {
            public TextureHandle source;
            public TextureHandle destination;
            public TextureHandle normalDepthTexture;
            public TextureHandle surfaceDataTexture;
            public Material material;
            public Vector4 gateParams;
            public Vector4 transmissionParams;
            public Vector4 transmissionColor;
            public Vector4 transmissionShapeParams;
        }

        public void Setup(
            HoSubsurfaceScatteringSettings settings,
            Material material)
        {
            this.settings = settings;
            this.material = material;
            renderPassEvent = settings.GetCompositeRenderPassEvent();
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null)
            {
                return;
            }

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            HoAttributeCompositeRenderGraphResources acResources = frameData.GetOrCreate<HoAttributeCompositeRenderGraphResources>();
            HoGeometryBufferRenderGraphResources geometryResources = frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>();
            HoSubsurfaceScatteringRenderGraphResources sssResources = frameData.GetOrCreate<HoSubsurfaceScatteringRenderGraphResources>();
            TextureHandle source = sssResources.sourceTexture;
            if (!source.IsValid() || !acResources.HasIdentityPool || !geometryResources.HasRequiredTextures)
            {
                return;
            }

            TextureHandle destination = renderGraph.CreateTexture(HoSubsurfaceScatteringRenderGraphResources.CreateDescriptor(
                cameraData.cameraTargetDescriptor,
                settings,
                HoSubsurfaceScatteringShaderConstants.TransmissionTextureName));
            sssResources.transmissionTexture = destination;
            HoSubsurfaceScatteringProfileShaderData.Set(material, settings);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Ho-SubsurfaceScattering TransmissionGather", out PassData passData, ProfilingSampler))
            {
                passData.source = source;
                passData.destination = destination;
                passData.normalDepthTexture = geometryResources.normalDepthTexture;
                passData.surfaceDataTexture = frameData.GetOrCreate<HoGeometryMaterialRenderGraphResources>().classificationTexture;
                passData.material = material;
                passData.gateParams = CreateGateParams(settings);
                passData.transmissionParams = CreateTransmissionParams(settings);
                passData.transmissionColor = settings.transmissionColor;
                passData.transmissionShapeParams = CreateTransmissionShapeParams(settings);

                builder.UseTexture(source, AccessFlags.Read);
                builder.UseTexture(passData.normalDepthTexture, AccessFlags.Read);
                builder.UseTexture(passData.surfaceDataTexture, AccessFlags.Read);
                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.SetGlobalTextureAfterPass(destination, HoSubsurfaceScatteringShaderConstants.TransmissionTextureId);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    SetMaterialProperties(data.material, data.gateParams, data.transmissionParams, data.transmissionColor, data.transmissionShapeParams);
                    context.cmd.SetGlobalTexture(HoSubsurfaceScatteringShaderConstants.SourceTextureId, data.source);
                    context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.NormalDepthTextureId, data.normalDepthTexture);
                    context.cmd.SetGlobalTexture(HoSurfaceBufferShaderConstants.ClassificationTextureId, data.surfaceDataTexture);
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, TransmissionGatherPassIndex);
                });
            }
        }

        private static void SetMaterialProperties(Material material, Vector4 gateParams, Vector4 transmissionParams, Vector4 transmissionColor, Vector4 transmissionShapeParams)
        {
            material.SetVector(HoSubsurfaceScatteringShaderConstants.GateParamsId, gateParams);
            material.SetVector(HoSubsurfaceScatteringShaderConstants.TransmissionParamsId, transmissionParams);
            material.SetVector(HoSubsurfaceScatteringShaderConstants.TransmissionColorId, transmissionColor);
            material.SetVector(HoSubsurfaceScatteringShaderConstants.TransmissionShapeParamsId, transmissionShapeParams);
        }

        private static Vector4 CreateGateParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(Mathf.Max(0.0001f, settings.depthTolerance), Mathf.Max(0.01f, settings.normalTolerance), Mathf.Clamp01(settings.sourcePreserve), 0.0f);
        }

        private static Vector4 CreateTransmissionParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(
                Mathf.Clamp01(settings.transmissionStrength),
                PackRadius(settings.transmissionRadius, 24.0f),
                Mathf.Clamp(settings.transmissionSamples, 2, 32),
                Mathf.Clamp01(settings.transmissionMainLightDirection));
        }

        private static Vector4 CreateTransmissionShapeParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(
                Mathf.Max(0.0f, settings.transmissionDepthWeight),
                Mathf.Max(0.0f, settings.transmissionEdgeBoost),
                Mathf.Clamp01(settings.transmissionRimWeight),
                Mathf.Clamp01(settings.transmissionSmoothing));
        }

        private static float PackRadius(float radius, float maxRadius)
        {
            float normalized = Mathf.Clamp01(Mathf.Max(0.0f, radius) / Mathf.Max(0.0001f, maxRadius));
            return normalized * normalized * maxRadius;
        }
    }

    internal sealed class HoSubsurfaceScatteringTransmissionBlurPass : ScriptableRenderPass
    {
        private const int TransmissionBlurPassIndex = 3;
        private readonly ProfilingSampler blurProfilingSampler;
        private readonly string blurPassName;
        private readonly Vector2 direction;
        private HoSubsurfaceScatteringSettings settings;
        private Material material;
        private bool vertical;

        private sealed class PassData
        {
            public TextureHandle source;
            public TextureHandle destination;
            public TextureHandle normalDepthTexture;
            public TextureHandle surfaceDataTexture;
            public Material material;
            public Vector4 gateParams;
            public Vector4 transmissionParams;
            public Vector4 transmissionShapeParams;
            public Vector4 direction;
        }

        public HoSubsurfaceScatteringTransmissionBlurPass(string passName, Vector2 direction)
        {
            blurPassName = passName;
            this.direction = direction;
            blurProfilingSampler = new UnityEngine.Rendering.ProfilingSampler(passName);
        }

        public void Setup(
            HoSubsurfaceScatteringSettings settings,
            Material material,
            bool vertical)
        {
            this.settings = settings;
            this.material = material;
            this.vertical = vertical;
            renderPassEvent = settings.GetCompositeRenderPassEvent();
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null)
            {
                return;
            }

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            HoAttributeCompositeRenderGraphResources acResources = frameData.GetOrCreate<HoAttributeCompositeRenderGraphResources>();
            HoGeometryBufferRenderGraphResources geometryResources = frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>();
            HoSubsurfaceScatteringRenderGraphResources sssResources = frameData.GetOrCreate<HoSubsurfaceScatteringRenderGraphResources>();
            TextureHandle source = vertical ? sssResources.transmissionTempTexture : sssResources.transmissionTexture;
            if (!source.IsValid() || !acResources.HasIdentityPool || !geometryResources.HasRequiredTextures)
            {
                return;
            }

            TextureHandle destination = renderGraph.CreateTexture(HoSubsurfaceScatteringRenderGraphResources.CreateDescriptor(
                cameraData.cameraTargetDescriptor,
                settings,
                vertical ? HoSubsurfaceScatteringShaderConstants.TransmissionTextureName : HoSubsurfaceScatteringShaderConstants.TransmissionTempTextureName));
            HoSubsurfaceScatteringProfileShaderData.Set(material, settings);

            if (vertical)
            {
                sssResources.transmissionTexture = destination;
            }
            else
            {
                sssResources.transmissionTempTexture = destination;
            }

            using (var builder = renderGraph.AddRasterRenderPass<PassData>(blurPassName, out PassData passData, blurProfilingSampler))
            {
                passData.source = source;
                passData.destination = destination;
                passData.normalDepthTexture = geometryResources.normalDepthTexture;
                passData.surfaceDataTexture = frameData.GetOrCreate<HoGeometryMaterialRenderGraphResources>().classificationTexture;
                passData.material = material;
                passData.gateParams = CreateGateParams(settings);
                passData.transmissionParams = CreateTransmissionParams(settings);
                passData.transmissionShapeParams = CreateTransmissionShapeParams(settings);
                passData.direction = new Vector4(direction.x, direction.y, 0.0f, 0.0f);

                builder.UseTexture(source, AccessFlags.Read);
                builder.UseTexture(passData.normalDepthTexture, AccessFlags.Read);
                builder.UseTexture(passData.surfaceDataTexture, AccessFlags.Read);
                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.SetGlobalTextureAfterPass(destination, vertical ? HoSubsurfaceScatteringShaderConstants.TransmissionTextureId : HoSubsurfaceScatteringShaderConstants.TransmissionTempTextureId);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.GateParamsId, data.gateParams);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.TransmissionParamsId, data.transmissionParams);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.TransmissionShapeParamsId, data.transmissionShapeParams);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.DirectionId, data.direction);
                    context.cmd.SetGlobalTexture(HoSubsurfaceScatteringShaderConstants.SourceTextureId, data.source);
                    context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.NormalDepthTextureId, data.normalDepthTexture);
                    context.cmd.SetGlobalTexture(HoSurfaceBufferShaderConstants.ClassificationTextureId, data.surfaceDataTexture);
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, TransmissionBlurPassIndex);
                });
            }
        }

        private static Vector4 CreateGateParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(Mathf.Max(0.0001f, settings.depthTolerance), Mathf.Max(0.01f, settings.normalTolerance), Mathf.Clamp01(settings.sourcePreserve), 0.0f);
        }

        private static Vector4 CreateTransmissionParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(
                Mathf.Clamp01(settings.transmissionStrength),
                PackRadius(settings.transmissionRadius, 24.0f),
                Mathf.Clamp(settings.transmissionSamples, 2, 32),
                Mathf.Clamp01(settings.transmissionMainLightDirection));
        }

        private static Vector4 CreateTransmissionShapeParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(
                Mathf.Max(0.0f, settings.transmissionDepthWeight),
                Mathf.Max(0.0f, settings.transmissionEdgeBoost),
                Mathf.Clamp01(settings.transmissionRimWeight),
                Mathf.Clamp01(settings.transmissionSmoothing));
        }

        private static float PackRadius(float radius, float maxRadius)
        {
            float normalized = Mathf.Clamp01(Mathf.Max(0.0f, radius) / Mathf.Max(0.0001f, maxRadius));
            return normalized * normalized * maxRadius;
        }
    }

    internal sealed class HoSubsurfaceScatteringCompositePass : ScriptableRenderPass
    {
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-SubsurfaceScattering Composite");
        private HoSubsurfaceScatteringSettings settings;
        private Material material;

        private sealed class PassData
        {
            public TextureHandle cameraColor;
            public TextureHandle sssTexture;
            public TextureHandle transmissionTexture;
            public TextureHandle normalDepthTexture;
            public TextureHandle surfaceDataTexture;
            public Material material;
            public Vector4 sssParams;
            public Vector4 gateParams;
            public Vector4 color;
            public Vector4 transmissionParams;
            public Vector4 transmissionColor;
            public Vector4 transmissionShapeParams;
            public Vector4 compositeParams;
        }

        public void Setup(
            HoSubsurfaceScatteringSettings settings,
            Material material)
        {
            this.settings = settings;
            this.material = material;
            renderPassEvent = settings.GetCompositeRenderPassEvent();
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null)
            {
                return;
            }

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            HoAttributeCompositeRenderGraphResources acResources = frameData.GetOrCreate<HoAttributeCompositeRenderGraphResources>();
            HoGeometryBufferRenderGraphResources geometryResources = frameData.GetOrCreate<HoGeometryBufferRenderGraphResources>();
            HoSubsurfaceScatteringRenderGraphResources sssResources = frameData.GetOrCreate<HoSubsurfaceScatteringRenderGraphResources>();
            TextureHandle cameraColor = resourceData.activeColorTexture;
            TextureHandle sssTexture = sssResources.sourceTexture;
            TextureHandle transmissionTexture = sssResources.transmissionTexture;
            if (!cameraColor.IsValid()
                || !sssTexture.IsValid()
                || !transmissionTexture.IsValid()
                || !acResources.HasIdentityPool
                || !geometryResources.HasRequiredTextures)
            {
                return;
            }

            TextureDesc destinationDesc = renderGraph.GetTextureDesc(cameraColor);
            destinationDesc.name = "_HoExtSSSCompositeColor";
            destinationDesc.clearBuffer = false;
            destinationDesc.depthBufferBits = 0;
            TextureHandle destination = renderGraph.CreateTexture(destinationDesc);
            HoSubsurfaceScatteringProfileShaderData.Set(material, settings);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Ho-SubsurfaceScattering Composite", out PassData passData, ProfilingSampler))
            {
                passData.cameraColor = cameraColor;
                passData.sssTexture = sssTexture;
                passData.transmissionTexture = transmissionTexture;
                passData.normalDepthTexture = geometryResources.normalDepthTexture;
                passData.surfaceDataTexture = frameData.GetOrCreate<HoGeometryMaterialRenderGraphResources>().classificationTexture;
                passData.material = material;
                passData.sssParams = CreateSssParams(settings);
                passData.gateParams = CreateGateParams(settings);
                passData.color = settings.color;
                passData.transmissionParams = CreateTransmissionParams(settings);
                passData.transmissionColor = settings.transmissionColor;
                passData.transmissionShapeParams = CreateTransmissionShapeParams(settings);
                passData.compositeParams = CreateCompositeParams(settings);

                builder.UseTexture(cameraColor, AccessFlags.Read);
                builder.UseTexture(sssTexture, AccessFlags.Read);
                builder.UseTexture(transmissionTexture, AccessFlags.Read);
                builder.UseTexture(passData.normalDepthTexture, AccessFlags.Read);
                builder.UseTexture(passData.surfaceDataTexture, AccessFlags.Read);
                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.ParamsId, data.sssParams);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.GateParamsId, data.gateParams);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.ColorId, data.color);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.TransmissionParamsId, data.transmissionParams);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.TransmissionColorId, data.transmissionColor);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.TransmissionShapeParamsId, data.transmissionShapeParams);
                    data.material.SetVector(HoSubsurfaceScatteringShaderConstants.CompositeParamsId, data.compositeParams);
                    context.cmd.SetGlobalTexture(HoSubsurfaceScatteringShaderConstants.SourceTextureId, data.sssTexture);
                    context.cmd.SetGlobalTexture(HoSubsurfaceScatteringShaderConstants.TransmissionTextureId, data.transmissionTexture);
                    context.cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.NormalDepthTextureId, data.normalDepthTexture);
                    context.cmd.SetGlobalTexture(HoSurfaceBufferShaderConstants.ClassificationTextureId, data.surfaceDataTexture);
                    Blitter.BlitTexture(context.cmd, data.cameraColor, new Vector4(1, 1, 0, 0), data.material, 4);
                });
            }

            resourceData.cameraColor = destination;
        }

        private static Vector4 CreateSssParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(Mathf.Max(0.0f, settings.strength), PackRadius(settings.radius, 24.0f), Mathf.Clamp((int)settings.quality, 1.0f, 32.0f), 0.0f);
        }

        private static Vector4 CreateGateParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(Mathf.Max(0.0001f, settings.depthTolerance), Mathf.Max(0.01f, settings.normalTolerance), Mathf.Clamp01(settings.sourcePreserve), 0.0f);
        }

        private static Vector4 CreateTransmissionParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(
                Mathf.Clamp01(settings.transmissionStrength),
                PackRadius(settings.transmissionRadius, 24.0f),
                Mathf.Clamp(settings.transmissionSamples, 2, 32),
                Mathf.Clamp01(settings.transmissionMainLightDirection));
        }

        private static float PackRadius(float radius, float maxRadius)
        {
            float normalized = Mathf.Clamp01(Mathf.Max(0.0f, radius) / Mathf.Max(0.0001f, maxRadius));
            return normalized * normalized * maxRadius;
        }

        private static Vector4 CreateTransmissionShapeParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(
                Mathf.Max(0.0f, settings.transmissionDepthWeight),
                Mathf.Max(0.0f, settings.transmissionEdgeBoost),
                Mathf.Clamp01(settings.transmissionRimWeight),
                Mathf.Clamp01(settings.transmissionSmoothing));
        }

        private static Vector4 CreateCompositeParams(HoSubsurfaceScatteringSettings settings)
        {
            return new Vector4(
                Mathf.Clamp((float)settings.transmissionBlendMode, 0.0f, 4.0f),
                Mathf.Clamp01(settings.transmissionTintInjection),
                0.0f,
                0.0f);
        }
    }

    internal sealed class HoSubsurfaceScatteringRenderGraphResources : ContextItem
    {
        public TextureHandle sourceTexture = TextureHandle.nullHandle;
        public TextureHandle diffusionTexture = TextureHandle.nullHandle;
        public TextureHandle transmissionTexture = TextureHandle.nullHandle;
        public TextureHandle transmissionTempTexture = TextureHandle.nullHandle;

        public override void Reset()
        {
            sourceTexture = TextureHandle.nullHandle;
            diffusionTexture = TextureHandle.nullHandle;
            transmissionTexture = TextureHandle.nullHandle;
            transmissionTempTexture = TextureHandle.nullHandle;
        }

        public static TextureDesc CreateDescriptor(
            RenderTextureDescriptor cameraTextureDescriptor,
            HoSubsurfaceScatteringSettings settings,
            string name)
        {
            int divisor = Mathf.Max(1, (int)settings.renderScale);
            TextureDesc descriptor = new TextureDesc(
                Mathf.Max(1, cameraTextureDescriptor.width / divisor),
                Mathf.Max(1, cameraTextureDescriptor.height / divisor));
            descriptor.name = name;
            descriptor.format = HoSubsurfaceScatteringDescriptors.GetColorGraphicsFormat(cameraTextureDescriptor);
            descriptor.dimension = cameraTextureDescriptor.dimension;
            descriptor.slices = cameraTextureDescriptor.volumeDepth;
            descriptor.depthBufferBits = 0;
            descriptor.msaaSamples = MSAASamples.None;
            descriptor.clearBuffer = false;
            descriptor.filterMode = FilterMode.Bilinear;
            descriptor.wrapMode = TextureWrapMode.Clamp;
            descriptor.useDynamicScale = cameraTextureDescriptor.useDynamicScale;
            descriptor.useDynamicScaleExplicit = cameraTextureDescriptor.useDynamicScaleExplicit;
            descriptor.vrUsage = cameraTextureDescriptor.vrUsage;
            return descriptor;
        }
    }

    internal static class HoSubsurfaceScatteringDescriptors
    {
        internal static GraphicsFormat GetColorGraphicsFormat(RenderTextureDescriptor cameraTextureDescriptor)
        {
            if (cameraTextureDescriptor.graphicsFormat != GraphicsFormat.None &&
                SystemInfo.IsFormatSupported(cameraTextureDescriptor.graphicsFormat, GraphicsFormatUsage.Render))
            {
                return cameraTextureDescriptor.graphicsFormat;
            }

            if (SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.Render))
            {
                return GraphicsFormat.R16G16B16A16_SFloat;
            }

            return SystemInfo.GetGraphicsFormat(DefaultFormat.HDR);
        }
    }
}
