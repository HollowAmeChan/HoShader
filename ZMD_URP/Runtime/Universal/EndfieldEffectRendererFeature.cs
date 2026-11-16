using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Native transparent-after-DoF color stage. Source forward effects
    /// use their own ShaderTagId, so ordinary URP transparency cannot draw them
    /// a second time or blur them before this pass.</summary>
    public sealed class EndfieldEffectRendererFeature : ScriptableRendererFeature
    {
        EffectPass pass;
        public string LastStatus { get; private set; } = "Not rendered.";
        public int LastExecutedFrame { get; private set; } = -1;
        public override void Create() => pass = new EffectPass(this);
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (pass == null) Create();
            var stage = renderingData.cameraData.camera?.GetComponent<EndfieldEffectStage>();
            if (stage != null && stage.isActiveAndEnabled && stage.visualEnabled && !string.IsNullOrWhiteSpace(stage.stageEvidence)) renderer.EnqueuePass(pass);
        }
        sealed class PassData
        {
            public RendererListHandle list;
            public EndfieldEffectStage stage;
            public EndfieldEffectRendererFeature owner;
            public int camera, frame;
        }
        sealed class EffectPass : ScriptableRenderPass
        {
            readonly EndfieldEffectRendererFeature owner;
            static readonly ShaderTagId Tag = new ShaderTagId("EndfieldEffectAfterDOF");
            public EffectPass(EndfieldEffectRendererFeature owner)
            {
                this.owner = owner;
                requiresIntermediateTexture = true;
                // Native camera DoF executes at BeforeRenderingPostProcessing;
                // native display/LUT executes at AfterRenderingPostProcessing.
                renderPassEvent = (RenderPassEvent)((int)RenderPassEvent.BeforeRenderingPostProcessing + 1);
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var camera = frameData.Get<UniversalCameraData>();
                var resources = frameData.Get<UniversalResourceData>();
                var rendering = frameData.Get<UniversalRenderingData>();
                var stage = camera.camera?.GetComponent<EndfieldEffectStage>();
                if (stage == null || !stage.isActiveAndEnabled || !stage.visualEnabled || string.IsNullOrWhiteSpace(stage.stageEvidence)) return;
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || camera.cameraType != CameraType.Game
                    || camera.renderType != CameraRenderType.Base || camera.xr != null && camera.xr.enabled
                    || camera.cameraTargetDescriptor.msaaSamples != 1 || resources.isActiveTargetBackBuffer
                    || !resources.activeColorTexture.IsValid() || !resources.activeDepthTexture.IsValid())
                { stage.LastStatus = owner.LastStatus = "Effect color requires D3D11, non-XR non-MSAA base Game camera and live HDR/depth attachments."; return; }
                var descriptor = new RendererListDesc(Tag, rendering.cullResults, camera.camera)
                {
                    renderQueueRange = RenderQueueRange.transparent,
                    sortingCriteria = SortingCriteria.CommonTransparent,
                    layerMask = stage.layerMask,
                    rendererConfiguration = PerObjectData.None,
                    excludeObjectMotionVectors = false
                };
                var list = graph.CreateRendererList(descriptor);
                using (var builder = graph.AddRasterRenderPass<PassData>("Endfield original effect color after depth of field", out var data))
                {
                    data.list = list; data.stage = stage; data.owner = owner;
                    data.frame = Time.frameCount; data.camera = camera.camera.GetInstanceID();
                    builder.UseRendererList(list);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((PassData d, RasterGraphContext context) =>
                    {
                        context.cmd.DrawRendererList(d.list);
                        d.stage.LastExecutedFrame = d.owner.LastExecutedFrame = d.frame;
                        d.stage.LastExecutedCameraInstanceId = d.camera;
                        d.stage.LastStatus = d.owner.LastStatus = "Source-qualified effect color drawn after native DoF and before display. Responsive/MV MRT and frame parity remain separate contracts.";
                    });
                }
            }
        }
    }
}
