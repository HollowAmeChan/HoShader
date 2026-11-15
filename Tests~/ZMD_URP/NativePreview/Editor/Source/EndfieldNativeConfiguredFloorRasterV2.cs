using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchAnimatedConfiguredGpuStagesV2
{
    /// <summary>Research same-packet wrapper of the locked source floor54 V6 and
    /// source floor87 V5 programs. Source87's unresolved packed-code differences
    /// are retained as an explicit qualification, not a reason to omit the floor.
    /// There is no color/depth capture upload, clear, blit or scene modification.</summary>
    public sealed class EndfieldNativeConfiguredFloorRasterV2:IDisposable
    {
        public sealed class Frozen
        {
            public readonly NativeGpuFrameStampV1 Stamp;readonly byte[][] a,b;
            internal Frozen(NativeGpuFrameStampV1 stamp,byte[][] floor54,byte[][] floor87){Stamp=stamp;a=Clone(floor54);b=Clone(floor87);}
            public byte[][] Copy54()=>Clone(a);public byte[][] Copy87()=>Clone(b);
        }
        static readonly int[] Size54={1312,320,65456,448,448,112},Size87={1312,320,65456,720,1408,112};
        readonly byte[][] original54,original87;readonly ComputeBuffer[][] buffers={new ComputeBuffer[6],new ComputeBuffer[6]};readonly Material[] material=new Material[2];readonly Mesh mesh;
        NativeGpuFrameStampV1 stamp;bool disposed,pending,applied;bool recorded54,recorded87;
        public bool OriginalFloor87RasterAccepted=>false;
        public bool IsGpuUsePending=>pending;
        public EndfieldNativeConfiguredFloorRasterV2(Shader source54V6,Shader source87V5,byte[] exactVertices80,byte[] exactIndices12,byte[][] source54Constants,byte[][] source87Constants,Texture sourceSdf,Texture sourceFloorBase)
        {
            if(source54V6==null||source54V6.name!="Hidden/HoShader/Research/NativeFloor54MotionVectorV6"||source87V5==null||source87V5.name!="Hidden/HoShader/Research/NativeFloor87PhysicalV5")throw new ArgumentException("Exact accepted54 V6 and explicit unaccepted87 V5 shader wrappers required.");
            ValidateBytes(source54Constants,Size54);ValidateBytes(source87Constants,Size87);original54=Clone(source54Constants);original87=Clone(source87Constants);
            if(NativeGpuFrameStampV1.Hash(exactVertices80)!="B96FC65EA655F029852FB81F7B8EBA43B538A3B3586AE0B7C018F4E005135719"||NativeGpuFrameStampV1.Hash(exactIndices12)!="87A2848D2D137388DAE050EE16920AF5B5808427AA09D0F85B52075BFFA3879E")throw new InvalidDataException("Exact original four-vertex/six-index floor IA required.");
            if(sourceSdf==null||sourceFloorBase==null||sourceSdf.graphicsFormat!=GraphicsFormat.RGBA_BC7_UNorm||sourceFloorBase.graphicsFormat!=GraphicsFormat.RGBA_BC7_UNorm||sourceSdf.width!=2048||sourceSdf.height!=2048||sourceFloorBase.width!=2048||sourceFloorBase.height!=2048)throw new InvalidDataException("Explicit original floor SDF/base BC7 textures required.");
            mesh=new Mesh{name="Source floor54/87 original4v6i",hideFlags=HideFlags.HideAndDontSave};
            try
            {
                mesh.SetVertexBufferParams(4,new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));mesh.SetVertexBufferData(exactVertices80,0,0,80,0,MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);mesh.SetIndexBufferParams(6,IndexFormat.UInt16);mesh.SetIndexBufferData(exactIndices12,0,0,12,MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);mesh.subMeshCount=1;mesh.bounds=new Bounds(Vector3.zero,Vector3.one);mesh.SetSubMesh(0,new SubMeshDescriptor(0,6,MeshTopology.Triangles){firstVertex=0,vertexCount=4,bounds=mesh.bounds},MeshUpdateFlags.DontRecalculateBounds);
                for(int p=0;p<2;p++)
                {
                    material[p]=new Material(p==0?source54V6:source87V5){name="Same-packet source floor"+(p==0?54:87),hideFlags=HideFlags.HideAndDontSave};string prefix=p==0?"EFF54":"EFF87";string[] names={"EFFV_RawCB0","EFFV_RawCB1","EFFV_RawCB2",prefix+"_RawCB0",prefix+"_RawCB1",prefix+"_RawCB2"};var sizes=p==0?Size54:Size87;
                    for(int c=0;c<6;c++){buffers[p][c]=new ComputeBuffer(sizes[c]/4,4,ComputeBufferType.Constant);material[p].SetConstantBuffer(Shader.PropertyToID(names[c]),buffers[p][c],0,sizes[c]);}
                    material[p].SetTexture("_EndfieldFloorSDF",sourceSdf);material[p].SetTexture("_EndfieldFloorBase",sourceFloorBase);
                }
            }
            catch{Dispose();throw;}
        }
        public Frozen Freeze(NativeConfiguredStageCameraRowsV2 camera)
        {
            if(camera==null)throw new ArgumentNullException(nameof(camera));Alive();var a=Clone(original54);var b=Clone(original87);
            foreach(var cb in new[]{a,b}){cb[0]=camera.PatchTransform(cb[0]);cb[1]=camera.PatchGlobal(cb[1]);cb[3]=camera.PatchTransform(cb[3]);cb[4]=camera.PatchGlobal(cb[4]);}
            if(BitConverter.ToSingle(b[4],83*16+8)!=0)throw new InvalidDataException("Original floor87 volumetric branch must remain disabled.");return new Frozen(camera.Stamp,a,b);
        }
        public void ApplyFramePacket(Frozen frame)
        {Idle();if(frame==null)throw new ArgumentNullException(nameof(frame));var a=frame.Copy54();var b=frame.Copy87();ValidateBytes(a,Size54);ValidateBytes(b,Size87);for(int p=0;p<2;p++)for(int c=0;c<6;c++)buffers[p][c].SetData(Words(p==0?a[c]:b[c]));stamp=frame.Stamp;applied=true;recorded54=false;recorded87=false;}
        public void Record54(CommandBuffer cmd,RenderTexture[] fiveRealMrt,RenderTexture sameFullDepthStencil,NativeGpuFrameStampV1 expected)
        {
            CheckFrame(cmd,expected);if(recorded54||fiveRealMrt?.Length!=5)throw new InvalidOperationException("One original54 draw requires the current five real PreGB MRTs.");CheckDepth(sameFullDepthStencil);for(int i=0;i<5;i++)if(fiveRealMrt[i]==null||!fiveRealMrt[i].IsCreated()||fiveRealMrt[i].width!=2560||fiveRealMrt[i].height!=1600)throw new InvalidDataException("Current full-size PreGB MRT required.");
            pending=true;recorded54=true;cmd.SetRenderTarget(fiveRealMrt.Select(t=>new RenderTargetIdentifier(t)).ToArray(),sameFullDepthStencil);cmd.SetViewport(new Rect(0,0,2560,1600));cmd.SetInvertCulling(false);cmd.DrawMesh(mesh,Matrix4x4.identity,material[0],0,0);
        }
        public void Record87(CommandBuffer cmd,RenderTexture existingHdr,RenderTexture existingMotion,RenderTexture sameFullDepthStencil,NativeGpuFrameStampV1 expected)
        {CheckFrame(cmd,expected);if(!recorded54||recorded87||existingHdr==null||existingMotion==null||existingHdr.graphicsFormat!=GraphicsFormat.B10G11R11_UFloatPack32||existingMotion.graphicsFormat!=GraphicsFormat.A2B10G10R10_UNormPack32)throw new InvalidOperationException("Source87 follows the current source54 on real R11/R10 products exactly once.");CheckDepth(sameFullDepthStencil);pending=true;recorded87=true;cmd.SetRenderTarget(new[]{new RenderTargetIdentifier(existingHdr),new RenderTargetIdentifier(existingMotion)},sameFullDepthStencil);cmd.SetViewport(new Rect(0,0,2560,1600));cmd.SetInvertCulling(false);cmd.DrawMesh(mesh,Matrix4x4.identity,material[1],0,0);}
        public void AcknowledgeGpuCompletion(NativeGpuFrameStampV1 expected){Alive();if(!pending)throw new InvalidOperationException("No floor GPU use pending.");stamp.Require(expected);pending=false;}
        void CheckFrame(CommandBuffer cmd,NativeGpuFrameStampV1 expected){Alive();if(!applied||cmd==null)throw new InvalidOperationException("Apply current floor inputs first.");stamp.Require(expected);}
        static void CheckDepth(RenderTexture t){if(t==null||!t.IsCreated()||t.width!=2560||t.height!=1600||t.depthStencilFormat!=GraphicsFormat.D32_SFloat_S8_UInt||t.antiAliasing!=1)throw new InvalidDataException("Current full native D32S8 required.");}
        static byte[][] Clone(byte[][] a)=>a.Select(b=>(byte[])b.Clone()).ToArray();
        static void ValidateBytes(byte[][] a,int[] sizes){if(a?.Length!=6||Enumerable.Range(0,6).Any(i=>a[i]?.Length!=sizes[i])||!a[0].Take(a[3].Length).SequenceEqual(a[3])||!a[1].SequenceEqual(a[4].Take(a[1].Length)))throw new InvalidDataException("Original floor CB extents and shared camera prefixes required.");}
        static uint[] Words(byte[] b){var w=new uint[b.Length/4];Buffer.BlockCopy(b,0,w,0,b.Length);return w;}
        void Alive(){if(disposed)throw new ObjectDisposedException(GetType().Name);}void Idle(){Alive();if(pending)throw new InvalidOperationException("Cannot update/dispose floor buffers before GPU completion.");}
        public void Dispose(){if(disposed)return;Idle();foreach(var a in buffers)foreach(var b in a)b?.Dispose();foreach(var m in material)if(m!=null){if(Application.isPlaying)Object.Destroy(m);else Object.DestroyImmediate(m);}if(mesh!=null){if(Application.isPlaying)Object.Destroy(mesh);else Object.DestroyImmediate(mesh);}disposed=true;}
    }
}
