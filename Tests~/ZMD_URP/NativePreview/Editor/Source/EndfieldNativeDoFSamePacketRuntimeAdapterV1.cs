using System;
using System.Collections.Generic;
using System.IO;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchDoFRuntimeAdapterV1
{
    public enum NativeDoFInputTransportV1
    {
        StrictLinearNativeInputs = 0,
        PointDepthMotionWithOwnedR11Copies = 1
    }
    public enum NativeDoFSubmissionStateV1 { Recording, Recorded, FaultedAwaitingGpuBarrier, CompletedHistory, Released }

    /// <summary>Typed original117 R11 product. It is not original118/119, external
    /// DLSS output or Bloom120 input. Its owning submission must remain retained.</summary>
    public sealed class NativeDoF117ProductV1
    {
        readonly NativeDoFSamePacketSubmissionV1 owner;
        internal NativeDoF117ProductV1(NativeDoFSamePacketSubmissionV1 submission) { owner = submission; }
        public NativeGpuFrameStampV1 Stamp => owner.Stamp;
        public RenderTexture Require(NativeGpuFrameStampV1 expected)
        {
            owner.Stamp.Require(expected);
            if (owner.State != NativeDoFSubmissionStateV1.Recorded && owner.State != NativeDoFSubmissionStateV1.CompletedHistory)
                throw new InvalidOperationException("DoF117 was not fully recorded or its owner was released.");
            return owner.Graph.Output;
        }
    }
    /// <summary>The next stage must explicitly consume the typed117 product.
    /// Implementations must identify their own118/119/external-upscale or explicit
    /// NativeSizeNoUpscalePreview route; direct117→Bloom is not original recovery.</summary>
    public interface INativeDoF117DownstreamV1
    {
        void Record(CommandBuffer commands, NativeDoF117ProductV1 current117);
    }

    public sealed class NativeDoFSamePacketSubmissionV1
    {
        internal EndfieldNativeDepthOfFieldGraph Graph;
        internal readonly List<RenderTexture> OwnedTransport = new List<RenderTexture>();
        internal RenderTexture PreparedScene, ResetScene, ResetCoC, PointHistoryScene;
        internal readonly object Owner;
        internal NativeDoFSamePacketSubmissionV1(object owner, FrozenNativeDoFRuntimeStagesV1 frozen,
            NativeDoFInputTransportV1 transport, RenderTexture hdr, RenderTexture motion, RenderTexture depth,
            NativeDoFSamePacketSubmissionV1 previous)
        {
            Owner = owner; Constants = frozen; InputTransport = transport; CurrentHdrR11 = hdr;
            CurrentMotionR10 = motion; CurrentSharedDepthStencil = depth; PreviousCompletedHistory = previous;
            Product117 = new NativeDoF117ProductV1(this); State = NativeDoFSubmissionStateV1.Recording;
        }
        public NativeGpuFrameStampV1 Stamp => Constants.Stamp;
        public FrozenNativeDoFRuntimeStagesV1 Constants { get; }
        public string ConfigurationSha256 => Constants.History.ConfigurationSha256;
        public NativeDoFInputTransportV1 InputTransport { get; }
        public NativeDoFSubmissionStateV1 State { get; internal set; }
        public NativeDoF117ProductV1 Product117 { get; }
        public RenderTexture CurrentHdrR11 { get; }
        public RenderTexture CurrentMotionR10 { get; }
        public RenderTexture CurrentSharedDepthStencil { get; }
        public NativeDoFSamePacketSubmissionV1 PreviousCompletedHistory { get; }
        EndfieldNativeDepthOfFieldGraph.Inputs recordedInputs;
        public EndfieldNativeDepthOfFieldGraph.Inputs RecordedInputs
        {
            get { return recordedInputs == null ? null : new EndfieldNativeDepthOfFieldGraph.Inputs {
                depth = recordedInputs.depth, waterDepth = recordedInputs.waterDepth, scene = recordedInputs.scene,
                motion = recordedInputs.motion, previousDownScene = recordedInputs.previousDownScene, previousDownCoC = recordedInputs.previousDownCoC }; }
            internal set { recordedInputs = value; }
        }
        public string LastRecordFailure { get; internal set; }
        public int RecordedDispatchCount => Graph == null ? 0 : Graph.LastDispatchCount;
        public int RecordedBindingCount => Graph == null ? 0 : Graph.LastBindingCount;
        public int OwnedTransportTextureCount => OwnedTransport.Count;
        public bool UsesOwnedSceneR11Copy => PreparedScene != null;
        public bool UsesOwnedPointHistoryR11Copy => PointHistoryScene != null;
        public RenderTexture SceneR11CopyForRawGate => PreparedScene;
        public RenderTexture PointHistoryR11CopyForRawGate => PointHistoryScene;
        public RenderTexture GraphDownScene108ForRawGate => RequireGraph().GetOutput(108, 1);
        public RenderTexture GraphDownCoC108ForRawGate => RequireGraph().GetOutput(108, 0);
        public RenderTexture HistoryScene108
        {
            get { var graph = RequireGraph(); return PointHistoryScene != null ? PointHistoryScene : graph.GetOutput(108, 1); }
        }
        public RenderTexture HistoryCoC108 => RequireGraph().GetOutput(108, 0);
        EndfieldNativeDepthOfFieldGraph RequireGraph()
        { if (State == NativeDoFSubmissionStateV1.Released || Graph == null) throw new ObjectDisposedException(nameof(NativeDoFSamePacketSubmissionV1)); return Graph; }
        internal void ReleaseAfterBarrier()
        {
            // Only the adapter calls this after a completed genuine barrier or
            // before any command was appended. Never let a caller dispose a ticket.
            State = NativeDoFSubmissionStateV1.Released;
            Graph?.Dispose(); Graph = null;
            foreach (var texture in OwnedTransport) if (texture != null) { texture.Release(); Destroy(texture); }
            OwnedTransport.Clear();
        }
        static void Destroy(Object value) { if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value); }
    }

    /// <summary>Explicit serialized direct-command adapter. Constructor/profile
    /// changes are managed-only. Record alone allocates a fresh immutable-CB graph.
    /// A possibly partially recorded ticket is retained until a genuine barrier.
    /// Completion callbacks must cover current/previous/transport AND downstream
    /// readers; CommandsRecorded, endCameraRendering alone or a bool is not a barrier.</summary>
    public sealed class EndfieldNativeDoFSamePacketRuntimeAdapterV1 : IDisposable
    {
        readonly ComputeShader[] computes;
        readonly NativeDoFInputTransportV1 transport;
        readonly List<NativeDoFSamePacketSubmissionV1> retired = new List<NativeDoFSamePacketSubmissionV1>();
        EndfieldNativeDoFCapturedProfileConstantsV1 writer;
        NativeDoFSamePacketSubmissionV1 pending, completed;
        bool disposed, completing;
        public NativeDoFSamePacketSubmissionV1 PendingSubmission => pending;
        public NativeDoFSamePacketSubmissionV1 LastCompletedHistory => completed;
        public bool IsGpuUsePending => pending != null;
        public int RetiredOwnersAwaitingCleanup => retired.Count;
        public string LastCleanupFailure { get; private set; }
        public string ConfigurationSha256 => writer.ConfigurationSha256;
        public NativeDoFCapturedProfileV1 Profile => writer.Profile;
        public NativeDoFInputTransportV1 InputTransport => transport;
        public bool OriginalTemporalSchedulerRecovered => false;
        public bool ActualSceneTemporalHistoryAccepted => false;
        public EndfieldNativeDoFSamePacketRuntimeAdapterV1(ComputeShader[] fiveOriginalComputes,
            NativeDoFCapturedProfileV1 explicitCapturedProfile, NativeDoFInputTransportV1 explicitInputTransport)
        {
            if (fiveOriginalComputes == null || fiveOriginalComputes.Length != 5)
                throw new ArgumentException("Exactly five frozen original DoF compute assets required.");
            computes = (ComputeShader[])fiveOriginalComputes.Clone();
            if (explicitInputTransport != NativeDoFInputTransportV1.StrictLinearNativeInputs
                && explicitInputTransport != NativeDoFInputTransportV1.PointDepthMotionWithOwnedR11Copies)
                throw new ArgumentOutOfRangeException(nameof(explicitInputTransport));
            transport = explicitInputTransport; SetProfile(explicitCapturedProfile);
        }
        /// <summary>Changes configuration only while no GPU use is pending. Prior
        /// graph stays alive; next EvaluateHistory detects the changed profile.</summary>
        public void SetProfile(NativeDoFCapturedProfileV1 capturedProfile)
        {
            Alive(); if (pending != null || completing) throw new InvalidOperationException("Cannot change DoF configuration while GPU use is pending.");
            writer = new EndfieldNativeDoFCapturedProfileConstantsV1(capturedProfile, transport == NativeDoFInputTransportV1.StrictLinearNativeInputs
                ? EndfieldNativeDepthOfFieldGraph.SamplerPolicy.LinearClamp : EndfieldNativeDepthOfFieldGraph.SamplerPolicy.PointClamp);
        }
        public NativeDoFSamePacketSubmissionV1 Record(CommandBuffer commands, NativeImmutableFrameV1 current,
            NativeGpuFrameStampV1 currentGlobalStamp, byte[] currentGlobal3328, RenderTexture currentHdrR11,
            RenderTexture currentOriginalEncodedMotionR10, RenderTexture sameCurrentDepthStencil,
            bool explicitCameraCutOrReset = false, Action<CommandBuffer, int> observeAfterOriginalStage = null)
        {
            Alive(); if (commands == null || current == null) throw new ArgumentNullException("Command buffer and immutable current frame required.");
            if (pending != null || completing) throw new InvalidOperationException("Previous possibly recorded DoF use still awaits a genuine GPU barrier.");
            if (completed != null && completed.Stamp.CameraInstanceId == current.Stamp.CameraInstanceId && current.Stamp.SourceFrame <= completed.Stamp.SourceFrame)
                throw new InvalidDataException("A completed source frame cannot be replayed as a new current DoF frame.");
            var history = writer.EvaluateHistory(current.Stamp, completed?.Stamp, completed?.ConfigurationSha256, explicitCameraCutOrReset);
            var frozen = writer.Freeze(current, currentGlobalStamp, currentGlobal3328, history);
            var filter = transport == NativeDoFInputTransportV1.StrictLinearNativeInputs ? FilterMode.Trilinear : FilterMode.Point;
            RequireColor(currentHdrR11, GraphicsFormat.B10G11R11_UFloatPack32, 2560, 1600, filter, "current HDR R11");
            RequireColor(currentOriginalEncodedMotionR10, GraphicsFormat.A2B10G10R10_UNormPack32, 2560, 1600, filter, "current original-encoded motion R10");
            RequireDepth(sameCurrentDepthStencil, filter);
            var ticket = new NativeDoFSamePacketSubmissionV1(this, frozen, transport, currentHdrR11,
                currentOriginalEncodedMotionR10, sameCurrentDepthStencil, history.CanUseHistory ? completed : null);
            bool anyCommandMayBeRecorded = false;
            try
            {
                ticket.Graph = new EndfieldNativeDepthOfFieldGraph(computes, frozen.CreateGraphStages(), writer.SamplerPolicy,
                    EndfieldNativeDepthOfFieldGraph.InputViewMode.NativeDepthMotion);
                if (transport == NativeDoFInputTransportV1.PointDepthMotionWithOwnedR11Copies)
                {
                    ticket.PreparedScene = Own(ticket, 2560, 1600, GraphicsFormat.B10G11R11_UFloatPack32, FilterMode.Trilinear, "Explicit current R11 raw-copy transport to DoF scene sampler");
                    ticket.PointHistoryScene = Own(ticket, 1280, 800, GraphicsFormat.B10G11R11_UFloatPack32, FilterMode.Point, "Explicit prior108 R11 raw-copy transport to PointClamp history");
                }
                if (!history.CanUseHistory)
                {
                    ticket.ResetScene = Own(ticket, 1280, 800, GraphicsFormat.B10G11R11_UFloatPack32, filter, "Explicit finite black DoF reset scene control");
                    ticket.ResetCoC = Own(ticket, 1280, 800, GraphicsFormat.R16_SFloat, filter, "Explicit finite black DoF reset CoC control");
                }
                var inputs = new EndfieldNativeDepthOfFieldGraph.Inputs { depth = sameCurrentDepthStencil, waterDepth = sameCurrentDepthStencil,
                    scene = ticket.PreparedScene != null ? ticket.PreparedScene : currentHdrR11, motion = currentOriginalEncodedMotionR10,
                    previousDownScene = history.CanUseHistory ? completed.HistoryScene108 : ticket.ResetScene,
                    previousDownCoC = history.CanUseHistory ? completed.HistoryCoC108 : ticket.ResetCoC };
                ticket.Graph.Validate(inputs); ticket.RecordedInputs = inputs;
                // Publish the owner before the first append. Every catch thereafter
                // preserves all graph/copy/reset/history resources and locks Record.
                pending = ticket; anyCommandMayBeRecorded = true;
                if (ticket.PreparedScene != null) commands.CopyTexture(currentHdrR11, ticket.PreparedScene);
                if (ticket.ResetScene != null) { ClearFiniteBlack(commands, ticket.ResetScene); ClearFiniteBlack(commands, ticket.ResetCoC); }
                ticket.Graph.Record(commands, inputs, observeAfterOriginalStage);
                if (ticket.PointHistoryScene != null) commands.CopyTexture(ticket.Graph.GetOutput(108, 1), ticket.PointHistoryScene);
                if (ticket.Graph.RecordCount != 1 || ticket.Graph.LastDispatchCount != 11 || ticket.Graph.LastBindingCount != 27)
                    throw new InvalidDataException("Exact eleven-dispatch/twenty-seven-binding DoF record changed.");
                var bindings = ticket.Graph.LastBindings;
                if (!ReferenceEquals(bindings[0].Texture, sameCurrentDepthStencil) || !ReferenceEquals(bindings[1].Texture, sameCurrentDepthStencil)
                    || bindings[0].Aspect != RenderTextureSubElement.Depth || bindings[1].Aspect != RenderTextureSubElement.Depth)
                    throw new InvalidDataException("DoF107 must sample both slots from the same actual D32S8 Depth aspect.");
                ticket.State = NativeDoFSubmissionStateV1.Recorded; return ticket;
            }
            catch (Exception error)
            {
                ticket.LastRecordFailure = error.ToString();
                if (anyCommandMayBeRecorded) { ticket.State = NativeDoFSubmissionStateV1.FaultedAwaitingGpuBarrier; pending = ticket; }
                else ticket.ReleaseAfterBarrier();
                throw;
            }
        }
        public void CompleteHistory(NativeDoFSamePacketSubmissionV1 expected, Action genuineGpuBarrier)
        {
            RequirePending(expected);
            if (expected.State != NativeDoFSubmissionStateV1.Recorded) throw new InvalidOperationException("A failed/partial DoF record cannot become completed history. Abandon it after a barrier.");
            RunBarrier(genuineGpuBarrier); // throwing leaves every pending owner alive
            if (completed != null) retired.Add(completed);
            completed = expected; pending = null; expected.State = NativeDoFSubmissionStateV1.CompletedHistory;
            CleanupRetired();
        }
        public void AbandonPendingAfterGpuBarrier(NativeDoFSamePacketSubmissionV1 expected, Action genuineGpuBarrier)
        {
            RequirePending(expected); RunBarrier(genuineGpuBarrier);
            pending = null; retired.Add(expected); CleanupRetired();
            // Previous genuinely completed history is unchanged; the next numeric
            // frame gap or explicit reset determines whether it can still be used.
        }
        public void ShutdownAfterGpuBarrier(Action genuineGpuBarrier)
        {
            Alive(); if (completing) throw new InvalidOperationException("GPU completion is already in progress."); RunBarrier(genuineGpuBarrier);
            if (pending != null) { retired.Add(pending); pending = null; }
            if (completed != null) { retired.Add(completed); completed = null; }
            CleanupRetired(); if (retired.Count == 0) disposed = true;
        }
        public void Dispose()
        {
            if (disposed) return;
            if (pending != null || completing) throw new InvalidOperationException("Do not release pending native DoF resources before a genuine GPU barrier.");
            if (completed != null) { retired.Add(completed); completed = null; }
            CleanupRetired(); if (retired.Count != 0) throw new InvalidOperationException("Completed DoF owners remain after a cleanup failure: " + LastCleanupFailure);
            disposed = true;
        }
        void RunBarrier(Action barrier)
        {
            if (barrier == null) throw new ArgumentNullException(nameof(barrier), "Actual GPU fence/readback completion callback required.");
            if (completing) throw new InvalidOperationException("GPU completion callback cannot reenter this adapter.");
            completing = true; try { barrier(); } finally { completing = false; }
        }
        void RequirePending(NativeDoFSamePacketSubmissionV1 expected)
        { Alive(); if (completing || expected == null || !ReferenceEquals(expected.Owner, this) || !ReferenceEquals(pending, expected)) throw new InvalidOperationException("This adapter has no such pending DoF submission."); }
        void Alive() { if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeDoFSamePacketRuntimeAdapterV1)); }
        void CleanupRetired()
        {
            LastCleanupFailure = null;
            for (int i = retired.Count - 1; i >= 0; i--)
                try { retired[i].ReleaseAfterBarrier(); retired.RemoveAt(i); }
                catch (Exception error) { LastCleanupFailure = error.ToString(); }
        }
        static void ClearFiniteBlack(CommandBuffer commands, RenderTexture texture)
        { commands.SetRenderTarget(texture); commands.ClearRenderTarget(false, true, Color.clear); }
        static RenderTexture Own(NativeDoFSamePacketSubmissionV1 owner, int width, int height, GraphicsFormat format, FilterMode filter, string label)
        {
            var descriptor = new RenderTextureDescriptor(width, height) { graphicsFormat = format, depthStencilFormat = GraphicsFormat.None,
                msaaSamples = 1, volumeDepth = 1, dimension = TextureDimension.Tex2D, enableRandomWrite = false, useMipMap = false,
                autoGenerateMips = false, mipCount = 1, sRGB = false, useDynamicScale = false, memoryless = RenderTextureMemoryless.None };
            var texture = new RenderTexture(descriptor) { name = label, hideFlags = HideFlags.HideAndDontSave,
                filterMode = filter, wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Clamp, wrapModeW = TextureWrapMode.Clamp, anisoLevel = 0, mipMapBias = 0 };
            owner.OwnedTransport.Add(texture);
            if (!texture.Create()) throw new NotSupportedException("Explicit native-format DoF transport target was not created.");
            RequireColor(texture, format, width, height, filter, label); return texture;
        }
        static void RequireColor(RenderTexture texture, GraphicsFormat format, int width, int height, FilterMode filter, string label)
        {
            if (texture == null || !texture.IsCreated() || texture.width != width || texture.height != height || texture.graphicsFormat != format
                || texture.depthStencilFormat != GraphicsFormat.None || texture.dimension != TextureDimension.Tex2D || texture.volumeDepth != 1
                || texture.antiAliasing != 1 || texture.mipmapCount != 1 || texture.sRGB || texture.bindTextureMS || texture.useDynamicScale
                || texture.memorylessMode != RenderTextureMemoryless.None || texture.filterMode != filter || texture.wrapModeU != TextureWrapMode.Clamp
                || texture.wrapModeV != TextureWrapMode.Clamp || texture.wrapModeW != TextureWrapMode.Clamp || texture.anisoLevel != 0 || texture.mipMapBias != 0)
                throw new InvalidDataException("Explicit pure-color native input/storage/sampler contract differs: " + label);
        }
        static void RequireDepth(RenderTexture texture, FilterMode filter)
        {
            if (texture == null || !texture.IsCreated() || texture.width != 2560 || texture.height != 1600 || texture.graphicsFormat != GraphicsFormat.None
                || texture.depthStencilFormat != GraphicsFormat.D32_SFloat_S8_UInt || texture.dimension != TextureDimension.Tex2D || texture.volumeDepth != 1
                || texture.antiAliasing != 1 || texture.mipmapCount != 1 || texture.sRGB || texture.enableRandomWrite || texture.bindTextureMS || texture.useDynamicScale
                || texture.memorylessMode != RenderTextureMemoryless.None || texture.filterMode != filter || texture.wrapModeU != TextureWrapMode.Clamp
                || texture.wrapModeV != TextureWrapMode.Clamp || texture.wrapModeW != TextureWrapMode.Clamp || texture.anisoLevel != 0 || texture.mipMapBias != 0
                || texture.descriptor.shadowSamplingMode != ShadowSamplingMode.None)
                throw new InvalidDataException("Require the actual current shared full2560x1600 pure D32S8 object with explicit sampler contract.");
        }
    }
}
