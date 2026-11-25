using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    public sealed class EndfieldNativeOutlineEntryProduct : ContextItem
    {
        public TextureHandle DepthStencil {get;internal set;}
        internal sealed class Completion
        {
            internal bool cloned,published;
            internal int camera,frame,subject,width,height,textureId,drawBits,drawCount,omitted;
            internal TextureUVOrigin origin;
            internal EndfieldOutlineMaterialNormalInputs.Frame normal;
            internal EndfieldNativePreGBProduct.OwnerPublication owner;
            internal EndfieldNativeRimDepthProduct.Completion depth;
            internal EndfieldNativeRoleReceiverInputs.Completion role;
            internal Matrix4x4 map;
            internal string reason="Source88..93 entry has not executed.";
        }
        internal Completion execution=new Completion();
        public bool IsValid=>DepthStencil.IsValid();
        public override void Reset(){DepthStencil=TextureHandle.nullHandle;execution=new Completion();}
        internal static bool Matches(Completion c,EndfieldNativeOutlineEntry source,
            in EndfieldOutlineMaterialNormalInputs.Frame normal,EndfieldNativePreGBProduct.OwnerPublication owner,
            EndfieldNativeRimDepthProduct.Completion depth,EndfieldNativeRoleReceiverInputs.Completion role,
            in TextureHandle entry,in TextureHandle raw,in TextureHandle finalDepth,in RasterGraphContext context,out string reason)
        {
            if(c==null||!c.cloned||!c.published||source==null||!source.isActiveAndEnabled||source.previewRasterDepthForDiagnostics
                ||source.subject==null||source.subject.GetInstanceID()!=c.subject||source.sourceDepth==null
                ||source.omitSourceEventForDiagnostics!=c.omitted||c.camera!=normal.CameraId||c.frame!=normal.FrameIndex
                ||c.subject!=normal.SubjectId||c.normal.NormalTextureId!=normal.NormalTextureId
                ||c.normal.CoverageTextureId!=normal.CoverageTextureId||!c.normal.RasterVP.Equals(normal.RasterVP)
                ||c.owner!=owner||c.depth!=depth||c.role!=role||role==null||!role.complete||owner==null||!owner.complete
                ||!c.map.Equals(source.sourceDepth.sourceToWorld)||c.drawCount!=6-(c.omitted==0?0:1))
            {reason="This graph's source88..93 entry, owner/Role or mapping is incomplete/changed.";return false;}
            int expected=63;if(c.omitted>=88&&c.omitted<=93)expected&=~(1<<(c.omitted-88));
            if(c.drawBits!=expected){reason="Source88-93 draw sequence is incomplete.";return false;}
            if(!EndfieldNativeRimDepthProduct.Matches(depth,in normal,in raw,in finalDepth,source.sourceDepth,in context,out reason))return false;
            Texture texture=entry;
            if(!(texture is RenderTexture rt)||rt.GetInstanceID()!=c.textureId||rt.width!=normal.Width||rt.height!=normal.Height
                ||rt.depthStencilFormat!=GraphicsFormat.D32_SFloat_S8_UInt||rt.antiAliasing!=1||rt.dimension!=TextureDimension.Tex2D
                ||context.GetTextureUVOrigin(in entry)!=c.origin||c.origin!=normal.NormalOrigin)
            {reason="Source94-entry D32S8 identity/format/grid/origin changed.";return false;}
            reason=string.Empty;return true;
        }
    }

    internal sealed class EndfieldNativeOutlineEntryPass : ScriptableRenderPass
    {
        sealed class CloneData {internal TextureHandle source,destination;internal EndfieldNativeOutlineEntryProduct.Completion completion;}
        sealed class Data
        {
            internal EndfieldNativeOutlineEntry source;
            internal EndfieldNativeRimDepth depthSource;
            internal EndfieldNativeOutlineEntry.ActorDraw[] actors;
            internal Mesh wall,floor;
            internal Matrix4x4 wallMatrix,floorMatrix,map;
            internal Material utility;
            internal int wallPass,floorPass;
            internal TextureHandle entry,raw,finalDepth,normal,coverage,owner;
            internal EndfieldOutlineCameraInputs.Frame plan;
            internal EndfieldOutlineMaterialNormalInputs.Publication normals;
            internal EndfieldNativePreGBProduct.OwnerPublication ownerPublication;
            internal EndfieldNativeOutlineEntryProduct.Completion completion;
        }
        sealed class CopyData
        {
            internal TextureHandle source,output;internal Material material;internal int pass;
            internal EndfieldNativeOutlineEntryProduct.Completion completion;
        }
        sealed class ReadbackData
        {
            internal TextureHandle source;
            internal EndfieldNativeOutlineEntryProduct.Completion completion;
            internal System.Action<EndfieldNativeOutlineEntry.Readback> callback;
        }
        internal EndfieldNativeOutlineEntryPass(){renderPassEvent=(RenderPassEvent)((int)RenderPassEvent.BeforeRenderingTransparents-4);}
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData)
        {
            var product=frameData.GetOrCreate<EndfieldNativeOutlineEntryProduct>();product.Reset();
            var cameraData=frameData.Get<UniversalCameraData>();var camera=cameraData.camera;
            var source=camera!=null?camera.GetComponent<EndfieldNativeOutlineEntry>():null;if(source==null)return;
            source.LastPublished=false;source.LastExecutedDrawCount=0;
            if(source.previewRasterDepthForDiagnostics){Reject("Explicit preview-raster diagnostic; source entry is not published.");return;}
            var normal=frameData.GetOrCreate<EndfieldNativePreGBProduct>();var depth=frameData.GetOrCreate<EndfieldNativeRimDepthProduct>();
            var shadows=frameData.GetOrCreate<EndfieldCharacterShadowProduct>();
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||!SystemInfo.usesReversedZBuffer
                ||cameraData.cameraTargetDescriptor.msaaSamples!=1||(SystemInfo.copyTextureSupport&CopyTextureSupport.Basic)==0
                ||!normal.IsValid||!depth.IsValid||normal.CameraInstanceId!=camera.GetInstanceID()||normal.FrameIndex!=Time.frameCount
                ||source.subject==null||normal.SubjectInstanceId!=source.subject.GetInstanceID()||normal.Width!=depth.Width||normal.Height!=depth.Height
                ||shadows.NativeRolePublication==null||!shadows.RoleMask.IsValid())
            {Reject("Require this camera's completed native PreGB/source-depth/owner/Role chain and D32S8 copy support.");return;}
            if(!source.TryBuild(camera.GetComponent<EndfieldNativePreGB>(),camera.GetComponent<EndfieldNativeRimDepth>(),out var actors,out var utility,out var reason))
            {Reject(reason);return;}
            int omit=source.omitSourceEventForDiagnostics;
            if(omit!=0&&(omit<88||omit>93)){Reject("Invalid diagnostic source event.");return;}
            var c=product.execution;c.camera=camera.GetInstanceID();c.frame=Time.frameCount;c.subject=source.subject.GetInstanceID();
            c.width=normal.Width;c.height=normal.Height;c.omitted=omit;c.map=source.sourceDepth.sourceToWorld;
            c.owner=normal.OwnerInputs;c.depth=depth.execution;c.role=shadows.NativeRolePublication;
            var desc=depth.DepthStencil.GetDescriptor(graph);desc.name="Endfield source88-93 independent source94-entry D32S8";desc.clearBuffer=false;
            product.DepthStencil=graph.CreateTexture(desc);
            using(var builder=graph.AddUnsafePass<CloneData>("Endfield clone completed source40-54 D32S8 for88-93 continuation",out var d))
            {
                d.source=depth.DepthStencil;d.destination=product.DepthStencil;d.completion=c;
                builder.UseTexture(d.source,AccessFlags.Read);builder.UseTexture(d.destination,AccessFlags.WriteAll);builder.AllowPassCulling(false);
                builder.SetRenderFunc(static(CloneData data,UnsafeGraphContext context)=>
                {CommandBufferHelpers.GetNativeCommandBuffer(context.cmd).CopyTexture((Texture)data.source,(Texture)data.destination);data.completion.cloned=true;});
            }
            using(var builder=graph.AddRasterRenderPass<Data>("Endfield original Wall88 Floor89 and actor Outline90-93 depth/stencil",out var d))
            {
                d.source=source;d.depthSource=source.sourceDepth;d.actors=actors;d.utility=utility;
                d.wall=source.wallMesh;d.wallMatrix=source.wallObjectToSource;d.floor=c.depth.floorMesh;d.floorMatrix=c.depth.floorObjectToSource;d.map=c.map;
                d.wallPass=utility.FindPass("EndfieldNativeOutlineEntryWall");d.floorPass=utility.FindPass("EndfieldNativeOutlineEntryFloor");
                d.entry=product.DepthStencil;d.raw=depth.RawDepth;d.finalDepth=depth.DepthStencil;d.normal=normal.MaterialNormals;d.coverage=normal.Coverage;d.owner=normal.Owner;
                d.plan=normal.CameraInputs;d.normals=normal.MaterialNormalInputs;d.ownerPublication=normal.OwnerInputs;d.completion=c;
                builder.SetRenderAttachmentDepth(d.entry,AccessFlags.ReadWrite);
                foreach(var handle in new[]{d.raw,d.finalDepth,d.normal,d.coverage,d.owner,shadows.RoleMask})builder.UseTexture(handle,AccessFlags.Read);
                builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static(Data data,RasterGraphContext context)=>Replay(data,in context));
            }
            var callback=source.TakeReadback();
            if(callback!=null)
            {
                var rd=depth.RawDepth.GetDescriptor(graph);rd.name="Endfield source94-entry R32 depth observation";rd.clearBuffer=true;rd.clearColor=Color.clear;
                var output=graph.CreateTexture(rd);
                using(var builder=graph.AddRasterRenderPass<CopyData>("Endfield observe source94-entry raw depth before94",out var d))
                {
                d.source=product.DepthStencil;d.output=output;d.material=utility;d.pass=utility.FindPass("EndfieldNativeRimDepthCopy");d.completion=c;
                builder.UseTexture(d.source,AccessFlags.Read);builder.SetRenderAttachment(output,0,AccessFlags.Write);
                builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static(CopyData data,RasterGraphContext context)=>
                {
                    if(!data.completion.published)return;
                    context.cmd.SetGlobalTexture("_EndfieldRimDepthCopySource",data.source);context.cmd.DrawProcedural(Matrix4x4.identity,data.material,data.pass,MeshTopology.Triangles,3,1);
                });
                }
                using(var builder=graph.AddUnsafePass<ReadbackData>("Endfield read completed source94-entry observation",out var d))
                {
                    d.source=output;d.completion=c;d.callback=callback;builder.UseTexture(output,AccessFlags.Read);builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static(ReadbackData data,UnsafeGraphContext context)=>
                    {
                        var c=data.completion;var result=new EndfieldNativeOutlineEntry.Readback{label="source94-entry-depth-r32",camera=c.camera,frame=c.frame,width=c.width,height=c.height};
                        var callback=data.callback;if(!c.published){result.error=c.reason;callback(result);return;}
                        CommandBufferHelpers.GetNativeCommandBuffer(context.cmd).RequestAsyncReadback((Texture)data.source,0,
                            request=>{if(request.hasError)result.error="Entry-depth readback failed.";else result.bytes=request.GetData<byte>().ToArray();callback(result);});
                    });
                }
            }
            void Reject(string reason){source.LastStatus=reason;source.RejectReadback(reason);}
        }
        static void Replay(Data d,in RasterGraphContext context)
        {
            var c=d.completion;context.cmd.SetGlobalVector("_EndfieldOutlineEntryState",Vector4.zero);
            try
            {
                if(!c.cloned||!d.source.isActiveAndEnabled||d.source.previewRasterDepthForDiagnostics||d.source.subject==null
                    ||d.source.subject.GetInstanceID()!=c.subject||d.source.sourceDepth!=d.depthSource||d.source.wallMesh!=d.wall
                    ||!d.source.wallObjectToSource.Equals(d.wallMatrix)||d.source.omitSourceEventForDiagnostics!=c.omitted
                    ||c.role==null||!c.role.complete){c.reason="Source entry owner/bindings/Role changed or did not complete.";return;}
                if(d.source.actors?.Length!=4){c.reason="Source entry actor bindings changed.";return;}
                for(int i=0;i<4;i++)if(!d.actors[i].MatchesBinding(d.source.actors[i])||!d.actors[i].Matches())
                {c.reason="A source90-93 geometry/material/mask input changed after recording.";return;}
                if(!d.normals.TryGet(c.camera,c.frame,c.subject,out var normal)
                    ||!EndfieldNativeRimDepthProduct.Matches(c.depth,in normal,in d.raw,in d.finalDepth,d.depthSource,in context,out c.reason))return;
                var owner=d.ownerPublication;
                if(owner==null||!owner.complete||owner.words?.Length!=10||owner.frame.CameraId!=normal.CameraId
                    ||owner.frame.FrameIndex!=normal.FrameIndex||owner.frame.SubjectId!=normal.SubjectId
                    ||owner.frame.NormalTextureId!=normal.NormalTextureId||!owner.frame.RasterVP.Equals(normal.RasterVP))
                {c.reason="Source entry owner publication is incomplete or belongs to another normal producer.";return;}
                foreach(uint word in owner.words)if(word!=258){c.reason="Source entry requires owner258 on all ten original actor draws.";return;}
                Texture ownerTexture=d.owner,entry=d.entry;
                if(ownerTexture==null||ownerTexture.GetInstanceID()!=owner.textureId||ownerTexture.width!=normal.Width||ownerTexture.height!=normal.Height
                    ||ownerTexture.graphicsFormat!=GraphicsFormat.A2B10G10R10_UNormPack32||context.GetTextureUVOrigin(in d.owner)!=owner.origin
                    ||owner.origin!=normal.NormalOrigin||entry==null||entry.width!=normal.Width||entry.height!=normal.Height
                    ||!(entry is RenderTexture entryTarget)||entryTarget.depthStencilFormat!=GraphicsFormat.D32_SFloat_S8_UInt||entryTarget.antiAliasing!=1
                    ||context.GetTextureUVOrigin(in d.entry)!=normal.NormalOrigin)
                {c.reason="Source entry owner/DSV resource grid/origin differs.";return;}
                if(!EndfieldOutlineMaterialNormalInputs.TryBindProducer(in normal,c.camera,c.subject,in d.normal,in d.coverage,in context,out c.reason)
                    ||!EndfieldOutlineCameraInputs.TryBind(in d.plan,c.camera,in d.entry,in context,out c.reason))return;
                var view=normal.RasterView;view.m03=view.m13=view.m23=0;var basis=d.map;basis.m03=basis.m13=basis.m23=0;
                Vector3 cameraWorld=normal.RasterView.inverse.MultiplyPoint3x4(Vector3.zero),cameraSource=d.map.inverse.MultiplyPoint3x4(cameraWorld);
                context.cmd.SetGlobalMatrix("_EndfieldOutlineEntryRelativeVP",normal.RasterProjection*view*basis);
                context.cmd.SetGlobalVector("_EndfieldOutlineEntrySourceCamera",cameraSource);context.cmd.SetGlobalVector("_EndfieldOutlineEntryState",new Vector4(1,0,0,0));
                if(c.omitted!=88){context.cmd.SetGlobalMatrix("_EndfieldOutlineEntryObjectToSource",d.wallMatrix);context.cmd.DrawMesh(d.wall,Matrix4x4.identity,d.utility,0,d.wallPass);c.drawBits|=1;c.drawCount++;}
                if(c.omitted!=89){context.cmd.SetGlobalMatrix("_EndfieldOutlineEntryObjectToSource",d.floorMatrix);context.cmd.DrawMesh(d.floor,Matrix4x4.identity,d.utility,0,d.floorPass);c.drawBits|=2;c.drawCount++;}
                foreach(var actor in d.actors)if(c.omitted!=actor.sourceEvent)
                {context.cmd.DrawRenderer(actor.renderer,actor.material,actor.submesh,actor.pass);c.drawBits|=1<<(actor.sourceEvent-88);c.drawCount++;}
                c.normal=normal;c.textureId=entry.GetInstanceID();c.origin=context.GetTextureUVOrigin(in d.entry);c.published=true;
                c.reason=c.omitted==0?"Completed source88-93 D32S8 continuation; source58 sampling is unchanged.":"Explicit diagnostic source-event omission; not a complete original entry.";
                d.source.LastPublished=true;d.source.LastExecutedCameraInstanceId=c.camera;d.source.LastExecutedFrame=c.frame;d.source.LastExecutedDrawCount=c.drawCount;
            }
            finally
            {
                d.source.LastStatus=c.reason;context.cmd.SetGlobalVector("_EndfieldOutlineEntryState",Vector4.zero);
                EndfieldOutlineMaterialNormalInputs.Reset(context.cmd);EndfieldOutlineCameraInputs.Reset(in context);
            }
        }
    }
}
