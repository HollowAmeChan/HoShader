using System.Runtime.CompilerServices;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.CameraOutput;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class HoPostPass
    {
        // All layers read the same camera displacement. Only timing is shared.
        readonly ConditionalWeakTable<Camera, HoPostMotion.History> motionHistory = new();

        static class MotionIds
        {
            internal static readonly int Source = Shader.PropertyToID("_BlitTexture");
            internal static readonly int Scale = Shader.PropertyToID("_BlitScaleBias");
            internal static readonly int Size = Shader.PropertyToID("_HoMotionSize");
            internal static readonly int Vectors = Shader.PropertyToID("_HoMotionVectors");
            internal static readonly int Depth = Shader.PropertyToID("_HoMotionDepth");
            internal static readonly int Query = Shader.PropertyToID("_HoMotionFaceQuery");
            internal static readonly int Exposure = Shader.PropertyToID("_HoMotionExposure");
            internal static readonly int Filter = Shader.PropertyToID("_HoMotionFilter");
            internal static readonly int Data = Shader.PropertyToID("_HoMotionData");
            internal static readonly int Neighbours = Shader.PropertyToID("_HoMotionNeighbours");
        }

        sealed class MotionInputData
        {
            internal Material material;
            internal TextureHandle vectors, depth;
            internal HoAttributeCompositeRenderGraphResources regions;
            internal Vector4 exposure, size;
            internal int pass;
        }

        sealed class MotionDrawData
        {
            internal Material material;
            internal TextureHandle source, motion, neighbours;
            internal Vector4 filter, size;
            internal int pass;
        }

        static Vector4 MotionSize(TextureDesc desc) => new(desc.width, desc.height, 1f / desc.width, 1f / desc.height);

        TextureHandle RecordMotionBlur(RenderGraph graph, ContextContainer frame, in HoPostRuntimeLayer item,
            UniversalResourceData resources, HoAttributeCompositeRenderGraphResources regions, TextureHandle source)
        {
            var camera = frame.Get<UniversalCameraData>().camera;
            var desc = graph.GetTextureDesc(source);
            bool preview = item.Uses(HoPostInputs.Preview);
            bool velocity = item.Uses(HoPostInputs.Motion);
            bool face = item.Uses(HoPostInputs.FaceProtection) && regions != null && regions.published &&
                regions.HasIdentityPool && regions.surfaceSemanticBindings.IsValid();
            var vectors = velocity ? resources.motionVectorColor : TextureHandle.nullHandle;
            var depth = preview ? TextureHandle.nullHandle : resources.cameraDepthTexture;
            if ((velocity && !vectors.IsValid()) || (!preview && !depth.IsValid()))
            {
                motionHistory.Remove(camera);
                return source;
            }

            var layer = item.settings;
            var a = layer.parameters0;
            var b = layer.parameters1;
            var clock = item.clock;
            double time = clock.Bound ? clock.seconds : Time.timeAsDouble;
            double interval = velocity ? motionHistory.GetOrCreateValue(camera).Advance(Time.frameCount, time,
                clock.epoch, HoCameraHistory.Version(camera), desc.width, desc.height, camera.orthographic,
                clock.frameDuration, Time.deltaTime) : 0;
            if (!preview && !(interval > 0)) return source;
            float exposure = interval > 0
                ? (float)(HoPostMotion.OutputStep(clock, b.z, Time.captureDeltaTime) / interval) * Mathf.Clamp01(a.x / 360f)
                : 0f;

            desc.depthBufferBits = DepthBits.None;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.clearBuffer = false;
            var colorDesc = desc;
            HoPostTextures.EnsureHdrTextureDesc(ref colorDesc, preservePackedHdr);
            // Signed velocities and rejection weights always need full RGBA.
            HoPostTextures.EnsureHdrTextureDesc(ref desc);
            desc.name = "_HoMotionData";
            var data = preview ? CreateDebugTarget(graph, frame) : graph.CreateTexture(desc);
            var size = MotionSize(desc);
            using (var builder = graph.AddRasterRenderPass<MotionInputData>(preview ? "Ho Post Motion Preview" :
                       "Ho Post Motion Exposure", out var d, filterSampler))
            {
                d.material = item.material;
                d.vectors = vectors;
                d.depth = depth;
                d.size = size;
                d.exposure = new Vector4(exposure, Mathf.Clamp(a.z, 0, 64), Mathf.Clamp(b.x, 0, 4), Mathf.Clamp01(a.w));
                d.pass = preview ? (velocity ? 1 : 2) : 0;
                d.regions = face ? regions : null;
                if (vectors.IsValid()) builder.UseTexture(vectors, AccessFlags.Read);
                if (depth.IsValid()) builder.UseTexture(depth, AccessFlags.Read);
                if (face)
                {
                    HoAttributeCompositeBindings.ReadIdentityPool(builder, regions);
                    HoAttributeCompositeBindings.ReadSurfaceSemantics(builder, regions);
                }
                builder.SetRenderAttachment(data, 0, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (MotionInputData d, RasterGraphContext ctx) =>
                {
                    var block = ctx.renderGraphPool.GetTempMaterialPropertyBlock();
                    block.SetVector(MotionIds.Scale, new Vector4(1, 1, 0, 0));
                    block.SetVector(MotionIds.Size, d.size);
                    block.SetVector(MotionIds.Exposure, d.exposure);
                    if (d.vectors.IsValid()) block.SetTexture(MotionIds.Vectors, (Texture)d.vectors);
                    if (d.depth.IsValid()) block.SetTexture(MotionIds.Depth, (Texture)d.depth);
                    block.SetInteger(MotionIds.Query, d.regions == null ? 0 : HoPostMotion.ProtectedTags);
                    if (d.regions != null) HoAttributeCompositeBindings.BindIdentityPool(block, d.regions);
                    CoreUtils.DrawFullScreen(ctx.cmd, d.material, block, d.pass);
                });
            }
            if (preview) return source;

            colorDesc.name = "_HoPostMotionBlur";
            var output = graph.CreateTexture(colorDesc);
            var filter = new Vector4(Mathf.Clamp(Mathf.RoundToInt(a.y), 2, 32), Mathf.Clamp(b.y, .001f, .2f),
                Mathf.Clamp01(layer.intensity), a.z > 32 ? 2 : 1);
            desc.format = GraphicsFormat.R16G16_SFloat;
            desc.filterMode = FilterMode.Point;
            var previous = data;
            for (int i = 0; i < 2; i++)
            {
                var inputSize = MotionSize(desc);
                desc.width = (desc.width + 3) / 4;
                desc.height = (desc.height + 3) / 4;
                desc.name = i == 0 ? "_HoMotionMax4" : "_HoMotionMax16";
                var tile = graph.CreateTexture(desc);
                RecordMotionDraw(graph, item.material, 3, "Ho Post Motion Tile Max", inputSize, filter, previous, tile);
                previous = tile;
            }
            desc.name = "_HoMotionNeighbours";
            var neighbours = graph.CreateTexture(desc);
            RecordMotionDraw(graph, item.material, 4, "Ho Post Motion Neighbours", MotionSize(desc), filter, previous, neighbours);
            RecordMotionDraw(graph, item.material, 5, "Ho Post Motion Blur", size, filter, source, output, data, neighbours);
            return output;
        }

        static void RecordMotionDraw(RenderGraph graph, Material material, int pass, string label, Vector4 size,
            Vector4 filter, TextureHandle source, TextureHandle target, TextureHandle motion = default,
            TextureHandle neighbours = default)
        {
            using var builder = graph.AddRasterRenderPass<MotionDrawData>(label, out var d, filterSampler);
            d.source = source;
            d.motion = motion;
            d.neighbours = neighbours;
            d.size = size;
            d.filter = filter;
            d.material = material;
            d.pass = pass;
            builder.UseTexture(source, AccessFlags.Read);
            if (motion.IsValid()) builder.UseTexture(motion, AccessFlags.Read);
            if (neighbours.IsValid()) builder.UseTexture(neighbours, AccessFlags.Read);
            builder.SetRenderAttachment(target, 0, AccessFlags.WriteAll);
            builder.SetRenderFunc(static (MotionDrawData d, RasterGraphContext ctx) =>
            {
                var block = ctx.renderGraphPool.GetTempMaterialPropertyBlock();
                block.SetVector(MotionIds.Scale, new Vector4(1, 1, 0, 0));
                block.SetVector(MotionIds.Size, d.size);
                block.SetVector(MotionIds.Filter, d.filter);
                block.SetTexture(MotionIds.Source, (Texture)d.source);
                if (d.motion.IsValid()) block.SetTexture(MotionIds.Data, (Texture)d.motion);
                if (d.neighbours.IsValid()) block.SetTexture(MotionIds.Neighbours, (Texture)d.neighbours);
                CoreUtils.DrawFullScreen(ctx.cmd, d.material, block, d.pass);
            });
        }
    }
}
