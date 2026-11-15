using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;

namespace HoShader.ZMDURP.ResearchAnimatedPunctualV1
{
    /// <summary>CPU-only full source-window emitter. The two light VPs remain
    /// explicitly qualified fixed source-world lights, not recovered live light
    /// transforms. All current/previous actor, camera and palette data belongs
    /// to the supplied immutable frame. No atlas image is an input or output.</summary>
    public sealed class EndfieldNativePunctualCasterPacketEmitterV1
    {
        [Serializable] public sealed class FileId { public string path,sha256;public int bytes; }
        [Serializable] public sealed class Constant { public string stage,name;public int slot,declaredBytes,capturedBytes;public FileId data; }
        [Serializable] public sealed class Row
        {
            public int sourceEvent,roleEvent,receiverIndex,group;public string meshName,shaderName;
            public Constant[] constants;public FileId skinMatrices,fixedWorldViewProjection,roleCompatibleManifest;
            public int[] requiredTextureSlots;public int[] viewport,scissor;
        }
        [Serializable] public sealed class Manifest
        {
            public string schema,status,fixedSourceWorldLightQualification,installedRoleShaderRoot,bridgeShaderName;
            public int width,height;public Row[] rows;public FileId palette;
        }
        public sealed class FrozenPunctualInputs
        {
            public readonly NativeGpuFrameStampV1 Stamp;
            public readonly string FixedSourceWorldLightQualification;
            public long SourceFrame=>Stamp.SourceFrame;
            readonly byte[][][] cb;readonly byte[] palette;readonly string[] lights;
            internal FrozenPunctualInputs(NativeGpuFrameStampV1 stamp,string qualification,byte[][][] constants,byte[] fullPalette,string[] fixedLights)
            {
                Stamp=stamp;FixedSourceWorldLightQualification=qualification;
                cb=constants.Select(d=>d.Select(b=>(byte[])b.Clone()).ToArray()).ToArray();
                palette=(byte[])fullPalette.Clone();lights=(string[])fixedLights.Clone();
            }
            public byte[][][] CopyConstants()=>cb.Select(d=>d.Select(b=>(byte[])b.Clone()).ToArray()).ToArray();
            public byte[][] CopyDrawConstants(int draw){if(draw<0||draw>=16)throw new ArgumentOutOfRangeException(nameof(draw));return cb[draw].Select(b=>(byte[])b.Clone()).ToArray();}
            public byte[] CopyPalette()=>(byte[])palette.Clone();
            public string[] CopyFixedWorldViewProjectionSha256()=>(string[])lights.Clone();
            public void Require(NativeGpuFrameStampV1 expected)=>Stamp.Require(expected);
        }
        static readonly int[] Events={25,26,27,28,29,30,31,32,34,35,36,37,38,39,40,41};
        static readonly int[] RoleEvents={15,16,17,18,19,20,22,23,15,16,17,18,19,20,22,23};
        readonly string[] renderers=new string[16];readonly string[] lightHashes=new string[2];
        readonly byte[][][] originals=new byte[16][][];
        readonly Constant[][] constants=new Constant[16][];
        readonly NativeAnimatedConstantDefinitionV1[][] definitions=new NativeAnimatedConstantDefinitionV1[16][];
        readonly NativeMatrixV1[] lights=new NativeMatrixV1[2];readonly string qualification;
        public EndfieldNativePunctualCasterPacketEmitterV1(Manifest source,NativeBindingContractV2 binding)
        {
            binding.Validate();ValidateManifest(source);qualification=source.fixedSourceWorldLightQualification;
            for(int d=0;d<16;d++)
            {
                var row=source.rows[d];string name="S_actor_endminf_"+row.meshName+"_lod0";
                if(binding.renderers.Count(r=>r.name==name)!=1)throw new InvalidDataException("Punctual caster does not uniquely identify a source renderer.");
                renderers[d]=name;constants[d]=row.constants.Select(c=>new Constant{stage=c.stage,name=c.name,slot=c.slot,declaredBytes=c.declaredBytes,capturedBytes=c.capturedBytes}).ToArray();
                originals[d]=row.constants.Select(c=>Read(c.data)).ToArray();
                for(int c=0;c<constants[d].Length;c++)if(originals[d][c].Length!=constants[d][c].capturedBytes)throw new InvalidDataException("Complete punctual CB extent changed.");
                if(Read(row.skinMatrices).Length!=8413184)throw new InvalidDataException("Complete original palette required.");
                definitions[d]=constants[d].Select(c=>new NativeAnimatedConstantDefinitionV1{stage=c.stage,slot=c.slot}).ToArray();
                int b2=Array.FindIndex(constants[d],c=>c.stage=="vs"&&c.slot==2);byte[] frozenLight=Read(row.fixedWorldViewProjection);
                if(frozenLight.Length!=64||!originals[d][b2].Take(64).SequenceEqual(frozenLight))throw new InvalidDataException("Original punctual b2 world VP prefix changed.");
                int group=d/8;string lightHash=NativeGpuFrameStampV1.Hash(frozenLight);
                if(d%8==0){lightHashes[group]=lightHash;lights[group]=new NativeMatrixV1(Enumerable.Range(0,16).Select(i=>(double)BitConverter.ToSingle(frozenLight,i*4)).ToArray());}
                else if(lightHashes[group]!=lightHash)throw new InvalidDataException("One punctual group has inconsistent source-world light matrices.");
            }
        }
        public FrozenPunctualInputs Freeze(NativeImmutableFrameV1 frame)
        {
            if(frame==null)throw new ArgumentNullException(nameof(frame));
            var inputs=frame.CopyProviderInputs();frame.Stamp.Require(NativeGpuFrameStampV1.Create(inputs,frame.Stamp.CameraInstanceId));
            var result=Freeze(inputs,frame.Stamp.CameraInstanceId);result.Require(frame.Stamp);return result;
        }
        public FrozenPunctualInputs Freeze(NativeAnimatedFramePacketV1 source,int cameraInstanceId)
        {
            var stamp=NativeGpuFrameStampV1.Create(source,cameraInstanceId);var emitted=new byte[16][][];
            for(int d=0;d<16;d++)
            {
                emitted[d]=source.EmitRoleCasterConstants(renderers[d],definitions[d],originals[d],new NativeMatrixV1(lights[d/8].Columns()));
                for(int c=0;c<constants[d].Length;c++)ValidateChangedFields(originals[d][c],emitted[d][c],constants[d][c]);
            }
            return new FrozenPunctualInputs(stamp,qualification,emitted,source.packed.palette,lightHashes);
        }
        public static void ValidateManifest(Manifest source)
        {
            if(source==null||source.schema!="endfield-punctual-caster-unity-candidate-v1"||source.status!="CPU_PREPARED_NOT_UNITY_VALIDATED"
                ||source.width!=6144||source.height!=4096||source.rows?.Length!=16||string.IsNullOrWhiteSpace(source.fixedSourceWorldLightQualification))
                throw new InvalidDataException("Explicit sixteen-caster punctual Research manifest required.");
            for(int d=0;d<16;d++)
            {
                var row=source.rows[d];int group=d/8;bool alpha=d%8==7;
                if(row.sourceEvent!=Events[d]||row.roleEvent!=RoleEvents[d]||row.group!=group||row.receiverIndex!=944+group
                    ||row.constants==null||row.constants.Length!=(alpha?6:4)||row.constants.Where(c=>c.stage=="vs").Select(c=>c.slot).OrderBy(i=>i).SequenceEqual(new[]{0,1,2,3})!=true
                    ||row.constants.Where(c=>c.stage=="ps").Select(c=>c.slot).OrderBy(i=>i).SequenceEqual(alpha?new[]{0,1}:new int[0])!=true
                    ||row.requiredTextureSlots==null||!row.requiredTextureSlots.SequenceEqual(alpha?new[]{0}:new int[0])
                    ||row.viewport==null||!row.viewport.SequenceEqual(new[]{0,1024*group,1024,1024})
                    ||row.scissor==null||!row.scissor.SequenceEqual(new[]{0,1024*group,1024,1024*(group+1)}))
                    throw new InvalidDataException("Original punctual source order, role ABI, or tile contract changed.");
            }
        }
        static void ValidateChangedFields(byte[] before,byte[] after,Constant c)
        {
            if(before.Length!=after.Length)throw new InvalidDataException("Punctual complete CB window resized.");
            bool Range(int i,int first,int end)=>i>=first&&i<end;
            // b2 remains exactly the explicitly qualified fixed source-world light.
            bool Allowed(int i)=>c.stage=="vs"&&(c.slot==0&&(Range(i,512,576)||Range(i,704,716)||Range(i,912,976)||Range(i,1296,1308))
                ||c.slot==1&&(Range(i,0,64)||Range(i,80,88)||Range(i,96,164)));
            for(int i=0;i<before.Length;i++)if(before[i]!=after[i]&&!Allowed(i))throw new InvalidDataException("Unproved punctual material/light/global field changed: "+c.stage+"/"+c.slot+"/"+i);
        }
        public static byte[] Read(FileId f)
        {
            if(f==null||!Path.IsPathRooted(f.path??""))throw new InvalidDataException("Pinned absolute source identity required.");
            byte[] b=File.ReadAllBytes(f.path);if(b.Length!=f.bytes||NativeGpuFrameStampV1.Hash(b)!=f.sha256)throw new InvalidDataException("Punctual source identity changed.");return b;
        }
    }
}
