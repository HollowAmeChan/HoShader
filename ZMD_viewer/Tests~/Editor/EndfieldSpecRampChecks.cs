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
    /// <summary>Resident Pipeline script entry; Root owns execution. Production
    /// Query/environment F0 versus completed original-token native GPU readbacks.
    /// No CPU expected shader values, scene writes, imports or Editor exit.</summary>
    public static class EndfieldSpecRampChecks
    {
        const string FrozenPrepareSHA256 = "4bae757aed88652f3eb7892d5ddf0a84f0976e53dd935f962b16756070003b4f";
        const string FrozenSourceSHA256 = "cb4d9e01dbbacef0ef4b634554ceb597d2728810675656f63bb1b73d7ab1c7ac";
        const string FrozenModuleSHA256 = "f6a9ca14d9c923762f938bdd7d8162a25c23f518d4a38b09e5d7ca1989eebe78";
        const string FrozenShaderSHA256 = "55e3ce0eacc77fef1438fd19511d31e6e3f38b2ab3e326031fb746704b02eca0";
        const string ModulePath = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldSpecRamp.hlsl";
        const string ShaderName = "Hidden/HoShader/Endfield/Tests/SpecRamp";
        static readonly string[] NativeStages = { "uv", "direct-f0", "environment-f0" };
        static readonly string[] ProductionStages = { "uv", "environment-f0" };

        sealed class ValidatedCase
        {
            public JObject fixture;
            public byte[] cb6, cb13;
            public readonly Dictionary<string, byte[]> nativeRaw = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, JObject> rawProof = new Dictionary<string, JObject>(StringComparer.Ordinal);
        }

        public static void RunProduction()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            string oracle = Path.Combine(project, "TestResults/RossiSpecRamp/NativeOracle");
            string output = Path.Combine(project, "TestResults/RossiSpecRamp/production-gpu.json");
            var rows = new JArray(); var directReferences = new JArray();
            var report = new JObject
            {
                ["schema"] = "endfield-spec-ramp-iridescent-production-gpu-v1",
                ["utc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ["scope"] = "64 controlled inputs, 128 production GPU draws. Directly includes EndfieldSpecRamp.hlsl Query and environment F0. "
                    + "All four output float32 lanes compare by exact bits with completed same-adapter modified original-token native GPU raw readbacks. "
                    + "UV=(U,V,nv squared,1-metallic); environment=(F0 RGB,1). Independent native direct-F0 probe is recorded, not compared with a new production wrapper.",
                ["boundary"] = "No CPU expected RGB/UV, texture sampling, whole original PS, complete material/caller/scene or captured image acceptance.",
                ["graphicsApi"] = SystemInfo.graphicsDeviceType.ToString(), ["unityVersion"] = Application.unityVersion,
                ["unityAdapter"] = SystemInfo.graphicsDeviceName, ["unityDeviceVersion"] = SystemInfo.graphicsDeviceVersion,
                ["adapterIdentityBasis"] = "Exact trimmed DXGI description/Unity device name; native replay does not expose adapter LUID.",
                ["passed"] = false, ["complete"] = false, ["cpuExpectedRGBGenerated"] = false,
                ["expectedProductionDraws"] = 128, ["productionDraws"] = 0, ["mismatchRows"] = 0, ["mismatchLanes"] = 0,
                ["rows"] = rows, ["nativeDirectF0References"] = directReferences,
            };
            Material material = null; RenderTexture target = null; CommandBuffer command = null;
            RenderTexture oldTarget = RenderTexture.active;
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSRGB = GL.sRGBWrite;
            try
            {
                Need(BitConverter.IsLittleEndian, "Require the original little-endian D3D11 host.");
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Root must run serially in the sole original Viewer on D3D11.");
                Need(SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat), "RGBAFloat diagnostic target is unsupported.");
                var cases = ValidateOracle(oracle, report);
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(ModulePath);
                Need(package != null, "Production SpecRamp module is not installed.");
                string moduleFile = Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldSpecRamp.hlsl");
                report["productionModule"] = FileProof(moduleFile);
                Need(EqualHash(HashFile(moduleFile), FrozenModuleSHA256), "Production module changed after this frozen diagnostic was prepared.");
                string helperFile = Path.GetFullPath(Path.Combine(package.resolvedPath, "../ZMD_viewer/Tests~/Editor/EndfieldSpecRampChecks.cs"));
                string sourceShaderFile = Path.ChangeExtension(helperFile, ".shader");
                report["productionHelper"] = FileProof(helperFile);
                report["sourceDiagnosticShader"] = FileProof(sourceShaderFile);
                Need(EqualHash(HashFile(sourceShaderFile), FrozenShaderSHA256), "Diagnostic source shader changed.");
                var shader = Shader.Find(ShaderName);
                Need(shader != null && shader.isSupported, "Root must stage the exact diagnostic shader in the original Viewer first.");
                string asset = AssetDatabase.GetAssetPath(shader);
                Need(!string.IsNullOrWhiteSpace(asset), "Diagnostic shader has no staged asset path.");
                var shaderPackage = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(asset);
                string stagedShaderFile = shaderPackage == null ? Path.GetFullPath(asset)
                    : Path.Combine(shaderPackage.resolvedPath, asset.Substring(shaderPackage.assetPath.Length).TrimStart('/', '\\'));
                report["stagedDiagnosticShader"] = FileProof(stagedShaderFile);
                Need(EqualHash(HashFile(stagedShaderFile), FrozenShaderSHA256), "Staged diagnostic shader differs from the frozen source bytes.");
                Need(File.ReadAllText(stagedShaderFile).Contains("#include \"" + ModulePath + "\""), "Diagnostic does not directly include the production module.");
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                Need(material.passCount == 2, "Expected exactly Query and environment-F0 production passes.");
                ShaderUtil.allowAsyncCompilation = false; GL.sRGBWrite = false;
                for (int pass = 0; pass < 2; pass++) { ShaderUtil.CompilePass(material, pass, true); CheckShader(shader); }
                target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1, useMipMap = false, autoGenerateMips = false };
                Need(target.Create(), "Unable to allocate one-pixel RGBAFloat diagnostic.");
                command = new CommandBuffer { name = "SpecRamp original-token production bit comparison" };
                foreach (var item in cases)
                {
                    // Only frozen input CB bytes are uploaded; no expected shader
                    // output is calculated by the CPU or read from numeric RGB fields.
                    material.SetVector("_F0", new Vector4(F32(item.cb13, 0), F32(item.cb13, 1), F32(item.cb13, 2), 0));
                    material.SetVector("_SampledRS", new Vector4(F32(item.cb13, 4), F32(item.cb13, 5), F32(item.cb13, 6), 0));
                    material.SetVector("_Shape0", new Vector4(F32(item.cb13, 8), F32(item.cb13, 9), F32(item.cb13, 10), F32(item.cb6, 4)));
                    material.SetVector("_Shape1", new Vector4(F32(item.cb13, 12), F32(item.cb13, 13), 0, 0));
                    directReferences.Add(new JObject
                    {
                        ["id"] = S(item.fixture, "id"), ["raw"] = item.rawProof["direct-f0"].DeepClone(),
                        ["nativeGPUFloat32Bits"] = new JArray(Bits(item.nativeRaw["direct-f0"])),
                    });
                    for (int pass = 0; pass < 2; pass++)
                    {
                        string stage = ProductionStages[pass]; byte[] native = item.nativeRaw[stage];
                        command.Clear(); command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, 1, 1));
                        command.ClearRenderTarget(false, true, Color.magenta);
                        command.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 3, 1);
                        Graphics.ExecuteCommandBuffer(command); CheckShader(shader);
                        var readback = AsyncGPUReadback.Request(target, 0); readback.WaitForCompletion();
                        Need(!readback.hasError && readback.GetData<byte>().Length == 16, "RGBAFloat readback failed.");
                        var actual = new byte[16]; readback.GetData<byte>().CopyTo(actual);
                        Need(Enumerable.Range(0, 4).All(lane => float.IsFinite(F32(actual, lane))), "Production produced a nonfinite component.");
                        int different = Enumerable.Range(0, 4).Count(lane => U32(actual, lane) != U32(native, lane));
                        var row = new JObject
                        {
                            ["id"] = S(item.fixture, "id"), ["profile"] = S(item.fixture, "profile"), ["stage"] = stage,
                            ["sourceRaw"] = item.rawProof[stage].DeepClone(), ["actualProductionGPU"] = new JArray(Floats(actual)),
                            ["actualNativeGPU"] = new JArray(Floats(native)), ["actualProductionGPUFloat32Bits"] = new JArray(Bits(actual)),
                            ["actualNativeGPUFloat32Bits"] = new JArray(Bits(native)), ["mismatchLanes"] = different,
                        };
                        rows.Add(row); report["productionDraws"] = (int)report["productionDraws"] + 1;
                        report["mismatchLanes"] = (int)report["mismatchLanes"] + different;
                        if (different != 0)
                        {
                            report["mismatchRows"] = (int)report["mismatchRows"] + 1;
                            if (report["firstMismatch"] == null) report["firstMismatch"] = row.DeepClone();
                        }
                    }
                }
                Need((int)report["productionDraws"] == 128 && rows.Count == 128 && directReferences.Count == 64, "Incomplete production draw/reference inventory.");
                report["complete"] = true; report["productionModuleDirectlyIncluded"] = true; report["shaderErrorsCheckedAfterEveryDraw"] = true;
                // Verify no identity changed during the run, including helper source.
                CheckProof(report["productionModule"]); CheckProof(report["productionHelper"]);
                CheckProof(report["sourceDiagnosticShader"]); CheckProof(report["stagedDiagnosticShader"]);
                Need((int)report["mismatchLanes"] == 0, "Production/native float32 bits differ: " + report["firstMismatch"]?.ToString(Formatting.None));
                report["passed"] = true;
                Debug.Log("ZMD_SPEC_RAMP_PRODUCTION_GPU_PASS draws=128 nativeJobs=192 mismatchedLanes=0");
            }
            catch (Exception error) { report["error"] = error.ToString(); throw; }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync; GL.sRGBWrite = oldSRGB; RenderTexture.active = oldTarget;
                command?.Release();
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output, report.ToString(Formatting.Indented) + "\n");
            }
        }

        static List<ValidatedCase> ValidateOracle(string directory, JObject report)
        {
            string preparePath = Path.Combine(directory, "prepare-report.json"), auditPath = Path.Combine(directory, "result-audit.json");
            Need(EqualHash(HashFile(preparePath), FrozenPrepareSHA256), "Frozen prepared fixture/source/helper identity manifest changed.");
            JObject data = Read(preparePath), audit = Read(auditPath);
            report["prepare"] = FileProof(preparePath); report["nativeResultAudit"] = FileProof(auditPath);
            Need(S(data, "schema") == "endfield-spec-ramp-iridescent-native-token-slices-v1" && B(data, "prepared") && !B(data, "gpuExecuted")
                && !B(data, "originalWholeShaderUnchanged") && B(data, "wrapperAndSignaturesModified") && !B(data, "cpuExpectedRGBGenerated")
                && B(data, "runnerSourceEqualsToolSource") && I(data, "caseCount") == 64 && I(data, "jobCount") == 192,
                "Require the frozen 64-case/192-job modified original-token inventory.");
            Need(S(audit, "schema") == "endfield-spec-ramp-iridescent-native-token-result-audit-v1" && B(audit, "complete") && B(audit, "passed")
                && !B(audit, "originalWholeShaderUnchanged") && !B(audit, "cpuExpectedRGBGenerated") && I(audit, "caseCount") == 64
                && I(audit, "completedJobCount") == 192 && I(audit, "expectedJobCount") == 192 && A(audit, "rows").Count == 64
                && A(audit, "missing").Count == 0 && B(audit, "sameAdapterAcrossOracleJobs") && A(audit, "hardwareAdapters").Count == 1,
                "All 192 original-token native GPU jobs must complete and pass before production comparison.");
            string adapter = A(audit, "hardwareAdapters")[0].Value<string>();
            Need(!string.IsNullOrWhiteSpace(adapter) && string.Equals(adapter.Trim(), SystemInfo.graphicsDeviceName.Trim(), StringComparison.Ordinal), "Native and Unity hardware adapter descriptions differ.");
            report["nativeAdapter"] = adapter; report["sameAdapter"] = true;
            CheckProof(data["preparer"]); CheckProof(data["sourceProgram"]); CheckProof(data["sourceLinkage"]); CheckProof(data["vertexShader"]);
            Need(EqualHash(S(data["sourceProgram"], "sha256"), FrozenSourceSHA256) && S(data, "runtimeHash") == "1c713293230ca0d6"
                && I(data["exactSourcePair"], "nativeEntry") == 664 && I(data["exactSourcePair"], "parameterEntry") == 111,
                "Original selected PS/native/reflection association differs.");
            Need(A(data, "helpers").Count == 2 && A(data, "runnerIdentity").Count == 4, "Missing preparer/helper/runner identity chain.");
            foreach (var identity in A(data, "helpers").Concat(A(data, "runnerIdentity"))) CheckProof(identity);
            Need(A(data, "runnerIdentity").Any(identity => SamePath(S(identity, "path"), S(data, "runner"))), "Frozen runner executable missing.");
            JObject shaders = O(data, "shaders"); Need(shaders.Count == 3, "Expected three original-token stages.");
            foreach (string stage in NativeStages)
            {
                var slice = O(shaders, stage); CheckProof(slice); CheckProof(slice["source"]); CheckProof(slice["assembly"]);
                Need(S(slice, "stage") == stage && EqualHash(S(slice["source"], "sha256"), FrozenSourceSHA256)
                    && B(slice, "copiedInstructionBytesIdentical") && B(slice, "originalChainAdjacent") && B(slice, "offlineContainerValidationPassed")
                    && !B(slice, "originalWholeShaderUnchanged") && B(slice, "wrapperAndSignaturesModified")
                    && A(slice, "copiedInstructions").Count == (stage == "uv" ? 8 : stage == "direct-f0" ? 1 : 3), "Original-token arithmetic slice identity/order differs: " + stage);
            }
            var cases = A(data, "cases"); var executionOrder = A(data, "executionOrder");
            Need(cases.Count == 64 && executionOrder.Count == 192, "Prepared fixture inventory differs.");
            var auditedRows = A(audit, "rows").OfType<JObject>().ToArray();
            Need(auditedRows.Length == 64 && auditedRows.Select(row => S(row, "id")).Distinct(StringComparer.Ordinal).Count() == 64, "Duplicate native result rows.");
            var auditedById = auditedRows.ToDictionary(row => S(row, "id"), StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal); var result = new List<ValidatedCase>(); int jobIndex = 0;
            foreach (JObject fixture in cases)
            {
                string id = S(fixture, "id"); Need(seen.Add(id) && auditedById.ContainsKey(id), "Duplicate/missing fixture identity.");
                JObject audited = auditedById[id], observations = O(audited, "observations"), stages = O(fixture, "stages");
                Need(B(audited, "passed") && A(audited, "errors").Count == 0 && observations.Count == 3 && stages.Count == 3, "Incomplete case audit: " + id);
                var item = ValidateInputs(fixture);
                foreach (string stage in NativeStages)
                {
                    JObject entry = O(stages, stage), observation = O(observations, stage), slice = O(shaders, stage);
                    CheckProof(entry["job"]); Need(S(entry, "shaderKey") == stage && SamePath(S(entry["job"], "path"), executionOrder[jobIndex++].Value<string>()), "Frozen execution order/stage differs.");
                    JObject job = Read(S(entry["job"], "path")); string label = id + "-" + stage;
                    Need(S(job, "Label") == label && SamePath(Path.Combine(S(job, "Output"), "replay-report.json"), S(entry, "result"))
                        && I(job, "Width") == 1 && I(job, "Height") == 1 && I(job, "RenderTargets") == 1 && S(job, "TargetFormat") == "R32G32B32A32_Float"
                        && SamePath(S(job, "PixelShader"), S(slice, "path")) && EqualHash(S(job, "PixelSha256"), S(slice, "sha256"))
                        && SamePath(S(job, "VertexShader"), S(data["vertexShader"], "path")) && EqualHash(S(job, "VertexSha256"), S(data["vertexShader"], "sha256")), "Frozen native job shader/target differs: " + label);
                    JArray uploads = A(fixture, "constantUploads");
                    Need(A(job, "Constants").Count == 2 && uploads.All(upload => A(job, "Constants").Count(value => I(value, "Slot") == I(upload, "Slot")
                        && S(value, "Stage") == S(upload, "Stage") && SamePath(S(value, "RawPath"), S(upload, "path"))) == 1), "Frozen native job CB binding differs.");
                    CheckProof(observation["replay"]); CheckProof(observation["raw"]);
                    Need(SamePath(S(observation["replay"], "path"), S(entry, "result")) && I(observation["raw"], "bytes") == 16
                        && SamePath(S(observation["raw"], "path"), Path.Combine(S(job, "Output"), "rt0.raw")), "Native observation path/extent differs.");
                    JObject replay = Read(S(entry, "result"));
                    Need(S(replay, "schema") == "endfield-native-dxbc-replay-v1" && B(replay, "passed") && B(replay, "varyingSignatureValidated") && I(replay, "drawCount") == 1
                        && S(replay, "label") == label && SamePath(S(replay, "input"), S(entry["job"], "path")) && EqualHash(S(replay, "inputSha256"), S(entry["job"], "sha256"))
                        && string.Equals(S(replay, "adapter"), adapter, StringComparison.Ordinal), "Executed native job/adapter/completion differs: " + label);
                    Need(SamePath(S(replay["pixelShader"], "path"), S(slice, "path")) && EqualHash(S(replay["pixelShader"], "sha256"), S(slice, "sha256"))
                        && I(replay["pixelShader"], "length") == I(slice, "bytes") && SamePath(S(replay["vertexShader"], "path"), S(data["vertexShader"], "path"))
                        && EqualHash(S(replay["vertexShader"], "sha256"), S(data["vertexShader"], "sha256")) && I(replay["vertexShader"], "length") == I(data["vertexShader"], "bytes"), "Executed native shader identity differs.");
                    Need(A(replay, "constants").Count == 2 && uploads.All(upload => A(replay, "constants").Count(value => I(value, "Slot") == I(upload, "Slot")
                        && S(value, "Stage") == S(upload, "Stage") && I(value, "bytes") == I(upload, "bytes") && EqualHash(S(value, "sha256"), S(upload, "sha256"))) == 1), "Executed native CB uploads differ.");
                    Need(replay["resources"] == null || !replay["resources"].HasValues, "Arithmetic native job unexpectedly received resources.");
                    Need(A(replay, "renderTargets").Count == 1, "Native render-target inventory differs.");
                    JToken rt = A(replay, "renderTargets")[0];
                    Need(I(rt, "index") == 0 && I(rt, "width") == 1 && I(rt, "height") == 1 && I(rt, "nonfiniteComponents") == 0
                        && S(rt, "format") == "R32G32B32A32_Float" && SamePath(S(rt, "path"), S(observation["raw"], "path"))
                        && EqualHash(S(rt, "sha256"), S(observation["raw"], "sha256")), "Native raw target identity/format differs.");
                    byte[] raw = File.ReadAllBytes(S(observation["raw"], "path")); JArray bits = A(observation, "float32Bits");
                    Need(bits.Count == 4 && Enumerable.Range(0, 4).All(lane => U32(raw, lane) == ParseBits(bits[lane].Value<string>()) && float.IsFinite(F32(raw, lane))), "Audited native GPU bits differ from physical raw bytes.");
                    item.nativeRaw.Add(stage, raw); item.rawProof.Add(stage, (JObject)observation["raw"].DeepClone());
                }
                result.Add(item);
            }
            Need(jobIndex == 192 && result.Count == 64, "Native validated inventory is incomplete.");
            report["nativeEvidenceFullyValidated"] = true; report["validatedNativeJobs"] = jobIndex; report["caseCount"] = result.Count;
            return result;
        }

        static ValidatedCase ValidateInputs(JObject fixture)
        {
            JArray uploads = A(fixture, "constantUploads"); Need(uploads.Count == 2, "Expected original mode and controlled input CB uploads.");
            foreach (var upload in uploads) CheckProof(upload);
            JToken mode = uploads.Single(value => I(value, "Slot") == 6 && S(value, "Stage") == "PS");
            JToken control = uploads.Single(value => I(value, "Slot") == 13 && S(value, "Stage") == "PS");
            var item = new ValidatedCase { fixture = fixture, cb6 = File.ReadAllBytes(S(mode, "path")), cb13 = File.ReadAllBytes(S(control, "path")) };
            Need(item.cb6.Length == 160 && item.cb13.Length == 64, "Controlled CB extent differs.");
            JObject bits = O(fixture, "inputFloat32Bits");
            Need(U32(item.cb6, 4) == ParseBits(S(bits, "mode")), "Original mode byteOffset16 differs.");
            for (int lane = 0; lane < 40; lane++) if (lane != 4) Need(U32(item.cb6, lane) == 0, "Unexpected original mode CB component.");
            var expectedInputBits = new Dictionary<int, string>
            {
                [0] = A(bits, "f0")[0].Value<string>(), [1] = A(bits, "f0")[1].Value<string>(), [2] = A(bits, "f0")[2].Value<string>(),
                [4] = A(bits, "sampledRS")[0].Value<string>(), [5] = A(bits, "sampledRS")[1].Value<string>(), [6] = A(bits, "sampledRS")[2].Value<string>(),
                [8] = S(bits, "ndfDensity"), [9] = S(bits, "alpha"), [10] = S(bits, "satNoV"), [12] = S(bits, "roughness"), [13] = S(bits, "metallic"),
            };
            Need(A(bits, "f0").Count == 3 && A(bits, "sampledRS").Count == 3, "Controlled RGB input bit shape differs.");
            for (int lane = 0; lane < 16; lane++)
                Need(U32(item.cb13, lane) == (expectedInputBits.TryGetValue(lane, out string value) ? ParseBits(value) : 0) && float.IsFinite(F32(item.cb13, lane)), "Controlled input CB float32 bits differ.");
            Need(float.IsFinite(F32(item.cb6, 4)), "Nonfinite source mode input.");
            return item;
        }

        static JObject Read(string path) { return JObject.Parse(File.ReadAllText(path)); }
        static JObject O(JToken token, string name) { var value = token?[name] as JObject; Need(value != null, "Missing object: " + name); return value; }
        static JArray A(JToken token, string name) { var value = token?[name] as JArray; Need(value != null, "Missing array: " + name); return value; }
        static string S(JToken token, string name) { string value = token?[name]?.Value<string>(); Need(value != null, "Missing string: " + name); return value; }
        static int I(JToken token, string name) { int? value = token?[name]?.Value<int?>(); Need(value.HasValue, "Missing integer: " + name); return value.Value; }
        static bool B(JToken token, string name) { bool? value = token?[name]?.Value<bool?>(); Need(value.HasValue, "Missing boolean: " + name); return value.Value; }
        static void CheckProof(JToken proof)
        {
            string path = S(proof, "path"); byte[] raw = File.ReadAllBytes(path);
            Need(raw.Length == I(proof, "bytes") && raw.Length > 0 && EqualHash(HashBytes(raw), S(proof, "sha256")), "Frozen evidence bytes/SHA changed: " + path);
        }
        static JObject FileProof(string path) { return new JObject { ["path"] = Path.GetFullPath(path), ["bytes"] = new FileInfo(path).Length, ["sha256"] = HashFile(path) }; }
        static uint ParseBits(string value) { Need(value != null && value.Length == 8, "Expected eight hexadecimal float32 bits."); return uint.Parse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture); }
        static float F32(byte[] bytes, int lane) { return BitConverter.ToSingle(bytes, lane * 4); }
        static uint U32(byte[] bytes, int lane) { return BitConverter.ToUInt32(bytes, lane * 4); }
        static float[] Floats(byte[] bytes) { return Enumerable.Range(0, 4).Select(lane => F32(bytes, lane)).ToArray(); }
        static string[] Bits(byte[] bytes) { return Enumerable.Range(0, 4).Select(lane => U32(bytes, lane).ToString("x8", CultureInfo.InvariantCulture)).ToArray(); }
        static bool EqualHash(string first, string second) { return first?.Length == 64 && second?.Length == 64 && string.Equals(first, second, StringComparison.OrdinalIgnoreCase); }
        static bool SamePath(string first, string second) { return !string.IsNullOrWhiteSpace(first) && !string.IsNullOrWhiteSpace(second) && string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase); }
        static string HashFile(string path) { return HashBytes(File.ReadAllBytes(path)); }
        static string HashBytes(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void CheckShader(Shader shader) { foreach (var message in ShaderUtil.GetShaderMessages(shader)) Need(message.severity.ToString() != "Error", message.message); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
