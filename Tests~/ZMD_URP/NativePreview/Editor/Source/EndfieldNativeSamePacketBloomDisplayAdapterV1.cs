using System;
using System.Collections.Generic;
using System.IO;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using HoShader.ZMDURP.ResearchDoFRuntimeAdapterV1;
using HoShader.ZMDURP.ResearchNativeSizePostV1;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchBloomDisplayRuntimeV1
{
    /// <summary>Only this factory creates the explicitly named no-upscaler FP16 input.
    /// It records root's bridge from the stamped typed117 product, exactly once.</summary>
    public sealed class NativeNoUpscaleCurrentFp16V1
    {
        readonly EndfieldNativeSizeNoUpscaleBridgeV1 bridge;
        readonly NativeDoF117ProductV1 original117;
        readonly RenderTexture output;
        readonly int bridgeRecord;
        public NativeGpuFrameStampV1 Stamp {get;}
        public const string Qualification="EXPLICIT_NATIVE_SIZE_NO_DLSS_FROM_SAME_PACKET_DOF117";
        NativeNoUpscaleCurrentFp16V1(NativeGpuFrameStampV1 stamp,NativeDoF117ProductV1 source,EndfieldNativeSizeNoUpscaleBridgeV1 actualBridge)
        {Stamp=stamp;original117=source;bridge=actualBridge;output=bridge.Output;bridgeRecord=bridge.RecordCount;}
        public static NativeNoUpscaleCurrentFp16V1 RecordBridge(CommandBuffer commands,NativeGpuFrameStampV1 currentStamp,
            NativeDoF117ProductV1 current117,EndfieldNativeSizeNoUpscaleBridgeV1 actualBridge)
        {
            if(commands==null||currentStamp==null||current117==null||actualBridge==null)throw new ArgumentNullException("Explicit stamped117 and root preview bridge required.");
            actualBridge.Record(commands,current117.Require(currentStamp));
            return new NativeNoUpscaleCurrentFp16V1(currentStamp,current117,actualBridge);
        }
        public RenderTexture Require(NativeGpuFrameStampV1 expected)
        {
            Stamp.Require(expected);original117.Require(expected);
            if(!bridge.IsGpuUsePending||bridge.RecordCount!=bridgeRecord||!ReferenceEquals(output,bridge.Output))
                throw new InvalidOperationException("The exact no-upscaler bridge recording is no longer current/pending.");
            EndfieldNativeSamePacketBloomDisplayAdapterV1.RequireColor(output,GraphicsFormat.R16G16B16A16_SFloat,FilterMode.Bilinear,"current root bridge FP16");
            return output;
        }
    }
    public enum NativeBloomDisplaySubmissionStateV1 { Recording,Recorded,FaultedAwaitingGpuBarrier,Completed,Released }
    public sealed class NativePostDisplayProductV1
    {
        readonly NativeBloomDisplaySubmissionV1 owner;readonly bool linearGui;
        internal NativePostDisplayProductV1(NativeBloomDisplaySubmissionV1 value,bool linear){owner=value;linearGui=linear;}
        public NativeGpuFrameStampV1 Stamp=>owner.Stamp;
        public string Transfer=>linearGui?"LINEAR_RGB_DECODED_ONCE_FOR_LINEAR_GUI":"ENCODED_SRGB_PLUS_DITHER_IN_NON_SRGB_FP32";
        public RenderTexture Require(NativeGpuFrameStampV1 expected)
        {owner.Stamp.Require(expected);if(owner.State!=NativeBloomDisplaySubmissionStateV1.Recorded&&owner.State!=NativeBloomDisplaySubmissionStateV1.Completed)throw new InvalidOperationException("Post display product not fully recorded or already released.");return linearGui?owner.LinearGui:owner.Encoded;}
    }
    public sealed class NativeBloomDisplaySubmissionV1
    {
        internal readonly object Owner;
        internal EndfieldNativeBloomGraph Graph;
        internal Material NativePost,Decode;
        internal Texture2D Lut;
        internal RenderTexture Encoded,LinearGui;
        internal NativeBloomDisplaySubmissionV1(object owner,NativeBloomFrameConstantsV1 constants,NativeNoUpscaleCurrentFp16V1 input)
        {Owner=owner;Constants=constants;Input=input;State=NativeBloomDisplaySubmissionStateV1.Recording;EncodedNonSrgb=new NativePostDisplayProductV1(this,false);LinearGuiPreview=new NativePostDisplayProductV1(this,true);}
        public NativeGpuFrameStampV1 Stamp=>Constants.Stamp;
        public NativeBloomFrameConstantsV1 Constants{get;}
        public NativeNoUpscaleCurrentFp16V1 Input{get;}
        public NativeBloomDisplaySubmissionStateV1 State{get;internal set;}
        public NativePostDisplayProductV1 EncodedNonSrgb{get;}
        public NativePostDisplayProductV1 LinearGuiPreview{get;}
        public string LastRecordFailure{get;internal set;}
        public int SuccessfulGraphRecordCalls{get;internal set;}
        public int DeclaredBloomStageCount=>17;
        public IReadOnlyList<RenderTexture> BloomStagesForActualGate=>RequireGraph().Outputs;
        public RenderTexture BloomOutputForActualGate=>RequireGraph().Output;
        EndfieldNativeBloomGraph RequireGraph(){if(State==NativeBloomDisplaySubmissionStateV1.Released||Graph==null)throw new ObjectDisposedException(nameof(NativeBloomDisplaySubmissionV1));return Graph;}
        internal void ReleaseAfterBarrier()
        {
            State=NativeBloomDisplaySubmissionStateV1.Released;
            Graph?.Dispose();Graph=null;
            Release(ref Encoded);Release(ref LinearGui);
            if(NativePost!=null)Destroy(NativePost);NativePost=null;
            if(Decode!=null)Destroy(Decode);Decode=null;
            if(Lut!=null)Destroy(Lut);Lut=null;
        }
        static void Release(ref RenderTexture value){if(value!=null){value.Release();Destroy(value);}value=null;}
        internal static void Destroy(Object value){if(Application.isPlaying)Object.Destroy(value);else Object.DestroyImmediate(value);}
    }

    /// <summary>Fresh per-current-frame native17-stage Bloom + original352 consumer.
    /// Managed-only constructor; Record allocates in the serialized GPU owner.
    /// Retains partial recordings until an actual barrier after all downstream/GUI readers.</summary>
    public sealed class EndfieldNativeSamePacketBloomDisplayAdapterV1:IDisposable
    {
        readonly ComputeShader bloomCompute;readonly Shader nativePostShader,decodeShader;
        readonly NativePostOriginalLutCandidatesV1 luts;
        readonly List<NativeBloomDisplaySubmissionV1> retired=new List<NativeBloomDisplaySubmissionV1>();
        NativeBloomCapturedProfileV1 profile;
        NativeBloomDisplaySubmissionV1 pending,completed;
        bool disposed,completing;
        public NativeBloomDisplaySubmissionV1 PendingSubmission=>pending;
        public NativeBloomDisplaySubmissionV1 LastCompleted=>completed;
        public bool IsGpuUsePending=>pending!=null;
        public int RetiredOwnersAwaitingCleanup=>retired.Count;
        public string LastCleanupFailure{get;private set;}
        public bool EnvironmentWinnerObserved=>false;
        public bool OriginalDlssRecovered=>false;
        public bool ActualScenePostAccepted=>false;
        public NativeBloomCapturedProfileV1 Profile=>profile;
        public EndfieldNativeSamePacketBloomDisplayAdapterV1(ComputeShader originalBloom,Shader original352,Shader linearGuiDecode,
            NativeBloomCapturedProfileV1 explicitCapturedProfile,NativePostOriginalLutCandidatesV1 exactLuts)
        {bloomCompute=originalBloom;nativePostShader=original352;decodeShader=linearGuiDecode;luts=exactLuts??throw new ArgumentNullException(nameof(exactLuts));SetProfile(explicitCapturedProfile);}
        public void SetProfile(NativeBloomCapturedProfileV1 explicitProfile)
        {Alive();if(pending!=null||completing)throw new InvalidOperationException("GPU post use is still pending.");profile=explicitProfile??throw new ArgumentNullException(nameof(explicitProfile));}
        public NativeBloomDisplaySubmissionV1 Record(CommandBuffer commands,NativeImmutableFrameV1 current,
            NativeGpuFrameStampV1 currentGlobalStamp,byte[] actualCurrentPreGbGlobal3328,
            NativeNoUpscaleCurrentFp16V1 currentNoUpscaleFp16,NativePostEnvironmentModeV1 explicitEnvironment)
        {
            Alive();if(commands==null||current==null||currentNoUpscaleFp16==null)throw new ArgumentNullException("Commands/current immutable frame/typed no-upscaler FP16 required.");
            if(pending!=null||completing)throw new InvalidOperationException("Previous possibly recorded post use awaits genuine completion.");
            if(completed!=null&&completed.Stamp.CameraInstanceId==current.Stamp.CameraInstanceId&&current.Stamp.SourceFrame<=completed.Stamp.SourceFrame)throw new InvalidDataException("Completed current source frame cannot be replayed.");
            var frozen=profile.Freeze(current,currentGlobalStamp,actualCurrentPreGbGlobal3328,explicitEnvironment,luts);
            var input=currentNoUpscaleFp16.Require(current.Stamp);
            if(bloomCompute==null||nativePostShader==null||decodeShader==null||!nativePostShader.isSupported||!decodeShader.isSupported)throw new InvalidDataException("Explicit supported original Bloom/352 and linear GUI decode shaders required.");
            if(QualitySettings.activeColorSpace!=ColorSpace.Linear)throw new NotSupportedException("The declared GUI preview is for a Linear project.");
            var ticket=new NativeBloomDisplaySubmissionV1(this,frozen,currentNoUpscaleFp16);bool mayHaveCommands=false;
            try
            {
                ticket.Graph=new EndfieldNativeBloomGraph(bloomCompute,2560,1600,frozen.CreateGraphStages());
                ticket.NativePost=new Material(nativePostShader){name="Same-packet original352 explicit no-DLSS candidate",hideFlags=HideFlags.HideAndDontSave};
                ticket.Decode=new Material(decodeShader){name="Encoded352 to linear GUI, decode once",hideFlags=HideFlags.HideAndDontSave};
                if(ticket.NativePost.FindPass("EncodedOutput352BloomVignette")!=1||ticket.Decode.FindPass("DecodeNativeEncodedToLinearGui")!=0)throw new InvalidDataException("Exact352 or decode pass identity changed.");
                ticket.Lut=new Texture2D(1024,32,GraphicsFormat.R16G16B16A16_SFloat,TextureCreationFlags.None){name="Original LUT candidate "+explicitEnvironment,hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=0,mipMapBias=0};
                ticket.Lut.LoadRawTextureData(luts.Copy(explicitEnvironment));ticket.Lut.Apply(false,false);
                if(ticket.Lut.graphicsFormat!=GraphicsFormat.R16G16B16A16_SFloat||ticket.Lut.mipmapCount!=1)throw new NotSupportedException("Exact original half LUT storage unavailable.");
                ticket.Encoded=Target("Encoded original352 + dither, NON-sRGB FP32");ticket.LinearGui=Target("Decoded once LINEAR RGB GUI preview, NON-sRGB FP32");
                Bind352(ticket.NativePost,frozen,input,ticket.Graph.Output,ticket.Lut);ticket.Decode.SetTexture("_Encoded",ticket.Encoded);
                pending=ticket;mayHaveCommands=true;
                ticket.Graph.Record(commands,input);ticket.SuccessfulGraphRecordCalls=1;
                Draw(commands,ticket.Encoded,ticket.NativePost,1);Draw(commands,ticket.LinearGui,ticket.Decode,0);
                ticket.State=NativeBloomDisplaySubmissionStateV1.Recorded;return ticket;
            }
            catch(Exception error)
            {
                ticket.LastRecordFailure=error.ToString();
                if(mayHaveCommands){ticket.State=NativeBloomDisplaySubmissionStateV1.FaultedAwaitingGpuBarrier;pending=ticket;}
                else{retired.Add(ticket);CleanupRetired();}
                throw;
            }
        }
        public void Complete(NativeBloomDisplaySubmissionV1 ticket,Action genuineBarrierAfterLastReader)
        {
            RequirePending(ticket);if(ticket.State!=NativeBloomDisplaySubmissionStateV1.Recorded)throw new InvalidOperationException("Failed or partial recording cannot become completed display.");
            RunBarrier(genuineBarrierAfterLastReader);
            if(completed!=null)retired.Add(completed);completed=ticket;pending=null;ticket.State=NativeBloomDisplaySubmissionStateV1.Completed;CleanupRetired();
        }
        public void AbandonPendingAfterGpuBarrier(NativeBloomDisplaySubmissionV1 ticket,Action genuineBarrierAfterLastReader)
        {RequirePending(ticket);RunBarrier(genuineBarrierAfterLastReader);pending=null;retired.Add(ticket);CleanupRetired();}
        public void ShutdownAfterGpuBarrier(Action genuineBarrierAfterLastReader)
        {Alive();if(completing)throw new InvalidOperationException("Completion already in progress.");RunBarrier(genuineBarrierAfterLastReader);if(pending!=null){retired.Add(pending);pending=null;}if(completed!=null){retired.Add(completed);completed=null;}CleanupRetired();if(retired.Count==0)disposed=true;}
        public void Dispose()
        {if(disposed)return;if(pending!=null||completing)throw new InvalidOperationException("Retain post resources through genuine GPU completion.");if(completed!=null){retired.Add(completed);completed=null;}CleanupRetired();if(retired.Count!=0)throw new InvalidOperationException("Post owners remain after cleanup failure: "+LastCleanupFailure);disposed=true;}
        void Alive(){if(disposed)throw new ObjectDisposedException(nameof(EndfieldNativeSamePacketBloomDisplayAdapterV1));}
        void RequirePending(NativeBloomDisplaySubmissionV1 value)
        {Alive();if(completing||value==null||!ReferenceEquals(value.Owner,this)||!ReferenceEquals(value,pending))throw new InvalidOperationException("No matching current post submission.");}
        void RunBarrier(Action value){if(value==null)throw new ArgumentNullException(nameof(value));if(completing)throw new InvalidOperationException("Completion callback cannot reenter post adapter.");completing=true;try{value();}finally{completing=false;}}
        void CleanupRetired(){LastCleanupFailure=null;for(int i=retired.Count-1;i>=0;i--)try{retired[i].ReleaseAfterBarrier();retired.RemoveAt(i);}catch(Exception e){LastCleanupFailure=e.ToString();}}
        static RenderTexture Target(string name)
        {
            var value=new RenderTexture(new RenderTextureDescriptor(2560,1600){graphicsFormat=GraphicsFormat.R32G32B32A32_SFloat,depthStencilFormat=GraphicsFormat.None,dimension=TextureDimension.Tex2D,volumeDepth=1,msaaSamples=1,enableRandomWrite=false,useMipMap=false,autoGenerateMips=false,mipCount=1,sRGB=false,useDynamicScale=false,memoryless=RenderTextureMemoryless.None})
            {name=name,hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,anisoLevel=0,mipMapBias=0};
            try{if(!value.Create())throw new NotSupportedException("Exact non-sRGB post target unavailable.");RequireColor(value,GraphicsFormat.R32G32B32A32_SFloat,FilterMode.Point,name);return value;}
            catch{value.Release();NativeBloomDisplaySubmissionV1.Destroy(value);throw;}
        }
        internal static void RequireColor(RenderTexture value,GraphicsFormat format,FilterMode filter,string label)
        {
            if(value==null||!value.IsCreated()||value.width!=2560||value.height!=1600||value.graphicsFormat!=format||value.depthStencilFormat!=GraphicsFormat.None||value.sRGB||value.dimension!=TextureDimension.Tex2D||value.volumeDepth!=1||value.antiAliasing!=1||value.mipmapCount!=1||value.useMipMap||value.useDynamicScale||value.bindTextureMS||value.memorylessMode!=RenderTextureMemoryless.None||value.filterMode!=filter||value.wrapModeU!=TextureWrapMode.Clamp||value.wrapModeV!=TextureWrapMode.Clamp||value.wrapModeW!=TextureWrapMode.Clamp||value.anisoLevel!=0||value.mipMapBias!=0)
                throw new InvalidDataException("Exact full native post color/storage/sampler contract differs: "+label);
        }
        static void Draw(CommandBuffer command,RenderTexture target,Material material,int pass)
        {command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,2560,1600));command.DrawProcedural(Matrix4x4.identity,material,pass,MeshTopology.Triangles,3);}
        static Vector4 Row(byte[] data,int row)=>new Vector4(BitConverter.ToSingle(data,row*16),BitConverter.ToSingle(data,row*16+4),BitConverter.ToSingle(data,row*16+8),BitConverter.ToSingle(data,row*16+12));
        static void Bind352(Material material,NativeBloomFrameConstantsV1 frozen,Texture input,Texture bloom,Texture lut)
        {
            var global=frozen.CopyCurrentGlobal448();var b1=frozen.CopyCapturedUberB1();var vs=frozen.CopyCapturedVertexB0();
            material.SetVector("_NativePostScreenSize",Row(global,0));material.SetVector("_NativePostExposure",Row(global,27));
            string[] names={"Vignette1","Vignette2","VignetteColor","LutParams","BloomParams","BloomThreshold","BloomTint","Split0","Split1","Split2"};int[] rows={1,2,4,7,9,10,11,26,27,28};
            for(int i=0;i<rows.Length;i++)material.SetVector("_NativePost"+names[i],Row(b1,rows[i]));
            material.SetVector("_NativePostVertexFlip",new Vector4(BitConverter.ToSingle(vs,4),BitConverter.ToSingle(vs,8),0,0));
            material.SetTexture("_InputTexture",input);material.SetTexture("_BloomTexture",bloom);material.SetTexture("_LogLut2D",lut);
        }
    }
}
