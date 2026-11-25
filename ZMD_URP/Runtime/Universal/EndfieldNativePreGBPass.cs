using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Independent current-camera source-ordered actor PreGB product.
    /// Normals are preview-world XZY oct. Coverage means an audited material
    /// normal was written; it is not an original source GBuffer channel.</summary>
    public sealed class EndfieldNativePreGBProduct : ContextItem
    {
        public TextureHandle MaterialNormals { get; internal set; }
        public TextureHandle Coverage { get; internal set; }
        public TextureHandle SelectedRawDepth { get; internal set; }
        public TextureHandle Owner { get; internal set; }
        internal sealed class OwnerPublication
        {
            internal bool complete;
            internal EndfieldOutlineMaterialNormalInputs.Frame frame;
            internal int textureId;
            internal TextureUVOrigin origin;
            internal uint[] words;
        }
        internal OwnerPublication OwnerInputs {get;private set;}=new OwnerPublication();
        public TextureHandle DepthStencil { get; internal set; }
        public EndfieldOutlineCameraInputs.Frame CameraInputs { get; internal set; }
        public EndfieldOutlineMaterialNormalInputs.Publication MaterialNormalInputs { get; private set; }
            = new EndfieldOutlineMaterialNormalInputs.Publication();
        public int CameraInstanceId { get; internal set; }
        public int FrameIndex { get; internal set; }
        public int SubjectInstanceId { get; internal set; }
        public int Width { get; internal set; }
        public int Height { get; internal set; }
        public int SourceDrawCount { get; internal set; }
        public int AuditedNormalDrawCount { get; internal set; }
        public bool IsValid => MaterialNormals.IsValid()&&Coverage.IsValid()&&SelectedRawDepth.IsValid()&&Owner.IsValid()
            &&DepthStencil.IsValid()&&CameraInputs.IsValid;
        public override void Reset()
        {
            MaterialNormals=Coverage=SelectedRawDepth=Owner=DepthStencil=TextureHandle.nullHandle;
            CameraInputs=default;CameraInstanceId=FrameIndex=SubjectInstanceId=Width=Height=SourceDrawCount=AuditedNormalDrawCount=0;
            // Allocate for this graph recording; a previously recorded pass
            // must never observe a later camera's reset/publication object.
            MaterialNormalInputs=new EndfieldOutlineMaterialNormalInputs.Publication();
            OwnerInputs=new OwnerPublication();
        }
    }

    internal sealed class EndfieldNativePreGBPass : ScriptableRenderPass
    {
        sealed class Data
        {
            public EndfieldNativePreGB source;
            public EndfieldNativePreGB.Draw[] draws;
            public int camera,frame,mapped;
            public int subject;
            public TextureHandle normals,coverage,owner;
            public EndfieldNativePreGBProduct.OwnerPublication ownerInputs;
            public EndfieldOutlineCameraInputs.Frame plan;
            public EndfieldOutlineMaterialNormalInputs.Publication publication;
            public EndfieldNativePreGB.MatrixProbe probe;
            public BufferHandle probeBuffer;
        }
        sealed class ReadbackData
        {
            public TextureHandle[] textures;
            public int camera,frame,width,height;
            public System.Action<EndfieldNativePreGB.Readback> callback;
        }
        sealed class ProbeReadbackData
        {
            internal BufferHandle buffer;
            internal EndfieldNativePreGB.MatrixProbe probe;
            internal EndfieldOutlineMaterialNormalInputs.Publication publication;
            internal int camera,frame,subject;
        }
        internal EndfieldNativePreGBPass()
        {renderPassEvent=(RenderPassEvent)((int)RenderPassEvent.AfterRenderingPrePasses+2);}

        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData)
        {
            var product=frameData.GetOrCreate<EndfieldNativePreGBProduct>();product.Reset();
            var cameraData=frameData.Get<UniversalCameraData>();
            var camera=cameraData.camera;
            var source=camera!=null?camera.GetComponent<EndfieldNativePreGB>():null;
            if(source==null)return;
            source.LastExecutedDrawCount=source.LastMappedNormalDrawCount=0;
            source.LastMaterialNormalFrame=default;
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||!SystemInfo.usesReversedZBuffer
                ||SystemInfo.supportedRenderTargetCount<4
                // This pass writes the R10 attachment. Unity6000.3 reports
                // Sample=false for this render-target format, while the native
                // RT -> Texture2D.Load/Point probe preserves all RGBA channels.
                // Require its actual writer usage; never swap to A2R10G10B10.
                ||!SystemInfo.IsFormatSupported(GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormatUsage.Render)
                ||!Supported(GraphicsFormat.R8_UNorm)||!Supported(GraphicsFormat.R32_SFloat))
            {source.LastStatus="Native PreGB requires the audited D3D11 reversed-Z four-MRT formats.";return;}
            if(!source.TryBuild(cameraData,out var draws,out var cameraInputs,out string reason))
            {source.LastStatus=reason;return;}
            var geometry=frameData.GetOrCreate<EndfieldCharacterReceiverProduct>();
            if(!geometry.IsValid||geometry.CameraInstanceId!=camera.GetInstanceID()
                ||geometry.Width!=cameraInputs.Width||geometry.Height!=cameraInputs.Height)
            {source.LastStatus="Require this camera's existing receiver grid; its textures/depth remain independent.";return;}

            // Deliberately match the existing receiver pixel grid, while using
            // the original R10 material-normal format and independent validity.
            var normalDesc=geometry.Normals.GetDescriptor(graph);
            normalDesc.name="Endfield native PreGB material normal";normalDesc.clearBuffer=true;normalDesc.clearColor=Color.clear;
            normalDesc.format=GraphicsFormat.A2B10G10R10_UNormPack32;normalDesc.filterMode=FilterMode.Point;
            product.MaterialNormals=graph.CreateTexture(normalDesc);
            var coverageDesc=normalDesc;coverageDesc.name="Endfield native PreGB audited normal coverage";coverageDesc.format=GraphicsFormat.R8_UNorm;
            product.Coverage=graph.CreateTexture(coverageDesc);
            var rawDesc=normalDesc;rawDesc.name="Endfield native PreGB selected raw depth";rawDesc.format=GraphicsFormat.R32_SFloat;
            product.SelectedRawDepth=graph.CreateTexture(rawDesc);
            var ownerDesc=normalDesc;ownerDesc.name="Endfield source PreGB owner R10 word";
            product.Owner=graph.CreateTexture(ownerDesc);
            var depthDesc=geometry.DepthStencil.GetDescriptor(graph);
            depthDesc.name="Endfield source-ordered PreGB independent D32S8";depthDesc.clearBuffer=true;
            // Source all three captures explicitly clear Depth0/Stencil0 just
            // before Eye PreGB. Never copy the old geometric receiver DSV.
            product.DepthStencil=graph.CreateTexture(depthDesc);
            product.CameraInputs=cameraInputs;product.CameraInstanceId=camera.GetInstanceID();product.FrameIndex=Time.frameCount;
            product.SubjectInstanceId=source.subject.GetInstanceID();product.Width=cameraInputs.Width;product.Height=cameraInputs.Height;
            product.SourceDrawCount=draws.Length;int mapped=0;foreach(var draw in draws)if(draw.normalMode>0)mapped++;
            product.AuditedNormalDrawCount=mapped;
            var matrixProbe=source.TakeMatrixProbe();
            var probeBuffer=matrixProbe!=null?graph.CreateBuffer(new BufferDesc(24,16)
                {name="Endfield actual PreGB producer matrix observation"}):BufferHandle.nullHandle;
            using(var builder=graph.AddRasterRenderPass<Data>("Endfield original actor PreGB material-normal sequence",out var data))
            {
                data.source=source;data.draws=draws;data.camera=product.CameraInstanceId;data.frame=product.FrameIndex;data.mapped=mapped;
                data.subject=product.SubjectInstanceId;data.normals=product.MaterialNormals;data.coverage=product.Coverage;
                data.owner=product.Owner;data.ownerInputs=product.OwnerInputs;
                data.plan=cameraInputs;data.publication=product.MaterialNormalInputs;
                data.probe=matrixProbe;data.probeBuffer=probeBuffer;
                if(matrixProbe!=null)builder.UseBufferRandomAccess(probeBuffer,4,AccessFlags.Write);
                builder.SetRenderAttachment(product.MaterialNormals,0,AccessFlags.Write);
                builder.SetRenderAttachment(product.Coverage,1,AccessFlags.Write);
                builder.SetRenderAttachment(product.SelectedRawDepth,2,AccessFlags.Write);
                builder.SetRenderAttachment(product.Owner,3,AccessFlags.Write);
                builder.SetRenderAttachmentDepth(product.DepthStencil,AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static(Data d,RasterGraphContext context)=>
                {
                    foreach(var draw in d.draws)
                        if(!draw.MatchesMaterial())
                        {d.source.LastStatus="PreGB material changed after recording; cleared native coverage is retained.";return;}
                    if(!EndfieldOutlineMaterialNormalInputs.TryCreateAtProducer(in d.plan,d.subject,
                        in d.normals,in d.coverage,in context,out var inputFrame,out var reason)
                        ||!EndfieldOutlineMaterialNormalInputs.TryBindProducer(in inputFrame,d.camera,d.subject,
                            in d.normals,in d.coverage,in context,out reason))
                    {d.source.LastStatus=reason;return;}
                    try
                    {
                        foreach(var draw in d.draws)
                        {
                            context.cmd.SetGlobalInteger("_EndfieldNativePreGBOwnerPacked",unchecked((int)draw.packedOwner));
                            context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.pass);
                        }
                        if(d.probe!=null)
                        {
                            context.cmd.SetGlobalBuffer("_EndfieldNativePreGBMatrixProbe",(GraphicsBuffer)d.probeBuffer);
                            context.cmd.SetGlobalVector("_EndfieldNativePreGBProbeCarrier",d.probe.carrier);
                            context.cmd.SetGlobalVector("_EndfieldNativePreGBProbePixel",Vector4.zero);
                            context.cmd.DrawProcedural(Matrix4x4.identity,d.probe.material,0,MeshTopology.Triangles,3,1);
                        }
                        d.publication.Publish(in inputFrame);
                        Texture ownerTexture=d.owner;
                        if(ownerTexture!=null&&ownerTexture.graphicsFormat==GraphicsFormat.A2B10G10R10_UNormPack32
                            &&ownerTexture.width==inputFrame.Width&&ownerTexture.height==inputFrame.Height
                            &&context.GetTextureUVOrigin(in d.owner)==inputFrame.NormalOrigin)
                        {
                            var words=new uint[d.draws.Length];for(int i=0;i<words.Length;i++)words[i]=d.draws[i].packedOwner;
                            d.ownerInputs.frame=inputFrame;d.ownerInputs.textureId=ownerTexture.GetInstanceID();
                            d.ownerInputs.origin=context.GetTextureUVOrigin(in d.owner);d.ownerInputs.words=words;d.ownerInputs.complete=true;
                        }
                        d.source.LastMaterialNormalFrame=inputFrame;
                    }
                    finally
                    {
                        context.cmd.SetGlobalInteger("_EndfieldNativePreGBOwnerPacked",0);
                        EndfieldOutlineMaterialNormalInputs.Reset(context.cmd);
                    }
                    d.source.LastExecutedCameraInstanceId=d.camera;d.source.LastExecutedFrame=d.frame;
                    d.source.LastExecutedDrawCount=d.draws.Length;d.source.LastMappedNormalDrawCount=d.mapped;
                    d.source.LastStatus="Original actor PreGB order/depth/stencil with audited mapped normals. Coverage0 marks unimplemented normals/background; no source full-frame claim.";
                });
            }
            if(matrixProbe!=null)
            {
                using var builder=graph.AddUnsafePass<ProbeReadbackData>("Endfield same-producer matrix observation readback",out var data);
                data.buffer=probeBuffer;data.probe=matrixProbe;data.publication=product.MaterialNormalInputs;
                data.camera=product.CameraInstanceId;data.frame=product.FrameIndex;data.subject=product.SubjectInstanceId;
                builder.UseBuffer(probeBuffer,AccessFlags.Read);builder.AllowPassCulling(false);
                builder.SetRenderFunc(static(ProbeReadbackData d,UnsafeGraphContext context)=>
                {
                    var result=new EndfieldNativePreGB.MatrixProbeReadback();
                    if(!d.publication.TryGet(d.camera,d.frame,d.subject,out var completed))
                    {result.error="This graph's native producer did not complete; matrix probe is unavailable.";d.probe.callback(result);return;}
                    result.frame=completed;
                    // PassData is pooled after graph execution. Freeze the
                    // delegate before an asynchronous callback can outlive it.
                    var completion=d.probe.callback;
                    CommandBufferHelpers.GetNativeCommandBuffer(context.cmd).RequestAsyncReadback((GraphicsBuffer)d.buffer,request=>
                    {
                        if(request.hasError)result.error="Actual producer matrix GPU readback failed.";
                        else result.values=request.GetData<Vector4>().ToArray();
                        completion(result);
                    });
                });
            }
            var callback=source.TakeReadback();
            if(callback!=null)
            {
                using var builder=graph.AddUnsafePass<ReadbackData>("Endfield raw native PreGB readback",out var data);
                data.textures=new[]{product.MaterialNormals,product.Coverage,product.SelectedRawDepth,geometry.Normals,geometry.RawDepth};
                data.callback=callback;data.camera=product.CameraInstanceId;data.frame=product.FrameIndex;data.width=product.Width;data.height=product.Height;
                foreach(var texture in data.textures)builder.UseTexture(texture,AccessFlags.Read);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static(ReadbackData d,UnsafeGraphContext context)=>
                {
                    var cmd=CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                    for(int index=0;index<d.textures.Length;index++)
                    {
                        var result=new EndfieldNativePreGB.Readback{label=index==0?"native-normal-r10":index==1?"native-coverage-r8":index==2?"native-selected-depth-r32":index==3?"geometric-normal-r10":"geometric-depth-r32",
                            camera=d.camera,frame=d.frame,width=d.width,height=d.height};
                        var completion=d.callback;
                        cmd.RequestAsyncReadback((Texture)d.textures[index],0,request=>
                        {
                            if(request.hasError)result.error="Native PreGB raw GPU readback failed.";
                            else result.data=request.GetData<byte>().ToArray();
                            completion(result);
                        });
                    }
                });
            }
        }
        static bool Supported(GraphicsFormat format)=>SystemInfo.IsFormatSupported(format,GraphicsFormatUsage.Render)
            &&SystemInfo.IsFormatSupported(format,GraphicsFormatUsage.Sample);
    }
}
