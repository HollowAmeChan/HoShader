using System;
using System.IO;
using System.Linq;
using HoShader.EnvironmentURP.Editor;
using lilToon.URP.Extensions.ShadowCast;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class EnvironmentHoShadowSmoke
{
    const int Size = 96;
    const string RedLightName = "Eligible red light";

    public static void Run()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int marker = Array.IndexOf(args, "-environmentEvidence");
        Require(marker >= 0 && marker + 1 < args.Length, "Pass -environmentEvidence <directory>.");
        string evidence = args[marker + 1];
        Directory.CreateDirectory(evidence);

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderPipelineAsset oldDefault = GraphicsSettings.defaultRenderPipeline;
        RenderPipelineAsset oldQuality = QualitySettings.renderPipeline;
        var feature = ScriptableObject.CreateInstance<HoShadowCastRendererFeature>();
        feature.Settings.atlasSize = 1024;
        feature.Settings.pointFaceResolution = 128;
        feature.Settings.spotResolution = 128;
        feature.Settings.secondDirectionalAtlasSize = 512;
        feature.Settings.secondDirectionalCascadeCount = 4;
        feature.Settings.secondDirectionalMaxDistance = 18;
        feature.Settings.secondDirectionalShadowDepth = 35;
        feature.Settings.secondDirectionalShadowStrength = 1;
        feature.Settings.punctualShadowStrength = 0.4f;
        feature.Settings.punctualShadowFadeSpeed = 0.35f;
        feature.Settings.pcssEnabled = false;
        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        renderer.renderingMode = RenderingMode.ForwardPlus;
        renderer.rendererFeatures.Add(feature);
        var pipeline = UniversalRenderPipelineAsset.Create(renderer);
        pipeline.msaaSampleCount = 1;
        pipeline.shadowDistance = 20;
        pipeline.shadowCascadeCount = 1;
        var serialized = new SerializedObject(pipeline);
        serialized.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        serialized.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        serialized.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        try
        {
            var shader = Shader.Find("Ho/Environment/URP/Lit");
            Require(shader != null && shader.isSupported, "Environment shader is available.");
            bool punctual = CheckCase(feature, shader, evidence, "point", false, false);
            bool directional = CheckCase(feature, shader, evidence, "second-directional", true, false);
            bool anchored = CheckCase(feature, shader, evidence, "second-directional-with-point", true, true);
            Require(punctual && directional && anchored && !ShaderUtil.ShaderHasError(shader),
                $"Expected Ho visibility on each eligible light. point={punctual} secondDirectional={directional} secondDirectionalWithPoint={anchored}.");
            Debug.Log($"ENVIRONMENT_HO_SHADOW_GPU_OK {Application.unityVersion} {SystemInfo.graphicsDeviceType}");
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = oldDefault;
            QualitySettings.renderPipeline = oldQuality;
            Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(renderer);
            Object.DestroyImmediate(feature);
        }
    }

    static bool CheckCase(HoShadowCastRendererFeature feature, Shader shader, string evidence,
        string name, bool directionals, bool nativePoint)
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.ambientIntensity = 0;
        RenderSettings.reflectionIntensity = 0;

        var root = new GameObject(name);
        var receiver = new Material(shader);
        var caster = new Material(shader);
        try
        {
            receiver.SetFloat("_SpecularHighlights", 0);
            receiver.SetFloat("_UseShadow", 1);
            receiver.SetColor("_ShadowColor", Color.black);
            receiver.SetColor("_Shadow2ndColor", Color.clear);
            receiver.SetFloat("_ShadowReceive", 1);
            receiver.SetFloat("_EnvironmentReflections", 0);
            EnvironmentShaderGUI.SyncMaterial(caster);

            var plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            plane.name = "Receiver";
            plane.transform.SetParent(root.transform, false);
            plane.transform.localScale = new Vector3(4, 4, 1);
            var meshRenderer = plane.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = receiver;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.name = "Red-only shadow caster";
            blocker.transform.SetParent(root.transform, false);
            blocker.transform.position = new Vector3(-0.75f, 0, -1);
            blocker.transform.localScale = new Vector3(0.65f, 0.7f, 0.2f);
            var casterRenderer = blocker.GetComponent<MeshRenderer>();
            casterRenderer.sharedMaterial = caster;
            casterRenderer.shadowCastingMode = ShadowCastingMode.On;
            // Keep both sides of the caster eligible for Ho's independent renderer list.
            caster.SetFloat("_Cull", (float)CullMode.Off);
            EnvironmentShaderGUI.SyncMaterial(caster);

            Light red = MakeLight(RedLightName, directionals ? LightType.Directional : LightType.Point,
                Color.red, directionals ? 1 : 8, new Vector3(-1.5f, 0, -2), LightShadows.Hard);
            red.transform.rotation = Quaternion.LookRotation(new Vector3(0.75f, 0, 1));
            Light blue = MakeLight("Unaffected blue light", directionals ? LightType.Directional : LightType.Point,
                Color.blue, directionals ? 1 : 8, new Vector3(1.5f, 0, -2), LightShadows.None);
            red.transform.SetParent(root.transform, false);
            blue.transform.SetParent(root.transform, false);
            RenderSettings.sun = directionals ? blue : null;
            if (nativePoint)
                MakeLight("Native point atlas anchor", LightType.Point, Color.green, 0.4f,
                    new Vector3(1.5f, 0, -2), LightShadows.Hard).transform.SetParent(root.transform, false);

            var camera = new GameObject(name + " camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            camera.transform.position = new Vector3(0, 0, -4);
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            camera.farClipPlane = 25;

            Color Render(bool useHo, string label)
            {
                receiver.SetFloat("_HoRPShadowMode", useHo ? 2 : 1);
                EnvironmentShaderGUI.SyncMaterial(receiver);
                return ReadCamera(camera, label == null ? null : Path.Combine(evidence, name + "-" + label + ".png"));
            }

            feature.Settings.enabled = false;
            casterRenderer.enabled = false;
            _ = Render(false, null);
            Color open = Render(false, "unblocked");
            casterRenderer.enabled = true;
            Color native = Render(false, "native");

            feature.Settings.enabled = true;
            Color nativeWithAtlas = Render(false, "native-with-atlas");
            Color ho = Render(true, "ho");
            var diagnostics = HoShadowCastRuntimeDiagnostics.CurrentSnapshot;
            bool producerActive = directionals
                ? Shader.GetGlobalVector("_HoShadowCastSecondDirectionalParams").x > 0.5f && diagnostics.HasSecondDirectionalFrame
                : Shader.GetGlobalFloat("_HoShadowCastActive") > 0.5f && diagnostics.HasFrame;
            bool redAccepted = diagnostics.AcceptedLights.Any(light => light.Name == RedLightName && light.SliceCount > 0);
            bool blueSkipped = diagnostics.SkippedLights.Any(light => light.Name == blue.name)
                || diagnostics.AcceptedLights.All(light => light.Name != blue.name);
            bool urpPunctualShadows = Shader.IsKeywordEnabled("_ADDITIONAL_LIGHT_SHADOWS");

            Shader readbackShader = Shader.Find("Hidden/HoShader/Environment Ho Shadow Readback");
            if (readbackShader != null)
            {
                var readback = new Material(readbackShader);
                try
                {
                    meshRenderer.sharedMaterial = readback;
                    Vector4[] map = Shader.GetGlobalVectorArray("_HoShadowCastAdditionalLightMap");
                    Debug.Log($"ENVIRONMENT_HO_SHADOW_PROBE {name} receiveKeyword={receiver.IsKeywordEnabled("_ENVIRONMENT_HO_SHADOWS")} map={string.Join(", ", map.Take(5))}");
                    for (int i = 0; i < 3; ++i)
                    {
                        readback.SetFloat("_SourceIndex", i);
                        Debug.Log($"ENVIRONMENT_HO_SHADOW_PROBE {name} slot={i} visibility/covered/native/map={ReadCamera(camera, null)}");
                    }
                }
                finally
                {
                    meshRenderer.sharedMaterial = receiver;
                    Object.DestroyImmediate(readback);
                }
            }

            feature.Settings.enabled = false;
            Color fallback = Render(true, "fallback");
            bool reset = Shader.GetGlobalFloat("_HoShadowCastActive") < 0.5f
                && Shader.GetGlobalVector("_HoShadowCastSecondDirectionalParams").x < 0.5f;

            float epsilon = Mathf.Max(0.003f, open.maxColorComponent * 0.02f);
            bool isolated = Mathf.Abs(ho.b - open.b) < epsilon && Mathf.Abs(ho.g - native.g) < epsilon;
            bool matchesNative = Difference(native, fallback) < epsilon && Difference(native, nativeWithAtlas) < epsilon;
            bool changedRed = directionals
                ? ho.r < open.r * 0.75f && Mathf.Abs(native.r - open.r) < epsilon
                : ho.r < open.r * 0.95f && native.r < open.r * 0.25f;
            Debug.Log($"ENVIRONMENT_HO_SHADOW_CASE {name} active={producerActive} redAccepted={redAccepted} blueExcluded={blueSkipped} " +
                $"nativePunctual={urpPunctualShadows} activeLights={diagnostics.LightCount} slices={diagnostics.SliceCount} " +
                $"secondLights={diagnostics.SecondDirectionalLightCount} secondSlices={diagnostics.SecondDirectionalSliceCount} " +
                $"open={open} native={native} ho={ho} fallback={fallback} changedRed={changedRed} isolated={isolated} fallbackEqual={matchesNative} reset={reset}");
            return open.r > 0.05f && open.b > 0.05f && producerActive && redAccepted && blueSkipped
                && changedRed && isolated && matchesNative && reset;
        }
        finally
        {
            feature.Settings.enabled = false;
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(receiver);
            Object.DestroyImmediate(caster);
        }
    }

    static Light MakeLight(string name, LightType type, Color color, float intensity, Vector3 position, LightShadows shadows)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.type = type;
        light.color = color;
        light.intensity = intensity;
        light.transform.position = position;
        light.shadows = shadows;
        light.range = 8;
        light.shadowStrength = 1;
        light.shadowBias = 0.02f;
        light.shadowNormalBias = 0;
        return light;
    }

    static Color ReadCamera(Camera camera, string path)
    {
        var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
        RenderTexture old = RenderTexture.active;
        try
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "Single camera request.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            readback.Apply(false);
            if (path != null)
            {
                var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false, false);
                try
                {
                    image.SetPixels(Array.ConvertAll(readback.GetPixels(), value => value.gamma));
                    image.Apply(false);
                    File.WriteAllBytes(path, image.EncodeToPNG());
                }
                finally
                {
                    Object.DestroyImmediate(image);
                }
            }
            return readback.GetPixel(Size / 2, Size / 2);
        }
        finally
        {
            RenderTexture.active = old;
            Object.DestroyImmediate(readback);
            Object.DestroyImmediate(target);
        }
    }

    static float Difference(Color a, Color b) =>
        Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Environment Ho shadows: " + message);
    }
}
