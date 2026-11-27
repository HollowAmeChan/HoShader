using System;
using System.Collections.Generic;
using System.IO;
using HoShader.SkinStylizedURP.Editor;
using lilToon.URP.Extensions.Shadows;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class HoEyeScreenShadowChecks
{
    private const int Size = 128;

    [Serializable] private sealed class Report
    {
        public string api, error;
        public bool passed;
        public float directionalChange, directionalRestore, zWriteDifference, localChange, mainLocalDifference;
    }

    public static void Run()
    {
        string directory = Environment.GetEnvironmentVariable("HO_SHADOWS_EYE_OUTPUT");
        if (!Directory.Exists(directory) || File.Exists(Path.Combine(directory, "eye-screen-shadow.json")))
            throw new InvalidOperationException("Use a fresh isolated output directory.");
        var report = new Report { api = SystemInfo.graphicsDeviceType.ToString() };
        bool async = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Verify(report, directory);
            report.passed = true;
        }
        catch (Exception error)
        {
            report.error = error.ToString();
            throw;
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = async;
            File.WriteAllText(Path.Combine(directory, "eye-screen-shadow.json"), JsonUtility.ToJson(report, true));
        }
        Debug.Log("HO_TRANSPARENT_EYE_SCREEN_SHADOW_OK");
    }

    private static void Verify(Report report, string directory)
    {
        var objects = new List<Object>();
        T Keep<T>(T item) where T : Object { objects.Add(item); return item; }
        var renderer = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
        var feature = Keep(ScriptableObject.CreateInstance<HoShadowsRendererFeature>());
        renderer.renderingMode = RenderingMode.Forward;
        renderer.copyDepthMode = CopyDepthMode.AfterOpaques;
        renderer.shadowTransparentReceive = true;
        renderer.rendererFeatures.Add(feature);
        var pipeline = Keep(UniversalRenderPipelineAsset.Create(renderer));
        pipeline.supportsCameraDepthTexture = true;
        pipeline.msaaSampleCount = 1;
        pipeline.shadowDistance = 18;
        var options = new SerializedObject(pipeline);
        options.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        options.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
        options.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        options.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 1024;
        options.ApplyModifiedPropertiesWithoutUndo();

        var originalGraphics = GraphicsSettings.defaultRenderPipeline;
        var originalQuality = QualitySettings.renderPipeline;
        var originalSun = RenderSettings.sun;
        try
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            var root = Keep(new GameObject("Eye transparent screen shadows"));
            var mat = Keep(new Material(Shader.Find("Ho/Skin/URP/Eye")));
            mat.SetFloat("_SurfaceMode", 2);
            mat.SetFloat("_UseShadow", 1);
            mat.SetFloat("_ShadowMode", 0);
            mat.SetFloat("_ReceiveShadows", 1);
            mat.SetFloat("_UseEnvironmentLighting", 0);
            mat.SetFloat("_UseSpecular", 0);
            mat.SetFloat("_TransparentZWrite", 0);
            mat.SetColor("_BaseColor", new Color(1, 1, 1, .75f));
            mat.SetColor("_ShadowTint", new Color(.08f, .08f, .08f, 1));
            mat.SetFloat("_HoRPShadowMode", 1);
            EyeMaterialUtility.SyncMaterial(mat);
            mat.EnableKeyword("_HO_SHADOWS_SCREEN_PREVIEW");
            var lit = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            Primitive(root.transform, PrimitiveType.Quad, Vector3.zero, new Vector3(3, 3, 1), mat, ShadowCastingMode.Off)
                .SetShaderUserValue((31u << 8) | 9u);
            Primitive(root.transform, PrimitiveType.Cube, new Vector3(-.4f, 0, -1.5f), new Vector3(.65f, 1.3f, .22f), lit, ShadowCastingMode.ShadowsOnly);

            var sun = MakeLight(root.transform, LightType.Directional, Vector3.zero);
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.18f, .22f, 1));
            RenderSettings.sun = sun;
            var spot = MakeLight(root.transform, LightType.Spot, new Vector3(-.55f, .1f, -3.5f));
            spot.spotAngle = 100;
            spot.intensity = 5;
            spot.enabled = false;

            var camera = new GameObject("Eye witness camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0, 0, -6);
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1.2f;
            camera.nearClipPlane = .25f;
            camera.farClipPlane = 22;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowMSAA = false;

            var cameraTarget = Keep(new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear));
            var readback = Keep(new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true));
            Color[] Snapshot(string name)
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = cameraTarget };
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture selected = RenderTexture.active;
                try
                {
                    RenderTexture.active = cameraTarget;
                    readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                    readback.Apply(false);
                    File.WriteAllBytes(Path.Combine(directory, name + ".exr"), readback.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
                    return readback.GetPixels();
                }
                finally { RenderTexture.active = selected; }
            }

            Color[] noProduct = Snapshot("directional-no-product");
            feature.TransparentEyeShadowsEnabled = true;
            Color[] withProduct = Snapshot("directional-main");
            report.directionalChange = Maximum(noProduct, withProduct);
            mat.SetFloat("_TransparentZWrite", 1);
            EyeMaterialUtility.SyncMaterial(mat);
            mat.EnableKeyword("_HO_SHADOWS_SCREEN_PREVIEW");
            report.zWriteDifference = Maximum(withProduct, Snapshot("directional-write-depth"));
            sun.shadows = LightShadows.None;
            report.directionalRestore = Maximum(noProduct, Snapshot("directional-no-cast"));

            sun.enabled = false;
            RenderSettings.sun = null;
            spot.enabled = true;
            Color[] mainLocal = Snapshot("spot-main");
            mat.SetFloat("_HoRPShadowMode", 2);
            Color[] fullLocal = Snapshot("spot-full");
            report.localChange = Maximum(mainLocal, fullLocal);
            spot.shadows = LightShadows.None;
            report.mainLocalDifference = Maximum(mainLocal, Snapshot("spot-full-no-cast"));
            Debug.Log($"P3 Eye directional={report.directionalChange}, zWrite={report.zWriteDifference}, restore={report.directionalRestore}, punctual={report.localChange}, noPunctual={report.mainLocalDifference}");

            Require(report.directionalChange > .025f && report.directionalRestore < .002f, "The Eye uses its own direction shadow and clears the previous light result.");
            Require(report.zWriteDifference < .002f, "The Eye receiver remains stable when the final draw starts writing depth.");
            Require(report.localChange > .025f && report.mainLocalDifference < .002f, "Only Full uses the transparent punctual shadow result.");
            Require(!ShaderUtil.ShaderHasError(mat.shader), "Eye shader compile diagnostic.");
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = originalGraphics;
            QualitySettings.renderPipeline = originalQuality;
            RenderSettings.sun = originalSun;
            for (int index = objects.Count - 1; index >= 0; index--) Object.DestroyImmediate(objects[index]);
        }
    }

    private static MeshRenderer Primitive(Transform parent, PrimitiveType kind, Vector3 position, Vector3 scale,
        Material material, ShadowCastingMode shadow)
    {
        var item = GameObject.CreatePrimitive(kind);
        item.transform.SetParent(parent);
        item.transform.position = position;
        item.transform.localScale = scale;
        var renderer = item.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = shadow;
        return renderer;
    }

    private static Light MakeLight(Transform parent, LightType type, Vector3 position)
    {
        var light = new GameObject(type.ToString()).AddComponent<Light>();
        light.transform.SetParent(parent);
        light.transform.position = position;
        light.type = type;
        light.shadows = LightShadows.Hard;
        light.shadowStrength = 1;
        light.shadowBias = .012f;
        light.shadowNormalBias = 0;
        light.range = 12;
        return light;
    }

    private static float Maximum(Color[] a, Color[] b)
    {
        float maximum = 0;
        for (int index = 0; index < a.Length; index++)
        {
            Color difference = a[index] - b[index];
            maximum = Mathf.Max(maximum, Mathf.Abs(difference.r), Mathf.Abs(difference.g), Mathf.Abs(difference.b));
        }
        return maximum;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
