using System;
using System.IO;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;

namespace HoShader.ZMDURP.ResearchDoFRuntimeAdapterV1
{
    public sealed class NativeDoFCapturedProfileV1
    {
        public const string Capture014649Sha256 = "ED02F2C971588C4440EEDFF8B6E804D179F69A18CDA36FCA7D8894206F3438AA";
        public const string Capture061736Sha256 = "44F33563AEA9B36BD44199BF38A6F952D9AC5238AC15DCF735F07A3DA0885891";
        readonly byte[] data;
        public string SourceCapture { get; }
        public string Original160Sha256 { get; }
        NativeDoFCapturedProfileV1(byte[] raw, string capture, string expected)
        {
            if (raw == null || raw.Length != 160 || NativeGpuFrameStampV1.Hash(raw) != expected)
                throw new InvalidDataException("Exact source-owned captured DoF160 required; no autofocus approximation.");
            data = (byte[])raw.Clone(); SourceCapture = capture; Original160Sha256 = expected;
            RequireDimensions(data, 64, 1280, 800); RequireDimensions(data, 80, 320, 200);
        }
        public static NativeDoFCapturedProfileV1 Original014649(byte[] raw) => new NativeDoFCapturedProfileV1(raw, "2026-11-15-014649/event116", Capture014649Sha256);
        public static NativeDoFCapturedProfileV1 Original061736(byte[] raw) => new NativeDoFCapturedProfileV1(raw, "2026-11-15-061736/event117", Capture061736Sha256);
        public byte[] Copy160() => (byte[])data.Clone();
        internal static void RequireDimensions(byte[] raw, int offset, int width, int height)
        {
            if (BitConverter.ToSingle(raw, offset) != width || BitConverter.ToSingle(raw, offset + 4) != height
                || BitConverter.ToInt32(raw, offset + 8) != BitConverter.ToInt32(BitConverter.GetBytes(1f / width), 0) || BitConverter.ToInt32(raw, offset + 12) != BitConverter.ToInt32(BitConverter.GetBytes(1f / height), 0))
                throw new InvalidDataException("Original full/half/tile extent or reciprocal changed.");
        }
    }
    public sealed class NativeDoFRuntimeHistoryDecisionV1
    {
        public NativeGpuFrameStampV1 CurrentStamp { get; }
        public NativeGpuFrameStampV1 LastCompletedStamp { get; }
        public string ConfigurationSha256 { get; }
        public bool CanUseHistory { get; }
        public string Reason { get; }
        internal NativeDoFRuntimeHistoryDecisionV1(NativeGpuFrameStampV1 current, NativeGpuFrameStampV1 last,
            string configuration, bool use, string reason)
        { CurrentStamp = current; LastCompletedStamp = last; ConfigurationSha256 = configuration; CanUseHistory = use; Reason = reason; }
    }
    public sealed class FrozenNativeDoFRuntimeStagesV1
    {
        readonly byte[] global48, dof160;
        public NativeGpuFrameStampV1 Stamp { get; }
        public NativeDoFRuntimeHistoryDecisionV1 History { get; }
        public string OriginalDoFDataSha256 { get; }
        internal FrozenNativeDoFRuntimeStagesV1(NativeGpuFrameStampV1 stamp, NativeDoFRuntimeHistoryDecisionV1 history,
            byte[] global, byte[] data, string original)
        { Stamp = stamp; History = history; global48 = (byte[])global.Clone(); dof160 = (byte[])data.Clone(); OriginalDoFDataSha256 = original; }
        public byte[] CopyCurrentGlobal48() => (byte[])global48.Clone();
        public byte[] CopyCurrentDoF160() => (byte[])dof160.Clone();
        public void Require(NativeGpuFrameStampV1 expected) => Stamp.Require(expected);
        // Identical stage construction to the frozen CPU writer. This creates no GPU object.
        public EndfieldNativeDepthOfFieldGraph.Stage[] CreateGraphStages()
        {
            var stages = new EndfieldNativeDepthOfFieldGraph.Stage[11];
            for (int n = 0; n < stages.Length; n++)
            {
                int divisor = n == 0 || n == 10 ? 1 : n == 2 || n == 3 ? 8 : 2;
                int width = 2560 / divisor, height = 1600 / divisor;
                byte[] cb0 = n == 0 ? Prefix(global48, 48) : n == 1 || n == 10 ? Prefix(global48, 16)
                    : Prefix(dof160, n == 2 || n == 3 ? 96 : 80);
                byte[] cb1 = n == 0 ? Prefix(dof160, 48) : n == 1 ? Prefix(dof160, 80) : n == 10 ? Prefix(dof160, 160) : null;
                stages[n] = new EndfieldNativeDepthOfFieldGraph.Stage { observedEvent = n + 107,
                    width = width, height = height, dispatchX = width / 8, dispatchY = height / 8, dispatchZ = 1,
                    constant0 = cb0, constant1 = cb1 };
            }
            return stages;
        }
        static byte[] Prefix(byte[] source, int count) { var b = new byte[count]; Buffer.BlockCopy(source, 0, b, 0, count); return b; }
    }
    /// <summary>Source-profile extension of the frozen CPU-only writer. No new
    /// shader arithmetic or focus calculation. Only reset Param3.y byte52 changes.</summary>
    public sealed class EndfieldNativeDoFCapturedProfileConstantsV1
    {
        readonly NativeDoFCapturedProfileV1 profile;
        public string ConfigurationSha256 { get; }
        public NativeDoFCapturedProfileV1 Profile => profile;
        public EndfieldNativeDepthOfFieldGraph.SamplerPolicy SamplerPolicy { get; }
        public bool OriginalTemporalSchedulerRecovered => false;
        public EndfieldNativeDoFCapturedProfileConstantsV1(NativeDoFCapturedProfileV1 capturedProfile,
            EndfieldNativeDepthOfFieldGraph.SamplerPolicy explicitSamplerPolicy)
        {
            profile = capturedProfile ?? throw new ArgumentNullException(nameof(capturedProfile));
            if (explicitSamplerPolicy != EndfieldNativeDepthOfFieldGraph.SamplerPolicy.PointClamp
                && explicitSamplerPolicy != EndfieldNativeDepthOfFieldGraph.SamplerPolicy.LinearClamp)
                throw new ArgumentOutOfRangeException(nameof(explicitSamplerPolicy));
            SamplerPolicy = explicitSamplerPolicy;
            using (var stream = new MemoryStream()) using (var writer = new BinaryWriter(stream))
            { writer.Write("endfield-dof-captured-profile-same-packet-fixed2560x1600-v1"); writer.Write((int)SamplerPolicy); writer.Write(profile.Copy160()); writer.Flush(); ConfigurationSha256 = NativeGpuFrameStampV1.Hash(stream.ToArray()); }
        }
        public NativeDoFRuntimeHistoryDecisionV1 EvaluateHistory(NativeGpuFrameStampV1 current,
            NativeGpuFrameStampV1 lastCompleted, string lastCompletedConfigurationSha256, bool explicitCameraCutOrReset)
        {
            if (current == null) throw new ArgumentNullException(nameof(current));
            string reason = explicitCameraCutOrReset ? "EXPLICIT_CAMERA_CUT_OR_RESET" : lastCompleted == null ? "FIRST_COMPLETED_FRAME"
                : lastCompleted.CameraInstanceId != current.CameraInstanceId ? "CAMERA_CHANGED"
                : lastCompletedConfigurationSha256 != ConfigurationSha256 ? "DOF_CONFIGURATION_CHANGED"
                : lastCompleted.SourceFrame == long.MaxValue || current.SourceFrame != lastCompleted.SourceFrame + 1
                    || current.PreviousSourceFrame != lastCompleted.SourceFrame ? "NON_CONSECUTIVE_CURRENT_FRAMES"
                : current.PreviousGpuStateSha256 != lastCompleted.CurrentGpuStateSha256 ? "PREVIOUS_GPU_STATE_DIFFERS_FROM_COMPLETED_CURRENT" : "GENUINE_ADJACENT_COMPLETED_HISTORY";
            return new NativeDoFRuntimeHistoryDecisionV1(current, lastCompleted, ConfigurationSha256,
                reason == "GENUINE_ADJACENT_COMPLETED_HISTORY", reason);
        }
        public FrozenNativeDoFRuntimeStagesV1 Freeze(NativeImmutableFrameV1 current,
            NativeGpuFrameStampV1 currentPreGbGlobalStamp, byte[] currentPreGbGlobal3328,
            NativeDoFRuntimeHistoryDecisionV1 history)
        {
            if (current == null || history == null) throw new ArgumentNullException("Current immutable frame and explicit history decision required.");
            current.Stamp.Require(currentPreGbGlobalStamp); current.Stamp.Require(history.CurrentStamp);
            if (history.ConfigurationSha256 != ConfigurationSha256) throw new InvalidDataException("History decision came from another DoF configuration.");
            if (currentPreGbGlobal3328 == null || currentPreGbGlobal3328.Length != 3328)
                throw new InvalidDataException("Require current PreGB Global3328 with explicit same-packet provenance.");
            var global = new byte[48]; Buffer.BlockCopy(currentPreGbGlobal3328, 0, global, 0, 48); NativeDoFCapturedProfileV1.RequireDimensions(global, 0, 2560, 1600);
            for (int i = 0; i < 12; i++) if (!float.IsFinite(BitConverter.ToSingle(global, i * 4))) throw new InvalidDataException("Nonfinite current ScreenSize/ZBufferParams.");
            float z = BitConverter.ToSingle(global, 40), w = BitConverter.ToSingle(global, 44);
            if (w <= 0 || z + w <= 0) throw new InvalidDataException("Current reverse-Z linear-depth denominators must remain positive.");
            byte[] original = profile.Copy160(), data = (byte[])original.Clone(), reset = BitConverter.GetBytes(history.CanUseHistory ? 0f : 1f);
            if (!BitConverter.IsLittleEndian) Array.Reverse(reset); Buffer.BlockCopy(reset, 0, data, 52, 4);
            for (int i = 0; i < 160; i++) if ((i < 52 || i >= 56) && data[i] != original[i]) throw new InvalidDataException("Unrecovered DoF parameter changed.");
            return new FrozenNativeDoFRuntimeStagesV1(current.Stamp, history, global, data, profile.Original160Sha256);
        }
    }
}
