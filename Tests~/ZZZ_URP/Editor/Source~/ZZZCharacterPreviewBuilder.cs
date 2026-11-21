#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.PackageManager;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace HoShader.ZZZPreview
{
    public static class ZZZCharacterPreviewBuilder
    {
        private const string AssetRoot = "Assets/ZZZPreview";
        private const string FbxAsset = AssetRoot + "/External/Fbx/Avatar_Female_Size00_XiaoZhao_Model.fbx";
        private const string InputManifestPath = AssetRoot + "/Evidence/xiaozhao-unity-input.json";
        private const string ReportRoot = "D:/ZZZ_unpack/work/render-validation";
        private const string ScenePath = AssetRoot + "/Scenes/XiaoZhaoPreview.unity";
        private const string PipelinePath = AssetRoot + "/Settings/ZZZPreviewURP.asset";
        private const string RendererPath = AssetRoot + "/Settings/ZZZPreviewRenderer.asset";
        private const string ShaderName = "HoShader/ZZZ/URP/Character";
        private const string MainClipPrefix = "Avatar_Female_Size00_XiaoZhao_Ani_UI_MainPage_01";

        [Serializable] private sealed class InputManifest
        {
            public int schemaVersion;
            public string gameVersion, characterDisplayName, characterResourceName, excludedTexturePayloads, rendererFeaturePolicy;
            public SourceFbx sourceFbx;
            public TextureInput[] textures;
            public NativeMaterial[] materials;
            public SurfaceRole[] roleAssignment;
            public NativeSubmeshInput[] nativeSubmeshInputs;
        }
        [Serializable] private sealed class NativeSubmeshInput
        {
            public string meshName, relativeEvidencePath, sha256;
            public int vertexCount, indexCount;
            public int[] submeshIndexCounts;
            public string[] rendererMaterialSlots;
        }
        [Serializable] private sealed class NativeSubmeshEvidence
        {
            public int schemaVersion, vertexCount, indexCount;
            public string sourceJsonSha256, sourceJsonPath;
            public float[] vertices, uv0, uv1, uv2, uv3, colors;
            public int[] indices;
            public NativeSubmeshRange[] submeshes;
        }
        [Serializable] private sealed class NativeSubmeshRange
        {
            public long firstByte;
            public int indexCount, baseVertex, firstVertex, vertexCount;
            public string topology;
        }
        [Serializable] private sealed class SubmeshRestorationAudit
        {
            public string renderer, originalMesh, meshName, restoredMeshAsset, sourceEvidence, sourceEvidenceSha256,
                originalSourceJson, originalSourceJsonSha256, triangleKeyConvention, sourceTriangleKeySetSha256,
                importedTriangleKeySetSha256, sourceToImportPositionTransform;
            public int originalImportedSubmeshCount, restoredSubmeshCount, vertices, sourceVertices, totalTriangles,
                duplicatedSourceTriangles, duplicatedImportedTriangles, unclassifiedImportedTriangles,
                unmatchedSourceTriangles, importedVertexColorCount, referencedColorVertices,
                restoredColorComponents, colorAssignmentConflicts, restoredEyeLookupCodeMismatches, restoredUv3Vertices;
            public float maximumImportedColorError;
            public int[] restoredTriangleCounts;
            public string[] rendererMaterialSlots;
            public bool passed;
        }
        [Serializable] private sealed class SourceFbx { public string assetPath, sourcePath, sha256; public long bytes; }
        [Serializable] private sealed class TextureInput
        {
            public string name, pathId, format, png, pngSha256, rawPayload, rawPayloadSha256, srgbDecision,
                sourceFilter, sourceWrapU, sourceWrapV, sourceColorSpaceCode;
            public int width, height, sourceMipCount, sourceAnisoLevel, sourceMipBias;
            public long pngBytes, rawPayloadBytes;
            public bool srgbKnown, srgb;
        }
        [Serializable] private sealed class NativeMaterial
        {
            public string name, pathId, cab, source, shader, nativeJson;
            public long containerOffset;
            public int customRenderQueue, enabledPassMask;
            public NativeFloat[] floats;
            public NativeColor[] colors;
            public NativeTexture[] textureProperties;
            public string[] validKeywords, disabledShaderPasses;
            public int previewSurfaceType;
            public string previewSurfaceBasis, previewMatCapTexture;
            public float previewMatCapStrength;
            public BlendState previewBlendState;
        }
        [Serializable] private sealed class BlendState { public float src, dst, zwrite; public string basis; }
        [Serializable] private sealed class NativeFloat { public string name; public float value; }
        [Serializable] private sealed class NativeColor { public string name; public float r, g, b, a; }
        [Serializable] private sealed class NativeTexture
        {
            public string property, texturePathId, textureName, assetPath;
            public float[] scale, offset;
        }
        [Serializable] private sealed class SurfaceRole { public string material, basis; public int surfaceType; }
        [Serializable] private sealed class AuditCheck { public string name, detail; public bool passed; }
        [Serializable] private sealed class MeshAudit
        {
            public string renderer, mesh, rootBone;
            public int vertices, triangles, submeshes, bones, blendShapes, uv0, uv1, uv2, uv3, weightedVertices;
            public bool enabled, updateWhenOffscreen, excludedFromFeatureFreeColorPreview;
            public string[] sourceSlotMaterials;
        }
        [Serializable] private sealed class TextureAudit
        {
            public string name, path, format, srgbEvidence;
            public int width, height, importedMipCount, sourceMipCount;
            public bool loaded, importerSrgb;
            public long sourceBytes;
        }
        [Serializable] private sealed class MaterialAudit
        {
            public string name, path, nativeSource, nativeShader;
            public int nativeRenderQueue, nativeEnabledPassMask;
            public int surfaceType, mappedTextureCount, unavailableTextureProperties;
            public string[] sourceKeywords, disabledPasses, mappedProperties, unavailableProperties;
            public bool shaderError, usesAlphaVariant;
        }
        [Serializable] private sealed class ClipAudit
        {
            public string name;
            public float duration, frameRate;
            public int floatCurves, objectCurves, boundPaths, missingPaths, distinctAnimatedPaths;
            public string[] missingBindingPaths;
            public bool selected;
        }
        [Serializable] private sealed class PoseAudit
        {
            public string clip, phase, meshSignatureSha256, boneSignatureSha256;
            public float timeSeconds, normalizedTime, boundsDiagonal, boundsCenterX, boundsCenterY, boundsCenterZ;
            public int sampledVertices, changedBoneTransforms;
            public bool meshFinite, boneFinite, screenshotWritten;
        }
        [Serializable] private sealed class ImageAudit
        {
            public string path, sha256;
            public string characterPixelBounds;
            public int width, height, nonBackgroundPixels, foregroundPixels, foregroundUniqueColors;
            public int warmupRenderRequests;
            public bool nonempty, uniquePixels;
        }
        [Serializable] private sealed class PreviewReport
        {
            public int schemaVersion = 1;
            public string status = "running", unityVersion, graphicsApi, urpVersion, urpPackageSource,
                inputManifestSha256, fbxSha256Before, fbxSha256After, scene, pipelineAsset, rendererData,
                shaderName, selectedClip, colorSpace, fbxAvatarName, fbxRootName, sourceTextureColorPolicy;
            public long fbxBytes;
            public int rendererFeatureCount, rendererCount, materialCount, uniqueTextureCount, motionCount,
                mappedMaterialSlots, expectedMaterialSlots;
            public bool fbxAvatarValid, noFeatureRenderer, shaderFound, shaderHasError, savedScene,
                projectAssetPathUnchanged, playerAuditComponentFound, viewerControllerAttached;
            public string featureBoundary = "RendererFeature-dependent effects remain excluded; see FeatureResearchBacklog.md.";
            public string viewerControllerSourceSha256, viewerStyleSourceSha256, viewerBuilderSourceSha256;
            public string[] unknowns;
            public List<AuditCheck> checks = new List<AuditCheck>();
            public List<MeshAudit> meshes = new List<MeshAudit>();
            public List<SubmeshRestorationAudit> submeshRestorations = new List<SubmeshRestorationAudit>();
            public List<MaterialAudit> materials = new List<MaterialAudit>();
            public List<TextureAudit> textures = new List<TextureAudit>();
            public List<ClipAudit> clips = new List<ClipAudit>();
            public List<PoseAudit> poses = new List<PoseAudit>();
            public List<ImageAudit> images = new List<ImageAudit>();
            public string failure;
        }

        [MenuItem("HoShader/ZZZ/Build XiaoZhao Preview and Validate")]
        public static void BuildAndValidate()
        {
            Directory.CreateDirectory(ReportRoot);
            var report = new PreviewReport
            {
                unityVersion = Application.unityVersion,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                fbxSha256Before = File.Exists(ToFull(FbxAsset)) ? Sha256(ToFull(FbxAsset)) : "missing"
            };
            try
            {
                BuildInternal(report);
                report.status = report.checks.All(c => c.passed) ? "passed-feature-free-editor-validation" : "failed-checks";
            }
            catch (Exception ex)
            {
                report.status = "failed";
                report.failure = ex.ToString();
                Debug.LogException(ex);
                WriteReport(report);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
            WriteReport(report);
            if (Application.isBatchMode && report.status != "passed-feature-free-editor-validation") EditorApplication.Exit(2);
        }

        [MenuItem("HoShader/ZZZ/Open XiaoZhao Viewer Scene")]
        public static void OpenViewerScene()
        {
            if (!File.Exists(ToFull(ScenePath)))
                throw new InvalidOperationException("Build the local XiaoZhao viewer scene first with Stage-XiaoZhaoInputs.ps1 and BuildAndValidate.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorSceneManager.SetActiveScene(scene);
        }

        [MenuItem("HoShader/ZZZ/Build Windows Player Animation Audit")]
        public static void BuildPlayerAudit()
        {
            if (!File.Exists(ToFull(ScenePath)))
                throw new InvalidOperationException("Build the isolated XiaoZhao preview scene first.");
            var output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Build", "XiaoZhaoPreview.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CleanBuildCache
            };
            var result = BuildPipeline.BuildPlayer(options);
            if (result.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("XiaoZhao validation Player build failed: " + result.summary.result);
            Debug.Log("ZZZ Player animation audit built: " + output);
        }

        private static void BuildInternal(PreviewReport report)
        {
            if (!Application.unityVersion.StartsWith("6000.3.15f1", StringComparison.Ordinal))
                throw new InvalidOperationException("This preview is pinned to Unity 6000.3.15f1; got " + Application.unityVersion);
            if (!File.Exists(ToFull(FbxAsset)) || !File.Exists(ToFull(InputManifestPath)))
                throw new FileNotFoundException("Run Stage-XiaoZhaoInputs.ps1 before opening this project.");
            var manifestText = File.ReadAllText(ToFull(InputManifestPath));
            report.viewerControllerSourceSha256 = Sha256(ToFull(AssetRoot + "/Scripts/XiaoZhaoViewerController.cs"));
            report.viewerStyleSourceSha256 = Sha256(ToFull(AssetRoot + "/UI/XiaoZhaoViewer.uss"));
            report.viewerBuilderSourceSha256 = Sha256(ToFull("Assets/Editor/ZZZCharacterPreviewBuilder.cs"));
            report.inputManifestSha256 = Sha256(ToFull(InputManifestPath));
            var inputs = JsonUtility.FromJson<InputManifest>(manifestText);
            if (inputs == null || inputs.schemaVersion != 1 || inputs.materials == null || inputs.textures == null)
                throw new InvalidDataException("Invalid XiaoZhao Unity input manifest.");
            if (inputs.gameVersion != "3.3.0" || inputs.materials.Length != 8 || inputs.textures.Length != 18)
                throw new InvalidDataException("Input identity or resource counts differ from validated extraction.");
            report.sourceTextureColorPolicy = "Native Texture2D m_ColorSpace/sampler metadata and original GPU payloads with all source mips; PNG imports are diagnostic previews only.";

            var fbxPath = ToFull(FbxAsset);
            var fbxImporter = AssetImporter.GetAtPath(FbxAsset) as ModelImporter;
            if (fbxImporter == null) throw new InvalidOperationException("FBX ModelImporter missing.");
            fbxImporter.animationType = ModelImporterAnimationType.Generic;
            fbxImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            fbxImporter.importAnimation = true;
            fbxImporter.importBlendShapes = true;
            fbxImporter.importCameras = false;
            fbxImporter.importLights = false;
            fbxImporter.weldVertices = false;
            fbxImporter.meshCompression = ModelImporterMeshCompression.Off;
            fbxImporter.meshOptimizationFlags = (MeshOptimizationFlags)0;
            fbxImporter.optimizeGameObjects = false;
            fbxImporter.preserveHierarchy = true;
            fbxImporter.animationCompression = ModelImporterAnimationCompression.Off;
            fbxImporter.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            fbxImporter.materialLocation = ModelImporterMaterialLocation.InPrefab;
            fbxImporter.SaveAndReimport();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var rootAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxAsset);
            if (!rootAsset) throw new InvalidDataException("FBX prefab import returned null.");
            report.fbxBytes = new FileInfo(fbxPath).Length;
            report.fbxSha256After = Sha256(fbxPath);
            report.projectAssetPathUnchanged = report.fbxSha256Before == report.fbxSha256After;
            report.fbxRootName = rootAsset.name;
            var importedAvatar = AssetDatabase.LoadAllAssetsAtPath(FbxAsset).OfType<Avatar>().FirstOrDefault(a => a.isValid);
            report.fbxAvatarName = importedAvatar ? importedAvatar.name : "";
            report.fbxAvatarValid = importedAvatar && importedAvatar.isValid;

            EnsureDirectory(AssetRoot + "/Settings");
            EnsureDirectory(AssetRoot + "/Materials");
            EnsureDirectory(AssetRoot + "/Scenes");
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (!rendererData)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, RendererPath);
            }
            rendererData.rendererFeatures.Clear();
            EditorUtility.SetDirty(rendererData);
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (!pipeline)
            {
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            pipeline.msaaSampleCount = 1;
            pipeline.renderScale = 1f;
            pipeline.supportsCameraDepthTexture = false;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            QualitySettings.vSyncCount = 0;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();

            report.pipelineAsset = PipelinePath;
            report.rendererData = RendererPath;
            report.rendererFeatureCount = rendererData.rendererFeatures.Count;
            report.noFeatureRenderer = report.rendererFeatureCount == 0;
            report.colorSpace = PlayerSettings.colorSpace.ToString();
            report.shaderName = ShaderName;
            var urpPackage = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UniversalRenderPipeline).Assembly);
            if (urpPackage == null) throw new InvalidOperationException("Unable to identify resolved URP package.");
            report.urpVersion = urpPackage.version;
            report.urpPackageSource = urpPackage.source.ToString() + " | " + urpPackage.resolvedPath;
            if (report.urpVersion != "17.3.0") throw new InvalidOperationException("Expected URP 17.3.0, got " + report.urpVersion);

            var shader = Shader.Find(ShaderName);
            report.shaderFound = shader != null;
            if (!shader) throw new InvalidOperationException("First-pass package shader is missing: " + ShaderName);
            report.shaderHasError = ShaderUtil.ShaderHasError(shader);
            if (report.shaderHasError) throw new InvalidOperationException("First-pass ZZZ character shader has compile errors.");
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UniversalRenderPipeline).Assembly);
            report.urpPackageSource += " | resolvedBy=" + (package == null ? "unknown" : package.name + "@" + package.version);

            var textureMap = ImportNativeTextures(inputs, report);
            var materialMap = CreateNativeMaterials(inputs, shader, textureMap, report);

            var previousScene = EditorSceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var viewerUnits = new GameObject("ViewerUnits (100x imported centimetres)");
            viewerUnits.transform.localScale = Vector3.one * 100f;
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(rootAsset);
            actor.name = "XiaoZhao";
            actor.transform.SetParent(viewerUnits.transform, false);
            actor.transform.localPosition = Vector3.zero;
            actor.transform.localRotation = Quaternion.identity;
            actor.transform.localScale = Vector3.one;
            var animator = actor.GetComponentInChildren<Animator>(true);
            if (!animator)
            {
                animator = actor.AddComponent<Animator>();
                animator.avatar = importedAvatar;
            }
            if (!animator.avatar && importedAvatar) animator.avatar = importedAvatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;

            var rendererObjects = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            report.rendererCount = rendererObjects.Length;
            if (rendererObjects.Length == 0) throw new InvalidDataException("Imported XiaoZhao contains no SkinnedMeshRenderer.");
            RestoreNativeSubmeshPartitions(rendererObjects, inputs, report);
            report.expectedMaterialSlots = rendererObjects.Sum(r => NativeMaterialSlotsForMesh(r.sharedMesh.name).Length);
            foreach (var smr in rendererObjects) ApplyMaterials(smr, materialMap, report);
            report.materialCount = materialMap.Count;
            report.uniqueTextureCount = textureMap.Count;
            EnsureDirectory(AssetRoot + "/Animation");
            var clip = SelectPrimaryClip(AssetDatabase.LoadAllAssetsAtPath(FbxAsset).OfType<AnimationClip>().ToArray());
            if (!clip) throw new InvalidDataException("Primary XiaoZhao UI animation was not imported from the same FBX.");
            report.selectedClip = clip.name;
            var motions = AssetDatabase.LoadAllAssetsAtPath(FbxAsset).OfType<AnimationClip>()
                .Where(c => c && c.name.StartsWith("Avatar_Female_Size00_XiaoZhao_Ani_UI_", StringComparison.Ordinal))
                .GroupBy(c => c.name, StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(c => c.name, StringComparer.Ordinal).ToArray();
            if (!motions.Contains(clip)) motions = new[] { clip }.Concat(motions).ToArray();
            report.motionCount = motions.Length;
            foreach (var motion in motions) AuditClip(motion, actor, report, motion == clip);
            var controller = CreateController(clip);
            animator.runtimeAnimatorController = controller;
            animator.Rebind();
            animator.Update(0f);

            CreateNeutralStage(rendererData, pipeline, out var camera, out var lamp, out var floor);
            report.rendererFeatureCount = rendererData.rendererFeatures.Count;
            report.noFeatureRenderer = report.rendererFeatureCount == 0;
            report.scene = ScenePath;
            AddRuntimeAudit(actor, report);
            AddViewerControls(actor, animator, camera, motions, report);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "Zenless Zone Zero XiaoZhao Viewer";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 800;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save deterministic XiaoZhao preview scene.");
            AssetDatabase.SaveAssets();
            report.savedScene = true;

            AddCheck(report, "unityVersion", Application.unityVersion.StartsWith("6000.3.15f1", StringComparison.Ordinal), Application.unityVersion);
            AddCheck(report, "urpVersion", report.urpVersion == "17.3.0", report.urpVersion);
            AddCheck(report, "rendererFeatureCountZero", report.noFeatureRenderer, "UniversalRendererData.rendererFeatures=" + report.rendererFeatureCount);
            AddCheck(report, "viewerControlsAttached", report.viewerControllerAttached,
                "The saved scene contains playback, timeline, speed, and camera controls.");
            AddCheck(report, "viewerMotionsAvailable", motions.Length > 0 && motions.Contains(clip)
                && actor.GetComponent<XiaoZhaoViewerController>().motions.SequenceEqual(motions),
                motions.Length + " imported XiaoZhao UI motion(s) are available in the Viewer.");
            AddCheck(report, "shaderCompiled", report.shaderFound && !report.shaderHasError, ShaderName);
            AddCheck(report, "fbxContentUnchanged", report.projectAssetPathUnchanged, report.fbxSha256After);
            AddCheck(report, "avatarValid", report.fbxAvatarValid && animator.avatar && animator.avatar.isValid, report.fbxAvatarName);
            AddCheck(report, "primaryClipHasCurves", report.clips.Any(c => c.selected && c.floatCurves > 0), clip.name);
            AddCheck(report, "noMissingAnimationBindings", report.clips.All(c => c.missingPaths == 0),
                "All " + motions.Length + " registered Viewer motion(s) bind to the source hierarchy.");
            AddCheck(report, "allNativeMaterialSlotsMapped", report.mappedMaterialSlots == report.expectedMaterialSlots,
                report.mappedMaterialSlots + "/" + report.expectedMaterialSlots + " material slots resolved by imported source names.");
            AddCheck(report, "nativeTexturesImport", report.textures.Count == 18 && report.textures.All(t => t.loaded), "All 18 native Texture2D images resolve.");
            AddCheck(report, "nativeSubmeshPartitionsRestored", report.submeshRestorations.Count == inputs.nativeSubmeshInputs.Length
                && report.submeshRestorations.All(restoration => restoration.passed),
                "Every multi-material mesh restores all native index partitions with one-to-one triangle identity.");
            AddCheck(report, "allVisibleNativeVertexColorsRestored", report.submeshRestorations.Select(restoration => restoration.meshName)
                .OrderBy(name => name, StringComparer.Ordinal).SequenceEqual(new[] { "XiaoZhao_Body_1", "XiaoZhao_Body_2", "XiaoZhao_Face", "XiaoZhao_Weapon" })
                && report.submeshRestorations.All(restoration => restoration.referencedColorVertices > 0
                    && restoration.colorAssignmentConflicts == 0 && restoration.restoredEyeLookupCodeMismatches == 0),
                "Native RGBA vertex codes are restored and verified on all four visible source meshes; the UV-less stencil caster remains excluded.");
            var body2Restoration = report.submeshRestorations.FirstOrDefault(restoration => restoration.meshName == "XiaoZhao_Body_2");
            AddCheck(report, "body2NativeSubmeshPartitionRestored", body2Restoration != null && body2Restoration.passed
                && body2Restoration.restoredTriangleCounts.SequenceEqual(new[] { 9559, 1927 }),
                "Body2 source slots are restored to 9559 opaque and 1927 Hair_T triangles.");

            CaptureSamples(actor, animator, rendererObjects, clip, camera, floor, report);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save final Viewer framing.");
            AssetDatabase.SaveAssets();
            AddCheck(report, "uiAnimationPoseChange", report.poses.Count >= 5 && MeshMotionObserved(report.poses),
                "Skinned baked-mesh signatures differ across the selected UI animation start and sampled times.");
            AddCheck(report, "renderedImagesNonempty", report.images.Count >= 3
                && report.images.All(i => i.nonempty && i.uniquePixels && i.foregroundPixels > 500 && i.foregroundUniqueColors > 16),
                "Fixed camera captures contain visible textured character pixels inside projected skinned bounds.");
            report.unknowns = new[]
            {
                "Staged runtime texture assets load original native GPU payloads and mips; exported PNG previews are not the runtime precision reference.",
                "Hair_T uses a candidate alpha blend adaptation from native keywords/queue and measured diffuse alpha; original blend state remains unresolved.",
                "Source MatCap keywords are recorded but the old 2D multiplier is disabled; native array layer/producer/blend need qualification.",
                "Installed Standard normal/UV/M/A local inputs are recovered; its full light response, diffuse-bias use, vertex-color roles, Face/Eye, outline and external shadows remain unqualified.",
                "Capture build identity remains unknown relative to installed game version 3.3.0."
            };
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            report.savedScene = true;
            report.fbxSha256After = Sha256(fbxPath);
            report.projectAssetPathUnchanged = report.fbxSha256Before == report.fbxSha256After;
            if (report.checks.Any(c => !c.passed)) report.status = "failed-checks";
            EditorSceneManager.SetActiveScene(scene);
            if (previousScene.IsValid() && previousScene != scene)
                Debug.Log("Previous scene was replaced with the isolated ZZZ preview; no other project was opened.");
            WriteReport(report);
        }

        private static Dictionary<string, Material> CreateNativeMaterials(InputManifest inputs, Shader shader, Dictionary<string, Texture2D> textureMap, PreviewReport report)
        {
            var map = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (var source in inputs.materials)
            {
                var materialPath = AssetRoot + "/Materials/" + SafeFile(source.name) + "__" + source.pathId + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (!material)
                {
                    material = new Material(shader) { name = source.name };
                    AssetDatabase.CreateAsset(material, materialPath);
                }
                material.shader = shader;
                var color = (source.colors ?? new NativeColor[0]).FirstOrDefault(c => c.name == "_Color");
                material.SetColor("_Color", color == null ? Color.white : new Color(color.r, color.g, color.b, color.a));
                material.SetFloat("_ReceiveShadow", 1f);
                foreach (var property in source.floats ?? new NativeFloat[0])
                    if (material.HasProperty(property.name)) material.SetFloat(property.name, property.value);
                foreach (var property in source.colors ?? new NativeColor[0])
                    if (material.HasProperty(property.name)) material.SetColor(property.name, new Color(property.r, property.g, property.b, property.a));
                material.SetFloat("_SurfaceType", source.previewSurfaceType);
                material.SetFloat("_SrcBlend", source.previewBlendState == null ? 1 : source.previewBlendState.src);
                material.SetFloat("_DstBlend", source.previewBlendState == null ? 0 : source.previewBlendState.dst);
                material.SetFloat("_ZWrite", source.previewBlendState == null ? 1 : source.previewBlendState.zwrite);
                material.renderQueue = source.previewSurfaceType == 4 ? 3000 : (source.customRenderQueue < 0 ? 2000 : source.customRenderQueue);
                material.SetOverrideTag("RenderType", source.previewSurfaceType == 4 ? "Transparent" : "Opaque");
                material.SetFloat("_UseNormalMap", 0f);
                bool standardSurface = source.shader == "NapAvatarStandard"
                    || source.shader.EndsWith("/NapAvatarStandard", StringComparison.Ordinal);
                material.SetFloat("_ZZZStandardInputs", standardSurface ? 1f : 0f);
                bool eyeSurface = source.shader == "NapAvatarStandardEye" || source.shader.EndsWith("/NapAvatarStandardEye", StringComparison.Ordinal);
                bool faceSurface = source.shader == "NapAvatarStandardFace" || source.shader.EndsWith("/NapAvatarStandardFace", StringComparison.Ordinal);
                material.SetFloat("_ZZZEyeInputs", eyeSurface ? 1f : 0f);
                material.SetFloat("_ZZZFaceEyeInputs", eyeSurface || faceSurface ? 1f : 0f);
                foreach (string auxiliaryPass in new[] { "ShadowCaster", "DepthOnly", "DepthNormals" })
                    material.SetShaderPassEnabled(auxiliaryPass, !eyeSurface);
                // Eye CharacterOpaqueEye has named separate RGB/alpha blend factors
                // and fixed ZWrite Off in the installed pass; its saved _ZWrite=1 is unused.
                material.SetFloat("_AlphaSrcBlend", source.previewBlendState == null ? 1 : source.previewBlendState.src);
                material.SetFloat("_AlphaDstBlend", source.previewBlendState == null ? 0 : source.previewBlendState.dst);
                if (eyeSurface)
                {
                    foreach (string blendProperty in new[] { "_SrcBlend", "_DstBlend", "_AlphaSrcBlend", "_AlphaDstBlend" })
                    {
                        var blendValue = (source.floats ?? new NativeFloat[0]).Single(property => property.name == blendProperty);
                        material.SetFloat(blendProperty, blendValue.value);
                    }
                    material.SetFloat("_ZWrite", 0f);
                    material.SetFloat("_Cull", (float)CullMode.Back);
                }
                material.SetFloat("_ZZZEyeDebug", 0f);
                material.SetFloat("_ZZZEyeValueMode", 0f);
                material.SetFloat("_ZZZEyeProvidedMask", 0f);
                material.SetFloat("_ZZZEyeQualifiedMask", 0f);
                material.SetFloat("_ZZZEyeValueDebug", 0f);
                material.SetFloat("_ZZZEyeLookupAvailable", 0f);
                material.SetFloat("_ZZZEyeWeatherSaturation", 0f);
                material.SetFloat("_ZZZFaceValueMode", 0f);
                material.SetFloat("_ZZZFaceProvidedMask", 0f);
                material.SetFloat("_ZZZFaceQualifiedMask", 0f);
                material.SetFloat("_ZZZFaceValueDebug", 0f);
                material.SetFloat("_ZZZFaceSurfaceAvailable", 0f);
                material.SetFloat("_ZZZFaceStencilReceiver", 0f);
                material.SetVector("_ZZZFaceHeadRow0", Vector4.zero);
                material.SetVector("_ZZZFaceHeadRow1", Vector4.zero);
                material.SetVector("_ZZZFaceHeadRow2", Vector4.zero);
                material.SetVector("_ZZZFaceMiddlePosition", Vector4.zero);
                material.SetVector("_ZZZEyeMiddlePosition", Vector4.zero);
                material.SetVector("_ZZZEyeFogMainLight", Vector4.zero);
                for (int fogRow = 171; fogRow <= 186; fogRow++)
                    material.SetVector("_ZZZEyeFogRow" + fogRow, Vector4.zero);
                material.SetFloat("_ZZZLightingDebug", 0f);
                material.SetFloat("_ZZZOverlayAvailable", 0f);
                material.SetFloat("_ZZZBaseColorSourceMode", 0f);
                material.SetFloat("_ZZZBaseColorAssetAvailable", 0f);
                material.SetFloat("_ZZZBaseColorValueDebug", 0f);
                material.SetFloat("_ZZZStandardValueMode", 0f);
                material.SetFloat("_ZZZStandardProvidedMask", 0f);
                material.SetFloat("_ZZZStandardQualifiedMask", 0f);
                material.SetFloat("_ZZZStandardValueDebug", 0f);
                material.SetFloat("_ZZZStandardPostColorAvailable", 0f);
                foreach (string matcapState in new[] { "ValueMode", "ProvidedMask", "QualifiedMask", "ValueDebug",
                    "VariantEnabled", "GlobalEnable", "IgnoreTimeScale", "TimeA", "TimeB", "ArrayAvailable",
                    "SamplerAvailable", "PostOverlayAvailable" })
                    material.SetFloat("_ZZZMatCap" + matcapState, 0f);
                foreach (string table in new[] { "RefractST", "Tint", "LayerColorAlphaU", "VBlendRefractDepth" })
                    for (int row = 0; row < 5; row++) material.SetVector("_ZZZMatCap" + table + row, Vector4.zero);
                material.SetFloat("_ZZZStandardHairInputs", standardSurface && (source.validKeywords ?? new string[0]).Contains("_RENDERTYPE_HAIR") ? 1f : 0f);
                material.SetFloat("_ZZZStandardHairHeadProvided", 0f);
                material.SetFloat("_ZZZStandardHairHeadQualified", 0f);
                material.SetFloat("_ZZZDebugView", 0f);
                material.SetFloat("_ZZZGlobalMipBias", 0f);
                material.SetFloat("_UseVertexColor", 0f);
                foreach (var keyword in material.shaderKeywords) material.DisableKeyword(keyword);
                var mapped = new List<string>();
                var unavailable = new List<string>();
                bool nativeDiffuseAssigned = false;
                foreach (var textureProperty in source.textureProperties ?? new NativeTexture[0])
                {
                    if (!material.HasProperty(textureProperty.property))
                    {
                        unavailable.Add(textureProperty.property);
                        continue;
                    }
                    textureMap.TryGetValue(textureProperty.texturePathId, out var texture);
                    if (!texture) { unavailable.Add(textureProperty.property + " (texture missing: " + textureProperty.textureName + ")"); continue; }
                    material.SetTexture(textureProperty.property, texture);
                    if (textureProperty.property == "_MainTex") nativeDiffuseAssigned = true;
                    if (textureProperty.scale != null && textureProperty.scale.Length == 2)
                        material.SetTextureScale(textureProperty.property, new Vector2(textureProperty.scale[0], textureProperty.scale[1]));
                    if (textureProperty.offset != null && textureProperty.offset.Length == 2)
                        material.SetTextureOffset(textureProperty.property, new Vector2(textureProperty.offset[0], textureProperty.offset[1]));
                    mapped.Add(textureProperty.property + "=" + textureProperty.textureName);
                }
                // textureMap contains the verified original compressed native
                // Texture2D assets, not the PNG previews or ShaderLab defaults.
                if (nativeDiffuseAssigned)
                {
                    material.SetFloat("_ZZZBaseColorAssetAvailable", 1f);
                    if (eyeSurface || faceSurface) material.SetFloat("_ZZZBaseColorSourceMode", 1f);
                }
                if ((source.validKeywords ?? new string[0]).Contains("_MATCAP_ON"))
                {
                    var matcap = (source.textureProperties ?? new NativeTexture[0]).FirstOrDefault(t => t.textureName == source.previewMatCapTexture);
                    if (matcap != null && material.HasProperty("_MatCapMap"))
                    {
                        material.SetTexture("_MatCapMap", textureMap[matcap.texturePathId]);
                        // The source keyword is preserved in evidence. The earlier direct-2D
                        // preview formula is not the recovered array/table consumer.
                        material.SetFloat("_MatCapStrength", 0f);
                    }
                }
                EditorUtility.SetDirty(material);
                map[source.name] = material;
                report.materials.Add(new MaterialAudit
                {
                    name = source.name, path = materialPath, nativeSource = source.source, nativeShader = source.shader,
                    surfaceType = source.previewSurfaceType, mappedTextureCount = mapped.Count, unavailableTextureProperties = unavailable.Count,
                    mappedProperties = mapped.ToArray(), unavailableProperties = unavailable.ToArray(),
                    sourceKeywords = source.validKeywords, disabledPasses = source.disabledShaderPasses,
                    nativeRenderQueue = source.customRenderQueue, nativeEnabledPassMask = source.enabledPassMask,
                    shaderError = ShaderUtil.ShaderHasError(shader), usesAlphaVariant = source.previewSurfaceType == 4
                });
            }
            return map;
        }

        private static Dictionary<string, Texture2D> ImportNativeTextures(InputManifest inputs, PreviewReport report)
        {
            var map = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            EnsureDirectory(AssetRoot + "/Textures");
            foreach (var input in inputs.textures)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(input.png);
                var importer = AssetImporter.GetAtPath(input.png) as TextureImporter;
                if (!texture || importer == null) throw new InvalidDataException("Native texture import failed: " + input.name + " at " + input.png);
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = input.srgbKnown && input.srgb;
                importer.mipmapEnabled = input.sourceMipCount > 1;
                importer.maxTextureSize = Mathf.Max(input.width, input.height);
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = input.sourceFilter == "Point" ? FilterMode.Point : input.sourceFilter == "Trilinear" ? FilterMode.Trilinear : FilterMode.Bilinear;
                importer.wrapModeU = input.sourceWrapU == "Clamp" ? TextureWrapMode.Clamp : input.sourceWrapU == "Mirror" ? TextureWrapMode.Mirror : TextureWrapMode.Repeat;
                importer.wrapModeV = input.sourceWrapV == "Clamp" ? TextureWrapMode.Clamp : input.sourceWrapV == "Mirror" ? TextureWrapMode.Mirror : TextureWrapMode.Repeat;
                importer.anisoLevel = input.sourceAnisoLevel;
                importer.mipMapBias = input.sourceMipBias;
                importer.SaveAndReimport();
                var nativeFormat = (TextureFormat)Enum.Parse(typeof(TextureFormat), input.format, true);
                var rawPath = ToFull(input.rawPayload);
                var raw = File.ReadAllBytes(rawPath);
                if (raw.LongLength != input.rawPayloadBytes || Sha256(rawPath) != input.rawPayloadSha256)
                    throw new InvalidDataException("Native GPU payload identity mismatch: " + input.name);
                var nativeTexture = new Texture2D(input.width, input.height, nativeFormat, input.sourceMipCount, !input.srgb)
                {
                    name = input.name,
                    filterMode = input.sourceFilter == "Point" ? FilterMode.Point : input.sourceFilter == "Trilinear" ? FilterMode.Trilinear : FilterMode.Bilinear,
                    wrapModeU = input.sourceWrapU == "Clamp" ? TextureWrapMode.Clamp : input.sourceWrapU == "Mirror" ? TextureWrapMode.Mirror : TextureWrapMode.Repeat,
                    wrapModeV = input.sourceWrapV == "Clamp" ? TextureWrapMode.Clamp : input.sourceWrapV == "Mirror" ? TextureWrapMode.Mirror : TextureWrapMode.Repeat,
                    anisoLevel = input.sourceAnisoLevel,
                    mipMapBias = input.sourceMipBias
                };
                nativeTexture.LoadRawTextureData(raw);
                nativeTexture.Apply(false, false);
                var nativeAssetPath = AssetRoot + "/Textures/" + SafeFile(input.name) + "__" + input.pathId + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(nativeAssetPath);
                if (existing) { EditorUtility.CopySerialized(nativeTexture, existing); UnityEngine.Object.DestroyImmediate(nativeTexture); nativeTexture = existing; EditorUtility.SetDirty(nativeTexture); }
                else AssetDatabase.CreateAsset(nativeTexture, nativeAssetPath);
                texture = nativeTexture;
                map[input.pathId] = nativeTexture;
                report.textures.Add(new TextureAudit
                {
                    name = input.name, path = nativeAssetPath, width = texture.width, height = texture.height,
                    format = input.format, importedMipCount = texture.mipmapCount, sourceMipCount = input.sourceMipCount,
                    loaded = texture != null && texture.width == input.width && texture.height == input.height,
                    importerSrgb = importer.sRGBTexture, sourceBytes = input.rawPayloadBytes,
                    srgbEvidence = input.srgbKnown ? input.srgbDecision : input.srgbDecision + " Source remains unknown."
                });
            }
            return map;
        }

        private readonly struct PositionKey : IEquatable<PositionKey>, IComparable<PositionKey>
        {
            private const double Quantization = 100000.0;
            private readonly long x, y, z;
            public PositionKey(Vector3 position)
            {
                x = (long)Math.Round(position.x * Quantization, MidpointRounding.AwayFromZero);
                y = (long)Math.Round(position.y * Quantization, MidpointRounding.AwayFromZero);
                z = (long)Math.Round(position.z * Quantization, MidpointRounding.AwayFromZero);
            }
            public bool Equals(PositionKey other) => x == other.x && y == other.y && z == other.z;
            public int CompareTo(PositionKey other)
            {
                var comparison = x.CompareTo(other.x);
                if (comparison != 0) return comparison;
                comparison = y.CompareTo(other.y);
                return comparison != 0 ? comparison : z.CompareTo(other.z);
            }
            public override bool Equals(object value) => value is PositionKey other && Equals(other);
            public override int GetHashCode() { unchecked { return ((x.GetHashCode() * 397) ^ y.GetHashCode()) * 397 ^ z.GetHashCode(); } }
            public override string ToString() => x + "," + y + "," + z;
        }

        private readonly struct TriangleKey : IEquatable<TriangleKey>, IComparable<TriangleKey>
        {
            private readonly VertexKey a, b, c;
            public TriangleKey(VertexKey x, VertexKey y, VertexKey z)
            {
                if (x.CompareTo(y) > 0) { var t = x; x = y; y = t; }
                if (y.CompareTo(z) > 0) { var t = y; y = z; z = t; }
                if (x.CompareTo(y) > 0) { var t = x; x = y; y = t; }
                a = x; b = y; c = z;
            }
            public bool Equals(TriangleKey other) => a.Equals(other.a) && b.Equals(other.b) && c.Equals(other.c);
            public int CompareTo(TriangleKey other)
            {
                var comparison = a.CompareTo(other.a);
                if (comparison != 0) return comparison;
                comparison = b.CompareTo(other.b);
                return comparison != 0 ? comparison : c.CompareTo(other.c);
            }
            public override bool Equals(object value) => value is TriangleKey other && Equals(other);
            public override int GetHashCode() { unchecked { return ((a.GetHashCode() * 397) ^ b.GetHashCode()) * 397 ^ c.GetHashCode(); } }
            public override string ToString() => a + "|" + b + "|" + c;
        }

        private readonly struct VertexKey : IEquatable<VertexKey>, IComparable<VertexKey>
        {
            private readonly PositionKey position;
            private readonly long u0, v0, u1, v1, u2, v2;
            private const double Quantization = 100000.0;
            public VertexKey(PositionKey position, Vector2 uv0, Vector2 uv1, Vector2 uv2)
            {
                this.position = position;
                u0 = Quantize(uv0.x); v0 = Quantize(uv0.y);
                u1 = Quantize(uv1.x); v1 = Quantize(uv1.y);
                u2 = Quantize(uv2.x); v2 = Quantize(uv2.y);
            }
            private static long Quantize(float value) => (long)Math.Round(value * Quantization, MidpointRounding.AwayFromZero);
            public bool Equals(VertexKey other) => position.Equals(other.position) && u0 == other.u0 && v0 == other.v0
                && u1 == other.u1 && v1 == other.v1 && u2 == other.u2 && v2 == other.v2;
            public int CompareTo(VertexKey other)
            {
                var comparison = position.CompareTo(other.position);
                if (comparison != 0) return comparison;
                comparison = u0.CompareTo(other.u0); if (comparison != 0) return comparison;
                comparison = v0.CompareTo(other.v0); if (comparison != 0) return comparison;
                comparison = u1.CompareTo(other.u1); if (comparison != 0) return comparison;
                comparison = v1.CompareTo(other.v1); if (comparison != 0) return comparison;
                comparison = u2.CompareTo(other.u2); return comparison != 0 ? comparison : v2.CompareTo(other.v2);
            }
            public override bool Equals(object value) => value is VertexKey other && Equals(other);
            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = position.GetHashCode();
                    hash = hash * 397 ^ u0.GetHashCode(); hash = hash * 397 ^ v0.GetHashCode();
                    hash = hash * 397 ^ u1.GetHashCode(); hash = hash * 397 ^ v1.GetHashCode();
                    hash = hash * 397 ^ u2.GetHashCode(); hash = hash * 397 ^ v2.GetHashCode();
                    return hash;
                }
            }
            public override string ToString() => position + "@" + u0 + "," + v0 + "," + u1 + "," + v1 + "," + u2 + "," + v2;
        }

        private readonly struct PositionTransform
        {
            public readonly int xAxis, yAxis, zAxis, xSign, ySign, zSign;
            public readonly Vector3 scale, offset;
            public readonly string label;
            public PositionTransform(int[] axis, int[] sign, Vector3 scale, Vector3 offset)
            {
                xAxis = axis[0]; yAxis = axis[1]; zAxis = axis[2];
                xSign = sign[0]; ySign = sign[1]; zSign = sign[2];
                this.scale = scale; this.offset = offset;
                label = (xSign < 0 ? "-" : "+") + "XYZ"[xAxis] + "," + (ySign < 0 ? "-" : "+") + "XYZ"[yAxis] + "," + (zSign < 0 ? "-" : "+") + "XYZ"[zAxis]
                    + " scale=" + scale.ToString("R") + " offset=" + offset.ToString("R");
            }
            public Vector3 Apply(Vector3 value)
            {
                var source = new[] { value.x, value.y, value.z };
                return new Vector3(source[xAxis] * xSign * scale.x + offset.x,
                    source[yAxis] * ySign * scale.y + offset.y,
                    source[zAxis] * zSign * scale.z + offset.z);
            }
        }

        private static void RestoreNativeSubmeshPartitions(SkinnedMeshRenderer[] renderers, InputManifest inputs, PreviewReport report)
        {
            var restorationInputs = inputs.nativeSubmeshInputs ?? new NativeSubmeshInput[0];
            if (restorationInputs.Length == 0 || restorationInputs.Select(input => input.meshName).Distinct(StringComparer.Ordinal).Count() != restorationInputs.Length)
                throw new InvalidDataException("Native multi-submesh evidence inputs must be present and uniquely named.");
            EnsureDirectory(AssetRoot + "/Geometry");
            foreach (var input in restorationInputs)
            {
                var candidates = renderers.Where(r => r.sharedMesh &&
                    r.sharedMesh.name.IndexOf(input.meshName, StringComparison.Ordinal) >= 0).ToArray();
                if (candidates.Length != 1) throw new InvalidDataException("Native submesh restoration target is not unique: " + input.meshName);
                var renderer = candidates[0];
                var imported = renderer.sharedMesh;
                var evidencePath = ToFull(input.relativeEvidencePath);
                if (!File.Exists(evidencePath) || Sha256(evidencePath) != input.sha256)
                    throw new InvalidDataException("Native submesh evidence missing or SHA256 differs: " + input.relativeEvidencePath);
                var evidence = JsonUtility.FromJson<NativeSubmeshEvidence>(File.ReadAllText(evidencePath));
                if (evidence == null || evidence.schemaVersion != 1 || evidence.indices == null || evidence.vertices == null || evidence.submeshes == null)
                    throw new InvalidDataException("Native submesh evidence schema is invalid.");
                if (evidence.vertexCount != input.vertexCount || evidence.vertices.Length != input.vertexCount * 3
                    || evidence.uv0 == null || evidence.uv0.Length != input.vertexCount * 2
                    || evidence.uv1 == null || evidence.uv1.Length != input.vertexCount * 2
                    || evidence.uv2 == null || evidence.uv2.Length != input.vertexCount * 2
                    || evidence.colors == null || evidence.colors.Length != input.vertexCount * 4
                    || evidence.indexCount != input.indexCount || evidence.indices.Length != input.indexCount)
                    throw new InvalidDataException("Native Body2 evidence vertex/UV/index arrays differ from declared identity counts.");
                if (!File.Exists(evidence.sourceJsonPath) || Sha256(evidence.sourceJsonPath) != evidence.sourceJsonSha256)
                    throw new InvalidDataException("Original native mesh JSON does not match the staged restoration input.");
                var importedIndices = imported.triangles;
                if (importedIndices.Length != input.indexCount || importedIndices.Length % 3 != 0)
                    throw new InvalidDataException("Imported mesh index count differs from source Body2.");
                var importedVertices = imported.vertices;
                var positionTransform = FindPositionTransform(evidence.vertices, evidence.indices, importedVertices, importedIndices);
                var importedSurfaceVertices = GetImportedSurfaceVertexKeys(imported, importedVertices);
                if (input.submeshIndexCounts == null || input.submeshIndexCounts.Length != evidence.submeshes.Length
                    || input.rendererMaterialSlots == null || input.rendererMaterialSlots.Length != evidence.submeshes.Length
                    || !input.rendererMaterialSlots.SequenceEqual(NativeMaterialSlotsForMesh(input.meshName)))
                    throw new InvalidDataException("Native mesh material/index partitions differ from the observed renderer: " + input.meshName);

                var audit = new SubmeshRestorationAudit
                {
                    renderer = AnimationUtility.CalculateTransformPath(renderer.transform, renderer.transform.root),
                    originalMesh = imported.name, meshName = input.meshName, sourceEvidence = input.relativeEvidencePath,
                    sourceEvidenceSha256 = input.sha256, originalSourceJson = evidence.sourceJsonPath,
                    originalSourceJsonSha256 = evidence.sourceJsonSha256,
                    originalImportedSubmeshCount = imported.subMeshCount, vertices = imported.vertexCount, sourceVertices = input.vertexCount,
                    totalTriangles = importedIndices.Length / 3, rendererMaterialSlots = input.rendererMaterialSlots,
                    sourceToImportPositionTransform = positionTransform.label,
                    triangleKeyConvention = "Sort each triangle's transformed position plus UV0/UV1/UV2 vertex keys; quantize all attributes to 1e-5 units. One-to-one unordered face identity; imported split vertices are permitted."
                };
                report.submeshRestorations.Add(audit);
                var sourceTriangleToSubmesh = new Dictionary<TriangleKey, int>();
                var sourceTriangleVertices = new Dictionary<TriangleKey, int[]>();
                var originalColors = imported.colors;
                audit.importedVertexColorCount = originalColors.Length;
                var restoredColors = originalColors.Length == imported.vertexCount ? (Color[])originalColors.Clone() : new Color[imported.vertexCount];
                var colorAssigned = new bool[imported.vertexCount];
                bool hasNativeUV3 = evidence.uv3 != null && evidence.uv3.Length == evidence.vertexCount * 2;
                var restoredUV3 = hasNativeUV3 ? new Vector2[imported.vertexCount] : null;
                var coveredSourceIndices = new bool[evidence.indices.Length];
                var sourcePartitions = new List<int>[evidence.submeshes.Length];
                var firstIndex = 0;
                for (var submesh = 0; submesh < evidence.submeshes.Length; submesh++)
                {
                    sourcePartitions[submesh] = new List<int>();
                    var range = evidence.submeshes[submesh];
                    if (range.topology != "Triangles" || range.baseVertex != 0 || range.indexCount != input.submeshIndexCounts[submesh]
                        || range.indexCount % 3 != 0 || range.firstByte != firstIndex * 2L)
                        throw new InvalidDataException("Native Body2 submesh range does not match 16-bit triangle index data at submesh " + submesh);
                    if (firstIndex + range.indexCount > evidence.indices.Length) throw new InvalidDataException("Native range is outside source index array.");
                    for (var index = firstIndex; index < firstIndex + range.indexCount; index += 3)
                    {
                        var a = evidence.indices[index]; var b = evidence.indices[index + 1]; var c = evidence.indices[index + 2];
                        if (a < 0 || b < 0 || c < 0 || a >= input.vertexCount || b >= input.vertexCount || c >= input.vertexCount)
                            throw new InvalidDataException("Native Body2 index is outside source vertex range.");
                        var key = new TriangleKey(
                            SourceSurfaceVertexKey(evidence, a, positionTransform),
                            SourceSurfaceVertexKey(evidence, b, positionTransform),
                            SourceSurfaceVertexKey(evidence, c, positionTransform));
                        if (sourceTriangleToSubmesh.ContainsKey(key))
                        {
                            audit.duplicatedSourceTriangles++;
                            throw new InvalidDataException("Duplicated unordered triangle in native Body2 partition: " + key);
                        }
                        sourceTriangleToSubmesh.Add(key, submesh);
                        sourceTriangleVertices.Add(key, new[] { a, b, c });
                        coveredSourceIndices[index] = coveredSourceIndices[index + 1] = coveredSourceIndices[index + 2] = true;
                    }
                    firstIndex += range.indexCount;
                }
                if (firstIndex != evidence.indices.Length || coveredSourceIndices.Any(covered => !covered))
                    throw new InvalidDataException("Native Body2 submesh ranges do not cover every index exactly once.");
                var seenImportedTriangles = new HashSet<TriangleKey>();
                for (var index = 0; index < importedIndices.Length; index += 3)
                {
                    var a = importedIndices[index]; var b = importedIndices[index + 1]; var c = importedIndices[index + 2];
                    if (a < 0 || b < 0 || c < 0 || a >= importedVertices.Length || b >= importedVertices.Length || c >= importedVertices.Length)
                        throw new InvalidDataException("Imported Body2 index is outside imported vertex range.");
                    var key = new TriangleKey(importedSurfaceVertices[a], importedSurfaceVertices[b], importedSurfaceVertices[c]);
                    if (!seenImportedTriangles.Add(key))
                    {
                        audit.duplicatedImportedTriangles++;
                        throw new InvalidDataException("Duplicated unordered triangle in imported Body2 mesh: " + key);
                    }
                    if (!sourceTriangleToSubmesh.TryGetValue(key, out var submesh))
                    {
                        audit.unclassifiedImportedTriangles++;
                        throw new InvalidDataException("Imported Body2 triangle is absent from native source partitions: " + key);
                    }
                    sourcePartitions[submesh].Add(a); sourcePartitions[submesh].Add(b); sourcePartitions[submesh].Add(c);
                    // Triangle identity disambiguates coincident position/UV vertices with
                    // different source color codes (present in the Face mesh).
                    foreach (int importedIndex in new[] { a, b, c })
                    {
                        var nativeCorners = sourceTriangleVertices[key].Where(nativeIndex =>
                            SourceSurfaceVertexKey(evidence, nativeIndex, positionTransform).Equals(importedSurfaceVertices[importedIndex])).ToArray();
                        var nativeColors = nativeCorners.Select(nativeIndex => new Color(evidence.colors[nativeIndex * 4],
                            evidence.colors[nativeIndex * 4 + 1], evidence.colors[nativeIndex * 4 + 2], evidence.colors[nativeIndex * 4 + 3])).Distinct().ToArray();
                        // Degenerate corners may share the geometric/UV key. They are
                        // unambiguous for this channel only if every matching color agrees.
                        if (nativeColors.Length != 1) throw new InvalidDataException("Native color corner is ambiguous within a matched triangle: " + input.meshName + "/" + key);
                        var expectedColor = nativeColors[0];
                        if (hasNativeUV3)
                        {
                            var nativeUV3 = nativeCorners.Select(nativeIndex => new Vector2(evidence.uv3[nativeIndex * 2],
                                evidence.uv3[nativeIndex * 2 + 1])).Distinct().ToArray();
                            if (nativeUV3.Length != 1 || colorAssigned[importedIndex] && !restoredUV3[importedIndex].Equals(nativeUV3[0]))
                                throw new InvalidDataException("Native UV3 corner is ambiguous or merged by the importer.");
                            if (!colorAssigned[importedIndex]) audit.restoredUv3Vertices++;
                            restoredUV3[importedIndex] = nativeUV3[0];
                        }
                        if (colorAssigned[importedIndex] && !restoredColors[importedIndex].Equals(expectedColor))
                        {
                            audit.colorAssignmentConflicts++;
                            throw new InvalidDataException("An imported vertex merges distinct native color codes; vertex splitting is required before restoration.");
                        }
                        if (!colorAssigned[importedIndex])
                        {
                            for (int channel = 0; channel < 4; channel++)
                            {
                                float error = originalColors.Length == imported.vertexCount ? Mathf.Abs(originalColors[importedIndex][channel] - expectedColor[channel]) : 1f;
                                audit.maximumImportedColorError = Mathf.Max(audit.maximumImportedColorError, error);
                                if (error > 0f) audit.restoredColorComponents++;
                            }
                            audit.referencedColorVertices++;
                        }
                        restoredColors[importedIndex] = expectedColor;
                        colorAssigned[importedIndex] = true;
                    }
                }
                audit.unmatchedSourceTriangles = sourceTriangleToSubmesh.Keys.Count(key => !seenImportedTriangles.Contains(key));
                audit.sourceTriangleKeySetSha256 = HashTriangleKeys(sourceTriangleToSubmesh.Keys);
                audit.importedTriangleKeySetSha256 = HashTriangleKeys(seenImportedTriangles);
                if (!String.Equals(audit.sourceTriangleKeySetSha256, audit.importedTriangleKeySetSha256, StringComparison.Ordinal))
                    throw new InvalidDataException("Canonical source/imported triangle-key set hashes differ for Body2.");
                if (audit.unmatchedSourceTriangles != 0 || sourcePartitions.SelectMany(p => p).Count() != importedIndices.Length)
                    throw new InvalidDataException("Native/imported triangle partitions do not have complete one-to-one coverage.");
                if (!sourcePartitions.Select(part => part.Count).SequenceEqual(input.submeshIndexCounts))
                    throw new InvalidDataException("Restored Body2 submesh index counts do not equal source partitions.");
                var restored = UnityEngine.Object.Instantiate(imported);
                restored.name = imported.name;
                restored.colors = restoredColors;
                if (hasNativeUV3)
                {
                    restored.SetUVs(3, restoredUV3);
                    var writtenUV3 = new List<Vector2>(); restored.GetUVs(3, writtenUV3);
                    if (writtenUV3.Count != restoredUV3.Length || writtenUV3.Where((uv, vertex) => colorAssigned[vertex] && !uv.Equals(restoredUV3[vertex])).Any())
                        throw new InvalidDataException("Native UV3 changed during Mesh upload.");
                }
                var writtenColors = restored.colors;
                for (int vertex = 0; vertex < writtenColors.Length; vertex++)
                    if (colorAssigned[vertex])
                    {
                        for (int channel = 0; channel < 4; channel++)
                            if (writtenColors[vertex][channel] != restoredColors[vertex][channel])
                                throw new InvalidDataException("Native vertex color changed during Mesh upload.");
                        if ((uint)(writtenColors[vertex].r * 255f) != (uint)(restoredColors[vertex].r * 255f))
                            audit.restoredEyeLookupCodeMismatches++;
                        if ((uint)(writtenColors[vertex].b * 255f + .5f) != (uint)(restoredColors[vertex].b * 255f + .5f))
                            throw new InvalidDataException("Native blue vertex bitfield changed during Mesh upload.");
                    }
                if (audit.restoredEyeLookupCodeMismatches != 0) throw new InvalidDataException("Native Eye vertex-color lookup code changed during Mesh color upload.");
                restored.subMeshCount = sourcePartitions.Length;
                for (var submesh = 0; submesh < sourcePartitions.Length; submesh++)
                    restored.SetTriangles(sourcePartitions[submesh], submesh, false);
                restored.bounds = imported.bounds;
                var assetPath = AssetRoot + "/Geometry/" + SafeFile(input.meshName) + "_SourceSubmeshes.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                if (existing) { EditorUtility.CopySerialized(restored, existing); UnityEngine.Object.DestroyImmediate(restored); restored = existing; EditorUtility.SetDirty(restored); }
                else AssetDatabase.CreateAsset(restored, assetPath);
                renderer.sharedMesh = restored;
                audit.restoredMeshAsset = assetPath;
                audit.restoredSubmeshCount = restored.subMeshCount;
                audit.restoredTriangleCounts = Enumerable.Range(0, restored.subMeshCount).Select(submesh => (int)restored.GetIndexCount(submesh) / 3).ToArray();
                var expectedTriangleCounts = input.submeshIndexCounts.Select(count => count / 3).ToArray();
                audit.passed = restored.vertexCount == imported.vertexCount && restored.triangles.Length == input.indexCount
                    && audit.restoredTriangleCounts.SequenceEqual(expectedTriangleCounts)
                    && Enumerable.Range(0, restored.subMeshCount).All(submesh => restored.GetIndexCount(submesh) == input.submeshIndexCounts[submesh]);
                if (!audit.passed) throw new InvalidDataException("Restored native submesh Mesh asset failed post-write identity check: " + input.meshName);
                Debug.Log("ZZZ_SUBMESH_RESTORED " + input.meshName + " triangles=" + String.Join(",", audit.restoredTriangleCounts)
                    + ", full native/imported triangle identity verified.");
            }
        }

        private static string HashTriangleKeys(IEnumerable<TriangleKey> keys)
        {
            using (var sha = SHA256.Create())
            {
                var content = Encoding.ASCII.GetBytes(String.Join(";", keys.OrderBy(key => key).Select(key => key.ToString())));
                return BitConverter.ToString(sha.ComputeHash(content)).Replace("-", "").ToLowerInvariant();
            }
        }

        private static Vector3 SourceVertex(float[] vertices, int index)
        {
            var offset = index * 3;
            return new Vector3(vertices[offset], vertices[offset + 1], vertices[offset + 2]);
        }

        private static VertexKey SourceSurfaceVertexKey(NativeSubmeshEvidence evidence, int index, PositionTransform transform)
        {
            var offset = index * 2;
            return new VertexKey(new PositionKey(transform.Apply(SourceVertex(evidence.vertices, index))),
                new Vector2(evidence.uv0[offset], evidence.uv0[offset + 1]),
                new Vector2(evidence.uv1[offset], evidence.uv1[offset + 1]),
                new Vector2(evidence.uv2[offset], evidence.uv2[offset + 1]));
        }

        private static VertexKey[] GetImportedSurfaceVertexKeys(Mesh mesh, Vector3[] vertices)
        {
            var uv0 = new List<Vector4>(); var uv1 = new List<Vector4>(); var uv2 = new List<Vector4>();
            mesh.GetUVs(0, uv0); mesh.GetUVs(1, uv1); mesh.GetUVs(2, uv2);
            if (uv0.Count != vertices.Length || uv1.Count != vertices.Length || uv2.Count != vertices.Length)
                throw new InvalidDataException("Imported Body2 position/UV channel vertex counts differ.");
            var keys = new VertexKey[vertices.Length];
            for (var index = 0; index < keys.Length; index++)
                keys[index] = new VertexKey(new PositionKey(vertices[index]),
                    new Vector2(uv0[index].x, uv0[index].y), new Vector2(uv1[index].x, uv1[index].y), new Vector2(uv2[index].x, uv2[index].y));
            return keys;
        }

        private static PositionTransform FindPositionTransform(float[] sourceVertices, int[] sourceIndices, Vector3[] importedVertices, int[] importedIndices)
        {
            var sourceVertexIds = new HashSet<int>(sourceIndices);
            var importedPositionKeys = new HashSet<PositionKey>();
            var sourceMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var sourceMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            var importedMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var importedMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            var sourcePositions = new Dictionary<int, Vector3>();
            foreach (var index in importedIndices)
            {
                if (index < 0 || index >= importedVertices.Length) throw new InvalidDataException("Imported Body2 index is outside imported vertex range.");
                var position = importedVertices[index];
                importedPositionKeys.Add(new PositionKey(position));
                importedMin = Vector3.Min(importedMin, position);
                importedMax = Vector3.Max(importedMax, position);
            }
            foreach (var index in sourceVertexIds)
            {
                if (index < 0 || index * 3 + 2 >= sourceVertices.Length) throw new InvalidDataException("Native Body2 index is outside source vertex array.");
                var position = SourceVertex(sourceVertices, index);
                sourcePositions.Add(index, position);
                sourceMin = Vector3.Min(sourceMin, position);
                sourceMax = Vector3.Max(sourceMax, position);
            }
            var sourceMinAxis = new[] { sourceMin.x, sourceMin.y, sourceMin.z };
            var sourceMaxAxis = new[] { sourceMax.x, sourceMax.y, sourceMax.z };
            var importedMinAxis = new[] { importedMin.x, importedMin.y, importedMin.z };
            var importedMaxAxis = new[] { importedMax.x, importedMax.y, importedMax.z };

            var permutations = new[]
            {
                new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 },
                new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 }
            };
            var matches = new List<PositionTransform>();
            var bestOverlap = 0;
            var bestTransform = "none";
            foreach (var axis in permutations)
            for (var signs = 0; signs < 8; signs++)
            {
                var sign = new[] { (signs & 1) == 0 ? 1 : -1, (signs & 2) == 0 ? 1 : -1, (signs & 4) == 0 ? 1 : -1 };
                var scaleValues = new float[3];
                var offsetValues = new float[3];
                var validRange = true;
                for (var outputAxis = 0; outputAxis < 3; outputAxis++)
                {
                    var sourceRange = sourceMaxAxis[axis[outputAxis]] - sourceMinAxis[axis[outputAxis]];
                    var importedRange = importedMaxAxis[outputAxis] - importedMinAxis[outputAxis];
                    if (sourceRange <= 1e-8f || importedRange <= 1e-8f) { validRange = false; break; }
                    scaleValues[outputAxis] = importedRange / sourceRange;
                    offsetValues[outputAxis] = sign[outputAxis] > 0
                        ? importedMinAxis[outputAxis] - scaleValues[outputAxis] * sourceMinAxis[axis[outputAxis]]
                        : importedMaxAxis[outputAxis] + scaleValues[outputAxis] * sourceMinAxis[axis[outputAxis]];
                }
                if (!validRange) continue;
                var transform = new PositionTransform(axis, sign,
                    new Vector3(scaleValues[0], scaleValues[1], scaleValues[2]),
                    new Vector3(offsetValues[0], offsetValues[1], offsetValues[2]));
                var sourcePositionKeys = new HashSet<PositionKey>();
                foreach (var index in sourceVertexIds)
                    sourcePositionKeys.Add(new PositionKey(transform.Apply(sourcePositions[index])));
                var overlap = sourcePositionKeys.Count(key => importedPositionKeys.Contains(key));
                if (overlap > bestOverlap) { bestOverlap = overlap; bestTransform = transform.label; }
                if (sourcePositionKeys.SetEquals(importedPositionKeys)) matches.Add(transform);
            }
            if (matches.Count != 1)
                throw new InvalidDataException("Body2 source/imported referenced vertex positions require exactly one signed-axis transform; matches="
                    + matches.Count + ", sourceReferencedVertices=" + sourceVertexIds.Count + ", sourcePositionKeys="
                    + sourceVertexIds.Select(index => new PositionKey(SourceVertex(sourceVertices, index))).Distinct().Count()
                    + ", importedReferencedPositions=" + importedPositionKeys.Count + ", bestOverlap=" + bestOverlap + ", bestTransform=" + bestTransform
                    + ", sourceBounds=" + sourceMin.ToString("R") + "/" + sourceMax.ToString("R")
                    + ", importedBounds=" + importedMin.ToString("R") + "/" + importedMax.ToString("R") + ".");
            return matches[0];
        }

        private static void ApplyMaterials(SkinnedMeshRenderer smr, Dictionary<string, Material> materials, PreviewReport report)
        {
            if (!smr.sharedMesh) throw new InvalidDataException("SkinnedMeshRenderer has no mesh: " + smr.name);
            var sourceSlotNames = NativeMaterialSlotsForMesh(smr.sharedMesh.name);
            if (smr.sharedMesh.subMeshCount != sourceSlotNames.Length)
                throw new InvalidDataException("Imported FBX submesh count differs from the source mesh/material mapping for "
                    + smr.sharedMesh.name + ": FBX=" + smr.sharedMesh.subMeshCount + ", source=" + sourceSlotNames.Length);
            var replacement = sourceSlotNames.Select(name => materials.TryGetValue(name, out var material)
                ? material : throw new InvalidDataException("Source mesh slot has no native material record: " + smr.sharedMesh.name + "/" + name)).ToArray();
            report.mappedMaterialSlots += replacement.Length;
            smr.sharedMaterials = replacement;
            smr.updateWhenOffscreen = true;
            smr.skinnedMotionVectors = true;
            var stencilOnly = smr.sharedMesh.name.IndexOf("XiaoZhao_HairShadow", StringComparison.OrdinalIgnoreCase) >= 0;
            if (stencilOnly) smr.enabled = false;
            report.meshes.Add(new MeshAudit
            {
                renderer = AnimationUtility.CalculateTransformPath(smr.transform, smr.transform.root),
                mesh = smr.sharedMesh.name, rootBone = smr.rootBone ? AnimationUtility.CalculateTransformPath(smr.rootBone, smr.transform.root) : "",
                vertices = smr.sharedMesh.vertexCount, triangles = smr.sharedMesh.triangles.Length / 3,
                submeshes = smr.sharedMesh.subMeshCount, bones = smr.bones == null ? 0 : smr.bones.Length,
                blendShapes = smr.sharedMesh.blendShapeCount, uv0 = GetUvCount(smr.sharedMesh, 0),
                uv1 = GetUvCount(smr.sharedMesh, 1), uv2 = GetUvCount(smr.sharedMesh, 2), uv3 = GetUvCount(smr.sharedMesh, 3),
                weightedVertices = smr.sharedMesh.boneWeights == null ? 0 : smr.sharedMesh.boneWeights.Count(w => w.weight0 > 0 || w.weight1 > 0 || w.weight2 > 0 || w.weight3 > 0),
                enabled = smr.enabled, updateWhenOffscreen = smr.updateWhenOffscreen,
                excludedFromFeatureFreeColorPreview = stencilOnly,
                sourceSlotMaterials = sourceSlotNames
            });
        }

        private static string[] NativeMaterialSlotsForMesh(string meshName)
        {
            if (meshName.IndexOf("XiaoZhao_Body_1", StringComparison.OrdinalIgnoreCase) >= 0)
                return new[] { "MAT_XiaoZhao_Body_1" };
            if (meshName.IndexOf("XiaoZhao_Body_2", StringComparison.OrdinalIgnoreCase) >= 0)
                return new[] { "MAT_XiaoZhao_Body_2", "MAT_XiaoZhao_Hair_T" };
            if (meshName.IndexOf("XiaoZhao_Face", StringComparison.OrdinalIgnoreCase) >= 0)
                return new[] { "MAT_XiaoZhao_Face", "MAT_XiaoZhao_Eyebrows", "MAT_XiaoZhao_Eye" };
            if (meshName.IndexOf("XiaoZhao_HairShadow", StringComparison.OrdinalIgnoreCase) >= 0)
                return new[] { "MAT_HairShadow" };
            if (meshName.IndexOf("XiaoZhao_Weapon", StringComparison.OrdinalIgnoreCase) >= 0)
                return new[] { "MAT_XiaoZhao_Weapon" };
            throw new InvalidDataException("No observed native material slot map for FBX mesh: " + meshName);
        }

        private static int GetUvCount(Mesh mesh, int channel)
        {
            var values = new List<Vector4>();
            mesh.GetUVs(channel, values);
            return values.Count;
        }

        private static AnimationClip SelectPrimaryClip(AnimationClip[] clips)
        {
            return clips.Where(c => c && c.name.StartsWith(MainClipPrefix, StringComparison.Ordinal))
                .OrderByDescending(c => c.name.EndsWith("|Base", StringComparison.Ordinal))
                .ThenBy(c => c.name, StringComparer.Ordinal).FirstOrDefault();
        }

        private static void AuditClip(AnimationClip clip, GameObject actor, PreviewReport report, bool selected)
        {
            var floatBindings = AnimationUtility.GetCurveBindings(clip);
            var objectBindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            var missing = floatBindings.Concat(objectBindings).Where(b => !string.IsNullOrEmpty(b.path) && actor.transform.Find(b.path) == null)
                .Select(b => b.path).Distinct().ToArray();
            report.clips.Add(new ClipAudit
            {
                name = clip.name, duration = clip.length, frameRate = clip.frameRate,
                floatCurves = floatBindings.Length, objectCurves = objectBindings.Length,
                boundPaths = floatBindings.Select(b => b.path).Concat(objectBindings.Select(b => b.path)).Distinct().Count(),
                missingPaths = missing.Length, missingBindingPaths = missing,
                distinctAnimatedPaths = floatBindings.Select(b => b.path).Where(p => !string.IsNullOrEmpty(p)).Distinct().Count(),
                selected = selected
            });
        }

        private static AnimatorController CreateController(AnimationClip clip)
        {
            var path = AssetRoot + "/Animation/XiaoZhaoPreview.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
            var stateMachine = controller.layers[0].stateMachine;
            foreach (var existingState in stateMachine.states) stateMachine.RemoveState(existingState.state);
            var previewState = stateMachine.AddState(clip.name);
            previewState.motion = clip;
            stateMachine.defaultState = previewState;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void CreateNeutralStage(UniversalRendererData rendererData, UniversalRenderPipelineAsset pipeline,
            out Camera camera, out Light mainLight, out GameObject floor)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.49f, 0.55f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.31f, 0.33f, 0.38f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.18f, 0.21f, 1f);
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = false;

            var lightObject = new GameObject("ZZZPreviewMainDirectionalLight");
            mainLight = lightObject.AddComponent<Light>();
            mainLight.type = LightType.Directional;
            mainLight.color = new Color(1f, 0.96f, 0.9f, 1f);
            mainLight.intensity = 1f;
            mainLight.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
            RenderSettings.sun = mainLight;

            floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "ZZZPreviewNeutralFloor";
            floor.transform.position = new Vector3(0f, -0.025f, 0f);
            floor.transform.localScale = new Vector3(6f, 1f, 6f);
            var floorShader = Shader.Find("Universal Render Pipeline/Lit");
            if (!floorShader) throw new InvalidOperationException("URP Lit shader is not available.");
            var floorMaterial = new Material(floorShader) { name = "ZZZPreviewNeutralFloor" };
            floorMaterial.SetColor("_BaseColor", new Color(0.24f, 0.25f, 0.28f, 1f));
            floorMaterial.SetFloat("_Smoothness", 0f);
            AssetDatabase.CreateAsset(floorMaterial, AssetRoot + "/Materials/ZZZPreviewNeutralFloor.mat");
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMaterial;

            var cameraObject = new GameObject("ZZZPreviewFixedCamera");
            camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.17f, 0.2f, 1f);
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 100f;
            camera.fieldOfView = 34f;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderType = CameraRenderType.Base;
            cameraData.renderPostProcessing = false;
            cameraData.requiresColorOption = CameraOverrideOption.Off;
            cameraData.requiresDepthOption = CameraOverrideOption.Off;

            if (!pipeline.supportsMainLightShadows)
                Debug.LogWarning("Resolved URP asset disables standard main-light shadows; the preview will record that boundary.");
            pipeline.shadowDistance = 25f;
            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(pipeline);
        }

        private static void AddRuntimeAudit(GameObject actor, PreviewReport report)
        {
            var auditType = Type.GetType("HoShader.ZZZPreview.XiaoZhaoPlayerAudit, Assembly-CSharp");
            report.playerAuditComponentFound = auditType != null;
            if (auditType != null && actor.GetComponent(auditType) == null) actor.AddComponent(auditType);
        }

        private static void AddViewerControls(GameObject actor, Animator animator, Camera camera, AnimationClip[] motions, PreviewReport report)
        {
            var viewer = actor.GetComponent<XiaoZhaoViewerController>();
            if (!viewer) viewer = actor.AddComponent<XiaoZhaoViewerController>();
            viewer.animator = animator;
            viewer.previewCamera = camera;
            viewer.characterRoot = actor.transform;
            viewer.motions = motions;
            var document = actor.GetComponent<UIDocument>();
            if (!document) document = actor.AddComponent<UIDocument>();
            const string panelPath = AssetRoot + "/Settings/ZZZViewerPanel.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (!panel) { panel = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(panel, panelPath); }
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 800);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 1f;
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(AssetRoot + "/UI/XiaoZhaoViewer.tss");
            if (!panel.themeStyleSheet) throw new InvalidDataException("Viewer theme missing; run Stage-XiaoZhaoInputs.ps1.");
            EditorUtility.SetDirty(panel);
            document.panelSettings = panel;
            viewer.document = document;
            viewer.panelSettings = panel;
            viewer.styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetRoot + "/UI/XiaoZhaoViewer.uss");
            viewer.interfaceFont = AssetDatabase.LoadAssetAtPath<Font>(AssetRoot + "/External/Fonts/simhei.ttf");
            if (!viewer.styleSheet) throw new InvalidDataException("Viewer stylesheet missing.");
            viewer.weaponRenderer = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(r => r.sharedMesh && r.sharedMesh.name.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0);
            var backgroundObject = new GameObject("ZZZViewerBackgroundCamera");
            var backgroundCamera = backgroundObject.AddComponent<Camera>();
            backgroundCamera.cullingMask = 0;
            backgroundCamera.depth = camera.depth - 100f;
            backgroundCamera.clearFlags = CameraClearFlags.SolidColor;
            backgroundCamera.backgroundColor = new Color(.055f, .075f, .08f, 1f);
            report.viewerControllerAttached = viewer.animator && viewer.previewCamera && viewer.document && viewer.styleSheet;
        }

        private static void CaptureSamples(GameObject actor, Animator animator, SkinnedMeshRenderer[] renderers,
            AnimationClip clip, Camera camera, GameObject floor, PreviewReport report)
        {
            animator.Rebind();
            animator.Play(0, 0, 0f);
            animator.Update(0f);
            clip.SampleAnimation(actor, 0f);
            var startPose = CapturePose(actor, animator, renderers, clip, 0f, "ui-start", report);
            var subjectBounds = BodyBounds(renderers);
            var characterSize = Mathf.Max(subjectBounds.size.x, subjectBounds.size.y, subjectBounds.size.z, 0.001f);
            if (floor)
            {
                floor.transform.position = new Vector3(subjectBounds.center.x,
                    subjectBounds.min.y - Mathf.Max(0.0001f, characterSize * 0.03f), subjectBounds.center.z);
                var floorScale = characterSize * 0.4f;
                floor.transform.localScale = new Vector3(floorScale, 1f, floorScale);
            }
            actor.GetComponent<XiaoZhaoViewerController>().FramePreset("closeup");
            var startImage = RenderAndSave(camera, "xiao-zhao-ui-start.png", startPose.bounds, report);
            report.poses.Add(startPose.audit);
            startPose.audit.screenshotWritten = startImage.nonempty;

            var times = new[] { clip.length * 0.25f, clip.length * 0.5f, clip.length * 0.75f, clip.length * 0.99f };
            for (var index = 0; index < times.Length; index++)
            {
                var time = times[index];
                animator.Rebind();
                animator.Play(0, 0, time / Mathf.Max(clip.length, 1e-5f));
                animator.Update(0f);
                clip.SampleAnimation(actor, time);
                var pose = CapturePose(actor, animator, renderers, clip, time, "ui-" + index.ToString("D2"), report);
                if (index == 1) pose.audit.screenshotWritten = RenderAndSave(camera, "xiao-zhao-ui-mid.png", pose.bounds, report).nonempty;
                if (index == 3) pose.audit.screenshotWritten = RenderAndSave(camera, "xiao-zhao-ui-late.png", pose.bounds, report).nonempty;
                report.poses.Add(pose.audit);
            }
            animator.Rebind();
            animator.Play(0, 0, 0f);
            animator.Update(0f);
            clip.SampleAnimation(actor, 0f);
        }

        private sealed class PoseCapture { public PoseAudit audit; public Bounds bounds; }
        private static PoseCapture CapturePose(GameObject actor, Animator animator, SkinnedMeshRenderer[] renderers,
            AnimationClip clip, float time, string phase, PreviewReport report)
        {
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            var hasBounds = false;
            var finite = true;
            var sampleCount = 0;
            using (var meshHasher = SHA256.Create())
            using (var meshData = new MemoryStream())
            using (var meshWriter = new BinaryWriter(meshData, Encoding.UTF8, true))
            {
                foreach (var renderer in renderers)
                {
                    var baked = new Mesh { name = "ZZZPreviewBakeAudit" };
                    renderer.BakeMesh(baked, true);
                    var vertices = baked.vertices;
                    meshWriter.Write(renderer.name);
                    meshWriter.Write(vertices.Length);
                    var stride = Math.Max(1, vertices.Length / 256);
                    for (var i = 0; i < vertices.Length; i += stride)
                    {
                        var vertex = vertices[i];
                        if (!Finite(vertex)) finite = false;
                        var world = renderer.transform.TransformPoint(vertex);
                        if (!hasBounds) { bounds = new Bounds(world, Vector3.zero); hasBounds = true; }
                        else bounds.Encapsulate(world);
                        meshWriter.Write(vertex.x); meshWriter.Write(vertex.y); meshWriter.Write(vertex.z);
                        sampleCount++;
                    }
                    UnityEngine.Object.DestroyImmediate(baked);
                }
                meshWriter.Flush();
                meshHasher.TransformFinalBlock(meshData.ToArray(), 0, (int)meshData.Length);
                var boneHash = CaptureBoneSignature(animator, out var bonesFinite, out var boneCount);
                return new PoseCapture
                {
                    bounds = bounds,
                    audit = new PoseAudit
                    {
                        clip = clip.name, phase = phase, timeSeconds = time, normalizedTime = clip.length <= 0 ? 0 : time / clip.length,
                        meshSignatureSha256 = BitConverter.ToString(meshHasher.Hash).Replace("-", "").ToLowerInvariant(),
                        boneSignatureSha256 = boneHash, changedBoneTransforms = boneCount,
                        boundsDiagonal = bounds.size.magnitude, boundsCenterX = bounds.center.x, boundsCenterY = bounds.center.y, boundsCenterZ = bounds.center.z,
                        sampledVertices = sampleCount, meshFinite = finite, boneFinite = bonesFinite
                    }
                };
            }
        }

        private static string CaptureBoneSignature(Animator animator, out bool finite, out int boneCount)
        {
            var transforms = animator.GetComponentsInChildren<Transform>(true);
            finite = true;
            boneCount = 0;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            using (var hash = SHA256.Create())
            {
                foreach (var transform in transforms)
                {
                    if (transform == animator.transform) continue;
                    boneCount++;
                    var position = transform.localPosition;
                    var rotation = transform.localRotation;
                    var scale = transform.localScale;
                    if (!Finite(position) || !Finite(new Vector4(rotation.x, rotation.y, rotation.z, rotation.w)) || !Finite(scale)) finite = false;
                    writer.Write(transform.name);
                    writer.Write(position.x); writer.Write(position.y); writer.Write(position.z);
                    writer.Write(rotation.x); writer.Write(rotation.y); writer.Write(rotation.z); writer.Write(rotation.w);
                    writer.Write(scale.x); writer.Write(scale.y); writer.Write(scale.z);
                }
                writer.Flush();
                return BitConverter.ToString(hash.ComputeHash(stream.ToArray())).Replace("-", "").ToLowerInvariant();
            }
        }

        private static void PlaceCamera(Camera camera, Bounds bounds)
        {
            var size = Mathf.Max(bounds.size.y, bounds.size.x * 0.55f, bounds.size.z * 0.55f, 0.001f);
            var target = bounds.center + Vector3.up * size * 0.08f;
            camera.fieldOfView = 30f;
            camera.nearClipPlane = Mathf.Max(0.0001f, size * 0.012f);
            camera.farClipPlane = Mathf.Max(1f, size * 100f);
            camera.transform.position = target + new Vector3(size / (2f * Mathf.Tan(15f * Mathf.Deg2Rad) * .88f), 0f, 0f);
            camera.transform.LookAt(target);
        }

        private static Bounds BodyBounds(SkinnedMeshRenderer[] renderers)
        {
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool found = false;
            foreach (var renderer in renderers)
            {
                if (!renderer.enabled || !renderer.sharedMesh) continue;
                var name = renderer.sharedMesh.name;
                if (name.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("HairShadow", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                var mesh = new Mesh();
                renderer.BakeMesh(mesh, true);
                foreach (var vertex in mesh.vertices)
                {
                    var world = renderer.transform.TransformPoint(vertex);
                    if (!found) { bounds = new Bounds(world, Vector3.zero); found = true; }
                    else bounds.Encapsulate(world);
                }
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            if (!found) throw new InvalidDataException("Viewer has no enabled body geometry for framing.");
            return bounds;
        }

        private static ImageAudit RenderAndSave(Camera camera, string fileName, Bounds characterBounds, PreviewReport report)
        {
            var target = new RenderTexture(960, 1200, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.name = "XiaoZhaoPreviewCapture";
            target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            // One fixed initialization request at the same pose/camera/target.
            // The first cold URP request can lack initialized lighting/resources;
            // do not replace the textured-image assertion with a silhouette pass.
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderPipeline.SubmitRenderRequest(camera, request);
            var oldActive = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
            image.Apply(false, false);
            var bytes = image.EncodeToPNG();
            var path = Path.Combine(ReportRoot, fileName);
            File.WriteAllBytes(path, bytes);
            var background = image.GetPixel(4, 4);
            var pixels = image.GetPixels32();
            var screenBounds = ProjectBoundsToPixels(camera, characterBounds, image.width, image.height);
            var nonBackground = 0;
            for (var i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                if (Math.Abs(pixel.r - background.r) + Math.Abs(pixel.g - background.g) + Math.Abs(pixel.b - background.b) > 7) nonBackground++;
            }
            var foreground = 0;
            var foregroundUnique = new HashSet<Color32>();
            for (var y = screenBounds.yMin; y < screenBounds.yMax; y++)
            for (var x = screenBounds.xMin; x < screenBounds.xMax; x++)
            {
                var pixel = pixels[x + y * image.width];
                if (Math.Abs(pixel.r - background.r) + Math.Abs(pixel.g - background.g) + Math.Abs(pixel.b - background.b) <= 7) continue;
                foreground++;
                foregroundUnique.Add(pixel);
            }
            var audit = new ImageAudit
            {
                path = path, sha256 = Sha256Bytes(bytes), width = image.width, height = image.height,
                warmupRenderRequests = 1,
                nonBackgroundPixels = nonBackground, foregroundPixels = foreground, foregroundUniqueColors = foregroundUnique.Count,
                characterPixelBounds = screenBounds.ToString(), nonempty = bytes.Length > 1000, uniquePixels = foregroundUnique.Count > 16
            };
            report.images.Add(audit);
            RenderTexture.active = oldActive;
            UnityEngine.Object.DestroyImmediate(image);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            return audit;
        }

        private static RectInt ProjectBoundsToPixels(Camera camera, Bounds bounds, int width, int height)
        {
            var minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (var corner = 0; corner < 8; corner++)
            {
                var world = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                var screen = camera.WorldToScreenPoint(world);
                if (screen.z <= camera.nearClipPlane) continue;
                minimum = Vector2.Min(minimum, screen);
                maximum = Vector2.Max(maximum, screen);
            }
            if (float.IsInfinity(minimum.x) || float.IsInfinity(minimum.y)) return new RectInt(0, 0, 0, 0);
            var xMin = Mathf.Clamp(Mathf.FloorToInt(minimum.x), 0, width - 1);
            var yMin = Mathf.Clamp(Mathf.FloorToInt(minimum.y), 0, height - 1);
            var xMax = Mathf.Clamp(Mathf.CeilToInt(maximum.x) + 1, 0, width);
            var yMax = Mathf.Clamp(Mathf.CeilToInt(maximum.y) + 1, 0, height);
            return new RectInt(xMin, yMin, Math.Max(0, xMax - xMin), Math.Max(0, yMax - yMin));
        }

        private static bool MeshMotionObserved(List<PoseAudit> poses)
        {
            return poses.Select(p => p.meshSignatureSha256).Distinct().Count() > 1
                && poses.All(p => p.meshFinite && p.boneFinite && p.sampledVertices > 0);
        }

        private static void AddCheck(PreviewReport report, string name, bool passed, string detail)
        {
            report.checks.Add(new AuditCheck { name = name, passed = passed, detail = detail });
        }

        private static void EnsureDirectory(string path)
        {
            var absolute = ToFull(path);
            if (!Directory.Exists(absolute)) Directory.CreateDirectory(absolute);
        }

        private static string ToFull(string assetPath)
        {
            var project = Directory.GetParent(Application.dataPath).FullName;
            return Path.GetFullPath(Path.Combine(project, assetPath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static string SafeFile(string value)
        {
            return string.Concat(value.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c == '/' || c == '\\' ? '_' : c));
        }

        private static bool Finite(Vector3 value) { return Finite(value.x) && Finite(value.y) && Finite(value.z); }
        private static bool Finite(Vector4 value) { return Finite(value.x) && Finite(value.y) && Finite(value.z) && Finite(value.w); }
        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }

        private static string Sha256(string path)
        {
            using (var input = File.OpenRead(path))
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
        private static string Sha256Bytes(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
        private static void WriteReport(PreviewReport report)
        {
            Directory.CreateDirectory(ReportRoot);
            File.WriteAllText(Path.Combine(ReportRoot, "unity-editor-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
        }
    }
}
#endif
