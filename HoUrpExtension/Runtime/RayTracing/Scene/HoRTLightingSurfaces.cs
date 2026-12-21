using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.RT
{
    // DI and GI may be mounted in either order. The first producer records
    // one canonical material texture for this camera graph. Depth stays full precision.
    internal sealed class HoRTLightingSurfaces : ContextItem
    {
        internal static readonly int TextureId = Shader.PropertyToID("_HoRTLightingSurfaces");
        private static readonly int OutputId = Shader.PropertyToID("_HoRTLightingSurfaceOutput");
        private static readonly int SizeId = Shader.PropertyToID("_HoRTLightingSurfaceSize");
        private TextureHandle texture;
        private int width, height;

        private sealed class Data
        {
            internal HoRTPrimarySurfaceInputs primary;
            internal ComputeShader shader;
            internal TextureHandle output;
            internal int width, height;
        }

        internal static TextureHandle Prepare(RenderGraph graph, ContextContainer frame, ComputeShader shader, int width, int height)
        {
            var shared = frame.GetOrCreate<HoRTLightingSurfaces>();
            if (shared.texture.IsValid() && shared.width == width && shared.height == height)
                return shared.texture;

            shared.width = width;
            shared.height = height;
            shared.texture = graph.CreateTexture(new TextureDesc(width, height)
            {
                name = "Ho RT Lighting Surfaces",
                format = GraphicsFormat.R32G32B32A32_UInt,
                enableRandomWrite = true
            });
            using var builder = graph.AddComputePass<Data>("Ho RT Prepare Lighting Surfaces", out var data);
            data.primary = HoRTPrimarySurfaceInputs.Read(graph, frame, builder);
            data.shader = shader;
            data.output = shared.texture;
            data.width = width;
            data.height = height;
            builder.UseTexture(data.output, AccessFlags.WriteAll);
            builder.SetRenderFunc(static (Data d, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                int kernel = d.shader.FindKernel("PrepareLightingSurfaces");
                d.primary.Bind(cmd, d.shader, kernel);
                cmd.SetComputeVectorParam(d.shader, SizeId, new Vector4(d.width, d.height, 0, 0));
                cmd.SetComputeTextureParam(d.shader, kernel, OutputId, d.output);
                cmd.DispatchCompute(d.shader, kernel, (d.width + 7) / 8, (d.height + 7) / 8, 1);
            });
            return shared.texture;
        }

        public override void Reset()
        {
            texture = TextureHandle.nullHandle;
            width = height = 0;
        }
    }
}
