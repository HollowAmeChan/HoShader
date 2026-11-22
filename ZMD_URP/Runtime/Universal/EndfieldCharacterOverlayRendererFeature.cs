using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Multiplicative Overlay into current HDR, using a private copy
    /// of live receiver rasterization so PreDepth never mutates shared identity
    /// buffers. Executes before HairT/ordinary transparent color.</summary>
    public sealed class EndfieldCharacterOverlayRendererFeature : ScriptableRendererFeature
    {
        OverlayPass pass;
        readonly Dictionary<Texture3D,RTHandle> scatteringImports = new Dictionary<Texture3D,RTHandle>();
        Texture3D fallbackScattering;
        RTHandle fallbackScatteringHandle;
        public int LastExecutedCameraInstanceId { get; private set; }
        public int LastExecutedDrawCount { get; private set; }
        public int LastExecutedFrame { get; private set; } = -1;
        public string LastStatus { get; private set; } = "Not rendered.";
        public override void Create() => pass = new OverlayPass(this);
        protected override void Dispose(bool disposing)
        {
            foreach(var handle in scatteringImports.Values)handle.Release();
            scatteringImports.Clear();
            fallbackScatteringHandle?.Release();
            fallbackScatteringHandle = null;
            if(fallbackScattering != null)
            {
                if(Application.isPlaying)Destroy(fallbackScattering);
                else DestroyImmediate(fallbackScattering);
                fallbackScattering = null;
            }
        }
        TextureHandle ImportScattering(RenderGraph graph, Texture3D source)
        {
            // The source validator rejects active volumetric fog without its
            // real 3D resource. Black is only bound for the unreachable branch.
            if(source==null)
            {
                if(fallbackScattering == null)
                {
                    fallbackScattering = new Texture3D(1,1,1,TextureFormat.RGBA32,false)
                    {
                        name = "Endfield Overlay neutral scattering fallback",
                        hideFlags = HideFlags.HideAndDontSave,
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear,
                        anisoLevel = 0
                    };
                    fallbackScattering.SetPixel(0,0,0,new Color(0f,0f,0f,1f));
                    fallbackScattering.Apply(false,true);
                    fallbackScatteringHandle = RTHandles.Alloc((Texture)fallbackScattering);
                }
                // Import on every graph recording; the graph owns only the view.
                return graph.ImportTexture(fallbackScatteringHandle);
            }
            if(!scatteringImports.TryGetValue(source,out var handle))
            {handle=RTHandles.Alloc((Texture)source);scatteringImports.Add(source,handle);}
            return graph.ImportTexture(handle);
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (pass == null) Create();
            var source = renderingData.cameraData.camera?.GetComponent<EndfieldCharacterOverlay>();
            if(source != null && source.isActiveAndEnabled && source.visualEnabled) renderer.EnqueuePass(pass);
        }
        struct Draw { public SkinnedMeshRenderer renderer; public Material material; public int submesh, main, pre, order; public bool iris; }
        sealed class ReceiverData { public Draw[] draws; }
        sealed class OverlayData
        {
            public Draw[] draws;
            public EndfieldCharacterOverlayRendererFeature owner;
            public EndfieldCharacterOverlay source;
            public TextureHandle metadata,actorDepth,sceneDepth,scattering;
            public Vector4[] fog;
            public Matrix4x4 worldToSource;
            public Vector4 cameraPosition,cameraBackward;
            public int camera,frame;
        }
        sealed class OverlayPass : ScriptableRenderPass
        {
            readonly EndfieldCharacterOverlayRendererFeature owner;
            public OverlayPass(EndfieldCharacterOverlayRendererFeature owner)
            {
                this.owner=owner; requiresIntermediateTexture=true;
                renderPassEvent=(RenderPassEvent)((int)RenderPassEvent.BeforeRenderingTransparents-2);
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var cameraData=frameData.Get<UniversalCameraData>(); var resources=frameData.Get<UniversalResourceData>();
                var camera=cameraData.camera; var source=camera != null ? camera.GetComponent<EndfieldCharacterOverlay>() : null;
                if(source==null || !source.isActiveAndEnabled || !source.visualEnabled) return;
                void Fail(string reason) { source.LastStatus=owner.LastStatus=reason; }
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11 || !SystemInfo.usesReversedZBuffer
                    || cameraData.renderType!=CameraRenderType.Base || camera.cameraType!=CameraType.Game
                    || cameraData.xr!=null && cameraData.xr.enabled || camera.rect!=new Rect(0,0,1,1)
                    || cameraData.cameraTargetDescriptor.msaaSamples!=1 || resources.isActiveTargetBackBuffer
                    || !resources.activeColorTexture.IsValid() || !resources.cameraDepthTexture.IsValid() || source.subject==null)
                { Fail("Overlay requires a D3D11 reversed-Z non-MSAA non-XR full-viewport base Game camera, opaque depth, HDR and explicit actor.");return; }
                var product=frameData.GetOrCreate<EndfieldCharacterReceiverProduct>();
                int width=cameraData.cameraTargetDescriptor.width,height=cameraData.cameraTargetDescriptor.height;
                if(!product.IsValid || product.CameraInstanceId!=camera.GetInstanceID() || product.Width!=width || product.Height!=height)
                { Fail("Current camera's classified actor receiver product is missing or mismatched."); return; }
                if(!source.TryGetFog(camera,out var fog,out var worldToSource,out var sourceCamera,out var sourceBackward,out var reason))
                { Fail(reason);return; }
                var receivers=new List<Draw>(); var overlays=new List<Draw>();
                foreach(var renderer in source.subject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.sharedMesh==null
                        || renderer.sharedMesh.subMeshCount==0 || (camera.cullingMask&(1<<renderer.gameObject.layer))==0)continue;
                    var materials=renderer.sharedMaterials;
                    for(int slot=0;slot<materials.Length;slot++)
                    {
                        var material=materials[slot];
                        if(material==null || material.shader==null || material.shader.name!="HoShader/Endfield/URP/Character")continue;
                        int mesh=Mathf.Min(slot,renderer.sharedMesh.subMeshCount-1);
                        if(material.GetFloat("_MaterialType")<4.5f && material.GetFloat("_Surface")<.5f && material.GetShaderPassEnabled("ForwardLit"))
                        {
                            bool iris=material.GetFloat("_MaterialType")>3.5f && material.GetFloat("_EyeNative")>.5f;
                            int receiver=material.FindPass(iris?"EndfieldOverlayReceiverIrisDepth":"EndfieldOverlayReceiverDepth");
                            if(receiver>=0)receivers.Add(new Draw{renderer=renderer,material=material,submesh=mesh,main=receiver});
                        }
                        else if(material.GetFloat("_MaterialType")>4.5f && material.GetFloat("_OverlayNative")>.5f)
                        {
                            int main=material.FindPass("EndfieldOverlay"),pre=material.FindPass("EndfieldOverlayPreDepth");
                            if(main<0 || pre<0 || !material.GetShaderPassEnabled("EndfieldOverlay"))continue;
                            overlays.Add(new Draw{renderer=renderer,material=material,submesh=mesh,main=main,
                                pre=material.GetFloat("_EnablePreDepthPass")>.5f
                                    && material.GetShaderPassEnabled("EndfieldOverlayPreDepth")?pre:-1,
                                iris=material.GetFloat("_OverlayStencilRef")>10,order=overlays.Count});
                        }
                    }
                }
                // An unset source queue resolves to the original Overlay shader's Transparent-100.
                overlays.Sort((a,b)=>
                {
                    int queueA=a.material.rawRenderQueue<0?2900:a.material.renderQueue;
                    int queueB=b.material.rawRenderQueue<0?2900:b.material.renderQueue;
                    int queues=queueA.CompareTo(queueB);
                    return queues!=0?queues:a.order.CompareTo(b.order);
                });
                if(receivers.Count==0 || overlays.Count==0) { Fail("No eligible opaque receiver or enabled native Overlay helper.");return; }
                var depth=graph.CreateTexture(new TextureDesc(width,height){name="Endfield Overlay private D32S8",
                    format=GraphicsFormat.D32_SFloat_S8_UInt,msaaSamples=MSAASamples.None,clearBuffer=true});
                using(var builder=graph.AddRasterRenderPass<ReceiverData>("Endfield Overlay private receiver depth and stencil",out var data))
                {
                    data.draws=receivers.ToArray(); builder.SetRenderAttachmentDepth(depth,AccessFlags.ReadWrite);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((ReceiverData d,RasterGraphContext context)=>{
                        foreach(var draw in d.draws) context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.main);
                    });
                }
                using(var builder=graph.AddRasterRenderPass<OverlayData>("Endfield native eye and hair Overlay multiply",out var data))
                {
                    data.owner=owner;data.source=source;data.draws=overlays.ToArray();
                    data.metadata=product.Normals;data.actorDepth=product.RawDepth;data.sceneDepth=resources.cameraDepthTexture;
                    data.scattering=owner.ImportScattering(graph,source.integratedLightScattering);
                    data.fog=fog;data.worldToSource=worldToSource;data.cameraPosition=sourceCamera;data.cameraBackward=sourceBackward;
                    data.camera=camera.GetInstanceID();data.frame=Time.frameCount;
                    builder.UseTexture(data.metadata,AccessFlags.Read);builder.UseTexture(data.actorDepth,AccessFlags.Read);builder.UseTexture(data.sceneDepth,AccessFlags.Read);
                    builder.UseTexture(data.scattering,AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture,0,AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(depth,AccessFlags.ReadWrite);
                    builder.AllowGlobalStateModification(true);builder.AllowPassCulling(false);
                    builder.SetRenderFunc((OverlayData d,RasterGraphContext context)=>{
                        context.cmd.SetGlobalTexture("_EndfieldOverlayNormalMetadata",d.metadata);
                        context.cmd.SetGlobalTexture("_EndfieldOverlayActorDepth",d.actorDepth);
                        context.cmd.SetGlobalTexture("_EndfieldOverlaySceneDepth",d.sceneDepth);
                        context.cmd.SetGlobalVectorArray("_EndfieldOverlayFog",d.fog);
                        context.cmd.SetGlobalMatrix("_EndfieldOverlayWorldToSource",d.worldToSource);
                        context.cmd.SetGlobalVector("_EndfieldOverlaySourceCamera",d.cameraPosition);
                        context.cmd.SetGlobalVector("_EndfieldOverlaySourceCameraBackward",d.cameraBackward);
                        context.cmd.SetGlobalVector("_EndfieldOverlayFrame",new Vector4(d.frame,d.source.GetComponent<Camera>().orthographic?1:0,0,0));
                        context.cmd.SetGlobalVector("_EndfieldOverlayVisibility",new Vector4(1,d.source.opaqueOcclusionTolerance,d.source.sourceDirectionalLightX,0));
                        context.cmd.SetGlobalTexture("_EndfieldOverlayScattering",d.scattering);
                        int pre=0,iris=0;
                        foreach(var draw in d.draws)
                        {
                            if(draw.pre>=0) {context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.pre);pre++;}
                            context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.main);
                            if(draw.iris)iris++;
                        }
                        d.owner.LastExecutedCameraInstanceId=d.source.LastExecutedCameraInstanceId=d.camera;
                        d.owner.LastExecutedFrame=d.source.LastExecutedFrame=d.frame;
                        d.owner.LastExecutedDrawCount=d.source.LastExecutedDrawCount=d.draws.Length;
                        d.source.LastPreDepthDrawCount=pre;d.source.LastIrisStencilDrawCount=iris;
                        d.owner.LastStatus=d.source.LastStatus="Original multiply/gray-alpha/VFX/fog with live Stencil4-or20, hair identity, explicit punctual adapter and actual opaque-scene visibility. Unity skinning/view adapter; no original-frame parity claim.";
                    });
                }
            }
        }
    }
}
