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
    /// <summary>GPU arithmetic check of the Runtime Outline post-skin VS.
    /// It does not prove the production adapter, raster, mask sampler or PS.</summary>
    public static class EndfieldOutlineProductionGeometryChecks
    {
        const string SourceSHA = "4f58c14b26897fb5163ce70705e0b7f3b4e6c292154d56f83ae9e66c829d1061";
        const string InstructionSHA = "fb8359e8af97a289b0f7b8638d19c04a9de5ecea57999720121f86fe8dfd2464";
        const float Tolerance = 3e-6f;
        const int CutpointCount = 5;

        [Serializable] sealed class Fixtures
        {
            public string status, sourceVS_SHA256, instructionSHA256, literalEncoding;
            public int fixtures, instructionCount;
            public Fixture[] productionGPUFixtures, supplementaryGPUFixtures;
        }
        [Serializable] sealed class Fixture
        {
            public string name;
            public Inputs input;
            public Expected expected;
        }
        [Serializable] sealed class Inputs
        {
            public float pyy, pzz, pzw, width, offsetZ, averageNormal, far, orthographic;
            public float[] smoothTS, maskRGBA, normalWS, tangentWS, screen, jitter;
            public float[] vpColumnsFlat, clipXYWZ, previousXYW, carrierWS;
        }
        [Serializable] sealed class Expected
        {
            public float[] positionCS, currentExpandedXYW, previousExpandedXYW, carrierWS, geometricNormalWS;
        }
        [Serializable] sealed class Row
        {
            public string name;
            public bool supplemental, passed;
            public float positionError, currentError, previousError, carrierError, geometricNormalError;
            public float[] actualPosition, actualCurrent, actualPrevious;
        }
        [Serializable] sealed class Report
        {
            public bool passed;
            public int baseFixtures, supplementalFixtures;
            public float maxError, tolerance = Tolerance;
            public string sourceVS_SHA256 = SourceSHA, instructionSHA256 = InstructionSHA, productionKernelSHA256;
            public string scope = "Actual Runtime Outline geometry functions execute in an actual D3D11 vertex shader and are read back as five RGBAFloat cutpoints. Expected outputs come from the exact original DXBC post-skin suffix with constant mask samples. Carrier/geometric-normal checks cover this diagnostic wrapper's pass-through only. No production adapter, skinning, real mask sampling, raster coverage, PS, motion producer or final-frame parity is claimed.";
            public List<Row> rows = new List<Row>();
        }


        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11,
                "Run only in the original Viewer with -force-d3d11.");
            string path = Environment.GetEnvironmentVariable("ENDFIELD_OUTLINE_VERTEX_FIXTURES");
            if(string.IsNullOrWhiteSpace(path))path="TestResults/AkekuriFurNative/outline-vertex-oracle.json";
            Need(File.Exists(path),
                "Generate ENDFIELD_OUTLINE_VERTEX_FIXTURES with outline_vertex_oracle.py.");
            var fixtures = JsonUtility.FromJson<Fixtures>(File.ReadAllText(path));
            Need(fixtures != null && fixtures.status == "PASS" && fixtures.sourceVS_SHA256 == SourceSHA
                && fixtures.instructionSHA256 == InstructionSHA && fixtures.instructionCount == 74
                && fixtures.fixtures == 300 && fixtures.literalEncoding.Contains("hex")
                && fixtures.productionGPUFixtures?.Length == 24 && fixtures.supplementaryGPUFixtures?.Length >= 9,
                "The fixture registry is not the selected original post-skin VS or lacks boundary controls.");
            var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/OutlineGeometryProduction");
            Need(shader != null && shader.isSupported, "Import the Production Geometry shader; it includes Runtime directly.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var target = new RenderTexture(CutpointCount, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var readback = new Texture2D(CutpointCount, 1, TextureFormat.RGBAFloat, false, true);
            var command = new CommandBuffer { name = "Original Outline post-skin VS cutpoints" };
            var old = RenderTexture.active;
            var report = new Report {
                baseFixtures = fixtures.productionGPUFixtures.Length,
                supplementalFixtures = fixtures.supplementaryGPUFixtures.Length
            };
            try
            {
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineGeometry.hlsl");
                string kernel=package==null?null:Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldOutlineGeometry.hlsl");
                Need(kernel!=null&&File.Exists(kernel),"Runtime Geometry module unavailable.");
                using(var hash=SHA256.Create())report.productionKernelSHA256=BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(kernel))).Replace("-", "").ToLowerInvariant();
                ShaderUtil.CompilePass(material, 0, true);
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    Need(message.severity.ToString() != "Error", message.message);
                Need(target.Create(), "RGBAFloat target creation failed.");
                foreach (var fixture in fixtures.productionGPUFixtures) Evaluate(fixture, false);
                foreach (var fixture in fixtures.supplementaryGPUFixtures) Evaluate(fixture, true);
                report.passed = report.maxError <= Tolerance;
                Directory.CreateDirectory("TestResults/AkekuriFurNative");
                File.WriteAllText("TestResults/AkekuriFurNative/outline-geometry-production-gpu.json", JsonUtility.ToJson(report, true));
                Debug.Log($"ZMD_OUTLINE_GEOMETRY_PRODUCTION_GPU passed={report.passed} fixtures={report.rows.Count} maxError={report.maxError:R}");
                Need(report.passed, "Runtime Outline differs from original DXBC; inspect outline-geometry-production-gpu.json.");
            }
            finally
            {
                RenderTexture.active = old;
                command.Release(); target.Release();
                Object.DestroyImmediate(target); Object.DestroyImmediate(readback); Object.DestroyImmediate(material);
            }

            void Evaluate(Fixture fixture, bool supplemental)
            {
                var f = fixture.input;
                Need(f != null && fixture.expected != null && f.vpColumnsFlat?.Length == 12
                    && f.clipXYWZ?.Length == 4 && f.normalWS?.Length == 3 && f.tangentWS?.Length == 4,
                    "Incomplete or non-flat fixture " + fixture.name);
                material.SetVector("_ProbeClip", new Vector4(f.clipXYWZ[0], f.clipXYWZ[1], f.clipXYWZ[3], f.clipXYWZ[2]));
                material.SetVector("_ProbePrevious", V(f.previousXYW));
                material.SetVector("_ProbeCarrier", V(f.carrierWS));
                material.SetVector("_ProbeNormal", V(f.normalWS));
                material.SetVector("_ProbeTangent", V(f.tangentWS));
                material.SetVector("_ProbeSmooth", V(f.smoothTS));
                material.SetVector("_ProbeMask", V(f.maskRGBA));
                material.SetVector("_ProbeScreen", new Vector4(f.screen[0], f.screen[1], 1f / f.screen[0], 1f / f.screen[1]));
                material.SetVector("_ProbeProjection", new Vector4(f.pyy, f.pzz, f.pzw, f.far));
                material.SetVector("_ProbeControls", new Vector4(f.averageNormal, f.orthographic, f.width, f.offsetZ));
                material.SetVector("_ProbeJitter", V(f.jitter));
                for (int column = 0; column < 3; column++)
                    material.SetVector("_ProbeVPColumn" + column, new Vector4(f.vpColumnsFlat[column * 4],
                        f.vpColumnsFlat[column * 4 + 1], f.vpColumnsFlat[column * 4 + 2], f.vpColumnsFlat[column * 4 + 3]));
                command.Clear(); command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, CutpointCount, 1));
                command.ClearRenderTarget(false, true, Color.magenta);
                command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                Graphics.ExecuteCommandBuffer(command);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, CutpointCount, 1), 0, 0); readback.Apply(false, false);
                var pixels = readback.GetPixels();
                var row = new Row {
                    name = fixture.name, supplemental = supplemental,
                    positionError = Error(pixels[0], fixture.expected.positionCS),
                    currentError = Error(pixels[1], fixture.expected.currentExpandedXYW),
                    previousError = Error(pixels[2], fixture.expected.previousExpandedXYW),
                    carrierError = Error(pixels[3], fixture.expected.carrierWS),
                    geometricNormalError = Error(pixels[4], fixture.expected.geometricNormalWS),
                    actualPosition = Array(pixels[0], 4), actualCurrent = Array(pixels[1], 3), actualPrevious = Array(pixels[2], 3)
                };
                float error = Mathf.Max(row.positionError, row.currentError, row.previousError, row.carrierError, row.geometricNormalError);
                row.passed = error <= Tolerance;
                report.maxError = Mathf.Max(report.maxError, error); report.rows.Add(row);
            }
        }

        static Vector4 V(float[] value) => new Vector4(value[0], value[1], value.Length > 2 ? value[2] : 0, value.Length > 3 ? value[3] : 0);
        static float[] Array(Color color, int count) => count == 4 ? new[] { color.r, color.g, color.b, color.a } : new[] { color.r, color.g, color.b };
        static float Error(Color actual, float[] expected)
        {
            Need(expected != null && (expected.Length == 3 || expected.Length == 4), "Missing expected cutpoint.");
            float error = 0;
            for (int i = 0; i < expected.Length; i++)
            {
                Need(float.IsFinite(actual[i]) && float.IsFinite(expected[i]), "Non-finite Outline cutpoint.");
                error = Mathf.Max(error, Mathf.Abs(actual[i] - expected[i]));
            }
            return error;
        }
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }
}
