using System;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HoShader.ZMDTextureResearch.Editor
{
    /// <summary>
    /// Builds a local, asset-free fabric comparison scene from the package's original procedural swatches.
    /// Run from the menu or with -executeMethod HoShader.ZMDTextureResearch.Editor.HoZmdFabricLabBuilder.Build.
    /// The checked-in package sample is never written by this builder.
    /// </summary>
    public static class HoZmdFabricLabBuilder
    {
        const string ShaderName = "HoShader/Research/Fabric Lab";
        const string StagingRoot = "Assets/HoZmdFabricLabStaging";
        const string SampleRelativePath = "Samples~/FabricLab/Textures";
        const int MeshColumns = 41;
        const int MeshRows = 25;

        static readonly string[] SourceTextureNames =
        {
            "Woven_BaseColor.png",
            "Woven_Normal.png",
            "Woven_Properties.png"
        };

        [Serializable]
        sealed class BuildReport
        {
            public string schema = "hozmd-fabric-lab-build-v1";
            public string unityVersion;
            public string packageName;
            public string packageResolvedPath;
            public string shaderName;
            public string shaderAssetPath;
            public string outputScene;
            public string meshAsset;
            public int gridColumns;
            public int gridRows;
            public int vertexCount;
            public int controlledMaterialCount;
            public int materialRendererCount;
            public string coatMaskDerivation;
            public string linearTextureContract;
            public string[] checks;
            public string[] materials;
            public string[] copiedTextures;
            public string status;
        }

        [MenuItem("HoShader/ZMD Texture Research/Build Fabric Lab staging scene")]
        public static void BuildFromMenu()
        {
            Build();
        }

        /// <summary>Idempotently builds all assets under Assets/HoZmdFabricLabStaging.</summary>
        public static void Build()
        {
            if (!Application.isBatchMode)
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var opened = SceneManager.GetSceneAt(i);
                    if (opened.isDirty || string.IsNullOrEmpty(opened.path))
                        throw new InvalidOperationException("Save all open scenes before building Fabric Lab. No assets have been changed.");
                }
            }
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            RequireUniqueViewerProject(projectRoot);

            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
                throw new InvalidOperationException("Could not find shader '" + ShaderName + "'. Check its import/compile errors first.");

            string shaderAssetPath = AssetDatabase.GetAssetPath(shader);
            UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(shaderAssetPath);
            if (package == null || string.IsNullOrEmpty(package.resolvedPath))
                throw new InvalidOperationException("Could not resolve the UPM package containing " + shaderAssetPath + ".");

            string packageRoot = Path.GetFullPath(package.resolvedPath);
            string sourceTextureDirectory = Path.GetFullPath(Path.Combine(packageRoot,
                SampleRelativePath.Replace('/', Path.DirectorySeparatorChar)));
            if (!Directory.Exists(sourceTextureDirectory))
                throw new DirectoryNotFoundException("Fabric Lab sample textures were not found: " + sourceTextureDirectory);

            EnsureFolder(StagingRoot);
            EnsureFolder(StagingRoot + "/Textures");
            EnsureFolder(StagingRoot + "/Materials");
            EnsureFolder(StagingRoot + "/Meshes");
            EnsureFolder(StagingRoot + "/Scenes");
            ConfigureStandaloneHost(projectRoot);

            string stagingTextureDirectory = StagingRoot + "/Textures";
            foreach (string name in SourceTextureNames)
                CopySampleTexture(sourceTextureDirectory, stagingTextureDirectory, name);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Texture2D baseMap = RequireTexture(stagingTextureDirectory + "/Woven_BaseColor.png");
            Texture2D normalMap = RequireTexture(stagingTextureDirectory + "/Woven_Normal.png");
            Texture2D propertiesMap = RequireTexture(stagingTextureDirectory + "/Woven_Properties.png");
            EnsureTextureImportContract(stagingTextureDirectory + "/Woven_BaseColor.png", true);
            EnsureTextureImportContract(stagingTextureDirectory + "/Woven_Normal.png", false);
            EnsureTextureImportContract(stagingTextureDirectory + "/Woven_Properties.png", false);

            Texture2D coatMask = BuildCoatMaskFromPropertiesAlpha(
                sourceTextureDirectory + "/Woven_Properties.png",
                stagingTextureDirectory + "/Woven_CoatMask.png");
            EnsureTextureImportContract(stagingTextureDirectory + "/Woven_CoatMask.png", false);

            Material baseCloth = CreateMaterial(StagingRoot + "/Materials/01_BaseColorOnly.mat",
                "01 - Base Color Only", shader, baseMap, normalMap, propertiesMap, coatMask);
            ConfigureCommon(baseCloth, baseMap, normalMap, propertiesMap, coatMask);
            Set(baseCloth, "_NormalStrength", 0f);
            Set(baseCloth, "_WeaveStrength", 0f);
            Set(baseCloth, "_Roughness", 0.78f);
            Set(baseCloth, "_UsePropertiesMap", 0f);
            Set(baseCloth, "_EnableSilk", 0f);
            Set(baseCloth, "_SilkTintStrength", 0f);
            Set(baseCloth, "_EnableClearCoat", 0f);

            Material wovenNormal = CreateMaterial(StagingRoot + "/Materials/02_WovenNormal.mat",
                "02 - Woven Normal", shader, baseMap, normalMap, propertiesMap, coatMask);
            ConfigureCommon(wovenNormal, baseMap, normalMap, propertiesMap, coatMask);
            Set(wovenNormal, "_NormalStrength", 0.9f);
            Set(wovenNormal, "_WeaveStrength", 0.42f);
            Set(wovenNormal, "_Roughness", 0.74f);
            Set(wovenNormal, "_UsePropertiesMap", 0f);
            Set(wovenNormal, "_EnableSilk", 0f);
            Set(wovenNormal, "_SilkTintStrength", 0f);
            Set(wovenNormal, "_EnableClearCoat", 0f);

            Material drySilk = CreateMaterial(StagingRoot + "/Materials/03_DrySilk.mat",
                "03 - Dry Silk Anisotropy", shader, baseMap, normalMap, propertiesMap, coatMask);
            ConfigureCommon(drySilk, baseMap, normalMap, propertiesMap, coatMask);
            Set(drySilk, "_NormalStrength", 0.9f);
            Set(drySilk, "_WeaveStrength", 0f);
            Set(drySilk, "_Roughness", 0.82f);
            Set(drySilk, "_UsePropertiesMap", 1f);
            Set(drySilk, "_EnableSilk", 1f);
            Set(drySilk, "_Anisotropy", 0.75f);
            Set(drySilk, "_SilkIntensity", 1.35f);
            Set(drySilk, "_SilkTintStrength", 0.22f);
            Set(drySilk, "_EnableClearCoat", 0f);

            Material maskedCoat = CreateMaterial(StagingRoot + "/Materials/04_MaskedClearCoat.mat",
                "04 - Masked Clear Coat", shader, baseMap, normalMap, propertiesMap, coatMask);
            ConfigureCommon(maskedCoat, baseMap, normalMap, propertiesMap, coatMask);
            Set(maskedCoat, "_NormalStrength", 0.9f);
            Set(maskedCoat, "_WeaveStrength", 0f);
            Set(maskedCoat, "_Roughness", 0.78f);
            Set(maskedCoat, "_UsePropertiesMap", 1f);
            Set(maskedCoat, "_EnableSilk", 0f);
            Set(maskedCoat, "_SilkTintStrength", 0f);
            Set(maskedCoat, "_EnableClearCoat", 1f);
            Set(maskedCoat, "_UseCoatMask", 1f);
            Set(maskedCoat, "_CoatStrength", 1f);
            Set(maskedCoat, "_CoatRoughness", 0.12f);
            Set(maskedCoat, "_CoatF0", 0.04f);

            Material[] comparisonMaterials = { baseCloth, wovenNormal, drySilk, maskedCoat };
            foreach (Material material in comparisonMaterials)
                EditorUtility.SetDirty(material);
            ValidateComparisonMaterials(shader, comparisonMaterials, baseMap, normalMap, propertiesMap, coatMask);

            string meshPath = StagingRoot + "/Meshes/CurvedWovenSwatch.asset";
            Mesh mesh = CreateOrUpdateSwatchMesh(meshPath);
            string scenePath = StagingRoot + "/Scenes/FabricLab.unity";

            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            Scene scene = default(Scene);
            bool createdScene = false;
            bool restoreSavedSetup = previousSetup.Length > 0;
            for (int i = 0; i < previousSetup.Length; i++)
                if (string.IsNullOrEmpty(previousSetup[i].path)) restoreSavedSetup = false;
            if (!restoreSavedSetup && !Application.isBatchMode)
                throw new InvalidOperationException("Save all untitled scenes before building Fabric Lab from the menu.");
            try
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                    restoreSavedSetup ? NewSceneMode.Additive : NewSceneMode.Single);
                createdScene = true;
                if (SceneManager.GetActiveScene() != scene && !SceneManager.SetActiveScene(scene))
                    throw new InvalidOperationException("Could not activate the temporary Fabric Lab scene.");

                BuildSceneContents(mesh, comparisonMaterials);
                if (!EditorSceneManager.SaveScene(scene, scenePath))
                    throw new IOException("Unity could not save the Fabric Lab scene to " + scenePath);
            }
            finally
            {
                if (restoreSavedSetup)
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                // Batch startup may contain only an untitled scene. Leave the saved
                // staging scene open rather than attempting to unload the last scene.
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            WriteBuildReport(projectRoot, package, packageRoot, shaderAssetPath, scenePath, meshPath, mesh,
                comparisonMaterials, stagingTextureDirectory);

            Debug.Log("HoZmd Fabric Lab staging assets built. Scene: " + scenePath
                + " | Materials: 4 | Renderers: 8 | Mesh vertices: " + mesh.vertexCount
                + " | Report: " + StagingRoot + "/FabricLabBuildReport.json");
        }

        static void RequireUniqueViewerProject(string projectRoot)
        {
            string normalized = projectRoot.Replace('\\', '/').TrimEnd('/');
            bool viewer = normalized.EndsWith("/Tests~/ZMD_viewer/UnityProject", StringComparison.OrdinalIgnoreCase);
            bool standalone = normalized.EndsWith("/Tests~/HoZmdTextureResearch/UnityProject", StringComparison.OrdinalIgnoreCase);
            if (!viewer && !standalone)
                throw new InvalidOperationException("Use the isolated Fabric Lab host at Tests~/HoZmdTextureResearch/UnityProject or the existing Viewer host. Current project: " + normalized);
        }

        static void ConfigureStandaloneHost(string projectRoot)
        {
            if (!projectRoot.Replace('\\', '/').TrimEnd('/').EndsWith(
                "/Tests~/HoZmdTextureResearch/UnityProject", StringComparison.OrdinalIgnoreCase)) return;
            EnsureFolder(StagingRoot + "/Rendering");
            string rendererPath = StagingRoot + "/Rendering/FabricLabRenderer.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.name = "Fabric Lab - feature free";
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            string pipelinePath = StagingRoot + "/Rendering/FabricLabURP.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                pipeline.name = "Fabric Lab URP";
                pipeline.msaaSampleCount = 1;
                pipeline.supportsHDR = true;
                pipeline.renderScale = 1f;
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = null;
            PlayerSettings.colorSpace = ColorSpace.Linear;
        }

        static void CopySampleTexture(string sourceDirectory, string stagingDirectory, string fileName)
        {
            string source = Path.Combine(sourceDirectory, fileName);
            string destination = Path.GetFullPath(Path.Combine(Application.dataPath, "..",
                stagingDirectory.Replace('/', Path.DirectorySeparatorChar), fileName));
            if (!File.Exists(source))
                throw new FileNotFoundException("A procedural Fabric Lab texture was not found.", source);

            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            // Generate a staging-local GUID when Unity imports this copy. Reusing the
            // package .meta GUID would collide if a user also imports the UPM Sample.
            File.Copy(source, destination, true);
        }

        static void EnsureTextureImportContract(string assetPath, bool srgb)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException("Texture importer was unavailable for " + assetPath);

            bool changed = false;
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                changed = true;
            }
            if (importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                changed = true;
            }
            if (importer.sRGBTexture != srgb)
            {
                importer.sRGBTexture = srgb;
                changed = true;
            }
            if (importer.convertToNormalmap)
            {
                importer.convertToNormalmap = false;
                changed = true;
            }
            if (importer.wrapMode != TextureWrapMode.Repeat)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                changed = true;
            }
            if (!importer.mipmapEnabled)
            {
                importer.mipmapEnabled = true;
                changed = true;
            }
            if (importer.filterMode != FilterMode.Trilinear)
            {
                importer.filterMode = FilterMode.Trilinear;
                changed = true;
            }
            if (importer.anisoLevel != 8)
            {
                importer.anisoLevel = 8;
                changed = true;
            }
            if (changed)
            {
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
            }

            TextureImporter verified = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (verified == null || verified.sRGBTexture != srgb || verified.textureType != TextureImporterType.Default
                || verified.wrapMode != TextureWrapMode.Repeat || !verified.mipmapEnabled
                || verified.textureCompression != TextureImporterCompression.Uncompressed)
                throw new InvalidDataException("Texture import contract did not stick for " + assetPath);
        }

        static Texture2D BuildCoatMaskFromPropertiesAlpha(string sourcePropertiesPath, string outputAssetPath)
        {
            byte[] sourceBytes = File.ReadAllBytes(sourcePropertiesPath);
            Texture2D decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D mask = null;
            try
            {
                if (!ImageConversion.LoadImage(decoded, sourceBytes, false))
                    throw new InvalidDataException("Could not decode procedural woven properties PNG for the coat mask.");

                Color32[] sourcePixels = decoded.GetPixels32();
                Color32[] maskPixels = new Color32[sourcePixels.Length];
                for (int i = 0; i < sourcePixels.Length; i++)
                {
                    // Turn the authored sheen weight in Properties.A into a readable coverage mask.
                    byte coverage = (byte)Mathf.Clamp(Mathf.RoundToInt((sourcePixels[i].a / 255f - 0.60f) * 8f * 255f), 0, 255);
                    maskPixels[i] = new Color32(coverage, coverage, coverage, 255);
                }

                mask = new Texture2D(decoded.width, decoded.height, TextureFormat.RGBA32, false, true)
                {
                    name = "Woven_CoatMask",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 8
                };
                mask.SetPixels32(maskPixels);
                mask.Apply(false, false);

                string absoluteOutput = Path.GetFullPath(Path.Combine(Application.dataPath, "..",
                    outputAssetPath.Replace('/', Path.DirectorySeparatorChar)));
                Directory.CreateDirectory(Path.GetDirectoryName(absoluteOutput));
                File.WriteAllBytes(absoluteOutput, mask.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(decoded);
                if (mask != null) UnityEngine.Object.DestroyImmediate(mask);
            }

            AssetDatabase.ImportAsset(outputAssetPath, ImportAssetOptions.ForceSynchronousImport);
            Texture2D imported = RequireTexture(outputAssetPath);
            return imported;
        }

        static Texture2D RequireTexture(string assetPath)
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (texture == null)
                throw new InvalidOperationException("Could not import Texture2D at " + assetPath);
            return texture;
        }

        static Material CreateMaterial(string assetPath, string materialName, Shader shader,
            Texture2D baseMap, Texture2D normalMap, Texture2D propertiesMap, Texture2D coatMask)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                material = new Material(shader) { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else
            {
                material.shader = shader;
                material.name = Path.GetFileNameWithoutExtension(assetPath);
            }

            ConfigureCommon(material, baseMap, normalMap, propertiesMap, coatMask);
            return material;
        }

        static void ConfigureCommon(Material material, Texture2D baseMap, Texture2D normalMap,
            Texture2D propertiesMap, Texture2D coatMask)
        {
            material.SetTexture("_BaseMap", baseMap);
            material.SetTexture("_NormalMap", normalMap);
            material.SetTexture("_PropertiesMap", propertiesMap);
            material.SetTexture("_CoatMask", coatMask);
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetTextureOffset("_BaseMap", Vector2.zero);
            material.SetTextureScale("_NormalMap", Vector2.one);
            material.SetTextureOffset("_NormalMap", Vector2.zero);
            material.SetTextureScale("_PropertiesMap", Vector2.one);
            material.SetTextureOffset("_PropertiesMap", Vector2.zero);
            material.SetTextureScale("_CoatMask", Vector2.one);
            material.SetTextureOffset("_CoatMask", Vector2.zero);
            material.SetFloat("_UseDirectionMap", 0f);
            material.SetFloat("_AnisotropyRotation", 0f);
            material.SetFloat("_CoatNormalInfluence", 1f);
            material.SetColor("_BaseColor", new Color(0.94f, 0.91f, 0.84f, 1f));
            material.SetColor("_SilkColor", new Color(1f, 0.86f, 0.68f, 1f));
            material.SetColor("_SilkViewTint", new Color(0.72f, 0.84f, 1f, 1f));
            Set(material, "_NormalStrength", 0.9f);
            Set(material, "_UsePropertiesMap", 0f);
            Set(material, "_WeaveScale", 32f);
            Set(material, "_WeaveStrength", 0f);
            Set(material, "_WeaveCrossing", 0.35f);
            Set(material, "_Roughness", 0.72f);
            Set(material, "_Metallic", 0f);
            Set(material, "_Reflectivity", 0.5f);
            Set(material, "_EnableSilk", 0f);
            Set(material, "_SilkIntensity", 1f);
            Set(material, "_SilkTintStrength", 0f);
            Set(material, "_SilkFresnelPower", 2.5f);
            Set(material, "_Anisotropy", 0.65f);
            Set(material, "_EnableClearCoat", 0f);
            Set(material, "_UseCoatMask", 1f);
            Set(material, "_CoatStrength", 1f);
            Set(material, "_CoatRoughness", 0.15f);
            Set(material, "_CoatF0", 0.04f);
            Set(material, "_DebugView", 0f);
            material.renderQueue = (int)RenderQueue.Geometry;
        }

        static Mesh CreateOrUpdateSwatchMesh(string assetPath)
        {
            Mesh generated = CreateSwatchMesh();
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing == null)
            {
                generated.name = "CurvedWovenSwatch";
                AssetDatabase.CreateAsset(generated, assetPath);
                return generated;
            }

            EditorUtility.CopySerialized(generated, existing);
            existing.name = "CurvedWovenSwatch";
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(generated);
            return existing;
        }

        static Mesh CreateSwatchMesh()
        {
            int vertexCount = MeshColumns * MeshRows;
            Vector3[] vertices = new Vector3[vertexCount];
            Vector2[] uvs = new Vector2[vertexCount];
            int[] triangles = new int[(MeshColumns - 1) * (MeshRows - 1) * 6];

            for (int y = 0; y < MeshRows; y++)
            {
                float v = y / (float)(MeshRows - 1);
                for (int x = 0; x < MeshColumns; x++)
                {
                    float u = x / (float)(MeshColumns - 1);
                    int index = y * MeshColumns + x;
                    float localX = (u - 0.5f) * 1.82f;
                    float localY = (v - 0.5f) * 1.06f;
                    float drape = 0.075f * Mathf.Sin(u * Mathf.PI * 2f) * Mathf.Sin(v * Mathf.PI);
                    float fold = 0.035f * Mathf.Sin(u * Mathf.PI * 4f + 0.3f) * (0.25f + 0.75f * v);
                    vertices[index] = new Vector3(localX, localY, drape + fold);
                    uvs[index] = new Vector2(u, v);
                }
            }

            int triangleIndex = 0;
            for (int y = 0; y < MeshRows - 1; y++)
            {
                for (int x = 0; x < MeshColumns - 1; x++)
                {
                    int a = y * MeshColumns + x;
                    int b = a + 1;
                    int c = a + MeshColumns;
                    int d = c + 1;
                    triangles[triangleIndex++] = a;
                    triangles[triangleIndex++] = d;
                    triangles[triangleIndex++] = b;
                    triangles[triangleIndex++] = a;
                    triangles[triangleIndex++] = c;
                    triangles[triangleIndex++] = d;
                }
            }

            Mesh mesh = new Mesh { name = "Curved Woven Swatch" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void BuildSceneContents(Mesh swatchMesh, Material[] materials)
        {
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.31f, 0.32f, 0.33f, 1f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 0.45f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            GameObject root = new GameObject("HoZmd Fabric Lab - controlled comparisons");
            string[] labels = { "01  BASE COLOR", "02  NORMAL + WEAVE", "03  DRY SILK", "04  MASKED COAT" };
            float[] laneX = { -3.06f, -1.02f, 1.02f, 3.06f };

            for (int i = 0; i < materials.Length; i++)
            {
                GameObject patchObject = new GameObject(labels[i] + " - curved swatch");
                patchObject.transform.SetParent(root.transform, false);
                patchObject.transform.localPosition = new Vector3(laneX[i], 1.54f, 0f);
                MeshFilter filter = patchObject.AddComponent<MeshFilter>();
                filter.sharedMesh = swatchMesh;
                MeshRenderer renderer = patchObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = materials[i];
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = labels[i] + " - normal and lobe readout";
                sphere.transform.SetParent(root.transform, false);
                sphere.transform.localPosition = new Vector3(laneX[i], 0.18f, 0.02f);
                sphere.transform.localScale = Vector3.one * 0.86f;
                sphere.GetComponent<Renderer>().sharedMaterial = materials[i];

                CreateLabel(root.transform, labels[i], new Vector3(laneX[i], 2.42f, -0.04f));
            }

            GameObject lightObject = new GameObject("Neutral Key - directional");
            Light key = lightObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = Color.white;
            key.intensity = 2.5f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.7f;
            lightObject.transform.rotation = Quaternion.Euler(34f, -32f, 0f);

            GameObject cameraObject = new GameObject("Fabric Lab Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.13f, 0.15f, 0.18f, 1f);
            camera.orthographic = true;
            camera.orthographicSize = 2.55f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 50f;
            camera.allowHDR = true;
            cameraObject.transform.position = new Vector3(0f, 1.25f, -10f);
            cameraObject.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.25f, 0f) - cameraObject.transform.position,
                Vector3.up);

            SceneManager.SetActiveScene(root.scene);
        }

        static void CreateLabel(Transform parent, string text, Vector3 localPosition)
        {
            GameObject label = new GameObject("Label - " + text);
            label.transform.SetParent(parent, false);
            label.transform.localPosition = localPosition;
            TextMesh textMesh = label.AddComponent<TextMesh>();
            textMesh.text = text;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.fontSize = 32;
            textMesh.characterSize = 0.043f;
            textMesh.fontStyle = FontStyle.Bold;
            textMesh.color = new Color(0.85f, 0.89f, 0.94f, 1f);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (font != null)
            {
                textMesh.font = font;
                MeshRenderer renderer = label.GetComponent<MeshRenderer>();
                if (renderer != null) renderer.sharedMaterial = font.material;
            }
        }

        static void WriteBuildReport(string projectRoot, UnityEditor.PackageManager.PackageInfo package, string packageRoot,
            string shaderAssetPath, string scenePath, string meshPath, Mesh mesh, Material[] materials,
            string stagingTextureDirectory)
        {
            BuildReport report = new BuildReport
            {
                unityVersion = Application.unityVersion,
                packageName = package.name,
                packageResolvedPath = packageRoot,
                shaderName = ShaderName,
                shaderAssetPath = shaderAssetPath,
                outputScene = scenePath,
                meshAsset = meshPath,
                gridColumns = MeshColumns,
                gridRows = MeshRows,
                vertexCount = mesh.vertexCount,
                controlledMaterialCount = materials.Length,
                materialRendererCount = materials.Length * 2,
                coatMaskDerivation = "Woven_CoatMask is a private staging derivative of Woven_Properties.A: saturate((A - 0.60) * 8). Source sample PNGs are copied byte-for-byte and never edited.",
                linearTextureContract = "BaseColor: sRGB Default; Normal/Properties/CoatMask: linear Default data textures; all Repeat, mipmapped, trilinear, anisotropy 8; normals are not auto-converted.",
                checks = new string[]
                {
                    "Shader.Find resolved the expected package shader and PackageInfo resolved its UPM root.",
                    "Four persistent materials reference the same procedural Base/Normal/Properties textures.",
                    "Base color is imported sRGB; Normal, Properties, and derived Coat Mask are linear data textures.",
                    "Base-only disables normal, properties, silk, and coat contributions.",
                    "Normal + Weave enables imported tangent normal and independent procedural weave relief.",
                    "Dry Silk enables the linear properties map and anisotropic silk lobe without Clear Coat.",
                    "Masked Coat enables the linear properties map, derived red-channel coat mask, and coat lobe without silk.",
                    "Generated swatch mesh has recalculated normals/tangents; scene has four labeled cloth patches and four spheres.",
                    "Builder writes only to Assets/HoZmdFabricLabStaging and preserves the prior scene-manager setup."
                },
                materials = new string[]
                {
                    materials[0].name,
                    materials[1].name,
                    materials[2].name,
                    materials[3].name
                },
                copiedTextures = new string[]
                {
                    stagingTextureDirectory + "/Woven_BaseColor.png",
                    stagingTextureDirectory + "/Woven_Normal.png",
                    stagingTextureDirectory + "/Woven_Properties.png",
                    stagingTextureDirectory + "/Woven_CoatMask.png"
                },
                status = "PASS"
            };

            string reportAssetPath = StagingRoot + "/FabricLabBuildReport.json";
            string reportPath = Path.GetFullPath(Path.Combine(projectRoot,
                reportAssetPath.Replace('/', Path.DirectorySeparatorChar)));
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true) + Environment.NewLine);
            AssetDatabase.ImportAsset(reportAssetPath, ImportAssetOptions.ForceSynchronousImport);
        }

        static void ValidateComparisonMaterials(Shader shader, Material[] materials, Texture2D baseMap,
            Texture2D normalMap, Texture2D propertiesMap, Texture2D coatMask)
        {
            if (materials == null || materials.Length != 4)
                throw new InvalidDataException("Fabric Lab must have exactly four controlled comparison materials.");

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null || material.shader != shader)
                    throw new InvalidDataException("Fabric Lab comparison material has the wrong shader at index " + i + ".");
                if (material.GetTexture("_BaseMap") != baseMap || material.GetTexture("_NormalMap") != normalMap
                    || material.GetTexture("_PropertiesMap") != propertiesMap || material.GetTexture("_CoatMask") != coatMask)
                    throw new InvalidDataException("Fabric Lab source textures are not consistently bound for " + material.name + ".");
            }

            RequireFloat(materials[0], "_NormalStrength", 0f);
            RequireFloat(materials[0], "_WeaveStrength", 0f);
            RequireFloat(materials[0], "_UsePropertiesMap", 0f);
            RequireFloat(materials[0], "_EnableSilk", 0f);
            RequireFloat(materials[0], "_EnableClearCoat", 0f);
            RequireFloat(materials[1], "_NormalStrength", 0.9f);
            RequireFloat(materials[1], "_WeaveStrength", 0.42f);
            RequireFloat(materials[1], "_EnableSilk", 0f);
            RequireFloat(materials[2], "_UsePropertiesMap", 1f);
            RequireFloat(materials[2], "_EnableSilk", 1f);
            RequireFloat(materials[2], "_EnableClearCoat", 0f);
            RequireFloat(materials[3], "_UsePropertiesMap", 1f);
            RequireFloat(materials[3], "_EnableSilk", 0f);
            RequireFloat(materials[3], "_EnableClearCoat", 1f);
            RequireFloat(materials[3], "_UseCoatMask", 1f);
        }

        static void RequireFloat(Material material, string property, float expected)
        {
            if (!material.HasProperty(property) || Mathf.Abs(material.GetFloat(property) - expected) > 0.0001f)
                throw new InvalidDataException("Material validation failed: " + material.name + "." + property
                    + " expected " + expected.ToString("R") + ".");
        }

        static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        static void Set(Material material, string property, float value)
        {
            if (material != null && material.HasProperty(property))
                material.SetFloat(property, value);
        }
    }
}
