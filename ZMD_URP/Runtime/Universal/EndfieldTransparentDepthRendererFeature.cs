using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Completes the post-process depth of the displayed transparent cloth
    /// after its normal color blending. This is a URP DoF adapter, not native depth parity.</summary>
    public sealed class EndfieldTransparentDepthRendererFeature : ScriptableRendererFeature
    {
        [Serializable]
        public sealed class Settings
        {
            [Tooltip("Post-depth coverage only. The original forward alpha and RGB are never changed.")]
            [Range(0, .1f)] public float minimumAlpha = .001f;
        }

        public Settings settings = new Settings();
        public int LastExecutedCameraInstanceId { get; private set; }
        public int LastExecutedFrame { get; private set; } = -1;
        public int LastExecutedDrawCount { get; private set; }
        public string LastDepthFormat { get; private set; } = "Not rendered.";
        public string LastStatus { get; private set; } = "Not rendered.";

        TransparentDepthPass pass;

        public override void Create()
        {
            if (settings == null) settings = new Settings();
            pass = new TransparentDepthPass(this);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (pass == null) Create();
            if (renderingData.cameraData.cameraType != CameraType.Game
                || renderingData.cameraData.renderType != CameraRenderType.Base
                || !renderingData.cameraData.postProcessEnabled) return;
            renderer.EnqueuePass(pass);
        }

        sealed class TransparentDepthPass : ScriptableRenderPass
        {
            static readonly int CameraDepthId = Shader.PropertyToID("_CameraDepthTexture");
            static readonly int AlphaThresholdId = Shader.PropertyToID("_EndfieldTransparentDepthAlphaThreshold");
            readonly EndfieldTransparentDepthRendererFeature owner;

            struct Draw
            {
                public SkinnedMeshRenderer renderer;
                public Material material;
                public int submesh, pass;
            }

            sealed class PassData
            {
                public EndfieldTransparentDepthRendererFeature owner;
                public Draw[] draws;
                public float minimumAlpha;
                public int cameraId, frame;
                public string format;
            }

            public TransparentDepthPass(EndfieldTransparentDepthRendererFeature owner)
            {
                this.owner = owner;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var cameraData = frameData.Get<UniversalCameraData>();
                var resources = frameData.Get<UniversalResourceData>();
                Camera camera = cameraData.camera;
                if (camera == null || cameraData.renderType != CameraRenderType.Base || camera.cameraType != CameraType.Game
                    || cameraData.xr != null && cameraData.xr.enabled || camera.rect != new Rect(0, 0, 1, 1))
                { owner.LastStatus = "Transparent post-depth requires a full-viewport, non-XR Game base camera."; return; }
                var stageDoF = camera.GetComponent<EndfieldStageDepthOfField>();
                if (stageDoF == null || stageDoF.subject == null)
                { owner.LastStatus = "The current camera StageDepthOfField must identify the displayed character root."; return; }
                var target = resources.cameraDepthTexture;
                if (!target.IsValid())
                { owner.LastStatus = "URP did not provide cameraDepthTexture for post-processing."; return; }
                var descriptor = renderGraph.GetTextureDesc(target);
                bool isDepth = GraphicsFormatUtility.IsDepthFormat(descriptor.format);
                if (descriptor.msaaSamples != MSAASamples.None)
                { owner.LastStatus = "Transparent post-depth expects the resolved, single-sample camera depth texture."; return; }
                if (!isDepth && (descriptor.format != GraphicsFormat.R32_SFloat
                    || !SystemInfo.IsFormatSupported(descriptor.format, GraphicsFormatUsage.Blend)))
                { owner.LastStatus = "The camera depth color format must support R32_SFloat min/max blending."; return; }

                string passName = isDepth ? "EndfieldTransparentPostDepth"
                    : SystemInfo.usesReversedZBuffer ? "EndfieldTransparentPostDepthMax" : "EndfieldTransparentPostDepthMin";
                var draws = new List<Draw>();
                foreach (var renderer in stageDoF.subject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.sharedMesh == null
                        || renderer.sharedMesh.subMeshCount == 0 || (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0) continue;
                    var materials = renderer.sharedMaterials;
                    for (int slot = 0; slot < materials.Length; slot++)
                    {
                        var material = materials[slot];
                        // Limit this adapter to the source transparent cloth. HairT,
                        // overlays and any material already writing depth are excluded.
                        if (material == null || material.shader == null || material.shader.name != "HoShader/Endfield/URP/Character"
                            || material.GetFloat("_Surface") < .5f || material.GetFloat("_ZWrite") > .5f
                            || Mathf.Abs(material.GetFloat("_MaterialType") - 1) > .25f
                            || !material.GetShaderPassEnabled("ForwardLit") || !material.GetShaderPassEnabled(passName)) continue;
                        int shaderPass = material.FindPass(passName);
                        if (shaderPass < 0) continue;
                        draws.Add(new Draw { renderer = renderer, material = material,
                            submesh = Mathf.Min(slot, renderer.sharedMesh.subMeshCount - 1), pass = shaderPass });
                    }
                }
                if (draws.Count == 0)
                { owner.LastStatus = "No enabled formal transparent cloth requires late post-process depth."; return; }

                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Endfield transparent cloth post-process depth", out var data))
                {
                    data.owner = owner; data.draws = draws.ToArray();
                    data.minimumAlpha = Mathf.Clamp(owner.settings.minimumAlpha, 0, .1f);
                    data.cameraId = camera.GetInstanceID(); data.frame = Time.frameCount; data.format = descriptor.format.ToString();
                    // Preserve opaque depth. R32 is a color depth copy, never a
                    // depth attachment; fixed-function min/max chooses the nearest
                    // raw depth without an illegal simultaneous SRV/RTV read.
                    if (isDepth) builder.SetRenderAttachmentDepth(target, AccessFlags.ReadWrite);
                    else builder.SetRenderAttachment(target, 0, AccessFlags.ReadWrite);
                    builder.SetGlobalTextureAfterPass(target, CameraDepthId);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((PassData passData, RasterGraphContext context) =>
                    {
                        context.cmd.SetGlobalFloat(AlphaThresholdId, passData.minimumAlpha);
                        foreach (var draw in passData.draws)
                            if (draw.renderer != null && draw.material != null)
                                context.cmd.DrawRenderer(draw.renderer, draw.material, draw.submesh, draw.pass);
                        context.cmd.SetGlobalFloat(AlphaThresholdId, 0);
                        passData.owner.LastExecutedCameraInstanceId = passData.cameraId;
                        passData.owner.LastExecutedFrame = passData.frame;
                        passData.owner.LastExecutedDrawCount = passData.draws.Length;
                        passData.owner.LastDepthFormat = passData.format;
                        passData.owner.LastStatus = "Late transparent-cloth depth executed on the original cameraDepthTexture after color blending. URP DoF coverage adapter; RGB and opacity are unchanged.";
                    });
                }
            }
        }
    }
}
