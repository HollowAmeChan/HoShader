using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Production pure Fur AO functions against independent original
    /// instruction fixtures. This does not exercise the Character caller,
    /// material textures, sampling, current scene or lighting consumers.</summary>
    public static class EndfieldFurNormalOcclusionChecks
    {
        const string PSHash = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9";
        const string DefaultInput = "TestResults/ArdeliaFurSource/fur-normal-occlusion-source-audit.json";
        const string Output = "TestResults/ArdeliaFurSource/fur-normal-occlusion-production-gpu.json";
        const int Size = 4;
        [Serializable] sealed class Proof { public string path, sha256; }
        [Serializable] sealed class Fixture
        {
            public string category;
            public float[] sampleRGBA, sourceScaledXY;
            public float bumpScale, furAO, layer, sourceWeatherAOBlend, expectedNormalZBeforeScale, expectedAO;
            public string expectedNormalZBits, expectedAOBits;
            public bool requiresExactFloorZBits, requiresTinyAORelativeCheck;
        }
        [Serializable] sealed class Weather
        { public float sourceWeatherAOBlend, expectedAO; }
        [Serializable] sealed class Document
        {
            public string schema, sourceNormalZFloorBits;
            public bool passed;
            public int nativeEntry, reflectionEntry, fixtureCount;
            public Proof sourcePS;
            public Fixture[] fixtures;
            public Weather[] syntheticWeatherFixtures;
        }
        [Serializable] sealed class Row
        {
            public string category;
            public float bumpScale, furAO, layer, weatherBlend, maxError;
            public Vector4 actual, expected;
            public bool passed, sourceFloorZBitExact = true;
            public int exactFloorZChecks, tinyAOChecks;
            public double maxTinyAORelativeError;
            public long maxTinyAOULP;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-fur-normal-occlusion-production-gpu-v2";
            public bool passed, shaderErrorsCheckedAfterEveryDraw;
            public string fixtureSHA256, fixtureSchema, graphicsAPI, runtimeModuleSHA256, failure;
            public int sourceFixtureCount, syntheticWeatherFixtureCount, draws;
            public int exactFloorZChecks, tinyAOChecks;
            public double maxTinyAORelativeError;
            public long maxTinyAOULP;
            public float maxError, tolerance = 5e-6f;
            public string scope = "Production EndfieldFurNormalZBeforeScale/EndfieldFurNormalOcclusion/EndfieldFurWeatherOcclusion, "
                + "with injected already-decoded t20 RGBA versus 216 original DXBC arithmetic expectations and three weather arithmetic controls. "
                + "Source-floored/pre-scale Z at0x24e69595 is bit-exact; tiny positive layer0 AO must remain nonzero within2e-6 relative error and4ULP. Native float readback avoids ReadPixels conversion. "
                + "BumpScale labels describe source fixture independence; the pure AO API has no BumpScale input. "
                + "No Character caller, single-fetch transport, BC7/sRGB/filter/mip, material importer, actual scene/lighting consumer, nonzero-weather producer or original-frame validation.";
            public List<Row> rows = new List<Row>();
        }

        public static void RunBatch()
        {
            try { RunProduction(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }

        public static void RunProduction()
        {
            Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11,
                "Run serially in the original Viewer D3D11 project.");
            string input = Environment.GetEnvironmentVariable("ENDFIELD_FUR_NORMAL_OCCLUSION_FIXTURES");
            if (string.IsNullOrWhiteSpace(input)) input = DefaultInput;
            var data = JsonUtility.FromJson<Document>(File.ReadAllText(input));
            Need(data != null && data.passed && data.schema == "endfield-fur-normal-occlusion-source-v1"
                && data.sourcePS?.sha256 == PSHash && data.nativeEntry == 769 && data.reflectionEntry == 198
                && data.sourceNormalZFloorBits == "0x24e69595"
                && data.fixtureCount == 216 && data.fixtures?.Length == 216 && data.syntheticWeatherFixtures?.Length == 3,
                "Require the original selected PS769 fixture audit; candidate-generated expectations are not accepted.");
            Need(Hash(data.sourcePS.path) == PSHash, "Original PS769 source bytes changed.");
            string runtimeModule = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../../../ZMD_URP/Runtime/Shaders/EndfieldFurNormalOcclusion.hlsl"));
            Need(File.Exists(runtimeModule), "Promote the production Fur normal occlusion module before running this helper.");
            var report = new Report { fixtureSchema = data.schema, fixtureSHA256 = Hash(input),
                graphicsAPI = SystemInfo.graphicsDeviceType.ToString(), sourceFixtureCount = data.fixtures.Length,
                syntheticWeatherFixtureCount = data.syntheticWeatherFixtures.Length,
                runtimeModuleSHA256 = Hash(runtimeModule) };
            var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/FurNormalOcclusion");
            Need(shader != null && shader.isSupported, "Stage the production Fur AO checks shader after runtime promotion.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var target = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var command = new CommandBuffer { name = "Original Fur normal-derived occlusion production functions" };
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSrgb = GL.sRGBWrite;
            var oldTarget = RenderTexture.active;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                GL.sRGBWrite = false;
                ShaderUtil.CompilePass(material, 0, true);
                CheckShader();
                Need(target.Create(), "Cannot create the original Viewer float readback target.");
                foreach (var fixture in data.fixtures)
                {
                    Need(fixture.sampleRGBA?.Length == 4 && fixture.sourceScaledXY?.Length == 2
                        && fixture.sourceWeatherAOBlend == 0, "Invalid original normal/AO fixture.");
                    Need(fixture.requiresExactFloorZBits == (Bits(fixture.expectedNormalZBeforeScale) == 0x24e69595u)
                        && Bits(fixture.expectedNormalZBeforeScale) == ParseBits(fixture.expectedNormalZBits)
                        && Bits(fixture.expectedAO) == ParseBits(fixture.expectedAOBits)
                        && fixture.requiresTinyAORelativeCheck == (fixture.layer == 0 && fixture.expectedAO > 0 && fixture.expectedAO < 1e-20f),
                        "Exact source-floor/tiny-AO fixtures are missing or JSON float transport changed.");
                    Check(fixture, 0, fixture.expectedAO, "source-normal-and-dry-AO / " + fixture.category);
                }
                var steep = data.fixtures.Single(value => value.category == "steep" && value.furAO == 1
                    && value.layer == 0 && value.bumpScale == 2.12f);
                foreach (var weather in data.syntheticWeatherFixtures)
                    Check(steep, weather.sourceWeatherAOBlend, weather.expectedAO, "synthetic-weather-arithmetic");
                report.passed = report.rows.Count == 219 && report.rows.All(row => row.passed)
                    && report.exactFloorZChecks > 0 && report.tinyAOChecks > 0;
                report.shaderErrorsCheckedAfterEveryDraw = true;
                Need(report.passed, "Production Fur AO differs from original source expectations.");
                Debug.Log($"ZMD_FUR_NORMAL_OCCLUSION passed={report.passed} fixtures={data.fixtures.Length} weather={data.syntheticWeatherFixtures.Length} draws={report.draws} maxError={report.maxError:R}");
            }
            catch (Exception error)
            {
                report.failure = error.ToString();
                throw;
            }
            finally
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Output));
                File.WriteAllText(Output, JsonUtility.ToJson(report, true));
                RenderTexture.active = oldTarget;
                GL.sRGBWrite = oldSrgb;
                ShaderUtil.allowAsyncCompilation = oldAsync;
                command.Release();
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(material);
            }

            void Check(Fixture fixture, float weather, float expectedWeatherAO, string category)
            {
                material.SetVector("_ProbeSample", new Vector4(fixture.sampleRGBA[0], fixture.sampleRGBA[1], fixture.sampleRGBA[2], fixture.sampleRGBA[3]));
                material.SetVector("_ProbeParams", new Vector4(fixture.furAO, fixture.layer, weather, 0));
                var expected = new Vector4(fixture.expectedNormalZBeforeScale, fixture.expectedAO, expectedWeatherAO, 1);
                command.Clear();
                command.SetRenderTarget(target);
                command.SetViewport(new Rect(0, 0, Size, Size));
                command.ClearRenderTarget(false, true, Color.magenta);
                command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                Graphics.ExecuteCommandBuffer(command);
                CheckShader();
                var request = AsyncGPUReadback.Request(target, 0);
                request.WaitForCompletion();
                Need(!request.hasError && request.GetData<byte>().Length == Size*Size*16,
                    "Native float Fur normal/AO readback failed.");
                float max = 0;
                var pixels = request.GetData<float>();
                var row = new Row { category = category, bumpScale = fixture.bumpScale, furAO = fixture.furAO,
                    layer = fixture.layer, weatherBlend = weather, expected = expected };
                bool strictPassed = true;
                for (int pixel = 0; pixel < Size*Size; ++pixel)
                    for (int channel = 0; channel < 4; ++channel)
                    {
                        float value = pixels[pixel*4+channel];
                        Need(float.IsFinite(value), "Non-finite Fur normal/AO GPU output.");
                        max = Mathf.Max(max, Mathf.Abs(value - expected[channel]));
                        if (channel == 0 && fixture.requiresExactFloorZBits)
                        {
                            bool equal = Bits(value) == 0x24e69595u;
                            strictPassed &= equal;
                            row.sourceFloorZBitExact &= equal;
                            row.exactFloorZChecks++;
                        }
                        if (fixture.layer == 0 && (channel == 1 || channel == 2)
                            && expected[channel] > 0 && expected[channel] < 1e-20f)
                        {
                            double relative = Math.Abs((double)value-expected[channel])/expected[channel];
                            long ulp = Math.Abs((long)Bits(value)-Bits(expected[channel]));
                            row.maxTinyAORelativeError = Math.Max(row.maxTinyAORelativeError, relative);
                            row.maxTinyAOULP = Math.Max(row.maxTinyAOULP, ulp);
                            strictPassed &= value > 0 && relative <= 2e-6 && ulp <= 4;
                            row.tinyAOChecks++;
                        }
                    }
                int center = (Size*Size/2)*4;
                row.actual = new Vector4(pixels[center], pixels[center+1], pixels[center+2], pixels[center+3]);
                row.maxError = max;
                row.passed = max <= report.tolerance && strictPassed;
                report.draws++;
                report.maxError = Mathf.Max(report.maxError, max);
                report.exactFloorZChecks += row.exactFloorZChecks;
                report.tinyAOChecks += row.tinyAOChecks;
                report.maxTinyAORelativeError = Math.Max(report.maxTinyAORelativeError, row.maxTinyAORelativeError);
                report.maxTinyAOULP = Math.Max(report.maxTinyAOULP, row.maxTinyAOULP);
                report.rows.Add(row);
            }

            void CheckShader()
            {
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    Need(message.severity.ToString() != "Error", message.message);
            }
        }

        static string Hash(string path)
        {
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        static uint Bits(float value) => BitConverter.ToUInt32(BitConverter.GetBytes(value), 0);
        static uint ParseBits(string value) => Convert.ToUInt32(value.Substring(2), 16);
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }
}
