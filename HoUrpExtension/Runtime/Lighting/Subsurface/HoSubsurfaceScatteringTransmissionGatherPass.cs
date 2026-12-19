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
    internal sealed class HoSubsurfaceScatteringTransmissionGatherPass : ScriptableRenderPass
    {
        private const int TransmissionGatherPassIndex = 2;
        private static readonly ProfilingSampler ProfilingSampler = new("Ho-SubsurfaceScattering TransmissionGather");
        private HoSubsurfaceScatteringSettings settings;
        private Material material;

        private sealed class PassData
        {
            public TextureHandle source;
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
}
