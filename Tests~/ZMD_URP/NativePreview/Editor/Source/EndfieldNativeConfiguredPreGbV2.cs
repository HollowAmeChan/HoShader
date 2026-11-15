using System;
using System.IO;
using System.Linq;
using HoShader.ZMD.Research;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using HoShader.ZMDURP.ResearchAnimatedPipelineV2;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using FileId=HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.FileId;
using Row=HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.Row;

namespace HoShader.ZMDURP.ResearchAnimatedConfiguredGpuStagesV2
{
    public sealed class NativeConfiguredPreGbFrozenV2
    {
        readonly byte[][][] constants;readonly byte[] palette;
        public readonly NativeConfiguredImmutableFrameV2 ConfiguredFrame;
        public NativeGpuFrameStampV1 Stamp=>ConfiguredFrame.OriginalStamp;
        internal NativeConfiguredPreGbFrozenV2(NativeImmutableFrameV1 frame,NativeConfiguredImmutableFrameV2 configured,NativeConfiguredStageCameraRowsV2 camera,Row[] rows,string[] renderers)
        {
            configured.RequireOriginal(frame);camera.ConfiguredFrame.Require(configured);ConfiguredFrame=configured;var packet=frame.CopyProviderInputs();palette=(byte[])packet.packed.palette.Clone();constants=new byte[8][][];
            for(int draw=0;draw<8;draw++){
                var row=rows[draw];var original=row.constants.Select(c=>EndfieldNativeSameCameraPacketV2.Read(c.data)).ToArray();var result=original.Select(b=>(byte[])b.Clone()).ToArray();
                int Index(string stage,int slot){var found=Enumerable.Range(0,row.constants.Length).Where(i=>row.constants[i].stage==stage&&row.constants[i].slot==slot).ToArray();if(found.Length!=1)throw new InvalidDataException("Unique exact original CB slot required.");return found[0];}
                bool extended=row.@event==46||row.@event==47;var ps=row.constants.Where(c=>c.stage=="ps").OrderBy(c=>c.slot).ToArray();if(!ps.Select(c=>c.slot).SequenceEqual(Enumerable.Range(0,extended?4:3)))throw new InvalidDataException("Original PreGB PS layout changed.");
                foreach(var def in ps){int v=Index("vs",extended?def.slot:def.slot+1),p=Index("ps",def.slot);if(!original[v].SequenceEqual(original[p])||row.constants[v].capturedBytes!=row.constants[p].capturedBytes)throw new InvalidDataException("Original physical VS/PS alias changed.");}
                var renderer=packet.packed.renderers.Single(r=>r.rendererName==renderers[draw]);int vs0=Index("vs",0),vs1=Index("vs",1),vs2=Index("vs",2);
                result[vs0]=camera.PatchTransform(EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB0(original[vs0],packet.currentCamera,packet.previousCamera));
                result[vs1]=camera.PatchGlobal(EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB1(original[vs1],packet.currentCamera));camera.RequireGlobalCameraFields(result[vs1]);
                result[vs2]=EndfieldNativeAnimatedFrameCoreV1.EmitInstance(original[vs2],renderer,packet.current,packet.previous);
                foreach(var def in ps)result[Index("ps",def.slot)]=(byte[])result[Index("vs",extended?def.slot:def.slot+1)].Clone();
                foreach(var def in ps)if(!result[Index("ps",def.slot)].SequenceEqual(result[Index("vs",extended?def.slot:def.slot+1)]))throw new InvalidDataException("New configured PreGB broke actual VS/PS alias.");constants[draw]=result;
            }
        }
        public byte[] CopyPalette()=>(byte[])palette.Clone();public byte[][] CopyDrawConstants(int draw)=>constants[draw].Select(b=>(byte[])b.Clone()).ToArray();
    }
    public sealed class NativeConfiguredPreGbProductsV2
    {
        bool active=true;readonly NativeConfiguredImmutableFrameV2 frame;
        public readonly RenderTexture[] Colors;public readonly RenderTexture FullDepthStencil,FullCopiedDepth,HalfDepthStencil;
        internal NativeConfiguredPreGbProductsV2(NativeConfiguredImmutableFrameV2 f,RenderTexture[] colors,RenderTexture depth,EndfieldNativeConfiguredDepthBridgeV2 bridge){frame=f;Colors=(RenderTexture[])colors.Clone();FullDepthStencil=depth;FullCopiedDepth=bridge.FullCopiedDepth;HalfDepthStencil=bridge.HalfDepthStencil;}
        public void Require(NativeConfiguredImmutableFrameV2 expected){if(!active)throw new InvalidOperationException("Configured PreGB lease already completed.");frame.Require(expected);}internal void Release(){if(!active)throw new InvalidOperationException("PreGB release repeated.");active=false;}
    }
    /// <summary>Fresh actual8PreGB producer. All original geometry/programs are
    /// retained. It uploads unified current camera fields before draws, keeps
    /// every original physical alias, and owns explicitly sampled new targets.</summary>
    public sealed class EndfieldNativeConfiguredPreGbV2:IDisposable
    {
        [Serializable] public sealed class SceneContract{public string schema,status;public Row[] rows;}
        readonly EndfieldNativeSceneInputCandidateV3[] draws;readonly string[] rendererNames;readonly Row[] rows;
        readonly RenderTexture[] colors=new RenderTexture[5];readonly RenderTexture depth;readonly EndfieldNativeConfiguredDepthBridgeV2 bridge;
        NativeConfiguredPreGbProductsV2 active;bool disposed;
        public EndfieldNativeConfiguredPreGbV2(FileId manifest,Shader[] shaders,CullMode[] culls,Texture[][] textures,string[] names,Shader depthShader,byte[] depthConstants)
        {
            var m=JsonUtility.FromJson<HoShader.ZMDURP.ResearchAnimatedPipelineV2.EndfieldNativeAnimatedPreGbV2.SceneContract>(System.Text.Encoding.UTF8.GetString(EndfieldNativeSameCameraPacketV2.Read(manifest)));
            if(m?.schema!="endfield-native-scene-input-producer-candidate-v1"||m.rows?.Length!=8||!m.rows.Select(r=>r.@event).SequenceEqual(Enumerable.Range(42,8))||shaders?.Length!=8||culls?.Length!=8||textures?.Length!=8||names?.Length!=8)throw new ArgumentException("All8 exact original PreGB contracts required.");rows=m.rows;rendererNames=(string[])names.Clone();draws=new EndfieldNativeSceneInputCandidateV3[8];
            try{for(int d=0;d<8;d++)draws[d]=new EndfieldNativeSceneInputCandidateV3(manifest,42+d,shaders[d],culls[d],textures[d]);var formats=new[]{GraphicsFormat.B10G11R11_UFloatPack32,GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormat.R8G8B8A8_SRGB};for(int i=0;i<5;i++)colors[i]=Make(formats[i],GraphicsFormat.None,"Configured current PreGB MRT"+i);depth=Make(GraphicsFormat.None,GraphicsFormat.D32_SFloat_S8_UInt,"Configured current fullD32S8");bridge=new EndfieldNativeConfiguredDepthBridgeV2(depthShader,depthConstants);}catch{Dispose();throw;}
        }
        public NativeConfiguredPreGbFrozenV2 Freeze(NativeImmutableFrameV1 frame,NativeConfiguredImmutableFrameV2 configured,NativeConfiguredStageCameraRowsV2 camera){Alive();return new NativeConfiguredPreGbFrozenV2(frame,configured,camera,rows,rendererNames);}
        public NativeConfiguredPreGbProductsV2 Record(CommandBuffer cmd,NativeConfiguredPreGbFrozenV2 packet,bool invert,uint fullSeed,uint halfSeed)
        {
            Alive();if(cmd==null||packet==null||active!=null||fullSeed>255||halfSeed>255)throw new InvalidOperationException("One complete configured PreGB frame after genuine prior completion required.");RequireSampler(depth);foreach(var t in colors)RequireSampler(t);RequireSampler(bridge.FullCopiedDepth);RequireSampler(bridge.HalfDepthStencil);
            var cb=Enumerable.Range(0,8).Select(packet.CopyDrawConstants).ToArray();byte[] palette=packet.CopyPalette();for(int d=0;d<8;d++)if(cb[d].Length!=rows[d].constants.Length||cb[d].Where((b,i)=>b.Length!=rows[d].constants[i].capturedBytes).Any())throw new InvalidDataException("Configured whole-frame CB extent changed before any upload.");for(int d=0;d<8;d++)draws[d].UploadSourcePose(cb[d],palette);
            // Publish owner before first append; a partially recorded command
            // stream remains retained until actual barrier completion.
            active=new NativeConfiguredPreGbProductsV2(packet.ConfiguredFrame,colors,depth,bridge);cmd.SetRenderTarget(colors.Select(t=>new RenderTargetIdentifier(t)).ToArray(),depth);cmd.ClearRenderTarget(RTClearFlags.All,Color.clear,1,fullSeed);cmd.SetViewport(new Rect(0,0,2560,1600));cmd.SetInvertCulling(invert);cmd.EnableScissorRect(new Rect(0,0,2560,1600));foreach(var draw in draws)draw.Record(cmd);cmd.SetInvertCulling(false);cmd.DisableScissorRect();bridge.Record(cmd,depth,halfSeed);return active;
        }
        public void CompleteAfterExecution(NativeConfiguredPreGbProductsV2 products){Alive();if(products==null||!ReferenceEquals(products,active))throw new InvalidDataException("Foreign configured PreGB product.");var r=AsyncGPUReadback.Request(bridge.FullCopiedDepth,0);r.WaitForCompletion();if(!r.done||r.hasError||r.GetData<byte>().Length!=2560*1600*4)throw new InvalidOperationException("Actual PreGB completion readback failed; owners retained.");active.Release();active=null;}
        static RenderTexture Make(GraphicsFormat color,GraphicsFormat ds,string label){var t=new RenderTexture(new RenderTextureDescriptor(2560,1600){graphicsFormat=color,depthStencilFormat=ds,stencilFormat=ds==GraphicsFormat.None?GraphicsFormat.None:GraphicsFormat.R8_UInt,msaaSamples=1,volumeDepth=1,dimension=TextureDimension.Tex2D,useMipMap=false,autoGenerateMips=false,mipCount=1,enableRandomWrite=false,useDynamicScale=false,memoryless=RenderTextureMemoryless.None,shadowSamplingMode=ShadowSamplingMode.None}){name=label,hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapModeU=TextureWrapMode.Clamp,wrapModeV=TextureWrapMode.Clamp,wrapModeW=TextureWrapMode.Clamp,anisoLevel=0,mipMapBias=0};if(!t.Create()||t.graphicsFormat!=color||t.depthStencilFormat!=ds){Destroy(t);throw new NotSupportedException("Explicit configured PreGB native format unavailable.");}RequireSampler(t);return t;}
        static void RequireSampler(Texture t){if(t==null||t.filterMode!=FilterMode.Point||t.wrapModeU!=TextureWrapMode.Clamp||t.wrapModeV!=TextureWrapMode.Clamp||t.wrapModeW!=TextureWrapMode.Clamp||t.anisoLevel!=0||t.mipMapBias!=0)throw new InvalidDataException("Fresh allocator's explicit PointClamp/aniso0/bias0 drifted.");}
        void Alive(){if(disposed)throw new ObjectDisposedException(GetType().Name);}static void Destroy(Object o){if(o==null)return;if(o is RenderTexture t)t.Release();if(Application.isPlaying)Object.Destroy(o);else Object.DestroyImmediate(o);}
        public void Dispose(){if(disposed)return;if(active!=null)throw new InvalidOperationException("Retain configured PreGB until real final barrier.");bridge?.Dispose();Destroy(depth);foreach(var t in colors)Destroy(t);if(draws!=null)foreach(var draw in draws)draw?.Dispose();disposed=true;}
    }
}
