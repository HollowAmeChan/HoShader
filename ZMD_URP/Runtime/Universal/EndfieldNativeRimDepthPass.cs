using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    public sealed class EndfieldNativeRimDepthProduct : ContextItem
    {
        public TextureHandle RawDepth {get;internal set;}
        public TextureHandle DepthStencil {get;internal set;}
        public int CameraInstanceId {get;internal set;}
        public int FrameIndex {get;internal set;}
        public int SubjectInstanceId {get;internal set;}
        public int Width {get;internal set;}
        public int Height {get;internal set;}
        public Vector4 DepthParameters {get;internal set;}
        internal sealed class Completion
        {
            internal bool hullsComplete,stagesComplete,published;
            internal int copyBits;
            internal EndfieldOutlineMaterialNormalInputs.Frame frame;
            internal int rawTextureId,depthTextureId;
            internal TextureUVOrigin origin,depthOrigin;
            internal int sourceId,sourceFrameId,subjectId;
            internal Matrix4x4 sourceToWorld;
            internal Mesh floorMesh;
            internal Matrix4x4 floorObjectToSource;
        }
        internal Completion execution=new Completion();
        public bool IsValid=>RawDepth.IsValid()&&DepthStencil.IsValid();
        public override void Reset()
        {
            RawDepth=DepthStencil=TextureHandle.nullHandle;
            CameraInstanceId=FrameIndex=SubjectInstanceId=Width=Height=0;execution=new Completion();
            DepthParameters=Vector4.zero;
        }
        internal static bool Matches(Completion completed,in EndfieldOutlineMaterialNormalInputs.Frame normal,
            in TextureHandle raw,in TextureHandle stencil,EndfieldNativeRimDepth source,
            in RasterGraphContext context,out string reason)
        {
            if(!MatchesOwner(completed,source,out reason))return false;
            if(completed==null||!completed.published||!completed.hullsComplete||!completed.stagesComplete||!normal.IsValid||!raw.IsValid()
                ||normal.FrameIndex!=Time.frameCount||completed.frame.CameraId!=normal.CameraId
                ||completed.frame.FrameIndex!=normal.FrameIndex||completed.frame.SubjectId!=normal.SubjectId
                ||completed.frame.NormalTextureId!=normal.NormalTextureId||completed.frame.CoverageTextureId!=normal.CoverageTextureId
                ||!completed.frame.RasterVP.Equals(normal.RasterVP))
            {reason="This graph's source-depth sequence/copy is incomplete or belongs to a different normal producer.";return false;}
            Texture texture=raw;
            if(texture==null||texture.GetInstanceID()!=completed.rawTextureId||texture.width!=normal.Width||texture.height!=normal.Height
                ||texture.dimension!=TextureDimension.Tex2D||texture.graphicsFormat!=GraphicsFormat.R32_SFloat
                ||texture is RenderTexture rawTarget&&rawTarget.antiAliasing!=1||context.GetTextureUVOrigin(in raw)!=completed.origin
                ||completed.origin!=normal.NormalOrigin)
            {reason="Source-depth resource/grid/origin differs from its completed native producer.";return false;}
            if(!stencil.IsValid()){reason="Source final D32S8 handle is missing.";return false;}
            Texture depth=stencil;
            if(!(depth is RenderTexture target)||target.GetInstanceID()!=completed.depthTextureId
                ||target.depthStencilFormat!=GraphicsFormat.D32_SFloat_S8_UInt||target.antiAliasing!=1
                ||target.dimension!=TextureDimension.Tex2D||target.width!=normal.Width||target.height!=normal.Height
                ||context.GetTextureUVOrigin(in stencil)!=completed.depthOrigin||completed.depthOrigin!=normal.NormalOrigin)
            {reason="Source final D32S8 identity/format/grid/origin differs from its completed copy58 pair.";return false;}
            reason=string.Empty;return true;
        }
        internal static bool MatchesOwner(Completion completed,EndfieldNativeRimDepth source,out string reason)
        {
            if(completed==null||source==null||!source.isActiveAndEnabled||source.GetInstanceID()!=completed.sourceId
                ||source.subject==null||source.subject.GetInstanceID()!=completed.subjectId
                ||source.sourceFrame==null||source.sourceFrame.GetInstanceID()!=completed.sourceFrameId
                ||!source.sourceToWorld.Equals(completed.sourceToWorld)||!source.sourceFrame.sourceToWorld.Equals(completed.sourceToWorld)
                ||source.stage?.Length!=2||source.stage[1]==null||source.stage[1].mesh!=completed.floorMesh
                ||!source.stage[1].sourceObjectToWorld.Equals(completed.floorObjectToSource))
            {reason="Source-depth owner/frame/map changed after its graph was recorded.";return false;}
            reason=string.Empty;return true;
        }
    }

    internal sealed class EndfieldNativeRimDepthPass : ScriptableRenderPass
    {
        sealed class CloneData {internal TextureHandle source,destination;}
        sealed class ReplayData
        {
            internal EndfieldNativeRimDepth source;
            internal EndfieldNativeRimDepth.HullDraw[] hulls;
            internal EndfieldNativeRimDepth.StageDraw[] stages;
            internal Material utility;
            internal TextureHandle normals,coverage,depth;
            internal EndfieldOutlineCameraInputs.Frame plan;
            internal EndfieldOutlineMaterialNormalInputs.Publication normalsPublication;
            internal EndfieldNativeRimDepthProduct.Completion completed;
            internal int camera,frame,subject;
            internal Matrix4x4 sourceToWorld;
            internal bool stageOnly;
        }
        sealed class CopyData
        {
            internal TextureHandle source,destination;
            internal Material material;
            internal int pass,width,height,copyBit;
            internal bool publish;
            internal EndfieldNativeRimDepth owner;
            internal EndfieldNativeRimDepthProduct.Completion completed;
        }
        sealed class ReadbackData
        {
            internal TextureHandle[] textures;
            internal Action<EndfieldNativeRimDepth.Readback> callback;
            internal EndfieldNativeRimDepthProduct.Completion completed;
            internal int camera,frame,width,height;
        }
        sealed class ForwardData
        {
            internal EndfieldNativeRimDepth source;
            internal EndfieldNativeRimDepthProduct.Completion completed;
            internal EndfieldOutlineMaterialNormalInputs.Publication publication;
            internal TextureHandle raw,stencil,normal,coverage,sampled;
            internal int camera,frame,subject,width,height,diagnostic;
            internal Matrix4x4 sourceToWorld;
            internal Vector4 depthParameters;
        }
        internal EndfieldNativeRimDepthPass()
        {renderPassEvent=(RenderPassEvent)((int)RenderPassEvent.AfterRenderingPrePasses+3);}

        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData)
        {
            var product=frameData.GetOrCreate<EndfieldNativeRimDepthProduct>();product.Reset();
            var cameraData=frameData.Get<UniversalCameraData>();var camera=cameraData.camera;
            var source=camera!=null?camera.GetComponent<EndfieldNativeRimDepth>():null;
            if(source==null)return;
            source.LastExecutedHullDrawCount=source.LastExecutedStageDrawCount=0;
            var normal=frameData.GetOrCreate<EndfieldNativePreGBProduct>();
            if(!normal.IsValid||normal.CameraInstanceId!=camera.GetInstanceID()||normal.FrameIndex!=Time.frameCount
                ||source.subject==null||normal.SubjectInstanceId!=source.subject.GetInstanceID()
                ||(SystemInfo.copyTextureSupport&CopyTextureSupport.Basic)==0)
            {source.LastStatus="Require this camera/frame/subject native PreGB and independent D32S8 copy support.";return;}
            var original=camera.GetComponent<EndfieldNativePreGB>();
            if(!source.TryBuild(original,out var hulls,out var stages,out var utility,out string reason))
            {source.LastStatus=reason;return;}
            product.execution.sourceId=source.GetInstanceID();product.execution.sourceFrameId=source.sourceFrame.GetInstanceID();
            product.execution.subjectId=source.subject.GetInstanceID();
            product.execution.sourceToWorld=source.sourceToWorld;
            product.execution.floorMesh=stages[1].mesh;product.execution.floorObjectToSource=stages[1].objectToSource;
            product.CameraInstanceId=normal.CameraInstanceId;product.FrameIndex=normal.FrameIndex;
            product.SubjectInstanceId=normal.SubjectInstanceId;product.Width=normal.Width;product.Height=normal.Height;
            product.DepthParameters=EndfieldPunctualVisibilityRendererFeature.DepthParameters(normal.CameraInputs.NearPlane,normal.CameraInputs.FarPlane,true);
            var depthDesc=normal.DepthStencil.GetDescriptor(graph);depthDesc.clearBuffer=false;
            depthDesc.name="Endfield source50-54 independent continuation D32S8";product.DepthStencil=graph.CreateTexture(depthDesc);
            TextureHandle Raw(string label)
            {
                var desc=normal.SelectedRawDepth.GetDescriptor(graph);desc.name=label;
                desc.clearBuffer=true;desc.clearColor=Color.clear;desc.filterMode=FilterMode.Point;
                return graph.CreateTexture(desc);
            }
            product.RawDepth=Raw("Endfield source58 point-copy raw R32 depth");
            var callback=source.TakeReadback();
            var before=callback!=null?Raw("Endfield source40-49 depth cutpoint"):TextureHandle.nullHandle;
            var afterHull=callback!=null?Raw("Endfield source50-52 depth cutpoint"):TextureHandle.nullHandle;
            using(var builder=graph.AddUnsafePass<CloneData>("Endfield preserve native PreGB D32S8 before source50-54",out var data))
            {
                data.source=normal.DepthStencil;data.destination=product.DepthStencil;
                builder.UseTexture(data.source,AccessFlags.Read);builder.UseTexture(data.destination,AccessFlags.WriteAll);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static(CloneData d,UnsafeGraphContext context)=>
                    CommandBufferHelpers.GetNativeCommandBuffer(context.cmd).CopyTexture((Texture)d.source,(Texture)d.destination));
            }
            if(callback!=null)RecordCopy(before,false,1);
            RecordReplay(false);
            if(callback!=null)RecordCopy(afterHull,false,2);
            RecordReplay(true);
            RecordCopy(product.RawDepth,true,4);
            RecordForwardBinding();
            if(callback!=null)
            {
                using var builder=graph.AddUnsafePass<ReadbackData>("Endfield source depth cutpoint raw readback",out var data);
                data.textures=new[]{before,afterHull,product.RawDepth};data.callback=callback;data.completed=product.execution;
                data.camera=product.CameraInstanceId;data.frame=product.FrameIndex;data.width=product.Width;data.height=product.Height;
                foreach(var texture in data.textures)builder.UseTexture(texture,AccessFlags.Read);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static(ReadbackData d,UnsafeGraphContext context)=>
                {
                    var command=CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);var completion=d.callback;
                    for(int i=0;i<d.textures.Length;i++)
                    {
                        var result=new EndfieldNativeRimDepth.Readback{label=i==0?"source-pregb-depth-r32":i==1?"source-hull-depth-r32":"source-final-depth-r32",
                            camera=d.camera,frame=d.frame,width=d.width,height=d.height};
                        if(!d.completed.published||(d.completed.copyBits&(1<<i))==0)
                        {result.error="Source depth sequence did not complete; cutpoint is unavailable.";completion(result);continue;}
                        command.RequestAsyncReadback((Texture)d.textures[i],0,request=>
                        {if(request.hasError)result.error="Native source-depth R32 readback failed.";else result.bytes=request.GetData<byte>().ToArray();completion(result);});
                    }
                });
            }

            void RecordReplay(bool stageOnly)
            {
                using var builder=graph.AddRasterRenderPass<ReplayData>(stageOnly?"Endfield original SphereOutside53 and CharFloorEffect54 depth":"Endfield original Hair50 Cloth51-52 hull depth",out var data);
                data.source=source;data.hulls=hulls;data.stages=stages;data.utility=utility;
                data.normals=normal.MaterialNormals;data.coverage=normal.Coverage;data.depth=product.DepthStencil;
                data.plan=normal.CameraInputs;data.normalsPublication=normal.MaterialNormalInputs;data.completed=product.execution;
                data.camera=product.CameraInstanceId;data.frame=product.FrameIndex;data.subject=product.SubjectInstanceId;
                data.sourceToWorld=source.sourceToWorld;data.stageOnly=stageOnly;
                builder.UseTexture(data.normals,AccessFlags.Read);builder.UseTexture(data.coverage,AccessFlags.Read);
                builder.SetRenderAttachmentDepth(data.depth,AccessFlags.ReadWrite);
                builder.AllowGlobalStateModification(true);builder.AllowPassCulling(false);
                builder.SetRenderFunc(static(ReplayData d,RasterGraphContext context)=>
                {
                    context.cmd.SetGlobalVector("_EndfieldRimDepthStageState",Vector4.zero);
                    try
                    {
                        if(!EndfieldNativeRimDepthProduct.MatchesOwner(d.completed,d.source,out var ownerReason))
                        {d.source.LastStatus=ownerReason;return;}
                        foreach(var hull in d.hulls)if(!hull.Matches()){d.source.LastStatus="Source hull inputs changed after recording.";return;}
                        foreach(var stage in d.stages)if(!stage.Matches()){d.source.LastStatus="Source stage inputs changed after recording.";return;}
                        if(!d.normalsPublication.TryGet(d.camera,d.frame,d.subject,out var frame))
                        {d.source.LastStatus="Source depth requires this graph's completed native PreGB projection.";return;}
                        if(context.GetTextureUVOrigin(in d.depth)!=frame.NormalOrigin||!d.plan.View.Equals(frame.RasterView))
                        {d.source.LastStatus="Source depth attachment origin/view differs from the native normal producer.";return;}
                        if(!EndfieldOutlineMaterialNormalInputs.TryBindProducer(in frame,d.camera,d.subject,in d.normals,in d.coverage,in context,out var bindReason)
                            ||!EndfieldOutlineCameraInputs.TryBind(in d.plan,d.camera,in d.normals,in context,out bindReason))
                        {d.source.LastStatus=bindReason;return;}
                        d.completed.frame=frame;
                        if(!d.stageOnly)
                        {
                            foreach(var hull in d.hulls)context.cmd.DrawRenderer(hull.renderer,hull.material,hull.submesh,hull.pass);
                            d.source.LastExecutedHullDrawCount=d.hulls.Length;d.completed.hullsComplete=true;return;
                        }
                        if(!d.completed.hullsComplete)
                        {d.source.LastStatus="Source stage cannot continue an incomplete source50-52 hull sequence.";return;}
                        var viewLinear=frame.RasterView;viewLinear.m03=viewLinear.m13=viewLinear.m23=0;
                        var basis=d.sourceToWorld;basis.m03=basis.m13=basis.m23=0;
                        var relativeVP=frame.RasterProjection*viewLinear*basis;
                        Vector3 cameraWorld=frame.RasterView.inverse.MultiplyPoint3x4(Vector3.zero);
                        Vector3 sourceCamera=d.sourceToWorld.inverse.MultiplyPoint3x4(cameraWorld);
                        context.cmd.SetGlobalMatrix("_EndfieldRimDepthStageRelativeVP",relativeVP);
                        context.cmd.SetGlobalVector("_EndfieldRimDepthSourceCameraOrigin",sourceCamera);
                        context.cmd.SetGlobalVector("_EndfieldRimDepthStageState",new Vector4(1,d.camera,d.frame,0));
                        foreach(var stage in d.stages)
                        {
                            context.cmd.SetGlobalMatrix("_EndfieldRimDepthSourceObjectToWorld",stage.objectToSource);
                            context.cmd.DrawMesh(stage.mesh,Matrix4x4.identity,d.utility,0,stage.pass);
                        }
                        d.source.LastExecutedStageDrawCount=d.stages.Length;d.completed.stagesComplete=true;
                    }
                    finally
                    {
                        context.cmd.SetGlobalVector("_EndfieldRimDepthStageState",Vector4.zero);
                        EndfieldOutlineMaterialNormalInputs.Reset(context.cmd);EndfieldOutlineCameraInputs.Reset(in context);
                    }
                });
            }
            void RecordCopy(TextureHandle destination,bool publish,int copyBit)
            {
                using var builder=graph.AddRasterRenderPass<CopyData>(publish?"Endfield original Blit58 PointClamp LOD0 depth snapshot":"Endfield source-depth intermediate PointClamp snapshot",out var data);
                data.source=product.DepthStencil;data.destination=destination;data.material=utility;
                data.pass=utility.FindPass("EndfieldNativeRimDepthCopy");data.width=product.Width;data.height=product.Height;
                data.publish=publish;data.owner=source;data.completed=product.execution;
                data.copyBit=copyBit;
                builder.UseTexture(data.source,AccessFlags.Read);builder.SetRenderAttachment(destination,0,AccessFlags.Write);
                builder.AllowGlobalStateModification(true);builder.AllowPassCulling(false);
                builder.SetRenderFunc(static(CopyData d,RasterGraphContext context)=>
                {
                    if(d.publish&&(!d.completed.stagesComplete||!EndfieldNativeRimDepthProduct.MatchesOwner(d.completed,d.owner,out _)))
                    {d.owner.LastStatus="Source58 cannot publish an incomplete or changed50-54 owner/frame/map sequence.";return;}
                    Texture sourceTexture=d.source,output=d.destination;
                    if(sourceTexture==null||output==null||sourceTexture.width!=d.width||sourceTexture.height!=d.height
                        ||output.width!=d.width||output.height!=d.height||context.GetTextureUVOrigin(in d.source)!=context.GetTextureUVOrigin(in d.destination))
                    {d.owner.LastStatus="Source depth-copy dimensions/origins differ.";return;}
                    context.cmd.SetGlobalTexture("_EndfieldRimDepthCopySource",d.source);
                    context.cmd.DrawProcedural(Matrix4x4.identity,d.material,d.pass,MeshTopology.Triangles,3,1);
                    d.completed.copyBits|=d.copyBit;
                    if(!d.publish)return;
                    d.completed.rawTextureId=output.GetInstanceID();d.completed.origin=context.GetTextureUVOrigin(in d.destination);
                    d.completed.depthTextureId=sourceTexture.GetInstanceID();d.completed.depthOrigin=context.GetTextureUVOrigin(in d.source);
                    d.completed.published=true;d.owner.LastExecutedCameraInstanceId=d.completed.frame.CameraId;
                    d.owner.LastExecutedFrame=d.completed.frame.FrameIndex;
                    d.owner.LastStatus="Native PreGB40-49 copy, original actor50-52 hulls, source Sphere53/Floor54 and raw point-copy58; current no-TAA skin/view adapter, not original captured pixels.";
                });
            }
            void RecordForwardBinding()
            {
                using var builder=graph.AddRasterRenderPass<ForwardData>("Endfield source58 opaque Hair Forward inputs",out var data);
                data.source=source;data.completed=product.execution;data.publication=normal.MaterialNormalInputs;
                data.raw=product.RawDepth;data.stencil=product.DepthStencil;data.normal=normal.MaterialNormals;data.coverage=normal.Coverage;
                data.camera=product.CameraInstanceId;data.frame=product.FrameIndex;data.subject=product.SubjectInstanceId;
                data.width=product.Width;data.height=product.Height;data.depthParameters=product.DepthParameters;
                data.sourceToWorld=source.sourceToWorld;data.diagnostic=source.forwardHairRimForDiagnostics;
                data.sampled=data.diagnostic==1?frameData.Get<UniversalResourceData>().cameraDepthTexture:data.raw;
                builder.UseTexture(data.raw,AccessFlags.Read);builder.UseTexture(data.stencil,AccessFlags.Read);builder.UseTexture(data.normal,AccessFlags.Read);builder.UseTexture(data.coverage,AccessFlags.Read);
                if(data.sampled.IsValid())
                {
                    if(data.sampled!=data.raw)builder.UseTexture(data.sampled,AccessFlags.Read);
                    builder.SetGlobalTextureAfterPass(data.sampled,Shader.PropertyToID("_EndfieldNativeHairRimDepth"));
                }
                builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static(ForwardData d,RasterGraphContext context)=>
                {
                    context.cmd.SetGlobalFloat("_EndfieldNativeHairRimValid",0);
                    d.source.LastForwardHairRimStatus="Source Hair Forward input rejected.";
                    if(d.diagnostic==2){d.source.LastForwardHairRimStatus="Forward source inputs explicitly disabled for diagnosis.";return;}
                    if(!d.source.isActiveAndEnabled||d.source.subject==null||d.source.subject.GetInstanceID()!=d.subject
                        ||d.source.sourceFrame==null||!d.source.sourceToWorld.Equals(d.sourceToWorld)
                        ||!d.source.sourceFrame.sourceToWorld.Equals(d.sourceToWorld)||!d.sampled.IsValid()
                        ||!d.publication.TryGet(d.camera,d.frame,d.subject,out var frame))return;
                    if(!EndfieldNativeRimDepthProduct.Matches(d.completed,in frame,in d.raw,in d.stencil,d.source,in context,out var reason))
                    {d.source.LastForwardHairRimStatus=reason;return;}
                    Texture sampled=d.sampled,normalTexture=d.normal,coverageTexture=d.coverage;
                    if(sampled==null||sampled.width!=d.width||sampled.height!=d.height
                        ||context.GetTextureUVOrigin(in d.sampled)!=frame.NormalOrigin
                        ||normalTexture==null||normalTexture.GetInstanceID()!=frame.NormalTextureId
                        ||coverageTexture==null||coverageTexture.GetInstanceID()!=frame.CoverageTextureId
                        ||context.GetTextureUVOrigin(in d.normal)!=frame.NormalOrigin
                        ||context.GetTextureUVOrigin(in d.coverage)!=frame.NormalOrigin)return;
                    context.cmd.SetGlobalMatrix("_EndfieldNativeHairRimSourceToWorld",d.sourceToWorld);
                    context.cmd.SetGlobalMatrix("_EndfieldNativeHairRimWorldToSource",d.sourceToWorld.inverse);
                    context.cmd.SetGlobalVector("_EndfieldNativeHairRimScreen",new Vector4(d.width,d.height,1f+1f/d.width,1f+1f/d.height));
                    context.cmd.SetGlobalVector("_EndfieldNativeHairRimZBufferParams",d.depthParameters);
                    context.cmd.SetGlobalFloat("_EndfieldNativeHairRimRadialEnabled",d.diagnostic==3?0:1);
                    context.cmd.SetGlobalFloat("_EndfieldNativeHairRimValid",1);
                    d.source.LastForwardHairRimStatus=d.diagnostic==0
                        ?"Same-graph source58 depth, native grid/map and palette-radial caller available."
                        :"Transient Forward Hair source-input diagnostic active.";
                });
            }
        }
    }
}
