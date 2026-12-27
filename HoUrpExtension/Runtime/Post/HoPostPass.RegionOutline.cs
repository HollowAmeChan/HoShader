using HoUrpExtension.AttributeComposite;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class HoPostPass
    {
        static readonly int ContourRowsId = Shader.PropertyToID("_HoPostContourRows");

        static bool CanDrawOutline(in HoPostRuntimeLayer layer, HoAttributeCompositeRenderGraphResources inputs)
        {
            var s = layer.settings;
            if (!(s.parameters0.x > 0 && s.color.a > 0 || s.parameters0.z > 0 && s.parameters1.w > 0))
                return false;
            return s.MaskEnabled && inputs != null && inputs.DescribeMissingInput(layer.maskQuery) == null;
        }

        static TextureHandle OutlineTarget(RenderGraph graph, TextureHandle output, GraphicsFormat format, string name)
        {
            var desc = graph.GetTextureDesc(output);
            desc.name = name;
            desc.format = format;
            desc.filterMode = FilterMode.Point;
            return graph.CreateTexture(desc);
        }

        sealed class OutlineData
        {
            internal Material material;
            internal TextureHandle source, rows;
        }

        // The normal scene pass has resolved the selected query exactly once. Both
        // strokes share one row search and one vertical search. No camera history.
        static void RecordRegionOutline(RenderGraph graph, Material material, TextureHandle source,
            TextureHandle mask, TextureHandle output)
        {
            var rows = OutlineTarget(graph, output, GraphicsFormat.R16_SFloat, "_HoPostContourRows");
            using (var builder = graph.AddRasterRenderPass<OutlineData>("Ho Post Contour Rows", out var pass, filterSampler))
            {
                pass.source = mask;
                pass.material = material;
                builder.UseTexture(mask, AccessFlags.Read);
                builder.SetRenderAttachment(rows, 0, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (OutlineData data, RasterGraphContext context) =>
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, 1));
            }
            using (var builder = graph.AddRasterRenderPass<OutlineData>("Ho Post Contour Composite", out var pass, filterSampler))
            {
                pass.source = source;
                pass.rows = rows;
                pass.material = material;
                builder.UseTexture(source, AccessFlags.Read);
                builder.UseTexture(rows, AccessFlags.Read);
                builder.SetRenderAttachment(output, 0, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (OutlineData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(ContourRowsId, data.rows);
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, 2);
                });
            }
        }
    }
}
