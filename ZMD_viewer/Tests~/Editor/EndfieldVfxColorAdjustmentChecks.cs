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
    /// <summary>Root owns staging/execution in the sole Viewer. This helper
    /// compares the production function against modified original-token GPU
    /// readbacks, never a CPU color formula or a scene framebuffer.</summary>
    public static class EndfieldVfxColorAdjustmentChecks
    {
        const string FrozenPrepareSHA256 = "e4650b109387edd710969ab8613640b91ce6d6dd1f78e46c65f7e03c7defcb14";
        const string FrozenModuleSHA256 = "6a1af88f224d9f628715ffab26952658277bf6af65dc3b7f330a656effd056aa";
        const string FrozenShaderSHA256 = "0d7cf597f795120f3acedfb2118a166da10d02320cbcf6b1c7c57760274d62ea";
        const string ModulePath = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldVfxColorAdjustment.hlsl";
        const string ShaderName = "Hidden/HoShader/Endfield/Tests/VfxColorAdjustment";
        const int CaseCount = 44;

        sealed class ValidatedCase
        {
            public JObject fixture, nativeRawProof;
            public byte[] material, control, native;
        }

        public static void RunProduction()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            string oracle = Path.Combine(project, "TestResults/LaevatainVfxColorAdjustment/NativeOracle");
            string output = Path.Combine(project, "TestResults/LaevatainVfxColorAdjustment/production-gpu.json");
            var rows = new JArray(); var identities = new List<JObject>();
            var report = new JObject
            {
                ["schema"] = "endfield-vfx-color-adjustment-production-gpu-v1",
                ["utc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ["scope"] = "44 controlled one-pixel draws directly including EndfieldVfxColorAdjustment.hlsl. Production RGB compares every float32 bit with completed same-adapter original-token native GPU raw RGB; production alpha is independently required to be1. Native alpha is the original r13.w probe and is recorded, not compared with the function API.",
                ["boundary"] = "Modified original signatures/wrapper; no CPU expected RGB, finite-only filtering, epsilon, texture sampling, complete original PS, Forward/material transport, scene or captured-image acceptance. Width0 native nonfinite outputs remain observable by full bits and classifications.",
                ["unity"] = Application.unityVersion, ["graphicsApi"] = SystemInfo.graphicsDeviceType.ToString(),
                ["adapter"] = SystemInfo.graphicsDeviceName, ["deviceVersion"] = SystemInfo.graphicsDeviceVersion,
                ["adapterIdentityBasis"] = "Exact trimmed native DXGI description and Unity device name; no native adapter LUID is exposed.",
                ["passed"] = false, ["complete"] = false, ["cpuExpectedRGBGenerated"] = false,
                ["expectedDraws"] = CaseCount, ["draws"] = 0, ["mismatchRows"] = 0, ["mismatchRGBLanes"] = 0,
                ["productionAlphaMismatches"] = 0, ["nativeNonfiniteRGBLanes"] = 0, ["productionNonfiniteRGBLanes"] = 0,
                ["rows"] = rows,
            };
            Material material = null; RenderTexture target = null; CommandBuffer command = null;
            RenderTexture oldTarget = RenderTexture.active;
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSRGB = GL.sRGBWrite;
            try
            {
                Need(BitConverter.IsLittleEndian && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11,
                    "Root must run serially in the sole original Viewer on little-endian D3D11.");
                Need(SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat), "RGBAFloat is unsupported.");
                var cases = ValidateOracle(oracle, report, identities);
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(ModulePath);
                Need(package != null, "Production VfxColorAdjustment module is not installed.");
                string moduleFile = Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldVfxColorAdjustment.hlsl");
                JObject moduleProof = FileProof(moduleFile); identities.Add(moduleProof); report["productionModule"] = moduleProof;
                Need(EqualHash(S(moduleProof, "sha256"), FrozenModuleSHA256), "Production module changed after diagnostic preparation.");
                string helperFile = Path.GetFullPath(Path.Combine(package.resolvedPath, "../ZMD_viewer/Tests~/Editor/EndfieldVfxColorAdjustmentChecks.cs"));
                var helperProof = FileProof(helperFile); identities.Add(helperProof); report["productionHelper"] = helperProof;
                string shaderFile = Path.ChangeExtension(helperFile, ".shader");
                var shaderProof = FileProof(shaderFile); identities.Add(shaderProof); report["sourceDiagnosticShader"] = shaderProof;
                Need(EqualHash(S(shaderProof, "sha256"), FrozenShaderSHA256), "Diagnostic source shader changed.");
                var shader = Shader.Find(ShaderName); Need(shader != null && shader.isSupported, "Root must stage the exact diagnostic shader first.");
                string asset = AssetDatabase.GetAssetPath(shader); Need(!string.IsNullOrWhiteSpace(asset), "Missing staged shader asset.");
                var shaderPackage = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(asset);
                string staged = shaderPackage == null ? Path.GetFullPath(asset)
                    : Path.Combine(shaderPackage.resolvedPath, asset.Substring(shaderPackage.assetPath.Length).TrimStart('/', '\\'));
                var stagedProof = FileProof(staged); identities.Add(stagedProof); report["stagedDiagnosticShader"] = stagedProof;
                Need(EqualHash(S(stagedProof, "sha256"), FrozenShaderSHA256)
                    && File.ReadAllText(staged).Contains("#include \"" + ModulePath + "\""), "Staged shader must directly include the production module with exact frozen bytes.");
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                Need(material.passCount == 1 && material.FindPass("Production") == 0, "Expected exactly one production pass.");
                ShaderUtil.allowAsyncCompilation = false; GL.sRGBWrite = false;
                ShaderUtil.CompilePass(material, 0, true); CheckShader(shader);
                target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1, useMipMap = false, autoGenerateMips = false };
                Need(target.Create(), "Cannot allocate one-pixel RGBAFloat target.");
                command = new CommandBuffer { name = "VFX color adjustment native RGB bit comparison" };
                foreach (var item in cases)
                {
                    // Upload original/control input bytes, never numeric expected RGB.
                    material.SetVector("_InputColorAndNoV", V4(item.control, 0));
                    material.SetVector("_Adjustment", V4(item.material, 12));
                    material.SetVector("_Rim", V4(item.material, 16));
                    material.SetVector("_AdjustmentBlend", V4(item.material, 32));
                    material.SetVector("_AdjustmentRimColor", V4(item.material, 36));
                    command.Clear(); command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, 1, 1));
                    command.ClearRenderTarget(false, true, Color.magenta);
                    command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                    Graphics.ExecuteCommandBuffer(command); CheckShader(shader);
                    var readback = AsyncGPUReadback.Request(target, 0); readback.WaitForCompletion();
                    Need(!readback.hasError && readback.GetData<byte>().Length == 16, "RGBAFloat readback failed.");
                    var actual = new byte[16]; readback.GetData<byte>().CopyTo(actual);
                    int differences = Enumerable.Range(0, 3).Count(lane => U32(actual, lane) != U32(item.native, lane));
                    bool alphaExact = U32(actual, 3) == 0x3f800000u;
                    var row = new JObject
                    {
                        ["id"] = S(item.fixture, "id"), ["category"] = S(item.fixture, "category"),
                        ["nativeRaw"] = item.nativeRawProof.DeepClone(), ["nativeFloat32Bits"] = new JArray(Bits(item.native)),
                        ["productionFloat32Bits"] = new JArray(Bits(actual)), ["nativeClassifications"] = new JArray(Classes(item.native)),
                        ["productionClassifications"] = new JArray(Classes(actual)), ["nativeRGBA"] = Values(item.native), ["productionRGBA"] = Values(actual),
                        ["nativeAlphaCompared"] = false, ["productionAlphaExact1"] = alphaExact, ["mismatchRGBLanes"] = differences,
                        ["passed"] = differences == 0 && alphaExact,
                    };
                    rows.Add(row); report["draws"] = I(report, "draws") + 1;
                    report["mismatchRGBLanes"] = I(report, "mismatchRGBLanes") + differences;
                    report["productionAlphaMismatches"] = I(report, "productionAlphaMismatches") + (alphaExact ? 0 : 1);
                    report["nativeNonfiniteRGBLanes"] = I(report, "nativeNonfiniteRGBLanes") + Enumerable.Range(0, 3).Count(i => Classification(U32(item.native, i)) != "finite");
                    report["productionNonfiniteRGBLanes"] = I(report, "productionNonfiniteRGBLanes") + Enumerable.Range(0, 3).Count(i => Classification(U32(actual, i)) != "finite");
                    if (differences != 0 || !alphaExact)
                    {
                        report["mismatchRows"] = I(report, "mismatchRows") + 1;
                        if (report["firstMismatch"] == null) report["firstMismatch"] = row.DeepClone();
                    }
                }
                Need(I(report, "draws") == CaseCount && rows.Count == CaseCount, "Incomplete production draw inventory.");
                foreach (var proof in identities) CheckProof(proof);
                report["complete"] = true; report["productionModuleDirectlyIncluded"] = true;
                report["shaderErrorsCheckedAfterEveryDraw"] = true; report["comparison"] = "RGB exact uint32; NaN/Inf lanes are not filtered or assigned a tolerance; production A must be0x3f800000.";
                Need(I(report, "mismatchRows") == 0, "Production/native RGB bits or fixed production alpha differ: " + report["firstMismatch"]?.ToString(Formatting.None));
                report["passed"] = true; Debug.Log("ZMD_VFX_COLOR_ADJUSTMENT_PRODUCTION_GPU_PASS draws=44 mismatchRGBLanes=0");
            }
            catch (Exception error) { report["error"] = error.ToString(); throw; }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync; GL.sRGBWrite = oldSRGB; RenderTexture.active = oldTarget;
                command?.Release();
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(output)); File.WriteAllText(output, report.ToString(Formatting.Indented) + "\n");
            }
        }

        static List<ValidatedCase> ValidateOracle(string directory, JObject report, List<JObject> identities)
        {
            string preparePath = Path.Combine(directory, "prepare-report.json"), auditPath = Path.Combine(directory, "result-audit.json");
            Need(EqualHash(HashFile(preparePath), FrozenPrepareSHA256), "Frozen NativeOracle manifest identity changed or is not yet frozen.");
            var prepareProof = FileProof(preparePath); var auditProof = FileProof(auditPath);
            identities.Add(prepareProof); identities.Add(auditProof); report["prepare"] = prepareProof; report["nativeAudit"] = auditProof;
            JObject data = Read(preparePath), audit = Read(auditPath);
            Need(S(data, "schema") == "endfield-vfx-color-adjustment-native-token-slices-v1" && B(data, "prepared") && !B(data, "gpuExecuted")
                && !B(data, "originalWholeShaderUnchanged") && B(data, "wrapperAndSignaturesModified") && !B(data, "cpuExpectedRGBGenerated")
                && B(data, "runnerSourceEqualsToolSource") && I(data, "caseCount") == CaseCount && I(data, "jobCount") == CaseCount,
                "Require the frozen44-case modified original-token inventory.");
            Need(S(audit, "schema") == "endfield-vfx-color-adjustment-native-token-result-audit-v1" && B(audit, "complete") && B(audit, "passed")
                && I(audit, "caseCount") == CaseCount && I(audit, "completedJobCount") == CaseCount && I(audit, "expectedJobCount") == CaseCount
                && A(audit, "missing").Count == 0 && B(audit, "sameAdapterAcrossOracleJobs") && A(audit, "hardwareAdapters").Count == 1,
                "All44 native original-token jobs must complete and pass first.");
            string adapter = A(audit, "hardwareAdapters")[0].Value<string>();
            Need(!string.IsNullOrWhiteSpace(adapter) && string.Equals(adapter.Trim(), SystemInfo.graphicsDeviceName.Trim(), StringComparison.Ordinal), "Native/Unity hardware adapter descriptions differ.");
            report["nativeAdapter"] = adapter; report["sameAdapter"] = true;
            // Includes every source/snapshot/preparer/helper/runner/CB/SHEX/job
            // proof, rather than trusting only the parent report's passed flag.
            CollectProofs(data, identities); CollectProofs(audit, identities);
            JObject shaders = O(data, "shaders"); Need(shaders.Count == 1, "Expected a single complete original-token stage.");
            JObject slice = O(shaders, "complete");
            Need(B(slice, "copiedInstructionBytesIdentical") && B(slice, "originalChainAdjacent") && A(slice, "copiedInstructions").Count == 23
                && I(slice["originalSelectedSHEX"], "bytes") == 756 && EqualHash(S(slice["originalSelectedSHEX"], "sha256"), "2974859cf78a1e469581143aabba7ff68663d26e895445e0a06f60675891442b") && B(slice, "offlineContainerValidationPassed")
                && !B(slice, "originalWholeShaderUnchanged") && B(slice, "wrapperAndSignaturesModified"), "Original instruction-byte/ABI proof differs.");
            JArray fixtures = A(data, "cases"), order = A(data, "executionOrder"), audited = A(audit, "rows");
            Need(fixtures.Count == CaseCount && order.Count == CaseCount && audited.Count == CaseCount
                && audited.Select(x => S(x, "id")).Distinct(StringComparer.Ordinal).Count() == CaseCount, "Native fixture/audit inventory differs.");
            byte[] original = File.ReadAllBytes(S(O(O(data, "inputProvenance"), "capturedWindow"), "path")); Need(original.Length == 512, "Original material window must remain512 bytes.");
            var byId = audited.ToDictionary(x => S(x, "id"), StringComparer.Ordinal);
            var result = new List<ValidatedCase>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (JObject fixture in fixtures)
            {
                string id = S(fixture, "id"); Need(seen.Add(id) && byId.ContainsKey(id), "Duplicate/missing native case.");
                JToken checkedCase = byId[id]; Need(B(checkedCase, "passed") && A(checkedCase, "errors").Count == 0, "Native case audit failed: " + id);
                JObject stages = O(fixture, "stages"), observations = O(checkedCase, "observations");
                Need(stages.Count == 1 && observations.Count == 1, "Unexpected native case stage inventory.");
                JObject entry = O(stages, "complete"), observed = O(observations, "complete");
                Need(S(entry, "shaderKey") == "complete" && SamePath(S(entry["job"], "path"), order[result.Count].Value<string>()), "Frozen native job order differs.");
                var item = ValidateInputs(fixture, original); item.nativeRawProof = (JObject)observed["raw"];
                JObject job = Read(S(entry["job"], "path")); string label = id + "-complete";
                Need(S(job, "Label") == label && I(job, "Width") == 1 && I(job, "Height") == 1 && I(job, "RenderTargets") == 1
                    && S(job, "TargetFormat") == "R32G32B32A32_Float" && SamePath(S(job, "PixelShader"), S(slice, "path"))
                    && EqualHash(S(job, "PixelSha256"), S(slice, "sha256")) && SamePath(S(job, "VertexShader"), S(data["vertexShader"], "path"))
                    && EqualHash(S(job, "VertexSha256"), S(data["vertexShader"], "sha256")), "Frozen native job shader/target differs: " + id);
                JArray uploads = A(fixture, "constantUploads");
                Need(A(job, "Constants").Count == 2 && uploads.All(x => A(job, "Constants").Count(y => I(x, "Slot") == I(y, "Slot")
                    && S(x, "Stage") == S(y, "Stage") && SamePath(S(x, "path"), S(y, "RawPath"))) == 1), "Frozen native CB binding differs.");
                Need(SamePath(S(entry, "result"), Path.Combine(S(job, "Output"), "replay-report.json"))
                    && SamePath(S(observed["replay"], "path"), S(entry, "result")) && I(item.nativeRawProof, "bytes") == 16
                    && SamePath(S(item.nativeRawProof, "path"), Path.Combine(S(job, "Output"), "rt0.raw")), "Native observation extent/path differs.");
                JObject replay = Read(S(entry, "result"));
                Need(S(replay, "schema") == "endfield-native-dxbc-replay-v1" && B(replay, "passed") && B(replay, "varyingSignatureValidated")
                    && I(replay, "drawCount") == 1 && S(replay, "label") == label && SamePath(S(replay, "input"), S(entry["job"], "path"))
                    && EqualHash(S(replay, "inputSha256"), S(entry["job"], "sha256")) && S(replay, "adapter") == adapter, "Executed native job identity differs.");
                Need(EqualHash(S(replay["pixelShader"], "sha256"), S(slice, "sha256")) && I(replay["pixelShader"], "length") == I(slice, "bytes")
                    && SamePath(S(replay["pixelShader"], "path"), S(slice, "path")) && EqualHash(S(replay["vertexShader"], "sha256"), S(data["vertexShader"], "sha256"))
                    && I(replay["vertexShader"], "length") == I(data["vertexShader"], "bytes"), "Executed native shader identity differs.");
                Need(A(replay, "constants").Count == 2 && uploads.All(x => A(replay, "constants").Count(y => I(x, "Slot") == I(y, "Slot")
                    && S(x, "Stage") == S(y, "Stage") && I(x, "bytes") == I(y, "bytes") && EqualHash(S(x, "sha256"), S(y, "sha256"))) == 1), "Executed native CB upload differs.");
                Need(replay["resources"] == null || !replay["resources"].HasValues, "Arithmetic native job unexpectedly binds a texture/resource.");
                Need(A(replay, "renderTargets").Count == 1, "Native target inventory differs.");
                JToken rt = A(replay, "renderTargets")[0]; item.native = File.ReadAllBytes(S(item.nativeRawProof, "path"));
                Need(I(rt, "index") == 0 && I(rt, "width") == 1 && I(rt, "height") == 1 && S(rt, "format") == "R32G32B32A32_Float"
                    && SamePath(S(rt, "path"), S(item.nativeRawProof, "path")) && EqualHash(S(rt, "sha256"), S(item.nativeRawProof, "sha256")), "Executed raw target identity differs.");
                Need(A(observed, "float32Bits").Count == 4 && A(observed, "classifications").Count == 4
                    && Enumerable.Range(0, 4).All(lane => U32(item.native, lane) == ParseBits(A(observed, "float32Bits")[lane].Value<string>())
                        && Classification(U32(item.native, lane)) == A(observed, "classifications")[lane].Value<string>())
                    && I(rt, "nonfiniteComponents") == Enumerable.Range(0, 4).Count(lane => Classification(U32(item.native, lane)) != "finite"), "Native raw bits/nonfinite classifications differ.");
                result.Add(item);
            }
            Need(result.Any(x => F32(x.material, 12) <= .5f) && result.Any(x => U32(x.material, 12) == 0x3f000000u)
                && result.Any(x => F32(x.material, 12) > .5f && U32(x.material, 35) == 0)
                && result.Any(x => F32(x.material, 12) > .5f && U32(x.material, 16) == 0 && U32(x.control, 3) == 0)
                && result.Any(x => F32(x.material, 12) > .5f && F32(x.material, 13) != 1)
                && result.Any(x => F32(x.material, 12) > .5f && F32(x.material, 14) != 1)
                && result.Any(x => F32(x.material, 12) > .5f && F32(x.material, 15) != 1),
                "Missing enable<=.5/equal, BlendAlpha0, width0-NoV0 or nontrivial brightness/saturation/contrast controls.");
            report["nativeEvidenceFullyValidated"] = true; report["caseCount"] = result.Count; report["validatedNativeJobs"] = result.Count;
            return result;
        }

        static ValidatedCase ValidateInputs(JObject fixture, byte[] original)
        {
            JArray uploads = A(fixture, "constantUploads"); Need(uploads.Count == 2, "Expected source CB6 plus controlled CB13.");
            JToken source = uploads.Single(x => I(x, "Slot") == 6 && S(x, "Stage") == "PS"), control = uploads.Single(x => I(x, "Slot") == 13 && S(x, "Stage") == "PS");
            var item = new ValidatedCase { fixture = fixture, material = File.ReadAllBytes(S(source, "path")), control = File.ReadAllBytes(S(control, "path")) };
            Need(item.material.Length == 512 && item.control.Length == 16, "CB6/CB13 byte extent differs.");
            JObject bits = O(fixture, "inputFloat32Bits");
            CheckVector("preExposureRGB", item.control, 0, 3); Need(U32(item.control, 3) == ParseBits(S(bits, "signedNoV")), "Signed NoV input bits differ.");
            CheckVector("enableBrightnessSaturationContrast", item.material, 12, 4); CheckVector("rimWidthIntensity", item.material, 16, 2);
            CheckVector("blendRGBA", item.material, 32, 4); CheckVector("rimRGBA", item.material, 36, 4);
            for (int i = 0; i < 512; i++) if (!(i >= 48 && i < 72 || i >= 128 && i < 160)) Need(item.material[i] == original[i], "Unaudited original material-window byte changed.");
            Need(Enumerable.Range(0, 4).All(i => float.IsFinite(F32(item.control, i))), "Nonfinite controlled input is not part of this frozen inventory.");
            return item;
            void CheckVector(string key, byte[] bytes, int firstLane, int count)
            {
                JArray input = A(fixture, key), encoded = A(bits, key); Need(input.Count == count && encoded.Count == count, "Input vector extent differs: " + key);
                for (int i = 0; i < count; i++) Need(U32(bytes, firstLane + i) == ParseBits(encoded[i].Value<string>())
                    && U32(bytes, firstLane + i) == unchecked((uint)BitConverter.SingleToInt32Bits(input[i].Value<float>()))
                    && float.IsFinite(F32(bytes, firstLane + i)), "Input vector float32 bytes differ: " + key);
            }
        }

        static void CollectProofs(JToken token, List<JObject> proofs)
        {
            if (token is JObject obj && obj["path"]?.Type == JTokenType.String && obj["bytes"]?.Type == JTokenType.Integer && obj["sha256"]?.Type == JTokenType.String)
            { CheckProof(obj); proofs.Add((JObject)obj.DeepClone()); }
            if (token is JContainer container) foreach (JToken child in container.Children()) CollectProofs(child, proofs);
        }
        static JObject Read(string path) => JObject.Parse(File.ReadAllText(path));
        static JObject O(JToken token, string name) { var value = token?[name] as JObject; Need(value != null, "Missing object: " + name); return value; }
        static JArray A(JToken token, string name) { var value = token?[name] as JArray; Need(value != null, "Missing array: " + name); return value; }
        static string S(JToken token, string name) { string value = token?[name]?.Value<string>(); Need(value != null, "Missing string: " + name); return value; }
        static int I(JToken token, string name) { int? value = token?[name]?.Value<int?>(); Need(value.HasValue, "Missing integer: " + name); return value.Value; }
        static bool B(JToken token, string name) { bool? value = token?[name]?.Value<bool?>(); Need(value.HasValue, "Missing boolean: " + name); return value.Value; }
        static void CheckProof(JToken proof) { byte[] raw = File.ReadAllBytes(S(proof, "path")); Need(raw.Length == I(proof, "bytes") && raw.Length > 0 && EqualHash(HashBytes(raw), S(proof, "sha256")), "Frozen evidence bytes/SHA differ: " + S(proof, "path")); }
        static JObject FileProof(string path) => new JObject { ["path"] = Path.GetFullPath(path), ["bytes"] = new FileInfo(path).Length, ["sha256"] = HashFile(path) };
        static float F32(byte[] bytes, int lane) => BitConverter.ToSingle(bytes, lane * 4);
        static uint U32(byte[] bytes, int lane) => BitConverter.ToUInt32(bytes, lane * 4);
        static Vector4 V4(byte[] bytes, int first) => new Vector4(F32(bytes, first), F32(bytes, first + 1), F32(bytes, first + 2), F32(bytes, first + 3));
        static uint ParseBits(string value) { Need(value != null && value.Length == 8, "Expected eight hexadecimal float32 bits."); return uint.Parse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture); }
        static string[] Bits(byte[] bytes) => Enumerable.Range(0, 4).Select(i => U32(bytes, i).ToString("x8", CultureInfo.InvariantCulture)).ToArray();
        static string Classification(uint bits) => (bits & 0x7f800000u) != 0x7f800000u ? "finite" : (bits & 0x007fffffu) != 0 ? "nan" : (bits & 0x80000000u) == 0 ? "+inf" : "-inf";
        static string[] Classes(byte[] bytes) => Enumerable.Range(0, 4).Select(i => Classification(U32(bytes, i))).ToArray();
        static JArray Values(byte[] bytes) => new JArray(Enumerable.Range(0, 4).Select(i => Classification(U32(bytes, i)) == "finite" ? new JValue(F32(bytes, i)) : JValue.CreateNull()));
        static bool EqualHash(string first, string second) => first?.Length == 64 && second?.Length == 64 && string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
        static bool SamePath(string first, string second) => !string.IsNullOrWhiteSpace(first) && !string.IsNullOrWhiteSpace(second) && string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);
        static string HashFile(string path) => HashBytes(File.ReadAllBytes(path));
        static string HashBytes(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void CheckShader(Shader shader) { foreach (var message in ShaderUtil.GetShaderMessages(shader)) Need(message.severity.ToString() != "Error", message.message); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
