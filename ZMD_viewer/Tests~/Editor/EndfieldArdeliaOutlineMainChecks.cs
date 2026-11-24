#pragma warning disable CS0649 // Deserialized fixture DTOs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Source-HEX expectations against production Ardelia Main only.
    /// Synchronous; no editor exit, scene load/save, render camera or UI.</summary>
    public static class EndfieldArdeliaOutlineMainChecks
    {
        const string PS = "ba531aa9a0bfb47310fa1a1ab793d6aa0381fdf39da7cbcc666cecca91739cbf";
        const string DefaultInput = "TestResults/ArdeliaFurSource/outline-main-original-fixtures.json";
        const string Output = "TestResults/ArdeliaFurSource/outline-main-production-gpu.json";
        const float Tolerance = 3e-6f;
        [Serializable] sealed class Evidence { public string path, sha256; }
        [Serializable] sealed class Program { public string runtimeHash; public Evidence source; }
        [Serializable] sealed class Scene
        {
            public float[] directionalDirection, directionalColor, directionalCustomData1, directionalCustomData2;
            public float[] environmentGlobalParams0, exposureWithMiscParams;
            public float directionalShadowStrength;
        }
        [Serializable] sealed class Expected
        {
            public float[] nativeDiffuse, nativeShadow, selectedDirection, selectedColor, shadowTint;
            public float selectedIntensity, environmentIntensity, roleG, castShadow, viewGate, rampU;
            public float[] gates, diffuseColor, radiance, diffuse, premultiplied, composed;
            public float alphaFactor, luminance, excess;
        }
        [Serializable] sealed class Fixture
        {
            public string name, inputScope;
            public float[] cpFlat, materialNormal, paletteRadial, rawInterpolatedVSNormal, normalizedBiasNormal;
            public float[] view, cameraBackward, prelight, decodedRD;
            public float sourceShadowBrightness, sourceShadowSaturation, sourceAlphaFlag, opaqueRoleG, opaqueSceneR;
            public Scene scene;
            public Expected expected;
        }
        [Serializable] sealed class Document
        { public string schema; public bool passed; public int fixtureCount; public Program pixelProgram; public Fixture[] fixtures; }
        [Serializable] sealed class Row
        { public string name, phase, inputScope; public Vector4 expected, actual; public float maxError; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-ardelia-outline-main-production-gpu-v1";
            public string scope = "Actual Runtime EndfieldOutlineArdeliaLighting Main API versus original opaque Hair01 "
                + "Outline94 native526/ref455 HEX instruction cutpoints. Captured CB packet plus labeled counterfactual "
                + "controls use injected material normal, opaque G/R, prelight and RD. The light/probe/view normal is "
                + "distinct from palette radial and raw VS/bias normals. Includes non-LUT shadow, raw opaque G, "
                + "R-only strength/CP1.z, one RD query, main diffuse/radiance, alpha and Main-composition MAD outputs. "
                + "Readiness tests are API guards; no real carrier/normal/RG/texture producer is claimed. "
                + "No source sampling/skinning, current camera, punctual/Spot, independent Rim, AutoIV, fog, "
                + "actual scene installation, complete Outline PS or final-image parity.";
            public bool passed, shaderErrorsCheckedAfterEveryDraw;
            public string graphicsAPI, fixtureSchema, fixtureSHA256, productionModuleSHA256, error;
            public int fixtureCount, draws, expectedDraws;
            public float maximumError, tolerance = Tolerance;
            public List<Row> rows = new List<Row>();
        }
        static readonly string[] Phases = { "non-LUT material diffuse / opaque G", "source shadow / scene cast",
            "main direction / intensity", "main color / environment intensity", "environment tint / material view gate",
            "direct fallback lift / material-normal RD query", "resolved diffuse / alpha factor", "radiance / RD row",
            "main diffuse / premultiply luminance", "premultiplied / luma excess", "source Main composition / readiness" };

        public static void RunProduction()
        {
            var report = new Report { graphicsAPI = SystemInfo.graphicsDeviceType.ToString() };
            Material material = null;
            RenderTexture target = null;
            CommandBuffer command = null;
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSrgb = GL.sRGBWrite;
            var oldTarget = RenderTexture.active;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Run serially in the sole original Viewer on D3D11.");
                string input = Environment.GetEnvironmentVariable("ENDFIELD_ARDELIA_OUTLINE_MAIN_FIXTURES");
                if (string.IsNullOrWhiteSpace(input)) input = DefaultInput;
                var data = JsonConvert.DeserializeObject<Document>(File.ReadAllText(input));
                Need(data != null && data.passed && data.schema == "endfield-ardelia-outline-main-original-v1"
                    && data.pixelProgram?.runtimeHash == "75576a00d3d97fdf" && data.pixelProgram.source?.sha256 == PS
                    && data.fixtureCount == 29 && data.fixtures?.Length == data.fixtureCount,
                    "Require the independently generated original Ardelia Main source fixture set: cwd="+Directory.GetCurrentDirectory()
                    +" schema="+data?.schema+" passed="+data?.passed+" runtime="+data?.pixelProgram?.runtimeHash
                    +" sha="+data?.pixelProgram?.source?.sha256+" count="+data?.fixtureCount+" rows="+data?.fixtures?.Length);
                Need(Hash(data.pixelProgram.source.path) == PS, "Original Outline94 DXBC bytes changed.");
                report.fixtureSchema = data.schema;
                report.fixtureSHA256 = Hash(input);
                report.fixtureCount = data.fixtureCount;
                report.expectedDraws = data.fixtureCount*11+7;
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(
                    "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineArdeliaLighting.hlsl");
                Need(package != null, "The promoted Ardelia Main runtime module is unavailable.");
                string runtime = Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldOutlineArdeliaLighting.hlsl");
                report.productionModuleSHA256 = Hash(runtime);
                var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/ArdeliaOutlineMain");
                Need(shader != null && shader.isSupported, "Stage the Ardelia Main checks shader after runtime promotion.");
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                ShaderUtil.allowAsyncCompilation = false;
                GL.sRGBWrite = false;
                ShaderUtil.CompilePass(material, 0, true);
                CheckShader(shader);
                target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                    { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1 };
                Need(target.Create(), "Cannot allocate an Ardelia Main float diagnostic target.");
                command = new CommandBuffer { name = "Original Ardelia opaque Outline Main cutpoints" };
                foreach (var fixture in data.fixtures)
                {
                    Configure(fixture);
                    material.SetFloat("_NegativeMode", 0);
                    var expected = fixture.expected;
                    var outputs = new[] {
                        V(expected.nativeDiffuse, expected.roleG), V(expected.nativeShadow, expected.castShadow),
                        V(expected.selectedDirection, expected.selectedIntensity), V(expected.selectedColor, expected.environmentIntensity),
                        V(expected.shadowTint, expected.viewGate), V(expected.gates, expected.rampU),
                        V(expected.diffuseColor, expected.alphaFactor), V(expected.radiance, .5f),
                        V(expected.diffuse, expected.luminance), V(expected.premultiplied, expected.excess), V(expected.composed, 1) };
                    for (int phase = 0; phase < outputs.Length; ++phase)
                    {
                        material.SetFloat("_ProbeMode", phase);
                        Check(fixture.name, Phases[phase], fixture.inputScope, outputs[phase]);
                    }
                }
                Configure(data.fixtures[0]);
                material.SetFloat("_ProbeMode", 10);
                string[] missing = { "carrier", "material normal", "view", "opaque role G", "scene R", "CustomTint branch", "CP8zero branch" };
                for (int index = 0; index < missing.Length; ++index)
                {
                    material.SetFloat("_NegativeMode", index+1);
                    Check("missing-"+missing[index], "Main input/selected-branch guard", "API guard, not source geometry", Vector4.zero);
                }
                Need(report.draws == report.expectedDraws, "Not every Ardelia Main source cutpoint was drawn.");
                report.passed = true;
                report.shaderErrorsCheckedAfterEveryDraw = true;
                Debug.Log("ZMD_ARDELIA_OUTLINE_MAIN_PRODUCTION_PASS draws=" + report.draws + " max=" + report.maximumError.ToString("R"));

                void Configure(Fixture fixture)
                {
                    Need(fixture.cpFlat?.Length == 68, "Expected CP0..16 source vectors.");
                    for (int row = 0; row < 17; ++row)
                        material.SetVector("_CP"+row, new Vector4(fixture.cpFlat[row*4], fixture.cpFlat[row*4+1], fixture.cpFlat[row*4+2], fixture.cpFlat[row*4+3]));
                    Set("_DirectionalDirection", fixture.scene.directionalDirection);
                    Set("_DirectionalColor", fixture.scene.directionalColor);
                    Set("_Custom1", fixture.scene.directionalCustomData1);
                    Set("_Custom2", fixture.scene.directionalCustomData2);
                    Set("_Environment0", fixture.scene.environmentGlobalParams0);
                    Set("_Exposure", fixture.scene.exposureWithMiscParams);
                    Set("_MaterialNormal", fixture.materialNormal);
                    Set("_Radial", fixture.paletteRadial);
                    Set("_RawVSNormal", fixture.rawInterpolatedVSNormal);
                    Set("_BiasNormal", fixture.normalizedBiasNormal);
                    Set("_View", fixture.view);
                    Set("_CameraBackward", fixture.cameraBackward);
                    Set("_Prelight", fixture.prelight);
                    Set("_DecodedRD", fixture.decodedRD);
                    material.SetFloat("_ShadowBrightness", fixture.sourceShadowBrightness);
                    material.SetFloat("_ShadowSaturation", fixture.sourceShadowSaturation);
                    material.SetFloat("_ShadowStrength", fixture.scene.directionalShadowStrength);
                    material.SetFloat("_OpaqueRoleG", fixture.opaqueRoleG);
                    material.SetFloat("_OpaqueSceneR", fixture.opaqueSceneR);
                    material.SetFloat("_AlphaFlag", fixture.sourceAlphaFlag);
                }
                void Set(string name, float[] value) => material.SetVector(name, V(value));
                void Check(string name, string phase, string scope, Vector4 expected)
                {
                    command.Clear();
                    command.SetRenderTarget(target);
                    command.SetViewport(new Rect(0, 0, 1, 1));
                    command.ClearRenderTarget(false, true, Color.magenta);
                    command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                    Graphics.ExecuteCommandBuffer(command);
                    CheckShader(shader);
                    var request = AsyncGPUReadback.Request(target, 0);
                    request.WaitForCompletion();
                    Need(!request.hasError && request.GetData<byte>().Length == 16, "Native RGBAFloat Ardelia Main readback failed.");
                    var values = request.GetData<float>();
                    var actual = new Vector4(values[0], values[1], values[2], values[3]);
                    float max = 0;
                    for (int channel = 0; channel < 4; ++channel)
                    {
                        Need(float.IsFinite(actual[channel]), "Nonfinite Ardelia Main output: "+name+" / "+phase);
                        max = Mathf.Max(max, Mathf.Abs(actual[channel]-expected[channel]));
                    }
                    report.rows.Add(new Row { name = name, phase = phase, inputScope = scope, expected = expected, actual = actual, maxError = max });
                    report.draws++;
                    report.maximumError = Mathf.Max(report.maximumError, max);
                    Need(max <= Tolerance, "Ardelia Main differs from original instructions: "+name+" / "+phase+" max="+max.ToString("R"));
                }
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                GL.sRGBWrite = oldSrgb;
                RenderTexture.active = oldTarget;
                command?.Release();
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(Output));
                File.WriteAllText(Output, SerializeReport(report));
            }
        }

        static Vector4 V(float[] value, float alpha = 0)
        {
            Need(value != null && value.Length >= 3, "Missing original vector cutpoint.");
            return new Vector4(value[0], value[1], value[2], value.Length >= 4 ? value[3] : alpha);
        }
        static string Hash(string path)
        {
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        static void CheckShader(Shader shader)
        {
            var errors = ShaderUtil.GetShaderMessages(shader).Where(message => message.severity.ToString() == "Error");
            Need(!errors.Any(), string.Join("\n", errors.Select(message => message.message)));
        }
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
        sealed class FieldsOnlyResolver : DefaultContractResolver
        {
            protected override List<MemberInfo> GetSerializableMembers(Type type)
                => type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();
        }
        static string SerializeReport(object value)=>JsonConvert.SerializeObject(value,Formatting.Indented,
            new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()});

    }
}
