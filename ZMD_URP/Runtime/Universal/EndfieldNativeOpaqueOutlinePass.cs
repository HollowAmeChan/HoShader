using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    internal sealed class EndfieldNativeOpaqueOutlinePass : ScriptableRenderPass
    {
        sealed class Execution {internal bool complete;}
        sealed class Data
        {
            internal EndfieldNativeOpaqueOutline source;
            internal EndfieldNativeOpaqueOutline.Draw draw;
            internal int camera,frame,subject;
            internal TextureHandle color,normal,coverage,role,roleDepth,spot,depth,sourceStencil;
            internal EndfieldNativeRimDepth depthSource;
            internal EndfieldNativeOutlineEntry entrySource;
            internal EndfieldNativeOutlineEntryProduct.Completion entryPublication;
            internal EndfieldNativePreGBProduct.OwnerPublication ownerPublication;
            internal TextureHandle rasterDepth;
            internal EndfieldOutlineCameraInputs.Frame cameraPlan;
            internal EndfieldOutlineMaterialNormalInputs.Publication normalInputs;
            internal EndfieldOutlineShadowInputs.Snapshot shadowInputs;
            internal Vector4[] fog;
            internal Matrix4x4 worldToSource;
            internal Vector4 sourceCamera,sourceBackward,depthParams;
            internal bool sourceDepth;
            internal EndfieldNativeRimDepthProduct.Completion depthCompletion;
            internal EndfieldNativeRoleReceiverInputs.Completion rolePublication;
            internal Execution execution;
        }
        sealed class CopyData { internal TextureHandle source,destination; }
        sealed class DepthBridgeData { internal TextureHandle source;internal Material material;internal int pass;internal Execution required; }
        internal EndfieldNativeOpaqueOutlinePass()
        {
            renderPassEvent=(RenderPassEvent)((int)RenderPassEvent.BeforeRenderingTransparents-3);
            requiresIntermediateTexture=true;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData)
        {
            var cameraData=frameData.Get<UniversalCameraData>();var camera=cameraData.camera;
            var source=camera!=null?camera.GetComponent<EndfieldNativeOpaqueOutline>():null;
            if(source==null)return;
            source.LastExecutedDrawCount=0;
            if(!source.TryBuild(cameraData,out var draw,out string reason))
            {source.LastStatus=reason;return;}
            var resources=frameData.Get<UniversalResourceData>();
            var normal=frameData.GetOrCreate<EndfieldNativePreGBProduct>();
            var rimDepth=frameData.GetOrCreate<EndfieldNativeRimDepthProduct>();
            var entry=frameData.GetOrCreate<EndfieldNativeOutlineEntryProduct>();
            var entrySource=camera.GetComponent<EndfieldNativeOutlineEntry>();
            if(entrySource!=null&&!entrySource.isActiveAndEnabled)
            {source.LastStatus="The installed source88-93 entry is disabled; diagnostic preview fallback is not permitted.";return;}
            bool sourceEntry=entrySource!=null&&!entrySource.previewRasterDepthForDiagnostics;
            bool sourceDepth=camera.GetComponent<EndfieldNativeRimDepth>()!=null;
            var shadows=frameData.GetOrCreate<EndfieldCharacterShadowProduct>();
            var shadowSource=camera.GetComponent<EndfieldCharacterShadow>();
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||!SystemInfo.usesReversedZBuffer
                ||resources.isActiveTargetBackBuffer||cameraData.cameraTargetDescriptor.msaaSamples!=1
                ||!resources.activeColorTexture.IsValid()||!resources.activeDepthTexture.IsValid()
                ||!resources.cameraDepthTexture.IsValid()||!normal.IsValid
                ||normal.CameraInstanceId!=camera.GetInstanceID()||normal.FrameIndex!=Time.frameCount
                ||normal.SubjectInstanceId!=source.subject.GetInstanceID()
                ||shadows.CameraInstanceId!=camera.GetInstanceID()||!shadows.RoleMask.IsValid()
                ||shadowSource==null||shadowSource.subject!=source.subject)
            {source.LastStatus="Require current-camera/subject native PreGB, opaque RoleRG, HDR/depth and explicit fog adapter.";return;}
            if(sourceDepth&&(!rimDepth.IsValid||rimDepth.CameraInstanceId!=camera.GetInstanceID()
                ||rimDepth.FrameIndex!=Time.frameCount||rimDepth.SubjectInstanceId!=source.subject.GetInstanceID()
                ||rimDepth.Width!=normal.Width||rimDepth.Height!=normal.Height))
            {source.LastStatus="The installed source50-58 depth producer is unavailable; native Outline does not substitute preview depth.";return;}
            if(sourceEntry&&(!sourceDepth||!entrySource.isActiveAndEnabled||entrySource.subject!=source.subject||!entry.IsValid))
            {source.LastStatus="The installed source88-93 raster entry is unavailable; no preview-raster fallback.";return;}
            if(!source.TryGetFog(camera,out var fog,out var worldToSource,out var sourceCamera,out var sourceBackward,out reason))
            {source.LastStatus=reason;return;}
            if(!EndfieldOutlineCameraInputs.TryBuild(cameraData,out var cameraPlan,out reason))
            {source.LastStatus=reason;return;}
            int bridge=draw.material.FindPass("EndfieldOverlayDepthBridge");
            if(bridge<0||(SystemInfo.copyTextureSupport&CopyTextureSupport.Basic)==0)
            {source.LastStatus="Require native D32S8 copy and the exact pixel-depth bridge.";return;}
            // Preserve the source40..49 stencil, including the Iris bit16.
            // URP Forward does not produce this classification. Never assume
            // the shared camera DSV contains native actor stencil identities.
            TextureHandle outlineDepth;
            if(sourceEntry)outlineDepth=entry.DepthStencil;
            else
            {
            var dsDesc=normal.DepthStencil.GetDescriptor(graph);dsDesc.clearBuffer=false;
            dsDesc.name="Endfield opaque Outline private source stencil and preview depth";
            outlineDepth=graph.CreateTexture(dsDesc);
            using(var copy=graph.AddUnsafePass<CopyData>("Endfield copy original actor D32S8 for opaque Outline",out var copyData))
            {
                copyData.source=normal.DepthStencil;copyData.destination=outlineDepth;
                copy.UseTexture(copyData.source,AccessFlags.Read);copy.UseTexture(copyData.destination,AccessFlags.WriteAll);
                copy.AllowPassCulling(false);
                copy.SetRenderFunc(static(CopyData d,UnsafeGraphContext context)=>
                    CommandBufferHelpers.GetNativeCommandBuffer(context.cmd).CopyTexture((Texture)d.source,(Texture)d.destination));
            }
            RecordDepthBridge(graph,resources.cameraDepthTexture,outlineDepth,draw.material,bridge,
                "Endfield opaque Outline preview depth with preserved original actor stencil");
            }
            var execution=new Execution();
            using(var builder=graph.AddRasterRenderPass<Data>("Endfield original opaque Hair01 Outline94",out var data))
            {
            data.source=source;data.draw=draw;data.camera=camera.GetInstanceID();data.frame=Time.frameCount;
            data.subject=source.subject.GetInstanceID();data.cameraPlan=cameraPlan;
            data.normal=normal.MaterialNormals;data.coverage=normal.Coverage;data.normalInputs=normal.MaterialNormalInputs;
            data.color=resources.activeColorTexture;data.depth=sourceDepth?rimDepth.RawDepth:resources.cameraDepthTexture;
            data.sourceStencil=sourceDepth?rimDepth.DepthStencil:TextureHandle.nullHandle;data.depthSource=camera.GetComponent<EndfieldNativeRimDepth>();
            data.entrySource=sourceEntry?entrySource:null;data.entryPublication=sourceEntry?entry.execution:null;
            data.ownerPublication=normal.OwnerInputs;data.rasterDepth=outlineDepth;
            data.sourceDepth=sourceDepth;data.depthCompletion=sourceDepth?rimDepth.execution:null;
            data.rolePublication=shadows.NativeRolePublication;
            data.execution=execution;
            data.role=shadows.RoleMask;data.spot=shadows.PunctualDepthAtlas;data.shadowInputs=shadows.NativeOutlineShadowInputs;
            data.roleDepth=shadows.RoleDepthAtlas;
            data.fog=(Vector4[])fog.Clone();data.worldToSource=worldToSource;data.sourceCamera=sourceCamera;data.sourceBackward=sourceBackward;
            data.depthParams=sourceDepth?rimDepth.DepthParameters:EndfieldPunctualVisibilityRendererFeature.DepthParameters(cameraPlan.NearPlane,cameraPlan.FarPlane,true);
            builder.SetRenderAttachment(data.color,0,AccessFlags.ReadWrite);
            builder.SetRenderAttachmentDepth(outlineDepth,AccessFlags.ReadWrite);
            builder.UseTexture(data.normal,AccessFlags.Read);builder.UseTexture(data.coverage,AccessFlags.Read);
            builder.UseTexture(data.role,AccessFlags.Read);builder.UseTexture(data.depth,AccessFlags.Read);
            if(sourceDepth)builder.UseTexture(data.sourceStencil,AccessFlags.Read);
            if(data.spot.IsValid())builder.UseTexture(data.spot,AccessFlags.Read);
            // Shadow binder validates both handles. Opaque Main uses RoleRG;
            // only Spot9 is queried directly by its NPR1/3 branches.
            if(data.roleDepth.IsValid())builder.UseTexture(data.roleDepth,AccessFlags.Read);
            builder.AllowGlobalStateModification(true);builder.AllowPassCulling(false);
            builder.SetRenderFunc(static(Data d,RasterGraphContext context)=>
            {
                context.cmd.SetGlobalVector("_EndfieldOpaqueOutlineState",Vector4.zero);
                try
                {
                    if(!d.source.isActiveAndEnabled||d.source.subject==null||d.source.subject.GetInstanceID()!=d.subject)
                    {d.source.LastStatus="Opaque Outline owner changed after recording.";return;}
                    if(d.rolePublication!=null&&!d.rolePublication.complete)
                    {d.source.LastStatus="The explicitly installed source74 Role receiver did not publish; no geometric fallback.";return;}
                    if(!d.draw.Matches()) {d.source.LastStatus="Opaque Outline material changed after graph recording.";return;}
                    if(!d.normalInputs.TryGet(d.camera,d.frame,d.subject,out var normalFrame))
                    {d.source.LastStatus="Native material-normal producer did not publish this graph's completed draws.";return;}
                    if(d.sourceDepth&&!EndfieldNativeRimDepthProduct.Matches(d.depthCompletion,in normalFrame,in d.depth,in d.sourceStencil,d.depthSource,in context,out var depthReason))
                    {d.source.LastStatus=depthReason;return;}
                    if(d.entrySource!=null&&!EndfieldNativeOutlineEntryProduct.Matches(d.entryPublication,d.entrySource,in normalFrame,
                        d.ownerPublication,d.depthCompletion,d.rolePublication,in d.rasterDepth,in d.depth,in d.sourceStencil,in context,out var entryReason))
                    {d.source.LastStatus=entryReason;return;}
                    if(!EndfieldOutlineMaterialNormalInputs.TryBindConsumer(in normalFrame,d.camera,d.subject,
                        in d.normal,in d.coverage,in context,out var bindReason))
                    {d.source.LastStatus=bindReason;return;}
                    if(!EndfieldOutlineCameraInputs.TryBind(in d.cameraPlan,d.camera,in d.color,in context,out bindReason))
                    {d.source.LastStatus=bindReason;return;}
                    if(!EndfieldOutlineShadowInputs.TryBind(in d.shadowInputs,d.camera,in d.roleDepth,in d.spot,in context,out bindReason))
                    {d.source.LastStatus=bindReason;return;}
                    // Source-depth cameras require their completed50..58
                    // product. Cameras without that explicit component retain
                    // the preceding preview adapter until separately qualified.
                    Texture depth=d.depth,role=d.role;
                    if(depth==null||role==null||depth.width!=normalFrame.Width||depth.height!=normalFrame.Height
                        ||role.width!=normalFrame.Width||role.height!=normalFrame.Height
                        ||context.GetTextureUVOrigin(in d.role)!=normalFrame.NormalOrigin
                        ||context.GetTextureUVOrigin(in d.depth)!=context.GetTextureUVOrigin(in d.color))
                    {d.source.LastStatus="Current preview depth/RoleRG grid or depth sampling origin differs.";return;}
                    context.cmd.SetGlobalTexture("_EndfieldOpaqueOutlineRoleRG",d.role);
                    context.cmd.SetGlobalTexture("_EndfieldOpaqueOutlineRimDepth",d.depth);
                    context.cmd.SetGlobalVector("_EndfieldOpaqueOutlineZBufferParams",d.depthParams);
                    context.cmd.SetGlobalMatrix("_EndfieldOpaqueOutlineView",normalFrame.RasterView);
                    context.cmd.SetGlobalVectorArray("_EndfieldOverlayFog",d.fog);
                    context.cmd.SetGlobalMatrix("_EndfieldOverlayWorldToSource",d.worldToSource);
                    context.cmd.SetGlobalVector("_EndfieldOverlaySourceCamera",d.sourceCamera);
                    context.cmd.SetGlobalVector("_EndfieldOverlaySourceCameraBackward",d.sourceBackward);
                    context.cmd.SetGlobalVector("_EndfieldOverlayFrame",new Vector4(d.frame,d.cameraPlan.Orthographic?1:0,0,0));
                    context.cmd.SetGlobalVector("_EndfieldOutlineFogState",new Vector4(1,d.camera,d.frame,0));
                    context.cmd.SetGlobalVector("_EndfieldOpaqueOutlineState",new Vector4(1,d.sourceDepth?2:1,1,0));
                    context.cmd.DrawRenderer(d.draw.renderer,d.draw.material,d.draw.submesh,d.draw.pass);
                    d.execution.complete=true;
                    d.source.LastExecutedCameraInstanceId=d.camera;d.source.LastExecutedFrame=d.frame;d.source.LastExecutedDrawCount=1;
                    d.source.LastStatus=d.entrySource!=null
                        ?"Opaque Hair01 Outline94 consumes completed original88-93 raster D32S8 and source58 Rim sampling with same-graph native Role; current skin/noTAA/grid adapter."
                        :d.sourceDepth
                        ?"Opaque Hair01 Outline94 consumes the completed source40-54 actor/stage depth and point-copy58. "
                            +(d.rolePublication!=null?"Completed source74 mapped-normal/owner258 RoleRG; raster scene veto remains a preview adapter.":"Raster scene veto and geometric RoleRG remain preview adapters.")
                        :"Opaque Hair01 Outline94 uses native material normals/RoleRG/Spot9 and current-preview point depth; source50..58 depth replay remains separate.";
                }
                finally
                {
                    context.cmd.SetGlobalVector("_EndfieldOpaqueOutlineState",Vector4.zero);
                    context.cmd.SetGlobalVector("_EndfieldOutlineFogState",Vector4.zero);
                    EndfieldOutlineMaterialNormalInputs.Reset(context.cmd);
                    EndfieldOutlineShadowInputs.Reset(in context);EndfieldOutlineCameraInputs.Reset(in context);
                }
            });
            }
            // This is the current-camera adapter's depth publication, not a
            // recovered source50..58 depth raster/copy. Shared stencil remains
            // owned by URP; only the actual Outline depth is published.
            RecordDepthBridge(graph,outlineDepth,resources.activeDepthTexture,draw.material,bridge,
                "Endfield publish opaque Outline depth before later cards and transparents",execution);
        }
        static void RecordDepthBridge(RenderGraph graph,TextureHandle source,TextureHandle destination,
            Material material,int pass,string label,Execution required=null)
        {
            using var builder=graph.AddRasterRenderPass<DepthBridgeData>(label,out var data);
            data.source=source;data.material=material;data.pass=pass;
            data.required=required;
            builder.UseTexture(source,AccessFlags.Read);builder.SetRenderAttachmentDepth(destination,AccessFlags.ReadWrite);
            builder.AllowGlobalStateModification(true);builder.AllowPassCulling(false);
            builder.SetRenderFunc(static(DepthBridgeData d,RasterGraphContext context)=>
            {
                if(d.required!=null&&!d.required.complete)return;
                context.cmd.SetGlobalTexture("_EndfieldOverlayBridgeDepth",d.source);
                context.cmd.DrawProcedural(Matrix4x4.identity,d.material,d.pass,MeshTopology.Triangles,3,1);
            });
        }
    }
}
