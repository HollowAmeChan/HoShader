using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.CharacterSpecialization
{
    internal sealed partial class HoCharacterSpecializationPass
    {
        private static readonly int BlurInputId = Shader.PropertyToID("_HoBlurInput");
        private static readonly int BlurDepthId = Shader.PropertyToID("_HoBlurDepth");
        private static readonly int OccupiedId = Shader.PropertyToID("_HoBlurOccupied");
        private static readonly int SearchRangeId = Shader.PropertyToID("_HoBlurSearchRange");
        private static readonly int MaskId = Shader.PropertyToID("_HoBlurMask");
        private static readonly int BlurTilesId = Shader.PropertyToID("_HoCharacterBlurTiles");
        private ComputeShader tileShader;
        private int faceTileKernel, outlineTileKernel, clearanceKernel;

        private sealed class BlurTileData
        {
            internal ComputeShader shader;
            internal int kernel, columns, rows, searchRange;
            internal TextureHandle source, depth, tiles;
        }

        private const int BlockSize = 64;
        private const int TilesPerBlock = 4;

        internal static int BlurSearchRange(float reach) => Mathf.Clamp(Mathf.CeilToInt(reach / BlockSize), 1, 8);

        private TextureHandle RecordBlurTiles(RenderGraph graph, TextureHandle source, float reach, TextureHandle depth = default)
        {
            var desc = graph.GetTextureDesc(source);
            if (desc.dimension != TextureDimension.Tex2D || desc.useDynamicScale || desc.useDynamicScaleExplicit
                || desc.msaaSamples != MSAASamples.None || desc.width < 128 || desc.height < 128
                || !SystemInfo.supportsComputeShaders
                || !SystemInfo.IsFormatSupported(GraphicsFormat.R32_SFloat, GraphicsFormatUsage.LoadStore))
                return TextureHandle.nullHandle;
            if (tileShader == null)
            {
                tileShader = Resources.Load<ComputeShader>("HoUrpExtension/HoCharacterBlurTiles");
                if (tileShader == null) return TextureHandle.nullHandle;
                faceTileKernel = tileShader.FindKernel("FaceHair");
                outlineTileKernel = tileShader.FindKernel("Outline");
                clearanceKernel = tileShader.FindKernel("Clearance");
            }

            int columns = (desc.width + BlockSize - 1) / BlockSize;
            int rows = (desc.height + BlockSize - 1) / BlockSize;
            var grid = new TextureDesc(columns, rows)
            {
                name = "Ho Character Blur Tiles",
                format = GraphicsFormat.R32_SFloat,
                enableRandomWrite = true
            };
            var mask = graph.CreateTexture(grid);
            grid.name = "Ho Character Blur Clearance";
            // The classifier reads 64px blocks once. Its bounds serve sixteen
            // 16px output tiles, shared by all blur iterations.
            grid.width *= TilesPerBlock;
            grid.height *= TilesPerBlock;
            var tiles = graph.CreateTexture(grid);
            using (var builder = graph.AddComputePass<BlurTileData>("Ho-CharacterSpecialization Classify Blur", out var data))
            {
                data.shader = tileShader;
                data.kernel = depth.IsValid() ? faceTileKernel : outlineTileKernel;
                data.source = source;
                data.depth = depth;
                data.tiles = mask;
                data.columns = columns;
                data.rows = rows;
                builder.UseTexture(source, AccessFlags.Read);
                if (depth.IsValid()) builder.UseTexture(depth, AccessFlags.Read);
                builder.UseTexture(mask, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (BlurTileData d, ComputeGraphContext context) =>
                {
                    var cmd = context.cmd;
                    cmd.SetComputeTextureParam(d.shader, d.kernel, BlurInputId, d.source);
                    if (d.depth.IsValid()) cmd.SetComputeTextureParam(d.shader, d.kernel, BlurDepthId, d.depth);
                    cmd.SetComputeTextureParam(d.shader, d.kernel, OccupiedId, d.tiles);
                    cmd.DispatchCompute(d.shader, d.kernel, d.columns, d.rows, 1);
                });
            }
            using (var builder = graph.AddComputePass<BlurTileData>("Ho-CharacterSpecialization Blur Clearance", out var data))
            {
                data.shader = tileShader;
                data.kernel = clearanceKernel;
                data.source = mask;
                data.tiles = tiles;
                data.columns = (grid.width + 7) / 8;
                data.rows = (grid.height + 7) / 8;
                data.searchRange = BlurSearchRange(reach);
                builder.UseTexture(mask, AccessFlags.Read);
                builder.UseTexture(tiles, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (BlurTileData d, ComputeGraphContext context) =>
                {
                    var cmd = context.cmd;
                    cmd.SetComputeIntParam(d.shader, SearchRangeId, d.searchRange);
                    cmd.SetComputeTextureParam(d.shader, d.kernel, MaskId, d.source);
                    cmd.SetComputeTextureParam(d.shader, d.kernel, BlurTilesId, d.tiles);
                    cmd.DispatchCompute(d.shader, d.kernel, d.columns, d.rows, 1);
                });
            }
            return tiles;
        }
    }
}
