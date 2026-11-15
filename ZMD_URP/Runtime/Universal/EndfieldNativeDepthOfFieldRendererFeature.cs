using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>
    /// A current-camera RenderGraph product. Its handle is valid only within the
    /// current graph; a later pass must declare a read of Output before using it.
    /// This product does not replace the camera color or publish global validity.
    /// </summary>
    public sealed class EndfieldNativeDepthOfFieldProduct : ContextItem
    {
        public TextureHandle Output { get; internal set; }
        public int CameraInstanceId { get; internal set; }
        public int SubmissionSerial { get; internal set; }
        public bool IsValid => Output.IsValid();

        public override void Reset()
        {
            Output = TextureHandle.nullHandle;
            CameraInstanceId = 0;
            SubmissionSerial = 0;
        }
    }

    /// <summary>
    /// An explicit camera submission. The caller owns the graph and all textures,
    /// supplies inputs matching the graph's explicit normalized or native-view
    /// contract, and retains all current/history resources
    /// until GPU completion. This wrapper owns only non-owning RTHandle wrappers.
    /// Arm once before each desired camera render; a second render cannot reuse a
    /// consumed submission. No camera textures, history or zero motion are inferred.
    /// </summary>
    public sealed class EndfieldNativeDepthOfFieldSubmission : IDisposable
    {
        public enum SubmissionState { Ready, Armed, Declared, CommandsRecorded, Rejected, Disposed }

        static readonly Dictionary<int, EndfieldNativeDepthOfFieldSubmission> Pending = new Dictionary<int, EndfieldNativeDepthOfFieldSubmission>();
        static readonly int[] OutputCounts = { 1, 2, 1, 1, 3, 1, 1, 1, 2, 1, 1 };
        readonly Dictionary<Texture, int> indices = new Dictionary<Texture, int>();
        readonly List<RTHandle> wrappers = new List<RTHandle>();
        readonly int[] inputIndices = new int[6];
        readonly int[][] targetIndices = new int[11][];
        readonly int[] diagnosticIndices;
        readonly Action<CommandBuffer, int> afterStage;
        readonly EndfieldNativeDepthOfFieldGraph graph;
        readonly EndfieldNativeDepthOfFieldGraph.Inputs inputs;
        readonly Camera camera;
        readonly int cameraId;
        int serial;
        bool renderGraphPassPending;
        EndfieldNativeDepthOfFieldProduct declaredProduct;

        public SubmissionState State { get; private set; } = SubmissionState.Ready;
        public string Rejection { get; private set; }
        public int SubmissionSerial => serial;
        public int GraphRecordCalls { get; private set; }
        public int LastDispatchCount { get; private set; }
        public int LastUniqueImports { get; private set; }
        public bool Last112And114ImportIdentical { get; private set; }
        public bool Last108And117SceneImportIdentical { get; private set; }
        public Camera OwnerCamera => camera;
        public bool IsRenderGraphPending => renderGraphPassPending;
        public int RegisteredPassCount { get; private set; }

        /// <param name="diagnosticWrites">
        /// Optional caller-owned snapshot targets used by afterStage. Every texture
        /// written by that callback must be listed; they are declared Write in RG.
        /// The callback must only append commands and must not throw or read back.
        /// </param>
        public EndfieldNativeDepthOfFieldSubmission(Camera camera, EndfieldNativeDepthOfFieldGraph graph,
            EndfieldNativeDepthOfFieldGraph.Inputs inputs, Action<CommandBuffer, int> afterStage = null,
            RenderTexture[] diagnosticWrites = null)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (graph == null || graph.IsDisposed) throw new ArgumentException("Supply a live validated native DoF graph.", nameof(graph));
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            if ((afterStage == null) != (diagnosticWrites == null)) throw new ArgumentException("Declare all diagnostic writes together with the observer.");
            graph.Validate(inputs);
            this.camera = camera;
            cameraId = camera.GetInstanceID();
            this.graph = graph;
            this.afterStage = afterStage;
            this.inputs = new EndfieldNativeDepthOfFieldGraph.Inputs {
                depth = inputs.depth, waterDepth = inputs.waterDepth, scene = inputs.scene, motion = inputs.motion,
                previousDownScene = inputs.previousDownScene, previousDownCoC = inputs.previousDownCoC
            };
            try
            {
                Texture[] sources = { inputs.depth, inputs.waterDepth, inputs.scene, inputs.motion, inputs.previousDownScene, inputs.previousDownCoC };
                for (int i = 0; i < sources.Length; i++) inputIndices[i] = Wrap(sources[i]);
                var targets = new HashSet<int>();
                for (int e = 0; e < targetIndices.Length; e++)
                {
                    targetIndices[e] = new int[OutputCounts[e]];
                    for (int slot = 0; slot < OutputCounts[e]; slot++)
                    {
                        int index = Wrap(graph.GetOutput(e + 107, slot));
                        if (Array.IndexOf(inputIndices, index) >= 0) throw new ArgumentException("External input aliases a current graph output.");
                        targetIndices[e][slot] = index;
                        targets.Add(index);
                    }
                }
                if (targets.Count != 14 || targetIndices[5][0] != targetIndices[7][0]) throw new ArgumentException("The native14-target112/114 ownership contract changed.");
                diagnosticIndices = new int[diagnosticWrites?.Length ?? 0];
                var diagnostic = new HashSet<int>();
                for (int i = 0; i < diagnosticIndices.Length; i++)
                {
                    int index = Wrap(diagnosticWrites[i]);
                    if (targets.Contains(index) || Array.IndexOf(inputIndices, index) >= 0 || !diagnostic.Add(index))
                        throw new ArgumentException("Diagnostic snapshots must be unique and cannot alias inputs or graph targets.");
                    diagnosticIndices[i] = index;
                }
            }
            catch { ReleaseWrappers(); throw; }
        }

        int Wrap(Texture texture)
        {
            ValidateWrappedTexture(texture);
            if (indices.TryGetValue(texture, out int index)) return index;
            index = wrappers.Count;
            wrappers.Add(texture is RenderTexture renderTexture ? RTHandles.Alloc(renderTexture, false) : RTHandles.Alloc(texture));
            indices.Add(texture, index);
            return index;
        }

        static void ValidateWrappedTexture(Texture texture)
        {
            if (texture == null || texture.dimension != TextureDimension.Tex2D || texture.mipmapCount != 1)
                throw new ArgumentException("Declare a live single-mip2D input/target.");
            if (texture is RenderTexture rt && (!rt.IsCreated() || rt.antiAliasing != 1))
                throw new ArgumentException("Declare a created non-MSAA target.");
        }

        void ValidateSubmission()
        {
            // Unity's overloaded null check detects a destroyed camera/texture.
            // Validate before reading scene.width or registering any graph pass.
            if (camera == null) throw new InvalidOperationException("The source camera no longer exists.");
            graph.Validate(inputs);
            foreach (var texture in indices.Keys) ValidateWrappedTexture(texture);
        }

        public void Arm()
        {
            if (State != SubmissionState.Ready && State != SubmissionState.CommandsRecorded)
                throw new InvalidOperationException("Cancel or finish the prior submission before arming.");
            try { ValidateSubmission(); }
            catch (Exception error) { Reject(error.Message); throw; }
            if (Pending.ContainsKey(cameraId)) throw new InvalidOperationException("This camera already has a pending native DoF submission.");
            serial++;
            Rejection = null;
            LastDispatchCount = 0;
            LastUniqueImports = 0;
            Last112And114ImportIdentical = Last108And117SceneImportIdentical = false;
            Pending.Add(cameraId, this);
            State = SubmissionState.Armed;
        }

        public void CancelPending()
        {
            if (State != SubmissionState.Armed) return;
            if (Pending.TryGetValue(cameraId, out var pending) && ReferenceEquals(pending, this))
                Pending.Remove(cameraId);
            State = SubmissionState.Ready;
        }

        internal static bool HasPending(Camera camera) => camera != null && Pending.TryGetValue(camera.GetInstanceID(), out var frame)
            && ReferenceEquals(frame.camera, camera) && frame.State == SubmissionState.Armed;

        internal static EndfieldNativeDepthOfFieldSubmission Take(Camera camera)
        {
            if (!HasPending(camera)) return null;
            var frame = Pending[camera.GetInstanceID()];
            Pending.Remove(camera.GetInstanceID());
            // Taking a submission does not register a RenderGraph pass. Failed
            // preflight is therefore still safely disposable.
            return frame;
        }

        internal void Declare(RenderGraph renderGraph, ContextContainer frameData)
        {
            EndfieldNativeDepthOfFieldProduct product = null;
            try
            {
                product = frameData.GetOrCreate<EndfieldNativeDepthOfFieldProduct>();
                product.Reset();
                if (State != SubmissionState.Armed) throw new InvalidOperationException("The camera submission is not armed.");
                ValidateSubmission();
                var cameraData = frameData.Get<UniversalCameraData>();
                if (!ReferenceEquals(cameraData.camera, camera) || cameraData.renderType != CameraRenderType.Base || cameraData.xr != null && cameraData.xr.enabled
                    || cameraData.cameraTargetDescriptor.width != inputs.scene.width || cameraData.cameraTargetDescriptor.height != inputs.scene.height
                    || cameraData.cameraTargetDescriptor.msaaSamples != 1 || camera.rect != new Rect(0, 0, 1, 1))
                    throw new InvalidOperationException("Require the matching fixed-size non-XR, non-MSAA base camera and full viewport.");
                var handles = new TextureHandle[wrappers.Count];
                for (int i = 0; i < wrappers.Count; i++) handles[i] = renderGraph.ImportTexture(wrappers[i]);
                LastUniqueImports = handles.Length;
                Last112And114ImportIdentical = handles[targetIndices[5][0]].Equals(handles[targetIndices[7][0]]);
                // Both stage108 and117 use the one external scene import. Record also
                // checks the actual graph binding objects after appending its commands.
                Last108And117SceneImportIdentical = false;
                using (var builder = renderGraph.AddUnsafePass<PassData>("Endfield native DoF107-117", out var data))
                {
                    // From this point a registered graph can retain imported wrappers,
                    // even if UseTexture/SetRenderFunc/builder.Dispose later throws.
                    renderGraphPassPending = true;
                    RegisteredPassCount++;
                    State = SubmissionState.Declared;
                    data.frame = this;
                    var read = new HashSet<int>(inputIndices);
                    foreach (int index in read) builder.UseTexture(handles[index], AccessFlags.Read);
                    var written = new HashSet<int>();
                    foreach (var row in targetIndices) foreach (int index in row)
                        if (written.Add(index)) builder.UseTexture(handles[index], AccessFlags.ReadWrite);
                    foreach (int index in diagnosticIndices) builder.UseTexture(handles[index], AccessFlags.Write);
                    builder.AllowPassCulling(false);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((PassData pass, UnsafeGraphContext context) => pass.frame.Record(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd)));
                }
                // A valid product is published only after shared input/output
                // preflight and successful pass registration/configuration.
                declaredProduct = product;
                product.Output = handles[targetIndices[10][0]];
                product.CameraInstanceId = cameraId;
                product.SubmissionSerial = serial;
            }
            catch (Exception error)
            {
                product?.Reset();
                Reject(error.Message);
                // Do not release wrappers after registration. A registered failure
                // must unwind with its graph; Dispose remains blocked meanwhile.
                if (renderGraphPassPending) throw;
            }
        }

        sealed class PassData { public EndfieldNativeDepthOfFieldSubmission frame; }

        void Record(CommandBuffer commands)
        {
            try
            {
                if (State != SubmissionState.Declared) throw new InvalidOperationException("The camera submission was already consumed or disposed.");
                graph.Record(commands, inputs, afterStage);
                Texture scene108 = null, scene117 = null;
                for (int i = 0; i < graph.LastBindingCount; i++)
                {
                    var binding = graph.LastBindings[i];
                    if (binding.ObservedEvent == 108 && binding.Slot == 0) scene108 = binding.Texture;
                    if (binding.ObservedEvent == 117 && binding.Slot == 0) scene117 = binding.Texture;
                }
                Last108And117SceneImportIdentical = ReferenceEquals(scene108, inputs.scene) && ReferenceEquals(scene117, inputs.scene)
                    && indices[scene108] == inputIndices[2] && indices[scene117] == inputIndices[2];
                GraphRecordCalls++;
                LastDispatchCount = graph.LastDispatchCount;
                State = SubmissionState.CommandsRecorded;
            }
            catch (Exception error) { Reject(error.Message); throw; }
            finally { renderGraphPassPending = false; declaredProduct = null; }
        }

        void Reject(string message)
        {
            if (Pending.TryGetValue(cameraId, out var pending) && ReferenceEquals(pending, this)) Pending.Remove(cameraId);
            declaredProduct?.Reset();
            Rejection = message;
            State = SubmissionState.Rejected;
        }

        void ReleaseWrappers()
        {
            foreach (var wrapper in wrappers) wrapper?.Release();
            wrappers.Clear();
            indices.Clear();
        }

        /// <summary>Call only after the submitted commands and all GPU readers finish.</summary>
        public void Dispose()
        {
            if (State == SubmissionState.Disposed) return;
            if (renderGraphPassPending) throw new InvalidOperationException("Do not release imports while the RenderGraph is pending execution.");
            CancelPending();
            ReleaseWrappers();
            State = SubmissionState.Disposed;
        }
    }

    /// <summary>
    /// Optional URP17 RenderGraph bridge for the tested native graph. Six input
    /// producers/history and a later color consumer remain explicit caller duties.
    /// No compatibility-mode fallback, history synthesis or implicit camera-color
    /// replacement is performed. Base material use does not require this feature.
    /// </summary>
    public sealed class EndfieldNativeDepthOfFieldRendererFeature : ScriptableRendererFeature
    {
        sealed class NativePass : ScriptableRenderPass
        {
            public NativePass() { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing; }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var camera = frameData.Get<UniversalCameraData>().camera;
                EndfieldNativeDepthOfFieldSubmission.Take(camera)?.Declare(renderGraph, frameData);
            }
        }
        NativePass pass;
        public override void Create() { pass = new NativePass(); }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (EndfieldNativeDepthOfFieldSubmission.HasPending(renderingData.cameraData.camera)) renderer.EnqueuePass(pass);
        }
    }
}
