#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Pipeline script-run entry. Direct production arithmetic versus
    /// independently executed, modified original-token DXBC slices. No CPU MAD
    /// expectation, scene operation, asset import, editor exit or camera render.</summary>
    public static class EndfieldNativeRimTintChecks
    {
        const string FrozenPrepareSHA256 = "84f30e84b4215ab70bf4a2d12639692e4cfe44388e5f072c35f66f077be2ac6b";
        const string FrozenEnergyPrepareSHA256 = "04712ca9d441e14e54f82e4ceded7efc176c49ed195735da102e9cdb5fb73872";
        const string FrozenDiagnosticShaderSHA256 = "6faa732f18bf150fa5d1159bd21f4482500ab9d1d39eab19281e98bbbdea255a";
        const string OracleDirectory = "TestResults/ArdeliaFurSource/RimTint/NativeOracle";
        const string EnergyOracleDirectory = "TestResults/ArdeliaFurSource/RimTint/NativeOracleEnergy";
        const string ReportDirectory = "TestResults/ArdeliaFurSource/RimTint";
        const string ModulePath = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeRimTint.hlsl";
        const string ShaderName = "Hidden/HoShader/Endfield/Tests/NativeRimTint";
        static readonly string[] Stages = { "first", "final" };
        static readonly string[] EnergyMetallicBits = { "00000000", "3ddce3f7", "3ed57c27", "3b265789", "3e7afdd2", "3f000000", "3f800000", "be800000", "3fa00000" };
        static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings { ContractResolver = new FieldsOnlyResolver() };

        [Serializable] class Proof { public string path, sha256; public int bytes; }
        [Serializable] sealed class Upload : Proof { public int Slot; public string Stage; }
        [Serializable] sealed class Slice : Proof
        {
            public string branch, stage; public Proof source;
            public bool copiedInstructionBytesIdentical, finalMADPairAdjacent, offlineContainerValidationPassed;
            public bool originalWholeShaderUnchanged, wrapperAndSignaturesModified;
        }
        [Serializable] sealed class StageFixture { public Proof job; public string shaderKey, result; }
        [Serializable] sealed class Fixture
        {
            public string id, branch, category, controlPurpose; public bool designatedCounterexampleInput;
            public float[] prelight; public float strength, metallic, midpoint;
            public string[] prelightFloat32Bits; public string strengthFloat32Bits, metallicFloat32Bits;
            public Dictionary<string, StageFixture> stages; public Upload[] constantUploads;
        }
        [Serializable] sealed class ControlInputProvenance
        { public Proof sourceAudit; public string[] metallicFloat32Bits; public bool numericExpectedFieldsConsumed; }
        [Serializable] sealed class Prepared
        {
            public string schema, scope, runner;
            public bool prepared, gpuExecuted, originalWholeShaderUnchanged, wrapperAndSignaturesModified;
            public bool cpuExpectedRGBGenerated, runnerSourceEqualsToolSource;
            public int caseCount, jobCount;
            public Proof sourceHairFixture, preparer, vertexShader;
            public Proof[] runnerIdentity;
            public Dictionary<string, Proof> sourcePrograms;
            public Dictionary<string, Slice> shaders;
            public Fixture[] cases; public string[] executionOrder;
            public Proof parentPrepareManifest; public Proof[] v1FrozenIdentities; public ControlInputProvenance sourceControlInputProvenance;
            public bool newShaderCompilationPerformed, v1ShadersModified, v1FrozenFilesUnchangedAfterPreparation;
        }
        [Serializable] sealed class Observation
        { public Proof raw, replay; public string[] float32Bits; }
        [Serializable] sealed class AuditRow
        { public string id; public bool passed; public string[] errors; public Dictionary<string, Observation> observations; }
        [Serializable] sealed class Audit
        {
            public string schema; public bool complete, passed, sameAdapterAcrossOracleJobs;
            public bool originalWholeShaderUnchanged, cpuExpectedRGBGenerated;
            public int caseCount, completedJobCount, expectedJobCount;
            public string[] hardwareAdapters, missing; public AuditRow[] rows;
            public Proof parentPrepareManifest; public bool v1FrozenFilesUnchanged, newShaderCompilationPerformed;
        }
        [Serializable] sealed class JobConstant { public int Slot; public string Stage, RawPath; }
        [Serializable] sealed class Job
        {
            public string Label, Output, PixelShader, PixelSha256, VertexShader, VertexSha256, TargetFormat;
            public int Width, Height, RenderTargets; public JobConstant[] Constants;
        }
        [Serializable] sealed class ReplayShader { public string path, sha256; public int length; }
        [Serializable] sealed class ReplayConstant { public int Slot, bytes; public string Stage, sha256; }
        [Serializable] sealed class ReplayTarget
        { public int index, width, height, nonfiniteComponents; public string path, sha256, format; }
        [Serializable] sealed class Replay
        {
            public string schema, label, input, inputSha256, adapter;
            public bool passed, varyingSignatureValidated; public int drawCount;
            public ReplayShader pixelShader, vertexShader; public ReplayConstant[] constants; public ReplayTarget[] renderTargets;
        }
        sealed class ValidatedCase
        { public Fixture fixture; public readonly byte[][] nativeRaw = new byte[2][]; }
        [Serializable] sealed class Mismatch
        {
            public string id, branch, stage, lane, actualProductionGPUFloat32Bits, actualNativeGPUFloat32Bits;
            public float actualProductionGPU, actualNativeGPU;
        }
        [Serializable] sealed class Row
        {
            public string id, branch, stage, nativeRawPath, nativeRawSHA256, metallicFloat32Bits, controlPurpose;
            public float[] actualProductionGPU, actualNativeGPU, actualRoundedControlGPU;
            public string[] actualProductionGPUFloat32Bits, actualNativeGPUFloat32Bits, actualRoundedControlGPUFloat32Bits;
            public int productionMismatchLanes, controlNativeDifferenceLanes, controlProductionDifferenceLanes;
        }
        [Serializable] sealed class NativeUnclampedEnergyControl
        {
            public string metallicFloat32Bits, clampedEndpointMetallicFloat32Bits, rawNativeEnergyFloat32Bits, endpointNativeEnergyFloat32Bits;
            public bool energyBitsDiffer;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-rim-tint-production-gpu-v1";
            public string scope = "Direct production EndfieldNativeRimTint.hlsl versus modified controlled original-token DXBC slices. "
                + "108 input cases; separate first-MAD and final two-MAD jobs; RGB=offset/tint, A=energy. "
                + "Reference values come only from validated native GPU raw readbacks. No whole original PS, full material/caller/scene acceptance or CPU expected RGB.";
            public string controlScope = "Optional explicit roundedProduct-minusMidpoint GPU negative control: precise separate MUL and subtraction, followed by production final MAD. "
                + "Its measured differences do not establish the old complete shader's current output.";
            public string error, graphicsApi, unityVersion, unityAdapter, unityDeviceVersion, nativeAdapter;
            public string adapterIdentityBasis = "Exact trimmed native DXGI adapter description and Unity graphicsDeviceName match; native replay does not expose adapter LUID.";
            public string prepareSHA256, nativeAuditSHA256, sourceHairFixtureSHA256, productionModuleSHA256, diagnosticShaderSHA256, parentPrepareSHA256;
            public string comparison = "All four IEEE-754 float32 lanes must have identical bits; no tolerance or CPU arithmetic oracle.";
            public bool passed, complete, nativeEvidenceFullyValidated, sameAdapter;
            public bool productionModuleDirectlyIncluded, shaderErrorsCheckedAfterEveryDraw, roundedControlRequested;
            public bool energyControlsRequested, nativeUnclampedEnergyControlsQualified;
            public int caseCount, expectedProductionDraws = 216, productionDraws, expectedRoundedControlDraws, roundedControlDraws;
            public int productionMismatchRows, productionMismatchLanes, roundedControlNativeDifferenceRows, roundedControlNativeDifferenceLanes;
            public int roundedControlProductionDifferenceRows, roundedControlProductionDifferenceLanes;
            public int roundedControlFirstNativeDifferenceRows, roundedControlFinalNativeDifferenceRows, roundedControlNativeDifferenceCases;
            public Mismatch firstMismatch;
            public List<Row> rows = new List<Row>();
            public List<NativeUnclampedEnergyControl> nativeUnclampedEnergyControls = new List<NativeUnclampedEnergyControl>();
        }

        public static void RunProduction() { Run(false); }
        public static void RunProductionWithLegacyControl() { Run(true); }
        public static void RunEnergyControls() { Run(false, true); }

        static void Run(bool withRoundedControl, bool energyControls = false)
        {
            int expectedJobs = energyControls ? 18 : 216;
            var report = new Report
            {
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(), unityVersion = Application.unityVersion,
                unityAdapter = SystemInfo.graphicsDeviceName, unityDeviceVersion = SystemInfo.graphicsDeviceVersion,
                roundedControlRequested = withRoundedControl, energyControlsRequested = energyControls,
                expectedProductionDraws = expectedJobs, expectedRoundedControlDraws = withRoundedControl ? expectedJobs : 0
            };
            if (energyControls)
            {
                report.schema = "endfield-native-rim-tint-production-energy-gpu-v1";
                report.scope = "Direct production EndfieldNativeRimTint.hlsl versus the frozen original-token Fur NPR first/final DXBC slices for nine fixed-prelight raw metallic controls, including -0.25 and 1.25. "
                    + "18 production draws; RGB=offset/tint, A=energy; all four float32 lanes compare with validated native GPU raw bytes. Source-audit fields supply input bits only. "
                    + "Native out-of-range energy bits must differ from the same-prelight native metallic=0/1 endpoint bits. No CPU expected RGB, factored-energy GPU negative-control claim or whole original PS acceptance.";
            }
            string output = Environment.GetEnvironmentVariable(energyControls ? "ENDFIELD_NATIVE_RIM_TINT_ENERGY_REPORT" : "ENDFIELD_NATIVE_RIM_TINT_REPORT");
            if (string.IsNullOrWhiteSpace(output)) output = Path.Combine(ReportDirectory,
                energyControls ? "production-energy-gpu.json" : withRoundedControl ? "production-gpu-with-legacy-control.json" : "production-gpu.json");
            Material material = null; RenderTexture target = null; CommandBuffer command = null;
            var oldTarget = RenderTexture.active;
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSRGB = GL.sRGBWrite;
            try
            {
                Need(BitConverter.IsLittleEndian, "Native raw readbacks require the original little-endian D3D11 host.");
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Run serially in the sole original Viewer on D3D11.");
                Need(SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat), "ARGBFloat diagnostic target is unsupported.");
                var cases = ValidateOracle(report, energyControls);
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(ModulePath);
                Need(package != null, "Production NativeRimTint module is not installed.");
                report.productionModuleSHA256 = HashFile(Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldNativeRimTint.hlsl"));
                var shader = Shader.Find(ShaderName);
                Need(shader != null && shader.isSupported, "Root must manually stage the test shader in the original Viewer first.");
                string shaderAsset = AssetDatabase.GetAssetPath(shader);
                Need(!string.IsNullOrWhiteSpace(shaderAsset), "Diagnostic shader has no staged asset path.");
                var shaderPackage = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(shaderAsset);
                string shaderFile = shaderPackage == null ? Path.GetFullPath(shaderAsset)
                    : Path.Combine(shaderPackage.resolvedPath, shaderAsset.Substring(shaderPackage.assetPath.Length).TrimStart('/', '\\'));
                report.diagnosticShaderSHA256 = HashFile(shaderFile);
                Need(EqualHash(report.diagnosticShaderSHA256, FrozenDiagnosticShaderSHA256), "Stage the exact diagnostic shader bytes that directly include the production module.");
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                Need(material.passCount == 4, "Expected two production passes plus two explicit rounded-product control passes.");
                ShaderUtil.allowAsyncCompilation = false; GL.sRGBWrite = false;
                for (int pass = 0; pass < (withRoundedControl ? 4 : 2); pass++) { ShaderUtil.CompilePass(material, pass, true); CheckShader(shader); }
                target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1, useMipMap = false, autoGenerateMips = false };
                Need(target.Create(), "Unable to allocate one-pixel ARGBFloat diagnostic.");
                command = new CommandBuffer { name = "Native original-token rim tint bit comparison" };
                var controlDifferentCases = new HashSet<string>(StringComparer.Ordinal);
                foreach (var validated in cases)
                {
                    var fixture = validated.fixture;
                    material.SetVector("_Prelight", new Vector4(InputFloat(fixture.prelightFloat32Bits[0]), InputFloat(fixture.prelightFloat32Bits[1]), InputFloat(fixture.prelightFloat32Bits[2]), 0));
                    material.SetFloat("_Metallic", InputFloat(fixture.metallicFloat32Bits));
                    material.SetFloat("_Strength", InputFloat(fixture.strengthFloat32Bits)); material.SetFloat("_Midpoint", fixture.midpoint);
                    for (int stageIndex = 0; stageIndex < 2; stageIndex++)
                    {
                        string stage = Stages[stageIndex]; var nativeRaw = validated.nativeRaw[stageIndex];
                        var productionRaw = Draw(stageIndex); report.productionDraws++;
                        var proof = fixture.stages[stage].result;
                        var row = new Row
                        {
                            id = fixture.id, branch = fixture.branch, stage = stage,
                            metallicFloat32Bits = fixture.metallicFloat32Bits, controlPurpose = fixture.controlPurpose,
                            nativeRawPath = Path.Combine(Path.GetDirectoryName(proof), "rt0.raw"), nativeRawSHA256 = HashBytes(nativeRaw),
                            actualNativeGPU = Floats(nativeRaw), actualNativeGPUFloat32Bits = Bits(nativeRaw),
                            actualProductionGPU = Floats(productionRaw), actualProductionGPUFloat32Bits = Bits(productionRaw)
                        };
                        for (int lane = 0; lane < 4; lane++)
                        {
                            if (U32(productionRaw, lane) == U32(nativeRaw, lane)) continue;
                            row.productionMismatchLanes++; report.productionMismatchLanes++;
                            if (report.firstMismatch == null) report.firstMismatch = new Mismatch
                            {
                                id = fixture.id, branch = fixture.branch, stage = stage, lane = "RGBA"[lane].ToString(),
                                actualProductionGPU = row.actualProductionGPU[lane], actualNativeGPU = row.actualNativeGPU[lane],
                                actualProductionGPUFloat32Bits = row.actualProductionGPUFloat32Bits[lane], actualNativeGPUFloat32Bits = row.actualNativeGPUFloat32Bits[lane]
                            };
                        }
                        if (row.productionMismatchLanes != 0) report.productionMismatchRows++;
                        if (withRoundedControl)
                        {
                            var controlRaw = Draw(stageIndex + 2); report.roundedControlDraws++;
                            row.actualRoundedControlGPU = Floats(controlRaw); row.actualRoundedControlGPUFloat32Bits = Bits(controlRaw);
                            for (int lane = 0; lane < 4; lane++)
                            {
                                if (U32(controlRaw, lane) != U32(nativeRaw, lane)) row.controlNativeDifferenceLanes++;
                                if (U32(controlRaw, lane) != U32(productionRaw, lane)) row.controlProductionDifferenceLanes++;
                            }
                            report.roundedControlNativeDifferenceLanes += row.controlNativeDifferenceLanes;
                            report.roundedControlProductionDifferenceLanes += row.controlProductionDifferenceLanes;
                            if (row.controlNativeDifferenceLanes != 0)
                            {
                                report.roundedControlNativeDifferenceRows++; controlDifferentCases.Add(fixture.id);
                                if (stageIndex == 0) report.roundedControlFirstNativeDifferenceRows++; else report.roundedControlFinalNativeDifferenceRows++;
                            }
                            if (row.controlProductionDifferenceLanes != 0) report.roundedControlProductionDifferenceRows++;
                        }
                        report.rows.Add(row);
                    }
                }
                report.roundedControlNativeDifferenceCases = controlDifferentCases.Count;
                Need(report.productionDraws == report.expectedProductionDraws && report.roundedControlDraws == report.expectedRoundedControlDraws, "Incomplete GPU draw inventory.");
                report.complete = report.productionModuleDirectlyIncluded = report.shaderErrorsCheckedAfterEveryDraw = true;
                Need(report.productionMismatchLanes == 0, "Native rim tint float32 bit mismatch: " + JsonConvert.SerializeObject(report.firstMismatch, JsonSettings));
                report.passed = true;
                Debug.Log("ZMD_NATIVE_RIM_TINT_PRODUCTION_GPU_PASS draws=" + report.productionDraws + " mismatchedLanes=0 controlDraws=" + report.roundedControlDraws
                    + " controlNativeDifferentRows=" + report.roundedControlNativeDifferenceRows + " controlNativeDifferentLanes=" + report.roundedControlNativeDifferenceLanes);

                byte[] Draw(int pass)
                {
                    command.Clear(); command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, 1, 1));
                    command.ClearRenderTarget(false, true, Color.magenta);
                    command.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 3, 1);
                    Graphics.ExecuteCommandBuffer(command); CheckShader(shader);
                    var readback = AsyncGPUReadback.Request(target, 0); readback.WaitForCompletion();
                    Need(!readback.hasError && readback.GetData<byte>().Length == 16, "Native RGBAFloat readback failed.");
                    var bytes = new byte[16]; readback.GetData<byte>().CopyTo(bytes); return bytes;
                }
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync; GL.sRGBWrite = oldSRGB; RenderTexture.active = oldTarget;
                command?.Release();
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
                File.WriteAllText(output, JsonConvert.SerializeObject(report, Formatting.Indented, JsonSettings) + "\n");
            }
        }

        static List<ValidatedCase> ValidateOracle(Report report, bool energyControls)
        {
            int expectedCases = energyControls ? 9 : 108, expectedJobs = expectedCases * 2;
            string directory = Environment.GetEnvironmentVariable(energyControls ? "ENDFIELD_NATIVE_RIM_TINT_ENERGY_ORACLE_DIRECTORY" : "ENDFIELD_NATIVE_RIM_TINT_ORACLE_DIRECTORY");
            if (string.IsNullOrWhiteSpace(directory)) directory = energyControls ? EnergyOracleDirectory : OracleDirectory;
            string preparePath = Path.Combine(directory, "prepare-report.json"), auditPath = Path.Combine(directory, "result-audit.json");
            report.prepareSHA256 = HashFile(preparePath); report.nativeAuditSHA256 = HashFile(auditPath);
            Need(EqualHash(report.prepareSHA256, energyControls ? FrozenEnergyPrepareSHA256 : FrozenPrepareSHA256), "Frozen native input fixture/prepare report SHA changed.");
            var data = Read<Prepared>(preparePath); var audit = Read<Audit>(auditPath);
            Need(data.schema == (energyControls ? "endfield-rim-tint-native-energy-controls-v1" : "endfield-rim-tint-native-token-slices-v1") && data.prepared && !data.gpuExecuted
                && !data.originalWholeShaderUnchanged && data.wrapperAndSignaturesModified && !data.cpuExpectedRGBGenerated
                && data.runnerSourceEqualsToolSource && data.caseCount == expectedCases && data.jobCount == expectedJobs
                && data.cases?.Length == expectedCases && data.executionOrder?.Length == expectedJobs, "Require the frozen " + expectedCases + "-case/" + expectedJobs + "-job modified original-token inventory.");
            Need(audit.schema == (energyControls ? "endfield-rim-tint-native-energy-control-result-audit-v1" : "endfield-rim-tint-native-token-result-audit-v1") && audit.complete && audit.passed
                && audit.caseCount == expectedCases && audit.completedJobCount == expectedJobs && audit.expectedJobCount == expectedJobs && audit.rows?.Length == expectedCases
                && audit.missing?.Length == 0 && audit.sameAdapterAcrossOracleJobs && audit.hardwareAdapters?.Length == 1
                && !audit.originalWholeShaderUnchanged && !audit.cpuExpectedRGBGenerated, "Native result audit must be complete and passed for all " + expectedJobs + " jobs.");
            if (energyControls)
            {
                CheckProof(data.parentPrepareManifest); CheckProof(audit.parentPrepareManifest);
                Need(EqualHash(data.parentPrepareManifest.sha256, FrozenPrepareSHA256) && EqualHash(audit.parentPrepareManifest.sha256, FrozenPrepareSHA256)
                    && SamePath(data.parentPrepareManifest.path, audit.parentPrepareManifest.path) && data.v1FrozenIdentities?.Length == 15
                    && data.v1FrozenFilesUnchangedAfterPreparation && audit.v1FrozenFilesUnchanged && !data.newShaderCompilationPerformed
                    && !audit.newShaderCompilationPerformed && !data.v1ShadersModified, "Energy controls must preserve the frozen parent v1 files and reuse its original-token shaders.");
                foreach (var proof in data.v1FrozenIdentities) CheckProof(proof);
                var provenance = data.sourceControlInputProvenance;
                Need(provenance != null && !provenance.numericExpectedFieldsConsumed
                    && provenance.metallicFloat32Bits?.SequenceEqual(EnergyMetallicBits, StringComparer.Ordinal) == true, "Energy controls must use the nine frozen source-audit input bit patterns only.");
                CheckProof(provenance.sourceAudit); report.parentPrepareSHA256 = data.parentPrepareManifest.sha256;
            }
            report.nativeAdapter = audit.hardwareAdapters[0];
            Need(!string.IsNullOrWhiteSpace(report.nativeAdapter) && string.Equals(report.nativeAdapter.Trim(), SystemInfo.graphicsDeviceName.Trim(), StringComparison.Ordinal),
                "Native oracle and Unity D3D11 hardware adapter descriptions differ: native=" + report.nativeAdapter + " Unity=" + SystemInfo.graphicsDeviceName);
            report.sameAdapter = true;
            CheckProof(data.sourceHairFixture); report.sourceHairFixtureSHA256 = data.sourceHairFixture.sha256;
            CheckProof(data.preparer); CheckProof(data.vertexShader);
            Need(data.sourcePrograms?.Count == 2 && data.runnerIdentity?.Length == 4 && data.shaders?.Count == (energyControls ? 2 : 8), "Missing original PS/runner/slice identities.");
            foreach (var source in data.sourcePrograms.Values) CheckProof(source);
            foreach (var identity in data.runnerIdentity) CheckProof(identity);
            Need(data.runnerIdentity.Any(identity => SamePath(identity.path, data.runner)), "Runner executable is not frozen.");
            foreach (var pair in data.shaders)
            {
                var slice = pair.Value; CheckProof(slice); CheckProof(slice.source);
                Need(pair.Key == slice.branch + "/" + slice.stage && slice.copiedInstructionBytesIdentical && slice.offlineContainerValidationPassed
                    && slice.finalMADPairAdjacent == (slice.stage == "final") && !slice.originalWholeShaderUnchanged && slice.wrapperAndSignaturesModified,
                    "Unvalidated or misidentified original-token slice: " + pair.Key);
                Need(EqualHash(slice.source.sha256, data.sourcePrograms[slice.branch.Split('-')[0]].sha256), "Slice source PS identity differs.");
            }
            Need(audit.rows.All(row => row != null && !string.IsNullOrWhiteSpace(row.id)) && audit.rows.Select(row => row.id).Distinct(StringComparer.Ordinal).Count() == expectedCases,
                "Duplicate or missing audit case identities.");
            var auditById = audit.rows.ToDictionary(row => row.id, StringComparer.Ordinal);
            var validated = new List<ValidatedCase>(); var seen = new HashSet<string>(StringComparer.Ordinal); int jobIndex = 0;
            foreach (var fixture in data.cases)
            {
                Need(fixture != null && seen.Add(fixture.id) && auditById.ContainsKey(fixture.id), "Duplicate/missing prepared case identity.");
                ValidateInputs(fixture);
                var audited = auditById[fixture.id];
                Need(audited.passed && audited.errors?.Length == 0 && audited.observations?.Count == 2 && fixture.stages?.Count == 2, "Native case audit is incomplete: " + fixture.id);
                var item = new ValidatedCase { fixture = fixture };
                for (int stageIndex = 0; stageIndex < 2; stageIndex++)
                {
                    string stage = Stages[stageIndex];
                    Need(fixture.stages.ContainsKey(stage) && audited.observations.ContainsKey(stage), "Missing first/final stage: " + fixture.id);
                    var entry = fixture.stages[stage]; var observation = audited.observations[stage];
                    Need(entry.shaderKey == fixture.branch + "/" + stage && data.shaders.ContainsKey(entry.shaderKey), "Case slice selection differs.");
                    var slice = data.shaders[entry.shaderKey]; CheckProof(entry.job);
                    Need(SamePath(entry.job.path, data.executionOrder[jobIndex++]), "Frozen native execution order differs.");
                    var job = Read<Job>(entry.job.path);
                    Need(job.Label == fixture.id + "-" + stage && SamePath(Path.Combine(job.Output, "replay-report.json"), entry.result)
                        && job.Width == 1 && job.Height == 1 && job.RenderTargets == 1 && job.TargetFormat == "R32G32B32A32_Float"
                        && SamePath(job.PixelShader, slice.path) && EqualHash(job.PixelSha256, slice.sha256)
                        && SamePath(job.VertexShader, data.vertexShader.path) && EqualHash(job.VertexSha256, data.vertexShader.sha256), "Frozen native job PS/VS/target differs: " + job.Label);
                    Need(job.Constants?.Length == 2 && fixture.constantUploads.All(upload => job.Constants.Count(value => value.Slot == upload.Slot
                        && value.Stage == upload.Stage && SamePath(value.RawPath, upload.path)) == 1), "Frozen job CB binding differs: " + job.Label);
                    CheckProof(observation.replay); CheckProof(observation.raw);
                    Need(SamePath(observation.replay.path, entry.result) && observation.raw.bytes == 16 && SamePath(observation.raw.path, Path.Combine(job.Output, "rt0.raw")), "Native observation path/extent differs.");
                    var replay = Read<Replay>(entry.result);
                    Need(replay.schema == "endfield-native-dxbc-replay-v1" && replay.passed && replay.varyingSignatureValidated && replay.drawCount == 1
                        && replay.label == job.Label && SamePath(replay.input, entry.job.path) && EqualHash(replay.inputSha256, entry.job.sha256)
                        && string.Equals(replay.adapter, report.nativeAdapter, StringComparison.Ordinal), "Native replay completion/job/adapter differs: " + job.Label);
                    Need(replay.pixelShader != null && SamePath(replay.pixelShader.path, slice.path) && EqualHash(replay.pixelShader.sha256, slice.sha256)
                        && replay.pixelShader.length == slice.bytes && replay.vertexShader != null && SamePath(replay.vertexShader.path, data.vertexShader.path)
                        && EqualHash(replay.vertexShader.sha256, data.vertexShader.sha256) && replay.vertexShader.length == data.vertexShader.bytes, "Executed PS/VS identity differs: " + job.Label);
                    Need(replay.constants?.Length == 2 && fixture.constantUploads.All(upload => replay.constants.Count(value => value.Slot == upload.Slot
                        && value.Stage == upload.Stage && value.bytes == upload.bytes && EqualHash(value.sha256, upload.sha256)) == 1), "Executed CB upload identity differs: " + job.Label);
                    Need(replay.renderTargets?.Length == 1, "Native replay target inventory differs.");
                    var target = replay.renderTargets[0];
                    Need(target.index == 0 && target.width == 1 && target.height == 1 && target.format == "R32G32B32A32_Float" && target.nonfiniteComponents == 0
                        && SamePath(target.path, observation.raw.path) && EqualHash(target.sha256, observation.raw.sha256), "Executed raw target identity differs: " + job.Label);
                    var raw = File.ReadAllBytes(observation.raw.path);
                    Need(observation.float32Bits?.Length == 4 && Enumerable.Range(0, 4).All(lane => U32(raw, lane) == ParseBits(observation.float32Bits[lane])
                        && float.IsFinite(BitConverter.ToSingle(raw, lane * 4))), "Audited native GPU bits differ from raw target bytes.");
                    item.nativeRaw[stageIndex] = raw;
                }
                Need(U32(item.nativeRaw[0], 3) == U32(item.nativeRaw[1], 3), "Native first/final energy bits differ: " + fixture.id);
                validated.Add(item);
            }
            Need(jobIndex == expectedJobs, "Native job inventory count differs.");
            if (energyControls) ValidateEnergyControls(data, validated, report);
            else Need(data.cases.Count(fixture => fixture.category == "original-hair18-inputs-only") == 18
                && data.cases.Count(fixture => fixture.category == "fur-metallic-energy-controlled-inputs") == 90, "Native case inventory count differs.");
            report.caseCount = validated.Count; report.nativeEvidenceFullyValidated = true; return validated;
        }

        static void ValidateEnergyControls(Prepared data, List<ValidatedCase> validated, Report report)
        {
            Need(data.cases.Select(fixture => fixture.metallicFloat32Bits).SequenceEqual(EnergyMetallicBits, StringComparer.Ordinal)
                && data.cases.All(fixture => fixture.branch == "fur-npr" && fixture.category == "fur-energy-mad-and-unclamped-controls"
                    && fixture.prelightFloat32Bits.SequenceEqual(new[] { "3f051eb8", "3e0c49ba", "3fa7ae14" }, StringComparer.Ordinal)
                    && fixture.strengthFloat32Bits == "3f4ccccd" && fixture.midpoint == .5f
                    && fixture.designatedCounterexampleInput == (fixture.metallicFloat32Bits == "3ddce3f7" || fixture.metallicFloat32Bits == "3e7afdd2")), "Energy control branch/input inventory differs.");
            var parent = Read<Prepared>(data.parentPrepareManifest.path);
            Need(SamePath(data.vertexShader.path, parent.vertexShader.path) && EqualHash(data.vertexShader.sha256, parent.vertexShader.sha256)
                && data.shaders.All(pair => parent.shaders.ContainsKey(pair.Key) && SamePath(pair.Value.path, parent.shaders[pair.Key].path)
                    && EqualHash(pair.Value.sha256, parent.shaders[pair.Key].sha256)), "Energy oracle PS/VS must reuse the exact parent v1 files.");
            var byMetallic = validated.ToDictionary(item => item.fixture.metallicFloat32Bits, StringComparer.Ordinal);
            foreach (var pair in new[] { new[] { "be800000", "00000000" }, new[] { "3fa00000", "3f800000" } })
            {
                var raw = byMetallic[pair[0]]; var endpoint = byMetallic[pair[1]];
                // Both operands are observed native GPU energy lanes. No CPU
                // energy expression or source-audit expected field is evaluated.
                bool different = U32(raw.nativeRaw[0], 3) != U32(endpoint.nativeRaw[0], 3);
                report.nativeUnclampedEnergyControls.Add(new NativeUnclampedEnergyControl
                {
                    metallicFloat32Bits = pair[0], clampedEndpointMetallicFloat32Bits = pair[1],
                    rawNativeEnergyFloat32Bits = Bits(raw.nativeRaw[0])[3], endpointNativeEnergyFloat32Bits = Bits(endpoint.nativeRaw[0])[3], energyBitsDiffer = different
                });
                Need(different, "Native raw metallic control does not distinguish clamping: " + pair[0]);
            }
            report.nativeUnclampedEnergyControlsQualified = report.nativeUnclampedEnergyControls.Count == 2;
        }

        static void ValidateInputs(Fixture fixture)
        {
            Need(new[] { "hair-auto", "hair-npr", "fur-auto", "fur-npr" }.Contains(fixture.branch), "Unknown original arithmetic branch.");
            bool auto = fixture.branch.EndsWith("-auto", StringComparison.Ordinal); int sourceSlot = auto ? 1 : 3;
            Need(fixture.prelight?.Length == 3 && fixture.prelightFloat32Bits?.Length == 3 && fixture.constantUploads?.Length == 2
                && BitConverter.SingleToInt32Bits(fixture.midpoint) == BitConverter.SingleToInt32Bits(auto ? .25f : .5f), "Controlled input layout/midpoint differs: " + fixture.id);
            for (int lane = 0; lane < 3; lane++) Need(FloatBits(fixture.prelight[lane]) == ParseBits(fixture.prelightFloat32Bits[lane]) && float.IsFinite(fixture.prelight[lane]), "Prelight float32 input bits differ.");
            Need(FloatBits(fixture.strength) == ParseBits(fixture.strengthFloat32Bits) && FloatBits(fixture.metallic) == ParseBits(fixture.metallicFloat32Bits)
                && float.IsFinite(fixture.strength) && float.IsFinite(fixture.metallic), "Strength/metallic float32 input bits differ.");
            Need(fixture.constantUploads.Count(upload => upload.Slot == sourceSlot && upload.Stage == "PS") == 1
                && fixture.constantUploads.Count(upload => upload.Slot == 13 && upload.Stage == "PS") == 1, "Original/control CB slots differ.");
            foreach (var upload in fixture.constantUploads) CheckProof(upload);
            var control = File.ReadAllBytes(fixture.constantUploads.Single(upload => upload.Slot == 13).path);
            Need(control.Length == 32 && Enumerable.Range(0, 3).All(lane => U32(control, lane) == ParseBits(fixture.prelightFloat32Bits[lane]))
                && U32(control, 4) == ParseBits(fixture.metallicFloat32Bits) && new[] { 3, 5, 6, 7 }.All(lane => U32(control, lane) == 0), "Controlled prelight/metallic CB bytes differ.");
            var source = File.ReadAllBytes(fixture.constantUploads.Single(upload => upload.Slot == sourceSlot).path);
            int strengthLane = auto ? 119 * 4 + 2 : 6 * 4 + 1;
            Need(source.Length == 16 * (auto ? 141 : 2054) && U32(source, strengthLane) == ParseBits(fixture.strengthFloat32Bits), "Original strength CB operand differs.");
            for (int lane = 0; lane < source.Length / 4; lane++) if (lane != strengthLane) Need(U32(source, lane) == 0, "Unexpected nonzero original strength CB component.");
            if (fixture.branch.StartsWith("hair-", StringComparison.Ordinal)) Need(ParseBits(fixture.metallicFloat32Bits) == 0, "Hair's fixed 0.96 energy requires metallic zero in this production adapter.");
        }

        static T Read<T>(string path) where T : class
        { var value = JsonConvert.DeserializeObject<T>(File.ReadAllText(path), JsonSettings); Need(value != null, "Empty evidence document: " + path); return value; }
        static void CheckProof(Proof proof)
        {
            Need(proof != null && !string.IsNullOrWhiteSpace(proof.path) && proof.bytes > 0 && File.Exists(proof.path), "Missing frozen evidence file.");
            var raw = File.ReadAllBytes(proof.path);
            Need(raw.Length == proof.bytes && EqualHash(HashBytes(raw), proof.sha256), "Frozen evidence bytes/SHA changed: " + proof.path);
        }
        static uint ParseBits(string value)
        { Need(value != null && value.Length == 8, "Expected eight hexadecimal float32 bits."); return uint.Parse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture); }
        static float InputFloat(string bits) { return BitConverter.Int32BitsToSingle(unchecked((int)ParseBits(bits))); }
        static uint FloatBits(float value) { return unchecked((uint)BitConverter.SingleToInt32Bits(value)); }
        static uint U32(byte[] bytes, int lane) { return BitConverter.ToUInt32(bytes, lane * 4); }
        static float[] Floats(byte[] bytes) { return Enumerable.Range(0, 4).Select(lane => BitConverter.ToSingle(bytes, lane * 4)).ToArray(); }
        static string[] Bits(byte[] bytes) { return Enumerable.Range(0, 4).Select(lane => U32(bytes, lane).ToString("x8", CultureInfo.InvariantCulture)).ToArray(); }
        static bool EqualHash(string first, string second)
        { return first != null && first.Length == 64 && second != null && second.Length == 64 && string.Equals(first, second, StringComparison.OrdinalIgnoreCase); }
        static bool SamePath(string first, string second)
        { return !string.IsNullOrWhiteSpace(first) && !string.IsNullOrWhiteSpace(second) && string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase); }
        static string HashFile(string path) { return HashBytes(File.ReadAllBytes(path)); }
        static string HashBytes(byte[] bytes)
        { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void CheckShader(Shader shader)
        { foreach (var message in ShaderUtil.GetShaderMessages(shader)) Need(message.severity.ToString() != "Error", message.message); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        sealed class FieldsOnlyResolver : DefaultContractResolver
        { protected override List<MemberInfo> GetSerializableMembers(Type type) { return type.GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>().ToList(); } }
    }
}
