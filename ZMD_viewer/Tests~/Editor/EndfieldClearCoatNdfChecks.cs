using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Root owns staging/execution in the sole Viewer. Native modified
    /// original-token GPU outputs are the only expected values; the old main
    /// NDF is rendered separately as a diagnostic, never used as an oracle.</summary>
    public static class EndfieldClearCoatNdfChecks
    {
        const string FrozenPrepareSHA256 = "d532fbfe5cae1caf2eb4e058c44850b6e667d4a3584f9c991dc043da69dcbe1d";
        const string FrozenAuditPolicySHA256 = "1845e874c187cd76e875ae37c2c4e3b0761016a0a6618ef7c7c0a75b632a085b";
        const string FrozenResultAuditSHA256 = "69223b7b072efa71a64ca694a2b12f7bc420601c0094b079d637df1a57bc5617";
        const string FrozenModuleSHA256 = "b1fcbcf8f5e141b4a3c07c53d326e93bcdcce5d44ba70aa86ff53606bea7e4f3";
        const string FrozenShaderSHA256 = "b55efe82715ebf16bfbb618dfe802c28f8ed023f3c293e5152dc858e14e23b25";
        const string SourceSHA256 = "a49e7666f087e5d8f703d61d103dec548028be4d325dd970929a047e0c516592";
        const string ModulePath = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldClearCoatCore.hlsl";
        const string ShaderName = "Hidden/HoShader/Endfield/Tests/ClearCoatNdf";
        const int CaseCount = 56;
        static readonly string[] PassNames = { "ProductionRaw", "ProductionSmoothness", "LegacyRawDiagnostic", "LegacySmoothnessDiagnostic" };

        sealed class ValidatedCase
        {
            public JObject fixture, nativeRawProof;
            public byte[] material, control, native;
            public bool smoothness, capturedSmoothnessProfile;
            public bool normalReplayCompleted, adapterVerified;
            public int noHLane, alphaSquaredLane;
        }

        public static void RunProduction()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            string root = Path.Combine(project, "TestResults/YvonneClearCoat");
            string output = Path.Combine(root, "production-gpu.json");
            var rows = new JArray(); var identities = new List<JObject>();
            var report = new JObject
            {
                ["schema"] = "endfield-clearcoat-ndf-production-gpu-v1", ["passed"] = false, ["complete"] = false,
                ["utc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ["scope"] = "56 controlled production draws directly including EndfieldClearCoatCore.hlsl: raw NoH/alphaSquared or original smoothness prefix through Alpha then a GPU square. All RGBA float32 bits compare with source raw. The55 normal same-adapter native replays qualify production; one extra fresh +Inf raw observation whose runner JSON serialization failed is a separate diagnostic with no completed replay, device-CB-upload or adapter proof. Another56 legacy expanded/clamp/epsilon draws are sensitivity diagnostics only.",
                ["boundary"] = "The full56 formal native replay suite did not pass. Original signatures/wrappers/cutpoint inputs modified; no CPU expected NDF, NaN/Inf filtering, tolerance, texture sampling, whole PS, actual Forward, source skin/geometry/pose, scene or captured-frame acceptance.",
                ["unity"] = Application.unityVersion, ["graphicsApi"] = SystemInfo.graphicsDeviceType.ToString(),
                ["adapter"] = SystemInfo.graphicsDeviceName, ["deviceVersion"] = SystemInfo.graphicsDeviceVersion,
                ["adapterIdentityBasis"] = "Exact trimmed native DXGI/Unity device descriptions for55 normal replays; no adapter proof exists for the extra raw serializer diagnostic. No native adapter LUID is exposed.",
                ["cpuExpectedNdfGenerated"] = false, ["expectedProductionDraws"] = CaseCount,
                ["productionDraws"] = 0, ["legacyDiagnosticDraws"] = 0, ["mismatchRows"] = 0, ["mismatchLanes"] = 0,
                ["normalReplayDraws"] = 0, ["normalReplayMismatchRows"] = 0, ["normalReplayMismatchLanes"] = 0,
                ["rawSerializerDiagnosticDraws"] = 0, ["rawSerializerDiagnosticMismatchLanes"] = 0,
                ["capturedSmoothnessPrefixDraws"] = 0, ["capturedSmoothnessPrefixMismatchLanes"] = 0,
                ["formalNativeReplaySuitePassed"] = false, ["formalNativeOracleAccepted"] = false,
                ["legacyDifferentNdfRows"] = 0, ["legacyDiagnosticIsPassCriterion"] = false, ["rows"] = rows,
            };
            Material material = null; RenderTexture target = null; CommandBuffer command = null;
            RenderTexture oldTarget = RenderTexture.active;
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSRGB = GL.sRGBWrite;
            try
            {
                Need(SamePath(project, "D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject"), "Use the sole existing validation project.");
                Need(BitConverter.IsLittleEndian && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11,
                    "Run serially in the sole original little-endian D3D11 Viewer.");
                Need(SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat), "RGBAFloat is unsupported.");
                var cases = ValidateOracle(Path.Combine(root, "NativeOracle"), report, identities);
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(ModulePath);
                Need(package != null, "Production ClearCoatCore module is not installed.");
                string moduleFile = Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldClearCoatCore.hlsl");
                var moduleProof = FileProof(moduleFile); identities.Add(moduleProof); report["productionModule"] = moduleProof;
                Need(EqualHash(S(moduleProof, "sha256"), FrozenModuleSHA256), "Production module differs from the frozen diagnostic contract.");
                string helperFile = Path.GetFullPath(Path.Combine(package.resolvedPath, "../ZMD_viewer/Tests~/Editor/EndfieldClearCoatNdfChecks.cs"));
                var helperProof = FileProof(helperFile); identities.Add(helperProof); report["productionHelper"] = helperProof;
                string shaderFile = Path.ChangeExtension(helperFile, ".shader");
                var shaderProof = FileProof(shaderFile); identities.Add(shaderProof); report["sourceDiagnosticShader"] = shaderProof;
                Need(EqualHash(S(shaderProof, "sha256"), FrozenShaderSHA256), "Diagnostic source shader changed.");
                var shader = Shader.Find(ShaderName); Need(shader != null && shader.isSupported, "Stage the exact diagnostic shader in the original Viewer first.");
                string asset = AssetDatabase.GetAssetPath(shader); Need(!string.IsNullOrWhiteSpace(asset), "Staged shader has no asset path.");
                var shaderPackage = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(asset);
                string staged = shaderPackage == null ? Path.GetFullPath(asset)
                    : Path.Combine(shaderPackage.resolvedPath, asset.Substring(shaderPackage.assetPath.Length).TrimStart('/', '\\'));
                var stagedProof = FileProof(staged); identities.Add(stagedProof); report["stagedDiagnosticShader"] = stagedProof;
                Need(EqualHash(S(stagedProof, "sha256"), FrozenShaderSHA256) && File.ReadAllText(staged).Contains("#include \"" + ModulePath + "\""),
                    "Staged shader must directly include the production module with frozen source bytes.");
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                Need(material.passCount == 4 && PassNames.Select((name, i) => material.FindPass(name) == i).All(value => value), "Expected two production and two legacy diagnostic passes.");
                ShaderUtil.allowAsyncCompilation = false; GL.sRGBWrite = false;
                for (int pass = 0; pass < 4; pass++) { ShaderUtil.CompilePass(material, pass, true); CheckShader(shader); }
                target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1, useMipMap = false, autoGenerateMips = false };
                Need(target.Create(), "Cannot allocate RGBAFloat target.");
                command = new CommandBuffer { name = "ClearCoat NDF native float32 bit comparison" };
                string rawDirectory = Path.Combine(root, "ProductionRaw"); Directory.CreateDirectory(rawDirectory);
                foreach (var item in cases)
                {
                    material.SetFloat("_RawNoH", F32(item.control, item.noHLane));
                    material.SetFloat("_AlphaSquared", F32(item.control, item.alphaSquaredLane));
                    material.SetFloat("_Smoothness", F32(item.material, 48));
                    int pass = item.smoothness ? 1 : 0;
                    byte[] production = Draw(pass), legacy = Draw(pass + 2);
                    string id = S(item.fixture, "id");
                    string productionRaw = Path.Combine(rawDirectory, id + "-production.raw"), legacyRaw = Path.Combine(rawDirectory, id + "-legacy.raw");
                    File.WriteAllBytes(productionRaw, production); File.WriteAllBytes(legacyRaw, legacy);
                    int different = Enumerable.Range(0, 4).Count(lane => U32(production, lane) != U32(item.native, lane));
                    bool legacyDifferent = U32(legacy, 0) != U32(item.native, 0);
                    var row = new JObject
                    {
                        ["id"] = id, ["stage"] = item.smoothness ? "smoothness" : "direct",
                        ["nativeRaw"] = item.nativeRawProof.DeepClone(), ["productionRaw"] = FileProof(productionRaw), ["legacyRaw"] = FileProof(legacyRaw),
                        ["nativeFloat32Bits"] = new JArray(Bits(item.native)), ["productionFloat32Bits"] = new JArray(Bits(production)),
                        ["legacyFloat32Bits"] = new JArray(Bits(legacy)), ["nativeRGBA"] = Values(item.native),
                        ["productionRGBA"] = Values(production), ["legacyRGBA"] = Values(legacy),
                        ["nativeClassifications"] = new JArray(Classes(item.native)), ["productionClassifications"] = new JArray(Classes(production)),
                        ["legacyClassifications"] = new JArray(Classes(legacy)), ["mismatchLanes"] = different,
                        ["legacyNdfDifferentFromNative"] = legacyDifferent, ["comparisonMatched"] = different == 0,
                        ["nativeEvidenceTier"] = item.normalReplayCompleted ? "normal-replay" : "raw-serializer-diagnostic",
                        ["nativeReplaySucceeded"] = item.normalReplayCompleted, ["adapterVerified"] = item.adapterVerified,
                        ["qualifiesProductionPass"] = item.normalReplayCompleted,
                        ["capturedSmoothnessPrefix"] = item.capturedSmoothnessProfile,
                    };
                    rows.Add(row); report["productionDraws"] = I(report, "productionDraws") + 1;
                    report["legacyDiagnosticDraws"] = I(report, "legacyDiagnosticDraws") + 1;
                    report["mismatchLanes"] = I(report, "mismatchLanes") + different;
                    if (item.capturedSmoothnessProfile)
                    {
                        report["capturedSmoothnessPrefixDraws"] = I(report, "capturedSmoothnessPrefixDraws") + 1;
                        report["capturedSmoothnessPrefixMismatchLanes"] = I(report, "capturedSmoothnessPrefixMismatchLanes") + different;
                    }
                    if (item.normalReplayCompleted)
                    {
                        report["normalReplayDraws"] = I(report, "normalReplayDraws") + 1;
                        report["normalReplayMismatchLanes"] = I(report, "normalReplayMismatchLanes") + different;
                        if (different != 0) report["normalReplayMismatchRows"] = I(report, "normalReplayMismatchRows") + 1;
                    }
                    else
                    {
                        report["rawSerializerDiagnosticDraws"] = I(report, "rawSerializerDiagnosticDraws") + 1;
                        report["rawSerializerDiagnosticMismatchLanes"] = I(report, "rawSerializerDiagnosticMismatchLanes") + different;
                    }
                    if (legacyDifferent)
                    {
                        report["legacyDifferentNdfRows"] = I(report, "legacyDifferentNdfRows") + 1;
                        if (report["firstLegacyCounterexample"] == null) report["firstLegacyCounterexample"] = row.DeepClone();
                        if (id.StartsWith("source-smoothness-captured-", StringComparison.Ordinal) && report["firstCapturedSmoothnessLegacyCounterexample"] == null)
                            report["firstCapturedSmoothnessLegacyCounterexample"] = row.DeepClone();
                    }
                    if (different != 0)
                    {
                        report["mismatchRows"] = I(report, "mismatchRows") + 1;
                        if (report["firstMismatch"] == null) report["firstMismatch"] = row.DeepClone();
                    }
                }
                Need(rows.Count == CaseCount && I(report, "productionDraws") == CaseCount && I(report, "legacyDiagnosticDraws") == CaseCount, "Incomplete draw inventory.");
                Need(I(report, "normalReplayDraws") == 55 && I(report, "rawSerializerDiagnosticDraws") == 1, "Native evidence-tier inventory differs.");
                Need(I(report, "capturedSmoothnessPrefixDraws") == 8, "Captured-smoothness prefix inventory differs.");
                foreach (var identity in identities) CheckProof(identity);
                report["complete"] = true; report["productionModuleDirectlyIncluded"] = true; report["shaderErrorsCheckedAfterEveryDraw"] = true;
                report["comparison"] = "All four lanes exact uint32, including NaN/Inf bits; legacy reference differences do not qualify or fail production.";
                report["all56RawComparisonsPassed"] = I(report, "mismatchRows") == 0;
                report["rawSerializerDiagnosticComparisonPassed"] = I(report, "rawSerializerDiagnosticMismatchLanes") == 0;
                report["capturedSmoothnessPrefixQualifiedPass"] = I(report, "capturedSmoothnessPrefixMismatchLanes") == 0;
                Need(I(report, "normalReplayMismatchRows") == 0, "Production/normal-native RGBA bits differ: " + report["firstMismatch"]?.ToString(Formatting.None));
                report["qualifiedPass"] = true; report["passed"] = true;
                Debug.Log("ZMD_CLEARCOAT_NDF_PRODUCTION_GPU_QUALIFIED_PASS normalReplay=55 rawSerializerDiagnostic=1 formalNativeSuitePassed=0");

                byte[] Draw(int pass)
                {
                    command.Clear(); command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, 1, 1));
                    command.ClearRenderTarget(false, true, Color.magenta);
                    command.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 3, 1);
                    Graphics.ExecuteCommandBuffer(command); CheckShader(shader);
                    var readback = AsyncGPUReadback.Request(target, 0); readback.WaitForCompletion();
                    Need(!readback.hasError && readback.GetData<byte>().Length == 16, "RGBAFloat readback failed.");
                    var raw = new byte[16]; readback.GetData<byte>().CopyTo(raw); return raw;
                }
            }
            catch (Exception error) { report["error"] = error.ToString(); throw; }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync; GL.sRGBWrite = oldSRGB; RenderTexture.active = oldTarget;
                command?.Release(); if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(root); File.WriteAllText(output, report.ToString(Formatting.Indented) + "\n");
            }
        }

        static List<ValidatedCase> ValidateOracle(string directory, JObject report, List<JObject> identities)
        {
            string preparePath = Path.Combine(directory, "prepare-report.json"), auditPath = Path.Combine(directory, "result-audit.json");
            Need(EqualHash(HashFile(preparePath), FrozenPrepareSHA256), "Frozen NativeOracle manifest changed.");
            Need(EqualHash(HashFile(auditPath), FrozenResultAuditSHA256), "Frozen classified result audit changed.");
            JObject data = Read(preparePath), audit = Read(auditPath);
            string policyPath = Path.Combine(directory, "audit-policy-v2.json");
            Need(EqualHash(HashFile(policyPath), FrozenAuditPolicySHA256), "Frozen raw serializer diagnostic policy changed.");
            JObject policy = Read(policyPath);
            Need(S(policy, "schema") == "endfield-clearcoat-ndf-raw-serializer-audit-policy-v2" && B(policy, "sealed")
                && I(policy, "normalReplayExpectedCount") == 55 && I(policy, "rawSerializerDiagnosticExpectedCount") == 1
                && A(policy, "allowedSerializerCaseIds").Count == 1 && A(policy, "allowedSerializerCaseIds")[0].Value<string>() == "direct-diagnostic-tiny-normal-at-one",
                "Only the named serializer diagnostic is accepted by this frozen policy.");
            JObject originalPreparer = O(policy, "originalPreparer"), archivedPreparer = O(policy, "archivedOriginalPreparer");
            Need(SameProof(data["preparer"], originalPreparer) && I(originalPreparer, "bytes") == I(archivedPreparer, "bytes")
                && EqualHash(S(originalPreparer, "sha256"), S(archivedPreparer, "sha256"))
                && SamePath(S(archivedPreparer, "path"), Path.Combine(directory, "prepare-v1-frozen.py")), "Only the explicit original preparer archive relocation is allowed.");
            CheckProof(archivedPreparer);
            Need(SamePath(S(policy["immutablePrepareReport"], "path"), preparePath)
                && EqualHash(S(policy["immutablePrepareReport"], "sha256"), FrozenPrepareSHA256)
                && SamePath(S(audit["auditPolicy"], "path"), policyPath) && EqualHash(S(audit["auditPolicy"], "sha256"), FrozenAuditPolicySHA256), "Policy/immutable preparation/audit linkage differs.");
            var prepareProof = FileProof(preparePath); var auditProof = FileProof(auditPath);
            identities.Add(prepareProof); identities.Add(auditProof); report["prepare"] = prepareProof; report["nativeAudit"] = auditProof;
            Need(S(data, "schema") == "endfield-clearcoat-ndf-native-token-slices-v1" && B(data, "prepared") && !B(data, "gpuExecuted")
                && !B(data, "originalWholeShaderUnchanged") && B(data, "wrapperAndSignaturesModified") && !B(data, "cpuExpectedNDFGenerated")
                && B(data, "runnerSourceEqualsToolSource") && I(data, "caseCount") == CaseCount && I(data, "jobCount") == CaseCount
                && I(data, "directCaseCount") == 40 && I(data, "originalSmoothnessPrefixCaseCount") == 16,
                "Require the frozen56-case original-token inventory.");
            Need(S(audit, "schema") == "endfield-clearcoat-ndf-native-token-result-audit-v2" && B(audit, "complete") && B(audit, "auditPassed")
                && !B(audit, "passed") && !B(audit, "formalReplaySuitePassed") && B(audit, "normalReplaySubsetPassed")
                && !B(audit, "originalWholeShaderUnchanged") && !B(audit, "cpuExpectedNDFGenerated") && I(audit, "caseCount") == CaseCount
                && I(audit, "completedJobCount") == 55 && I(audit, "expectedJobCount") == CaseCount && I(audit, "normalReplayCompletedCount") == 55
                && I(audit, "rawSerializerDiagnosticCount") == 1 && I(audit, "rawObservationCount") == CaseCount && B(audit, "rawObservationsComplete")
                && I(audit, "sourceSmoothnessPrefixNormalReplayCount") == 16 && A(audit, "missing").Count == 0
                && !B(audit, "sameAdapterAcrossOracleJobs") && B(audit, "sameAdapterAcrossNormalReplayJobs")
                && !B(audit, "rawDiagnosticAdapterVerified") && A(audit, "hardwareAdapters").Count == 1,
                "Require55 normal completed same-adapter reports plus one explicitly bounded raw serializer diagnostic; never a formal56 replay pass.");
            string adapter = A(audit, "hardwareAdapters")[0].Value<string>();
            Need(!string.IsNullOrWhiteSpace(adapter) && string.Equals(adapter.Trim(), SystemInfo.graphicsDeviceName.Trim(), StringComparison.Ordinal), "Native/Unity hardware adapter descriptions differ.");
            report["normalReplayAdapter"] = adapter; report["normalReplaySameAdapter"] = true;
            report["rawSerializerDiagnosticAdapterVerified"] = false;
            var policyProof = FileProof(policyPath); identities.Add(policyProof); report["nativeAuditPolicy"] = policyProof;
            CollectProofs(data, identities, originalPreparer, archivedPreparer);
            CollectProofs(audit, identities, originalPreparer, archivedPreparer);
            CollectProofs(policy, identities, originalPreparer, archivedPreparer);
            report["originalPreparerRelocation"] = new JObject { ["original"] = originalPreparer.DeepClone(), ["archive"] = archivedPreparer.DeepClone() };
            Need(EqualHash(S(data["sourceProgram"], "sha256"), SourceSHA256) && S(data, "runtimeHash") == "9c7e7b7df24d3228"
                && I(data["exactSourcePair"], "nativeEntry") == 838 && I(data["exactSourcePair"], "parameterEntry") == 250,
                "Exact selected original program/native/reflection association differs.");
            JObject disassembly = O(data, "sourceDisassembly"), selected = O(disassembly, "originalSelectedSHEX");
            Need(I(disassembly, "firstLine") == 1616 && I(disassembly, "lastLine") == 1623 && I(disassembly, "instructionCount") == 8
                && I(disassembly, "NDFArithmeticInstructionCount") == 6 && I(disassembly, "interleavedIndependentInstructionCount") == 2
                && I(selected, "bytes") == 276 && EqualHash(S(selected, "sha256"), "1819c23f26710ada092b35f79e4b369c29d1b232a17c7efb8b6f558f1c8bf5ee"),
                "Original complete adjacent NDF interval differs.");
            byte[] sourceCode = ShaderCode(File.ReadAllBytes(S(data["sourceProgram"], "path")));
            byte[] ndfCode = File.ReadAllBytes(S(selected, "path"));
            JObject shaders = O(data, "shaders"); Need(shaders.Count == 2, "Expected direct and original-smoothness slices.");
            foreach (string stage in new[] { "direct", "smoothness" })
            {
                JObject shader = O(shaders, stage); JArray copied = A(shader, "copiedInstructions");
                Need(S(shader, "stage") == stage && B(shader, "copiedInstructionBytesIdentical") && B(shader, "originalNDFChainAdjacent")
                    && B(shader, "offlineContainerValidationPassed") && !B(shader, "originalWholeShaderUnchanged") && B(shader, "wrapperAndSignaturesModified")
                    && copied.Count == (stage == "direct" ? 8 : 12), "Original source-chain/ABI proof differs: " + stage);
                byte[] code = ShaderCode(File.ReadAllBytes(S(shader, "path")));
                var ndf = copied.Where(row => S(row, "chain") == "NDF").ToArray();
                Need(ndf.Length == 8, "Full eight-instruction NDF chain missing.");
                foreach (var instruction in copied)
                {
                    int sourceOffset = I(instruction, "sourceSHEXByteStart"), destinationOffset = I(instruction, "sliceSHEXByteStart"), count = I(instruction, "bytes");
                    Need(count > 0 && sourceOffset >= 8 && destinationOffset >= 8 && sourceOffset + count <= sourceCode.Length && destinationOffset + count <= code.Length, "Invalid copied instruction extent.");
                    byte[] original = sourceCode.Skip(sourceOffset).Take(count).ToArray(), actual = code.Skip(destinationOffset).Take(count).ToArray();
                    Need(original.SequenceEqual(actual) && EqualHash(Hash(original), S(instruction, "sha256")), "Copied source instruction bytes differ.");
                }
                for (int i = 1; i < ndf.Length; i++)
                    Need(I(ndf[i], "sliceSHEXByteStart") == I(ndf[i - 1], "sliceSHEXByteStart") + I(ndf[i - 1], "bytes")
                        && I(ndf[i], "sourceSHEXByteStart") == I(ndf[i - 1], "sourceSHEXByteStart") + I(ndf[i - 1], "bytes"), "NDF interval no longer adjacent.");
                Need(code.Skip(I(ndf[0], "sliceSHEXByteStart")).Take(ndfCode.Length).SequenceEqual(ndfCode), "Selected source NDF interval bytes differ.");
                if (stage == "smoothness") Need(copied.Count(row => S(row, "chain") == "smoothness-prefix") == 3
                    && copied.Count(row => S(row, "chain") == "alphaSq") == 1, "Original smoothness-to-alphaSquared prefix missing.");
            }
            JObject provenance = O(data, "inputProvenance");
            byte[] captured = File.ReadAllBytes(S(provenance["capturedWindow"], "path"));
            Need(captured.Length == 512 && EqualHash(Hash(captured), "384ce09ec31ce8fb4f673c400b08c5bc3b32738c5f787876bedc57779f87ddc8")
                && I(provenance, "byteOffset") == 2619136 && I(provenance, "byteLength") == 512 && B(provenance, "noAlphaR9wWritesBetween432And1615"),
                "Captured input window or original prefix cutpoint differs.");
            JArray fixtures = A(data, "cases"), order = A(data, "executionOrder"), rows = A(audit, "rows");
            Need(fixtures.Count == CaseCount && order.Count == CaseCount && rows.Count == CaseCount
                && rows.Select(row => S(row, "id")).Distinct(StringComparer.Ordinal).Count() == CaseCount, "Incomplete/duplicate native fixture inventory.");
            var byId = rows.ToDictionary(row => S(row, "id"), StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal); var result = new List<ValidatedCase>();
            foreach (JObject fixture in fixtures)
            {
                string id = S(fixture, "id"), stage = S(fixture, "stage");
                Need(System.Text.RegularExpressions.Regex.IsMatch(id, @"^[A-Za-z0-9_.-]+$") && seen.Add(id) && byId.ContainsKey(id)
                    && (stage == "direct" || stage == "smoothness"), "Invalid/duplicate/missing fixture identity.");
                var checkedCase = byId[id];
                bool normal = S(checkedCase, "classification") == "normal-replay";
                Need(S(checkedCase, "stage") == stage && B(checkedCase, "auditAccepted") && A(checkedCase, "errors").Count == 0
                    && B(checkedCase, "passed") == normal && B(checkedCase, "nativeReplaySucceeded") == normal
                    && (normal || (id == "direct-diagnostic-tiny-normal-at-one" && S(checkedCase, "classification") == "raw-serializer-diagnostic")),
                    "Native case evidence tier/qualification differs: " + id);
                JObject stages = O(fixture, "stages"), observations = O(checkedCase, "observations");
                Need(stages.Count == 1 && observations.Count == 1, "Unexpected per-case stage inventory.");
                JObject entry = O(stages, stage), observed = O(observations, stage), slice = O(shaders, stage);
                Need(S(entry, "shaderKey") == stage && SamePath(S(entry["job"], "path"), order[result.Count].Value<string>()), "Frozen job order/stage differs.");
                var item = ValidateInputs(fixture, captured);
                item.normalReplayCompleted = normal; item.adapterVerified = normal;
                JObject job = Read(S(entry["job"], "path")); JArray uploads = A(fixture, "constantUploads");
                Need(S(job, "Label") == id && I(job, "Width") == 1 && I(job, "Height") == 1 && I(job, "RenderTargets") == 1
                    && S(job, "TargetFormat") == "R32G32B32A32_Float" && SamePath(S(job, "PixelShader"), S(slice, "path"))
                    && EqualHash(S(job, "PixelSha256"), S(slice, "sha256")) && SamePath(S(job, "VertexShader"), S(data["vertexShader"], "path"))
                    && EqualHash(S(job, "VertexSha256"), S(data["vertexShader"], "sha256")), "Native shader/target/job identity differs.");
                Need(A(job, "Constants").Count == 2 && uploads.All(upload => A(job, "Constants").Count(value => I(value, "Slot") == I(upload, "Slot")
                    && S(value, "Stage") == S(upload, "Stage") && SamePath(S(value, "RawPath"), S(upload, "path"))) == 1), "Native job CB bindings differ.");
                item.nativeRawProof = (JObject)observed["raw"];
                Need(SamePath(S(entry, "result"), Path.Combine(S(job, "Output"), "replay-report.json"))
                    && I(item.nativeRawProof, "bytes") == 16 && SamePath(S(item.nativeRawProof, "path"), Path.Combine(S(job, "Output"), "rt0.raw")), "Native result path/extent differs.");
                if (normal)
                {
                Need(B(observed, "nativeReplaySucceeded") && B(observed, "adapterVerified") && B(observed, "GPUConstantUploadIdentityReported")
                    && B(observed, "GPUAdapterIdentityReported") && S(observed, "adapter") == adapter
                    && SamePath(S(observed["replay"], "path"), S(entry, "result")), "Normal native observation lacks completed per-device report proofs.");
                JObject replay = Read(S(entry, "result"));
                Need(S(replay, "schema") == "endfield-native-dxbc-replay-v1" && B(replay, "passed") && B(replay, "varyingSignatureValidated")
                    && I(replay, "drawCount") == 1 && S(replay, "label") == id && SamePath(S(replay, "input"), S(entry["job"], "path"))
                    && EqualHash(S(replay, "inputSha256"), S(entry["job"], "sha256")) && S(replay, "adapter") == adapter, "Executed native job identity differs.");
                Need(SamePath(S(replay["pixelShader"], "path"), S(slice, "path")) && EqualHash(S(replay["pixelShader"], "sha256"), S(slice, "sha256"))
                    && I(replay["pixelShader"], "length") == I(slice, "bytes") && SamePath(S(replay["vertexShader"], "path"), S(data["vertexShader"], "path"))
                    && EqualHash(S(replay["vertexShader"], "sha256"), S(data["vertexShader"], "sha256")) && I(replay["vertexShader"], "length") == I(data["vertexShader"], "bytes"), "Executed native shader bytes differ.");
                Need(A(replay, "constants").Count == 2 && uploads.All(upload => A(replay, "constants").Count(value => I(value, "Slot") == I(upload, "Slot")
                    && S(value, "Stage") == S(upload, "Stage") && I(value, "bytes") == I(upload, "bytes") && EqualHash(S(value, "sha256"), S(upload, "sha256"))) == 1), "Executed CB uploads differ.");
                Need(replay["resources"] == null || !replay["resources"].HasValues, "Arithmetic native case unexpectedly uses textures/buffers.");
                Need(A(replay, "renderTargets").Count == 1, "Native render-target inventory differs."); JToken target = A(replay, "renderTargets")[0];
                Need(I(target, "index") == 0 && I(target, "width") == 1 && I(target, "height") == 1 && S(target, "format") == "R32G32B32A32_Float"
                    && SamePath(S(target, "path"), S(item.nativeRawProof, "path")) && EqualHash(S(target, "sha256"), S(item.nativeRawProof, "sha256")), "Native raw target identity differs.");
                }
                else
                {
                    ValidateSerializerDiagnostic(policy, data, entry, observed, slice, uploads, item);
                    report["rawSerializerDiagnosticEvidence"] = O(policy, "diagnosticEvidence").DeepClone();
                }
                item.native = File.ReadAllBytes(S(item.nativeRawProof, "path")); JArray bits = A(observed, "float32Bits");
                Need(bits.Count == 4 && Enumerable.Range(0, 4).All(lane => U32(item.native, lane) == ParseBits(bits[lane].Value<string>())), "Native raw bits differ from audited observations.");
                Need(U32(item.native, 1) == U32(item.control, 0) && U32(item.native, 3) == 0x3f800000u
                    && (item.smoothness || U32(item.native, 2) == U32(item.control, 1)), "Native input echo/fixed alpha differs.");
                result.Add(item);
            }
            Need(result.Count(item => !item.smoothness) == 40 && result.Count(item => item.smoothness) == 16, "Native stage counts differ.");
            Need(result.Count(item => item.normalReplayCompleted) == 55 && result.Count(item => !item.normalReplayCompleted) == 1, "Native evidence-tier counts differ.");
            report["classifiedNativeEvidenceValidated"] = true; report["validatedNormalNativeJobs"] = 55;
            report["validatedRawSerializerDiagnosticCases"] = 1; report["validatedRawObservations"] = result.Count;
            return result;
        }

        static ValidatedCase ValidateInputs(JObject fixture, byte[] captured)
        {
            JArray uploads = A(fixture, "constantUploads"); Need(uploads.Count == 2, "Expected exactly material and control CB uploads.");
            JToken material = uploads.Single(value => I(value, "Slot") == 6 && S(value, "Stage") == "PS");
            JToken control = uploads.Single(value => I(value, "Slot") == 13 && S(value, "Stage") == "PS");
            var item = new ValidatedCase { fixture = fixture, material = File.ReadAllBytes(S(material, "path")), control = File.ReadAllBytes(S(control, "path")),
                smoothness = S(fixture, "stage") == "smoothness", noHLane = 0, alphaSquaredLane = 1 };
            Need(item.material.Length == 512 && item.control.Length == 16 && B(fixture, "alphaSqDerivedOnGPU") == item.smoothness, "Controlled CB extent/stage differs.");
            JObject bits = O(fixture, "inputFloat32Bits");
            Need(U32(item.control, 0) == ParseBits(S(bits, "NoH")) && U32(item.control, 1) == (item.smoothness ? 0u : ParseBits(S(bits, "alphaSq")))
                && U32(item.control, 2) == 0 && U32(item.control, 3) == 0 && U32(item.material, 48) == ParseBits(S(bits, "smoothness")), "Controlled input float32 bits differ.");
            Need(!item.smoothness || bits["alphaSq"]?.Type == JTokenType.Null, "Smoothness-stage alphaSquared must be a native observation, not CPU input.");
            for (int lane = 0; lane < 128; lane++) if (lane != 48) Need(U32(item.material, lane) == U32(captured, lane), "Unexpected captured CB material mutation.");
            Need(Enumerable.Range(0, 4).All(lane => float.IsFinite(F32(item.control, lane))) && float.IsFinite(F32(item.material, 48)), "Controlled input must be finite; output nonfinite lanes remain observable.");
            item.capturedSmoothnessProfile = item.smoothness && U32(item.material, 48) == U32(captured, 48);
            return item;
        }

        static void ValidateSerializerDiagnostic(JObject policy, JObject data, JObject entry, JObject observed,
            JObject slice, JArray uploads, ValidatedCase item)
        {
            JObject evidence = O(policy, "diagnosticEvidence");
            Need(JToken.DeepEquals(evidence, observed["diagnosticEvidence"]) && S(evidence, "caseId") == S(item.fixture, "id")
                && S(evidence, "classification") == "raw-serializer-diagnostic" && B(evidence, "acceptedForRawComparison")
                && !B(evidence, "acceptedAsNormalReplay") && !B(evidence, "nativeReplaySucceeded") && !B(evidence, "adapterVerified")
                && !B(evidence, "GPUConstantUploadIdentityReported") && !B(evidence, "GPUAdapterIdentityReported")
                && !B(evidence, "selectedSourceAlphaDomain") && S(evidence, "selectedSourceAlphaSqLowerBoundBits") == "38800000"
                && !B(observed, "nativeReplaySucceeded") && !B(observed, "adapterVerified")
                && !B(observed, "GPUConstantUploadIdentityReported") && !B(observed, "GPUAdapterIdentityReported")
                && observed["replay"]?.Type == JTokenType.Null && evidence["nativeReplayReport"]?.Type == JTokenType.Null
                && !File.Exists(S(entry, "result")), "Serializer diagnostic must remain explicitly unsuccessful as a native replay, with no fabricated upload/adapter/report proof.");
            Need(!item.smoothness && U32(item.control, 0) == 0x3f800000u && U32(item.control, 1) == 0x00800000u
                && SameProof(evidence["raw"], item.nativeRawProof) && SameProof(evidence["frozenJob"], entry["job"])
                && SameProof(evidence["frozenPixelShader"], slice) && SameProof(evidence["frozenVertexShader"], data["vertexShader"]),
                "Only the frozen artificial tiny-normal direct case is accepted for raw comparison.");
            JArray frozenUploads = A(evidence, "frozenConstantInputs");
            Need(frozenUploads.Count == 2 && uploads.All(upload => frozenUploads.Count(value => I(value, "Slot") == I(upload, "Slot")
                && S(value, "Stage") == S(upload, "Stage") && SameProof(value, upload)) == 1)
                && JToken.DeepEquals(evidence["runnerIdentity"], data["runnerIdentity"]), "Frozen diagnostic PS/VS/CB/runner input provenance differs.");
            JObject execution = Read(S(evidence["rootExecutionManifest"], "path"));
            var record = A(execution, "executions")[I(evidence, "executionRecordIndex")];
            Need(JToken.DeepEquals(record, evidence["executionRecord"]) && SamePath(S(record, "job"), S(entry["job"], "path"))
                && record["exitCode"].Value<long>() != 0 && B(record, "rawExists") && !B(record, "replayReportExists")
                && B(record, "rawWrittenDuringThisExecution") && B(evidence, "rawFreshWithinRecordedExecution")
                && SamePath(S(record, "raw"), S(item.nativeRawProof, "path")) && I(record, "rawBytes") == 16
                && EqualHash(S(record, "rawSHA256"), S(item.nativeRawProof, "sha256"))
                && SamePath(S(record, "log"), S(evidence["failedLog"], "path")) && EqualHash(S(record, "logSHA256"), S(evidence["failedLog"], "sha256")),
                "Root failed-execution/fresh-raw provenance differs.");
            JToken runner = A(data, "runnerIdentity").Single(value => SamePath(S(value, "path"), S(data, "runner")));
            Need(SamePath(S(execution, "runner"), S(runner, "path")) && EqualHash(S(execution, "runnerSHA256"), S(runner, "sha256")), "Root executed runner differs.");
            // JObject may already hold Date tokens. Value<string>() formats
            // those without fractional seconds; preserve the original ticks.
            DateTimeOffset start = record["startedUtc"].ToObject<DateTimeOffset>();
            DateTimeOffset end = record["completedUtc"].ToObject<DateTimeOffset>();
            DateTimeOffset recordedWrite = evidence["rawLastWriteUtc"].ToObject<DateTimeOffset>();
            DateTimeOffset actualWrite = new DateTimeOffset(File.GetLastWriteTimeUtc(S(item.nativeRawProof, "path")));
            Need(start <= recordedWrite && recordedWrite <= end && start <= actualWrite && actualWrite <= end, "Raw artifact was not written during the recorded failed execution.");
            string log = File.ReadAllText(S(evidence["failedLog"], "path"));
            Need(log.Contains("infinity cannot be written as valid JSON") && log.Contains("JsonSerializer") && log.Contains("WriteNumberValue"), "Failure log is not the frozen nonfinite JSON serializer capability error.");
            JObject cpu = Read(S(evidence["cpuInputValidation"], "path"));
            Need(S(cpu, "schema") == "endfield-native-replay-input-validation-v1" && B(cpu, "passed") && !B(cpu, "gpuCreated")
                && !B(evidence, "cpuInputValidationGPUCreated") && SamePath(S(cpu, "input"), S(entry["job"], "path"))
                && EqualHash(S(cpu, "inputSha256"), S(entry["job"], "sha256"))
                && B(evidence, "separateOfflineContainerValidationPassed") && B(evidence["separateOfflineSignatureABI"], "passed"),
                "CPU input validation must remain separate from original GPU/container/upload proof.");
            byte[] raw = File.ReadAllBytes(S(item.nativeRawProof, "path"));
            Need(U32(raw, 0) == 0x7f800000u && U32(raw, 1) == 0x3f800000u && U32(raw, 2) == 0x00800000u && U32(raw, 3) == 0x3f800000u
                && Enumerable.Range(0, 4).All(lane => U32(raw, lane) == ParseBits(A(evidence, "rawFloat32Bits")[lane].Value<string>())
                    && U32(raw, lane) == ParseBits(A(record, "rawFloat32Bits")[lane].Value<string>())), "Diagnostic raw bits differ from root execution observations.");
        }

        static byte[] ShaderCode(byte[] container)
        {
            Need(container.Length >= 32 && BitConverter.ToUInt32(container, 0) == 0x43425844u, "Invalid DXBC container.");
            int count = checked((int)BitConverter.ToUInt32(container, 28));
            Need(count > 0 && 32L + count * 4L <= container.Length, "Invalid DXBC chunk table.");
            byte[] code = null;
            for (int index = 0; index < count; index++)
            {
                int offset = checked((int)BitConverter.ToUInt32(container, 32 + index * 4));
                Need(offset >= 32 && offset + 8L <= container.Length, "Invalid DXBC chunk offset.");
                uint tag = BitConverter.ToUInt32(container, offset); int length = checked((int)BitConverter.ToUInt32(container, offset + 4));
                Need(length >= 0 && offset + 8L + length <= container.Length, "Invalid DXBC chunk extent.");
                if (tag == 0x58454853u || tag == 0x52444853u)
                { Need(code == null, "Expected one SHEX/SHDR shader-code chunk."); code = container.Skip(offset + 8).Take(length).ToArray(); }
            }
            Need(code != null && code.Length >= 8, "Missing DXBC shader code."); return code;
        }

        static void CollectProofs(JToken value, List<JObject> result, JObject originalPreparer = null, JObject archivedPreparer = null)
        {
            if (value is JObject record)
            {
                if (record["path"]?.Type == JTokenType.String && record["sha256"]?.Type == JTokenType.String && record["bytes"]?.Type == JTokenType.Integer)
                {
                    if (originalPreparer != null && archivedPreparer != null && SameProof(record, originalPreparer))
                    { CheckProof(archivedPreparer); result.Add(archivedPreparer); }
                    else { CheckProof(record); result.Add(record); }
                }
                foreach (var child in record.Properties()) CollectProofs(child.Value, result, originalPreparer, archivedPreparer);
            }
            else if (value is JArray array) foreach (var child in array) CollectProofs(child, result, originalPreparer, archivedPreparer);
        }
        static JObject Read(string path) => JObject.Parse(File.ReadAllText(path));
        static JObject O(JToken token, string name) { var value = token?[name] as JObject; Need(value != null, "Missing object: " + name); return value; }
        static JArray A(JToken token, string name) { var value = token?[name] as JArray; Need(value != null, "Missing array: " + name); return value; }
        static string S(JToken token, string name) { string value = token?[name]?.Value<string>(); Need(value != null, "Missing string: " + name); return value; }
        static int I(JToken token, string name) { int? value = token?[name]?.Value<int?>(); Need(value.HasValue, "Missing integer: " + name); return value.Value; }
        static bool B(JToken token, string name) { bool? value = token?[name]?.Value<bool?>(); Need(value.HasValue, "Missing boolean: " + name); return value.Value; }
        static void CheckProof(JToken proof)
        {
            string path = S(proof, "path"); byte[] raw = File.ReadAllBytes(path);
            Need(raw.Length > 0 && raw.Length == I(proof, "bytes") && EqualHash(Hash(raw), S(proof, "sha256")), "Frozen evidence bytes/SHA changed: " + path);
        }
        static JObject FileProof(string path) => new JObject { ["path"] = Path.GetFullPath(path), ["bytes"] = new FileInfo(path).Length, ["sha256"] = HashFile(path) };
        static float F32(byte[] bytes, int lane) => BitConverter.ToSingle(bytes, lane * 4);
        static uint U32(byte[] bytes, int lane) => BitConverter.ToUInt32(bytes, lane * 4);
        static uint ParseBits(string value) { Need(value != null && value.Length == 8, "Expected eight hexadecimal float32 bits."); return uint.Parse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture); }
        static string[] Bits(byte[] bytes) => Enumerable.Range(0, 4).Select(i => U32(bytes, i).ToString("x8", CultureInfo.InvariantCulture)).ToArray();
        static string Classification(uint bits) => (bits & 0x7f800000u) != 0x7f800000u ? "finite" : (bits & 0x007fffffu) != 0 ? "nan" : (bits & 0x80000000u) != 0 ? "-infinity" : "+infinity";
        static string[] Classes(byte[] bytes) => Enumerable.Range(0, 4).Select(i => Classification(U32(bytes, i))).ToArray();
        static JArray Values(byte[] bytes) => new JArray(Enumerable.Range(0, 4).Select(i => float.IsFinite(F32(bytes, i)) ? (JToken)new JValue(F32(bytes, i)) : new JValue(Classification(U32(bytes, i)))));
        static bool EqualHash(string a, string b) => a?.Length == 64 && b?.Length == 64 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        static bool SamePath(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        static bool SameProof(JToken a, JToken b) => a != null && b != null && SamePath(S(a, "path"), S(b, "path")) && I(a, "bytes") == I(b, "bytes") && EqualHash(S(a, "sha256"), S(b, "sha256"));
        static string HashFile(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void CheckShader(Shader shader) { foreach (var message in ShaderUtil.GetShaderMessages(shader)) Need(message.severity.ToString() != "Error", message.message); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
