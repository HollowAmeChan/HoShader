#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace HoShader.ZZZPreview
{
    /// <summary>Exercises the saved local Viewer through UI Toolkit in real Editor Play Mode.</summary>
    [InitializeOnLoad]
    public static class ZZZViewerInteractionChecks
    {
        const string ActiveKey = "ZZZ.ViewerInteraction.Active";
        const string StartedKey = "ZZZ.ViewerInteraction.Started";
        const string BaselineKey = "ZZZ.ViewerInteraction.Baseline";
        const string ScenePath = "Assets/ZZZPreview/Scenes/XiaoZhaoPreview.unity";
        const string FbxPath = "Assets/ZZZPreview/External/Fbx/Avatar_Female_Size00_XiaoZhao_Model.fbx";
        const string OutputPath = "D:/ZZZ_unpack/work/render-validation/viewer-interaction-report.json";
        const string MainClipPrefix = "Avatar_Female_Size00_XiaoZhao_Ani_UI_MainPage_01";
        const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        [Serializable] sealed class TransformSnapshot
        {
            public string path;
            public Vector3 localPosition, localScale;
            public Quaternion localRotation;
        }

        [Serializable] sealed class Baseline
        {
            public string fbxSha256;
            public bool weaponEnabled;
            public TransformSnapshot characterRoot, weapon;
        }

        [Serializable] sealed class Check
        {
            public string name, detail;
            public bool passed;
        }

        [Serializable] sealed class CameraCheck
        {
            public string preset, referenceRegion;
            public float fieldOfView, aspect, targetForwardDot, widthFraction, heightFraction;
            public float viewportMinX, viewportMinY, viewportMaxX, viewportMaxY, nearestDepth;
            public int referenceVertexCount;
            public bool finite, fullBodyFramingRequired, fullBodyCropped;
            public Projection fullBody, face, head, reference;
        }

        [Serializable] sealed class Projection
        {
            public float minX, minY, maxX, maxY, nearestDepth;
            public float visibleWidth, visibleHeight;
            public bool finite, fullyInViewport;
        }

        [Serializable] sealed class Report
        {
            public int schemaVersion = 1;
            public string status = "running", scene = ScenePath, unityVersion, graphicsApi, selectedClip, failure;
            public string createdAtUtc, controllerSourceSha256, styleSourceSha256, builderSourceSha256;
            public string scope = "Saved local XiaoZhao Viewer, imported UI-prefixed motion list, initial main clip interaction in real Editor Play Mode; not original-game animation or material fidelity.";
            public string buttonMethod = "UI Toolkit NavigationSubmitEvent dispatched to actual Button elements";
            public string pointerMethod = "Synthetic PointerDown/PointerUp events dispatched through the live UI Toolkit panel; operating-system mouse and legacy Input routing are not exercised.";
            public string fbxSha256Before, fbxSha256After;
            public float clipLengthSeconds, clipFrameRate, pauseTime, nextFrameDeltaSeconds, previousFrameDeltaSeconds;
            public float dragSeekNormalized, dragResumeNormalized, loopedNormalized, loopedRawNormalized;
            public int rendererFeatureCount, motionCount;
            public bool enteredPlayMode, sourceWeaponEnabled, runtimeWeaponInitialEnabled;
            public List<Check> checks = new List<Check>();
            public List<CameraCheck> cameras = new List<CameraCheck>();
        }

        static readonly string[] Presets = { "closeup", "half", "full", "face" };
        static Report report;
        static Baseline baseline;
        static XiaoZhaoViewerController viewer;
        static VisualElement ui;
        static int stage, frames, presetIndex;
        static double stageStarted;
        static float heldTime, advancingTime, expectedFov;
        static Vector3 heldCameraPosition, heldCameraTarget;
        static Quaternion heldCameraRotation;
        static float heldCameraDistance;
        static bool finished;

        static ZZZViewerInteractionChecks()
        {
            if (SessionState.GetBool(ActiveKey, false)) Attach();
        }

        [MenuItem("HoShader/ZZZ/Validate Viewer UI in Play Mode")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run Viewer interaction checks from Edit Mode in the saved dedicated project.");
            if (SessionState.GetBool(ActiveKey, false))
                throw new InvalidOperationException("A Viewer interaction check is already active.");
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var savedViewer = UnityEngine.Object.FindFirstObjectByType<XiaoZhaoViewerController>();
            if (!savedViewer || !savedViewer.characterRoot || !savedViewer.weaponRenderer)
                throw new InvalidDataException("Saved Viewer scene must contain the controller, character root, and weapon Renderer.");
            baseline = new Baseline
            {
                fbxSha256 = HashFile(AbsoluteAssetPath(FbxPath)),
                weaponEnabled = savedViewer.weaponRenderer.enabled,
                characterRoot = Snapshot(savedViewer.characterRoot),
                weapon = Snapshot(savedViewer.weaponRenderer.transform)
            };
            SessionState.SetString(BaselineKey, JsonUtility.ToJson(baseline));
            SessionState.SetString(StartedKey, EditorApplication.timeSinceStartup.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            SessionState.SetBool(ActiveKey, true);
            Attach();
            EditorApplication.EnterPlaymode();
        }

        static void Attach()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Application.logMessageReceived -= CaptureException;
            Application.logMessageReceived += CaptureException;
            stage = 0;
            frames = 0;
            finished = false;
            stageStarted = EditorApplication.timeSinceStartup;
            baseline = JsonUtility.FromJson<Baseline>(SessionState.GetString(BaselineKey, "{}"));
            report = new Report { unityVersion = Application.unityVersion, fbxSha256Before = baseline?.fbxSha256 };
        }

        static void CaptureException(string message, string stack, LogType type)
        {
            if (finished || !SessionState.GetBool(ActiveKey, false) || type != LogType.Exception) return;
            Fail(new InvalidOperationException("Runtime exception during interaction acceptance: " + message + "\n" + stack));
        }

        static void Tick()
        {
            if (finished || !SessionState.GetBool(ActiveKey, false)) return;
            try
            {
                var totalStarted = double.Parse(SessionState.GetString(StartedKey, "0"), System.Globalization.CultureInfo.InvariantCulture);
                if (EditorApplication.timeSinceStartup - totalStarted > 120d)
                    throw new TimeoutException("Viewer Play Mode interaction acceptance exceeded 120 seconds, stage " + stage);
                if (EditorApplication.isCompiling || !EditorApplication.isPlaying) return;
                if (stage == 0 && ++frames < 20) return;
                viewer = UnityEngine.Object.FindFirstObjectByType<XiaoZhaoViewerController>();
                if (!viewer || !viewer.document || viewer.document.rootVisualElement?.panel == null) return;
                ui = viewer.document.rootVisualElement;
                switch (stage)
                {
                    case 0: CheckStartup(); break;
                    case 1: CheckPauseAndFrames(); break;
                    case 2: CheckNaturalPlayback(); break;
                    case 3: CheckTimelineDragResume(); break;
                    case 4: CheckLoopOff(); break;
                    case 5: CheckLoopOn(); break;
                    case 6: CheckPreset(); break;
                    case 7: CheckFovHeld(); break;
                    case 8: CheckUiPointerHeld(); break;
                    case 9: CheckLastFrameHeld(); break;
                }
            }
            catch (Exception error) { Fail(error); }
        }

        static void CheckStartup()
        {
            report.enteredPlayMode = EditorApplication.isPlaying;
            report.createdAtUtc = DateTime.UtcNow.ToString("O");
            report.controllerSourceSha256 = HashFile(AbsoluteAssetPath("Assets/ZZZPreview/Scripts/XiaoZhaoViewerController.cs"));
            report.styleSourceSha256 = HashFile(AbsoluteAssetPath("Assets/ZZZPreview/UI/XiaoZhaoViewer.uss"));
            report.builderSourceSha256 = HashFile(AbsoluteAssetPath("Assets/Editor/ZZZCharacterPreviewBuilder.cs"));
            report.graphicsApi = SystemInfo.graphicsDeviceType.ToString();
            report.motionCount = viewer.motions?.Length ?? 0;
            var clip = Read<AnimationClip>("currentMotion");
            Require(clip && clip.name.StartsWith(MainClipPrefix, StringComparison.Ordinal), "selectedMainClip", "Only the currently registered XiaoZhao UI main clip is in scope.");
            report.selectedClip = clip.name;
            report.clipLengthSeconds = clip.length;
            report.clipFrameRate = clip.frameRate;
            Require(report.motionCount > 0 && clip.length > 0f && clip.frameRate > 0f, "motionInputs", "The imported UI motion list is nonempty and the initial clip has a real frame rate.");
            Require(viewer.animator && viewer.animator.runtimeAnimatorController && viewer.animator.avatar && viewer.animator.avatar.isValid,
                "runtimeAnimationBindings", "Saved Animator, controller, and valid Avatar resolve in Play Mode.");
            Require(viewer.document.panelSettings && viewer.panelSettings == viewer.document.panelSettings
                && viewer.styleSheet && ui.styleSheets.Contains(viewer.styleSheet) && ui.childCount > 0,
                "uiPanelAndStyles", "Live UIDocument panel, saved PanelSettings, and the authored stylesheet are attached.");
            foreach (var name in new[] { "sidebar", "motion-list", "transport", "play-toggle", "timeline", "loop", "speed", "fov", "weapon-toggle" })
                Require(ui.Q<VisualElement>(name) != null, "uiElement:" + name, "Named live UI Toolkit element exists.");
            int currentMotionIndex = Read<int>("motionIndex");
            Require(ui.Q<Button>("motion-" + currentMotionIndex) != null, "mainClipButton", "The actual imported clip has a live motion Button.");
            bool initiallyPlaying = IsPlaying();
            for (int index = 0; index < viewer.motions.Length; index++)
            {
                Slider("timeline").value = .25f;
                Submit("motion-" + index);
                Require(Read<int>("motionIndex") == index && Read<AnimationClip>("currentMotion") == viewer.motions[index]
                    && TimeValue() < .001f && IsPlaying() == initiallyPlaying
                    && viewer.animator.GetCurrentAnimatorClipInfo(0).Any(info => info.clip == viewer.motions[index]),
                    "motionSelection:" + index, "The actual motion Button selects its imported clip, applies the Animator override, and restarts while retaining playing state.");
            }
            Submit("motion-" + currentMotionIndex);
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            report.rendererFeatureCount = pipeline ? 0 : -1;
            if (pipeline)
                foreach (var data in pipeline.rendererDataList)
                    if (data) report.rendererFeatureCount += data.rendererFeatures.Count;
            Require(report.rendererFeatureCount == 0, "noRendererFeatures", "Resolved runtime URP renderer data contain zero Renderer Features.");
            report.sourceWeaponEnabled = baseline.weaponEnabled;
            report.runtimeWeaponInitialEnabled = viewer.weaponRenderer && viewer.weaponRenderer.enabled;
            Require(viewer.weaponRenderer && report.runtimeWeaponInitialEnabled == report.sourceWeaponEnabled,
                "sourceWeaponVisibilityRetained", "Play Mode preserves the saved source weapon Renderer visibility.");
            Require(SameTransform(baseline.characterRoot, viewer.characterRoot), "sourceCharacterRootRetained", "Viewer initialization preserves the saved character-root local transform.");
            Require(SameTransform(baseline.weapon, viewer.weaponRenderer.transform), "sourceWeaponTransformRetained", "Viewer initialization preserves the saved weapon Renderer local transform.");
            CheckCamera("startup", false);

            // Setup a deterministic starting time through the actual timeline control.
            if (IsPlaying()) Submit("play-toggle");
            Slider("timeline").value = .2f;
            Submit("play-toggle");
            advancingTime = TimeValue();
            Go(1);
        }

        static void CheckPauseAndFrames()
        {
            if (!Elapsed(.2d)) return;
            Require(IsPlaying() && TimeValue() > advancingTime + .001f, "naturalTimeAdvance", "Animator time advances over real Editor Play Mode frames.");
            var beforePause = TimeValue();
            Submit("play-toggle");
            heldTime = TimeValue();
            report.pauseTime = heldTime * report.clipLengthSeconds;
            Require(!IsPlaying() && Mathf.Abs(heldTime - beforePause) < .01f && viewer.animator.speed == 0f,
                "pauseRetainsCurrentTime", "Actual Pause Button freezes the current time instead of returning to an earlier seek.");
            Go(2);
        }

        static void CheckNaturalPlayback()
        {
            if (!Elapsed(.15d)) return;
            Require(!IsPlaying() && Mathf.Abs(TimeValue() - heldTime) < 1e-5f, "pauseHoldsAcrossFrames", "Pause remains stable across subsequent Play Mode updates.");
            Slider("timeline").value = .25f;
            var before = TimeValue();
            Submit("next-frame");
            var after = TimeValue();
            report.nextFrameDeltaSeconds = (after - before) * report.clipLengthSeconds;
            Require(!IsPlaying() && Mathf.Abs(report.nextFrameDeltaSeconds - 1f / report.clipFrameRate) < .0005f,
                "nextSourceFrame", "Actual next-frame Button advances exactly one imported source frame.");
            Submit("prev-frame");
            report.previousFrameDeltaSeconds = (TimeValue() - after) * report.clipLengthSeconds;
            Require(Mathf.Abs(report.previousFrameDeltaSeconds + 1f / report.clipFrameRate) < .0005f
                && Mathf.Abs(TimeValue() - before) < .0001f, "previousSourceFrame", "Actual previous-frame Button returns by exactly one imported source frame.");

            var speed = Query<DropdownField>("speed");
            speed.value = "1.5x";
            Require(Mathf.Abs(viewer.playbackSpeed - 1.5f) < 1e-5f, "speedDropdown", "Dropdown value change executes the registered speed callback.");
            Submit("play-toggle");
            Require(IsPlaying() && Mathf.Abs(viewer.animator.speed - 1.5f) < 1e-5f, "speedAppliedToAnimator", "Play uses the speed selected through the Dropdown.");

            var timeline = Slider("timeline");
            SendPointer(timeline, true);
            Require(Read<bool>("draggingTimeline") && Read<bool>("resumeAfterTimeline") && !IsPlaying(), "timelinePointerDownPauses", "PointerDown on the real timeline pauses and records that playback should resume.");
            timeline.value = .63f;
            report.dragSeekNormalized = TimeValue();
            Require(Mathf.Abs(report.dragSeekNormalized - .63f) < .0001f, "timelineValueSeeks", "Slider value change seeks the live Animator to the requested normalized time.");
            SendPointer(timeline, false);
            Require(!Read<bool>("draggingTimeline") && IsPlaying(), "timelinePointerUpResumes", "PointerUp ends timeline drag and resumes its previous playing state.");
            Go(3);
        }

        static void CheckTimelineDragResume()
        {
            if (!Elapsed(.15d)) return;
            report.dragResumeNormalized = TimeValue();
            Require(IsPlaying() && report.dragResumeNormalized > report.dragSeekNormalized + .001f,
                "timelineResumeAdvances", "After drag release the actual Animator advances from the new timeline location.");
            Submit("play-toggle");
            var timeline = Slider("timeline");
            SendPointer(timeline, true);
            timeline.value = .4f;
            SendPointer(timeline, false);
            Require(!IsPlaying() && !Read<bool>("draggingTimeline") && Mathf.Abs(TimeValue() - .4f) < .0001f,
                "pausedTimelineDragStaysPaused", "Pointer drag from a paused state seeks and remains paused on release.");
            Query<Toggle>("loop").value = false;
            Query<DropdownField>("speed").value = "2x";
            Slider("timeline").value = .998f;
            Submit("play-toggle");
            Require(!viewer.loop && IsPlaying(), "loopOffUiCallback", "Loop Toggle off is applied before near-end playback.");
            Go(4);
        }

        static void CheckLoopOff()
        {
            if (!Elapsed(.2d)) return;
            Require(!IsPlaying() && Mathf.Abs(TimeValue() - 1f) < .0001f && viewer.animator.speed == 0f,
                "loopOffStopsAtEnd", "Natural playback crosses the clip end and stops at its final normalized time when Loop is off.");
            Query<Toggle>("loop").value = true;
            Slider("timeline").value = .995f;
            Submit("play-toggle");
            Require(viewer.loop && IsPlaying(), "loopOnUiCallback", "Loop Toggle on is applied through the live UI.");
            Go(5);
        }

        static void CheckLoopOn()
        {
            if (!Elapsed(.25d)) return;
            report.loopedNormalized = TimeValue();
            report.loopedRawNormalized = viewer.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            var clip = Read<AnimationClip>("currentMotion");
            Require(IsPlaying() && report.loopedNormalized > 0f && report.loopedNormalized < .25f
                && (clip.isLooping || report.loopedRawNormalized < .25f),
                "loopOnWrapsAnimation", "Natural playback has crossed the end and restarted the current imported clip.");
            Submit("play-toggle");
            Query<DropdownField>("speed").value = "1x";
            Slider("timeline").value = .35f;
            CheckWeaponToggle();
            presetIndex = 0;
            Submit("camera-" + Presets[presetIndex]);
            Go(6);
        }

        static void CheckPreset()
        {
            if (!Elapsed(.1d)) return;
            var preset = Presets[presetIndex];
            Require(Read<string>("currentPreset") == preset, "presetButton:" + preset, "NavigationSubmit on the actual preset Button selected its mode.");
            CheckCamera(preset, preset == "face");
            if (++presetIndex < Presets.Length)
            {
                Submit("camera-" + Presets[presetIndex]);
                Go(6);
                return;
            }
            expectedFov = 31f;
            heldCameraDistance = Read<float>("cameraDistance");
            heldCameraTarget = Read<Vector3>("cameraTarget");
            Slider("fov").value = expectedFov;
            Require(Mathf.Abs(viewer.previewCamera.fieldOfView - expectedFov) < .001f, "fovUiCallback", "FOV Slider updates the actual Camera.");
            Go(7);
        }

        static void CheckFovHeld()
        {
            if (!Elapsed(.2d)) return;
            Require(Mathf.Abs(viewer.previewCamera.fieldOfView - expectedFov) < .001f
                && Mathf.Abs(Read<float>("cameraDistance") - heldCameraDistance) < .000001f
                && Vector3.Distance(Read<Vector3>("cameraTarget"), heldCameraTarget) < .000001f,
                "fovPersistsWithoutReset", "Subsequent updates preserve the user FOV and do not reset camera distance or target.");
            Require(Finite(viewer.previewCamera.transform.position) && Finite(viewer.previewCamera.transform.rotation)
                && Finite(viewer.previewCamera.fieldOfView), "cameraFiniteAfterFov", "Camera position, quaternion, and FOV contain no NaN or infinity.");
            heldCameraPosition = viewer.previewCamera.transform.position;
            heldCameraRotation = viewer.previewCamera.transform.rotation;
            var target = Query<Label>("mesh-info");
            var picked = ui.panel.Pick(target.worldBound.center);
            Require(picked != null && IsDescendantOf(picked, Query<VisualElement>("sidebar")),
                "uiPanelPickHitsSidebar", "The live panel picks a sidebar UI element at the injected click location.");
            SendPointer(target, true);
            SendPointer(target, false);
            Go(8);
        }

        static void CheckUiPointerHeld()
        {
            if (!Elapsed(.15d)) return;
            Require(Vector3.Distance(viewer.previewCamera.transform.position, heldCameraPosition) < .000001f
                && Quaternion.Angle(viewer.previewCamera.transform.rotation, heldCameraRotation) < .001f,
                "uiPointerDispatchDoesNotMoveCamera", "Synthetic pointer dispatch over a picked sidebar label does not change the camera across subsequent frames; OS input is outside this check.");
            Require(SameTransform(baseline.characterRoot, viewer.characterRoot)
                && SameTransform(baseline.weapon, viewer.weaponRenderer.transform), "sourceTransformsUnchangedAfterUi", "Playback and UI controls preserve saved character-root and weapon Renderer local transforms.");
            Require(viewer.weaponRenderer.enabled == baseline.weaponEnabled, "weaponVisibilityRestored", "Weapon visibility is restored to the saved source state after the toggle check.");
            report.fbxSha256After = HashFile(AbsoluteAssetPath(FbxPath));
            Require(report.fbxSha256Before == report.fbxSha256After, "sourceFbxUnchanged", "The source FBX bytes are unchanged after all runtime interactions.");
            Query<Toggle>("loop").value = true;
            if (!IsPlaying()) Submit("play-toggle");
            Submit("last-frame");
            Require(!IsPlaying() && Mathf.Abs(TimeValue() - 1f) < .0001f,
                "lastFrameButtonPauses", "End Button pauses and seeks to the final frame even when Loop was playing.");
            Go(9);
        }

        static void CheckLastFrameHeld()
        {
            if (!Elapsed(.15d)) return;
            Require(!IsPlaying() && Mathf.Abs(TimeValue() - 1f) < .0001f,
                "lastFrameRemainsVisible", "The End Button result remains paused at the endpoint across subsequent updates with Loop enabled.");
            Submit("reset-view");
            Submit("first-frame");
            Require(!IsPlaying() && TimeValue() < .0001f, "firstFrameButton", "Start Button returns to frame zero while retaining the paused state.");
            if (viewer.playOnStart && !IsPlaying()) Submit("play-toggle");
            Complete();
        }

        static void CheckWeaponToggle()
        {
            var weaponTransform = Snapshot(viewer.weaponRenderer.transform);
            var characterTransform = Snapshot(viewer.characterRoot);
            var toggle = Query<Toggle>("weapon-toggle");
            toggle.value = !baseline.weaponEnabled;
            Require(viewer.weaponRenderer.enabled == !baseline.weaponEnabled, "weaponToggleCallback", "Actual Toggle callback changes the weapon Renderer visibility.");
            Require(SameTransform(weaponTransform, viewer.weaponRenderer.transform) && SameTransform(characterTransform, viewer.characterRoot),
                "weaponToggleDoesNotReposition", "Visibility toggle does not reparent, offset, rotate, or scale the weapon or character root.");
            toggle.value = baseline.weaponEnabled;
        }

        static void CheckCamera(string preset, bool faceOnly)
        {
            var camera = viewer.previewCamera;
            Require(camera, "cameraPresent:" + preset, "The Viewer Camera resolves.");
            var target = Read<Vector3>("cameraTarget");
            var direction = target - camera.transform.position;
            var bodyPoints = SubjectPoints(false);
            var facePoints = SubjectPoints(true);
            var bodyBounds = BoundsOf(bodyPoints);
            var faceBounds = BoundsOf(facePoints);
            bool croppedBodyPreset = preset == "closeup" || preset == "startup" || preset == "half";
            float upperFraction = preset == "half" ? .70f : .55f;
            float cutoff = bodyBounds.max.y - bodyBounds.size.y * upperFraction;
            // Independent reference geometry: filter freshly baked world vertices, not the controller's private bounds.
            var referencePoints = faceOnly ? facePoints : croppedBodyPreset
                ? bodyPoints.Where(point => point.y >= cutoff).Concat(facePoints).ToList()
                : bodyPoints;
            var referenceBounds = BoundsOf(referencePoints);
            // Face plus all geometry above the face's lower bound includes the visible hair/ears/head silhouette.
            var headPoints = bodyPoints.Where(point => point.y >= faceBounds.min.y).Concat(facePoints).ToList();
            var bodyProjection = Project(camera, bodyBounds);
            var faceProjection = Project(camera, faceBounds);
            var headProjection = Project(camera, BoundsOf(headPoints));
            var referenceProjection = Project(camera, referenceBounds);
            var item = new CameraCheck
            {
                preset = preset, fieldOfView = camera.fieldOfView, aspect = camera.aspect,
                targetForwardDot = direction.sqrMagnitude > 1e-12f ? Vector3.Dot(camera.transform.forward, direction.normalized) : -1f,
                referenceRegion = faceOnly ? "Fresh face geometry bounds" : croppedBodyPreset
                    ? "Face plus fresh body vertices in the upper " + (upperFraction * 100f).ToString("0") + "% of world-space body height"
                    : "Complete fresh body bounds, excluding Weapon and HairShadow",
                referenceVertexCount = referencePoints.Count,
                viewportMinX = referenceProjection.minX, viewportMinY = referenceProjection.minY,
                viewportMaxX = referenceProjection.maxX, viewportMaxY = referenceProjection.maxY,
                widthFraction = referenceProjection.maxX - referenceProjection.minX,
                heightFraction = referenceProjection.maxY - referenceProjection.minY, nearestDepth = referenceProjection.nearestDepth,
                fullBodyFramingRequired = preset == "full", fullBodyCropped = !bodyProjection.fullyInViewport,
                fullBody = bodyProjection, face = faceProjection, head = headProjection, reference = referenceProjection,
                finite = Finite(camera.transform.position) && Finite(camera.transform.rotation) && Finite(camera.fieldOfView)
                    && referenceProjection.finite && faceProjection.finite && headProjection.finite && bodyProjection.finite
            };
            report.cameras.Add(item);
            Require(item.finite && item.targetForwardDot > .999f, "cameraFacesTarget:" + preset,
                "Camera forward dot normalized target direction=" + item.targetForwardDot.ToString("R"));
            Require(item.nearestDepth > camera.nearClipPlane && referenceProjection.fullyInViewport
                && referenceProjection.visibleWidth > .02f && referenceProjection.visibleHeight > .05f,
                "referenceRegionOccupiesViewport:" + preset,
                item.referenceRegion + "; projection min=(" + referenceProjection.minX.ToString("R") + "," + referenceProjection.minY.ToString("R")
                    + ") max=(" + referenceProjection.maxX.ToString("R") + "," + referenceProjection.maxY.ToString("R")
                    + "), nearestDepth=" + referenceProjection.nearestDepth.ToString("R") + "; two-percent numerical/framing tolerance.");
            Require(faceProjection.nearestDepth > camera.nearClipPlane && faceProjection.fullyInViewport,
                "completeFaceVisible:" + preset, "Fresh face bounds are entirely in the viewport and beyond the near plane.");
            if (croppedBodyPreset)
                Require(headProjection.nearestDepth > camera.nearClipPlane && headProjection.fullyInViewport,
                    "completeHeadVisible:" + preset, "Face plus the freshly baked upper-head/hair/ear region is entirely visible. Cropping lower full-body bounds is recorded and allowed for this preset.");
            if (preset == "startup" || preset == "closeup")
                Require(faceProjection.visibleHeight > .18f, "readableCloseupFace:" + preset,
                    "The face occupies more than eighteen percent of viewport height in the default upper-body close-up.");
            if (preset == "full")
                Require(bodyProjection.nearestDepth > camera.nearClipPlane && bodyProjection.fullyInViewport,
                    "completeBodyVisible:full", "Full preset contains the entire fresh body bounds; close-up and half-body crop allowances do not apply.");
        }

        static Projection Project(Camera camera, Bounds bounds)
        {
            var minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            float nearestDepth = float.PositiveInfinity;
            for (int corner = 0; corner < 8; corner++)
            {
                var world = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                var point = camera.WorldToViewportPoint(world);
                nearestDepth = Mathf.Min(nearestDepth, point.z);
                minimum = Vector2.Min(minimum, new Vector2(point.x, point.y));
                maximum = Vector2.Max(maximum, new Vector2(point.x, point.y));
            }
            return new Projection
            {
                minX = minimum.x, minY = minimum.y, maxX = maximum.x, maxY = maximum.y, nearestDepth = nearestDepth,
                visibleWidth = Mathf.Max(0f, Mathf.Min(1f, maximum.x) - Mathf.Max(0f, minimum.x)),
                visibleHeight = Mathf.Max(0f, Mathf.Min(1f, maximum.y) - Mathf.Max(0f, minimum.y)),
                finite = Finite(minimum.x) && Finite(minimum.y) && Finite(maximum.x) && Finite(maximum.y) && Finite(nearestDepth),
                fullyInViewport = minimum.x >= -.02f && minimum.y >= -.02f && maximum.x <= 1.02f && maximum.y <= 1.02f
            };
        }

        static Bounds BoundsOf(List<Vector3> points)
        {
            if (points == null || points.Count == 0) throw new InvalidDataException("No reference vertices for camera framing bounds.");
            var bounds = new Bounds(points[0], Vector3.zero);
            for (int index = 1; index < points.Count; index++) bounds.Encapsulate(points[index]);
            return bounds;
        }

        static List<Vector3> SubjectPoints(bool faceOnly)
        {
            var points = new List<Vector3>();
            foreach (var renderer in viewer.characterRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy || !renderer.sharedMesh) continue;
                var name = renderer.sharedMesh.name;
                if (name.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("HairShadow", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (faceOnly && name.IndexOf("Face", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var baked = new Mesh();
                renderer.BakeMesh(baked, true);
                foreach (var vertex in baked.vertices)
                {
                    var point = renderer.transform.TransformPoint(vertex);
                    if (!Finite(point)) throw new InvalidDataException("Non-finite baked world-space reference vertex.");
                    points.Add(point);
                }
                UnityEngine.Object.Destroy(baked);
            }
            if (points.Count == 0) throw new InvalidDataException("No enabled skinned subject geometry for camera bounds.");
            return points;
        }

        static bool IsDescendantOf(VisualElement element, VisualElement ancestor)
        {
            for (var current = element; current != null; current = current.parent)
                if (current == ancestor) return true;
            return false;
        }

        static void Submit(string name)
        {
            var button = Query<Button>(name);
            using (var evt = NavigationSubmitEvent.GetPooled())
            {
                evt.target = button;
                button.SendEvent(evt);
            }
        }

        static void SendPointer(VisualElement element, bool down)
        {
            var position = element.worldBound.center;
            var source = new Event
            {
                type = down ? EventType.MouseDown : EventType.MouseUp,
                button = 0,
                mousePosition = position,
                clickCount = 1
            };
            if (down)
            {
                using (var evt = PointerDownEvent.GetPooled(source)) { evt.target = element; element.SendEvent(evt); }
            }
            else
            {
                using (var evt = PointerUpEvent.GetPooled(source)) { evt.target = element; element.SendEvent(evt); }
            }
        }

        static T Query<T>(string name) where T : VisualElement
        {
            var element = ui.Q<T>(name);
            if (element == null) throw new InvalidDataException("Required live UI element missing: " + name + " (" + typeof(T).Name + ")");
            return element;
        }

        static Slider Slider(string name) => Query<Slider>(name);
        static bool IsPlaying() => Read<bool>("playing");
        static float TimeValue()
        {
            var property = typeof(XiaoZhaoViewerController).GetProperty("NormalizedTime", PrivateInstance);
            if (property == null) throw new MissingMemberException("XiaoZhaoViewerController.NormalizedTime");
            return (float)property.GetValue(viewer);
        }

        static T Read<T>(string name)
        {
            var field = typeof(XiaoZhaoViewerController).GetField(name, PrivateInstance);
            if (field == null) throw new MissingFieldException("XiaoZhaoViewerController", name);
            return (T)field.GetValue(viewer);
        }

        static TransformSnapshot Snapshot(Transform transform) => new TransformSnapshot
        {
            path = AnimationUtility.CalculateTransformPath(transform, transform.root),
            localPosition = transform.localPosition, localRotation = transform.localRotation, localScale = transform.localScale
        };

        static bool SameTransform(TransformSnapshot source, Transform value) => source != null && value
            && AnimationUtility.CalculateTransformPath(value, value.root) == source.path
            && Vector3.Distance(source.localPosition, value.localPosition) < .000001f
            && Quaternion.Angle(source.localRotation, value.localRotation) < .001f
            && Vector3.Distance(source.localScale, value.localScale) < .000001f;

        static bool Elapsed(double seconds) => EditorApplication.timeSinceStartup - stageStarted >= seconds;
        static void Go(int next) { stage = next; frames = 0; stageStarted = EditorApplication.timeSinceStartup; }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        static bool Finite(Quaternion value) => Finite(value.x) && Finite(value.y) && Finite(value.z) && Finite(value.w);

        static void Require(bool condition, string name, string detail)
        {
            report.checks.Add(new Check { name = name, passed = condition, detail = detail });
            if (!condition) throw new InvalidOperationException(name + ": " + detail);
        }

        static string AbsoluteAssetPath(string path) => Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, path));
        static string HashFile(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        static void Complete()
        {
            report.status = report.checks.All(check => check.passed) ? "passed-editor-viewer-interaction" : "failed";
            Finish(0);
        }

        static void Fail(Exception error)
        {
            if (finished) return;
            if (report == null) report = new Report { unityVersion = Application.unityVersion };
            report.status = "failed";
            report.failure = error.ToString();
            Finish(1);
        }

        static void Finish(int exitCode)
        {
            finished = true;
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= CaptureException;
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            File.WriteAllText(OutputPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            Debug.Log("ZZZ_VIEWER_INTERACTION " + report.status + " checks=" + report.checks.Count + " report=" + OutputPath);
            if (Application.isBatchMode) EditorApplication.Exit(exitCode);
            else EditorApplication.ExitPlaymode();
        }
    }
}
#endif
