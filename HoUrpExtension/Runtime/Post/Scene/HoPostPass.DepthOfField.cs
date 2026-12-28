using HoUrpExtension.GeometryBuffer;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class HoPostPass
    {
        private static readonly int FarDiscId = Shader.PropertyToID("_HoDofFarDisc");
        private static readonly int NearDiscId = Shader.PropertyToID("_HoDofNearDisc");
        private const int DiscPrefilter = 3, DiscGather = 4, DiscMax = 5, DiscResolve = 6, DiscCompose = 7;

        private readonly struct DiscPair
        {
            public readonly TextureHandle far, near;
            public DiscPair(TextureHandle f, TextureHandle n) { far = f; near = n; }
            public bool Valid => far.IsValid() && near.IsValid();
        }

        // Keep the signed CoC at source resolution. Far radiance and premultiplied
        // near coverage must not be filtered together or the silhouette bleeds.
        private static DiscPair RecordDiscLayers(RenderGraph graph, TextureHandle source, TextureHandle radius,
            HoPostRuntimeLayer runtime, float focus)
        {
            var l = runtime.settings;
            if (!radius.IsValid() || l.parameters8.x <= .5f || l.parameters0.x < .5f ||
                l.parameters4.x > .5f || SystemInfo.supportedRenderTargetCount < 2 ||
                runtime.material.FindPass("Ho Post DoF Disc Compose") != DiscCompose ||
                !SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.Render))
                return default;
            var full = graph.GetTextureDesc(source);
            if (full.width < 2 || full.height < 2) return default;
            var desc = new TextureDesc(full.width / 2, full.height / 2)
            {
                colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                clearBuffer = false
            };
            DiscPair pair = default;
            for (int i = DiscPrefilter; i <= DiscResolve; i++)
            {
                desc.name = "_HoDofFar";
                var far = graph.CreateTexture(desc);
                desc.name = "_HoDofNear";
                var near = i == DiscMax ? pair.near : graph.CreateTexture(desc);
                using var builder = graph.AddRasterRenderPass<PassData>("Ho Post DoF Discs", out var d, filterSampler);
                d.source = i == DiscPrefilter ? source : pair.far;
                d.dofRadius = i == DiscPrefilter ? radius : default;
                d.discs = i == DiscMax ? default : pair;
                d.layer = l;
                d.material = runtime.material;
                d.passIndex = i;
                d.dynamicFocusDistance = focus;
                builder.UseTexture(d.source, AccessFlags.Read);
                if (d.dofRadius.IsValid()) builder.UseTexture(radius, AccessFlags.Read);
                if (d.discs.Valid) builder.UseTexture(pair.near, AccessFlags.Read);
                builder.SetRenderAttachment(far, 0, AccessFlags.WriteAll);
                if (i != DiscMax) builder.SetRenderAttachment(near, 1, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    ApplyLayerProperties(data.layer, data.material, data.dynamicFocusDistance);
                    if (data.dofRadius.IsValid()) context.cmd.SetGlobalTexture(DofRadiusId, data.dofRadius);
                    if (data.discs.Valid) context.cmd.SetGlobalTexture(NearDiscId, data.discs.near);
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, data.passIndex);
                });
                pair = new DiscPair(far, near);
            }
            return pair;
        }

        private const int DofRadiusPass = 1;
        private const int DofFilterPass = 2;
        private static readonly int DofRadiusId = Shader.PropertyToID("_HoPostDofRadius");

        // Compute the full-precision normalized radius once for each source pixel. It belongs
        // to this layer; a second DoF layer can have a different lens or focus.
        private static TextureHandle RecordDofRadius(RenderGraph graph, TextureHandle source,
            HoGeometryBufferRenderGraphResources geometry, HoPostRuntimeLayer layer,
            float focus, UniversalCameraData cameraData)
        {
            HoPostLayer settings = layer.settings;
            if (settings.effect != HoPostEffect.DepthOfField || settings.PreviewMask || settings.passIndex != 0 ||
                settings.materialOverride != null || settings.shaderOverride != null || settings.parameters1.z <= 0 ||
                cameraData.xrRendering || geometry == null || !geometry.normalDepthTexture.IsValid() ||
                layer.material.FindPass("Ho Post DoF Radius") != DofRadiusPass ||
                layer.material.FindPass("Ho Post DoF Filter") != DofFilterPass ||
                !SystemInfo.IsFormatSupported(GraphicsFormat.R32_SFloat, GraphicsFormatUsage.Render))
                return TextureHandle.nullHandle;

            var desc = graph.GetTextureDesc(source);
            bool Aligned(TextureDesc d) => d.dimension == TextureDimension.Tex2D
                && !d.useDynamicScale && !d.useDynamicScaleExplicit && d.msaaSamples == MSAASamples.None
                && d.width == desc.width && d.height == desc.height;
            var outline = geometry.outlineNormalDepthTexture;
            var coverage = geometry.outlineCoverageTexture;
            if (!Aligned(desc) || !Aligned(graph.GetTextureDesc(geometry.normalDepthTexture))
                || (outline.IsValid() && !Aligned(graph.GetTextureDesc(outline)))
                || (coverage.IsValid() && !Aligned(graph.GetTextureDesc(coverage))))
                return TextureHandle.nullHandle;

            var radius = graph.CreateTexture(new TextureDesc(desc.width, desc.height)
            {
                name = "Ho Post DoF Radius",
                format = GraphicsFormat.R32_SFloat,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            });
            using var builder = graph.AddRasterRenderPass<PassData>("Ho Post DoF Radius", out var data, filterSampler);
            data.material = layer.material;
            data.layer = settings;
            data.dynamicFocusDistance = focus;
            data.normalDepthTexture = geometry.normalDepthTexture;
            data.outlineNormalDepthTexture = outline;
            data.outlineCoverageTexture = coverage;
            builder.UseTexture(data.normalDepthTexture, AccessFlags.Read);
            if (outline.IsValid()) builder.UseTexture(outline, AccessFlags.Read);
            if (coverage.IsValid()) builder.UseTexture(coverage, AccessFlags.Read);
            builder.SetRenderAttachment(radius, 0, AccessFlags.WriteAll);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
            {
                ApplyLayerProperties(d.layer, d.material, d.dynamicFocusDistance);
                var cmd = context.cmd;
                cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.ValidId, 1);
                cmd.SetGlobalFloat(SceneShaderIDs.OutlineDepthValidId, d.outlineNormalDepthTexture.IsValid() ? 1 : 0);
                cmd.SetGlobalFloat(HoGeometryBufferShaderConstants.OutlineCoverageTextureValidId, d.outlineCoverageTexture.IsValid() ? 1 : 0);
                cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.NormalDepthTextureId, d.normalDepthTexture);
                if (d.outlineNormalDepthTexture.IsValid())
                    cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.OutlineNormalDepthTextureId, d.outlineNormalDepthTexture);
                if (d.outlineCoverageTexture.IsValid())
                    cmd.SetGlobalTexture(HoGeometryBufferShaderConstants.OutlineCoverageTextureId, d.outlineCoverageTexture);
                Blitter.BlitTexture(cmd, d.normalDepthTexture, new Vector4(1, 1, 0, 0), d.material, DofRadiusPass);
            });
            return radius;
        }
    }
}
