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
}
