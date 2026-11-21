using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.Universal;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace HoShader.ZMD.Viewer.Tests
{
    /// <summary>Opt-in Player verification of real runtime bindings, playback, UI state
    /// and the original material features. This source is outside Unity's package scan.</summary>
    public sealed class EndfieldViewerValidation : MonoBehaviour
    {
        [Serializable] sealed class MotionProof
        {
            public string id, screenshot;
            public bool played, finiteGeometry, correctState;
            public float boneTravel, observedSeconds, largestBounds;
            public int sampledPoses, screenshotSettledFrames;
        }
        [Serializable] sealed class ButtonProof
        {
            public string action, button;
            public bool attached, enabled, focused, navigationReceived, targetMatched, expectedState, passed;
            public int callbackCount, firstFrame, finalFrame;
            public float waitedSeconds;
        }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-viewer-player-validation-v1", unity, api, failure, scene, interfaceScreenshot, cleanScreenshot, searchScreenshot, uiTargetDepthStencil;
            public string scope = "Endministrator baseline UI/playback/render-capability regression only. The saved initial actor is recorded, then the baseline is explicitly selected. Independent ActorPlayerProbe covers multi-actor switching and Seraph contracts.";
            public string savedInitialCharacter, validatedCharacter;
            public bool baselineExplicitlySelected;
            public int registeredCharacters;
            public bool passed, graphicsApiOverride, pausedTimeStable, scrubbed, speedApplied, stepped, looped, oneShotStopped, oneShotReplayed;
            public bool uiButtonsConnected, uiTimelineConnected;
            public bool nonLoopClipLooped, documentDisabledPlaybackLooped, documentLifecyclePreserved, controllerLifecyclePreserved, rebuiltButtonsConnected;
            public string manuallyLoopedClip;
            public float lifecycleTimeBefore, documentLifecycleTimeAfter, controllerLifecycleTimeAfter;
            public bool searchFiltered, categoryFiltered, interfaceHidden, cameraReset, cameraAspectFollowsViewport, visorRestored, allCapabilitiesCurrent;
            public int frames, verifiedMotionCount, roleCasters, rimCasters, overlayDraws, aoCapsules, dofDispatches;
            public List<MotionProof> motions = new List<MotionProof>();
            public List<ButtonProof> buttons = new List<ButtonProof>();
            public List<string> errors = new List<string>();
        }
        Report report;
        EndfieldViewerController viewer;
        Camera camera;
        string output;
        RenderTexture sceneTarget, uiTarget;
        double deadline;
        int renderFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            if (Environment.GetCommandLineArgs().Contains("--zmd-viewer-check"))
                new GameObject("ZMD viewer runtime verification").AddComponent<EndfieldViewerValidation>();
        }
        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "--zmd-viewer-output");
            output = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.persistentDataPath, "ViewerValidation");
            Directory.CreateDirectory(output);
            report = new Report { unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(),
                scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
                graphicsApiOverride = args.Any(a => a.StartsWith("-force-", StringComparison.Ordinal)) };
            Application.logMessageReceived += OnLog;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            deadline = Time.realtimeSinceStartupAsDouble + 180;
            var routine = Check();
            while (true)
            {
                object instruction;
                try
                {
                    if (Time.realtimeSinceStartupAsDouble > deadline) throw new TimeoutException("Viewer runtime validation timed out.");
                    if (!routine.MoveNext()) break;
                    instruction = routine.Current;
                }
                catch (Exception error) { report.failure = error.ToString(); break; }
                yield return instruction;
            }
            report.frames = Time.frameCount;
            report.passed = string.IsNullOrEmpty(report.failure) && report.errors.Count == 0;
            File.WriteAllText(Path.Combine(output, "viewer-validation.json"), JsonUtility.ToJson(report, true));
            Application.logMessageReceived -= OnLog;
            Application.Quit(report.passed ? 0 : 1);
        }

        IEnumerator Check()
        {
            for (int i = 0; i < 8; i++) yield return null;
            Need(report.api == "Direct3D11" && !report.graphicsApiOverride, "Ordinary startup must select saved Direct3D11.");
            viewer = FindFirstObjectByType<EndfieldViewerController>();
            Need(viewer != null && viewer.enabled && viewer.Character != null, "Saved viewer binding missing.");
            report.savedInitialCharacter = viewer.Character.definition.characterId;
            report.registeredCharacters = viewer.characters?.Length ?? 0;
            int baseline = Array.FindIndex(viewer.characters, c => c?.definition?.characterId == "chr_0003_endminf" && c.IsAvailable);
            Need(baseline >= 0 && viewer.SelectCharacter(baseline), "The explicit Endministrator baseline UI contract is unavailable.");
            report.validatedCharacter = viewer.Character.definition.characterId;
            report.baselineExplicitlySelected = report.validatedCharacter == "chr_0003_endminf";
            Need(report.baselineExplicitlySelected, "The baseline UI regression selected an unexpected actor.");
            // A baseline that was inactive in the saved multi-actor scene must
            // run its normal Controls.Start camera/playback initialization.
            for (int frame = 0; frame < 3; frame++) yield return null;
            camera = viewer.Controls.previewCamera;
            Need(camera != null && viewer.document != null && viewer.document.rootVisualElement.panel != null, "Runtime camera or UI panel missing.");
            report.verifiedMotionCount = viewer.Character.definition.motions.Count(m => m.IsPlayable);
            Need(report.verifiedMotionCount >= 24, "Expected all 24 standalone source takes.");
            sceneTarget = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { name = "Viewer scene verification" };
            // UI Toolkit's rounded/overflow clipping writes stencil masks. A
            // color-only target can expose those masks as solid white rectangles.
            uiTarget = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { name = "Viewer UI verification" };
            sceneTarget.Create(); uiTarget.Create();
            report.uiTargetDepthStencil = uiTarget.depthStencilFormat.ToString();
            Need(report.uiTargetDepthStencil.Contains("S8"), "UI verification requires a real stencil attachment.");
            camera.targetTexture = sceneTarget;
            camera.aspect = 1600f / 900;
            viewer.document.panelSettings.targetTexture = uiTarget;
            viewer.document.panelSettings.clearColor = true;
            viewer.document.panelSettings.colorClearValue = Color.clear;
            viewer.document.panelSettings.clearDepthStencil = true;
            for (int i = 0; i < 2; i++) { Render(); yield return null; }
            Vector3 defaultCameraPosition = camera.transform.position;
            Quaternion defaultCameraRotation = camera.transform.rotation;
            float defaultCameraFov = camera.fieldOfView, defaultCameraAspect = camera.aspect;
            float defaultCameraNear = camera.nearClipPlane, defaultCameraFar = camera.farClipPlane;
            Vector2 defaultCameraLensShift = camera.lensShift;
            bool defaultSourceOverview = viewer.Controls.useSourceOverview;
            bool defaultCapturedPose = viewer.Controls.sourceOverview != null && viewer.Controls.sourceOverview.useCapturedPose;
            var bones = viewer.Character.animator.GetComponentsInChildren<Transform>(true);
            var skins = viewer.Character.animator.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.sharedMesh != null).ToArray();
            var mesh = new Mesh();
            try
            {
                for (int m = 0; m < viewer.Character.definition.motions.Length; m++)
                {
                    Need(viewer.PlayMotion(m), "Cannot play verified motion " + m);
                    var before = bones.Select(b => b.position).ToArray();
                    bool directPlayback = viewer.Controls.UsesDirectTransformPlayback;
                    float start = directPlayback
                        ? viewer.Controls.DirectNormalizedTime
                        : viewer.Character.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    float until = Time.unscaledTime + .4f;
                    while (Time.unscaledTime < until) { Render(); yield return null; }
                    var current = viewer.Character.animator.GetCurrentAnimatorStateInfo(0);
                    float end = directPlayback ? viewer.Controls.DirectNormalizedTime : current.normalizedTime;
                    var proof = new MotionProof { id = viewer.Motion.id, played = true, finiteGeometry = true,
                        correctState = directPlayback || current.shortNameHash == Animator.StringToHash(viewer.Motion.clip.name),
                        observedSeconds = (end - start) * viewer.Motion.clip.length };
                    for (int b = 0; b < bones.Length; b++) proof.boneTravel = Mathf.Max(proof.boneTravel, Vector3.Distance(before[b], bones[b].position));
                    foreach (var skin in skins)
                    {
                        skin.BakeMesh(mesh);
                        proof.largestBounds = Mathf.Max(proof.largestBounds, mesh.bounds.size.magnitude);
                        proof.finiteGeometry &= mesh.vertices.All(Finite);
                    }
                    foreach (float checkpoint in new[] { .2f, .5f, .85f })
                    {
                        viewer.SetPaused(true); viewer.Seek(checkpoint);
                        Render(); yield return null;
                        foreach (var skin in skins)
                        {
                            skin.BakeMesh(mesh);
                            proof.largestBounds = Mathf.Max(proof.largestBounds, mesh.bounds.size.magnitude);
                            proof.finiteGeometry &= mesh.vertices.All(Finite);
                        }
                        proof.sampledPoses++;
                    }
                    Need(proof.correctState && proof.observedSeconds > .05f && proof.boneTravel > .00001f && proof.finiteGeometry && proof.largestBounds < 10f,
                        "Runtime motion or geometry failed: " + proof.id);
                    // A seek submitted in Update can precede the ordinary animation /
                    // skin update. Read a fresh draw after stable paused frames rather
                    // than treating the target from the seek's own frame as final.
                    for (int f = 0; f < 2; f++) { Render(); yield return null; proof.screenshotSettledFrames++; }
                    Render();
                    proof.screenshot = "motion-" + m.ToString("00") + ".png";
                    SaveScene(Path.Combine(output, proof.screenshot));
                    report.motions.Add(proof);
                }
            }
            finally { Destroy(mesh); }
            viewer.PlayMotion(0); viewer.SetPaused(true); viewer.Seek(.24f);
            float pausedTime = viewer.NormalizedTime;
            for (int i = 0; i < 5; i++) { Render(); yield return null; }
            report.pausedTimeStable = Mathf.Abs(viewer.NormalizedTime - pausedTime) < .001f;
            viewer.Seek(.67f); report.scrubbed = Mathf.Abs(viewer.NormalizedTime - .67f) < .002f;
            viewer.StepFrame(1); report.stepped = viewer.NormalizedTime > .67f && viewer.NormalizedTime < .72f && viewer.Controls.paused;
            viewer.SetSpeed(.5f); viewer.SetPaused(false); report.speedApplied = Mathf.Abs(viewer.Character.animator.speed - .5f) < .001f;
            viewer.loop = true; viewer.Seek(.99f);
            for (int i = 0; i < 10; i++) { Render(); yield return null; }
            report.looped = viewer.NormalizedTime < .5f && !viewer.Controls.paused;
            viewer.loop = false; viewer.Seek(.9999f);
            for (int i = 0; i < 4; i++) { Render(); yield return null; }
            report.oneShotStopped = viewer.Controls.paused && viewer.NormalizedTime > .99f;
            viewer.SetPaused(false);
            for (int i = 0; i < 6; i++) { Render(); yield return null; }
            report.oneShotReplayed = !viewer.Controls.paused && viewer.NormalizedTime < .5f;
            int nonLoopIndex = Array.FindIndex(viewer.Character.definition.motions,
                m => m != null && m.IsPlayable && !m.clip.isLooping);
            Need(nonLoopIndex >= 0 && viewer.PlayMotion(nonLoopIndex), "Expected a real non-looping source clip for manual-loop validation.");
            report.manuallyLoopedClip = viewer.Motion.id;
            viewer.loop = true; viewer.SetSpeed(1f); viewer.Seek(.99f);
            bool sawActualStateWrap = false;
            float previousRawTime = viewer.NormalizedTime;
            float wrapUntil = Time.unscaledTime + Mathf.Max(.35f, viewer.Motion.clip.length * .025f);
            while (Time.unscaledTime < wrapUntil)
            {
                Render(); yield return null;
                float rawTime = viewer.Controls.UsesDirectTransformPlayback
                    ? viewer.Controls.DirectNormalizedTime
                    : viewer.Character.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                sawActualStateWrap |= rawTime < previousRawTime - .2f;
                previousRawTime = rawTime;
            }
            report.nonLoopClipLooped = sawActualStateWrap && !viewer.Controls.paused
                && viewer.loop && !viewer.Motion.clip.isLooping;
            // Disabling only the UI must not suspend the controller's manual loop.
            // Observe the real Animator state before the document is re-enabled,
            // so rebuilding the UI cannot hide a stalled non-looping clip.
            viewer.Seek(.99f);
            viewer.document.enabled = false;
            bool sawWrapWithoutDocument = false;
            previousRawTime = viewer.NormalizedTime;
            float documentDisabledUntil = Time.unscaledTime + Mathf.Max(.35f, viewer.Motion.clip.length * .025f);
            while (Time.unscaledTime < documentDisabledUntil)
            {
                Render(); yield return null;
                float rawTime = viewer.Controls.UsesDirectTransformPlayback
                    ? viewer.Controls.DirectNormalizedTime
                    : viewer.Character.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                sawWrapWithoutDocument |= !viewer.document.isActiveAndEnabled && rawTime < previousRawTime - .2f;
                previousRawTime = rawTime;
            }
            report.documentDisabledPlaybackLooped = sawWrapWithoutDocument && !viewer.Controls.paused
                && viewer.loop && !viewer.Motion.clip.isLooping;
            viewer.document.enabled = true;
            for (int i = 0; i < 4; i++) { Render(); yield return null; }
            var root = viewer.document.rootVisualElement;
            viewer.SetPaused(true);
            foreach (var instruction in SubmitAndWait(root.Q<Button>("play-toggle"), "initial-play", () => !viewer.Controls.paused)) yield return instruction;
            bool playConnected = report.buttons.Last().passed;
            foreach (var instruction in SubmitAndWait(root.Q<Button>("play-toggle"), "initial-pause", () => viewer.Controls.paused)) yield return instruction;
            bool pauseConnected = report.buttons.Last().passed;
            foreach (var instruction in SubmitAndWait(root.Q<Button>("motion-1"), "select-motion-1", () => viewer.SelectedMotion == 1)) yield return instruction;
            report.uiButtonsConnected = playConnected && pauseConnected && report.buttons.Last().passed;
            viewer.SetPaused(true);
            root.Q<Slider>("timeline").value = .42f;
            report.uiTimelineConnected = Mathf.Abs(viewer.NormalizedTime - .42f) < .002f;
            var search = root.Q<TextField>("motion-search"); search.value = "uiteam";
            report.searchFiltered = root.Query<Button>(className: "motion-item").ToList().Count == 4;
            for (int f = 0; f < 4; f++) { Render(); yield return null; }
            report.searchScreenshot = "viewer-search.png";
            SaveComposite(Path.Combine(output, report.searchScreenshot));
            search.value = "does-not-exist";
            report.searchFiltered &= root.Query<Button>(className: "motion-item").ToList().Count == 0;
            search.value = "";
            // Multi-actor UI adds Character before Category. An unqualified
            // first DropdownField would accidentally switch/filter the actor.
            var category = root.Query<DropdownField>().ToList().SingleOrDefault(field => field.label == "Category");
            Need(category != null, "The baseline Category dropdown is absent or ambiguous.");
            category.value = "Relax";
            report.categoryFiltered = root.Query<Button>(className: "motion-item").ToList().Count > 0
                && root.Query<Button>(className: "motion-item").ToList().All(b => b.tooltip.Contains("relax"));
            category.value = "All";
            // Exercise both UI root recreation and Controller lifetime independently.
            // Pause first so a state-preservation assertion measures restoration rather
            // than the intentional passage of animation time while an interface is off.
            viewer.SetPaused(true); viewer.loop = !viewer.Motion.loop;
            root.Q<DropdownField>("speed").value = "0.75x";
            viewer.Seek(.43f);
            int lifecycleMotion = viewer.SelectedMotion;
            bool lifecycleLoop = viewer.loop;
            float lifecycleSpeed = viewer.Controls.playbackSpeed;
            report.lifecycleTimeBefore = viewer.NormalizedTime;
            viewer.document.enabled = false;
            for (int i = 0; i < 3; i++) { Render(); yield return null; }
            viewer.document.enabled = true;
            for (int i = 0; i < 4; i++) { Render(); yield return null; }
            root = viewer.document.rootVisualElement;
            report.documentLifecycleTimeAfter = viewer.NormalizedTime;
            report.documentLifecyclePreserved = PreservedState(root, lifecycleMotion, lifecycleLoop,
                report.lifecycleTimeBefore, lifecycleSpeed);
            foreach (var instruction in SubmitAndWait(root.Q<Button>("play-toggle"), "document-rebuilt-play", () => !viewer.Controls.paused)) yield return instruction;
            bool documentPlayConnected = report.buttons.Last().passed;
            for (int i = 0; i < 3; i++) { Render(); yield return null; }
            bool documentTimeAdvanced = viewer.NormalizedTime > report.lifecycleTimeBefore;
            foreach (var instruction in SubmitAndWait(root.Q<Button>("play-toggle"), "document-rebuilt-pause", () => viewer.Controls.paused)) yield return instruction;
            report.rebuiltButtonsConnected = documentPlayConnected && documentTimeAdvanced && report.buttons.Last().passed;
            viewer.Seek(report.lifecycleTimeBefore);
            viewer.enabled = false;
            for (int i = 0; i < 3; i++) { Render(); yield return null; }
            bool disabledButtonsRemoved = viewer.document.rootVisualElement.Q<Button>("play-toggle") == null;
            viewer.enabled = true;
            for (int i = 0; i < 4; i++) { Render(); yield return null; }
            root = viewer.document.rootVisualElement;
            report.controllerLifecycleTimeAfter = viewer.NormalizedTime;
            report.controllerLifecyclePreserved = disabledButtonsRemoved && PreservedState(root,
                lifecycleMotion, lifecycleLoop, report.lifecycleTimeBefore, lifecycleSpeed);
            foreach (var instruction in SubmitAndWait(root.Q<Button>("play-toggle"), "controller-rebuilt-play", () => !viewer.Controls.paused)) yield return instruction;
            bool controllerPlayConnected = report.buttons.Last().passed;
            for (int i = 0; i < 3; i++) { Render(); yield return null; }
            bool controllerTimeAdvanced = viewer.NormalizedTime > report.lifecycleTimeBefore;
            foreach (var instruction in SubmitAndWait(root.Q<Button>("play-toggle"), "controller-rebuilt-pause", () => viewer.Controls.paused)) yield return instruction;
            report.rebuiltButtonsConnected &= controllerPlayConnected && controllerTimeAdvanced && report.buttons.Last().passed;
            viewer.Controls.SetView(2);
            camera.fieldOfView = defaultCameraFov * .7f;
            camera.lensShift = new Vector2(.12f, -.08f);
            for (int i = 0; i < 2; i++) { Render(); yield return null; }
            foreach (var instruction in SubmitAndWait(root.Q<Button>("camera-reset"), "camera-reset", () =>
                viewer.Controls.useSourceOverview == defaultSourceOverview
                && Vector3.Distance(camera.transform.position, defaultCameraPosition) < .00001f
                && Quaternion.Angle(camera.transform.rotation, defaultCameraRotation) < .001f
                && Mathf.Abs(camera.fieldOfView - defaultCameraFov) < .0001f
                && Vector2.Distance(camera.lensShift, defaultCameraLensShift) < .0001f)) yield return instruction;
            for (int i = 0; i < 2; i++) { Render(); yield return null; }
            report.cameraReset = report.buttons.Last().passed && viewer.Controls.useSourceOverview == defaultSourceOverview
                && Vector3.Distance(camera.transform.position, defaultCameraPosition) < .00001f
                && Quaternion.Angle(camera.transform.rotation, defaultCameraRotation) < .001f
                && Mathf.Abs(camera.fieldOfView - defaultCameraFov) < .0001f
                && Mathf.Abs(camera.aspect - defaultCameraAspect) < .0001f
                && Mathf.Abs(camera.nearClipPlane - defaultCameraNear) < .0001f
                && Mathf.Abs(camera.farClipPlane - defaultCameraFar) < .0001f
                && Vector2.Distance(camera.lensShift, defaultCameraLensShift) < .0001f
                && viewer.Controls.sourceOverview.useCapturedPose == defaultCapturedPose;
            var squareTarget = new RenderTexture(800, 800, 24, RenderTextureFormat.ARGB32);
            var wideTarget = new RenderTexture(1200, 800, 24, RenderTextureFormat.ARGB32);
            squareTarget.Create(); wideTarget.Create();
            camera.targetTexture = squareTarget;
            viewer.Controls.SetView(2);
            foreach (var instruction in SubmitAndWait(root.Q<Button>("camera-reset"), "camera-reset-resized-viewport", () =>
                Mathf.Abs(camera.aspect - 1f) < .0001f
                && Vector3.Distance(camera.transform.position, defaultCameraPosition) < .00001f
                && Mathf.Abs(camera.fieldOfView - defaultCameraFov) < .0001f)) yield return instruction;
            report.cameraAspectFollowsViewport = report.buttons.Last().passed;
            camera.targetTexture = wideTarget;
            yield return null;
            report.cameraAspectFollowsViewport &= Mathf.Abs(camera.aspect - 1.5f) < .0001f;
            camera.targetTexture = sceneTarget;
            yield return null;
            report.cameraAspectFollowsViewport &= Mathf.Abs(camera.aspect - 1600f / 900f) < .0001f;
            squareTarget.Release(); wideTarget.Release(); Destroy(squareTarget); Destroy(wideTarget);
            viewer.Controls.SetVisorVisible(false); viewer.Controls.SetVisorVisible(true);
            report.visorRestored = viewer.Controls.visorVisible && viewer.Controls.optionalVisorRenderers.Where(r => r != null).All(r => r.enabled || r.sharedMaterials.Any(m => m != null && m.HasProperty("_MaterialType") && m.GetFloat("_MaterialType") == 5f && !(m.HasProperty("_OverlayNative") && m.GetFloat("_OverlayNative") > .5f)));
            viewer.SetInterfaceVisible(false);
            yield return null;
            report.interfaceHidden = root.Q<VisualElement>("viewer-shell").resolvedStyle.display == DisplayStyle.None;
            viewer.PlayMotion(0); viewer.SetSpeed(1); viewer.SetPaused(true); viewer.Seek(.37f);
            for (int i = 0; i < 8; i++) { Render(); yield return null; }
            report.cleanScreenshot = "viewer-clean.png"; SaveScene(Path.Combine(output, report.cleanScreenshot));
            viewer.SetInterfaceVisible(true);
            for (int i = 0; i < 8; i++) { Render(); yield return null; }
            report.interfaceScreenshot = "viewer-interface.png";
            SaveComposite(Path.Combine(output, report.interfaceScreenshot));
            var ao = camera.GetComponent<EndfieldGroundContactOcclusion>(); var dof = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>(); var shadows = camera.GetComponent<EndfieldCharacterShadow>();
            int id = camera.GetInstanceID();
            report.aoCapsules = ao.LastCapsuleCount; report.dofDispatches = dof.LastDispatches; report.overlayDraws = overlay.LastExecutedDrawCount;
            report.roleCasters = shadows.LastRoleCasterDrawCount; report.rimCasters = shadows.LastPunctualCasterDrawCount;
            report.allCapabilitiesCurrent = ao.LastCameraInstanceId == id && ao.LastFrame == renderFrame && ao.LastReceiverDraws > 0
                && dof.LastCameraInstanceId == id && dof.LastFrame == renderFrame && dof.LastDispatches == 11
                && overlay.LastExecutedCameraInstanceId == id && overlay.LastExecutedFrame == renderFrame && overlay.LastExecutedDrawCount > 0
                && shadows.LastExecutedCameraInstanceId == id && shadows.LastExecutedFrame == renderFrame
                && shadows.LastRoleMaskValid && shadows.LastPunctualVisibilityValid
                && ao.visualEnabled && dof.visualEnabled && overlay.visualEnabled && shadows.enableRoleShadows && shadows.enablePunctualShadows
                && report.aoCapsules == 10 && report.dofDispatches == 11 && report.overlayDraws == 3
                && overlay.LastPreDepthDrawCount == 1 && overlay.LastIrisStencilDrawCount == 1
                && report.roleCasters == 9 && report.rimCasters == 16 && shadows.LastHairTReceiverDrawCount == 1;
            Need(report.pausedTimeStable && report.scrubbed && report.stepped && report.speedApplied && report.looped && report.oneShotStopped && report.oneShotReplayed && report.nonLoopClipLooped, "Playback interaction failed.");
            Need(report.documentDisabledPlaybackLooped, "Disabling UIDocument suspended playback of a manually looped non-looping clip.");
            Need(report.uiButtonsConnected && report.uiTimelineConnected, "Actual UI button/slider callbacks failed.");
            Need(report.documentLifecyclePreserved && report.controllerLifecyclePreserved && report.rebuiltButtonsConnected,
                "UI/Controller recreation lost playback state, control state, or actual button callbacks.");
            Need(report.searchFiltered && report.categoryFiltered && report.interfaceHidden && report.cameraReset
                && report.cameraAspectFollowsViewport && report.visorRestored, "Viewer interface behavior failed.");
            Need(report.allCapabilitiesCurrent, "Migrated scene lost current-frame rendering capabilities.");
        }

        void Render()
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = sceneTarget };
            RenderPipeline.SubmitRenderRequest(camera, request);
            renderFrame = Time.frameCount;
        }
        void SaveScene(string path)
        {
            var image = Read(sceneTarget);
            File.WriteAllBytes(path, image.EncodeToPNG()); Destroy(image);
        }
        void SaveComposite(string path)
        {
            var scene = Read(sceneTarget); var ui = Read(uiTarget);
            var dst = scene.GetPixels32(); var src = ui.GetPixels32(); int nonzero = 0;
            for (int i = 0; i < dst.Length; i++)
            {
                float a = src[i].a / 255f;
                if (a > .1f) nonzero++;
                // UI Toolkit's render target is premultiplied alpha.
                dst[i] = new Color32((byte)Mathf.Clamp(src[i].r + dst[i].r * (1 - a), 0, 255),
                    (byte)Mathf.Clamp(src[i].g + dst[i].g * (1 - a), 0, 255), (byte)Mathf.Clamp(src[i].b + dst[i].b * (1 - a), 0, 255), 255);
            }
            Need(nonzero > 30000, "The actual UI render target is empty.");
            scene.SetPixels32(dst); scene.Apply(); File.WriteAllBytes(path, scene.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(output, "viewer-ui-layer.png"), ui.EncodeToPNG());
            Destroy(scene); Destroy(ui);
        }
        static Texture2D Read(RenderTexture target)
        {
            var previous = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply(); RenderTexture.active = previous;
            return image;
        }
        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        bool PreservedState(VisualElement root, int motion, bool expectedLoop, float time, float speed)
        {
            if (root == null || root.panel == null) return false;
            var loopControl = root.Query<Toggle>().ToList().FirstOrDefault(t => t.label == "Loop");
            var speedControl = root.Q<DropdownField>("speed");
            string expectedSpeed = speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x";
            return viewer.SelectedMotion == motion && viewer.Controls.paused && viewer.loop == expectedLoop
                && Mathf.Abs(viewer.NormalizedTime - time) < .002f && Mathf.Abs(viewer.Controls.playbackSpeed - speed) < .0001f
                && loopControl != null && loopControl.value == expectedLoop && speedControl != null && speedControl.value == expectedSpeed
                && root.Q<Button>("play-toggle") != null;
        }
        IEnumerable<object> SubmitAndWait(Button button, string action, Func<bool> expectedState)
        {
            var proof = new ButtonProof { action = action, button = button?.name, firstFrame = Time.frameCount };
            report.buttons.Add(proof);
            Need(button != null, "Expected actual runtime Button for " + action);
            proof.attached = button.panel != null;
            proof.enabled = button.enabledInHierarchy;
            Need(proof.attached && proof.enabled, "Runtime Button is detached or disabled for " + action);
            button.Focus();
            EventCallback<NavigationSubmitEvent> observeNavigation = evt =>
            {
                proof.navigationReceived = true;
                proof.targetMatched = evt.target == button;
            };
            Action observeClick = () => proof.callbackCount++;
            button.RegisterCallback(observeNavigation, TrickleDown.TrickleDown);
            button.clicked += observeClick;
            double started = Time.realtimeSinceStartupAsDouble;
            try
            {
                // In Unity 6000.3, VisualElement.SendEvent forwards to its panel;
                // it does not set the event target to the receiving element.
                // An untargeted navigation event goes to the focused element/root.
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = button;
                    button.SendEvent(submit);
                }
                do
                {
                    Render(); yield return null;
                    proof.expectedState = expectedState();
                }
                while (!(proof.navigationReceived && proof.targetMatched && proof.callbackCount == 1 && proof.expectedState)
                    && Time.realtimeSinceStartupAsDouble - started < 1d);
                proof.focused = button.focusController?.focusedElement == button;
                proof.passed = proof.navigationReceived && proof.targetMatched && proof.callbackCount == 1 && proof.expectedState;
            }
            finally
            {
                button.UnregisterCallback(observeNavigation, TrickleDown.TrickleDown);
                button.clicked -= observeClick;
                proof.finalFrame = Time.frameCount;
                proof.waitedSeconds = (float)(Time.realtimeSinceStartupAsDouble - started);
            }
        }
        static void Need(bool condition, string error) { if (!condition) throw new InvalidOperationException(error); }
        void OnLog(string message, string trace, LogType type)
        { if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && report.errors.Count < 20) report.errors.Add(message); }
    }
}
