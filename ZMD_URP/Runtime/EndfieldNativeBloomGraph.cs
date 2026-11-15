using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Explicit native Bloom dispatch graph. The caller supplies observed sizes, dispatches,
    /// raw constant-buffer prefixes and resource edges; this class invents no resize policy.
    /// Its LinearClamp sampler is a declared controlled state, not captured-sampler evidence.
    /// </summary>
    public sealed class EndfieldNativeBloomGraph : IDisposable
    {
        public const int SourceInput = -1, UnusedInput = -2;
        public sealed class Stage
        {
            public string label, kernel;
            public int width, height, dispatchX, dispatchY, dispatchZ, input0, input1 = UnusedInput;
            public byte[] constant0, constant1;
        }
        sealed class Prepared
        {
            public int kernel, input0, input1, x, y, z;
            public ComputeBuffer cb0, cb1;
            public int bytes0, bytes1;
            public bool upsample;
        }
        public IReadOnlyList<RenderTexture> Outputs => Array.AsReadOnly(outputs);
        public RenderTexture Output => disposed ? null : outputs[outputs.Length - 1];
        public bool IsDisposed => disposed;
        readonly int sourceWidth, sourceHeight;
        readonly RenderTexture[] outputs;
        readonly Prepared[] prepared;
        ComputeShader program;
        bool disposed;
        static readonly int Cb0 = Shader.PropertyToID("CB0UBO"), Cb1 = Shader.PropertyToID("CB1UBO");
        static readonly int Input = Shader.PropertyToID("_InputTexture"), Low = Shader.PropertyToID("_InputLowTexture"),
            High = Shader.PropertyToID("_InputHighTexture"), Result = Shader.PropertyToID("_OutputTexture");

        public EndfieldNativeBloomGraph(ComputeShader compute, int sourceWidth, int sourceHeight, Stage[] stages)
        {
            if (compute == null) throw new ArgumentNullException(nameof(compute));
            if (sourceWidth < 1 || sourceHeight < 1 || sourceWidth > SystemInfo.maxTextureSize || sourceHeight > SystemInfo.maxTextureSize)
                throw new ArgumentOutOfRangeException(nameof(sourceWidth));
            if (stages == null || stages.Length < 1 || stages.Length > 64) throw new ArgumentException("Supply a bounded explicit dispatch graph.", nameof(stages));
            if (!SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
                throw new NotSupportedException("The native Bloom route is validated for D3D11 compute only.");
            this.sourceWidth = sourceWidth; this.sourceHeight = sourceHeight;
            outputs = new RenderTexture[stages.Length]; prepared = new Prepared[stages.Length];
            try
            {
                program = Object.Instantiate(compute); program.hideFlags = HideFlags.HideAndDontSave;
                for (int i = 0; i < stages.Length; i++)
                {
                    Stage s = stages[i] ?? throw new ArgumentException("Missing stage " + i);
                    bool prefilter = s.kernel == "KPrefilterHighQuality", down = s.kernel == "KDownsample", up = s.kernel == "KUpsampleHighQuality";
                    if (!prefilter && !down && !up) throw new ArgumentException("Unsupported native kernel at stage " + i);
                    if (s.width < 1 || s.height < 1 || s.width > SystemInfo.maxTextureSize || s.height > SystemInfo.maxTextureSize
                        || s.dispatchX < 1 || s.dispatchY < 1 || s.dispatchZ != 1)
                        throw new ArgumentException("Invalid explicit stage extent/dispatch " + i);
                    if (s.input0 < SourceInput || s.input0 >= i || up && (s.input1 < 0 || s.input1 >= i)
                        || !up && s.input1 != UnusedInput)
                        throw new ArgumentException("Invalid producer edge or kernel arity at stage " + i);
                    if (prefilter && s.input0 != SourceInput || (down || up) && s.input0 == SourceInput)
                        throw new ArgumentException("Native prefilter requires HDR; other kernels require an earlier R11 producer.");
                    if (up && (outputs[s.input1].width != s.width || outputs[s.input1].height != s.height))
                        throw new ArgumentException("Upsample high-resolution Load input must match its output extent.");
                    int kernel = program.FindKernel(s.kernel);
                    program.GetKernelThreadGroupSizes(kernel, out uint tx, out uint ty, out uint tz);
                    if (tx != 8 || ty != 8 || tz != 1) throw new InvalidOperationException("Native kernel thread-group layout changed.");
                    var p = new Prepared { kernel = kernel, input0 = s.input0, input1 = s.input1,
                        x = s.dispatchX, y = s.dispatchY, z = s.dispatchZ, upsample = up };
                    prepared[i] = p;
                    p.cb0 = Buffer(s.constant0, prefilter ? 448 : up ? 48 : 16); p.bytes0 = s.constant0.Length;
                    if (prefilter) { p.cb1 = Buffer(s.constant1, 32); p.bytes1 = s.constant1.Length; }
                    else if (s.constant1 != null && s.constant1.Length != 0) throw new ArgumentException("Unexpected second CB on stage " + i);
                    var descriptor = new RenderTextureDescriptor(s.width, s.height) {
                        graphicsFormat = GraphicsFormat.B10G11R11_UFloatPack32, depthBufferBits = 0, msaaSamples = 1,
                        enableRandomWrite = true, useMipMap = false, autoGenerateMips = false };
                    var output = new RenderTexture(descriptor) { name = "Endfield native Bloom " + i + " " + s.label,
                        hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 };
                    outputs[i] = output;
                    if (!output.Create() || output.graphicsFormat != GraphicsFormat.B10G11R11_UFloatPack32 || output.sRGB)
                        throw new NotSupportedException("The exact linear R11 intermediate is unavailable at stage " + i);
                }
            }
            catch { Dispose(); throw; }
        }

        static ComputeBuffer Buffer(byte[] data, int minimum)
        {
            if (data == null || data.Length < minimum || data.Length > 65536 || data.Length % 16 != 0)
                throw new ArgumentException("Missing or misaligned native constant-buffer prefix.");
            // Preserve integer/float bit patterns. No Vector4 reconstruction or arithmetic.
            var words = new uint[data.Length / 4]; System.Buffer.BlockCopy(data, 0, words, 0, data.Length);
            var buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant);
            try { buffer.SetData(words); return buffer; } catch { buffer.Dispose(); throw; }
        }

        /// <summary>
        /// Record after producing the current camera's HDR. Execute before reading Output and
        /// retain this object until the commands and any asynchronous readbacks have completed.
        /// </summary>
        public void Record(CommandBuffer commands, Texture source)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeBloomGraph));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            if (source == null || source.width != sourceWidth || source.height != sourceHeight || source.dimension != TextureDimension.Tex2D)
                throw new ArgumentException("HDR source does not match the explicit graph dimensions.", nameof(source));
            if (source.filterMode != FilterMode.Bilinear || source.wrapModeU != TextureWrapMode.Clamp
                || source.wrapModeV != TextureWrapMode.Clamp || source.anisoLevel != 0)
                throw new ArgumentException("HDR source must explicitly use this graph's controlled LinearClamp/no-anisotropy sampler.", nameof(source));
            for (int i = 0; i < prepared.Length; i++)
            {
                Prepared p = prepared[i]; RenderTexture output = outputs[i];
                if (output == null || !output.IsCreated() || output.graphicsFormat != GraphicsFormat.B10G11R11_UFloatPack32
                    || output.filterMode != FilterMode.Bilinear || output.wrapModeU != TextureWrapMode.Clamp || output.wrapModeV != TextureWrapMode.Clamp || output.anisoLevel != 0)
                    throw new InvalidOperationException("Native graph output/sampler changed at stage " + i);
                Texture low = p.input0 == SourceInput ? source : outputs[p.input0];
                if (low == output || p.upsample && outputs[p.input1] == output) throw new InvalidOperationException("SRV/UAV alias in native Bloom graph.");
                commands.SetComputeConstantBufferParam(program, Cb0, p.cb0, 0, p.bytes0);
                if (p.cb1 != null) commands.SetComputeConstantBufferParam(program, Cb1, p.cb1, 0, p.bytes1);
                commands.SetComputeTextureParam(program, p.kernel, p.upsample ? Low : Input, low);
                if (p.upsample) commands.SetComputeTextureParam(program, p.kernel, High, outputs[p.input1]);
                commands.SetComputeTextureParam(program, p.kernel, Result, output);
                commands.DispatchCompute(program, p.kernel, p.x, p.y, p.z);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            if (prepared != null) foreach (var p in prepared) { p?.cb0?.Dispose(); p?.cb1?.Dispose(); }
            if (outputs != null) foreach (var output in outputs) if (output != null) { output.Release(); Destroy(output); }
            if (program != null) Destroy(program); program = null; disposed = true;
        }
        static void Destroy(Object value)
        {
            if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value);
        }
    }
}
