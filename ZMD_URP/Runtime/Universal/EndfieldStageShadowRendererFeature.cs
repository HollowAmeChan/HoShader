using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Live directional character silhouette, consumed only by MenuFloor.
    /// Does not publish URP main shadows or the native character raw-RG contract.</summary>
    public sealed class EndfieldStageShadowRendererFeature : ScriptableRendererFeature
    {
        static readonly int TextureId = Shader.PropertyToID("_EndfieldStageShadowTexture");
        static readonly int MatrixId = Shader.PropertyToID("_EndfieldStageWorldToShadow");
        static readonly int ParametersId = Shader.PropertyToID("_EndfieldStageShadowParams");
        static readonly int TexelSizeId = Shader.PropertyToID("_EndfieldStageShadowTexelSize");
        static readonly int LightDirectionId = Shader.PropertyToID("_LightDirection");
        static readonly int BiasId = Shader.PropertyToID("_ShadowBias");
        ResetPass begin, end;
        ShadowPass shadow;
        public int LastExecutedCameraInstanceId { get; private set; }
        public int LastExecutedFrame { get; private set; } = -1;
        public int LastExecutedDrawCount { get; private set; }
        public string LastStatus { get; private set; } = "Not rendered.";

        sealed class ResetPass : ScriptableRenderPass
        {
            readonly string label;
            sealed class Data { }
            public ResetPass(RenderPassEvent when, string label) { renderPassEvent = when; this.label = label; }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                using (var builder = renderGraph.AddRasterRenderPass<Data>(label, out _))
                {
                    builder.AllowGlobalStateModification(true); builder.AllowPassCulling(false);
                    builder.SetRenderFunc((Data data, RasterGraphContext context) => context.cmd.SetGlobalVector(ParametersId, Vector4.zero));
                }
            }
        }
        sealed class ShadowPass : ScriptableRenderPass
        {
            readonly EndfieldStageShadowRendererFeature owner;
            sealed class Data
            {
                public EndfieldStageShadowRendererFeature owner;
                public EndfieldStageShadow.Frame shadow;
                public Matrix4x4 cameraView, cameraProjection;
                public Rect cameraViewport;
                public int cameraId, frame;
            }
            public ShadowPass(EndfieldStageShadowRendererFeature owner)
            { this.owner = owner; renderPassEvent = RenderPassEvent.BeforeRenderingOpaques; }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var cameraData = frameData.Get<UniversalCameraData>();
                Camera camera = cameraData.camera;
                if (camera == null || cameraData.renderType != CameraRenderType.Base || camera.cameraType != CameraType.Game
                    || cameraData.xr != null && cameraData.xr.enabled || camera.rect != new Rect(0, 0, 1, 1))
                { owner.LastStatus = "Dedicated floor shadows require a full-viewport, non-XR Game base camera."; return; }
                var source = camera.GetComponent<EndfieldStageShadow>();
                if (source == null) { owner.LastStatus = "Current camera has no StageShadow source; stage shadow validity is cleared."; return; }
                if (!source.TryBuildFrame(camera, out var shadowFrame, out string reason))
                { owner.LastStatus = reason; source.Reject(reason); return; }
                var desc = new TextureDesc(shadowFrame.resolution, shadowFrame.resolution)
                {
                    name = "Endfield floor-only directional cast atlas",
                    format = GraphicsFormat.D32_SFloat,
                    isShadowMap = true,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    msaaSamples = MSAASamples.None,
                    useMipMap = false,
                    clearBuffer = true,
                    clearColor = Color.clear
                };
                TextureHandle atlas = renderGraph.CreateTexture(desc);
                using (var builder = renderGraph.AddRasterRenderPass<Data>("Endfield live floor-only cast shadow", out var pass))
                {
                    pass.owner = owner; pass.shadow = shadowFrame; pass.cameraId = camera.GetInstanceID(); pass.frame = Time.frameCount;
                    pass.cameraView = cameraData.GetViewMatrix(); pass.cameraProjection = cameraData.GetProjectionMatrix();
                    pass.cameraViewport = new Rect(0, 0, cameraData.cameraTargetDescriptor.width, cameraData.cameraTargetDescriptor.height);
                    builder.SetRenderAttachmentDepth(atlas, AccessFlags.Write);
                    builder.SetGlobalTextureAfterPass(atlas, TextureId);
                    builder.AllowGlobalStateModification(true); builder.AllowPassCulling(false);
                    builder.SetRenderFunc((Data data, RasterGraphContext context) =>
                    {
                        var cmd = context.cmd; var frame = data.shadow;
                        // ShadowCaster alone uses these conventional temporary globals.
                        // No main-shadow texture, raw role mask, palette or receiver state is changed.
                        cmd.DisableShaderKeyword("_CASTING_PUNCTUAL_LIGHT_SHADOW");
                        cmd.SetGlobalVector(LightDirectionId, new Vector4(frame.direction.x, frame.direction.y, frame.direction.z, 0));
                        cmd.SetGlobalVector(BiasId, frame.casterBias);
                        cmd.SetGlobalDepthBias(0, 0);
                        cmd.SetViewport(new Rect(0, 0, frame.resolution, frame.resolution));
                        cmd.SetViewProjectionMatrices(frame.view, frame.projection);
                        foreach (var draw in frame.draws)
                            if (draw.renderer != null && draw.material != null)
                                cmd.DrawRenderer(draw.renderer, draw.material, draw.submesh, draw.pass);
                        cmd.SetGlobalDepthBias(0, 0);
                        cmd.SetGlobalVector(BiasId, Vector4.zero);
                        cmd.SetGlobalVector(LightDirectionId, Vector4.zero);
                        cmd.SetViewProjectionMatrices(data.cameraView, data.cameraProjection);
                        cmd.SetViewport(data.cameraViewport);
                        cmd.SetGlobalMatrix(MatrixId, frame.worldToShadow);
                        cmd.SetGlobalVector(TexelSizeId, frame.texelSize);
                        cmd.SetGlobalVector(ParametersId, frame.parameters);
                        data.owner.LastExecutedCameraInstanceId = data.cameraId; data.owner.LastExecutedFrame = data.frame;
                        data.owner.LastExecutedDrawCount = frame.draws.Length;
                        data.owner.LastStatus = "Current-camera floor-only atlas pass executed; original native atlas equivalence is not claimed.";
                        frame.source.MarkExecuted(data.cameraId, data.frame, frame);
                    });
                }
            }
        }
        public override void Create()
        {
            begin = new ResetPass(RenderPassEvent.BeforeRendering, "Endfield clear floor shadow validity");
            shadow = new ShadowPass(this);
            end = new ResetPass(RenderPassEvent.AfterRendering, "Endfield release floor shadow validity");
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            renderer.EnqueuePass(begin); renderer.EnqueuePass(shadow); renderer.EnqueuePass(end);
        }
    }
}
