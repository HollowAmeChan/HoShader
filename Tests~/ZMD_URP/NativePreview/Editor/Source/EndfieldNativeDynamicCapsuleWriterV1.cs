using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;

namespace HoShader.ZMDURP.ResearchDynamicCapsuleV1
{
    [Serializable] public sealed class NativeCapsuleLocalBindingV1
    {
        public int index;
        public string sourceIdentity,sourceBonePath,sourceRootName;
        public float[] sourceOffset,sourceEulerDegrees;
        public float sourceRadius,sourceHeight,sourceIntensity;
        public bool sourceEnabled,serializedIsFoot,forceRenderByVerifiedManagedNameRule;
    }
    [Serializable] public sealed class NativeCapsuleLocalContractV1
    {
        public string schema;
        public NativeCapsuleLocalBindingV1[] records;
    }
    public sealed class NativeDynamicCapsuleFrameV1
    {
        readonly byte[] bytes;
        readonly int[] order;
        public string CameraIdentity { get; }
        public long SourceFrame { get; }
        public string LocalContractSha256 { get; }
        public string SelectionProvenance { get; }
        public int Count => order.Length;
        // Same-input/new-Animator consistency and captured original algorithm
        // equality are separate claims. Neither flag may be promoted by caller.
        public bool OriginalCapturedNumericGatePassed => false;
        public bool NativeRuntimeCullOrderRecovered => false;
        internal NativeDynamicCapsuleFrameV1(byte[] data,int[] selected,NativeFramePoseV1 pose,string sha,string provenance)
        { bytes=data;order=(int[])selected.Clone();CameraIdentity=pose.cameraIdentity;SourceFrame=pose.stamp;LocalContractSha256=sha;SelectionProvenance=provenance; }
        public byte[] CopyPhysicalConstants() => (byte[])bytes.Clone();
        public int[] CopySourceSelection() => (int[])order.Clone();
        public void RequireSamePose(NativeFramePoseV1 pose)
        {
            if(pose==null||pose.stamp!=SourceFrame||pose.cameraIdentity!=CameraIdentity)
                throw new InvalidDataException("Capsules must identify the exact same current camera/source frame.");
        }
    }
    /// <summary>
    /// CPU-only bounded source-local capsule writer. No capture endpoints, frozen
    /// output buffer, file I/O, Unity API or GPU resource is accepted here.
    /// Geometry follows statically verified native writer17c380 and its helper
    /// operation order. MathF sin/cos and reconstructed Transform matrix bits are
    /// not original-game libm equivalence. Caller supplies explicit ordered
    /// selection because native manager cull/filter/order is not yet recovered.
    /// </summary>
    public sealed class EndfieldNativeDynamicCapsuleWriterV1
    {
        readonly NativeCapsuleLocalBindingV1[] locals;
        public string LocalContractSha256 { get; }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        public EndfieldNativeDynamicCapsuleWriterV1(NativeCapsuleLocalContractV1 contract,string pinnedContractSha256)
        {
            if(contract?.schema!="endfield-original-capsule-source-local-bindings-v1"||contract.records?.Length!=10
                ||pinnedContractSha256?.Length!=64||!pinnedContractSha256.All(Uri.IsHexDigit))
                throw new ArgumentException("Pin the recovered ten-capsule source-local contract.");
            locals=new NativeCapsuleLocalBindingV1[10];LocalContractSha256=pinnedContractSha256.ToUpperInvariant();
            for(int i=0;i<10;i++)
            {
                var s=contract.records[i];
                if(s==null||s.index!=i||string.IsNullOrEmpty(s.sourceIdentity)||string.IsNullOrEmpty(s.sourceBonePath)||string.IsNullOrEmpty(s.sourceRootName)
                    ||s.sourceOffset?.Length!=3||s.sourceEulerDegrees?.Length!=3||s.sourceOffset.Concat(s.sourceEulerDegrees).Any(v=>!Finite(v))
                    ||!Finite(s.sourceRadius)||s.sourceRadius<=0||!Finite(s.sourceHeight)||s.sourceHeight<=0||!Finite(s.sourceIntensity))
                    throw new ArgumentException("Complete finite original ordered capsule inputs required at "+i);
                bool force=s.sourceRootName=="Bip001_R_Foot"||s.sourceRootName=="Bip001_L_Foot";
                if(force!=s.forceRenderByVerifiedManagedNameRule)throw new ArgumentException("Force-render comes from original ankle name matching.");
                locals[i]=new NativeCapsuleLocalBindingV1{index=i,sourceIdentity=s.sourceIdentity,sourceBonePath=s.sourceBonePath,sourceRootName=s.sourceRootName,
                    sourceOffset=(float[])s.sourceOffset.Clone(),sourceEulerDegrees=(float[])s.sourceEulerDegrees.Clone(),sourceRadius=s.sourceRadius,sourceHeight=s.sourceHeight,
                    sourceIntensity=s.sourceIntensity,sourceEnabled=s.sourceEnabled,serializedIsFoot=s.serializedIsFoot,forceRenderByVerifiedManagedNameRule=force};
            }
            if(locals.Select(x=>x.sourceIdentity).Distinct(StringComparer.Ordinal).Count()!=10)throw new ArgumentException("Ten original capsule roots must remain distinct.");
        }
        public NativeDynamicCapsuleFrameV1 EmitSelected(NativeFramePoseV1 current,int[] explicitOrderedSourceIndices,string selectionProvenance)
        {
            if(current==null||current.stamp<0||string.IsNullOrEmpty(current.cameraIdentity)||current.actorWorld==null
                ||explicitOrderedSourceIndices==null||explicitOrderedSourceIndices.Length>128||string.IsNullOrWhiteSpace(selectionProvenance))
                throw new ArgumentException("Current real pose and explicit ordered selection/provenance are required.");
            var selected=(int[])explicitOrderedSourceIndices.Clone();
            if(selected.Distinct().Count()!=selected.Length||selected.Any(i=>i<0||i>=locals.Length))throw new ArgumentException("Invalid or repeated original capsule selection.");
            var result=new byte[6400];Put(result,0,selected.Length);
            for(int output=0;output<selected.Length;output++)
            {
                var binding=locals[selected[output]];
                if(!binding.sourceEnabled)throw new InvalidDataException("Explicit selection includes a disabled source component.");
                if(!current.sourceBoneWorld.TryGetValue(binding.sourceIdentity,out var bone)||bone==null)
                    throw new InvalidDataException("Do not fall back to captured capsule data: missing bone "+binding.sourceIdentity);
                bone.RequireAffine();var world=bone.FloatColumns();var local=LocalMatrix(binding.sourceOffset,binding.sourceEulerDegrees);var combined=MatrixMultiply(world,local);
                float x=Add(Add(Mul(1,combined[4]),Mul(0,combined[0])),Mul(0,combined[8]));
                float y=Add(Add(Mul(1,combined[5]),Mul(0,combined[1])),Mul(0,combined[9]));
                float z=Add(Add(Mul(1,combined[6]),Mul(0,combined[2])),Mul(0,combined[10]));
                float squared=Add(Add(Mul(x,x),Mul(y,y)),Mul(z,z)),length=MathF.Sqrt(squared);
                if(!Finite(length)||length<=0)throw new InvalidDataException("Native direction input is degenerate; no guessed normal is permitted.");
                x=Div(x,length);y=Div(y,length);z=Div(z,length);
                float r=binding.sourceRadius,h=Add(r,r)<=binding.sourceHeight?binding.sourceHeight:Add(r,r);
                float span=Sub(Mul(h,.5f),r),dx=Mul(span,x),dy=Mul(span,y),dz=Mul(span,z);
                float intensity=binding.sourceIntensity;if(intensity<.01f)intensity=.01f;else if(intensity>2)intensity=2;
                float[] values={Sub(combined[12],dx),Sub(combined[13],dy),Sub(combined[14],dz),r,
                    Add(dx,combined[12]),Add(dy,combined[13]),Add(dz,combined[14]),h,x,y,z,intensity};
                for(int n=0;n<12;n++){if(!Finite(values[n]))throw new InvalidDataException("Nonfinite capsule output.");Put(result,16+48*output+4*n,values[n]);}
            }
            return new NativeDynamicCapsuleFrameV1(result,selected,current,LocalContractSha256,selectionProvenance);
        }
        // Separate calls prohibit an optimizing JIT from contracting the original
        // independent scalar instructions into a fused multiply-add expression.
        [MethodImpl(MethodImplOptions.NoInlining)] static float Mul(float a,float b)=>a*b;
        [MethodImpl(MethodImplOptions.NoInlining)] static float Add(float a,float b)=>a+b;
        [MethodImpl(MethodImplOptions.NoInlining)] static float Sub(float a,float b)=>a-b;
        [MethodImpl(MethodImplOptions.NoInlining)] static float Div(float a,float b)=>a/b;
        static float[] QuaternionMultiply(float[] a,float[] b)=>new[]{
            Sub(Add(Add(Mul(b[3],a[0]),Mul(a[3],b[0])),Mul(a[1],b[2])),Mul(a[2],b[1])),
            Sub(Add(Add(Mul(a[1],b[3]),Mul(a[3],b[1])),Mul(a[2],b[0])),Mul(b[2],a[0])),
            Sub(Add(Add(Mul(a[2],b[3]),Mul(a[3],b[2])),Mul(b[1],a[0])),Mul(a[1],b[0])),
            Sub(Sub(Sub(Mul(a[3],b[3]),Mul(a[0],b[0])),Mul(a[1],b[1])),Mul(a[2],b[2]))};
        static float[] LocalMatrix(float[] offset,float[] euler)
        {
            var s=new float[3];var c=new float[3];
            for(int n=0;n<3;n++){float angle=Mul(Mul(euler[n],0.01745329238474369f),.5f);s[n]=MathF.Sin(angle);c[n]=MathF.Cos(angle);}
            var q=QuaternionMultiply(QuaternionMultiply(new[]{0,s[1],0,c[1]},new[]{s[0],0,0,c[0]}),new[]{0,0,s[2],c[2]});
            float x=q[0],y=q[1],z=q[2],w=q[3],xx=Add(x,x),yy=Add(y,y),zz=Add(z,z),x2=Mul(xx,x),xw=Mul(xx,w);
            var m=new float[16];m[0]=Sub(1,Add(Mul(zz,z),Mul(yy,y)));m[1]=Add(Mul(zz,w),Mul(yy,x));m[4]=Sub(Mul(yy,x),Mul(zz,w));
            m[2]=Sub(Mul(zz,x),Mul(yy,w));m[8]=Add(Mul(yy,w),Mul(zz,x));m[9]=Sub(Mul(zz,y),xw);m[6]=Add(xw,Mul(zz,y));
            m[5]=Sub(1,Add(Mul(zz,z),x2));m[10]=Sub(1,Add(Mul(yy,y),x2));m[12]=offset[0];m[13]=offset[1];m[14]=offset[2];m[15]=1;return m;
        }
        static float[] MatrixMultiply(float[] a,float[] b)
        {
            var result=new float[16];for(int col=0;col<4;col++)for(int row=0;row<4;row++)
                result[col*4+row]=Add(Add(Add(Mul(b[col*4+1],a[4+row]),Mul(b[col*4],a[row])),Mul(b[col*4+2],a[8+row])),Mul(b[col*4+3],a[12+row]));
            return result;
        }
        static void Put(byte[] data,int offset,float value)
        { var bytes=BitConverter.GetBytes(value);if(!BitConverter.IsLittleEndian)Array.Reverse(bytes);Buffer.BlockCopy(bytes,0,data,offset,4); }
    }
}
