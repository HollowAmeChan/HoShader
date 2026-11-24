using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Pure candidate kernel draws; the caller owns the sole current
    /// Unity process. No scene loads, actor changes, saving or editor exit.</summary>
    public static class EndfieldOutlineLightingChecks
    {
        const string PS = "a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5";
        const float Tolerance = 3e-6f;
        [Serializable] sealed class Evidence { public string path, sha256; }
        [Serializable] sealed class Program { public string runtimeHash; public Evidence source; }
        [Serializable] sealed class Document
        {
            public string schema; public bool passed;
            public Program pixelProgram; public Evidence candidateHLSL, prelightCandidateHLSL;
            public int normalFixtureCount, viewFixtureCount, rimFixtureCount, fogFixtureCount;
            public NormalFixture[] normalFixtures;
            public ViewFixture[] viewFixtures; public RimFixture[] rimFixtures; public FogFixture[] fogFixtures;
        }
        [Serializable] sealed class ViewFixture
        { public string name; public float[] normal, cameraBackward; public float expected; }
        [Serializable] sealed class NormalFixture
        { public string name; public float[] rawInterpolatedVSNormal, expectedSourceNormalizedBiasNormal; }
        [Serializable] sealed class RimFixture
        {
            public string name; public float[] normal, view, cameraBackward, lightDirection, lightColor, prelightRGB, accumulatedColor, npr, expectedColor;
            public float attenuation, nativeEligibility, alphaPremultiply, expectedWidthGate;
        }
        [Serializable] sealed class FogFixture
        { public string name; public float[] accumulatedColor, lightColor, npr, expectedColor; public float attenuation; }
        [Serializable] sealed class Row
        { public string name, phase; public Vector4 expected, actual; public float maxAbsError; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-outline-lighting-kernels-candidate-gpu-v1";
            public string scope = "Tests-only Akekuri source PS normalization after interpolation, view-gate, NPR3 selected active suffix and NPR4 Fog arithmetic at explicitly injected original cutpoints. Fixture expected values execute original DXBC instructions in a separate CPU interpreter. This does not fabricate or test source carrier, skinned/geometric/radial normal producers, physical light geometry, Role4/Spot9/depth/AutoIV, full main lighting, whole loop or global fog RGB. A separate negative API readiness control verifies missing frame/fog inputs remain unready. Ardelia is not implemented.";
            public string unity, graphicsApi, fixtureSchema, fixtureSHA256, candidateSHA256, error;
            public bool passed, sourceGeometryProduced, originalPSFullyReplayed, wholeOutlineReady;
            public int normalFixtures, viewFixtures, rimFixtures, fogFixtures, gpuDraws;
            public float tolerance = Tolerance, maximumError;
            public List<Row> rows = new List<Row>();
        }

        public static void Run()
        {
            var report = new Report { unity = Application.unityVersion, graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            string input = Environment.GetEnvironmentVariable("ENDFIELD_OUTLINE_LIGHTING_FIXTURES");
            if (string.IsNullOrWhiteSpace(input)) input = "TestResults/AkekuriFurNative/outline-lighting-original-fixtures.json";
            const string output = "TestResults/AkekuriFurNative/outline-lighting-candidate-gpu.json";
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            var oldActive = RenderTexture.active;
            Material material = null; RenderTexture target = null; Texture2D readback = null; CommandBuffer command = null;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Use the sole original Viewer on D3D11.");
                Need(File.Exists(input), "Generate original source fixtures with outline_lighting_kernels_oracle.py.");
                var data = JsonUtility.FromJson<Document>(File.ReadAllText(input));
                Need(data != null && data.passed && data.schema == "endfield-outline-lighting-original-fixtures-v1"
                    && data.pixelProgram?.source?.sha256 == PS, "Original source fixture identity changed.");
                Need(data.normalFixtures?.Length == data.normalFixtureCount && data.normalFixtureCount == 8
                    && data.viewFixtures?.Length == data.viewFixtureCount && data.viewFixtureCount == 8
                    && data.rimFixtures?.Length == data.rimFixtureCount && data.rimFixtureCount == 108
                    && data.fogFixtures?.Length == data.fogFixtureCount && data.fogFixtureCount == 18, "Original fixture set is incomplete.");
                report.fixtureSchema = data.schema; report.fixtureSHA256 = SHA(input);
                report.normalFixtures = data.normalFixtureCount; report.viewFixtures = data.viewFixtureCount;
                report.rimFixtures = data.rimFixtureCount; report.fogFixtures = data.fogFixtureCount;
                ShaderUtil.allowAsyncCompilation = false;
                var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/OutlineLightingKernels");
                Need(shader != null && shader.isSupported, "Stage the new Lighting check shader and both candidate HLSLs beside it.");
                string directory = Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader));
                string candidate = Path.Combine(directory, "EndfieldOutlineLightingCandidate.hlsl");
                string prelight = Path.Combine(directory, "EndfieldOutlinePrelightCandidate.hlsl");
                Need(File.Exists(candidate) && SHA(candidate) == data.candidateHLSL.sha256,
                    "The staged Lighting candidate differs from the audited fixture identity.");
                Need(File.Exists(prelight) && SHA(prelight) == data.prelightCandidateHLSL.sha256,
                    "The staged frozen Prelight dependency differs from the audited identity.");
                report.candidateSHA256 = SHA(candidate);
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                ShaderUtil.CompilePass(material, 0, true); CheckShader(shader);
                target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1 };
                readback = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
                command = new CommandBuffer { name = "Original Outline selected view/NPR3/Fog candidate kernels" };
                Need(target.Create(), "Could not create float kernel diagnostic target.");
                foreach (var f in data.normalFixtures)
                {
                    material.SetFloat("_ProbeMode", 4f); Set("_ProbeNormal", f.rawInterpolatedVSNormal);
                    var expected = Vector(f.expectedSourceNormalizedBiasNormal); expected.w = 1f;
                    Check(f.name, "one PS normalization shared by Role/Spot bias", Draw(), expected);
                }
                foreach (var f in data.viewFixtures)
                {
                    material.SetFloat("_ProbeMode", 0f); Set("_ProbeNormal", f.normal); Set("_ProbeCameraBackward", f.cameraBackward);
                    Check(f.name, "source view gate", Draw(), new Vector4(f.expected, 0, 0, 1));
                }
                foreach (var f in data.rimFixtures)
                {
                    material.SetFloat("_ProbeMode", 1f);
                    Set("_ProbeNormal", f.normal); Set("_ProbeView", f.view); Set("_ProbeCameraBackward", f.cameraBackward);
                    Set("_ProbeLightDirection", f.lightDirection); Set("_ProbeLightColor", f.lightColor);
                    Set("_ProbePrelightRGB", f.prelightRGB); Set("_ProbePrior", f.accumulatedColor); Set("_ProbeNpr", f.npr);
                    material.SetFloat("_ProbeAttenuation", f.attenuation); material.SetFloat("_ProbeEligibility", f.nativeEligibility);
                    material.SetFloat("_ProbeAlpha", f.alphaPremultiply);
                    var expected = Vector(f.expectedColor); expected.w = f.expectedWidthGate;
                    Check(f.name, "source NPR3 selected active suffix", Draw(), expected);
                }
                foreach (var f in data.fogFixtures)
                {
                    material.SetFloat("_ProbeMode", 2f); Set("_ProbePrior", f.accumulatedColor); Set("_ProbeLightColor", f.lightColor);
                    Set("_ProbeNpr", f.npr); material.SetFloat("_ProbeAttenuation", f.attenuation);
                    var expected = Vector(f.expectedColor); expected.w = 1f;
                    Check(f.name, "source NPR4 Fog without normal weighting", Draw(), expected);
                }
                material.SetFloat("_ProbeMode", 3f);
                Check("missing-source-inputs", "API readiness negative control only", Draw(), new Vector4(0, 0, 0, 1));
                report.passed = true;
                Debug.Log("ZMD_OUTLINE_LIGHTING_KERNELS_CANDIDATE_PASS draws=" + report.gpuDraws + " max=" + report.maximumError.ToString("R"));

                void Set(string name, float[] value) => material.SetVector(name, Vector(value));
                Vector4 Draw()
                {
                    command.Clear(); command.SetRenderTarget(target); command.ClearRenderTarget(false, true, Color.clear);
                    command.SetViewport(new Rect(0, 0, 1, 1)); command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                    Graphics.ExecuteCommandBuffer(command); report.gpuDraws++; CheckShader(shader);
                    RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); readback.Apply(false, false);
                    Color c = readback.GetPixel(0, 0); return new Vector4(c.r, c.g, c.b, c.a);
                }
                void Check(string name, string phase, Vector4 actual, Vector4 expected)
                {
                    float error = 0;
                    for (int c = 0; c < 4; c++)
                    { Need(float.IsFinite(actual[c]), "Non-finite " + phase + " " + name); error = Mathf.Max(error, Mathf.Abs(actual[c] - expected[c])); }
                    report.maximumError = Mathf.Max(report.maximumError, error);
                    report.rows.Add(new Row { name = name, phase = phase, actual = actual, expected = expected, maxAbsError = error });
                    Need(error <= Tolerance, phase + " " + name + " differs from original instruction fixture: " + error.ToString("R"));
                }
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                command?.Dispose(); RenderTexture.active = oldActive; ShaderUtil.allowAsyncCompilation = oldAsync;
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (readback != null) Object.DestroyImmediate(readback); if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(output)); File.WriteAllText(output, JsonUtility.ToJson(report, true) + "\n");
            }
        }

        static Vector4 Vector(float[] value)
        { Need(value != null && (value.Length == 3 || value.Length == 4), "Raw three/four-channel fixture required."); return new Vector4(value[0], value[1], value[2], value.Length == 4 ? value[3] : 0f); }
        static string SHA(string path)
        { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
        static void CheckShader(Shader shader)
        { foreach (var message in ShaderUtil.GetShaderMessages(shader)) Need(message.severity.ToString() != "Error", message.message); }
        static void Need(bool valid, string message) { if (!valid) throw new InvalidDataException(message); }
    }
}
