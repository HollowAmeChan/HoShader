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
    /// <summary>Observed event114 only: raw-seeded RGBA16F UAV, preserved RGB and updated alpha; canonical original112/113 inputs.</summary>
    public static class EndfieldNativeDepthOfFieldSeededChecks
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const string Scalar = "R16_Float", Packed = "R11G11B10_Float", Half = "R16G16B16A16_Float", Full = "R32G32B32A32_Float";
        const string OracleDll = "CA50A6BD7E5E43D6622BA1FEEB64D6D519F099B22311E66328AC618D97B28F93";
        const float AbsoluteTolerance = 2e-5f, RelativeTolerance = 2e-5f;
        const string Kernel = "CircleDoFOneComponentDialteAlphaHorizontal";
        const string ProgramHash = "2DF5333F31A4D080416CAF61824B6D11512CAD458ED5D39EAE32197D918E28CD";

#pragma warning disable 0649
        [Serializable] class FileId { public string path, sha256; public int bytes; }
        [Serializable] sealed class Modification { public int byteOffset; public string reason; public uint[] originalBits, controlledBits; }
        [Serializable] sealed class Constant : FileId { public string name; public int slot; public FileId capturedSource; public Modification[] modifications; }
        [Serializable] sealed class TextureFile : FileId { public string name, format, samplerState, capturedResourceFormat; public int slot, width, height, rowPitch; public bool controlledFormatStandin; }
        [Serializable] sealed class Output { public int slot, width, height; public string name, format, initialization; public FileId expectedRaw, expectedDecoded; public TextureFile rawPayload; }
        [Serializable] sealed class Sampler { public int slot; public string state, ownerTexture; }
        [Serializable] sealed class Dispatch { public int x, y, z; }
        [Serializable] sealed class Fixture
        {
            public string name, kernel, coverage, boundary; public int @event; public int[] threadGroup;
            public FileId shader, originalInput, originalReport; public Constant[] constants; public TextureFile[] textures;
            public Output[] outputs; public Sampler[] samplers; public Dispatch dispatch; public TextureFile seed;
        }
        [Serializable] sealed class Correction { public string before, after; }
        [Serializable] sealed class Manifest
        {
            public string schema, boundary, rowOrder; public bool originalGameFrame, originalLiveSamplerStateKnown, rawMustMatch;
            public float absoluteTolerance, relativeTolerance; public Fixture[] cases; public FileId[] protectedFiles;
            public FileId runner, runnerAssembly, buildIdentity, productionCompute, productionChecker, captureBindingAudit;
            public FileId seededCalibrationRdef, seededCalibrationShex, standaloneManifest, standaloneAudit, upstreamManifest;
            public FileId correctedCandidateSource, genericDecompiledSource, seedTransportCalibration;
            public Correction[] corrections;
        }
        [Serializable] sealed class Input
        {
            public string schema, label, output, provenance; public FileId shader; public Constant[] constants;
            public TextureFile[] textures; public Output[] outputs; public Sampler[] samplers; public Dispatch dispatch; public TextureFile seed;
        }
        [Serializable] sealed class Resource { public string format; public int width, height, mipLevels, arraySize, samples; }
        [Serializable] sealed class ActualConstant : FileId { public int slot, byteWidth; }
        [Serializable] sealed class ActualTexture : FileId { public int slot, uploadRowPitch; public Resource resource; }
        [Serializable] sealed class ActualUav { public int slot; public string initialization; public Resource resource; }
        [Serializable] sealed class ActualSampler { public int slot; public string state, filter, addressU, addressV, addressW; public bool originalLiveStateKnown; }
        [Serializable] sealed class OriginalOutput
        {
            public int slot, width, height, components, rawBytes, nonfiniteComponents;
            public string format, rawPath, rawSha256, decodedPath, decodedSha256;
        }
        [Serializable] sealed class Reflection { public string bindingSource; public int threadsX, threadsY, threadsZ; }
        [Serializable] sealed class OriginalReport
        {
            public string schema, executionIdentity, input, inputSha256, error, driverType; public FileId shader; public Dispatch dispatch; public Reflection reflection;
            public bool passed, executionSucceeded, originalComputeShaderUnchanged, shaderBytesModified, capturedGameTexturePayloads, originalLiveSamplerStateKnown, allOutputsFinite, gpuCreated;
            public int dispatchCount, seededUavCount; public bool seededUavPredispatchReadbacksPassed; public SeedReadback[] seededUavPredispatchReadbacks; public OriginalOutput[] outputs; public ActualConstant[] actualConstantBuffers; public ActualTexture[] actualSrvTextures;
            public ActualUav[] actualUavOutputs; public ActualSampler[] actualSamplers;
        }
        [Serializable] sealed class Build
        {
            public string schema; public int gpuCalibrationsPassed, oldStrictValidationCasesPassed, seededStrictValidationCasesPassed, indexableTempCasesPassed;
            public bool seededPredispatchRawReadbackRequired, originalV1SchemaRawIdentical, sourceRawMatchesFrozenSnapshot;
            public FileId[] isolatedBuildFiles, protectedPriorFilesUnchanged;
        }
        [Serializable] sealed class Checkpoint { public bool passed; public int rawOriginalOutputs, rawOriginalOutputBytes, rawComponents, candidateRawExactCases, predispatchReadbacksIndependentlyChecked, oldFrozenFileIdentitiesChecked; }
        [Serializable] sealed class SeedCalibration { public string schema, bindingSource; public bool passed, originalComputeShaderExecuted, originalAndExecutedCalibrationShexIdentical; public int activeHalfPatterns, width, height, activeWidth, activeHeight, untouchedResourceTexels, excessGuardedThreads; }
        [Serializable] sealed class SeedReadback
        {
            public int slot, width, height, payloadBytes, expectedTightBytes, uploadRowPitch, dispatchCountAtReadback;
            public string format, path, payloadSha256, expectedTightSha256, readbackPath, readbackSha256; public bool rawExactlyEqual;
        }
#pragma warning restore 0649

        [Serializable] sealed class BindingObservation
        {
            public string name, sha256, format, filterMode, wrapMode; public int slot, bytes, width, height, mipCount, anisoLevel;
            public bool uploadRawExactlyEqual;
        }
        [Serializable] sealed class Comparison
        {
            public int slot, width, height, components, mismatchedRawBytes, mismatchedRawTexels, failedComponents, nonfiniteComponents, readbackWidth, readbackHeight, readbackLayerDataSize;
            public string name, format, expectedRawSha256, actualRaw, actualRawSha256, actualDecoded, actualDecodedSha256, xorRaw, componentCsv;
            public bool passed, rawExactlyEqual, readbackDone, readbackError, negativeControlsPassed;
            public double maximumAbsoluteError;
        }
        [Serializable] sealed class Observation
        {
            public string name, kernel, error; public int @event, dispatchX, dispatchY, dispatchZ;
            public bool passed, originalEvidenceVerified, seedUploadRawExactlyEqual, rgbPreservedRawExactly, alphaRawExactlyEqual;
            public int alphaChangedTexels, seedBytes, caseDispatchCountAtSeedReadback; public string seedSourceRaw, seedSourceSha256, seedBeforeDispatchRaw, seedBeforeDispatchSha256;
            public List<BindingObservation> constants = new List<BindingObservation>(), textures = new List<BindingObservation>();
            public List<Comparison> outputs = new List<Comparison>();
        }
        [Serializable] sealed class Calibration
        {
            public string format, raw, sha256; public int failures, width = 13, height = 9; public bool passed;
        }
        [Serializable] sealed class Result
        {
            public string schema = "endfield-native-dof-seeded114-checks-v1", startedUtc, completedUtc, unity, api, device, colorSpace, manifest, manifestSha256, productionComputeSha256, output, error;
            public string rowOrder = "x-fast-y0-first-no-transform";
            public string boundary = "Event114 only, consuming same-coverage canonical original112 RGBA16F raw UAV seed and original113 R16 SRV. Explicit controlled LinearClamp; actual seed source upload and UAV copy are read back raw before this case dispatch. RGB retention and alpha checked separately plus exact whole raw. No Unity-chain propagation, scene/history scheduling, remaining115-117 or game-frame acceptance.";
            public bool passed, calibrationPassed, originalEvidenceVerified, packageComputeUnchanged, r16MustMatch = true, packedR11MustMatch = true;
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance;
            public int formalDispatches, calibrationDispatches, packedUploadDispatches, verifiedUploads, verifiedSeedUploads, seedCalibrationComponents;
            public bool seedTransportCalibrationPassed; public string seedCalibrationSourceRaw, seedCalibrationTargetRaw, seedCalibrationSha256;
            public List<Calibration> calibrations = new List<Calibration>(); public List<Observation> cases = new List<Observation>();
            public List<string> compilerMessages = new List<string>();
        }

        static Result result; static string output; static ComputeShader transport;

        [MenuItem("HoShader/Endfield/Validate original native DoF seeded114")]
        public static void Run()
        {
            result = new Result { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName, colorSpace = QualitySettings.activeColorSpace.ToString() };
            output = null; string temporaryAssets = null; bool oldAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                string[] args = Environment.GetCommandLineArgs(); result.manifest = Path.GetFullPath(Argument(args, "-endfieldNativeDoF114Manifest"));
                string destination = Path.GetFullPath(Argument(args, "-endfieldNativeDoF114Output"));
                Require(!Directory.Exists(destination) && !File.Exists(destination), "Preserve all previous DoF results: " + destination);
                Directory.CreateDirectory(destination); output = destination; result.output = output;
                Require(BitConverter.IsLittleEndian && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Require actual little-endian D3D11.");
                Require(QualitySettings.activeColorSpace == ColorSpace.Linear && SystemInfo.supportsComputeShaders && SystemInfo.supportsAsyncGPUReadback, "Require Linear compute and actual async GPU readback.");
                byte[] bytes = File.ReadAllBytes(result.manifest); result.manifestSha256 = Hash(bytes); Save("fixture-manifest.json", bytes);
                var manifest = JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(bytes)); VerifyManifest(manifest); result.originalEvidenceVerified = true;
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(Package + "/Runtime/Shaders/EndfieldNativeDepthOfFieldSeeded.compute");
                Require(compute != null, "Real package DoF compute is missing.");
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetDatabase.GetAssetPath(compute));
                Require(package != null && package.name == "com.hoshader.zmd-urp", "Expected the real package asset.");
                string productionPath = Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldNativeDepthOfFieldSeeded.compute");
                result.productionComputeSha256 = Hash(File.ReadAllBytes(productionPath));
                Require(result.productionComputeSha256 == manifest.productionCompute.sha256, "Production compute does not match pinned source.");
                ShaderUtil.allowAsyncCompilation = false; CheckCompute(compute);
                temporaryAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldNativeDoFSeededControls"); Directory.CreateDirectory(temporaryAssets);
                string helperPath = temporaryAssets + "/Transport.compute"; File.WriteAllText(helperPath, TransportSource);
                AssetDatabase.ImportAsset(helperPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                transport = AssetDatabase.LoadAssetAtPath<ComputeShader>(helperPath); Require(transport != null, "Independent transport helper import failed."); CheckCompute(transport);
                Calibrate(); result.calibrationPassed = result.calibrations.Count == 4 && result.calibrations.All(c => c.passed);
                Require(result.calibrationPassed, "Storage/row-order calibration failed; formal comparisons are refused.");
                CalibrateSeedTransport(manifest.seedTransportCalibration);
                Require(result.seedTransportCalibrationPassed, "Seed transport calibration failed.");
                foreach (var fixture in manifest.cases) Observe(fixture, compute);
                result.packageComputeUnchanged = Hash(File.ReadAllBytes(productionPath)) == manifest.productionCompute.sha256;
                result.passed = result.calibrationPassed && result.originalEvidenceVerified && result.packageComputeUnchanged && result.formalDispatches == 6 && result.verifiedUploads == 6 && result.verifiedSeedUploads == 6 && result.seedTransportCalibrationPassed && result.calibrationDispatches == 4 && result.packedUploadDispatches == 0
                    && result.cases.Count == 6 && result.cases.All(c => c.passed);
            }
            catch (Exception error) { result.error = error.ToString(); result.passed = false; Debug.LogException(error); }
            finally
            {
                transport = null; if (temporaryAssets != null) AssetDatabase.DeleteAsset(temporaryAssets);
                ShaderUtil.allowAsyncCompilation = oldAsync; result.completedUtc = DateTime.UtcNow.ToString("O");
                if (output != null) File.WriteAllText(Path.Combine(output, "native-dof-seeded114-checks.json"), JsonUtility.ToJson(result, true));
                Debug.Log(JsonUtility.ToJson(result, true)); if (Application.isBatchMode) EditorApplication.Exit(result.passed ? 0 : 1);
            }
        }

        static void VerifyManifest(Manifest m)
        {
            Require(m != null && m.schema == "endfield-native-dof-seeded114-unity-controls-v1" && !m.originalGameFrame && !m.originalLiveSamplerStateKnown
                && m.rawMustMatch && m.absoluteTolerance == AbsoluteTolerance && m.relativeTolerance == RelativeTolerance && m.rowOrder == "x-fast-y0-first-no-transform", "Frozen seeded114 contract changed.");
            Require(m.buildIdentity?.sha256 == "C0A5675B184A7FADD2312E7D91E4EBFF3E469B9C36AC71929BDA67D7928ABB60"
                && m.standaloneManifest?.sha256 == "D2D9BF61DA16A3126C82BE6C0EDBDB93AC014ACB8DA12F77BED6E03A32873F88"
                && m.standaloneAudit?.sha256 == "1483403A3C9995799D2CB4CC59E2CD76165A63100A9DED12361CFC261A98049A"
                && m.upstreamManifest?.sha256 == "2A6BD2AF20B56478422993DE16D01B999709276827166860528AA9DA9F1205CB"
                && m.captureBindingAudit?.sha256 == "EB56B532AB497BB8A2B58341B5683B4D6BBE7EDE14FF4EABAD1D51EF170FB2D2", "Frozen seeded tool/oracle/upstream audit identity changed.");
            foreach (var id in new[] {m.runner,m.runnerAssembly,m.buildIdentity,m.productionCompute,m.productionChecker,m.captureBindingAudit,m.standaloneManifest,m.standaloneAudit,m.upstreamManifest}) ReadHashed(id);
            Require(m.runnerAssembly.sha256 == OracleDll, "Wrong isolated seeded oracle DLL.");
            var build = JsonUtility.FromJson<Build>(Encoding.UTF8.GetString(ReadHashed(m.buildIdentity)));
            Require(build.schema == "endfield-native-compute-seeded-build-identity-v4" && build.gpuCalibrationsPassed == 6 && build.oldStrictValidationCasesPassed == 162
                && build.seededStrictValidationCasesPassed == 150 && build.indexableTempCasesPassed == 18 && build.seededPredispatchRawReadbackRequired
                && build.originalV1SchemaRawIdentical && build.sourceRawMatchesFrozenSnapshot, "Require the calibrated frozen seeded-v4 tool.");
            foreach (var id in build.isolatedBuildFiles) ReadHashed(id);
            var audit = JsonUtility.FromJson<Checkpoint>(Encoding.UTF8.GetString(ReadHashed(m.standaloneAudit)));
            Require(audit.passed && audit.rawOriginalOutputs == 6 && audit.rawOriginalOutputBytes == 196608 && audit.rawComponents == 98304
                && audit.candidateRawExactCases == 6 && audit.predispatchReadbacksIndependentlyChecked == 12 && audit.oldFrozenFileIdentitiesChecked == 202, "Missing independently audited original114/candidate evidence.");
            foreach (var pair in new[] {new[] {m.seededCalibrationRdef,new FileId {path="D3DReflectRDEF"}},new[] {m.seededCalibrationShex,new FileId {path="SHEXDeclarationsViaD3DDisassemble"}}})
            {
                var c = JsonUtility.FromJson<SeedCalibration>(Encoding.UTF8.GetString(ReadHashed(pair[0])));
                Require(c.schema == "endfield-native-compute-seeded-calibration-v1" && c.passed && !c.originalComputeShaderExecuted && c.originalAndExecutedCalibrationShexIdentical
                    && c.bindingSource == pair[1].path && c.activeHalfPatterns == 63488 && c.width == 257 && c.height == 65 && c.activeWidth == 253 && c.activeHeight == 63
                    && c.untouchedResourceTexels == 766 && c.excessGuardedThreads == 3069, "Seeded tool calibration changed.");
            }
            Require(m.protectedFiles?.Length == 202 && build.protectedPriorFilesUnchanged?.Length == 202
                && build.protectedPriorFilesUnchanged.All(id=>m.protectedFiles.Any(other=>Same(id,other))), "Keep exact prior tool/kernel evidence closure frozen.");
            foreach (var id in m.protectedFiles) ReadHashed(id);
            Require(m.cases?.Length == 6 && m.cases.All(c => Safe(c.name) && c.@event == 114 && c.kernel == Kernel) && m.cases.Select(c=>c.coverage).Distinct().Count() == 6, "Require six unique controlled114 cases.");
            var upstream = JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(ReadHashed(m.upstreamManifest)));
            Require(upstream.schema == "endfield-native-dof-nearfilters-controls-v1" && upstream.cases?.Length == 12, "Canonical112/113 fixture identity changed.");
            var standalone = JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(ReadHashed(m.standaloneManifest)));
            Require(standalone.schema == "endfield-native-dof-seeded114-controls-v1" && standalone.cases?.Length == 6, "Canonical standalone114 manifest changed.");
            foreach (var f in m.cases)
            {
                var canonical=standalone.cases.Single(c=>c.coverage==f.coverage && c.@event==114);
                Require(Same(f.originalInput,canonical.originalInput) && Same(f.originalReport,canonical.originalReport) && Same(f.shader,canonical.shader)
                    && SameDispatch(f.dispatch,canonical.dispatch) && f.outputs?.Length==1 && Same(f.outputs[0].expectedRaw,canonical.outputs[0].expectedRaw)
                    && Same(f.outputs[0].expectedDecoded,canonical.outputs[0].expectedDecoded), "Unity must consume the frozen canonical original114 report/input/output identities.");
                var p112=upstream.cases.Single(c=>c.@event==112 && c.coverage==f.coverage); var p113=upstream.cases.Single(c=>c.@event==113 && c.coverage==f.coverage);
                Require(f.constants?.Length==1 && f.textures?.Length==1 && f.outputs?.Length==1 && f.samplers?.Length==1 && f.seed!=null, "Closed114 binding count changed.");
                var t=f.textures[0]; var o=f.outputs[0]; var seed=p112.outputs[0]; var scalar=p113.outputs[0];
                Require(Same(f.constants[0],p113.constants[0]) && f.constants[0].slot==0 && f.constants[0].name=="CB0UBO", "Keep upstream80-byte b0 raw.");
                Require(Same(t,scalar.expectedRaw) && t.slot==0 && t.name=="_DepthOfFieldOneComponentAlphaTexture" && t.format==Scalar && t.samplerState=="LinearClamp"
                    && t.width==scalar.width && t.height==scalar.height && t.rowPitch==t.width*2 && !t.controlledFormatStandin, "Keep original113 scalar payload unchanged.");
                Require(Same(f.seed,seed.expectedRaw) && f.seed.format==Half && f.seed.width==seed.width && f.seed.height==seed.height && f.seed.rowPitch==f.seed.width*8
                    && o.slot==0 && o.format==Half && o.width==f.seed.width && o.height==f.seed.height && o.initialization=="RawPayload"
                    && o.name=="_DepthOfFieldOneComponentHorizontalRWTexture" && Same(o.rawPayload,f.seed) && o.rawPayload.rowPitch==f.seed.rowPitch, "Keep original112 full RGBA16F seed and114 UAV storage.");
                Require(f.samplers[0].slot==0 && f.samplers[0].state=="LinearClamp" && f.samplers[0].ownerTexture==t.name, "Explicit114 controlled LinearClamp sampler required.");
            }
            string candidate=Encoding.UTF8.GetString(ReadHashed(m.correctedCandidateSource)).Replace("\r\n","\n");
            string generic=Encoding.UTF8.GetString(ReadHashed(m.genericDecompiledSource)).Replace("\r\n","\n"); string reverse=candidate;
            Require(m.corrections?.Length==3, "Require exactly three asm-backed UAV corrections.");
            for(int n=m.corrections.Length-1;n>=0;n--) {var c=m.corrections[n];Require(reverse.Split(new[]{c.after},StringSplitOptions.None).Length==2,"Ambiguous correction.");reverse=reverse.Replace(c.after,c.before);}
            Require(reverse==generic, "Source changed outside the three audited substitutions.");
            string production=Encoding.UTF8.GetString(ReadHashed(m.productionCompute)).Replace("\r\n","\n");
            string prefix="#pragma kernel "+Kernel+"\n#pragma only_renderers d3d11\n\n"; Require(production.StartsWith(prefix,StringComparison.Ordinal),"Unexpected source preamble.");
            production=production.Substring(prefix.Length).Replace("void "+Kernel+"(SPIRV_Cross_Input stage_input)","void main(SPIRV_Cross_Input stage_input)");
            production=production.Replace("SamplerState sampler_DepthOfFieldOneComponentAlphaTexture : register(s0);\n#define EndfieldSamplerState85_Register0 sampler_DepthOfFieldOneComponentAlphaTexture","SamplerState EndfieldSamplerState85_Register0 : register(s0);");
            Require(production==candidate,"Full corrected source sampler/entry transport roundtrip failed."); DecoderSelfCheck();
        }

        static void Observe(Fixture f, ComputeShader compute)
        {
            var row = new Observation { name = f.name, kernel = f.kernel, @event = f.@event, dispatchX = f.dispatch.x, dispatchY = f.dispatch.y, dispatchZ = f.dispatch.z };
            result.cases.Add(row); var buffers = new List<ComputeBuffer>(); var textures = new List<Texture>(); var targets = new List<RenderTexture>();
            try
            {
                VerifyOriginal(f); row.originalEvidenceVerified = true;
                int kernel = compute.FindKernel(f.kernel); compute.GetKernelThreadGroupSizes(kernel, out uint gx, out uint gy, out uint gz);
                Require(gx == 8 && gy == 8 && gz == 1, "Original8x8x1 group changed.");
                foreach (var cb in f.constants)
                {
                    byte[] raw = ReadHashed(cb); var words = new uint[raw.Length / 4]; Buffer.BlockCopy(raw, 0, words, 0, raw.Length);
                    var buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); buffers.Add(buffer); buffer.SetData(words);
                    compute.SetConstantBuffer(cb.name, buffer, 0, raw.Length);
                    row.constants.Add(new BindingObservation { name = cb.name, slot = cb.slot, bytes = raw.Length, sha256 = Hash(raw) });
                }
                foreach (var input in f.textures)
                {
                    byte[] raw = ReadHashed(input); var texture = Upload(input, raw); textures.Add(texture); compute.SetTexture(kernel, input.name, texture);
                    row.textures.Add(new BindingObservation { name = input.name, slot = input.slot, sha256 = Hash(raw), bytes = raw.Length,
                        width = texture.width, height = texture.height, format = texture.graphicsFormat.ToString(), mipCount = texture.mipmapCount,
                        filterMode = texture.filterMode.ToString(), wrapMode = texture.wrapMode.ToString(), anisoLevel = texture.anisoLevel, uploadRawExactlyEqual = true });
                }
                foreach (var item in f.outputs)
                {
                    Require(item.initialization == "RawPayload" && f.outputs.Length == 1, "No clearing or implicit seed allowed.");
                    var target = SeedTarget(f, row); targets.Add(target);
                    compute.SetTexture(kernel, item.name, target);
                }
                compute.Dispatch(kernel, f.dispatch.x, f.dispatch.y, f.dispatch.z); result.formalDispatches++;
                for (int n = 0; n < f.outputs.Length; n++) row.outputs.Add(Compare(f.name, f.outputs[n], targets[n]));
                byte[] after=File.ReadAllBytes(row.outputs[0].actualRaw), seed=ReadHashed(f.seed), expected=ReadHashed(f.outputs[0].expectedRaw);
                row.rgbPreservedRawExactly=true; row.alphaRawExactlyEqual=true;
                for(int pixel=0;pixel<f.seed.width*f.seed.height;pixel++)
                {
                    for(int c=0;c<6;c++) row.rgbPreservedRawExactly &= after[pixel*8+c]==seed[pixel*8+c];
                    row.alphaRawExactlyEqual &= after[pixel*8+6]==expected[pixel*8+6] && after[pixel*8+7]==expected[pixel*8+7];
                    if(after[pixel*8+6]!=seed[pixel*8+6] || after[pixel*8+7]!=seed[pixel*8+7]) row.alphaChangedTexels++;
                }
                row.passed = row.seedUploadRawExactlyEqual && row.rgbPreservedRawExactly && row.alphaRawExactlyEqual && row.outputs.Count == f.outputs.Length && row.outputs.All(c => c.passed); CheckCompute(compute);
            }
            catch (Exception error) { row.error = error.ToString(); row.passed = false; Debug.LogException(error); }
            finally
            {
                foreach (var b in buffers) b.Dispose(); foreach (var t in textures) Release(t); foreach (var t in targets) Release(t);
                File.WriteAllText(Path.Combine(output, f.name + "-comparison.json"), JsonUtility.ToJson(row, true));
            }
        }

        static void VerifyOriginal(Fixture f)
        {
            Require(f.kernel == Kernel && f.@event == 114 && f.shader.sha256 == ProgramHash, "Wrong original114 program.");
            Require(f.threadGroup != null && f.threadGroup.SequenceEqual(new[] { 8, 8, 1 }) && f.dispatch.x > 0 && f.dispatch.y > 0 && f.dispatch.z == 1, "Invalid fixed-group dispatch.");
            ReadHashed(f.shader); var input = JsonUtility.FromJson<Input>(Encoding.UTF8.GetString(ReadHashed(f.originalInput)));
            var r = JsonUtility.FromJson<OriginalReport>(Encoding.UTF8.GetString(ReadHashed(f.originalReport)));
            Require(input.schema == "endfield-native-compute-input-seeded-v2" && Same(input.shader, f.shader) && SameDispatch(input.dispatch, f.dispatch), "Original input identity mismatch.");
            Require(r.schema == "endfield-native-compute-replay-seeded-v2" && r.passed && r.executionSucceeded && r.originalComputeShaderUnchanged && !r.shaderBytesModified
                && !r.capturedGameTexturePayloads && !r.originalLiveSamplerStateKnown && r.allOutputsFinite && r.gpuCreated && r.driverType == "Hardware"
                && r.dispatchCount == 1 && Same(r.shader, f.shader) && SamePath(r.input, f.originalInput.path) && r.inputSha256 == f.originalInput.sha256
                && SameDispatch(r.dispatch, f.dispatch) && r.reflection.bindingSource == "SHEXDeclarationsViaD3DDisassemble"
                && r.reflection.threadsX == 8 && r.reflection.threadsY == 8 && r.reflection.threadsZ == 1, "Original oracle report is not unchanged-DXBC hardware evidence.");
            Require(input.constants.Length == f.constants.Length && r.actualConstantBuffers.Length == f.constants.Length
                && input.textures.Length == f.textures.Length && r.actualSrvTextures.Length == f.textures.Length
                && input.outputs.Length == f.outputs.Length && r.outputs.Length == f.outputs.Length && r.actualUavOutputs.Length == f.outputs.Length
                && input.samplers.Length == f.samplers.Length && r.actualSamplers.Length == f.samplers.Length, "Original closed binding counts changed.");
            Require(r.executionIdentity=="CallerIdentifiedOriginalDXBCWithSHA256" && r.seededUavCount==1 && r.seededUavPredispatchReadbacksPassed && r.seededUavPredispatchReadbacks?.Length==1, "Missing original seeded readback evidence.");
            var pre=r.seededUavPredispatchReadbacks[0]; byte[] seeded=ReadHashed(f.seed);
            Require(pre.slot==0 && pre.format==Half && pre.width==f.seed.width && pre.height==f.seed.height && pre.payloadBytes==seeded.Length && pre.expectedTightBytes==seeded.Length
                && pre.uploadRowPitch==f.seed.rowPitch && pre.dispatchCountAtReadback==0 && pre.rawExactlyEqual && pre.payloadSha256==f.seed.sha256
                && pre.expectedTightSha256==f.seed.sha256 && pre.readbackSha256==f.seed.sha256 && File.ReadAllBytes(pre.readbackPath).SequenceEqual(seeded), "Original UAV seed was not uploaded/read back exactly before its sole dispatch.");
            Require(input.outputs[0].rawPayload!=null && Same(input.outputs[0].rawPayload,f.seed) && input.outputs[0].rawPayload.rowPitch==f.seed.rowPitch, "Original explicit seed differs.");
            foreach (var cb in f.constants)
            {
                var original = input.constants.Single(v => v.slot == cb.slot); var actual = r.actualConstantBuffers.Single(v => v.slot == cb.slot);
                byte[] raw = ReadHashed(cb), captured = ReadHashed(cb.capturedSource), expected = captured.Take(raw.Length).ToArray();
                Require(Same(original, cb) && actual.sha256 == cb.sha256 && actual.bytes == raw.Length && actual.byteWidth == raw.Length
                    && cb.name == "CB" + cb.slot + "UBO" && raw.Length > 0 && raw.Length % 16 == 0, "Original raw CB/physical slot mismatch.");
                foreach (var modification in cb.modifications)
                {
                    Require(modification.byteOffset >= 0 && modification.byteOffset + 16 <= expected.Length && modification.controlledBits.Length == 4 && modification.originalBits.Length == 4, "Invalid explicit CB adaptation.");
                    for (int k = 0; k < 4; k++)
                    {
                        Require(BitConverter.ToUInt32(expected, modification.byteOffset + k * 4) == modification.originalBits[k], "Captured CB before-bits changed.");
                        Buffer.BlockCopy(BitConverter.GetBytes(modification.controlledBits[k]), 0, expected, modification.byteOffset + k * 4, 4);
                    }
                }
                Require(expected.SequenceEqual(raw), "Controlled CB differs outside the declared adaptations.");
            }
            foreach (var t in f.textures)
            {
                var i = input.textures.Single(v => v.slot == t.slot); var a = r.actualSrvTextures.Single(v => v.slot == t.slot);
                Require(Same(i, t) && i.format == t.format && i.width == t.width && i.height == t.height && i.rowPitch == t.rowPitch
                    && a.sha256 == t.sha256 && a.uploadRowPitch == t.rowPitch && a.bytes == t.bytes && SameResource(a.resource, t.width, t.height, t.format), "Original SRV pixels/format/extent changed.");
                ReadHashed(t);
            }
            foreach (var s in f.samplers)
            {
                var i = input.samplers.Single(v => v.slot == s.slot); var a = r.actualSamplers.Single(v => v.slot == s.slot);
                Require(i.state == s.state && a.state == s.state && !a.originalLiveStateKnown && a.addressU == "Clamp" && a.addressV == "Clamp" && a.addressW == "Clamp"
                    && a.filter == (s.state == "PointClamp" ? "MinMagMipPoint" : s.state == "LinearClamp" ? "MinMagMipLinear" : "unsupported"), "Original controlled sampler descriptor changed.");
                Require(f.textures.Single(t => t.name == s.ownerTexture).samplerState == s.state, "Unity texture-owned sampler transport does not match the oracle policy.");
            }
            foreach (var o in f.outputs)
            {
                var i = input.outputs.Single(v => v.slot == o.slot); var a = r.actualUavOutputs.Single(v => v.slot == o.slot); var e = r.outputs.Single(v => v.slot == o.slot);
                Require(i.format == o.format && i.width == o.width && i.height == o.height && i.initialization == o.initialization
                    && a.initialization == o.initialization && SameResource(a.resource, o.width, o.height, o.format)
                    && e.width == o.width && e.height == o.height && e.format == o.format && e.components == Components(o.format) && e.nonfiniteComponents == 0
                    && SamePath(e.rawPath, o.expectedRaw.path) && e.rawSha256 == o.expectedRaw.sha256
                    && SamePath(e.decodedPath, o.expectedDecoded.path) && e.decodedSha256 == o.expectedDecoded.sha256
                    && o.width == f.dispatch.x * 8 && o.height == f.dispatch.y * 8, "Original output/dispatch storage contract changed.");
                byte[] raw = ReadHashed(o.expectedRaw), diagnostic = ReadHashed(o.expectedDecoded);
                Require(raw.Length == o.width * o.height * Bpp(o.format) && diagnostic.SequenceEqual(FloatBytes(Decode(raw, o.format))), "Original decoded diagnostics disagree with raw storage bits.");
                if (f.coverage.StartsWith("localized-near-island", StringComparison.Ordinal))
                {
                    float[] storage = Decode(raw, o.format);
                    float[] values = o.format == Half ? storage.Where((value, channel) => channel % 4 == 3).ToArray() : storage;
                    Require(values.Distinct().Count() >= 3 && values.Min() == 0 && values.Max() > 0 && values.Max() <= 1,
                        "Localized114 alpha must retain genuinely nonuniform bounded spatial coverage.");
                }
            }
        }

        static RenderTexture SeedTarget(Fixture f, Observation row)
        {
            byte[] raw=ReadHashed(f.seed); Require(raw.Length==f.seed.width*f.seed.height*8 && f.seed.rowPitch==f.seed.width*8,"Require tight original RGBA16F seed.");
            Texture2D source=null; RenderTexture target=null;
            try
            {
                source=new Texture2D(f.seed.width,f.seed.height,Format(Half),TextureCreationFlags.None){hideFlags=HideFlags.HideAndDontSave}; source.LoadRawTextureData(raw); source.Apply(false,false);
                byte[] uploaded=Readback(source,null); row.seedSourceRaw=Save(f.name+"-seed-source-upload.raw",uploaded); row.seedSourceSha256=Hash(uploaded);
                Require(raw.SequenceEqual(uploaded),"Seed source upload changed raw bits.");
                target=Target(f.seed.width,f.seed.height,Half); Graphics.CopyTexture(source,0,0,target,0,0);
                byte[] before=Readback(target,null); row.seedBeforeDispatchRaw=Save(f.name+"-seed-before-dispatch.raw",before); row.seedBeforeDispatchSha256=Hash(before);
                Require(raw.SequenceEqual(before),"Actual GPU seeded UAV differs before dispatch; no clear/substitution allowed.");
                row.seedUploadRawExactlyEqual=true; row.seedBytes=raw.Length; row.caseDispatchCountAtSeedReadback=0; result.verifiedSeedUploads++;
                var retained=target; target=null; return retained;
            }
            finally {Release(source);Release(target);}
        }
        static void CalibrateSeedTransport(FileId id)
        {
            byte[] raw=ReadHashed(id);Require(raw.Length==257*65*8,"Seed-copy calibration extent changed.");
            var patterns=new HashSet<ushort>();for(int k=0;k<raw.Length;k+=2)patterns.Add(BitConverter.ToUInt16(raw,k));
            Require(patterns.Count==63488 && Decode(raw,Half).All(float.IsFinite),"Seed-copy calibration must contain all finite half patterns.");
            Texture2D source=null;RenderTexture target=null;
            try
            {
                source=new Texture2D(257,65,Format(Half),TextureCreationFlags.None){hideFlags=HideFlags.HideAndDontSave};source.LoadRawTextureData(raw);source.Apply(false,false);
                byte[] uploaded=Readback(source,null);result.seedCalibrationSourceRaw=Save("calibration-seed-source-upload.raw",uploaded);Require(raw.SequenceEqual(uploaded),"Calibration seed source upload changed bits.");
                target=Target(257,65,Half);Graphics.CopyTexture(source,0,0,target,0,0);byte[] copied=Readback(target,null);result.seedCalibrationTargetRaw=Save("calibration-seeded-uav-before-dispatch.raw",copied);
                Require(raw.SequenceEqual(copied),"Calibration Texture2D-to-UAV copy changed finite-half bits.");result.seedCalibrationComponents=raw.Length/2;result.seedCalibrationSha256=Hash(copied);result.seedTransportCalibrationPassed=true;
            }
            finally {Release(source);Release(target);}
        }

        static Comparison Compare(string fixture, Output expected, RenderTexture target)
        {
            var row = new Comparison { name = expected.name, slot = expected.slot, width = expected.width, height = expected.height, format = expected.format, components = Components(expected.format), expectedRawSha256 = expected.expectedRaw.sha256 };
            byte[] a = Readback(target, row), e = ReadHashed(expected.expectedRaw); Require(a.Length == e.Length, "Output raw extent changed.");
            string stem = fixture + "-u" + expected.slot; row.actualRaw = Save(stem + "-actual.raw", a); row.actualRawSha256 = Hash(a);
            var xor = new byte[a.Length]; for (int k = 0; k < a.Length; k++) { xor[k] = (byte)(a[k] ^ e[k]); if (xor[k] != 0) row.mismatchedRawBytes++; }
            for (int pixel = 0; pixel < expected.width * expected.height; pixel++) if (Enumerable.Range(0, Bpp(expected.format)).Any(k => xor[pixel * Bpp(expected.format) + k] != 0)) row.mismatchedRawTexels++;
            row.xorRaw = Save(stem + "-xor.raw", xor); row.rawExactlyEqual = row.mismatchedRawBytes == 0;
            float[] actual = Decode(a, expected.format), original = Decode(e, expected.format);
            byte[] decoded = FloatBytes(actual); row.actualDecoded = Save(stem + "-decoded-f32.raw", decoded); row.actualDecodedSha256 = Hash(decoded);
            var csv = new StringBuilder("x,y,channel,expected,actual,absoluteError,allowance,pass\n");
            for (int k = 0; k < actual.Length; k++)
            {
                bool finite = float.IsFinite(actual[k]) && float.IsFinite(original[k]); if (!finite) row.nonfiniteComponents++;
                double error = finite ? Math.Abs((double)actual[k] - original[k]) : double.MaxValue;
                double allowance = AbsoluteTolerance + RelativeTolerance * Math.Abs((double)original[k]); bool within = Within(actual[k], original[k]);
                if (!within) row.failedComponents++; row.maximumAbsoluteError = Math.Max(row.maximumAbsoluteError, error);
                csv.Append(k / row.components % row.width).Append(',').Append(k / row.components / row.width).Append(',').Append(k % row.components).Append(',')
                    .Append(Number(original[k])).Append(',').Append(Number(actual[k])).Append(',').Append(Number(error)).Append(',').Append(Number(allowance)).Append(',').Append(within ? "true\n" : "false\n");
            }
            row.componentCsv = Save(stem + "-components.csv", Encoding.UTF8.GetBytes(csv.ToString()));
            var changed = (byte[])e.Clone(); changed[0] ^= 1;
            row.negativeControlsPassed = !Within(float.NaN, original[0]) && !Within(original[0] + Math.Max(.001f, Math.Abs(original[0]) * .01f), original[0]) && !changed.SequenceEqual(e);
            row.passed = row.negativeControlsPassed && row.nonfiniteComponents == 0 && row.failedComponents == 0
                && row.rawExactlyEqual;
            return row;
        }

        static Texture Upload(TextureFile input, byte[] raw)
        {
            Require(raw.Length == input.width * input.height * Bpp(input.format) && input.rowPitch == input.width * Bpp(input.format), "Only explicit tight raw uploads are accepted.");
            Texture texture = null;
            try
            {
                if (input.format == Packed)
                {
                    var target = Target(input.width, input.height, input.format); texture = target;
                    var words = new uint[raw.Length / 4]; Buffer.BlockCopy(raw, 0, words, 0, raw.Length);
                    using (var buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Structured))
                    {
                        buffer.SetData(words); int kernel = transport.FindKernel("UploadPackedR11"); transport.SetInts("_UploadSize", input.width, input.height);
                        transport.SetBuffer(kernel, "_PackedInput", buffer); transport.SetTexture(kernel, "_PackedUpload", target);
                        transport.Dispatch(kernel, (input.width + 7) / 8, (input.height + 7) / 8, 1); result.packedUploadDispatches++;
                    }
                }
                else
                {
                    var format = Format(input.format); Require(SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample), "Exact SRV format is unavailable.");
                    var native = new Texture2D(input.width, input.height, format, TextureCreationFlags.None) { hideFlags = HideFlags.HideAndDontSave }; texture = native;
                    native.LoadRawTextureData(raw); native.Apply(false, false);
                }
                texture.filterMode = input.samplerState == "PointClamp" ? FilterMode.Point : input.samplerState == "LinearClamp" ? FilterMode.Trilinear : throw new InvalidDataException("Unsupported explicit sampler policy.");
                texture.wrapMode = TextureWrapMode.Clamp; texture.anisoLevel = 0; texture.mipMapBias = 0;
                Require(texture.graphicsFormat == Format(input.format) && texture.mipmapCount == 1, "Texture format/mip substitution is forbidden.");
                byte[] readback = Readback(texture, null); Save("upload-" + result.verifiedUploads + "-" + input.sha256 + ".raw", readback);
                Require(raw.SequenceEqual(readback), "SRV upload changed storage bits/orientation; approximate decoded substitutes are forbidden."); result.verifiedUploads++;
                return texture;
            }
            catch { Release(texture); throw; }
        }

        static void Calibrate()
        {
            int kernel = transport.FindKernel("Calibrate");
            foreach (string format in new[] { Scalar, Packed, Half, Full })
            {
                var row = new Calibration { format = format }; result.calibrations.Add(row); RenderTexture target = null;
                try
                {
                    target = Target(13, 9, format); Initialize(target, "NaN"); transport.SetTexture(kernel, "_CalibrationOutput", target);
                    transport.Dispatch(kernel, 2, 2, 1); result.calibrationDispatches++;
                    byte[] raw = Readback(target, null); row.raw = Save("calibration-" + format + ".raw", raw); row.sha256 = Hash(raw);
                    float[] decoded = Decode(raw, format); int channels = Components(format);
                    for (int y = 0; y < 9; y++) for (int x = 0; x < 13; x++) for (int c = 0; c < channels; c++)
                    {
                        float expected = c == 0 ? x + 2 * y + 1 : c == 1 ? y + 1 : c == 2 ? x + 1 : 1;
                        if (BitConverter.SingleToInt32Bits(decoded[(y * 13 + x) * channels + c]) != BitConverter.SingleToInt32Bits(expected)) row.failures++;
                    }
                    row.passed = row.failures == 0;
                }
                finally { Release(target); }
            }
        }

        static RenderTexture Target(int width, int height, string format)
        {
            var graphics = Format(format); Require(SystemInfo.IsFormatSupported(graphics, GraphicsFormatUsage.LoadStore), "Exact UAV format unsupported.");
            var descriptor = new RenderTextureDescriptor(width, height) { graphicsFormat = graphics, depthBufferBits = 0, msaaSamples = 1,
                volumeDepth = 1, dimension = TextureDimension.Tex2D, enableRandomWrite = true, useMipMap = false, autoGenerateMips = false, mipCount = 1, sRGB = false };
            var texture = new RenderTexture(descriptor) { hideFlags = HideFlags.HideAndDontSave };
            try { Require(texture.Create() && texture.graphicsFormat == graphics && !texture.sRGB && texture.enableRandomWrite && texture.antiAliasing == 1, "Exact UAV creation failed."); return texture; }
            catch { Release(texture); throw; }
        }
        static void Initialize(RenderTexture target, string initialization)
        {
            Require(initialization == "NaN" || initialization == "Zero", "Explicit output initialization is mandatory.");
            using (var commands = new CommandBuffer { name = "Initialize controlled DoF UAV" })
            { commands.SetRenderTarget(target); commands.ClearRenderTarget(false, true, initialization == "Zero" ? Color.clear : new Color(float.NaN, float.NaN, float.NaN, float.NaN)); Graphics.ExecuteCommandBuffer(commands); }
        }
        static byte[] Readback(Texture texture, Comparison row)
        {
            var request = AsyncGPUReadback.Request(texture, 0); request.WaitForCompletion();
            if (row != null) { row.readbackDone = request.done; row.readbackError = request.hasError; row.readbackWidth = request.width; row.readbackHeight = request.height; row.readbackLayerDataSize = request.layerDataSize; }
            Require(request.done && !request.hasError && request.width == texture.width && request.height == texture.height && request.depth == 1 && request.layerCount == 1, "Raw async readback failed or changed dimensions.");
            byte[] raw = request.GetData<byte>(0).ToArray(); int size = texture.width * texture.height * (int)GraphicsFormatUtility.GetBlockSize(texture.graphicsFormat);
            Require(raw.Length == size && request.layerDataSize == size, "Raw readback changed extent/padding."); return raw;
        }
        static float[] Decode(byte[] raw, string format)
        {
            if (format == Full) { var values = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, values, 0, raw.Length); return values; }
            var decoded = new float[raw.Length / Bpp(format) * Components(format)];
            if (format == Scalar || format == Half)
            {
                for (int k = 0; k < decoded.Length; k++) { uint h = BitConverter.ToUInt16(raw, k * 2); decoded[k] = Float((h & 0x8000u) << 16 | HalfMagnitudeBits(h & 32767u, 10)); }
            }
            else for (int k = 0; k < raw.Length / 4; k++)
            {
                uint word = BitConverter.ToUInt32(raw, k * 4); decoded[k * 3] = Float(HalfMagnitudeBits(word & 2047, 6));
                decoded[k * 3 + 1] = Float(HalfMagnitudeBits((word >> 11) & 2047, 6)); decoded[k * 3 + 2] = Float(HalfMagnitudeBits((word >> 22) & 1023, 5));
            }
            return decoded;
        }
        static uint HalfMagnitudeBits(uint bits, int mantissaBits)
        {
            uint fraction = bits & ((1u << mantissaBits) - 1), exponent = bits >> mantissaBits;
            if (exponent == 31) return 0x7f800000u | (fraction << (23 - mantissaBits));
            if (exponent != 0) return ((exponent + 112) << 23) | (fraction << (23 - mantissaBits));
            if (fraction == 0) return 0; int unbiased = -14;
            while ((fraction & (1u << mantissaBits)) == 0) { fraction <<= 1; unbiased--; }
            return ((uint)(unbiased + 127) << 23) | ((fraction & ((1u << mantissaBits) - 1)) << (23 - mantissaBits));
        }
        static void DecoderSelfCheck()
        {
            Require(BitConverter.SingleToInt32Bits(Decode(new byte[] { 0, 128 }, Scalar)[0]) == int.MinValue && Decode(new byte[] { 1, 0 }, Scalar)[0] == (float)Math.Pow(2, -24)
                && Decode(new byte[] { 0, 60 }, Scalar)[0] == 1 && float.IsPositiveInfinity(Decode(new byte[] { 0, 124 }, Scalar)[0]) && float.IsNaN(Decode(new byte[] { 1, 124 }, Scalar)[0]), "Signed-zero/subnormal/normal/NaN half decoder check failed.");
        }
        static GraphicsFormat Format(string value) => value == Scalar ? GraphicsFormat.R16_SFloat : value == Packed ? GraphicsFormat.B10G11R11_UFloatPack32 : value == Half ? GraphicsFormat.R16G16B16A16_SFloat : value == Full ? GraphicsFormat.R32G32B32A32_SFloat : throw new InvalidDataException("Unsupported explicit format.");
        static int Bpp(string value) => value == Scalar ? 2 : value == Packed ? 4 : value == Half ? 8 : value == Full ? 16 : throw new InvalidDataException("Unsupported raw format.");
        static int Components(string value) => value == Scalar ? 1 : value == Packed ? 3 : 4;
        static float Float(uint bits) => BitConverter.Int32BitsToSingle(unchecked((int)bits));
        static bool Within(float a, float e) => float.IsFinite(a) && float.IsFinite(e) && Math.Abs((double)a - e) <= AbsoluteTolerance + RelativeTolerance * Math.Abs((double)e);
        static bool SameResource(Resource a, int width, int height, string format) => a != null && a.width == width && a.height == height && a.format == format && a.mipLevels == 1 && a.arraySize == 1 && a.samples == 1;
        static bool Same(FileId a, FileId b) => a != null && b != null && SamePath(a.path, b.path) && a.sha256 == b.sha256;
        static bool SamePath(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        static bool SameDispatch(Dispatch a, Dispatch b) => a != null && b != null && a.x == b.x && a.y == b.y && a.z == b.z;
        static byte[] FloatBytes(float[] values) { var raw = new byte[values.Length * 4]; Buffer.BlockCopy(values, 0, raw, 0, raw.Length); return raw; }
        static void Release(Texture texture) { if (texture == null) return; if (texture is RenderTexture target) target.Release(); Object.DestroyImmediate(texture); }
        static void CheckCompute(ComputeShader shader) { var messages = ShaderUtil.GetComputeShaderMessages(shader); foreach (var m in messages) result.compilerMessages.Add(m.severity + ":" + m.file + ":" + m.line + ":" + m.message); Require(!messages.Any(m => m.severity.ToString() == "Error"), "Compute compilation failed."); }
        static string Argument(string[] args, string flag) { int at = Array.IndexOf(args, flag); Require(at >= 0 && at + 1 < args.Length, "Missing " + flag); return args[at + 1]; }
        static byte[] ReadHashed(FileId id) { Require(id != null && Path.IsPathRooted(id.path ?? "") && id.sha256?.Length == 64, "Missing absolute file/SHA256 identity."); byte[] raw = File.ReadAllBytes(id.path); Require(Hash(raw) == id.sha256 && (id.bytes == 0 || id.bytes == raw.Length), "Pinned input file changed: " + id.path); return raw; }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        static bool Safe(string name) => !string.IsNullOrWhiteSpace(name) && name == Path.GetFileName(name) && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        static string Save(string name, byte[] raw) { Require(Safe(name), "Unsafe diagnostic filename."); string path = Path.Combine(output, name); Require(!File.Exists(path), "Preserve diagnostic: " + path); File.WriteAllBytes(path, raw); return path; }
        static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }

        const string TransportSource = @"// Independent transport only; no original DoF arithmetic.
#pragma kernel Calibrate
#pragma kernel UploadPackedR11
#pragma only_renderers d3d11
RWTexture2D<float4> _CalibrationOutput;
[numthreads(8,8,1)]
void Calibrate(uint3 id:SV_DispatchThreadID)
{
    if(id.x>=13 || id.y>=9) return;
    _CalibrationOutput[id.xy]=float4(id.x+2*id.y+1,id.y+1,id.x+1,1);
}
StructuredBuffer<uint> _PackedInput;
RWTexture2D<float3> _PackedUpload;
int2 _UploadSize;
float DecodePacked(uint value,uint mantissaBits)
{
    uint m=value&((1u<<mantissaBits)-1u),e=value>>mantissaBits;
    if(e==0u) return float(m)*asfloat((127u-14u-mantissaBits)<<23u);
    if(e==31u) return asfloat(0x7f800000u|(m<<(23u-mantissaBits)));
    return asfloat(((e+112u)<<23u)|(m<<(23u-mantissaBits)));
}
[numthreads(8,8,1)]
void UploadPackedR11(uint3 id:SV_DispatchThreadID)
{
    if(id.x>=uint(_UploadSize.x)||id.y>=uint(_UploadSize.y)) return;
    uint value=_PackedInput[id.y*uint(_UploadSize.x)+id.x];
    _PackedUpload[id.xy]=float3(DecodePacked(value&2047u,6u),DecodePacked((value>>11u)&2047u,6u),DecodePacked((value>>22u)&1023u,5u));
}";
    }
}
