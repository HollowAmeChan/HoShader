using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.VolumeLight
{
    // Each texture belongs to one camera and light. Only the compute program
    // is shared across calls. No shadow data survives the render graph.
    internal sealed class HoVolumeLightShadowBounds
    {
        internal static readonly int ShadowBoundsId = Shader.PropertyToID("_HoShadowBounds");
        private static readonly int ShadowDepthId = Shader.PropertyToID("_HoShadowDepth");
        private ComputeShader boundsShader;
        private int boundsKernel, localKernel;

        private sealed class BoundsData
        {
            internal ComputeShader shader;
            internal int kernel, groupsX, groupsY;
            internal TextureHandle source, bounds;
        }

        internal TextureHandle Record(RenderGraph graph, TextureHandle source, out Vector2 size, bool local = false)
        {
            size = default;
            var desc = graph.GetTextureDesc(source);
            if (desc.dimension != TextureDimension.Tex2D || desc.msaaSamples != MSAASamples.None
                || desc.useDynamicScale || desc.useDynamicScaleExplicit || desc.width < 8 || desc.height < 8
                || !SystemInfo.supportsComputeShaders)
                return TextureHandle.nullHandle;
            // Min and max select existing texels. D16 values fit exactly in two UNorm16 channels.
            var boundsFormat = GraphicsFormat.R32G32_SFloat;
            if (desc.format == GraphicsFormat.D16_UNorm &&
                SystemInfo.IsFormatSupported(GraphicsFormat.R16G16_UNorm, GraphicsFormatUsage.LoadStore))
                boundsFormat = GraphicsFormat.R16G16_UNorm;
            else if (!SystemInfo.IsFormatSupported(boundsFormat, GraphicsFormatUsage.LoadStore))
                return TextureHandle.nullHandle;
            if (boundsShader == null)
            {
                boundsShader = Resources.Load<ComputeShader>("HoVolumeLightShadowBounds");
                if (boundsShader == null) return TextureHandle.nullHandle;
                boundsKernel = boundsShader.FindKernel("BuildShadowBounds");
                localKernel = boundsShader.FindKernel("BuildLocalShadowBounds");
            }

            size = new Vector2(desc.width, desc.height);
            const int tileSize = 4;
            int columns = (desc.width + tileSize - 1) / tileSize;
            int rows = (desc.height + tileSize - 1) / tileSize;
            var bounds = graph.CreateTexture(new TextureDesc(columns, rows)
            {
                name = "Ho-VolumeLight Shadow Bounds",
                format = boundsFormat,
                enableRandomWrite = true
            });
            using var builder = graph.AddComputePass<BoundsData>("Ho-VolumeLight Shadow Bounds", out var data);
            data.shader = boundsShader;
            data.kernel = local ? localKernel : boundsKernel;
            data.source = source;
            data.bounds = bounds;
            data.groupsX = (columns + 7) / 8;
            data.groupsY = (rows + 7) / 8;
            builder.UseTexture(source, AccessFlags.Read);
            builder.UseTexture(bounds, AccessFlags.WriteAll);
            builder.SetRenderFunc(static (BoundsData d, ComputeGraphContext context) =>
            {
                context.cmd.SetComputeTextureParam(d.shader, d.kernel, ShadowDepthId, d.source);
                context.cmd.SetComputeTextureParam(d.shader, d.kernel, ShadowBoundsId, d.bounds);
                context.cmd.DispatchCompute(d.shader, d.kernel, d.groupsX, d.groupsY, 1);
            });
            return bounds;
        }
    }
}
