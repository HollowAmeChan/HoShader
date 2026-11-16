using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Viewer ordering adapter: VFXBase, a private HDR snapshot, then
    /// source-qualified refraction. Original VFXBase/Distortion ordering and
    /// snapshot contents have not yet been established from a source capture.</summary>
    internal static class EndfieldRefractRenderGraph
    {
        internal static readonly int SceneColorId = Shader.PropertyToID("_EndfieldRefractSceneColor");
        internal static readonly int SceneColorValidId = Shader.PropertyToID("_EndfieldRefractSceneColorValid");
        internal static readonly int SnapshotStageId = Shader.PropertyToID("_EndfieldRefractSnapshotStage");
        static readonly ShaderTagId BeforeTag = new ShaderTagId("EndfieldRefractBeforeDOF");
        static readonly ShaderTagId AfterTag = new ShaderTagId("EndfieldRefractAfterDOF");

        // Only feature creation uses the immediate API. During rendering every
        // assignment, including cleanup, is ordered inside one raster command
        // stream. Do not reset globals in AddRenderPasses while another camera's
        // deferred graph may still be pending execution.
        internal static void ResetGlobalState()
        {
            Shader.SetGlobalFloat(SceneColorValidId, 0);
            Shader.SetGlobalFloat(SnapshotStageId, -1);
            Shader.SetGlobalTexture(SceneColorId, Texture2D.blackTexture);
        }

        sealed class PassData
        {
            public TextureHandle snapshot, black;
            public RendererListHandle list;
            public EndfieldEffectStage stage;
            public EndfieldEffectRendererFeature owner;
            public int frame, camera, width, height;
            public GraphicsFormat format;
            public bool afterDoF;
        }

        internal static void Record(RenderGraph graph, ContextContainer frameData,
            EndfieldEffectRendererFeature owner, bool afterDoF)
        {
            var camera = frameData.Get<UniversalCameraData>();
            var stage = camera.camera?.GetComponent<EndfieldEffectStage>();
            if (stage == null) return;
            if (!stage.IsRefractionStageEnabled(afterDoF))
            {
                owner.SetRefractionStageStatus(stage, afterDoF, "Refraction disabled.");
                return;
            }

            var resources = frameData.Get<UniversalResourceData>();
            var rendering = frameData.Get<UniversalRenderingData>();
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11
                || camera.cameraType != CameraType.Game || camera.renderType != CameraRenderType.Base
                || camera.xr != null && camera.xr.enabled || camera.cameraTargetDescriptor.msaaSamples != 1
                || resources.isActiveTargetBackBuffer || !resources.activeColorTexture.IsValid()
                || !resources.activeDepthTexture.IsValid())
            {
                owner.SetRefractionStageStatus(stage, afterDoF,
                    "Refraction requires D3D11, non-XR non-MSAA base Game camera and live intermediate HDR/depth attachments.");
                return;
            }
            if (!camera.isDefaultViewport || camera.camera.rect != new Rect(0, 0, 1, 1)
                || camera.camera.allowDynamicResolution || camera.cameraTargetDescriptor.useDynamicScale
                || !Mathf.Approximately(camera.renderScale, 1f))
            {
                owner.SetRefractionStageStatus(stage, afterDoF,
                    "Refraction currently requires a full viewport, renderScale=1 and no dynamic resolution; screen/storage UV remapping is not qualified.");
                return;
            }

            var color = resources.activeColorTexture;
            var depth = resources.activeDepthTexture;
            var colorInfo = graph.GetRenderTargetInfo(color);
            var depthInfo = graph.GetRenderTargetInfo(depth);
            var descriptor = graph.GetTextureDesc(color);
            if (colorInfo.width != camera.cameraTargetDescriptor.width
                || colorInfo.height != camera.cameraTargetDescriptor.height
                || depthInfo.width != colorInfo.width || depthInfo.height != colorInfo.height
                || colorInfo.width <= 0 || colorInfo.height <= 0
                || colorInfo.volumeDepth != 1 || depthInfo.volumeDepth != 1
                || colorInfo.msaaSamples != 1 || depthInfo.msaaSamples != 1
                || descriptor.dimension != TextureDimension.Tex2D || descriptor.useDynamicScale
                || descriptor.useDynamicScaleExplicit || descriptor.useMipMap
                || colorInfo.format != GraphicsFormat.R16G16B16A16_SFloat
                    && colorInfo.format != GraphicsFormat.R32G32B32A32_SFloat)
            {
                owner.SetRefractionStageStatus(stage, afterDoF,
                    "Refraction requires matching full-size single-slice non-MSAA HDR/depth, a 2D non-mipped non-dynamic float HDR color target, and exact raster/storage dimensions.");
                return;
            }

            descriptor.name = "Endfield refraction HDR snapshot " + (afterDoF ? "after DoF" : "before DoF");
            descriptor.clearBuffer = false;
            descriptor.filterMode = FilterMode.Bilinear;
            descriptor.wrapMode = TextureWrapMode.Clamp;
            descriptor.enableRandomWrite = false;
            descriptor.memoryless = RenderTextureMemoryless.None;
            descriptor.autoGenerateMips = false;
            var snapshot = graph.CreateTexture(descriptor);
            if (!graph.CanAddCopyPass(color, snapshot))
            {
                owner.SetRefractionStageStatus(stage, afterDoF,
                    "Refraction requires RenderGraph's supported 1:1 HDR copy path; native RenderGraph copy is unavailable. No filtered or flipped fallback was substituted.");
                return;
            }

            // The preceding VFXBase pass writes 'color'. This read creates the
            // dependency VFXBase -> snapshot. Snapshot and active color are
            // distinct graph allocations; no render target feedback is used.
            graph.AddCopyPass(color, snapshot,
                afterDoF ? "Endfield refraction copy HDR after DoF" : "Endfield refraction copy HDR before DoF");

            var list = graph.CreateRendererList(new RendererListDesc(afterDoF ? AfterTag : BeforeTag,
                rendering.cullResults, camera.camera)
            {
                renderQueueRange = RenderQueueRange.transparent,
                sortingCriteria = SortingCriteria.CommonTransparent,
                layerMask = stage.layerMask,
                rendererConfiguration = PerObjectData.None,
                excludeObjectMotionVectors = false
            });
            using (var builder = graph.AddRasterRenderPass<PassData>(
                afterDoF ? "Endfield refraction draw after DoF (Viewer order adapter)"
                    : "Endfield refraction draw before DoF (Viewer order adapter)", out var data))
            {
                data.snapshot = snapshot;
                data.black = graph.defaultResources.blackTexture;
                data.list = list;
                data.stage = stage;
                data.owner = owner;
                data.frame = Time.frameCount;
                data.camera = camera.camera.GetInstanceID();
                data.afterDoF = afterDoF;
                data.width = colorInfo.width;
                data.height = colorInfo.height;
                data.format = colorInfo.format;
                builder.UseTexture(data.snapshot, AccessFlags.Read);
                builder.UseTexture(data.black, AccessFlags.Read);
                builder.UseRendererList(list);
                // Blend reads/writes active HDR. All three qualified source
                // materials have ZWrite=0; depth is fixed-function ZTest only.
                // The two qualified PS programs do not sample resolved depth.
                builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((PassData d, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalFloat(SceneColorValidId, 0);
                    context.cmd.SetGlobalFloat(SnapshotStageId, d.afterDoF ? 1 : 0);
                    context.cmd.SetGlobalTexture(SceneColorId, d.snapshot);
                    context.cmd.SetGlobalFloat(SceneColorValidId, 1);
                    try
                    {
                        context.cmd.DrawRendererList(d.list);
                    }
                    finally
                    {
                        // No later renderer or camera may reuse this snapshot.
                        // A safe graph-default texture replaces the frame-local
                        // binding as well as clearing both validity uniforms.
                        context.cmd.SetGlobalFloat(SceneColorValidId, 0);
                        context.cmd.SetGlobalFloat(SnapshotStageId, -1);
                        context.cmd.SetGlobalTexture(SceneColorId, d.black);
                    }
                    // A completed consuming pass proves that its declared
                    // snapshot copy dependency was executed. These counters are
                    // stage-pass executions, not particle or renderer counts.
                    d.owner.RecordRefractionExecution(d.stage, d.afterDoF, d.frame, d.camera,
                        d.width, d.height, d.format.ToString());
                    d.owner.SetRefractionStageStatus(d.stage, d.afterDoF,
                        "Viewer order adapter: VFXBase -> independent HDR snapshot -> refraction "
                        + (d.afterDoF ? "after" : "before")
                        + " native DoF. Globals reset after draw; source cross-family ordering and responsive/MV MRT remain unverified.");
                });
            }
        }
    }
}
