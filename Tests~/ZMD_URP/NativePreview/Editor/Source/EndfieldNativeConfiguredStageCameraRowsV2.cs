using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;

namespace HoShader.ZMDURP.ResearchAnimatedConfiguredGpuStagesV2
{
    /// <summary>Explicit perspective reversed-Z D3D11 render-into-texture camera
    /// producer. Starts from the exact float32 VP/origin/jitter emitted by the
    /// physically gated source VS bridge. Absolute jittered InvVP and View are
    /// coherent derived rows, not a claim of original-game CPU numerical parity.
    /// Serialized field ownership is recovered separately; no light/fog/time or
    /// material bytes are copied from a different camera or rewritten.</summary>
    public sealed class NativeConfiguredStageCameraRowsV2
    {
        public readonly NativeGpuFrameStampV1 Stamp;
        public readonly float Near,Far,EffectiveNear,EffectiveFar;
        public readonly NativeConfiguredImmutableFrameV2 ConfiguredFrame;
        public bool OriginalGameCameraCpuNumericParity=>false;
        readonly byte[] transform,global;
        static readonly int[][] TransformRanges={new[]{0,64},new[]{384,448},new[]{512,576},new[]{704,716},new[]{912,976},new[]{1296,1308}};
        static readonly int[][] GlobalRanges={new[]{0,80},new[]{304,320}};
        public NativeConfiguredStageCameraRowsV2(NativeImmutableFrameV1 frame,NativeConfiguredImmutableFrameV2 configuredFrame,byte[] originalTransform1536,byte[] originalGlobal3328)
        {
            if(frame==null||originalTransform1536?.Length!=1536||originalGlobal3328?.Length!=3328)throw new ArgumentException("Explicit immutable native perspective packet and exact original global templates required.");
            ConfiguredFrame=configuredFrame??throw new ArgumentNullException(nameof(configuredFrame));ConfiguredFrame.RequireOriginal(frame);var configuration=ConfiguredFrame.CopyCurrentConfiguration();
            Stamp=frame.Stamp;var p=frame.CopyProviderInputs();
            transform=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB0(originalTransform1536,p.currentCamera,p.previousCamera);
            global=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB1(originalGlobal3328,p.currentCamera);
            var vp=Matrix(transform,512);double[] origin={F(transform,704),F(transform,708),F(transform,712)};double jx=F(global,312),jy=F(global,316);
            double NormRow(int r)=>Math.Sqrt(vp[r,0]*vp[r,0]+vp[r,1]*vp[r,1]+vp[r,2]*vp[r,2]);
            double sx=NormRow(0),sy=-NormRow(1),wLength=NormRow(3);
            if(sx<=0||sy>=0||Math.Abs(wLength-1)>1e-4)throw new InvalidDataException("Unsupported perspective basis/scale. No orthographic/free projection fallback.");
            var viewColumns=new double[16];
            for(int col=0;col<4;col++){viewColumns[col*4]=vp[0,col]/sx;viewColumns[col*4+1]=vp[1,col]/sy;viewColumns[col*4+2]=-vp[3,col];}viewColumns[15]=1;
            var relativeView=new NativeMatrixV1(viewColumns);relativeView.RequireAffine();
            double DotRows(int a,int b)=>Enumerable.Range(0,3).Sum(c=>relativeView[a,c]*relativeView[b,c]);
            if(Enumerable.Range(0,3).Any(r=>Math.Abs(DotRows(r,r)-1)>2e-4)||Math.Abs(DotRows(0,1))+Math.Abs(DotRows(0,2))+Math.Abs(DotRows(1,2))>2e-4)throw new InvalidDataException("Only the saved orthogonal perspective camera contract is supported.");
            double a=Enumerable.Range(0,3).Sum(c=>vp[2,c]*relativeView[2,c])/DotRows(2,2),b=vp[2,3]-a*relativeView[2,3];
            EffectiveNear=NativeMatrixV1.CheckedFloat(b/(a+1));EffectiveFar=NativeMatrixV1.CheckedFloat(b/a);if(!(EffectiveNear>0&&EffectiveFar>EffectiveNear&&float.IsFinite(EffectiveFar)))throw new InvalidDataException("Perspective reversed-Z effective near/far diagnostic failed.");
            // Match actual configured-camera source arithmetic. Even the native
            // original014649 float32 VP implies effectiveFar10046.3368, while
            // its true camera configuration/global is far10000. Never replace
            // that configured value with an ill-conditioned rounded VP inverse.
            Near=configuration.Near;Far=configuration.Far;configuration.RequireSample(p.currentCamera);
            var jitter=new NativeMatrixV1(new double[]{1,0,0,0,0,1,0,0,0,0,1,0,-2*jx,2*jy,0,1});
            var absoluteInv=NativeMatrixV1.Translation(origin[0],origin[1],origin[2])*(jitter*vp).Inverse();
            var worldView=relativeView*NativeMatrixV1.Translation(-origin[0],-origin[1],-origin[2]);WriteMatrix(transform,0,worldView);WriteMatrix(transform,384,absoluteInv);
            Put(global,0,2560);Put(global,4,1600);Put(global,8,1f/2560);Put(global,12,1f/1600);
            Put(global,16,configuration.Width);Put(global,20,configuration.Height);Put(global,24,1f/configuration.Width);Put(global,28,1f/configuration.Height);
            float zx=Far/Near-1f;Put(global,32,zx);Put(global,36,1f);Put(global,40,zx/Far);Put(global,44,1f/Far);
            Put(global,48,-1);Put(global,52,Near);Put(global,56,Far);Put(global,60,1/Far);for(int i=64;i<80;i++)global[i]=0;
            RequireOnly(originalTransform1536,transform,TransformRanges);RequireOnly(originalGlobal3328,global,GlobalRanges);
        }
        public byte[] CopyTransform()=> (byte[])transform.Clone();
        public byte[] CopyGlobal()=> (byte[])global.Clone();
        public byte[] PatchTransform(byte[] original)=>Patch(original,transform,TransformRanges);
        public byte[] PatchGlobal(byte[] original)=>Patch(original,global,GlobalRanges);
        public void RequireGlobalCameraFields(byte[] actual)
        {if(actual==null||actual.Length<320)throw new InvalidDataException("Current camera Global prefix320 required.");foreach(var r in GlobalRanges)for(int i=r[0];i<Math.Min(r[1],actual.Length);i++)if(actual[i]!=global[i])throw new InvalidDataException("Different current configured Global camera byte "+i);}
        public byte[][] PatchReceiverConstants(byte[][] ten)
        {if(ten?.Length!=10)throw new InvalidDataException("All original receiver constants required.");var c=ten.Select(b=>(byte[])b.Clone()).ToArray();c[0]=PatchTransform(c[0]);c[3]=PatchTransform(c[3]);c[1]=PatchGlobal(c[1]);c[4]=PatchGlobal(c[4]);RequireGlobalCameraFields(c[1]);RequireGlobalCameraFields(c[4]);return c;}
        public byte[][][] PatchForwardCameraWindows(byte[][][] frozenForward)
        {
            if(frozenForward?.Length!=8)throw new ArgumentException("All eight actual Forward draws required.");
            var result=frozenForward.Select(r=>r.Select(b=>(byte[])b.Clone()).ToArray()).ToArray();
            foreach(var row in result){if(row.Length!=12)throw new InvalidDataException("Exact Forward12-CB layout required.");row[0]=PatchTransform(row[0]);row[1]=PatchGlobal(row[1]);row[4]=(byte[])row[0].Clone();row[5]=(byte[])row[1].Clone();}
            return result;
        }
        static byte[] Patch(byte[] original,byte[] source,int[][] ranges)
        {
            if(original==null||original.Length%16!=0||original.Length>source.Length)throw new InvalidDataException("Exact original camera prefix extent required.");var result=(byte[])original.Clone();
            foreach(var r in ranges)if(r[0]<result.Length)Buffer.BlockCopy(source,r[0],result,r[0],Math.Min(r[1],result.Length)-r[0]);RequireOnly(original,result,ranges);return result;
        }
        static void RequireOnly(byte[] before,byte[] after,int[][] ranges){if(before.Length!=after.Length)throw new InvalidDataException("Camera raw window extent changed.");for(int i=0;i<before.Length;i++)if(before[i]!=after[i]&&!ranges.Any(r=>i>=r[0]&&i<r[1]))throw new InvalidDataException("Non-camera source byte changed: "+i);}
        static NativeMatrixV1 Matrix(byte[] raw,int at)=>new NativeMatrixV1(Enumerable.Range(0,16).Select(i=>(double)F(raw,at+4*i)).ToArray());
        static float F(byte[] raw,int at)=>BitConverter.ToSingle(raw,at);
        static void Put(byte[] raw,int at,float value){if(!float.IsFinite(value))throw new InvalidDataException("Nonfinite derived camera row.");var b=BitConverter.GetBytes(value);if(!BitConverter.IsLittleEndian)Array.Reverse(b);Buffer.BlockCopy(b,0,raw,at,4);}
        static void WriteMatrix(byte[] raw,int at,NativeMatrixV1 m){var columns=m.FloatColumns();for(int i=0;i<16;i++)Put(raw,at+4*i,columns[i]);}
    }
}
