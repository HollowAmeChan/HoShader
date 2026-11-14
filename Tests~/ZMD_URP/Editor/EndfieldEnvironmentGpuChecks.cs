using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMD.Tests
{
    /// <summary>
    /// Dispatches the production float environment APIs, without a scene, material,
    /// sampled resource or copied implementation of the reference arithmetic.
    /// The seven CPU expectations and tolerances were fixed before this GPU test.
    /// </summary>
    public static class EndfieldEnvironmentGpuChecks
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const string FixtureName = "endfield-environment-gpu-fixtures.json";
        const string FixtureHash = "29C33E2F6CF1BF41EC928974ABB8B7A7C13CA790B37268689BD6132FB06D628B";
        const double FloatTolerance = 0.0001;
        const double ReservedHalfTolerance = 0.001;
        const int OutputVectorsPerFixture = 4;
        const int ComparisonsPerFixture = 14;
        static readonly int[] Indices = { 0, 11, 127, 511, 512, 514, 532 };

        // These DTOs are populated by JsonUtility, not by C# assignments.
#pragma warning disable 0649
        [Serializable] sealed class EnvironmentInput { public float[] shadowTint; public float intensity; }
        [Serializable] sealed class GatesInput { public float direct, fallback, lift; }
        [Serializable] sealed class BrdfExpected { public double scale, bias, energy; }
        [Serializable] sealed class Expected
        {
            public double[] direction, reflectance, result;
            public double mip, outerFactor;
            public BrdfExpected brdf;
        }
        [Serializable] sealed class Fixture
        {
            public int index;
            public float[] cp0, cp13, cp16, environmentNormalWS, viewDirectionWS;
            public float[] effectiveEnvironmentF0, sampledCubemapRGB;
            public float castShadow, environmentRoughness;
            public EnvironmentInput environment;
            public GatesInput gates;
            public Expected expected;
        }
        [Serializable] sealed class FixtureDocument
        {
            public string schema, status;
            public double predeclaredFloatAbsoluteTolerance, predeclaredHalfIntegrationAbsoluteTolerance;
            public Fixture[] fixtures;
        }
#pragma warning restore 0649
        [StructLayout(LayoutKind.Sequential)] struct GpuInput
        {
            public Vector4 cp0, cp13, cp16, shadowTintIntensity, gatesCastShadow;
            public Vector4 normalRoughness, viewDirection, effectiveF0, sampledCubemap;
        }
        [Serializable] sealed class Component
        {
            public string name, nonfiniteActual;
            public double expected, actual, absoluteError, absoluteTolerance;
            public bool passed;
        }
        [Serializable] sealed class Row
        {
            public int sourceIndex;
            public bool gpuWriteTagsValid, passed;
            public double maximumAbsoluteError;
            public List<Component> components = new List<Component>();
        }
        [Serializable] sealed class CompilerMessage
        {
            public string severity, message, file;
            public int line;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-environment-production-gpu-checks-v1";
            public string startedUtc, completedUtc, unity, device, api, colorSpace;
            public string fixturePath, fixtureSha256, environmentIncludeSha256, illuminationIncludeSha256;
            public string computeSourceSha256, error;
            public string boundary = "Production float HLSL arithmetic only. Cubemap RGB is a fixed numeric input; no cube resource, sampler, material integration, half integration, game frame or image-parity claim is tested.";
            public bool passed, dispatched, halfIntegrationExercised = false;
            public int fixtureCount, publicApiCount = 5, expectedScalarComparisons, scalarComparisons;
            public double predeclaredFloatAbsoluteTolerance = FloatTolerance;
            public double reservedHalfIntegrationAbsoluteTolerance = ReservedHalfTolerance;
            public double maximumAbsoluteError;
            public List<CompilerMessage> compilerMessages = new List<CompilerMessage>();
            public List<Row> fixtures = new List<Row>();
        }

        // This wrapper contains calls and serialization only. The five implementations
        // are imported from the live UPM production include at shader import time.
        const string ComputeSource = @"#pragma kernel ValidateEnvironment
#pragma target 5.0
#include ""Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldEnvironment.hlsl""
struct FixtureInput
{
    float4 cp0;
    float4 cp13;
    float4 cp16;
    float4 shadowTintIntensity;
    float4 gatesCastShadow;
    float4 normalRoughness;
    float4 viewDirection;
    float4 effectiveF0;
    float4 sampledCubemap;
};
StructuredBuffer<FixtureInput> _FixtureInputs;
RWStructuredBuffer<float4> _FixtureOutputs;
uint _FixtureCount;
[numthreads(8, 1, 1)]
void ValidateEnvironment(uint3 dispatchId : SV_DispatchThreadID)
{
    uint i = dispatchId.x;
    if (i >= _FixtureCount) return;
    FixtureInput f = _FixtureInputs[i];
    EndfieldCharacterParams cp = (EndfieldCharacterParams)0;
    cp.cp0 = f.cp0;
    cp.cp13 = f.cp13;
    cp.cp16 = f.cp16;
    EndfieldIlluminationEnvironment environment;
    environment.shadowTint = f.shadowTintIntensity.xyz;
    environment.intensity = f.shadowTintIntensity.w;
    EndfieldIlluminationGates gates;
    gates.direct = f.gatesCastShadow.x;
    gates.fallback = f.gatesCastShadow.y;
    gates.lift = f.gatesCastShadow.z;
    EndfieldEnvironmentSampleQuery query = EndfieldClothEnvironmentQuery(
        f.normalRoughness.xyz, f.viewDirection.xyz, f.normalRoughness.w, cp.cp16.xy);
    EndfieldEnvironmentBrdf brdf = EndfieldEvaluateEnvironmentBrdf(
        saturate(dot(f.normalRoughness.xyz, f.viewDirection.xyz)), f.normalRoughness.w);
    float3 reflectance = EndfieldClothEnvironmentReflectance(f.effectiveF0.xyz, brdf);
    float outerFactor = EndfieldClothEnvironmentOuterFactor(cp, environment, gates, f.gatesCastShadow.w);
    float3 result = EndfieldEvaluateClothEnvironment(cp, environment, gates, f.gatesCastShadow.w,
        f.normalRoughness.xyz, f.viewDirection.xyz, f.normalRoughness.w,
        f.effectiveF0.xyz, f.sampledCubemap.xyz);
    uint output = i * 4;
    _FixtureOutputs[output + 0] = float4(query.direction, query.mip);
    _FixtureOutputs[output + 1] = float4(brdf.scale, brdf.bias, brdf.energy, outerFactor);
    _FixtureOutputs[output + 2] = float4(reflectance, 137.25);
    _FixtureOutputs[output + 3] = float4(result, -241.5);
}
";

        [MenuItem("HoShader/Endfield/Run environment GPU checks")]
        public static void Run()
        {
            string output = Path.GetFullPath("TestResults/EnvironmentGpuChecks");
            var report = new Report { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                device = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString(),
                colorSpace = QualitySettings.activeColorSpace.ToString(), expectedScalarComparisons = Indices.Length * ComparisonsPerFixture };
            ComputeBuffer inputBuffer = null, outputBuffer = null;
            string temporaryAssets = null;
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                Directory.CreateDirectory(output);
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders)
                    throw new InvalidOperationException("A real compute-capable graphics device is required; -nographics is not valid.");
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(Package + "/Runtime/Shaders/EndfieldEnvironment.hlsl");
                if (package == null || string.IsNullOrEmpty(package.resolvedPath))
                    throw new InvalidOperationException("Cannot resolve the production Endfield UPM package.");
                report.fixturePath = Path.GetFullPath(Path.Combine(package.resolvedPath, "..", "Tests~", "ZMD_URP", "Tools", FixtureName));
                byte[] fixtureBytes = File.ReadAllBytes(report.fixturePath);
                report.fixtureSha256 = Hash(fixtureBytes);
                if (report.fixtureSha256 != FixtureHash)
                    throw new InvalidDataException("The pre-dispatch expectation fixture changed; review and predeclare it again rather than accepting new results.");
                var doc = JsonUtility.FromJson<FixtureDocument>(Encoding.UTF8.GetString(fixtureBytes));
                Validate(doc);
                report.fixtureCount = doc.fixtures.Length;
                report.environmentIncludeSha256 = Hash(File.ReadAllBytes(Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldEnvironment.hlsl")));
                report.illuminationIncludeSha256 = Hash(File.ReadAllBytes(Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldIllumination.hlsl")));
                byte[] sourceBytes = new UTF8Encoding(false).GetBytes(ComputeSource);
                report.computeSourceSha256 = Hash(sourceBytes);
                File.WriteAllBytes(Path.Combine(output, FixtureName), fixtureBytes);
                File.WriteAllBytes(Path.Combine(output, "production-environment-checks.compute"), sourceBytes);

                ShaderUtil.allowAsyncCompilation = false;
                temporaryAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldEnvironmentGpuChecks");
                Directory.CreateDirectory(temporaryAssets);
                string computePath = temporaryAssets + "/ProductionEnvironmentChecks.compute";
                File.WriteAllBytes(computePath, sourceBytes);
                AssetDatabase.ImportAsset(computePath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(computePath);
                if (compute == null) throw new InvalidOperationException("Unity did not import the generated production compute wrapper.");
                foreach (var message in ShaderUtil.GetComputeShaderMessages(compute))
                    report.compilerMessages.Add(new CompilerMessage { severity = message.severity.ToString(),
                        message = message.message, file = message.file, line = message.line });
                if (report.compilerMessages.Any(m => m.severity == "Error"))
                    throw new InvalidOperationException("The production compute wrapper has shader compiler errors.");
                int kernel = compute.FindKernel("ValidateEnvironment");
                if (!compute.IsSupported(kernel)) throw new InvalidOperationException("The environment kernel is unsupported on this graphics device.");
                compute.GetKernelThreadGroupSizes(kernel, out uint threadsX, out uint threadsY, out uint threadsZ);
                if (threadsX != 8 || threadsY != 1 || threadsZ != 1) throw new InvalidDataException("Unexpected GPU dispatch layout.");
                var inputs = doc.fixtures.Select(ToGpuInput).ToArray();
                int stride = Marshal.SizeOf<GpuInput>();
                if (stride != 9 * 16) throw new InvalidDataException("C#/HLSL fixture input stride mismatch.");
                var actual = Enumerable.Repeat(new Vector4(float.NaN, float.NaN, float.NaN, float.NaN),
                    inputs.Length * OutputVectorsPerFixture).ToArray();
                inputBuffer = new ComputeBuffer(inputs.Length, stride, ComputeBufferType.Structured);
                outputBuffer = new ComputeBuffer(actual.Length, 16, ComputeBufferType.Structured);
                inputBuffer.SetData(inputs); outputBuffer.SetData(actual);
                compute.SetBuffer(kernel, "_FixtureInputs", inputBuffer);
                compute.SetBuffer(kernel, "_FixtureOutputs", outputBuffer);
                compute.SetInt("_FixtureCount", inputs.Length);
                compute.Dispatch(kernel, (inputs.Length + 7) / 8, 1, 1);
                outputBuffer.GetData(actual); // Synchronous readback waits for this real GPU dispatch.
                report.dispatched = true;
                for (int i = 0; i < doc.fixtures.Length; i++)
                {
                    var f = doc.fixtures[i]; var e = f.expected; int start = i * OutputVectorsPerFixture;
                    Vector4 query = actual[start], brdf = actual[start + 1], reflectance = actual[start + 2], result = actual[start + 3];
                    var row = new Row { sourceIndex = f.index, gpuWriteTagsValid = reflectance.w == 137.25f && result.w == -241.5f };
                    for (int c = 0; c < 3; c++) Compare(row, "query.direction." + "xyz"[c], e.direction[c], query[c]);
                    Compare(row, "query.mip", e.mip, query.w);
                    Compare(row, "brdf.scale", e.brdf.scale, brdf.x);
                    Compare(row, "brdf.bias", e.brdf.bias, brdf.y);
                    Compare(row, "brdf.energy", e.brdf.energy, brdf.z);
                    Compare(row, "outerFactor", e.outerFactor, brdf.w);
                    for (int c = 0; c < 3; c++) Compare(row, "reflectance." + "rgb"[c], e.reflectance[c], reflectance[c]);
                    for (int c = 0; c < 3; c++) Compare(row, "result." + "rgb"[c], e.result[c], result[c]);
                    row.passed = row.gpuWriteTagsValid && row.components.Count == ComparisonsPerFixture && row.components.All(c => c.passed);
                    row.maximumAbsoluteError = row.components.Max(c => c.absoluteError);
                    report.fixtures.Add(row);
                }
                report.scalarComparisons = report.fixtures.Sum(r => r.components.Count);
                report.maximumAbsoluteError = report.fixtures.Max(r => r.maximumAbsoluteError);
            }
            catch (Exception e) { report.error = e.ToString(); }
            finally
            {
                if (inputBuffer != null) inputBuffer.Release();
                if (outputBuffer != null) outputBuffer.Release();
                ShaderUtil.allowAsyncCompilation = oldAsync;
                try
                {
                    // Only the uniquely generated test folder is owned by this run.
                    if (temporaryAssets != null && AssetDatabase.IsValidFolder(temporaryAssets)
                        && !AssetDatabase.DeleteAsset(temporaryAssets))
                        throw new IOException("Could not remove the generated compute test folder: " + temporaryAssets);
                }
                catch (Exception e) { report.error = (report.error ?? "") + "\nCleanup: " + e; }
            }
            report.completedUtc = DateTime.UtcNow.ToString("O");
            report.passed = string.IsNullOrEmpty(report.error) && report.dispatched && report.fixtureCount == Indices.Length
                && report.fixtures.Count == Indices.Length && report.scalarComparisons == report.expectedScalarComparisons
                && report.fixtures.All(r => r.passed);
            try
            {
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "environment-gpu-checks.json"), JsonUtility.ToJson(report, true));
            }
            catch (Exception e) { report.passed = false; report.error = (report.error ?? "") + "\nReport write: " + e; }
            string summary = "ZMD_ENVIRONMENT_GPU_CHECKS " + (report.passed ? "PASS " : "FAIL ") + output
                + " scalarComparisons=" + report.scalarComparisons + "/" + report.expectedScalarComparisons
                + " maxAbsError=" + report.maximumAbsoluteError.ToString("R", CultureInfo.InvariantCulture) + " " + report.error;
            if (report.passed) Debug.Log(summary); else Debug.LogError(summary);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static void Validate(FixtureDocument doc)
        {
            if (doc == null || doc.schema != "endfield-cloth-environment-gpu-expected-v1"
                || doc.fixtures == null || doc.fixtures.Length != Indices.Length
                || doc.predeclaredFloatAbsoluteTolerance != FloatTolerance
                || doc.predeclaredHalfIntegrationAbsoluteTolerance != ReservedHalfTolerance)
                throw new InvalidDataException("The original seven fixtures and predeclared tolerances are required.");
            for (int i = 0; i < doc.fixtures.Length; i++)
            {
                var f = doc.fixtures[i];
                if (f == null || f.index != Indices[i] || f.environment == null || f.gates == null || f.expected?.brdf == null)
                    throw new InvalidDataException("Fixture identity or a required object is missing at row " + i);
                Require(f.cp0, 4); Require(f.cp13, 4); Require(f.cp16, 4); Require(f.environment.shadowTint, 3);
                Require(f.environmentNormalWS, 3); Require(f.viewDirectionWS, 3);
                Require(f.effectiveEnvironmentF0, 3); Require(f.sampledCubemapRGB, 3);
                Require(f.expected.direction, 3); Require(f.expected.reflectance, 3); Require(f.expected.result, 3);
                double[] scalars = { f.environment.intensity, f.gates.direct, f.gates.fallback, f.gates.lift,
                    f.castShadow, f.environmentRoughness, f.expected.mip, f.expected.outerFactor,
                    f.expected.brdf.scale, f.expected.brdf.bias, f.expected.brdf.energy };
                if (scalars.Any(x => !Finite(x))) throw new InvalidDataException("Nonfinite fixture scalar at row " + i);
            }
        }
        static void Require(float[] values, int count)
        { if (values == null || values.Length != count || values.Any(x => !Finite(x))) throw new InvalidDataException("Invalid input vector."); }
        static void Require(double[] values, int count)
        { if (values == null || values.Length != count || values.Any(x => !Finite(x))) throw new InvalidDataException("Invalid expected vector."); }
        static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
        static Vector4 V(float[] v, float w = 0) => new Vector4(v[0], v[1], v[2], v.Length == 4 ? v[3] : w);
        static GpuInput ToGpuInput(Fixture f) => new GpuInput { cp0 = V(f.cp0), cp13 = V(f.cp13), cp16 = V(f.cp16),
            shadowTintIntensity = V(f.environment.shadowTint, f.environment.intensity),
            gatesCastShadow = new Vector4(f.gates.direct, f.gates.fallback, f.gates.lift, f.castShadow),
            normalRoughness = V(f.environmentNormalWS, f.environmentRoughness), viewDirection = V(f.viewDirectionWS),
            effectiveF0 = V(f.effectiveEnvironmentF0), sampledCubemap = V(f.sampledCubemapRGB) };
        static void Compare(Row row, string name, double expected, float actual)
        {
            bool finite = Finite(actual);
            double error = finite ? Math.Abs(actual - expected) : double.MaxValue;
            row.components.Add(new Component { name = name, expected = expected, actual = finite ? actual : 0,
                nonfiniteActual = finite ? null : actual.ToString("R", CultureInfo.InvariantCulture), absoluteError = error,
                absoluteTolerance = FloatTolerance, passed = finite && error <= FloatTolerance });
        }
        static string Hash(byte[] bytes)
        { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
    }
}
