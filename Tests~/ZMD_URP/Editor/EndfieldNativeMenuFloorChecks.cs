using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Complete original floor 54/87 PS controls; never modifies a saved scene.</summary>
    public static class EndfieldNativeMenuFloorChecks
    {
        const string ManifestSha = "BE6F62AB4C348A178385860CA8A1DE06A62196F217D269A882A69069F0CE4075";
        const string Ps54 = "20B7CAF186A6CFA565F2B6BFDD7505E25CA8960D0C4EA7370AD0BF1C2CAD9154";
        const string Ps87 = "088CECC8554D97202E56F504277A643A790F0089C315ADA560C6DFB3C118D4C0";
        const float AbsoluteTolerance = 2e-5f, RelativeTolerance = 2e-5f;
        const string Package = "Packages/com.hoshader.zmd-urp";
#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Core { public string key; public FileId core, originalSymbolHlsl; public bool reversibleArithmetic; }
        [Serializable] sealed class TargetEvidence { public int index, components, failingComponents, nonfiniteComponents; public FileId original, ported; public bool passed; }
        [Serializable] sealed class Row { public int @event, width, height, passIndex; public string name; public bool passed; public FileId originalInput, originalReport, portedInput; public TargetEvidence[] targets; }
        [Serializable] sealed class CalibrationTarget { public int index, components; public bool passed; public FileId actual, independentCPUExpected; }
        [Serializable] sealed class Calibration { public bool passed, strictBitwise; public int components; public CalibrationTarget[] targets; public FileId input, report; }
        [Serializable] sealed class Manifest
        {
            public string schema, controlledVertexSource; public bool passed, originalGameFrame, originalLiveSamplerKnown, sourceTextureLivePixelsKnown;
            public bool originalVolumetricTextureDescriptorKnown, originalVolumetricTexturePixelsKnown, capturedVolumetricBranchEnabled;
            public float absoluteTolerance, relativeTolerance; public int components, failingComponents;
            public FileId sourceFrame, productionShader, productionHelper, psRunner, psRunnerAssembly, preparation; public Core[] production;
            public Calibration transportCalibration; public Row[] rows;
        }
        [Serializable] sealed class InputConstant { public int slot; public string stage, rawPath; }
        [Serializable] sealed class InputTexture { public int slot, width, height, depth, rowPitch; public string path, format; }
        [Serializable] sealed class InputSampler { public int slot; public string state; }
        [Serializable] sealed class Input
        {
            public string pixelShader, pixelSha256, pixelHlsl, vertexHlsl, vertexShader, targetFormat, output;
            public int width, height, renderTargets; public InputConstant[] constants; public InputTexture[] textures; public InputSampler[] samplers;
        }
        [Serializable] sealed class UploadedConstant { public int Slot, bytes; public string Stage, sha256; }
        [Serializable] sealed class UploadedTexture { public int Slot, Width, Height, Depth, RowPitch, bytes; public string type, Path, format, sha256; }
        [Serializable] sealed class UploadedSampler { public int Slot; public string State; }
        [Serializable] sealed class UploadedTarget { public int index, width, height, nonfiniteComponents; public string path, sha256, format; }
        [Serializable] sealed class UploadedShader { public string path, sha256; public bool original; }
        [Serializable] sealed class Oracle
        {
            public string schema, input, inputSha256, error; public bool passed, originalPixelShaderUnchanged, varyingSignatureValidated, explicitSamplerLayout; public int drawCount;
            public UploadedConstant[] constants; public UploadedTexture[] resources; public UploadedSampler[] samplers; public UploadedTarget[] renderTargets; public UploadedShader pixelShader;
        }
#pragma warning restore CS0649
        [Serializable] sealed class Observation { public string name, raw, actualSha256, expectedSha256; public int @event, target, comparedComponents, failedComponents, nonfiniteComponents; public bool passed; public float maximumAbsoluteError; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-menu-floor-checks-v1", error, manifest, manifestSha256, output, device, api;
            public string boundary = "Complete original Floor54/87 PS only: explicit synthetic gradient SDF/base and synthetic 3D scattering; identity reconstruction, controlled fullscreen varyings, declared Clamp/Repeat, 5/2 MRT BlendOff/depth-off. No live sampler/texture pixels/atmosphere scene or game-frame parity.";
            public bool passed, evidenceVerified, transportCalibrationPassed, physicalRowsTopDown, missingVolumetricResourceRejected;
            public int formalDraws, transportDraws; public long comparedComponents, failedComponents, nonfiniteComponents;
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance, maximumAbsoluteError;
            public List<string> compilerMessages = new List<string>(); public List<Observation> rows = new List<Observation>();
        }

        public static void Run()
        {
            var report = new Report { device = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString() };
            bool owned = false, oldAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                var args = Environment.GetCommandLineArgs(); report.manifest = Arg(args, "-endfieldNativeMenuFloorManifest"); report.output = Arg(args, "-endfieldNativeMenuFloorOutput");
                Need(!Directory.Exists(report.output) && !File.Exists(report.output), "Fresh floor check output required."); Directory.CreateDirectory(report.output); owned = true;
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsAsyncGPUReadback && SystemInfo.supportedRenderTargetCount >= 5, "Real D3D11 / raw GPU readback / five MRT support required.");
                Need(QualitySettings.activeColorSpace == ColorSpace.Linear, "Use the isolated Linear Unity project.");
                report.manifestSha256 = Hash(report.manifest); Need(report.manifestSha256 == ManifestSha, "Frozen floor fixture identity changed.");
                var manifest = Read<Manifest>(report.manifest); Validate(manifest); report.evidenceVerified = true;
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(Package + "/Runtime/Shaders/EndfieldNativeMenuFloorConsumer.shader");
                Need(shader != null && shader.name == "Hidden/HoShader/Endfield/NativeMenuFloorConsumer" && shader.isSupported, "Original floor consumer shader unavailable.");
                ShaderUtil.allowAsyncCompilation = false; var material = new Material(shader);
                try { for (int i = 0; i < 4; i++) ShaderUtil.CompilePass(material, i, true); }
                finally { Object.DestroyImmediate(material); }
                foreach (var m in ShaderUtil.GetShaderMessages(shader)) { report.compilerMessages.Add(m.severity + ":" + m.file + ":" + m.line + ":" + m.message); Need(m.severity.ToString() != "Error", "Floor consumer compilation failed."); }
                Calibrate(manifest.transportCalibration, report); report.transportCalibrationPassed = report.physicalRowsTopDown = true;
                foreach (var row in manifest.rows) Execute(shader, row, report);
                Need(report.formalDraws == 14 && report.rows.Count == 49 && report.comparedComponents == 150528 && report.failedComponents == 0 && report.nonfiniteComponents == 0 && report.missingVolumetricResourceRejected, "Complete floor numerical controls failed."); report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                if (owned) File.WriteAllText(Path.Combine(report.output, "native-menu-floor-checks.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static void Validate(Manifest m)
        {
            Need(m != null && m.schema == "endfield-native-menu-floor-controlled-audit-v1" && m.passed && !m.originalGameFrame && !m.originalLiveSamplerKnown && !m.sourceTextureLivePixelsKnown && !m.originalVolumetricTextureDescriptorKnown && !m.originalVolumetricTexturePixelsKnown && !m.capturedVolumetricBranchEnabled
                && m.absoluteTolerance == AbsoluteTolerance && m.relativeTolerance == RelativeTolerance && m.components == 150528 && m.failingComponents == 0 && m.rows?.Length == 14 && m.rows.Count(r => r.@event == 54) == 7 && m.rows.Count(r => r.@event == 87) == 7 && m.production?.Length == 3, "Floor fixture scope/tolerance changed.");
            foreach (var f in new[] { m.sourceFrame, m.productionShader, m.productionHelper, m.psRunner, m.psRunnerAssembly, m.preparation }) Verify(f);
            foreach (var c in m.production) { Verify(c.core); Verify(c.originalSymbolHlsl); Need(c.reversibleArithmetic, "Floor arithmetic is not reversible."); }
            Need(m.psRunner.sha256 == "3F790BCC6B6212549F27B4A99CFAB81513F486D8437AA3986224962411CDFB11" && m.psRunnerAssembly.sha256 == "CE034775D876E9B8642BB572354444CCCFA7468634D7BE450D9F0E883131F12C", "Original frozen hardware oracle changed.");
            var calibration = m.transportCalibration; Need(calibration != null && calibration.passed && calibration.strictBitwise && calibration.components == 4420 && calibration.targets?.Length == 5, "Independent CPU transport calibration absent."); Verify(calibration.input); Verify(calibration.report);
            foreach (var t in calibration.targets) { Verify(t.actual); Verify(t.independentCPUExpected); Need(t.passed && t.actual.sha256 == t.independentCPUExpected.sha256, "Original independent calibration failed."); }
            var calibrationInput = Read<Input>(calibration.input.path); var calibrationOracle = Read<Oracle>(calibration.report.path);
            Need(calibrationInput.width == 17 && calibrationInput.height == 13 && calibrationInput.renderTargets == 5 && calibrationOracle.passed && calibrationOracle.drawCount == 1 && !calibrationOracle.originalPixelShaderUnchanged && calibrationOracle.inputSha256 == calibration.input.sha256, "Independent transport execution changed.");
            foreach (var c in calibrationInput.constants) Need(Hash(c.rawPath) == calibrationOracle.constants.Single(v => v.Slot == c.slot && v.Stage == c.stage).sha256, "Calibration CB payload changed.");
            foreach (var t in calibrationInput.textures) Need(Hash(t.path) == calibrationOracle.resources.Single(v => v.Slot == t.slot && v.type == "Texture").sha256, "Calibration 2D/3D payload changed.");
            foreach (var row in m.rows)
            {
                Need((row.@event == 54 || row.@event == 87) && row.width == 32 && row.height == 24 && row.passed && row.targets?.Length == (row.@event == 54 ? 5 : 2) && row.passIndex >= (row.@event == 54 ? 0 : 2) && row.passIndex <= (row.@event == 54 ? 1 : 3), "Floor row inventory changed.");
                Verify(row.originalInput); Verify(row.originalReport); Verify(row.portedInput);
                var input = Read<Input>(row.originalInput.path); var oracle = Read<Oracle>(row.originalReport.path); string ps = row.@event == 54 ? Ps54 : Ps87;
                Need(input.width == 32 && input.height == 24 && input.targetFormat == "R32G32B32A32_Float" && input.renderTargets == row.targets.Length && input.pixelSha256 == ps && string.IsNullOrEmpty(input.pixelHlsl) && string.IsNullOrEmpty(input.vertexShader) && input.vertexHlsl == m.controlledVertexSource && input.constants?.Length == 4 && input.textures?.Length == (row.@event == 54 ? 2 : 3) && input.samplers?.Length == input.textures.Length, "Original floor input contract changed.");
                Need(oracle.schema == "endfield-native-dxbc-replay-v1" && oracle.passed && oracle.originalPixelShaderUnchanged && oracle.varyingSignatureValidated && oracle.explicitSamplerLayout && string.IsNullOrEmpty(oracle.error) && oracle.drawCount == 1 && oracle.input == row.originalInput.path && oracle.inputSha256 == row.originalInput.sha256 && oracle.pixelShader.original && oracle.pixelShader.sha256 == ps && oracle.pixelShader.path == input.pixelShader, "Expected results are not original unchanged DXBC outputs.");
                Need(Hash(input.pixelShader) == ps, "Original DXBC changed.");
                int[] sizes = row.@event == 54 ? new[] { 448, 448, 112 } : new[] { 720, 1408, 112 };
                foreach (var c in input.constants)
                {
                    int size = c.stage == "VS" ? 96 : sizes[c.slot]; var upload = oracle.constants.Single(v => v.Slot == c.slot && v.Stage == c.stage);
                    Need(File.Exists(c.rawPath) && new FileInfo(c.rawPath).Length == size && upload.bytes == size && upload.sha256 == Hash(c.rawPath), "Original CB upload differs from declared bytes.");
                }
                foreach (var t in input.textures)
                {
                    var upload = oracle.resources.Single(v => v.type == "Texture" && v.Slot == t.slot);
                    Need(t.format == "R32G32B32A32_Float" && t.rowPitch == t.width * 16 && t.width == (t.slot == 2 ? 4 : 8) && t.height == t.width && t.depth == (t.slot == 2 ? 4 : 1) && upload.Path == t.path && upload.Width == t.width && upload.Height == t.height && upload.Depth == t.depth && upload.RowPitch == t.rowPitch && upload.bytes == t.rowPitch * t.height * t.depth && upload.sha256 == Hash(t.path), "Original 2D/3D upload differs from fixture.");
                }
                foreach (var s in input.samplers)
                {
                    string expected = row.@event == 87 && s.slot == 0 ? "LinearClamp" : row.passIndex % 2 == 0 ? "LinearClamp" : "LinearRepeat";
                    Need(s.state == expected && oracle.samplers.Single(v => v.Slot == s.slot).State == expected, "Explicit sampler control changed.");
                }
                foreach (var target in row.targets)
                {
                    Verify(target.original); Verify(target.ported); var observed = oracle.renderTargets.Single(t => t.index == target.index);
                    Need(target.passed && target.components == 3072 && target.failingComponents == 0 && target.nonfiniteComponents == 0 && target.original.bytes == 12288 && observed.path == target.original.path && observed.sha256 == target.original.sha256 && observed.nonfiniteComponents == 0 && observed.width == 32 && observed.height == 24 && observed.format == "R32G32B32A32_Float", "Original floor MRT proof changed.");
                }
            }
            Need(m.rows.Single(r => r.@event == 54 && r.name == "sdf-responsive-near").targets[1].original.sha256 != m.rows.Single(r => r.@event == 54 && r.name == "sdf-responsive-far").targets[1].original.sha256, "Original SDF/depth threshold control was unobservable.");
            Need(m.rows.Single(r => r.@event == 87 && r.name == "captured-material-clamp").targets[0].original.sha256 != m.rows.Single(r => r.@event == 87 && r.name == "captured-material-repeat").targets[0].original.sha256, "Original explicit sampler control was unobservable.");
        }

        static void Execute(Shader shader, Row row, Report report)
        {
            var input = Read<Input>(row.originalInput.path); var textures = input.textures.Select(Texture).ToArray(); var targets = Enumerable.Range(0, input.renderTargets).Select(_ => Target(32, 24)).ToArray();
            try
            {
                byte[][] raw = Enumerable.Range(0, 3).Select(i => File.ReadAllBytes(input.constants.Single(c => c.stage == "PS" && c.slot == i).rawPath)).ToArray(); byte[] control = File.ReadAllBytes(input.constants.Single(c => c.stage == "VS").rawPath);
                if (row.name == "volumetric-synthetic-3d")
                {
                    bool rejected = false;
                    try { using (var bad = new EndfieldNativeMenuFloorConsumer(shader, EndfieldNativeMenuFloorConsumer.NativePass.Forward87, raw[0], raw[1], raw[2], control, textures[0], textures[1])) { } }
                    catch (ArgumentException) { rejected = true; }
                    Need(rejected, "Missing active volumetric input must fail closed."); report.missingVolumetricResourceRejected = true;
                }
                using (var consumer = new EndfieldNativeMenuFloorConsumer(shader, (EndfieldNativeMenuFloorConsumer.NativePass)row.@event, raw[0], raw[1], raw[2], control, textures[0], textures[1], textures.Length == 3 ? textures[2] : null))
                {
                    using (var command = new CommandBuffer()) { Bind(command, targets, 32, 24); consumer.RecordControlled(command, (EndfieldNativeMenuFloorConsumer.ControlledSampler)(row.passIndex % 2)); Graphics.ExecuteCommandBuffer(command); }
                    report.formalDraws++;
                    for (int i = 0; i < targets.Length; i++) Compare(Readback(targets[i]), row.targets[i].original, row.@event, row.name, i, report, false);
                }
            }
            finally { foreach (var t in textures) Object.DestroyImmediate(t); Release(targets); }
        }

        static void Calibrate(Calibration evidence, Report report)
        {
            var input = Read<Input>(evidence.input.path);
            string source = "Shader \"Hidden/EndfieldTests/FloorTransport\"{SubShader{Pass{Cull Off ZWrite Off ZTest Always Blend Off HLSLPROGRAM\n#pragma target 5.0\n#pragma vertex VSMain\n#pragma fragment PSMain\n" + input.vertexHlsl + "\n" + input.pixelHlsl + "\nENDHLSL}}}";
            var shader = ShaderUtil.CreateShaderAsset(source, false); var material = new Material(shader); var targets = Enumerable.Range(0, 5).Select(_ => Target(17, 13)).ToArray(); var textures = input.textures.Select(Texture).ToArray(); ComputeBuffer cb = null;
            try
            {
                byte[] bytes = File.ReadAllBytes(input.constants[0].rawPath); var words = new uint[bytes.Length / 4]; Buffer.BlockCopy(bytes, 0, words, 0, bytes.Length); cb = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); cb.SetData(words); material.SetConstantBuffer(Shader.PropertyToID("C"), cb, 0, bytes.Length); material.SetTexture("t", textures[0]); material.SetTexture("v", textures[1]); ShaderUtil.CompilePass(material, 0, true);
                foreach (var m in ShaderUtil.GetShaderMessages(shader)) Need(m.severity.ToString() != "Error", "Floor independent transport shader failed to compile.");
                using (var command = new CommandBuffer()) { Bind(command, targets, 17, 13); command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(command); }
                report.transportDraws++;
                for (int i = 0; i < 5; i++) Compare(Readback(targets[i]), evidence.targets[i].independentCPUExpected, 0, "independent-transport", i, report, true);
            }
            finally { cb?.Dispose(); foreach (var t in textures) Object.DestroyImmediate(t); Release(targets); Object.DestroyImmediate(material); Object.DestroyImmediate(shader); }
        }

        static void Compare(byte[] actual, FileId expectedFile, int @event, string name, int target, Report report, bool bitwise)
        {
            byte[] expected = File.ReadAllBytes(expectedFile.path); Need(actual.Length == expected.Length, "Raw floor MRT extent changed.");
            string path = Path.Combine(report.output, @event + "-" + name + "-rt" + target + ".raw"); File.WriteAllBytes(path, actual);
            var row = new Observation { @event = @event, name = name, target = target, raw = path, actualSha256 = Hash(actual), expectedSha256 = expectedFile.sha256, comparedComponents = actual.Length / 4 };
            for (int i = 0; i < row.comparedComponents; i++)
            {
                float a = BitConverter.ToSingle(actual, i * 4), b = BitConverter.ToSingle(expected, i * 4); if (!float.IsFinite(a) || !float.IsFinite(b)) { row.nonfiniteComponents++; continue; }
                float error = Math.Abs(a - b); row.maximumAbsoluteError = Math.Max(row.maximumAbsoluteError, error);
                if (bitwise ? BitConverter.ToUInt32(actual, i * 4) != BitConverter.ToUInt32(expected, i * 4) : error > AbsoluteTolerance + RelativeTolerance * Math.Abs(b)) row.failedComponents++;
            }
            row.passed = row.failedComponents == 0 && row.nonfiniteComponents == 0;
            if (bitwise) { Need(row.passed, "Independent 5MRT/2D/3D/CB/raw-row transport failed; no fitted remap permitted."); return; }
            report.rows.Add(row); report.comparedComponents += row.comparedComponents; report.failedComponents += row.failedComponents; report.nonfiniteComponents += row.nonfiniteComponents; report.maximumAbsoluteError = Math.Max(report.maximumAbsoluteError, row.maximumAbsoluteError);
        }
        static Texture Texture(InputTexture input)
        {
            Texture result;
            if (input.depth > 1) { var t = new Texture3D(input.width, input.height, input.depth, TextureFormat.RGBAFloat, false); t.SetPixelData(File.ReadAllBytes(input.path), 0); t.Apply(false, false); result = t; }
            else { var t = new Texture2D(input.width, input.height, TextureFormat.RGBAFloat, false, true); t.LoadRawTextureData(File.ReadAllBytes(input.path)); t.Apply(false, false); result = t; }
            result.hideFlags = HideFlags.HideAndDontSave; result.filterMode = FilterMode.Bilinear; result.wrapMode = TextureWrapMode.Clamp; result.anisoLevel = 0; Need(result.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat, "Exact linear Float texture required."); return result;
        }
        static RenderTexture Target(int width, int height) { var t = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, depthBufferBits = 0, msaaSamples = 1, sRGB = false, useMipMap = false, autoGenerateMips = false }) { hideFlags = HideFlags.HideAndDontSave }; Need(t.Create() && t.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat && !t.sRGB, "Exact Float MRT required."); return t; }
        static void Bind(CommandBuffer c, RenderTexture[] targets, int w, int h) { c.SetRenderTarget(targets.Select(t => new RenderTargetIdentifier(t)).ToArray(), new RenderTargetIdentifier(BuiltinRenderTextureType.None)); c.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN)); c.SetViewport(new Rect(0, 0, w, h)); }
        static byte[] Readback(RenderTexture target) { var r = AsyncGPUReadback.Request(target, 0); r.WaitForCompletion(); Need(!r.hasError, "Raw floor GPU readback failed."); var data = r.GetData<byte>(); var raw = new byte[data.Length]; for (int i = 0; i < raw.Length; i++) raw[i] = data[i]; Need(raw.Length == target.width * target.height * 16, "Raw floor physical extent changed."); return raw; }
        static void Release(RenderTexture[] targets) { foreach (var t in targets) { t.Release(); Object.DestroyImmediate(t); } }
        static T Read<T>(string path) where T : class => JsonUtility.FromJson<T>(File.ReadAllText(path)) ?? throw new InvalidDataException("Invalid JSON " + path);
        static void Verify(FileId file) => Need(file != null && File.Exists(file.path) && new FileInfo(file.path).Length == file.bytes && Hash(file.path) == file.sha256, "Frozen floor evidence changed: " + file?.path);
        static string Hash(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] raw) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(raw)).Replace("-", ""); }
        static string Arg(string[] args, string key) { int i = Array.IndexOf(args, key); Need(i >= 0 && i + 1 < args.Length, "Supply " + key); return Path.GetFullPath(args[i + 1]); }
        static void Need(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); }
    }
}
