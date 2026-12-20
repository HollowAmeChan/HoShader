using HoUrpExtension.GeometryBuffer;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.GTAO
{
    internal sealed partial class HoGTAOPass
    {
        private static readonly int MotionTilesId = Shader.PropertyToID("_HoGTAOMotionTiles");
        private static readonly int MotionTileSizeId = Shader.PropertyToID("_HoGTAOMotionTileSize");
        private static readonly int PhasesId = Shader.PropertyToID("_HoGTAOPhases");
        private static readonly int PreviousGeometryId = Shader.PropertyToID("_HoGTAOPreviousGeometry");
        private static readonly int ResetTilesId = Shader.PropertyToID("_HoGTAOResetTiles");
        private static readonly int CurrentId = Shader.PropertyToID("_HoGTAOCurrentTex");
        private static readonly int PhaseId = Shader.PropertyToID("_HoGTAOPhase");
        private ComputeShader tileShader;
        private int tileKernel, historyKernel, storeKernel;

        private sealed class StorePhaseData
        {
            internal ComputeShader shader;
            internal int kernel, phase, width, height;
            internal TextureHandle current, phases;
        }

        private sealed class MotionTileData
        {
            internal ComputeShader shader;
            internal int kernel, columns, rows;
            internal TextureHandle vectors, mask, delta, tiles, depth, normals;
            internal BufferHandle previous;
            internal bool reset;
        }

        // The classification footprint matches HoGTAOMotionTiles.compute.
        private const int MotionTileSize = 128;
        private const GraphicsFormat MotionTileFormat = GraphicsFormat.R32G32B32A32_SFloat;

        private TextureHandle RecordMotionTiles(RenderGraph graph, TextureHandle vectors, TextureHandle mask,
            TextureHandle delta, TextureHandle normalDepth, TextureHandle depth, UniversalCameraData camera,
            Vector4 depthToView, int width, int height, out TextureHandle phases)
        {
            phases = TextureHandle.nullHandle;
            if (!vectors.IsValid() || !mask.IsValid() || !delta.IsValid() || !SystemInfo.supportsComputeShaders
                || !SystemInfo.IsFormatSupported(MotionTileFormat, GraphicsFormatUsage.LoadStore))
                return TextureHandle.nullHandle;

            // No assumptions about upscalers, XR views or dynamic viewport mappings.
            bool MatchesView(TextureDesc desc) => desc.dimension == TextureDimension.Tex2D
                && !desc.bindTextureMS && !desc.useDynamicScale && !desc.useDynamicScaleExplicit
                && desc.width == width && desc.height == height && desc.msaaSamples == MSAASamples.None;
            if (!MatchesView(graph.GetTextureDesc(vectors)) || !MatchesView(graph.GetTextureDesc(mask))
                || !MatchesView(graph.GetTextureDesc(delta)))
                return TextureHandle.nullHandle;

            if (tileShader == null)
            {
                tileShader = Resources.Load<ComputeShader>("HoUrpExtension/HoGTAOMotionTiles");
                if (tileShader == null) return TextureHandle.nullHandle;
                tileKernel = tileShader.FindKernel("Classify");
                historyKernel = tileShader.FindKernel("ClassifyHistory");
                storeKernel = tileShader.FindKernel("StorePhase");
            }

            int columns = (width + MotionTileSize - 1) / MotionTileSize;
            int rows = (height + MotionTileSize - 1) / MotionTileSize;
            var cache = history.PhaseHistory;
            var normals = graph.GetTextureDesc(normalDepth);
            bool compatible = !camera.xrRendering && MatchesView(normals) && MatchesView(graph.GetTextureDesc(depth))
                && normals.format == GraphicsFormat.R16G16B16A16_SFloat;
            if (!compatible) cache.Dispose();
            bool compare = compatible && cache.Prepare(Time.frameCount, width, height, columns * rows, camera.camera,
                camera.GetViewMatrix(), camera.GetProjectionMatrix(), depthToView, settings);

            var tiles = graph.CreateTexture(new TextureDesc(columns, rows)
            {
                name = "Ho-GTAO motion tiles",
                format = MotionTileFormat,
                enableRandomWrite = true
            });
            using var builder = graph.AddComputePass<MotionTileData>("Ho-GTAO Classify Motion", out var data);
            data.shader = tileShader;
            data.kernel = compare ? historyKernel : tileKernel;
            data.columns = columns;
            data.rows = rows;
            data.vectors = vectors;
            data.mask = mask;
            data.delta = delta;
            data.tiles = tiles;
            data.previous = BufferHandle.nullHandle;
            builder.UseTexture(vectors, AccessFlags.Read);
            builder.UseTexture(mask, AccessFlags.Read);
            builder.UseTexture(delta, AccessFlags.Read);
            if (compare)
            {
                phases = graph.ImportTexture(cache.Phases);
                data.depth = depth;
                data.normals = normalDepth;
                data.previous = graph.ImportBuffer(cache.Geometry);
                data.reset = cache.ResetTiles;
                builder.UseTexture(depth, AccessFlags.Read);
                builder.UseTexture(normalDepth, AccessFlags.Read);
                builder.UseBuffer(data.previous, AccessFlags.ReadWrite);
            }
            builder.UseTexture(tiles, AccessFlags.WriteAll);
            builder.SetRenderFunc(static (MotionTileData d, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetComputeTextureParam(d.shader, d.kernel, MotionVectorTextureId, d.vectors);
                cmd.SetComputeTextureParam(d.shader, d.kernel, HoGTAOShaderConstants.MotionMaskId, d.mask);
                cmd.SetComputeTextureParam(d.shader, d.kernel, HoGTAOShaderConstants.MotionDeltaId, d.delta);
                if (d.previous.IsValid())
                {
                    cmd.SetComputeTextureParam(d.shader, d.kernel, DepthMip0Id, d.depth);
                    cmd.SetComputeTextureParam(d.shader, d.kernel, HoGeometryBufferShaderConstants.NormalDepthTextureId, d.normals);
                    cmd.SetComputeBufferParam(d.shader, d.kernel, PreviousGeometryId, d.previous);
                    cmd.SetComputeIntParam(d.shader, ResetTilesId, d.reset ? 1 : 0);
                }
                cmd.SetComputeTextureParam(d.shader, d.kernel, MotionTilesId, d.tiles);
                cmd.DispatchCompute(d.shader, d.kernel, d.columns, d.rows, 1);
            });
            return tiles;
        }

        private void StorePhase(RenderGraph graph, TextureHandle current, TextureHandle phases, int width, int height)
        {
            using var builder = graph.AddComputePass<StorePhaseData>("Ho-GTAO Store Phase", out var data);
            data.shader = tileShader;
            data.kernel = storeKernel;
            data.current = current;
            data.phases = phases;
            data.phase = Time.frameCount % HoGTAOPhaseHistory.Period;
            data.width = width;
            data.height = height;
            builder.UseTexture(current, AccessFlags.Read);
            // The other eleven slices must survive this write.
            builder.UseTexture(phases, AccessFlags.Write);
            builder.SetRenderFunc(static (StorePhaseData d, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetComputeIntParam(d.shader, PhaseId, d.phase);
                cmd.SetComputeTextureParam(d.shader, d.kernel, CurrentId, d.current);
                cmd.SetComputeTextureParam(d.shader, d.kernel, PhasesId, d.phases);
                cmd.DispatchCompute(d.shader, d.kernel, d.width / 8, d.height / 8, 1);
            });
        }
    }
}
