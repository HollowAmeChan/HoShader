using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchNativeSizePostV1
{
    /// <summary>Explicit native-resolution preview transfer, not original DLSS.
    /// The enclosing same-packet stage owns camera/frame provenance. This small
    /// resource primitive does not infer provenance from a texture or file.</summary>
    public sealed class EndfieldNativeSizeNoUpscaleBridgeV1 : IDisposable
    {
        readonly int width,height,kernel;
        ComputeShader program;
        RenderTexture output;
        bool disposed,pending;
        public bool IsGpuUsePending=>pending;
        public RenderTexture Output=>disposed?null:output;
        public int RecordCount{get;private set;}
        public const string Qualification="EXPLICIT_NATIVE_SIZE_NO_TEMPORAL_UPSCALER_PREVIEW_CONTROL";

        public EndfieldNativeSizeNoUpscaleBridgeV1(ComputeShader compute,int width,int height)
        {
            if(compute==null)throw new ArgumentNullException(nameof(compute));
            if(width<1||height<1||width>SystemInfo.maxTextureSize||height>SystemInfo.maxTextureSize)throw new ArgumentOutOfRangeException(nameof(width));
            if(!SystemInfo.supportsComputeShaders||SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)throw new NotSupportedException("Declared D3D11 preview control only.");
            this.width=width;this.height=height;
            try
            {
                program=Object.Instantiate(compute);program.hideFlags=HideFlags.HideAndDontSave;
                kernel=program.FindKernel("KCopyNativeSize");program.GetKernelThreadGroupSizes(kernel,out uint x,out uint y,out uint z);
                if(x!=8||y!=8||z!=1)throw new InvalidOperationException("Preview transfer kernel layout changed.");
                output=new RenderTexture(new RenderTextureDescriptor(width,height){graphicsFormat=GraphicsFormat.R16G16B16A16_SFloat,depthStencilFormat=GraphicsFormat.None,msaaSamples=1,enableRandomWrite=true,useMipMap=false,autoGenerateMips=false})
                {name="Endfield native-size no-upscaler preview FP16",hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=0,mipMapBias=0};
                if(!output.Create()||output.graphicsFormat!=GraphicsFormat.R16G16B16A16_SFloat||output.sRGB)throw new NotSupportedException("Exact FP16 destination unavailable.");
            }
            catch{Dispose();throw;}
        }
        public void Record(CommandBuffer commands,RenderTexture source)
        {
            Alive();if(pending)throw new InvalidOperationException("Complete the genuine shared GPU barrier before another Record.");
            if(commands==null)throw new ArgumentNullException(nameof(commands));
            if(source==null||!source.IsCreated()||source.width!=width||source.height!=height||source.graphicsFormat!=GraphicsFormat.B10G11R11_UFloatPack32||source.sRGB||source.dimension!=TextureDimension.Tex2D||source.antiAliasing!=1||source.mipmapCount!=1||source.useMipMap||source.useDynamicScale||source.descriptor.depthStencilFormat!=GraphicsFormat.None)throw new ArgumentException("Supply the current composed same-size, linear, native R11 RenderTexture.",nameof(source));
            if(output==null||!output.IsCreated()||output.graphicsFormat!=GraphicsFormat.R16G16B16A16_SFloat||output.filterMode!=FilterMode.Bilinear||output.wrapModeU!=TextureWrapMode.Clamp||output.wrapModeV!=TextureWrapMode.Clamp||output.wrapModeW!=TextureWrapMode.Clamp||output.anisoLevel!=0||output.mipMapBias!=0)throw new InvalidOperationException("Owned FP16 output or its declared Bloom sampler drifted.");
            // Set pending before queuing: a partial failure retains all possibly
            // referenced resources until the command owner's real GPU barrier.
            pending=true;
            commands.SetComputeTextureParam(program,kernel,"_Source",source);
            commands.SetComputeTextureParam(program,kernel,"_Fp16Output",output);
            commands.DispatchCompute(program,kernel,(width+7)/8,(height+7)/8,1);
            RecordCount++;
        }
        /// <summary>Caller must first complete all readers using a real GPU
        /// fence/readback. CommandsRecorded is not completion.</summary>
        public void AcknowledgeGpuCompletion()
        {Alive();if(!pending)throw new InvalidOperationException("No current GPU use is pending.");pending=false;}
        void Alive(){if(disposed)throw new ObjectDisposedException(GetType().Name);}
        public void Dispose()
        {
            if(disposed)return;if(pending)throw new InvalidOperationException("Retain this preview bridge until all GPU readers complete.");
            if(output!=null){output.Release();Destroy(output);}if(program!=null)Destroy(program);output=null;program=null;disposed=true;
        }
        static void Destroy(Object o){if(Application.isPlaying)Object.Destroy(o);else Object.DestroyImmediate(o);}
    }
}
