using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HoShader.ZMDURP.ResearchAnimatedBridgeV1
{
    // CPU-only math and byte emitter. No Unity, graphics API, file I/O or capture dependency.
    // Logical matrices multiply column vectors. Source bindpose storage is explicit V2.
    public sealed class NativeMatrixV1
    {
        readonly double[] values;
        public double this[int row, int column] => values[column * 4 + row];
        public NativeMatrixV1(double[] columnMajor)
        {
            if (columnMajor == null || columnMajor.Length != 16 || columnMajor.Any(x => double.IsNaN(x) || double.IsInfinity(x)))
                throw new ArgumentException("A finite logical 4x4 column-major matrix is required.");
            values = (double[])columnMajor.Clone();
        }
        public NativeMatrixV1(float[] columnMajor) : this(columnMajor == null ? null : Array.ConvertAll(columnMajor, x => (double)x)) { }
        public double[] Columns() => (double[])values.Clone();
        public float[] FloatColumns() => Array.ConvertAll(values, CheckedFloat);
        public static NativeMatrixV1 Identity => new NativeMatrixV1(new double[] { 1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1 });
        public static NativeMatrixV1 Translation(double x, double y, double z) => new NativeMatrixV1(new double[] { 1,0,0,0, 0,1,0,0, 0,0,1,0, x,y,z,1 });
        public static NativeMatrixV1 operator *(NativeMatrixV1 a, NativeMatrixV1 b)
        {
            var c = new double[16];
            for (int col = 0; col < 4; col++) for (int row = 0; row < 4; row++)
                for (int k = 0; k < 4; k++) c[col * 4 + row] += a[row,k] * b[k,col];
            return new NativeMatrixV1(c);
        }
        public NativeMatrixV1 Inverse()
        {
            var a = new double[4,8];
            for (int r=0;r<4;r++) for(int c=0;c<4;c++) { a[r,c]=this[r,c]; a[r,c+4]=r==c?1:0; }
            for(int k=0;k<4;k++)
            {
                int pivot=k;for(int r=k+1;r<4;r++)if(Math.Abs(a[r,k])>Math.Abs(a[pivot,k]))pivot=r;
                if(Math.Abs(a[pivot,k])<1e-14)throw new InvalidDataException("Singular source/actor matrix.");
                if(pivot!=k)for(int c=0;c<8;c++){double v=a[k,c];a[k,c]=a[pivot,c];a[pivot,c]=v;}
                double scale=a[k,k];for(int c=0;c<8;c++)a[k,c]/=scale;
                for(int r=0;r<4;r++)if(r!=k){double factor=a[r,k];for(int c=0;c<8;c++)a[r,c]-=factor*a[k,c];}
            }
            var result=new double[16];for(int c=0;c<4;c++)for(int r=0;r<4;r++)result[c*4+r]=a[r,c+4];
            return new NativeMatrixV1(result);
        }
        public void RequireAffine()
        {
            if (Math.Abs(this[3,0])+Math.Abs(this[3,1])+Math.Abs(this[3,2])+Math.Abs(this[3,3]-1)>1e-7)
                throw new InvalidDataException("Source palette matrix must be affine; a transposed serialized bindpose is not valid.");
        }
        public static float CheckedFloat(double v)
        {
            float f=(float)v;if(float.IsNaN(f)||float.IsInfinity(f))throw new InvalidDataException("Matrix is outside finite float32 range.");return f;
        }
    }

    [Serializable] public sealed class NativeSourceBoneV2
    {
        public int sourceIndex; public string path,cab,pathId;
        public float[] bindposeColumnMajor,bindposeSerializedRowMajor;
        public string Identity => cab+":"+pathId;
    }
    [Serializable] public sealed class NativeSourceRendererV2
    {
        public string name,rendererPath,cab,pathId,rootPath,rootCab,rootPathId;
        public int boneCount; public NativeSourceBoneV2[] bones;
        public string RootIdentity => rootCab+":"+rootPathId;
    }
    [Serializable] public sealed class NativeBindingContractV2
    {
        public string schema; public NativeSourceRendererV2[] renderers;
        public void Validate()
        {
            if(schema!="endfield-native-animation-source-bones-bindposes-v2"||renderers==null||renderers.Length!=12
                ||renderers.Select(x=>x.name).Distinct().Count()!=12||renderers.Sum(x=>x.boneCount)!=400)
                throw new InvalidDataException("Explicit original twelve-renderer, 400-slot V2 contract required.");
            foreach(var r in renderers)
            {
                if(r.bones==null||r.bones.Length!=r.boneCount||string.IsNullOrEmpty(r.rootCab)||string.IsNullOrEmpty(r.rootPathId))
                    throw new InvalidDataException("Original renderer bone/root contract incomplete: "+r.name);
                for(int i=0;i<r.bones.Length;i++)
                {
                    var b=r.bones[i];if(b.sourceIndex!=i||string.IsNullOrEmpty(b.cab)||string.IsNullOrEmpty(b.pathId)||string.IsNullOrEmpty(b.path))
                        throw new InvalidDataException("Source bone slot order/identity invalid: "+r.name+"/"+i);
                    var m=new NativeMatrixV1(b.bindposeColumnMajor);m.RequireAffine();m.Inverse();
                    if(b.bindposeSerializedRowMajor==null||b.bindposeSerializedRowMajor.Length!=16)throw new InvalidDataException("Original serialized bindpose must remain auditable.");
                    for(int row=0;row<4;row++)for(int col=0;col<4;col++)if(m[row,col]!=b.bindposeSerializedRowMajor[row*4+col])
                        throw new InvalidDataException("Original serialized row-major/explicit column-major conversion drift.");
                }
            }
        }
    }
    public sealed class NativeFramePoseV1
    {
        public long stamp; public string cameraIdentity;
        public NativeMatrixV1 actorWorld;
        public readonly Dictionary<string,NativeMatrixV1> sourceBoneWorld=new Dictionary<string,NativeMatrixV1>(StringComparer.Ordinal);
    }
    public sealed class NativeCameraFrameV1
    {
        public long stamp; public string cameraIdentity;
        public NativeMatrixV1 relativeViewProjection;
        public double[] origin,jitter;
        public void Validate()
        {
            if(relativeViewProjection==null||origin==null||origin.Length!=3||jitter==null||jitter.Length!=2
                ||origin.Concat(jitter).Any(x=>double.IsNaN(x)||double.IsInfinity(x))||string.IsNullOrEmpty(cameraIdentity))
                throw new InvalidDataException("Explicit finite native camera fields are required.");
        }
    }
    public sealed class NativeRendererFrameV1
    {
        public string rendererName; public bool ready; public string[] missingIdentities;
        public uint currentBaseRow,previousBaseRow; public int sourceBoneCount;
    }
    public sealed class NativePackedFrameV1
    {
        public byte[] palette;public int usedRows;public long currentStamp,previousStamp;public string cameraIdentity;
        public NativeRendererFrameV1[] renderers;
    }

    public static class EndfieldNativeAnimatedFrameCoreV1
    {
        // Fixed deterministic regions for all twelve renderers, even if one is rejected.
        // Headers are rootBone WORLD affine rows. Bone rows are ACTOR-RELATIVE world*bindpose.
        public static NativePackedFrameV1 Pack(NativeBindingContractV2 contract,NativeFramePoseV1 current,NativeFramePoseV1 previous,int paletteCapacityBytes=0)
        {
            contract.Validate();ValidatePair(current,previous);
            int usedRows=contract.renderers.Sum(r=>2*(3+3*r.boneCount));
            int bytes=paletteCapacityBytes==0?checked(usedRows*16):paletteCapacityBytes;
            if(bytes<usedRows*16||bytes%16!=0)throw new ArgumentException("Explicit palette capacity cannot truncate source-order regions.");
            var result=new NativePackedFrameV1{palette=new byte[bytes],usedRows=usedRows,currentStamp=current.stamp,previousStamp=previous.stamp,
                cameraIdentity=current.cameraIdentity,renderers=new NativeRendererFrameV1[contract.renderers.Length]};
            int baseRow=0;
            for(int index=0;index<contract.renderers.Length;index++)
            {
                var r=contract.renderers[index];int count=3+3*r.boneCount;
                var ids=r.bones.Select(b=>b.Identity).Concat(new[]{r.RootIdentity}).Distinct().ToArray();
                var missing=ids.Where(id=>!current.sourceBoneWorld.ContainsKey(id)||!previous.sourceBoneWorld.ContainsKey(id)).ToArray();
                var row=new NativeRendererFrameV1{rendererName=r.name,sourceBoneCount=r.boneCount,currentBaseRow=(uint)baseRow,
                    previousBaseRow=(uint)(baseRow+count),missingIdentities=missing,ready=missing.Length==0};
                result.renderers[index]=row;
                if(row.ready)
                {
                    WritePose(result.palette,baseRow,r,current);WritePose(result.palette,baseRow+count,r,previous);
                }
                baseRow+=2*count;
            }
            return result;
        }
        static void WritePose(byte[] target,int start,NativeSourceRendererV2 renderer,NativeFramePoseV1 pose)
        {
            WriteAffineRows(target,start,pose.sourceBoneWorld[renderer.RootIdentity]);
            var inv=pose.actorWorld.Inverse();
            foreach(var b in renderer.bones)
                WriteAffineRows(target,start+3+3*b.sourceIndex,inv*pose.sourceBoneWorld[b.Identity]*new NativeMatrixV1(b.bindposeColumnMajor));
        }
        static void ValidatePair(NativeFramePoseV1 current,NativeFramePoseV1 previous)
        {
            if(current==null||previous==null||current.actorWorld==null||previous.actorWorld==null||current.stamp<=previous.stamp
                ||string.IsNullOrEmpty(current.cameraIdentity)||current.cameraIdentity!=previous.cameraIdentity)
                throw new InvalidDataException("Genuine monotonically stamped same-camera current and previous snapshots are required; first frame cannot draw.");
            current.actorWorld.RequireAffine();previous.actorWorld.RequireAffine();
        }
        public static void WriteAffineRows(byte[] target,int rowBase,NativeMatrixV1 matrix)
        {
            matrix.RequireAffine();RequireExtent(target,checked((rowBase+3)*16));
            for(int r=0;r<3;r++)for(int c=0;c<4;c++)PutFloat(target,rowBase*16+r*16+c*4,matrix[r,c]);
        }
        // Patches only named source fields. Other per-material, flag and dependency bytes survive.
        public static byte[] EmitInstance(byte[] originalCB2,NativeRendererFrameV1 renderer,NativeFramePoseV1 current,NativeFramePoseV1 previous)
        {
            ValidatePair(current,previous);RequireExtent(originalCB2,11*16);
            if(renderer==null||!renderer.ready)throw new InvalidDataException("Rejected renderer cannot emit draw constants.");
            var result=(byte[])originalCB2.Clone();WriteColumns(result,0,current.actorWorld);WriteColumns(result,6,previous.actorWorld);
            PutUInt(result,5*16,renderer.currentBaseRow);PutUInt(result,5*16+4,renderer.previousBaseRow);
            // Original VS b2[10].x>=1 selects genuine prior palette, rather than TEXCOORD4/current fallback.
            PutFloat(result,10*16,1);return result;
        }
        public static byte[] EmitCameraCB0(byte[] originalCB0,NativeCameraFrameV1 current,NativeCameraFrameV1 previous)
        {
            ValidateCameras(current,previous);RequireExtent(originalCB0,82*16);var result=(byte[])originalCB0.Clone();
            WriteColumns(result,32,current.relativeViewProjection);WriteColumns(result,57,previous.relativeViewProjection);
            for(int i=0;i<3;i++){PutFloat(result,44*16+i*4,current.origin[i]);PutFloat(result,81*16+i*4,previous.origin[i]);}
            return result;
        }
        public static byte[] EmitCameraCB1(byte[] originalCB1,NativeCameraFrameV1 current)
        {
            current.Validate();RequireExtent(originalCB1,20*16);var result=(byte[])originalCB1.Clone();
            PutFloat(result,19*16+8,current.jitter[0]);PutFloat(result,19*16+12,current.jitter[1]);return result;
        }
        // Native role caster VS has its instance block at b1 and WORLD shadow VP at b2.
        // The caller must supply an explicit world-space light matrix from the same frame.
        public static byte[] EmitWorldShadowViewProjection(byte[] originalShadowCB2,NativeMatrixV1 worldShadowViewProjection)
        {
            RequireExtent(originalShadowCB2,4*16);if(worldShadowViewProjection==null)throw new ArgumentNullException(nameof(worldShadowViewProjection));
            var result=(byte[])originalShadowCB2.Clone();WriteColumns(result,0,worldShadowViewProjection);return result;
        }
        static void ValidateCameras(NativeCameraFrameV1 current,NativeCameraFrameV1 previous)
        {
            if(current==null||previous==null)throw new ArgumentNullException("camera");current.Validate();previous.Validate();
            if(current.cameraIdentity!=previous.cameraIdentity||current.stamp<=previous.stamp)
                throw new InvalidDataException("Camera history cannot be synthesized or borrowed from another camera.");
        }
        static void WriteColumns(byte[] target,int rowBase,NativeMatrixV1 matrix)
        {
            RequireExtent(target,(rowBase+4)*16);for(int col=0;col<4;col++)for(int row=0;row<4;row++)PutFloat(target,(rowBase+col)*16+row*4,matrix[row,col]);
        }
        static void PutFloat(byte[] target,int offset,double value) { var b=BitConverter.GetBytes(NativeMatrixV1.CheckedFloat(value));if(!BitConverter.IsLittleEndian)Array.Reverse(b);Buffer.BlockCopy(b,0,target,offset,4); }
        static void PutUInt(byte[] target,int offset,uint value) { var b=BitConverter.GetBytes(value);if(!BitConverter.IsLittleEndian)Array.Reverse(b);Buffer.BlockCopy(b,0,target,offset,4); }
        static void RequireExtent(byte[] bytes,int extent) { if(bytes==null||bytes.Length<extent||bytes.Length%16!=0)throw new InvalidDataException("Native float4 byte extent is incomplete."); }
    }
}
