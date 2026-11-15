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
    /// <summary>Hidden batch actual-Play animation evidence. Never opens the manual display window.</summary>
    [InitializeOnLoad]
    public static class EndfieldNativeBloomDisplayPlayChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorCapture061736.unity";
        const string PendingKey = "HoShader.ZMD.NativeBloomDisplayPlay.Pending.v1";
        const string AwaitPlay = "await-play", Warmup = "play-warmup", Second = "await-second", AwaitEdit = "await-edit";
        const double Interval = .4;
        [Serializable] public sealed class FileProof { public string path, before, after; public bool unchanged; }
        [Serializable] public sealed class TextureProof { public string path, sha256, format; public int width, height, bytes, rowPitch, nonfiniteComponents; }
        [Serializable] public sealed class Frame
        {
            public int candidate, renderCount; public string label, cameraBefore, cameraAfter, dataBefore, dataAfter, poseBefore, poseAfter;
            public bool sourceStateRestored, activeTargetRestored; public TextureProof source, encoded, presentation, bloom;
        }
        [Serializable] public sealed class Sample
        {
            public int frame, animatorState; public double time, editorTime; public float normalizedTime, animatorSpeed, cameraAspect, cameraFov, expectedFovAtAspect1_6, explicitCaptureAspectOverride;
            public int cameraPixelWidth, cameraPixelHeight; public string clip, poseSha256; public bool animatorEnabled, sameHdrAcrossCandidates, sameBloomAcrossCandidates, candidatesDistinct;
            public List<Frame> candidates = new List<Frame>();
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-native-bloom-display-play-checks-v1", output, spec, specSha256, startedUtc, completedUtc, phase, error;
            public string unity, api, device, colorSpace, sceneBefore, sceneAfter, profileFixtureSha256;
            public string boundary = "Two actual Play Mode times with the existing Animator/controls; no manual clip evaluation, Animator disable or pose Apply by this checker. Fresh2560x1600 FP16 HDR →17 native R11 Bloom stages → native352 and both original LUT candidates. Controlled sampler, no DoF/TAA/history, original game pixels, active LUT winner or game-frame acceptance.";
            public string screenBoundary = "No GUI/window opened; screen/GUI transport calibration and visual presentation have NOT been performed or accepted.";
            public string rowOrder = "x-fast-y0-first-no-transform";
            public string setupBoundary = "Dedicated hidden batch process opens the saved061736 scene. Only the explicit fixed-capture preview aspect override and camera.aspect are adapted in memory before EnterPlay; no scene/asset save. The override changes camera projection, never Game View dimensions: actual viewport and fixed2560x1600 native targets are recorded separately. Ordinary controls apply their existing camera policy during Play. After ExitPlay the saved scene is reopened, the original override/aspect/matrices restored, and stable-reference serialized state checked.";
            public int width = 2560, height = 1600, enteredFrame, editorPlayOptions, inputCalibrationTexels;
            public long deadlineUtcTicks, cleanupDeadlineUtcTicks;
            public double enteredTime, observedInterval;
            public float originalAspect, originalAnimatorSpeed, originalAspectOverride, captureAspectOverride = 1.6f;
            public float[] originalProjection, originalView;
            public string originalCameraState, restoredCameraState, originalTransformState, restoredTransformState, originalAnimatorState, restoredAnimatorState, originalOverviewState, restoredOverviewState;
            public bool originalAnimatorEnabled, originalCameraDirty, originalAnimatorDirty, originalOverviewDirty, setupPrepared, setupRestored, enteredActualPlayMode, exitedPlayMode;
            public bool editorPlayOptionsEnabled, inputCalibrationPassed, disposed, sourceFilesUnchanged, implementationFilesUnchanged;
            public bool animatorTimeAdvanced, poseChanged, sourcePixelsChanged, bloomPixelsChanged, encodedPixelsChanged, passed;
            public List<FileProof> sourceFiles = new List<FileProof>(), implementationFiles = new List<FileProof>();
            public List<string> lutSha256 = new List<string>();
            public List<Sample> samples = new List<Sample>();
        }
        static Report report;
        static EndfieldNativeBloomDisplaySession session;
        static bool finishing;

        static EndfieldNativeBloomDisplayPlayChecks()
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
                string output = Arg(args, "-endfieldNativeBloomDisplayPlayOutput"), spec = Arg(args, "-endfieldNativeBloomDisplayPlaySpec");
                Need(!Directory.Exists(output) && !File.Exists(output), "Preserve all previous Play evidence.");
                Directory.CreateDirectory(output);
                report = new Report { output = output, spec = spec, specSha256 = EndfieldNativeDisplayImport.Hash(spec), startedUtc = DateTime.UtcNow.ToString("O"),
                    phase = AwaitPlay, deadlineUtcTicks = DateTime.UtcNow.AddMinutes(5).Ticks, unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(),
                    device = SystemInfo.graphicsDeviceName, colorSpace = QualitySettings.activeColorSpace.ToString(), editorPlayOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled,
                    editorPlayOptions = (int)EditorSettings.enterPlayModeOptions };
                Persist();
                Need(report.specSha256 == EndfieldNativeBloomDisplaySession.SpecSha256, "The explicit captured spec hard SHA does not match.");
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear, "Require D3D11 Linear.");
                EditorSceneManager.OpenScene(ScenePath);
                Need(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty, "Start from the clean saved061736 scene.");
                var profile = EndfieldNativeDisplayImport.Prepare(output); EndfieldNativeDisplayImport.VerifySaved(profile);
                report.profileFixtureSha256 = profile.fixtureSha256; report.lutSha256 = profile.candidates.Select(c => c.lutSha256).ToList();
                Remember("Assets/EndfieldPreview", report.sourceFiles); Remember("Assets/EndfieldDisplay", report.sourceFiles);
                report.sceneBefore = EndfieldNativeDisplayImport.Hash(ScenePath);
                RememberImplementations();
                var camera = Camera.main; var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
                Need(camera != null && controls?.animator != null && controls.sourceOverview != null && controls.sourceOverview.useCapturedPose
                    && controls.sourceOverview.capturedPoseAvailable && controls.sourceOverview.targetCamera == camera && controls.previewCamera == camera, "Use the captured pose adapter and its bound actual main camera.");
                Need(camera.pixelWidth > 0 && camera.pixelHeight > 0, "Record the actual source viewport separately from the fixed native target.");
                report.originalAspect = camera.aspect; report.originalProjection = Matrix(camera.projectionMatrix); report.originalView = Matrix(camera.worldToCameraMatrix);
                report.originalCameraState = StableState(camera); report.originalTransformState = StableState(camera.transform); report.originalAnimatorState = StableState(controls.animator);
                report.originalAspectOverride = controls.sourceOverview.fixedCapturePreviewAspectOverride; report.originalOverviewState = StableState(controls.sourceOverview);
                report.originalAnimatorEnabled = controls.animator.enabled; report.originalAnimatorSpeed = controls.animator.speed;
                report.originalCameraDirty = EditorUtility.IsDirty(camera); report.originalAnimatorDirty = EditorUtility.IsDirty(controls.animator);
                report.originalOverviewDirty = EditorUtility.IsDirty(controls.sourceOverview);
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
            string[] paths = { "Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplayPlayChecks.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplayWindow.cs",
                "Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplayChecks.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeBloomDisplaySession.cs",
                "Tests~/ZMD_URP/Editor/EndfieldNativeDisplaySession.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeDisplayImport.cs", "Tests~/ZMD_URP/Editor/EndfieldNativeDisplayProfile.cs",
                "Tests~/ZMD_URP/Runtime/EndfieldSourceOverviewCamera.cs", "Tests~/ZMD_URP/Runtime/EndfieldPreviewControls.cs",
                "ZMD_URP/Runtime/EndfieldNativeBloomGraph.cs", "ZMD_URP/Runtime/Shaders/EndfieldNativeBloom.compute", "ZMD_URP/Runtime/Shaders/EndfieldNativePost.shader", "ZMD_URP/Runtime/Shaders/EndfieldNativePostCore.hlsl" };
            foreach (string relative in paths)
            {
                string path = Path.Combine(root, relative); string hash = EndfieldNativeDisplayImport.Hash(path);
                report.implementationFiles.Add(new FileProof { path = path, before = hash });
                if (relative.StartsWith("Tests~/", StringComparison.Ordinal)) {
                    string subfolder = relative.Contains("/Runtime/") ? "" : "Editor";
                    Need(EndfieldNativeDisplayImport.Hash(Path.Combine(Application.dataPath, subfolder, Path.GetFileName(path))) == hash, "Actual project source copy differs from the recorded implementation.");
                }
            }
        }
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
            Need(camera != null && camera.gameObject.scene.path == ScenePath && controls != null && controls.enabled && controls.animator != null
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
                cameraAspect = camera.aspect, cameraFov = camera.fieldOfView, expectedFovAtAspect1_6 = controls.sourceOverview.EvaluateVerticalFov(1.6f),
                explicitCaptureAspectOverride = controls.sourceOverview.fixedCapturePreviewAspectOverride, cameraPixelWidth = camera.pixelWidth, cameraPixelHeight = camera.pixelHeight };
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
                string name = "play" + (report.samples.Count - 1) + "-candidate" + candidate;
                frame.source = Save(session.NativeInput, name + "-source.rgba16f"); frame.encoded = Save(session.EncodedOutput, name + "-encoded.rgba32f");
                frame.presentation = Save(session.PresentationOutput, name + "-presentation.rgba8-srgb"); frame.bloom = Save(session.BloomOutput, name + "-bloom.r11g11b10");
                sample.candidates.Add(frame); Persist();
            }
            sample.sameHdrAcrossCandidates = sample.candidates[0].source.sha256 == sample.candidates[1].source.sha256;
            sample.sameBloomAcrossCandidates = sample.candidates[0].bloom.sha256 == sample.candidates[1].bloom.sha256;
            sample.candidatesDistinct = sample.candidates[0].encoded.sha256 != sample.candidates[1].encoded.sha256;
            Need(sample.sameHdrAcrossCandidates && sample.sameBloomAcrossCandidates && sample.candidatesDistinct, "Candidate changes must isolate the named LUT on the same natural frame."); Persist();
        }
        static void ValidateSamples()
        {
            Need(report.samples.Count == 2 && report.samples.All(s => s.candidates.Count == 2), "Require two real times and both LUT candidates at each time.");
            var a = report.samples[0]; var b = report.samples[1]; report.observedInterval = b.time - a.time;
            report.animatorTimeAdvanced = a.animatorState == b.animatorState && a.clip == b.clip && b.normalizedTime > a.normalizedTime;
            report.poseChanged = a.poseSha256 != b.poseSha256;
            report.sourcePixelsChanged = Enumerable.Range(0, 2).All(i => a.candidates[i].source.sha256 != b.candidates[i].source.sha256);
            report.bloomPixelsChanged = Enumerable.Range(0, 2).All(i => a.candidates[i].bloom.sha256 != b.candidates[i].bloom.sha256);
            report.encodedPixelsChanged = Enumerable.Range(0, 2).All(i => a.candidates[i].encoded.sha256 != b.candidates[i].encoded.sha256);
            Need(report.enteredActualPlayMode && b.frame >= a.frame + 2 && report.observedInterval >= Interval && report.animatorTimeAdvanced && report.poseChanged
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
        static string Pose(Transform root)
        {
            using (var memory = new MemoryStream())
            {
                using (var writer = new BinaryWriter(memory, Encoding.UTF8, true)) foreach (var t in root.GetComponentsInChildren<Transform>(true))
                { writer.Write(t.name); foreach (float v in new[] { t.localPosition.x,t.localPosition.y,t.localPosition.z,t.localRotation.x,t.localRotation.y,t.localRotation.z,t.localRotation.w,t.localScale.x,t.localScale.y,t.localScale.z }) writer.Write(v); }
                return Hash(memory.ToArray());
            }
        }
        static string StableState(Object value)
        {
            // Cross-scene reload object instance IDs change; replace each with its stable scene/asset GlobalObjectId.
            string text = Regex.Replace(EditorJsonUtility.ToJson(value), "\\\"instanceID\\\"\\s*:\\s*(-?[0-9]+)", match => {
                int id = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                // EditorJsonUtility still emits legacy integer instanceID references in this host.
#pragma warning disable 0618
                Object reference = id == 0 ? null : EditorUtility.InstanceIDToObject(id);
#pragma warning restore 0618
                return "\"stableObjectReference\":\"" + (reference == null ? "null" : GlobalObjectId.GetGlobalObjectIdSlow(reference).ToString()) + "\""; });
            return Hash(Encoding.UTF8.GetBytes(text));
        }
        static void RestoreSetup()
        {
            if (!report.setupPrepared) return;
            Need(!EditorApplication.isPlayingOrWillChangePlaymode && !Application.isPlaying, "Restore the isolated setup only after actual ExitPlay.");
            EditorSceneManager.OpenScene(ScenePath); // No save: restore the saved scene, including normal Animator/control state.
            var camera = Camera.main; var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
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
            if (equal && !report.originalCameraDirty && EditorUtility.IsDirty(camera)) EditorUtility.ClearDirty(camera);
            report.setupRestored = equal && EditorUtility.IsDirty(camera) == report.originalCameraDirty && EditorUtility.IsDirty(controls.animator) == report.originalAnimatorDirty
                && EditorUtility.IsDirty(controls.sourceOverview) == report.originalOverviewDirty
                && !UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty;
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
            try { WriteReport(true); } catch (Exception error) { AppendError("Final cleanup/report: " + error); report.passed = false; File.WriteAllText(Path.Combine(report.output, "native-bloom-display-play-checks.json"), JsonUtility.ToJson(report, true)); Debug.LogException(error); }
            bool passed = report.passed; string output = report.output;
            SessionState.EraseString(PendingKey); report = null;
            Debug.Log("ENDFIELD_NATIVE_BLOOM_DISPLAY_PLAY " + (passed ? "PASS " : "FAIL ") + output);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
            finishing = false;
        }
        static void WriteReport(bool restore)
        {
            report.exitedPlayMode = !EditorApplication.isPlayingOrWillChangePlaymode && !Application.isPlaying;
            if (restore && report.exitedPlayMode) RestoreSetup();
            VerifyFiles(report.sourceFiles); VerifyFiles(report.implementationFiles);
            var actual = new List<FileProof>(); Remember("Assets/EndfieldPreview", actual); Remember("Assets/EndfieldDisplay", actual);
            report.sceneAfter = File.Exists(ScenePath) ? EndfieldNativeDisplayImport.Hash(ScenePath) : "missing";
            report.sourceFilesUnchanged = report.sourceFiles.Count > 0 && report.sourceFiles.All(f => f.unchanged) && report.sceneBefore == report.sceneAfter
                && actual.Select(f => f.path).OrderBy(p => p, StringComparer.Ordinal).SequenceEqual(report.sourceFiles.Select(f => f.path).OrderBy(p => p, StringComparer.Ordinal));
            report.implementationFilesUnchanged = report.implementationFiles.Count == 13 && report.implementationFiles.All(f => f.unchanged);
            report.passed = string.IsNullOrEmpty(report.error) && report.enteredActualPlayMode && report.exitedPlayMode && report.setupRestored && report.disposed
                && report.sourceFilesUnchanged && report.implementationFilesUnchanged && report.inputCalibrationPassed && report.inputCalibrationTexels == 221
                && report.samples.Count == 2 && report.samples.All(s => s.candidates.Count == 2 && s.sameHdrAcrossCandidates && s.sameBloomAcrossCandidates && s.candidatesDistinct
                    && s.candidates.All(f => f.sourceStateRestored && f.activeTargetRestored)) && report.animatorTimeAdvanced && report.poseChanged && report.sourcePixelsChanged
                && report.bloomPixelsChanged && report.encodedPixelsChanged && report.observedInterval >= Interval;
            report.phase = "complete"; report.completedUtc = DateTime.UtcNow.ToString("O");
            File.WriteAllText(Path.Combine(report.output, "native-bloom-display-play-checks.json"), JsonUtility.ToJson(report, true));
        }
        static string Arg(string[] args, string name) { int i = Array.IndexOf(args, name); Need(i >= 0 && i + 1 < args.Length, "Supply " + name); return Path.GetFullPath(args[i + 1]); }
        static void Need(bool value, string reason) { if (!value) throw new InvalidDataException(reason); }
        static string Hash(byte[] bytes) { using (var hash = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", ""); }
        static float[] Matrix(Matrix4x4 matrix) { var data = new float[16]; for (int i = 0; i < 16; i++) data[i] = matrix[i]; return data; }
        static Matrix4x4 FromMatrix(float[] data) { Need(data?.Length == 16, "Missing original matrix."); var matrix = new Matrix4x4(); for (int i = 0; i < 16; i++) matrix[i] = data[i]; return matrix; }
    }
}
