using System;
using System.IO;
using System.Linq;
using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal static class HoValidationRenderer
{
    internal const string Package = "Packages/com.hoshader.urp-extension";
    internal const string Root = "Assets/HoValidation";
    const string RendererPath = Root + "/FreshRenderer.asset";
    static readonly string[] FeatureOrder =
    {
        "HoGeometryDataRendererFeature", "HoRTRendererFeature", "HoAtmosphereRendererFeature",
        "HoGeometryBufferRendererFeature", "HoObjectBufferRendererFeature", "HoGTAORendererFeature",
        "HoRTDIRendererFeature", "HoRTGIRendererFeature", "HoSubsurfaceScatteringRendererFeature",
        "HoVolumeLightRendererFeature", "HoRTShadowRendererFeature", "HoShadowsRendererFeature",
        "WeightedOITRendererFeature", "HoCharacterSpecializationRendererFeature", "HoPostRendererFeature"
    };

    public static string Output()
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-outDir");
        if (!Application.isBatchMode || !File.Exists("HoValidationHost.txt") || index < 0 || index + 1 >= args.Length)
            throw new InvalidOperationException("Run in the disposable project created by validate_unity.py.");
        string output = Path.GetFullPath(args[index + 1]);
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            throw new IOException("Choose a fresh output folder. " + output);
        Directory.CreateDirectory(output);
        return output;
    }

    public static void Prepare()
    {
        Output();
        if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D12 || !SystemInfo.supportsRayTracing)
            throw new NotSupportedException("This validation suite needs Direct3D 12 with DXR.");
        var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(HoPostVolume).Assembly);
        if (package == null || package.name != "com.hoshader.urp-extension")
            throw new InvalidOperationException("Unexpected extension package.");
        var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        if (pc == null) throw new InvalidOperationException("Missing PC pipeline from the 3D template.");
        // The exposure control and the reference captures use an HDR grading LUT.
        // Keep the template's SampleScene bloom, vignette and tone mapping out of the test.
        pc.volumeProfile = null;
        pc.supportsHDR = true;
        pc.colorGradingMode = ColorGradingMode.HighDynamicRange;
        pc.colorGradingLutSize = 32;
        pc.renderScale = 1f;
        pc.msaaSampleCount = 1;
        // Fix shadow texel footprints across editor templates and the camera-cut reference.
        pc.mainLightShadowmapResolution = 4096;
        pc.additionalLightsShadowmapResolution = 4096;
        pc.shadowDistance = 90;
        pc.shadowCascadeCount = 4;
        pc.cascade4Split = new Vector3(0.080015115f, 0.1814776f, 0.31108093f);
        pc.cascadeBorder = 0.4387445f;
        GraphicsSettings.defaultRenderPipeline = pc;
        QualitySettings.renderPipeline = pc;
        var data = AddFreshFeatures();
        AssertPrograms(data);
        AssetDatabase.SaveAssets();
        Debug.Log($"[HoTest] {package.name}@{package.version} ({package.source}), {data.rendererFeatures.Count} features.");
    }

    public static UniversalRendererData AddFreshFeatures()
    {
        if (!File.Exists("HoValidationHost.txt")) throw new InvalidOperationException("Missing disposable validation host flag.");
        if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "HoValidation");
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<UniversalRendererData>();
            data.renderingMode = RenderingMode.ForwardPlus;
            AssetDatabase.CreateAsset(data, RendererPath);
            var types = typeof(HoPostVolume).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(ScriptableRendererFeature).IsAssignableFrom(t)).ToDictionary(t => t.Name);
            if (types.Count != FeatureOrder.Length) throw new InvalidOperationException(string.Join(", ", types.Keys));
            foreach (string name in FeatureOrder)
            {
                var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(types[name]);
                feature.name = name;
                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);
            }
        }
        // CreateInstance bypasses the Renderer asset menu's PostProcessData assignment.
        var template = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
        if (template == null || template.postProcessData == null)
            throw new InvalidOperationException("The installed 3D template is missing URP post-processing resources.");
        data.postProcessData = template.postProcessData;
        if (!data.rendererFeatures.Select(f => f.GetType().Name).SequenceEqual(FeatureOrder))
            throw new InvalidOperationException("Fresh renderer did not preserve the intended order.");
        foreach (var feature in data.rendererFeatures)
        {
            feature.Create();
            EditorUtility.SetDirty(feature);
        }
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssetIfDirty(data);
        SetRenderer(data);
        return data;
    }

    static void SetRenderer(UniversalRendererData data)
    {
        var asset = UniversalRenderPipeline.asset;
        if (asset == null || !AssetDatabase.GetAssetPath(asset).StartsWith("Assets/Settings/", StringComparison.Ordinal))
            throw new InvalidOperationException("Use the disposable HoURP host with an active PC pipeline asset.");
        using var so = new SerializedObject(asset);
        var list = so.FindProperty("m_RendererDataList");
        list.GetArrayElementAtIndex(so.FindProperty("m_DefaultRendererIndex").intValue).objectReferenceValue = data;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    public static void AssertPrograms(ScriptableRendererData data)
    {
        void Verify(string name, params string[] paths)
        {
            using var so = new SerializedObject(data.rendererFeatures.Single(f => f.name == name));
            foreach (string path in paths)
            {
                var property = so.FindProperty(path) ?? throw new InvalidOperationException(name + "." + path);
                if (property.isArray)
                {
                    if (property.arraySize == 0) throw new InvalidOperationException("Empty series " + path);
                    for (int i = 0; i < property.arraySize; i++)
                        if (property.GetArrayElementAtIndex(i).objectReferenceValue == null)
                            throw new InvalidOperationException(name + "." + path + "[" + i + "] was not assigned.");
                }
                else if (property.objectReferenceValue == null) throw new InvalidOperationException(name + "." + path + " was not assigned.");
            }
        }
        Verify("HoRTDIRendererFeature", "shader", "finalVisibilityShader", "visibilityMaterialShader", "debugShader", "debugOverlayShader", "nrdShaders");
        Verify("HoRTGIRendererFeature", "shader", "rayShader", "secondaryMaterialShader", "nrdShaders");
        Verify("HoRTShadowRendererFeature", "shader", "visibilityMaterialShader", "sigmaShader", "sigmaPipelines", "debugShader");
        Verify("HoShadowsRendererFeature", "rayTracedShadowProgram", "rayVisibilityMaterial", "rayShadowReconstruction", "rayShadowReconstructionPasses", "rayShadowDebugShader");
        Debug.Log("[HoTest] Fresh renderer initialized all shadow, RTDI and RTGI shader references.");
    }
}
