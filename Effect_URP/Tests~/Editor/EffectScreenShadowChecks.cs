using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HoShader.EffectURP.Editor;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class EffectScreenShadowChecks
{
    private const int Width = 128, Height = 96;
    private const string SurfaceKeyword = "_EFFECT_SCREEN_SHADOW_SURFACE";

    [Serializable] private sealed class Report
    {
        public string unity, device, provider, error;
        public bool passed;
        public List<Pixels> images = new();
        public List<Compiled> variants = new();
    }

    [Serializable] private sealed class Pixels
    {
        public string name;
        public float maxRgbError, meanRgbError;
        public int changedPixels, coverage, comparedCoverage;
    }

    [Serializable] private sealed class Compiled
    {
        public string name, pass;
        public int bytes;
        public string[] keywords, bindings;
    }

    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("HO_EFFECT_SCREEN_SHADOW_OUTPUT");
        Require(Application.isBatchMode && Directory.Exists(output), "Use an isolated batch project and an existing output folder.");
        var report = new Report { unity = Application.unityVersion, device = SystemInfo.graphicsDeviceType.ToString() };
        bool oldAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "GPU required.");
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Shader shader = Shader.Find(EffectMaterialUtility.ShaderName);
            Require(shader != null, "Effect shader is unavailable.");
            bool managedProvider = HasScreenShadowAbi();
            report.provider = managedProvider ? "HoURP" : "Stock URP";
            Compile(shader, output, report, managedProvider);
            CheckImages(shader, report, managedProvider);
            report.passed = true;
        }
        catch (Exception error) { report.error = error.ToString(); throw; }
        finally
        {
            ShaderUtil.allowAsyncCompilation = oldAsync;
            File.WriteAllText(Path.Combine(output, "effect-screen-shadow.json"), JsonUtility.ToJson(report, true));
        }
        Debug.Log("HO_EFFECT_SCREEN_SHADOW_OK");
    }

    private static bool HasScreenShadowAbi()
    {
        const string coreAsset = "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl";
        var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(coreAsset);
        Require(package != null, "Cannot locate the installed URP package.");
        string coreSource = File.ReadAllText(Path.Combine(package.resolvedPath, "ShaderLibrary", "Core.hlsl"));
        return Regex.IsMatch(coreSource, @"(?m)^\s*#\s*define\s+HO_URP_SCREEN_SHADOW_ABI\s+1\b");
    }

    private static void Compile(Shader shader, string output, Report report, bool managedProvider)
    {
        var subshader = ShaderUtil.GetShaderData(shader).GetSubshader(0);
        string[] lights = { "_MAIN_LIGHT_SHADOWS", "_SHADOWS_SOFT_HIGH", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS" };
        foreach (var entry in new[]
        {
            ("ineligible", "FORWARD", Array.Empty<string>(), false),
            ("eligible", "FORWARD", new[] { SurfaceKeyword }, managedProvider),
            ("outline", "OUTLINE", Array.Empty<string>(), false)
        })
        {
            var pass = Enumerable.Range(0, subshader.PassCount).Select(subshader.GetPass).Single(pass => pass.Name == entry.Item2);
            var keywords = lights.Concat(entry.Item3).ToArray();
            var result = pass.CompileVariant(ShaderType.Fragment, keywords, ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, true);
            Require(result.Success && result.ShaderData?.Length > 0, entry.Item1 + " failed compilation.");
            File.WriteAllBytes(Path.Combine(output, entry.Item1 + ".dxbc"), result.ShaderData);
            var row = new Compiled { name = entry.Item1, pass = entry.Item2, keywords = keywords, bytes = result.ShaderData.Length,
                bindings = result.ResourceBindings.Select(binding => $"{binding.Kind}:{binding.Index}:{binding.Name}").ToArray() };
            report.variants.Add(row);
            bool Has(string name) => row.bindings.Any(binding => binding.EndsWith(":" + name, StringComparison.Ordinal));
            Require(Has("_MainLightShadowmapTexture") != entry.Item4, entry.Item1 + " main atlas binding.");
            if (entry.Item2 == "FORWARD")
                Require(Has("_AdditionalLightsShadowmapTexture") != entry.Item4, entry.Item1 + " additional atlas binding.");
            Require(Has("_HoShadowsMainVisibility") == entry.Item4 && Has("_HoShadowsAdditionalVisibility") == entry.Item4,
                entry.Item1 + " screen bindings.");
            Debug.Log($"EFFECT_SCREEN_DXBC {row.name}: {row.bytes} bytes");
        }
    }

    private static void CheckImages(Shader shader, Report report, bool managedProvider)
    {
        var oldPipeline = GraphicsSettings.defaultRenderPipeline;
        var oldQuality = QualitySettings.renderPipeline;
        var oldSun = RenderSettings.sun;
        var objects = new List<Object>();
        T Own<T>(T value) where T : Object { objects.Add(value); return value; }
        try
        {
            var renderer = Own(ScriptableObject.CreateInstance<UniversalRendererData>());
            renderer.renderingMode = RenderingMode.Forward;
            if (managedProvider)
            {
                var type = Type.GetType("HoUrpExtension.Shadows.HoShadowsRendererFeature, HoUrpExtension.Runtime");
                Require(type != null, "Install Extensions to supply the HoURP screen shadow producer.");
                renderer.rendererFeatures.Add(Own((ScriptableRendererFeature)ScriptableObject.CreateInstance(type)));
                var profile = Own(ScriptableObject.CreateInstance<VolumeProfile>());
                var volume = Own(new GameObject("Ho Shadows controls")).AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;
                var component = profile.Add(Type.GetType("HoUrpExtension.Shadows.HoShadowsVolume, HoUrpExtension.Runtime", true), false);
                foreach (var key in new[] { "enable", "regularShadows" })
                    ((BoolParameter)component.GetType().GetField(key).GetValue(component)).Override(true);
            }
            var pipeline = Own(UniversalRenderPipelineAsset.Create(renderer));
            pipeline.msaaSampleCount = 1;
            pipeline.shadowDistance = 16;
            pipeline.shadowCascadeCount = 1;
            var settings = new SerializedObject(pipeline);
            settings.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            settings.FindProperty("m_MainLightShadowmapResolution").intValue = 256;
            settings.FindProperty("m_SoftShadowsSupported").boolValue = true;
            settings.FindProperty("m_SoftShadowQuality").intValue = (int)SoftShadowQuality.High;
            settings.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
            settings.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            settings.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;

            var material = Own(new Material(shader));
            Require(material.GetFloat("_HoRPShadowMode") == 2, "Full shadow scope default.");
            material.SetColor("_Color", new Color(.72f, .55f, .4f));
            material.SetFloat("_UseShadow", 1);
            material.SetFloat("_ShadowReceive", 1);
            material.SetFloat("_ShadowBlur", .45f);
            material.SetColor("_ShadowColor", new Color(.12f, .16f, .20f, 1));
            material.SetColor("_Shadow2ndColor", Color.clear);
            material.SetFloat("_EnableOutline", 0);
            material.SetFloat("_Cull", 0);
            var receiver = Own(GameObject.CreatePrimitive(PrimitiveType.Quad));
            receiver.transform.localScale = new Vector3(4.4f, 3.5f, 1);
            var mesh = receiver.GetComponent<MeshRenderer>();
            mesh.sharedMaterial = material;
            mesh.shadowCastingMode = ShadowCastingMode.Off;
            var cube = Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
            cube.transform.position = new Vector3(.65f, .1f, -1.4f);
            cube.transform.localScale = new Vector3(1.08f, 1.15f, .35f);
            var caster = cube.GetComponent<MeshRenderer>();
            caster.sharedMaterial = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            caster.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

            var camera = Own(new GameObject("Effect Screen Shadow Witness")).AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 2;
            camera.transform.position = new Vector3(0, 0, -6);
            camera.nearClipPlane = .25f;
            camera.farClipPlane = 25;
            camera.backgroundColor = new Color(.023f, .04f, .08f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowMSAA = false;
            var target = Own(new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear));
            var cpu = Own(new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true));
            var sun = Own(new GameObject("Directional")).AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.19f, .21f, 1));
            sun.shadowStrength = .71f;
            sun.shadowBias = .015f;
            sun.shadowNormalBias = 0;
            sun.shadows = LightShadows.Hard;
            RenderSettings.sun = sun;

            var hard = CheckPair("opaque-hard", 0, true);
            sun.shadows = LightShadows.None;
            Require(Compare(report, "directional-shadow-witness", hard, Render()).changedPixels > 40,
                "The directional shadow must affect the material.");
            sun.shadows = LightShadows.Soft;
            CheckPair("opaque-pcf", 0, true);
            var cut = Own(new Texture2D(2, 1, TextureFormat.RGBA32, false, true)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
            cut.SetPixels(new[] { new Color(1, 1, 1, 0), Color.white });
            cut.Apply(false);
            material.SetTexture("_MainTex", cut);
            CheckPair("cutout-pcf", 1, true);
            CheckPair("transparent-native", 2, false);

            material.SetTexture("_MainTex", Texture2D.whiteTexture);
            sun.enabled = false;
            RenderSettings.sun = null;
            var spot = Own(new GameObject("Spot shadow witness")).AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.transform.position = new Vector3(.72f, .23f, -4);
            spot.range = 10;
            spot.spotAngle = 75;
            spot.intensity = 3;
            spot.shadowStrength = .65f;
            spot.shadowBias = .015f;
            spot.shadowNormalBias = 0;
            spot.shadows = LightShadows.Hard;
            var spotFull = CheckPair("opaque-full-spot", 0, true);
            material.SetFloat("_HoRPShadowMode", 1);
            var spotMain = Render();
            spot.shadows = LightShadows.None;
            var noSpotSource = Render();
            Require(Compare(report, "spot-full-shadow-witness", spotFull, noSpotSource).changedPixels > 40,
                "Full receives the native Spot shadow.");
            var scope = Compare(report, "spot-main-scope", spotMain, managedProvider ? noSpotSource : spotFull);
            Require(scope.maxRgbError <= .002f,
                managedProvider ? "Main omits the realtime Spot shadow." : "Stock URP retains native spot shadows in both scopes.");

            Color[] CheckPair(string name, int mode, bool eligible)
            {
                EffectMaterialUtility.ApplyRenderMode(material, mode);
                Render(); // Let culling observe the new render queue and coverage mode.
                var surface = new LocalKeyword(shader, SurfaceKeyword);
                int queue = material.renderQueue;
                float depthWrite = material.GetFloat("_ZWrite");
                material.SetKeyword(surface, false);
                var native = Render();
                EffectMaterialUtility.SyncScreenShadowSurface(material);
                Require(material.IsKeywordEnabled(surface) == eligible, name + " screen surface eligibility.");
                Require(material.renderQueue == queue && material.GetFloat("_ZWrite") == depthWrite, name + " unchanged render state.");
                var classified = Render();
                var row = Compare(report, name, native, classified);
                Require(row.maxRgbError <= .009f && row.meanRgbError <= .001f, name + " visual parity.");
                if (mode == 1)
                    Require(row.coverage > 1200 && row.coverage < 7000 && row.coverage == row.comparedCoverage,
                        "Both cutout paths must retain the same partial coverage.");
                if (mode == 2)
                    Require(row.maxRgbError == 0, "Transparent uses the native branch.");
                return classified;
            }

            Color[] Render()
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = target;
                    cpu.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    cpu.Apply(false);
                    return cpu.GetPixels();
                }
                finally { RenderTexture.active = previous; }
            }
        }
        finally
        {
            RenderSettings.sun = oldSun;
            GraphicsSettings.defaultRenderPipeline = oldPipeline;
            QualitySettings.renderPipeline = oldQuality;
            for (int i = objects.Count - 1; i >= 0; i--) Object.DestroyImmediate(objects[i]);
        }
    }

    private static Pixels Compare(Report report, string name, Color[] left, Color[] right)
    {
        static float Delta(Color a, Color b) =>
            Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
        var row = new Pixels { name = name };
        report.images.Add(row);
        for (int i = 0; i < left.Length; i++)
        {
            float value = Delta(left[i], right[i]);
            row.maxRgbError = Mathf.Max(row.maxRgbError, value);
            row.meanRgbError += value / left.Length;
            if (value > .02f) row.changedPixels++;
            if (Delta(left[0], left[i]) > .006f) row.coverage++;
            if (Delta(right[0], right[i]) > .006f) row.comparedCoverage++;
        }
        Debug.Log($"EFFECT_SCREEN_RGB {name} max={row.maxRgbError:F6}, mean={row.meanRgbError:F6}, signal={row.changedPixels}, coverage={row.coverage}/{row.comparedCoverage}");
        return row;
    }

    private static void Require(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }
}
