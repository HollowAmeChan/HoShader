using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Separate saved native-wall scene, real Play animation and frozen native post session. Never opens a window.</summary>
    [InitializeOnLoad]
    public static class EndfieldNativeFloorBasisBloomDisplayPlayChecks
    {
        const string PendingKey = "HoShader.ZMD.NativeFloorBasisBloomDisplayPlay.Pending.v1";
        const string AwaitPlay = "await-play", Warmup = "play-warmup", Second = "await-second", AwaitEdit = "await-edit";
        const double Interval = .4;
        const string CompositeEvidenceSha = "7BACB5C16C962B549D0BE8C687BDDA06F3FA443DB6E41FA42C5F1788DDE05CAC";
        const string CompositeReviewSha = "AB971B7CB9F1AE0D95205987302D649C006434CFA370188F8FD325DE6D528B49";
        const string SceneSha = "3EFE45E3B936FC9700B157EA48091EC6C2C6FE5523A0890C5069258363090FAF";
        const string FloorShaderSha = "C93B341E44CAD46158585B66077E286C75AC2CBB324CC8250228859E68F8D86F";
        const string WallShaderSha = "D9200AC152910B22E6ECD0E3A0E855AFEA8807BB2F6C94A9ADA2059C46C1D494";
        [Serializable] public sealed class SourceContract
        {
            public string sceneEvidence, sceneEvidenceSha256, integrationEvidence, integrationEvidenceSha256, scene, sceneSha256, capturedInput, capturedInputSha256, studyShader, studyShaderSha256;
            public string floorInput, floorInputSha256, floorShader, floorShaderSha256;
            public int provenFloorPixelsFromEmpty, provenVisibleFloorPixels;
        }
#pragma warning disable CS0649
        [Serializable] sealed class IdentityDto { public string path, sha256; }
        [Serializable] sealed class SceneEvidenceDto
        {
            public string schema, studyScene, studySceneSha256, shaderSourceSha256; public bool passed, savedBinderReloaded, floorControlledCameraBasisVerified, wallControlledUnityBasisVerified, explicitNoFlipWallShaderReloaded, dedicatedLocalFloorBinderVerified;
            public IdentityDto floorInput, verifiedWallBasisEvidence;
        }
        [Serializable] sealed class ContributionDto { public int floorPixels, visibleFloorPixels, backgroundFailures; }
        [Serializable] sealed class IntegrationEvidenceDto
        {
            public string schema; public bool passed, serializedDedicatedBinderAndExplicitShaders, allPreviousScenesAndPinnedSourcesStillUnchanged;
            public IdentityDto actualUnityReport; public ContributionDto contributionCounts;
        }
        [Serializable] sealed class WallBasisDto { public string schema; public bool passed; public IdentityDto capturedInput; }
#pragma warning restore CS0649
        [Serializable] public sealed class BoneRow { public string path; public float[] localPose; }
        [Serializable] public sealed class BoneRows { public List<BoneRow> rows = new List<BoneRow>(); }
        [Serializable] public sealed class ObjectProof
        {
            public string key, name, type, beforeJson, afterJson, beforeSha256, afterSha256;
            public bool beforeDirty, afterDirty, temporaryDirtyCleared, unchanged;
        }

        public static SourceContract ReadSourceContract(string sceneEvidence, string integrationEvidence)
        {
            sceneEvidence = Path.GetFullPath(sceneEvidence); integrationEvidence = Path.GetFullPath(integrationEvidence);
            Need(File.Exists(sceneEvidence) && File.Exists(integrationEvidence) && EndfieldNativeDisplayImport.Hash(sceneEvidence) == CompositeEvidenceSha && EndfieldNativeDisplayImport.Hash(integrationEvidence) == CompositeReviewSha, "Exact actual IdentityRows composite and independent full-raw review required.");
            var saved = JsonUtility.FromJson<SceneEvidenceDto>(File.ReadAllText(sceneEvidence));
            var review = JsonUtility.FromJson<IntegrationEvidenceDto>(File.ReadAllText(integrationEvidence));
            Need(saved != null && saved.schema == "endfield-original-floor-wall-basis-composite-study-v1" && saved.passed && saved.savedBinderReloaded && saved.floorControlledCameraBasisVerified && saved.wallControlledUnityBasisVerified && saved.explicitNoFlipWallShaderReloaded && saved.dedicatedLocalFloorBinderVerified, "Verified new Floor/wall basis composite required.");
            Need(review != null && review.schema == "endfield-original-floor-wall-basis-composite-independent-review-v1" && review.passed && review.serializedDedicatedBinderAndExplicitShaders && review.allPreviousScenesAndPinnedSourcesStillUnchanged && review.actualUnityReport?.sha256 == CompositeEvidenceSha && review.contributionCounts != null && review.contributionCounts.floorPixels == 643261 && review.contributionCounts.visibleFloorPixels == 643226 && review.contributionCounts.backgroundFailures == 0, "Independent full raw and explicit saved binder/shader review required.");
            string scene = saved.studyScene?.Replace('\\', '/');
            Need(!string.IsNullOrEmpty(scene) && scene.StartsWith("Assets/EndfieldStudies/", StringComparison.Ordinal) && !scene.Contains("..") && saved.studySceneSha256 == SceneSha && saved.shaderSourceSha256 == FloorShaderSha && saved.floorInput?.sha256 == EndfieldNativeFloorBasisSceneStudy.InputSha, "Exact new saved fixed-camera scene and original Floor input required.");
            Need(saved.verifiedWallBasisEvidence != null && EndfieldNativeDisplayImport.Hash(saved.verifiedWallBasisEvidence.path) == saved.verifiedWallBasisEvidence.sha256, "Pinned Wall basis evidence changed.");
            var wall = JsonUtility.FromJson<WallBasisDto>(File.ReadAllText(saved.verifiedWallBasisEvidence.path));
            Need(wall != null && wall.passed && wall.schema == "endfield-native-wall-camera-basis-v2" && wall.capturedInput?.sha256 == EndfieldNativeWallSceneStudy.InputSha, "Original captured wall input required.");
            var result = new SourceContract { sceneEvidence = sceneEvidence, sceneEvidenceSha256 = CompositeEvidenceSha, integrationEvidence = integrationEvidence, integrationEvidenceSha256 = CompositeReviewSha,
                scene = scene, sceneSha256 = SceneSha, capturedInput = Path.GetFullPath(wall.capturedInput.path), capturedInputSha256 = wall.capturedInput.sha256,
                studyShader = Path.Combine(Path.GetDirectoryName(scene), "NativeWallAlreadyNativeBasis.shader").Replace('\\', '/'), studyShaderSha256 = WallShaderSha,
                floorInput = Path.GetFullPath(saved.floorInput.path), floorInputSha256 = saved.floorInput.sha256,
                floorShader = Path.Combine(Path.GetDirectoryName(scene), "NativeFloorSceneStudy.shader").Replace('\\', '/'), floorShaderSha256 = FloorShaderSha,
                provenFloorPixelsFromEmpty = review.contributionCounts.floorPixels, provenVisibleFloorPixels = review.contributionCounts.visibleFloorPixels };
            VerifySourceContract(result); return result;
        }

        public static void VerifySourceContract(SourceContract source)
        {
            Need(source != null && source.provenFloorPixelsFromEmpty > 1000 && source.provenVisibleFloorPixels > 1000, "Missing nonzero-wall source contract.");
            foreach (var file in new[] { new[] { source.sceneEvidence, source.sceneEvidenceSha256 }, new[] { source.integrationEvidence, source.integrationEvidenceSha256 },
                new[] { source.scene, source.sceneSha256 }, new[] { source.capturedInput, source.capturedInputSha256 }, new[] { source.studyShader, source.studyShaderSha256 }, new[] { source.floorInput, source.floorInputSha256 }, new[] { source.floorShader, source.floorShaderSha256 } })
                Need(File.Exists(file[0]) && EndfieldNativeDisplayImport.Hash(file[0]) == file[1], "Saved wall source/evidence identity changed: " + file[0]);
        }

        public static EndfieldNativeWallSceneStudy RequireSceneContract(SourceContract source, Camera camera, bool requireProjection)
        {
            VerifySourceContract(source);
            var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
            var wall = Object.FindFirstObjectByType<EndfieldNativeWallSceneStudy>();
            Need(camera != null && camera.gameObject.scene.path == source.scene && controls != null && controls.gameObject.scene == camera.gameObject.scene
                && controls.enabled && controls.animator != null && controls.previewCamera == camera && controls.useSourceOverview && controls.sourceOverview != null
                && controls.sourceOverview.gameObject.scene == camera.gameObject.scene && controls.sourceOverview.isActiveAndEnabled && controls.sourceOverview.targetCamera == camera
                && controls.sourceOverview.useCapturedPose && controls.sourceOverview.capturedPoseAvailable && !string.IsNullOrEmpty(controls.sourceOverview.capturedPoseEvidence), "Use the saved study's enabled captured-pose Overview/controls and their bound camera.");
            Need(wall != null && wall.gameObject.scene == camera.gameObject.scene && wall.isActiveAndEnabled && wall.Ready && wall.fixedCamera == camera && wall.WallRenderer != null
                && wall.WallRenderer.enabled && wall.WallRenderer.gameObject.activeInHierarchy && wall.originalMesh != null && wall.originalMesh.vertexCount == 1028
                && AssetDatabase.GetAssetPath(wall.studyShader) == source.studyShader && string.Equals(Path.GetFullPath(wall.capturedInput), source.capturedInput, StringComparison.OrdinalIgnoreCase),
                "The original native-wall binder, saved shader/input and enabled wall renderer must be live in the same fixed-camera study.");
            var floor = RequireFloorContract(source, camera);
            var actors = controls.animator.GetComponentsInChildren<Renderer>(true);
            Need(actors.OfType<SkinnedMeshRenderer>().Any(x => x.enabled && x.gameObject.activeInHierarchy && x.sharedMesh != null && x.sharedMesh.vertexCount > 1000), "Actual enabled skinned character geometry is required.");
            Need(!Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Any(x => x.enabled && x.gameObject.activeInHierarchy && x != wall.WallRenderer && x != floor.FloorRenderer && !actors.Contains(x)), "Only the validated native Floor and wall plus original actor are accepted.");
            Need(actors.All(x => x.shadowCastingMode == ShadowCastingMode.Off) && Object.FindObjectsByType<Light>(FindObjectsSortMode.None).All(x => x.shadows == LightShadows.None), "This study defers cast shadows and foot AO.");
            var publisher = Object.FindFirstObjectByType<HoShader.ZMDURP.EndfieldPunctualPublisher>();
            Need(publisher != null && publisher.gameObject.scene == camera.gameObject.scene && publisher.isActiveAndEnabled && publisher.disableRimShadowOcclusionForPreview, "Keep the enabled explicit unshadowed captured source-Rim contract.");
            if (requireProjection)
            {
                var overview = controls.sourceOverview;
                Vector3 expectedPosition = overview.sourceToPreview.MultiplyPoint3x4(overview.capturedSourcePosition);
                Quaternion expectedRotation = Quaternion.LookRotation(overview.sourceToPreview.MultiplyVector(overview.capturedSourceForward), overview.sourceToPreview.MultiplyVector(overview.capturedSourceUp));
                Need(float.IsFinite(camera.aspect) && Mathf.Abs(camera.aspect - 1.6f) < 1e-5f && float.IsFinite(camera.fieldOfView)
                    && Mathf.Abs(camera.fieldOfView - overview.EvaluateVerticalFov(1.6f)) < 1e-5f && Mathf.Abs(camera.fieldOfView - 22.169836f) < 2e-5f
                    && !camera.orthographic && !camera.usePhysicalProperties && camera.lensShift == Vector2.zero
                    && Mathf.Abs(camera.nearClipPlane - overview.nearClip) < 1e-6f && Mathf.Abs(camera.farClipPlane - overview.farClip) < 1e-6f
                    && Vector3.Distance(camera.transform.position, expectedPosition) < 1e-5f && Vector3.Distance(camera.transform.forward, expectedRotation * Vector3.forward) < 1e-5f
                    && Vector3.Distance(camera.transform.up, expectedRotation * Vector3.up) < 1e-5f, "Fixed captured pose/aspect1.6/FOV policy required; this entry never applies the camera pose.");
            }
            return wall;
        }
        static EndfieldNativeFloorBasisSceneStudy RequireFloorContract(SourceContract source, Camera camera)
        {
            var floor = Object.FindFirstObjectByType<EndfieldNativeFloorBasisSceneStudy>();
            Need(floor != null && floor.gameObject.scene == camera.gameObject.scene && floor.isActiveAndEnabled && floor.Ready && floor.fixedCamera == camera && floor.FloorRenderer != null && floor.FloorRenderer.enabled && floor.FloorRenderer.gameObject.activeInHierarchy && floor.originalMesh != null && floor.originalMesh.vertexCount == 4 && floor.originalMesh.GetIndexCount(0) == 6 && AssetDatabase.GetAssetPath(floor.studyShader) == source.floorShader && string.Equals(Path.GetFullPath(floor.capturedInput), source.floorInput, StringComparison.OrdinalIgnoreCase) && !floor.controlledRepeat, "Enabled dedicated already-native Floor binder and original inputs required.");
            Need(Object.FindObjectsByType<EndfieldNativeFloorSceneStudy>(FindObjectsSortMode.None).Length == 0 && floor.FloorRenderer.sharedMaterial != null && new[] { "_EFTransportCamera", "_EFTransportRestoreNativeY", "_EFBasisCameraRoute", "_EFTransportTarget", "_EFTransportDiagnostic" }.All(key => floor.FloorRenderer.sharedMaterial.GetFloat(key) == 0), "No legacy Floor binder or active diagnostic/reflection is allowed.");
            return floor;
        }
        [Serializable] public sealed class FileProof { public string path, before, after; public bool unchanged; }
        [Serializable] public sealed class TextureProof { public string path, sha256, format; public int width, height, bytes, rowPitch, nonfiniteComponents; }
        [Serializable] public sealed class Frame
        {
            public int candidate, renderCount; public string label, cameraBefore, cameraAfter, dataBefore, dataAfter, poseBefore, poseAfter;
            public bool sourceStateRestored, activeTargetRestored, wallBinderReady, floorBinderReady; public int punctualLights, unshadowedRimLights; public TextureProof source, encoded, presentation, bloom;
            public List<TextureProof> bloomStages = new List<TextureProof>();
        }
        [Serializable] public sealed class Sample
        {
            public int frame, animatorState; public double time, editorTime; public float normalizedTime, animatorSpeed, cameraAspect, cameraFov, expectedFovAtAspect1_6, explicitCaptureAspectOverride;
            public int cameraPixelWidth, cameraPixelHeight, boneCount; public string clip, poseSha256, bonePosePath, bonePoseSha256; public bool animatorEnabled, wallBinderReady, floorBinderReady, compositeEvidenceVerified, sameHdrAcrossCandidates, sameBloomAcrossCandidates, candidatesDistinct;
            public List<Frame> candidates = new List<Frame>();
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-native-floor-basis-bloom-display-play-checks-v1", output, spec, specSha256, startedUtc, completedUtc, phase, error;
            public string unity, api, device, colorSpace, sceneBefore, sceneAfter, profileFixtureSha256;
            public SourceContract sourceContract;
            public string boundary = "Separate saved verified IdentityRows Floor/wall fixed-camera study, two actual Play times with existing Animator/controls; no manual clip evaluation, Animator disable or pose Apply by this checker. Fresh2560x1600 FP16 HDR →17 native R11 Bloom stages → native352/both original LUT candidates. Nonzero native Floor/wall provenance is the pinned independently reviewed composite; no new per-time visibility-toggle experiment. Bone snapshots require actual natural skeleton motion. No footAO/DoF/TAA/history, original game pixels, LUT winner or game-frame acceptance.";
            public string screenBoundary = "No GUI/window opened; screen/GUI transport calibration and visual presentation have NOT been performed or accepted.";
            public string rowOrder = "x-fast-y0-first-no-transform";
            public string setupBoundary = "Dedicated hidden batch opens only the new scene/hash pinned by validated IdentityRows composite and independent review, persisted across domain reload. Only explicit preview aspect override and camera.aspect change in memory before EnterPlay; no scene/asset save. Actual viewport is separate from fixed2560x1600 targets. Ordinary scene controls/Animator/binder own Play updates. ExitPlay reopens the same saved scene and restores override/aspect/matrices; stable-reference full JSON, dirty flags, wall bounds and complete source file identities are retained. Original default and study scene files must remain unchanged.";
            public int width = 2560, height = 1600, enteredFrame, editorPlayOptions, inputCalibrationTexels;
            public long deadlineUtcTicks, cleanupDeadlineUtcTicks;
            public double enteredTime, observedInterval;
            public float originalAspect, originalAnimatorSpeed, originalAspectOverride, captureAspectOverride = 1.6f;
            public float[] originalProjection, originalView;
            public string originalCameraState, restoredCameraState, originalTransformState, restoredTransformState, originalAnimatorState, restoredAnimatorState, originalOverviewState, restoredOverviewState;
            public bool originalAnimatorEnabled, originalCameraDirty, originalAnimatorDirty, originalOverviewDirty, setupPrepared, setupRestored, enteredActualPlayMode, exitedPlayMode;
            public bool editorPlayOptionsEnabled, inputCalibrationPassed, disposed, sourceFilesUnchanged, implementationFilesUnchanged;
            public bool animatorTimeAdvanced, poseChanged, bonePoseChanged, sourcePixelsChanged, bloomPixelsChanged, encodedPixelsChanged, passed;
            public bool originalSceneDirty, restoredSceneDirty, boundsRestored, objectStatesRestored, sourceContractVerified;
            public Bounds originalWallBounds, restoredWallBounds, originalFloorBounds, restoredFloorBounds;
            public List<ObjectProof> objectProofs = new List<ObjectProof>();
            public List<FileProof> sourceFiles = new List<FileProof>(), implementationFiles = new List<FileProof>();
            public List<string> lutSha256 = new List<string>();
            public List<Sample> samples = new List<Sample>();
        }
        static Report report;
        static EndfieldNativeBloomDisplaySession session;
        static bool finishing;

        static EndfieldNativeFloorBasisBloomDisplayPlayChecks()
        {
            EditorApplication.playModeStateChanged += PlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
            EditorApplication.quitting += Quitting;
            if (!string.IsNullOrEmpty(SessionState.GetString(PendingKey, ""))) EditorApplication.delayCall += Resume;
        }
        public static void Run()
        {
            try
            {
                Need(Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode, "Start only in an isolated hidden batch Edit Mode process.");
                Need(string.IsNullOrEmpty(SessionState.GetString(PendingKey, "")), "A Bloom Play check is already pending.");
                string[] args = Environment.GetCommandLineArgs();
                string output = Arg(args, "-endfieldFloorBasisBloomPlayOutput"), spec = Arg(args, "-endfieldFloorBasisBloomPlaySpec");
                var sourceContract = ReadSourceContract(Arg(args, "-endfieldFloorBasisBloomPlaySceneEvidence"), Arg(args, "-endfieldFloorBasisBloomPlayIntegrationEvidence"));
                Need(!Directory.Exists(output) && !File.Exists(output), "Preserve all previous Play evidence.");
                Directory.CreateDirectory(output);
                report = new Report { output = output, spec = spec, sourceContract = sourceContract, specSha256 = EndfieldNativeDisplayImport.Hash(spec), startedUtc = DateTime.UtcNow.ToString("O"),
                    phase = AwaitPlay, deadlineUtcTicks = DateTime.UtcNow.AddMinutes(5).Ticks, unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(),
                    device = SystemInfo.graphicsDeviceName, colorSpace = QualitySettings.activeColorSpace.ToString(), editorPlayOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled,
                    editorPlayOptions = (int)EditorSettings.enterPlayModeOptions };
                Persist();
                Need(report.specSha256 == EndfieldNativeBloomDisplaySession.SpecSha256, "The explicit captured spec hard SHA does not match.");
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear, "Require D3D11 Linear.");
                EditorSceneManager.OpenScene(report.sourceContract.scene);
                Need(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty, "Start from the clean saved native-wall scene without changing the original default or study file.");
                Need(AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset) != null, "Prepare the existing original LUT profile before this read-only scene Play check; this entry must not create/save assets.");
                var profile = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset); Need(profile != null && profile.Validate(out _), "Existing original display profile must already be valid; no creation is permitted."); EndfieldNativeDisplayImport.VerifySaved(profile);
                report.profileFixtureSha256 = profile.fixtureSha256; report.lutSha256 = profile.candidates.Select(c => c.lutSha256).ToList();
                RememberSources(report.sourceFiles);
                report.sceneBefore = EndfieldNativeDisplayImport.Hash(report.sourceContract.scene);
                RememberImplementations();
                var camera = Camera.main; var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
                var wall = RequireSceneContract(report.sourceContract, camera, false);
                Need(camera != null && controls?.animator != null && controls.sourceOverview != null && controls.sourceOverview.useCapturedPose
                    && controls.sourceOverview.capturedPoseAvailable && controls.sourceOverview.targetCamera == camera && controls.previewCamera == camera, "Use the captured pose adapter and its bound actual main camera.");
                Need(camera.pixelWidth > 0 && camera.pixelHeight > 0, "Record the actual source viewport separately from the fixed native target.");
                report.originalAspect = camera.aspect; report.originalProjection = Matrix(camera.projectionMatrix); report.originalView = Matrix(camera.worldToCameraMatrix);
                report.originalCameraState = StableState(camera); report.originalTransformState = StableState(camera.transform); report.originalAnimatorState = StableState(controls.animator);
                report.originalAspectOverride = controls.sourceOverview.fixedCapturePreviewAspectOverride; report.originalOverviewState = StableState(controls.sourceOverview);
                report.originalAnimatorEnabled = controls.animator.enabled; report.originalAnimatorSpeed = controls.animator.speed;
                report.originalCameraDirty = EditorUtility.IsDirty(camera); report.originalAnimatorDirty = EditorUtility.IsDirty(controls.animator);
                report.originalOverviewDirty = EditorUtility.IsDirty(controls.sourceOverview);
                report.originalSceneDirty = camera.gameObject.scene.isDirty; report.originalWallBounds = wall.WallRenderer.bounds; report.originalFloorBounds = RequireFloorContract(report.sourceContract, camera).FloorRenderer.bounds;
                report.objectProofs = SetupObjects(camera, controls, wall).Select(value => new ObjectProof { key = StableKey(value), name = value.name, type = value.GetType().FullName,
                    beforeJson = StableJson(value), beforeSha256 = StableState(value), beforeDirty = EditorUtility.IsDirty(value) }).ToList();
                report.setupPrepared = true;
                controls.sourceOverview.fixedCapturePreviewAspectOverride = report.captureAspectOverride;
                camera.aspect = 1.6f; // Only pre-Play in-memory setup. Ordinary controls own the camera throughout Play.
                Persist(); EnsureTick(); EditorApplication.EnterPlaymode();
            }
            catch (Exception error)
            {
                if (report == null) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); }
                else Abort(error);
            }
        }
        static void RememberImplementations()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
            string[] paths = {
                "Tests~/ZMD_URP/Research/NativeFloorCameraTransport_20261115/BasisPlayProbeV1/EndfieldNativeFloorBasisBloomDisplayPlayChecks.cs",
                "Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplaySession.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeDisplaySession.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeDisplayImport.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeDisplayProfile.cs",
                "Tests~/ZMD_URP/Runtime/EndfieldSourceOverviewCamera.cs", "Tests~/ZMD_URP/Runtime/EndfieldPreviewControls.cs", "Tests~/ZMD_URP/Runtime/EndfieldNativeWallSceneStudy.cs", "Tests~/ZMD_URP/Runtime/EndfieldNativeFloorBasisSceneStudy.cs",
                "Tests~/ZMD_URP/Shaders/EndfieldNativeFloorCameraBasis.shader", "Tests~/ZMD_URP/Shaders/EndfieldNativeMenuWallCameraBasis.shader", "ZMD_URP/Runtime/EndfieldPunctualPublisher.cs",
                "ZMD_URP/Runtime/EndfieldNativeBloomGraph.cs", "ZMD_URP/Runtime/Shaders/EndfieldNativeBloom.compute", "ZMD_URP/Runtime/Shaders/EndfieldNativePost.shader", "ZMD_URP/Runtime/Shaders/EndfieldNativePostCore.hlsl",
                "Tests~/ZMD_URP/Editor/EndfieldNativeFloorBasisCompositeStudyChecks.cs", "Tests~/ZMD_URP/Runtime/EndfieldNativeFloorSceneStudy.cs" };
            foreach (string relative in paths)
            {
                string path = Path.Combine(root, relative); string hash = EndfieldNativeDisplayImport.Hash(path);
                string frozen = FrozenPostHash(Path.GetFileName(path)); if (frozen != null) Need(hash == frozen, "Previously validated post source must remain frozen: " + relative);
                report.implementationFiles.Add(new FileProof { path = path, before = hash });
                if (relative.EndsWith("EndfieldNativeFloorBasisBloomDisplayPlayChecks.cs", StringComparison.Ordinal)) Need(EndfieldNativeDisplayImport.Hash(Path.Combine(Application.dataPath, "Editor", Path.GetFileName(path))) == hash, "Actual Research probe import differs.");
                else if (relative.Contains("/Runtime/EndfieldNative") && relative.EndsWith("SceneStudy.cs", StringComparison.Ordinal)) Need(EndfieldNativeDisplayImport.Hash(Path.Combine(Application.dataPath, "Scripts", Path.GetFileName(path))) == hash, "Actual scene binder import differs.");
                else if (relative.StartsWith("Tests~/ZMD_URP/Runtime/", StringComparison.Ordinal)) Need(EndfieldNativeDisplayImport.Hash(Path.Combine(Application.dataPath, Path.GetFileName(path))) == hash, "Actual runtime helper import differs.");
                else if (relative.StartsWith("Tests~/ZMD_URP/Editor/", StringComparison.Ordinal)) Need(EndfieldNativeDisplayImport.Hash(Path.Combine(Application.dataPath, "Editor", Path.GetFileName(path))) == hash, "Actual Editor helper import differs.");
            }
        }
        static void RememberSources(List<FileProof> list)
        {
            Remember("Assets/EndfieldPreview", list); Remember("Assets/EndfieldDisplay", list); Remember("Assets/EndfieldStudies", list); Remember("ProjectSettings", list);
        }
        static string FrozenPostHash(string name) => name switch {
            "EndfieldNativeBloomDisplaySession.cs" => "769B374B830A6A9A69AFDF52F5CF2EF715DE040EED861469B055647E8BC7E25E",
            "EndfieldNativeDisplaySession.cs" => "0ECC44DABF81A1B9B25D553D46BCEB81BF99EB9272AB43006E61C885E6C5AE7D",
            "EndfieldNativeDisplayImport.cs" => "8B89D1CD05F10BFC68C2063F1F83DC07FEBA9D334054A8D7E9EF73DA6EB6794C",
            "EndfieldNativeBloomGraph.cs" => "E0287AAF8E275347DC2A772C7A002058F2B8701B80B459A0CDB4FFCF3CAF6B38",
            "EndfieldNativeBloom.compute" => "796A4FEFD473E65F432F885AC28856A9654E5FD1BB2FEC57755008D175E33898",
            "EndfieldNativePost.shader" => "71FFC57B8D0BF6AF8C5454F1D7F2C925E4C64D70E2BDA87E28E3E943E51E2F10",
            "EndfieldNativePostCore.hlsl" => "4D78E6A00EAC5CB400E199533632DFFAFA739F5FAA7624B0B7C394B0C1403A7F", _ => null };
        static void Remember(string folder, List<FileProof> list)
        {
            Need(Directory.Exists(folder), "Missing resource folder: " + folder);
            foreach (string p in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal))
                list.Add(new FileProof { path = p, before = EndfieldNativeDisplayImport.Hash(p) });
        }
        static void Resume() { if (Load()) { finishing = false; EnsureTick(); EditorApplication.QueuePlayerLoopUpdate(); } }
        static bool Load()
        {
            if (report != null) return true;
            string pending = SessionState.GetString(PendingKey, "");
            if (string.IsNullOrEmpty(pending)) return false;
            report = JsonUtility.FromJson<Report>(pending); return report != null;
        }
        static void Persist() { if (report != null) SessionState.SetString(PendingKey, JsonUtility.ToJson(report)); }
        static void EnsureTick() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
        static void PlayModeChanged(PlayModeStateChange state)
        {
            if (!Load() || finishing) return;
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode) DisposeSession();
            if (state == PlayModeStateChange.EnteredPlayMode && report.phase == AwaitPlay) StartWarmup();
            if ((state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode) && report.phase != AwaitEdit)
            { AppendError("Play Mode ended before both natural samples completed."); report.phase = AwaitEdit; report.cleanupDeadlineUtcTicks = DateTime.UtcNow.AddSeconds(30).Ticks; Persist(); }
            EnsureTick();
        }
        static void StartWarmup()
        {
            report.enteredActualPlayMode = EditorApplication.isPlaying && Application.isPlaying;
            report.enteredFrame = Time.frameCount; report.enteredTime = Time.timeAsDouble; report.phase = Warmup; Persist();
        }
        static void Tick()
        {
            if (!Load() || finishing) { EditorApplication.update -= Tick; return; }
            try
            {
                if (report.phase == AwaitEdit)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && !Application.isPlaying) { Finish(); return; }
                    if (DateTime.UtcNow.Ticks > report.cleanupDeadlineUtcTicks) { AppendError("Timed out exiting Play Mode after disposing session resources."); Finish(); return; }
                    EditorApplication.QueuePlayerLoopUpdate(); return;
                }
                Need(DateTime.UtcNow.Ticks <= report.deadlineUtcTicks, "Actual Bloom Play check exceeded five minutes.");
                if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode != EditorApplication.isPlaying) return;
                if (report.phase == AwaitPlay) { if (EditorApplication.isPlaying && Application.isPlaying) StartWarmup(); EditorApplication.QueuePlayerLoopUpdate(); return; }
                Need(EditorApplication.isPlaying && Application.isPlaying, "Actual Play Mode is required.");
                Need(!EditorApplication.isPaused && Time.timeScale > 0, "Actual Play animation must advance without pausing.");
                if (report.phase == Warmup)
                {
                    if (Time.frameCount < report.enteredFrame + 3 || Time.timeAsDouble - report.enteredTime < Interval) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                    Capture(); report.phase = Second; Persist();
                }
                else if (report.phase == Second)
                {
                    if (Time.frameCount < report.samples[0].frame + 2 || Time.timeAsDouble - report.samples[0].time < Interval) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                    Capture(); ValidateSamples(); report.phase = AwaitEdit; report.cleanupDeadlineUtcTicks = DateTime.UtcNow.AddSeconds(30).Ticks;
                    DisposeSession(); Persist(); EditorApplication.ExitPlaymode();
                }
                else throw new InvalidDataException("Unexpected persisted phase: " + report.phase);
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception error) { Abort(error); }
        }
        static void Capture()
        {
            Need(EndfieldNativeDisplayImport.Hash(report.spec) == report.specSha256, "Captured spec changed during Play.");
            var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>(); var camera = Camera.main;
            var wall = RequireSceneContract(report.sourceContract, camera, true);
            Need(camera != null && camera.gameObject.scene.path == report.sourceContract.scene && controls != null && controls.enabled && controls.animator != null
                && controls.sourceOverview != null && controls.sourceOverview.targetCamera == camera && controls.sourceOverview.useCapturedPose && controls.useSourceOverview, "Actual captured-camera controls are required.");
            Need(Mathf.Abs(camera.aspect - 1.6f) < 1e-5f && controls.sourceOverview.fixedCapturePreviewAspectOverride == report.captureAspectOverride
                && Mathf.Abs(camera.fieldOfView - controls.sourceOverview.EvaluateVerticalFov(1.6f)) < 1e-5f && camera.pixelWidth > 0 && camera.pixelHeight > 0,
                "The ordinary camera policy must honor the pre-Play explicit aspect1.6/FOV contract; actual viewport dimensions are not native target dimensions.");
            var animator = controls.animator;
            Need(animator.enabled && animator.isInitialized && animator.gameObject.activeInHierarchy && animator.runtimeAnimatorController != null && animator.speed > 0 && !controls.paused, "Existing Animator must run naturally.");
            var state = animator.GetCurrentAnimatorStateInfo(0); var clips = animator.GetCurrentAnimatorClipInfo(0);
            Need(state.fullPathHash != 0 && float.IsFinite(state.normalizedTime) && clips.Length > 0 && clips[0].clip != null && controls.clips != null && controls.clips.Contains(clips[0].clip), "The active state must use a real supplied clip.");
            var profile = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset);
            Need(profile != null && profile.Validate(out _) && profile.fixtureSha256 == report.profileFixtureSha256 && profile.candidates.Select(c => c.lutSha256).SequenceEqual(report.lutSha256), "Original LUT candidates changed across reload.");
            session ??= new EndfieldNativeBloomDisplaySession(profile, report.spec);
            report.inputCalibrationPassed = session.InputTransportCalibrationPassed; report.inputCalibrationTexels = session.InputTransportCalibrationTexels;
            var sample = new Sample { frame = Time.frameCount, time = Time.timeAsDouble, editorTime = EditorApplication.timeSinceStartup, animatorState = state.fullPathHash,
                normalizedTime = state.normalizedTime, clip = clips[0].clip.name, animatorEnabled = animator.enabled, animatorSpeed = animator.speed, poseSha256 = Pose(animator.transform),
                wallBinderReady = wall.Ready, compositeEvidenceVerified = report.sourceContract.provenFloorPixelsFromEmpty > 1000 && report.sourceContract.provenVisibleFloorPixels > 1000,
                cameraAspect = camera.aspect, cameraFov = camera.fieldOfView, expectedFovAtAspect1_6 = controls.sourceOverview.EvaluateVerticalFov(1.6f),
                explicitCaptureAspectOverride = controls.sourceOverview.fixedCapturePreviewAspectOverride, cameraPixelWidth = camera.pixelWidth, cameraPixelHeight = camera.pixelHeight };
            sample.floorBinderReady = RequireFloorContract(report.sourceContract, camera).Ready; SaveBones(animator.transform, sample);
            report.samples.Add(sample); Persist();
            for (int candidate = 0; candidate < 2; candidate++)
            {
                var data = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                Need(data != null, "Existing URP camera data is required.");
                var active = RenderTexture.active;
                var frame = new Frame { candidate = candidate, label = profile.candidates[candidate].label, cameraBefore = Hash(Encoding.UTF8.GetBytes(EditorJsonUtility.ToJson(camera))),
                    dataBefore = Hash(Encoding.UTF8.GetBytes(EditorJsonUtility.ToJson(data))), poseBefore = Pose(animator.transform) };
                session.Render(camera, candidate);
                frame.cameraAfter = Hash(Encoding.UTF8.GetBytes(EditorJsonUtility.ToJson(camera))); frame.dataAfter = Hash(Encoding.UTF8.GetBytes(EditorJsonUtility.ToJson(data)));
                frame.poseAfter = Pose(animator.transform); frame.sourceStateRestored = session.SourceStateRestored; frame.activeTargetRestored = RenderTexture.active == active; frame.renderCount = session.RenderCount;
                Need(frame.sourceStateRestored && frame.activeTargetRestored && frame.cameraBefore == frame.cameraAfter && frame.dataBefore == frame.dataAfter && frame.poseBefore == frame.poseAfter
                    && Time.frameCount == sample.frame && Time.timeAsDouble == sample.time && animator.enabled && animator.speed > 0, "Rendering must restore the actual source and not advance/evaluate animation.");
                var publisher = Object.FindFirstObjectByType<HoShader.ZMDURP.EndfieldPunctualPublisher>();
                Need(publisher != null && publisher.LastPublishedCount == 12 && publisher.LastPreviewUnshadowedRimCount == 2, "Captured native light contract changed.");
                frame.punctualLights = publisher.LastPublishedCount; frame.unshadowedRimLights = publisher.LastPreviewUnshadowedRimCount;
                frame.wallBinderReady = wall.Ready && wall.isActiveAndEnabled && wall.WallRenderer.enabled && wall.WallRenderer.gameObject.activeInHierarchy;
                frame.floorBinderReady = RequireFloorContract(report.sourceContract, camera).Ready;
                Need(frame.wallBinderReady && frame.floorBinderReady, "Original native-wall and dedicated Floor binders/renderers must remain live while each natural frame renders.");
                string name = "play" + (report.samples.Count - 1) + "-candidate" + candidate;
                frame.source = Save(session.NativeInput, name + "-source.rgba16f"); frame.encoded = Save(session.EncodedOutput, name + "-encoded.rgba32f");
                frame.presentation = Save(session.PresentationOutput, name + "-presentation.rgba8-srgb");
                Need(session.BloomStages.Count == 17, "Complete native17-stage graph required.");
                for (int i = 0; i < session.BloomStages.Count; i++) frame.bloomStages.Add(Save(session.BloomStages[i], name + "-stage" + i.ToString("D2") + ".r11g11b10"));
                frame.bloom = frame.bloomStages[frame.bloomStages.Count - 1];
                sample.candidates.Add(frame); Persist();
            }
            sample.sameHdrAcrossCandidates = sample.candidates[0].source.sha256 == sample.candidates[1].source.sha256;
            sample.sameBloomAcrossCandidates = sample.candidates[0].bloomStages.Select(x => x.sha256).SequenceEqual(sample.candidates[1].bloomStages.Select(x => x.sha256));
            sample.candidatesDistinct = sample.candidates[0].encoded.sha256 != sample.candidates[1].encoded.sha256;
            Need(sample.sameHdrAcrossCandidates && sample.sameBloomAcrossCandidates && sample.candidatesDistinct, "Candidate changes must isolate the named LUT on the same natural frame."); Persist();
        }
        static void ValidateSamples()
        {
            Need(report.samples.Count == 2 && report.samples.All(s => s.candidates.Count == 2), "Require two real times and both LUT candidates at each time.");
            var a = report.samples[0]; var b = report.samples[1]; report.observedInterval = b.time - a.time;
            report.animatorTimeAdvanced = a.animatorState == b.animatorState && a.clip == b.clip && b.normalizedTime > a.normalizedTime;
            report.poseChanged = a.poseSha256 != b.poseSha256; report.bonePoseChanged = a.boneCount > 30 && a.boneCount == b.boneCount && a.bonePoseSha256 != b.bonePoseSha256;
            report.sourcePixelsChanged = Enumerable.Range(0, 2).All(i => a.candidates[i].source.sha256 != b.candidates[i].source.sha256);
            report.bloomPixelsChanged = Enumerable.Range(0, 2).All(i => a.candidates[i].bloom.sha256 != b.candidates[i].bloom.sha256);
            report.encodedPixelsChanged = Enumerable.Range(0, 2).All(i => a.candidates[i].encoded.sha256 != b.candidates[i].encoded.sha256);
            Need(report.enteredActualPlayMode && b.frame >= a.frame + 2 && report.observedInterval >= Interval && report.animatorTimeAdvanced && report.poseChanged && report.bonePoseChanged
                && report.sourcePixelsChanged && report.bloomPixelsChanged && report.encodedPixelsChanged, "Actual Animator time, pose and rendered HDR/Bloom/encoded pixels must advance naturally.");
        }
        static TextureProof Save(RenderTexture target, string name)
        {
            Need(target != null && target.IsCreated() && target.antiAliasing == 1 && !target.useMipMap, "Actual single-sample target required.");
            int bpp; string format;
            if (target.graphicsFormat == GraphicsFormat.R16G16B16A16_SFloat) { bpp = 8; format = "R16G16B16A16_Float"; }
            else if (target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat) { bpp = 16; format = "R32G32B32A32_Float"; }
            else if (target.graphicsFormat == GraphicsFormat.B10G11R11_UFloatPack32) { bpp = 4; format = "R11G11B10_Float"; }
            else { Need(target.graphicsFormat == GraphicsFormat.R8G8B8A8_SRGB, "Unexpected output format."); bpp = 4; format = "R8G8B8A8_UNorm_SRgb"; }
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion();
            Need(request.done && !request.hasError && request.width == target.width && request.height == target.height && request.depth == 1 && request.layerCount == 1
                && request.layerDataSize == target.width * target.height * bpp, "Raw readback extent changed.");
            byte[] raw = request.GetData<byte>().ToArray(); int nonfinite = 0;
            Need(raw.Length == target.width * target.height * bpp, "Readback payload extent changed.");
            if (bpp == 8) for (int i = 0; i < raw.Length; i += 2) { if ((BitConverter.ToUInt16(raw, i) & 0x7c00) == 0x7c00) nonfinite++; }
            else if (bpp == 16) for (int i = 0; i < raw.Length; i += 4) { if (!float.IsFinite(BitConverter.ToSingle(raw, i))) nonfinite++; }
            else if (format == "R11G11B10_Float") for (int i = 0; i < raw.Length; i += 4) { uint w = BitConverter.ToUInt32(raw, i); if ((w & 0x7c0u) == 0x7c0u) nonfinite++; if (((w >> 11) & 0x7c0u) == 0x7c0u) nonfinite++; if (((w >> 22) & 0x3e0u) == 0x3e0u) nonfinite++; }
            Need(nonfinite == 0, "A real Play target contains nonfinite components.");
            string path = Path.Combine(report.output, name); Need(!File.Exists(path), "Preserve prior raw output."); File.WriteAllBytes(path, raw);
            return new TextureProof { path = path, sha256 = Hash(raw), format = format, width = target.width, height = target.height, bytes = raw.Length, rowPitch = target.width * bpp, nonfiniteComponents = nonfinite };
        }
        static void SaveBones(Transform root, Sample sample)
        {
            var bones = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy).SelectMany(renderer => renderer.bones).Where(bone => bone != null).Distinct().OrderBy(BonePath, StringComparer.Ordinal).ToArray();
            Need(bones.Length > 30, "Actual skinned skeleton bones required.");
            var payload = new BoneRows();
            foreach (var bone in bones) payload.rows.Add(new BoneRow { path = BonePath(bone), localPose = new[] { bone.localPosition.x, bone.localPosition.y, bone.localPosition.z, bone.localRotation.x, bone.localRotation.y, bone.localRotation.z, bone.localRotation.w, bone.localScale.x, bone.localScale.y, bone.localScale.z } });
            string text = JsonUtility.ToJson(payload, true); sample.boneCount = bones.Length; sample.bonePosePath = Path.Combine(report.output, "play" + report.samples.Count + "-bones.json"); Need(!File.Exists(sample.bonePosePath), "Preserve bone snapshots."); File.WriteAllText(sample.bonePosePath, text); sample.bonePoseSha256 = EndfieldNativeDisplayImport.Hash(sample.bonePosePath);
        }
        static string BonePath(Transform value) => value.parent == null ? value.name : BonePath(value.parent) + "/" + value.name;
        static string Pose(Transform root)
        {
            using (var memory = new MemoryStream())
            {
                using (var writer = new BinaryWriter(memory, Encoding.UTF8, true)) foreach (var t in root.GetComponentsInChildren<Transform>(true))
                { writer.Write(t.name); foreach (float v in new[] { t.localPosition.x,t.localPosition.y,t.localPosition.z,t.localRotation.x,t.localRotation.y,t.localRotation.z,t.localRotation.w,t.localScale.x,t.localScale.y,t.localScale.z }) writer.Write(v); }
                return Hash(memory.ToArray());
            }
        }
        static List<Object> SetupObjects(Camera camera, EndfieldPreviewControls controls, EndfieldNativeWallSceneStudy wall)
            => new Object[] { camera, camera.transform, controls.animator, controls, controls.sourceOverview, wall, wall.WallRenderer, Object.FindFirstObjectByType<EndfieldNativeFloorBasisSceneStudy>(), Object.FindFirstObjectByType<EndfieldNativeFloorBasisSceneStudy>().FloorRenderer }
                .Concat(controls.animator.GetComponentsInChildren<Renderer>(true).Cast<Object>()).Distinct().ToList();
        static string StableKey(Object value) => value.GetType().FullName + "|" + GlobalObjectId.GetGlobalObjectIdSlow(value);
        static string StableJson(Object value)
        {
            // Cross-scene reload object instance IDs change; replace each with its stable scene/asset GlobalObjectId.
            string text = Regex.Replace(EditorJsonUtility.ToJson(value), "\\\"instanceID\\\"\\s*:\\s*(-?[0-9]+)", match => {
                int id = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                // EditorJsonUtility still emits legacy integer instanceID references in this host.
#pragma warning disable 0618
                Object reference = id == 0 ? null : EditorUtility.InstanceIDToObject(id);
#pragma warning restore 0618
                return "\"stableObjectReference\":\"" + (reference == null ? "null" : GlobalObjectId.GetGlobalObjectIdSlow(reference).ToString()) + "\""; });
            return text;
        }
        static string StableState(Object value) => Hash(Encoding.UTF8.GetBytes(StableJson(value)));
        static void RestoreSetup()
        {
            if (!report.setupPrepared) return;
            Need(!EditorApplication.isPlayingOrWillChangePlaymode && !Application.isPlaying, "Restore the isolated setup only after actual ExitPlay.");
            EditorSceneManager.OpenScene(report.sourceContract.scene); // No save: restore the saved scene, including normal Animator/control state.
            var camera = Camera.main; var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
            var wall = RequireSceneContract(report.sourceContract, camera, false);
            Need(camera != null && controls?.animator != null && controls.sourceOverview != null, "Saved source objects missing after ExitPlay.");
            controls.sourceOverview.fixedCapturePreviewAspectOverride = report.originalAspectOverride;
            camera.aspect = report.originalAspect;
            if (!Matrix(camera.projectionMatrix).SequenceEqual(report.originalProjection)) camera.projectionMatrix = FromMatrix(report.originalProjection);
            if (!Matrix(camera.worldToCameraMatrix).SequenceEqual(report.originalView)) camera.worldToCameraMatrix = FromMatrix(report.originalView);
            report.restoredCameraState = StableState(camera); report.restoredTransformState = StableState(camera.transform); report.restoredAnimatorState = StableState(controls.animator);
            report.restoredOverviewState = StableState(controls.sourceOverview);
            bool equal = report.originalCameraState == report.restoredCameraState && report.originalTransformState == report.restoredTransformState && report.originalAnimatorState == report.restoredAnimatorState
                && report.originalOverviewState == report.restoredOverviewState && controls.sourceOverview.fixedCapturePreviewAspectOverride.Equals(report.originalAspectOverride)
                && camera.aspect.Equals(report.originalAspect) && Matrix(camera.projectionMatrix).SequenceEqual(report.originalProjection) && Matrix(camera.worldToCameraMatrix).SequenceEqual(report.originalView)
                && controls.animator.enabled == report.originalAnimatorEnabled && controls.animator.speed.Equals(report.originalAnimatorSpeed);
            wall.WallRenderer.bounds = report.originalWallBounds; report.restoredWallBounds = wall.WallRenderer.bounds;
            var floor = RequireFloorContract(report.sourceContract, camera); floor.FloorRenderer.bounds = report.originalFloorBounds; report.restoredFloorBounds = floor.FloorRenderer.bounds;
            report.boundsRestored = report.originalWallBounds.Equals(report.restoredWallBounds) && report.originalFloorBounds.Equals(report.restoredFloorBounds);
            var objects = SetupObjects(camera, controls, wall).ToDictionary(StableKey);
            Need(objects.Count == report.objectProofs.Count && report.objectProofs.All(x => objects.ContainsKey(x.key)), "The same complete source object set must reload after actual ExitPlay.");
            foreach (var proof in report.objectProofs)
            {
                var value = objects[proof.key]; proof.afterJson = StableJson(value); proof.afterSha256 = Hash(Encoding.UTF8.GetBytes(proof.afterJson));
                if (!proof.beforeDirty && EditorUtility.IsDirty(value) && proof.beforeJson == proof.afterJson) { EditorUtility.ClearDirty(value); proof.temporaryDirtyCleared = true; }
                proof.afterDirty = EditorUtility.IsDirty(value); proof.unchanged = proof.beforeJson == proof.afterJson && proof.beforeSha256 == proof.afterSha256 && proof.beforeDirty == proof.afterDirty;
            }
            report.objectStatesRestored = report.objectProofs.Count > 0 && report.objectProofs.All(x => x.unchanged);
            report.restoredSceneDirty = camera.gameObject.scene.isDirty;
            report.setupRestored = equal && EditorUtility.IsDirty(camera) == report.originalCameraDirty && EditorUtility.IsDirty(controls.animator) == report.originalAnimatorDirty
                && EditorUtility.IsDirty(controls.sourceOverview) == report.originalOverviewDirty
                && report.objectStatesRestored && report.boundsRestored && report.originalSceneDirty == report.restoredSceneDirty && !report.restoredSceneDirty;
        }
        static void VerifyFiles(List<FileProof> files)
        {
            foreach (var file in files) { file.after = File.Exists(file.path) ? EndfieldNativeDisplayImport.Hash(file.path) : "missing"; file.unchanged = file.before == file.after; }
        }
        static void DisposeSession()
        {
            try { session?.Dispose(); } catch (Exception error) { if (report != null) AppendError("Session cleanup: " + error); }
            finally { session = null; if (report != null) report.disposed = true; }
        }
        static void BeforeReload() { if (Load()) { DisposeSession(); Persist(); } }
        static void Quitting()
        {
            if (!Load() || finishing) return;
            AppendError("Editor quit before the Play check completed."); DisposeSession();
            try { WriteReport(false); } catch (Exception error) { Debug.LogException(error); }
        }
        static void AppendError(string value) { report.error = string.IsNullOrEmpty(report.error) ? value : report.error + "\n" + value; }
        static void Abort(Exception error)
        {
            if (report == null || finishing) return;
            AppendError(error.ToString()); DisposeSession(); report.phase = AwaitEdit; report.cleanupDeadlineUtcTicks = DateTime.UtcNow.AddSeconds(30).Ticks; Persist(); EnsureTick();
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) EditorApplication.ExitPlaymode(); else Finish();
        }
        static void Finish()
        {
            if (report == null || finishing) return;
            finishing = true; EditorApplication.update -= Tick; DisposeSession();
            try { WriteReport(true); } catch (Exception error) { AppendError("Final cleanup/report: " + error); report.passed = false; File.WriteAllText(Path.Combine(report.output, "native-floor-basis-bloom-display-play-checks.json"), JsonUtility.ToJson(report, true)); Debug.LogException(error); }
            bool passed = report.passed; string output = report.output;
            SessionState.EraseString(PendingKey); report = null;
            Debug.Log("ENDFIELD_NATIVE_FLOOR_BASIS_BLOOM_DISPLAY_PLAY " + (passed ? "PASS " : "FAIL ") + output);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
            finishing = false;
        }
        static void WriteReport(bool restore)
        {
            report.exitedPlayMode = !EditorApplication.isPlayingOrWillChangePlaymode && !Application.isPlaying;
            if (restore && report.exitedPlayMode) RestoreSetup();
            VerifySourceContract(report.sourceContract); report.sourceContractVerified = true;
            VerifyFiles(report.sourceFiles); VerifyFiles(report.implementationFiles);
            var actual = new List<FileProof>(); RememberSources(actual);
            report.sceneAfter = File.Exists(report.sourceContract.scene) ? EndfieldNativeDisplayImport.Hash(report.sourceContract.scene) : "missing";
            report.sourceFilesUnchanged = report.sourceFiles.Count > 0 && report.sourceFiles.All(f => f.unchanged) && report.sceneBefore == report.sceneAfter
                && actual.Select(f => f.path).OrderBy(p => p, StringComparer.Ordinal).SequenceEqual(report.sourceFiles.Select(f => f.path).OrderBy(p => p, StringComparer.Ordinal));
            report.implementationFilesUnchanged = report.implementationFiles.Count == 18 && report.implementationFiles.All(f => f.unchanged);
            report.passed = string.IsNullOrEmpty(report.error) && report.enteredActualPlayMode && report.exitedPlayMode && report.setupRestored && report.disposed
                && report.sourceContractVerified && report.sourceFilesUnchanged && report.implementationFilesUnchanged && report.objectStatesRestored && report.boundsRestored
                && report.inputCalibrationPassed && report.inputCalibrationTexels == 221
                && report.samples.Count == 2 && report.samples.All(s => s.candidates.Count == 2 && s.wallBinderReady && s.floorBinderReady && s.compositeEvidenceVerified && s.sameHdrAcrossCandidates && s.sameBloomAcrossCandidates && s.candidatesDistinct
                    && s.candidates.All(f => f.sourceStateRestored && f.activeTargetRestored && f.wallBinderReady && f.floorBinderReady && f.punctualLights == 12 && f.unshadowedRimLights == 2 && f.bloomStages.Count == 17)) && report.animatorTimeAdvanced && report.poseChanged && report.sourcePixelsChanged
                && report.bonePoseChanged && report.bloomPixelsChanged && report.encodedPixelsChanged && report.observedInterval >= Interval;
            report.phase = "complete"; report.completedUtc = DateTime.UtcNow.ToString("O");
            File.WriteAllText(Path.Combine(report.output, "native-floor-basis-bloom-display-play-checks.json"), JsonUtility.ToJson(report, true));
        }
        static string Arg(string[] args, string name) { int i = Array.IndexOf(args, name); Need(i >= 0 && i + 1 < args.Length, "Supply " + name); return Path.GetFullPath(args[i + 1]); }
        static void Need(bool value, string reason) { if (!value) throw new InvalidDataException(reason); }
        static string Hash(byte[] bytes) { using (var hash = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", ""); }
        static float[] Matrix(Matrix4x4 matrix) { var data = new float[16]; for (int i = 0; i < 16; i++) data[i] = matrix[i]; return data; }
        static Matrix4x4 FromMatrix(float[] data) { Need(data?.Length == 16, "Missing original matrix."); var matrix = new Matrix4x4(); for (int i = 0; i < 16; i++) matrix[i] = data[i]; return matrix; }
    }
}
