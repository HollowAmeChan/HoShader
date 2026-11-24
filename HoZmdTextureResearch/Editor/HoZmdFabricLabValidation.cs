using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMDTextureResearch.Editor
{
    /// <summary>GPU readback checks in a feature-free URP renderer; source assets are never saved.</summary>
    public static class HoZmdFabricLabValidation
    {
        [Serializable] class Check
        {
            public string name;
            public bool passed;
            public int changedPixels;
            public float maximumDifference;
        }
        [Serializable] class Report
        {
            public string schema = "hozmd-fabric-lab-gpu-v1";
            public string unityVersion, graphicsDevice, graphicsApi, scene, outputDirectory;
            public string boundary = "Independent URP renderer, scene-linear float readback. Controlled component tests; no whole-game image parity claim.";
            public int width = 1440, height = 810, nonFiniteValues, shaderErrors;
            public bool passed;
            public List<Check> checks = new List<Check>();
            public List<string> errors = new List<string>();
        }
        static string output;
        static Report report;

        public static void BuildExportAndValidate()
        {
            HoZmdFabricLabBuilder.Build();
            HoZmdReferenceUvExporter.Export();
            Validate();
        }

        public static void BuildAndValidate()
        {
            HoZmdFabricLabBuilder.Build();
            Validate();
        }

        public static void ImportAndValidateSample()
        {
            RequireSavedEditorScenes();
            // Invoke the public Package Manager Sample API without introducing an
            // assembly dependency on its optional editor UI module.
            Type sampleType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.PackageManager.UI.Sample", false)).FirstOrDefault(t => t != null);
            if (sampleType == null) throw new InvalidOperationException("The Package Manager Sample API is unavailable.");
            var find = sampleType.GetMethod("FindByPackage", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var samples = (System.Collections.IEnumerable)find.Invoke(null,
                new object[] { "com.hoshader.zmd-texture-research", "0.1.0" });
            object fabric = null;
            foreach (object candidate in samples)
                if ((string)sampleType.GetProperty("displayName").GetValue(candidate) == "Fabric Lab") fabric = candidate;
            if (fabric == null) throw new InvalidDataException("Registered Fabric Lab sample was not found.");
            var import = sampleType.GetMethods().First(m => m.Name == "Import" && m.GetParameters().Length == 1);
            Type optionsType = import.GetParameters()[0].ParameterType;
            object options = Enum.Parse(optionsType, "OverridePreviousImports");
            bool imported = (bool)import.Invoke(fabric, new object[] { options });
            if (!imported) throw new InvalidDataException("Package Manager did not import the sample.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string path = ((string)sampleType.GetProperty("importPath").GetValue(fabric)).Replace('\\', '/');
            if (Path.IsPathRooted(path))
                path = Path.GetRelativePath(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), path).Replace('\\', '/');
            if (!path.StartsWith("Assets/Samples/", StringComparison.Ordinal))
                throw new InvalidDataException("Unexpected Package Manager import path: " + path);
            string old = Environment.GetEnvironmentVariable("HOZMD_FABRIC_SCENE");
            try
            {
                Environment.SetEnvironmentVariable("HOZMD_FABRIC_SCENE", path.Replace('\\', '/') + "/Scenes/FabricLab.unity");
                Validate();
                File.WriteAllText(Path.Combine(output, "sample-import.txt"),
                    "Package Manager public Sample.Import succeeded.\n" + path + "\n");
            }
            finally { Environment.SetEnvironmentVariable("HOZMD_FABRIC_SCENE", old); }
        }

        [MenuItem("HoShader/ZMD Texture Research/Validate saved Fabric Lab")]
        public static void Validate()
        {
            RequireSavedEditorScenes();
            output = Environment.GetEnvironmentVariable("HOZMD_FABRIC_OUTPUT");
            if (string.IsNullOrEmpty(output))
                output = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestResults/HoZmdTextureResearch",
                    "GPU-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")));
            Directory.CreateDirectory(output);
            string scene = Environment.GetEnvironmentVariable("HOZMD_FABRIC_SCENE");
            if (string.IsNullOrEmpty(scene)) scene = "Assets/HoZmdFabricLabStaging/Scenes/FabricLab.unity";
            report = new Report {
                unityVersion = Application.unityVersion, graphicsDevice = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(), scene = scene, outputDirectory = output
            };
            var previousSetup = EditorSceneManager.GetSceneManagerSetup();
            var previousGraphics = GraphicsSettings.defaultRenderPipeline;
            var previousQuality = QualitySettings.renderPipeline;
            UniversalRenderPipelineAsset pipeline = null;
            UniversalRendererData rendererData = null;
            Material probe = null;
            try
            {
                var pngProbe = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                try
                {
                    // Pillow-authored PNG has a white TOP row and black BOTTOM row.
                    pngProbe.LoadImage(Convert.FromBase64String(
                        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAF0lEQVR4nGP8////fwYGBgZGBgYGMAMAQuoE/lEqkhEAAAAASUVORK5CYII="));
                    AddCheck("png_top_row_maps_to_positive_texture_v",
                        pngProbe.GetPixel(0, 0).r < 0.01f && pngProbe.GetPixel(0, 1).r > 0.99f);
                }
                finally { Object.DestroyImmediate(pngProbe); }
                EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AddCheck("renderer_has_no_external_features", rendererData.rendererFeatures.Count == 0);
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                pipeline.msaaSampleCount = 1;
                pipeline.supportsHDR = true;
                pipeline.renderScale = 1f;
                GraphicsSettings.defaultRenderPipeline = pipeline;
                QualitySettings.renderPipeline = pipeline;
                var camera = Object.FindFirstObjectByType<Camera>();
                if (camera == null) throw new InvalidDataException("Fabric Lab has no camera.");
                var cameraData = camera.GetUniversalAdditionalCameraData();
                cameraData.renderPostProcessing = false;
                cameraData.antialiasing = AntialiasingMode.None;
                cameraData.dithering = false;
                cameraData.SetRenderer(0);
                cameraData.requiresColorOption = CameraOverrideOption.Off;
                cameraData.requiresDepthOption = CameraOverrideOption.Off;
                var shader = Shader.Find("HoShader/Research/Fabric Lab");
                if (shader == null) throw new InvalidDataException("Research shader not imported.");
                AddCheck("research_shader_is_supported", shader.isSupported);
                var targets = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                    .Where(r => r.sharedMaterial != null && r.sharedMaterial.shader == shader).ToArray();
                if (targets.Length < 8) throw new InvalidDataException("Expected four swatches and four spheres.");
                var overview = Capture(camera, "01-overview");
                AddCheck("overview_has_surface_variation", DynamicRange(overview) > 0.05f);
                probe = new Material(targets[0].sharedMaterial);
                foreach (var renderer in targets) renderer.sharedMaterial = probe;
                probe.SetFloat("_NormalStrength", 0f);
                probe.SetFloat("_WeaveStrength", 0f);
                probe.SetFloat("_UsePropertiesMap", 0f);
                probe.SetFloat("_EnableSilk", 0f);
                probe.SetFloat("_EnableClearCoat", 0f);
                probe.SetFloat("_Roughness", 0.7f);
                probe.SetFloat("_DebugView", 0);
                var baseline = Capture(camera, "02-base-only");
                probe.SetFloat("_NormalStrength", 1f);
                var normal = Capture(camera, "03-normal");
                Difference("normal_map_has_visible_contribution", baseline, normal);
                probe.SetFloat("_WeaveStrength", 0.45f);
                var weave = Capture(camera, "04-normal-plus-procedural");
                Difference("procedural_weave_has_visible_contribution", normal, weave);
                probe.SetFloat("_WeaveStrength", 0f);
                probe.SetFloat("_UsePropertiesMap", 1f);
                var properties = Capture(camera, "05-properties");
                Difference("properties_map_has_visible_contribution", normal, properties);
                probe.SetFloat("_EnableSilk", 1f);
                probe.SetFloat("_SilkModel", 0f);
                probe.SetFloat("_SilkIntensity", 3f);
                probe.SetFloat("_Anisotropy", 0.8f);
                probe.SetFloat("_SilkTintStrength", 0.15f);
                var silk = Capture(camera, "06-generic-silk");
                Difference("generic_silk_has_visible_contribution", properties, silk);
                probe.SetFloat("_SilkModel", 1f);
                probe.SetFloat("_SilkViewOpacity", 0.5f);
                probe.SetFloat("_SilkSpecularFalloff", 1f);
                probe.SetFloat("_SilkSpecularValue", 1.7f);
                var source = Capture(camera, "07-source-ndf-study");
                Difference("source_ndf_model_differs_from_generic", silk, source);
                probe.SetFloat("_Anisotropy", -0.8f);
                var flipped = Capture(camera, "08-source-axis-swapped");
                Difference("source_anisotropy_axes_are_visible", source, flipped);
                probe.SetFloat("_EnableSilk", 0f);
                probe.SetFloat("_SilkTintStrength", 0f);
                probe.SetFloat("_EnableClearCoat", 1f);
                probe.SetFloat("_CoatRoughness", 0.2f);
                probe.SetFloat("_CoatStrength", 1f);
                var coat = Capture(camera, "09-masked-coat");
                Difference("masked_coat_has_visible_contribution", properties, coat);
                probe.SetFloat("_UseCoatMask", 0f);
                var unmasked = Capture(camera, "10-full-coat");
                Difference("coat_mask_changes_spatial_coverage", coat, unmasked);
                for (int debug = 1; debug <= 6; debug++)
                {
                    probe.SetFloat("_DebugView", debug);
                    Capture(camera, "debug-" + debug);
                }
                var savedPosition = camera.transform.position;
                var savedRotation = camera.transform.rotation;
                float savedSize = camera.orthographicSize;
                probe.SetFloat("_DebugView", 0);
                probe.SetFloat("_EnableClearCoat", 0f);
                probe.SetFloat("_EnableSilk", 1f);
                probe.SetFloat("_SilkModel", 1f);
                var focus = new Vector3(1.02f, 1.54f, 0);
                camera.transform.position = focus + Vector3.back * 10f;
                camera.transform.rotation = Quaternion.identity;
                camera.orthographicSize = 0.68f;
                Capture(camera, "11-close-weave");
                camera.orthographicSize = 7.5f;
                Capture(camera, "12-minified");
                camera.orthographic = false;
                camera.transform.position = focus + new Vector3(3.5f, 0.8f, -4f);
                camera.transform.LookAt(focus);
                Capture(camera, "13-grazing-angle");
                camera.orthographic = true;
                camera.transform.position = savedPosition;
                camera.transform.rotation = savedRotation;
                camera.orthographicSize = savedSize;
                var key = Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
                    .First(l => l.type == LightType.Directional);
                var savedLight = key.transform.rotation;
                key.transform.rotation = Quaternion.Euler(20f, 15f, 0f);
                Capture(camera, "14-light-rotated");
                key.transform.rotation = savedLight;
                probe.SetFloat("_DebugView", 4f);
                probe.SetFloat("_WeaveScale", 256f);
                probe.SetFloat("_WeaveStrength", 1f);
                camera.transform.position = focus + Vector3.back * 10;
                camera.transform.rotation = Quaternion.identity;
                camera.orthographicSize = 20f;
                var filtered = Capture(camera, "15-analytic-weave-minification-gate");
                var center = filtered[(report.height / 2) * report.width + report.width / 2];
                AddCheck("subpixel_procedural_weave_fades_to_flat_height",
                    Mathf.Abs(center.r - 0.5f) < 0.002f && Mathf.Abs(center.g - 0.5f) < 0.002f);
                camera.transform.position = savedPosition;
                camera.transform.rotation = savedRotation;
                camera.orthographicSize = savedSize;
                string privateProperties = Environment.GetEnvironmentVariable("HOZMD_PRIVATE_PROPERTIES");
                if (!string.IsNullOrEmpty(privateProperties))
                {
                    probe.SetTexture("_BaseMap", Texture2D.whiteTexture);
                    probe.SetColor("_BaseColor", new Color(0.5f, 0.5f, 0.5f, 1));
                    probe.SetFloat("_DebugView", 0);
                    probe.SetFloat("_NormalStrength", 0);
                    probe.SetFloat("_WeaveStrength", 0);
                    probe.SetFloat("_UsePropertiesMap", 1);
                    probe.SetFloat("_EnableSilk", 0);
                    probe.SetFloat("_EnableClearCoat", 0);
                    probe.SetFloat("_Roughness", 1);
                    var flat = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
                    flat.SetPixel(0, 0, new Color(0.5f, 1, 1, 1));
                    flat.Apply(false, false);
                    try
                    {
                        camera.transform.position = focus + Vector3.back * 10;
                        camera.transform.rotation = Quaternion.identity;
                        foreach (var file in Directory.GetFiles(privateProperties, "*.png"))
                        {
                            var propertiesTexture = new Texture2D(2, 2, TextureFormat.RGBA32, true, true);
                            try
                            {
                                if (!propertiesTexture.LoadImage(File.ReadAllBytes(file))) throw new InvalidDataException(file);
                                propertiesTexture.wrapMode = TextureWrapMode.Repeat;
                                propertiesTexture.filterMode = FilterMode.Trilinear;
                                propertiesTexture.anisoLevel = 8;
                                propertiesTexture.Apply(true, false);
                                string id = Path.GetFileNameWithoutExtension(file);
                                foreach (float size in new[] { 0.68f, 7.5f })
                                {
                                    string distance = size < 1 ? "near" : "far";
                                    camera.orthographicSize = size;
                                    probe.SetTexture("_PropertiesMap", flat);
                                    var uniform = Capture(camera, "private-flat-" + id + "-" + distance);
                                    probe.SetTexture("_PropertiesMap", propertiesTexture);
                                    var detail = Capture(camera, "private-" + id + "-" + distance);
                                    Difference("private_roughness_" + id + "_" + distance, uniform, detail);
                                }
                            }
                            finally { Object.DestroyImmediate(propertiesTexture); }
                        }
                    }
                    finally { Object.DestroyImmediate(flat); }
                    camera.transform.position = savedPosition;
                    camera.transform.rotation = savedRotation;
                    camera.orthographicSize = savedSize;
                }
                var messages = ShaderUtil.GetShaderMessages(shader);
                foreach (var message in messages)
                    if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        report.errors.Add(message.message + " at " + message.file + ":" + message.line);
                report.shaderErrors = report.errors.Count;
                AddCheck("shader_compiles_without_errors", report.shaderErrors == 0);
                AddCheck("all_rendered_float_values_are_finite", report.nonFiniteValues == 0);
                report.passed = report.checks.All(c => c.passed) && report.errors.Count == 0;
            }
            catch (Exception e)
            {
                report.errors.Add(e.ToString());
                report.passed = false;
            }
            finally
            {
                GraphicsSettings.defaultRenderPipeline = previousGraphics;
                QualitySettings.renderPipeline = previousQuality;
                if (probe != null) Object.DestroyImmediate(probe);
                if (pipeline != null) Object.DestroyImmediate(pipeline);
                if (rendererData != null) Object.DestroyImmediate(rendererData);
                if (previousSetup.Length > 0 && previousSetup.Any(s => s.isLoaded)
                    && previousSetup.Count(s => s.isLoaded && s.isActive) == 1
                    && previousSetup.All(s => !string.IsNullOrEmpty(s.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                File.WriteAllText(Path.Combine(output, "gpu-validation.json"), JsonUtility.ToJson(report, true));
            }
            if (!report.passed) throw new InvalidDataException("Fabric Lab GPU validation failed: " + output);
            Debug.Log("HOZMD_FABRIC_GPU_PASS " + output);
        }

        static Color[] Capture(Camera camera, string name)
        {
            var target = new RenderTexture(report.width, report.height, 24, RenderTextureFormat.ARGBFloat,
                RenderTextureReadWrite.Linear);
            target.Create();
            var previous = RenderTexture.active;
            Texture2D readback = null, display = null;
            try
            {
                for (int i = 0; i < 3; i++)
                    RenderPipeline.SubmitRenderRequest(camera,
                        new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                readback = new Texture2D(report.width, report.height, TextureFormat.RGBAFloat, false, true);
                readback.ReadPixels(new Rect(0, 0, report.width, report.height), 0, 0);
                readback.Apply(false, false);
                var pixels = readback.GetPixels();
                var converted = new Color[pixels.Length];
                for (int i = 0; i < pixels.Length; i++)
                {
                    var p = pixels[i];
                    for (int channel = 0; channel < 4; channel++)
                        if (float.IsNaN(p[channel]) || float.IsInfinity(p[channel])) report.nonFiniteValues++;
                    converted[i] = new Color(Mathf.LinearToGammaSpace(Mathf.Max(p.r, 0f)),
                        Mathf.LinearToGammaSpace(Mathf.Max(p.g, 0f)), Mathf.LinearToGammaSpace(Mathf.Max(p.b, 0f)), 1f);
                }
                display = new Texture2D(report.width, report.height, TextureFormat.RGBA32, false, true);
                display.SetPixels(converted);
                display.Apply(false, false);
                File.WriteAllBytes(Path.Combine(output, name + ".png"), display.EncodeToPNG());
                if (name == "01-overview") File.WriteAllBytes(Path.Combine(output, name + ".exr"),
                    readback.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                if (readback != null) Object.DestroyImmediate(readback);
                if (display != null) Object.DestroyImmediate(display);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        static void RequireSavedEditorScenes()
        {
            if (Application.isBatchMode) return;
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (scene.isDirty || string.IsNullOrEmpty(scene.path))
                    throw new InvalidOperationException("Save all open scenes before validating or importing Fabric Lab. No scene has been changed.");
            }
        }

        static float DynamicRange(Color[] data)
        {
            float low = float.MaxValue, high = float.MinValue;
            foreach (var p in data) { low = Mathf.Min(low, p.r, p.g, p.b); high = Mathf.Max(high, p.r, p.g, p.b); }
            return high - low;
        }
        static void AddCheck(string name, bool passed) => report.checks.Add(new Check { name = name, passed = passed });
        static void Difference(string name, Color[] a, Color[] b)
        {
            int changed = 0;
            float maximum = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float d = Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b));
                if (d > 0.00001f) changed++;
                maximum = Mathf.Max(maximum, d);
            }
            report.checks.Add(new Check { name = name, changedPixels = changed,
                maximumDifference = maximum, passed = changed > 100 && maximum > 0.0001f });
        }
    }
}
