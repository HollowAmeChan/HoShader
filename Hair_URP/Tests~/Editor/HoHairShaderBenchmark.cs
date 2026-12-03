using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

public static class HoHairShaderBenchmark
{
    private const string ShaderPath = "Packages/com.hoshader.hair-urp/Runtime/Shaders/Hair.shader";
    private const string AlphaClipKeyword = "_ALPHATEST_ON";
    private const string TransparentKeyword = "_SURFACE_TYPE_TRANSPARENT";
    private const string AlphaOption = "-hoHairBenchmarkAlpha";
    private const string TransparentOption = "-hoHairBenchmarkTransparent";
    private const string OutputOption = "-hoHairBenchmarkOutput";
    private const int WarmSampleCount = 3;

    private static readonly string[] OtherShadowKeywords = { "_SHADOWS_SOFT", "_SHADOWS_SOFT_LOW", "_SHADOWS_SOFT_MEDIUM" };

    private static readonly Variant[] Variants =
    {
        new Variant("UniversalForwardOnly", "base"),
        new Variant("UniversalForwardOnly", "main-light-shadow", "_MAIN_LIGHT_SHADOWS"),
        new Variant("UniversalForwardOnly", "cascade-soft-high", "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT_HIGH"),
        new Variant("UniversalForwardOnly", "screen-shadow", "_MAIN_LIGHT_SHADOWS_SCREEN"),
        new Variant("UniversalForwardOnly", "vertex-additional", "_ADDITIONAL_LIGHTS_VERTEX"),
        new Variant("UniversalForwardOnly", "pixel-additional-shadow", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS"),
        new Variant("UniversalForwardOnly", "clustered-additional-shadow", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS", "_CLUSTER_LIGHT_LOOP"),
        new Variant("UniversalForwardOnly", "dedicated-rim", "_HO_HAIR_RIM_AVAILABLE"),
        new Variant("SRPDefaultUnlit", "outline"),
        new Variant("ShadowCaster", "directional"),
        new Variant("ShadowCaster", "punctual", "_CASTING_PUNCTUAL_LIGHT_SHADOW"),
        new Variant("DepthOnly", "base"),
        new Variant("DepthNormalsOnly", "base"),
        new Variant("DepthNormalsOnly", "octahedral", "_GBUFFER_NORMALS_OCT"),
        new Variant("DepthNormalsOnly", "rendering-layers", "_WRITE_RENDERING_LAYERS"),
        new Variant("HoGeometryBuffer", "base"),
        new Variant("HoObjectBuffer", "base"),
        new Variant("HoObjectBuffer", "selection", "_HO_OBJECT_BUFFER_SELECTION"),
        new Variant("HoObjectBuffer", "msaa", "_HO_OBJECT_BUFFER_MSAA"),
        new Variant("HoObjectBuffer", "msaa-selection", "_HO_OBJECT_BUFFER_MSAA", "_HO_OBJECT_BUFFER_SELECTION"),
        new Variant("HoGeometrySurfaceUnified", "base"),
        new Variant("HoSurfaceSemantic", "base"),
        new Variant("HoSurfaceCorrelatedV1", "per-sample"),
        new Variant("HoGeometryBufferOutlineNormalDepth", "outline"),
        new Variant("HoOIT", "accumulation"),
        new Variant("MotionVectors", "base"),
        new Variant("Meta", "base")
    };

    public static void Run()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        int outputIndex = Array.IndexOf(arguments, OutputOption);
        string outputPath = null;
        if (outputIndex >= 0)
        {
            if (outputIndex + 1 >= arguments.Length || arguments[outputIndex + 1].StartsWith("-", StringComparison.Ordinal))
                throw new ArgumentException(OutputOption + " expects a JSON file path.");

            outputPath = arguments[outputIndex + 1];
        }

        var report = new Report
        {
            shaderPath = ShaderPath,
            unityVersion = Application.unityVersion,
            buildTarget = EditorUserBuildSettings.activeBuildTarget.ToString(),
            graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
            graphicsDevice = SystemInfo.graphicsDeviceName,
            graphicsDriver = SystemInfo.graphicsDeviceVersion,
            editorUptimeAtStartMs = EditorApplication.timeSinceStartup * 1000,
            includeAlphaClip = Array.IndexOf(arguments, AlphaOption) >= 0,
            includeTransparent = Array.IndexOf(arguments, TransparentOption) >= 0
        };

        try
        {
            Measure(report);
        }
        catch (Exception error)
        {
            report.error = error.Message;
            throw;
        }
        finally
        {
            Debug.Log("HO_HAIR_BENCHMARK_JSON " + JsonUtility.ToJson(report));
            if (outputPath != null)
                File.WriteAllText(outputPath, JsonUtility.ToJson(report, true));
        }
    }

    private static void Measure(Report report)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("Run the Hair benchmark with a graphics device.");

        var timer = Stopwatch.StartNew();
        AssetDatabase.ImportAsset(ShaderPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        report.reimportMs = timer.Elapsed.TotalMilliseconds;

        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Hair.shader is unavailable or could not be imported for this graphics API.");

        report.shaderName = shader.name;
        report.assetDependencyHash = AssetDatabase.GetAssetDependencyHash(ShaderPath).ToString();
        report.packageVersion = PackageInfo.FindForAssetPath(ShaderPath)?.version;
        var urp = PackageInfo.FindForAssetPath("Packages/com.unity.render-pipelines.universal/package.json");
        report.urpDisplayName = urp?.displayName;
        report.urpVersion = urp?.version;
        var keywordStates = new Dictionary<string, bool>();
        foreach (string keyword in OtherShadowKeywords)
            keywordStates[keyword] = Shader.IsKeywordEnabled(keyword);

        foreach (Variant variant in Variants)
        foreach (string keyword in variant.keywords)
        {
            if (!shader.keywordSpace.FindKeyword(keyword).isValid)
                throw new InvalidOperationException("Hair.shader is missing benchmark keyword " + keyword + ".");

            keywordStates[keyword] = Shader.IsKeywordEnabled(keyword);
        }

        var material = new Material(shader);
        try
        {
            MeasureSurface(material, 0, keywordStates.Keys, report);
            if (report.includeAlphaClip)
                MeasureSurface(material, 1, keywordStates.Keys, report);
            if (report.includeTransparent)
                MeasureSurface(material, 2, keywordStates.Keys, report);
        }
        finally
        {
            foreach (KeyValuePair<string, bool> state in keywordStates)
                SetGlobalKeyword(state.Key, state.Value);

            Object.DestroyImmediate(material);
        }

        if (ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Hair.shader reported a compile error during the benchmark.");
    }

    private static void MeasureSurface(Material material, int mode, IEnumerable<string> keywords, Report report)
    {
        bool alphaClip = mode == 1;
        bool transparent = mode == 2;
        material.SetFloat("_SurfaceMode", mode);
        material.SetKeyword(new LocalKeyword(material.shader, AlphaClipKeyword), alphaClip);
        material.SetKeyword(new LocalKeyword(material.shader, TransparentKeyword), transparent);
        var lightModeTag = new ShaderTagId("LightMode");
        foreach (Variant variant in Variants)
        {
            if (variant.lightMode == "HoOIT" && !transparent)
                continue;
            if (transparent && !SupportsTransparentProbe(variant.lightMode))
                continue;
            int pass = -1;
            for (int i = 0; i < material.passCount; i++)
            {
                if (string.Equals(material.shader.FindPassTagValue(0, i, lightModeTag).name, variant.lightMode,
                    StringComparison.OrdinalIgnoreCase))
                {
                    pass = i;
                    break;
                }
            }

            if (pass < 0)
                throw new InvalidOperationException("Hair.shader is missing pass " + variant.lightMode + ".");

            foreach (string keyword in keywords)
                SetGlobalKeyword(keyword, Array.IndexOf(variant.keywords, keyword) >= 0);

            var sample = new Sample
            {
                passName = material.GetPassName(pass),
                lightMode = variant.lightMode,
                variant = variant.name,
                activeGlobalKeywords = variant.keywords,
                alphaClip = alphaClip,
                surfaceMode = transparent ? "Transparent" : alphaClip ? "Cutout" : "Opaque",
                compiledBeforeFirstRequest = ShaderUtil.IsPassCompiled(material, pass),
                warmRequestMs = new double[WarmSampleCount]
            };
            report.samples.Add(sample);

            var timer = Stopwatch.StartNew();
            ShaderUtil.CompilePass(material, pass, true);
            sample.firstRequestMs = timer.Elapsed.TotalMilliseconds;
            sample.compiledAfterFirstRequest = ShaderUtil.IsPassCompiled(material, pass);
            if (!sample.compiledAfterFirstRequest)
                throw new InvalidOperationException("Hair.shader failed to compile " + variant.lightMode + "/" + variant.name + ".");

            for (int i = 0; i < WarmSampleCount; i++)
            {
                timer.Restart();
                ShaderUtil.CompilePass(material, pass, true);
                sample.warmRequestMs[i] = timer.Elapsed.TotalMilliseconds;
            }
        }
    }

    private static bool SupportsTransparentProbe(string lightMode)
    {
        return lightMode == "UniversalForwardOnly" || lightMode == "HoOIT" || lightMode == "ShadowCaster"
            || lightMode == "HoGeometryBuffer" || lightMode == "HoObjectBuffer";
    }

    private static void SetGlobalKeyword(string keyword, bool enabled)
    {
        if (enabled)
            Shader.EnableKeyword(keyword);
        else
            Shader.DisableKeyword(keyword);
    }

    private sealed class Variant
    {
        public readonly string lightMode;
        public readonly string name;
        public readonly string[] keywords;

        public Variant(string lightMode, string name, params string[] keywords)
        {
            this.lightMode = lightMode;
            this.name = name;
            this.keywords = keywords;
        }
    }

    [Serializable]
    private sealed class Report
    {
        public string shaderPath;
        public string shaderName;
        public string assetDependencyHash;
        public string packageVersion;
        public string urpDisplayName;
        public string urpVersion;
        public string unityVersion;
        public string buildTarget;
        public string graphicsApi;
        public string graphicsDevice;
        public string graphicsDriver;
        public double editorUptimeAtStartMs;
        public double reimportMs;
        public bool includeAlphaClip;
        public bool includeTransparent;
        public List<Sample> samples = new List<Sample>();
        public string error;
    }

    [Serializable]
    private sealed class Sample
    {
        public string passName;
        public string lightMode;
        public string variant;
        public string[] activeGlobalKeywords;
        public bool alphaClip;
        public string surfaceMode;
        public bool compiledBeforeFirstRequest;
        public bool compiledAfterFirstRequest;
        public double firstRequestMs;
        public double[] warmRequestMs;
    }
}
