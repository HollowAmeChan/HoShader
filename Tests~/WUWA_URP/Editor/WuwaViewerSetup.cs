using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.WUWA.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

public static class WuwaViewerSetup
{
    public const string ViewerScene = "Assets/WuwaPreview/Scenes/SuomingViewer.unity";
    const string InputScene = "Assets/WuwaPreview/Scenes/SuomingInputs.unity";
    const string Reports = "D:/WUWA_unpack/work/viewer-validation";
    const string EnvironmentRoot = "Assets/WuwaPreview/Materials/Environment";
    static int validationStage, waitedFrames;
    static string stateBeforePause;
    static float timeBeforePause;
    static readonly List<string> Checks = new List<string>();

    [MenuItem("HoShader/WUWA/Build Viewer Scene")]
    public static void BuildViewer()
    {
        try
        {
            Directory.CreateDirectory(Reports);
            var scene = EditorSceneManager.OpenScene(InputScene);
            var actor = GameObject.Find("Suoming");
            if (!actor) throw new InvalidOperationException("Validated Suoming input actor is missing.");
            var camera = Camera.main;
            var root = new GameObject("WUWA Viewer");
            var characters = new GameObject("Characters"); characters.transform.SetParent(root.transform);
            actor.transform.SetParent(characters.transform, true);
            BuildPreviewEnvironment(root.transform);
            BuildPreviewLighting(root.transform);
            var cameraRoot = new GameObject("Cameras"); cameraRoot.transform.SetParent(root.transform);
            camera.transform.SetParent(cameraRoot.transform, true);
            var ui = new GameObject("UI"); ui.transform.SetParent(root.transform);
            var document = ui.AddComponent<UIDocument>();
            const string panelPath = "Assets/WuwaPreview/Settings/WuwaViewerPanel.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (!panel) { panel = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(panel, panelPath); }
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = .5f;
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/WuwaPreview/Runtime/WuwaViewer.tss");
            EditorUtility.SetDirty(panel);
            document.panelSettings = panel;
            var viewer = ui.AddComponent<WuwaViewerController>();
            viewer.actor = actor;
            viewer.animator = actor.GetComponent<Animator>();
            viewer.skinnedRenderer = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            WuwaNativeMaterialImport.ConfigureViewer(viewer);
            viewer.useForwardMaterials = viewer.forwardMaterials.Length == 7;
            viewer.previewCamera = camera;
            viewer.document = document;
            viewer.panelSettings = panel;
            viewer.styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/WuwaPreview/Runtime/UI/WuwaViewer.uss");
            viewer.interfaceFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/WuwaPreview/External/Fonts/simhei.ttf");
            // The viewer opens on the exact WWMI fullbody pose. The canonical
            // FBX renderer carries a -90 degree X basis, so leaving it active
            // would make the baked capture lie on the floor at startup.
            var capturedBinding = viewer.skinnedRenderer.GetComponent<WuwaCapturedPoseBinding>();
            if (!capturedBinding) capturedBinding = viewer.skinnedRenderer.gameObject.AddComponent<WuwaCapturedPoseBinding>();
            capturedBinding.Apply(WuwaCapturedPoseImport.Import(false));
            WuwaCapturedPoseImport.ApplyCamera(camera, false);
            viewer.preserveSceneCameraOnStart = true;
            viewer.preserveCapturedPoseOnStart = true;
            viewer.playOnStart = false;
            viewer.animator.enabled = false;
            var backgroundObject = new GameObject("BackgroundCamera");
            backgroundObject.transform.SetParent(cameraRoot.transform);
            var background = backgroundObject.AddComponent<Camera>();
            background.cullingMask = 0;
            background.depth = camera.depth - 100;
            background.clearFlags = CameraClearFlags.SolidColor;
            background.backgroundColor = new Color(.065f, .08f, .1f);
            viewer.motions = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/WuwaPreview/Animations" })
                .Select(AssetDatabase.GUIDToAssetPath).Where(path => path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => Path.GetFileNameWithoutExtension(path) == "Stand1" ? "!" : path, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<AnimationClip>).ToArray();
            if (viewer.motions.Length != 21) throw new InvalidOperationException("Expected the 21 validated preview motions.");
            if (!viewer.styleSheet) throw new InvalidOperationException("Viewer stylesheet is missing.");
            PlayerSettings.productName = "WUWA Character Viewer";
            PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.graphicsJobs = false;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ViewerScene, true) };
            EditorSceneManager.SaveScene(scene, ViewerScene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Reports + "/setup.json", "{\"scene\":\"" + ViewerScene + "\",\"motions\":21,\"built\":true}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    [MenuItem("HoShader/WUWA/Import WWMI Captured Poses")]
    public static void ImportCapturedPoses()
    {
        try
        {
            WuwaCapturedPoseImport.ImportAll();
            AssetDatabase.SaveAssets();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    [MenuItem("HoShader/WUWA/Apply Captured Fullbody Reference")]
    public static void ApplyCapturedFullbodyReference() => ApplyCapturedReference(false);

    [MenuItem("HoShader/WUWA/Apply Captured Closeup Reference")]
    public static void ApplyCapturedCloseupReference() => ApplyCapturedReference(true);

    [MenuItem("HoShader/WUWA/Restore Animated Canonical Reference")]
    public static void RestoreAnimatedCanonicalReference()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene(ViewerScene);
            var actor = GameObject.Find("Suoming");
            var renderer = actor ? actor.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            if (!renderer) throw new InvalidOperationException("Viewer character renderer is missing.");
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/WuwaPreview/Geometry/Suoming_Canonical77701.asset");
            if (!mesh) throw new InvalidOperationException("Canonical animated mesh is missing.");
            var binding = renderer.GetComponent<WuwaCapturedPoseBinding>();
            if (binding && binding.IsCaptured)
            {
                if (!binding.Restore()) throw new InvalidOperationException("Captured reference has no saved animated skin binding.");
            }
            else
            {
                renderer.sharedMesh = mesh;
                renderer.transform.localRotation = Quaternion.Euler(270, 0, 0);
            }
            var viewer = UnityEngine.Object.FindFirstObjectByType<WuwaViewerController>();
            if (viewer)
            {
                viewer.preserveSceneCameraOnStart = false;
                viewer.preserveCapturedPoseOnStart = false;
                if (viewer.animator) viewer.animator.enabled = true;
            }
            EditorSceneManager.SaveScene(scene, ViewerScene); AssetDatabase.SaveAssets();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    static void ApplyCapturedReference(bool closeup)
    {
        try
        {
            var scene = EditorSceneManager.OpenScene(ViewerScene);
            var actor = GameObject.Find("Suoming");
            var renderer = actor ? actor.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            var camera = Camera.main;
            if (!renderer || !camera) throw new InvalidOperationException("Viewer renderer or camera is missing.");
            var binding = renderer.GetComponent<WuwaCapturedPoseBinding>();
            if (!binding) binding = renderer.gameObject.AddComponent<WuwaCapturedPoseBinding>();
            binding.Apply(WuwaCapturedPoseImport.Import(closeup));
            WuwaCapturedPoseImport.ApplyCamera(camera, closeup);
            var viewer = UnityEngine.Object.FindFirstObjectByType<WuwaViewerController>();
            if (viewer)
            {
                viewer.preserveSceneCameraOnStart = true;
                viewer.preserveCapturedPoseOnStart = true;
                viewer.playOnStart = false;
                if (viewer.animator) viewer.animator.enabled = false;
            }
            EditorSceneManager.SaveScene(scene, ViewerScene); AssetDatabase.SaveAssets();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    static void BuildPreviewEnvironment(Transform viewerRoot)
    {
        WuwaEnvironmentMeshImport.ImportAll();
        EnsureFolder(EnvironmentRoot);
        ConfigureEnvironmentTexture("T_CloudNoise_Curl", false);
        ConfigureEnvironmentTexture("T_MiscNoise_102", false);
        ConfigureEnvironmentTexture("T_Tile_013", false);
        ConfigureEnvironmentTexture("T_MilkyWayMask", false);
        ConfigureEnvironmentTexture("T_FloorMap", true);
        ConfigureEnvironmentTexture("T_MilkyWay", true);
        ConfigureEnvironmentTexture("T_Wenli_40012", true);
        ConfigureEnvironmentTexture("T_Wenli_40023", false);
        ConfigureEnvironmentTexture("T_Trail_15001", true);

        var skyMaterial = EnvironmentMaterial("Sky", "HoShader/WutheringWaves/URP/Environment/PreviewSky");
        skyMaterial.SetTexture("_StarTex", EnvironmentTexture("T_Wenli_40012"));
        skyMaterial.SetTexture("_StarMask", EnvironmentTexture("T_Wenli_40023"));
        skyMaterial.SetTexture("_CloudTex", EnvironmentTexture("T_CloudNoise_Curl"));
        skyMaterial.SetTexture("_NebulaTex", EnvironmentTexture("T_MilkyWay"));
        skyMaterial.SetTexture("_TrailTex", EnvironmentTexture("T_Trail_15001"));
        skyMaterial.SetColor("_TopColor", new Color(.006f, .014f, .045f, 1));
        skyMaterial.SetColor("_BottomColor", new Color(.11f, .19f, .29f, 1));
        skyMaterial.SetColor("_NebulaColor", new Color(.28f, .43f, .95f, 1));
        skyMaterial.SetColor("_StarColor", new Color(.35f, .458334f, 1, 1));
        skyMaterial.SetFloat("_VerticalGradient", 1.06f);
        skyMaterial.SetFloat("_StarAlpha", 3.5f);
        skyMaterial.SetFloat("_NebulaAlpha", .65f);
        skyMaterial.SetFloat("_CloudStrength", .2f);
        EditorUtility.SetDirty(skyMaterial);

        var milkyMaterial = EnvironmentMaterial("MilkyWay", "HoShader/WutheringWaves/URP/Environment/PreviewMilkyWay");
        milkyMaterial.SetTexture("_MilkyWayTex", EnvironmentTexture("T_MilkyWay"));
        milkyMaterial.SetTexture("_MaskTex", EnvironmentTexture("T_MilkyWayMask"));
        milkyMaterial.SetTexture("_NoiseTex", EnvironmentTexture("T_CloudNoise_Curl"));
        milkyMaterial.SetColor("_Color", new Color(.258146f, .359004f, 1, 1));
        milkyMaterial.SetFloat("_Brightness", .538095f);
        milkyMaterial.SetFloat("_Opacity", 1);
        EditorUtility.SetDirty(milkyMaterial);

        var floorMaterial = EnvironmentMaterial("Floor", "HoShader/WutheringWaves/URP/Environment/PreviewFloor");
        floorMaterial.SetTexture("_FloorMap", EnvironmentTexture("T_FloorMap"));
        floorMaterial.SetColor("_UpperLightColor", new Color(.927085f, .953758f, 1, 1));
        floorMaterial.SetColor("_BaseColor", new Color(.32f, .46f, .58f, 1));
        floorMaterial.SetFloat("_Intensity", 1.4f);
        floorMaterial.SetFloat("_Fade", .7f);
        EditorUtility.SetDirty(floorMaterial);

        var stage = new GameObject("Environment"); stage.transform.SetParent(viewerRoot, false);
        CreateStageMesh(stage.transform, "SkySphere", "SM_SkySphere", skyMaterial, Vector3.zero, Vector3.one * 10, Quaternion.identity);
        CreateStageMesh(stage.transform, "MilkyWay", "SM_MilkyWay", milkyMaterial, new Vector3(0, 15, 0), new Vector3(30, 60, 30), UeRotationToUnity(new Vector3(0, 90.82417f, -117.2956f)));
        CreateStageMesh(stage.transform, "Floor", "Plane", floorMaterial, new Vector3(0, -.06f, 0), Vector3.one * 20, Quaternion.identity);
        AssetDatabase.SaveAssets();
    }

    static void BuildPreviewLighting(Transform viewerRoot)
    {
        var lighting = new GameObject("Lighting"); lighting.transform.SetParent(viewerRoot, false);
        var keyObject = new GameObject("PreviewKeyLight"); keyObject.transform.SetParent(lighting.transform, false);
        keyObject.transform.localRotation = Quaternion.Euler(50, -145, 0);
        var key = keyObject.AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 1.0f; key.color = new Color(1, .96f, .92f, 1);
        key.shadows = LightShadows.None; key.renderMode = LightRenderMode.ForcePixel;
        var fillObject = new GameObject("PreviewFillLight"); fillObject.transform.SetParent(lighting.transform, false);
        fillObject.transform.localRotation = Quaternion.Euler(-25, 35, 0);
        var fill = fillObject.AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = .18f; fill.color = new Color(.3f, .45f, 1, 1);
        fill.shadows = LightShadows.None; fill.renderMode = LightRenderMode.ForcePixel;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.025f, .03f, .05f, 1);
        RenderSettings.ambientIntensity = 1;
    }

    static void CreateStageMesh(Transform parent, string name, string meshName, Material material, Vector3 position, Vector3 scale, Quaternion rotation)
    {
        var stageObject = new GameObject(name); stageObject.transform.SetParent(parent, false);
        stageObject.transform.localPosition = position; stageObject.transform.localScale = scale; stageObject.transform.localRotation = rotation;
        var filter = stageObject.AddComponent<MeshFilter>(); filter.sharedMesh = WuwaEnvironmentMeshImport.Load(meshName);
        var renderer = stageObject.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
    }

    static Material EnvironmentMaterial(string name, string shaderName)
    {
        var path = EnvironmentRoot + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find(shaderName);
        if (!shader) throw new InvalidOperationException("Environment shader is missing: " + shaderName);
        if (!material) { material = new Material(shader) { name = name }; AssetDatabase.CreateAsset(material, path); }
        material.shader = shader;
        return material;
    }

    static Texture2D EnvironmentTexture(string name)
        => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/WuwaPreview/External/Environment/Textures/" + name + ".png");

    static void ConfigureEnvironmentTexture(string name, bool srgb)
    {
        var path = "Assets/WuwaPreview/External/Environment/Textures/" + name + ".png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!importer) throw new InvalidOperationException("Environment texture is missing: " + path);
        importer.textureType = TextureImporterType.Default; importer.sRGBTexture = srgb;
        importer.textureCompression = TextureImporterCompression.Uncompressed; importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Repeat; importer.filterMode = FilterMode.Bilinear;
        importer.SaveAndReimport();
    }

    static void EnsureFolder(string path)
    {
        var absolute = Path.Combine(Directory.GetCurrentDirectory(), path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(absolute);
    }

    static Quaternion UeRotationToUnity(Vector3 ueEuler)
    {
        var ue = Matrix4x4.Rotate(Quaternion.Euler(ueEuler));
        var map = Matrix4x4.identity; map.m00 = -1; map.m11 = 0; map.m12 = 1; map.m21 = -1; map.m22 = 0;
        var unity = map * ue * map.inverse;
        return Quaternion.LookRotation(new Vector3(unity.m02, unity.m12, unity.m22), new Vector3(unity.m01, unity.m11, unity.m21));
    }

    [MenuItem("HoShader/WUWA/Open Viewer Scene")]
    public static void OpenViewerScene() { EditorSceneManager.OpenScene(ViewerScene); }

    [MenuItem("HoShader/WUWA/Use Forward Character Shader")]
    public static void UseForwardCharacterShader()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene(ViewerScene);
            var actor = GameObject.Find("Suoming");
            var renderer = actor ? actor.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            if (!renderer) throw new InvalidOperationException("Viewer character renderer is missing.");
            var materials = EnsureForwardMaterials(renderer);
            renderer.sharedMaterials = materials;
            EditorSceneManager.SaveScene(scene, ViewerScene); AssetDatabase.SaveAssets();
            File.WriteAllText(Reports + "/forward-materials.json", "{\"scene\":\"" + ViewerScene + "\",\"materials\":" + materials.Length + ",\"shadow\":false,\"ao\":false}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    [MenuItem("HoShader/WUWA/Restore Diagnostic Character Materials")]
    public static void RestoreDiagnosticCharacterMaterials()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene(ViewerScene);
            var actor = GameObject.Find("Suoming");
            var renderer = actor ? actor.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            if (!renderer) throw new InvalidOperationException("Viewer character renderer is missing.");
            var parts = new[] { "Bangs", "Hair", "Face", "Up", "Down", "Cloth", "Eye" };
            renderer.sharedMaterials = parts.Select(part => AssetDatabase.LoadAssetAtPath<Material>("Assets/WuwaPreview/Materials/" + part + ".mat")).ToArray();
            if (renderer.sharedMaterials.Any(material => material == null)) throw new InvalidOperationException("A diagnostic character material is missing.");
            EditorSceneManager.SaveScene(scene, ViewerScene); AssetDatabase.SaveAssets();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    static void CopyTexture(Material source, Material destination, string property)
    {
        if (source && source.HasProperty(property) && destination.HasProperty(property)) destination.SetTexture(property, source.GetTexture(property));
    }

    static Material[] EnsureForwardMaterials(SkinnedMeshRenderer renderer)
    {
        if (!renderer) return Array.Empty<Material>();
        return WuwaNativeMaterialImport.ConfigureMaterials(WuwaNativeMaterialImport.ImportCapture());
    }

    [MenuItem("HoShader/WUWA/Update Native Materials")]
    public static void UpdateNativeMaterials()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene(ViewerScene);
            var viewer = UnityEngine.Object.FindFirstObjectByType<WuwaViewerController>();
            if (!viewer) throw new InvalidOperationException("Viewer is missing.");
            WuwaNativeMaterialImport.ConfigureViewer(viewer);
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    [MenuItem("HoShader/WUWA/Render Viewer Environment Check")]
    public static void RenderViewerEnvironmentCheck()
    {
        try
        {
            Directory.CreateDirectory(Reports);
            EditorSceneManager.OpenScene(ViewerScene);
            var camera = Camera.main;
            if (!camera) throw new InvalidOperationException("Viewer camera is missing.");
            var target = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32);
            target.Create();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            var previous = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
            var path = Reports + "/environment-view.png";
            File.WriteAllBytes(path, image.EncodeToPNG());
            RenderTexture.active = previous; UnityEngine.Object.DestroyImmediate(image); target.Release(); UnityEngine.Object.DestroyImmediate(target);
            File.WriteAllText(Reports + "/environment-view.json", "{\"passed\":true,\"image\":\"" + path + "\",\"scene\":\"" + ViewerScene + "\"}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    [MenuItem("HoShader/WUWA/Render Forward Material Check")]
    public static void RenderForwardMaterialCheck()
    {
        try
        {
            Directory.CreateDirectory(Reports);
            var scene = EditorSceneManager.OpenScene(ViewerScene);
            var actor = GameObject.Find("Suoming");
            var renderer = actor ? actor.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            var camera = Camera.main;
            if (!renderer || !camera) throw new InvalidOperationException("Viewer renderer or camera is missing.");
            var saved = renderer.sharedMaterials;
            renderer.sharedMaterials = EnsureForwardMaterials(renderer);
            var target = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32); target.Create();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            var previous = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
            var path = Reports + "/forward-material-view.png";
            File.WriteAllBytes(path, image.EncodeToPNG());
            renderer.sharedMaterials = saved; EditorSceneManager.SaveScene(scene, ViewerScene);
            RenderTexture.active = previous; UnityEngine.Object.DestroyImmediate(image); target.Release(); UnityEngine.Object.DestroyImmediate(target);
            File.WriteAllText(Reports + "/forward-material-view.json", "{\"passed\":true,\"image\":\"" + path + "\",\"shader\":\"HoShader/WutheringWaves/URP/Character/ForwardRecovered\"}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    public static void ValidateViewer()
    {
        Directory.CreateDirectory(Reports);
        EditorSceneManager.OpenScene(ViewerScene);
        SessionState.SetBool("WUWA.ValidateViewer", true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void ResumeValidation()
    {
        if (SessionState.GetBool("WUWA.ValidateViewer", false))
        {
            validationStage = 0; waitedFrames = 0; Checks.Clear();
            EditorApplication.update += TickValidation;
        }
    }

    static void Assert(bool value, string check)
    {
        if (!value) throw new InvalidOperationException(check);
        Checks.Add(check);
    }

    static void TickValidation()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        if (++waitedFrames < 12) return;
        var viewer = UnityEngine.Object.FindFirstObjectByType<WuwaViewerController>();
        try
        {
            Assert(viewer != null, "Viewer component survived scene reload and PlayMode");
            if (validationStage == 0)
            {
                Assert(viewer.useForwardMaterials, "Viewer defaults to the Forward recovered material mode");
                Assert(viewer.skinnedRenderer.sharedMaterials.All(material => material != null && material.shader != null
                    && material.shader.name == "HoShader/WutheringWaves/URP/Character/ForwardRecovered"),
                    "Runtime character materials use the Forward recovered shader");
                Assert(viewer.motions.Length == 21, "21 motion references survive scene reload");
                Assert(viewer.document && viewer.document.rootVisualElement.childCount > 0, "Runtime UI Toolkit panel populated");
                var viewChoices = viewer.document.rootVisualElement.Q<DropdownField>("debug-view").choices;
                Assert(viewChoices.Count == 12 && viewChoices[0].StartsWith("总和还原"),
                    "Full recovered mode is the first entry and all 11 diagnostic entries remain");
                var picker = viewer.document.rootVisualElement.Q<DropdownField>("debug-view");
                for (int index = 1; index < viewChoices.Count; index++)
                {
                    picker.value = viewChoices[index];
                    Assert(viewer.DebugView == index && !viewer.useForwardMaterials,
                        "Dropdown callback selects diagnostic entry " + index);
                    for (int slot = 0; slot < 7; slot++)
                    {
                        int expected = index < 10 || slot >= 3 && slot <= 5 ? index - 1 : 0;
                        Assert(viewer.skinnedRenderer.sharedMaterials[slot].GetFloat("_ViewMode") == expected,
                            "Diagnostic mapping " + index + " slot " + slot);
                    }
                }
                picker.value = viewChoices[0];
                var native = viewer.skinnedRenderer.GetComponent<WuwaNativeCaptureBinder>();
                Assert(native && native.capture && native.capture.slots.Length == 7, "Native evidence asset survives scene reload");
                for (int slot = 0; slot < 7; slot++)
                {
                    var material = viewer.skinnedRenderer.sharedMaterials[slot];
                    var vectors = material.GetVectorArray("_WuwaNativeMaterial");
                    Assert(material.GetFloat("_WuwaNativeReady") == 1 && vectors.Length == 192
                        && vectors[17] == native.capture.slots[slot].material[17],
                        "Runtime clone restores exact native constant buffer for slot " + slot);
                }
                if (viewer.preserveCapturedPoseOnStart)
                {
                    var binding = viewer.skinnedRenderer.GetComponent<WuwaCapturedPoseBinding>();
                    Assert(binding && binding.IsCaptured, "Viewer starts in the WWMI captured-pose state");
                    Assert(viewer.animator != null && !viewer.animator.enabled, "Animator stays disabled for the captured static pose");
                    Assert(viewer.skinnedRenderer.rootBone == null && viewer.skinnedRenderer.bones.Length == 0,
                        "Captured pose has no animated rootBone or bone array");
                    Assert(viewer.skinnedRenderer.transform.localRotation == Quaternion.identity
                        && viewer.skinnedRenderer.transform.localPosition == Vector3.zero
                        && viewer.skinnedRenderer.transform.localScale == Vector3.one,
                        "Captured pose renderer keeps an identity local transform");
                    File.WriteAllText(Reports + "/runtime-validation.json", JsonUtility.ToJson(new ValidationReport {
                        passed = true, checks = Checks.Distinct().ToArray(), scene = ViewerScene, motions = viewer.motions.Length
                    }, true));
                    SessionState.SetBool("WUWA.ValidateViewer", false); EditorApplication.update -= TickValidation;
                    EditorApplication.Exit(0); return;
                }
                viewer.enabled = false; viewer.enabled = true;
                Assert(viewer.useForwardMaterials && viewer.skinnedRenderer.sharedMaterials.All(m => m.GetFloat("_WuwaNativeReady") == 1),
                    "Viewer disable/enable restores native materials and buffers");
                var stand = Array.FindIndex(viewer.motions, clip => clip.name == "Stand1");
                viewer.SelectMotion(stand); viewer.SetPlaying(false); viewer.SeekNormalized(2.4f / viewer.CurrentMotion.length);
                var mesh = viewer.skinnedRenderer.sharedMesh;
                Assert(mesh.vertexCount == 77701 && mesh.blendShapeCount == 161, "Canonical mesh and all morphs retained");
                Assert(Mathf.Abs(viewer.skinnedRenderer.GetBlendShapeWeight(mesh.GetBlendShapeIndex("E_Close")) - 100) < .05f, "Viewer timeline synchronizes Stand1 blink at 2.4 seconds");
                viewer.SetSpeed(.5f); viewer.SetLoop(true); viewer.SetPlaying(true);
                timeBeforePause = viewer.NormalizedTime; validationStage = 1; waitedFrames = 0;
            }
            else if (validationStage == 1)
            {
                Assert(viewer.NormalizedTime != timeBeforePause, "Animator advances while viewer is playing");
                viewer.SetPlaying(false); timeBeforePause = viewer.NormalizedTime;
                viewer.SetDebugView(10); viewer.SetMaterialSelection(3); viewer.FrameFace();
                Assert(viewer.skinnedRenderer.sharedMaterials[3].GetFloat("_ViewMode") == 9,
                    "Full recovered entry preserves the original Body normal diagnostic index");
                validationStage = 2; waitedFrames = 0;
            }
            else if (validationStage == 2)
            {
                Assert(Mathf.Abs(viewer.NormalizedTime - timeBeforePause) < .001f, "Pause holds animation time");
                viewer.StepFrame(1); Assert(viewer.NormalizedTime != timeBeforePause, "Frame stepping advances one source frame");
                viewer.ResetCamera(); viewer.SetDebugView(0); viewer.SetSpeed(1); viewer.SeekNormalized(0); viewer.SetPlaying(false);
                Assert(viewer.useForwardMaterials, "Selecting the first list entry restores Forward materials");
                validationStage = 3; waitedFrames = 0;
            }
            else if (validationStage == 3)
            {
                File.WriteAllText(Reports + "/runtime-validation.json", JsonUtility.ToJson(new ValidationReport { passed = true, checks = Checks.Distinct().ToArray(), scene = ViewerScene, motions = viewer.motions.Length }, true));
                SessionState.SetBool("WUWA.ValidateViewer", false); EditorApplication.update -= TickValidation;
                EditorApplication.Exit(0);
            }
        }
        catch (Exception error)
        {
            SessionState.SetBool("WUWA.ValidateViewer", false); EditorApplication.update -= TickValidation; Fail(error);
        }
    }

    [Serializable] class ValidationReport { public bool passed; public string scene; public int motions; public string[] checks; }

    [MenuItem("HoShader/WUWA/Build Windows Viewer")]
    public static void BuildPlayer()
    {
        Directory.CreateDirectory(Reports);
        var output = "Builds/WuwaViewer/WuwaViewer.exe";
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ViewerScene }, locationPathName = output,
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        File.WriteAllText(Reports + "/player-build.json", JsonUtility.ToJson(new PlayerBuildReport { result = result.summary.result.ToString(), output = Path.GetFullPath(output), bytes = result.summary.totalSize }, true));
        if (Application.isBatchMode) EditorApplication.Exit(result.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
    [Serializable] class PlayerBuildReport { public string result, output; public ulong bytes; }
    static void Fail(Exception error)
    {
        Directory.CreateDirectory(Reports); File.WriteAllText(Reports + "/failure.txt", error.ToString()); Debug.LogException(error);
        if (Application.isBatchMode) EditorApplication.Exit(1);
    }
}
