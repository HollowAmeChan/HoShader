using System;
using System.Collections.Generic;
using System.IO;
using HoShader.SkinStylizedURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class SkinFaceRenderChecks
{
    private const int Size = 64;
    private const float SameTolerance = 0.002f;
    private const string FaceKeyword = "_SKIN_FACE_SDF";
    private const string ShaderPath = "Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/Skin.shader";

    public static void Run()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        int outputArgument = Array.IndexOf(arguments, "-skinFaceOutput");
        string output = outputArgument >= 0 ? arguments[outputArgument + 1] : "SkinFaceRenderChecks.json";
        var report = new Report
        {
            unity = Application.unityVersion,
            device = SystemInfo.graphicsDeviceName,
            api = SystemInfo.graphicsDeviceType.ToString(),
            colorSpace = QualitySettings.activeColorSpace.ToString()
        };

        try
        {
            CheckRendering(report);
            report.passed = true;
        }
        catch (Exception error)
        {
            report.error = error.ToString();
            throw;
        }
        finally
        {
            File.WriteAllText(Path.GetFullPath(output), JsonUtility.ToJson(report, true));
        }
    }

    private static void CheckRendering(Report report)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || QualitySettings.activeColorSpace != ColorSpace.Linear)
            throw new InvalidOperationException("Use a Linear Unity project and an active graphics device.");

        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Skin shader is unavailable or has import errors.");
        report.shaderDependencyHash = AssetDatabase.GetAssetDependencyHash(ShaderPath).ToString();

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        using var fixture = new Fixture(shader);
        fixture.SetLightDirection(Vector3.right);
        fixture.Material.DisableKeyword(FaceKeyword);
        Sample baseline = fixture.Render("geometry baseline", report);
        RequireSame(baseline.left, baseline.right, "geometric ramp is uniform on the quad");
        Require(Rgb(baseline.left) > 0.1f, "the Skin pass receives the directional light");

        fixture.Material.EnableKeyword(FaceKeyword);
        Sample noFrame = fixture.Render("SDF enabled without head", report);
        RequireSame(noFrame, baseline, "missing head frame falls back to geometry");

        fixture.Binder.Configure(fixture.Head, fixture.Renderer);
        Sample right = fixture.Render("positive head X", report);
        Require(Rgb(right.right) - Rgb(right.left) > 0.4f, "an unmirrored face grade must visibly affect the quad");

        fixture.SetMap(new Color(0.3f, 0.1f, 0.5f, 1.0f), new Color(0.85f, 0.95f, 0.5f, 0.2f));
        Sample swapped = fixture.Render("R/G swapped", report);
        RequireSame(swapped, right, "R/G exchange preserves the grade");

        fixture.SetMap(new Color(0.3f, 0.1f, 0.5f, 0.2f), new Color(0.85f, 0.95f, 0.5f, 1.0f));
        Sample alphaOnly = fixture.Render("A changed", report);
        RequireSame(alphaOnly, swapped, "Skin Face SDF reads RGB only");

        fixture.SetLightDirection(Vector3.left);
        Sample left = fixture.Render("negative head X", report);
        RequireSame(left.left, right.right, "negative head X mirrors U at the left pixel");
        RequireSame(left.right, right.left, "negative head X mirrors U at the right pixel");

        fixture.Head.rotation = Quaternion.Euler(0.0f, 180.0f, 0.0f);
        fixture.Binder.Refresh();
        Sample rotated = fixture.Render("animated head rotates 180 degrees", report);
        RequireSame(rotated, right, "rotating the head reverses the side selected by the same light");

        fixture.Head.rotation = Quaternion.identity;
        fixture.Binder.Refresh();
        fixture.SetLightDirection(Vector3.up);
        Sample vertical = fixture.Render("head-plane light projection degenerates", report);
        RequireSame(vertical, baseline, "vertical light falls back to the same geometric grade as the side light");

        fixture.Binder.enabled = false;
        fixture.SetLightDirection(Vector3.right);
        Sample disabled = fixture.Render("disabled binder", report);
        RequireSame(disabled, baseline, "disabling the binder restores geometric lighting");

        fixture.Binder.enabled = true;
        fixture.Material.SetFloat("_MainLightStrength", 0.0f);
        fixture.Material.SetFloat("_IndirectStrength", 1.0f);
        fixture.SetAsymmetricProbe();
        fixture.SetMap(new Color(0.5f, 0.5f, 0.25f, 1.0f), new Color(0.5f, 0.5f, 0.25f, 1.0f));
        Sample blueLow = fixture.Render("B low with asymmetric ambient probe", report);
        fixture.SetMap(new Color(0.5f, 0.5f, 0.75f, 1.0f), new Color(0.5f, 0.5f, 0.75f, 1.0f));
        Sample blueHigh = fixture.Render("B high with asymmetric ambient probe", report);
        Require(blueHigh.left.r - blueLow.left.r > 0.1f, "B normal changes the actual Forward ambient response");

        fixture.Material.SetFloat("_FaceGeometryBlend", 1.0f);
        Sample geometryBlend = fixture.Render("geometry blend one", report);
        fixture.Material.DisableKeyword(FaceKeyword);
        Sample noFaceAmbient = fixture.Render("SDF disabled with asymmetric ambient probe", report);
        RequireSame(geometryBlend, noFaceAmbient, "full geometry weight gives the original ambient normal");

        CheckThreeBand(fixture, report);
        Require(!ShaderUtil.ShaderHasError(shader), "Skin shader has no errors after drawing its Face variant");
    }

    private static void CheckThreeBand(Fixture fixture, Report report)
    {
        Material material = fixture.Material;
        material.SetFloat("_ShadowMode", 1.0f);
        material.SetFloat("_MainLightStrength", 1.0f);
        material.SetFloat("_IndirectStrength", 0.0f);
        material.SetFloat("_FaceGeometryBlend", 0.0f);
        material.SetColor("_ShadowBorderColor", Color.black);
        material.SetColor("_ShadowColor", new Color(0.4f, 0.4f, 0.4f, 1.0f));
        material.SetColor("_Shadow2ndColor", new Color(0.1f, 0.1f, 0.1f, 1.0f));
        material.SetFloat("_Shadow2ndBorder", 0.4f);
        fixture.SetMap(new Color(0.0f, 0.1f, 0.5f, 0.2f), new Color(0.9f, 1.0f, 0.5f, 1.0f));
        fixture.SetLightDirection(Vector3.right);
        Sample geometric = fixture.Render("ThreeBand Default", report);
        RequireSame(geometric.left, geometric.right, "default ThreeBand is uniform on the quad");

        material.EnableKeyword(FaceKeyword);
        Sample sdf = fixture.Render("ThreeBand SDF", report);
        Require(Rgb(sdf.right) - Rgb(sdf.left) > 0.4f, "SDF grades enter the ThreeBand kernel");
        material.SetColor("_Shadow3rdColor", new Color(0.0f, 0.8f, 0.0f, 1.0f));
        Sample thirdBand = fixture.Render("ThreeBand SDF with third band", report);
        Require(thirdBand.left.g - sdf.left.g > 0.2f, "the darkest SDF grade responds to third-band color");
        RequireSame(thirdBand.right, sdf.right, "third-band color leaves the SDF lit side alone");
        material.SetColor("_Shadow3rdColor", Color.clear);

        fixture.SetLightDirection(Vector3.left);
        Sample mirrored = fixture.Render("ThreeBand SDF mirrored", report);
        RequireSame(mirrored.left, sdf.right, "ThreeBand mirrors the SDF on the left");
        RequireSame(mirrored.right, sdf.left, "ThreeBand mirrors the SDF on the right");
        fixture.SetLightDirection(Vector3.right);

        material.SetFloat("_FaceGeometryBlend", 1.0f);
        RequireSame(fixture.Render("ThreeBand fully geometric", report), geometric, "ThreeBand uses its geometric coordinates at blend one");
        material.SetFloat("_FaceGeometryBlend", 0.0f);
        fixture.Binder.enabled = false;
        RequireSame(fixture.Render("ThreeBand missing head", report), geometric, "ThreeBand falls back with no head frame");
        fixture.Binder.enabled = true;

        material.SetFloat("_UseFaceSdf", 0.0f);
        RequireSame(fixture.Render("ThreeBand Default with active variant", report), geometric, "the serialized lighting model controls SDF even with a retained variant");
        material.SetFloat("_UseFaceSdf", 1.0f);
        material.SetFloat("_UseShadow", 0.0f);
        Sample shadowsOff = fixture.Render("ThreeBand SDF with shadows off", report);
        material.DisableKeyword(FaceKeyword);
        RequireSame(shadowsOff, fixture.Render("ThreeBand Default with shadows off", report), "SDF is bypassed with shadows off");
    }

    private static float Rgb(Color value) => (value.r + value.g + value.b) / 3.0f;

    private static void RequireSame(Color actual, Color expected, string check)
    {
        float error = Mathf.Max(Mathf.Abs(actual.r - expected.r), Mathf.Abs(actual.g - expected.g),
            Mathf.Abs(actual.b - expected.b), Mathf.Abs(actual.a - expected.a));
        Require(error <= SameTolerance, $"{check}, expected {expected}, got {actual}, max error {error}");
    }

    private static void RequireSame(Sample actual, Sample expected, string check)
    {
        RequireSame(actual.left, expected.left, check + " at the left pixel");
        RequireSame(actual.right, expected.right, check + " at the right pixel");
    }

    private static void Require(bool condition, string check)
    {
        if (!condition)
            throw new InvalidOperationException(check);
    }

    private sealed class Fixture : IDisposable
    {
        public readonly Material Material;
        public readonly Transform Head;
        public readonly Renderer Renderer;
        public readonly SkinFaceFrame Binder;

        private readonly UniversalRendererData rendererData;
        private readonly UniversalRenderPipelineAsset pipeline;
        private readonly RenderPipelineAsset previousDefaultPipeline;
        private readonly RenderPipelineAsset previousQualityPipeline;
        private readonly Texture2D map;
        private readonly Texture2D readback;
        private readonly RenderTexture target;
        private readonly Camera camera;
        private readonly Light light;

        public Fixture(Shader shader)
        {
            previousDefaultPipeline = GraphicsSettings.defaultRenderPipeline;
            previousQualityPipeline = QualitySettings.renderPipeline;
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            rendererData.renderingMode = RenderingMode.Forward;
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            RenderSettings.fog = false;

            Material = new Material(shader);
            Material.SetFloat("_Cull", (float)CullMode.Off);
            Material.SetFloat("_IndirectStrength", 0.0f);
            Material.SetFloat("_SpecularStrength", 0.0f);
            Material.SetFloat("_UseFaceSdf", 1.0f);
            Material.SetFloat("_UseShadow", 1.0f);
            Material.SetColor("_ShadowTint", new Color(0.12f, 0.12f, 0.12f, 1.0f));

            map = new Texture2D(2, 1, TextureFormat.RGBAFloat, false, true)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            SetMap(new Color(0.1f, 0.3f, 0.5f, 1.0f), new Color(0.95f, 0.85f, 0.5f, 0.2f));
            Material.SetTexture("_FaceSdfMap", map);

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Renderer = quad.GetComponent<Renderer>();
            Renderer.sharedMaterial = Material;
            Head = new GameObject("Face Frame").transform;
            Binder = Head.gameObject.AddComponent<SkinFaceFrame>();

            camera = new GameObject("Face Camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(0.0f, 0.0f, -3.0f);
            camera.orthographic = true;
            camera.orthographicSize = 0.49f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = true;

            light = new GameObject("Face Main Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.None;
            RenderSettings.sun = light;

            target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            Require(target.Create(), "Could not create the test render target.");
            readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
        }

        public void SetMap(Color left, Color right)
        {
            map.SetPixels(new[] { left, right });
            map.Apply(false);
        }

        public void SetLightDirection(Vector3 direction)
        {
            Vector3 up = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            light.transform.rotation = Quaternion.LookRotation(-direction, up);
        }

        public void SetAsymmetricProbe()
        {
            var harmonics = new SphericalHarmonicsL2();
            harmonics.AddAmbientLight(new Color(0.3f, 0.3f, 0.3f));
            harmonics.AddDirectionalLight(Vector3.right, Color.red, 1.0f);
            var block = new MaterialPropertyBlock();
            Renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
            Renderer.GetPropertyBlock(block);
            block.CopySHCoefficientArraysFrom(new[] { harmonics });
            Renderer.SetPropertyBlock(block);
        }

        public Sample Render(string name, Report report)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "Universal Render Pipeline camera render request is unavailable.");
            RenderPipeline.SubmitRenderRequest(camera, request);

            RenderTexture previousTarget = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
                var sample = new Sample
                {
                    name = name,
                    left = readback.GetPixel(Size / 4, Size / 2),
                    right = readback.GetPixel(Size * 3 / 4 - 1, Size / 2)
                };
                report.samples.Add(sample);
                Require(Mathf.Abs(sample.left.a - 1.0f) <= SameTolerance
                    && Mathf.Abs(sample.right.a - 1.0f) <= SameTolerance, name + " must cover both probe pixels");
                return sample;
            }
            finally
            {
                RenderTexture.active = previousTarget;
            }
        }

        public void Dispose()
        {
            GraphicsSettings.defaultRenderPipeline = previousDefaultPipeline;
            QualitySettings.renderPipeline = previousQualityPipeline;
            Object.DestroyImmediate(Head.gameObject);
            Object.DestroyImmediate(Renderer.gameObject);
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(light.gameObject);
            Object.DestroyImmediate(Material);
            Object.DestroyImmediate(map);
            Object.DestroyImmediate(readback);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(rendererData);
        }
    }

    [Serializable]
    private sealed class Sample
    {
        public string name;
        public Color left;
        public Color right;
    }

    [Serializable]
    private sealed class Report
    {
        public string unity;
        public string device;
        public string api;
        public string colorSpace;
        public string shaderDependencyHash;
        public bool passed;
        public string error;
        public List<Sample> samples = new();
    }
}
