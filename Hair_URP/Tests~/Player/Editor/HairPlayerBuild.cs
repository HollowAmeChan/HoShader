using System;
using System.IO;
using HoShader.HairURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class HairPlayerBuild
{
    public static void Run()
    {
        const string folder = "Assets/HairPlayer";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets", "HairPlayer");

        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(folder + "/Renderer.asset");
        if (renderer == null)
        {
            renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, folder + "/Renderer.asset");
        }

        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(folder + "/Pipeline.asset");
        if (pipeline == null)
        {
            pipeline = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline, folder + "/Pipeline.asset");
        }
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 });

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Hair validator camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -4);
        camera.orthographic = true;
        camera.orthographicSize = 1.1f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.allowHDR = true;
        camera.gameObject.AddComponent<HairPlayerPixels>();
        var shader = Shader.Find("HoShader/Hair URP");
        if (shader == null)
            throw new InvalidOperationException("Hair shader not installed");

        var coverage = CreateTexture(folder + "/CoverageSplit.asset",
            new Color(1, 1, 1, 0.25f), new Color(1, 1, 1, 0.75f));
        var white = CreateTexture(folder + "/White.asset", Color.white);
        for (int i = 0; i < 3; ++i)
        {
            var mode = (HairShaderGUI.SurfaceMode)i;
            string path = folder + "/" + mode + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", Color.black);
            material.SetFloat("_EnvironmentStrength", 0);
            material.SetFloat("_PrimaryHighlightStrength", 0);
            material.SetFloat("_SecondaryHighlightStrength", 0);
            material.SetTexture("_MatCapMap", white);
            material.SetColor("_MatCapColor", i == 0 ? Color.red : i == 1 ? Color.green : Color.blue);
            material.SetFloat("_MatCapStrength", 1);
            material.SetFloat("_Opacity", 0.5f);
            material.SetTexture("_BaseMap", i == 1 ? coverage : white);
            HairShaderGUI.SetSurfaceMode(material, mode);
            EditorUtility.SetDirty(material);

            var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            card.name = mode.ToString();
            card.transform.position = new Vector3((i - 1) * 2.0f, 0, 0);
            card.transform.localScale = Vector3.one * 1.5f;
            card.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        string scenePath = folder + "/HairPlayer.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.SaveAssets();
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/HairPlayer/HairPlayer.exe"));
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        BuildReport report = BuildPipeline.BuildPlayer(new[] { scenePath }, output, BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Hair player build: " + report.summary.result);
        Debug.Log("HAIR_PLAYER_BUILD_OK " + output);
    }

    private static Texture2D CreateTexture(string path, params Color[] colors)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture != null)
            return texture;
        texture = new Texture2D(colors.Length, 1, TextureFormat.RGBA32, false, true);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels(colors);
        texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }
}
