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
    /// buffers. A dedicated camera renderer can interleave HairT with its late card.</summary>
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
        public string LastOutlineInputStatus { get; private set; } = "No native Outline requested.";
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
            if(source != null && (source.isActiveAndEnabled && source.visualEnabled || source.HasLateHairContract))
                renderer.EnqueuePass(pass);
        }
        struct Draw { public SkinnedMeshRenderer renderer; public Material material; public int submesh, main, pre, order; public bool iris; }
        sealed class ReceiverData { public Draw[] draws; }
        sealed class HairSurfaceData
        {
            public Draw surface;
            public bool nativeOutline;
            public int camera;
            public string cameraBuildReason;
            public TextureHandle color,roleDepth,spotDepth;
            public EndfieldOutlineCameraInputs.Frame cameraInputs;
            public EndfieldOutlineShadowInputs.Snapshot shadowInputs;
            public Vector4[] fog;
            public Matrix4x4 worldToSource;
            public Vector4 sourceCamera,sourceBackward;
            public int frame;
            public bool orthographic;
            public EndfieldCharacterOverlayRendererFeature owner;
        }
        sealed class DepthBridgeData { public TextureHandle source; public Material material; public int pass; }
        sealed class OverlayData
        {
            public Draw[] draws;
            public EndfieldCharacterOverlayRendererFeature owner;
            public EndfieldCharacterOverlay source;
            public TextureHandle metadata,actorDepth,sceneDepth,scattering;
            public Vector4[] fog;
            public Matrix4x4 worldToSource;
            public Vector4 cameraPosition,cameraBackward;
            public int camera,frame,priorDraws,priorIrisDraws,lateHairDraws;
            public bool late;
            public int depthBridgeDraws;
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
                if (source == null) return;
                source.LastDepthBridgeDrawCount = 0;
                source.LastPreDepthDrawCount = 0;
                owner.LastOutlineInputStatus = "No native Outline requested.";
                bool visuals = source.isActiveAndEnabled && source.visualEnabled;
                bool late = source.TryGetLateHair(cameraData, out var hair, out int hairSlot);
                if (!visuals && !late) return;
                void Fail(string reason) { source.LastStatus=owner.LastStatus=reason; }
                if (source.HasLateHairContract && !late)
                { Fail("The late HairT renderer, submesh and dedicated transparent layer are not bound to this camera."); return; }
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11 || !SystemInfo.usesReversedZBuffer
                    || cameraData.renderType!=CameraRenderType.Base || camera.cameraType!=CameraType.Game
                    || cameraData.xr!=null && cameraData.xr.enabled || camera.rect!=new Rect(0,0,1,1)
                    || cameraData.cameraTargetDescriptor.msaaSamples!=1 || resources.isActiveTargetBackBuffer
                    || !resources.activeColorTexture.IsValid() || !resources.cameraDepthTexture.IsValid()
                    || (late || source.PublishEarlyPreDepth) && !resources.activeDepthTexture.IsValid() || source.subject==null)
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
                            bool iris=material.GetFloat("_MaterialType")>3.5f;
                            int receiver=material.FindPass(iris?"EndfieldOverlayReceiverIrisDepth":"EndfieldOverlayReceiverDepth");
                            if(receiver>=0)receivers.Add(new Draw{renderer=renderer,material=material,submesh=mesh,main=receiver});
                        }
                        else if(visuals && material.GetFloat("_MaterialType")>4.5f && material.GetFloat("_OverlayNative")>.5f)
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
                if(receivers.Count==0 || overlays.Count==0 && !late) { Fail("No eligible opaque receiver or enabled native Overlay helper.");return; }
                Draw hairSurface = default;
                int depthBridge = -1;
                Material depthBridgeMaterial = null;
                bool publishEarlyDepth = source.PublishEarlyPreDepth;
                var early = overlays;
                var lateCards = new List<Draw>();
                if (publishEarlyDepth)
                {
                    depthBridgeMaterial = overlays.Find(draw => draw.pre >= 0).material;
                    if (depthBridgeMaterial == null && overlays.Count > 0) depthBridgeMaterial = overlays[0].material;
                    depthBridge = depthBridgeMaterial != null ? depthBridgeMaterial.FindPass("EndfieldOverlayDepthBridge") : -1;
                    if (late || !source.HasEarlyPreDepthEvidence || depthBridge < 0)
                    { Fail("Early PreDepth publication requires captured shared-depth evidence, an Overlay depth bridge and no late-Hair contract."); return; }
                }
                if (late)
                {
                    Material material = hair.sharedMaterials[hairSlot];
                    int forward = material != null ? material.FindPass("ForwardLit") : -1;
                    int outline = material != null ? material.FindPass("EndfieldLateHairOutline") : -1;
                    depthBridge = material != null ? material.FindPass("EndfieldOverlayDepthBridge") : -1;
                    if (forward < 0 || outline < 0 || depthBridge < 0 || material.GetFloat("_MaterialType") != 3
                        || material.GetFloat("_Surface") < .5f || material.GetFloat("_ZWrite") < .5f)
                    { Fail("The selected submesh requires the native transparent HairT material and depth-writing passes."); return; }
                    int submesh = Mathf.Min(hairSlot, hair.sharedMesh.subMeshCount - 1);
                    hairSurface = new Draw {renderer=hair, material=material, submesh=submesh, main=forward, pre=outline};
                    early = overlays.FindAll(draw => EffectiveQueue(draw.material) < material.renderQueue);
                    lateCards = overlays.FindAll(draw => EffectiveQueue(draw.material) >= material.renderQueue);
                }
                var depth=graph.CreateTexture(new TextureDesc(width,height){name="Endfield Overlay private D32S8",
                    format=GraphicsFormat.D32_SFloat_S8_UInt,msaaSamples=MSAASamples.None,clearBuffer=true});
                TextureHandle lateMetadata = TextureHandle.nullHandle;
                if (late)
                {
                    lateMetadata = graph.CreateTexture(new TextureDesc(width, height) {
                        name = "Endfield late Overlay veto", format = GraphicsFormat.R8G8B8A8_UNorm,
                        msaaSamples = MSAASamples.None
                    });
                    RecordDepthBridge(graph, resources.activeDepthTexture, depth, lateMetadata,
                        hairSurface.material, depthBridge, "Seed private HairT depth and scene veto");
                }
                else if (publishEarlyDepth)
                    RecordDepthBridge(graph, resources.activeDepthTexture, depth, TextureHandle.nullHandle,
                        depthBridgeMaterial, depthBridge, "Seed private early Overlay depth from the current scene");
                using(var builder=graph.AddRasterRenderPass<ReceiverData>("Endfield Overlay private receiver depth and stencil",out var data))
                {
                    data.draws=receivers.ToArray(); builder.SetRenderAttachmentDepth(depth,AccessFlags.ReadWrite);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((ReceiverData d,RasterGraphContext context)=>{
                        foreach(var draw in d.draws) context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.main);
                    });
                }
                var scattering = owner.ImportScattering(graph, source.integratedLightScattering);
                if (early.Count > 0)
                    RecordOverlay(early, product.Normals, false, 0, 0, 0);
                if (publishEarlyDepth && !source.suppressEarlyDepthPublicationForDiagnostics)
                    RecordDepthBridge(graph, depth, resources.activeDepthTexture, TextureHandle.nullHandle,
                        depthBridgeMaterial, depthBridge, "Publish early card depth before ordinary transparents");
                if (late)
                {
                    RecordHairSurface(graph, resources, frameData, depth, hairSurface, owner,
                        fog,worldToSource,sourceCamera,sourceBackward);
                    RecordOverlay(lateCards, lateMetadata, true, early.Count, early.FindAll(draw => draw.iris).Count, 2);
                    RecordDepthBridge(graph, depth, resources.activeDepthTexture, TextureHandle.nullHandle,
                        hairSurface.material, depthBridge, "Publish HairT and card depth before ordinary transparents");
                }

                void RecordOverlay(List<Draw> draws, TextureHandle metadata, bool afterHair,
                    int priorDraws, int priorIrisDraws, int hairDraws)
                {
                    using var builder=graph.AddRasterRenderPass<OverlayData>(afterHair
                        ? "Endfield late hair PreDepth and Overlay multiply" : "Endfield native Overlay multiply",out var data);
                    data.owner=owner;data.source=source;data.draws=draws.ToArray();
                    data.metadata=metadata;data.actorDepth=product.RawDepth;data.sceneDepth=resources.cameraDepthTexture;
                    data.scattering=scattering;data.late=afterHair;
                    data.depthBridgeDraws=late ? 2 : publishEarlyDepth ? (source.suppressEarlyDepthPublicationForDiagnostics ? 1 : 2) : 0;
                    data.priorDraws=priorDraws;data.priorIrisDraws=priorIrisDraws;data.lateHairDraws=hairDraws;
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
                        context.cmd.SetGlobalVector("_EndfieldOverlayVisibility",new Vector4(d.late?0:1,d.source.opaqueOcclusionTolerance,d.source.sourceDirectionalLightX,0));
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
                        d.owner.LastExecutedDrawCount=d.source.LastExecutedDrawCount=d.priorDraws+d.draws.Length;
                        d.source.LastPreDepthDrawCount+=pre;d.source.LastIrisStencilDrawCount=d.priorIrisDraws+iris;
                        d.source.LastLateHairDrawCount=d.lateHairDraws;
                        d.source.LastDepthBridgeDrawCount=d.depthBridgeDraws;
                        d.owner.LastStatus=d.source.LastStatus=d.late
                            ? "HairT forward and outline precede late Overlay on private depth and stencil."
                            : "Original multiply/gray-alpha/VFX/fog with live Stencil4-or20, hair identity, explicit punctual adapter and actual opaque-scene visibility. Unity skinning/view adapter; no original-frame parity claim.";
                    });
                }
            }

            static int EffectiveQueue(Material material) => material.rawRenderQueue < 0 ? 2900 : material.renderQueue;

            static void RecordDepthBridge(RenderGraph graph, TextureHandle source, TextureHandle destination,
                TextureHandle metadata, Material material, int pass, string label)
            {
                using var builder = graph.AddRasterRenderPass<DepthBridgeData>(label, out var data);
                data.source = source; data.material = material; data.pass = pass;
                builder.UseTexture(source, AccessFlags.Read);
                if (metadata.IsValid()) builder.SetRenderAttachment(metadata, 0, AccessFlags.WriteAll);
                builder.SetRenderAttachmentDepth(destination, AccessFlags.ReadWrite);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc((DepthBridgeData d, RasterGraphContext context) => {
                    context.cmd.SetGlobalTexture("_EndfieldOverlayBridgeDepth", d.source);
                    context.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.pass, MeshTopology.Triangles, 3, 1);
                });
            }

            static void RecordHairSurface(RenderGraph graph, UniversalResourceData resources, ContextContainer frameData,
                TextureHandle depth, Draw surface, EndfieldCharacterOverlayRendererFeature owner,
                Vector4[] fog,Matrix4x4 worldToSource,Vector4 sourceCamera,Vector4 sourceBackward)
            {
                const string NativeOutlineProperty="_OutlineNative";
                bool native=surface.material.HasProperty(NativeOutlineProperty)
                    &&surface.material.GetFloat(NativeOutlineProperty)>.5f;
                var cameraData=frameData.Get<UniversalCameraData>();
                var shadow=frameData.GetOrCreate<EndfieldCharacterShadowProduct>();
                EndfieldOutlineCameraInputs.Frame cameraInputs=default;
                string cameraReason=string.Empty;
                if(native)EndfieldOutlineCameraInputs.TryBuild(cameraData,out cameraInputs,out cameraReason);
                using var builder=graph.AddRasterRenderPass<HairSurfaceData>("Endfield captured HairT forward and outline",out var data);
                data.surface=surface;data.nativeOutline=native;data.camera=cameraData.camera.GetInstanceID();
                data.cameraBuildReason=cameraReason;data.color=resources.activeColorTexture;
                data.roleDepth=shadow.RoleDepthAtlas;data.spotDepth=shadow.PunctualDepthAtlas;
                data.cameraInputs=cameraInputs;
                data.shadowInputs=shadow.CameraInstanceId==data.camera?shadow.NativeOutlineShadowInputs:default;
                data.owner=owner;
                if(native)
                {
                    // Freeze the already-validated current-camera source contract;
                    // do not inherit the early Overlay pass's persistent globals.
                    data.fog=(Vector4[])fog.Clone();data.worldToSource=worldToSource;
                    data.sourceCamera=sourceCamera;data.sourceBackward=sourceBackward;
                    data.frame=Time.frameCount;data.orthographic=cameraData.camera.orthographic;
                }
                builder.SetRenderAttachment(data.color,0,AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(depth,AccessFlags.ReadWrite);
                // Union of the established Forward screen inputs and native Outline direct-depth inputs.
                if(resources.mainShadowsTexture.IsValid())builder.UseTexture(resources.mainShadowsTexture,AccessFlags.Read);
                if(resources.additionalShadowsTexture.IsValid())builder.UseTexture(resources.additionalShadowsTexture,AccessFlags.Read);
                if(resources.ssaoTexture.IsValid())builder.UseTexture(resources.ssaoTexture,AccessFlags.Read);
                if(shadow.HairTMask.IsValid())builder.UseTexture(shadow.HairTMask,AccessFlags.Read);
                if(shadow.PunctualVisibility.IsValid())builder.UseTexture(shadow.PunctualVisibility,AccessFlags.Read);
                builder.UseTexture(resources.cameraDepthTexture,AccessFlags.Read);
                if(native)
                {
                    if(data.roleDepth.IsValid())builder.UseTexture(data.roleDepth,AccessFlags.Read);
                    if(data.spotDepth.IsValid())builder.UseTexture(data.spotDepth,AccessFlags.Read);
                    builder.AllowGlobalStateModification(true);
                }
                builder.SetRenderFunc(static(HairSurfaceData d,RasterGraphContext context)=>
                {
                    var draw=d.surface;
                    // Forward keeps its proven HairTMask + punctual screen-visibility contract.
                    context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.main);
                    if(!d.nativeOutline)
                    {
                        context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.pre);
                        return;
                    }
                    try
                    {
                        context.cmd.SetGlobalVector("_EndfieldOutlineFogState",Vector4.zero);
                        var cameraFrame=d.cameraInputs;var shadowFrame=d.shadowInputs;
                        bool cameraBound=EndfieldOutlineCameraInputs.TryBind(in cameraFrame,d.camera,in d.color,in context,out var cameraReason);
                        bool shadowBound=EndfieldOutlineShadowInputs.TryBind(in shadowFrame,d.camera,in d.roleDepth,in d.spotDepth,in context,out var shadowReason);
                        d.owner.LastOutlineInputStatus=cameraBound&&shadowBound
                            ?"Bound current-camera native Outline camera/Role4/Spot9 inputs; source MPB gates remain shader-validated."
                            :!cameraBound?(string.IsNullOrEmpty(d.cameraBuildReason)?cameraReason:d.cameraBuildReason):shadowReason;
                        context.cmd.SetGlobalVectorArray("_EndfieldOverlayFog",d.fog);
                        context.cmd.SetGlobalMatrix("_EndfieldOverlayWorldToSource",d.worldToSource);
                        context.cmd.SetGlobalVector("_EndfieldOverlaySourceCamera",d.sourceCamera);
                        context.cmd.SetGlobalVector("_EndfieldOverlaySourceCameraBackward",d.sourceBackward);
                        context.cmd.SetGlobalVector("_EndfieldOverlayFrame",new Vector4(d.frame,d.orthographic?1:0,0,0));
                        context.cmd.SetGlobalVector("_EndfieldOutlineFogState",new Vector4(1,d.camera,d.frame,0));
                        // The shader must require BOTH own valid states and exact source MPB gates.
                        // Failed binding therefore clips this native draw, never the generic preview fallback.
                        context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.pre);
                    }
                    finally
                    {
                        context.cmd.SetGlobalVector("_EndfieldOutlineFogState",Vector4.zero);
                        EndfieldOutlineShadowInputs.Reset(in context);
                        EndfieldOutlineCameraInputs.Reset(in context);
                        // Do not clear shared HairT/Punctual/Fur inputs: transparent Fur is still later.
                    }
                });
            }

        }
    }
}
