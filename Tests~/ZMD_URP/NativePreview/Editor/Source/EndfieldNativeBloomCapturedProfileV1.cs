using System;
using System.IO;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;

namespace HoShader.ZMDURP.ResearchBloomDisplayRuntimeV1
{
    public enum NativePostEnvironmentModeV1 { CharInfo_Env = 0, Env_Migrated_CharInfo_Volume = 1 }

    /// <summary>Two independently generated original LUT candidates. No winner is inferred.</summary>
    public sealed class NativePostOriginalLutCandidatesV1
    {
        readonly byte[][] raw;
        public NativePostOriginalLutCandidatesV1(byte[] charInfoEnvHalf, byte[] migratedCharInfoHalf)
        {
            raw = new[] { Check(charInfoEnvHalf, NativeBloomCapturedPinsV1.Lut0), Check(migratedCharInfoHalf, NativeBloomCapturedPinsV1.Lut1) };
        }
        static byte[] Check(byte[] value, string expected)
        {
            if (value == null || value.Length != 1024 * 32 * 8 || NativeGpuFrameStampV1.Hash(value) != expected)
                throw new InvalidDataException("Exact independently replayed original FP16 LUT candidate required.");
            return (byte[])value.Clone();
        }
        public byte[] Copy(NativePostEnvironmentModeV1 mode) => (byte[])raw[Index(mode)].Clone();
        public string Sha256(NativePostEnvironmentModeV1 mode) => Index(mode) == 0 ? NativeBloomCapturedPinsV1.Lut0 : NativeBloomCapturedPinsV1.Lut1;
        public bool EnvironmentWinnerObserved => false;
        internal static int Index(NativePostEnvironmentModeV1 mode)
        { if (mode != NativePostEnvironmentModeV1.CharInfo_Env && mode != NativePostEnvironmentModeV1.Env_Migrated_CharInfo_Volume) throw new ArgumentOutOfRangeException(nameof(mode)); return (int)mode; }
    }

    /// <summary>17 captured b0 prefixes + prefilter b1 + Uber b1 + VS b0, exactly1488B.
    /// Original Global448 remains reference data; every actual frame supplies its stamped current Global.</summary>
    public sealed class NativeBloomCapturedProfileV1
    {
        readonly byte[] raw;
        static readonly int[] Widths = { 1280,640,320,160,80,40,20,10,5,10,20,40,80,160,320,640,1280 };
        static readonly int[] Heights = { 800,400,200,100,50,25,13,6,3,6,13,25,50,100,200,400,800 };
        static readonly int[] ReadMaterialRows = { 1,2,4,7,9,10,11,26,27,28 };
        public string SourceCapture { get; }
        public string SourceProfileSha256 { get; }
        public int OriginalFirstBloomEvent { get; }
        public int OriginalUberEvent { get; }
        NativeBloomCapturedProfileV1(byte[] payload, string capture, string expected, int firstBloom, int uber)
        {
            if (payload == null || payload.Length != 1488 || NativeGpuFrameStampV1.Hash(payload) != expected)
                throw new InvalidDataException("Exact source-owned1488-byte Bloom/Uber profile required; do not substitute014558.");
            raw = (byte[])payload.Clone(); SourceCapture = capture; SourceProfileSha256 = expected; OriginalFirstBloomEvent = firstBloom; OriginalUberEvent = uber;
            RequireDimensions(raw, 0, 2560, 1600);
            for (int n = 0; n < 17; n++)
            {
                int offset = n == 0 ? 960 : StageOffset(n) + (n >= 9 ? 32 : 0);
                RequireDimensions(raw, offset, Widths[n], Heights[n]);
            }
            foreach (int row in ReadMaterialRows) RequireFinite(raw, 992 + row * 16, 4);
            RequireFinite(raw, 1456 + 4, 2);
        }
        public static NativeBloomCapturedProfileV1 Original014649(byte[] raw1488) => new NativeBloomCapturedProfileV1(raw1488,"2026-11-15-014649",NativeBloomCapturedPinsV1.Profile014649,119,139);
        public static NativeBloomCapturedProfileV1 Original061736(byte[] raw1488) => new NativeBloomCapturedProfileV1(raw1488,"2026-11-15-061736",NativeBloomCapturedPinsV1.Profile061736,120,140);
        public byte[] Copy1488() => (byte[])raw.Clone();
        public byte[] CopyReferenceGlobal448() => Slice(raw,0,448);
        public byte[] CopyCapturedPrefilterB1() => Slice(raw,960,32);
        public byte[] CopyCapturedUberB1() => Slice(raw,992,464);
        public byte[] CopyCapturedVertexB0() => Slice(raw,1456,32);
        public byte[] CopyCapturedStageB0(int index)
        { if(index<0||index>=17)throw new ArgumentOutOfRangeException(nameof(index)); return Slice(raw,StageOffset(index),index==0?448:index<9?16:48); }
        public NativeBloomFrameConstantsV1 Freeze(NativeImmutableFrameV1 current, NativeGpuFrameStampV1 currentPreGbGlobalStamp,
            byte[] currentPreGbGlobal3328, NativePostEnvironmentModeV1 explicitEnvironment, NativePostOriginalLutCandidatesV1 luts)
        {
            if(current==null||luts==null)throw new ArgumentNullException("Current immutable frame and exact LUT candidates required.");
            NativePostOriginalLutCandidatesV1.Index(explicitEnvironment); current.Stamp.Require(currentPreGbGlobalStamp);
            if(currentPreGbGlobal3328==null||currentPreGbGlobal3328.Length!=3328)throw new InvalidDataException("Actual current stamped PreGB Global3328 required.");
            RequireDimensions(currentPreGbGlobal3328,0,2560,1600); RequireFinite(currentPreGbGlobal3328,27*16,4);
            if(BitConverter.ToSingle(currentPreGbGlobal3328,27*16)<=0||BitConverter.ToSingle(currentPreGbGlobal3328,27*16+8)<=0)
                throw new InvalidDataException("Current source exposure and aspect must be finite positive values.");
            return new NativeBloomFrameConstantsV1(this,current.Stamp,Slice(currentPreGbGlobal3328,0,448),explicitEnvironment,luts.Sha256(explicitEnvironment));
        }
        internal EndfieldNativeBloomGraph.Stage[] CreateStages(byte[] actualCurrentGlobal448)
        {
            var result=new EndfieldNativeBloomGraph.Stage[17];
            for(int n=0;n<17;n++)result[n]=new EndfieldNativeBloomGraph.Stage {
                label=n<9?"D"+n:"U"+(16-n),kernel=n==0?"KPrefilterHighQuality":n<9?"KDownsample":"KUpsampleHighQuality",
                width=Widths[n],height=Heights[n],dispatchX=Widths[n]/8+1,dispatchY=Heights[n]/8+1,dispatchZ=1,
                input0=n==0?-1:n-1,input1=n<9?-2:16-n,
                constant0=n==0?(byte[])actualCurrentGlobal448.Clone():CopyCapturedStageB0(n),constant1=n==0?CopyCapturedPrefilterB1():null };
            return result;
        }
        static int StageOffset(int index)=>index==0?0:index<9?448+(index-1)*16:576+(index-9)*48;
        internal static byte[] Slice(byte[] source,int offset,int count){var value=new byte[count];Buffer.BlockCopy(source,offset,value,0,count);return value;}
        internal static void RequireDimensions(byte[] source,int offset,int width,int height)
        { if(BitConverter.ToSingle(source,offset)!=width||BitConverter.ToSingle(source,offset+4)!=height||BitConverter.ToInt32(source,offset+8)!=BitConverter.ToInt32(BitConverter.GetBytes(1f/width),0)||BitConverter.ToInt32(source,offset+12)!=BitConverter.ToInt32(BitConverter.GetBytes(1f/height),0))throw new InvalidDataException("Captured native dimensions/reciprocals changed."); }
        static void RequireFinite(byte[] source,int offset,int count)
        {for(int i=0;i<count;i++)if(!float.IsFinite(BitConverter.ToSingle(source,offset+i*4)))throw new InvalidDataException("A consumed original post parameter is nonfinite.");}
    }

    public sealed class NativeBloomFrameConstantsV1
    {
        readonly byte[] global448;
        readonly NativeBloomCapturedProfileV1 profile;
        public NativeGpuFrameStampV1 Stamp { get; }
        public NativePostEnvironmentModeV1 Environment { get; }
        public string LutSha256 { get; }
        public string ConfigurationSha256 { get; }
        public NativeBloomCapturedProfileV1 Profile => profile;
        internal NativeBloomFrameConstantsV1(NativeBloomCapturedProfileV1 captured,NativeGpuFrameStampV1 stamp,byte[] global,NativePostEnvironmentModeV1 environment,string lutSha)
        {
            profile=captured;Stamp=stamp;global448=(byte[])global.Clone();Environment=environment;LutSha256=lutSha;
            using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
            {writer.Write("explicit-native-size-no-dlss-current-global-bloom352-v1");writer.Write(captured.SourceProfileSha256);writer.Write((int)environment);writer.Write(lutSha);writer.Flush();ConfigurationSha256=NativeGpuFrameStampV1.Hash(stream.ToArray());}
        }
        public byte[] CopyCurrentGlobal448()=>(byte[])global448.Clone();
        public byte[] CopyCapturedUberB1()=>profile.CopyCapturedUberB1();
        public byte[] CopyCapturedVertexB0()=>profile.CopyCapturedVertexB0();
        public EndfieldNativeBloomGraph.Stage[] CreateGraphStages()=>profile.CreateStages(global448);
    }
}
