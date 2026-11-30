using System;
using System.Collections.Generic;
using System.IO;
using HoShader.EnvironmentURP.Editor;
using HoShader.SkinStylizedURP.Editor;
using lilToon.URP.Extensions.Shadows;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class HoShadowsMaterialChecks
{
    const int Width = 128;
    const int Height = 96;
    const string Keyword = "_HO_SHADOWS_SCREEN_PREVIEW";
    const float MatchTolerance = .004f;
    static readonly Color Background = new(.017f, .028f, .047f, 1);
    static readonly List<Object> Objects = new();
    static readonly List<RTHandle> Handles = new();

    [Serializable] internal sealed class Report
    {
        public bool passed;
        public string unity, graphics, gpu, error;
        public List<Row> rows = new();
    }

    [Serializable] internal sealed class Row
    {
        public string name;
        public float maxRgb, meanRgb;
        public int differingPixels;
    }

    internal static string Output() => System.Environment.GetEnvironmentVariable("HO_SHADOWS_PILOT_OUTPUT");

    internal static void Require(bool pass, string label)
    {
        if (!pass) throw new InvalidOperationException(label);
    }

    public static void Run()
    {
        string output = Output();
        Require(Application.isBatchMode && Directory.Exists(output) && !File.Exists(Path.Combine(output, "materials-gpu.json")),
            "Run in a disposable batch-mode project with a fresh report directory.");
        var report = new Report { unity = Application.unityVersion, graphics = SystemInfo.graphicsDeviceType.ToString(),
            gpu = SystemInfo.graphicsDeviceName };
        bool previousAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "GPU required.");
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Verify(report);
            report.passed = true;
        }
        catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
        finally
        {
            ShaderUtil.allowAsyncCompilation = previousAsync;
            File.WriteAllText(Path.Combine(output, "materials-gpu.json"), JsonUtility.ToJson(report, true));
        }

        bool bytecodePassed = System.Environment.GetEnvironmentVariable("HO_SHADOWS_PILOT_GPU_ONLY") == "1"
            || HoShadowsMaterialBytecode.Run(output);
        Require(report.passed && bytecodePassed, "See GPU and bytecode reports.");
        Debug.Log("HO_SHADOWS_PILOT_MATERIALS_OK");
    }

    static T Own<T>(T obj) where T : Object
    {
        Objects.Add(obj);
        return obj;
    }

    static void Verify(Report report)
    {
        var renderer = Own(ScriptableObject.CreateInstance<UniversalRendererData>());
        renderer.renderingMode = RenderingMode.Forward;
        var producer = Own(ScriptableObject.CreateInstance<HoShadowsRendererFeature>());
        var publisher = Own(ScriptableObject.CreateInstance<HoShadowsSyntheticFixture>());
        publisher.Producer = producer;
        renderer.rendererFeatures.Add(producer);
        renderer.rendererFeatures.Add(publisher);
        var pipeline = Own(UniversalRenderPipelineAsset.Create(renderer));
        pipeline.msaaSampleCount = 1;
        pipeline.renderScale = 1;
        pipeline.shadowDistance = 16;
        pipeline.shadowCascadeCount = 1;
        var settings = new SerializedObject(pipeline);
        settings.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        settings.FindProperty("m_SoftShadowsSupported").boolValue = true;
        settings.FindProperty("m_MainLightShadowmapResolution").intValue = 256;
        settings.FindProperty("m_SoftShadowQuality").intValue = (int)SoftShadowQuality.High;
        settings.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.Disabled;
        settings.ApplyModifiedPropertiesWithoutUndo();

        var previousGraphics = GraphicsSettings.defaultRenderPipeline;
        var previousQuality = QualitySettings.renderPipeline;
        try
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            var witness = Own(GameObject.CreatePrimitive(PrimitiveType.Quad));
            witness.transform.localScale = new Vector3(4.4f, 3.5f, 1);
            var surface = witness.GetComponent<MeshRenderer>();
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.SetShaderUserValue(0xBEEFFEF1u);

            var cube = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            cube.transform.position = new Vector3(-.6f, .4f, -1.4f);
            cube.transform.localScale = new Vector3(1.1f, 1.5f, .35f);
            var caster = cube.GetComponent<Renderer>();
            caster.sharedMaterial = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            caster.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

            var sun = Own(new GameObject("Pilot main directional light")).AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.19f, .21f, 1));
            sun.shadows = LightShadows.Hard;
            sun.shadowStrength = .73f;
            sun.shadowBias = .015f;
            sun.shadowNormalBias = 0;
            RenderSettings.sun = sun;

            var camera = Own(new GameObject("Pilot camera")).AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -6);
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 2;
            camera.nearClipPlane = .25f;
            camera.farClipPlane = 25;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            camera.allowMSAA = false;

            var white = Texture(TextureFormat.RHalf, new Color(1, 0, 0, 0));
            var native75 = Texture(TextureFormat.RHalf, new Color(.75f, 0, 0, 0));
            var native50 = Texture(TextureFormat.RHalf, new Color(.5f, 0, 0, 0));
            var role = Texture(TextureFormat.RGBAHalf, new Color(.25f, .5f, 254, 241));
            var wrongPart = Texture(TextureFormat.RGBAHalf, new Color(.25f, .5f, 254, 240));
            var wrongGroup = Texture(TextureFormat.RGBAHalf, new Color(.25f, .5f, 253, 241));
            var wrongDepth = Texture(TextureFormat.RFloat, new Color(.222f, 0, 0, 0));
            foreach (bool skin in new[] { true, false })
            {
                string label = skin ? "skin" : "environment";
                Shader shader = Shader.Find(skin ? "Ho/Skin/URP/Stylized" : EnvironmentMaterialUtility.ShaderName);
                Require(shader != null, label + " shader is unavailable.");
                var mat = Own(new Material(shader));
                surface.sharedMaterial = mat;
                mat.SetColor("_BaseColor", new Color(.78f, .54f, .33f, 1));
                Set(mat, "_Cull", 0);
                Set(mat, "_UseShadow", 1);
                Set(mat, "_ReceiveShadows", 1);
                Set(mat, "_ReceiveCastShadows", 1);
                Set(mat, "_ShadowMode", 0);
                Set(mat, "_OutlineEnabled", 0);
                Set(mat, "_UseHoCastShadows", 1);
                Set(mat, "_UseEnvironmentLighting", 0);
                Set(mat, "_SpecularHighlights", 0);
                Set(mat, "_SpecularStrength", 0);
                Set(mat, "_ShadowReceive", 1);
                Set(mat, "_ShadowBorder", .65f);
                Set(mat, "_ShadowBlur", .75f);
                if (mat.HasProperty("_ShadowTint")) mat.SetColor("_ShadowTint", new Color(.11f, .16f, .22f, 1));
                mat.SetColor("_ShadowColor", new Color(.09f, .14f, .22f, 1));
                Sync(mat, skin);

                bool rtOnly = Environment.GetEnvironmentVariable("HO_SHADOWS_PILOT_RT_ONLY") == "1";
                foreach (var shadows in rtOnly ? Array.Empty<LightShadows>() : new[] { LightShadows.Hard, LightShadows.Soft })
                {
                    sun.shadows = shadows;
                    string kind = label + "/" + shadows;
                    var legacy = Render(camera, publisher, mat, false);
                    var native = Render(camera, publisher, mat, true, useNative: true);
                    var unsupported = Render(camera, publisher, mat, true);
                    NativeEq(report, kind + "/native-equivalence", legacy, native);
                    Different(report, kind + "/main-shadow-witness", native, unsupported);
                }

                var only75 = Render(camera, publisher, mat, true, main: native75);
                var only50 = Render(camera, publisher, mat, true, main: native50);
                Different(report, label + "/synthetic-realtime-witness", only75, only50);
                Eq(report, label + "/exact-owner-and-overlay", only50, Render(camera, publisher, mat, true, main: native75, character: role));
                Eq(report, label + "/different-part", only75, Render(camera, publisher, mat, true, main: native75, character: wrongPart));
                Eq(report, label + "/different-group", only75, Render(camera, publisher, mat, true, main: native75, character: wrongGroup));
                var unshadowed = Render(camera, publisher, mat, true, main: white);
                Eq(report, label + "/different-depth", unshadowed, Render(camera, publisher, mat, true, main: native75, character: role, depth: wrongDepth));
                var ray = MakeRayCandidate(new Color(.5f, 1, 254, 241));
                var rayWrongPart = MakeRayCandidate(new Color(.5f, 1, 254, 240));
                var rayInvalid = MakeRayCandidate(new Color(.5f, 0, 254, 241));
                Set(mat, "_HoRPShadowMode", 2);
                Eq(report, label + "/full-rt-replacement", only50, Render(camera, publisher, mat, true, main: native75, ray: ray));
                Eq(report, label + "/full-rt-fallback-owner", only75, Render(camera, publisher, mat, true, main: native75, ray: rayWrongPart));
                Eq(report, label + "/full-rt-fallback-validity", only75, Render(camera, publisher, mat, true, main: native75, ray: rayInvalid));
                Eq(report, label + "/full-rt-fallback-depth", unshadowed, Render(camera, publisher, mat, true, main: native75, depth: wrongDepth, ray: ray));
                Set(mat, "_HoRPShadowMode", 1);
                Eq(report, label + "/main-skips-rt", only75, Render(camera, publisher, mat, true, main: native75, ray: ray));
                if (rtOnly) continue;
                sun.shadows = LightShadows.None;
                Eq(report, label + "/globals-reset", unshadowed, Render(camera, publisher, mat, true, useNative: true));
                sun.shadows = LightShadows.Soft;

                if (skin) Set(mat, "_ShadowMode", 1);
                var artistic75 = Render(camera, publisher, mat, true, main: native75);
                var artistic50 = Render(camera, publisher, mat, true, main: native50);
                Different(report, label + "/artistic-shadow-witness", artistic75, artistic50);
                Eq(report, label + "/artistic-overlay-before-response", artistic50,
                    Render(camera, publisher, mat, true, main: native75, character: role));

                var coverage = Own(new Texture2D(2, 1, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp });
                coverage.SetPixels(new[] { new Color(0, 1, 1, 0), Color.white });
                coverage.Apply(false);
                if (skin) mat.SetFloat("_AlphaSource", 1);
                mat.SetTexture(skin ? "_CoverageMap" : "_BaseMap", coverage);
                Set(mat, "_AlphaClip", 1);
                Set(mat, "_Cutoff", .5f);
                Sync(mat, skin);
                Require(mat.IsKeywordEnabled("_ALPHATEST_ON"), label + " cutout keyword must be active.");
                var clippedLegacyMaterial = Own(new Material(mat));
                var clippedPilotMaterial = Own(new Material(mat));
                try
                {
                    surface.sharedMaterial = clippedPilotMaterial;
                    var startNative = Render(camera, publisher, clippedPilotMaterial, true, useNative: true);
                    var clippedNative = Render(camera, publisher, clippedPilotMaterial, true, useNative: true);
                    surface.sharedMaterial = clippedLegacyMaterial;
                    var startLegacy = Render(camera, publisher, clippedLegacyMaterial, false);
                    var clippedLegacy = Render(camera, publisher, clippedLegacyMaterial, false);
                    Debug.Log($"PILOT_COVERAGE {label} first={Cover(startLegacy)}/{Cover(startNative)} steady={Cover(clippedLegacy)}/{Cover(clippedNative)}");
                    PointWitness(clippedLegacy);
                    PointWitness(clippedNative);
                    NativeEq(report, label + "/cutout-native-equivalence", clippedLegacy, clippedNative);
                    surface.sharedMaterial = clippedPilotMaterial;
                    Eq(report, label + "/cutout-overlay", Render(camera, publisher, clippedPilotMaterial, true, main: native50),
                        Render(camera, publisher, clippedPilotMaterial, true, main: native75, character: role));
                }
                catch (Exception error)
                {
                    report.error += "\n" + error;
                    Debug.LogException(error);
                }
                Require(!ShaderUtil.ShaderHasError(shader), label + " shader import errors.");
            }
            Require(string.IsNullOrEmpty(report.error), report.error);
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = previousGraphics;
            QualitySettings.renderPipeline = previousQuality;
            foreach (var handle in Handles) handle.Release();
            for (int i = Objects.Count - 1; i >= 0; --i) Object.DestroyImmediate(Objects[i]);
        }
    }

    static void Sync(Material mat, bool skin)
    {
        if (skin) SkinMaterialUtility.SyncMaterial(mat);
        else EnvironmentMaterialUtility.SyncMaterial(mat);
    }

    static void Set(Material mat, string property, float value)
    {
        if (mat.HasProperty(property)) mat.SetFloat(property, value);
    }

    static RTHandle Texture(TextureFormat format, Color color)
    {
        var texture = Own(new Texture2D(Width, Height, format, false, true) { filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp });
        var colors = new Color[Width * Height];
        Array.Fill(colors, color);
        texture.SetPixels(colors);
        texture.Apply(false);
        var handle = RTHandles.Alloc(texture);
        Handles.Add(handle);
        return handle;
    }

    static RTHandle MakeRayCandidate(Color color)
    {
        var texture = Own(new Texture2DArray(Width, Height, 1, TextureFormat.RGBAFloat, false, true));
        var pixels = new Color[Width * Height];
        Array.Fill(pixels, color);
        texture.SetPixels(pixels, 0);
        texture.Apply(false);
        var handle = RTHandles.Alloc(texture);
        Handles.Add(handle);
        return handle;
    }

    static Color[] Render(Camera camera, HoShadowsSyntheticFixture publisher, Material mat, bool managed,
        bool useNative = false, RTHandle main = null, RTHandle character = null, RTHandle depth = null, RTHandle ray = null)
    {
        var keyword = new LocalKeyword(mat.shader, Keyword);
        Require(keyword.isValid, "Pilot fragment keyword did not import.");
        mat.SetKeyword(keyword, managed);
        publisher.Producer.SetActive(useNative);
        publisher.MainOverride = main;
        publisher.Character = character;
        publisher.DepthOverride = depth;
        publisher.RayTraced = ray;
        var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var cpu = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true);
        var previousActive = RenderTexture.active;
        try
        {
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            RenderTexture.active = target;
            cpu.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            cpu.Apply(false);
            return cpu.GetPixels();
        }
        finally
        {
            RenderTexture.active = previousActive;
            Object.DestroyImmediate(cpu);
            Object.DestroyImmediate(target);
        }
    }

    static float Delta(Color a, Color b) =>
        Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));

    static Row Compare(Report report, string name, Color[] a, Color[] b)
    {
        var row = new Row { name = name };
        foreach (Color pixel in a)
            Require(float.IsFinite(pixel.r) && float.IsFinite(pixel.g) && float.IsFinite(pixel.b), name + " non-finite pixels.");
        for (int i = 0; i < a.Length; ++i)
        {
            float delta = Delta(a[i], b[i]);
            row.maxRgb = Mathf.Max(row.maxRgb, delta);
            row.meanRgb += delta / a.Length;
            if (delta > MatchTolerance) row.differingPixels++;
        }
        report.rows.Add(row);
        Debug.Log($"PILOT_GPU {name} max={row.maxRgb:F6} mean={row.meanRgb:F6} pixels={row.differingPixels}");
        return row;
    }

    static void Eq(Report report, string name, Color[] a, Color[] b) =>
        Require(Compare(report, name, a, b).maxRgb <= .0002f, name + " unexpectedly differs.");

    static void NativeEq(Report report, string name, Color[] a, Color[] b)
    {
        var row = Compare(report, name, a, b);
        // Native filtering and R16 screen visibility quantize before different artistic curves.
        Require(row.maxRgb <= .006f && row.meanRgb <= .0002f, name + " exceeds readback tolerance.");
    }

    static void Different(Report report, string name, Color[] a, Color[] b)
    {
        var row = Compare(report, name, a, b);
        Require(row.maxRgb > .02f && row.differingPixels > 30, name + " has no visible signal.");
    }

    static void PointWitness(Color[] image)
    {
        // A pixel outside the quad supplies a reference robust to project color-space defaults.
        var background = image[0];
        var left = image[Height / 2 * Width + Width * 3 / 8];
        var right = image[Height / 2 * Width + Width * 5 / 8];
        Require(Mathf.Min(Delta(background, left), Delta(background, right)) < .002f
            && Mathf.Max(Delta(background, left), Delta(background, right)) > .05f,
            "Cutout needs one visible half and one actual hole.");
    }

    static int Cover(Color[] image)
    {
        var background = image[0];
        int count = 0;
        foreach (Color pixel in image)
            if (Delta(background, pixel) > .004f)
                count++;
        return count;
    }
}
