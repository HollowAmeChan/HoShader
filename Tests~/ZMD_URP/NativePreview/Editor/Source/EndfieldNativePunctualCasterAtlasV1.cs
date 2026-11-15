using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using HoShader.ZMDURP.ResearchAnimatedPunctualV1;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using Emitter=HoShader.ZMDURP.ResearchAnimatedPunctualV1.EndfieldNativePunctualCasterPacketEmitterV1;

namespace HoShader.ZMD.Research
{
    /// <summary>Research-only original sixteen caster draws, followed by a real
    /// GPU D16 Load bridge. Reuses proven roleV3 shaders with their exact source
    /// IA. Physical two-tile Unity parity is a separate pending gate. Each
    /// material owns an independent CB/palette allocation through GPU completion.</summary>
    public sealed class EndfieldNativePunctualCasterAtlasV1:IDisposable
    {
        readonly EndfieldNativeRoleCasterDrawCandidateV3[] casters=new EndfieldNativeRoleCasterDrawCandidateV3[16];
        readonly int[][] constantBytes=new int[16][];
        readonly Material bridge;readonly bool sourceInvertCulling;
        bool disposed,uploaded,pending;NativeGpuFrameStampV1 pendingStamp;
        public readonly RenderTexture NativeDepthAtlas,SourceAtlas;
        public RenderTexture NativeDepthAtlasForReadback=>NativeDepthAtlas;
        public bool IsGpuUsePending=>pending;
        public int AtlasRecords{get;private set;}
        public int LastPhysicalDraws{get;private set;}
        public NativeGpuFrameStampV1 PendingStamp=>pendingStamp;

        /// <param name="shaderResolver">Original paired role event15..23.
        /// ShaderLab/HLSL are reused unchanged; no per-punctual shader copy.</param>
        /// <param name="textureResolver">Original punctual event25..41; every
        /// required source-alpha texture must be identity-checked by the caller.</param>
        public EndfieldNativePunctualCasterAtlasV1(Emitter.FileId frozenManifest,
            Func<int,Shader> shaderResolver,Func<int,Texture[]> textureResolver,
            Shader exactRoleBridgeShader,bool explicitSourceInvertCulling)
        {
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||!SystemInfo.usesReversedZBuffer)
                throw new NotSupportedException("Declared D3D11 reversed-Z source bridge only.");
            var config=JsonUtility.FromJson<Emitter.Manifest>(System.Text.Encoding.UTF8.GetString(Emitter.Read(frozenManifest)));
            Emitter.ValidateManifest(config);
            if(shaderResolver==null||textureResolver==null||exactRoleBridgeShader==null||exactRoleBridgeShader.name!=config.bridgeShaderName)
                throw new ArgumentException("Explicit original role shaders, source-alpha views and GPU Load bridge required.");
            sourceInvertCulling=explicitSourceInvertCulling;
            try
            {
                for(int d=0;d<16;d++)
                {
                    var row=config.rows[d];var id=row.roleCompatibleManifest;
                    casters[d]=new EndfieldNativeRoleCasterDrawCandidateV3(new EndfieldNativeRoleCasterDrawCandidateV3.FileId{path=id.path,bytes=id.bytes,sha256=id.sha256},
                        row.roleEvent,shaderResolver(row.roleEvent),CullMode.Off,textureResolver(row.sourceEvent));
                    if(casters[d].Contract.constants.Length!=row.constants.Length)throw new InvalidDataException("Punctual constant ABI differs from original paired role shader.");
                    constantBytes[d]=row.constants.Select(c=>c.capturedBytes).ToArray();
                }
                NativeDepthAtlas=Make(GraphicsFormat.None,GraphicsFormat.D16_UNorm,"Research actual punctual D16 atlas",FilterMode.Point);
                SourceAtlas=Make(GraphicsFormat.R16_UNorm,GraphicsFormat.None,"Research same-frame punctual R16 Load bridge",FilterMode.Bilinear);
                bridge=new Material(exactRoleBridgeShader){name="Research punctual D16 to R16 full-size GPU Load",hideFlags=HideFlags.HideAndDontSave};
                bridge.SetTexture("_EFCDepth",NativeDepthAtlas);uploaded=true;
            }
            catch{Dispose();throw;}
        }
        public void UploadSourcePose(byte[][][] allConstants,byte[] completeCurrentAndPreviousPalette)
        {
            RequireAlive();if(pending)throw new InvalidOperationException("Previous punctual GPU use has not been acknowledged after a real completion barrier.");
            if(allConstants==null||allConstants.Length!=16||completeCurrentAndPreviousPalette?.Length!=8413184)
                throw new ArgumentException("All sixteen exact-size CB windows and the complete current/previous palette required.");
            for(int d=0;d<16;d++)
                if(allConstants[d]==null||allConstants[d].Length!=constantBytes[d].Length||allConstants[d].Where((b,c)=>b==null||b.Length!=constantBytes[d][c]).Any())
                    throw new ArgumentException("Validate every original CB extent before mutation.");
            uploaded=false;
            for(int d=0;d<16;d++)casters[d].UploadSourcePose(allConstants[d],completeCurrentAndPreviousPalette);
            uploaded=true;pendingStamp=null;
        }
        /// <summary>Records original controlled tiles944/945 into real D16,
        /// then performs a GPU Load into same-size R16. Native scissor LTRB is
        /// translated to Unity Rect xywh. Clear1 maps to physical reversed-Z0;
        /// both tile positions and bridge must be verified by the actual gate.</summary>
        public void RecordAtlas(CommandBuffer commands)
        {
            RequireAlive();if(commands==null)throw new ArgumentNullException(nameof(commands));
            if(pending||!uploaded)throw new InvalidOperationException("Punctual upload/acknowledgement ownership is incomplete.");
            pending=true;LastPhysicalDraws=0;
            commands.SetInvertCulling(sourceInvertCulling);
            commands.SetRenderTarget(NativeDepthAtlas);
            commands.ClearRenderTarget(RTClearFlags.Depth,Color.clear,1f,0);
            for(int d=0;d<16;d++)
            {
                if(d%8==0){var rect=new Rect(0,d/8*1024,1024,1024);commands.SetViewport(rect);commands.EnableScissorRect(rect);}
                casters[d].Record(commands);LastPhysicalDraws++;
            }
            commands.DisableScissorRect();commands.SetInvertCulling(false);
            commands.SetRenderTarget(SourceAtlas);commands.SetViewport(new Rect(0,0,6144,4096));
            commands.ClearRenderTarget(RTClearFlags.Color,Color.clear,0f,0);
            commands.DrawProcedural(Matrix4x4.identity,bridge,0,MeshTopology.Triangles,3,1);AtlasRecords++;
        }
        public RenderTexture UploadAndRecord(CommandBuffer commands,Emitter.FrozenPunctualInputs inputs)
        {
            if(inputs==null)throw new ArgumentNullException(nameof(inputs));
            UploadSourcePose(inputs.CopyConstants(),inputs.CopyPalette());pendingStamp=inputs.Stamp;
            RecordAtlas(commands);return SourceAtlas;
        }
        /// <summary>Caller invokes only after a real GPU fence/readback barrier,
        /// including a partially recorded command buffer. This method does not
        /// itself create a fence or prove hardware completion.</summary>
        public void AcknowledgeGpuCompletion(NativeGpuFrameStampV1 expected)
        {
            RequireAlive();if(!pending||pendingStamp==null)throw new InvalidOperationException("No stamped punctual GPU use is pending.");
            pendingStamp.Require(expected);pending=false;pendingStamp=null;
        }
        public void AcknowledgeGpuCompletion()
        {
            RequireAlive();if(!pending||pendingStamp!=null)throw new InvalidOperationException("Unstamped low-level use only; stamped calls require the exact packet acknowledgement.");
            pending=false;
        }
        static RenderTexture Make(GraphicsFormat color,GraphicsFormat depth,string label,FilterMode filter)
        {
            var t=new RenderTexture(new RenderTextureDescriptor(6144,4096){graphicsFormat=color,depthStencilFormat=depth,msaaSamples=1,useMipMap=false,autoGenerateMips=false})
                {name=label,hideFlags=HideFlags.HideAndDontSave,filterMode=filter,wrapMode=TextureWrapMode.Clamp,anisoLevel=0,mipMapBias=0};
            if(!t.Create()||t.graphicsFormat!=color||t.depthStencilFormat!=depth||t.mipmapCount!=1||t.antiAliasing!=1||t.sRGB)
            {Destroy(t);throw new NotSupportedException("Exact6144x4096 D16/R16 resource is unavailable.");}
            return t;
        }
        void RequireAlive(){if(disposed)throw new ObjectDisposedException(nameof(EndfieldNativePunctualCasterAtlasV1));}
        static void Destroy(Object value){if(value!=null){if(value is RenderTexture t)t.Release();if(Application.isPlaying)Object.Destroy(value);else Object.DestroyImmediate(value);}}
        public void Dispose()
        {
            if(disposed)return;
            if(pending)throw new InvalidOperationException("Do not dispose punctual GPU resources before a real completion barrier and acknowledgement.");
            foreach(var c in casters)c?.Dispose();Destroy(bridge);Destroy(NativeDepthAtlas);Destroy(SourceAtlas);disposed=true;
        }
    }
}
