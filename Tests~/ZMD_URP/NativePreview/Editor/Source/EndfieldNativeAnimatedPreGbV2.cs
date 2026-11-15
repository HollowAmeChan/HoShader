using System;
using System.Linq;
using HoShader.ZMD.Research;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using UnityEngine;
using UnityEngine.Rendering;
using FileId=HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.FileId;
using Row=HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.Row;

namespace HoShader.ZMDURP.ResearchAnimatedPipelineV2
{
    /// <summary>Caller-owned same-camera PreGB producer. FrameReady consumers freeze
    /// one packet, then all stages retain its actual resources until GPU completion.
    /// This candidate never loads captured depth/normal/motion or a fallback map.</summary>
    public sealed class EndfieldNativeAnimatedPreGbV2:IDisposable
    {
        [Serializable] public sealed class SceneContract{public string schema,status;public Row[] rows;}
        readonly EndfieldNativeSceneInputCandidateV3[] draws;
        readonly string[] rendererNames;
        readonly Row[] originalRows;
        readonly EndfieldNativeSceneInputTargetsV3 targets;
        readonly EndfieldNativeSceneDepthBridgeCandidateV3 bridge;
        NativePreGbProductsV2 active;
        bool disposed;
        public EndfieldNativeAnimatedPreGbV2(FileId originalSceneManifest,Shader[] originalDrawShaders,CullMode[] explicitSourceCull,Texture[][] exactSourceTextures,string[] sourceRendererNames,Shader depthBridgeShader,byte[] depthConstants)
        {
            var m=JsonUtility.FromJson<SceneContract>(System.Text.Encoding.UTF8.GetString(EndfieldNativeSameCameraPacketV2.Read(originalSceneManifest)));
            if(m?.schema!="endfield-native-scene-input-producer-candidate-v1"||m.rows?.Length!=8||!m.rows.Select(r=>r.@event).SequenceEqual(Enumerable.Range(42,8))||originalDrawShaders?.Length!=8||explicitSourceCull?.Length!=8||exactSourceTextures?.Length!=8||sourceRendererNames?.Length!=8)throw new ArgumentException("All8 ordered exact original draw contracts/resources required.");
            originalRows=m.rows;rendererNames=(string[])sourceRendererNames.Clone();draws=new EndfieldNativeSceneInputCandidateV3[8];
            try
            {
                for(int d=0;d<8;d++)draws[d]=new EndfieldNativeSceneInputCandidateV3(originalSceneManifest,42+d,originalDrawShaders[d],explicitSourceCull[d],exactSourceTextures[d]);
                targets=new EndfieldNativeSceneInputTargetsV3();bridge=new EndfieldNativeSceneDepthBridgeCandidateV3(depthBridgeShader,depthConstants);
            }catch{Dispose();throw;}
        }
        public EndfieldNativeSameCameraPacketV2 Freeze(NativeAnimatedFramePacketV1 packet,int cameraInstanceId)
        {Alive();return new EndfieldNativeSameCameraPacketV2(packet,cameraInstanceId,originalRows,rendererNames);}
        public void RecordClearOnly(CommandBuffer commands,uint fullStencilSeed)
        {Alive();if(active!=null)throw new InvalidOperationException("Retain the prior frame until its GPU work completes.");targets.BindAndClear(commands,new Rect(0,0,2560,1600),fullStencilSeed);}
        public RenderTexture FullDepthStencilForControl=>targets.DepthStencil;
        public NativePreGbProductsV2 Record(CommandBuffer commands,EndfieldNativeSameCameraPacketV2 packet,bool sourceInvertCulling,uint fullStencilSeed,uint halfStencilSeed)
        {
            Alive();if(commands==null||packet==null||active!=null)throw new InvalidOperationException("Supply an unsubmitted immutable packet after completing all prior GPU consumption.");
            byte[] palette=packet.CopyPalette();var raw=Enumerable.Range(0,8).Select(packet.CopyDrawConstants).ToArray();
            // Validate every draw's extent before any buffer is overwritten.
            for(int d=0;d<8;d++)if(raw[d].Length!=originalRows[d].constants.Length||raw[d].Where((b,i)=>b.Length!=originalRows[d].constants[i].capturedBytes).Any())throw new ArgumentException("Whole-frame stage CB validation failed before upload.");
            for(int d=0;d<8;d++)draws[d].UploadSourcePose(raw[d],palette);
            targets.BindAndClear(commands,new Rect(0,0,2560,1600),fullStencilSeed);commands.SetInvertCulling(sourceInvertCulling);commands.EnableScissorRect(new Rect(0,0,2560,1600));
            foreach(var draw in draws)draw.Record(commands);commands.SetInvertCulling(false);commands.DisableScissorRect();
            bridge.Record(commands,targets.DepthStencil,halfStencilSeed);active=new NativePreGbProductsV2(packet.Stamp,targets,bridge);return active;
        }
        /// <summary>Call only after executing the complete pipeline command buffer.
        /// A real readback barrier is retained here so a caller cannot release/reuse
        /// the palette merely by asserting that the previous submission completed.</summary>
        public void CompleteAfterExecution(NativePreGbProductsV2 products)
        {
            Alive();if(products==null||!ReferenceEquals(products,active))throw new ArgumentException("Wrong active pipeline frame lease.");
            var request=AsyncGPUReadback.Request(bridge.FullCopiedDepth,0);request.WaitForCompletion();
            if(!request.done||request.hasError||request.GetData<byte>().Length!=2560*1600*4)throw new InvalidOperationException("Actual completion barrier failed; retain frame resources.");
            active.Release();active=null;
        }
        void Alive(){if(disposed)throw new ObjectDisposedException(nameof(EndfieldNativeAnimatedPreGbV2));}
        public void Dispose()
        {
            if(disposed)return;
            if(active!=null&&bridge!=null){var request=AsyncGPUReadback.Request(bridge.FullCopiedDepth,0);request.WaitForCompletion();}
            bridge?.Dispose();targets?.Dispose();if(draws!=null)foreach(var draw in draws)draw?.Dispose();disposed=true;
        }
    }
}
