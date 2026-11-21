#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZZZPreview
{
    public static class ZZZBaseColorChecks
    {
        const string Root = "D:/Unity_Fork/HoShader/";
        const string Include = "ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZBaseColor.hlsl";
        const string Compute = "Assets/ZZZPreview/Validation/ZZZBaseColorChecks.compute";
        const string Output = "D:/ZZZ_unpack/work/material-validation/base-color-gpu-report.json";
        const int Count = 4096;
        const float Tolerance = .00005f;
        [StructLayout(LayoutKind.Sequential)] struct Input { public Vector4 diffuse, tint, overlay, uv, flags; }
        [StructLayout(LayoutKind.Sequential)] struct Result { public Vector4 nativeColor, availableColor, uv; }
        [Serializable] sealed class Report
        {
            public string status = "running", createdAtUtc, graphicsApi, includeSha256, failure;
            public string scope = "Installed Standard/Face/Eye overlay arithmetic and explicit unavailable-input policy; no original overlay texture producer or full lighting parity.";
            public int sampleCount, overlayEnabled, overlayDisabled, atHalfBoundary, unavailableRequired, exactFlagMismatches, nonFinite;
            public float maximumNativeError, maximumAvailabilityError, maximumUVError, absoluteErrorLimit = Tolerance;
        }
        [MenuItem("HoShader/ZZZ/Validate Character Base Color on GPU")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), graphicsApi = SystemInfo.graphicsDeviceType.ToString(), includeSha256 = Hash(Root + Include) };
            try
            {
                if (!SystemInfo.supportsComputeShaders) throw new NotSupportedException("Compute validation needs a graphics device.");
                var random = new System.Random(0x2BACE);
                var cases = new Input[Count];
                float[] gates = { 0f, .49999997f, .5f, .50000006f, 1f };
                for (int n = 0; n < Count; n++)
                {
                    cases[n] = new Input
                    {
                        diffuse = RandomVector(random, -1f, 3f), tint = RandomVector(random, -.5f, 2f),
                        overlay = RandomVector(random, -2f, 4f), uv = RandomVector(random, -4f, 4f),
                        flags = new Vector4(gates[n % gates.Length], n % 2, Range(random, -3f, 5f), 0f)
                    };
                    if (n < 128)
                    {
                        float edge = (n % 3 - 1) * .00000006f;
                        cases[n].diffuse = new Vector4(.5f + edge, .25f, 1f, 1f);
                        cases[n].tint = Vector4.one;
                        cases[n].overlay = new Vector4(0f, .25f + edge, -.5f + edge, 1f);
                    }
                    if (cases[n].flags.x > .5f) report.overlayEnabled++; else report.overlayDisabled++;
                    if (cases[n].flags.x == .5f) report.atHalfBoundary++;
                    if (cases[n].flags.x > .5f && cases[n].flags.y == 0f) report.unavailableRequired++;
                }
                AssetDatabase.ImportAsset(Compute, ImportAssetOptions.ForceSynchronousImport);
                var shader = AssetDatabase.LoadAssetAtPath<ComputeShader>(Compute);
                if (!shader) throw new InvalidOperationException("Missing compute asset: " + Compute);
                var results = new Result[Count];
                using (var inputs = new ComputeBuffer(Count, Marshal.SizeOf<Input>()))
                using (var outputs = new ComputeBuffer(Count, Marshal.SizeOf<Result>()))
                {
                    inputs.SetData(cases);
                    int kernel = shader.FindKernel("ValidateBaseColor");
                    shader.SetInt("_Count", Count);
                    shader.SetBuffer(kernel, "_Inputs", inputs);
                    shader.SetBuffer(kernel, "_Outputs", outputs);
                    shader.Dispatch(kernel, Count / 64, 1, 1);
                    outputs.GetData(results);
                }
                for (int n = 0; n < Count; n++)
                {
                    var i = cases[n]; var o = results[n];
                    bool active = i.flags.x > .5f, missing = active && i.flags.y == 0f;
                    if (o.availableColor.w != (missing ? 1f : 0f)) report.exactFlagMismatches++;
                    for (int c = 0; c < 3; c++)
                    {
                        float tinted = i.diffuse[c] * i.tint[c];
                        float combined = Mathf.Max(0f, (tinted + i.overlay[c]) - .5f);
                        Compare(o.nativeColor[c], active ? combined : tinted, ref report.maximumNativeError, report);
                        Compare(o.availableColor[c], active && !missing ? combined : tinted, ref report.maximumAvailabilityError, report);
                    }
                    Compare(o.uv.x, i.flags.z * i.uv.x, ref report.maximumUVError, report);
                    Compare(o.uv.y, i.flags.z * i.uv.y, ref report.maximumUVError, report);
                }
                report.sampleCount = Count;
                if (report.nonFinite != 0 || report.exactFlagMismatches != 0 || report.maximumNativeError > Tolerance
                    || report.maximumAvailabilityError > Tolerance || report.maximumUVError > Tolerance || report.atHalfBoundary == 0
                    || report.overlayEnabled == 0 || report.overlayDisabled == 0 || report.unavailableRequired == 0)
                    throw new InvalidOperationException("Base-color GPU/reference or availability check failed.");
                report.status = "passed-base-color-gpu-validation";
            }
            catch (Exception error) { report.status = "failed"; report.failure = error.ToString(); throw; }
            finally
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Output));
                File.WriteAllText(Output, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_BASE_COLOR_GPU " + report.status);
        }
        static Vector4 RandomVector(System.Random random, float min, float max) => new Vector4(Range(random, min, max), Range(random, min, max), Range(random, min, max), 1f);
        static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
        static void Compare(float gpu, float reference, ref float maximum, Report report)
        {
            if (float.IsNaN(gpu) || float.IsInfinity(gpu) || float.IsNaN(reference) || float.IsInfinity(reference)) { report.nonFinite++; return; }
            maximum = Mathf.Max(maximum, Mathf.Abs(gpu - reference));
        }
        static string Hash(string path)
        {
            using (var file = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif
