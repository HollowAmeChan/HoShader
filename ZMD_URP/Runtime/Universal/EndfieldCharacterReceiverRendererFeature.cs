using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>One graph/camera's classified live actor. These are independent
    /// attachments, never replacements for URP camera color/depth.</summary>
    public sealed class EndfieldCharacterReceiverProduct : ContextItem
    {
        public TextureHandle Owner { get; internal set; }
        public TextureHandle Normals { get; internal set; }
        public TextureHandle DepthStencil { get; internal set; }
        public TextureHandle RawDepth { get; internal set; }
        public int CameraInstanceId { get; internal set; }
        public int Width { get; internal set; }
        public int Height { get; internal set; }
        public bool IsValid => Owner.IsValid() && Normals.IsValid() && DepthStencil.IsValid() && RawDepth.IsValid();
        public override void Reset()
        {
            Owner = Normals = DepthStencil = RawDepth = TextureHandle.nullHandle;
            CameraInstanceId = Width = Height = 0;
        }
    }

    /// <summary>Current Unity-skinned actor geometry with native owner packing,
    /// geometric oct normal and iris/character stencil classification. This is
    /// a live FBX adapter, not a claim of original native-palette VS parity.</summary>
    public sealed class EndfieldCharacterReceiverRendererFeature : ScriptableRendererFeature
    {
        ReceiverPass pass;
        EndfieldNativePreGBPass nativePreGB;
        EndfieldNativeRimDepthPass nativeRimDepth;
        EndfieldNativeOutlineEntryPass nativeOutlineEntry;
        EndfieldNativeOpaqueOutlinePass nativeOpaqueOutline;
        ResetPass begin, end;
        public int LastExecutedCameraInstanceId { get; private set; }
        public int LastExecutedDrawCount { get; private set; }
        public int LastExecutedIrisDrawCount { get; private set; }
        public int LastExecutedFrame { get; private set; } = -1;
        public string LastStatus { get; private set; } = "Not rendered.";

        public override void Create()
        {
            pass = new ReceiverPass(this);
            nativePreGB = new EndfieldNativePreGBPass();
            nativeRimDepth = new EndfieldNativeRimDepthPass();
            nativeOutlineEntry = new EndfieldNativeOutlineEntryPass();
            nativeOpaqueOutline = new EndfieldNativeOpaqueOutlinePass();
            begin = new ResetPass(RenderPassEvent.BeforeRendering);
            end = new ResetPass(RenderPassEvent.AfterRendering);
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (pass == null) Create();
            renderer.EnqueuePass(begin);
            var camera = renderingData.cameraData.camera;
            var source = camera != null ? camera.GetComponent<EndfieldCharacterReceiver>() : null;
            if (source != null && source.isActiveAndEnabled && source.generateReceivers)
                renderer.EnqueuePass(pass);
            var native = camera != null ? camera.GetComponent<EndfieldNativePreGB>() : null;
            if (native != null && native.isActiveAndEnabled) renderer.EnqueuePass(nativePreGB);
            var rimDepth = camera != null ? camera.GetComponent<EndfieldNativeRimDepth>() : null;
            if (rimDepth != null && rimDepth.isActiveAndEnabled) renderer.EnqueuePass(nativeRimDepth);
            var entry = camera != null ? camera.GetComponent<EndfieldNativeOutlineEntry>() : null;
            if (entry != null && entry.isActiveAndEnabled) renderer.EnqueuePass(nativeOutlineEntry);
            var outline = camera != null ? camera.GetComponent<EndfieldNativeOpaqueOutline>() : null;
            if (outline != null && outline.isActiveAndEnabled) renderer.EnqueuePass(nativeOpaqueOutline);
            renderer.EnqueuePass(end);
        }
        sealed class ResetPass : ScriptableRenderPass
        {
            sealed class Data { }
            public ResetPass(RenderPassEvent when) { renderPassEvent = when; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                using var builder = graph.AddRasterRenderPass<Data>("Endfield clear opaque Hair receiver input", out _);
                builder.AllowPassCulling(false); builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static(Data _, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalFloat("_EndfieldOpaqueHairReceiverValid", 0);
                    context.cmd.SetGlobalFloat("_EndfieldNativeHairRimValid", 0);
                    context.cmd.SetGlobalFloat("_EndfieldNativeHairRimRadialEnabled", 0);
                });
            }
        }
        sealed class ReceiverPass : ScriptableRenderPass
        {
            readonly EndfieldCharacterReceiverRendererFeature owner;
            struct Draw { public SkinnedMeshRenderer renderer; public Material material; public int submesh, pass; public bool iris; }
            sealed class Data
            {
                public Draw[] draws;
                public EndfieldCharacterReceiverRendererFeature owner;
                public int camera, frame, packedOwner;
            }
            public ReceiverPass(EndfieldCharacterReceiverRendererFeature owner)
            { this.owner = owner; renderPassEvent = (RenderPassEvent)((int)RenderPassEvent.AfterRenderingPrePasses + 1); }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var product = frameData.GetOrCreate<EndfieldCharacterReceiverProduct>(); product.Reset();
                var cameraData = frameData.Get<UniversalCameraData>();
                var camera = cameraData.camera;
                var source = camera != null ? camera.GetComponent<EndfieldCharacterReceiver>() : null;
                if (source == null || !source.isActiveAndEnabled || !source.generateReceivers || source.subject == null
                    || cameraData.renderType != CameraRenderType.Base || camera.cameraType != CameraType.Game
                    || cameraData.xr != null && cameraData.xr.enabled || camera.rect != new Rect(0,0,1,1)
                    || source.roleIndex < 0 || source.roleIndex > 7)
                { owner.LastStatus = "Receiver generation needs a full-viewport non-XR base Game camera and explicit live actor."; return; }
                var draws = new List<Draw>();
                foreach (var renderer in source.subject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.sharedMesh == null
                        || renderer.sharedMesh.subMeshCount == 0 || (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0) continue;
                    var materials = renderer.sharedMaterials;
                    for (int slot = 0; slot < materials.Length; slot++)
                    {
                        var material = materials[slot];
                        if (material == null || material.shader == null || material.shader.name != "HoShader/Endfield/URP/Character"
                            || material.GetFloat("_MaterialType") > 4.5f || material.GetFloat("_Surface") > .5f
                            || !material.GetShaderPassEnabled("ForwardLit")) continue;
                            // Eye PreGB's Draw Over Hair stencil is independent
                            // of the Iris shading toggle: Brow consumes it too.
                            bool iris = material.GetFloat("_MaterialType") > 3.5f;
                        int shaderPass = material.FindPass(iris ? "EndfieldCharacterReceiverIris" : "EndfieldCharacterReceiver");
                        if (shaderPass < 0) continue;
                        draws.Add(new Draw { renderer = renderer, material = material, submesh = Mathf.Min(slot,renderer.sharedMesh.subMeshCount-1), pass = shaderPass, iris = iris });
                    }
                }
                if (draws.Count == 0) { owner.LastStatus = "No current opaque Character geometry participated."; return; }
                int width = cameraData.cameraTargetDescriptor.width, height = cameraData.cameraTargetDescriptor.height;
                TextureHandle CreateColor(string name, GraphicsFormat format) => graph.CreateTexture(new TextureDesc(width,height)
                    { name = name, format = format, clearBuffer = true, clearColor = Color.clear, msaaSamples = MSAASamples.None, filterMode = FilterMode.Point });
                product.Owner = CreateColor("Endfield live receiver owner",GraphicsFormat.A2B10G10R10_UNormPack32);
                product.Normals = CreateColor("Endfield live receiver oct normal and identity",GraphicsFormat.A2B10G10R10_UNormPack32);
                product.RawDepth = CreateColor("Endfield live receiver raw depth",GraphicsFormat.R32_SFloat);
                product.DepthStencil = graph.CreateTexture(new TextureDesc(width,height) { name = "Endfield live receiver D32S8",
                    format = GraphicsFormat.D32_SFloat_S8_UInt, clearBuffer = true, msaaSamples = MSAASamples.None });
                product.CameraInstanceId = camera.GetInstanceID(); product.Width = width; product.Height = height;
                using (var builder = graph.AddRasterRenderPass<Data>("Endfield classified live actor receivers",out var data))
                {
                    data.draws = draws.ToArray(); data.owner = owner; data.camera = product.CameraInstanceId; data.frame = Time.frameCount;
                    data.packedOwner = 1 << (8 + source.roleIndex);
                    builder.SetRenderAttachment(product.Owner,0,AccessFlags.Write);
                    builder.SetRenderAttachment(product.Normals,1,AccessFlags.Write);
                    builder.SetRenderAttachment(product.RawDepth,2,AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(product.DepthStencil,AccessFlags.ReadWrite);
                    builder.SetGlobalTextureAfterPass(product.RawDepth, Shader.PropertyToID("_EndfieldOpaqueHairReceiverDepth"));
                    builder.AllowGlobalStateModification(true); builder.AllowPassCulling(false);
                    builder.SetRenderFunc((Data d,RasterGraphContext context) =>
                    {
                        context.cmd.SetGlobalFloat("_EndfieldReceiverRolePacked",d.packedOwner);
                        int irisDraws = 0;
                        foreach (var draw in d.draws)
                        {
                            context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.pass);
                            if (draw.iris) irisDraws++;
                        }
                        context.cmd.SetGlobalFloat("_EndfieldReceiverRolePacked",0);
                        context.cmd.SetGlobalFloat("_EndfieldOpaqueHairReceiverValid",1);
                        d.owner.LastExecutedCameraInstanceId = d.camera; d.owner.LastExecutedFrame = d.frame;
                        d.owner.LastExecutedDrawCount = d.draws.Length; d.owner.LastExecutedIrisDrawCount = irisDraws;
                        d.owner.LastStatus = "Current skinned actor receiver owner/oct-normal/raw-depth/stencil4-or20 generated. No camera color/depth mutation.";
                    });
                }
            }
        }
    }
}
