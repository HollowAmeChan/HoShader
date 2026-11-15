using System;
using System.Linq;
using HoShader.ZMDURP;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Research
{
    /// <summary>
    /// Research candidate: source15-23 real mesh draws write a D16 atlas, a same
    /// submission GPU Load copies that atlas into an R16_UNorm color resource,
    /// and the unchanged production role resolver consumes it with live source
    /// receiver resources. No raw atlas upload, capture image, default map or CPU
    /// shadow arithmetic is substituted. Physical D16/bridge/Unity parity are
    /// independent pending gates; this class alone is not acceptance evidence.
    /// </summary>
    public sealed class EndfieldNativeRoleCasterChainCandidateV3 : IDisposable
    {
        readonly EndfieldNativeRoleCasterDrawCandidateV3[] casters;
        readonly Material bridge;
        readonly EndfieldNativeRoleShadowResolve resolve;
        bool disposed;
        public readonly RenderTexture NativeDepthAtlas;
        public readonly RenderTexture ResolverAtlas;
        public int AtlasRecords { get; private set; }
        public int ResolveRecords => resolve.NativeReceiverRecords;

        /// <param name="sourceCasters">Exactly15-23 in source order. Caller owns
        /// them and retains raw current/previous pose buffers through GPU use.</param>
        /// <param name="sourceReceiverConstants">Original b0,b1,b3 byte windows.
        /// Same originals as native control; no active-count/matrix rewriting.</param>
        /// <param name="fullResolutionCopiedDepth">Current scene source58 R32.</param>
        /// <param name="packedReceiverOwner">Current scene PreGBuffer MRT2.</param>
        /// <param name="originalOctahedralNormals">Current scene MRT3.</param>
        public EndfieldNativeRoleCasterChainCandidateV3(
            EndfieldNativeRoleCasterDrawCandidateV3[] sourceCasters,
            Shader atlasBridgeShader, Shader unchangedProductionResolveShader,
            byte[][] sourceReceiverConstants, RenderTexture fullResolutionCopiedDepth,
            RenderTexture packedReceiverOwner, RenderTexture originalOctahedralNormals)
        {
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || !SystemInfo.usesReversedZBuffer)
                throw new NotSupportedException("Declared source D3D11 reversed-Z candidate only.");
            if (sourceCasters == null || sourceCasters.Any(x=>x==null)
                || !sourceCasters.Select(x=>x.Contract.@event).SequenceEqual(Enumerable.Range(15,9)))
                throw new ArgumentException("Exact original caster order15-23 is required.");
            if (atlasBridgeShader == null || atlasBridgeShader.name != "Hidden/HoShader/Endfield/Research/RoleAtlasBridgeV3")
                throw new ArgumentException("Use the separately frozen GPU Load bridge shader.");
            casters = sourceCasters.ToArray();
            try
            {
                NativeDepthAtlas=Make(GraphicsFormat.None,GraphicsFormat.D16_UNorm,"Research native role D16 caster atlas",FilterMode.Point);
                ResolverAtlas=Make(GraphicsFormat.R16_UNorm,GraphicsFormat.None,"Research same-frame R16 role atlas bridge",FilterMode.Trilinear);
                bridge=new Material(atlasBridgeShader) { name="Research D16 to R16 exact Load bridge",hideFlags=HideFlags.HideAndDontSave };
                bridge.SetTexture("_EFCDepth",NativeDepthAtlas);
                if(ResolverAtlas.filterMode!=FilterMode.Trilinear||ResolverAtlas.wrapModeU!=TextureWrapMode.Clamp
                    ||ResolverAtlas.wrapModeV!=TextureWrapMode.Clamp||ResolverAtlas.wrapModeW!=TextureWrapMode.Clamp
                    ||ResolverAtlas.anisoLevel!=0||ResolverAtlas.mipMapBias!=0)
                    throw new InvalidOperationException("V2 atlas sampler differs from requested TrilinearClamp/aniso0/mipBias0: "+ResolverAtlas.filterMode+"/"+ResolverAtlas.wrapModeU+"/"+ResolverAtlas.wrapModeV+"/"+ResolverAtlas.wrapModeW+"/"+ResolverAtlas.anisoLevel+"/"+ResolverAtlas.mipMapBias);
                resolve=new EndfieldNativeRoleShadowResolve(unchangedProductionResolveShader,sourceReceiverConstants,
                    fullResolutionCopiedDepth,ResolverAtlas,packedReceiverOwner,originalOctahedralNormals);
            }
            catch { Dispose(); throw; }
        }

        /// <summary>
        /// Explicit controlled source tile, invert-culling and original all/visor
        /// excluded A/B switch. Unity clear1 is expected to map to physical D160;
        /// the actual checker must verify this before accepting any raster. Source
        /// shaders use Unity LEqual which maps to native GreaterEqual on reversed-Z.
        /// Leaves explicit target/viewport; caller controls subsequent GPU state.
        /// </summary>
        public void RecordAtlas(CommandBuffer commands, bool includeVisor, bool sourceInvertCulling, Rect explicitSourceTile)
        {
            RequireAlive();
            if(commands==null)throw new ArgumentNullException(nameof(commands));
            if(explicitSourceTile != new Rect(0,0,1024,1024))
                throw new ArgumentException("This bounded slot0 contract uses explicit receiver-derived tile0(0,0,1024,1024).");
            commands.SetInvertCulling(sourceInvertCulling);
            commands.SetRenderTarget(NativeDepthAtlas);
            commands.ClearRenderTarget(RTClearFlags.Depth,Color.clear,1f,0);
            commands.SetViewport(explicitSourceTile);
            commands.EnableScissorRect(explicitSourceTile);
            foreach(var caster in casters)
                if(includeVisor || caster.Contract.@event!=23)caster.Record(commands);
            commands.DisableScissorRect();
            commands.SetInvertCulling(false);
            commands.SetRenderTarget(ResolverAtlas);
            commands.SetViewport(new Rect(0,0,4096,2048));
            commands.ClearRenderTarget(RTClearFlags.Color,Color.clear,0f,0);
            commands.DrawProcedural(Matrix4x4.identity,bridge,0,MeshTopology.Triangles,3,1);
            AtlasRecords++;
        }

        /// <summary>Record only after original source42-49 and source58 resources
        /// are current, plus RecordAtlas for this captured pose. Production resolver
        /// records real Ref4/readmask7/Equal on the native receiver D32S8.</summary>
        public void RecordResolve(CommandBuffer commands, RenderTexture output,
            RenderTexture originalReceiverDepthStencil,
            EndfieldNativeRoleShadowResolve.OutputEncoding encoding=EndfieldNativeRoleShadowResolve.OutputEncoding.NativeUNorm8)
        {
            RequireAlive();
            if(AtlasRecords==0)throw new InvalidOperationException("Record the live caster atlas before resolving.");
            resolve.Record(commands,output,originalReceiverDepthStencil,encoding);
        }

        static RenderTexture Make(GraphicsFormat color, GraphicsFormat depth, string label, FilterMode filter)
        {
            var texture=new RenderTexture(new RenderTextureDescriptor(4096,2048) {
                graphicsFormat=color,depthStencilFormat=depth,msaaSamples=1,useMipMap=false,autoGenerateMips=false
            }) {name=label,hideFlags=HideFlags.HideAndDontSave,filterMode=filter,wrapMode=TextureWrapMode.Clamp,anisoLevel=0,mipMapBias=0};
            if(!texture.Create() || texture.graphicsFormat!=color || texture.depthStencilFormat!=depth
                || texture.mipmapCount!=1 || texture.antiAliasing!=1 || texture.sRGB)
            {Destroy(texture);throw new NotSupportedException("Exact role resource unavailable: "+label);}
            return texture;
        }
        void RequireAlive(){if(disposed)throw new ObjectDisposedException(nameof(EndfieldNativeRoleCasterChainCandidateV3));}
        static void Destroy(Object value){if(value!=null){if(value is RenderTexture target)target.Release();if(Application.isPlaying)Object.Destroy(value);else Object.DestroyImmediate(value);}}
        public void Dispose()
        {
            if(disposed)return;
            resolve?.Dispose();Destroy(bridge);Destroy(NativeDepthAtlas);Destroy(ResolverAtlas);disposed=true;
        }
    }
}
