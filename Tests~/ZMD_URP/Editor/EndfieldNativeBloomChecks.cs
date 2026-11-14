using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Six isolated original Bloom compute controls, not pyramid or game-frame acceptance.</summary>
    public static class EndfieldNativeBloomChecks
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const string FloatFormat = "R32G32B32A32_Float", HalfFormat = "R16G16B16A16_Float", PackedFormat = "R11G11B10_Float";
        const string OracleDll = "F9153B2FF697B049B38BF9BDB0EED41644566513113AA7A3AE9653D25EA7FF14";
        const float AbsoluteTolerance = 2e-5f, RelativeTolerance = 2e-5f;
        static readonly string[] Kernels = { "KPrefilterHighQuality", "KDownsample", "KUpsampleHighQuality" };
        static readonly string[] OriginalPrograms = {
            "39388F8E94375515FE28888AE11B9263B485141BD7ACBD90540265D42C70B9A7",
            "13D9669C80934A2EA22EE30509CBEB06A3B04AF0EC947A10F6C0C343B02EBDAB",
            "9FCA13C52E51E35DA8A52533228E82B78D151C2C0EE3A5C3F689EA8D2933C3E4" };

#pragma warning disable 0649
        [Serializable] class FileIdentity { public string path, sha256; }
        [Serializable] sealed class ConstantInput : FileIdentity { public int slot, bytes; public string name; }
        [Serializable] sealed class TextureInput : FileIdentity { public int slot, width, height, rowPitch, bytes; public string name, format; }
        [Serializable] sealed class SamplerInput { public int slot; public string state; }
        [Serializable] sealed class OutputInput { public int slot, width, height; public string format, initialization; }
        [Serializable] sealed class DispatchInput { public int x, y, z; }
        [Serializable] sealed class Fixture
        {
            public string name, kernel, coverage, boundary;
            public FileIdentity shader, originalInput, originalReport, expectedRaw, expectedDecoded;
            public ConstantInput[] constants; public TextureInput[] textures; public SamplerInput[] samplers;
            public OutputInput output; public DispatchInput dispatch; public int[] threadGroup;
        }
        [Serializable] sealed class Manifest
        {
            public string schema, boundary, rowOrder;
            public bool originalGameFrame, originalLiveSamplerStateKnown, packedR11MustMatch;
            public float absoluteTolerance, relativeTolerance;
            public FileIdentity runner, runnerAssembly, buildIdentity, runnerCalibrationReport, productionCompute;
            public Fixture[] cases;
        }
        [Serializable] sealed class OracleInput
        {
            public string schema, label, output, provenance; public FileIdentity shader;
            public ConstantInput[] constants; public TextureInput[] textures; public SamplerInput[] samplers;
            public OutputInput[] outputs; public DispatchInput dispatch;
        }
        [Serializable] sealed class OracleOutput
        {
            public int slot, width, height, components, rawBytes, nonfiniteComponents;
            public string format, rawPath, rawSha256, decodedPath, decodedSha256;
        }
        [Serializable] sealed class OracleConstant { public int slot, bytes, byteWidth; public string path, sha256; }
        [Serializable] sealed class ResourceDescription { public int width, height, mipLevels, arraySize, samples; public string format; }
        [Serializable] sealed class OracleTexture { public int slot, bytes, uploadRowPitch; public string path, sha256; public ResourceDescription resource; }
        [Serializable] sealed class OracleUav { public int slot; public string initialization; public ResourceDescription resource; }
        [Serializable] sealed class OracleSampler { public int slot; public string state, filter, addressU, addressV, addressW; public bool originalLiveStateKnown; }
        [Serializable] sealed class OracleReflection { public int threadsX, threadsY, threadsZ, threadsPerGroup; }
        [Serializable] sealed class OracleReport
        {
            public string schema, input, inputSha256, executionIdentity, driverType, error;
            public bool passed, executionSucceeded, originalComputeShaderUnchanged, shaderBytesModified, capturedGameTexturePayloads, originalLiveSamplerStateKnown, allOutputsFinite, gpuCreated;
            public int dispatchCount; public FileIdentity shader; public DispatchInput dispatch; public OracleReflection reflection;
            public OracleConstant[] actualConstantBuffers; public OracleTexture[] actualSrvTextures;
            public OracleUav[] actualUavOutputs; public OracleSampler[] actualSamplers; public OracleOutput[] outputs;
        }
        [Serializable] sealed class BuildIdentity { public bool calibrationPassed; public FileIdentity[] files; }
        [Serializable] sealed class OracleCalibrationCheck { public string format; public bool passed; public int texelsChecked, mismatches; public double maximumAbsoluteError; }
        [Serializable] sealed class OracleCalibration
        {
            public string schema, executionIdentity; public bool passed, originalComputeShaderExecuted, decoderKnownBitPatternsPassed;
            public OracleCalibrationCheck[] checks;
        }
#pragma warning restore 0649

        [Serializable] sealed class Failure
        {
            public int x, y, channel; public string actual, expected, absoluteError, allowance;
        }
        [Serializable] sealed class ConstantBindingObservation { public string name, sha256; public int slot, bytes, count, stride, offset; }
        [Serializable] sealed class TextureBindingObservation
        {
            public string name, sha256, graphicsFormat, filterMode, wrapMode; public int slot, width, height, mipCount, anisoLevel;
            public float mipMapBias;
        }
        [Serializable] sealed class Observation
        {
            public string name, kernel, coverage, format, error;
            public string originalInputSha256, originalReportSha256, expectedRawSha256, expectedDecodedSha256;
            public string actualRaw, actualRawSha256, actualDecoded, actualDecodedSha256, componentCsv;
            public int width, height, components, rawBytes, dispatchX, dispatchY, dispatchZ;
            public int comparedComponents, failedComponents, nonfiniteComponents, mismatchedRawTexels;
            public double maximumAbsoluteError;
            public bool passed, originalEvidenceVerified, rawExactlyEqual, readbackDone, readbackError, comparatorNegativeControlsPassed;
            public int readbackWidth, readbackHeight, readbackDepth, readbackLayerCount, readbackLayerDataSize;
            public string samplerBoundary = "Controlled texture-owned Trilinear/Clamp, anisotropy0, explicit SampleLevel0; original live sampler descriptor unknown";
            public string actualUavGraphicsFormat;
            public List<ConstantBindingObservation> constantBindings = new List<ConstantBindingObservation>();
            public List<TextureBindingObservation> textureBindings = new List<TextureBindingObservation>();
            public List<Failure> failures = new List<Failure>();
        }
        [Serializable] sealed class CalibrationObservation
        {
            public string format, raw, sha256; public int width, height, checkedComponents, failures;
            public bool passed; public string rowOrder = "Every component checked at [y*width+x]; fixed x-fast-y0-first; no flip or transpose";
        }
        [Serializable] sealed class FormatCapabilityObservation
        {
            public string format, graphicsFormat; public bool sample, render, loadStore;
        }
        [Serializable] sealed class PackedUploadObservation
        {
            public string name, inputSha256, readback, readbackSha256, graphicsFormat, error;
            public int width, height, bytes, mismatchedBytes; public bool passed;
            public string boundary = "Raw uint buffer decoded to exact float values in a separate helper, stored in the actual R11 UAV, then byte-verified before this same R11 resource is bound as SRV; no FP32 texture substitution";
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-bloom-checks-v1", startedUtc, completedUtc, unity, api, device, colorSpace, output, error;
            public string manifest, manifestSha256, productionCompute, productionComputeSha256, oracleDllSha256;
            public string rowOrder = "x-fast-y0-first-no-transform";
            public string boundary = "Six isolated controlled-input original DXBC compute comparisons. No captured texture pixels, original live sampler descriptor, pyramid resize policy, full-chain, exposure producer or original game-frame acceptance.";
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance;
            public bool packedR11MustMatch = true, passed, calibrationPassed, originalEvidenceVerified;
            public int formalDispatches, calibrationDispatches, packedUploadDispatches, expectedPackedUploadDispatches = 4;
            public List<CalibrationObservation> calibration = new List<CalibrationObservation>();
            public List<FormatCapabilityObservation> formatCapabilities = new List<FormatCapabilityObservation>();
            public List<PackedUploadObservation> packedUploads = new List<PackedUploadObservation>();
            public List<Observation> cases = new List<Observation>();
            public List<string> compilerMessages = new List<string>();
        }

        static Report report;
        static string output;
        static ComputeShader transportCompute;

        [MenuItem("HoShader/Endfield/Validate original native Bloom compute controls")]
        public static void Run()
        {
            report = new Report { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName, colorSpace = QualitySettings.activeColorSpace.ToString() };
            output = null; string temporaryAssets = null; bool oldAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                var args = Environment.GetCommandLineArgs();
                report.manifest = Path.GetFullPath(Argument(args, "-endfieldNativeBloomManifest"));
                string requestedOutput = Path.GetFullPath(Argument(args, "-endfieldNativeBloomOutput"));
                Require(!Directory.Exists(requestedOutput) && !File.Exists(requestedOutput), "Preserve every prior native Bloom result: " + requestedOutput);
                Directory.CreateDirectory(requestedOutput); output = requestedOutput; report.output = output;
                Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Native Bloom requires an actual D3D11 device.");
                Require(QualitySettings.activeColorSpace == ColorSpace.Linear, "Native Bloom checks require Linear color space.");
                Require(SystemInfo.supportsComputeShaders && SystemInfo.supportsAsyncGPUReadback, "Real compute and AsyncGPUReadback support are mandatory.");
                foreach (string format in new[] { FloatFormat, HalfFormat, PackedFormat })
                {
                    GraphicsFormat actual = Format(format); report.formatCapabilities.Add(new FormatCapabilityObservation { format = format, graphicsFormat = actual.ToString(),
                        sample = SystemInfo.IsFormatSupported(actual, GraphicsFormatUsage.Sample), render = SystemInfo.IsFormatSupported(actual, GraphicsFormatUsage.Render),
                        loadStore = SystemInfo.IsFormatSupported(actual, GraphicsFormatUsage.LoadStore) });
                }
                byte[] manifestBytes = File.ReadAllBytes(report.manifest); report.manifestSha256 = Hash(manifestBytes);
                Save("fixture-manifest.json", manifestBytes);
                var manifest = JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(manifestBytes)); ValidateManifest(manifest);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(Package + "/Runtime/Shaders/EndfieldNativeBloom.compute");
                Require(compute != null, "The package Bloom compute shader is unavailable.");
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetDatabase.GetAssetPath(compute));
                Require(package != null && package.name == "com.hoshader.zmd-urp", "Expected the real package compute shader.");
                report.productionCompute = Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldNativeBloom.compute");
                report.productionComputeSha256 = Hash(File.ReadAllBytes(report.productionCompute));
                Require(SamePath(report.productionCompute, manifest.productionCompute.path) && report.productionComputeSha256 == manifest.productionCompute.sha256, "Production compute differs from predeclared fixture identity.");
                ShaderUtil.allowAsyncCompilation = false;
                CheckCompute(compute);
                temporaryAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldNativeBloomChecks"); Directory.CreateDirectory(temporaryAssets);
                string calibrationPath = temporaryAssets + "/Calibration.compute";
                File.WriteAllText(calibrationPath, CalibrationSource); Save("independent-calibration.compute.txt", Encoding.UTF8.GetBytes(CalibrationSource));
                AssetDatabase.ImportAsset(calibrationPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var marker = AssetDatabase.LoadAssetAtPath<ComputeShader>(calibrationPath); Require(marker != null, "Independent compute calibration import failed.");
                transportCompute = marker;
                CheckCompute(marker); Calibrate(marker);
                foreach (var fixture in manifest.cases) Observe(fixture, compute);
                CheckHash(manifest.productionCompute, "Production compute after all dispatches");
                report.originalEvidenceVerified = report.cases.Count == manifest.cases.Length && report.cases.All(r => r.originalEvidenceVerified);
                report.passed = report.calibrationPassed && report.originalEvidenceVerified && report.formalDispatches == manifest.cases.Length && report.cases.All(r => r.passed)
                    && report.packedUploadDispatches == report.expectedPackedUploadDispatches && report.packedUploads.Count == report.expectedPackedUploadDispatches && report.packedUploads.All(r => r.passed);
            }
            catch (Exception error) { report.error = error.ToString(); report.passed = false; Debug.LogException(error); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                transportCompute = null;
                try { if (temporaryAssets != null && Directory.Exists(temporaryAssets)) Require(AssetDatabase.DeleteAsset(temporaryAssets), "Temporary calibration asset cleanup failed."); }
                catch (Exception error) { report.passed = false; report.error = (report.error ?? "") + "\nCleanup: " + error; }
                report.completedUtc = DateTime.UtcNow.ToString("O");
                if (output != null) File.WriteAllText(Path.Combine(output, "native-bloom-checks.json"), JsonUtility.ToJson(report, true));
                Debug.Log("ENDFIELD_NATIVE_BLOOM " + (report.passed ? "PASS " : "FAIL ") + output);
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static void ValidateManifest(Manifest f)
        {
            Require(f != null && f.schema == "endfield-native-bloom-fixtures-v1" && f.cases?.Length == 6, "Require the six predeclared isolated Bloom controls.");
            Require(!f.originalGameFrame && !f.originalLiveSamplerStateKnown && !string.IsNullOrWhiteSpace(f.boundary), "Invalid scope claim.");
            Require(f.rowOrder == "x-fast-y0-first-no-transform" && f.packedR11MustMatch, "No image fit, row normalization or relaxed packed storage comparison is permitted.");
            Require(BitsEqual(f.absoluteTolerance, AbsoluteTolerance) && BitsEqual(f.relativeTolerance, RelativeTolerance), "Fixed 2e-5 absolute/relative tolerance changed.");
            foreach (var id in new[] { f.runner, f.runnerAssembly, f.buildIdentity, f.runnerCalibrationReport, f.productionCompute }) CheckHash(id, "Pinned tool/input");
            Require(f.runnerAssembly.sha256 == OracleDll, "The independently calibrated oracle managed DLL is not the frozen build."); report.oracleDllSha256 = f.runnerAssembly.sha256;
            var build = JsonUtility.FromJson<BuildIdentity>(File.ReadAllText(f.buildIdentity.path));
            Require(build != null && build.calibrationPassed && build.files != null && build.files.Any(x => SameIdentity(x, f.runnerAssembly)), "Build identity does not pin the calibrated oracle DLL.");
            var calibration = JsonUtility.FromJson<OracleCalibration>(File.ReadAllText(f.runnerCalibrationReport.path));
            Require(calibration != null && calibration.schema == "endfield-native-compute-calibration-v1" && calibration.passed
                && !calibration.originalComputeShaderExecuted && calibration.executionIdentity == "SelfCompiledControlledCalibrationCS" && calibration.decoderKnownBitPatternsPassed
                && calibration.checks?.Length == 3 && calibration.checks.All(x => x.passed && x.mismatches == 0 && x.maximumAbsoluteError == 0 && x.texelsChecked == 117), "Original oracle hardware calibration is incomplete.");
            Require(f.cases.All(x => x != null && SafeName(x.name)) && f.cases.Select(x => x.name).Distinct(StringComparer.Ordinal).Count() == 6, "Unsafe/duplicate case names.");
            foreach (string kernel in Kernels)
            {
                var rows = f.cases.Where(x => x.kernel == kernel).ToArray(); Require(rows.Length == 2, "Require two independent controls for each original kernel.");
                Require(rows.Count(x => x.output != null && x.output.width == 16 && x.output.height == 8 && x.output.format == FloatFormat) == 1
                    && rows.Count(x => x.output != null && x.output.width == 13 && x.output.height == 9 && x.output.format == PackedFormat) == 1, "Require the fixed even-FP32/odd-R11 controls for each kernel.");
            }
            DecoderSelfCheck();
        }

        static void Observe(Fixture f, ComputeShader compute)
        {
            var row = new Observation { name = f.name, kernel = f.kernel, coverage = f.coverage };
            report.cases.Add(row);
            var buffers = new List<ComputeBuffer>(); var textures = new List<Texture>(); RenderTexture target = null;
            try
            {
                ValidateOriginal(f); row.originalEvidenceVerified = true;
                row.originalInputSha256 = f.originalInput.sha256; row.originalReportSha256 = f.originalReport.sha256;
                row.expectedRawSha256 = f.expectedRaw.sha256; row.expectedDecodedSha256 = f.expectedDecoded.sha256;
                row.format = f.output.format; row.width = f.output.width; row.height = f.output.height; row.components = Components(row.format);
                row.dispatchX = f.dispatch.x; row.dispatchY = f.dispatch.y; row.dispatchZ = f.dispatch.z;
                int kernel = compute.FindKernel(f.kernel); compute.GetKernelThreadGroupSizes(kernel, out uint gx, out uint gy, out uint gz);
                Require(gx == 8 && gy == 8 && gz == 1, "Production thread-group layout changed.");
                foreach (var cb in f.constants)
                {
                    byte[] raw = ReadHashed(cb, "CB payload"); Require(raw.Length == cb.bytes && raw.Length % 16 == 0, "Malformed raw constant payload.");
                    var words = new uint[raw.Length / 4]; Buffer.BlockCopy(raw, 0, words, 0, raw.Length);
                    var buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); buffers.Add(buffer); buffer.SetData(words);
                    compute.SetConstantBuffer(cb.name, buffer, 0, raw.Length); Save(f.name + "-b" + cb.slot + ".raw", raw);
                    row.constantBindings.Add(new ConstantBindingObservation { name = cb.name, slot = cb.slot, sha256 = Hash(raw), bytes = raw.Length, count = buffer.count, stride = buffer.stride, offset = 0 });
                }
                foreach (var input in f.textures)
                {
                    byte[] raw = ReadHashed(input, "SRV payload"); var texture = Load(input, raw, f.name + "-t" + input.slot); textures.Add(texture); compute.SetTexture(kernel, input.name, texture);
                    Save(f.name + "-t" + input.slot + ".raw", raw);
                    row.textureBindings.Add(new TextureBindingObservation { name = input.name, slot = input.slot, sha256 = Hash(raw), width = texture.width, height = texture.height,
                        graphicsFormat = texture.graphicsFormat.ToString(), filterMode = texture.filterMode.ToString(), wrapMode = texture.wrapMode.ToString(), mipCount = texture.mipmapCount,
                        anisoLevel = texture.anisoLevel, mipMapBias = texture.mipMapBias });
                }
                target = Target(f.output.width, f.output.height, f.output.format); Initialize(target);
                row.actualUavGraphicsFormat = target.graphicsFormat.ToString();
                compute.SetTexture(kernel, "_OutputTexture", target); compute.Dispatch(kernel, f.dispatch.x, f.dispatch.y, f.dispatch.z); report.formalDispatches++;
                byte[] actualRaw = Readback(target, row); row.rawBytes = actualRaw.Length;
                row.actualRaw = Save(f.name + "-async-readback.raw", actualRaw); row.actualRawSha256 = Hash(actualRaw);
                byte[] expectedRaw = ReadHashed(f.expectedRaw, "Original stored output"); Save(f.name + "-original-expected.raw", expectedRaw);
                byte[] expectedDecoded = ReadHashed(f.expectedDecoded, "Original decoded diagnostic");
                float[] expected = Decode(expectedRaw, f.output.format), declaredDecoded = Floats(expectedDecoded), actual = Decode(actualRaw, f.output.format);
                Require(expected.Length == declaredDecoded.Length && expected.Zip(declaredDecoded, BitsEqual).All(x => x), "Original raw pixels and oracle decoded diagnostic disagree.");
                byte[] actualDecoded = FloatBytes(actual); row.actualDecoded = Save(f.name + "-async-decoded-f32.raw", actualDecoded); row.actualDecodedSha256 = Hash(actualDecoded);
                row.rawExactlyEqual = actualRaw.SequenceEqual(expectedRaw); row.comparedComponents = expected.Length;
                Require(actual.Length == expected.Length, "Async readback extent changed.");
                row.comparatorNegativeControlsPassed = !Within(float.NaN, expected[0]) && !Within(expected[0] + Math.Max(0.001f, Math.Abs(expected[0]) * 0.01f), expected[0]);
                var csv = new StringBuilder("x,y,channel,expected,actual,absoluteError,allowance,pass\n");
                for (int i = 0; i < actual.Length; i++)
                {
                    float a = actual[i], e = expected[i]; bool finite = float.IsFinite(a) && float.IsFinite(e);
                    double error = finite ? Math.Abs((double)a - e) : double.MaxValue, allowance = AbsoluteTolerance + RelativeTolerance * Math.Abs((double)e);
                    bool pass = Within(a, e); row.maximumAbsoluteError = Math.Max(row.maximumAbsoluteError, error);
                    if (!finite) row.nonfiniteComponents++;
                    if (!pass)
                    {
                        row.failedComponents++;
                        if (row.failures.Count < 64) row.failures.Add(new Failure { x = i / row.components % row.width, y = i / row.components / row.width, channel = i % row.components,
                            actual = Number(a), expected = Number(e), absoluteError = Number(error), allowance = Number(allowance) });
                    }
                    csv.Append(i / row.components % row.width).Append(',').Append(i / row.components / row.width).Append(',').Append(i % row.components).Append(',')
                        .Append(Number(e)).Append(',').Append(Number(a)).Append(',').Append(Number(error)).Append(',').Append(Number(allowance)).Append(',').Append(pass ? "true\n" : "false\n");
                }
                int bpp = BytesPerPixel(row.format);
                for (int pixel = 0; pixel < row.width * row.height; pixel++)
                    if (Enumerable.Range(0, bpp).Any(b => actualRaw[pixel * bpp + b] != expectedRaw[pixel * bpp + b])) row.mismatchedRawTexels++;
                if (row.format == PackedFormat)
                {
                    var mutation = (byte[])expectedRaw.Clone(); mutation[0] ^= 1;
                    row.comparatorNegativeControlsPassed &= !mutation.SequenceEqual(expectedRaw);
                }
                row.componentCsv = Save(f.name + "-all-components.csv", Encoding.UTF8.GetBytes(csv.ToString()));
                row.passed = row.comparatorNegativeControlsPassed && row.failedComponents == 0 && row.nonfiniteComponents == 0
                    && (row.format != PackedFormat || row.rawExactlyEqual);
                CheckCompute(compute);
            }
            catch (Exception error) { row.error = error.ToString(); row.passed = false; Debug.LogException(error); }
            finally
            {
                foreach (var buffer in buffers) buffer.Dispose(); foreach (var texture in textures) ReleaseTexture(texture);
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (output != null) File.WriteAllText(Path.Combine(output, f.name + "-comparison.json"), JsonUtility.ToJson(row, true));
            }
        }

        static void ValidateOriginal(Fixture f)
        {
            int program = Array.IndexOf(Kernels, f.kernel); Require(program >= 0 && !string.IsNullOrWhiteSpace(f.coverage) && !string.IsNullOrWhiteSpace(f.boundary), "Missing original kernel identity/coverage.");
            Require(f.shader != null && f.shader.sha256 == OriginalPrograms[program], "Wrong original compute program.");
            foreach (var id in new[] { f.shader, f.originalInput, f.originalReport, f.expectedRaw, f.expectedDecoded }) CheckHash(id, "Original evidence");
            Require(f.output != null && f.output.slot == 0 && f.output.initialization == "NaN" && (f.output.format == FloatFormat || f.output.format == PackedFormat), "Unknown UAV contract.");
            Require(f.dispatch != null && f.dispatch.x == f.output.width / 8 + 1 && f.dispatch.y == f.output.height / 8 + 1 && f.dispatch.z == 1
                && f.threadGroup != null && f.threadGroup.SequenceEqual(new[] { 8, 8, 1 }), "Original dispatch or group changed.");
            string[] names = program == 2 ? new[] { "_InputLowTexture", "_InputHighTexture" } : new[] { "_InputTexture" };
            int[] cbSizes = program == 0 ? new[] { 448, 32 } : program == 1 ? new[] { 16 } : new[] { 48 };
            Require(f.constants?.Length == cbSizes.Length && f.textures?.Length == names.Length && f.samplers?.Length == 1
                && f.samplers[0].slot == 0 && f.samplers[0].state == "LinearClamp", "Original closed resource/sampler set changed.");
            for (int i = 0; i < cbSizes.Length; i++)
            {
                var cb = f.constants[i]; Require(cb != null && cb.slot == i && cb.name == "CB" + i + "UBO" && cb.bytes == cbSizes[i], "Original CB slot/name/extent changed.");
                Require(ReadHashed(cb, "Original CB").Length == cb.bytes, "Original CB payload size changed.");
            }
            for (int i = 0; i < names.Length; i++)
            {
                var t = f.textures[i]; Require(t != null && t.slot == i && t.name == names[i] && t.width > 0 && t.height > 0
                    && t.rowPitch == checked(t.width * BytesPerPixel(t.format)) && t.bytes == checked(t.rowPitch * t.height), "Original tightly packed SRV slot/name/extent changed.");
                Require(ReadHashed(t, "Original SRV").Length == t.bytes, "Original SRV payload size changed.");
            }
            float[] texelSize = Floats(ReadHashed(f.constants[program == 0 ? 1 : 0], "Texel CB")); int texelOffset = program == 2 ? 8 : 0;
            Require(texelSize[texelOffset] == f.output.width && texelSize[texelOffset + 1] == f.output.height, "Texel CB output extent mismatch.");
            if (program == 2) Require(BitsEqual(texelSize[0], 0.7699999809265137f) && BitsEqual(texelSize[1], f.output.format == PackedFormat ? 1f : 0f), "The two upsample branch controls changed.");
            var input = JsonUtility.FromJson<OracleInput>(File.ReadAllText(f.originalInput.path));
            Require(input != null && input.schema == "endfield-native-compute-input-v1" && input.label == f.name && !string.IsNullOrWhiteSpace(input.provenance)
                && SameIdentity(input.shader, f.shader) && SameDispatch(input.dispatch, f.dispatch), "Original oracle input identity changed.");
            Require(input.constants?.Length == f.constants.Length && input.textures?.Length == f.textures.Length && input.samplers?.Length == 1 && input.outputs?.Length == 1, "Original oracle input binding count changed.");
            for (int i = 0; i < f.constants.Length; i++) Require(input.constants[i].slot == i && SameIdentity(input.constants[i], f.constants[i]), "Oracle CB payload differs from Unity input.");
            for (int i = 0; i < f.textures.Length; i++) Require(SameTexture(input.textures[i], f.textures[i]), "Oracle SRV differs from Unity input.");
            Require(input.samplers[0].slot == 0 && input.samplers[0].state == "LinearClamp" && SameOutput(input.outputs[0], f.output), "Original oracle sampler/UAV differs.");
            var r = JsonUtility.FromJson<OracleReport>(File.ReadAllText(f.originalReport.path));
            Require(r != null && r.schema == "endfield-native-compute-replay-v1" && r.passed && r.executionSucceeded && r.originalComputeShaderUnchanged && !r.shaderBytesModified
                && !r.capturedGameTexturePayloads && !r.originalLiveSamplerStateKnown && r.allOutputsFinite && r.gpuCreated && r.driverType == "Hardware"
                && r.dispatchCount == 1 && r.executionIdentity == "CallerIdentifiedOriginalDXBCWithSHA256" && string.IsNullOrEmpty(r.error), "Original oracle did not execute the unchanged original shader successfully.");
            Require(SamePath(r.input, f.originalInput.path) && r.inputSha256 == f.originalInput.sha256 && SameIdentity(r.shader, f.shader) && SameDispatch(r.dispatch, f.dispatch), "Original report input/program/dispatch mismatch.");
            Require(r.reflection != null && r.reflection.threadsX == 8 && r.reflection.threadsY == 8 && r.reflection.threadsZ == 1 && r.reflection.threadsPerGroup == 64, "Original thread-group evidence changed.");
            Require(r.actualConstantBuffers?.Length == f.constants.Length && r.actualSrvTextures?.Length == f.textures.Length && r.actualSamplers?.Length == 1 && r.actualUavOutputs?.Length == 1 && r.outputs?.Length == 1, "Original actual binding evidence is incomplete.");
            foreach (var cb in f.constants) Require(r.actualConstantBuffers.Count(x => x.slot == cb.slot && SamePath(x.path, cb.path) && x.sha256 == cb.sha256 && x.bytes == cb.bytes && x.byteWidth == cb.bytes) == 1, "Original actual CB differs.");
            foreach (var t in f.textures) Require(r.actualSrvTextures.Count(x => x.slot == t.slot && SamePath(x.path, t.path) && x.sha256 == t.sha256 && x.bytes == t.bytes && x.uploadRowPitch == t.rowPitch && SameResource(x.resource, t.width, t.height, t.format)) == 1, "Original actual SRV differs.");
            var s = r.actualSamplers[0]; Require(s.slot == 0 && s.state == "LinearClamp" && s.filter == "MinMagMipLinear" && s.addressU == "Clamp" && s.addressV == "Clamp" && s.addressW == "Clamp" && !s.originalLiveStateKnown, "Original controlled sampler descriptor changed.");
            Require(r.actualUavOutputs[0].slot == 0 && r.actualUavOutputs[0].initialization == "NaN" && SameResource(r.actualUavOutputs[0].resource, f.output.width, f.output.height, f.output.format), "Original actual UAV differs.");
            var e = r.outputs[0]; Require(e.slot == 0 && e.width == f.output.width && e.height == f.output.height && e.format == f.output.format && e.components == Components(e.format)
                && e.nonfiniteComponents == 0 && e.rawBytes == checked(e.width * e.height * BytesPerPixel(e.format))
                && SamePath(e.rawPath, f.expectedRaw.path) && e.rawSha256 == f.expectedRaw.sha256 && SamePath(e.decodedPath, f.expectedDecoded.path) && e.decodedSha256 == f.expectedDecoded.sha256, "Original expected output is not the actual oracle output.");
            Require(SamePath(Path.Combine(input.output, "compute-replay-report.json"), f.originalReport.path), "Original output directory differs from the input manifest.");
        }

        static void Calibrate(ComputeShader marker)
        {
            const int width = 13, height = 9; int kernel = marker.FindKernel("Calibrate");
            foreach (string format in new[] { FloatFormat, HalfFormat, PackedFormat })
            {
                RenderTexture target = null; Texture texture = null;
                var row = new CalibrationObservation { format = format, width = width, height = height }; report.calibration.Add(row);
                try
                {
                    byte[] inputRaw = CalibrationInputBytes(width, height, format); Save("calibration-input-" + format + ".raw", inputRaw);
                    texture = Load(new TextureInput { width = width, height = height, rowPitch = width * BytesPerPixel(format), bytes = inputRaw.Length, format = format }, inputRaw, "calibration-input-" + format);
                    marker.SetTexture(kernel, "_CalibrationInput", texture);
                    target = Target(width, height, format); Initialize(target); marker.SetTexture(kernel, "_CalibrationOutput", target);
                    marker.Dispatch(kernel, 2, 3, 1); report.calibrationDispatches++;
                    byte[] raw = Readback(target, null); row.raw = Save("calibration-" + format + ".raw", raw); row.sha256 = Hash(raw); float[] actual = Decode(raw, format);
                    int components = Components(format); row.checkedComponents = width * height * components;
                    for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) for (int c = 0; c < components; c++)
                    {
                        float expected = c == 0 ? x + 1 : c == 1 ? y + 1 : c == 2 ? x + 2 * y + 1 : 1;
                        float value = actual[(y * width + x) * components + c];
                        if (!float.IsFinite(value) || Math.Abs(value - expected) > (c == 3 ? 0.0005 : 0)) row.failures++;
                    }
                    row.passed = row.failures == 0;
                }
                finally { if (target != null) { target.Release(); Object.DestroyImmediate(target); } ReleaseTexture(texture); }
            }
            report.calibrationPassed = report.calibration.Count == 3 && report.calibration.All(x => x.passed);
            Require(report.calibrationPassed, "Independent SV_DispatchThreadID calibration failed at fixed [y*width+x] positions. Do not fit or flip the formal results.");
        }

        static byte[] CalibrationInputBytes(int width, int height, string format)
        {
            var raw = new byte[width * height * BytesPerPixel(format)];
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                int[] known = { x + 1, y + 1, (x + y) % 4 + 1, 1 }; int at = (y * width + x) * BytesPerPixel(format);
                if (format == FloatFormat) for (int c = 0; c < 4; c++) Buffer.BlockCopy(BitConverter.GetBytes((float)known[c]), 0, raw, at + c * 4, 4);
                else if (format == HalfFormat) for (int c = 0; c < 4; c++) Buffer.BlockCopy(BitConverter.GetBytes((ushort)EncodeExactInteger(known[c], 10)), 0, raw, at + c * 2, 2);
                else
                {
                    uint packed = EncodeExactInteger(known[0], 6) | (EncodeExactInteger(known[1], 6) << 11) | (EncodeExactInteger(known[2], 5) << 22);
                    Buffer.BlockCopy(BitConverter.GetBytes(packed), 0, raw, at, 4);
                }
            }
            return raw;
        }
        static uint EncodeExactInteger(int value, int mantissaBits)
        {
            Require(value >= 1 && value <= 31, "Calibration storage encoder only accepts exact small positive integers.");
            int exponent = 0; while ((1 << (exponent + 1)) <= value) exponent++;
            return ((uint)(exponent + 15) << mantissaBits) | (uint)((value - (1 << exponent)) << (mantissaBits - exponent));
        }

        static Texture Load(TextureInput input, byte[] raw, string diagnosticName)
        {
            Require(raw.Length == checked(input.rowPitch * input.height) && input.rowPitch == input.width * BytesPerPixel(input.format), "Only explicit tightly packed SRV upload is accepted.");
            // This Unity version reports R11 unsupported for Texture2D Sample
            // creation even though native R11 render/UAV resources may support
            // sampling. Never replace its real SRV with an RGBAFloat texture.
            if (input.format == PackedFormat) return UploadPackedR11(input, raw, diagnosticName);
            var format = Format(input.format); Require(SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample), "SRV format unsupported: " + input.format);
            var texture = new Texture2D(input.width, input.height, format, TextureCreationFlags.None) { hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0, mipMapBias = 0 };
            try { texture.LoadRawTextureData(raw); texture.Apply(false, false); Require(texture.graphicsFormat == format && texture.mipmapCount == 1, "SRV format/mip substitution is forbidden."); return texture; }
            catch { Object.DestroyImmediate(texture); throw; }
        }
        static Texture UploadPackedR11(TextureInput input, byte[] raw, string diagnosticName)
        {
            Require(transportCompute != null && SafeName(diagnosticName), "Independent raw R11 upload helper is unavailable.");
            var row = new PackedUploadObservation { name = diagnosticName, width = input.width, height = input.height, bytes = raw.Length, inputSha256 = Hash(raw) };
            report.packedUploads.Add(row); RenderTexture texture = null; ComputeBuffer buffer = null;
            try
            {
                texture = Target(input.width, input.height, PackedFormat); row.graphicsFormat = texture.graphicsFormat.ToString();
                var words = new uint[raw.Length / 4]; Buffer.BlockCopy(raw, 0, words, 0, raw.Length);
                buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Structured); buffer.SetData(words);
                int kernel = transportCompute.FindKernel("UploadPackedR11");
                transportCompute.SetInts("_UploadSize", input.width, input.height);
                transportCompute.SetBuffer(kernel, "_PackedInput", buffer); transportCompute.SetTexture(kernel, "_PackedUpload", texture);
                transportCompute.Dispatch(kernel, (input.width + 7) / 8, (input.height + 7) / 8, 1); report.packedUploadDispatches++;
                byte[] actual = Readback(texture, null); row.readback = Save(diagnosticName + "-r11-upload-readback.raw", actual); row.readbackSha256 = Hash(actual);
                Require(actual.Length == raw.Length, "Raw R11 upload readback extent changed.");
                for (int i = 0; i < raw.Length; i++) if (raw[i] != actual[i]) row.mismatchedBytes++;
                row.passed = row.mismatchedBytes == 0;
                Require(row.passed, "Raw R11 upload changed packed storage bits; preserve failed bytes, never use an approximate decoded SRV.");
                return texture;
            }
            catch (Exception error) { row.error = error.ToString(); ReleaseTexture(texture); throw; }
            finally { if (buffer != null) buffer.Dispose(); }
        }
        static void ReleaseTexture(Texture texture) { if (texture == null) return; if (texture is RenderTexture target) target.Release(); Object.DestroyImmediate(texture); }
        static RenderTexture Target(int width, int height, string format)
        {
            var graphicsFormat = Format(format); Require(SystemInfo.IsFormatSupported(graphicsFormat, GraphicsFormatUsage.LoadStore), "UAV format unsupported: " + format);
            var descriptor = new RenderTextureDescriptor(width, height) { graphicsFormat = graphicsFormat, depthBufferBits = 0, msaaSamples = 1,
                volumeDepth = 1, dimension = TextureDimension.Tex2D, enableRandomWrite = true, useMipMap = false, autoGenerateMips = false, mipCount = 1, sRGB = false };
            var target = new RenderTexture(descriptor) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0, mipMapBias = 0 };
            try { Require(target.Create() && target.graphicsFormat == graphicsFormat && !target.sRGB && target.enableRandomWrite && target.antiAliasing == 1, "Exact linear UAV creation failed."); return target; }
            catch { target.Release(); Object.DestroyImmediate(target); throw; }
        }
        static void Initialize(RenderTexture target)
        {
            using (var commands = new CommandBuffer { name = "Initialize native Bloom controlled UAV" })
            { commands.SetRenderTarget(target); commands.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN)); Graphics.ExecuteCommandBuffer(commands); }
        }
        static byte[] Readback(RenderTexture target, Observation row)
        {
            // No requested destination format: preserve actual storage bytes.
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion();
            if (row != null)
            {
                row.readbackDone = request.done; row.readbackError = request.hasError; row.readbackWidth = request.width; row.readbackHeight = request.height;
                row.readbackDepth = request.depth; row.readbackLayerCount = request.layerCount; row.readbackLayerDataSize = request.layerDataSize;
            }
            Require(request.done && !request.hasError && request.width == target.width && request.height == target.height && request.depth == 1 && request.layerCount == 1, "Async raw GPU readback failed or changed dimensions.");
            byte[] raw = request.GetData<byte>(0).ToArray(); int bytes = checked(target.width * target.height * (int)GraphicsFormatUtility.GetBlockSize(target.graphicsFormat));
            Require(raw.Length == bytes && request.layerDataSize == bytes, "Async raw readback has unexpected storage length/row padding."); return raw;
        }
        static float[] Decode(byte[] raw, string format)
        {
            if (format == FloatFormat) return Floats(raw);
            int bytes = BytesPerPixel(format); Require(raw.Length % bytes == 0, "Incomplete packed output.");
            var values = new float[raw.Length / bytes * Components(format)];
            if (format == HalfFormat)
            {
                for (int i = 0; i < values.Length; i++) { uint bits = BitConverter.ToUInt16(raw, i * 2); values[i] = UnsignedFloat(bits & 32767u, 10) * ((bits & 32768u) == 0 ? 1 : -1); }
            }
            else for (int i = 0; i < raw.Length / 4; i++)
            {
                uint bits = BitConverter.ToUInt32(raw, i * 4); values[i * 3] = UnsignedFloat(bits & 2047u, 6);
                values[i * 3 + 1] = UnsignedFloat((bits >> 11) & 2047u, 6); values[i * 3 + 2] = UnsignedFloat((bits >> 22) & 1023u, 5);
            }
            return values;
        }
        static float UnsignedFloat(uint bits, int mantissaBits)
        {
            uint mantissa = bits & ((1u << mantissaBits) - 1), exponent = bits >> mantissaBits;
            if (exponent == 0) return (float)(mantissa * Math.Pow(2, -14 - mantissaBits));
            if (exponent == 31) return mantissa == 0 ? float.PositiveInfinity : float.NaN;
            return (float)((1 + (double)mantissa / (1u << mantissaBits)) * Math.Pow(2, (int)exponent - 15));
        }
        static void DecoderSelfCheck()
        {
            foreach (int bits in new[] { 5, 6, 10 })
                Require(UnsignedFloat(0, bits) == 0 && UnsignedFloat(15u << bits, bits) == 1 && UnsignedFloat(1, bits) == (float)Math.Pow(2, -14 - bits)
                    && float.IsPositiveInfinity(UnsignedFloat(31u << bits, bits)) && float.IsNaN(UnsignedFloat((31u << bits) | 1u, bits)), "Independent storage decoder known-pattern check failed.");
        }
        static GraphicsFormat Format(string format) => format == FloatFormat ? GraphicsFormat.R32G32B32A32_SFloat : format == HalfFormat ? GraphicsFormat.R16G16B16A16_SFloat : format == PackedFormat ? GraphicsFormat.B10G11R11_UFloatPack32 : throw new InvalidDataException("Unsupported explicit format: " + format);
        static int BytesPerPixel(string format) => format == FloatFormat ? 16 : format == HalfFormat ? 8 : format == PackedFormat ? 4 : throw new InvalidDataException("Unsupported raw format.");
        static int Components(string format) => format == PackedFormat ? 3 : 4;
        static bool SameTexture(TextureInput a, TextureInput b) => a != null && b != null && a.slot == b.slot && SameIdentity(a, b) && a.format == b.format && a.width == b.width && a.height == b.height && a.rowPitch == b.rowPitch;
        static bool SameOutput(OutputInput a, OutputInput b) => a != null && b != null && a.slot == b.slot && a.width == b.width && a.height == b.height && a.format == b.format && a.initialization == b.initialization;
        static bool SameResource(ResourceDescription a, int width, int height, string format) => a != null && a.width == width && a.height == height && a.format == format && a.mipLevels == 1 && a.arraySize == 1 && a.samples == 1;
        static bool SameDispatch(DispatchInput a, DispatchInput b) => a != null && b != null && a.x == b.x && a.y == b.y && a.z == b.z;
        static bool SameIdentity(FileIdentity a, FileIdentity b) => a != null && b != null && SamePath(a.path, b.path) && a.sha256 == b.sha256;
        static bool SamePath(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        static bool Within(float actual, float expected) => float.IsFinite(actual) && float.IsFinite(expected) && Math.Abs((double)actual - expected) <= AbsoluteTolerance + RelativeTolerance * Math.Abs((double)expected);
        static bool BitsEqual(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);
        static bool SafeName(string value) => !string.IsNullOrWhiteSpace(value) && value == Path.GetFileName(value) && value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        static void CheckCompute(ComputeShader shader)
        {
            var messages = ShaderUtil.GetComputeShaderMessages(shader); foreach (var message in messages) report.compilerMessages.Add(message.severity + ":" + message.file + ":" + message.line + ":" + message.message);
            Require(!messages.Any(x => x.severity.ToString() == "Error"), "Compute shader compilation failed: " + shader.name);
        }
        static string Argument(string[] args, string flag) { int at = Array.IndexOf(args, flag); Require(at >= 0 && at + 1 < args.Length && !string.IsNullOrWhiteSpace(args[at + 1]), "Missing " + flag); return args[at + 1]; }
        static byte[] ReadHashed(FileIdentity identity, string label) { Require(identity != null && Path.IsPathRooted(identity.path ?? "") && identity.sha256?.Length == 64, label + " lacks an absolute path/SHA256."); byte[] raw = File.ReadAllBytes(identity.path); Require(Hash(raw) == identity.sha256, label + " SHA256 changed."); return raw; }
        static void CheckHash(FileIdentity identity, string label) { ReadHashed(identity, label); }
        static float[] Floats(byte[] raw) { Require(raw.Length % 4 == 0, "Incomplete float32 bytes."); var values = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, values, 0, raw.Length); return values; }
        static byte[] FloatBytes(float[] values) { var raw = new byte[values.Length * 4]; Buffer.BlockCopy(values, 0, raw, 0, raw.Length); return raw; }
        static string Save(string name, byte[] raw) { Require(SafeName(name), "Unsafe diagnostic name."); string path = Path.Combine(output, name); Require(!File.Exists(path), "Preserve diagnostic: " + path); File.WriteAllBytes(path, raw); return path; }
        static string Hash(byte[] raw) { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(raw)).Replace("-", ""); }
        static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
        static void Require(bool value, string message) { if (!value) throw new InvalidDataException(message); }

        const string CalibrationSource = @"// Independent controlled transport calibration; no recovered game code.
#pragma kernel Calibrate
#pragma kernel UploadPackedR11
#pragma only_renderers d3d11
Texture2D<float4> _CalibrationInput;
SamplerState sampler_CalibrationInput;
RWTexture2D<float4> _CalibrationOutput;
[numthreads(8,4,1)]
void Calibrate(uint3 id : SV_DispatchThreadID)
{
    if(id.x>=13 || id.y>=9) return;
    float4 known=float4(id.x+1,id.y+1,(id.x+id.y)%4+1,1);
    float4 loaded=_CalibrationInput.Load(int3(id.xy,0));
    float4 sampled=_CalibrationInput.SampleLevel(sampler_CalibrationInput,(float2(id.xy)+0.5)/float2(13,9),0);
    float loadError=dot(abs(loaded.rgb-known.rgb),float3(1,1,1));
    float sampleError=dot(abs(sampled.rgb-known.rgb),float3(1,1,1));
    float sampleFailure=sampleError>0.0005 ? 1.0 : 0.0;
    _CalibrationOutput[id.xy]=float4(float3(id.x+1,id.y+1,id.x+2*id.y+1)+(loadError+sampleFailure)*float3(1,2,4),1+loadError+sampleError);
}
// Independent transport only: no Bloom filtering, resampling or color transfer.
// Repacking must survive an exact raw-byte readback before SRV consumption.
StructuredBuffer<uint> _PackedInput;
RWTexture2D<float3> _PackedUpload;
int2 _UploadSize;
float DecodeUnsignedPacked(uint value, uint mantissaBits)
{
    uint mantissa=value & ((1u<<mantissaBits)-1u), exponent=value>>mantissaBits;
    if(exponent==0u) return float(mantissa)*asfloat((127u-14u-mantissaBits)<<23u);
    if(exponent==31u) return asfloat(0x7f800000u | (mantissa<<(23u-mantissaBits)));
    return asfloat(((exponent+112u)<<23u) | (mantissa<<(23u-mantissaBits)));
}
[numthreads(8,8,1)]
void UploadPackedR11(uint3 id : SV_DispatchThreadID)
{
    if(id.x>=uint(_UploadSize.x) || id.y>=uint(_UploadSize.y)) return;
    uint value=_PackedInput[id.y*uint(_UploadSize.x)+id.x];
    _PackedUpload[id.xy]=float3(DecodeUnsignedPacked(value&2047u,6u),DecodeUnsignedPacked((value>>11u)&2047u,6u),DecodeUnsignedPacked((value>>22u)&1023u,5u));
}";
    }
}
