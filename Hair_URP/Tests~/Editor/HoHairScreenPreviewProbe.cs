using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.HairURP.Editor;
using lilToon.URP.Extensions.Shadows;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class HoHairScreenPreviewProbe
{
    const string Preview = "_HO_SHADOWS_SCREEN_PREVIEW";
    const int Size = 192;

    [Serializable] sealed class CompileRow
    {
        public string label, pass;
        public string[] keywords, textures, messages;
        public bool success;
        public int byteCount;
    }
    [Serializable] sealed class PixelRow
    {
        public string label;
        public Color shadow, lit, cutout;
    }
    [Serializable] sealed class Report
    {
        public string unity, api, gpu, error;
        public bool passed;
        public List<CompileRow> compile = new();
        public List<PixelRow> samples = new();
    }

    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("HO_HAIR_SCREEN_OUTPUT");
        string reportName = "hair-screen-preview.json";
        Require(Application.isBatchMode && Directory.Exists(output) && !File.Exists(Path.Combine(output, reportName)),
            "Use an isolated batch project and a fresh output directory.");
        var report = new Report { unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(), gpu = SystemInfo.graphicsDeviceName };
        bool oldAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Shader hair = Shader.Find("Ho/Hair/URP/Hair");
            Require(hair != null, "Hair shader missing");
            VerifyBindings(hair, report, output);
            VerifyPixels(hair, report, output);
            report.passed = true;
        }
        catch (Exception error) { report.error = error.ToString(); throw; }
        finally { ShaderUtil.allowAsyncCompilation = oldAsync; File.WriteAllText(Path.Combine(output, reportName), JsonUtility.ToJson(report, true)); }
        Debug.Log("HO_HAIR_SCREEN_PREVIEW_OK");
    }

    static void VerifyBindings(Shader shader, Report report, string output)
    {
        string[] dense = { "_MAIN_LIGHT_SHADOWS", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS", "_LIGHT_COOKIES", "_LIGHT_LAYERS", "_HO_HAIR_RIM_AVAILABLE" };
        var sub = ShaderUtil.GetShaderData(shader).GetSubshader(0);
        CompileRow Compile(string label, string passName, params string[] extra)
        {
            var pass = Enumerable.Range(0, sub.PassCount).Select(sub.GetPass).First(item => item.Name == passName);
            string[] keywords = dense.Concat(extra).ToArray();
            Debug.Log("Heavy Hair compile " + label);
            var result = pass.CompileVariant(ShaderType.Fragment, keywords, ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, true);
            var row = new CompileRow
            {
                label = label, pass = passName, keywords = keywords,
                success = result.Success && result.ShaderData != null && result.ShaderData.Length > 0,
                byteCount = result.ShaderData?.Length ?? 0,
                textures = result.ResourceBindings?.Select(resource => resource.Name).ToArray() ?? Array.Empty<string>(),
                messages = result.Messages?.Select(message => message.severity + ": " + message.message).ToArray()
            };
            report.compile.Add(row);
            if (row.byteCount != 0) File.WriteAllBytes(Path.Combine(output, label + ".dxbc"), result.ShaderData);
            Require(row.success, "Compile failed " + label + ": " + string.Join(" | ", row.messages ?? Array.Empty<string>()));
            return row;
        }
        bool Atlas(CompileRow r) => r.textures.Contains("_MainLightShadowmapTexture") || r.textures.Contains("_AdditionalLightsShadowmapTexture");
        bool MainScreen(CompileRow r) => r.textures.Contains("_HoShadowsMainVisibility");
        var legacy = Compile("opaque-legacy", "Forward");
        Require(Atlas(legacy) && !MainScreen(legacy), "Legacy opaque must retain native atlases.");
        foreach (var row in new[]
        {
            Compile("opaque-preview", "Forward", Preview),
            Compile("cutout-preview", "Forward", Preview, "_ALPHATEST_ON"),
            Compile("cutout-forward-plus-preview", "Forward", Preview, "_ALPHATEST_ON", "_CLUSTER_LIGHT_LOOP")
        })
            Require(!Atlas(row) && MainScreen(row) && row.textures.Contains("_HoShadowsAdditionalVisibility"), "Screen-only bindings " + row.label);
        var transparent = Compile("transparent-legacy", "Forward", "_SURFACE_TYPE_TRANSPARENT");
        var forcedPreview = Compile("transparent-preview-keyword", "Forward", "_SURFACE_TYPE_TRANSPARENT", Preview);
        Require(Atlas(transparent) && !MainScreen(forcedPreview) && transparent.textures.SequenceEqual(forcedPreview.textures), "Normal transparency must keep its original bindings even with the preview keyword.");
        Require(Atlas(Compile("weighted-oit", "HO_OIT")), "Weighted OIT must retain its original native shadows.");
    }

    static void VerifyPixels(Shader shader, Report report, string output)
    {
        var owned = new List<Object>();
        T Keep<T>(T obj) where T : Object { owned.Add(obj); return obj; }
        var renderer = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
        var feature = Keep(ScriptableObject.CreateInstance<HoShadowsRendererFeature>());
        renderer.renderingMode = RenderingMode.Forward;
        renderer.rendererFeatures.Add(feature);
        var pipeline = Keep(UniversalRenderPipelineAsset.Create(renderer));
        pipeline.shadowDistance = 20;
        pipeline.shadowCascadeCount = 1;
        pipeline.msaaSampleCount = 1;
        var settings = new SerializedObject(pipeline);
        settings.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        settings.FindProperty("m_MainLightShadowmapResolution").intValue = 512;
        settings.ApplyModifiedPropertiesWithoutUndo();
        var oldGraphics = GraphicsSettings.defaultRenderPipeline;
        var oldQuality = QualitySettings.renderPipeline;
        var oldSun = RenderSettings.sun;
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;

        var root = Keep(new GameObject("Hair screen shadows"));
        try
        {
            var material = Keep(new Material(shader));
            var key = new LocalKeyword(shader, Preview);
            Require(key.isValid && !material.IsKeywordEnabled(key) && material.GetFloat("_HoRPShadowMode") == 2f, "Preview remains explicit with Full default.");
            material.SetFloat("_UseShadow", 1);
            material.SetFloat("_ShadowReceive", 1);
            material.SetColor("_ShadowColor", new Color(.05f, .05f, .05f, 1));
            material.SetColor("_Shadow2ndColor", Color.clear);
            material.SetFloat("_UseSpecular", 0);
            material.SetFloat("_UseEnvironmentLighting", 0);
            var alpha = Keep(new Texture2D(4, 1, TextureFormat.RGBA32, false, true));
            alpha.filterMode = FilterMode.Point;
            alpha.wrapMode = TextureWrapMode.Clamp;
            alpha.SetPixels(new[] { Color.white, Color.white, Color.white, new Color(1, 1, 1, 0) });
            alpha.Apply(false);
            material.SetTexture("_BaseMap", alpha);
            var lit = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            MeshRenderer Mesh(PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, ShadowCastingMode casts)
            {
                var obj = GameObject.CreatePrimitive(type);
                obj.transform.SetParent(root.transform, false);
                obj.transform.localPosition = pos;
                obj.transform.localScale = scale;
                var mesh = obj.GetComponent<MeshRenderer>();
                mesh.sharedMaterial = mat;
                mesh.shadowCastingMode = casts;
                return mesh;
            }
            Mesh(PrimitiveType.Quad, Vector3.zero, new Vector3(1.7f, 1.7f, 1), material, ShadowCastingMode.Off)
                .SetShaderUserValue((31u << 8) | 9u);
            Mesh(PrimitiveType.Cube, new Vector3(-.43f, 0, -1.4f), new Vector3(.63f, 1.5f, .28f), lit, ShadowCastingMode.ShadowsOnly);
            var light = new GameObject("Native key light").AddComponent<Light>();
            light.transform.SetParent(root.transform);
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.LookRotation(new Vector3(.07f, 0, 1));
            light.shadows = LightShadows.Hard;
            light.shadowBias = .012f;
            light.shadowNormalBias = 0;
            RenderSettings.sun = light;
            var camera = new GameObject("Hair test camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0, 0, -6);
            camera.orthographic = true;
            camera.orthographicSize = 1;
            camera.farClipPlane = 24;
            camera.enabled = false;
            camera.allowMSAA = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.025f, .025f, .025f, 1);
            PixelRow Capture(string label)
            {
                var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                var image = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
                var previous = RenderTexture.active;
                try
                {
                    var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                    Require(RenderPipeline.SupportsRenderRequest(camera, request), "Offscreen render failed");
                    Debug.Log("Hair screen capture " + label);
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                    image.Apply(false);
                    var row = new PixelRow { label = label, shadow = image.GetPixel(60, 96), lit = image.GetPixel(130, 96), cutout = image.GetPixel(163, 96) };
                    report.samples.Add(row);
                    Debug.Log($"Hair screen {label} shadow={row.shadow} lit={row.lit} cutout={row.cutout}");
                    File.WriteAllBytes(Path.Combine(output, label + ".exr"), image.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
                    return row;
                }
                finally { RenderTexture.active = previous; Object.DestroyImmediate(image); Object.DestroyImmediate(target); }
            }

            HairMaterialUtility.SetSurfaceMode(material, HairMaterialUtility.SurfaceMode.Opaque);
            feature.SetActive(false);
            Capture("opaque-legacy");
            feature.SetActive(true);
            material.SetKeyword(key, true);
            var opaque = Capture("opaque-preview");
            Require(opaque.lit.r - opaque.shadow.r > .1f, "Main shadow must darken the preview variant.");
            HairMaterialUtility.SetSurfaceMode(material, HairMaterialUtility.SurfaceMode.Cutout);
            var cutout = Capture("cutout-preview");
            Require(cutout.lit.r - cutout.shadow.r > .1f && cutout.cutout.r < .06f && opaque.cutout.r > .1f,
                "Cutout preview must retain native cutout coverage and receive opaque screen shadow.");
            feature.SetActive(false);
            var noProduct = Capture("cutout-preview-without-product");
            Require(noProduct.shadow.r - cutout.shadow.r > .1f && Mathf.Abs(noProduct.lit.r - cutout.lit.r) < .01f,
                "Screen preview must remain neutral when there is no product.");
            material.SetKeyword(key, false);
            var oldPath = Capture("cutout-legacy-without-product");
            Require(oldPath.lit.r - oldPath.shadow.r > .1f, "Legacy cutout shadow must not depend on screen provider.");
            Require(!ShaderUtil.ShaderHasError(shader), "Hair shader diagnostics contain errors.");
        }
        finally
        {
            RenderSettings.sun = oldSun;
            GraphicsSettings.defaultRenderPipeline = oldGraphics;
            QualitySettings.renderPipeline = oldQuality;
            for (int i = owned.Count - 1; i >= 0; --i) Object.DestroyImmediate(owned[i]);
        }
    }

    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
