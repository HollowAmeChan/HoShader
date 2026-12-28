using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.CameraOutput
{
    public sealed partial class HoCameraOptics
    {
        internal sealed class CurrentPass : ScriptableRenderPass
        {
            sealed class Frame : ContextItem
            {
                public TextureHandle opaqueAndAir;
                public Vector4 jitter;
                public override void Reset() { opaqueAndAir = TextureHandle.nullHandle; jitter = Vector4.zero; }
            }

            sealed class Data
            {
                public TextureHandle input;
                public RendererListHandle list;
                public Vector4 jitter;
                public HoCameraOptics owner;
            }

            static readonly ShaderTagId Tag = new("HoCurrentFrame");
            static readonly int Current = Shader.PropertyToID("_HoCurrentFrame");
            static readonly int Offset = Shader.PropertyToID("_HoCurrentJitterUV");
            readonly bool resolve;
            readonly HoCameraOptics optics;

            internal CurrentPass(HoCameraOptics source, bool after)
            {
                optics = source;
                resolve = after;
                renderPassEvent = after ? RenderPassEvent.AfterRenderingPostProcessing : RenderPassEvent.BeforeRenderingPostProcessing + 2;
                profilingSampler = new ProfilingSampler("Ho Post / Current surfaces");
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var camera = frame.Get<UniversalCameraData>();
                var res = frame.Get<UniversalResourceData>();
                if (camera.camera != optics.camera || camera.antialiasing != AntialiasingMode.TemporalAntiAliasing || !camera.postProcessEnabled ||
                    camera.xrRendering || camera.cameraTargetDescriptor.msaaSamples != 1 || camera.camera.orthographic ||
                    res.isActiveTargetBackBuffer || !res.activeColorTexture.IsValid())
                    return;

                if (!resolve)
                {
                    var f = frame.Create<Frame>();
                    // Both projections target the programme RenderTexture. Convert
                    // using the RG matrices, not URP's compatibility-mode camera API.
                    var stable = GL.GetGPUProjectionMatrix(camera.camera.projectionMatrix, true);
                    var displaced = GL.GetGPUProjectionMatrix(camera.GetProjectionMatrix(), true);
                    var j = new Vector2(stable.m02 - displaced.m02, stable.m12 - displaced.m12);
                    if (SystemInfo.graphicsUVStartsAtTop)
                        j.y = -j.y;
                    optics.Jitter = j * .5f;
                    if (j.sqrMagnitude == 0)
                        return;
                    f.jitter = new Vector4(.5f * j.x, .5f * j.y, 0, 0);
                    f.opaqueAndAir = res.activeColorTexture;
                    return;
                }
                if (!frame.Contains<Frame>())
                    return;
                var state = frame.Get<Frame>();
                if (!state.opaqueAndAir.IsValid() || state.opaqueAndAir.Equals(res.activeColorTexture) ||
                   !res.activeDepthTexture.IsValid())
                    return;
                var desc = graph.GetTextureDesc(state.opaqueAndAir);
                var color = graph.GetTextureDesc(res.activeColorTexture);
                var depth = graph.GetTextureDesc(res.activeDepthTexture);
                if (desc.width != color.width || desc.height != color.height || color.width != depth.width ||
                   color.height != depth.height || desc.msaaSamples != MSAASamples.None || color.msaaSamples != MSAASamples.None ||
                   depth.msaaSamples != MSAASamples.None || desc.useDynamicScale || color.useDynamicScale)
                    return;

                using var b = graph.AddRasterRenderPass<Data>("Ho Post / Current surfaces", out var d, profilingSampler);
                d.list = graph.CreateRendererList(new RendererListDesc(Tag, frame.Get<UniversalRenderingData>().cullResults, camera.camera)
                {
                    renderQueueRange = RenderQueueRange.opaque,
                    sortingCriteria = SortingCriteria.OptimizeStateChanges,
                    rendererConfiguration = PerObjectData.None,
                    layerMask = camera.camera.cullingMask
                });
                d.input = state.opaqueAndAir;
                d.jitter = state.jitter;
                d.owner = optics;
                b.UseRendererList(d.list);
                b.UseTexture(d.input, AccessFlags.Read);
                b.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite);
                b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Read);
                b.AllowGlobalStateModification(true);
                b.SetRenderFunc(static (Data data, RasterGraphContext ctx) =>
                {
                    ctx.cmd.SetGlobalTexture(Current, data.input);
                    ctx.cmd.SetGlobalVector(Offset, data.jitter);
                    ctx.cmd.DrawRendererList(data.list);
                    ctx.cmd.SetGlobalVector(Offset, Vector4.zero);
                    data.owner.Resolves++;
                });
            }
        }

    }
}
