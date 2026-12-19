using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.GTAO
{

    internal sealed class HoGTAOPublishOnlyPass : ScriptableRenderPass
    {
        private sealed class PublishData { }

        internal HoGTAOPublishOnlyPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
            ConfigureInput(ScriptableRenderPassInput.None);
        }

        internal static RenderTextureDescriptor Descriptor(RenderTextureDescriptor camera)
        {
            camera.graphicsFormat = SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Blend)
                ? GraphicsFormat.R8_UNorm : GraphicsFormat.R16G16B16A16_SFloat;
            camera.depthStencilFormat = GraphicsFormat.None;
            camera.depthBufferBits = 0;
            camera.msaaSamples = 1;
            camera.bindMS = false;
            camera.useMipMap = false;
            camera.autoGenerateMips = false;
            camera.enableRandomWrite = false;
            camera.memoryless = RenderTextureMemoryless.None;
            camera.sRGB = false;
            return camera;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var camera = frameData.Get<UniversalCameraData>();
            var descriptor = Descriptor(camera.cameraTargetDescriptor);
            var desc = new TextureDesc(descriptor.width, descriptor.height)
            {
                name = "_HoAOTexture",
                colorFormat = descriptor.graphicsFormat,
                dimension = descriptor.dimension,
                slices = descriptor.volumeDepth,
                msaaSamples = MSAASamples.None,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                clearBuffer = true,
                clearColor = Color.white
            };
            TextureHandle target = graph.CreateTexture(desc);
            frameData.GetOrCreate<HoTransparentShadowDrawData>().RegisterTexture(target);
            using (var builder = graph.AddRasterRenderPass<PublishData>("Ho-GTAO Publish White AO", out _))
            {
                builder.SetRenderAttachment(target, 0, AccessFlags.Write);
                builder.SetGlobalTextureAfterPass(target, HoGTAOShaderConstants.AOTextureId);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PublishData _, RasterGraphContext context) =>
                    context.cmd.SetGlobalFloat(HoGTAOShaderConstants.AOAvailableId, 1f));
            }
            var output = frameData.GetOrCreate<HoGTAORenderGraphResources>();
            output.aoTexture = target;
            output.canAppend = true;
            output.cameraId = camera.camera.GetInstanceID();
            output.size = new Vector2Int(descriptor.width, descriptor.height);
        }

    }
}
