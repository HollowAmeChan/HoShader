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
    /// <summary>Transient mesh through the real Character ForwardLit normal cutpoint.</summary>
    public static class EndfieldFurNormalForwardChecks
    {
        const string MappedSource = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9";
        const string NoMapSource = "0bce34c4e2053e6af71b348647c3129946ccc2fdfd254ccf71153facc7b0e98e";
        const float Tolerance = 2e-6f;

        [Serializable] sealed class Fixture
        {
            public bool mapped;
            public float[] normal, tangent, packed, expected;
            public float scale, frontBackFactor;
        }
        [Serializable] sealed class Document
        {
            public string schema, mappedPS, mappedPS_SHA256, noMapPS, noMapPS_SHA256;
            public bool passed;
            public Fixture[] fixtures;
        }
        [Serializable] sealed class Row
        {
            public int fixtureIndex, checkedPixels;
            public bool mapped, dirtyNoMapControl, passed;
            public float nativeIllumination, appliedBumpScale, maxError, tolerance = Tolerance;
            public Vector4 decodedPacked, actual, expected;
        }
        [Serializable] sealed class Report
        {
            public bool passed, actualFurKeyword, nativeLightingStateEnabled;
            public bool shaderErrorsCheckedAfterEveryDraw = true;
            public string graphicsApi, colorSpace, fixtureSchema, fixtureInputSHA256;
            public string mappedPS_SHA256, noMapPS_SHA256;
            public int sourceFixtureCount, selectedFixtureCount, mappedFixtureCount, noMapFixtureCount;
            public int draws, mappedDraws, noMapDraws, illuminationOffDraws, illuminationOnDraws, checkedPixels;
            public float maxError;
            public string scope = "Actual Character ForwardLit DebugMode=2 with the real _CHARACTER_FUR variant, fixed unit geometric normal (0,0,1), tangent (1,0,0,1), identity object transform and face factor1. Original-instruction CPU f32 fixture normals are encoded as N*.5+.5. Both material native-illumination values0/1 run with a valid native lighting-state gate. Mapped values use already-decoded1x1 RGBAFloat t20 injection; no-map controls retain a dirty normal texture and nonzero scale2.12. This does not establish captured BC7/sRGB sampling, raw nonunit TBN interpolation, arbitrary face factors, source GPU-stage parity, saved character assets or final-frame parity.";
            public List<Row> rows = new List<Row>();
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }

        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Use the original Viewer D3D11 device.");
            Need(QualitySettings.activeColorSpace == ColorSpace.Linear, "Normal fixtures inject already-decoded linear texture values.");
            Need(string.Equals(Path.GetFullPath(Application.dataPath).TrimEnd('/', '\\'),
                Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject/Assets").TrimEnd('/', '\\'),
                StringComparison.OrdinalIgnoreCase), "Run in the sole original Viewer project.");
            string fixturePath = Environment.GetEnvironmentVariable("ENDFIELD_FUR_NORMAL_FIXTURES");
            if (string.IsNullOrWhiteSpace(fixturePath)) fixturePath = "TestResults/ArdeliaFurSource/fur-normal-fixtures.json";
            Document document = JsonUtility.FromJson<Document>(File.ReadAllText(fixturePath));
            Need(document != null && document.passed && document.schema == "endfield-fur-native-normal-source-v1"
                && document.fixtures?.Length == 144 && document.mappedPS_SHA256 == MappedSource
                && document.noMapPS_SHA256 == NoMapSource && Hash(document.mappedPS) == MappedSource
                && Hash(document.noMapPS) == NoMapSource, "Require the hash-locked original mapped/no-map normal fixture set.");
            var selected = new List<int>();
            foreach (var pair in Enumerate(document.fixtures))
            {
                Fixture f = pair.Value;
                if (f != null && Exact(f.normal, 0, 0, 1) && Exact(f.tangent, 1, 0, 0, 1) && f.frontBackFactor == 1)
                {
                    Need(f.packed?.Length == 4 && f.expected?.Length == 3, "Incomplete source normal fixture.");
                    selected.Add(pair.Key);
                }
            }
            Need(selected.Count > 0, "No source fixtures match the actual Forward mesh frame.");

            Shader shader = Shader.Find("HoShader/Endfield/URP/Character");
            Need(shader != null && shader.isSupported, "The production Character shader is unavailable.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var mesh = CreateMesh();
            var white = FloatTexture(1, 1);
            white.SetPixel(0, 0, Color.white); white.Apply(false, false);
            var bump = FloatTexture(1, 1);
            var readback = FloatTexture(16, 16);
            var target = new RenderTexture(16, 16, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            { name = "Transient Fur normal Forward target", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
            var command = new CommandBuffer { name = "Actual Character ForwardLit Fur mapped/no-map normal" };
            var oldVectors = new Dictionary<string, Vector4>();
            var oldFloats = new Dictionary<string, float>();
            var vectors = new Dictionary<string, Vector4>();
            var floats = new Dictionary<string, float>();
            Matrix4x4 oldView = Shader.GetGlobalMatrix("unity_MatrixV");
            Matrix4x4 oldProjection = Shader.GetGlobalMatrix("glstate_matrix_projection");
            RenderTexture oldTarget = RenderTexture.active;
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSrgb = GL.sRGBWrite;
            var report = new Report
            {
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(), colorSpace = QualitySettings.activeColorSpace.ToString(),
                fixtureSchema = document.schema, fixtureInputSHA256 = Hash(fixturePath), sourceFixtureCount = document.fixtures.Length,
                selectedFixtureCount = selected.Count, mappedPS_SHA256 = document.mappedPS_SHA256, noMapPS_SHA256 = document.noMapPS_SHA256
            };
            try
            {
                Need(target.Create(), "RGBAFloat Forward normal target creation failed.");
                ShaderUtil.allowAsyncCompilation = false; GL.sRGBWrite = false;
                ConfigureMaterial();
                int pass = material.FindPass("ForwardLit"); Need(pass >= 0, "ForwardLit pass is missing.");
                report.actualFurKeyword = material.IsKeywordEnabled("_CHARACTER_FUR");
                Need(report.actualFurKeyword, "The real Fur variant must be selected.");
                Vector("_WorldSpaceCameraPos", new Vector4(0, 0, 2, 1));
                Vector("_MainLightPosition", new Vector4(0, 0, 1, 0)); Vector("_MainLightColor", Vector4.one);
                Vector("_EndfieldNativeSurfaceSampling", new Vector4(1, -1, 0, 0));
                Vector("_EndfieldNativeMipBias", Vector4.zero); Vector("_GlobalMipBias", Vector4.zero);
                Vector("_EndfieldExternalFlags", Vector4.zero); Vector("_EndfieldPunctualState", Vector4.zero);
                Vector("_EndfieldPunctualResources", Vector4.zero); Vector("_EndfieldForcedSceneShadow", Vector4.zero);
                Vector("_AdditionalLightsCount", Vector4.zero);
                Vector("_EndfieldIlluminationState", new Vector4(1, 0, 0, 0));
                for (int i = 0; i < 17; i++) Vector("_EndfieldCharacterParams" + i, Vector4.zero);
                Vector("_EndfieldCharacterParams1", new Vector4(0, 0, 0, 1));
                Vector("_EndfieldCharacterParams11", new Vector4(0, 0, 1, 0));
                Vector("_EndfieldCharacterParams12", new Vector4(1, 0, 0, 0));
                Vector("_EndfieldSceneEnvironment0", Vector4.one); Vector("_EndfieldSceneExposure", Vector4.one);
                Vector("_EndfieldSceneAutoIVMain", Vector4.zero);
                Scalar("_EndfieldFurRoleShadowValid", 0); Scalar("_EndfieldIlluminationScreenMaskValid", 0);
                Scalar("_EndfieldHairTShadowInputsValid", 0); Scalar("_EndfieldSecondaryCharacterShadowValid", 0);
                Scalar("_EndfieldCharacterCubemapValid", 0);
                report.nativeLightingStateEnabled = true;
                ShaderUtil.CompilePass(material, pass, true); CheckShader("compile");
                foreach (int index in selected)
                {
                    Fixture fixture = document.fixtures[index];
                    if (fixture.mapped) report.mappedFixtureCount++; else report.noMapFixtureCount++;
                    // The no-map source frame is tested with a deliberately
                    // non-neutral RGBA value and scale2.12, never an absent map.
                    Vector4 packed = fixture.mapped ? V(fixture.packed) : new Vector4(0, 1, 0, .1f);
                    float scale = fixture.mapped ? fixture.scale : 2.12f;
                    bump.SetPixel(0, 0, new Color(packed.x, packed.y, packed.z, packed.w)); bump.Apply(false, false);
                    material.SetFloat("_UseBumpMap", fixture.mapped ? 1 : 0); material.SetFloat("_BumpScale", scale);
                    var expected = new Vector4(fixture.expected[0] * .5f + .5f,
                        fixture.expected[1] * .5f + .5f, fixture.expected[2] * .5f + .5f, 1);
                    foreach (float illumination in new[] { 0f, 1f })
                    {
                        material.SetFloat("_NativeIllumination", illumination);
                        CheckShader("before fixture " + index);
                        command.Clear(); command.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
                        foreach (var pair in vectors) command.SetGlobalVector(pair.Key, pair.Value);
                        foreach (var pair in floats) command.SetGlobalFloat(pair.Key, pair.Value);
                        command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, 16, 16));
                        command.ClearRenderTarget(true, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN), 1);
                        command.DrawMesh(mesh, Matrix4x4.identity, material, 0, pass);
                        Graphics.ExecuteCommandBuffer(command); CheckShader("after fixture " + index);
                        RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, 16, 16), 0, 0); readback.Apply(false, false);
                        Color[] pixels = readback.GetPixels(); float maxError = 0;
                        foreach (Color pixel in pixels)
                            for (int channel = 0; channel < 4; channel++)
                            {
                                Need(float.IsFinite(pixel[channel]), "Nonfinite or uncovered Forward normal pixel at fixture " + index);
                                maxError = Mathf.Max(maxError, Mathf.Abs(pixel[channel] - expected[channel]));
                            }
                        report.rows.Add(new Row { fixtureIndex = index, mapped = fixture.mapped,
                            dirtyNoMapControl = !fixture.mapped, nativeIllumination = illumination, appliedBumpScale = scale,
                            decodedPacked = packed, actual = pixels[8 * 16 + 8], expected = expected, maxError = maxError,
                            checkedPixels = pixels.Length, passed = maxError <= Tolerance });
                        report.maxError = Mathf.Max(report.maxError, maxError); report.draws++; report.checkedPixels += pixels.Length;
                        if (fixture.mapped) report.mappedDraws++; else report.noMapDraws++;
                        if (illumination == 0) report.illuminationOffDraws++; else report.illuminationOnDraws++;
                    }
                }
                report.passed = report.actualFurKeyword && report.nativeLightingStateEnabled && report.mappedFixtureCount > 0
                    && report.noMapFixtureCount > 0 && report.draws == selected.Count * 2
                    && report.illuminationOffDraws == selected.Count && report.illuminationOnDraws == selected.Count
                    && report.rows.TrueForAll(row => row.passed);
                Directory.CreateDirectory("TestResults/ArdeliaFurSource");
                File.WriteAllText("TestResults/ArdeliaFurSource/fur-normal-forward-gpu.json", JsonUtility.ToJson(report, true));
                Debug.Log($"ZMD_FUR_NORMAL_FORWARD passed={report.passed} fixtures={selected.Count} draws={report.draws} maxError={report.maxError:R}");
                Need(report.passed, "Actual Character Forward normal output differs from the original mapped/no-map fixtures.");
            }
            finally
            {
                try
                {
                    command.Clear(); command.SetViewProjectionMatrices(oldView, oldProjection);
                    Graphics.ExecuteCommandBuffer(command);
                }
                finally
                {
                    foreach (var pair in oldVectors) Shader.SetGlobalVector(pair.Key, pair.Value);
                    foreach (var pair in oldFloats) Shader.SetGlobalFloat(pair.Key, pair.Value);
                    ShaderUtil.allowAsyncCompilation = oldAsync; GL.sRGBWrite = oldSrgb; RenderTexture.active = oldTarget;
                    command.Release(); target.Release();
                    Object.DestroyImmediate(target); Object.DestroyImmediate(readback); Object.DestroyImmediate(bump); Object.DestroyImmediate(white);
                    Object.DestroyImmediate(mesh); Object.DestroyImmediate(material);
                }
            }

            void Vector(string name, Vector4 value)
            {
                if (!oldVectors.ContainsKey(name)) oldVectors[name] = Shader.GetGlobalVector(name);
                vectors[name] = value; Shader.SetGlobalVector(name, value);
            }
            void Scalar(string name, float value)
            {
                if (!oldFloats.ContainsKey(name)) oldFloats[name] = Shader.GetGlobalFloat(name);
                floats[name] = value; Shader.SetGlobalFloat(name, value);
            }
            void CheckShader(string context)
            {
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    Need(message.severity.ToString() != "Error", context + ": " + message.file + ":" + message.line + " " + message.message);
            }
            void ConfigureMaterial()
            {
                material.SetTexture("_BaseMap", white); material.SetTexture("_FurDirMap", white);
                material.SetTexture("_FurMap", white); material.SetTexture("_BumpMap", bump); material.SetTexture("_PackedMap", white);
                material.SetVector("_BaseMap_ST", new Vector4(1, 1, 0, 0)); material.SetVector("_FurMap_ST", new Vector4(1, 1, 0, 0));
                foreach (string name in new[] { "_FurNoise", "_FurLengthIntensity", "_FurGravityStrength", "_FurFlowBaseStrength",
                    "_FurTTIntensity", "_FurSharpen", "_FurColorEnable", "_FurDyeEnable", "_FurDirMapEnable", "_FurEdgeFade",
                    "_UsePackedMap", "_UseSpecBumpMap", "_UseDiffRamp", "_UseSpecRamp", "_SkinLutStrength", "_AlphaClip", "_ForwardAlphaClip",
                    "_ReceiveShadows", "_ExternalSelfShadow", "_ExternalScreenRim", "_ExternalHairShadow", "_ExternalGI", "_EnableCharacterVFX",
                    "_Metallic", "_DirectIntensity", "_IndirectIntensity", "_OcclusionStrength", "_ZWrite" }) material.SetFloat(name, 0);
                material.SetFloat("_MaterialType", 1); material.SetFloat("_NormalEncoding", 1); material.SetFloat("_DebugMode", 2);
                material.SetFloat("_UseCharacterFur", 1); material.SetFloat("_Surface", 1); material.SetFloat("_FurAO", 1);
                material.SetFloat("_Roughness", 1); material.SetFloat("_BackFaceNormalFlip", 1); material.SetFloat("_RenderStateMode", 1);
                material.SetFloat("_Cull", (float)CullMode.Off); material.SetFloat("_ZTest", (float)CompareFunction.Always);
                material.SetFloat("_SrcBlend", (float)BlendMode.One); material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                material.SetFloat("_AlphaSrcBlend", (float)BlendMode.One); material.SetFloat("_AlphaDstBlend", (float)BlendMode.Zero);
                material.EnableKeyword("_CHARACTER_FUR"); material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                foreach (string keyword in new[] { "_CHARACTER_FUR_DYE", "_CHARACTER_VFX_SPECIAL", "_CLEARCOAT", "_SILK_STOCKINGS",
                    "_STROKE_ON", "_SPECULAR_LINE", "_EMOTION_MAP", "_HIGHLIGHT_MAP" }) material.DisableKeyword(keyword);
            }
        }

        static Mesh CreateMesh()
        {
            var mesh = new Mesh { name = "Transient Fur normal Forward triangle", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(3, -1, 0), new Vector3(-1, 3, 0) };
            mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
            mesh.tangents = new[] { new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1) };
            mesh.uv = new[] { Vector2.zero, Vector2.zero, Vector2.zero };
            mesh.uv2 = new[] { Vector2.zero, Vector2.zero, Vector2.zero };
            mesh.triangles = new[] { 0, 1, 2 }; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100);
            return mesh;
        }
        static Texture2D FloatTexture(int width, int height) => new Texture2D(width, height, TextureFormat.RGBAFloat, false, true)
        { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        static Vector4 V(float[] values) => new Vector4(values[0], values[1], values[2], values.Length > 3 ? values[3] : 0);
        static bool Exact(float[] actual, params float[] expected)
        {
            if (actual == null || actual.Length != expected.Length) return false;
            for (int i = 0; i < actual.Length; i++) if (actual[i] != expected[i]) return false;
            return true;
        }
        static IEnumerable<KeyValuePair<int, Fixture>> Enumerate(Fixture[] fixtures)
        {
            for (int i = 0; i < fixtures.Length; i++) yield return new KeyValuePair<int, Fixture>(i, fixtures[i]);
        }
        static string Hash(string path)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }
}
