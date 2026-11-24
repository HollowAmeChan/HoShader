#pragma warning disable CS0649 // Source-fixture DTO fields are populated by Newtonsoft.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Production arithmetic versus three original DepthOnlyOutline
    /// variants. Does not open/save scenes, exit Unity, or install a producer.</summary>
    public static class EndfieldDepthOnlyOutlineGeometryChecks
    {
        const string FixtureSHA = "8cf37389b1c48626a83b3b18e47736f32332c12e260e377dfb4f9127e2bfa873";
        const float Tolerance = 3e-6f;
        const int Cutpoints = 4;
        static readonly string[] VS = { "f3b955247775c7bf", "1041f0408b0e4fc3", "303f45d5266d0369" };
        static readonly string[] PS = { "31e969822a004ce4", "6ad403320174e5dc", "6ad403320174e5dc" };
        static readonly int[] Native = { 656, 1761, 1754 };
        static readonly int[] Reflection = { 620, 1728, 1721 };
        static readonly string[] Phases = { "source SV_Position.xyzw", "source current-expanded XYW",
            "source previous-expanded XYW", "source shared BaseST UV" };

        [Serializable] sealed class Program { public string runtimeHash; }
        [Serializable] sealed class Pair { public int nativeEntry, parameterEntry; public string passName; public string[] keywords; }
        [Serializable] sealed class Inputs
        {
            public float pyy, pzz, pzw, width, offsetZ, averageNormal, far, orthographic;
            public float[] normalWS, tangentWS, smoothTS, maskRGBA, screen, jitter, clipXYWZ, previousXYW, baseST, rawUV;
            public float[][] vpColumns;
        }
        [Serializable] sealed class Expected
        { public float[] positionCS, currentExpandedXYW, previousExpandedXYW, sharedUV; }
        [Serializable] sealed class Fixture { public string name; public Inputs input; public Expected expectedOriginalVS; }
        [Serializable] sealed class Geometry { public int fixtureCount; public Fixture[] fixtures; }
        [Serializable] sealed class Draw
        { public int sourceEvent; public Program sourceVS, sourcePS; public Pair sourcePair; public Geometry geometry; }
        [Serializable] sealed class Document
        { public string schema; public bool passed; public int geometryFixtureCount; public Draw[] draws; }
        [Serializable] sealed class Row
        {
            public int sourceEvent, phaseIndex;
            public string fixture, phase;
            public Vector4 actual, expected;
            public float maximumError;
            public bool passed;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-depth-only-outline-geometry-production-gpu-v1";
            public string scope = "Runtime EndfieldOutlineNativeRasterNormal and EndfieldOutlineNativeGeometry execute in a real D3D11 vertex shader for102 independent original HEX post-skin fixtures from selected source DepthOnlyOutline50/51/52, native656/ref620,1761/ref1728,1754/ref1721. Four separately allocated native RGBAFloat targets hold original SV_Position, currentXYW, previousXYW and a diagnostic shared-UV MAD. Original expected geometry comes from each distinct source VS suffix and its correct material ABI. The no-mask variant supplies literal mask factors1. Mask texels/post-skin carrier/N/T/current-previous clip inputs are injected: this does not test the actual depth-hull pass, real LinearRepeat LOD0 sampling, original skinning or TEXCOORD decoding, current camera, true expanded raster/depth/stencil, source50..58 deployment or image/frame parity.";
            public string unity, api, targetFormat, fixtureSchema, fixtureSHA256, productionKernelSHA256, diagnosticShaderSHA256, error;
            public bool passed, productionKernelTested, sourceExpandedDepthProducerInstalled;
            public int sourceVariants, fixtures, gpuDraws, scalarChecks, expectedDraws = 102 * Cutpoints;
            public float absoluteTolerance = Tolerance, maximumError;
            public List<Row> rows = new List<Row>();
        }

        public static void RunProduction()
        {
            var report = new Report { unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(), productionKernelTested = true };
            string input = Environment.GetEnvironmentVariable("ENDFIELD_DEPTH_ONLY_OUTLINE_FIXTURES");
            if (string.IsNullOrWhiteSpace(input)) input = "TestResults/ArdeliaFurSource/depth-only-outline-source-contract.json";
            const string output = "TestResults/ArdeliaFurSource/depth-only-outline-geometry-production-gpu.json";
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSRGB = GL.sRGBWrite;
            Material material = null; CommandBuffer command = null;
            var targets = new RenderTexture[Cutpoints];
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsAsyncGPUReadback,
                    "Use the sole original Viewer with D3D11 and native async GPU readback.");
                Need(SHA(input) == FixtureSHA, "Frozen original three-variant fixtures changed; regenerate/review rather than accept different source inputs.");
                var data = JsonConvert.DeserializeObject<Document>(File.ReadAllText(input));
                Need(data != null && data.passed && data.schema == "endfield-ardelia-depth-only-outline-source-v1"
                    && data.geometryFixtureCount == 102 && data.draws?.Length == 3, "Incomplete selected source fixture registry.");
                report.fixtureSchema = data.schema; report.fixtureSHA256 = SHA(input); report.sourceVariants = 3;
                ShaderUtil.allowAsyncCompilation = false; GL.sRGBWrite = false;
                var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/DepthOnlyOutlineGeometryProduction");
                Need(shader != null && shader.isSupported, "Stage the independent production depth geometry diagnostic shader.");
                report.diagnosticShaderSHA256 = SHA(AssetDatabase.GetAssetPath(shader));
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineGeometry.hlsl");
                Need(package != null, "Actual Runtime shader package is unavailable.");
                report.productionKernelSHA256 = SHA(Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldOutlineGeometry.hlsl"));
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                ShaderUtil.CompilePass(material, 0, true); CheckShader(shader);
                for (int i = 0; i < Cutpoints; i++)
                {
                    targets[i] = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                    { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1, name = "DepthOnlyOutline source cutpoint " + i };
                    Need(targets[i].Create() && targets[i].graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat,
                        "Independent raw RGBAFloat target allocation failed.");
                }
                report.targetFormat = targets[0].graphicsFormat.ToString();
                command = new CommandBuffer { name = "Three original DepthOnlyOutline post-skin source variants" };
                for (int drawIndex = 0; drawIndex < 3; drawIndex++)
                {
                    var draw = data.draws[drawIndex];
                    Need(draw.sourceEvent == 50 + drawIndex && draw.sourceVS?.runtimeHash == VS[drawIndex]
                        && draw.sourcePS?.runtimeHash == PS[drawIndex] && draw.sourcePair?.nativeEntry == Native[drawIndex]
                        && draw.sourcePair.parameterEntry == Reflection[drawIndex] && draw.sourcePair.passName == "DepthOnlyOutline"
                        && draw.geometry?.fixtureCount == 34 && draw.geometry.fixtures?.Length == 34,
                        "Source50/51/52 actual program/variant identity or fixture count changed.");
                    bool masked = drawIndex != 2;
                    Need(draw.sourcePair.keywords != null && draw.sourcePair.keywords.Contains("_OUTLINE_MASK") == masked,
                        "Source no-mask qualification changed.");
                    material.SetVector("_ProbeVariant", new Vector4(masked ? 1 : 0, 0, 0, 0));
                    foreach (var fixture in draw.geometry.fixtures)
                    {
                        var f = fixture.input; var e = fixture.expectedOriginalVS;
                        Need(f != null && e != null && f.vpColumns?.Length == 3
                            && f.vpColumns.All(v => v?.Length == 4) && f.clipXYWZ?.Length == 4 && f.previousXYW?.Length == 3
                            && f.normalWS?.Length == 3 && f.tangentWS?.Length == 4 && f.smoothTS?.Length == 2
                            && f.screen?.Length == 2 && f.jitter?.Length == 2 && f.maskRGBA?.Length == 4,
                            "Missing exact float transport for " + fixture.name);
                        if (!masked) Need(f.maskRGBA[0] == 1 && f.maskRGBA[1] == 1, "No-mask expected data must contain source literal factors1.");
                        Set("_ProbeClip", new[] { f.clipXYWZ[0], f.clipXYWZ[1], f.clipXYWZ[3], f.clipXYWZ[2] });
                        Set("_ProbePrevious", f.previousXYW); Set("_ProbeNormal", f.normalWS); Set("_ProbeTangent", f.tangentWS);
                        Set("_ProbeSmooth", f.smoothTS); Set("_ProbeMask", f.maskRGBA);
                        Set("_ProbeScreen", new[] { f.screen[0], f.screen[1], 1f / f.screen[0], 1f / f.screen[1] });
                        Set("_ProbeProjection", new[] { f.pyy, f.pzz, f.pzw, f.far });
                        Set("_ProbeControls", new[] { f.averageNormal, f.orthographic, f.width, f.offsetZ }); Set("_ProbeJitter", f.jitter);
                        Set("_ProbeRawUV", f.rawUV ?? new[] { .123f, .527f }); Set("_ProbeBaseST", f.baseST ?? new[] { 1f, 1f, 0f, 0f });
                        for (int c = 0; c < 3; c++) Set("_ProbeVPColumn" + c, f.vpColumns[c]);
                        var expected = new[] { V(e.positionCS), V(e.currentExpandedXYW, 1), V(e.previousExpandedXYW, 1), V(e.sharedUV, 1) };
                        for (int phase = 0; phase < Cutpoints; phase++)
                        {
                            material.SetVector("_ProbePhase", new Vector4(phase, 0, 0, 0));
                            command.Clear(); command.SetRenderTarget(targets[phase]); command.ClearRenderTarget(false, true, new Color(-100, -100, -100, -100));
                            command.SetViewport(new Rect(0, 0, 1, 1));
                            command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                            Graphics.ExecuteCommandBuffer(command); report.gpuDraws++; CheckShader(shader);
                            var request = AsyncGPUReadback.Request(targets[phase], 0); request.WaitForCompletion();
                            Need(request.done && !request.hasError && request.GetData<byte>().Length == 16, "Native RGBAFloat source cutpoint readback failed.");
                            var rgba = request.GetData<float>(); Need(rgba.Length == 4, "Native float4 stride changed.");
                            Check(draw.sourceEvent, fixture.name, phase, new Vector4(rgba[0], rgba[1], rgba[2], rgba[3]), expected[phase]);
                        }
                        report.fixtures++;
                    }
                }
                Need(report.fixtures == 102 && report.gpuDraws == 408 && report.scalarChecks == 1632,
                    "Not all102 source fixtures/four physical cutpoints executed.");
                report.passed = true;
                Debug.Log("ZMD_DEPTH_ONLY_OUTLINE_GEOMETRY_PRODUCTION_PASS fixtures=" + report.fixtures + " draws=" + report.gpuDraws + " max=" + report.maximumError.ToString("R"));

                void Set(string name, float[] value) => material.SetVector(name, V(value));
                void Check(int sourceEvent, string name, int phase, Vector4 actual, Vector4 expectedValue)
                {
                    var row = new Row { sourceEvent = sourceEvent, fixture = name, phaseIndex = phase, phase = Phases[phase], actual = actual, expected = expectedValue };
                    report.rows.Add(row);
                    for (int lane = 0; lane < 4; lane++)
                    {
                        Need(float.IsFinite(actual[lane]) && float.IsFinite(expectedValue[lane]), "Nonfinite source geometry cutpoint.");
                        float error = Mathf.Abs(actual[lane] - expectedValue[lane]);
                        row.maximumError = Mathf.Max(row.maximumError, error); report.maximumError = Mathf.Max(report.maximumError, error); report.scalarChecks++;
                        Need(error <= Tolerance, "source" + sourceEvent + "/" + name + "/" + Phases[phase] + " lane" + lane
                            + " actual=" + actual[lane].ToString("R") + " expected=" + expectedValue[lane].ToString("R") + " error=" + error.ToString("R"));
                    }
                    row.passed = true;
                }
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                command?.Dispose(); ShaderUtil.allowAsyncCompilation = oldAsync; GL.sRGBWrite = oldSRGB;
                foreach (var target in targets) if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output, JsonConvert.SerializeObject(report, Formatting.Indented,
                    new JsonSerializerSettings { ContractResolver = new FieldsOnlyResolver() }) + "\n");
            }
        }

        static Vector4 V(float[] value, float? w = null)
        {
            Need(value != null && value.Length >= 2 && value.Length <= 4 && value.All(float.IsFinite), "Explicit finite float2/3/4 required.");
            return new Vector4(value[0], value[1], value.Length > 2 ? value[2] : 0, w ?? (value.Length > 3 ? value[3] : 0));
        }
        static string SHA(string path)
        { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
        static void CheckShader(Shader shader)
        { foreach (var message in ShaderUtil.GetShaderMessages(shader)) Need(message.severity.ToString() != "Error", message.message); }
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
        sealed class FieldsOnlyResolver : DefaultContractResolver
        {
            protected override List<MemberInfo> GetSerializableMembers(Type type)
                => type.GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>().ToList();
        }
    }
}
