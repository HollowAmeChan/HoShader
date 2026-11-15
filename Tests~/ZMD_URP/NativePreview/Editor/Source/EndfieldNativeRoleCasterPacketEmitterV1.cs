using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;

namespace HoShader.ZMDURP.ResearchAnimatedCasterV1
{
    /// <summary>The world light VP is a separately supplied same-frame product.
    /// This packet does not infer a light transform from a camera or a captured
    /// atlas and cannot silently relabel a matrix stamped for a different frame.</summary>
    public sealed class NativeWorldShadowFrameV1
    {
        public readonly NativeGpuFrameStampV1 Stamp;
        public readonly string EvidenceIdentity,WorldViewProjectionSha256;
        readonly double[] columns;
        public NativeWorldShadowFrameV1(NativeGpuFrameStampV1 stamp,NativeMatrixV1 explicitWorldViewProjection,string evidenceIdentity)
        {
            if(stamp==null||explicitWorldViewProjection==null||string.IsNullOrWhiteSpace(evidenceIdentity))throw new ArgumentException("Explicit stamped world light matrix and provenance required.");
            Stamp=stamp;EvidenceIdentity=evidenceIdentity;columns=explicitWorldViewProjection.Columns();
            WorldViewProjectionSha256=NativeGpuFrameStampV1.Hash(EndfieldNativeAnimatedFrameCoreV1.EmitWorldShadowViewProjection(new byte[64],explicitWorldViewProjection));
        }
        public NativeMatrixV1 CopyWorldViewProjection()=>new NativeMatrixV1(columns);
    }
    public sealed class EndfieldNativeRoleCasterPacketEmitterV1
    {
        [Serializable] public sealed class FileId{public string path,sha256;public int bytes;}
        [Serializable] public sealed class Constant{public string stage,name;public int slot,declaredBytes,capturedBytes;public FileId data;}
        [Serializable] public sealed class Row{public int @event;public string meshName;public Constant[] constants;public FileId skinMatrices;}
        [Serializable] public sealed class Manifest{public string schema;public Row[] rows;}
        public sealed class FrozenRoleInputs
        {
            public readonly NativeGpuFrameStampV1 Stamp;
            public readonly string LightEvidenceIdentity,WorldViewProjectionSha256;
            readonly byte[][][] cb;readonly byte[] palette;
            internal FrozenRoleInputs(NativeGpuFrameStampV1 stamp,NativeWorldShadowFrameV1 light,byte[][][] constants,byte[] fullPalette)
            {Stamp=stamp;LightEvidenceIdentity=light.EvidenceIdentity;WorldViewProjectionSha256=light.WorldViewProjectionSha256;cb=constants.Select(r=>r.Select(b=>(byte[])b.Clone()).ToArray()).ToArray();palette=(byte[])fullPalette.Clone();}
            public byte[][] CopyDrawConstants(int draw){if(draw<0||draw>=9)throw new ArgumentOutOfRangeException(nameof(draw));return cb[draw].Select(b=>(byte[])b.Clone()).ToArray();}
            public byte[] CopyPalette()=>(byte[])palette.Clone();
            public void Require(NativeGpuFrameStampV1 expected)=>Stamp.Require(expected);
        }
        static readonly string[] ExpectedMesh={"eyebrow_01","iris_01","face_01","body_01","cloth_04","cloth_01","cloth_02","hair_01","cloth_03"};
        readonly string[] rendererNames=new string[9];
        readonly NativeAnimatedConstantDefinitionV1[][] definitions=new NativeAnimatedConstantDefinitionV1[9][];
        readonly byte[][][] originals=new byte[9][][];
        readonly Constant[][] constants=new Constant[9][];
        public EndfieldNativeRoleCasterPacketEmitterV1(Manifest source,NativeBindingContractV2 binding)
        {
            binding.Validate();if(source==null||source.schema!="endfield-native-role-caster-unity-candidate-v3"||source.rows?.Length!=9)throw new InvalidDataException("Original9 caster manifest required.");
            for(int d=0;d<9;d++)
            {
                var row=source.rows[d];if(row.@event!=15+d||row.meshName!=ExpectedMesh[d])throw new InvalidDataException("Original role event/mesh identity changed.");
                string name="S_actor_endminf_"+row.meshName+"_lod0";if(binding.renderers.Count(r=>r.name==name)!=1)throw new InvalidDataException("Original caster/source renderer cannot be resolved uniquely.");rendererNames[d]=name;
                constants[d]=row.constants.Select(c=>new Constant{stage=c.stage,name=c.name,slot=c.slot,capturedBytes=c.capturedBytes,declaredBytes=c.declaredBytes}).ToArray();
                if(constants[d].Length!=(d==6||d==8?6:4)||constants[d].Where(c=>c.stage=="vs").Select(c=>c.slot).OrderBy(v=>v).SequenceEqual(Enumerable.Range(0,4))!=true
                    ||constants[d].Where(c=>c.stage=="ps").Select(c=>c.slot).OrderBy(v=>v).SequenceEqual(d==6||d==8?new[]{0,1}:new int[0])!=true)
                    throw new InvalidDataException("Complete original role caster PS/VS layout required.");
                originals[d]=row.constants.Select(c=>Read(c.data)).ToArray();for(int c=0;c<row.constants.Length;c++)if(originals[d][c].Length!=constants[d][c].capturedBytes)throw new InvalidDataException("Original full caster CB window changed.");
                if(Read(row.skinMatrices).Length!=8413184)throw new InvalidDataException("Full original current/previous palette capacity required.");
                definitions[d]=constants[d].Select(c=>new NativeAnimatedConstantDefinitionV1{stage=c.stage,slot=c.slot}).ToArray();
            }
        }
        public FrozenRoleInputs Freeze(NativeAnimatedFramePacketV1 source,int cameraInstanceId,NativeWorldShadowFrameV1 light)
        {
            var stamp=NativeGpuFrameStampV1.Create(source,cameraInstanceId);stamp.Require(light?.Stamp);byte[][][] emitted=new byte[9][][];
            for(int d=0;d<9;d++)
            {
                emitted[d]=source.EmitRoleCasterConstants(rendererNames[d],definitions[d],originals[d],light.CopyWorldViewProjection());
                for(int c=0;c<constants[d].Length;c++)ValidateOnlyExplicitFields(originals[d][c],emitted[d][c],constants[d][c]);
            }
            return new FrozenRoleInputs(stamp,light,emitted,source.packed.palette);
        }
        static void ValidateOnlyExplicitFields(byte[] before,byte[] after,Constant c)
        {
            if(before.Length!=after.Length)throw new InvalidDataException("Caster raw window size changed.");
            bool Range(int i,int first,int end)=>i>=first&&i<end;
            bool Allowed(int i)=>c.stage=="vs"&&(c.slot==0&&(Range(i,512,576)||Range(i,704,716)||Range(i,912,976)||Range(i,1296,1308))
                ||c.slot==1&&(Range(i,0,64)||Range(i,80,88)||Range(i,96,164))||c.slot==2&&Range(i,0,64));
            for(int i=0;i<before.Length;i++)if(before[i]!=after[i]&&!Allowed(i))throw new InvalidDataException("Unproved caster material/global byte changed: "+c.stage+"/"+c.slot+"/"+i);
        }
        static byte[] Read(FileId f)
        {if(f==null||!Path.IsPathRooted(f.path??""))throw new InvalidDataException("Frozen raw absolute source required.");byte[] b=File.ReadAllBytes(f.path);if(b.Length!=f.bytes||NativeGpuFrameStampV1.Hash(b)!=f.sha256)throw new InvalidDataException("Frozen role source changed.");return b;}
    }
}
