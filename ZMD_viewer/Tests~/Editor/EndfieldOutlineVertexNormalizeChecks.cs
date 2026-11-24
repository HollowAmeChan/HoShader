#pragma warning disable CS0649 // Original fixture DTO public fields.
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
    /// <summary>Bounded original pre-smooth VS normalization arithmetic.
    /// No scenes are loaded/saved, no producer installed, and no Editor exit.</summary>
    public static class EndfieldOutlineVertexNormalizeChecks
    {
        const string FixtureSHA = "9cf273fc853378678b7c1a05cf78c972c26e06cc91500033660bb8891ec8fca1";
        const float RelativeTolerance = 3e-6f;
        const int ULPAllowance = 8;
        [Serializable] sealed class Fixture
        {
            public string name, sourceVariant, sourceVS;
            public float[] input, expectedNormal, expectedTangent;
        }
        [Serializable] sealed class Document
        {
            public string schema;
            public bool passed, projectedXYUsesFloor, inputDenormalComponentsExcluded;
            public int inputVectorsPerSource, fixtureCount;
            public Fixture[] fixtures;
        }
        [Serializable] sealed class Row
        {
            public string name, sourceVS;
            public Vector4 input, actual, expected, allowedError;
            public float maximumError;
            public bool passed;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-outline-vertex-normalize-production-gpu-v1";
            public string scope = "Runtime EndfieldOutlineNativeVertexNormalize executes in the D3D11 vertex stage for54 independently interpreted original HEX source fixtures (18 unique post-transform vectors at each of HairMasked/ClothMasked/ClothUnmasked). Original N and T four-instruction outputs are independently equal. Native RGBAFloat readback checks zero/tiny/floor-sqrt adjacent bits/ordinary/large inputs with relative-or-ULP tolerance, exact zero expectation and finite output. The source projected-XY dp2/rsq/mul has no floor and is not changed/tested by this helper. No original transform/skinning/TEXCOORD/current-camera caller/raster/frame parity, no denormal-component FTZ claim, no scene load/save or producer installation.";
            public string toleranceScope = "Each nonzero XYZ lane uses max(3e-6*abs(expected),8*ULP(expected)); expected zero requires exact numerical0. Alpha diagnostic1 is exact. A generic absolute epsilon would hide incorrectly zeroed tiny outputs. Input components are finite normal floats or0; only squared-dot intermediates may underflow and are bounded by the original FLT_MIN max.";
            public string unity, api, fixtureSchema, fixtureSHA256, productionKernelSHA256, diagnosticShaderSHA256, error;
            public bool passed, productionKernelTested, actualCallerTested, projectedXYFloorAdded;
            public int uniqueInputs = 18, sourceVariants = 3, fixtures, gpuDraws, scalarChecks, expectedDraws = 54;
            public float relativeTolerance = RelativeTolerance, maximumError;
            public int ulpAllowance = ULPAllowance;
            public List<Row> rows = new List<Row>();
        }
        public static void RunProduction()
        {
            var report = new Report { unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(), productionKernelTested = true };
            string input = Environment.GetEnvironmentVariable("ENDFIELD_OUTLINE_VERTEX_NORMALIZE_FIXTURES");
            if (string.IsNullOrWhiteSpace(input)) input = "TestResults/ArdeliaFurSource/outline-vertex-normalize-original-fixtures.json";
            const string output = "TestResults/ArdeliaFurSource/outline-vertex-normalize-production-gpu.json";
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSRGB = GL.sRGBWrite;
            Material material = null; CommandBuffer command = null; RenderTexture target = null;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsAsyncGPUReadback,
                    "Run only in the sole original Viewer with D3D11/native async readback.");
                Need(SHA(input) == FixtureSHA, "Frozen independent source N/T fixtures changed.");
                var data = JsonConvert.DeserializeObject<Document>(File.ReadAllText(input));
                Need(data != null && data.passed && data.schema == "endfield-outline-vertex-normalize-original-fixtures-v1"
                    && data.fixtureCount == 54 && data.fixtures?.Length == 54 && data.inputVectorsPerSource == 18
                    && !data.projectedXYUsesFloor && data.inputDenormalComponentsExcluded, "Wrong source normalization contract.");
                report.fixtureSchema = data.schema; report.fixtureSHA256 = SHA(input);
                ShaderUtil.allowAsyncCompilation = false; GL.sRGBWrite = false;
                var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/OutlineVertexNormalizeProduction");
                Need(shader != null && shader.isSupported, "Stage the actual Runtime VS normalization diagnostic shader.");
                report.diagnosticShaderSHA256 = SHA(AssetDatabase.GetAssetPath(shader));
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineGeometry.hlsl");
                Need(package != null, "Runtime geometry package missing.");
                report.productionKernelSHA256 = SHA(Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldOutlineGeometry.hlsl"));
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                ShaderUtil.CompilePass(material, 0, true); CheckShader(shader);
                target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1, name = "Original VS N/T normalization" };
                Need(target.Create() && target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat, "Native RGBAFloat target missing.");
                command = new CommandBuffer { name = "Original pre-smooth N/T normalization source fixtures" };
                foreach (var f in data.fixtures)
                {
                    Need(f.input?.Length == 3 && f.expectedNormal?.Length == 3 && f.expectedTangent?.Length == 3
                        && f.expectedNormal.SequenceEqual(f.expectedTangent), "Original N/T expected cutpoints differ or are missing.");
                    Need(f.sourceVS == "f3b955247775c7bf" || f.sourceVS == "1041f0408b0e4fc3" || f.sourceVS == "303f45d5266d0369",
                        "Unexpected original normalization source program.");
                    foreach (float x in f.input) Need(float.IsFinite(x) && (x == 0 || Mathf.Abs(x) >= BitConverter.Int32BitsToSingle(0x00800000)), "Fixture component falls outside the explicit no-denormal-input contract.");
                    material.SetVector("_ProbeRawVector", V(f.input, 0));
                    command.Clear(); command.SetRenderTarget(target); command.ClearRenderTarget(false, true, new Color(-100, -100, -100, -100));
                    command.SetViewport(new Rect(0, 0, 1, 1)); command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                    Graphics.ExecuteCommandBuffer(command); report.gpuDraws++; CheckShader(shader);
                    var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion();
                    Need(request.done && !request.hasError && request.GetData<byte>().Length == 16, "Native raw normalization readback failed.");
                    var rgba = request.GetData<float>(); Need(rgba.Length == 4, "RGBAFloat stride changed.");
                    var actual = new Vector4(rgba[0], rgba[1], rgba[2], rgba[3]);
                    var expected = V(f.expectedNormal, 1);
                    var row = new Row { name = f.name, sourceVS = f.sourceVS, input = V(f.input, 0), actual = actual, expected = expected };
                    report.rows.Add(row);
                    for (int lane = 0; lane < 4; lane++)
                    {
                        Need(float.IsFinite(actual[lane]) && float.IsFinite(expected[lane]), "Source N/T normalize returned a nonfinite value.");
                        float allowance = lane == 3 || expected[lane] == 0 ? 0 : Mathf.Max(RelativeTolerance * Mathf.Abs(expected[lane]), ULPAllowance * ULP(expected[lane]));
                        row.allowedError[lane] = allowance;
                        float error = Mathf.Abs(actual[lane] - expected[lane]); row.maximumError = Mathf.Max(row.maximumError, error);
                        report.maximumError = Mathf.Max(report.maximumError, error); report.scalarChecks++;
                        Need(error <= allowance, f.name + " lane" + lane + " actual=" + actual[lane].ToString("R")
                            + " expected=" + expected[lane].ToString("R") + " error=" + error.ToString("R") + " allowed=" + allowance.ToString("R"));
                    }
                    row.passed = true; report.fixtures++;
                }
                Need(report.fixtures == 54 && report.gpuDraws == 54 && report.scalarChecks == 216, "Not all original54 source N/T fixtures executed.");
                report.passed = true;
                Debug.Log("ZMD_OUTLINE_VERTEX_NORMALIZE_PRODUCTION_PASS fixtures=54 max=" + report.maximumError.ToString("R"));
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                command?.Dispose(); ShaderUtil.allowAsyncCompilation = oldAsync; GL.sRGBWrite = oldSRGB;
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output, JsonConvert.SerializeObject(report, Formatting.Indented,
                    new JsonSerializerSettings { ContractResolver = new FieldsOnlyResolver() }) + "\n");
            }
        }
        static float ULP(float value)
        { float x = Mathf.Abs(value); int bits = BitConverter.SingleToInt32Bits(x); return BitConverter.Int32BitsToSingle(bits + 1) - x; }
        static Vector4 V(float[] x, float w) => new Vector4(x[0], x[1], x[2], w);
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
