using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Observes real saved material Color transport into the production CBUFFER.</summary>
    public static class EndfieldMaterialColorGpuReadback
    {
        [Serializable] sealed class CaptureDocument { public string schema; public CaptureRow[] rows; }
        [Serializable] sealed class CaptureRow { public string capture, materialCandidate; public int @event; public NamedField[] namedFields; }
        [Serializable] sealed class NamedField { public string name, components, windowSha256; public int slot, register; public float[] float32; public uint[] uint32; }
        [Serializable] sealed class FileProof { public string path, sha256; public long bytes; }
        [Serializable] sealed class CapturedValue { public string capture, windowSha256, sourceName; public int @event, slot, register; public Color value; public uint[] bits; }
        [Serializable] sealed class Observation
        {
            public string phase, material, property, propertyFlags, expectedTransport;
            public Color serialized, getColor, getVector, copiedGetColor, gpu, linearOfStored, expectedGpu;
            public float gpuVsStoredError, gpuVsLinearOfStoredError, gpuVsCapturedError, gpuVsExpectedTransportError;
            public bool allPixelsFinite, matchesLinearOfStored, hasCapturedValue, matchesCaptured, matchesExpectedTransport;
            public List<CapturedValue> captured = new List<CapturedValue>();
        }
        [Serializable] sealed class MaterialProof { public string phase, name, path, sha256Before, sha256After; public bool unchanged; }
        [Serializable] sealed class PhaseSummary
        {
            public string phase;
            public int draws, observations, linkedObservations, matchedCapturedObservations;
            public bool transportValidationPassed, capturedInputsMatch;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-saved-material-color-gpu-readback-v3", startedUtc, completedUtc, unity, api, device, deviceVersion, colorSpace, error;
            public string boundary = "Instrumented shader preserves the complete production Properties block and directly includes unchanged production EndfieldInput.hlsl. Four real saved materials and four fresh fixtures created through the real EndfieldOriginalMaterials.Apply importer are copied with CopyPropertiesFromMaterial. One synchronous pass compilation before eight single-triangle DrawProcedural calls; no warmup. Each draw returns six raw uniform fields in six pixel columns into a linear ARGBFloat RT. Transport validation and captured-input agreement are separate; neither is complete material/image parity.";
            public bool transportValidationPassed, capturedInputsMatch, freshImportedInputsMatch, propertiesIdentical, compiledBeforeFirstDraw, detectedEyeMismatch, detectedHairSecondaryMismatch, detectedClothEmissionMismatch;
            public int synchronousCompilations, drawCalls, linkedObservations, matchedCapturedObservations, width = 6, height = 2;
            public float tolerance = 2e-5f;
            public FileProof productionShader, productionInput, generatedShader, capturedSemantics, importer;
            public string productionPropertiesSha256, freshMaterialsRoot, targetFormat;
            public bool targetSrgb;
            public List<MaterialProof> materials = new List<MaterialProof>();
            public List<Observation> observations = new List<Observation>();
            public List<PhaseSummary> phases = new List<PhaseSummary>();
            public List<FileProof> gpuReadbacks = new List<FileProof>();
        }

        static readonly string[] Fields = { "_EyeHighlightColor", "_EyeScatteringColor", "_EyeMatcapColor", "_SDFRimColor", "_AnisotropyColor2", "_EmissionColor" };
        static readonly string[] Aliases = { "_EyeHighLightColor", "_EyeScatteringColor", "_MatcapColor", "_SDFRimColor", "_AnisotropyColor2", "_EmissionColor" };
        static readonly string[] Materials = { "M_actor_endminf_iris_01", "M_actor_endminf_body_01", "M_actor_endminf_hair_01", "M_actor_endminf_cloth_04" };

        public static void Run()
        {
            var report = new Report { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName,
                deviceVersion = SystemInfo.graphicsDeviceVersion, colorSpace = QualitySettings.activeColorSpace.ToString() };
            string output = null, temp = null;
            bool oldAsync = ShaderUtil.allowAsyncCompilation, outputCreated = false;
            var disposables = new List<Object>();
            try
            {
                Require(Application.isBatchMode, "Use isolated batchmode Unity.");
                Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Requires real D3D11 device.");
                Require(QualitySettings.activeColorSpace == ColorSpace.Linear, "Requires Linear project.");
                string semantics = Argument("-endfieldColorSemantics");
                output = Path.GetFullPath(Argument("-endfieldColorReadbackOutput"));
                Require(!Directory.Exists(output), "Output must be a new directory.");
                Directory.CreateDirectory(output); outputCreated = true;
                report.capturedSemantics = Proof(semantics);
                var captures = JsonUtility.FromJson<CaptureDocument>(File.ReadAllText(semantics));
                Require(captures.schema == "endfield-live-character-cb-semantics-v1", "Unexpected captured semantic schema.");
                var production = Shader.Find("HoShader/Endfield/URP/Character");
                Require(production != null, "Production shader missing.");
                string asset = AssetDatabase.GetAssetPath(production), source = Resolve(asset);
                report.productionShader = Proof(source);
                string input = Path.Combine(Path.GetDirectoryName(source), "EndfieldInput.hlsl");
                report.productionInput = Proof(input);
                report.importer = Proof("Assets/Editor/EndfieldOriginalMaterials.cs");
                string properties = Properties(File.ReadAllText(source));
                report.productionPropertiesSha256 = Hash(Encoding.UTF8.GetBytes(properties));
                string include = Path.GetDirectoryName(asset).Replace('\\', '/') + "/EndfieldInput.hlsl";
                string generated = ProbeShader(properties, include);
                string preserved = Path.Combine(output, "UniformReadback.shader.txt");
                File.WriteAllText(preserved, generated, new UTF8Encoding(false));
                report.generatedShader = Proof(preserved);
                temp = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldMaterialColorReadback");
                Directory.CreateDirectory(temp);
                string probeAsset = temp + "/UniformReadback.shader";
                File.WriteAllText(probeAsset, generated, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(probeAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(probeAsset);
                Require(shader != null, "Instrumented shader missing.");
                report.propertiesIdentical = shader.GetPropertyCount() == production.GetPropertyCount();
                for (int i = 0; i < production.GetPropertyCount() && report.propertiesIdentical; i++)
                    report.propertiesIdentical &= shader.GetPropertyName(i) == production.GetPropertyName(i)
                        && shader.GetPropertyType(i) == production.GetPropertyType(i) && shader.GetPropertyFlags(i) == production.GetPropertyFlags(i);
                Require(report.propertiesIdentical, "Probe Properties differ from production.");
                ShaderUtil.allowAsyncCompilation = false;
                var target = new RenderTexture(report.width, report.height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                target.Create(); disposables.Add(target);
                Require(target.IsCreated() && !target.sRGB, "Linear float target creation failed.");
                report.targetFormat = target.graphicsFormat.ToString(); report.targetSrgb = target.sRGB;
                var readback = new Texture2D(report.width, report.height, TextureFormat.RGBAFloat, false, true); disposables.Add(readback);
                report.freshMaterialsRoot = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldMaterialColorFresh");
                Directory.CreateDirectory(report.freshMaterialsRoot);
                EndfieldOriginalMaterials.BeginImport(output);
                foreach (string phase in new[] { "saved-before", "fresh-import-after" })
                for (int m = 0; m < Materials.Length; m++)
                {
                    string path = "Assets/EndfieldPreview/Materials/" + Materials[m] + "_ZMD.mat";
                    if (phase == "fresh-import-after")
                    {
                        var fresh = new Material(production) { name = Materials[m] + "_FreshColorFixture" };
                        Require(EndfieldOriginalMaterials.Apply(fresh, Materials[m], output), "Fresh original import failed.");
                        path = report.freshMaterialsRoot + "/" + fresh.name + ".mat";
                        AssetDatabase.CreateAsset(fresh, path); AssetDatabase.SaveAssets();
                    }
                    var saved = AssetDatabase.LoadAssetAtPath<Material>(path);
                    Require(saved != null && saved.shader == production, "Real production material missing: " + path);
                    var materialProof = new MaterialProof { phase = phase, name = Materials[m], path = Path.GetFullPath(path), sha256Before = Hash(File.ReadAllBytes(path)) };
                    report.materials.Add(materialProof);
                    var material = new Material(shader); disposables.Add(material);
                    material.CopyPropertiesFromMaterial(saved);
                    if (report.synchronousCompilations == 0)
                    {
                        ShaderUtil.CompilePass(material, 0, true); report.synchronousCompilations++;
                        Require(!ShaderUtil.GetShaderMessages(shader).Any(x => x.severity == ShaderCompilerMessageSeverity.Error), "Instrumented shader compile errors.");
                        report.compiledBeforeFirstDraw = ShaderUtil.IsPassCompiled(material, 0);
                        Require(report.compiledBeforeFirstDraw, "Synchronous probe pass compilation incomplete.");
                    }
                    var rows = new List<Observation>();
                    for (int f = 0; f < Fields.Length; f++)
                    {
                        int propertyIndex = shader.FindPropertyIndex(Fields[f]);
                        Require(propertyIndex >= 0, "Missing property " + Fields[f]);
                        var row = new Observation { phase = phase, material = Materials[m], property = Fields[f], propertyFlags = shader.GetPropertyFlags(propertyIndex).ToString(),
                            serialized = SerializedColor(saved, Fields[f]), getColor = saved.GetColor(Fields[f]), getVector = (Color)saved.GetVector(Fields[f]),
                            copiedGetColor = material.GetColor(Fields[f]) };
                        row.linearOfStored = row.serialized.linear;
                        bool hdr = (shader.GetPropertyFlags(propertyIndex) & ShaderPropertyFlags.HDR) != 0;
                        row.expectedTransport = hdr ? "HDR Color: raw saved value" : "ordinary Color: saved RGB converted to linear; alpha unchanged";
                        row.expectedGpu = hdr ? row.serialized : row.linearOfStored;
                        foreach (var capture in captures.rows.Where(x => x.materialCandidate == Materials[m]))
                        foreach (var value in capture.namedFields.Where(x => x.slot == 6 && x.name == Aliases[f]))
                        {
                            Require(value.float32?.Length == 4, "Expected four-channel captured Color.");
                            row.captured.Add(new CapturedValue { capture = capture.capture, @event = capture.@event, sourceName = value.name,
                                slot = value.slot, register = value.register, windowSha256 = value.windowSha256, bits = value.uint32,
                                value = new Color(value.float32[0], value.float32[1], value.float32[2], value.float32[3]) });
                        }
                        rows.Add(row);
                    }
                    using (var command = new CommandBuffer())
                    {
                        command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, report.width, report.height));
                        command.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN));
                        command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                        Graphics.ExecuteCommandBuffer(command); report.drawCalls++;
                    }
                    var previous = RenderTexture.active;
                    try { RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, report.width, report.height), 0, 0); readback.Apply(false, false); }
                    finally { RenderTexture.active = previous; }
                    string rawReadback = Path.Combine(output, phase + "-" + Materials[m] + "-gpu-rgba32f.bin");
                    File.WriteAllBytes(rawReadback, readback.GetRawTextureData<byte>().ToArray()); report.gpuReadbacks.Add(Proof(rawReadback));
                    for (int f = 0; f < rows.Count; f++)
                    {
                        var row = rows[f]; row.gpu = readback.GetPixel(f, 0);
                        row.allPixelsFinite = true;
                        for (int y = 0; y < report.height; y++) for (int c = 0; c < 4; c++)
                            row.allPixelsFinite &= Finite(readback.GetPixel(f, y)[c]);
                        row.gpuVsStoredError = Error(row.gpu, row.serialized);
                        row.gpuVsLinearOfStoredError = Error(row.gpu, row.linearOfStored);
                        row.matchesLinearOfStored = row.allPixelsFinite && row.gpuVsLinearOfStoredError <= report.tolerance;
                        row.gpuVsExpectedTransportError = Error(row.gpu, row.expectedGpu);
                        row.matchesExpectedTransport = row.allPixelsFinite && row.gpuVsExpectedTransportError <= report.tolerance;
                        row.hasCapturedValue = row.captured.Count > 0;
                        row.gpuVsCapturedError = row.hasCapturedValue ? row.captured.Max(x => Error(row.gpu, x.value)) : -1;
                        row.matchesCaptured = row.hasCapturedValue && row.allPixelsFinite && row.gpuVsCapturedError <= report.tolerance;
                        report.observations.Add(row);
                    }
                    materialProof.sha256After = Hash(File.ReadAllBytes(path)); materialProof.unchanged = materialProof.sha256After == materialProof.sha256Before;
                }
                var eyes = report.observations.Where(x => x.material == Materials[0] && Fields.Take(3).Contains(x.property)).ToArray();
                report.detectedEyeMismatch = eyes.Any(x => x.hasCapturedValue && !x.matchesCaptured);
                var hair = report.observations.Single(x => x.phase == "saved-before" && x.material == Materials[2] && x.property == "_AnisotropyColor2");
                var emission = report.observations.Single(x => x.phase == "saved-before" && x.material == Materials[3] && x.property == "_EmissionColor");
                report.detectedHairSecondaryMismatch = hair.hasCapturedValue && !hair.matchesCaptured;
                report.detectedClothEmissionMismatch = emission.hasCapturedValue && !emission.matchesCaptured;
                bool controls = report.observations.Where(x => x.material == Materials[1] && x.property == "_SDFRimColor").All(x => x.matchesCaptured);
                foreach (string phase in new[] { "saved-before", "fresh-import-after" })
                {
                    var rows = report.observations.Where(x => x.phase == phase).ToArray();
                    var linked = rows.Where(x => x.hasCapturedValue).ToArray();
                    report.phases.Add(new PhaseSummary { phase = phase, draws = Materials.Length, observations = rows.Length,
                        linkedObservations = linked.Length, matchedCapturedObservations = linked.Count(x => x.matchesCaptured),
                        transportValidationPassed = rows.Length == 24 && rows.All(x => x.matchesExpectedTransport),
                        capturedInputsMatch = linked.Length > 0 && linked.All(x => x.matchesCaptured) });
                }
                report.linkedObservations = report.observations.Count(x => x.hasCapturedValue);
                report.matchedCapturedObservations = report.observations.Count(x => x.hasCapturedValue && x.matchesCaptured);
                report.capturedInputsMatch = report.linkedObservations > 0 && report.linkedObservations == report.matchedCapturedObservations;
                report.freshImportedInputsMatch = report.phases.Single(x => x.phase == "fresh-import-after").capturedInputsMatch;
                report.transportValidationPassed = report.drawCalls == 8 && report.synchronousCompilations == 1 && report.observations.Count == 48
                    && report.observations.All(x => x.matchesExpectedTransport) && report.materials.All(x => x.unchanged) && controls
                    && eyes.Length == 6 && eyes.All(x => x.hasCapturedValue);
                Require(report.transportValidationPassed, "Transport observation or ordinary Color positive control failed; inspect report.");
                Require(report.freshImportedInputsMatch, "Fresh imported fields still differ from captured inputs.");
            }
            catch (Exception error) { report.error = error.ToString(); report.transportValidationPassed = false; Debug.LogException(error); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                foreach (var item in disposables) if (item) Object.DestroyImmediate(item);
                if (temp != null) AssetDatabase.DeleteAsset(temp);
                report.completedUtc = DateTime.UtcNow.ToString("O");
                if (outputCreated) File.WriteAllText(Path.Combine(output, "material-color-gpu-readback.json"), JsonUtility.ToJson(report, true));
                Debug.Log("ENDFIELD_MATERIAL_COLOR_READBACK transport=" + report.transportValidationPassed + "; freshImportedInputs=" + report.freshImportedInputsMatch + "; allPhasesCapturedInputs=" + report.capturedInputsMatch + "; " + output);
                if (Application.isBatchMode) EditorApplication.Exit(report.transportValidationPassed && report.freshImportedInputsMatch ? 0 : 1);
            }
        }

        static string Argument(string key) { var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, key); Require(at >= 0 && at + 1 < args.Length, "Missing " + key); return args[at + 1]; }
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static float Error(Color a, Color b) { float result = 0; for (int i = 0; i < 4; i++) result = Mathf.Max(result, Mathf.Abs(a[i] - b[i])); return result; }
        static string Hash(byte[] data) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", ""); }
        static FileProof Proof(string path) { var data = File.ReadAllBytes(path); return new FileProof { path = Path.GetFullPath(path), bytes = data.LongLength, sha256 = Hash(data) }; }
        static string Resolve(string asset) { var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(asset); return package == null ? Path.GetFullPath(asset) : Path.Combine(package.resolvedPath, asset.Substring(package.assetPath.Length).TrimStart('/', '\\')); }
        static Color SerializedColor(Material material, string field)
        {
            var serialized = new SerializedObject(material); var colors = serialized.FindProperty("m_SavedProperties.m_Colors");
            for (int i = 0; i < colors.arraySize; i++) { var entry = colors.GetArrayElementAtIndex(i); if (entry.FindPropertyRelative("first").stringValue == field) return entry.FindPropertyRelative("second").colorValue; }
            throw new InvalidOperationException("No serialized color field: " + field);
        }
        static string Properties(string shader)
        {
            int start = shader.IndexOf("Properties", StringComparison.Ordinal), open = shader.IndexOf('{', start), depth = 0;
            Require(start >= 0 && open > start, "No production Properties block.");
            for (int i = open; i < shader.Length; i++) { if (shader[i] == '{') depth++; else if (shader[i] == '}' && --depth == 0) return shader.Substring(start, i - start + 1); }
            throw new InvalidOperationException("Unbalanced Properties block.");
        }
        static string ProbeShader(string properties, string input)
        {
            return "Shader \"Hidden/HoShader/Endfield/MaterialColorGpuReadback\"\n{\n" + properties + @"
SubShader { Tags { ""RenderPipeline""=""UniversalPipeline"" }
Pass { Name ""RawUniforms"" Cull Off ZWrite Off ZTest Always Blend Off
HLSLPROGRAM
#pragma target 3.5
#pragma vertex ProbeVertex
#pragma fragment ProbeFragment
" + "#include \"" + input + "\"\n" + @"
float4 ProbeVertex(uint id : SV_VertexID) : SV_POSITION
{
    float2 corner = float2((id << 1) & 2, id & 2);
    return float4(corner * 2.0 - 1.0, 0.0, 1.0);
}
float4 ProbeFragment(float4 positionCS : SV_POSITION) : SV_Target
{
    uint column = (uint)positionCS.x;
    if (column == 0) return _EyeHighlightColor;
    if (column == 1) return _EyeScatteringColor;
    if (column == 2) return _EyeMatcapColor;
    if (column == 3) return _SDFRimColor;
    if (column == 4) return _AnisotropyColor2;
    return _EmissionColor;
}
ENDHLSL
} }
}
";
        }
    }
}
