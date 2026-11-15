using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>
    /// Fixed 2560x1600 captured Bloom contract on a freshly rendered preview camera.
    /// Original sampler state, DoF/history and the active LUT winner remain unproven.
    /// Construct and Render outside SRP callbacks; ownership is local to this session.
    /// </summary>
    public sealed class EndfieldNativeBloomDisplaySession : IDisposable
    {
        public const int Width = 2560, Height = 1600;
        public const string SpecSha256 = "E647E71BF8F3E89874285F0A273FDD29FE935033B5BDDA7FDF962B6FB0F35EB1";
        const string Package = "Packages/com.hoshader.zmd-urp";
#pragma warning disable 0649
        [Serializable] sealed class FileId { public string path, sha256; }
        [Serializable] sealed class Stage
        {
            public string label, kernel;
            public int width, height, dispatchX, dispatchY, dispatchZ, input0, input1;
            public FileId constant0, constant1;
        }
        [Serializable] sealed class Consumer { public FileId constant0, constant1, vertexConstant0; }
        [Serializable] sealed class Spec
        {
            public string schema; public int sourceWidth, sourceHeight;
            public bool originalGameFrame, originalLiveSamplerStateKnown, environmentWinnerObserved;
            public Stage[] stages; public Consumer consumer;
        }
#pragma warning restore 0649
        public RenderTexture NativeInput { get; private set; }
        public RenderTexture EncodedOutput { get; private set; }
        public RenderTexture PresentationOutput { get; private set; }
        public RenderTexture BloomOutput => graph?.Output;
        public IReadOnlyList<RenderTexture> BloomStages => graph?.Outputs;
        public bool SourceStateRestored { get; private set; }
        public int RenderCount { get; private set; }
        public int CandidateIndex { get; private set; } = -1;
        public string CandidateLabel { get; private set; }
        public string InputEvidence { get; }
        public bool InputTransportCalibrationPassed { get; private set; }
        public int InputTransportCalibrationTexels { get; private set; }
        public string LastDiagnostic { get; private set; } = "No native352 frame rendered.";

        readonly EndfieldNativeDisplaySession cameraSession = new EndfieldNativeDisplaySession();
        readonly EndfieldNativeDisplayProfile profile;
        EndfieldNativeBloomGraph graph;
        Material nativeMaterial, copyMaterial;
        Shader copyShader;
        bool disposed;

        public EndfieldNativeBloomDisplaySession(EndfieldNativeDisplayProfile profile, string capturedSpec)
        {
            if (profile == null || !profile.Validate(out string _)) throw new ArgumentException("A valid local original-LUT profile is required.", nameof(profile));
            this.profile = profile;
            try
            {
                EndfieldNativeDisplayImport.VerifySaved(profile);
                capturedSpec = Path.GetFullPath(capturedSpec);
                Need(EndfieldNativeDisplayImport.Hash(capturedSpec) == SpecSha256, "The fixed captured Bloom specification changed.");
                var spec = JsonUtility.FromJson<Spec>(File.ReadAllText(capturedSpec));
                Need(spec != null && spec.schema == "endfield-native-bloom-chain-spec-v1" && spec.sourceWidth == Width && spec.sourceHeight == Height
                    && spec.stages?.Length == 17 && spec.consumer != null && !spec.originalGameFrame && !spec.originalLiveSamplerStateKnown
                    && !spec.environmentWinnerObserved, "Unexpected fixed captured specification.");
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(Package + "/Runtime/Shaders/EndfieldNativeBloom.compute");
                var post = AssetDatabase.LoadAssetAtPath<Shader>(Package + "/Runtime/Shaders/EndfieldNativePost.shader");
                Need(compute != null && post != null && post.isSupported, "Actual package Bloom and native352 shaders are required.");
                graph = new EndfieldNativeBloomGraph(compute, Width, Height, spec.stages.Select((s, index) => new EndfieldNativeBloomGraph.Stage {
                    label = s.label, kernel = s.kernel, width = s.width, height = s.height,
                    dispatchX = s.dispatchX, dispatchY = s.dispatchY, dispatchZ = s.dispatchZ, input0 = s.input0, input1 = s.input1,
                    constant0 = Read(s.constant0), constant1 = index == 0 ? Read(s.constant1) : null }).ToArray());
                // The immutable, hash-verified specification explicitly contains null b1 on stages 1..16.
                // JsonUtility materializes those null objects on some editor versions; no CB is invented.
                nativeMaterial = new Material(post) { name = "Endfield captured native352 display", hideFlags = HideFlags.HideAndDontSave };
                Need(nativeMaterial.FindPass("EncodedOutput352BloomVignette") == 1, "Original352 pass identity changed.");
                ShaderUtil.CompilePass(nativeMaterial, 1, true); CheckShader(post);
                var b0 = Floats(Read(spec.consumer.constant0)); var b1 = Floats(Read(spec.consumer.constant1));
                var vertex = Floats(Read(spec.consumer.vertexConstant0));
                nativeMaterial.SetVector("_NativePostScreenSize", Vec(b0, 0)); nativeMaterial.SetVector("_NativePostExposure", Vec(b0, 27));
                string[] names = { "Vignette1", "Vignette2", "VignetteColor", "LutParams", "BloomParams", "BloomThreshold", "BloomTint", "Split0", "Split1", "Split2" };
                int[] rows = { 1, 2, 4, 7, 9, 10, 11, 26, 27, 28 };
                for (int i = 0; i < names.Length; i++) nativeMaterial.SetVector("_NativePost" + names[i], Vec(b1, rows[i]));
                Need(vertex.Length >= 3, "Missing captured vertex constants.");
                nativeMaterial.SetVector("_NativePostVertexFlip", new Vector4(vertex[1], vertex[2], 0, 0));
                copyShader = ShaderUtil.CreateShaderAsset(CopySource, false); copyShader.hideFlags = HideFlags.HideAndDontSave;
                copyMaterial = new Material(copyShader) { name = "Endfield native half-input transport", hideFlags = HideFlags.HideAndDontSave };
                ShaderUtil.CompilePass(copyMaterial, 0, true); ShaderUtil.CompilePass(copyMaterial, 1, true); CheckShader(copyShader);
                CalibrateHalfTransport();
                NativeInput = Target("Endfield current camera FP16 native input", GraphicsFormat.R16G16B16A16_SFloat);
                EncodedOutput = Target("Endfield native352 encoded oracle", GraphicsFormat.R32G32B32A32_SFloat);
                PresentationOutput = Target("Endfield native352 presentation storage", GraphicsFormat.R8G8B8A8_SRGB);
                nativeMaterial.SetTexture("_InputTexture", NativeInput); nativeMaterial.SetTexture("_BloomTexture", graph.Output);
                InputEvidence = capturedSpec + " SHA256 " + SpecSha256 + "; current camera input; controlled LinearClamp; no original game pixel or LUT-winner claim.";
            }
            catch { Dispose(); throw; }
        }

        public void Render(Camera source, int candidate)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeBloomDisplaySession));
            if (candidate < 0 || candidate >= profile.candidates.Length) throw new ArgumentOutOfRangeException(nameof(candidate));
            var originalActive = RenderTexture.active;
            SourceStateRestored = false;
            bool completed = false;
            try
            {
            // This retained session also verifies/restores the source camera and original LUT assets.
            // Its native304 output is an unused control; the new result below consumes fresh FP16 HDR.
            cameraSession.Render(source, profile, candidate, Width, Height);
            Need(cameraSession.SourceStateRestored, "Source camera state was not restored.");
            copyMaterial.SetTexture("_Source", cameraSession.NativeInput);
            nativeMaterial.SetTexture("_LogLut2D", profile.candidates[candidate].lut);
            copyMaterial.SetTexture("_Encoded", EncodedOutput);
            using (var command = new CommandBuffer { name = "Endfield native17-stage Bloom and352 preview" })
            {
                // Integer Load keeps the already normalized rows/coordinates unchanged.
                // The FP16 render-target write is explicit; no FP32 source is substituted for native storage.
                Draw(command, NativeInput, copyMaterial, 0);
                graph.Record(command, NativeInput);
                Draw(command, EncodedOutput, nativeMaterial, 1);
                Draw(command, PresentationOutput, copyMaterial, 1);
                Graphics.ExecuteCommandBuffer(command);
            }
            completed = true;
            }
            finally
            {
                RenderTexture.active = originalActive;
                SourceStateRestored = cameraSession.SourceStateRestored && RenderTexture.active == originalActive;
            }
            Need(completed && SourceStateRestored, "Full Bloom display source state was not restored.");
            CandidateIndex = candidate; CandidateLabel = profile.candidates[candidate].label; RenderCount++;
            LastDiagnostic = "Current camera / native FP16 HDR / explicit17-stage R11 Bloom / native352 / " + CandidateLabel
                + "; controlled sampler; source state restored; DoF and original game-frame parity not accepted.";
        }

        public void DrawEncoded(Rect position)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeBloomDisplaySession));
            cameraSession.DrawEncodedTexture(position, EncodedOutput);
        }
        static void Draw(CommandBuffer command, RenderTexture target, Material material, int pass)
        {
            command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, target.width, target.height));
            command.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 3);
        }
        void CalibrateHalfTransport()
        {
            Texture2D source = null; RenderTexture target = null;
            var originalActive = RenderTexture.active;
            try
            {
                Need(SystemInfo.supportsAsyncGPUReadback, "The native preview transport requires independently verified GPU readback.");
                const int width = 17, height = 13;
                source = new Texture2D(width, height, GraphicsFormat.R32G32B32A32_SFloat, TextureCreationFlags.None);
                var values = new float[width * height * 4];
                for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) {
                    int at = (y * width + x) * 4;
                    values[at] = (x + 1) * .03125f; values[at + 1] = (y + 1) * .0625f;
                    values[at + 2] = ((x + 3 * y) % 7) * .125f; values[at + 3] = 1;
                }
                var raw = new byte[values.Length * 4]; Buffer.BlockCopy(values, 0, raw, 0, raw.Length);
                source.LoadRawTextureData(raw); source.Apply(false, false);
                target = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat,
                    depthBufferBits = 0, msaaSamples = 1, useMipMap = false, autoGenerateMips = false });
                Need(target.Create() && target.graphicsFormat == GraphicsFormat.R16G16B16A16_SFloat && !target.sRGB, "Exact half transport calibration target unavailable.");
                copyMaterial.SetTexture("_Source", source);
                using (var command = new CommandBuffer { name = "Independent native half transport marker" }) {
                    Draw(command, target, copyMaterial, 0); Graphics.ExecuteCommandBuffer(command);
                }
                var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion();
                Need(request.done && !request.hasError && request.width == width && request.height == height, "Half transport marker readback failed.");
                var actual = request.GetData<ushort>(); Need(actual.Length == values.Length, "Half transport marker extent changed.");
                for (int i = 0; i < actual.Length; i++) Need(DecodeHalf(actual[i]) == values[i], "Half input transport changed a known marker or fixed y0 row order.");
                InputTransportCalibrationPassed = true; InputTransportCalibrationTexels = width * height;
            }
            finally { if (source != null) Object.DestroyImmediate(source); Release(target); RenderTexture.active = originalActive; }
        }
        static float DecodeHalf(ushort bits)
        {
            uint sign = (uint)(bits & 32768) << 16, exponent = (uint)(bits >> 10) & 31, mantissa = (uint)bits & 1023;
            if (exponent == 0) return bits == 0 ? 0 : (float)((bits < 32768 ? 1 : -1) * mantissa * Math.Pow(2, -24));
            Need(exponent != 31, "Nonfinite half transport marker.");
            return BitConverter.ToSingle(BitConverter.GetBytes(sign | ((exponent + 112) << 23) | (mantissa << 13)), 0);
        }
        static RenderTexture Target(string name, GraphicsFormat format)
        {
            var texture = new RenderTexture(new RenderTextureDescriptor(Width, Height) {
                graphicsFormat = format, depthBufferBits = 0, msaaSamples = 1, useMipMap = false, autoGenerateMips = false }) {
                name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 };
            try { Need(texture.Create() && texture.graphicsFormat == format, "Exact native display storage unavailable: " + format); return texture; }
            catch { texture.Release(); Object.DestroyImmediate(texture); throw; }
        }
        static byte[] Read(FileId id)
        {
            Need(id != null && !string.IsNullOrEmpty(id.path) && id.sha256?.Length == 64, "Missing original constant-buffer identity.");
            Need(EndfieldNativeDisplayImport.Hash(id.path) == id.sha256, "Original constant-buffer bytes changed.");
            return File.ReadAllBytes(id.path);
        }
        static float[] Floats(byte[] bytes) { Need(bytes.Length % 16 == 0, "Misaligned original constants."); var result = new float[bytes.Length / 4]; Buffer.BlockCopy(bytes, 0, result, 0, bytes.Length); return result; }
        static Vector4 Vec(float[] data, int row) { Need(data.Length >= (row + 1) * 4, "Original CB extent changed."); return new Vector4(data[row * 4], data[row * 4 + 1], data[row * 4 + 2], data[row * 4 + 3]); }
        static void Need(bool value, string reason) { if (!value) throw new InvalidDataException(reason); }
        static void CheckShader(Shader shader)
        {
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == ShaderCompilerMessageSeverity.Error).ToArray();
            Need(errors.Length == 0, string.Join("\n", errors.Select(m => m.message)));
        }
        static void Release(RenderTexture target) { if (target != null) { target.Release(); Object.DestroyImmediate(target); } }
        public void Dispose()
        {
            if (disposed) return;
            graph?.Dispose(); graph = null; cameraSession.Dispose();
            Release(NativeInput); Release(EncodedOutput); Release(PresentationOutput);
            NativeInput = EncodedOutput = PresentationOutput = null;
            if (nativeMaterial != null) Object.DestroyImmediate(nativeMaterial);
            if (copyMaterial != null) Object.DestroyImmediate(copyMaterial);
            if (copyShader != null) Object.DestroyImmediate(copyShader);
            nativeMaterial = copyMaterial = null; copyShader = null; disposed = true;
        }

        const string CopySource = @"Shader ""Hidden/EndfieldTests/NativeBloomDisplayTransport"" {
SubShader { Cull Off ZWrite Off ZTest Always Blend Off
HLSLINCLUDE
Texture2D<float4> _Source;
Texture2D<float4> _Encoded;
struct V { float4 positionCS:SV_POSITION; };
V fullscreen(uint id:SV_VertexID) { V o; float2 uv=float2((id<<1u)&2u,id&2u); o.positionCS=float4(uv*float2(2,-2)+float2(-1,1),0,1); return o; }
float4 toHalf(V i):SV_Target { return _Source.Load(int3(int2(i.positionCS.xy),0)); }
float4 toPresentation(V i):SV_Target {
    float3 e=saturate(_Encoded.Load(int3(int2(i.positionCS.xy),0)).rgb);
    return float4(lerp(e/12.92,pow((e+0.055)/1.055,2.4),step(0.04045,e)),1);
}
ENDHLSL
Pass { HLSLPROGRAM
#pragma target 4.5
#pragma vertex fullscreen
#pragma fragment toHalf
ENDHLSL }
Pass { HLSLPROGRAM
#pragma target 4.5
#pragma vertex fullscreen
#pragma fragment toPresentation
ENDHLSL }
} FallBack Off }";
    }
}
