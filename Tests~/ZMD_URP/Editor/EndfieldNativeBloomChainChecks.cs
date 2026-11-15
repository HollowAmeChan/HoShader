using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// <summary>Full explicit Bloom chain and original352 controls; not original game-frame acceptance.</summary>
    public static class EndfieldNativeBloomChainChecks
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const string Packed = "R11G11B10_Float", Half = "R16G16B16A16_Float", Float = "R32G32B32A32_Float";
        const string SpecSha = "E647E71BF8F3E89874285F0A273FDD29FE935033B5BDDA7FDF962B6FB0F35EB1";
        const string ComputeExe = "BA71EC2A7A73793DB8BE94C58CC8853980818DC11B0BE04026421E5D3E03AF9E";
        const string ComputeDll = "F9153B2FF697B049B38BF9BDB0EED41644566513113AA7A3AE9653D25EA7FF14";
        const string PixelExe = "3F790BCC6B6212549F27B4A99CFAB81513F486D8437AA3986224962411CDFB11";
        const string PixelDll = "CE034775D876E9B8642BB572354444CCCFA7468634D7BE450D9F0E883131F12C";
        const string PixelSha = "AB47BE6896022308B646557F6AC329DD1D6AB9750E3DDDE0A4497091EC6B7F49";
        const string VertexSha = "A8C084C37EBA0ECC78F26D984A2B8C658F8D743002048C84431807D9DEE0CE4E";
        const string LegacyComputeSha = "65670B94E6C75EBA98659FDFFBD8E5159F04F784BC47C59609E955A6644B5F42";
        const string PreciseComputeSha = "796A4FEFD473E65F432F885AC28856A9654E5FD1BB2FEC57755008D175E33898";
        const string PrecisionProofSha = "079A733F0D3F894097406D18984044C1B69269F19393D0FCF746ECFCA9DBDF1A";
        const float AbsoluteTolerance = 2e-5f, RelativeTolerance = 2e-5f;
        static readonly string[] OriginalCompute = {
            "39388F8E94375515FE28888AE11B9263B485141BD7ACBD90540265D42C70B9A7",
            "13D9669C80934A2EA22EE30509CBEB06A3B04AF0EC947A10F6C0C343B02EBDAB",
            "9FCA13C52E51E35DA8A52533228E82B78D151C2C0EE3A5C3F689EA8D2933C3E4" };
        static readonly string[] Kernels = { "KPrefilterHighQuality", "KDownsample", "KUpsampleHighQuality" };
        static readonly int[] Widths = {1280,640,320,160,80,40,20,10,5,10,20,40,80,160,320,640,1280};
        static readonly int[] Heights = {800,400,200,100,50,25,13,6,3,6,13,25,50,100,200,400,800};
        static readonly int[] GroupsX = {161,81,41,21,11,6,3,2,1,2,3,6,11,21,41,81,161};
        static readonly int[] GroupsY = {101,51,26,13,7,4,2,1,1,1,2,4,7,13,26,51,101};

#pragma warning disable 0649
        [Serializable] class FileId { public string path, sha256; }
        [Serializable] sealed class ConstantFile : FileId
        {
            public int bytes, slot, windowBytes, physicalByteOffset; public string stage, capturedWindowSha256;
            public FileId window, physicalSource;
        }
        [Serializable] sealed class TextureFile : FileId { public int width, height, bytes, rowPitch; public string format; }
        [Serializable] sealed class Sampler { public int slot; public string state; }
        [Serializable] sealed class Stage
        {
            public int index, @event, width, height, dispatchX, dispatchY, dispatchZ, input0, input1;
            public string label, kernel; public FileId program; public ConstantFile constant0, constant1;
        }
        [Serializable] sealed class LutCandidate { public string name; public bool activeWinnerObserved; public TextureFile lut; }
        [Serializable] sealed class ConsumerSpec
        {
            public int @event, input0, input1; public string capturedTargetFormat, comparisonTargetFormat;
            public FileId pixelProgram, vertexProgram; public ConstantFile constant0, constant1, vertexConstant0; public LutCandidate[] lutCandidates;
        }
        [Serializable] sealed class Spec
        {
            public string schema, boundary, frameName, sourceFormat, outputFormat, rowOrder;
            public int sourceWidth, sourceHeight, sourceInput, unusedInput;
            public bool originalGameFrame, originalLiveSamplerStateKnown, environmentWinnerObserved;
            public FileId captureAudit, captureLog; public Sampler controlledSampler; public Stage[] stages; public ConsumerSpec consumer;
        }
        [Serializable] sealed class StageFixture { public int index; public string label; public FileId originalInput, originalReport, expectedRaw, expectedDecoded; public TextureFile output; }
        [Serializable] sealed class ConsumerFixture { public string candidate; public TextureFile lut; public FileId originalInput, originalReport, expectedRaw; }
        [Serializable] sealed class SourceOrigin { public FileId originalRaw, report; }
        [Serializable] sealed class Manifest
        {
            public string schema, boundary, stageTransfer, rowOrder; public float absoluteTolerance, relativeTolerance;
            public bool originalGameFrame, originalLiveSamplerStateKnown, environmentWinnerObserved, packedR11MustMatch;
            public FileId spec, preparationScript, computeRunner, computeRunnerAssembly, computeBuildIdentity, computeCalibration, computeBuildSourceSnapshot, originalFixtureManifest, previousFixtureManifest, precisionEditProof,
                pixelRunner, pixelRunnerAssembly, pixelRunnerProvenance, productionCompute, productionGraph, productionPost, productionPostCore;
            public TextureFile source; public SourceOrigin sourceOrigin; public StageFixture[] stages; public ConsumerFixture[] consumers;
        }
        [Serializable] sealed class SourceReport
        {
            public string schema; public bool passed, originalGameFrame, sourceFilesUnchanged, cameraRestored, halfReadbackRowsTopDown, halfRowCalibrationPassed;
            public int nonfiniteComponents; public TextureFile source;
        }
        [Serializable] sealed class Dispatch { public int x, y, z; }
        [Serializable] sealed class InputConstant : FileId { public int slot; public string stage, rawPath; public float[] values; }
        [Serializable] sealed class InputTexture : FileId { public int slot, width, height, depth, rowPitch; public string format; }
        [Serializable] sealed class InputOutput { public int slot, width, height; public string format, initialization; }
        [Serializable] sealed class ComputeInput
        {
            public string schema, label, output; public FileId shader; public InputConstant[] constants; public InputTexture[] textures;
            public Sampler[] samplers; public InputOutput[] outputs; public Dispatch dispatch;
        }
        [Serializable] sealed class Resource { public int width, height, mipLevels, arraySize, samples; public string format; }
        [Serializable] sealed class ActualComputeConstant : FileId { public int slot, bytes, byteWidth; }
        [Serializable] sealed class ActualComputeTexture : FileId { public int slot, bytes, uploadRowPitch; public Resource resource; }
        [Serializable] sealed class ActualComputeUav { public int slot; public string initialization; public Resource resource; }
        [Serializable] sealed class ActualComputeSampler { public int slot; public string state, filter, addressU, addressV, addressW; public bool originalLiveStateKnown; }
        [Serializable] sealed class ComputeReflection { public int threadsX, threadsY, threadsZ; public string bindingSource; }
        [Serializable] sealed class ComputeOutput
        {
            public int slot, width, height, components, rawBytes, nonfiniteComponents; public string format, rawPath, rawSha256, decodedPath, decodedSha256;
        }
        [Serializable] sealed class ComputeReport
        {
            public string schema, input, inputSha256, executionIdentity, error; public FileId shader;
            public bool passed, executionSucceeded, originalComputeShaderUnchanged, shaderBytesModified, capturedGameTexturePayloads, originalLiveSamplerStateKnown;
            public int dispatchCount; public Dispatch dispatch; public ComputeReflection reflection;
            public ActualComputeConstant[] actualConstantBuffers; public ActualComputeTexture[] actualSrvTextures;
            public ActualComputeUav[] actualUavOutputs; public ActualComputeSampler[] actualSamplers; public ComputeOutput[] outputs;
        }
        [Serializable] sealed class PixelInput
        {
            public string pixelShader, pixelSha256, vertexShader, vertexSha256, pixelHlsl, vertexHlsl, targetFormat;
            public int width, height, renderTargets; public InputConstant[] constants; public InputTexture[] textures; public Sampler[] samplers;
        }
        [Serializable] sealed class ExecutedShader : FileId { public bool original; }
        [Serializable] sealed class PixelConstant { public int Slot, bytes; public string Stage, sha256; }
        [Serializable] sealed class PixelResource { public int Slot, Width, Height, Depth, RowPitch, bytes; public string type, Path, format, sha256; }
        [Serializable] sealed class PixelSampler { public int Slot; public string State, filter, addressU, addressV, addressW; }
        [Serializable] sealed class PixelTarget { public int index, width, height, nonfiniteComponents; public string path, sha256, format; }
        [Serializable] sealed class PixelRasterizer { public string cullMode, fillMode, primitiveTopology; public int vertexCount; }
        [Serializable] sealed class PixelReport
        {
            public string schema, input, inputSha256, error; public bool passed, originalPixelShaderUnchanged, varyingSignatureValidated, explicitSamplerLayout;
            public int drawCount; public ExecutedShader pixelShader, vertexShader; public PixelConstant[] constants; public PixelResource[] resources;
            public PixelSampler[] samplers, samplerDescriptions; public PixelTarget[] renderTargets; public PixelRasterizer rasterizer;
        }
        [Serializable] sealed class BuildIdentity { public bool calibrationPassed; public FileId[] files; }
        [Serializable] sealed class HistoricalBuildFile { public string relative, origin; public FileId original, snapshot; }
        [Serializable] sealed class HistoricalBuildMap
        {
            public string schema, gitRepository, gitCommit, boundary;
            public FileId originalBuildIdentity, snapshotPreparationScript, firstFailedUnityReport; public HistoricalBuildFile[] entries;
        }
        [Serializable] sealed class PrecisionEditProof
        {
            public string schema, originalStoreStatement, preciseStoreStatement, boundary; public bool sourceInverseExactlyRestoresBaseline;
            public FileId preparationScript, previousChainManifest, previousSixCaseManifest, precisionProbeReport, independentProbeAudit,
                baselineSource, precisionCloneSource, currentProductionCompute, priorNumericalFailure;
        }
        [Serializable] sealed class PrecisionProbeSummary
        {
            public string schema, manifestSha256, baselineSourceSha256, preciseCloneSourceSha256;
            public bool passed, calibrationPassed, originalEvidenceVerified, productionSourceUnchanged, baselineReproduced, preciseR11BitExact, preciseFP32BitExact;
            public int formalDispatches, calibrationDispatches, uploadDispatches;
        }
        [Serializable] sealed class OracleCalibrationCheck { public string format; public bool passed; public int texelsChecked, mismatches; public double maximumAbsoluteError; }
        [Serializable] sealed class OracleCalibration
        {
            public string schema, executionIdentity; public bool passed, originalComputeShaderExecuted, decoderKnownBitPatternsPassed;
            public OracleCalibrationCheck[] checks;
        }
#pragma warning restore 0649

        [Serializable] sealed class Calibration
        {
            public string name, graphicsFormat, actualRaw, actualSha256; public int width, height, components, failures;
            public bool passed; public string rowOrder = "x-fast-y0-first-no-transform";
        }
        [Serializable] sealed class Comparison
        {
            public string name, kind, format, expectedSha256, actualRaw, actualSha256, differenceRaw, differenceSha256, xorRaw, xorSha256, firstDifferencesCsv;
            public int width, height, components, comparedComponents, changedComponents, failedComponents, nonfiniteComponents, mismatchedRawBytes, mismatchedRawTexels;
            public double maximumAbsoluteError, maximumAlphaError;
            public bool passed, rawExactlyEqual, readbackDone, readbackError;
            public int readbackWidth, readbackHeight, readbackDepth, readbackLayerCount, readbackLayerDataSize;
        }
        [Serializable] sealed class Result
        {
            public string schema = "endfield-native-bloom-chain-checks-v1", startedUtc, completedUtc, unity, api, device, colorSpace, output, error;
            public string manifest, manifestSha256, specSha256, sourceSha256, graphSha256, computeSha256, postSha256, postCoreSha256, precisionProofSha256;
            public string boundary = "Explicit captured 17-stage contract on shared current-camera FP16 pixels, not original game pixels. Controlled LinearClamp; active LUT winner and original sampler unknown. Both original352 controls use FP32 comparison targets.";
            public string rowOrder = "x-fast-y0-first-no-transform";
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance;
            public bool packedR11MustMatch = true, passed, calibrationPassed, originalEvidenceVerified, packageFilesUnchanged, sourceOriginVerified, precisionEditVerified;
            public int formalDispatches, formalDraws, calibrationDispatches, calibrationDraws, verifiedTextureUploads;
            public List<Calibration> calibrations = new List<Calibration>();
            public List<Comparison> stages = new List<Comparison>(), consumers = new List<Comparison>();
            public List<string> compilerMessages = new List<string>();
        }

        static Result result;
        static string output;

        [MenuItem("HoShader/Endfield/Validate original native Bloom full chain and352")]
        public static void Run()
        {
            result = new Result { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName, colorSpace = QualitySettings.activeColorSpace.ToString() };
            output = null; string temporaryAssets = null; bool oldAsync = ShaderUtil.allowAsyncCompilation;
            Shader markerShader = null; Material markerMaterial = null, consumerMaterial = null;
            Texture2D source = null; EndfieldNativeBloomGraph graph = null;
            try
            {
                var args = Environment.GetCommandLineArgs();
                result.manifest = Path.GetFullPath(Argument(args, "-endfieldNativeBloomChainManifest"));
                string destination = Path.GetFullPath(Argument(args, "-endfieldNativeBloomChainOutput"));
                Require(!Directory.Exists(destination) && !File.Exists(destination), "Preserve all earlier chain results: " + destination);
                Directory.CreateDirectory(destination); output = destination; result.output = output;
                Require(BitConverter.IsLittleEndian && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Require actual little-endian D3D11.");
                Require(QualitySettings.activeColorSpace == ColorSpace.Linear && SystemInfo.supportsComputeShaders && SystemInfo.supportsAsyncGPUReadback, "Require Linear compute and AsyncGPUReadback.");
                byte[] manifestBytes = File.ReadAllBytes(result.manifest); result.manifestSha256 = Hash(manifestBytes); Save("fixture-manifest.json", manifestBytes);
                var manifest = JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(manifestBytes));
                var spec = ValidateManifest(manifest); result.originalEvidenceVerified = true;
                ShaderUtil.allowAsyncCompilation = false;
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(Package + "/Runtime/Shaders/EndfieldNativeBloom.compute");
                var post = AssetDatabase.LoadAssetAtPath<Shader>(Package + "/Runtime/Shaders/EndfieldNativePost.shader");
                Require(compute != null && post != null && post.isSupported, "Real package Bloom compute and352 shader are required.");
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetDatabase.GetAssetPath(compute));
                Require(package != null && package.name == "com.hoshader.zmd-urp", "Expected the real package asset.");
                CheckPackage(manifest, package.resolvedPath); CheckCompute(compute);
                consumerMaterial = new Material(post) { hideFlags = HideFlags.HideAndDontSave };
                Require(consumerMaterial.FindPass("EncodedOutput352BloomVignette") == 1, "Require exact352 pass1.");
                ShaderUtil.CompilePass(consumerMaterial, 1, true); CheckShader(post);

                DecoderSelfCheck();
                temporaryAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldNativeBloomChainChecks"); Directory.CreateDirectory(temporaryAssets);
                string calibrationPath = temporaryAssets + "/IndependentTransport.compute";
                File.WriteAllText(calibrationPath, ComputeMarker); Save("independent-transport.compute.txt", Encoding.UTF8.GetBytes(ComputeMarker));
                AssetDatabase.ImportAsset(calibrationPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var markerCompute = AssetDatabase.LoadAssetAtPath<ComputeShader>(calibrationPath); Require(markerCompute != null, "R11 marker import failed."); CheckCompute(markerCompute);
                CalibrateR11(markerCompute);
                markerShader = ShaderUtil.CreateShaderAsset(PixelMarker, false); markerShader.hideFlags = HideFlags.HideAndDontSave;
                markerMaterial = new Material(markerShader) { hideFlags = HideFlags.HideAndDontSave };
                ShaderUtil.CompilePass(markerMaterial, 0, true); CheckShader(markerShader);
                CalibrateRaster(markerMaterial);
                result.calibrationPassed = result.calibrations.Count == 2 && result.calibrations.All(x => x.passed);
                Require(result.calibrationPassed, "Fixed row-order transport calibration failed.");

                source = LoadHalf(manifest.source, "source-half-upload");
                var nativeStages = spec.stages.Select(s => new EndfieldNativeBloomGraph.Stage {
                    label = s.label, kernel = s.kernel, width = s.width, height = s.height,
                    dispatchX = s.dispatchX, dispatchY = s.dispatchY, dispatchZ = s.dispatchZ,
                    input0 = s.input0, input1 = s.input1, constant0 = Read(s.constant0, "Stage b0"),
                    constant1 = s.constant1 == null ? null : Read(s.constant1, "Stage b1") }).ToArray();
                graph = new EndfieldNativeBloomGraph(compute, spec.sourceWidth, spec.sourceHeight, nativeStages);
                Require(graph.Outputs.Count == 17 && ReferenceEquals(graph.Output, graph.Outputs[16]), "Graph must expose all17 actual intermediates and final output.");
                using (var command = new CommandBuffer { name = "Explicit original Bloom17-stage chain comparison" })
                { graph.Record(command, source); Graphics.ExecuteCommandBuffer(command); result.formalDispatches = 17; }
                for (int index = 0; index < 17; index++)
                {
                    var stage = spec.stages[index]; var fixture = manifest.stages[index]; var target = graph.Outputs[index];
                    Require(target != null && target.IsCreated() && target.graphicsFormat == GraphicsFormat.B10G11R11_UFloatPack32
                        && !target.sRGB && target.width == stage.width && target.height == stage.height && target.antiAliasing == 1 && !target.useMipMap, "Graph substituted an intermediate format/extent.");
                    var observation = NewComparison("stage" + index.ToString("D2") + "-" + stage.label, "R11-stage", Packed, stage.width, stage.height, fixture.expectedRaw.sha256);
                    result.stages.Add(observation);
                    byte[] actual = Readback(target, observation); var expected = Read(fixture.expectedRaw, "Original R11 output");
                    Compare(observation, actual, expected, true);
                }
                foreach (var fixture in manifest.consumers)
                {
                    Texture2D lut = null; RenderTexture target = null;
                    try
                    {
                        lut = LoadHalf(fixture.lut, "lut-half-upload-" + fixture.candidate);
                        BindConsumer(consumerMaterial, spec.consumer, source, graph.Output, lut);
                        target = MakeTarget(2560, 1600, GraphicsFormat.R32G32B32A32_SFloat, false, "Original352 chain " + fixture.candidate);
                        Draw(consumerMaterial, 1, target); result.formalDraws++;
                        var observation = NewComparison("consumer-" + fixture.candidate, "original352-FP32", Float, 2560, 1600, fixture.expectedRaw.sha256);
                        result.consumers.Add(observation); Compare(observation, Readback(target, observation), Read(fixture.expectedRaw, "Original352 output"), false);
                    }
                    finally { if (target != null) { target.Release(); Object.DestroyImmediate(target); } if (lut != null) Object.DestroyImmediate(lut); }
                }
                CheckPackage(manifest, package.resolvedPath); result.packageFilesUnchanged = true;
                result.passed = result.originalEvidenceVerified && result.sourceOriginVerified && result.calibrationPassed && result.packageFilesUnchanged
                    && result.formalDispatches == 17 && result.formalDraws == 2 && result.verifiedTextureUploads == 3
                    && result.stages.Count == 17 && result.stages.All(x => x.passed) && result.consumers.Count == 2 && result.consumers.All(x => x.passed);
            }
            catch (Exception error) { result.error = error.ToString(); result.passed = false; Debug.LogException(error); }
            finally
            {
                graph?.Dispose(); if (source != null) Object.DestroyImmediate(source);
                if (consumerMaterial != null) Object.DestroyImmediate(consumerMaterial); if (markerMaterial != null) Object.DestroyImmediate(markerMaterial); if (markerShader != null) Object.DestroyImmediate(markerShader);
                ShaderUtil.allowAsyncCompilation = oldAsync;
                try { if (temporaryAssets != null && Directory.Exists(temporaryAssets)) Require(AssetDatabase.DeleteAsset(temporaryAssets), "Temporary calibration cleanup failed."); }
                catch (Exception error) { result.passed = false; result.error = (result.error ?? "") + "\nCleanup: " + error; }
                result.completedUtc = DateTime.UtcNow.ToString("O");
                if (output != null) File.WriteAllText(Path.Combine(output, "native-bloom-chain-checks.json"), JsonUtility.ToJson(result, true));
                Debug.Log("ENDFIELD_NATIVE_BLOOM_CHAIN " + (result.passed ? "PASS " : "FAIL ") + output);
                if (Application.isBatchMode) EditorApplication.Exit(result.passed ? 0 : 1);
            }
        }

        static Spec ValidateManifest(Manifest manifest)
        {
            Require(manifest != null && manifest.schema == "endfield-native-bloom-chain-fixtures-v1" && manifest.stages?.Length == 17 && manifest.consumers?.Length == 2, "Require17 original-stage and2 original352 controls.");
            Require(!manifest.originalGameFrame && !manifest.originalLiveSamplerStateKnown && !manifest.environmentWinnerObserved && manifest.packedR11MustMatch
                && manifest.stageTransfer == "ByteExactReadbackUploadSameR11Format" && manifest.rowOrder == "x-fast-y0-first-no-transform", "Incorrect scope/storage/row-order claim.");
            Require(BitsEqual(manifest.absoluteTolerance, AbsoluteTolerance) && BitsEqual(manifest.relativeTolerance, RelativeTolerance), "Fixed2e-5 tolerance must not change.");
            Require(manifest.spec != null && manifest.spec.sha256 == SpecSha, "The independently frozen captured spec changed.");
            var spec = JsonUtility.FromJson<Spec>(Encoding.UTF8.GetString(Read(manifest.spec, "Captured spec"))); result.specSha256 = manifest.spec.sha256;
            Save("captured-spec.json", Read(manifest.spec, "Captured spec"));
            Require(spec.schema == "endfield-native-bloom-chain-spec-v1" && spec.stages?.Length == 17 && spec.sourceWidth == 2560 && spec.sourceHeight == 1600
                && spec.sourceInput == EndfieldNativeBloomGraph.SourceInput && spec.unusedInput == EndfieldNativeBloomGraph.UnusedInput
                && spec.sourceFormat == Half && spec.outputFormat == Packed && spec.rowOrder == "x-fast-y0-first-no-transform"
                && !spec.originalGameFrame && !spec.originalLiveSamplerStateKnown && !spec.environmentWinnerObserved, "Explicit captured contract differs.");
            Check(spec.captureAudit, "Captured binding authority"); Check(spec.captureLog, "Captured original log");
            foreach (var id in new[] { manifest.preparationScript, manifest.computeRunner, manifest.computeRunnerAssembly, manifest.computeBuildIdentity,
                manifest.computeCalibration, manifest.pixelRunner, manifest.pixelRunnerAssembly, manifest.pixelRunnerProvenance }) Check(id, "Independent oracle identity");
            Require(manifest.computeRunner.sha256 == ComputeExe && manifest.computeRunnerAssembly.sha256 == ComputeDll
                && manifest.pixelRunner.sha256 == PixelExe && manifest.pixelRunnerAssembly.sha256 == PixelDll, "Pinned oracle executable/assembly identity changed.");
            var build = JsonUtility.FromJson<BuildIdentity>(File.ReadAllText(manifest.computeBuildIdentity.path));
            Require(build.calibrationPassed && build.files != null && build.files.Any(f => SameId(f, manifest.computeRunnerAssembly)), "Compute build identity does not pin the calibrated assembly.");
            ValidateHistoricalBuild(manifest, build);
            ValidatePrecisionEdit(manifest);
            var calibration = JsonUtility.FromJson<OracleCalibration>(File.ReadAllText(manifest.computeCalibration.path));
            Require(calibration.schema == "endfield-native-compute-calibration-v1" && calibration.passed && !calibration.originalComputeShaderExecuted
                && calibration.executionIdentity == "SelfCompiledControlledCalibrationCS" && calibration.decoderKnownBitPatternsPassed
                && calibration.checks?.Length == 3 && calibration.checks.All(c => c.passed && c.mismatches == 0 && c.maximumAbsoluteError == 0 && c.texelsChecked == 117), "Original oracle calibration failed.");
            Require(SamplerIsControlled(spec.controlledSampler), "Explicit controlled sampler absent.");
            CheckTexture(manifest.source, 2560, 1600, Half); result.sourceSha256 = manifest.source.sha256;
            Check(manifest.sourceOrigin.originalRaw, "Source origin raw"); Check(manifest.sourceOrigin.report, "Source preparation report");
            var sourceReport = JsonUtility.FromJson<SourceReport>(File.ReadAllText(manifest.sourceOrigin.report.path));
            Require(sourceReport.schema == "endfield-native-bloom-chain-source-v1" && sourceReport.passed && !sourceReport.originalGameFrame
                && sourceReport.sourceFilesUnchanged && sourceReport.cameraRestored && sourceReport.halfReadbackRowsTopDown && sourceReport.halfRowCalibrationPassed && sourceReport.nonfiniteComponents == 0
                && SameId(sourceReport.source, manifest.sourceOrigin.originalRaw) && sourceReport.source.sha256 == manifest.source.sha256
                && manifest.sourceOrigin.originalRaw.sha256 == manifest.source.sha256, "The current-camera half source lacks valid immutable preparation/row calibration.");
            CheckTexture(sourceReport.source, 2560, 1600, Half); result.sourceOriginVerified = true;
            for (int i = 0; i < 17; i++)
            {
                var stage = spec.stages[i]; var fixture = manifest.stages[i];
                Require(stage != null && fixture != null && stage.index == i && fixture.index == i && stage.@event == 120 + i
                    && stage.label == (i < 9 ? "D" + i : "U" + (16-i)) && fixture.label == stage.label
                    && stage.width == Widths[i] && stage.height == Heights[i] && stage.dispatchX == GroupsX[i] && stage.dispatchY == GroupsY[i] && stage.dispatchZ == 1
                    && stage.input0 == (i == 0 ? -1 : i-1) && stage.input1 == (i < 9 ? -2 : 16-i), "Fixed captured graph stage differs: " + i);
                int variant = i == 0 ? 0 : i < 9 ? 1 : 2;
                Require(stage.kernel == Kernels[variant] && stage.program.sha256 == OriginalCompute[variant], "Original stage/kernel identity mismatch."); Check(stage.program, "Original compute DXBC");
                CheckConstant(stage.constant0, i == 0 ? 448 : i < 9 ? 16 : 48, "CS", 0);
                if (i == 0) CheckConstant(stage.constant1, 32, "CS", 1);
                else
                {
                    // The already SHA-pinned JSON contains an explicit null at
                    // each fixed stage1..16. JsonUtility can materialize that as
                    // an empty serializable-class instance. Reject any content
                    // before restoring the authoritative null for Graph.Select.
                    // A malformed {} or missing key changes SpecSha and cannot
                    // reach this normalization under another JSON document.
                    Require(EmptyOptionalConstant(stage.constant1), "Unexpected second CB.");
                    stage.constant1 = null;
                }
                ValidateOriginalCompute(manifest, stage, fixture);
            }
            var consumer = spec.consumer;
            Require(consumer != null && consumer.@event == 140 && consumer.input0 == -1 && consumer.input1 == 16
                && consumer.capturedTargetFormat == "R8G8B8A8_UNORM" && consumer.comparisonTargetFormat == Float
                && consumer.pixelProgram.sha256 == PixelSha && consumer.vertexProgram.sha256 == VertexSha && consumer.lutCandidates?.Length == 2, "Captured352 contract differs.");
            Check(consumer.pixelProgram, "Original352 PS"); Check(consumer.vertexProgram, "Original VS");
            CheckConstant(consumer.constant0, 448, "PS", 0); CheckConstant(consumer.constant1, 464, "PS", 1); CheckConstant(consumer.vertexConstant0, 32, "VS", 0);
            Require(manifest.consumers.Select(c => c.candidate).Distinct(StringComparer.Ordinal).Count() == 2, "Duplicated LUT candidate.");
            foreach (var fixture in manifest.consumers)
            {
                Require(SafeName(fixture.candidate), "Unsafe candidate label.");
                var candidate = consumer.lutCandidates.Single(c => c.name == fixture.candidate);
                Require(!candidate.activeWinnerObserved && candidate.lut.sha256 == fixture.lut.sha256, "Original candidate LUT identity changed.");
                CheckTexture(candidate.lut, 1024, 32, Half); CheckTexture(fixture.lut, 1024, 32, Half);
                ValidateOriginalPixel(manifest, spec, fixture);
            }
            return spec;
        }

        static void ValidateHistoricalBuild(Manifest manifest, BuildIdentity build)
        {
            // Original build identity paths describe the historical source. The live
            // worktree is now developing R16 support and is not that binary's source.
            // Require a complete, exact-hash historical mapping, never silently omit
            // the source checks or reinterpret the new source as the frozen build.
            Check(manifest.originalFixtureManifest, "Original immutable fixture manifest");
            var original = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifest.originalFixtureManifest.path));
            Require(original != null && original.schema == manifest.schema && SameId(original.computeBuildIdentity, manifest.computeBuildIdentity)
                && SameId(original.computeRunner, manifest.computeRunner) && SameId(original.computeRunnerAssembly, manifest.computeRunnerAssembly)
                && SameId(original.spec, manifest.spec) && SameId(original.source, manifest.source), "Historical mapping must retain the original fixture/tool/input identities.");
            var map = JsonUtility.FromJson<HistoricalBuildMap>(Encoding.UTF8.GetString(Read(manifest.computeBuildSourceSnapshot, "Historical oracle source map")));
            Require(map != null && map.schema == "endfield-native-compute-historical-build-snapshot-v1"
                && map.gitCommit == "cfba4222463f873eed184b8205976820e19d10ad" && SameId(map.originalBuildIdentity, manifest.computeBuildIdentity)
                && map.entries != null && map.entries.Length == build.files.Length && map.entries.Length == 13
                && !string.IsNullOrWhiteSpace(map.boundary), "Historical source snapshot must map every original build file.");
            Check(map.snapshotPreparationScript, "Historical snapshot preparation script");
            Require(map.firstFailedUnityReport != null && map.firstFailedUnityReport.sha256 == "19D309F3D36E930D1324F639509FDBDABEBEFCBEC8B430DB5FC4DC757DACD69F", "Preserve the original pre-dispatch provenance failure.");
            var first = JsonUtility.FromJson<Result>(Encoding.UTF8.GetString(Read(map.firstFailedUnityReport, "First preserved Unity failure")));
            Require(!first.passed && first.formalDispatches == 0 && first.formalDraws == 0 && first.error != null
                && first.error.Contains("Frozen compute oracle build file SHA256 changed"), "Historical repair must preserve the actual zero-dispatch failure.");
            Require(map.entries.Select(e => e.original.path).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 13
                && map.entries.Select(e => e.snapshot.path).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 13, "Historical source mapping duplicates or drops a file.");
            string directory = Path.GetDirectoryName(manifest.computeBuildSourceSnapshot.path);
            foreach (var file in build.files)
            {
                var entry = map.entries.Single(e => SameId(e.original, file));
                Require(!string.IsNullOrWhiteSpace(entry.relative) && !Path.IsPathRooted(entry.relative) && !entry.relative.Split('/', '\\').Contains("..")
                    && SamePath(entry.snapshot.path, Path.Combine(directory, entry.relative)) && entry.snapshot.sha256 == file.sha256,
                    "Historical snapshot path or exact original SHA256 differs.");
                bool binary = entry.relative.StartsWith("bin/", StringComparison.Ordinal);
                Require(entry.origin == (binary ? "ByteIdenticalRetainedBinary" : "UnmodifiedGitBlob"), "Historical file provenance is not explicitly declared.");
                Check(entry.snapshot, "Byte-identical historical oracle build file");
            }
        }

        static void CheckConstant(ConstantFile c, int bytes, string stage, int slot)
        {
            Require(c != null && c.bytes == bytes && c.stage == stage && c.slot == slot && bytes % 16 == 0 && c.windowBytes >= bytes && c.physicalByteOffset >= 0, "Captured constant prefix layout changed.");
            var prefix = Read(c, "Captured constant prefix"); var window = Read(c.window, "Captured allocator window");
            var physical = Read(c.physicalSource, "Captured physical CB payload");
            Require(prefix.Length == bytes && window.Length == c.windowBytes && c.capturedWindowSha256 == c.window.sha256
                && (long)c.physicalByteOffset + window.Length <= physical.Length, "Captured constant physical extent changed.");
            for (int i = 0; i < window.Length; i++) Require(physical[c.physicalByteOffset + i] == window[i], "Captured allocator window differs from physical source.");
            for (int i = 0; i < prefix.Length; i++) Require(prefix[i] == window[i], "Captured CB prefix was reconstructed/changed.");
        }
        static bool EmptyOptionalConstant(ConstantFile c) => c == null || EmptyFile(c) && c.bytes == 0 && c.slot == 0 && c.windowBytes == 0
            && c.physicalByteOffset == 0 && string.IsNullOrEmpty(c.stage) && string.IsNullOrEmpty(c.capturedWindowSha256) && EmptyFile(c.window) && EmptyFile(c.physicalSource);
        static bool EmptyFile(FileId file) => file == null || string.IsNullOrEmpty(file.path) && string.IsNullOrEmpty(file.sha256);

        static void ValidatePrecisionEdit(Manifest manifest)
        {
            if (manifest.productionCompute.sha256 == LegacyComputeSha)
            {
                Require(EmptyFile(manifest.precisionEditProof) && EmptyFile(manifest.previousFixtureManifest), "Legacy baseline cannot claim an unverified precision amendment.");
                return;
            }
            Require(manifest.productionCompute.sha256 == PreciseComputeSha && manifest.precisionEditProof != null && manifest.precisionEditProof.sha256 == PrecisionProofSha,
                "Only the isolated-GPU-proven exact output-only precision edit is authorized by this fixture.");
            var proof = JsonUtility.FromJson<PrecisionEditProof>(Encoding.UTF8.GetString(Read(manifest.precisionEditProof, "Output-only precision proof")));
            Require(proof != null && proof.schema == "endfield-native-bloom-output-precision-edit-proof-v1" && proof.sourceInverseExactlyRestoresBaseline
                && !string.IsNullOrWhiteSpace(proof.boundary) && SameId(proof.currentProductionCompute, manifest.productionCompute)
                && SameId(proof.previousChainManifest, manifest.previousFixtureManifest), "Precision amendment provenance differs.");
            foreach (var id in new[] {proof.preparationScript,proof.previousChainManifest,proof.previousSixCaseManifest,proof.precisionProbeReport,
                proof.independentProbeAudit,proof.baselineSource,proof.precisionCloneSource,proof.currentProductionCompute,proof.priorNumericalFailure}) Check(id, "Precision proof evidence");
            Require(proof.baselineSource.sha256 == LegacyComputeSha && proof.precisionCloneSource.sha256 == PreciseComputeSha,
                "Precision proof did not retain both historical source identities.");
            byte[] preciseBytes = Read(proof.precisionCloneSource, "Proven precise clone");
            Require(Hash(Read(manifest.productionCompute, "Current production compute")) == Hash(preciseBytes), "Production must exactly equal the GPU-proven temporary clone.");
            string precise = Encoding.UTF8.GetString(preciseBytes), baseline = Encoding.UTF8.GetString(Read(proof.baselineSource, "Historical precision baseline"));
            Require(!string.IsNullOrEmpty(proof.preciseStoreStatement) && !string.IsNullOrEmpty(proof.originalStoreStatement)
                && precise.Split(new[] {proof.preciseStoreStatement}, StringSplitOptions.None).Length == 2
                && precise.Replace(proof.preciseStoreStatement,proof.originalStoreStatement) == baseline,
                "Precision edit must reverse exactly to the historical source, preserving every arithmetic expression.");
            var probe = JsonUtility.FromJson<PrecisionProbeSummary>(File.ReadAllText(proof.precisionProbeReport.path));
            Require(probe.schema == "endfield-native-bloom-precision-probe-v1" && probe.passed && probe.calibrationPassed && probe.originalEvidenceVerified
                && probe.productionSourceUnchanged && probe.baselineReproduced && probe.preciseR11BitExact && probe.preciseFP32BitExact
                && probe.formalDispatches == 4 && probe.calibrationDispatches == 2 && probe.uploadDispatches == 2
                && probe.manifestSha256 == "61CC1208BA565799DD4F2A05D79443606393E5C9AB90B9CA36D7F134A4212CAE"
                && probe.baselineSourceSha256 == LegacyComputeSha && probe.preciseCloneSourceSha256 == PreciseComputeSha, "Isolated actual-input precision GPU proof failed.");
            var previous = JsonUtility.FromJson<Manifest>(File.ReadAllText(proof.previousChainManifest.path));
            Require(previous.productionCompute.sha256 == LegacyComputeSha && SameId(previous.spec,manifest.spec) && SameId(previous.source,manifest.source)
                && SameId(previous.productionGraph,manifest.productionGraph) && SameId(previous.productionPost,manifest.productionPost) && SameId(previous.productionPostCore,manifest.productionPostCore)
                && SameId(previous.computeRunner,manifest.computeRunner) && SameId(previous.computeRunnerAssembly,manifest.computeRunnerAssembly)
                && SameId(previous.pixelRunner,manifest.pixelRunner) && SameId(previous.pixelRunnerAssembly,manifest.pixelRunnerAssembly)
                && previous.stages?.Length == 17 && previous.consumers?.Length == 2, "Precision amendment changed an unrelated source/resource/tool contract.");
            for (int i = 0; i < 17; i++)
            {
                var a = previous.stages[i]; var b = manifest.stages[i];
                Require(a.index == b.index && a.label == b.label && SameId(a.originalInput,b.originalInput) && SameId(a.originalReport,b.originalReport)
                    && SameId(a.expectedRaw,b.expectedRaw) && SameId(a.expectedDecoded,b.expectedDecoded) && SameId(a.output,b.output), "Precision amendment changed original chain expectations.");
            }
            for (int i = 0; i < 2; i++)
            {
                var a = previous.consumers[i]; var b = manifest.consumers[i];
                Require(a.candidate == b.candidate && SameId(a.lut,b.lut) && SameId(a.originalInput,b.originalInput) && SameId(a.originalReport,b.originalReport) && SameId(a.expectedRaw,b.expectedRaw),
                    "Precision amendment changed an original352 control.");
            }
            result.precisionEditVerified = true; result.precisionProofSha256 = manifest.precisionEditProof.sha256;
        }

        static void ValidateOriginalCompute(Manifest manifest, Stage stage, StageFixture fixture)
        {
            var input = JsonUtility.FromJson<ComputeInput>(Encoding.UTF8.GetString(Read(fixture.originalInput, "Original compute input")));
            var report = JsonUtility.FromJson<ComputeReport>(Encoding.UTF8.GetString(Read(fixture.originalReport, "Original compute report")));
            Require(input != null && input.schema == "endfield-native-compute-input-v1" && SameId(input.shader, stage.program)
                && input.dispatch != null && input.dispatch.x == stage.dispatchX && input.dispatch.y == stage.dispatchY && input.dispatch.z == stage.dispatchZ
                && input.samplers?.Length == 1 && SamplerIsControlled(input.samplers[0]), "Original compute input differs from explicit stage.");
            Require(report != null && report.schema == "endfield-native-compute-replay-v1" && report.passed && report.executionSucceeded
                && report.originalComputeShaderUnchanged && !report.shaderBytesModified && !report.capturedGameTexturePayloads && !report.originalLiveSamplerStateKnown
                && report.executionIdentity == "CallerIdentifiedOriginalDXBCWithSHA256" && report.dispatchCount == 1 && string.IsNullOrEmpty(report.error)
                && SamePath(report.input, fixture.originalInput.path) && report.inputSha256 == fixture.originalInput.sha256 && SameId(report.shader, stage.program), "Original compute execution evidence invalid.");
            Require(report.dispatch != null && report.dispatch.x == stage.dispatchX && report.dispatch.y == stage.dispatchY && report.dispatch.z == stage.dispatchZ
                && report.reflection != null && report.reflection.threadsX == 8 && report.reflection.threadsY == 8 && report.reflection.threadsZ == 1
                && report.reflection.bindingSource == "SHEXDeclarationsViaD3DDisassemble", "Original dispatch/reflection differs.");
            var constants = stage.constant1 == null ? new[] {stage.constant0} : new[] {stage.constant0,stage.constant1};
            Require(input.constants?.Length == constants.Length && report.actualConstantBuffers?.Length == constants.Length, "Original CB binding count differs.");
            foreach (var c in constants)
            {
                var declared = input.constants.Single(v => v.slot == c.slot); var actual = report.actualConstantBuffers.Single(v => v.slot == c.slot);
                Require(SameId(declared, c) && SameId(actual, c) && actual.bytes == c.bytes && actual.byteWidth == c.bytes, "Original constant bytes differ.");
            }
            TextureFile first = stage.input0 == -1 ? manifest.source : manifest.stages[stage.input0].output;
            TextureFile second = stage.input1 < 0 ? null : manifest.stages[stage.input1].output;
            var textures = second == null ? new[] {first} : new[] {first,second};
            Require(input.textures?.Length == textures.Length && report.actualSrvTextures?.Length == textures.Length, "Original SRV arity differs.");
            for (int slot = 0; slot < textures.Length; slot++)
            {
                var expected = textures[slot]; var declared = input.textures.Single(t => t.slot == slot); var actual = report.actualSrvTextures.Single(t => t.slot == slot);
                CheckTexture(expected, expected.width, expected.height, stage.input0 == -1 && slot == 0 ? Half : Packed);
                Require(SameId(declared, expected) && declared.width == expected.width && declared.height == expected.height && declared.rowPitch == expected.rowPitch && declared.format == expected.format
                    && SameId(actual, expected) && actual.bytes == expected.bytes && actual.uploadRowPitch == expected.rowPitch && ResourceMatches(actual.resource, expected.width, expected.height, expected.format), "Original R11 boundary/source SRV differs.");
            }
            Require(report.actualSamplers?.Length == 1, "Original sampler arity differs."); var sampler = report.actualSamplers[0];
            Require(sampler.slot == 0 && sampler.state == "LinearClamp" && sampler.filter == "MinMagMipLinear" && sampler.addressU == "Clamp" && sampler.addressV == "Clamp" && sampler.addressW == "Clamp" && !sampler.originalLiveStateKnown, "Original controlled sampler differs.");
            Require(input.outputs?.Length == 1 && input.outputs[0].slot == 0 && input.outputs[0].initialization == "NaN" && input.outputs[0].width == stage.width && input.outputs[0].height == stage.height && input.outputs[0].format == Packed, "Original UAV request differs.");
            Require(report.actualUavOutputs?.Length == 1 && report.actualUavOutputs[0].slot == 0 && report.actualUavOutputs[0].initialization == "NaN" && ResourceMatches(report.actualUavOutputs[0].resource, stage.width, stage.height, Packed), "Actual original R11 UAV differs.");
            Require(report.outputs?.Length == 1, "Original stage must produce exactly one target."); var target = report.outputs[0];
            Require(target.slot == 0 && target.width == stage.width && target.height == stage.height && target.format == Packed && target.components == 3 && target.nonfiniteComponents == 0
                && SamePath(target.rawPath, fixture.expectedRaw.path) && target.rawSha256 == fixture.expectedRaw.sha256 && SamePath(target.decodedPath, fixture.expectedDecoded.path) && target.decodedSha256 == fixture.expectedDecoded.sha256, "Original output evidence differs.");
            CheckTexture(fixture.output, stage.width, stage.height, Packed); Require(SameId(fixture.output, fixture.expectedRaw), "Next-stage output must be the same original R11 payload.");
            var raw = Read(fixture.expectedRaw, "Original expected R11 bytes"); var decoded = Floats(Read(fixture.expectedDecoded, "Original diagnostic decode")); var independent = DecodeR11(raw);
            Require(target.rawBytes == raw.Length && decoded.Length == independent.Length, "Original output byte extent differs.");
            for (int i = 0; i < decoded.Length; i++) Require(BitsEqual(decoded[i], independent[i]) && float.IsFinite(independent[i]), "Independent packed decode differs from oracle.");
        }

        static void ValidateOriginalPixel(Manifest manifest, Spec spec, ConsumerFixture fixture)
        {
            var input = JsonUtility.FromJson<PixelInput>(Encoding.UTF8.GetString(Read(fixture.originalInput, "Original352 input")));
            var report = JsonUtility.FromJson<PixelReport>(Encoding.UTF8.GetString(Read(fixture.originalReport, "Original352 report")));
            Require(input != null && input.width == 2560 && input.height == 1600 && input.targetFormat == Float && input.renderTargets == 1
                && input.pixelSha256 == PixelSha && input.vertexSha256 == VertexSha && SamePath(input.pixelShader, spec.consumer.pixelProgram.path) && SamePath(input.vertexShader, spec.consumer.vertexProgram.path)
                && string.IsNullOrEmpty(input.pixelHlsl) && string.IsNullOrEmpty(input.vertexHlsl) && input.samplers?.Length == 1 && SamplerIsControlled(input.samplers[0]), "Original352 requires unchanged VS/PS and explicit controlled sampler.");
            Require(report != null && report.schema == "endfield-native-dxbc-replay-v1" && report.passed && report.originalPixelShaderUnchanged && report.varyingSignatureValidated
                && report.explicitSamplerLayout && report.drawCount == 1 && string.IsNullOrEmpty(report.error) && SamePath(report.input, fixture.originalInput.path) && report.inputSha256 == fixture.originalInput.sha256
                && report.pixelShader.original && report.vertexShader.original && SameId(report.pixelShader, spec.consumer.pixelProgram) && SameId(report.vertexShader, spec.consumer.vertexProgram), "Original352 executed programs/evidence differ.");
            Require(report.rasterizer != null && report.rasterizer.cullMode == "None" && report.rasterizer.fillMode == "Solid" && report.rasterizer.primitiveTopology == "TriangleList" && report.rasterizer.vertexCount == 3, "Original fullscreen rasterizer differs.");
            Require(report.samplers?.Length == 1 && report.samplers[0].Slot == 0 && report.samplers[0].State == "LinearClamp" && report.samplerDescriptions?.Length == 1, "Original352 sampler layout differs.");
            var sampler = report.samplerDescriptions[0]; Require(sampler.Slot == 0 && sampler.State == "LinearClamp" && sampler.filter == "MinMagMipLinear" && sampler.addressU == "Clamp" && sampler.addressV == "Clamp" && sampler.addressW == "Clamp", "Original352 actual sampler differs.");
            var constants = new[] {spec.consumer.constant0,spec.consumer.constant1,spec.consumer.vertexConstant0};
            Require(input.constants?.Length == 3 && report.constants?.Length == 3, "Original352 raw CB arity differs.");
            foreach (var c in constants)
            {
                var declared = input.constants.Single(v => v.slot == c.slot && v.stage == c.stage); var actual = report.constants.Single(v => v.Slot == c.slot && v.Stage == c.stage);
                Require(SamePath(declared.rawPath, c.path) && (declared.values == null || declared.values.Length == 0) && actual.bytes == c.bytes && actual.sha256 == c.sha256, "Original352 CB raw bytes differ.");
            }
            var textures = new[] {manifest.source,manifest.stages[16].output,fixture.lut};
            Require(input.textures?.Length == 3 && report.resources?.Length == 3, "Original352 requires actual half HDR/R11 Bloom/half LUT.");
            for (int slot = 0; slot < 3; slot++)
            {
                var t = textures[slot]; var declared = input.textures.Single(v => v.slot == slot); var actual = report.resources.Single(v => v.Slot == slot);
                Require(SamePath(declared.path, t.path) && declared.width == t.width && declared.height == t.height && declared.depth == 1 && declared.rowPitch == t.rowPitch && declared.format == t.format
                    && SamePath(actual.Path, t.path) && actual.Width == t.width && actual.Height == t.height && actual.Depth == 1 && actual.RowPitch == t.rowPitch && actual.format == t.format && actual.bytes == t.bytes && actual.sha256 == t.sha256, "Original352 actual input bytes/format differ.");
            }
            Require(report.renderTargets?.Length == 1, "Original352 output arity differs."); var target = report.renderTargets[0];
            Require(target.index == 0 && target.width == 2560 && target.height == 1600 && target.format == Float && target.nonfiniteComponents == 0
                && SamePath(target.path, fixture.expectedRaw.path) && target.sha256 == fixture.expectedRaw.sha256, "Original352 target evidence differs.");
            Require(Read(fixture.expectedRaw, "Original352 expected").Length == 2560*1600*16, "Original352 expected raw size differs.");
        }

        static void CheckPackage(Manifest manifest, string packageRoot)
        {
            var identities = new[] {manifest.productionCompute,manifest.productionGraph,manifest.productionPost,manifest.productionPostCore};
            var relative = new[] {"Runtime/Shaders/EndfieldNativeBloom.compute","Runtime/EndfieldNativeBloomGraph.cs","Runtime/Shaders/EndfieldNativePost.shader","Runtime/Shaders/EndfieldNativePostCore.hlsl"};
            for (int i = 0; i < identities.Length; i++) { Require(SamePath(Path.Combine(packageRoot, relative[i]), identities[i].path), "The fixture points outside the actual package implementation."); Check(identities[i], "Pinned package source"); }
            result.computeSha256 = identities[0].sha256; result.graphSha256 = identities[1].sha256; result.postSha256 = identities[2].sha256; result.postCoreSha256 = identities[3].sha256;
        }
        static void CheckTexture(TextureFile t, int width, int height, string format)
        {
            Require(t != null && t.width == width && t.height == height && t.format == format && width > 0 && height > 0, "Explicit texture extent/format differs.");
            int bytes = checked(width*height*(format == Half ? 8 : format == Packed ? 4 : 16));
            Require(t.bytes == bytes && (t.rowPitch == 0 || t.rowPitch == bytes/height) && Read(t, "Frozen texture").Length == bytes, "Frozen texture byte/row extent differs.");
        }

        static Texture2D LoadHalf(TextureFile identity, string label)
        {
            var texture = new Texture2D(identity.width, identity.height, GraphicsFormat.R16G16B16A16_SFloat, TextureCreationFlags.None) {
                name = label, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 };
            try
            {
                byte[] raw = Read(identity, label); texture.LoadRawTextureData(raw); texture.Apply(false, false);
                Require(texture.graphicsFormat == GraphicsFormat.R16G16B16A16_SFloat && texture.mipmapCount == 1, "FP16 upload substituted storage.");
                var request = AsyncGPUReadback.Request(texture, 0); request.WaitForCompletion();
                Require(request.done && !request.hasError && request.width == identity.width && request.height == identity.height && request.layerCount == 1, "FP16 upload readback failed.");
                byte[] actual = request.GetData<byte>().ToArray();
                Save(label + ".rgba16f", actual); Require(actual.Length == raw.Length && Hash(actual) == identity.sha256, "Uploaded half texture differs from common source bytes.");
                result.verifiedTextureUploads++; return texture;
            }
            catch { Object.DestroyImmediate(texture); throw; }
        }
        static void BindConsumer(Material material, ConsumerSpec spec, Texture source, Texture bloom, Texture lut)
        {
            material.SetTexture("_InputTexture", source); material.SetTexture("_BloomTexture", bloom); material.SetTexture("_LogLut2D", lut);
            var b0 = Floats(Read(spec.constant0, "Captured352 b0")); var b1 = Floats(Read(spec.constant1, "Captured352 b1")); var vs = Floats(Read(spec.vertexConstant0, "Captured VS b0"));
            material.SetVector("_NativePostScreenSize", Vector(b0, 0)); material.SetVector("_NativePostExposure", Vector(b0, 27));
            string[] names = {"Vignette1","Vignette2","VignetteColor","LutParams","BloomParams","BloomThreshold","BloomTint","Split0","Split1","Split2"};
            int[] rows = {1,2,4,7,9,10,11,26,27,28};
            for (int i = 0; i < names.Length; i++) material.SetVector("_NativePost" + names[i], Vector(b1, rows[i]));
            material.SetVector("_NativePostVertexFlip", new Vector4(vs[1], vs[2], 0, 0));
        }
        static Vector4 Vector(float[] values, int row) => new Vector4(values[row*4], values[row*4+1], values[row*4+2], values[row*4+3]);
        static RenderTexture MakeTarget(int width, int height, GraphicsFormat format, bool randomWrite, string name)
        {
            var target = new RenderTexture(new RenderTextureDescriptor(width,height) { graphicsFormat = format, depthBufferBits = 0,
                msaaSamples = 1, enableRandomWrite = randomWrite, useMipMap = false, autoGenerateMips = false }) {
                name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 };
            try { Require(target.Create() && target.graphicsFormat == format && !target.sRGB, "Exact comparison target storage unavailable."); return target; }
            catch { target.Release(); Object.DestroyImmediate(target); throw; }
        }
        static void Draw(Material material, int pass, RenderTexture target)
        {
            using (var command = new CommandBuffer { name = "Original352 full chain comparison draw" }) {
                command.SetRenderTarget(target); command.SetViewport(new Rect(0,0,target.width,target.height));
                command.ClearRenderTarget(false,true,new Color(float.NaN,float.NaN,float.NaN,float.NaN));
                command.DrawProcedural(Matrix4x4.identity,material,pass,MeshTopology.Triangles,3); Graphics.ExecuteCommandBuffer(command);
            }
        }
        static byte[] Readback(RenderTexture target, Comparison observation)
        {
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion();
            observation.readbackDone = request.done; observation.readbackError = request.hasError; observation.readbackWidth = request.width; observation.readbackHeight = request.height;
            observation.readbackDepth = request.depth; observation.readbackLayerCount = request.layerCount; observation.readbackLayerDataSize = request.layerDataSize;
            Require(request.done && !request.hasError && request.width == target.width && request.height == target.height && request.depth == 1 && request.layerCount == 1, "Native-chain readback failed/changed extent.");
            return request.GetData<byte>().ToArray();
        }
        static Comparison NewComparison(string name, string kind, string format, int width, int height, string expectedSha) =>
            new Comparison { name = name, kind = kind, format = format, width = width, height = height, components = format == Packed ? 3 : 4, expectedSha256 = expectedSha };
        static void Compare(Comparison observation, byte[] actualRaw, byte[] expectedRaw, bool strictPacked)
        {
            int pixelBytes = strictPacked ? 4 : 16;
            Require(actualRaw.Length == expectedRaw.Length && actualRaw.Length == checked(observation.width*observation.height*pixelBytes), "Full-image comparison extent differs.");
            observation.actualRaw = Save(observation.name + (strictPacked ? ".r11g11b10" : ".rgba32f"), actualRaw); observation.actualSha256 = Hash(actualRaw);
            var xor = new byte[actualRaw.Length];
            for (int pixel = 0; pixel < actualRaw.Length/pixelBytes; pixel++)
            {
                bool changed = false;
                for (int lane = 0; lane < pixelBytes; lane++) { int i = pixel*pixelBytes+lane; xor[i] = (byte)(actualRaw[i]^expectedRaw[i]); if (xor[i] != 0) { observation.mismatchedRawBytes++; changed = true; } }
                if (changed) observation.mismatchedRawTexels++;
            }
            observation.rawExactlyEqual = observation.mismatchedRawBytes == 0;
            observation.xorRaw = Save(observation.name + ".xor.raw", xor); observation.xorSha256 = Hash(xor);
            var actual = strictPacked ? DecodeR11(actualRaw) : Floats(actualRaw); var expected = strictPacked ? DecodeR11(expectedRaw) : Floats(expectedRaw);
            var difference = new float[actual.Length]; observation.comparedComponents = actual.Length;
            var csv = new StringBuilder("x,y,channel,actual,expected,absoluteError,allowance\n"); int recorded = 0;
            for (int i = 0; i < actual.Length; i++)
            {
                double a = actual[i], e = expected[i]; bool finite = float.IsFinite(actual[i]) && float.IsFinite(expected[i]);
                double error = finite ? Math.Abs(a-e) : double.MaxValue, allowance = AbsoluteTolerance + RelativeTolerance*Math.Abs(e);
                difference[i] = actual[i]-expected[i];
                if (!BitsEqual(actual[i], expected[i])) observation.changedComponents++;
                if (!finite) observation.nonfiniteComponents++;
                observation.maximumAbsoluteError = Math.Max(observation.maximumAbsoluteError,error);
                if (!strictPacked && i%4 == 3) observation.maximumAlphaError = Math.Max(observation.maximumAlphaError,error);
                bool failed = !finite || error > allowance;
                if (failed) observation.failedComponents++;
                if ((!BitsEqual(actual[i], expected[i]) || failed) && recorded < 256)
                { int pixel = i/observation.components; csv.Append(pixel%observation.width).Append(',').Append(pixel/observation.width).Append(',').Append(i%observation.components).Append(',').Append(Number(a)).Append(',').Append(Number(e)).Append(',').Append(Number(error)).Append(',').Append(Number(allowance)).Append('\n'); recorded++; }
            }
            byte[] differences = FloatBytes(difference);
            observation.differenceRaw = Save(observation.name + (strictPacked ? ".difference.rgb32f" : ".difference.rgba32f"), differences); observation.differenceSha256 = Hash(differences);
            observation.firstDifferencesCsv = Save(observation.name + ".first256-differences.csv", Encoding.UTF8.GetBytes(csv.ToString()));
            observation.passed = observation.nonfiniteComponents == 0 && observation.failedComponents == 0 && (!strictPacked || observation.rawExactlyEqual);
            File.WriteAllText(Path.Combine(output, observation.name + ".comparison.json"), JsonUtility.ToJson(observation,true));
            Debug.Log("BLOOM_CHAIN_ROW " + observation.name + " pass=" + observation.passed + " raw=" + observation.rawExactlyEqual + " max=" + Number(observation.maximumAbsoluteError) + " failed=" + observation.failedComponents);
        }

        static void CalibrateR11(ComputeShader marker)
        {
            RenderTexture target = null;
            try
            {
                target = MakeTarget(17,13,GraphicsFormat.B10G11R11_UFloatPack32,true,"Independent R11 chain calibration");
                int kernel = marker.FindKernel("Mark"); marker.SetTexture(kernel,"_Marker",target); marker.Dispatch(kernel,3,2,1); result.calibrationDispatches++;
                var request = AsyncGPUReadback.Request(target,0); request.WaitForCompletion(); Require(request.done && !request.hasError, "R11 marker readback failed.");
                var raw = request.GetData<byte>().ToArray(); var values = DecodeR11(raw); var observation = new Calibration { name = "R11-marker",graphicsFormat = target.graphicsFormat.ToString(),width = 17,height = 13,components = values.Length,actualRaw = Save("calibration-r11.raw",raw),actualSha256 = Hash(raw) };
                for (int y = 0; y < 13; y++) for (int x = 0; x < 17; x++) { int i = (y*17+x)*3; if (values[i] != (x+1)*.03125f) observation.failures++; if (values[i+1] != (y+1)*.0625f) observation.failures++; if (values[i+2] != ((x+3*y)%7)*.125f) observation.failures++; }
                observation.passed = observation.failures == 0; result.calibrations.Add(observation);
            }
            finally { if (target != null) { target.Release(); Object.DestroyImmediate(target); } }
        }
        static void CalibrateRaster(Material marker)
        {
            RenderTexture target = null;
            try
            {
                target = MakeTarget(17,13,GraphicsFormat.R32G32B32A32_SFloat,false,"Independent raster chain calibration"); Draw(marker,0,target); result.calibrationDraws++;
                var request = AsyncGPUReadback.Request(target,0); request.WaitForCompletion(); Require(request.done && !request.hasError, "Raster marker readback failed.");
                var raw = request.GetData<byte>().ToArray(); var values = Floats(raw); var observation = new Calibration { name = "Raster-SVPosition-marker",graphicsFormat = target.graphicsFormat.ToString(),width = 17,height = 13,components = values.Length,actualRaw = Save("calibration-raster.rgba32f",raw),actualSha256 = Hash(raw) };
                for (int y = 0; y < 13; y++) for (int x = 0; x < 17; x++) { int i = (y*17+x)*4; if (values[i] != x+.5f) observation.failures++; if (values[i+1] != y+.5f) observation.failures++; if (values[i+2] != 1) observation.failures++; if (values[i+3] != 1) observation.failures++; }
                observation.passed = observation.failures == 0; result.calibrations.Add(observation);
            }
            finally { if (target != null) { target.Release(); Object.DestroyImmediate(target); } }
        }
        static float[] DecodeR11(byte[] raw)
        {
            Require(raw.Length%4 == 0,"R11 payload contains a partial texel."); var values = new float[raw.Length/4*3];
            for (int i = 0; i < raw.Length/4; i++) { uint word = BitConverter.ToUInt32(raw,i*4); values[i*3] = UnsignedFloat(word&2047,6); values[i*3+1] = UnsignedFloat((word>>11)&2047,6); values[i*3+2] = UnsignedFloat((word>>22)&1023,5); }
            return values;
        }
        static float UnsignedFloat(uint value, int bits)
        {
            uint mantissa = value&((1u<<bits)-1), exponent = value>>bits;
            if (exponent == 0) return (float)(mantissa*Math.Pow(2,-14-bits));
            if (exponent == 31) return mantissa == 0 ? float.PositiveInfinity : float.NaN;
            return (float)((1+(double)mantissa/(1u<<bits))*Math.Pow(2,(int)exponent-15));
        }
        static void DecoderSelfCheck()
        {
            foreach (int bits in new[] {5,6}) Require(UnsignedFloat(0,bits) == 0 && UnsignedFloat(15u<<bits,bits) == 1 && UnsignedFloat(1,bits) == (float)Math.Pow(2,-14-bits)
                && float.IsPositiveInfinity(UnsignedFloat(31u<<bits,bits)) && float.IsNaN(UnsignedFloat((31u<<bits)|1u,bits)),"Independent packed decoder known patterns failed.");
            Require(!(Math.Abs(0d-1d) <= AbsoluteTolerance+RelativeTolerance*Math.Abs(1d)),"Comparator negative control failed.");
        }
        static bool ResourceMatches(Resource r, int w, int h, string fmt) => r != null && r.width == w && r.height == h && r.format == fmt && r.mipLevels == 1 && r.arraySize == 1 && r.samples == 1;
        static bool SamplerIsControlled(Sampler s) => s != null && s.slot == 0 && s.state == "LinearClamp";
        static bool SameId(FileId a, FileId b) => a != null && b != null && SamePath(a.path,b.path) && a.sha256 == b.sha256;
        static bool SamePath(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
        static bool BitsEqual(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);
        static void CheckCompute(ComputeShader shader) { var messages = ShaderUtil.GetComputeShaderMessages(shader); foreach (var m in messages) result.compilerMessages.Add(m.severity+":"+m.file+":"+m.line+":"+m.message); Require(!messages.Any(m => m.severity.ToString() == "Error"),"Compute compile failed."); }
        static void CheckShader(Shader shader) { var messages = ShaderUtil.GetShaderMessages(shader); foreach (var m in messages) result.compilerMessages.Add(m.severity+":"+m.file+":"+m.line+":"+m.message); Require(!messages.Any(m => m.severity.ToString() == "Error"),"Raster compile failed."); }
        static string Argument(string[] args, string flag) { int i = Array.IndexOf(args,flag); Require(i >= 0 && i+1 < args.Length && !string.IsNullOrWhiteSpace(args[i+1]),"Missing "+flag); return args[i+1]; }
        static byte[] Read(FileId identity, string label) { Require(identity != null && Path.IsPathRooted(identity.path ?? "") && identity.sha256?.Length == 64,label+" lacks absolute path/SHA256."); var bytes = File.ReadAllBytes(identity.path); Require(Hash(bytes) == identity.sha256,label+" SHA256 changed."); return bytes; }
        static void Check(FileId identity, string label) { Read(identity,label); }
        static float[] Floats(byte[] raw) { Require(raw.Length%4 == 0,"Partial FP32 payload."); var values = new float[raw.Length/4]; Buffer.BlockCopy(raw,0,values,0,raw.Length); return values; }
        static byte[] FloatBytes(float[] values) { var bytes = new byte[values.Length*4]; Buffer.BlockCopy(values,0,bytes,0,bytes.Length); return bytes; }
        static bool SafeName(string name) => !string.IsNullOrWhiteSpace(name) && name == Path.GetFileName(name) && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        static string Save(string name, byte[] bytes) { Require(SafeName(name),"Unsafe output name."); string path = Path.Combine(output,name); Require(!File.Exists(path),"Preserve existing output "+path); File.WriteAllBytes(path,bytes); return path; }
        static string Hash(byte[] bytes) { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-",""); }
        static string Number(double value) => value.ToString("R",CultureInfo.InvariantCulture);
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }

        const string ComputeMarker = @"// Independent coordinate/storage marker, no Bloom program or filtering.
#pragma kernel Mark
#pragma only_renderers d3d11
RWTexture2D<float3> _Marker;
[numthreads(8,8,1)] void Mark(uint3 id:SV_DispatchThreadID) {
 if(id.x>=17 || id.y>=13) return;
 _Marker[id.xy]=float3((id.x+1)*0.03125,(id.y+1)*0.0625,((id.x+3*id.y)%7)*0.125);
}";
        const string PixelMarker = @"Shader ""Hidden/EndfieldTests/BloomChainRasterMarker"" { SubShader { Pass {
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
