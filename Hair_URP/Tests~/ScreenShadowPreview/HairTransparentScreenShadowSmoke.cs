using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.HairURP.Editor;
using HoShader.SkinStylizedURP.Editor;
using lilToon.URP.Extensions.Shadows;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class HairTransparentScreenShadowSmoke
{
    const string Eligible = "_HAIR_TRANSPARENT_SCREEN_SHADOW_SURFACE";
    const int Size = 192;
    const uint Front = (31u << 8) | 9u, Rear = (77u << 8) | 3u;
    [Serializable] sealed class Row
    {
        public string name;
        public Color hairShadow, hairLit, eyeShadow, eyeLit;
        public float referenceMaximumError;
        [NonSerialized] public Color[] pixels;
    }
    [Serializable] sealed class Report
    {
        public bool passed;
        public string api, gpu, error;
        public List<string> compiled = new();
        public List<Row> rows = new();
    }

    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("HO_HAIR_STANDARD_TRANSPARENT_OUTPUT");
        if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null
            || QualitySettings.activeColorSpace != ColorSpace.Linear
            || !Directory.Exists(output) || File.Exists(Path.Combine(output, "report.json")))
            throw new InvalidOperationException("Use an isolated Linear batch host with a GPU and a fresh output directory.");
        var report = new Report { api = SystemInfo.graphicsDeviceType.ToString(), gpu = SystemInfo.graphicsDeviceName };
        bool previousAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var hair = Shader.Find("Ho/Hair/URP/Hair");
            Need(hair != null, "Missing Hair");
            VerifyBindings(hair, report);
            VerifyPixels(hair, report, output);
            report.passed = true;
        }
        catch (Exception error) { report.error = error.ToString(); throw; }
        finally { ShaderUtil.allowAsyncCompilation = previousAsync; File.WriteAllText(Path.Combine(output, "report.json"), JsonUtility.ToJson(report, true)); }
        Debug.Log("HO_HAIR_TRANSPARENT_PREVIEW_OK");
    }

    static void VerifyBindings(Shader shader, Report report)
    {
        var sub = ShaderUtil.GetShaderData(shader).GetSubshader(0);
        var forward = Enumerable.Range(0, sub.PassCount).Select(sub.GetPass).First(pass => pass.Name == "Forward");
        string[] oldKeys = { "_MAIN_LIGHT_SHADOWS", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS", "_SURFACE_TYPE_TRANSPARENT", HairMaterialUtility.ScreenShadowPreviewKeyword };
        var legacy = forward.CompileVariant(ShaderType.Fragment, oldKeys, ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, true);
        var layered = forward.CompileVariant(ShaderType.Fragment, oldKeys.Append(Eligible).ToArray(), ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, true);
        Need(legacy.Success && layered.Success, "Both transparent fragments must compile: " + string.Join("; ", layered.Messages.Select(m => m.message)));
        var oldNames = legacy.ResourceBindings.Select(resource => resource.Name).ToHashSet();
        var newNames = layered.ResourceBindings.Select(resource => resource.Name).ToHashSet();
        Need(oldNames.Contains("_MainLightShadowmapTexture") && oldNames.Contains("_AdditionalLightsShadowmapTexture")
             && !oldNames.Contains("_HoShadowsLayerSurface0"), "Ineligible requested preview must use the old bindings.");
        Need(newNames.Contains("_HoShadowsLayerSurface0") && newNames.Contains("_HoShadowsLayerVisibility1")
             && !newNames.Contains("_MainLightShadowmapTexture") && !newNames.Contains("_AdditionalLightsShadowmapTexture"),
             "Eligible transparent variant must exclusively bind layered receiver textures.");
        report.compiled.Add("early/request-only: both native shadow atlases");
        report.compiled.Add("late/user validated: layered surfaces, zero native atlas bindings");
        var candidate = Enumerable.Range(0, sub.PassCount).Select(sub.GetPass).First(pass => pass.Name == "HO_TRANSPARENT_SHADOW_RECEIVER");
        var gather = candidate.CompileVariant(ShaderType.Fragment, new[] { HairMaterialUtility.ScreenShadowPreviewKeyword, Eligible },
            ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, true);
        Need(gather.Success && gather.ResourceBindings.Any(binding => binding.Name == "_HoShadowReceiverOpaqueDepth"),
            "The eligible gather variant must declare its depth input: " + string.Join("; ", gather.Messages.Select(m => m.message)));
        report.compiled.Add("gather: eligible fragment uses opaque depth");
    }

    static void VerifyPixels(Shader shader, Report report, string output)
    {
        var owned = new List<Object>();
        T Keep<T>(T obj) where T : Object { owned.Add(obj); return obj; }
        var renderer = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
        renderer.renderingMode = RenderingMode.Forward;
        renderer.copyDepthMode = CopyDepthMode.AfterOpaques;
        var feature = Keep(ScriptableObject.CreateInstance<HoShadowsRendererFeature>());
        feature.TransparentEyeShadowsEnabled = true;
        renderer.rendererFeatures.Add(feature);
        var pipeline = Keep(UniversalRenderPipelineAsset.Create(renderer));
        pipeline.msaaSampleCount = 1;
        pipeline.shadowDistance = 20;
        pipeline.shadowCascadeCount = 1;
        var serialized = new SerializedObject(pipeline);
        serialized.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        serialized.FindProperty("m_MainLightShadowmapResolution").intValue = 512;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var previousGraphics = GraphicsSettings.defaultRenderPipeline;
        var previousQuality = QualitySettings.renderPipeline;
        var previousSun = RenderSettings.sun;
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        var root = Keep(new GameObject("Hair standard transparent shadow witness"));
        try
        {
            void Surface(Material m, Color color)
            {
                m.SetColor("_BaseColor", color);
                m.SetFloat("_UseShadow", 1);
                m.SetFloat("_ShadowReceive", 1);
                m.SetColor("_ShadowColor", new Color(.05f, .05f, .05f, 1));
                m.SetColor("_Shadow2ndColor", Color.clear);
                m.SetFloat("_UseSpecular", 0);
                m.SetFloat("_UseEnvironmentLighting", 0);
            }
            var first = Keep(new Material(shader));
            var second = Keep(new Material(shader));
            Surface(first, Color.red);
            Surface(second, Color.blue);
            foreach (var mat in new[] { first, second })
            {
                HairMaterialUtility.SetSurfaceMode(mat, HairMaterialUtility.SurfaceMode.Transparent);
                Need(!mat.IsKeywordEnabled(HairMaterialUtility.ScreenShadowPreviewKeyword) && !mat.IsKeywordEnabled(Eligible),
                    "New transparent Hair must leave the preview disabled.");
                mat.SetFloat("_Opacity", .7f);
                mat.SetFloat("_ReceiveShadowStrength", 1f);
                HairMaterialUtility.SetScreenShadowPreview(mat, true);
                Need(mat.renderQueue == 3000 && mat.IsKeywordEnabled(Eligible) && mat.GetFloat("_HoRPShadowMode") == 2, "Canonical Hair preview keeps Full and queue 3000.");
            }
            var eye = Keep(new Material(Shader.Find("Ho/Skin/URP/Eye")));
            Surface(eye, new Color(.2f, 1, .3f, .83f));
            eye.SetFloat("_SurfaceMode", 2);
            eye.SetFloat("_ShadowMode", 1);
            EyeMaterialUtility.SyncMaterial(eye);
            eye.EnableKeyword(HairMaterialUtility.ScreenShadowPreviewKeyword);

            MeshRenderer Mesh(PrimitiveType shape, Vector3 pos, Vector3 scale, Material mat, uint owner)
            {
                var gameObject = GameObject.CreatePrimitive(shape);
                gameObject.transform.SetParent(root.transform, false);
                gameObject.transform.localPosition = pos;
                gameObject.transform.localScale = scale;
                var mesh = gameObject.GetComponent<MeshRenderer>();
                mesh.sharedMaterial = mat;
                mesh.shadowCastingMode = ShadowCastingMode.Off;
                mesh.SetShaderUserValue(owner);
                return mesh;
            }
            var front = Mesh(PrimitiveType.Quad, new Vector3(0, -.4f, 0), new Vector3(1.65f, .75f, 1), first, Front);
            var back = Mesh(PrimitiveType.Quad, new Vector3(0, -.4f, .44f), new Vector3(1.65f, .75f, 1), second, Rear);
            Mesh(PrimitiveType.Quad, new Vector3(0, .52f, .1f), new Vector3(1.65f, .55f, 1), eye, (63u << 8) | 2u);
            var lit = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            var blocker = Mesh(PrimitiveType.Cube, new Vector3(-.43f, 0, -1.4f), new Vector3(.63f, 1.8f, .28f), lit, 0);
            blocker.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            var sun = new GameObject("Hard directional").AddComponent<Light>();
            sun.transform.SetParent(root.transform);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.07f, 0, 1));
            sun.shadowBias = .012f;
            sun.shadowNormalBias = 0;
            sun.shadows = LightShadows.Hard;
            RenderSettings.sun = sun;
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(root.transform);
            cam.transform.position = new Vector3(0, 0, -6);
            cam.orthographic = true;
            cam.orthographicSize = 1;
            cam.farClipPlane = 24;
            cam.enabled = false;
            cam.allowMSAA = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;

            Need(first.GetFloat("_ReceiveShadowStrength") == 1f && second.GetFloat("_ReceiveShadowStrength") == 1f,
                "Temporary Hair materials must have the authored reception strength before first submit.");
            Capture(report, output, cam, "first-submit");
            Capture(report, output, cam, "second-submit-no-material-writes");
            var both = Capture(report, output, cam, "canonical-both-owners");
            Need(both.hairLit.r - both.hairShadow.r > .2f && both.hairLit.b - both.hairShadow.b > .12f, "Both Hair identities match their own visible shadow.");
            Need(both.eyeLit.g - both.eyeShadow.g > .25f, "Existing Eye tag still collects its own receiver.");
            front.SetShaderUserValue(0);
            var missedFront = Capture(report, output, cam, "wrong-front-owner");
            Need(missedFront.hairShadow.r - both.hairShadow.r > .2f && Mathf.Abs(missedFront.hairShadow.b - both.hairShadow.b) < .025f,
                "Front receiver must never borrow rear owner's shadow.");
            front.SetShaderUserValue(Front);
            back.SetShaderUserValue(0);
            var missedRear = Capture(report, output, cam, "wrong-rear-owner");
            Need(missedRear.hairShadow.b - both.hairShadow.b > .12f && Mathf.Abs(missedRear.hairShadow.r - both.hairShadow.r) < .025f,
                "Rear receiver must never borrow front owner's shadow.");
            back.gameObject.SetActive(false);

            foreach (int queue in new[] { 2000, 2400 })
            {
                first.renderQueue = queue;
                HairMaterialUtility.SyncSurfaceMode(first);
                HairMaterialUtility.SetScreenShadowPreview(first, true);
                Need(first.renderQueue == queue && !first.IsKeywordEnabled(Eligible), "An early alpha material must keep its authored queue and legacy eligibility.");
                var requestOnly = Capture(report, output, cam, $"early-{queue}-preview-request");
                HairMaterialUtility.SetScreenShadowPreview(first, false);
                var legacy = Capture(report, output, cam, $"early-{queue}-legacy");
                for (int i = 0; i < legacy.pixels.Length; ++i)
                    requestOnly.referenceMaximumError = Mathf.Max(requestOnly.referenceMaximumError, Delta(requestOnly.pixels[i], legacy.pixels[i]));
                Need(requestOnly.referenceMaximumError < .001f && first.renderQueue == queue, "Rejected early request must match the old render exactly.");
            }

            first.renderQueue = 3000;
            HairMaterialUtility.SetScreenShadowPreview(first, true);
            Need(first.IsKeywordEnabled(Eligible), "An explicit request restores qualification at queue 3000.");
            first.SetFloat("_UseHoOIT", 1);
            HairMaterialUtility.SyncSurfaceMode(first);
            Need(!first.IsKeywordEnabled(Eligible) && first.renderQueue == 3000, "OIT materials retain the old shadow route.");
            first.SetFloat("_UseHoOIT", 0);
            first.SetFloat("_StencilComp", (int)CompareFunction.Equal);
            HairMaterialUtility.SyncSurfaceMode(first);
            Need(!first.IsKeywordEnabled(Eligible), "A custom stencil comparison is outside preview qualification.");
            first.SetFloat("_StencilComp", (int)CompareFunction.Always);
            HairMaterialUtility.SyncSurfaceMode(first);
            Need(first.IsKeywordEnabled(Eligible) && first.GetFloat("_HoRPShadowMode") == 2,
                "Revalidation restores qualification without altering Cast Scope.");
            HairMaterialUtility.SetScreenShadowPreview(first, false);
            Need(!first.IsKeywordEnabled(Eligible) && first.renderQueue == 3000,
                "Disabling the request removes qualification and keeps the authored queue.");
        }
        finally
        {
            RenderSettings.sun = previousSun;
            GraphicsSettings.defaultRenderPipeline = previousGraphics;
            QualitySettings.renderPipeline = previousQuality;
            for (int i = owned.Count - 1; i >= 0; --i) Object.DestroyImmediate(owned[i]);
        }
    }

    static Row Capture(Report report, string output, Camera camera, string name)
    {
        var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var image = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
        var previous = RenderTexture.active;
        try
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Need(RenderPipeline.SupportsRenderRequest(camera, request), "No single-camera capture");
            Debug.Log("Hair transparent capture " + name);
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            image.Apply(false);
            var row = new Row { name = name, hairShadow = image.GetPixel(60, 57), hairLit = image.GetPixel(134, 57),
                eyeShadow = image.GetPixel(60, 146), eyeLit = image.GetPixel(134, 146), pixels = image.GetPixels() };
            report.rows.Add(row);
            File.WriteAllBytes(Path.Combine(output, name + ".exr"), image.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
            Debug.Log($"Hair transparent {name} hair={row.hairShadow}/{row.hairLit} eye={row.eyeShadow}/{row.eyeLit}");
            return row;
        }
        finally { RenderTexture.active = previous; Object.DestroyImmediate(image); Object.DestroyImmediate(target); }
    }

    static float Delta(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
    static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }

}
