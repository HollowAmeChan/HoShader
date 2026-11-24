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
    /// <summary>Tests-only prelight candidate against independently interpreted
    /// original instruction fixtures. Does not load/switch/save any scene.</summary>
    public static class EndfieldOutlinePrelightChecks
    {
        const string Schema = "endfield-outline-prelight-original-fixtures-v1";
        const string AkekuriPS = "a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5";
        const string ArdeliaPS = "ba531aa9a0bfb47310fa1a1ab793d6aa0381fdf39da7cbcc666cecca91739cbf";
        const float Tolerance = 3e-6f;
        [Serializable] sealed class Evidence { public string path, sha256; }
        [Serializable] sealed class Program { public string runtimeHash; public Evidence source; }
        [Serializable] sealed class Source { public string actor; public Program pixelProgram; }
        [Serializable] sealed class Document
        {
            public string schema;
            public bool passed;
            public int colorFixtureCount, browFixtureCount;
            public Evidence candidateHLSL;
            public Source[] sources;
            public ColorFixture[] colorFixtures;
            public BrowFixture[] browFixtures;
        }
        [Serializable] sealed class ColorFixture
        {
            public string name, variant;
            public float[] baseSample, baseColor, tintColor, expectedPrelightRGBA;
            public float brightness, saturation, tintEnable, surfaceType, expectedFinalAlpha;
        }
        [Serializable] sealed class BrowFixture
        {
            public string name, variant;
            public float[] browSample, sharedBaseUV;
            public float sourceMipBias, threshold, expectedSampledRed, expectedDelta;
            public bool expectedSurvives;
        }
        [Serializable] sealed class Row
        { public string fixture, variant, cutpoint; public Vector4 actual, expected; public float maxAbsError; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-outline-prelight-candidate-gpu-v1";
            public string scope = "Tests-only candidate HLSL executes against original Akekuri/Ardelia instruction fixtures. Raw CB colors are sent with SetVector, without ShaderLab color conversion. Brow uses one constant RGBAFloat linear texture per fixture to test actual sample R swizzle and strict threshold/equality coverage. Constant texture tests do not prove spatial Repeat/filter precision, mip-bias selection, the bound4x4 source default texture, geometry, source lighting, PS or final-frame parity. No scene/project is loaded, copied or saved.";
            public string fixtureSchema, fixtureSHA256, candidateSHA256, graphicsApi, colorSpace, unityVersion, error;
            public bool passed, productionOutlineChanged, originalPSFullyReplayed, originalSamplerPixelsProven;
            public int colorFixtures, browFixtures, gpuDraws;
            public float tolerance = Tolerance, maximumError;
            public List<Row> rows = new List<Row>();
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }

        // Caller owns the existing Unity process. No OpenScene or EditorExit.
        public static void Run()
        {
            var report = new Report { graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                colorSpace = QualitySettings.activeColorSpace.ToString(), unityVersion = Application.unityVersion };
            string output = "TestResults/AkekuriFurNative/outline-prelight-candidate-gpu.json";
            string input = Environment.GetEnvironmentVariable("ENDFIELD_OUTLINE_PRELIGHT_FIXTURES");
            if (string.IsNullOrWhiteSpace(input)) input = "TestResults/AkekuriFurNative/outline-prelight-original-fixtures.json";
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            var oldActive = RenderTexture.active;
            Material material = null;
            RenderTexture target = null;
            Texture2D readback = null, brow = null;
            CommandBuffer command = null;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Run the original Viewer on D3D11.");
                Need(QualitySettings.activeColorSpace == ColorSpace.Linear, "Require the original linear-color Viewer.");
                Need(File.Exists(input), "Generate the source fixtures with outline_prelight_oracle.py first.");
                var document = JsonUtility.FromJson<Document>(File.ReadAllText(input));
                Need(document != null && document.passed && document.schema == Schema && document.sources?.Length == 2,
                    "Require the independently generated source instruction fixture schema.");
                Need(document.sources[0].pixelProgram.source.sha256 == AkekuriPS
                    && document.sources[1].pixelProgram.source.sha256 == ArdeliaPS, "Original source programs changed.");
                Need(document.colorFixtures?.Length == document.colorFixtureCount && document.colorFixtureCount >= 178
                    && document.browFixtures?.Length == document.browFixtureCount && document.browFixtureCount >= 12,
                    "The required source color/alpha/Brow boundary fixture set is incomplete.");
                report.fixtureSchema = document.schema; report.fixtureSHA256 = SHA(input);
                report.colorFixtures = document.colorFixtureCount; report.browFixtures = document.browFixtureCount;
                ShaderUtil.allowAsyncCompilation = false;
                var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/OutlinePrelight");
                Need(shader != null && shader.isSupported, "Stage both check files and the candidate HLSL beside the shader.");
                string candidate = Path.Combine(Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader)), "EndfieldOutlinePrelightCandidate.hlsl");
                Need(File.Exists(candidate) && SHA(candidate) == document.candidateHLSL.sha256, "The staged candidate differs from the audited fixture input identity.");
                report.candidateSHA256 = SHA(candidate);
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                ShaderUtil.CompilePass(material, 0, true); CheckShader(shader);
                target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1 };
                readback = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
                brow = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true)
                { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
                command = new CommandBuffer { name = "Bounded original Outline prelight candidate cutpoints" };
                Need(target.Create(), "Could not create float diagnostic target.");
                foreach (var f in document.colorFixtures)
                {
                    material.SetVector("_ProbeBaseSample", Vector(f.baseSample));
                    material.SetVector("_ProbeBaseColor", Vector(f.baseColor));
                    material.SetVector("_ProbeTintColor", Vector(f.tintColor));
                    material.SetVector("_ProbeParameters", new Vector4(f.brightness, f.saturation, f.tintEnable, f.surfaceType));
                    material.SetFloat("_ProbeMode", 0f);
                    Check(f.name, f.variant, "prelight RGB/source opacity", Draw(), Vector(f.expectedPrelightRGBA));
                    material.SetFloat("_ProbeMode", 1f);
                    Check(f.name, f.variant, "SurfaceType exact alpha gate", Draw(), new Vector4(f.expectedFinalAlpha, f.expectedPrelightRGBA[3], 0f, 1f));
                }
                foreach (var f in document.browFixtures)
                {
                    Vector4 rgba = Vector(f.browSample);
                    brow.SetPixel(0, 0, new Color(rgba.x, rgba.y, rgba.z, rgba.w)); brow.Apply(false, false);
                    material.SetTexture("_ProbeBrowMap", brow);
                    material.SetVector("_ProbeBrowUV", new Vector4(f.sharedBaseUV[0], f.sharedBaseUV[1], 0f, 0f));
                    material.SetFloat("_ProbeThreshold", f.threshold); material.SetFloat("_ProbeMipBias", f.sourceMipBias);
                    material.SetFloat("_ProbeMode", 2f);
                    Check(f.name, f.variant, "constant native Brow R sample/threshold", Draw(),
                        new Vector4(f.expectedSampledRed, f.expectedDelta, f.expectedSurvives ? 1f : 0f, 1f));
                }
                report.passed = true;
                Debug.Log("ZMD_OUTLINE_PRELIGHT_CANDIDATE_PASS draws=" + report.gpuDraws + " max=" + report.maximumError.ToString("R"));

                Vector4 Draw()
                {
                    command.Clear(); command.SetRenderTarget(target); command.ClearRenderTarget(false, true, Color.clear);
                    command.SetViewport(new Rect(0, 0, 1, 1));
                    command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                    Graphics.ExecuteCommandBuffer(command); report.gpuDraws++;
                    CheckShader(shader);
                    RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); readback.Apply(false, false);
                    Color value = readback.GetPixel(0, 0);
                    return new Vector4(value.r, value.g, value.b, value.a);
                }
                void Check(string fixture, string variant, string cutpoint, Vector4 actual, Vector4 expected)
                {
                    float error = 0f;
                    for (int i = 0; i < 4; i++)
                    { Need(float.IsFinite(actual[i]), "Non-finite " + fixture + " " + cutpoint); error = Mathf.Max(error, Mathf.Abs(actual[i] - expected[i])); }
                    report.maximumError = Mathf.Max(report.maximumError, error);
                    report.rows.Add(new Row { fixture = fixture, variant = variant, cutpoint = cutpoint,
                        actual = actual, expected = expected, maxAbsError = error });
                    Need(error <= Tolerance, variant + ":" + fixture + " " + cutpoint + " differs from original instruction fixture: " + error.ToString("R"));
                }
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                command?.Dispose(); RenderTexture.active = oldActive; ShaderUtil.allowAsyncCompilation = oldAsync;
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (readback != null) Object.DestroyImmediate(readback);
                if (brow != null) Object.DestroyImmediate(brow);
                if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output, JsonUtility.ToJson(report, true) + "\n");
            }
        }

        static string SHA(string path)
        { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
        static Vector4 Vector(float[] values)
        { Need(values != null && values.Length == 4, "A raw four-channel fixture is required."); return new Vector4(values[0], values[1], values[2], values[3]); }
        static void CheckShader(Shader shader)
        { foreach (var message in ShaderUtil.GetShaderMessages(shader)) Need(message.severity.ToString() != "Error", message.message); }
        static void Need(bool valid, string message) { if (!valid) throw new InvalidDataException(message); }
    }
}
