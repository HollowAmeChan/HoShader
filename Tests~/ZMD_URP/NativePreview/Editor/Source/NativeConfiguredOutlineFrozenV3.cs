using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using HoShader.ZMDURP.ResearchAnimatedConfiguredGpuStagesV2;

namespace HoShader.ZMDURP.ResearchAnimatedOutlinesV3
{
    [Serializable] public sealed class NativeOutlineFileV3 { public string path,sha256;public int bytes; }
    [Serializable] public sealed class NativeOutlineConstantV3 { public string stage,name;public int slot,declaredBytes,capturedBytes;public NativeOutlineFileV3 data; }
    [Serializable] public sealed class NativeOutlineDefinitionV3 { public int @event;public NativeOutlineConstantV3[] constants;public NativeOutlineFileV3 skinMatrices; }

    /// <summary>Private immutable outline inputs from one configured current/previous
    /// provider packet. Independent outline material and instance templates survive.
    /// No captured pose, PreGB material window or synthetic previous palette is used.</summary>
    public sealed class NativeConfiguredOutlineFrozenV3
    {
        static readonly string[] ExactRendererNames={"S_actor_endminf_cloth_04_lod0","S_actor_endminf_cloth_03_lod0","S_actor_endminf_hair_01_lod0"};
        readonly byte[][][] constants;readonly byte[] palette;readonly string[] rendererNames;
        public readonly NativeConfiguredImmutableFrameV2 ConfiguredFrame;
        public NativeGpuFrameStampV1 Stamp=>ConfiguredFrame.OriginalStamp;
        public string PaletteSha256=>Hash(palette);
        public NativeConfiguredOutlineFrozenV3(NativeImmutableFrameV1 frame,NativeConfiguredImmutableFrameV2 configured,NativeConfiguredStageCameraRowsV2 camera,NativeOutlineDefinitionV3[] definitions,string[] exactRendererNames,byte[] sameStagePalette)
        {
            if(frame==null||configured==null||camera==null)throw new ArgumentNullException("One exact configured packet required.");
            configured.RequireOriginal(frame);camera.ConfiguredFrame.Require(configured);camera.Stamp.Require(frame.Stamp);
            if(definitions?.Length!=3||!definitions.Select(r=>r.@event).SequenceEqual(new[]{50,51,52})||exactRendererNames==null||!exactRendererNames.SequenceEqual(ExactRendererNames))throw new InvalidDataException("Exactly ordered outline50-52 and exact45/48/49 renderer mappings required.");
            ConfiguredFrame=configured;rendererNames=(string[])exactRendererNames.Clone();var packet=frame.CopyProviderInputs();
            if(sameStagePalette==null||sameStagePalette.Length!=8413184||!sameStagePalette.SequenceEqual(packet.packed.palette))throw new InvalidDataException("Outline palette must be byte-identical to this same immutable stage packet.");
            palette=(byte[])sameStagePalette.Clone();constants=new byte[3][][];
            for(int draw=0;draw<3;draw++)
            {
                var row=definitions[draw];var defs=row.constants;
                string[] layout=Enumerable.Range(0,4).Select(i=>"vs:"+i).Concat(draw==0?Array.Empty<string>():new[]{"ps:0","ps:1"}).ToArray();
                if(defs==null||!defs.Select(c=>c.stage+":"+c.slot).SequenceEqual(layout))throw new InvalidDataException("Exact original outline constant layout required.");
                byte[][] original=defs.Select(d=>Read(d.data)).ToArray();var result=original.Select(b=>(byte[])b.Clone()).ToArray();
                if(!original.Select(b=>b.Length).Take(4).SequenceEqual(new[]{1536,3328,65536,512})||defs.Where((d,i)=>d.capturedBytes!=original[i].Length||d.declaredBytes>original[i].Length).Any())throw new InvalidDataException("Independent original outline CB extents changed.");
                if(row.skinMatrices==null||row.skinMatrices.bytes!=palette.Length)throw new InvalidDataException("Complete original palette backing extent required.");
                var renderer=packet.packed.renderers.Single(r=>r.rendererName==rendererNames[draw]);if(!renderer.ready)throw new InvalidDataException("Source outline renderer is not ready.");
                result[0]=camera.PatchTransform(EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB0(original[0],packet.currentCamera,packet.previousCamera));
                result[1]=camera.PatchGlobal(EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB1(original[1],packet.currentCamera));camera.RequireGlobalCameraFields(result[1]);
                result[2]=EndfieldNativeAnimatedFrameCoreV1.EmitInstance(original[2],renderer,packet.current,packet.previous);
                // These are the original outline's own PS aliases, never aliases
                // borrowed from the preceding PreGB or Forward material windows.
                if(draw>0)
                {
                    if(!original[4].SequenceEqual(original[1])||!original[5].SequenceEqual(original[3]))throw new InvalidDataException("Original outline PS0/VS1 or PS1/VS3 full alias changed.");
                    result[4]=(byte[])result[1].Clone();result[5]=(byte[])result[3].Clone();
                }
                for(int i=0;i<defs.Length;i++)RequireOnlyOwned(original[i],result[i],defs[i]);
                if(!result[3].SequenceEqual(original[3])||(draw>0&&!result[5].SequenceEqual(original[5])))throw new InvalidDataException("Outline material window must remain byte-identical.");
                constants[draw]=result;
            }
        }
        public byte[][] CopyDrawConstants(int draw){if(draw<0||draw>=3)throw new ArgumentOutOfRangeException(nameof(draw));return constants[draw].Select(b=>(byte[])b.Clone()).ToArray();}
        public byte[] CopyPalette()=>(byte[])palette.Clone();
        public string RendererName(int draw)=>rendererNames[draw];
        public void Require(NativeConfiguredImmutableFrameV2 configured,NativeGpuFrameStampV1 stamp){ConfiguredFrame.Require(configured);Stamp.Require(stamp);}
        static void RequireOnlyOwned(byte[] before,byte[] after,NativeOutlineConstantV3 c)
        {
            if(before.Length!=after.Length)throw new InvalidDataException("Original outline CB extent changed.");
            bool R(int x,int a,int b)=>x>=a&&x<b;
            bool Allowed(int i)
            {
                if(c.stage=="vs"&&c.slot==0)return R(i,0,64)||R(i,384,448)||R(i,512,576)||R(i,704,716)||R(i,912,976)||R(i,1296,1308);
                if((c.stage=="vs"&&c.slot==1)||(c.stage=="ps"&&c.slot==0))return R(i,0,80)||R(i,304,320);
                if(c.stage=="vs"&&c.slot==2)return R(i,0,64)||R(i,80,88)||R(i,96,164);
                return false;
            }
            for(int i=0;i<before.Length;i++)if(before[i]!=after[i]&&!Allowed(i))throw new InvalidDataException("Unowned outline byte changed: "+c.stage+"/"+c.slot+"/"+i);
        }
        static byte[] Read(NativeOutlineFileV3 f){if(f==null||!Path.IsPathRooted(f.path??""))throw new InvalidDataException("Absolute original source pin required.");byte[] b=File.ReadAllBytes(f.path);if(b.Length!=f.bytes||Hash(b)!=f.sha256)throw new InvalidDataException("Original outline file identity changed: "+f.path);return b;}
        static string Hash(byte[] b){using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(b)).Replace("-","");}
    }
}
