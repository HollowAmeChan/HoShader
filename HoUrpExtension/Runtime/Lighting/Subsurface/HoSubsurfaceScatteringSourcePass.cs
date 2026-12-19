using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using HoUrpExtension.GeometryBuffer;
// SSS 的输入全部来自 AC 门面（覆盖率吃 OB 身份池、表面数值吃 SB），MB 在这条链上已经没有输入：
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.SurfaceBuffer;

namespace HoUrpExtension.SubsurfaceScattering
{
    internal sealed class HoSubsurfaceScatteringSourcePass : ScriptableRenderPass
    {
#if UNITY_EDITOR
        internal string MissingInput { get; set; }
#endif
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
            if (!hasCameraColor || !hasCoverageSource || !hasGeometryBuffer)
            {
#if UNITY_EDITOR
                MissingInput = !hasCameraColor ? "当前相机颜色不可用。" :
                    !hasCoverageSource ? "请在 Volume 启用区域遮罩并在散射前生成物体覆盖率。" :
                    "请在 Volume 启用几何缓冲并在散射前生成深度和法线。";
#endif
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
#if UNITY_EDITOR
                MissingInput = "请启用几何缓冲的材质表面输出，并检查绘制顺序。";
#endif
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
}
