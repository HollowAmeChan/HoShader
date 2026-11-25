using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    // One graph's validation publication, never component Last* state. The
    // Raster validator observes origins; the Unsafe draw consumes its result.
    internal static class EndfieldNativeRoleReceiverInputs
    {
        internal sealed class Completion
        {
            internal bool complete,validated;
            internal string reason="Native Role inputs have not completed.";
            internal float[] transform;
            internal int normalId,ownerId,depthId,stencilId;
        }
        sealed class ValidateData
        {
            internal EndfieldNativeRoleReceiver source;
            internal EndfieldNativePreGB nativeSource;
            internal EndfieldNativeRimDepth depthSource;
            internal EndfieldCharacterShadow shadow;
            internal EndfieldNativePreGBProduct.OwnerPublication ownerInputs;
            internal EndfieldOutlineMaterialNormalInputs.Publication normals;
            internal EndfieldNativeRimDepthProduct.Completion depthInputs;
            internal TextureHandle normal,coverage,owner,raw,stencil,selectedNormal,selectedDepth;
            internal int camera,frame,subject,width,height;
            internal Matrix4x4 sourceToWorld;
            internal float[] transform;
            internal Completion completion;
        }
        sealed class DrawData
        {
            internal EndfieldNativeRoleReceiver source;
            internal EndfieldCharacterShadow.Frame frame;
            internal Completion completion;
            internal TextureHandle normal,owner,depth,stencil,atlas,output;
            internal Material material;
            internal ComputeBuffer[] constants;
            internal int width,height;
        }
        sealed class ReadbackData
        {
            internal TextureHandle[] textures;
            internal Completion completion;
            internal Action<EndfieldNativeRoleReceiver.Readback> callback;
            internal int camera,frame,width,height;
        }
        internal static TextureHandle Record(RenderGraph graph,ContextContainer frameData,Camera camera,
            EndfieldNativeRoleReceiver source,EndfieldCharacterShadow.Frame frame,TextureHandle atlas,
            TextureHandle geometricNormal,int width,int height,Material material,ComputeBuffer[] constants,
            out Completion completion)
        {
            completion=new Completion();source.LastPublished=false;
            var completed=completion;
            var normal=frameData.GetOrCreate<EndfieldNativePreGBProduct>();
            var depth=frameData.GetOrCreate<EndfieldNativeRimDepthProduct>();
            var nativeSource=camera.GetComponent<EndfieldNativePreGB>();var depthSource=camera.GetComponent<EndfieldNativeRimDepth>();
            bool ready=source.TryBuild(nativeSource,depthSource,frame.source,out var reason)
                &&normal.IsValid&&depth.IsValid&&normal.CameraInstanceId==camera.GetInstanceID()
                &&normal.FrameIndex==Time.frameCount&&normal.SubjectInstanceId==source.subject.GetInstanceID()
                &&normal.SourceDrawCount==10&&normal.AuditedNormalDrawCount==10&&normal.Width==width&&normal.Height==height
                &&depth.CameraInstanceId==normal.CameraInstanceId&&depth.FrameIndex==normal.FrameIndex
                &&depth.SubjectInstanceId==normal.SubjectInstanceId&&depth.Width==width&&depth.Height==height;
            var output=graph.CreateTexture(new TextureDesc(width,height){name="Endfield source74 mapped-normal owner258 Role RG",
                format=GraphicsFormat.R8G8_UNorm,clearBuffer=true,clearColor=Color.white,filterMode=FilterMode.Point,msaaSamples=MSAASamples.None});
            var selectedNormal=source.inputsForDiagnostics==1?geometricNormal:normal.MaterialNormals;
            var selectedDepth=source.inputsForDiagnostics==2?normal.SelectedRawDepth:depth.RawDepth;
            if(ready)
            {
                using var builder=graph.AddRasterRenderPass<ValidateData>("Endfield qualify same-producer source74 receiver resources",out var data);
                data.source=source;data.nativeSource=nativeSource;data.depthSource=depthSource;data.shadow=frame.source;
                data.ownerInputs=normal.OwnerInputs;data.normals=normal.MaterialNormalInputs;data.depthInputs=depth.execution;
                data.normal=normal.MaterialNormals;data.coverage=normal.Coverage;data.owner=normal.Owner;
                data.raw=depth.RawDepth;data.stencil=depth.DepthStencil;data.selectedNormal=selectedNormal;data.selectedDepth=selectedDepth;
                data.camera=normal.CameraInstanceId;data.frame=normal.FrameIndex;data.subject=normal.SubjectInstanceId;data.width=width;data.height=height;
                data.sourceToWorld=source.sourceToWorld;data.transform=frame.transformConstants;data.completion=completed;
                foreach(var texture in new[]{data.normal,data.coverage,data.owner,data.raw,data.stencil,data.selectedNormal,data.selectedDepth})builder.UseTexture(texture,AccessFlags.Read);
                builder.AllowPassCulling(false);
                // This ordered CPU publication is consumed by the following
                // Unsafe pass. Keep it a graph synchronization point.
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static(ValidateData d,RasterGraphContext context)=>
                {
                    var result=d.completion;
                    if(!d.source.sourceToWorld.Equals(d.sourceToWorld))
                    {result.reason="Native Role source map changed after recording.";return;}
                    if(!d.source.TryBuild(d.nativeSource,d.depthSource,d.shadow,out result.reason))return;
                    if(!d.normals.TryGet(d.camera,d.frame,d.subject,out var normal))
                    {result.reason="Native Role requires this graph's completed mapped-normal producer.";return;}
                    if(!EndfieldNativeRimDepthProduct.Matches(d.depthInputs,in normal,in d.raw,in d.stencil,d.depthSource,in context,out result.reason))return;
                    var owner=d.ownerInputs;
                    if(owner==null||!owner.complete||owner.words?.Length!=10||owner.frame.CameraId!=normal.CameraId
                        ||owner.frame.FrameIndex!=normal.FrameIndex||owner.frame.SubjectId!=normal.SubjectId
                        ||owner.frame.NormalTextureId!=normal.NormalTextureId||owner.frame.CoverageTextureId!=normal.CoverageTextureId
                        ||!owner.frame.RasterVP.Equals(normal.RasterVP)||owner.origin!=normal.NormalOrigin)
                    {result.reason="Native owner publication belongs to a different/incomplete PreGB producer.";return;}
                    foreach(uint word in owner.words)if(word!=258){result.reason="Native owner raster did not use source258 on all ten draws.";return;}
                    if(!Match(d.normal,GraphicsFormat.A2B10G10R10_UNormPack32,normal.NormalTextureId)
                        ||!Match(d.coverage,GraphicsFormat.R8_UNorm,normal.CoverageTextureId)
                        ||!Match(d.owner,GraphicsFormat.A2B10G10R10_UNormPack32,owner.textureId)
                        ||!Match(d.raw,GraphicsFormat.R32_SFloat,d.depthInputs.rawTextureId)
                        ||!Match(d.stencil,GraphicsFormat.D32_SFloat_S8_UInt,d.depthInputs.depthTextureId)
                        ||d.depthInputs.depthOrigin!=normal.NormalOrigin
                        ||!Match(d.selectedNormal,GraphicsFormat.A2B10G10R10_UNormPack32,0)
                        ||!Match(d.selectedDepth,GraphicsFormat.R32_SFloat,0))return;
                    Matrix4x4 inverse=normal.RasterVP.inverse;
                    inverse.SetColumn(3,inverse.GetColumn(3)+inverse.GetColumn(0)/d.width-inverse.GetColumn(1)/d.height);
                    result.transform=(float[])d.transform.Clone();
                    for(int column=0;column<4;column++)for(int row=0;row<4;row++)result.transform[(24+column)*4+row]=inverse[row,column];
                    Texture n=d.selectedNormal,o=d.owner,z=d.selectedDepth,s=d.stencil;
                    result.normalId=n.GetInstanceID();result.ownerId=o.GetInstanceID();result.depthId=z.GetInstanceID();result.stencilId=s.GetInstanceID();
                    result.validated=true;result.reason="Completed source74 receiver inputs: mapped normal, owner258, source58 and final source stencil; current noTAA/role0 registry.";

                    bool Match(TextureHandle handle,GraphicsFormat format,int expectedId)
                    {
                        Texture texture=handle;
                        bool match=texture!=null&&(expectedId==0||texture.GetInstanceID()==expectedId)
                            &&texture.width==d.width&&texture.height==d.height&&texture.dimension==TextureDimension.Tex2D
                            &&(format==GraphicsFormat.D32_SFloat_S8_UInt?texture is RenderTexture rt&&rt.depthStencilFormat==format:texture.graphicsFormat==format)
                            &&(!(texture is RenderTexture render)||render.antiAliasing==1)
                            &&context.GetTextureUVOrigin(in handle)==normal.NormalOrigin;
                        if(!match)result.reason="Native Role resource identity/format/grid/origin differs from its source producer.";
                        return match;
                    }
                });
            }
            else completed.reason=string.IsNullOrEmpty(reason)?"Current source74 native receiver products are missing or mismatched.":reason;
            using(var builder=graph.AddUnsafePass<DrawData>("Endfield source74 Role resolve on native actor inputs",out var data))
            {
                data.source=source;data.frame=frame;data.completion=completed;data.material=material;data.constants=constants;
                data.normal=selectedNormal;data.owner=normal.Owner;data.depth=selectedDepth;data.stencil=depth.DepthStencil;
                data.atlas=atlas;data.output=output;data.width=width;data.height=height;
                builder.UseTexture(output,AccessFlags.WriteAll);builder.UseTexture(atlas,AccessFlags.Read);
                if(ready)foreach(var texture in new[]{data.normal,data.owner,data.depth,data.stencil})builder.UseTexture(texture,AccessFlags.Read);
                builder.SetGlobalTextureAfterPass(output,EndfieldExternalInputs.NativeShadowMask);
                builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static(DrawData d,UnsafeGraphContext context)=>
                {
                    var command=CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                    command.SetGlobalFloat(EndfieldExternalInputs.NativeShadowMaskValid,0);
                    command.SetRenderTarget(d.output);command.ClearRenderTarget(false,true,Color.white);
                    d.source.LastPublished=false;d.frame.source.LastRoleMaskValid=false;
                    d.source.LastStatus=d.completion.reason;
                    if(!d.completion.validated)return;
                    Texture n=d.normal,o=d.owner,z=d.depth,s=d.stencil;
                    if(n==null||o==null||z==null||s==null||n.GetInstanceID()!=d.completion.normalId
                        ||o.GetInstanceID()!=d.completion.ownerId||z.GetInstanceID()!=d.completion.depthId||s.GetInstanceID()!=d.completion.stencilId)return;
                    command.SetBufferData(d.constants[0],d.completion.transform);
                    command.SetBufferData(d.constants[1],d.frame.globalConstants);command.SetBufferData(d.constants[2],d.frame.shadowConstants);
                    command.SetGlobalTexture("_EFRR_Depth",d.depth);command.SetGlobalTexture("_EFRR_Normal",d.normal);
                    command.SetGlobalTexture("_EFRR_Owner",d.owner);command.SetGlobalTexture("_EFRR_Atlas",d.atlas);
                    command.SetRenderTarget(d.output,d.stencil);command.SetViewport(new Rect(0,0,d.width,d.height));
                    command.DrawProcedural(Matrix4x4.identity,d.material,1,MeshTopology.Triangles,3,1);
                    command.SetGlobalFloat(EndfieldExternalInputs.NativeShadowMaskValid,1);
                    d.completion.complete=true;d.source.LastPublished=true;d.frame.source.LastRoleMaskValid=true;
                });
            }
            var callback=source.TakeReadbacks();
            if(callback!=null)
            {
                using var builder=graph.AddUnsafePass<ReadbackData>("Endfield raw source74 receiver readbacks",out var data);
                data.textures=ready?new[]{selectedNormal,normal.Owner,selectedDepth,output}:new[]{output};
                data.callback=callback;data.completion=completed;data.camera=camera.GetInstanceID();data.frame=Time.frameCount;data.width=width;data.height=height;
                foreach(var texture in data.textures)builder.UseTexture(texture,AccessFlags.Read);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static(ReadbackData d,UnsafeGraphContext context)=>
                {
                    var command=CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);var callback=d.callback;
                    string[] labels={"source-role-normal-r10","source-role-owner-r10","source-role-depth-r32","source-role-mask-rg8"};
                    for(int i=0;i<d.textures.Length;i++)
                    {
                        var result=new EndfieldNativeRoleReceiver.Readback{label=d.textures.Length==1?labels[3]:labels[i],
                            camera=d.camera,frame=d.frame,width=d.width,height=d.height};
                        if(!d.completion.complete){result.error=d.completion.reason;callback(result);continue;}
                        command.RequestAsyncReadback((Texture)d.textures[i],0,request=>
                        {if(request.hasError)result.error="Native Role raw readback failed.";else result.bytes=request.GetData<byte>().ToArray();callback(result);});
                    }
                });
            }
            return output;
        }
    }
}
