using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Explicit D3D11 native107-117 DoF command graph. Its caller supplies all six
    /// current-camera/history inputs and exact raw constant-buffer prefixes.
    /// The default normalized RGBA32F entry contract remains unchanged. An explicit
    /// NativeDepthMotion mode binds the observed shared D32S8 depth-aspect resource
    /// and packed R10 motion directly; no input conversion or history is synthesized.
    /// Original sampler creation descriptors and game-frame parity remain separate.
    /// </summary>
    public sealed class EndfieldNativeDepthOfFieldGraph : IDisposable
    {
        public enum SamplerPolicy { PointClamp, LinearClamp }
        public enum InputViewMode { NormalizedRgba32 = 0, NativeDepthMotion = 1 }
        public enum ExternalRole { None = -1, Depth = 0, WaterDepth = 1, Scene = 2, Motion = 3, PreviousDownScene = 4, PreviousDownCoC = 5 }

        public sealed class Stage
        {
            public int observedEvent, width, height, dispatchX, dispatchY, dispatchZ;
            public byte[] constant0, constant1;
        }

        public sealed class Inputs
        {
            public Texture depth, waterDepth, scene, motion, previousDownScene, previousDownCoC;
        }

        /// <summary>Actual texture object submitted to SetComputeTextureParam.</summary>
        public readonly struct Binding
        {
            public readonly int ObservedEvent, Slot, ProducerEvent, ProducerSlot;
            public readonly ExternalRole Role;
            public readonly Texture Texture;
            public readonly RenderTextureSubElement Aspect;
            internal Binding(int observedEvent, int slot, int producerEvent, int producerSlot, ExternalRole role, Texture texture, RenderTextureSubElement aspect)
            { ObservedEvent = observedEvent; Slot = slot; ProducerEvent = producerEvent; ProducerSlot = producerSlot; Role = role; Texture = texture; Aspect = aspect; }
        }

        sealed class Prepared
        {
            public int kernel, x, y, z, width, height, bytes0, bytes1;
            public ComputeBuffer cb0, cb1;
        }

        readonly struct Edge
        {
            public readonly string Name;
            public readonly int ProducerEvent, ProducerSlot;
            public readonly ExternalRole Role;
            public Edge(string name, int producerEvent, int producerSlot = 0)
            { Name = name; ProducerEvent = producerEvent; ProducerSlot = producerSlot; Role = ExternalRole.None; }
            public Edge(string name, ExternalRole role)
            { Name = name; ProducerEvent = 0; ProducerSlot = 0; Role = role; }
        }

        static readonly string[] Kernels = {
            "CircleDoFComputeCoC", "CircleDoFDownsample", "CircleDoFTileCoC", "CircleDoFBlurTileCoC",
            "CircleDoFOneComponentVerticalFilter", "CircleDoFOneComponentHorizontalFilter",
            "CircleDoFOneComponentDialteAlphaVertical", "CircleDoFOneComponentDialteAlphaHorizontal",
            "CircleDoFOneComponentVerticalFilterFar", "CircleDoFOneComponentHorizontalFilterFar", "CircleDoFComposition"
        };
        static readonly int[] Constant0Bytes = { 48, 16, 96, 96, 80, 80, 80, 80, 80, 80, 16 };
        static readonly int[] Constant1Bytes = { 48, 80, 0, 0, 0, 0, 0, 0, 0, 0, 160 };
        static readonly Edge[][] InputsByStage = {
            new[] { new Edge("_SceneDepthTexture", ExternalRole.Depth), new Edge("_DepthOfFieldWaterDepthTexture", ExternalRole.WaterDepth) },
            new[] { new Edge("_SceneColorTexture", ExternalRole.Scene), new Edge("_DepthOfFieldDownMotionVectorTexture", ExternalRole.Motion), new Edge("_DepthOfFieldDownPreviousSceneColorTexture", ExternalRole.PreviousDownScene), new Edge("_DepthOfFieldCoCTexture", 107), new Edge("_DepthOfFieldPreviousDownCoCTexture", ExternalRole.PreviousDownCoC) },
            new[] { new Edge("_DepthOfFieldDownCoCTexture", 108) },
            new[] { new Edge("_DepthOfFieldTileCoCTexture", 109) },
            new[] { new Edge("_DepthOfFieldDownCoCTexture", 108), new Edge("_DepthOfFieldBlurTileCoCTexture", 110), new Edge("_DepthOfFieldDownNearColorTexture", 108, 1) },
            new[] { new Edge("_DepthOfFieldBlurTileCoCTexture", 110), new Edge("_DepthOfFieldOneComponentVerticalTexture0", 111), new Edge("_DepthOfFieldOneComponentVerticalTexture1", 111, 1), new Edge("_DepthOfFieldOneComponentAlphaTexture", 111, 2) },
            new[] { new Edge("_DepthOfFieldNearTexture", 112) },
            new[] { new Edge("_DepthOfFieldOneComponentAlphaTexture", 113) },
            new[] { new Edge("_DepthOfFieldDownCoCTexture", 108), new Edge("_DepthOfFieldDownFarColorTexture", 108, 1) },
            new[] { new Edge("_DepthOfFieldDownCoCTexture", 108), new Edge("_DepthOfFieldOneComponentVerticalTexture0", 115), new Edge("_DepthOfFieldOneComponentVerticalTexture1", 115, 1) },
            new[] { new Edge("_SceneColorTexture", ExternalRole.Scene), new Edge("_DepthOfFieldCoCTexture", 107), new Edge("_DepthOfFieldNearTexture", 114), new Edge("_DepthOfFieldFarTexture", 116) }
        };
        static readonly string[][] OutputNames = {
            new[] { "_DepthOfFieldCoCRWTexture" },
            new[] { "_DepthOfFieldDownCoCRWTexture", "_DepthOfFieldDownSceneColorRWTexture" },
            new[] { "_DepthOfFieldTileCoCRWTexture" }, new[] { "_DepthOfFieldBlurTileCoCRWTexture" },
            new[] { "_DepthOfFieldOneComponentVerticalRWTexture0", "_DepthOfFieldOneComponentVerticalRWTexture1", "_DepthOfFieldOneComponentAlphaRWTexture" },
            new[] { "_DepthOfFieldOneComponentHorizontalRWTexture" }, new[] { "_DepthOfFieldOneComponentAlphaRWTexture" },
            new[] { "_DepthOfFieldOneComponentHorizontalRWTexture" },
            new[] { "_DepthOfFieldOneComponentVerticalRWTexture0", "_DepthOfFieldOneComponentVerticalRWTexture1" },
            new[] { "_DepthOfFieldFarHorizontalRWTexture" }, new[] { "_DepthOfFieldOutTexture" }
        };
        static readonly int Cb0 = Shader.PropertyToID("CB0UBO"), Cb1 = Shader.PropertyToID("CB1UBO");
        const GraphicsFormat Scalar = GraphicsFormat.R16_SFloat, Packed = GraphicsFormat.B10G11R11_UFloatPack32,
            Half = GraphicsFormat.R16G16B16A16_SFloat, Full = GraphicsFormat.R32G32B32A32_SFloat;
        readonly ComputeShader[] programs = new ComputeShader[5];
        readonly Prepared[] prepared = new Prepared[11];
        readonly RenderTexture[][] outputs = new RenderTexture[11][];
        readonly List<RenderTexture> owned = new List<RenderTexture>(14);
        readonly Binding[] bindings = new Binding[27];
        readonly IReadOnlyList<Binding> bindingView;
        readonly int fullWidth, fullHeight, halfWidth, halfHeight;
        readonly SamplerPolicy policy;
        readonly InputViewMode inputViewMode;
        bool disposed;

        public IReadOnlyList<Binding> LastBindings => bindingView;
        public int LastBindingCount { get; private set; }
        public int LastDispatchCount { get; private set; }
        public int RecordCount { get; private set; }
        public int OwnedTextureCount => disposed ? 0 : owned.Count;
        public bool IsDisposed => disposed;
        public InputViewMode InputMode => inputViewMode;
        public RenderTexture Output => disposed ? null : outputs[10][0];

        /// <summary>
        /// Stage dimensions/dispatches are explicit and must exactly cover native8x8
        /// writes. There is no ceil/padding policy, inferred focus data or resize math.
        /// All five compute assets are cloned; source assets and caller inputs are owned
        /// by the caller. Raw CBs are copied into constant buffers without float packing.
        /// </summary>
        public EndfieldNativeDepthOfFieldGraph(ComputeShader[] computes, Stage[] stages, SamplerPolicy samplerPolicy,
            InputViewMode inputMode = InputViewMode.NormalizedRgba32)
        {
            if (computes == null || computes.Length != 5) throw new ArgumentException("Supply all five frozen native DoF compute assets.", nameof(computes));
            for (int i = 0; i < computes.Length; i++) if (computes[i] == null) throw new ArgumentException("Missing native DoF module " + i, nameof(computes));
            if (stages == null || stages.Length != 11) throw new ArgumentException("Supply exactly native107-117 stages.", nameof(stages));
            if (samplerPolicy != SamplerPolicy.PointClamp && samplerPolicy != SamplerPolicy.LinearClamp) throw new ArgumentOutOfRangeException(nameof(samplerPolicy));
            if (inputMode != InputViewMode.NormalizedRgba32 && inputMode != InputViewMode.NativeDepthMotion) throw new ArgumentOutOfRangeException(nameof(inputMode));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || !SystemInfo.supportsComputeShaders)
                throw new NotSupportedException("The native DoF graph is validated on D3D11 compute only.");
            ValidateStages(stages);
            fullWidth = stages[0].width; fullHeight = stages[0].height; halfWidth = stages[1].width; halfHeight = stages[1].height;
            policy = samplerPolicy; inputViewMode = inputMode; bindingView = Array.AsReadOnly(bindings);
            try
            {
                for (int n = 0; n < programs.Length; n++) { programs[n] = Object.Instantiate(computes[n]); programs[n].hideFlags = HideFlags.HideAndDontSave; }
                for (int n = 0; n < prepared.Length; n++)
                {
                    Stage s = stages[n]; ComputeShader program = programs[Module(n)]; int kernel = program.FindKernel(Kernels[n]);
                    program.GetKernelThreadGroupSizes(kernel, out uint x, out uint y, out uint z);
                    if (x != 8 || y != 8 || z != 1) throw new InvalidOperationException("Original native8x8x1 group changed.");
                    var p = new Prepared { kernel = kernel, x = s.dispatchX, y = s.dispatchY, z = s.dispatchZ, width = s.width, height = s.height, bytes0 = Constant0Bytes[n], bytes1 = Constant1Bytes[n] };
                    prepared[n] = p; p.cb0 = Buffer(s.constant0, p.bytes0); if (p.bytes1 != 0) p.cb1 = Buffer(s.constant1, p.bytes1);
                    outputs[n] = new RenderTexture[OutputNames[n].Length];
                    for (int slot = 0; slot < outputs[n].Length; slot++)
                    {
                        if (n == 7) { outputs[n][slot] = outputs[5][0]; continue; }
                        GraphicsFormat format = OutputFormat(n, slot);
                        bool linear = n >= 4 || n == 1 && slot == 1;
                        var target = Target(s.width, s.height, format, linear ? FilterMode.Trilinear : PolicyFilter);
                        target.name = "Endfield native DoF " + (n + 107) + " u" + slot; owned.Add(target); outputs[n][slot] = target;
                    }
                }
                if (owned.Count != 14 || !ReferenceEquals(outputs[5][0], outputs[7][0])) throw new InvalidOperationException("Native112/114 UAV ownership changed.");
            }
            catch { Dispose(); throw; }
        }

        static void ValidateStages(Stage[] stages)
        {
            for (int n = 0; n < stages.Length; n++)
            {
                Stage s = stages[n] ?? throw new ArgumentException("Missing explicit stage " + n);
                if (s.observedEvent != n + 107 || s.width < 1 || s.height < 1 || s.width > SystemInfo.maxTextureSize || s.height > SystemInfo.maxTextureSize
                    || s.dispatchX < 1 || s.dispatchY < 1 || s.dispatchZ != 1 || (long)s.dispatchX * 8 != s.width || (long)s.dispatchY * 8 != s.height)
                    throw new ArgumentException("Invalid exact native stage extent/dispatch " + n);
                if (s.constant0 == null || s.constant0.Length != Constant0Bytes[n] || Constant1Bytes[n] != 0 && (s.constant1 == null || s.constant1.Length != Constant1Bytes[n])
                    || Constant1Bytes[n] == 0 && s.constant1 != null && s.constant1.Length != 0)
                    throw new ArgumentException("Supply the exact native CB prefixes for stage " + n);
            }
            int width = stages[0].width, height = stages[0].height;
            if (width % 64 != 0 || height % 64 != 0) throw new ArgumentException("The explicit native half/tile8x8 route requires full dimensions divisible by64.");
            for (int n = 0; n < stages.Length; n++)
            {
                int divisor = n == 0 || n == 10 ? 1 : n == 2 || n == 3 ? 8 : 2;
                if (stages[n].width != width / divisor || stages[n].height != height / divisor) throw new ArgumentException("Observed full/half/tile extent relationship changed at " + n);
            }
        }

        static ComputeBuffer Buffer(byte[] raw, int bytes)
        {
            if (raw == null || raw.Length != bytes || bytes % 16 != 0) throw new ArgumentException("Exact native CB prefix is required.");
            var words = new uint[raw.Length / 4]; System.Buffer.BlockCopy(raw, 0, words, 0, raw.Length);
            var buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant);
            try { buffer.SetData(words); return buffer; } catch { buffer.Dispose(); throw; }
        }

        public RenderTexture GetOutput(int observedEvent, int slot = 0)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeDepthOfFieldGraph));
            int n = observedEvent - 107;
            if (n < 0 || n >= outputs.Length || slot < 0 || slot >= outputs[n].Length) throw new ArgumentOutOfRangeException(nameof(observedEvent));
            // Native112 is mutated in place at114. Observe its earlier contents while
            // recording after112, rather than reading this same object at chain end.
            return outputs[n][slot];
        }

        /// <summary>
        /// Read-only preflight of the existing graph and six explicit inputs.
        /// This performs the same checks as Record without changing counters,
        /// bindings, resources or command buffers. Repeat before graph publication.
        /// </summary>
        public void Validate(Inputs inputs)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeDepthOfFieldGraph));
            ValidateInputs(inputs); ValidateOutputs();
        }

        /// <summary>Queue explicit current-camera constants in the same command
        /// stream as Record. This does not mutate a buffer ahead of earlier GPU
        /// submissions. Dimensions and all existing stage contracts stay fixed.</summary>
        public void RecordFrameConstants(CommandBuffer commands, Stage[] stages)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeDepthOfFieldGraph));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            if (stages == null || stages.Length != prepared.Length) throw new ArgumentException("All eleven current-camera constant windows are required.");
            ValidateStages(stages);
            for (int n = 0; n < prepared.Length; n++)
                if (stages[n].width != prepared[n].width || stages[n].height != prepared[n].height)
                    throw new ArgumentException("Recreate the native graph when its dimensions change.");
            for (int n = 0; n < prepared.Length; n++)
            {
                var words0 = new uint[stages[n].constant0.Length / 4];
                System.Buffer.BlockCopy(stages[n].constant0, 0, words0, 0, stages[n].constant0.Length);
                commands.SetBufferData(prepared[n].cb0, words0);
                if (prepared[n].cb1 != null)
                {
                    var words1 = new uint[stages[n].constant1.Length / 4];
                    System.Buffer.BlockCopy(stages[n].constant1, 0, words1, 0, stages[n].constant1.Length);
                    commands.SetBufferData(prepared[n].cb1, words1);
                }
            }
        }

        /// <summary>
        /// Record after all six inputs exist for this camera. Retain this graph, inputs
        /// and any diagnostic observer resources until GPU execution completes.
        /// The optional observer records after each dispatch; the graph itself performs
        /// no texture upload, copies, readbacks, files, hashes or temporal-history creation.
        /// Discard the command buffer if an observer throws after recording has started.
        /// </summary>
        public void Record(CommandBuffer commands, Inputs inputs, Action<CommandBuffer, int> afterStage = null)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeDepthOfFieldGraph));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            Validate(inputs);
            LastBindingCount = 0; LastDispatchCount = 0; Array.Clear(bindings, 0, bindings.Length);
            for (int n = 0; n < prepared.Length; n++)
            {
                Prepared p = prepared[n]; ComputeShader program = programs[Module(n)];
                commands.SetComputeConstantBufferParam(program, Cb0, p.cb0, 0, p.bytes0);
                if (p.cb1 != null) commands.SetComputeConstantBufferParam(program, Cb1, p.cb1, 0, p.bytes1);
                Edge[] edges = InputsByStage[n];
                for (int slot = 0; slot < edges.Length; slot++)
                {
                    Edge e = edges[slot]; Texture source = e.Role == ExternalRole.None ? outputs[e.ProducerEvent - 107][e.ProducerSlot] : External(inputs, e.Role);
                    for (int o = 0; o < outputs[n].Length; o++) if (ReferenceEquals(source, outputs[n][o])) throw new InvalidOperationException("Unexpected simultaneous SRV/UAV alias.");
                    bool nativeDepth = inputViewMode == InputViewMode.NativeDepthMotion && (e.Role == ExternalRole.Depth || e.Role == ExternalRole.WaterDepth);
                    var aspect = nativeDepth ? RenderTextureSubElement.Depth : RenderTextureSubElement.Default;
                    bindings[LastBindingCount++] = new Binding(n + 107, slot, e.ProducerEvent, e.ProducerSlot, e.Role, source, aspect);
                    if (nativeDepth) commands.SetComputeTextureParam(program, p.kernel, Shader.PropertyToID(e.Name), source, 0, RenderTextureSubElement.Depth);
                    else commands.SetComputeTextureParam(program, p.kernel, Shader.PropertyToID(e.Name), source);
                }
                for (int slot = 0; slot < outputs[n].Length; slot++)
                {
                    RenderTexture target = outputs[n][slot];
                    if (n != 7) { commands.SetRenderTarget(target); commands.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN)); }
                    commands.SetComputeTextureParam(program, p.kernel, Shader.PropertyToID(OutputNames[n][slot]), target);
                }
                commands.DispatchCompute(program, p.kernel, p.x, p.y, p.z); LastDispatchCount++; afterStage?.Invoke(commands, n + 107);
            }
            RecordCount++;
        }

        void ValidateInputs(Inputs inputs)
        {
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            if (inputViewMode == InputViewMode.NativeDepthMotion)
            {
                ValidateNativeDepth(inputs.depth, nameof(inputs.depth));
                ValidateNativeDepth(inputs.waterDepth, nameof(inputs.waterDepth));
                // This mode covers the observed061736 same-resource depth/water view.
                // An independent water producer requires a separately validated mode.
                if (!ReferenceEquals(inputs.depth, inputs.waterDepth)) throw new ArgumentException("NativeDepthMotion requires the observed shared depth/water resource.");
            }
            else
            {
                ValidateExternal(inputs.depth, Full, fullWidth, fullHeight, PolicyFilter, nameof(inputs.depth));
                ValidateExternal(inputs.waterDepth, Full, fullWidth, fullHeight, PolicyFilter, nameof(inputs.waterDepth));
            }
            ValidateExternal(inputs.scene, Packed, fullWidth, fullHeight, FilterMode.Trilinear, nameof(inputs.scene));
            ValidateExternal(inputs.motion, inputViewMode == InputViewMode.NativeDepthMotion ? GraphicsFormat.A2B10G10R10_UNormPack32 : Full, fullWidth, fullHeight, PolicyFilter, nameof(inputs.motion));
            if (inputViewMode == InputViewMode.NativeDepthMotion && (!(inputs.motion is RenderTexture motion) || motion.depthStencilFormat != GraphicsFormat.None
                || motion.volumeDepth != 1 || motion.bindTextureMS || motion.memorylessMode != RenderTextureMemoryless.None || motion.useDynamicScale))
                throw new ArgumentException("NativeDepthMotion requires the validated single-slice color-only packed R10 RenderTexture.");
            ValidateExternal(inputs.previousDownScene, Packed, halfWidth, halfHeight, PolicyFilter, nameof(inputs.previousDownScene));
            ValidateExternal(inputs.previousDownCoC, Scalar, halfWidth, halfHeight, PolicyFilter, nameof(inputs.previousDownCoC));
        }

        void ValidateNativeDepth(Texture texture, string name)
        {
            if (!(texture is RenderTexture depth) || !depth.IsCreated() || depth.width != fullWidth || depth.height != fullHeight
                || depth.dimension != TextureDimension.Tex2D || depth.volumeDepth != 1 || depth.mipmapCount != 1 || depth.graphicsFormat != GraphicsFormat.None
                || depth.depthStencilFormat != GraphicsFormat.D32_SFloat_S8_UInt || depth.antiAliasing != 1 || depth.sRGB || depth.enableRandomWrite || depth.bindTextureMS
                || depth.memorylessMode != RenderTextureMemoryless.None || depth.useDynamicScale || depth.descriptor.shadowSamplingMode != ShadowSamplingMode.None
                || depth.filterMode != PolicyFilter || depth.wrapModeU != TextureWrapMode.Clamp || depth.wrapModeV != TextureWrapMode.Clamp || depth.wrapModeW != TextureWrapMode.Clamp
                || depth.anisoLevel != 0 || depth.mipMapBias != 0)
                throw new ArgumentException("Missing or incompatible explicit D32S8 depth-aspect input: " + name);
            foreach (var target in owned) if (ReferenceEquals(texture, target)) throw new ArgumentException("External depth cannot alias this graph's current outputs: " + name);
        }

        void ValidateExternal(Texture texture, GraphicsFormat format, int width, int height, FilterMode filter, string name)
        {
            if (texture == null || texture.width != width || texture.height != height || texture.dimension != TextureDimension.Tex2D || texture.mipmapCount != 1 || texture.graphicsFormat != format
                || texture.filterMode != filter || texture.wrapModeU != TextureWrapMode.Clamp || texture.wrapModeV != TextureWrapMode.Clamp || texture.wrapModeW != TextureWrapMode.Clamp || texture.anisoLevel != 0 || texture.mipMapBias != 0
                || texture is RenderTexture renderTexture && (!renderTexture.IsCreated() || renderTexture.antiAliasing != 1 || renderTexture.sRGB))
                throw new ArgumentException("Missing or incompatible explicit current-camera/history input: " + name);
            foreach (var target in owned) if (ReferenceEquals(texture, target)) throw new ArgumentException("External inputs cannot alias this graph's current outputs: " + name);
        }

        void ValidateOutputs()
        {
            for (int n = 0; n < outputs.Length; n++) for (int slot = 0; slot < outputs[n].Length; slot++)
            {
                RenderTexture texture = outputs[n][slot]; bool linear = n >= 4 || n == 1 && slot == 1;
                if (texture == null || !texture.IsCreated() || texture.width != prepared[n].width || texture.height != prepared[n].height || texture.graphicsFormat != OutputFormat(n, slot) || !texture.enableRandomWrite || texture.sRGB || texture.antiAliasing != 1 || texture.mipmapCount != 1
                    || texture.filterMode != (linear ? FilterMode.Trilinear : PolicyFilter) || texture.wrapMode != TextureWrapMode.Clamp || texture.anisoLevel != 0 || texture.mipMapBias != 0)
                    throw new InvalidOperationException("Native graph output or declared sampler changed.");
            }
        }

        static Texture External(Inputs inputs, ExternalRole role)
        {
            switch (role)
            {
                case ExternalRole.Depth: return inputs.depth;
                case ExternalRole.WaterDepth: return inputs.waterDepth;
                case ExternalRole.Scene: return inputs.scene;
                case ExternalRole.Motion: return inputs.motion;
                case ExternalRole.PreviousDownScene: return inputs.previousDownScene;
                case ExternalRole.PreviousDownCoC: return inputs.previousDownCoC;
                default: throw new ArgumentOutOfRangeException(nameof(role));
            }
        }
        FilterMode PolicyFilter => policy == SamplerPolicy.PointClamp ? FilterMode.Point : FilterMode.Trilinear;
        static int Module(int stage) => stage <= 3 ? 0 : stage == 4 ? 1 : stage <= 6 ? 2 : stage == 7 ? 3 : 4;
        static GraphicsFormat OutputFormat(int stage, int slot) => stage <= 3 ? stage == 1 && slot == 1 ? Packed : Scalar
            : stage == 4 ? slot == 2 ? Scalar : Half : stage == 6 ? Scalar : stage >= 9 ? Packed : Half;
        static RenderTexture Target(int width, int height, GraphicsFormat format, FilterMode filter)
        {
            // Exact D3D11 native-chain checkpoints exercise packed-R11 sampling even
            // where Unity's Sample query is false. Retain LoadStore and exact Create.
            bool validatedD3D11Packed = format == Packed && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11;
            if (!SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.LoadStore)
                || (!SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample) && !validatedD3D11Packed))
                throw new NotSupportedException("Exact native DoF storage/sample format is unavailable.");
            var descriptor = new RenderTextureDescriptor(width, height) { graphicsFormat = format, depthBufferBits = 0, msaaSamples = 1, volumeDepth = 1,
                dimension = TextureDimension.Tex2D, enableRandomWrite = true, useMipMap = false, autoGenerateMips = false, mipCount = 1, sRGB = false };
            var texture = new RenderTexture(descriptor) { hideFlags = HideFlags.HideAndDontSave, filterMode = filter, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0, mipMapBias = 0 };
            try { if (!texture.Create() || texture.graphicsFormat != format || texture.sRGB) throw new NotSupportedException("Native DoF target creation changed format."); return texture; }
            catch { texture.Release(); Destroy(texture); throw; }
        }
        public void Dispose()
        {
            if (disposed) return;
            foreach (var p in prepared) { p?.cb0?.Dispose(); p?.cb1?.Dispose(); }
            foreach (var texture in owned) if (texture != null) { texture.Release(); Destroy(texture); }
            owned.Clear(); foreach (var program in programs) if (program != null) Destroy(program);
            Array.Clear(bindings, 0, bindings.Length); LastBindingCount = 0; LastDispatchCount = 0; disposed = true;
        }
        static void Destroy(Object value) { if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value); }
    }
}
