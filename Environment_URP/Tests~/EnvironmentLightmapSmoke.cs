using System;
using System.IO;
using HoShader.EnvironmentURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class EnvironmentLightmapSmoke
{
    const string Folder = "Assets/GeneratedEnvironmentLightmap";
    const string ScenePath = Folder + "/EnvironmentLightmap.unity";
    const int Size = 64;

    public static void Run()
    {
        string[] arguments = System.Environment.GetCommandLineArgs();
        int marker = Array.IndexOf(arguments, "-environmentEvidence");
        Require(marker >= 0 && marker + 1 < arguments.Length, "Pass -environmentEvidence <directory>.");
        string evidence = arguments[marker + 1];
        Directory.CreateDirectory(evidence);
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "GeneratedEnvironmentLightmap");

        var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Folder + "/Renderer.asset");
        if (rendererData == null)
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            rendererData.renderingMode = RenderingMode.ForwardPlus;
            AssetDatabase.CreateAsset(rendererData, Folder + "/Renderer.asset");
        }
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Folder + "/Pipeline.asset");
        if (pipeline == null)
        {
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(pipeline, Folder + "/Pipeline.asset");
        }
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        Debug.Log("ENVIRONMENT_LIGHTMAP_SETUP");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.ambientIntensity = 0;
        RenderSettings.reflectionIntensity = 0;

        var lighting = AssetDatabase.LoadAssetAtPath<LightingSettings>(Folder + "/Lighting.lighting");
        if (lighting == null)
        {
            lighting = new LightingSettings();
            AssetDatabase.CreateAsset(lighting, Folder + "/Lighting.lighting");
        }
        lighting.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
        lighting.bakedGI = true;
        lighting.realtimeGI = false;
        lighting.lightmapResolution = 24;
        lighting.lightmapMaxSize = 128;
        lighting.directSampleCount = 16;
        lighting.indirectSampleCount = 16;
        lighting.environmentSampleCount = 16;
        Lightmapping.lightingSettings = lighting;
        EditorUtility.SetDirty(lighting);

        Shader shader = Shader.Find("HoShader/Environment URP");
        Require(shader != null && shader.isSupported, "Environment shader is loaded.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Opaque.mat");
        if (material == null)
        {
            material = new Material(shader);
            material.SetColor("_BaseColor", new Color(0.5f, 0.8f, 1, 1));
            material.SetFloat("_SpecularHighlights", 0);
            material.SetFloat("_EnvironmentReflections", 0);
            EnvironmentShaderGUI.SyncMaterial(material);
            AssetDatabase.CreateAsset(material, Folder + "/Opaque.mat");
        }
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/Quad.asset");
        if (mesh == null)
        {
            var uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            mesh = new Mesh
            {
                name = "Static environment quad with lightmap UVs",
                vertices = new[] { new Vector3(-0.8f, -0.8f), new Vector3(-0.8f, 0.8f), new Vector3(0.8f, 0.8f), new Vector3(0.8f, -0.8f) },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                uv = uv,
                uv2 = uv,
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            AssetDatabase.CreateAsset(mesh, Folder + "/Quad.asset");
        }
        var surface = new GameObject("Static Environment lightmap receiver");
        surface.AddComponent<MeshFilter>().sharedMesh = mesh;
        var meshRenderer = surface.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.receiveGI = ReceiveGI.Lightmaps;
        GameObjectUtility.SetStaticEditorFlags(surface, StaticEditorFlags.ContributeGI);

        var light = new GameObject("Baked area key").AddComponent<Light>();
        light.type = LightType.Directional;
        light.lightmapBakeType = LightmapBakeType.Baked;
        light.color = Color.white;
        light.intensity = 2;
        light.shadows = LightShadows.Hard;

        var camera = new GameObject("Lightmap receiver camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -3);
        camera.orthographic = true;
        camera.orthographicSize = 1;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.allowHDR = true;
        camera.allowMSAA = false;

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("ENVIRONMENT_LIGHTMAP_BAKE_BEGIN");
        Require(Lightmapping.Bake(), "Unity Progressive CPU bake completed.");
        Debug.Log("ENVIRONMENT_LIGHTMAP_BAKE_END");

        int mapIndex = meshRenderer.lightmapIndex;
        LightmapData[] lightmaps = LightmapSettings.lightmaps;
        Require(mapIndex >= 0 && mapIndex < lightmaps.Length && lightmaps[mapIndex].lightmapColor != null,
            $"Renderer is bound to a real color lightmap. index={mapIndex} maps={lightmaps.Length}");
        EditorSceneManager.SaveScene(scene, ScenePath);
        light.enabled = false;
        Color withMap = Render(camera, Path.Combine(evidence, "baked-lightmap.png"));
        meshRenderer.lightmapIndex = -1;
        Color withoutMap = Render(camera, Path.Combine(evidence, "no-lightmap.png"));
        meshRenderer.lightmapIndex = mapIndex;
        using var clone = new TemporaryMaterial(material);
        meshRenderer.sharedMaterial = clone.Value;
        const float limit = 0.75f;
        clone.Value.SetFloat("_DiffuseLightLimit", limit);
        EnvironmentShaderGUI.SyncMaterial(clone.Value);
        ShaderUtil.CompilePass(clone.Value, clone.Value.FindPass("ForwardLit"), true);
        var capped = Render(camera, Path.Combine(evidence, "baked-diffuse-capped.png"));
        clone.Value.SetFloat("_EnvironmentDiffuseStrength", 0);
        Color withoutDiffuse = Render(camera, Path.Combine(evidence, "baked-diffuse-disabled.png"));
        meshRenderer.sharedMaterial = material;

        Require(withMap.b > 0.1f && withMap.g > withMap.r, "Baked lighting illuminates the shaded environment mesh: " + withMap);
        Color ceiling = material.GetColor("_BaseColor") * limit;
        Require(Mathf.Abs(capped.r - ceiling.r) < 0.01f && Mathf.Abs(capped.g - ceiling.g) < 0.01f &&
            Mathf.Abs(capped.b - ceiling.b) < 0.01f, $"The diffuse ceiling limits baked lighting {withMap}/{capped}.");
        Require(withoutMap.maxColorComponent < 0.015f && withoutDiffuse.maxColorComponent < 0.015f,
            $"Unbound lightmap and zero Environment diffuse controls are dark {withoutMap}/{withoutDiffuse}.");
        Debug.Log($"ENVIRONMENT_LIGHTMAP_OK {SystemInfo.graphicsDeviceType} index={mapIndex} maps={lightmaps.Length} size={lightmaps[mapIndex].lightmapColor.width} baked={withMap} noMap={withoutMap} diffuseOff={withoutDiffuse} ceiling={capped}");
    }

    static Color Render(Camera camera, string path)
    {
        var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
        var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false, false);
        var previous = RenderTexture.active;
        try
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "Single camera request.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            readback.Apply(false);
            image.SetPixels(Array.ConvertAll(readback.GetPixels(), color => color.gamma));
            image.Apply(false);
            File.WriteAllBytes(path, image.EncodeToPNG());
            return readback.GetPixel(Size / 2, Size / 2);
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(readback);
            Object.DestroyImmediate(target);
        }
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Environment lightmap smoke: " + message);
    }

    sealed class TemporaryMaterial : IDisposable
    {
        public readonly Material Value;
        public TemporaryMaterial(Material source) => Value = new Material(source);
        public void Dispose() => Object.DestroyImmediate(Value);
    }
}
