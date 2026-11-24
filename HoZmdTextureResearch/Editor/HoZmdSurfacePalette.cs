using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMDTextureResearch.Editor
{
    /// <summary>Original fabric structures, fiber-axis experiments and smooth-film comparisons.</summary>
    public static class HoZmdSurfacePalette
    {
        const string Stage = "Assets/HoZmdSurfacePaletteStaging";
        const string ShaderName = "HoShader/Research/Fabric Lab";
        static readonly string[] Types = { "Twill", "Herringbone", "RibKnit", "Satin" };
        static readonly string[] Maps = { "BaseColor", "Normal", "Properties", "Mask", "Direction" };
        static readonly float[] Columns = { -3.15f, -1.05f, 1.05f, 3.15f };

        [Serializable] class Check { public string name; public bool passed; public int changedPixels; public float maximumDifference; }
        [Serializable] class NormalInput { public string studyId, path, sha256; public int width, height; }
        [Serializable] class NormalInputs { public List<NormalInput> inputs; }
        [Serializable] class Report
        {
            public string schema = "hozmd-surface-palette-gpu-v1";
            public string unityVersion, graphicsDevice, graphicsApi, scene, outputDirectory;
            public string boundary = "Original procedural geometry and independent URP material controls; no game-image parity claim.";
            public int nonFiniteValues, shaderErrors;
            public bool passed;
            public List<Check> checks = new List<Check>();
            public List<string> errors = new List<string>();
            public List<NormalInput> privateNormalInputs = new List<NormalInput>();
        }
        static string output;
        static Report report;

        static void SavedScenesOnly()
        {
            if (Application.isBatchMode) return;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isDirty || string.IsNullOrEmpty(scene.path))
                    throw new InvalidOperationException("Save all open scenes before building, importing or validating Surface Palette.");
            }
        }

        static bool CanRestore(SceneSetup[] setup)
        {
            return setup != null && setup.Length > 0 && setup.Any(s => s.isLoaded)
                && setup.Count(s => s.isLoaded && s.isActive) == 1
                && setup.All(s => !string.IsNullOrEmpty(s.path));
        }

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static string PackageRoot()
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException("Research shader is unavailable.");
            return UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetDatabase.GetAssetPath(shader)).resolvedPath;
        }

        [MenuItem("HoShader/ZMD Texture Research/Build Surface Palette staging scene")]
        public static void Build()
        {
            SavedScenesOnly();
            // This also enforces the dedicated research-host allowlist and configures
            // its feature-free URP assets. It never writes the package sample.
            HoZmdFabricLabBuilder.Build();
            string source = Path.Combine(PackageRoot(), "Samples~/SurfacePalette/Textures");
            foreach (string sub in new[] { "Textures", "Materials", "Meshes", "Scenes" }) Folder(Stage + "/" + sub);
            foreach (string type in Types)
                foreach (string map in Maps)
                {
                    string filename = type + "_" + map + ".png";
                    File.Copy(Path.Combine(source, filename), Path.GetFullPath(Path.Combine(Application.dataPath, "..", Stage, "Textures", filename)), true);
                }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string type in Types)
                foreach (string map in Maps)
                {
                    string path = Stage + "/Textures/" + type + "_" + map + ".png";
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = map == "BaseColor";
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.mipmapEnabled = true;
                    importer.filterMode = FilterMode.Trilinear;
                    importer.anisoLevel = 8;
                    importer.SaveAndReimport();
                }
            string meshPath = Stage + "/Meshes/CurvedSwatch.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) == null)
                AssetDatabase.CopyAsset("Assets/HoZmdFabricLabStaging/Meshes/CurvedWovenSwatch.asset", meshPath);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null) throw new InvalidDataException("Curved swatch mesh is missing.");
            var materials = new Material[3, 4];
            for (int row = 0; row < 3; row++) for (int column = 0; column < 4; column++)
            {
                string name = Types[column] + "_" + new[] { "Normal", "Silk", "Coated" }[row];
                string path = Stage + "/Materials/" + name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) { material = new Material(Shader.Find(ShaderName)); AssetDatabase.CreateAsset(material, path); }
                Configure(material, Types[column], row, Stage + "/Textures/");
                material.name = name;
                EditorUtility.SetDirty(material);
                materials[row, column] = material;
            }
            var previous = EditorSceneManager.GetSceneManagerSetup();
            bool restore = CanRestore(previous);
            try
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, restore ? NewSceneMode.Additive : NewSceneMode.Single);
                SceneManager.SetActiveScene(scene);
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.22f, .24f, .27f);
                RenderSettings.fog = false;
                for (int column = 0; column < 4; column++)
                {
                    Label(Types[column].ToUpperInvariant(), new Vector3(Columns[column], 3.8f, -.15f), .037f);
                    for (int row = 0; row < 3; row++)
                    {
                        float y = 2.85f - row * 1.8f;
                        var panel = new GameObject(Types[column] + " / " + new[] { "Micro normal", "Directional silk", "Smooth coating" }[row]);
                        panel.transform.position = new Vector3(Columns[column], y, 0);
                        panel.AddComponent<MeshFilter>().sharedMesh = mesh;
                        panel.AddComponent<MeshRenderer>().sharedMaterial = materials[row, column];
                    }
                    var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphere.name = Types[column] + " angular response";
                    sphere.transform.position = new Vector3(Columns[column], -2.13f, 0);
                    sphere.transform.localScale = Vector3.one * .83f;
                    sphere.GetComponent<Renderer>().sharedMaterial = materials[1, column];
                }
                Label("MICRO NORMAL", new Vector3(0, 3.51f, -.15f), .035f);
                Label("DIRECTIONAL SILK", new Vector3(0, 1.71f, -.15f), .035f);
                Label("SMOOTH COATING", new Vector3(0, -.09f, -.15f), .035f);
                Label("ANGULAR RESPONSE", new Vector3(0, -1.55f, -.15f), .035f);
                var key = new GameObject("Neutral key").AddComponent<Light>();
                key.type = LightType.Directional;
                key.intensity = 2.7f;
                key.transform.rotation = Quaternion.Euler(28, -28, 0);
                var camera = new GameObject("Surface Palette Camera").AddComponent<Camera>();
                camera.transform.position = new Vector3(0, .55f, -10);
                camera.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.055f, .065f, .08f);
                camera.orthographic = true;
                camera.orthographicSize = 3.55f;
                camera.allowHDR = true;
                if (!EditorSceneManager.SaveScene(scene, Stage + "/Scenes/SurfacePalette.unity"))
                    throw new IOException("Could not save Surface Palette.");
            }
            finally { if (restore) EditorSceneManager.RestoreSceneManagerSetup(previous); }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("HOZMD_SURFACE_PALETTE_BUILT " + Stage);
        }

        static void Configure(Material material, string type, int row, string textureRoot)
        {
            material.shader = Shader.Find(ShaderName);
            foreach (string map in Maps)
            {
                string property = map == "BaseColor" ? "_BaseMap" : map == "Mask" ? "_CoatMask" : "_" + map + "Map";
                material.SetTexture(property, AssetDatabase.LoadAssetAtPath<Texture2D>(textureRoot + type + "_" + map + ".png"));
                material.SetTextureScale(property, Vector2.one * 2);
                material.SetTextureOffset(property, Vector2.zero);
            }
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_SilkColor", Color.white);
            material.SetFloat("_NormalStrength", row == 1 ? .5f : .7f);
            material.SetFloat("_WeaveStrength", 0);
            material.SetFloat("_UsePropertiesMap", 1);
            material.SetFloat("_Roughness", row == 0 ? .9f : row == 1 ? .68f : .78f);
            material.SetFloat("_Metallic", 0);
            material.SetFloat("_Reflectivity", .6f);
            material.SetFloat("_EnableSilk", row == 1 ? 1 : 0);
            material.SetFloat("_SilkModel", 0);
            material.SetFloat("_SilkIntensity", 1.1f);
            material.SetFloat("_Anisotropy", .8f);
            material.SetFloat("_UseDirectionMap", 1);
            material.SetFloat("_AnisotropyRotation", 0);
            material.SetFloat("_SilkTintStrength", 0);
            material.SetFloat("_EnableClearCoat", row == 2 ? 1 : 0);
            material.SetFloat("_UseCoatMask", 0);
            material.SetFloat("_CoatStrength", 1);
            material.SetFloat("_CoatRoughness", .17f);
            material.SetFloat("_CoatNormalInfluence", 0);
            material.SetFloat("_CoatF0", .04f);
            material.SetFloat("_DebugView", 0);
        }

        static void Label(string text, Vector3 position, float size)
        {
            var label = new GameObject(text).AddComponent<TextMesh>();
            label.transform.position = position;
            label.text = text;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 48;
            label.characterSize = size;
            label.color = Color.white;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.font = font;
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        public static void BuildAndValidate() { Build(); Validate(); }
        public static void ImportAndValidateAllSamples()
        {
            ImportAndValidateSample();
            HoZmdFabricLabValidation.ImportAndValidateSample();
        }

        public static void ImportAndValidateSample()
        {
            SavedScenesOnly();
            Type type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.PackageManager.UI.Sample", false)).FirstOrDefault(t => t != null);
            if (type == null) throw new InvalidOperationException("Package Manager Sample API is unavailable.");
            var samples = (System.Collections.IEnumerable)type.GetMethod("FindByPackage").Invoke(null, new object[] { "com.hoshader.zmd-texture-research", "0.1.0" });
            object sample = null;
            foreach (object candidate in samples)
                if ((string)type.GetProperty("displayName").GetValue(candidate) == "Surface Palette") sample = candidate;
            if (sample == null) throw new InvalidDataException("Surface Palette sample is not registered.");
            var method = type.GetMethods().First(m => m.Name == "Import" && m.GetParameters().Length == 1);
            if (!(bool)method.Invoke(sample, new[] { Enum.Parse(method.GetParameters()[0].ParameterType, "OverridePreviousImports") }))
                throw new IOException("Surface Palette sample import failed.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string path = ((string)type.GetProperty("importPath").GetValue(sample)).Replace('\\', '/');
            if (Path.IsPathRooted(path)) path = Path.GetRelativePath(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), path).Replace('\\', '/');
            if (!path.StartsWith("Assets/Samples/", StringComparison.Ordinal)) throw new InvalidDataException("Unexpected sample import path.");
            string old = Environment.GetEnvironmentVariable("HOZMD_SURFACE_SCENE");
            try
            {
                Environment.SetEnvironmentVariable("HOZMD_SURFACE_SCENE", path + "/Scenes/SurfacePalette.unity");
                Validate();
                File.WriteAllText(Path.Combine(output, "sample-import.txt"), "Package Manager public Sample.Import succeeded.\n" + path + "\n");
            }
            finally { Environment.SetEnvironmentVariable("HOZMD_SURFACE_SCENE", old); }
        }

        [MenuItem("HoShader/ZMD Texture Research/Validate saved Surface Palette")]
        public static void Validate()
        {
            SavedScenesOnly();
            output = Environment.GetEnvironmentVariable("HOZMD_SURFACE_OUTPUT");
            if (string.IsNullOrEmpty(output)) output = Path.GetFullPath("TestResults/HoZmdSurfacePalette/" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            output = Path.GetFullPath(output);
            if (output.StartsWith(Path.GetFullPath(PackageRoot()) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Validation output must be outside the UPM package.");
            Directory.CreateDirectory(output);
            string scene = Environment.GetEnvironmentVariable("HOZMD_SURFACE_SCENE") ?? Stage + "/Scenes/SurfacePalette.unity";
            report = new Report { unityVersion = Application.unityVersion, graphicsDevice = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(), scene = scene, outputDirectory = output };
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var oldGraphics = GraphicsSettings.defaultRenderPipeline;
            var oldQuality = QualitySettings.renderPipeline;
            UniversalRendererData rendererData = null;
            UniversalRenderPipelineAsset pipeline = null;
            Material probe = null;
            Texture2D cancellation = null;
            try
            {
                EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                pipeline.msaaSampleCount = 1;
                pipeline.supportsHDR = true;
                GraphicsSettings.defaultRenderPipeline = pipeline;
                QualitySettings.renderPipeline = pipeline;
                Add("feature_free_urp", rendererData.rendererFeatures.Count == 0);
                var camera = Object.FindFirstObjectByType<Camera>();
                var shader = Shader.Find(ShaderName);
                if (camera == null || shader == null) throw new InvalidDataException("Surface Palette camera/shader missing.");
                Add("shader_supported", shader.isSupported);
                Capture(camera, "01-overview", 1440, 1080);
                Vector3 cameraPosition = camera.transform.position;
                float cameraSize = camera.orthographicSize;
                var panels = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
                var panel = panels.First(r => r.gameObject.name.StartsWith("Twill /", StringComparison.Ordinal));
                Mesh mesh = panel.GetComponent<MeshFilter>().sharedMesh;
                var saved = panels.ToDictionary(r => r, r => r.enabled);
                foreach (var renderer in panels) renderer.enabled = false;
                var testObject = new GameObject("Surface component probe");
                testObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                testObject.AddComponent<MeshRenderer>();
                probe = new Material(shader);
                testObject.GetComponent<MeshRenderer>().sharedMaterial = probe;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.orthographicSize = .82f;
                string textureRoot = Path.GetDirectoryName(Path.GetDirectoryName(AssetDatabase.GetAssetPath(panel.sharedMaterial))).Replace('\\', '/') + "/Textures/";
                foreach (string type in Types)
                {
                    Configure(probe, type, 0, textureRoot);
                    probe.SetFloat("_NormalStrength", 0);
                    var flat = Capture(camera, type + "-flat");
                    probe.SetFloat("_NormalStrength", 1);
                    Difference(type + "_normal", flat, Capture(camera, type + "-normal"));
                    probe.SetFloat("_UsePropertiesMap", 0);
                    var uniform = Capture(camera, type + "-uniform-properties");
                    probe.SetFloat("_UsePropertiesMap", 1);
                    Difference(type + "_properties", uniform, Capture(camera, type + "-properties"));
                    probe.SetFloat("_Roughness", .5f);
                    probe.SetFloat("_EnableSilk", 0);
                    var noSilk = Capture(camera, type + "-no-silk");
                    probe.SetFloat("_EnableSilk", 1);
                    probe.SetFloat("_SilkIntensity", 2);
                    Difference(type + "_silk", noSilk, Capture(camera, type + "-silk"));
                }
                Configure(probe, "Herringbone", 1, textureRoot);
                probe.SetTexture("_BaseMap", Texture2D.whiteTexture);
                probe.SetColor("_BaseColor", new Color(.2f, .2f, .2f, 1));
                probe.SetFloat("_UsePropertiesMap", 0);
                probe.SetFloat("_NormalStrength", 0);
                probe.SetFloat("_Roughness", .4f);
                probe.SetFloat("_SilkIntensity", 3);
                probe.SetFloat("_UseDirectionMap", 0);
                probe.SetFloat("_AnisotropyRotation", 0);
                var zero = Capture(camera, "axis-000");
                probe.SetFloat("_AnisotropyRotation", 90);
                var ninety = Capture(camera, "axis-090");
                Difference("global_axis_rotation", zero, ninety);
                probe.SetFloat("_AnisotropyRotation", 180);
                Equivalent("axial_180_degree_invariance", zero, Capture(camera, "axis-180"));
                probe.SetFloat("_AnisotropyRotation", 0);
                probe.SetFloat("_Anisotropy", -.8f);
                Equivalent("negative_anisotropy_equals_axis_swap", ninety, Capture(camera, "axis-swapped"));
                probe.SetFloat("_Anisotropy", .8f);
                probe.SetFloat("_UseDirectionMap", 1);
                Difference("mapped_chevron_axis", zero, Capture(camera, "axis-map"));
                probe.SetTextureOffset("_DirectionMap", new Vector2(.25f, 0));
                var shifted = Capture(camera, "axis-map-shifted");
                probe.SetTextureOffset("_DirectionMap", Vector2.zero);
                Difference("direction_map_independent_uv_offset", shifted, Capture(camera, "axis-map-unshifted"));
                cancellation = new Texture2D(2, 2, TextureFormat.RGBA32, true, true);
                cancellation.SetPixels(new[] { new Color(.5f, 1, 0, 1), new Color(.5f, 0, 0, 1), new Color(.5f, 0, 0, 1), new Color(.5f, 1, 0, 1) });
                cancellation.Apply(true, false);
                cancellation.filterMode = FilterMode.Trilinear;
                cancellation.wrapMode = TextureWrapMode.Repeat;
                probe.SetTexture("_DirectionMap", cancellation);
                probe.SetTextureScale("_DirectionMap", Vector2.one * 4096);
                var cancelled = Capture(camera, "axis-cancelled-mip");
                probe.SetFloat("_UseDirectionMap", 0);
                probe.SetFloat("_Anisotropy", 0);
                Equivalent("conflicting_axis_mip_becomes_isotropic", cancelled, Capture(camera, "axis-isotropic"));
                Configure(probe, "Twill", 2, textureRoot);
                probe.SetFloat("_CoatNormalInfluence", 0);
                var smoothCoat = Capture(camera, "coat-smooth-film");
                probe.SetFloat("_CoatNormalInfluence", 1);
                Difference("coat_micro_normal_influence", smoothCoat, Capture(camera, "coat-follows-weave"));
                probe.SetFloat("_EnableClearCoat", 0);
                var coatOff = Capture(camera, "coat-off-normal-1");
                probe.SetFloat("_CoatNormalInfluence", 0);
                Equivalent("coat_control_does_not_change_uncoated_base", coatOff, Capture(camera, "coat-off-normal-0"));
                ValidatePrivateNormals(probe, camera, textureRoot);
                Object.DestroyImmediate(testObject);
                foreach (var pair in saved) pair.Key.enabled = pair.Value;
                camera.transform.position = cameraPosition;
                camera.orthographicSize = cameraSize;
                var key = Object.FindFirstObjectByType<Light>();
                key.transform.rotation = Quaternion.Euler(50, 38, 0);
                Capture(camera, "02-light-rotated", 1440, 1080);
                camera.orthographicSize *= 1.9f;
                Capture(camera, "03-minified", 1440, 1080);
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        report.errors.Add(message.message + " at " + message.file + ":" + message.line);
                report.shaderErrors = report.errors.Count;
                Add("no_shader_errors", report.shaderErrors == 0);
                Add("all_float_readbacks_finite", report.nonFiniteValues == 0);
                report.passed = report.checks.All(c => c.passed) && report.errors.Count == 0;
            }
            catch (Exception exception) { report.errors.Add(exception.ToString()); report.passed = false; throw; }
            finally
            {
                if (probe != null) Object.DestroyImmediate(probe);
                if (cancellation != null) Object.DestroyImmediate(cancellation);
                GraphicsSettings.defaultRenderPipeline = oldGraphics;
                QualitySettings.renderPipeline = oldQuality;
                if (pipeline != null) Object.DestroyImmediate(pipeline);
                if (rendererData != null) Object.DestroyImmediate(rendererData);
                if (CanRestore(setup)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                File.WriteAllText(Path.Combine(output, "gpu-validation.json"), JsonUtility.ToJson(report, true));
            }
            if (!report.passed) throw new InvalidDataException("Surface Palette GPU validation failed: " + output);
            Debug.Log("HOZMD_SURFACE_PALETTE_GPU_PASS " + output);
        }

        static void ValidatePrivateNormals(Material probe, Camera camera, string textureRoot)
        {
            string inputRoot = Environment.GetEnvironmentVariable("HOZMD_PRIVATE_NORMAL_STUDIES");
            if (string.IsNullOrEmpty(inputRoot)) return;
            inputRoot = Path.GetFullPath(inputRoot);
            string allowed = Path.GetFullPath(Path.Combine(PackageRoot(), "..", "Tests~", "HoZmdTextureResearch", "PrivateDerivatives"));
            if (!inputRoot.StartsWith(allowed + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Private normal probes must stay in the private research directory.");
            var manifest = JsonUtility.FromJson<NormalInputs>(File.ReadAllText(Path.Combine(inputRoot, "RGBNormalRenderInputs.json")));
            foreach (var input in manifest.inputs)
            {
                string path = Path.GetFullPath(Path.Combine(inputRoot, input.path));
                if (!path.StartsWith(inputRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Normal probe escapes its study directory.");
                byte[] bytes = File.ReadAllBytes(path);
                using (var hasher = System.Security.Cryptography.SHA256.Create())
                    if (BitConverter.ToString(hasher.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant() != input.sha256)
                        throw new InvalidDataException("Normal probe SHA mismatch: " + input.studyId);
                var normal = new Texture2D(2, 2, TextureFormat.RGBA32, true, true);
                try
                {
                    normal.LoadImage(bytes, false);
                    normal.Apply(true, false);
                    normal.wrapMode = TextureWrapMode.Repeat;
                    normal.filterMode = FilterMode.Trilinear;
                    normal.anisoLevel = 8;
                    if (normal.width != input.width || normal.height != input.height)
                        throw new InvalidDataException("Normal probe dimensions changed.");
                    Configure(probe, "Twill", 0, textureRoot);
                    probe.SetTexture("_BaseMap", Texture2D.whiteTexture);
                    probe.SetColor("_BaseColor", new Color(.28f, .28f, .28f, 1));
                    probe.SetFloat("_UsePropertiesMap", 0);
                    probe.SetTexture("_NormalMap", normal);
                    foreach (var distance in new[] { "near", "far" })
                    {
                        camera.orthographicSize = distance == "near" ? .82f : 2.8f;
                        probe.SetFloat("_NormalStrength", 0);
                        var flat = Capture(camera, "private-" + input.studyId + "-" + distance + "-flat");
                        probe.SetFloat("_NormalStrength", 1);
                        Difference("private_normal_" + input.studyId + "_" + distance, flat,
                            Capture(camera, "private-" + input.studyId + "-" + distance));
                    }
                    report.privateNormalInputs.Add(input);
                }
                finally { Object.DestroyImmediate(normal); }
            }
        }

        static Color[] Capture(Camera camera, string name, int width = 800, int height = 600)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            target.Create();
            var previous = RenderTexture.active;
            Texture2D data = null, display = null;
            try
            {
                for (int i = 0; i < 3; i++) RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                data = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
                data.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                data.Apply(false, false);
                var pixels = data.GetPixels();
                var converted = new Color[pixels.Length];
                for (int i = 0; i < pixels.Length; i++)
                {
                    for (int channel = 0; channel < 4; channel++)
                        if (float.IsNaN(pixels[i][channel]) || float.IsInfinity(pixels[i][channel])) report.nonFiniteValues++;
                    converted[i] = new Color(Mathf.LinearToGammaSpace(Mathf.Max(pixels[i].r, 0)),
                        Mathf.LinearToGammaSpace(Mathf.Max(pixels[i].g, 0)), Mathf.LinearToGammaSpace(Mathf.Max(pixels[i].b, 0)), 1);
                }
                display = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
                display.SetPixels(converted);
                display.Apply(false, false);
                File.WriteAllBytes(Path.Combine(output, name + ".png"), display.EncodeToPNG());
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                if (data != null) Object.DestroyImmediate(data);
                if (display != null) Object.DestroyImmediate(display);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
        static void Add(string name, bool passed) => report.checks.Add(new Check { name = name, passed = passed });
        static void Compare(string name, Color[] a, Color[] b, bool equivalent)
        {
            float maximum = 0;
            int changed = 0;
            for (int i = 0; i < a.Length; i++)
            {
                float difference = Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b));
                maximum = Mathf.Max(maximum, difference);
                if (difference > .00001f) changed++;
            }
            report.checks.Add(new Check { name = name, changedPixels = changed, maximumDifference = maximum,
                passed = equivalent ? maximum < .0001f : changed > 100 && maximum > .0001f });
        }
        static void Difference(string name, Color[] a, Color[] b) => Compare(name, a, b, false);
        static void Equivalent(string name, Color[] a, Color[] b) => Compare(name, a, b, true);
    }
}
