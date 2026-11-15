using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using PreGbRow=HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.Row;

namespace HoShader.ZMDURP.ResearchAnimatedForwardV1
{
    /// <summary>CPU-only fixed-captured-camera Forward input adapter. Original
    /// Forward IA/VB3, raw CB extents and all material/light windows are retained.
    /// This performs no GPU upload and asserts no original Forward raster parity.</summary>
    public sealed class EndfieldNativeForwardPacketEmitterV1
    {
        [Serializable] public sealed class FileId{public string path,sha256;public int bytes;}
        [Serializable] public sealed class Constant{public string stage,name;public int slot,declaredBytes,capturedBytes;public FileId data;}
        [Serializable] public sealed class Row{public int @event,matchingPreGBEvent;public Constant[] constants;}
        [Serializable] public sealed class Manifest{public string schema,status;public Row[] rows;public FileId[] inactiveProofs;}
        public sealed class FrozenForwardInputs
        {
            public readonly int CameraInstanceId;
            public readonly ulong SourceFrame,PreviousSourceFrame;
            public readonly string CurrentGpuStateSha256,PreviousGpuStateSha256,PaletteSha256;
            public readonly NativeGpuFrameStampV1 Stamp;
            readonly byte[][][] constants;readonly byte[] palette;
            internal FrozenForwardInputs(int camera,NativeAnimatedFramePacketV1 source,byte[][][] cb)
            {
                CameraInstanceId=camera;SourceFrame=checked((ulong)source.current.stamp);PreviousSourceFrame=checked((ulong)source.previous.stamp);
                Stamp=NativeGpuFrameStampV1.Create(source,camera);CurrentGpuStateSha256=Stamp.CurrentGpuStateSha256;PreviousGpuStateSha256=Stamp.PreviousGpuStateSha256;
                palette=(byte[])source.packed.palette.Clone();PaletteSha256=Hash(palette);constants=cb.Select(row=>row.Select(b=>(byte[])b.Clone()).ToArray()).ToArray();
            }
            public byte[][][] CopyConstants()=>constants.Select(row=>row.Select(b=>(byte[])b.Clone()).ToArray()).ToArray();
            public byte[] CopyPalette()=>(byte[])palette.Clone();
            public void RequireSameNativeState(NativeGpuFrameStampV1 stamp)=>Stamp.Require(stamp);
        }
        readonly Row[] rows;readonly byte[][][] originals;readonly string[] rendererNames;
        static readonly int[] ExpectedPreGb={42,44,45,46,43,47,48,49};
        public EndfieldNativeForwardPacketEmitterV1(Manifest capturedForward,PreGbRow[] originalPreGbRows,string[] originalPreGbRendererNames)
        {
            if(capturedForward==null||capturedForward.schema!="endfield-unity-original-forward-adapter-v3"||capturedForward.rows?.Length!=8||originalPreGbRows?.Length!=8||originalPreGbRendererNames?.Length!=8)throw new ArgumentException("Exact complete source ForwardV3/PreGB contracts required.");
            rows=capturedForward.rows.Select(r=>new Row{@event=r.@event,matchingPreGBEvent=r.matchingPreGBEvent,constants=r.constants.Select(c=>new Constant{stage=c.stage,name=c.name,slot=c.slot,declaredBytes=c.declaredBytes,capturedBytes=c.capturedBytes,data=c.data}).ToArray()}).ToArray();originals=new byte[8][][];rendererNames=new string[8];
            foreach(var proof in capturedForward.inactiveProofs)Read(proof);
            for(int d=0;d<8;d++)
            {
                var row=rows[d];if(row.@event!=78+d||row.matchingPreGBEvent!=ExpectedPreGb[d]||row.constants.Length!=12||!row.constants.Select(c=>c.stage+":"+c.slot).SequenceEqual(Enumerable.Range(0,4).Select(i=>"vs:"+i).Concat(Enumerable.Range(0,8).Select(i=>"ps:"+i))))throw new InvalidDataException("Original12-CB Forward slot order or exact PreGB pairing changed.");
                originals[d]=row.constants.Select(c=>Read(c.data)).ToArray();for(int c=0;c<12;c++)if(originals[d][c].Length!=row.constants[c].capturedBytes)throw new InvalidDataException("Complete captured Forward CB windows required.");
                var pre=originalPreGbRows.Single(r=>r.@event==row.matchingPreGBEvent);rendererNames[d]=originalPreGbRendererNames[Array.FindIndex(originalPreGbRows,r=>r.@event==row.matchingPreGBEvent)];
                for(int slot=0;slot<3;slot++)if(!originals[d][slot].SequenceEqual(originals[d][4+slot]))throw new InvalidDataException("Original Forward VS/PS0-2 full-window alias changed.");
                for(int slot=0;slot<2;slot++)if(!originals[d][slot].SequenceEqual(ReadPre(pre.constants.Single(c=>c.stage=="vs"&&c.slot==slot).data)))throw new InvalidDataException("Original Forward/PreGB camera full windows changed.");
                if(!originals[d][2].Take(256).SequenceEqual(ReadPre(pre.constants.Single(c=>c.stage=="vs"&&c.slot==2).data).Take(256)))throw new InvalidDataException("Original Forward/PreGB instance0 prefix256 changed.");
            }
        }
        public FrozenForwardInputs Freeze(NativeAnimatedFramePacketV1 source,int cameraInstanceId)
        {
            NativeGpuFrameStampV1.Create(source,cameraInstanceId);
            string camera="real-animator-camera:"+cameraInstanceId;
            if(cameraInstanceId==0||source?.current==null||source.previous==null||source.currentCamera==null||source.previousCamera==null||source.current.stamp<=source.previous.stamp||source.previous.stamp<0||source.packed?.palette?.Length!=8413184||source.packed.currentStamp!=source.current.stamp||source.packed.previousStamp!=source.previous.stamp
                ||new[]{source.current.cameraIdentity,source.previous.cameraIdentity,source.currentCamera.cameraIdentity,source.previousCamera.cameraIdentity,source.packed.cameraIdentity}.Any(id=>id!=camera))throw new InvalidDataException("Genuine same-camera current/previous state/palette required.");
            byte[][][] emitted=new byte[8][][];
            for(int d=0;d<8;d++)
            {
                var renderer=source.packed.renderers.Single(r=>r.rendererName==rendererNames[d]);if(!renderer.ready)throw new InvalidDataException("Original Forward renderer mapping incomplete.");
                var cb=originals[d].Select(b=>(byte[])b.Clone()).ToArray();
                cb[0]=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB0(originals[d][0],source.currentCamera,source.previousCamera);
                cb[1]=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB1(originals[d][1],source.currentCamera);
                cb[2]=EndfieldNativeAnimatedFrameCoreV1.EmitInstance(originals[d][2],renderer,source.current,source.previous);
                cb[4]=(byte[])cb[0].Clone();cb[5]=(byte[])cb[1].Clone();cb[6]=(byte[])cb[2].Clone();
                for(int c=0;c<12;c++)ValidateChangedBytes(originals[d][c],cb[c],rows[d].constants[c]);
                foreach(int off in new[]{1336,1780})if(BitConverter.ToUInt32(cb[5],off)!=BitConverter.ToUInt32(originals[d][5],off))throw new InvalidDataException("Inactive volume/fog gate changed.");
                if(!cb[6].Skip(208).Take(16).SequenceEqual(originals[d][6].Skip(208).Take(16)))throw new InvalidDataException("Inactive instance rain/snow row13 changed.");
                emitted[d]=cb;
            }
            return new FrozenForwardInputs(cameraInstanceId,source,emitted);
        }
        static void ValidateChangedBytes(byte[] original,byte[] emitted,Constant c)
        {
            if(original.Length!=emitted.Length)throw new InvalidDataException("Do not replace Forward CB windows with different PreGB extents.");
            bool Allowed(int offset)
            {
                if(c.slot==0&&(c.stage=="vs"||c.stage=="ps"))return Range(offset,512,576)||Range(offset,704,716)||Range(offset,912,976)||Range(offset,1296,1308);
                if(c.slot==1&&(c.stage=="vs"||c.stage=="ps"))return Range(offset,312,320);
                if(c.slot==2&&(c.stage=="vs"||c.stage=="ps"))return Range(offset,0,64)||Range(offset,80,88)||Range(offset,96,164);
                return false;
            }
            for(int i=0;i<original.Length;i++)if(original[i]!=emitted[i]&&!Allowed(i))throw new InvalidDataException("Unproved dynamic Forward CB byte changed: "+c.stage+"/"+c.slot+"/"+i);
        }
        static bool Range(int value,int start,int end)=>value>=start&&value<end;
        static byte[] ReadPre(HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.FileId f)=>Read(new FileId{path=f.path,sha256=f.sha256,bytes=f.bytes});
        static byte[] Read(FileId f){if(f==null||!Path.IsPathRooted(f.path??""))throw new InvalidDataException("Frozen absolute raw source required.");byte[] b=File.ReadAllBytes(f.path);if(b.Length!=f.bytes||Hash(b)!=f.sha256)throw new InvalidDataException("Frozen Forward source changed.");return b;}
        public static string Hash(byte[] b){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","");}
    }
}
