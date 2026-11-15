using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>New copied scene with verified already-native Floor and wall clip basis; old studies remain untouched.</summary>
    public static class EndfieldNativeFloorBasisCompositeStudyChecks
    {
        const int Width = 2560, Height = 1600;
        const string WallEvidenceSha = "EE363A42EE42BE3DA6D23E21C8E55174573171B0B729FC9449085175768EE47B";
        const string FloorReviewSha = "0D7CEFE7165AF8C88A2150556DC9FA8EEC1E7DD2F0245533D313BE3815F81EDA";
        const string TransportShaderSha = "34E87DEDAA896EFD0952DF77970DEEC35C3926752589901CCA1E9B154E42E590";
        const string BasisReviewSha = "717BDB53EF0E38829D6DF1F296A62768352773C7BC9E96F9FB444CACBD8FA9EA";
        const string WallBasisEvidenceSha = "155D275B50AEBD460D62C923A687A34947FEB2128D14FF6FB11DA884C0F75D8F";
        const string WallBasisReviewSha = "3FE1094207369DFF37CA0AFD395BC1BAF729D92DE3D46F8EF913BD2E78103883";
        const string NoFlipWallShaderSha = "D9200AC152910B22E6ECD0E3A0E855AFEA8807BB2F6C94A9ADA2059C46C1D494";
        const string LegacyFloorBinderSha = "54D5A79876DFBD493557DDF65FB92B614F54681AD306A18E15A66BB23F6838B5";
        const string BasisFloorBinderSha = "6677AC4D5CA9F335DFA4DA2AD696EBBFE03C8E2BAB92B9E5D746703A4E0B0072";
#pragma warning disable CS0649
        [Serializable] sealed class Evidence { public bool passed; public string schema, studyScene, studySceneSha256; }
        [Serializable] sealed class Row { public int @event; public string meshAsset; }
        [Serializable] sealed class Input { public Row[] rows; }
        [Serializable] sealed class BasisReview { public bool passed, sameRowsCameraDirectBitwise, negativeReflectionRejected; public string schema, predeclaredPhysicalRowRelation; public int originalMrtCases, originalMrtComponents, originalCoveragePixels; }
        [Serializable] sealed class WallBasisEvidence
        {
            public bool passed, cameraClearControlBitwisePassed, cameraPhysicalSignControlPassed, shaderOnlyRemovesWrapperReflection, cameraDirectBitwisePassed, directPriorUnityParityPassed, cameraPriorUnityParityPassed, oldReflectionRejected, sourceFilesUnchanged, sourceAssetSetUnchanged, sourceSceneRestored, pinnedEvidenceUnchanged, noRendererFeatures, originalRasterOracleAvailable, originalLiveStateValidated, originalFrameParity, postConnected;
            public string schema, predeterminedPhysicalRowRelation; public FileId studyShader;
        }
        [Serializable] sealed class WallBasisReview
        {
            public bool passed, sameRowsCameraDirectBitwise, priorControlledUnityDirectBitwise, zeroCompilerMessages, controlNonWhitespaceSourceEqual, negativeReflectionRejected;
            public string schema, predeclaredPhysicalRowRelation; public int fullRawImages, fullRawComponents, allOriginalWallCoverage, retainedHistoricalRowReverseFailingComponents;
            public FileId actualUnityReport;
        }
#pragma warning restore CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Image { public string label, format; public FileId data; public int width, height, components, nonfiniteComponents; }
        [Serializable] sealed class Post { public int candidate; public string label; public bool sourceStateRestored; public Image hdr, encoded, presentation; public List<Image> bloom = new List<Image>(); }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-original-floor-wall-basis-composite-study-v1", output, error, sourceScene, studyScene, studySceneSha256, originalSceneAfter, shaderSourceSha256, restoredScene, postProfileBeforeReloadReason;
            public string boundary = "New copied original-wall + Floor87 + real animated actor scene at fixed captured2560x1600/aspect1.6. Already-native IdentityRows clip and fragment basis verified by separate original Floor native/direct/camera and wall prior-Unity-direct/camera studies. Controlled Floor Clamp opaque queue2000/CullOff/LEqual/ZWriteOn; wall background queue1000 unchanged except removal of duplicate wrapper flip. Original mesh/BC7/rawCB unchanged; dedicated new floor binder has only material-local state and is absent from every legacy scene. Old reflected experiments/failed scene remain intact. No authored live raster/stencil/sampler, wall original native raster, free camera, shadow/AO/DoF, LUT winner or game-frame acceptance. Post executes on this new HDR but has not been re-oracled on this input.";
            public bool passed, compositionControlsPassed, savedBinderReloaded, sourceFilesUnchanged, sourceAssetSetUnchanged, originalMeshBoundsUnchanged, noRendererFeatures, nativePostTransportCalibrated, sameHdrAcrossLuts, sameBloomAcrossLuts, differentEncodedLuts, existingDisplayProfileVerified, sourceSceneRestored;
            public bool postProfileBeforeReloadUnityNull, postProfileBeforeReloadValid, postProfileReloadedVerified;
            public bool floorControlledCameraBasisVerified, wallControlledUnityBasisVerified, explicitNoFlipWallShaderReloaded, dedicatedLocalFloorBinderVerified;
            public bool floorCameraSamplingParityAccepted = false, originalFrameParity = false, dofConnected = false, aoConnected = false;
            public int floorPixels, visibleFloorPixels, actorPixels, protectedActorPixels, pureBackgroundPixels, backgroundFailures, clips, lights, unshadowedRimLights;
            public float aspect, fov;
            public FileId wallEvidence, retainedFailedFloorReview, floorInput, transportShader;
            public FileId verifiedFloorBasisReview, verifiedWallBasisEvidence, verifiedWallBasisReview, noFlipWallShader, legacyFloorBinderSource, basisFloorBinderSource;
            public List<Image> frames = new List<Image>(); public List<Post> post = new List<Post>();
            public List<FileId> sources = new List<FileId>(); public string[] changedSourceFiles, compilerMessages;
        }

        public static void Run()
        {
            var report = new Report(); bool owned = false; RenderTexture target = null; Scene scene = default;
            string oldScene = SceneManager.GetActiveScene().path, sourceSceneBefore = null; string[] protectedRoots = null; Dictionary<string, string> originalFiles = null; Bounds meshBounds = default; Mesh mesh = null;
            try
            {
                var args = Environment.GetCommandLineArgs(); report.output = Arg(args, "-endfieldFloorCompositeOutput");
                string project = Path.GetDirectoryName(Application.dataPath);
                Need(!new[] { Application.dataPath, Path.Combine(project, "Packages"), Path.Combine(project, "ProjectSettings") }.Any(root => Within(report.output, root)), "Raw study results must stay outside Assets/Packages/ProjectSettings.");
                Need(!Directory.Exists(report.output) && !File.Exists(report.output), "Fresh results required."); Directory.CreateDirectory(report.output); owned = true;
                report.wallEvidence = Pinned(Arg(args, "-endfieldFloorCompositeWallEvidence"), WallEvidenceSha);
                report.retainedFailedFloorReview = Pinned(Arg(args, "-endfieldFloorCompositeReview"), FloorReviewSha);
                report.floorInput = Pinned(Arg(args, "-endfieldFloorCompositeInput"), EndfieldNativeFloorBasisSceneStudy.InputSha);
                report.transportShader = Pinned(Arg(args, "-endfieldFloorCompositeShader"), TransportShaderSha);
                report.verifiedFloorBasisReview = Pinned(Arg(args, "-endfieldFloorCompositeBasisReview"), BasisReviewSha);
                var basisReview = Read<BasisReview>(report.verifiedFloorBasisReview.path); report.floorControlledCameraBasisVerified = basisReview.passed && basisReview.schema == "endfield-native-floor-camera-basis-independent-review-v1" && basisReview.predeclaredPhysicalRowRelation == "IdentityRows" && basisReview.sameRowsCameraDirectBitwise && basisReview.negativeReflectionRejected && basisReview.originalMrtCases == 9 && basisReview.originalMrtComponents == 147456000 && basisReview.originalCoveragePixels == 643261; Need(report.floorControlledCameraBasisVerified, "Separate exact original Floor already-native camera basis proof required.");
                report.verifiedWallBasisEvidence = Pinned(Arg(args, "-endfieldFloorCompositeWallBasisEvidence"), WallBasisEvidenceSha); report.noFlipWallShader = Pinned(Arg(args, "-endfieldFloorCompositeWallBasisShader"), NoFlipWallShaderSha);
                report.verifiedWallBasisReview = Pinned(Arg(args, "-endfieldFloorCompositeWallBasisReview"), WallBasisReviewSha);
                var wallReview = Read<WallBasisReview>(report.verifiedWallBasisReview.path); Need(wallReview.passed && wallReview.schema == "endfield-native-wall-camera-basis-independent-review-v2" && wallReview.predeclaredPhysicalRowRelation == "IdentityRows" && wallReview.sameRowsCameraDirectBitwise && wallReview.priorControlledUnityDirectBitwise && wallReview.zeroCompilerMessages && wallReview.controlNonWhitespaceSourceEqual && wallReview.negativeReflectionRejected && wallReview.fullRawImages == 5 && wallReview.fullRawComponents == 81920000 && wallReview.allOriginalWallCoverage == 4096000 && wallReview.retainedHistoricalRowReverseFailingComponents == 5060 && wallReview.actualUnityReport?.sha256 == WallBasisEvidenceSha, "Independent complete wall V2 full-raw review required.");
                var wallBasis = Read<WallBasisEvidence>(report.verifiedWallBasisEvidence.path); report.wallControlledUnityBasisVerified = wallBasis.passed && wallBasis.schema == "endfield-native-wall-camera-basis-v2" && wallBasis.predeterminedPhysicalRowRelation == "IdentityRows" && wallBasis.cameraClearControlBitwisePassed && wallBasis.cameraPhysicalSignControlPassed && wallBasis.shaderOnlyRemovesWrapperReflection && wallBasis.cameraDirectBitwisePassed && wallBasis.directPriorUnityParityPassed && wallBasis.cameraPriorUnityParityPassed && wallBasis.oldReflectionRejected && wallBasis.sourceFilesUnchanged && wallBasis.sourceAssetSetUnchanged && wallBasis.sourceSceneRestored && wallBasis.pinnedEvidenceUnchanged && wallBasis.noRendererFeatures && !wallBasis.originalRasterOracleAvailable && !wallBasis.originalLiveStateValidated && !wallBasis.originalFrameParity && !wallBasis.postConnected && wallBasis.studyShader?.sha256 == NoFlipWallShaderSha; Need(report.wallControlledUnityBasisVerified, "Separate qualified wall prior-Unity-direct/already-native camera proof required.");
                string testRoot = Path.GetDirectoryName(project); report.legacyFloorBinderSource = Pinned(Path.Combine(testRoot, "Runtime/EndfieldNativeFloorSceneStudy.cs"), LegacyFloorBinderSha); report.basisFloorBinderSource = Pinned(Path.Combine(testRoot, "Runtime/EndfieldNativeFloorBasisSceneStudy.cs"), BasisFloorBinderSha);
                var wallEvidence = Read<Evidence>(report.wallEvidence.path);
                Need(wallEvidence.passed && wallEvidence.schema == "endfield-native-wall-scene-study-v1", "Existing validated wall-scene execution required.");
                report.sourceScene = wallEvidence.studyScene; sourceSceneBefore = Hash(report.sourceScene); Need(sourceSceneBefore == wallEvidence.studySceneSha256, "Do not overwrite the old wall scene.");
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear, "D3D11 Linear required.");
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; Need(pipeline != null && pipeline.renderScale == 1, "Original URP pipeline and scale required.");
                report.noRendererFeatures = NoFeatures(pipeline); Need(report.noRendererFeatures, "No renderer feature may be introduced.");
                var profile = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset); Need(profile != null, "Existing original display profile required; this study never creates global display assets."); EndfieldNativeDisplayImport.VerifySaved(profile); report.existingDisplayProfileVerified = true;
                protectedRoots = new[] { "Assets/EndfieldPreview", Path.GetDirectoryName(report.sourceScene), "Assets/EndfieldStudies/NativeFloor061736-20261115-090640-866", "Assets/EndfieldDisplay", "ProjectSettings" };
                originalFiles = SourcePaths(protectedRoots).ToDictionary(path => path, Hash, StringComparer.OrdinalIgnoreCase);
                report.sources = originalFiles.Select(p => Identity(p.Key)).ToList();
                string assetRoot = RawArg(args, "-endfieldFloorCompositeAssetRoot").Replace('\\', '/').TrimEnd('/');
                Need(assetRoot.StartsWith("Assets/EndfieldStudies/", StringComparison.Ordinal) && !assetRoot.Contains("..") && !Directory.Exists(assetRoot) && !AssetDatabase.IsValidFolder(assetRoot), "New isolated scene asset root required.");
                Need(!protectedRoots.Any(root => Within(assetRoot, root)), "New study assets must not be nested inside a protected source directory.");
                var input = Read<Input>(report.floorInput.path); string meshAsset = input.rows.Single(r => r.@event == 87).meshAsset;
                mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAsset); Need(mesh != null && mesh.vertexCount == 4 && mesh.GetIndexCount(0) == 6, "Original Floor mesh required."); meshBounds = mesh.bounds;
                string shaderText = File.ReadAllText(report.transportShader.path);
                Need(shaderText.Contains("Shader \"Hidden/EndfieldTests/NativeFloorCameraBasis\"") && shaderText.Contains("Cull Off ZWrite Off ZTest Always Blend Off"), "Frozen study adapter changed.");
                shaderText = shaderText.Replace("Shader \"Hidden/EndfieldTests/NativeFloorCameraBasis\"", "Shader \"Hidden/EndfieldTests/NativeFloorBasisSceneStudy\"").Replace("Cull Off ZWrite Off ZTest Always Blend Off", "Cull Off ZWrite On ZTest LEqual Blend Off").Replace("\"Queue\"=\"Background+1\"", "\"Queue\"=\"Geometry\"");
                Directory.CreateDirectory(assetRoot); File.WriteAllText(assetRoot + "/NativeFloorSceneStudy.shader", shaderText); File.Copy(report.noFlipWallShader.path, assetRoot + "/NativeWallAlreadyNativeBasis.shader"); AssetDatabase.Refresh();
                report.shaderSourceSha256 = Hash(assetRoot + "/NativeFloorSceneStudy.shader");
                report.studyScene = assetRoot + "/OriginalWallFloorBasisComposite061736.unity"; Need(AssetDatabase.CopyAsset(report.sourceScene, report.studyScene), "Independent scene copy failed.");
                scene = EditorSceneManager.OpenScene(report.studyScene, OpenSceneMode.Single);
                var camera = Camera.main; var wall = Object.FindFirstObjectByType<EndfieldNativeWallSceneStudy>(); var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
                Need(camera != null && wall != null && wall.Ready && controls != null && controls.animator != null && controls.sourceOverview != null && controls.sourceOverview.useCapturedPose, "Existing real actor/captured camera/wall required.");
                wall.studyShader = AssetDatabase.LoadAssetAtPath<Shader>(assetRoot + "/NativeWallAlreadyNativeBasis.shader"); Need(wall.studyShader != null && wall.studyShader.name == "Hidden/EndfieldTests/NativeWallSceneStudy", "Explicit new no-flip wall shader asset required."); wall.Rebuild(); ShaderUtil.CompilePass(wall.WallRenderer.sharedMaterial, 0, true); Need(ShaderUtil.GetShaderMessages(wall.studyShader).Length == 0, "New no-flip wall shader compiler messages.");
                controls.sourceOverview.fixedCapturePreviewAspectOverride = 1.6f; controls.sourceOverview.Apply(1.6f);
                var actor = controls.animator; Need(actor.runtimeAnimatorController != null, "Preserve the existing animation controller."); report.clips = actor.runtimeAnimatorController.animationClips.Length; Need(report.clips >= 3, "Three existing real clips required.");
                var go = new GameObject("Original native Floor87 — verified IdentityRows basis", typeof(MeshFilter), typeof(MeshRenderer), typeof(EndfieldNativeFloorBasisSceneStudy)); SceneManager.MoveGameObjectToScene(go, scene);
                var floor = go.GetComponent<EndfieldNativeFloorBasisSceneStudy>(); floor.capturedInput = report.floorInput.path; floor.originalMesh = mesh; floor.fixedCamera = camera; floor.studyShader = AssetDatabase.LoadAssetAtPath<Shader>(assetRoot + "/NativeFloorSceneStudy.shader"); floor.Rebuild();
                ShaderUtil.CompilePass(floor.FloorRenderer.sharedMaterial, 0, true); report.compilerMessages = ShaderUtil.GetShaderMessages(floor.studyShader).Select(m => m.severity + ":" + m.message).ToArray(); Need(report.compilerMessages.Length == 0, "Floor candidate shader compile messages.");
                Need(EditorSceneManager.SaveScene(scene, report.studyScene), "Save independent candidate scene failed."); report.studySceneSha256 = Hash(report.studyScene);
                scene = EditorSceneManager.OpenScene(report.studyScene, OpenSceneMode.Single); camera = Camera.main; wall = Object.FindFirstObjectByType<EndfieldNativeWallSceneStudy>(); floor = Object.FindFirstObjectByType<EndfieldNativeFloorBasisSceneStudy>(); controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
                report.savedBinderReloaded = floor != null && floor.Ready && wall != null && wall.Ready; Need(report.savedBinderReloaded && camera != null && controls != null, "Native binders must recreate all inputs after actual reload.");
                report.explicitNoFlipWallShaderReloaded = AssetDatabase.GetAssetPath(wall.studyShader) == assetRoot + "/NativeWallAlreadyNativeBasis.shader" && Hash(AssetDatabase.GetAssetPath(wall.studyShader)) == NoFlipWallShaderSha; report.dedicatedLocalFloorBinderVerified = floor.GetType() == typeof(EndfieldNativeFloorBasisSceneStudy) && Object.FindObjectsByType<EndfieldNativeFloorSceneStudy>(FindObjectsSortMode.None).Length == 0 && floor.FloorRenderer.sharedMaterial.GetFloat("_EFTransportCamera") == 0 && floor.FloorRenderer.sharedMaterial.GetFloat("_EFTransportRestoreNativeY") == 0 && floor.FloorRenderer.sharedMaterial.GetFloat("_EFBasisCameraRoute") == 0 && floor.FloorRenderer.sharedMaterial.GetFloat("_EFTransportTarget") == 0 && floor.FloorRenderer.sharedMaterial.GetFloat("_EFTransportDiagnostic") == 0; Need(report.explicitNoFlipWallShaderReloaded && report.dedicatedLocalFloorBinderVerified, "Saved new scene must use explicit no-flip wall and dedicated material-local floor basis binder.");
                actor = controls.animator; var actors = actor.GetComponentsInChildren<Renderer>(true); bool[] actorEnabled = actors.Select(r => r.enabled).ToArray();
                actor.enabled = false; controls.enabled = false; controls.sourceOverview.enabled = false; controls.sourceOverview.Apply(1.6f);
                camera.allowHDR = true; camera.allowMSAA = false; var data = camera.GetComponent<UniversalAdditionalCameraData>(); Need(data != null, "URP camera required."); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.dithering = false;
                report.aspect = camera.aspect; report.fov = camera.fieldOfView; Need(Mathf.Abs(camera.aspect - 1.6f) < 1e-5f && Mathf.Abs(camera.fieldOfView - 22.169836f) < 2e-5f, "Captured fixed camera contract changed.");
                Need(actors.All(r => r.shadowCastingMode == ShadowCastingMode.Off) && Object.FindObjectsByType<Light>(FindObjectsSortMode.None).All(l => l.shadows == LightShadows.None), "All cast shadows stay deferred/off.");
                var others = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy && !actors.Contains(r) && r != wall.WallRenderer && r != floor.FloorRenderer).ToArray(); Need(others.Length == 0, "Unexpected replacement stage.");
                target = new RenderTexture(new RenderTextureDescriptor(Width, Height) { graphicsFormat = GraphicsFormat.R32G32B32A32_SFloat, depthBufferBits = 24, msaaSamples = 1, sRGB = false, useMipMap = false }) { hideFlags = HideFlags.HideAndDontSave }; Need(target.Create(), "Real camera target required.");
                string[] labels = { "empty", "wall-only", "floor-only", "actor-only", "wall-floor", "wall-actor", "wall-floor-actor" }; var frames = new Dictionary<string, byte[]>();
                for (int group = 0; group < labels.Length; group++)
                {
                    bool showActor = group == 3 || group >= 5, showWall = group == 1 || group >= 4, showFloor = group == 2 || group == 4 || group == 6;
                    for (int i = 0; i < actors.Length; i++) actors[i].enabled = showActor && actorEnabled[i]; wall.WallRenderer.enabled = showWall; floor.FloorRenderer.enabled = showFloor; wall.KeepVisibleForFixedCamera(); floor.KeepVisibleForFixedCamera();
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target }); var image = Save(target, labels[group], report.output, "RGBA32Float", out var raw); report.frames.Add(image); frames.Add(labels[group], raw);
                }
                Compare(frames, report); report.compositionControlsPassed = report.floorPixels > 1000 && report.visibleFloorPixels > 1000 && report.actorPixels > 1000 && report.protectedActorPixels > 1000 && report.pureBackgroundPixels > 1000 && report.backgroundFailures == 0; Need(report.compositionControlsPassed, "Floor/actor/background contribution controls failed.");
                for (int i = 0; i < actors.Length; i++) actors[i].enabled = actorEnabled[i]; wall.WallRenderer.enabled = true; floor.FloorRenderer.enabled = true;
                // OpenScene(Single) may unload unreferenced assets. Diagnose the old reference, then reacquire only the existing saved profile.
                report.postProfileBeforeReloadUnityNull = profile == null;
                report.postProfileBeforeReloadReason = "Profile compares Unity-null after scene reloads.";
                if (!report.postProfileBeforeReloadUnityNull) report.postProfileBeforeReloadValid = profile.Validate(out report.postProfileBeforeReloadReason);
                profile = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset);
                Need(profile != null, "Existing original display profile must reload before post; this study never creates global display assets.");
                Need(profile.Validate(out string postProfileReason), "Reloaded original display profile invalid: " + postProfileReason);
                EndfieldNativeDisplayImport.VerifySaved(profile); report.postProfileReloadedVerified = true;
                using (var post = new EndfieldNativeBloomDisplaySession(profile, Arg(args, "-endfieldFloorCompositeBloomSpec")))
                {
                    report.nativePostTransportCalibrated = post.InputTransportCalibrationPassed;
                    for (int candidate = 0; candidate < 2; candidate++)
                    {
                        post.Render(camera, candidate); var frame = new Post { candidate = candidate, label = post.CandidateLabel, sourceStateRestored = post.SourceStateRestored }; report.post.Add(frame);
                        frame.hdr = Save(post.NativeInput, "composite-lut" + candidate + "-hdr", report.output, "RGBA16Float", out _); frame.encoded = Save(post.EncodedOutput, "composite-lut" + candidate + "-encoded", report.output, "RGBA32Float", out _); frame.presentation = Save(post.PresentationOutput, "composite-lut" + candidate + "-presentation", report.output, "RGBA8UNorm-sRGB-encoded", out _);
                        for (int i = 0; i < post.BloomStages.Count; i++) frame.bloom.Add(Save(post.BloomStages[i], "composite-lut" + candidate + "-bloom" + i.ToString("D2"), report.output, "R11G11B10Float", out _));
                    }
                }
                report.sameHdrAcrossLuts = report.post[0].hdr.data.sha256 == report.post[1].hdr.data.sha256; report.sameBloomAcrossLuts = report.post[0].bloom.Select(i => i.data.sha256).SequenceEqual(report.post[1].bloom.Select(i => i.data.sha256)); report.differentEncodedLuts = report.post[0].encoded.data.sha256 != report.post[1].encoded.data.sha256;
                var punctual = Object.FindFirstObjectByType<HoShader.ZMDURP.EndfieldPunctualPublisher>(); Need(punctual != null, "Existing punctual publisher required."); report.lights = punctual.LastPublishedCount; report.unshadowedRimLights = punctual.LastPreviewUnshadowedRimCount;
                report.originalMeshBoundsUnchanged = mesh.bounds == meshBounds; VerifyPreservation(originalFiles, protectedRoots, report); report.noRendererFeatures &= NoFeatures(pipeline);
                Need(report.floorControlledCameraBasisVerified && report.wallControlledUnityBasisVerified && report.explicitNoFlipWallShaderReloaded && report.dedicatedLocalFloorBinderVerified && report.compositionControlsPassed && report.savedBinderReloaded && report.sourceFilesUnchanged && report.sourceAssetSetUnchanged && report.originalMeshBoundsUnchanged && report.noRendererFeatures && report.existingDisplayProfileVerified && report.postProfileReloadedVerified && Hash(report.studyScene) == report.studySceneSha256 && report.nativePostTransportCalibrated && report.sameHdrAcrossLuts && report.sameBloomAcrossLuts && report.differentEncodedLuts && report.post.All(p => p.sourceStateRestored && p.bloom.Count == 17) && report.lights == 12 && report.unshadowedRimLights == 2, "Preservation/post/source-light controls failed.");
                foreach (var pinned in new[] { report.wallEvidence, report.retainedFailedFloorReview, report.floorInput, report.transportShader, report.verifiedFloorBasisReview, report.verifiedWallBasisEvidence, report.verifiedWallBasisReview, report.noFlipWallShader, report.legacyFloorBinderSource, report.basisFloorBinderSource }) Pinned(pinned.path, pinned.sha256);
                report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                try
                {
                    string restore = !string.IsNullOrEmpty(oldScene) && File.Exists(oldScene) ? oldScene : !string.IsNullOrEmpty(report.sourceScene) && File.Exists(report.sourceScene) ? report.sourceScene : null;
                    if (restore != null) EditorSceneManager.OpenScene(restore, OpenSceneMode.Single); else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    report.restoredScene = SceneManager.GetActiveScene().path; report.sourceSceneRestored = string.Equals(report.restoredScene, restore ?? "", StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception error) { report.passed = false; report.error = (report.error ?? "") + "\nScene restoration failed: " + error; }
                try
                {
                    if (originalFiles != null) { VerifyPreservation(originalFiles, protectedRoots, report); report.passed &= report.sourceFilesUnchanged && report.sourceAssetSetUnchanged; }
                    if (mesh != null) { report.originalMeshBoundsUnchanged = mesh.bounds == meshBounds; report.passed &= report.originalMeshBoundsUnchanged; }
                    if (sourceSceneBefore != null) { report.originalSceneAfter = File.Exists(report.sourceScene) ? Hash(report.sourceScene) : null; report.passed &= report.originalSceneAfter == sourceSceneBefore; }
                    report.passed &= report.sourceSceneRestored;
                }
                catch (Exception error) { report.passed = false; report.error = (report.error ?? "") + "\nFinal preservation check failed: " + error; }
                if (owned) File.WriteAllText(Path.Combine(report.output, "original-floor-wall-basis-composite-study.json"), JsonUtility.ToJson(report, true));
                Debug.Log("ENDFIELD_FLOOR_BASIS_COMPOSITE " + (report.passed ? "CONTROLS_PASS_PARITY_PENDING " : "FAILED ") + report.output); if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static void Compare(Dictionary<string, byte[]> f, Report r)
        {
            for (int p = 0; p < Width * Height; p++)
            {
                bool floor = false, floorVisible = false, actor = false, protectedActor = true, untouchedActor = true, backgroundMatches = true;
                for (int c = 0; c < 3; c++) { int i = p * 16 + c * 4; float empty = BitConverter.ToSingle(f["empty"], i), a = BitConverter.ToSingle(f["actor-only"], i), stage = BitConverter.ToSingle(f["wall-floor"], i), composite = BitConverter.ToSingle(f["wall-floor-actor"], i); floor |= Math.Abs(BitConverter.ToSingle(f["floor-only"], i) - empty) > 1e-4f; floorVisible |= Math.Abs(stage - BitConverter.ToSingle(f["wall-only"], i)) > 1e-4f; actor |= Math.Abs(a - empty) > 1e-4f; protectedActor &= Math.Abs(composite - a) <= 2e-5f + 2e-5f * Math.Abs(a); untouchedActor &= Equal(f["actor-only"], f["empty"], i); backgroundMatches &= Equal(f["wall-floor-actor"], f["wall-floor"], i); }
                if (floor) r.floorPixels++; if (floorVisible) r.visibleFloorPixels++; if (actor) { r.actorPixels++; if (protectedActor) r.protectedActorPixels++; } if (untouchedActor) { r.pureBackgroundPixels++; if (!backgroundMatches) r.backgroundFailures++; }
            }
        }
        static bool Equal(byte[] a, byte[] b, int offset) => a[offset] == b[offset] && a[offset + 1] == b[offset + 1] && a[offset + 2] == b[offset + 2] && a[offset + 3] == b[offset + 3];
        static Image Save(RenderTexture target, string label, string output, string format, out byte[] raw)
        {
            var request = AsyncGPUReadback.Request(target, 0); request.WaitForCompletion(); Need(!request.hasError, "GPU raw readback failed."); raw = request.GetData<byte>().ToArray();
            var image = new Image { label = label, format = format, width = target.width, height = target.height }; string path = Path.Combine(output, label + ".raw"); File.WriteAllBytes(path, raw); image.data = Identity(path);
            if (format == "RGBA32Float") { Need(target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat && raw.Length == target.width * target.height * 16, "Float4 format/extent changed."); image.components = raw.Length / 4; for (int i = 0; i < raw.Length; i += 4) { float v = BitConverter.ToSingle(raw, i); if (float.IsNaN(v) || float.IsInfinity(v)) image.nonfiniteComponents++; } }
            else if (format == "RGBA16Float") { Need(target.graphicsFormat == GraphicsFormat.R16G16B16A16_SFloat && raw.Length == target.width * target.height * 8, "Half4 format/extent changed."); image.components = raw.Length / 2; for (int i = 0; i < raw.Length; i += 2) { float v = Mathf.HalfToFloat(BitConverter.ToUInt16(raw, i)); if (float.IsNaN(v) || float.IsInfinity(v)) image.nonfiniteComponents++; } }
            else if (format == "R11G11B10Float") { Need(target.graphicsFormat == GraphicsFormat.B10G11R11_UFloatPack32 && raw.Length == target.width * target.height * 4, "Packed R11G11B10 format/extent changed."); image.components = target.width * target.height * 3; for (int i = 0; i < raw.Length; i += 4) { uint v = BitConverter.ToUInt32(raw, i); if (((v >> 6) & 31) == 31) image.nonfiniteComponents++; if (((v >> 17) & 31) == 31) image.nonfiniteComponents++; if (((v >> 27) & 31) == 31) image.nonfiniteComponents++; } }
            else if (format == "RGBA8UNorm-sRGB-encoded") { Need(target.graphicsFormat == GraphicsFormat.R8G8B8A8_SRGB && raw.Length == target.width * target.height * 4, "Presentation format/extent changed."); image.components = raw.Length; }
            else throw new InvalidDataException("Unknown raw output format " + format);
            Need(image.nonfiniteComponents == 0, "Nonfinite source/output pixels.");
            return image;
        }
        static bool NoFeatures(UniversalRenderPipelineAsset pipeline) { var list = new SerializedObject(pipeline).FindProperty("m_RendererDataList"); Need(list != null, "Renderer data unavailable."); for (int i = 0; i < list.arraySize; i++) { var data = list.GetArrayElementAtIndex(i).objectReferenceValue; if (data == null) continue; var features = new SerializedObject(data).FindProperty("m_RendererFeatures"); if (features != null && features.arraySize != 0) return false; } return true; }
        static string[] SourcePaths(string[] roots) => roots.SelectMany(root => (Directory.Exists(root) ? Directory.GetFiles(root, "*", SearchOption.AllDirectories) : Array.Empty<string>()).Concat(File.Exists(root + ".meta") ? new[] { root + ".meta" } : Array.Empty<string>())).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        static void VerifyPreservation(Dictionary<string, string> files, string[] roots, Report report) { var now = SourcePaths(roots).ToHashSet(StringComparer.OrdinalIgnoreCase); report.changedSourceFiles = files.Keys.Union(now, StringComparer.OrdinalIgnoreCase).Where(path => !files.TryGetValue(path, out var oldHash) || !File.Exists(path) || Hash(path) != oldHash).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray(); report.sourceFilesUnchanged = report.changedSourceFiles.Length == 0; report.sourceAssetSetUnchanged = now.SetEquals(files.Keys); }
        static bool Within(string path, string root) { string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), parent = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); return string.Equals(full, parent, StringComparison.OrdinalIgnoreCase) || full.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase); }
        static FileId Pinned(string path, string sha) { var file = Identity(path); Need(file.sha256 == sha, "Pinned study evidence changed: " + path); return file; }
        static FileId Identity(string path) => new FileId { path = Path.GetFullPath(path), sha256 = Hash(path), bytes = new FileInfo(path).Length };
        static T Read<T>(string path) => JsonUtility.FromJson<T>(File.ReadAllText(path));
        static string Hash(string path) { using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
        static string Arg(string[] args, string key) => Path.GetFullPath(RawArg(args, key));
        static string RawArg(string[] args, string key) { int i = Array.IndexOf(args, key); Need(i >= 0 && i + 1 < args.Length, "Missing " + key); return args[i + 1]; }
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }
}
