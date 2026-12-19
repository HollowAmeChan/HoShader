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
}
