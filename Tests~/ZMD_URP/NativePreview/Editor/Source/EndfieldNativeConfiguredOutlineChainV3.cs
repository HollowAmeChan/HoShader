using System;
using System.IO;
using System.Linq;
using HoShader.ZMD.Research;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using HoShader.ZMDURP.ResearchAnimatedConfiguredGpuStagesV2;
using HoShader.ZMDURP.ResearchAnimatedPipelineV2;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Source=HoShader.ZMD.Research.EndfieldNativeMissingPrebufferCandidateV1;

namespace HoShader.ZMDURP.ResearchAnimatedOutlinesV3
{
    /// <summary>Small ordered outline owner for the exact existing5MRT/fullDS.
    /// Root must retain this owner until its real final-reader GPU barrier.
    /// The optional observer queues snapshots; it must not execute commands.</summary>
    public sealed class EndfieldNativeConfiguredOutlineChainV3:IDisposable
    {
        [Serializable] sealed class Manifest { public string schema;public NativeOutlineDefinitionV3[] rows; }
        readonly Source[] draws=new Source[3];readonly NativeOutlineDefinitionV3[] definitions;readonly string[] rendererNames;
        NativeConfiguredOutlineFrozenV3 active;bool disposed;
        public bool IsGpuUsePending=>active!=null;
        public string Qualification=>"Controlled Unity invert=true corresponds to original native FrontCCW=false in the exact per-draw gate; alpha s0 filter20 matches. Original live state/image descriptors are not recovered.";
        public EndfieldNativeConfiguredOutlineChainV3(Source.FileId manifest,Shader[] exactShaders,Texture[][] originalPsTextures,Texture[][] originalVsTextures,string[] exact45_48_49RendererNames)
        {
            if(exactShaders?.Length!=3||originalPsTextures?.Length!=3||originalVsTextures?.Length!=3||exact45_48_49RendererNames?.Length!=3)throw new ArgumentException("All three original outline programs, explicit textures and45/48/49 renderer mappings required.");
            var own=new NativeOutlineFileV3{path=manifest.path,sha256=manifest.sha256,bytes=manifest.bytes};byte[] bytes=File.ReadAllBytes(own.path);
            if(bytes.Length!=own.bytes||EndfieldNativeSameCameraPacketV2.Hash(bytes)!=own.sha256)throw new InvalidDataException("Original outline manifest changed.");
            var parsed=JsonUtility.FromJson<Manifest>(System.Text.Encoding.UTF8.GetString(bytes));
            if(parsed?.schema!="endfield-native-missing-prebuffer-candidate-v1"||parsed.rows==null)throw new InvalidDataException("Exact original outline manifest required.");
            definitions=new[]{50,51,52}.Select(e=>parsed.rows.Single(r=>r.@event==e)).ToArray();rendererNames=(string[])exact45_48_49RendererNames.Clone();
            try{for(int i=0;i<3;i++)draws[i]=new Source(manifest,50+i,exactShaders[i],CullMode.Front,originalPsTextures[i],originalVsTextures[i]);}catch{Dispose();throw;}
        }
        public NativeConfiguredOutlineFrozenV3 Freeze(NativeImmutableFrameV1 frame,NativeConfiguredImmutableFrameV2 configured,NativeConfiguredStageCameraRowsV2 camera,byte[] currentAndPreviousPalette)
        {Alive();if(active!=null)throw new InvalidOperationException("Previous outline GPU use must complete before Freeze.");return new NativeConfiguredOutlineFrozenV3(frame,configured,camera,definitions,rendererNames,currentAndPreviousPalette);}
        public void Record(CommandBuffer cmd,NativeConfiguredOutlineFrozenV3 frozen,RenderTexture[] colors,RenderTexture fullDepthStencil,bool explicitInvertCulling,NativeGpuFrameStampV1 expected,Action<CommandBuffer,int,RenderTexture[],RenderTexture> observeBoundary=null)
        {
            Alive();if(cmd==null||frozen==null||active!=null||!explicitInvertCulling)throw new InvalidOperationException("One actual current outline chain, with exact calibrated invert=true, required.");frozen.Stamp.Require(expected);
            var formats=new[]{GraphicsFormat.B10G11R11_UFloatPack32,GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormat.R8G8B8A8_SRGB};
            if(colors?.Length!=5||colors.Where((t,i)=>t==null||!t.IsCreated()||t.width!=2560||t.height!=1600||t.graphicsFormat!=formats[i]||t.antiAliasing!=1).Any()||fullDepthStencil==null||!fullDepthStencil.IsCreated()||fullDepthStencil.width!=2560||fullDepthStencil.height!=1600||fullDepthStencil.depthStencilFormat!=GraphicsFormat.D32_SFloat_S8_UInt||fullDepthStencil.stencilFormat!=GraphicsFormat.R8_UInt||fullDepthStencil.antiAliasing!=1)throw new InvalidDataException("The current exact5MRT/fullD32S8 targets must be shared, without replacement or clear.");
            byte[] palette=frozen.CopyPalette();var cb=Enumerable.Range(0,3).Select(frozen.CopyDrawConstants).ToArray();
            for(int i=0;i<3;i++)if(cb[i].Length!=draws[i].Contract.constants.Length||cb[i].Where((b,c)=>b.Length!=draws[i].Contract.constants[c].capturedBytes).Any())throw new InvalidDataException("All original dynamic outline constant extents must validate before upload.");
            // Retain before any upload/append: a partially recorded fault stream
            // must still execute or be held until its actual owner barrier.
            active=frozen;for(int i=0;i<3;i++)draws[i].UploadSourcePose(cb[i],palette);
            cmd.SetRenderTarget(colors.Select(t=>new RenderTargetIdentifier(t)).ToArray(),fullDepthStencil);cmd.SetViewport(new Rect(0,0,2560,1600));cmd.SetInvertCulling(true);cmd.EnableScissorRect(new Rect(0,0,2560,1600));
            observeBoundary?.Invoke(cmd,49,colors,fullDepthStencil);
            for(int i=0;i<3;i++){draws[i].Record(cmd);observeBoundary?.Invoke(cmd,50+i,colors,fullDepthStencil);}
            cmd.SetInvertCulling(false);cmd.DisableScissorRect();
        }
        public void AcknowledgeGpuCompletion(NativeGpuFrameStampV1 expected)
        {Alive();if(active==null)throw new InvalidOperationException("No pending original outline owner.");active.Stamp.Require(expected);active=null;}
        void Alive(){if(disposed)throw new ObjectDisposedException(GetType().Name);}
        public void Dispose(){if(disposed)return;if(active!=null)throw new InvalidOperationException("Retain original outline buffers until actual final GPU completion.");foreach(var d in draws)d?.Dispose();disposed=true;}
    }
}
