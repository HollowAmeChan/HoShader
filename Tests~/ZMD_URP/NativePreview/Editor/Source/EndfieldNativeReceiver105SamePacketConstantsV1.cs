using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedCasterV1;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;

namespace HoShader.ZMDURP.ResearchReceiver105SamePacketV1
{
    /// <summary>Private CPU constants for one canonical Animator packet. Static
    /// source role mapping is allowed only with its exact explicitly fixed source
    /// world-light matrix. No captured depth, HDR, SH, atlas or palette is read.</summary>
    public sealed class FrozenNativeReceiver105ConstantsV1
    {
        readonly byte[][] constants;
        public NativeGpuFrameStampV1 Stamp { get; }
        public string StaticTemplateSha256 { get; }
        public string FixedWorldLightSha256 { get; }
        public string StaticSourceQualification { get; }
        public bool FixedSourceLightControl => true;
        public bool OriginalRuntimeSamplerRecovered => false;
        internal FrozenNativeReceiver105ConstantsV1(NativeGpuFrameStampV1 stamp, byte[][] cb,
            string template, string light, string qualification)
        {
            Stamp = stamp; constants = Clone(cb); StaticTemplateSha256 = template;
            FixedWorldLightSha256 = light; StaticSourceQualification = qualification;
        }
        public byte[][] CopyConstants() => Clone(constants);
        public void Require(NativeGpuFrameStampV1 expected) => Stamp.Require(expected);
        static byte[][] Clone(byte[][] source) => source.Select(b => (byte[])b.Clone()).ToArray();
    }

    /// <summary>CPU-only preparation for source105. The source ShadowPlane,
    /// material/role/cloud/ASM controls remain explicit static templates; current
    /// VP/origin/jitter are emitted by the existing canonical camera core. The
    /// four recovered Global camera float4 fields are borrowed only from current
    /// PreGB globals bearing the same complete GPU packet stamp.</summary>
    public sealed class EndfieldNativeReceiver105SamePacketConstantsV1
    {
        static readonly int[] Extents = { 720, 320, 65344, 720, 1696, 96, 16, 6320, 64, 64 };
        static readonly int[] GlobalCameraOffsets = { 0, 48, 64, 304 };
        readonly byte[][] templates;
        readonly string qualification;
        public string StaticTemplateSha256 { get; }
        public string FixedWorldLightSha256 { get; }

        public EndfieldNativeReceiver105SamePacketConstantsV1(byte[][] originalTenConstants,
            string expectedStaticTemplateSha256, byte[] exactOriginalWorldLightVP64,
            string explicitStaticSourceQualification)
        {
            if (originalTenConstants == null || originalTenConstants.Length != 10
                || Enumerable.Range(0, 10).Any(i => originalTenConstants[i] == null || originalTenConstants[i].Length != Extents[i]))
                throw new InvalidDataException("Exactly ten original source105 CB windows are required.");
            templates = originalTenConstants.Select(b => (byte[])b.Clone()).ToArray();
            if (!templates[0].SequenceEqual(templates[3])) throw new InvalidDataException("Original105 VS/PS Transform720 must agree.");
            foreach (int offset in GlobalCameraOffsets) Equal(templates[1], templates[4], offset, 16, "Original Global camera fields disagree.");
            StaticTemplateSha256 = HashTemplates(templates);
            if (StaticTemplateSha256 != expectedStaticTemplateSha256) throw new InvalidDataException("Pinned original source105 templates changed.");
            if (exactOriginalWorldLightVP64 == null || exactOriginalWorldLightVP64.Length != 64)
                throw new InvalidDataException("Explicit original fixed world light VP64 is required.");
            for (int i = 0; i < 16; i++) if (!float.IsFinite(BitConverter.ToSingle(exactOriginalWorldLightVP64, i * 4)))
                throw new InvalidDataException("Fixed source light matrix must be finite float32.");
            FixedWorldLightSha256 = NativeGpuFrameStampV1.Hash(exactOriginalWorldLightVP64);
            qualification = string.IsNullOrWhiteSpace(explicitStaticSourceQualification)
                ? throw new ArgumentException("State static light/frustum/role selection and neutral shadow controls explicitly.")
                : explicitStaticSourceQualification;
        }

        public FrozenNativeReceiver105ConstantsV1 Freeze(NativeImmutableFrameV1 frame,
            NativeGpuFrameStampV1 currentPreGbGlobalsStamp, byte[] currentPreGbGlobal3328,
            NativeWorldShadowFrameV1 currentFixedLight)
        {
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            frame.Stamp.Require(currentPreGbGlobalsStamp); frame.Stamp.Require(currentFixedLight?.Stamp);
            if (currentFixedLight.WorldViewProjectionSha256 != FixedWorldLightSha256)
                throw new InvalidDataException("Static source105 role mapping cannot consume a changed light/frustum.");
            if (currentPreGbGlobal3328 == null || currentPreGbGlobal3328.Length != 3328)
                throw new InvalidDataException("Require the complete current PreGB VS1 Global3328, never a stale prefix.");
            var currentGlobal = (byte[])currentPreGbGlobal3328.Clone();
            if (BitConverter.ToSingle(currentGlobal, 0) != 2560 || BitConverter.ToSingle(currentGlobal, 4) != 1600)
                throw new InvalidDataException("Source105 remains limited to the fixed 2560x1600 viewport.");
            var source = frame.CopyProviderInputs();
            frame.Stamp.Require(NativeGpuFrameStampV1.Create(source, frame.Stamp.CameraInstanceId));
            byte[] checkedJitter = EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB1(currentGlobal, source.currentCamera);
            Equal(currentGlobal, checkedJitter, 312, 8, "Current PreGB Global jitter does not belong to this camera packet.");

            var cb = templates.Select(b => (byte[])b.Clone()).ToArray();
            // Existing core requires current+previous full Transform extent1312.
            // Padding is CPU staging only. Original105 binds the unchanged720B
            // prefix and consumes only current VP512..575 and origin704..715.
            var padded = new byte[1536]; Buffer.BlockCopy(cb[0], 0, padded, 0, 720);
            byte[] fullCamera = EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB0(padded, source.currentCamera, source.previousCamera);
            Buffer.BlockCopy(fullCamera, 0, cb[0], 0, 720); cb[3] = (byte[])cb[0].Clone();
            foreach (int offset in GlobalCameraOffsets)
            {
                Buffer.BlockCopy(currentGlobal, offset, cb[1], offset, 16);
                Buffer.BlockCopy(currentGlobal, offset, cb[4], offset, 16);
            }
            for (int i = 0; i < cb.Length; i++) ValidateOnlyRecoveredBytes(templates[i], cb[i], i);
            return new FrozenNativeReceiver105ConstantsV1(frame.Stamp, cb, StaticTemplateSha256, FixedWorldLightSha256, qualification);
        }
        static void Equal(byte[] a, byte[] b, int start, int count, string error)
        { for (int i = start; i < start + count; i++) if (a[i] != b[i]) throw new InvalidDataException(error); }
        static void ValidateOnlyRecoveredBytes(byte[] before, byte[] after, int cb)
        {
            bool Range(int at, int start, int end) => at >= start && at < end;
            bool Allowed(int at) => (cb == 0 || cb == 3) && (Range(at, 512, 576) || Range(at, 704, 716))
                || (cb == 1 || cb == 4) && GlobalCameraOffsets.Any(start => Range(at, start, start + 16));
            for (int i = 0; i < before.Length; i++) if (before[i] != after[i] && !Allowed(i))
                throw new InvalidDataException("Unrecovered receiver105 byte changed: CB" + cb + "/" + i);
        }
        public static string HashTemplates(byte[][] tenConstants)
        {
            if (tenConstants == null || tenConstants.Length != 10 || tenConstants.Any(b => b == null))
                throw new ArgumentException("All ten byte windows required.");
            using (var stream = new MemoryStream()) using (var writer = new BinaryWriter(stream))
            { foreach (byte[] cb in tenConstants) { writer.Write(cb.Length); writer.Write(cb); } writer.Flush(); return NativeGpuFrameStampV1.Hash(stream.ToArray()); }
        }
    }
}
