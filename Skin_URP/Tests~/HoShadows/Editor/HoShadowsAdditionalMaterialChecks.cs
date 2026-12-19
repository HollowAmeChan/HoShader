using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HoUrpExtension.Shadows;
using Object = UnityEngine.Object;

public static class HoShadowsAdditionalMaterialChecks
{
    private const int Width = 160, Height = 112;
    private static readonly string[] Shaders =
    {
        "Ho/Skin/URP/Stylized", "Ho/Skin/URP/Eye", "Ho/Cloth/URP/Cloth", "Ho/Environment/URP/Lit"
    };

    [Serializable] private sealed class Witness
    {
        public string shader, mode;
        public float neutralMax, neutralMean, mainUnshadowedMax, fullSpotBlue, fullSpotRed, mainSpotMax;
    }

    [Serializable] private sealed class Report
    {
        public string unity, graphics, error;
        public bool passed;
        public List<Witness> cases = new();
    }

    public static void Run()
    {
        string folder = Environment.GetEnvironmentVariable("HO_SHADOWS_ADDITIONAL_MATERIAL_OUTPUT");
        Require(Directory.Exists(folder), "Create a fresh output directory for the fixture.");
        string reportPath = Path.Combine(folder, "additional-material-report.json");
        Require(!File.Exists(reportPath), "Output already contains a report.");
        var report = new Report { unity = Application.unityVersion, graphics = SystemInfo.graphicsDeviceType.ToString() };
        var async = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "Graphics device required.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Verify(report, RenderingMode.Forward);
            Verify(report, RenderingMode.ForwardPlus);
            report.passed = true;
        }
        catch (Exception exception)
        {
            report.error = exception.ToString();
            throw;
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = async;
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
        }
        Debug.Log("HO_SHADOWS_ADDITIONAL_MATERIAL_OK");
    }

    private static void Verify(Report report, RenderingMode mode)
    {
        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        var feature = ScriptableObject.CreateInstance<HoShadowsRendererFeature>();
        renderer.renderingMode = mode;
        renderer.rendererFeatures.Add(feature);
        var pipeline = UniversalRenderPipelineAsset.Create(renderer);
        pipeline.msaaSampleCount = 1;
        pipeline.renderScale = 1;
        pipeline.shadowDistance = 20;
        var options = new SerializedObject(pipeline);
        options.FindProperty("m_MainLightShadowsSupported").boolValue = false;
        options.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
        options.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        options.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 1024;
        options.ApplyModifiedPropertiesWithoutUndo();

        var graphics = GraphicsSettings.defaultRenderPipeline;
        var quality = QualitySettings.renderPipeline;
        var sun = RenderSettings.sun;
        var root = new GameObject("Main and Full material witnesses");
        var shadowProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        var shadowVolume = root.AddComponent<Volume>();
        shadowVolume.isGlobal = true;
        shadowVolume.sharedProfile = shadowProfile;
        var switches = shadowProfile.Add<HoShadowsVolume>();
        switches.enable.Override(true);
        switches.regularShadows.Override(true);
        var casterMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var cpu = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true);
        string filter = Environment.GetEnvironmentVariable("HO_SHADOWS_ADDITIONAL_MATERIAL_FILTER");
        try
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            RenderSettings.sun = null;
            var receiver = Primitive(root.transform, PrimitiveType.Quad, Vector3.zero, new Vector3(12, 12, 1), ShadowCastingMode.Off);
            foreach (float x in new[] { -.9f, .9f })
            {
                var caster = Primitive(root.transform, PrimitiveType.Cube, new Vector3(x, 0, -1.3f),
                    new Vector3(.48f, 1.25f, .22f), ShadowCastingMode.ShadowsOnly);
                caster.sharedMaterial = casterMaterial;
            }
            var point = MakeLight(root.transform, LightType.Point, new Vector3(-1.5f, 0, -3.7f), Color.red);
            var spot = MakeLight(root.transform, LightType.Spot, new Vector3(1.5f, 0, -3.7f), Color.blue);

            var camera = new GameObject("Material camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0, 0, -7);
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1.8f;
            camera.nearClipPlane = .25f;
            camera.farClipPlane = 24;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowMSAA = false;
            camera.allowHDR = true;

            int exercised = 0;
            foreach (string name in Shaders)
            {
                if (!string.IsNullOrWhiteSpace(filter) && !Array.Exists(filter.Split(','),
                    keyword => name.IndexOf(keyword.Trim(), StringComparison.OrdinalIgnoreCase) >= 0))
                    continue;
                exercised++;
                Shader shader = Shader.Find(name);
                Require(shader != null, "Missing shader " + name);
                var main = MakeMaterial(shader, false);
                var full = MakeMaterial(shader, true);
                try
                {
                    receiver.sharedMaterial = full;
                    switches.regularShadows.Override(false);
                    var disabled = Render(camera, target, cpu);
                    switches.regularShadows.Override(true);
                    receiver.sharedMaterial = full;
                    var fullBoth = Render(camera, target, cpu);
                    receiver.sharedMaterial = main;
                    var mainBoth = Render(camera, target, cpu);

                    spot.shadows = LightShadows.None;
                    var mainSpotOff = Render(camera, target, cpu);
                    receiver.sharedMaterial = full;
                    var fullSpotOff = Render(camera, target, cpu);

                    point.shadows = LightShadows.None;
                    receiver.sharedMaterial = full;
                    var unshadowed = Render(camera, target, cpu);

                    var row = new Witness { shader = name, mode = mode.ToString() };
                    Measure(disabled, unshadowed, out row.neutralMax, out row.neutralMean);
                    Measure(unshadowed, mainBoth, out row.mainUnshadowedMax, out _);
                    Measure(mainBoth, mainSpotOff, out row.mainSpotMax, out _);
                    for (int i = 0; i < fullBoth.Length; i++)
                    {
                        row.fullSpotRed = Mathf.Max(row.fullSpotRed, Mathf.Abs(fullBoth[i].r - fullSpotOff[i].r));
                        row.fullSpotBlue = Mathf.Max(row.fullSpotBlue, Mathf.Abs(fullBoth[i].b - fullSpotOff[i].b));
                    }
                    report.cases.Add(row);
                    string prefix = mode + "/" + name;
                    Debug.Log($"{prefix} disabled-unshadowed={row.neutralMax:G5}/{row.neutralMean:G5} main-unshadowed={row.mainUnshadowedMax:G5} spot-blue={row.fullSpotBlue:G5} red={row.fullSpotRed:G5}");
                    Require(row.fullSpotBlue > .01f && row.fullSpotRed < .002f, prefix + " Full reads only the altered light's slot.");
                    Require(row.mainSpotMax < .002f && row.mainUnshadowedMax < .002f, prefix + " Main still lights with no realtime punctual shadow.");
                    Require(row.neutralMax < .015f && row.neutralMean < .0005f, prefix + " Disabled producer must leave full-scope receivers unshadowed.");
                    Require(!ShaderUtil.ShaderHasError(shader), prefix + " shader import passes.");
                }
                finally
                {
                    point.shadows = spot.shadows = LightShadows.Hard;
                    Object.DestroyImmediate(main);
                    Object.DestroyImmediate(full);
                }
            }
            Require(exercised > 0, "No managed materials match the fixture filter.");
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = graphics;
            QualitySettings.renderPipeline = quality;
            RenderSettings.sun = sun;
            foreach (var item in new Object[] { root, shadowProfile, casterMaterial, target, cpu, pipeline, renderer, feature })
                Object.DestroyImmediate(item);
        }
    }

    private static Material MakeMaterial(Shader shader, bool full)
    {
        var material = new Material(shader);
        Set(material, "_HoRPShadowMode", full ? 2 : 1);
        foreach (var name in new[] { "_UseShadow", "_ReceiveShadows", "_ReceiveCastShadows", "_AdditionalLightShadowStrength",
            "_AdditionalLightIntensity", "_ShadowStrength", "_ShadowReceive", "_Shadow2ndReceive", "_Shadow3rdReceive" })
            Set(material, name, 1);
        foreach (var name in new[] { "_UseSpecular", "_UseEmission", "_UseEnvironmentLighting", "_UseBacklight", "_UseRim", "_UseMatCap" })
            Set(material, name, 0);
        foreach (var name in new[] { "_ShadowColor", "_Shadow2ndColor", "_Shadow3rdColor", "_ShadowTint" })
            if (material.HasProperty(name)) material.SetColor(name, new Color(.1f, .1f, .1f, 1));
        return material;
    }

    private static void Set(Material material, string property, float value)
    {
        if (material.HasProperty(property)) material.SetFloat(property, value);
    }

    private static Renderer Primitive(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, ShadowCastingMode casting)
    {
        var item = GameObject.CreatePrimitive(type);
        item.transform.SetParent(parent);
        item.transform.position = position;
        item.transform.localScale = scale;
        var renderer = item.GetComponent<Renderer>();
        renderer.shadowCastingMode = casting;
        return renderer;
    }

    private static Light MakeLight(Transform parent, LightType type, Vector3 position, Color color)
    {
        var light = new GameObject(type.ToString()).AddComponent<Light>();
        light.transform.SetParent(parent);
        light.transform.position = position;
        light.type = type;
        light.color = color;
        light.intensity = 4;
        light.range = 10;
        light.spotAngle = 113;
        light.renderMode = LightRenderMode.ForcePixel;
        light.shadows = LightShadows.Hard;
        light.shadowBias = .015f;
        light.shadowNormalBias = 0;
        return light;
    }

    private static Color[] Render(Camera camera, RenderTexture target, Texture2D cpu)
    {
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
        // Warm the Editor renderer after a material change before recording a witness.
        RenderPipeline.SubmitRenderRequest(camera, request);
        RenderPipeline.SubmitRenderRequest(camera, request);
        RenderTexture saved = RenderTexture.active;
        try
        {
            RenderTexture.active = target;
            cpu.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            cpu.Apply(false);
            return cpu.GetPixels();
        }
        finally { RenderTexture.active = saved; }
    }

    private static void Measure(Color[] a, Color[] b, out float maximum, out float mean)
    {
        maximum = 0;
        double sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            Color d = a[i] - b[i];
            float largest = Mathf.Max(Mathf.Abs(d.r), Mathf.Max(Mathf.Abs(d.g), Mathf.Abs(d.b)));
            maximum = Mathf.Max(maximum, largest);
            sum += largest;
        }
        mean = (float)(sum / a.Length);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
