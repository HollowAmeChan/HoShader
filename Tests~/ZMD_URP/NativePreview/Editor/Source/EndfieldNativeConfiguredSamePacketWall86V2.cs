using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using HoShader.ZMDURP.ResearchAnimatedGpuStagesV2;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchAnimatedConfiguredGpuStagesV2
{
    /// <summary>Original rigid GeoSphere001 and unchanged source VS/PS program.
    /// Only declared camera fields receive the current same-packet camera. The
    /// source-authored dynamic raster/blend/stencil resolution and Repeat main
    /// sampler are explicit; live D3D11 creation/GetDesc and original whole-draw
    /// numerical parity remain separate gates. No fullscreen geometry substitute.</summary>
    public sealed class EndfieldNativeConfiguredSamePacketWall86V2:IDisposable
    {
        public sealed class Frozen
        {public readonly NativeGpuFrameStampV1 Stamp;readonly byte[][] cb;internal Frozen(NativeGpuFrameStampV1 stamp,byte[][] constants){Stamp=stamp;cb=Clone(constants);}public byte[][] CopyConstants()=>Clone(cb);}
        static readonly int[] Sizes={32,1312,1760,65520,304,448,1760,65360,464};
        static readonly string[] Names={"EndfieldWallVertexObjectCB","EndfieldWallVertexViewCB","EndfieldWallVertexGlobalCB","EndfieldWallVertexDrawCB","EndfieldWallVertexMaterialCB","EndfieldWallViewCB","EndfieldWallGlobalCB","EndfieldWallDrawCB","EndfieldWallMaterialCB"};
        readonly byte[][] originals;readonly ComputeBuffer[] buffers=new ComputeBuffer[9];readonly Material material;readonly Mesh mesh;readonly bool invertCulling;
        NativeGpuFrameStampV1 stamp;bool applied,pending,disposed;
        public bool IsGpuUsePending=>pending;
        public EndfieldNativeConfiguredSamePacketWall86V2(Shader shader,Mesh exactOriginalMesh,byte[][] originalNineConstants,Texture originalSrgbBc7,Texture explicitInactiveNoise,bool explicitInvertCulling)
        {
            if(shader==null||shader.name!="Hidden/HoShader/Endfield/Research/SamePacketWall86V1"||!shader.isSupported)throw new ArgumentException("Fresh original-program source-state wall86 shader required.");
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||!SystemInfo.usesReversedZBuffer)throw new NotSupportedException("Explicit D3D11 reversed-Z wall route only.");
            if(exactOriginalMesh==null||exactOriginalMesh.vertexCount!=1028||exactOriginalMesh.subMeshCount!=1||exactOriginalMesh.GetIndexCount(0)!=5400||exactOriginalMesh.GetTopology(0)!=MeshTopology.Triangles)throw new ArgumentException("Exact original GeoSphere001 1028v5400i required.");
            Validate(originalNineConstants);originals=Clone(originalNineConstants);mesh=exactOriginalMesh;invertCulling=explicitInvertCulling;
            if(originalSrgbBc7==null||originalSrgbBc7.graphicsFormat!=GraphicsFormat.RGBA_BC7_SRGB||originalSrgbBc7.width!=2048||originalSrgbBc7.height!=2048||originalSrgbBc7.mipmapCount!=12||originalSrgbBc7.filterMode!=FilterMode.Bilinear||originalSrgbBc7.wrapModeU!=TextureWrapMode.Repeat||originalSrgbBc7.wrapModeV!=TextureWrapMode.Repeat||originalSrgbBc7.wrapModeW!=TextureWrapMode.Repeat||originalSrgbBc7.anisoLevel!=1||originalSrgbBc7.mipMapBias!=0||explicitInactiveNoise==null)throw new ArgumentException("Explicit original BC7 sRGB/12mips/BilinearRepeat/aniso1/bias0 and qualified noise control required.");
            try{material=new Material(shader){name="Current same-packet original rigid wall86",hideFlags=HideFlags.HideAndDontSave};for(int i=0;i<9;i++){buffers[i]=new ComputeBuffer(Sizes[i]/4,4,ComputeBufferType.Constant);material.SetConstantBuffer(Shader.PropertyToID(Names[i]),buffers[i],0,Sizes[i]);}material.SetTexture("_MainTex",originalSrgbBc7);material.SetTexture("_InkWashDistortNoiseTex",explicitInactiveNoise);}catch{Dispose();throw;}
        }
        public Frozen Freeze(NativeConfiguredStageCameraRowsV2 camera)
        {Alive();if(camera==null)throw new ArgumentNullException(nameof(camera));var c=Clone(originals);c[1]=camera.PatchTransform(c[1]);c[5]=camera.PatchTransform(c[5]);c[2]=camera.PatchGlobal(c[2]);c[6]=camera.PatchGlobal(c[6]);Validate(c);return new Frozen(camera.Stamp,c);}
        public void ApplyFramePacket(Frozen frame)
        {Idle();if(frame==null)throw new ArgumentNullException(nameof(frame));var c=frame.CopyConstants();Validate(c);for(int i=0;i<9;i++){var words=new uint[Sizes[i]/4];Buffer.BlockCopy(c[i],0,words,0,Sizes[i]);buffers[i].SetData(words);}stamp=frame.Stamp;applied=true;}
        public void Record(CommandBuffer cmd,RenderTexture hdr,RenderTexture motion,RenderTexture depth,NativeGpuFrameStampV1 expected)
        {
            Alive();if(!applied||pending||cmd==null)throw new InvalidOperationException("Apply exactly one current wall packet before Record.");stamp.Require(expected);
            if(hdr==null||motion==null||depth==null||!hdr.IsCreated()||!motion.IsCreated()||!depth.IsCreated()||hdr.width!=2560||hdr.height!=1600||motion.width!=2560||motion.height!=1600||depth.width!=2560||depth.height!=1600||hdr.graphicsFormat!=GraphicsFormat.B10G11R11_UFloatPack32||motion.graphicsFormat!=GraphicsFormat.A2B10G10R10_UNormPack32||depth.depthStencilFormat!=GraphicsFormat.D32_SFloat_S8_UInt)throw new InvalidDataException("Current native R11/R10/D32S8 wall products required.");
            pending=true;cmd.SetRenderTarget(new[]{new RenderTargetIdentifier(hdr),new RenderTargetIdentifier(motion)},depth);cmd.SetViewport(new Rect(0,0,2560,1600));cmd.SetInvertCulling(invertCulling);cmd.DrawMesh(mesh,Matrix4x4.identity,material,0,0);cmd.SetInvertCulling(false);
        }
        public void AcknowledgeGpuCompletion(NativeGpuFrameStampV1 expected){Alive();if(!pending)throw new InvalidOperationException("No wall GPU use pending.");stamp.Require(expected);pending=false;}
        static void Validate(byte[][] c){if(c?.Length!=9||Enumerable.Range(0,9).Any(i=>c[i]?.Length!=Sizes[i])||BitConverter.ToUInt32(c[3],76)!=0)throw new InvalidDataException("All exact original rigid wall nine CB windows required.");foreach(var p in new[]{new[]{1,5,448},new[]{2,6,1760},new[]{3,7,65360},new[]{4,8,304}})if(!c[p[0]].Take(p[2]).SequenceEqual(c[p[1]].Take(p[2])))throw new InvalidDataException("Original wall shared VS/PS prefixes changed.");}
        static byte[][] Clone(byte[][] c)=>c.Select(b=>(byte[])b.Clone()).ToArray();
        void Alive(){if(disposed)throw new ObjectDisposedException(GetType().Name);}void Idle(){Alive();if(pending)throw new InvalidOperationException("Retain wall CBs/material until real GPU completion.");}
        public void Dispose(){if(disposed)return;Idle();foreach(var b in buffers)b?.Dispose();if(material!=null){if(Application.isPlaying)Object.Destroy(material);else Object.DestroyImmediate(material);}disposed=true;}
    }
}
