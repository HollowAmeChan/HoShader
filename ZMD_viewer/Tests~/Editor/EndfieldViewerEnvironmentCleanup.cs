using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Explicit, pixel-gated removal of the historical panorama fallback.
    /// Preserves both source cubes and StudioVolume; never substitutes materials.</summary>
    public static class EndfieldViewerEnvironmentCleanup
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string LegacyCubePath = "Assets/EndfieldPreview/StudioReflection.cubemap";
        const string NativeCubePath = "Assets/EndfieldLocal/CharInfoCubemap/T_hdri_reflection_char_01.asset";
        const string VolumePath = "Assets/EndfieldPreview/StudioVolume.asset";
        const int Width = 1280, Height = 720, WarmupRequests = 4;

        [Serializable] sealed class FileProof { public string path, before, after; public bool unchanged; }
        [Serializable] sealed class StageProof
        {
            public string hierarchy, mesh; public string[] materials;
            public bool enabled, active;
        }
        [Serializable] sealed class PoseProof
        {
            public string hierarchy; public Vector3 position, scale; public Quaternion rotation; public bool active;
        }
        [Serializable] sealed class PoseList { public PoseProof[] transforms; }
        [Serializable] sealed class StageList { public StageProof[] renderers; }
        [Serializable] sealed class CameraProof
        {
            public Vector3 position; public Quaternion rotation;
            public float fieldOfView, aspect, nearClip, farClip, orthographicSize;
            public bool orthographic, physical; public Vector2 lensShift;
        }
        [Serializable] sealed class FeatureProof
        {
            public int frame, camera, aoFrame, aoCamera, aoCapsules, aoReceivers;
            public int dofFrame, dofCamera, dofDispatches, overlayFrame, overlayCamera, overlayDraws, overlayPreDepth, overlayIris;
            public int shadowFrame, shadowCamera, roleCasters, rimCasters, hairTReceivers, resolvedLights;
            public int floorFrame, floorCamera, floorCasters, receiverFrame, receiverCamera, receiverDraws, irisReceivers;
            public bool roleValid, rimValid, current;
            public string aoStatus, dofStatus, overlayStatus, shadowStatus, floorStatus;
        }
        [Serializable] sealed class FrameProof
        {
            public string png, poseSha256; public int width = Width, height = Height, nonfinitePixels, magentaPixels;
            public double meanLuminance; public CameraProof camera; public FeatureProof features;
        }
        [Serializable] sealed class Difference
        {
            public bool exactMatch; public int differingPixels, differingChannels;
            public float maximumAbsoluteDifference; public double meanAbsoluteDifference, rootMeanSquareDifference;
        }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-viewer-environment-cleanup-v1", startedUtc, completedUtc, unity, project, graphicsApi, output, outcome, error;
            public string scene = ScenePath, legacyCube = LegacyCubePath, replacementCube = NativeCubePath;
            public string boundary = "Same saved pose and default camera, 1280x720 Universal SingleCameraRequest, four warmups per capture, exact finite RGBAFloat comparison. No game-image parity claim. Source files and StudioVolume are preserved.";
            public string sceneBeforeSha256, sceneSavedSha256, pipelinePreparation;
            public bool passed, alreadyClean, saved, reopened, poseUnchanged, stageBindingsUnchanged, protectedFilesUnchanged;
            public bool legacyDependencyRemoved, rollbackAttempted, rollbackSucceeded;
            public int renderSettingsBindingsReplaced, probeBindingsReplaced;
            public string[] replacedProbes, reopenedDependencies;
            public StageProof[] originalStage;
            public FrameProof before, after, persisted;
            public Difference replacementDifference, persistedDifference;
            public List<FileProof> protectedFiles = new List<FileProof>();
            public List<string> runtimeErrors = new List<string>();
        }
        sealed class CaptureResult { public FrameProof proof; public Color[] pixels; }
        sealed class ProbeBinding { public ReflectionProbe probe; public Texture original; }
        [Serializable] sealed class SavedProbeBinding
        {
            public string hierarchy, mode, customCube, bakedCube;
            public bool originalCubeBound, noLegacyBinding;
        }
        [Serializable] sealed class SavedActorBinding
        {
            public string characterId, root, profile, cubemap, cubemapEvidence, sourceEvidence, contract;
            public bool active, materialPreviewOnly, originalCubeBound, evidencePresent;
        }
        [Serializable] sealed class SavedBindingsReport
        {
            public string schema = "zmd-viewer-environment-saved-bindings-v1", startedUtc, completedUtc, project, output, error;
            public string scope = "Read-only verification of the saved formal scene's reflection resources and all registered actor illumination profiles, including inactive actors. No rendering, pixel comparison, legacy migration, actor selection, camera edit or asset save is performed. Historical pixel-migration reports under TestResults/ViewerEnvironment remain separate evidence.";
            public string scene = ScenePath, nativeCube = NativeCubePath, legacyCube = LegacyCubePath;
            public bool passed, savedSceneLoaded, noLegacyDependency, renderSettingsNativeCube, probeBindingsValid, actorBindingsValid, protectedFilesUnchanged, loadedStateUnchanged;
            public int selectedCharacter;
            public string[] dependencies;
            public List<SavedProbeBinding> probes = new List<SavedProbeBinding>();
            public List<SavedActorBinding> actors = new List<SavedActorBinding>();
            public List<FileProof> protectedFiles = new List<FileProof>();
        }

        /// <summary>Checks persisted bindings without rerunning the historical pixel migration.</summary>
        public static bool VerifySavedBindings(out string reportPath)
        {
            var report = new SavedBindingsReport { startedUtc = DateTime.UtcNow.ToString("o"), project = Path.GetFullPath(".") };
            reportPath = null;
            Scene scene = default;
            try
            {
                Need(!Application.isPlaying, "Verify saved environment bindings in Edit Mode.");
                string expectedProject = Path.GetFullPath(Path.Combine(PackageRoot(), "..", "Tests~", "ZMD_viewer", "UnityProject"));
                Need(string.Equals(report.project.TrimEnd('\\', '/'), expectedProject.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase),
                    "Use only the sole repository Tests~/ZMD_viewer/UnityProject.");
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    Need(!SceneManager.GetSceneAt(i).isDirty, "Save all open scenes before read-only saved-binding verification.");
                report.output = Path.GetFullPath(Path.Combine("TestResults/ViewerEnvironmentBindings", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
                Need(!Directory.Exists(report.output), "Preserve earlier saved-binding reports.");
                Directory.CreateDirectory(report.output);
                reportPath = Path.Combine(report.output, "environment-saved-bindings.json");
                report.dependencies = AssetDatabase.GetDependencies(ScenePath, true);
                var protectedPaths = report.dependencies.Where(p => p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                    .Concat(new[] { ScenePath, LegacyCubePath, NativeCubePath, VolumePath }).Distinct().OrderBy(p => p, StringComparer.Ordinal);
                foreach (string path in protectedPaths) report.protectedFiles.Add(new FileProof { path = path, before = Hash(path) });
                scene = SceneManager.GetActiveScene();
                if (!scene.isLoaded || scene.path != ScenePath || SceneManager.sceneCount != 1)
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                report.savedSceneLoaded = scene.isLoaded && scene.path == ScenePath && !scene.isDirty;
                Need(report.savedSceneLoaded, "The saved formal scene must load without unsaved edits.");
                report.noLegacyDependency = !report.dependencies.Contains(LegacyCubePath);
                Need(report.noLegacyDependency, "The saved formal scene still depends on StudioReflection.cubemap.");
                var legacy = AssetDatabase.LoadAssetAtPath<Cubemap>(LegacyCubePath);
                var native = AssetDatabase.LoadAssetAtPath<Cubemap>(NativeCubePath);
                Need(legacy != null && native != null && legacy != native, "Both preserved source cubemaps must remain available.");
                report.renderSettingsNativeCube = RenderSettings.defaultReflectionMode == DefaultReflectionMode.Custom
                    && RenderSettings.customReflectionTexture == native;
                Need(report.renderSettingsNativeCube, "Saved RenderSettings must bind the native CharInfo cubemap in Custom mode.");
                foreach (var probe in SceneObjects<ReflectionProbe>(scene))
                    report.probes.Add(new SavedProbeBinding { hierarchy = Hierarchy(probe.transform), mode = probe.mode.ToString(),
                        customCube = AssetDatabase.GetAssetPath(probe.customBakedTexture), bakedCube = AssetDatabase.GetAssetPath(probe.bakedTexture),
                        originalCubeBound = probe.mode == ReflectionProbeMode.Custom && probe.customBakedTexture == native,
                        noLegacyBinding = probe.customBakedTexture != legacy && probe.bakedTexture != legacy && probe.texture != legacy });
                report.probeBindingsValid = report.probes.Count > 0 && report.probes.All(p => p.originalCubeBound && p.noLegacyBinding);
                Need(report.probeBindingsValid, "Every saved ReflectionProbe must bind the native cube and contain no legacy cube binding.");
                var viewers = SceneObjects<EndfieldViewerController>(scene);
                Need(viewers.Length == 1, "The formal scene must contain exactly one viewer registry.");
                var viewer = viewers[0]; report.selectedCharacter = viewer.selectedCharacter;
                var characters = viewer.characters ?? Array.Empty<EndfieldViewerCharacter>();
                string poseBefore = Pose(scene);
                var cameras = SceneObjects<Camera>(scene);
                string camerasBefore = string.Join("\n", cameras.Select(c => c.GetInstanceID() + "|" + c.enabled + "|" + JsonUtility.ToJson(CameraState(c))));
                foreach (var character in characters)
                {
                    Need(character != null && character.definition != null && character.root != null && character.root.scene == scene,
                        "Every registered actor must have a saved definition and scene-local root.");
                    var publisher = character.root.GetComponent<EndfieldIlluminationPublisher>();
                    var profile = publisher != null ? publisher.profile : null;
                    bool materialPreviewOnly = character.materialPreviewOnly;
                    if (!materialPreviewOnly)
                        Need(profile != null, "Full-contract actor lacks its own illumination publisher/profile: " + character.definition.characterId);
                    string profilePath = profile != null ? AssetDatabase.GetAssetPath(profile) : string.Empty;
                    if (!materialPreviewOnly)
                    {
                        Need(!string.IsNullOrWhiteSpace(profilePath), "Full-contract actor illumination profiles must be persisted assets.");
                        if (!report.protectedFiles.Any(p => p.path == profilePath))
                            report.protectedFiles.Add(new FileProof { path = profilePath, before = Hash(profilePath) });
                    }
                    bool originalCubeBound = profile != null && profile.characterCubemap == native;
                    bool evidencePresent = profile != null && !string.IsNullOrWhiteSpace(profile.cubemapEvidence)
                        && !string.IsNullOrWhiteSpace(profile.sourceEvidence);
                    report.actors.Add(new SavedActorBinding { characterId = character.definition.characterId,
                        root = Hierarchy(character.root.transform), active = character.root.activeInHierarchy,
                        materialPreviewOnly = materialPreviewOnly, contract = materialPreviewOnly ? "materialPreviewOnly" : "full-native-feature",
                        profile = profilePath, cubemap = profile != null ? AssetDatabase.GetAssetPath(profile.characterCubemap) : string.Empty,
                        cubemapEvidence = profile != null ? profile.cubemapEvidence : string.Empty,
                        sourceEvidence = profile != null ? profile.sourceEvidence : character.renderContractEvidence,
                        originalCubeBound = originalCubeBound, evidencePresent = evidencePresent });
                }
                var ids = report.actors.Select(a => a.characterId).ToArray();
                var fullContract = report.actors.Where(a => !a.materialPreviewOnly).ToArray();
                var materialPreview = report.actors.Where(a => a.materialPreviewOnly).ToArray();
                report.actorBindingsValid = ids.Contains("chr_0003_endminf") && ids.Contains("chr_0011_seraph")
                    && ids.Distinct().Count() == ids.Length
                    && fullContract.Length >= 2 && fullContract.All(a => a.originalCubeBound && a.evidencePresent)
                    && materialPreview.All(a => !string.IsNullOrWhiteSpace(a.sourceEvidence));
                Need(report.actorBindingsValid, "Full-contract actors require evidenced native-cube profiles; material-preview actors must retain explicit boundary evidence.");
                report.loadedStateUnchanged = !scene.isDirty && viewer.selectedCharacter == report.selectedCharacter && Pose(scene) == poseBefore
                    && string.Join("\n", cameras.Select(c => c.GetInstanceID() + "|" + c.enabled + "|" + JsonUtility.ToJson(CameraState(c)))) == camerasBefore;
                Need(report.loadedStateUnchanged, "Saved-binding verification changed the loaded actor, camera or scene state.");
                report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); }
            finally
            {
                try
                {
                    foreach (var proof in report.protectedFiles) { proof.after = Hash(proof.path); proof.unchanged = proof.before == proof.after; }
                    report.protectedFilesUnchanged = report.protectedFiles.Count > 0 && report.protectedFiles.All(p => p.unchanged);
                    if (!report.protectedFilesUnchanged) { report.passed = false; report.error += "\nProtected scene/material/cubemap/profile files changed."; }
                }
                catch (Exception error) { report.passed = false; report.error += "\nFile preservation verification failed: " + error; }
                report.completedUtc = DateTime.UtcNow.ToString("o");
                if (!string.IsNullOrEmpty(reportPath)) File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            }
            if (report.passed) Debug.Log("ZMD_VIEWER_ENVIRONMENT_SAVED_BINDINGS_OK " + reportPath);
            else Debug.LogError("ZMD_VIEWER_ENVIRONMENT_SAVED_BINDINGS_FAILED " + report.error);
            return report.passed;
        }

        [MenuItem("HoShader/Endfield Viewer/Audit and remove historical environment fallback")]
        public static void Run()
        {
            bool passed = Audit();
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        // Synchronous non-exiting entry for the single Editor delivery invocation.
        public static bool Audit()
        {
            var report = new Report { startedUtc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                project = Path.GetFullPath("."), graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            string backup = null; bool opened = false, listening = false;
            Texture oldReflection = null; var changedProbes = new List<ProbeBinding>();
            Camera camera = null; float originalAspect = 0;
            Application.LogCallback onLog = (message, trace, type) => {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    report.runtimeErrors.Add(type + ": " + message + "\n" + trace);
            };
            try
            {
                Need(!Application.isPlaying, "Run environment cleanup in Edit Mode.");
                Need(Application.unityVersion == "6000.3.15f1", "Use Unity 6000.3.15f1.");
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    Need(!SceneManager.GetSceneAt(i).isDirty, "Save all open scenes before this explicit audit.");
                string expectedProject = Path.GetFullPath(Path.Combine(PackageRoot(), "..", "Tests~", "ZMD_viewer", "UnityProject"));
                Need(string.Equals(report.project.TrimEnd('\\'), expectedProject.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase),
                    "Use only the sole repository Tests~/ZMD_viewer/UnityProject.");
                report.output = Path.GetFullPath(Path.Combine("TestResults/ViewerEnvironment", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
                Need(!Directory.Exists(report.output), "Preserve earlier environment evidence.");
                Directory.CreateDirectory(report.output);
                var scene = SceneManager.GetActiveScene();
                if (!scene.isLoaded || scene.path != ScenePath || SceneManager.sceneCount != 1)
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                opened = true;
                Need(scene.path == ScenePath && scene.isLoaded, "The saved formal scene is unavailable.");
                backup = Path.Combine(report.output, "scene-before.unity"); File.Copy(ScenePath, backup);
                report.sceneBeforeSha256 = Hash(ScenePath);
                camera = SceneObjects<Camera>(scene).Single(c => c.CompareTag("MainCamera") && c.isActiveAndEnabled);
                originalAspect = camera.aspect;
                var legacy = AssetDatabase.LoadAssetAtPath<Cubemap>(LegacyCubePath);
                var replacement = AssetDatabase.LoadAssetAtPath<Cubemap>(NativeCubePath);
                Need(legacy != null && replacement != null && legacy != replacement, "Both preserved source cubes must exist.");
                var illumination = SceneObjects<EndfieldIlluminationPublisher>(scene).Single(p => p.isActiveAndEnabled);
                Need(illumination.profile != null && illumination.profile.characterCubemap == replacement
                    && !string.IsNullOrWhiteSpace(illumination.profile.cubemapEvidence), "Replacement is not the formal native profile's evidenced cubemap.");
                var protectedPaths = AssetDatabase.GetDependencies(ScenePath, true).Where(p => p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                    .Concat(new[] { LegacyCubePath, NativeCubePath, VolumePath }).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToArray();
                Need(protectedPaths.Count(p => p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) >= 16, "Formal material coverage is incomplete.");
                foreach (string path in protectedPaths) report.protectedFiles.Add(new FileProof { path = path, before = Hash(path) });
                report.originalStage = Stages(scene); Need(report.originalStage.Length == 3, "Expected exactly three formal stage MeshRenderers.");
                Need(report.originalStage.All(s => s.enabled && s.active), "A formal stage renderer is disabled.");
                string originalPose = Pose(scene), originalStage = JsonUtility.ToJson(new StageList { renderers = report.originalStage });
                Application.logMessageReceived += onLog; listening = true;
                EnsurePipeline(report);
                var rendererData = RendererData(camera);
                var before = Capture(camera, scene, rendererData, report.output, "before"); report.before = before.proof;
                Need(Pose(scene) == originalPose, "Warmup or baseline rendering changed the saved pose.");
                oldReflection = RenderSettings.customReflectionTexture;
                if (oldReflection == legacy) { RenderSettings.customReflectionTexture = replacement; report.renderSettingsBindingsReplaced = 1; }
                foreach (var probe in SceneObjects<ReflectionProbe>(scene).Where(p => p.customBakedTexture == legacy))
                {
                    changedProbes.Add(new ProbeBinding { probe = probe, original = probe.customBakedTexture });
                    probe.customBakedTexture = replacement;
                }
                report.probeBindingsReplaced = changedProbes.Count;
                report.replacedProbes = changedProbes.Select(p => Hierarchy(p.probe.transform)).ToArray();
                report.alreadyClean = report.renderSettingsBindingsReplaced + report.probeBindingsReplaced == 0;
                var after = Capture(camera, scene, rendererData, report.output, "after"); report.after = after.proof;
                report.replacementDifference = Compare(before.pixels, after.pixels);
                Need(report.replacementDifference.exactMatch, "Environment replacement changed float pixels; scene will not be saved.");
                Need(JsonUtility.ToJson(report.before.camera) == JsonUtility.ToJson(report.after.camera), "A/B camera state changed.");
                report.poseUnchanged = Pose(scene) == originalPose;
                report.stageBindingsUnchanged = JsonUtility.ToJson(new StageList { renderers = Stages(scene) }) == originalStage;
                VerifyFiles(report);
                Need(report.poseUnchanged && report.stageBindingsUnchanged && report.protectedFilesUnchanged, "Pose, stage references or protected source files changed.");
                Need(report.runtimeErrors.Count == 0, "Rendering logged errors; review the evidence report.");
                camera.aspect = originalAspect;
                EditorSceneManager.MarkSceneDirty(scene);
                Need(EditorSceneManager.SaveScene(scene, ScenePath), "Saving the pixel-verified scene failed.");
                report.saved = true; report.sceneSavedSha256 = Hash(ScenePath);
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); report.reopened = scene.isLoaded;
                Need(report.reopened && scene.path == ScenePath, "Could not reopen the saved formal scene.");
                camera = SceneObjects<Camera>(scene).Single(c => c.CompareTag("MainCamera") && c.isActiveAndEnabled);
                originalAspect = camera.aspect;
                report.reopenedDependencies = AssetDatabase.GetDependencies(ScenePath, true);
                report.legacyDependencyRemoved = !report.reopenedDependencies.Contains(LegacyCubePath);
                Need(report.legacyDependencyRemoved, "The reopened formal scene still depends on StudioReflection.cubemap.");
                Need(RenderSettings.customReflectionTexture != legacy && SceneObjects<ReflectionProbe>(scene).All(p => p.customBakedTexture != legacy), "An exact legacy reflection binding survived reopening.");
                var persisted = Capture(camera, scene, RendererData(camera), report.output, "reopened"); report.persisted = persisted.proof;
                report.persistedDifference = Compare(before.pixels, persisted.pixels);
                report.poseUnchanged &= Pose(scene) == originalPose;
                report.stageBindingsUnchanged &= JsonUtility.ToJson(new StageList { renderers = Stages(scene) }) == originalStage;
                VerifyFiles(report);
                Need(report.persistedDifference.exactMatch && report.poseUnchanged && report.stageBindingsUnchanged
                    && report.protectedFilesUnchanged && report.runtimeErrors.Count == 0, "Reopened scene failed exact image/preservation checks.");
                Need(JsonUtility.ToJson(report.before.camera) == JsonUtility.ToJson(report.persisted.camera), "Reopened camera state changed.");
                report.passed = true; report.outcome = report.alreadyClean ? "already-clean-verified-saved-and-reopened" : "exact-legacy-bindings-replaced-verified-saved-and-reopened";
            }
            catch (Exception error)
            {
                report.error = error.ToString(); report.outcome = "rejected-no-unverified-save";
                if (opened)
                {
                    report.rollbackAttempted = true;
                    try
                    {
                        if (report.saved && backup != null) { File.Copy(backup, ScenePath, true); AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate); }
                        else
                        {
                            if (report.renderSettingsBindingsReplaced > 0) RenderSettings.customReflectionTexture = oldReflection;
                            foreach (var binding in changedProbes) if (binding.probe != null) binding.probe.customBakedTexture = binding.original;
                        }
                        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                        report.rollbackSucceeded = Hash(ScenePath) == report.sceneBeforeSha256;
                    }
                    catch (Exception rollback) { report.error += "\nROLLBACK FAILED: " + rollback; }
                }
            }
            finally
            {
                if (camera != null) camera.aspect = originalAspect;
                if (listening) Application.logMessageReceived -= onLog;
                report.completedUtc = DateTime.UtcNow.ToString("o");
                if (!string.IsNullOrEmpty(report.output) && Directory.Exists(report.output))
                    File.WriteAllText(Path.Combine(report.output, "environment-cleanup.json"), JsonUtility.ToJson(report, true));
            }
            if (report.passed) Debug.Log("ZMD_VIEWER_ENVIRONMENT_OK " + report.outcome + " " + report.output);
            else Debug.LogError("ZMD_VIEWER_ENVIRONMENT_FAILED " + report.error);
            return report.passed;
        }

        static void EnsurePipeline(Report report)
        {
            var asset = GraphicsSettings.currentRenderPipeline;
            Need(asset is UniversalRenderPipelineAsset, "The saved graphics/quality pipeline must already be URP.");
            if (RenderPipelineManager.currentPipeline == null)
            {
                var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                var prepare = typeof(RenderPipelineManager).GetMethod("TryPrepareRenderPipeline", flags, null, new[] { typeof(RenderPipelineAsset) }, null)
                    ?? typeof(RenderPipelineManager).GetMethod("PrepareRenderPipeline", flags, null, new[] { typeof(RenderPipelineAsset) }, null);
                Need(prepare != null, "This Unity version has no exact pipeline preparation signature.");
                object result = prepare.Invoke(null, new object[] { asset });
                Need(!(result is bool) || (bool)result, "Unity rejected preparation of the saved pipeline.");
                report.pipelinePreparation = prepare.Name + "(" + AssetDatabase.GetAssetPath(asset) + ")";
            }
            else report.pipelinePreparation = "Existing saved URP instance; no preparation needed.";
            Need(RenderPipelineManager.currentPipeline is UniversalRenderPipeline, "The prepared pipeline is not UniversalRenderPipeline.");
        }
        static UniversalRendererData RendererData(Camera camera)
        {
            var pipeline = new SerializedObject(GraphicsSettings.currentRenderPipeline);
            var extra = camera.GetComponent<UniversalAdditionalCameraData>(); Need(extra != null, "Default camera has no URP data.");
            int index = new SerializedObject(extra).FindProperty("m_RendererIndex").intValue;
            if (index < 0) index = pipeline.FindProperty("m_DefaultRendererIndex").intValue;
            var list = pipeline.FindProperty("m_RendererDataList");
            Need(index >= 0 && index < list.arraySize, "Camera renderer index is invalid.");
            var data = list.GetArrayElementAtIndex(index).objectReferenceValue as UniversalRendererData;
            Need(data != null, "Default camera does not use a UniversalRendererData."); return data;
        }
        static CaptureResult Capture(Camera camera, Scene scene, UniversalRendererData data, string output, string name)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                { name = "Environment cleanup " + name, hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1 };
            Texture2D read = null, png = null; var oldActive = RenderTexture.active; float aspect = camera.aspect;
            try
            {
                Need(target.Create(), "Failed to create environment capture target."); camera.aspect = (float)Width / Height;
                var cameraProof = CameraState(camera);
                for (int i = 0; i < WarmupRequests + 1; i++)
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                read = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
                read.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); read.Apply();
                var pixels = read.GetPixels(); var display = new Color[pixels.Length];
                var proof = new FrameProof { png = Path.Combine(output, name + ".png"), camera = cameraProof,
                    poseSha256 = HashText(Pose(scene)), features = Features(camera, data) };
                for (int i = 0; i < pixels.Length; i++)
                {
                    var c = pixels[i];
                    if (!float.IsFinite(c.r) || !float.IsFinite(c.g) || !float.IsFinite(c.b) || !float.IsFinite(c.a)) proof.nonfinitePixels++;
                    if (c.r > .9f && c.b > .9f && c.g < .05f) proof.magentaPixels++;
                    display[i] = c.gamma; proof.meanLuminance += display[i].r * .2126 + display[i].g * .7152 + display[i].b * .0722;
                }
                proof.meanLuminance /= pixels.Length;
                png = new Texture2D(Width, Height, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
                png.SetPixels(display); png.Apply(); File.WriteAllBytes(proof.png, png.EncodeToPNG());
                Need(proof.nonfinitePixels == 0 && proof.magentaPixels < pixels.Length / 100 && proof.meanLuminance > .02,
                    "Capture is nonfinite, shader-error magenta or nearly black: " + name);
                // Record exact camera/frame counters here; the delivery Player audit
                // owns the complete capability-count acceptance contract.
                Need(JsonUtility.ToJson(cameraProof) == JsonUtility.ToJson(CameraState(camera)), "Rendering changed camera pose/projection: " + name);
                return new CaptureResult { proof = proof, pixels = pixels };
            }
            finally
            {
                RenderTexture.active = oldActive; if (camera != null) camera.aspect = aspect;
                if (read != null) Object.DestroyImmediate(read); if (png != null) Object.DestroyImmediate(png);
                target.Release(); Object.DestroyImmediate(target);
            }
        }
        static FeatureProof Features(Camera camera, UniversalRendererData data)
        {
            var ao = camera.GetComponent<EndfieldGroundContactOcclusion>(); var dof = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>(); var shadows = camera.GetComponent<EndfieldCharacterShadow>();
            var floor = camera.GetComponent<EndfieldStageShadow>();
            Need(ao != null && dof != null && overlay != null && shadows != null && floor != null, "Formal camera capabilities are missing.");
            var receiver = data.rendererFeatures.OfType<EndfieldCharacterReceiverRendererFeature>().Single();
            var f = new FeatureProof { frame = Time.frameCount, camera = camera.GetInstanceID(),
                aoFrame = ao.LastFrame, aoCamera = ao.LastCameraInstanceId, aoCapsules = ao.LastCapsuleCount, aoReceivers = ao.LastReceiverDraws,
                dofFrame = dof.LastFrame, dofCamera = dof.LastCameraInstanceId, dofDispatches = dof.LastDispatches,
                overlayFrame = overlay.LastExecutedFrame, overlayCamera = overlay.LastExecutedCameraInstanceId, overlayDraws = overlay.LastExecutedDrawCount,
                overlayPreDepth = overlay.LastPreDepthDrawCount, overlayIris = overlay.LastIrisStencilDrawCount,
                shadowFrame = shadows.LastExecutedFrame, shadowCamera = shadows.LastExecutedCameraInstanceId, roleCasters = shadows.LastRoleCasterDrawCount,
                rimCasters = shadows.LastPunctualCasterDrawCount, hairTReceivers = shadows.LastHairTReceiverDrawCount, resolvedLights = shadows.LastResolvedLights,
                roleValid = shadows.LastRoleMaskValid, rimValid = shadows.LastPunctualVisibilityValid,
                floorFrame = floor.LastExecutedFrame, floorCamera = floor.LastExecutedCameraInstanceId, floorCasters = floor.LastExecutedDrawCount,
                receiverFrame = receiver.LastExecutedFrame, receiverCamera = receiver.LastExecutedCameraInstanceId,
                receiverDraws = receiver.LastExecutedDrawCount, irisReceivers = receiver.LastExecutedIrisDrawCount,
                aoStatus = ao.LastStatus, dofStatus = dof.LastStatus, overlayStatus = overlay.LastStatus, shadowStatus = shadows.LastStatus, floorStatus = floor.LastStatus };
            f.current = ao.isActiveAndEnabled && ao.visualEnabled && dof.isActiveAndEnabled && dof.visualEnabled
                && overlay.isActiveAndEnabled && overlay.visualEnabled && shadows.isActiveAndEnabled && shadows.enableRoleShadows && shadows.enablePunctualShadows
                && floor.isActiveAndEnabled && receiver.isActive && f.aoFrame == f.frame && f.aoCamera == f.camera && f.aoCapsules == 10 && f.aoReceivers > 0
                && f.dofFrame == f.frame && f.dofCamera == f.camera && f.dofDispatches == 11
                && f.overlayFrame == f.frame && f.overlayCamera == f.camera && f.overlayDraws == 3 && f.overlayPreDepth == 1 && f.overlayIris == 1
                && f.shadowFrame == f.frame && f.shadowCamera == f.camera && f.roleCasters == 9 && f.rimCasters == 16 && f.hairTReceivers == 1 && f.roleValid && f.rimValid
                && f.floorFrame == f.frame && f.floorCamera == f.camera && f.floorCasters > 0
                && f.receiverFrame == f.frame && f.receiverCamera == f.camera && f.receiverDraws > 0 && f.irisReceivers > 0;
            return f;
        }
        static Difference Compare(Color[] a, Color[] b)
        {
            Need(a.Length == Width * Height && b.Length == a.Length, "Capture dimensions differ.");
            var result = new Difference(); double total = 0, squared = 0;
            for (int i = 0; i < a.Length; i++)
            {
                bool changed = false;
                for (int c = 0; c < 4; c++)
                {
                    Need(float.IsFinite(a[i][c]) && float.IsFinite(b[i][c]), "Nonfinite comparison input.");
                    float d = Mathf.Abs(a[i][c] - b[i][c]); total += d; squared += (double)d * d;
                    result.maximumAbsoluteDifference = Mathf.Max(result.maximumAbsoluteDifference, d);
                    if (d != 0) { result.differingChannels++; changed = true; }
                }
                if (changed) result.differingPixels++;
            }
            result.meanAbsoluteDifference = total / (a.Length * 4L); result.rootMeanSquareDifference = Math.Sqrt(squared / (a.Length * 4L));
            result.exactMatch = result.differingChannels == 0 && result.maximumAbsoluteDifference == 0; return result;
        }
        static CameraProof CameraState(Camera c) => new CameraProof { position = c.transform.position, rotation = c.transform.rotation,
            fieldOfView = c.fieldOfView, aspect = c.aspect, nearClip = c.nearClipPlane, farClip = c.farClipPlane,
            orthographic = c.orthographic, orthographicSize = c.orthographicSize, physical = c.usePhysicalProperties, lensShift = c.lensShift };
        static string Pose(Scene scene) => JsonUtility.ToJson(new PoseList { transforms = SceneObjects<Transform>(scene)
            .Select(t => new PoseProof { hierarchy = Hierarchy(t), position = t.localPosition, rotation = t.localRotation, scale = t.localScale, active = t.gameObject.activeSelf })
            .OrderBy(p => p.hierarchy, StringComparer.Ordinal).ToArray() });
        static StageProof[] Stages(Scene scene) => SceneObjects<MeshRenderer>(scene).Select(r => new StageProof {
            hierarchy = Hierarchy(r.transform), enabled = r.enabled, active = r.gameObject.activeInHierarchy,
            mesh = Reference(r.GetComponent<MeshFilter>()?.sharedMesh), materials = r.sharedMaterials.Select(Reference).ToArray()
        }).OrderBy(r => r.hierarchy, StringComparer.Ordinal).ToArray();
        static string Reference(Object value)
        {
            if (value == null) return "null";
            Need(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value, out string guid, out long local), "Stage reference is not a persistent source asset.");
            return AssetDatabase.GetAssetPath(value) + "|" + guid + ":" + local;
        }
        static T[] SceneObjects<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
        static string Hierarchy(Transform t) => (t.parent != null ? Hierarchy(t.parent) + "/" : "") + t.name + "[" + t.GetSiblingIndex() + "]";
        static void VerifyFiles(Report report)
        {
            foreach (var proof in report.protectedFiles) { proof.after = Hash(proof.path); proof.unchanged = proof.before == proof.after; }
            report.protectedFilesUnchanged = report.protectedFiles.All(p => p.unchanged);
        }
        static string PackageRoot() => UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(EndfieldViewerController).Assembly).resolvedPath;
        static string Hash(string path) { using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path)) return Hex(sha.ComputeHash(stream)); }
        static string HashText(string text) { using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))); }
        static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "");
        static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
