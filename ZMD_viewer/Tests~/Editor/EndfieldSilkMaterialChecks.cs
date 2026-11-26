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
    /// <summary>Dry Advance0 production material tints versus completed native
    /// original-token GPU observations. Root exclusively owns execution.</summary>
    public static class EndfieldSilkMaterialChecks
    {
        const string PrepareSHA = "6e2ea21374cd28b804592040f412a614aeb1ea36692c134eacfa69e8873d7365";
        const string ModuleSHA = "ddb534560b8726fab6e4a2a0dae6c53cbf2a2335e5d81d838c396d09d0cf2342";
        const string ShaderSHA = "bcf463509c83674135686c497230456fda5d10db0b177049feeb9e6afb2929ca";
        const string ModulePath = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldSilk.hlsl";
        const string ShaderName = "Hidden/HoShader/Endfield/Tests/SilkMaterial";
        static readonly string[] Stages = { "albedo", "shadow", "composition" };
        static readonly Dictionary<string, int> ScalarLanes = new Dictionary<string, int>
        {
            ["_SilkStockingsSpecularInt"] = 72, ["_SilkStockingsSpecularFalloff"] = 73,
            ["_SilkStockingsSpecularMinAtMinWetness"] = 74, ["_SilkStockingsMinAffect"] = 75,
            ["_SilkStockingsMaxAffect"] = 76, ["_SilkStockingsSpecularValue"] = 78,
            ["_SilkStockingsAdvance"] = 79, ["_SilkStockingsAnisoDirection"] = 80,
        };
        sealed class Fixture
        {
            public JObject source;
            public byte[] material, control;
            public readonly Dictionary<string, byte[]> native = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, JObject> rawProof = new Dictionary<string, JObject>(StringComparer.Ordinal);
        }

        public static void RunProduction()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            string directory = Path.Combine(project, "TestResults/SeraphSilk"), output = Path.Combine(directory, "production-tints-gpu.json");
            var rows = new JArray(); var composition = new JArray(); var identities = new List<JObject>();
            var report = new JObject
            {
                ["schema"] = "endfield-silk-production-material-tints-gpu-v1", ["passed"] = false, ["complete"] = false,
                ["utc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ["scope"] = "32 controlled dry Advance0 material inputs,64 production draws directly including the existing EndfieldSilk.hlsl EndfieldNativeSilkMaterial function. Albedo/shadow RGB plus viewOpacity compare all RGBA float32 bits with completed same-adapter original-token GPU raw. Normal/view dot remains a GPU caller operation; raw source colors/scalars are uploaded without Color conversion.",
                ["boundary"] = "Alpha is viewOpacity, not final material alpha. Modified original wrappers/signatures and controlled samples/normals/view/shadow input; no CPU expected RGB/dot/opacity, finite filtering, tolerance, source texture sampling, wet/Advance1, complete anisotropic lobe, actual Forward, scene or captured-frame claim. Original composition32 references are recorded only: no copied formula in this test is called production.",
                ["graphicsApi"] = SystemInfo.graphicsDeviceType.ToString(), ["unity"] = Application.unityVersion,
                ["adapter"] = SystemInfo.graphicsDeviceName, ["deviceVersion"] = SystemInfo.graphicsDeviceVersion,
                ["cpuExpectedRGBGenerated"] = false, ["expectedProductionDraws"] = 64, ["draws"] = 0,
                ["mismatchRows"] = 0, ["mismatchLanes"] = 0, ["compositionProductionCompared"] = false,
                ["compositionIntegrationPending"] = true, ["rows"] = rows, ["compositionNativeReferences"] = composition,
            };
            Material material = null; RenderTexture target = null; CommandBuffer command = null;
            RenderTexture oldTarget = RenderTexture.active; bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSRGB = GL.sRGBWrite;
            try
            {
                Need(SamePath(project, "D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject"), "Use the sole existing validation project.");
                Need(BitConverter.IsLittleEndian && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Run serially in the original little-endian D3D11 Viewer.");
                Need(SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat), "RGBAFloat unsupported.");
                var fixtures = ValidateOracle(Path.Combine(directory, "NativeOracle"), report, identities);
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(ModulePath); Need(package != null, "Production Silk module missing.");
                string moduleFile = Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldSilk.hlsl");
                var moduleProof = FileProof(moduleFile); identities.Add(moduleProof); report["productionModule"] = moduleProof;
                Need(EqualHash(S(moduleProof, "sha256"), ModuleSHA), "Existing production Silk module changed before the baseline comparison.");
                string helper = Path.GetFullPath(Path.Combine(package.resolvedPath, "../ZMD_viewer/Tests~/Editor/EndfieldSilkMaterialChecks.cs"));
                var helperProof = FileProof(helper); identities.Add(helperProof); report["productionHelper"] = helperProof;
                string shaderFile = Path.ChangeExtension(helper, ".shader");
                var shaderProof = FileProof(shaderFile); identities.Add(shaderProof); report["sourceDiagnosticShader"] = shaderProof;
                Need(EqualHash(S(shaderProof, "sha256"), ShaderSHA), "Diagnostic shader source changed.");
                Shader shader = Shader.Find(ShaderName); Need(shader != null && shader.isSupported, "Stage the exact diagnostic shader first.");
                string asset = AssetDatabase.GetAssetPath(shader); var shaderPackage = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(asset);
                string staged = shaderPackage == null ? Path.GetFullPath(asset) : Path.Combine(shaderPackage.resolvedPath, asset.Substring(shaderPackage.assetPath.Length).TrimStart('/', '\\'));
                var stagedProof = FileProof(staged); identities.Add(stagedProof); report["stagedDiagnosticShader"] = stagedProof;
                Need(EqualHash(S(stagedProof, "sha256"), ShaderSHA) && File.ReadAllText(staged).Contains("#include \"" + ModulePath + "\""), "Staged shader must directly include existing production with frozen bytes.");
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                Need(material.passCount == 2 && material.FindPass("Albedo") == 0 && material.FindPass("Shadow") == 1, "Expected exactly two production tint passes.");
                ShaderUtil.allowAsyncCompilation = false; GL.sRGBWrite = false;
                for (int pass = 0; pass < 2; pass++) { ShaderUtil.CompilePass(material, pass, true); CheckShader(shader); }
                target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1, useMipMap = false, autoGenerateMips = false };
                Need(target.Create(), "Cannot allocate tint readback target."); command = new CommandBuffer { name = "Silk native material tint bit comparison" };
                string rawDirectory = Path.Combine(directory, "ProductionTintRaw"); Directory.CreateDirectory(rawDirectory);
                foreach (var item in fixtures)
                {
                    material.SetVector("_BaseSample", V4(item.control, 0)); material.SetVector("_SourceBaseColor", V4(item.material, 24));
                    material.SetVector("_ShadowAlbedo", V4(item.control, 4)); material.SetVector("_SourceNormal", V4(item.control, 8)); material.SetVector("_SourceView", V4(item.control, 12));
                    material.SetVector("_SilkStockingsDryColor", V4(item.material, 60)); material.SetVector("_SilkStockingsWetColor", V4(item.material, 64)); material.SetVector("_SilkStockingsColor", V4(item.material, 68));
                    foreach (var field in ScalarLanes) material.SetFloat(field.Key, F32(item.material, field.Value));
                    string id = S(item.source, "id");
                    composition.Add(new JObject { ["id"] = id, ["nativeRaw"] = item.rawProof["composition"].DeepClone(),
                        ["nativeFloat32Bits"] = new JArray(Bits(item.native["composition"])), ["productionCompared"] = false, ["integrationPending"] = true });
                    for (int pass = 0; pass < 2; pass++)
                    {
                        string stage = Stages[pass]; command.Clear(); command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, 1, 1));
                        command.ClearRenderTarget(false, true, Color.magenta); command.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 3, 1);
                        Graphics.ExecuteCommandBuffer(command); CheckShader(shader);
                        var readback = AsyncGPUReadback.Request(target, 0); readback.WaitForCompletion(); Need(!readback.hasError && readback.GetData<byte>().Length == 16, "Raw tint readback failed.");
                        var actual = new byte[16]; readback.GetData<byte>().CopyTo(actual); byte[] native = item.native[stage];
                        string rawPath = Path.Combine(rawDirectory, id + "-" + stage + ".raw"); File.WriteAllBytes(rawPath, actual);
                        int different = Enumerable.Range(0, 4).Count(lane => U32(actual, lane) != U32(native, lane));
                        var row = new JObject { ["id"] = id, ["stage"] = stage, ["nativeRaw"] = item.rawProof[stage].DeepClone(), ["productionRaw"] = FileProof(rawPath),
                            ["nativeFloat32Bits"] = new JArray(Bits(native)), ["productionFloat32Bits"] = new JArray(Bits(actual)), ["nativeRGBA"] = Values(native), ["productionRGBA"] = Values(actual),
                            ["alphaMeaning"] = "viewOpacity", ["mismatchLanes"] = different, ["passed"] = different == 0 };
                        rows.Add(row); report["draws"] = I(report, "draws") + 1; report["mismatchLanes"] = I(report, "mismatchLanes") + different;
                        if (different != 0) { report["mismatchRows"] = I(report, "mismatchRows") + 1; if (report["firstMismatch"] == null) report["firstMismatch"] = row.DeepClone(); }
                    }
                }
                Need(I(report, "draws") == 64 && rows.Count == 64 && composition.Count == 32, "Incomplete tint/composition reference inventory.");
                foreach (var identity in identities) CheckProof(identity);
                report["complete"] = true; report["productionModuleDirectlyIncluded"] = true; report["shaderErrorsCheckedAfterEveryDraw"] = true;
                Need(I(report, "mismatchRows") == 0, "Existing production tint/native RGBA float32 bits differ: " + report["firstMismatch"]?.ToString(Formatting.None));
                report["passed"] = true; Debug.Log("ZMD_SILK_MATERIAL_TINTS_GPU_PASS draws=64 nativeJobs=96 compositionProductionCompared=0");
            }
            catch (Exception error) { report["error"] = error.ToString(); throw; }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync; GL.sRGBWrite = oldSRGB; RenderTexture.active = oldTarget;
                command?.Release(); if (target != null) { target.Release(); Object.DestroyImmediate(target); } if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(directory); File.WriteAllText(output, report.ToString(Formatting.Indented) + "\n");
            }
        }

        static List<Fixture> ValidateOracle(string directory, JObject report, List<JObject> identities)
        {
            string preparePath = Path.Combine(directory, "prepare-report.json"), auditPath = Path.Combine(directory, "result-audit.json");
            Need(EqualHash(HashFile(preparePath), PrepareSHA), "Frozen Silk preparation changed.");
            JObject data = Read(preparePath), audit = Read(auditPath); var prepareProof = FileProof(preparePath); var auditProof = FileProof(auditPath);
            identities.Add(prepareProof); identities.Add(auditProof); report["prepare"] = prepareProof; report["nativeAudit"] = auditProof;
            Need(S(data, "schema") == "endfield-silk-native-token-slices-v1" && B(data, "prepared") && !B(data, "gpuExecuted")
                && !B(data, "originalWholeShaderUnchanged") && B(data, "wrapperAndSignaturesModified") && !B(data, "cpuExpectedRGBGenerated")
                && B(data, "runnerSourceEqualsToolSource") && I(data, "caseCount") == 32 && I(data, "jobCount") == 96, "Expected the frozen32-case/96-job modified original-token inventory.");
            Need(S(audit, "schema") == "endfield-silk-native-token-result-audit-v1" && B(audit, "complete") && B(audit, "passed")
                && !B(audit, "originalWholeShaderUnchanged") && !B(audit, "cpuExpectedRGBGenerated") && I(audit, "caseCount") == 32
                && I(audit, "completedJobCount") == 96 && I(audit, "expectedJobCount") == 96 && A(audit, "missing").Count == 0
                && B(audit, "sameAdapterAcrossOracleJobs") && A(audit, "hardwareAdapters").Count == 1, "All96 native stages must complete and pass before comparing tints.");
            string adapter = A(audit, "hardwareAdapters")[0].Value<string>(); Need(!string.IsNullOrWhiteSpace(adapter) && adapter.Trim() == SystemInfo.graphicsDeviceName.Trim(), "Native/Unity adapter descriptions differ.");
            report["nativeAdapter"] = adapter; report["sameAdapter"] = true;
            CollectProofs(data, identities); CollectProofs(audit, identities);
            Need(EqualHash(S(data["sourceProgram"], "sha256"), "4d824bf8b7339cc1d12449c4ea9cc52082a1b6aebdca948d467e0ea17d58d245")
                && S(data, "runtimeHash") == "bb456dacd421499c" && I(data["exactSourcePair"], "nativeEntry") == 696 && I(data["exactSourcePair"], "parameterEntry") == 134,
                "Exact selected Silk program/native/reflection differs.");
            JObject provenance = O(data, "inputProvenance"); Need(I(provenance, "Advance") == 0 && I(provenance, "fixedWetness") == 0, "Only dry Advance0 is qualified.");
            byte[] captured = File.ReadAllBytes(S(provenance["capturedWindow"], "path"));
            Need(captured.Length == 512 && EqualHash(Hash(captured), "1b0e78ee49458f93e34d41b10bcb30fefbadf13e7f9574850ac07dd389702165") && U32(captured, 79) == 0, "Captured original material window/Advance changed.");
            JObject shaders = O(data, "shaders"); Need(shaders.Count == 3, "Expected albedo/shadow/composition native stage identities.");
            byte[] sourceCode = ShaderCode(File.ReadAllBytes(S(data["sourceProgram"], "path")));
            foreach (string stage in Stages)
            {
                JObject slice = O(shaders, stage); JArray copied = A(slice, "copiedInstructions");
                Need(S(slice, "stage") == stage && B(slice, "originalChainsAdjacent") && B(slice, "copiedInstructionBytesIdentical")
                    && B(slice, "offlineContainerValidationPassed") && !B(slice, "originalWholeShaderUnchanged") && B(slice, "wrapperAndSignaturesModified")
                    && copied.Count == (stage == "composition" ? 2 : 24), "Original chain/source/ABI proof differs: " + stage);
                byte[] code = ShaderCode(File.ReadAllBytes(S(slice, "path")));
                foreach (var instruction in copied)
                {
                    int a = I(instruction, "sourceSHEXByteStart"), b = I(instruction, "sliceSHEXByteStart"), count = I(instruction, "bytes");
                    Need(count > 0 && a >= 8 && b >= 8 && a + count <= sourceCode.Length && b + count <= code.Length, "Invalid copied instruction extent.");
                    byte[] original = sourceCode.Skip(a).Take(count).ToArray(); Need(original.SequenceEqual(code.Skip(b).Take(count)) && EqualHash(Hash(original), S(instruction, "sha256")), "Original/slice instruction bytes differ.");
                }
                foreach (var group in copied.GroupBy(row => S(row, "chain")))
                {
                    var chain = group.ToArray(); for (int i = 1; i < chain.Length; i++)
                        Need(I(chain[i], "sliceSHEXByteStart") == I(chain[i - 1], "sliceSHEXByteStart") + I(chain[i - 1], "bytes")
                            && I(chain[i], "sourceSHEXByteStart") == I(chain[i - 1], "sourceSHEXByteStart") + I(chain[i - 1], "bytes"), "Original selected chain is not adjacent.");
                }
            }
            JArray cases = A(data, "cases"), order = A(data, "executionOrder"), audited = A(audit, "rows");
            Need(cases.Count == 32 && order.Count == 96 && audited.Count == 32 && audited.Select(row => S(row, "id")).Distinct(StringComparer.Ordinal).Count() == 32, "Native fixture inventory differs.");
            var byId = audited.ToDictionary(row => S(row, "id"), StringComparer.Ordinal); var seen = new HashSet<string>(StringComparer.Ordinal); var result = new List<Fixture>(); int jobIndex = 0;
            foreach (JObject fixture in cases)
            {
                string id = S(fixture, "id"); Need(System.Text.RegularExpressions.Regex.IsMatch(id, @"^[A-Za-z0-9_.-]+$") && seen.Add(id) && byId.ContainsKey(id), "Invalid/duplicate/missing fixture identity.");
                JToken checkedCase = byId[id]; Need(B(checkedCase, "passed") && A(checkedCase, "errors").Count == 0, "Native case failed: " + id);
                JObject entries = O(fixture, "stages"), observations = O(checkedCase, "observations"); Need(entries.Count == 3 && observations.Count == 3, "Incomplete native stage inventory.");
                var item = ValidateInputs(fixture, captured); JArray uploads = A(fixture, "constantUploads");
                foreach (string stage in Stages)
                {
                    JObject entry = O(entries, stage), observed = O(observations, stage), slice = O(shaders, stage);
                    Need(S(entry, "shaderKey") == stage && SamePath(S(entry["job"], "path"), order[jobIndex++].Value<string>()), "Native job order/stage differs.");
                    JObject job = Read(S(entry["job"], "path")); string label = id + "-" + stage;
                    Need(S(job, "Label") == label && I(job, "Width") == 1 && I(job, "Height") == 1 && I(job, "RenderTargets") == 1 && S(job, "TargetFormat") == "R32G32B32A32_Float"
                        && SamePath(S(job, "PixelShader"), S(slice, "path")) && EqualHash(S(job, "PixelSha256"), S(slice, "sha256"))
                        && SamePath(S(job, "VertexShader"), S(data["vertexShader"], "path")) && EqualHash(S(job, "VertexSha256"), S(data["vertexShader"], "sha256")), "Frozen native job shader/target differs.");
                    Need(A(job, "Constants").Count == 2 && uploads.All(upload => A(job, "Constants").Count(value => I(value, "Slot") == I(upload, "Slot")
                        && S(value, "Stage") == S(upload, "Stage") && SamePath(S(value, "RawPath"), S(upload, "path"))) == 1), "Frozen CB bindings differ.");
                    Need(SamePath(S(entry, "result"), Path.Combine(S(job, "Output"), "replay-report.json")) && SamePath(S(observed["replay"], "path"), S(entry, "result"))
                        && I(observed["raw"], "bytes") == 16 && SamePath(S(observed["raw"], "path"), Path.Combine(S(job, "Output"), "rt0.raw")), "Native output extent/path differs.");
                    JObject replay = Read(S(entry, "result"));
                    Need(S(replay, "schema") == "endfield-native-dxbc-replay-v1" && B(replay, "passed") && B(replay, "varyingSignatureValidated") && I(replay, "drawCount") == 1
                        && S(replay, "label") == label && SamePath(S(replay, "input"), S(entry["job"], "path")) && EqualHash(S(replay, "inputSha256"), S(entry["job"], "sha256"))
                        && S(replay, "adapter") == adapter && EqualHash(S(replay["pixelShader"], "sha256"), S(slice, "sha256")) && I(replay["pixelShader"], "length") == I(slice, "bytes")
                        && EqualHash(S(replay["vertexShader"], "sha256"), S(data["vertexShader"], "sha256")), "Executed job/shader/adapter identity differs.");
                    Need(A(replay, "constants").Count == 2 && uploads.All(upload => A(replay, "constants").Count(value => I(value, "Slot") == I(upload, "Slot")
                        && S(value, "Stage") == S(upload, "Stage") && I(value, "bytes") == I(upload, "bytes") && EqualHash(S(value, "sha256"), S(upload, "sha256"))) == 1), "Executed source/control CB uploads differ.");
                    Need((replay["resources"] == null || !replay["resources"].HasValues) && A(replay, "renderTargets").Count == 1, "Unexpected native resources or targets.");
                    JToken rt = A(replay, "renderTargets")[0]; Need(I(rt, "index") == 0 && I(rt, "width") == 1 && I(rt, "height") == 1 && S(rt, "format") == "R32G32B32A32_Float"
                        && SamePath(S(rt, "path"), S(observed["raw"], "path")) && EqualHash(S(rt, "sha256"), S(observed["raw"], "sha256")), "Native raw target differs.");
                    byte[] raw = File.ReadAllBytes(S(observed["raw"], "path")); JArray bits = A(observed, "float32Bits");
                    Need(bits.Count == 4 && Enumerable.Range(0, 4).All(lane => U32(raw, lane) == ParseBits(bits[lane].Value<string>())), "Native observed/raw bits differ.");
                    item.native.Add(stage, raw); item.rawProof.Add(stage, (JObject)observed["raw"].DeepClone());
                }
                result.Add(item);
            }
            Need(result.Count == 32 && jobIndex == 96, "Incomplete validated native inventory."); report["validatedNativeJobs"] = jobIndex; report["nativeEvidenceFullyValidated"] = true; return result;
        }

        static Fixture ValidateInputs(JObject fixture, byte[] captured)
        {
            JArray uploads = A(fixture, "constantUploads"); Need(uploads.Count == 2, "Expected exactly two CB uploads.");
            var item = new Fixture { source = fixture,
                material = File.ReadAllBytes(S(uploads.Single(value => I(value, "Slot") == 6 && S(value, "Stage") == "PS"), "path")),
                control = File.ReadAllBytes(S(uploads.Single(value => I(value, "Slot") == 13 && S(value, "Stage") == "PS"), "path")) };
            Need(item.material.Length == 512 && item.control.Length == 96 && U32(item.material, 79) == 0, "CB extent/Advance differs.");
            JObject bits = O(fixture, "inputFloat32Bits"); var lanes = new Dictionary<int, string>();
            foreach (var field in new Dictionary<string, int> { ["baseSampleRGBA"] = 0, ["shadowAlbedo"] = 4, ["normal"] = 8, ["view"] = 12, ["F0"] = 16 })
            { JArray values = A(bits, field.Key); Need(values.Count == (field.Key == "baseSampleRGBA" ? 4 : 3), "Input vector shape differs."); for (int i = 0; i < values.Count; i++) lanes.Add(field.Value + i, values[i].Value<string>()); }
            lanes.Add(20, S(bits, "silkLobe")); lanes.Add(21, S(bits, "isotropicLobe"));
            for (int lane = 0; lane < 24; lane++) Need(U32(item.control, lane) == (lanes.TryGetValue(lane, out string word) ? ParseBits(word) : 0), "Input CB float32 bits differ.");
            JArray baseColor = A(bits, "baseColorRGBA"); Need(baseColor.Count == 4, "BaseColor shape differs.");
            for (int lane = 0; lane < 128; lane++) Need(U32(item.material, lane) == (lane >= 24 && lane < 28 ? ParseBits(baseColor[lane - 24].Value<string>()) : U32(captured, lane)), "Unexpected material CB mutation.");
            return item;
        }
        static void CollectProofs(JToken token, List<JObject> proofs)
        {
            if (token is JObject record)
            { if (record["path"]?.Type == JTokenType.String && record["bytes"]?.Type == JTokenType.Integer && record["sha256"]?.Type == JTokenType.String) { CheckProof(record); proofs.Add(record); } foreach (var property in record.Properties()) CollectProofs(property.Value, proofs); }
            else if (token is JArray array) foreach (var child in array) CollectProofs(child, proofs);
        }
        static byte[] ShaderCode(byte[] bytes)
        {
            Need(bytes.Length >= 32 && BitConverter.ToUInt32(bytes, 0) == 0x43425844u, "Invalid DXBC."); int count = checked((int)BitConverter.ToUInt32(bytes, 28)); Need(count > 0 && 32L + count * 4L <= bytes.Length, "Invalid DXBC table."); byte[] code = null;
            for (int i = 0; i < count; i++) { int offset = checked((int)BitConverter.ToUInt32(bytes, 32 + i * 4)); Need(offset >= 32 && offset + 8L <= bytes.Length, "Invalid DXBC offset."); uint tag = BitConverter.ToUInt32(bytes, offset); int length = checked((int)BitConverter.ToUInt32(bytes, offset + 4)); Need(length >= 0 && offset + 8L + length <= bytes.Length, "Invalid DXBC extent."); if (tag == 0x58454853u || tag == 0x52444853u) { Need(code == null, "Duplicate shader code."); code = bytes.Skip(offset + 8).Take(length).ToArray(); } }
            Need(code != null && code.Length >= 8, "Shader code missing."); return code;
        }
        static JObject Read(string path) => JObject.Parse(File.ReadAllText(path));
        static JObject O(JToken token, string key) { var value = token?[key] as JObject; Need(value != null, "Missing object: " + key); return value; }
        static JArray A(JToken token, string key) { var value = token?[key] as JArray; Need(value != null, "Missing array: " + key); return value; }
        static string S(JToken token, string key) { string value = token?[key]?.Value<string>(); Need(value != null, "Missing string: " + key); return value; }
        static int I(JToken token, string key) { int? value = token?[key]?.Value<int?>(); Need(value.HasValue, "Missing integer: " + key); return value.Value; }
        static bool B(JToken token, string key) { bool? value = token?[key]?.Value<bool?>(); Need(value.HasValue, "Missing boolean: " + key); return value.Value; }
        static void CheckProof(JToken proof) { byte[] bytes = File.ReadAllBytes(S(proof, "path")); Need(bytes.Length > 0 && bytes.Length == I(proof, "bytes") && EqualHash(Hash(bytes), S(proof, "sha256")), "Frozen evidence changed: " + S(proof, "path")); }
        static JObject FileProof(string path) => new JObject { ["path"] = Path.GetFullPath(path), ["bytes"] = new FileInfo(path).Length, ["sha256"] = HashFile(path) };
        static float F32(byte[] bytes, int lane) => BitConverter.ToSingle(bytes, lane * 4);
        static uint U32(byte[] bytes, int lane) => BitConverter.ToUInt32(bytes, lane * 4);
        static Vector4 V4(byte[] bytes, int lane) => new Vector4(F32(bytes, lane), F32(bytes, lane + 1), F32(bytes, lane + 2), F32(bytes, lane + 3));
        static uint ParseBits(string value) { Need(value != null && value.Length == 8, "Expected hexadecimal float32 bits."); return uint.Parse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture); }
        static string[] Bits(byte[] bytes) => Enumerable.Range(0, 4).Select(i => U32(bytes, i).ToString("x8", CultureInfo.InvariantCulture)).ToArray();
        static JArray Values(byte[] bytes) => new JArray(Enumerable.Range(0, 4).Select(i => float.IsFinite(F32(bytes, i)) ? (JToken)new JValue(F32(bytes, i)) : new JValue("nonfinite:0x" + U32(bytes, i).ToString("x8", CultureInfo.InvariantCulture))));
        static bool EqualHash(string a, string b) => a?.Length == 64 && b?.Length == 64 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        static bool SamePath(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        static string HashFile(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void CheckShader(Shader shader) { foreach (var error in ShaderUtil.GetShaderMessages(shader)) Need(error.severity.ToString() != "Error", error.message); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
