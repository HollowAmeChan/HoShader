using System;
using System.IO;
using HoShader.EnvironmentURP.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class EnvironmentPlayerBuild
{
    const string Folder = "Assets/GeneratedEnvironmentPlayer";
    const string ScenePath = Folder + "/EnvironmentPlayer.unity";

    public static void Run()
    {
        string[] arguments = System.Environment.GetCommandLineArgs();
        int outputArgument = Array.IndexOf(arguments, "-environmentPlayerPath");
        if (outputArgument < 0 || outputArgument + 1 >= arguments.Length)
            throw new InvalidOperationException("Pass -environmentPlayerPath <exe file>.");
        string output = arguments[outputArgument + 1];
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "GeneratedEnvironmentPlayer");

        var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Folder + "/Renderer.asset");
        if (rendererData == null)
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, Folder + "/Renderer.asset");
        }
        rendererData.renderingMode = RenderingMode.ForwardPlus;
        EditorUtility.SetDirty(rendererData);

        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Folder + "/Pipeline.asset");
        if (pipeline == null)
        {
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(pipeline, Folder + "/Pipeline.asset");
        }
        pipeline.msaaSampleCount = 1;
        var properties = new SerializedObject(pipeline);
        properties.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
        properties.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        properties.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pipeline);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;

        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.runInBackground = true;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.ambientIntensity = 0;
        RenderSettings.reflectionIntensity = 0;

        var camera = new GameObject("Environment player camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -4);
        camera.orthographic = true;
        camera.orthographicSize = 1;
        camera.aspect = 2;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.allowHDR = true;
        camera.allowMSAA = false;
        var probe = camera.gameObject.AddComponent<EnvironmentPlayerPixels>();

        var sun = new GameObject("White key").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1;
        sun.shadows = LightShadows.Hard;
        RenderSettings.sun = sun;

        var point = new GameObject("Additional light").AddComponent<Light>();
        point.type = LightType.Point;
        point.intensity = 0.2f;
        point.range = 8;
        point.shadows = LightShadows.Hard;
        point.transform.position = new Vector3(0, 2, -2);

        Shader shader = Shader.Find("Ho/Environment/URP/Lit");
        if (shader == null || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Environment shader must import without errors before building.");

        Material opaque = GetMaterial(shader, "OpaqueOutline");
        opaque.SetColor("_BaseColor", Color.blue);
        opaque.SetFloat("_SpecularHighlights", 0);
        opaque.SetFloat("_OutlineEnabled", 1);
        opaque.SetFloat("_OutlineWidth", 4);
        opaque.SetColor("_OutlineColor", Color.green);
        opaque.SetFloat("_HoRPShadowMode", 2);
        EnvironmentShaderGUI.SyncMaterial(opaque);
        if (opaque.GetFloat("_HoRPShadowMode") != 2 || opaque.IsKeywordEnabled("_ENVIRONMENT_HO_SHADOWS"))
            throw new InvalidOperationException("Player material must retain Full reception without a Ho keyword.");
        EditorUtility.SetDirty(opaque);
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Opaque blue body with green outline";
        sphere.transform.position = new Vector3(-0.9f, 0, 0);
        probe.OutlineSubject = sphere.GetComponent<MeshRenderer>();
        probe.OutlineSubject.sharedMaterial = opaque;

        Material cutout = GetMaterial(shader, "Cutout");
        cutout.SetColor("_BaseColor", Color.red);
        cutout.SetFloat("_SpecularHighlights", 0);
        cutout.SetFloat("_AlphaClip", 1);
        cutout.SetFloat("_Cutoff", 0.5f);
        cutout.SetTexture("_BaseMap", GetCutoutTexture());
        EnvironmentShaderGUI.SyncMaterial(cutout);
        EditorUtility.SetDirty(cutout);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Half-cutout red card";
        quad.transform.position = new Vector3(0.9f, 0, 0);
        quad.transform.localScale = new Vector3(1.15f, 1.15f, 1);
        quad.GetComponent<MeshRenderer>().sharedMaterial = cutout;

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        BuildReport report = BuildPipeline.BuildPlayer(new[] { ScenePath }, output, BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Environment Player build: " + report.summary.result);
        Debug.Log($"ENVIRONMENT_PLAYER_BUILD_OK {output} {report.summary.totalSize} bytes.");
    }

    static Material GetMaterial(Shader shader, string name)
    {
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static Texture2D GetCutoutTexture()
    {
        string path = Folder + "/CutoutAlpha.asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture != null) return texture;
        texture = new Texture2D(2, 1, TextureFormat.RGBA32, false, true)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels(new[] { new Color(1, 1, 1, 0), Color.white });
        texture.Apply(false);
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }
}
