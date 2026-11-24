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
        public TextureHandle DepthStencil { get; internal set; }
        public EndfieldOutlineCameraInputs.Frame CameraInputs { get; internal set; }
        public int CameraInstanceId { get; internal set; }
        public int FrameIndex { get; internal set; }
        public int SubjectInstanceId { get; internal set; }
        public int Width { get; internal set; }
        public int Height { get; internal set; }
        public int SourceDrawCount { get; internal set; }
        public int AuditedNormalDrawCount { get; internal set; }
        public bool IsValid => MaterialNormals.IsValid()&&Coverage.IsValid()&&SelectedRawDepth.IsValid()
            &&DepthStencil.IsValid()&&CameraInputs.IsValid;
        public override void Reset()
        {
            MaterialNormals=Coverage=SelectedRawDepth=DepthStencil=TextureHandle.nullHandle;
            CameraInputs=default;CameraInstanceId=FrameIndex=SubjectInstanceId=Width=Height=SourceDrawCount=AuditedNormalDrawCount=0;
        }
    }

    internal sealed class EndfieldNativePreGBPass : ScriptableRenderPass
    {
        sealed class Data
        {
            public EndfieldNativePreGB source;
            public EndfieldNativePreGB.Draw[] draws;
            public int camera,frame,mapped;
        }
        sealed class ReadbackData
        {
            public TextureHandle[] textures;
            public int camera,frame,width,height;
            public System.Action<EndfieldNativePreGB.Readback> callback;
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
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||!SystemInfo.usesReversedZBuffer
                ||SystemInfo.supportedRenderTargetCount<3
                // This pass writes the R10 attachment. Unity6000.3 reports
                // Sample=false for this render-target format, while the native
                // RT -> Texture2D.Load/Point probe preserves all RGBA channels.
                // Require its actual writer usage; never swap to A2R10G10B10.
                ||!SystemInfo.IsFormatSupported(GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormatUsage.Render)
                ||!Supported(GraphicsFormat.R8_UNorm)||!Supported(GraphicsFormat.R32_SFloat))
            {source.LastStatus="Native PreGB requires the audited D3D11 reversed-Z three-MRT formats.";return;}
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
            var depthDesc=geometry.DepthStencil.GetDescriptor(graph);
            depthDesc.name="Endfield source-ordered PreGB independent D32S8";depthDesc.clearBuffer=true;
            // Source all three captures explicitly clear Depth0/Stencil0 just
            // before Eye PreGB. Never copy the old geometric receiver DSV.
            product.DepthStencil=graph.CreateTexture(depthDesc);
            product.CameraInputs=cameraInputs;product.CameraInstanceId=camera.GetInstanceID();product.FrameIndex=Time.frameCount;
            product.SubjectInstanceId=source.subject.GetInstanceID();product.Width=cameraInputs.Width;product.Height=cameraInputs.Height;
            product.SourceDrawCount=draws.Length;int mapped=0;foreach(var draw in draws)if(draw.normalMode>0)mapped++;
            product.AuditedNormalDrawCount=mapped;
            using(var builder=graph.AddRasterRenderPass<Data>("Endfield original actor PreGB material-normal sequence",out var data))
            {
                data.source=source;data.draws=draws;data.camera=product.CameraInstanceId;data.frame=product.FrameIndex;data.mapped=mapped;
                builder.SetRenderAttachment(product.MaterialNormals,0,AccessFlags.Write);
                builder.SetRenderAttachment(product.Coverage,1,AccessFlags.Write);
                builder.SetRenderAttachment(product.SelectedRawDepth,2,AccessFlags.Write);
                builder.SetRenderAttachmentDepth(product.DepthStencil,AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static(Data d,RasterGraphContext context)=>
                {
                    foreach(var draw in d.draws)
                        if(!draw.MatchesMaterial())
                        {d.source.LastStatus="PreGB material changed after recording; cleared native coverage is retained.";return;}
                    foreach(var draw in d.draws)context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.pass);
                    d.source.LastExecutedCameraInstanceId=d.camera;d.source.LastExecutedFrame=d.frame;
                    d.source.LastExecutedDrawCount=d.draws.Length;d.source.LastMappedNormalDrawCount=d.mapped;
                    d.source.LastStatus="Original actor PreGB order/depth/stencil with audited mapped normals. Coverage0 marks unimplemented normals/background; no source full-frame claim.";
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
