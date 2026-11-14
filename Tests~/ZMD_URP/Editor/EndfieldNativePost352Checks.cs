using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Full-image native352 consumer comparison against independently executed original VS/PS DXBC.</summary>
    public static class EndfieldNativePost352Checks
    {
        const string OriginalPs = "AB47BE6896022308B646557F6AC329DD1D6AB9750E3DDDE0A4497091EC6B7F49";
        const string OriginalVs = "A8C084C37EBA0ECC78F26D984A2B8C658F8D743002048C84431807D9DEE0CE4E";
        const float AbsoluteTolerance = 2e-5f, RelativeTolerance = 2e-5f;
        const string FloatFormat = "R32G32B32A32_Float", HalfFormat = "R16G16B16A16_Float";
        static readonly string[] Properties = { "ScreenSize", "Exposure", "LutParams", "Vignette1", "Vignette2", "VignetteColor", "Split0", "Split1", "Split2", "BloomParams", "BloomThreshold", "BloomTint" };

#pragma warning disable 0649
        [Serializable] sealed class TextureInput { public string path, sha256, format; public int width, height, bytes; }
        [Serializable] sealed class Fixture
        {
            public string name, kind, candidate, boundary, originalInput, originalInputSha256, originalReport, originalReportSha256, expected, expectedSha256;
            public int width, height; public int[] flips;
            public TextureInput source, bloom, lut;
            public float[] screenSize, exposure, lutParams, vignette1, vignette2, vignetteColor, split0, split1, split2, bloomParams, bloomThreshold, bloomTint;
        }
        [Serializable] sealed class Fixtures
        {
            public string schema, originalPixelShader, originalPixelShaderSha256, originalVertexShader, originalVertexShaderSha256, runner, runnerSha256, runnerAssembly, runnerAssemblySha256;
            public string sourceFixtures, sourceFixturesSha256, sourceSceneReport, sourceSceneReportSha256, expectedRowOrder;
            public float absoluteTolerance, relativeTolerance;
            public bool bloomProducerValidated, environmentWinnerObserved, originalGameFrame, exposureIsControlled;
            public Fixture[] rows;
        }
        [Serializable] sealed class SourceFixtures { public string schema; public SourceLut[] rows; }
        [Serializable] sealed class SourceLut { public string candidate; public TextureInput lut; }
        [Serializable] sealed class SceneReport { public bool passed, readbackRowsTopDown; public SceneInput[] rows; }
        [Serializable] sealed class SceneInput { public string input, inputSha256; public int width, height, nonfiniteComponents; }
        [Serializable] sealed class OriginalInput
        {
            public string label, output, pixelShader, pixelSha256, vertexShader, vertexSha256, pixelHlsl, vertexHlsl, targetFormat;
            public int width, height, renderTargets;
            public InputConstant[] constants; public InputTexture[] textures; public InputSampler[] samplers;
            public InputTexture[] buffers, cubemaps;
        }
        [Serializable] sealed class InputConstant { public int slot; public string stage, rawPath; public float[] values; }
        [Serializable] sealed class InputTexture { public int slot, width, height, depth, rowPitch; public string path, format; }
        [Serializable] sealed class InputSampler { public int slot; public string state; }
        [Serializable] sealed class ReplayReport
        {
            public string schema, input, inputSha256, error;
            public bool passed, originalPixelShaderUnchanged, varyingSignatureValidated, explicitSamplerLayout;
            public int drawCount;
            public ShaderIdentity pixelShader, vertexShader;
            public ReplayTarget[] renderTargets; public ReplayResource[] resources; public ReplayConstant[] constants;
            public ReplaySampler[] samplers; public ReplaySamplerDescription[] samplerDescriptions;
            public ReplayRasterizer rasterizer;
        }
        [Serializable] sealed class ShaderIdentity { public string path, sha256; public int length; public bool original; }
        [Serializable] sealed class ReplayTarget { public int index, width, height, nonfiniteComponents; public string path, sha256, format; }
        [Serializable] sealed class ReplayResource { public int Slot, Width, Height, Depth, RowPitch, bytes; public string type, Path, format, sha256; }
        [Serializable] sealed class ReplayConstant { public int Slot, bytes; public string Stage, sha256; }
        [Serializable] sealed class ReplaySampler { public int Slot; public string State; }
        [Serializable] sealed class ReplaySamplerDescription { public int Slot; public string State, filter, addressU, addressV, addressW; }
        [Serializable] sealed class ReplayRasterizer { public string cullMode, fillMode, primitiveTopology; public int vertexCount; }
#pragma warning restore 0649

        [Serializable] sealed class Observation
        {
            public string name, kind, candidate, boundary, expectedSha256, sourceSha256, bloomSha256, lutSha256;
            public string originalInputSha256, originalReportSha256, raw, rawSha256, unityReadbackRaw, unityReadbackRawSha256, exr, exrSha256;
            public bool passed, originalEvidenceVerified;
            public long comparedComponents, failedComponents, nonfiniteComponents;
            public float maximumAbsoluteError, maximumAlphaError;
            public int firstFailedX = -1, firstFailedY = -1, firstFailedChannel = -1;
            public string firstActual, firstExpected, firstAbsoluteError;
        }
        [Serializable] sealed class Result
        {
            public string schema = "endfield-native-post352-checks-v1", startedUtc, completedUtc, device, api, colorSpace, fixtures, fixturesSha256, error;
            public string originalPixelShaderSha256 = OriginalPs, originalVertexShaderSha256 = OriginalVs;
            public string shaderPath, shaderSha256, corePath, coreSha256;
            public string outputDomain = "Encoded sRGB plus original dither in a non-sRGB float RT. Saved comparison raw is D3D11 top-left physical rows; no extra gamma.";
            public string boundary = "Consumer-only comparison. Bloom inputs are explicit controlled textures, including synthetic nonzero Bloom over current scene HDR. No original Bloom producer, live environment winner, GUI presentation or original game-frame parity claim.";
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance;
            public bool passed, readbackRowsTopDown, bloomProducerValidated, environmentWinnerObserved, originalGameFrame, originalEvidenceVerified;
            public int formalDraws, transportDraws;
            public List<Observation> rows = new List<Observation>();
        }

        static Result result;
        static string output;
        static Material material, markerMaterial;
        static Shader markerShader;
        static SourceFixtures sourceFixtures;
        static SceneReport sceneReport;

        [MenuItem("HoShader/Endfield/Validate original native352 post consumer")]
        public static void Run()
        {
            result = new Result { startedUtc = DateTime.UtcNow.ToString("O"), device = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString(), colorSpace = QualitySettings.activeColorSpace.ToString() };
            output = null;
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string manifest = Argument(args, "-endfieldNativePost352Manifest");
                string requestedOutput = Path.GetFullPath(Argument(args, "-endfieldNativePost352Output"));
                Require(!Directory.Exists(requestedOutput) && !File.Exists(requestedOutput), "Preserve existing native352 results: " + requestedOutput);
                Directory.CreateDirectory(requestedOutput); output = requestedOutput;
                Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Original352 comparison requires a real D3D11 device.");
                Require(QualitySettings.activeColorSpace == ColorSpace.Linear, "Original352 comparison requires a Linear project.");
                result.fixtures = Path.GetFullPath(manifest); result.fixturesSha256 = Hash(result.fixtures);
                var fixtures = JsonUtility.FromJson<Fixtures>(File.ReadAllText(result.fixtures));
                ValidateManifest(fixtures);
                Shader shader = Shader.Find("Hidden/HoShader/Endfield/NativePost");
                Require(shader != null && shader.isSupported, "The package native post shader is unavailable.");
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetDatabase.GetAssetPath(shader));
                Require(package != null && package.name == "com.hoshader.zmd-urp", "The consumer shader must come from the Endfield package.");
                result.shaderPath = Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldNativePost.shader"); result.shaderSha256 = Hash(result.shaderPath);
                result.corePath = Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldNativePostCore.hlsl"); result.coreSha256 = Hash(result.corePath);
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                Require(material.FindPass("EncodedOutput352BloomVignette") == 1, "Expected the separate original352 pass at index 1; never substitute the native304 control.");
                ShaderUtil.CompilePass(material, 1, true); CheckShader(shader);
                CalibrateReadback();
                foreach (var fixture in fixtures.rows) Observe(fixtures, fixture);
                result.originalEvidenceVerified = result.rows.Count == fixtures.rows.Length && result.rows.All(r => r.originalEvidenceVerified);
                result.passed = result.originalEvidenceVerified && result.formalDraws == fixtures.rows.Length && result.rows.All(r => r.passed);
                Require(result.passed, "Native352 consumer differs from the unchanged original program; inspect fixed-tolerance component diagnostics.");
            }
            catch (Exception error) { result.error = error.ToString(); result.passed = false; Debug.LogException(error); }
            finally
            {
                if (material != null) Object.DestroyImmediate(material);
                if (markerMaterial != null) Object.DestroyImmediate(markerMaterial);
                if (markerShader != null) Object.DestroyImmediate(markerShader);
                material = markerMaterial = null; markerShader = null;
                result.completedUtc = DateTime.UtcNow.ToString("O");
                if (output != null) File.WriteAllText(Path.Combine(output, "native-post352-checks.json"), JsonUtility.ToJson(result, true));
                Debug.Log("ENDFIELD_NATIVE_POST352 " + (result.passed ? "PASS " : "FAIL ") + output);
                if (Application.isBatchMode) EditorApplication.Exit(result.passed ? 0 : 1);
            }
        }

        static void ValidateManifest(Fixtures f)
        {
            Require(f != null && f.schema == "endfield-original-post352-consumer-fixtures-v1" && f.rows != null, "Unexpected native352 fixture schema.");
            Require(BitsEqual(f.absoluteTolerance, AbsoluteTolerance) && BitsEqual(f.relativeTolerance, RelativeTolerance), "The fixed 2e-5 absolute/relative tolerances must not change.");
            Require(f.expectedRowOrder == "D3D11 top-left physical rows", "Expected explicit original-runner top-left row order.");
            Require(!f.bloomProducerValidated && !f.environmentWinnerObserved && !f.originalGameFrame && f.exposureIsControlled, "Unsupported original352 authority claim.");
            Require(f.originalPixelShaderSha256 == OriginalPs && f.originalVertexShaderSha256 == OriginalVs, "Unexpected original352 PS/VS identities.");
            CheckHash(f.originalPixelShader, OriginalPs, "Original PS"); CheckHash(f.originalVertexShader, OriginalVs, "Original VS");
            CheckHash(f.runner, f.runnerSha256, "Original runner");
            CheckHash(f.runnerAssembly, f.runnerAssemblySha256, "Original runner managed assembly");
            CheckHash(f.sourceFixtures, f.sourceFixturesSha256, "Original304 source fixture");
            CheckHash(f.sourceSceneReport, f.sourceSceneReportSha256, "Actual scene input report");
            sourceFixtures = JsonUtility.FromJson<SourceFixtures>(File.ReadAllText(f.sourceFixtures));
            sceneReport = JsonUtility.FromJson<SceneReport>(File.ReadAllText(f.sourceSceneReport));
            Require(sourceFixtures != null && sourceFixtures.schema == "endfield-original-post-consumer-fixtures-v1" && sourceFixtures.rows != null, "Missing original candidate LUT identities.");
            Require(sceneReport != null && sceneReport.passed && sceneReport.readbackRowsTopDown && sceneReport.rows != null, "Expected the validated actual camera input report with explicit top-left raw readback.");
            Require(f.rows.Length >= 6 && f.rows.Count(r => r != null && r.kind == "synthetic") >= 4 && f.rows.Count(r => r != null && r.kind == "scene") >= 2, "Require four synthetic controls and two actual-scene candidate images.");
            Require(f.rows.All(r => r != null && !string.IsNullOrWhiteSpace(r.name) && r.name == Path.GetFileName(r.name) && r.name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
                && f.rows.Select(r => r.name).Distinct(StringComparer.Ordinal).Count() == f.rows.Length, "Fixture names must be unique safe file names.");
        }

        static void Observe(Fixtures fixtures, Fixture f)
        {
            var row = new Observation { name = f.name, kind = f.kind, candidate = f.candidate, boundary = f.boundary, expectedSha256 = f.expectedSha256,
                sourceSha256 = f.source?.sha256, bloomSha256 = f.bloom?.sha256, lutSha256 = f.lut?.sha256,
                originalInputSha256 = f.originalInputSha256, originalReportSha256 = f.originalReportSha256 };
            result.rows.Add(row);
            Require(f.width > 0 && f.height > 0 && f.width <= SystemInfo.maxTextureSize && f.height <= SystemInfo.maxTextureSize, "Invalid fixture extent: " + f.name);
            Require(f.kind == "synthetic" || f.kind == "scene", "Unknown fixture kind.");
            Require(!string.IsNullOrWhiteSpace(f.boundary), "Every consumer control must state its input boundary.");
            Require(f.flips != null && f.flips.Length == 2 && f.flips.All(x => x == 0 || x == 1), "Missing explicit original vertex flips.");
            foreach (var vector in Vectors(f)) Require(vector != null && vector.Length == 4 && vector.All(float.IsFinite), "Missing finite original float4: " + f.name);
            Require(BitsEqual(f.screenSize[0], f.width) && BitsEqual(f.screenSize[1], f.height), "Dither dimensions differ from the real target extent.");
            Require(f.source != null && f.source.width == f.width && f.source.height == f.height && f.source.format == FloatFormat, "Scene source extent/format mismatch.");
            Require(f.bloom != null && f.bloom.format == FloatFormat, "The controlled Bloom texture must use explicit linear FP32 RGBA.");
            Require(f.lut != null && f.lut.width == 1024 && f.lut.height == 32 && f.lut.format == HalfFormat, "The original LUT must remain 1024x32 linear FP16 RGBA.");
            Require(sourceFixtures.rows.Any(r => r != null && r.candidate == f.candidate && r.lut != null && r.lut.sha256 == f.lut.sha256), "The LUT is not an explicitly named original candidate.");
            if (f.kind == "scene") Require(sceneReport.rows.Any(r => r.inputSha256 == f.source.sha256 && r.width == f.width && r.height == f.height && r.nonfiniteComponents == 0), "The scene fixture is not a pinned actual rendered linear input.");
            ValidateOriginal(fixtures, f); row.originalEvidenceVerified = true;
            Texture2D source = null, bloom = null, lut = null;
            try
            {
                source = Load(f.source, TextureFormat.RGBAFloat); bloom = Load(f.bloom, TextureFormat.RGBAFloat); lut = Load(f.lut, TextureFormat.RGBAHalf);
                material.SetTexture("_InputTexture", source); material.SetTexture("_BloomTexture", bloom); material.SetTexture("_LogLut2D", lut);
                var vectors = Vectors(f);
                for (int i = 0; i < Properties.Length; i++) material.SetVector("_NativePost" + Properties[i], new Vector4(vectors[i][0], vectors[i][1], vectors[i][2], vectors[i][3]));
                material.SetVector("_NativePostVertexFlip", new Vector4(f.flips[0], f.flips[1], 0, 0));
                var expectedBytes = File.ReadAllBytes(f.expected); Require(expectedBytes.Length == checked(f.width * f.height * 16), "Original expected byte extent changed.");
                var expected = Floats(expectedBytes);
                byte[] raw = Draw(material, 1, f.width, f.height, out byte[] exr); result.formalDraws++;
                row.unityReadbackRaw = Save(f.name + "-unity-readback.rgba32f", raw); row.unityReadbackRawSha256 = Hash(row.unityReadbackRaw);
                byte[] topDown = Normalize(raw, f.width, f.height, result.readbackRowsTopDown);
                row.raw = Save(f.name + "-d3d-top-left.rgba32f", topDown); row.rawSha256 = Hash(row.raw);
                row.exr = Save(f.name + ".exr", exr); row.exrSha256 = Hash(row.exr);
                var actual = Floats(topDown); row.comparedComponents = expected.Length;
                for (int i = 0; i < actual.Length; i++)
                {
                    float a = actual[i], e = expected[i]; bool finite = float.IsFinite(a) && float.IsFinite(e);
                    float error = finite ? Mathf.Abs(a - e) : float.MaxValue;
                    if (!finite) row.nonfiniteComponents++;
                    row.maximumAbsoluteError = Mathf.Max(row.maximumAbsoluteError, error);
                    if (i % 4 == 3) row.maximumAlphaError = Mathf.Max(row.maximumAlphaError, error);
                    if (!finite || error > AbsoluteTolerance + RelativeTolerance * Mathf.Abs(e))
                    {
                        row.failedComponents++;
                        if (row.firstFailedChannel < 0)
                        {
                            row.firstFailedX = i / 4 % f.width; row.firstFailedY = i / 4 / f.width; row.firstFailedChannel = i % 4;
                            row.firstActual = Number(a); row.firstExpected = Number(e); row.firstAbsoluteError = Number(error);
                        }
                    }
                }
                row.passed = row.nonfiniteComponents == 0 && row.failedComponents == 0;
                File.WriteAllText(Path.Combine(output, f.name + "-comparison.json"), JsonUtility.ToJson(row, true));
                Debug.Log("POST352_ROW " + f.name + " pass=" + row.passed + " max=" + row.maximumAbsoluteError + " failed=" + row.failedComponents);
            }
            finally
            {
                if (source != null) Object.DestroyImmediate(source); if (bloom != null) Object.DestroyImmediate(bloom); if (lut != null) Object.DestroyImmediate(lut);
            }
        }

        static void ValidateOriginal(Fixtures fixtures, Fixture f)
        {
            CheckHash(f.originalInput, f.originalInputSha256, "Original runner input"); CheckHash(f.originalReport, f.originalReportSha256, "Original runner report"); CheckHash(f.expected, f.expectedSha256, "Unchanged original expected");
            var input = JsonUtility.FromJson<OriginalInput>(File.ReadAllText(f.originalInput));
            var report = JsonUtility.FromJson<ReplayReport>(File.ReadAllText(f.originalReport));
            Require(input != null && input.pixelSha256 == OriginalPs && input.vertexSha256 == OriginalVs
                && SamePath(input.pixelShader, fixtures.originalPixelShader) && SamePath(input.vertexShader, fixtures.originalVertexShader)
                && string.IsNullOrEmpty(input.pixelHlsl) && string.IsNullOrEmpty(input.vertexHlsl), "Expected must use both unchanged original DXBC programs.");
            Require(input.width == f.width && input.height == f.height && input.targetFormat == FloatFormat && input.renderTargets == 1, "Original draw target differs from the consumer fixture.");
            Require((input.buffers == null || input.buffers.Length == 0) && (input.cubemaps == null || input.cubemaps.Length == 0), "Unexpected additional original resources.");
            Require(input.samplers != null && input.samplers.Length == 1 && input.samplers[0].slot == 0 && input.samplers[0].state == "LinearClamp", "Original input must explicitly bind LinearClamp only at s0.");
            Require(report != null && report.schema == "endfield-native-dxbc-replay-v1" && report.passed && report.originalPixelShaderUnchanged && report.varyingSignatureValidated
                && report.drawCount == 1 && report.explicitSamplerLayout && string.IsNullOrEmpty(report.error)
                && SamePath(report.input, f.originalInput) && report.inputSha256 == f.originalInputSha256, "Original runner execution evidence failed.");
            Require(report.pixelShader != null && report.vertexShader != null && report.pixelShader.original && report.vertexShader.original
                && report.pixelShader.sha256 == OriginalPs && report.vertexShader.sha256 == OriginalVs
                && SamePath(report.pixelShader.path, fixtures.originalPixelShader) && SamePath(report.vertexShader.path, fixtures.originalVertexShader), "Original executed PS/VS identity changed.");
            Require(report.rasterizer != null && report.rasterizer.cullMode == "None" && report.rasterizer.fillMode == "Solid"
                && report.rasterizer.primitiveTopology == "TriangleList" && report.rasterizer.vertexCount == 3, "Original draw must use the complete fullscreen triangle.");
            Require(report.samplers != null && report.samplers.Length == 1 && report.samplers[0].Slot == 0 && report.samplers[0].State == "LinearClamp"
                && report.samplerDescriptions != null && report.samplerDescriptions.Length == 1, "Original sampler report differs.");
            var sampler = report.samplerDescriptions[0];
            Require(sampler.Slot == 0 && sampler.State == "LinearClamp" && sampler.filter == "MinMagMipLinear"
                && sampler.addressU == "Clamp" && sampler.addressV == "Clamp" && sampler.addressW == "Clamp", "Actual original sampler descriptor differs from explicit LinearClamp.");
            Require(report.renderTargets != null && report.renderTargets.Length == 1, "Expected exactly one original target.");
            var target = report.renderTargets[0];
            Require(target.index == 0 && target.width == f.width && target.height == f.height && target.format == FloatFormat
                && target.nonfiniteComponents == 0 && SamePath(target.path, f.expected) && target.sha256 == f.expectedSha256, "Original expected is not the reported finite float target.");
            Require(input.textures != null && input.textures.Length == 3 && report.resources != null && report.resources.Length == 3, "Original352 must bind exactly scene t0, Bloom t1 and LUT t2.");
            ValidateTextureBinding(input, report, 0, f.source, 16); ValidateTextureBinding(input, report, 1, f.bloom, 16); ValidateTextureBinding(input, report, 2, f.lut, 8);
            Require(input.constants != null && input.constants.Length == 3 && report.constants != null && report.constants.Length == 3, "Original PS b0/b1 and VS b0 are required.");
            var b0 = Constant(input, report, "PS", 0, 112); var b1 = Constant(input, report, "PS", 1, 116); var vs = Constant(input, report, "VS", 0, 8);
            SameVector(b0, 0, f.screenSize); SameVector(b0, 27, f.exposure);
            SameVector(b1, 1, f.vignette1); SameVector(b1, 2, f.vignette2); SameVector(b1, 4, f.vignetteColor); SameVector(b1, 7, f.lutParams);
            SameVector(b1, 9, f.bloomParams); SameVector(b1, 10, f.bloomThreshold); SameVector(b1, 11, f.bloomTint);
            SameVector(b1, 26, f.split0); SameVector(b1, 27, f.split1); SameVector(b1, 28, f.split2);
            Require(BitsEqual(vs[1], f.flips[0]) && BitsEqual(vs[2], f.flips[1]), "Original VS flips differ from the candidate vertex shader inputs.");
        }

        static void ValidateTextureBinding(OriginalInput input, ReplayReport report, int slot, TextureInput expected, int pixelBytes)
        {
            CheckHash(expected.path, expected.sha256, "Original texture payload");
            Require(expected.width > 0 && expected.height > 0 && expected.bytes == checked(expected.width * expected.height * pixelBytes)
                && new FileInfo(expected.path).Length == expected.bytes, "Original texture extent changed.");
            Require(input.textures.Count(t => t.slot == slot) == 1 && report.resources.Count(t => t.Slot == slot) == 1, "Duplicate or absent original texture slot.");
            var declared = input.textures.Single(t => t.slot == slot); var actual = report.resources.Single(t => t.Slot == slot);
            Require(SamePath(declared.path, expected.path) && declared.width == expected.width && declared.height == expected.height
                && (declared.depth == 0 || declared.depth == 1) && declared.rowPitch == expected.width * pixelBytes && declared.format == expected.format, "Original texture declaration differs from the consumer fixture.");
            Require(actual.type == "Texture" && SamePath(actual.Path, expected.path) && actual.Width == expected.width && actual.Height == expected.height
                && actual.Depth == 1 && actual.RowPitch == expected.width * pixelBytes && actual.format == expected.format
                && actual.bytes == expected.bytes && actual.sha256 == expected.sha256, "Original uploaded texture differs from its pinned payload.");
        }

        static float[] Constant(OriginalInput input, ReplayReport report, string stage, int slot, int floats)
        {
            Require(input.constants.Count(c => c.stage == stage && c.slot == slot) == 1 && report.constants.Count(c => c.Stage == stage && c.Slot == slot) == 1, "Duplicate or absent original constant buffer.");
            var item = input.constants.Single(c => c.stage == stage && c.slot == slot); var actual = report.constants.Single(c => c.Stage == stage && c.Slot == slot);
            Require(string.IsNullOrEmpty(item.rawPath) && item.values != null && item.values.Length == floats && item.values.All(float.IsFinite), "Expected exact finite float-array original constant-buffer input.");
            var raw = new byte[floats * 4]; Buffer.BlockCopy(item.values, 0, raw, 0, raw.Length);
            Require(actual.bytes == raw.Length && actual.sha256 == Hash(raw), "Original uploaded constant-buffer bytes changed.");
            return item.values;
        }
        static void SameVector(float[] buffer, int register, float[] expected)
        {
            for (int i = 0; i < 4; i++) Require(BitsEqual(buffer[register * 4 + i], expected[i]), "Original CB c" + register + " differs from the consumer float4.");
        }
        static float[][] Vectors(Fixture f) => new[] { f.screenSize, f.exposure, f.lutParams, f.vignette1, f.vignette2, f.vignetteColor, f.split0, f.split1, f.split2, f.bloomParams, f.bloomThreshold, f.bloomTint };

        static Texture2D Load(TextureInput input, TextureFormat format)
        {
            byte[] raw = File.ReadAllBytes(input.path); Require(Hash(raw) == input.sha256 && raw.Length == input.bytes, "Consumer texture payload changed.");
            var texture = new Texture2D(input.width, input.height, format, false, true) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            try { texture.LoadRawTextureData(raw); texture.Apply(false, false); return texture; }
            catch { Object.DestroyImmediate(texture); throw; }
        }
        static byte[] Draw(Material mat, int pass, int width, int height, out byte[] exr)
        {
            var target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1, useMipMap = false, autoGenerateMips = false };
            var read = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave }; var active = RenderTexture.active;
            try
            {
                Require(target.Create() && !target.sRGB && target.antiAliasing == 1, "The consumer target must be non-sRGB float with no MSAA.");
                using (var command = new CommandBuffer { name = "Endfield original352 consumer numerical comparison" })
                {
                    command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, width, height)); command.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN));
                    command.DrawProcedural(Matrix4x4.identity, mat, pass, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(command);
                }
                RenderTexture.active = target; read.ReadPixels(new Rect(0, 0, width, height), 0, 0); read.Apply(false, false);
                exr = read.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat); return read.GetRawTextureData<byte>().ToArray();
            }
            finally { RenderTexture.active = active; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(read); }
        }
        static void CalibrateReadback()
        {
            markerShader = ShaderUtil.CreateShaderAsset(MarkerSource, false); markerShader.hideFlags = HideFlags.HideAndDontSave;
            markerMaterial = new Material(markerShader) { hideFlags = HideFlags.HideAndDontSave };
            ShaderUtil.CompilePass(markerMaterial, 0, true); CheckShader(markerShader);
            const int width = 17, height = 13;
            byte[] raw = Draw(markerMaterial, 0, width, height, out byte[] exr); result.transportDraws++;
            Save("transport-sv-position.rgba32f", raw); Save("transport-sv-position.exr", exr);
            var values = Floats(raw); result.readbackRowsTopDown = values[1] == .5f;
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                int at = (y * width + x) * 4;
                Require(values[at] == x + .5f && values[at + 1] == (result.readbackRowsTopDown ? y + .5f : height - 1 - y + .5f)
                    && values[at + 2] == 1 && values[at + 3] == 1, "Independent SV_Position readback calibration failed.");
            }
        }
        static byte[] Normalize(byte[] raw, int width, int height, bool topDown)
        {
            var normalized = new byte[raw.Length]; int stride = checked(width * 16);
            for (int y = 0; y < height; y++) Buffer.BlockCopy(raw, (topDown ? y : height - 1 - y) * stride, normalized, y * stride, stride);
            return normalized;
        }
        static float[] Floats(byte[] raw) { Require(raw.Length % 4 == 0, "Incomplete FP32 payload."); var values = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, values, 0, raw.Length); return values; }
        static void CheckShader(Shader shader) { Require(!ShaderUtil.GetShaderMessages(shader).Any(m => m.severity == ShaderCompilerMessageSeverity.Error), "Shader compile error: " + shader.name); }
        static bool BitsEqual(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);
        static bool SamePath(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        static string Save(string name, byte[] bytes) { string path = Path.Combine(output, name); Require(!File.Exists(path), "Refusing to replace diagnostics."); File.WriteAllBytes(path, bytes); return path; }
        static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);
        static string Argument(string[] args, string name) { int at = Array.IndexOf(args, name); Require(at >= 0 && at + 1 < args.Length && !string.IsNullOrWhiteSpace(args[at + 1]), "Missing " + name); return args[at + 1]; }
        static void CheckHash(string path, string expected, string label) { Require(expected != null && expected.Length == 64 && Hash(path) == expected, label + " hash changed."); }
        static string Hash(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
        static void Require(bool value, string message) { if (!value) throw new InvalidDataException(message); }

        const string MarkerSource = @"Shader ""Hidden/EndfieldTests/Post352ReadbackMarker"" { SubShader { Pass {
Cull Off ZWrite Off ZTest Always Blend Off
HLSLPROGRAM
#pragma target 4.5
#pragma vertex V
#pragma fragment F
float4 V(uint id:SV_VertexID):SV_POSITION { float2 uv=float2((id<<1u)&2u,id&2u); return float4(uv*float2(2,-2)+float2(-1,1),0,1); }
float4 F(float4 p:SV_POSITION):SV_Target { return float4(p.xy,1,1); }
ENDHLSL
} } FallBack Off }";
    }
}
