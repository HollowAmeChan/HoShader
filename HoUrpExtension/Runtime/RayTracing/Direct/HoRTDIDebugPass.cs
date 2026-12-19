using HoUrpExtension.Debugging;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
namespace HoUrpExtension.RTDI
{
    public static class HoRTDIDebugViewInfo
    {

        public static readonly HoDebugViewInfo[] Views = HoDebugGrid.EnumViews<HoRTDIDebugMode>();
    }
    internal sealed class HoRTDIDebugPass : HoDebugRenderPass
    {
        private static readonly int ModeId = Shader.PropertyToID("_HoRTDIDebugMode");
        private HoRTDIDebugMode mode; private Material material;
        internal void Setup(HoRTDIDebugMode mode, Material material)
        {
            this.mode = mode;
            this.material = material;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
        }
        private sealed class Data
        {
            internal Material material; internal int mode; internal Vector2Int size; internal TextureHandle diffuse, specular, rawDiffuse, rawSpecular;
        }
        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var input = frame.GetOrCreate<HoRTDIRenderGraphResources>();
            if (!input.diffuse.IsValid() || !input.specular.IsValid())
                return;
            var output = CreateDebugTarget(graph, frame);
            using (var builder = graph.AddRasterRenderPass<Data>("Ho-RTDI debug", out var d))
            {
                d.material = material;
                d.mode = (int)mode;
                d.size = DebugSize(graph, output);
                d.diffuse = input.diffuse;
                d.specular = input.specular;
                d.rawDiffuse = input.rawDiffuse;
                d.rawSpecular = input.rawSpecular;
                builder.UseTexture(d.diffuse);
                builder.UseTexture(d.specular);
                builder.SetRenderAttachment(output, 0, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.UseTexture(d.rawDiffuse);
                builder.UseTexture(d.rawSpecular);
                builder.SetRenderFunc(static (Data data, RasterGraphContext ctx) =>
                {
                    ctx.cmd.SetGlobalTexture("_HoRTDIDiffuseTexture", data.diffuse);
                    ctx.cmd.SetGlobalTexture("_HoRTDISpecularTexture", data.specular);
                    ctx.cmd.SetGlobalTexture("_HoRTDIRawDiffuseTexture", data.rawDiffuse);
                    ctx.cmd.SetGlobalTexture("_HoRTDIRawSpecularTexture", data.rawSpecular);
                    HoDebugGrid.Draw(ctx.cmd, data.material, data.mode, ModeId, HoRTDIDebugViewInfo.Views, data.size);
                });
            }
        }
    }
}
