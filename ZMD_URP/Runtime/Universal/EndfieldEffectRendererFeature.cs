using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Source-qualified effect color before and after native DoF.
    /// Custom shader tags and mutually exclusive material-stage gates keep
    /// ordinary URP transparency and the other effect stage from double drawing.</summary>
    public sealed class EndfieldEffectRendererFeature : ScriptableRendererFeature
    {
        EffectPass beforePass, afterPass;
        public string LastStatus { get; private set; } = "Not rendered.";
        public int LastExecutedFrame { get; private set; } = -1;
        public int LastExecutedCameraInstanceId { get; private set; }
        public int ExecutedRenderCount { get; private set; }
        public int BeforeDoFLastExecutedFrame { get; private set; } = -1;
        public int BeforeDoFLastExecutedCameraInstanceId { get; private set; }
        public int BeforeDoFExecutedRenderCount { get; private set; }
        public string BeforeDoFLastStatus { get; private set; } = "Not rendered.";
        public int AfterDoFLastExecutedFrame { get; private set; } = -1;
        public int AfterDoFLastExecutedCameraInstanceId { get; private set; }
        public int AfterDoFExecutedRenderCount { get; private set; }
        public string AfterDoFLastStatus { get; private set; } = "Not rendered.";
        public override void Create()
        {
            beforePass = new EffectPass(this, false);
            afterPass = new EffectPass(this, true);
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (beforePass == null || afterPass == null) Create();
            var stage = renderingData.cameraData.camera?.GetComponent<EndfieldEffectStage>();
            if (stage == null) return;
            if (stage.IsStageEnabled(false)) renderer.EnqueuePass(beforePass);
            if (stage.IsStageEnabled(true)) renderer.EnqueuePass(afterPass);
        }
        void SetStageStatus(EndfieldEffectStage stage, bool afterDoF, string status)
        {
            LastStatus = status; stage.SetStageStatus(afterDoF, status);
            if (afterDoF) AfterDoFLastStatus = status;
            else BeforeDoFLastStatus = status;
        }
        void RecordExecution(EndfieldEffectStage stage, bool afterDoF, int frame, int camera)
        {
            LastExecutedFrame = frame; LastExecutedCameraInstanceId = camera; ExecutedRenderCount++;
            stage.RecordExecution(afterDoF, frame, camera);
            if (afterDoF)
            {
                AfterDoFLastExecutedFrame = frame; AfterDoFLastExecutedCameraInstanceId = camera; AfterDoFExecutedRenderCount++;
            }
            else
            {
                BeforeDoFLastExecutedFrame = frame; BeforeDoFLastExecutedCameraInstanceId = camera; BeforeDoFExecutedRenderCount++;
            }
        }
        sealed class PassData
        {
            public RendererListHandle list;
            public EndfieldEffectStage stage;
            public EndfieldEffectRendererFeature owner;
            public int camera, frame;
            public bool afterDoF;
        }
        sealed class EffectPass : ScriptableRenderPass
        {
            readonly EndfieldEffectRendererFeature owner;
            readonly bool afterDoF;
            readonly ShaderTagId tag;
            readonly string label;
            public EffectPass(EndfieldEffectRendererFeature owner, bool afterDoF)
            {
                this.owner = owner; this.afterDoF = afterDoF;
                tag = new ShaderTagId(afterDoF ? "EndfieldEffectAfterDOF" : "EndfieldEffectBeforeDOF");
                label = "Endfield original effect color " + (afterDoF ? "after" : "before") + " depth of field";
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
                // BeforeRenderingPostProcessing-1 is after ordinary transparent
                // rendering, independent of renderer-feature registration order.
                // Native camera DoF executes at BeforeRenderingPostProcessing;
                // native display/LUT executes at AfterRenderingPostProcessing.
                renderPassEvent = (RenderPassEvent)((int)RenderPassEvent.BeforeRenderingPostProcessing + (afterDoF ? 1 : -1));
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var camera = frameData.Get<UniversalCameraData>();
                var resources = frameData.Get<UniversalResourceData>();
                var rendering = frameData.Get<UniversalRenderingData>();
                var stage = camera.camera?.GetComponent<EndfieldEffectStage>();
                if (stage == null || !stage.IsStageEnabled(afterDoF)) return;
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || camera.cameraType != CameraType.Game
                    || camera.renderType != CameraRenderType.Base || camera.xr != null && camera.xr.enabled
                    || camera.cameraTargetDescriptor.msaaSamples != 1 || resources.isActiveTargetBackBuffer
                    || !resources.activeColorTexture.IsValid() || !resources.activeDepthTexture.IsValid() || !resources.cameraDepthTexture.IsValid())
                { owner.SetStageStatus(stage, afterDoF, "Effect color requires D3D11, non-XR non-MSAA base Game camera, live HDR/depth attachments and resolved scene depth."); return; }
                var descriptor = new RendererListDesc(tag, rendering.cullResults, camera.camera)
                {
                    renderQueueRange = RenderQueueRange.transparent,
                    sortingCriteria = SortingCriteria.CommonTransparent,
                    layerMask = stage.layerMask,
                    rendererConfiguration = PerObjectData.None,
                    excludeObjectMotionVectors = false
                };
                var list = graph.CreateRendererList(descriptor);
                using (var builder = graph.AddRasterRenderPass<PassData>(label, out var data))
                {
                    data.list = list; data.stage = stage; data.owner = owner;
                    data.frame = Time.frameCount; data.camera = camera.camera.GetInstanceID(); data.afterDoF = afterDoF;
                    builder.UseRendererList(list);
                    // Soft intersections sample URP's resolved scene depth,
                    // which is distinct from the live depth attachment below.
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    // Both stages blend into the current HDR color. The before
                    // stage becomes native DoF input; the after stage uses its
                    // resolved output. Keep the live depth attachment bound for
                    // source ZTest and permit the material's explicit ZWrite.
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.ReadWrite);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((PassData d, RasterGraphContext context) =>
                    {
                        context.cmd.DrawRendererList(d.list);
                        d.owner.RecordExecution(d.stage, d.afterDoF, d.frame, d.camera);
                        d.owner.SetStageStatus(d.stage, d.afterDoF,
                            d.afterDoF ? "Source-qualified effect color drawn after native DoF and before display. Responsive/MV MRT and frame parity remain separate contracts."
                                : "Source-qualified effect color drawn after ordinary transparency and before native DoF. Responsive/MV MRT and frame parity remain separate contracts.");
                    });
                }
            }
        }
    }
}
