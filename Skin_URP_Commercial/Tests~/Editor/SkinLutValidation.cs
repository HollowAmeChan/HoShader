using System;
using System.IO;
using System.Linq;
using HoShader.SkinURP;
using HoShader.SkinURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy into a disposable Unity 6000.3 / URP 17.3 project's Assets/Editor.
// Execute SkinLutValidation.Run. No Ho renderer features or third-party resources.
public static class SkinLutValidation
{
    private const string Folder = "Assets/SkinLutChecks";
    private static Camera camera;
    private static Material material;
    private static Light mainLight;
    private static Light extraLight;
    private static RenderTexture output;
    private static Texture2D blackAO;
    private static UniversalRenderPipelineAsset pipeline;
    private static UniversalRendererData rendererData;
    private static int stage;
    private static string screenshots;

    public static void Run()
    {
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "SkinLutChecks");
            SkinLutAssets.GeneratePackageDefaults();
            CheckAssetsAndUndo();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateScene();
            screenshots = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestResults/SkinLut"));
            Directory.CreateDirectory(screenshots);
            stage = -4;
            EditorApplication.update += Tick;
        }
        catch (Exception e) { Fail(e); }
    }

    private static void CheckAssetsAndUndo()
    {
        string path = AssetDatabase.GenerateUniqueAssetPath(Folder + "/Curve.asset");
        var profile = SkinLutAssets.CreateCurve(path, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        Texture2D texture = profile.LookupTexture;
        Require(texture.width == 255 && texture.height == 1 && texture.mipmapCount == 1, "255x1 texture dimensions/mips");
        Require(texture.format == TextureFormat.RHalf && texture.wrapMode == TextureWrapMode.Clamp, "linear half curve format/wrap");
        Require(Mathf.Abs(texture.GetPixel(127, 0).r - 0.5f) < 0.002f, "identity curve midpoint");
        Undo.RecordObject(profile, "Validation curve edit");
        profile.Curve = AnimationCurve.Linear(0f, 0f, 1f, 0.2f);
        Undo.FlushUndoRecordObjects();
        SkinLutAssets.BakeCurve(profile);
        float modified = texture.GetPixel(127, 0).r;
        Require(modified < 0.2f, "curve edit updates baked pixels");
        Undo.PerformUndo();
        Require(Mathf.Abs(texture.GetPixel(127, 0).r - 0.5f) < 0.002f, "Undo rebuilds texture from curve");
        Undo.PerformRedo();
        Require(Mathf.Abs(texture.GetPixel(127, 0).r - modified) < 0.002f, "Redo rebuilds texture from curve");
        long beforeId;
        string guid;
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(texture, out guid, out beforeId);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var restored = AssetDatabase.LoadAssetAtPath<SkinShadowCurve>(path);
        long afterId;
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(restored.LookupTexture, out guid, out afterId);
        Require(beforeId == afterId && Mathf.Abs(restored.LookupTexture.GetPixel(127, 0).r - modified) < 0.002f, "persistent texture reference/pixels after reimport");
        restored.Curve = new AnimationCurve(new Keyframe(0, 2), new Keyframe(0.3f, -3), new Keyframe(0.7f, 4), new Keyframe(1, -1));
        SkinLutAssets.BakeCurve(restored);
        float previous = -1;
        for (int i = 0; i < 255; i++)
        {
            float value = restored.LookupTexture.GetPixel(i, 0).r;
            Require(value >= previous && value >= 0 && value <= 1, "monotonic bounded curve bake");
            previous = value;
        }
        Require(restored.LookupTexture.GetPixel(0, 0).r == 0 && restored.LookupTexture.GetPixel(254, 0).r == 1, "pinned endpoints");
        var response = AssetDatabase.LoadAssetAtPath<Texture2D>(SkinLutAssets.DefaultResponsePath);
        Require(response.width == 256 && response.height == 64, "response texture dimensions");
        Require(response.GetPixel(0, 32).r == 0 && response.GetPixel(255, 32).r == 1, "response endpoints");
        Require(response.GetPixel(128, 63).r > response.GetPixel(128, 63).b, "response warm transition");
        Debug.Log("SKINLUT assets/Undo/Redo/persistence PASS");
    }

    private static void CreateScene()
    {
        rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
        rendererData.name = "Standard URP LUT Validation Renderer";
        AssetDatabase.CreateAsset(rendererData, AssetDatabase.GenerateUniqueAssetPath(Folder + "/Renderer.asset"));
        pipeline = UniversalRenderPipelineAsset.Create(rendererData);
        pipeline.name = "Standard URP LUT Validation";
        var settings = new SerializedObject(pipeline);
        settings.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
        settings.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        settings.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        settings.ApplyModifiedPropertiesWithoutUndo();
        pipeline.shadowDistance = 20f;
        AssetDatabase.CreateAsset(pipeline, AssetDatabase.GenerateUniqueAssetPath(Folder + "/URP.asset"));
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.1f, 0.1f, 0.1f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = null;
        material = new Material(Shader.Find("HoShader/Skin/URP/Skin"));
        SkinMaterialUtility.ValidateMaterial(material);
        material.SetColor("_BaseColor", new Color(0.82f, 0.53f, 0.40f, 1));
        AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(Folder + "/Skin.mat"));
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Diffuse Grade Test Surface";
        quad.transform.localScale = new Vector3(3, 3, 1);
        quad.GetComponent<Renderer>().sharedMaterial = material;
        camera = new GameObject("Camera", typeof(Camera), typeof(UniversalAdditionalCameraData)).GetComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -4);
        camera.transform.rotation = Quaternion.identity;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.025f, 0.025f, 0.025f, 1);
        camera.orthographic = true;
        camera.orthographicSize = 2;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 30f;
        camera.allowHDR = true;
        output = new RenderTexture(320, 320, 24, RenderTextureFormat.ARGBFloat) { name = "Skin LUT Validation Target" };
        output.Create();
        mainLight = new GameObject("Directional Light", typeof(Light)).GetComponent<Light>();
        mainLight.type = LightType.Directional;
        mainLight.intensity = 1;
        mainLight.transform.rotation = Quaternion.Euler(0, 60, 0);
        mainLight.shadows = LightShadows.Soft;
        extraLight = new GameObject("Additional Directional", typeof(Light)).GetComponent<Light>();
        extraLight.type = LightType.Directional;
        extraLight.transform.rotation = Quaternion.identity;
        extraLight.intensity = 0.5f;
        extraLight.enabled = false;
        blackAO = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        blackAO.SetPixels(Enumerable.Repeat(Color.black, 4).ToArray());
        blackAO.Apply();
    }

    private static void Tick()
    {
        try
        {
            if (++stage < 0) { EditorApplication.QueuePlayerLoopUpdate(); return; }
            if (stage == 0) CheckRender("Forward");
            else if (stage == 1) { rendererData.renderingMode = RenderingMode.ForwardPlus; rendererData.SetDirty(); }
            else if (stage == 4) CheckRender("ForwardPlus");
            else if (stage == 5) { rendererData.renderingMode = RenderingMode.Deferred; rendererData.SetDirty(); }
            else if (stage == 8) CheckRender("Deferred");
            else if (stage == 9)
            {
                string[] errors = ShaderUtil.GetShaderMessages(material.shader).Where(m => m.severity.ToString() == "Error").Select(m => m.message).ToArray();
                Require(errors.Length == 0, "shader compilation: " + string.Join("; ", errors));
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Folder + "/TwoStageLutValidation.unity");
                EditorApplication.update -= Tick;
                Debug.Log("SKINLUT RESULT=PASS screenshots=" + screenshots);
                SkinPackageValidation.Run();
                return;
            }
            EditorApplication.QueuePlayerLoopUpdate();
        }
        catch (Exception e) { Fail(e); }
    }

    private static Color RenderCenter(string name = null)
    {
        RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output });
        var read = new Texture2D(output.width, output.height, TextureFormat.RGBAFloat, false, true);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = output;
        read.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0);
        read.Apply();
        RenderTexture.active = previous;
        Color pixel = read.GetPixel(output.width / 2, output.height / 2);
        if (name != null)
        {
            var png = new Texture2D(output.width, output.height, TextureFormat.RGB24, false);
            Color[] colors = read.GetPixels();
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
                for (int i = 0; i < colors.Length; i++) colors[i] = colors[i].gamma;
            png.SetPixels(colors); png.Apply();
            File.WriteAllBytes(Path.Combine(screenshots, name + ".png"), png.EncodeToPNG());
            Object.DestroyImmediate(png);
        }
        Object.DestroyImmediate(read);
        return pixel;
    }

    private static void CheckRender(string mode)
    {
        material.SetTexture("_OcclusionMap", null);
        material.SetFloat("_AOToShadowStrength", 1);
        material.SetFloat("_OcclusionStrength", 0);
        material.SetFloat("_SkinDebugMode", 3);
        Color baseline = RenderCenter();
        Require(baseline.r > 0.6f && baseline.r < 0.9f, mode + " correct NdotL grade: " + baseline.r);
        material.SetTexture("_OcclusionMap", blackAO);
        Require(RenderCenter().r < 0.01f, mode + " AO shifts shadow input");
        material.SetFloat("_AOToShadowStrength", 0);
        Require(Mathf.Abs(RenderCenter().r - baseline.r) < 0.01f, mode + " AO shadow independent of GI strength");
        material.SetFloat("_AOToShadowStrength", 1);
        material.SetTexture("_OcclusionMap", null);
        var custom = SkinLutAssets.CreateCurve(AssetDatabase.GenerateUniqueAssetPath(Folder + "/RenderCurve.asset"), AnimationCurve.EaseInOut(0, 0, 1, 1));
        material.SetTexture("_ShadowCurveLUT", custom.LookupTexture);
        SkinMaterialUtility.ValidateMaterial(material);
        material.SetFloat("_SkinDebugMode", 4);
        Color remapped = RenderCenter();
        Require(remapped.r > baseline.r + 0.05f, mode + " curve remapping: " + remapped.r);
        material.SetFloat("_SkinDebugMode", 5);
        Color response = RenderCenter(mode + "-response");
        Require(response.r > response.b + 0.02f, mode + " two-dimensional warm response");
        material.SetFloat("_SkinDebugMode", 6);
        Color single = RenderCenter();
        extraLight.enabled = true;
        Color multi = RenderCenter();
        Require(multi.r > single.r + 0.1f, mode + " additional directional contributes: " + single.r + " → " + multi.r);
        extraLight.enabled = false;
        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocker.name = "Shadow-only Occluder";
        blocker.transform.position = -mainLight.transform.forward * 1.0f;
        blocker.transform.localScale = Vector3.one * 1.6f;
        blocker.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        blocker.GetComponent<Renderer>().sharedMaterial = material;
        material.SetFloat("_SkinDebugMode", 2);
        Color shadow = RenderCenter();
        Require(shadow.r < 0.2f, mode + " native received shadow: " + shadow.r);
        material.SetFloat("_ReceiveShadows", 0);
        Require(RenderCenter().r > 0.99f, mode + " receive-shadow control");
        material.SetFloat("_ReceiveShadows", 1);
        Object.DestroyImmediate(blocker);
        material.SetFloat("_SkinDebugMode", 0);
        RenderCenter(mode + "-lit");
        material.SetFloat("_SkinDebugMode", 6);
        mainLight.enabled = false;
        Require(RenderCenter().maxColorComponent < 0.01f, mode + " no direct light → no LUT glow");
        mainLight.enabled = true;
        material.SetFloat("_SkinDebugMode", 0);
        Debug.Log("SKINLUT " + mode + " render/curve/AO/shadow/multi-light PASS");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Fail(Exception exception)
    {
        EditorApplication.update -= Tick;
        Debug.LogError("SKINLUT RESULT=FAIL " + exception);
        EditorApplication.Exit(1);
    }
}
