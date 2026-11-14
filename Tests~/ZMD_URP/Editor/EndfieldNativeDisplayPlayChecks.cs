using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Actual Play Mode animation and original304 GPU display checks across domain reloads.</summary>
    [InitializeOnLoad]
    public static class EndfieldNativeDisplayPlayChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string PendingKey = "HoShader.ZMD.EndfieldNativeDisplayPlayChecks.Pending.v1";
        const string OutputArgument = "-endfieldNativeDisplayPlayOutput";
        const int Width = 1280, Height = 720;
        const double MinimumSampleInterval = .4;
        const string AwaitPlay = "await-play", Warmup = "play-warmup", SecondSample = "await-second-sample", AwaitEdit = "await-edit";

        [Serializable] public sealed class FileProof
        {
            public string path, before, after;
            public bool unchanged;
        }
        [Serializable] public sealed class Sample
        {
            public string name, utc, clip, candidate, poseSha256;
            public string cameraInput, cameraInputSha256, input, inputSha256, encoded, encodedSha256, png;
            public string cameraHashBefore, cameraHashAfter, additionalDataHashBefore, additionalDataHashAfter, sessionDiagnostic;
            public int frame, animatorStateHash, nonfiniteComponents, sessionRenderCount, width = Width, height = Height;
            public int sourceCameraPixelWidth, sourceCameraPixelHeight;
            public double time, editorTime;
            public float normalizedTime, animatorSpeed, cameraAspectBefore, cameraAspectAfter, cameraFovBefore, cameraFovAfter;
            public float[] projectionBefore, projectionAfter;
            public bool sourceStateRestored, animatorEnabled;
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-native-display-play-checks-v1", output, startedUtc, completedUtc, phase, error;
            public string unityVersion, graphicsApi, activeColorSpace, profileAsset, profileFixtureSha256, lutSha256;
            public string sceneBefore, sceneAfter;
            public string boundary = "Two real Play Mode frames use the existing Animator and preview controls, without manual animation evaluation. "
                + "The unchanged session renders original304 noBloom / exposure1 / candidate0. This checks animation-driven input/output changes and source restoration; "
                + "it does not establish screen presentation, live352/Bloom, an active LUT winner or original-game frame parity.";
            public string readbackConvention = "Uses the previously calibrated D3D11 ReadPixels convention: raw RGBA32F rows are physical top-down. "
                + "PNG preparation reverses those rows for Texture2D.SetPixels/EncodeToPNG storage. Encoded output receives no additional gamma operation; "
                + "PNG clamps/quantizes to RGB8 while raw RGBA32F retains the oracle values. This runner does not independently recalibrate readback orientation.";
            public string projectionContract = "Per-sample camera aspect/FOV/pixel size and projection readings describe the source before/after the unchanged session request. "
                + "The fixed 1280x720 destination may differ from Game View; these captures do not prove the source Overview aspect-ratio contract or full-body framing. "
                + "No camera repositioning or refitting is performed, and the in-request projection is not independently captured by this runner.";
            public int width = Width, height = Height, enteredPlayFrame, editorPlayModeOptions;
            public long deadlineUtcTicks, cleanupDeadlineUtcTicks;
            public double enteredPlayTime, enteredPlayEditorTime, observedSampleInterval;
            public bool editorPlayModeOptionsEnabled, enteredActualPlayMode, exitedPlayMode, disposed, sourceFilesUnchanged;
            public bool inputPixelsChanged, encodedPixelsChanged, animatorTimeAdvanced, poseChanged, passed;
            public List<FileProof> sourceFiles = new List<FileProof>();
            public List<Sample> samples = new List<Sample>();
        }

        static Report report;
        static EndfieldNativeDisplaySession session;
        static bool finishing;

        static EndfieldNativeDisplayPlayChecks()
        {
            EditorApplication.playModeStateChanged += PlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeAssemblyReload;
            EditorApplication.quitting += EditorQuitting;
            if (!string.IsNullOrEmpty(SessionState.GetString(PendingKey, ""))) EditorApplication.delayCall += Resume;
        }

        public static void Run()
        {
            if (!string.IsNullOrEmpty(SessionState.GetString(PendingKey, "")))
                throw new InvalidOperationException("A native-display Play Mode check is already pending.");
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Start the native-display Play Mode check from Edit Mode.");
            string[] args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, OutputArgument);
            if (at < 0 || at + 1 >= args.Length) throw new ArgumentException("Supply " + OutputArgument + " with a new output directory.");
            string output = Path.GetFullPath(args[at + 1]);
            if (Directory.Exists(output) || File.Exists(output)) throw new IOException("Preserve existing results: " + output);
            Directory.CreateDirectory(output);
            report = new Report { output = output, startedUtc = DateTime.UtcNow.ToString("O"),
                deadlineUtcTicks = DateTime.UtcNow.AddMinutes(5).Ticks, phase = AwaitPlay,
                unityVersion = Application.unityVersion, graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                activeColorSpace = QualitySettings.activeColorSpace.ToString(),
                editorPlayModeOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled,
                editorPlayModeOptions = (int)EditorSettings.enterPlayModeOptions };
            finishing = false;
            Persist();
            try
            {
                Need(!Application.isPlaying && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11
                    && QualitySettings.activeColorSpace == ColorSpace.Linear, "Require the actual D3D11 Linear Editor device.");
                EditorSceneManager.OpenScene(ScenePath);
                Need(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty, "Saved preview scene must initially be clean.");
                var profile = EndfieldNativeDisplayImport.Prepare(output);
                EndfieldNativeDisplayImport.VerifySaved(profile);
                Need(profile.Validate(out _), "The saved original display profile is invalid.");
                report.profileAsset = AssetDatabase.GetAssetPath(profile); report.profileFixtureSha256 = profile.fixtureSha256;
                report.lutSha256 = profile.candidates[0].lutSha256;
                report.sceneBefore = EndfieldNativeDisplayImport.Hash(ScenePath);
                RememberDirectory("Assets/EndfieldPreview");
                RememberDirectory("Assets/EndfieldDisplay");
                Need(report.sourceFiles.Count > 0 && report.sourceFiles.Any(x => x.path == ScenePath), "Incomplete saved preview resource snapshot.");
                Persist(); EnsureTick();
                EditorApplication.EnterPlaymode();
            }
            catch (Exception error) { Abort(error); }
        }

        static void Resume()
        {
            if (!LoadPending()) return;
            finishing = false; EnsureTick();
            EditorApplication.QueuePlayerLoopUpdate();
        }
        static bool LoadPending()
        {
            if (report != null) return true;
            string text = SessionState.GetString(PendingKey, "");
            if (string.IsNullOrEmpty(text)) return false;
            report = JsonUtility.FromJson<Report>(text);
            return report != null;
        }
        static void Persist()
        {
            if (report != null) SessionState.SetString(PendingKey, JsonUtility.ToJson(report));
        }
        static void EnsureTick() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
        static void Need(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); }
        static void RememberDirectory(string folder)
        {
            Need(Directory.Exists(folder), "Missing saved resource directory: " + folder);
            foreach (string path in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(x => x.Replace('\\', '/')).OrderBy(x => x, StringComparer.Ordinal))
                if (!report.sourceFiles.Any(x => x.path == path)) report.sourceFiles.Add(new FileProof { path = path, before = EndfieldNativeDisplayImport.Hash(path) });
        }

        static void PlayModeChanged(PlayModeStateChange state)
        {
            if (!LoadPending() || finishing) return;
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode) DisposeSession();
            if (state == PlayModeStateChange.EnteredPlayMode && report.phase == AwaitPlay) StartWarmup();
            if (state == PlayModeStateChange.ExitingPlayMode && report.phase != AwaitEdit)
            {
                AppendError("Play Mode ended before both natural animation samples completed.");
                report.phase = AwaitEdit; report.cleanupDeadlineUtcTicks = DateTime.UtcNow.AddSeconds(30).Ticks; Persist();
            }
            if (state == PlayModeStateChange.EnteredEditMode && report.phase != AwaitEdit)
            {
                AppendError("Returned to Edit Mode before the check completed."); report.phase = AwaitEdit; Persist();
            }
            EnsureTick();
        }
        static void StartWarmup()
        {
            report.enteredActualPlayMode = EditorApplication.isPlaying && Application.isPlaying;
            report.enteredPlayFrame = Time.frameCount; report.enteredPlayTime = Time.timeAsDouble;
            report.enteredPlayEditorTime = EditorApplication.timeSinceStartup; report.phase = Warmup; Persist();
        }

        static void Tick()
        {
            if (!LoadPending() || finishing) { EditorApplication.update -= Tick; return; }
            try
            {
                if (report.phase == AwaitEdit)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && !Application.isPlaying) { Finish(); return; }
                    if (report.cleanupDeadlineUtcTicks != 0 && DateTime.UtcNow.Ticks > report.cleanupDeadlineUtcTicks)
                    {
                        AppendError("Timed out waiting for Play Mode cleanup; exit was requested and all session GPU resources were disposed.");
                        EditorApplication.ExitPlaymode(); Finish(); return;
                    }
                    EditorApplication.QueuePlayerLoopUpdate(); return;
                }
                if (DateTime.UtcNow.Ticks > report.deadlineUtcTicks) throw new TimeoutException("Native-display Play Mode check exceeded five minutes.");
                if (EditorApplication.isCompiling || EditorApplication.isUpdating
                    || EditorApplication.isPlayingOrWillChangePlaymode != EditorApplication.isPlaying) return;
                if (report.phase == AwaitPlay)
                {
                    if (EditorApplication.isPlaying && Application.isPlaying) StartWarmup();
                    EditorApplication.QueuePlayerLoopUpdate(); return;
                }
                Need(EditorApplication.isPlaying && Application.isPlaying, "Natural animation samples require actual Play Mode.");
                if (EditorApplication.isPaused || Time.timeScale <= 0) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                if (report.phase == Warmup)
                {
                    if (Time.frameCount - report.enteredPlayFrame < 3 || Time.timeAsDouble - report.enteredPlayTime < .4)
                    { EditorApplication.QueuePlayerLoopUpdate(); return; }
                    Capture(0); report.phase = SecondSample; Persist();
                }
                else if (report.phase == SecondSample)
                {
                    if (Time.timeAsDouble - report.samples[0].time < MinimumSampleInterval
                        || Time.frameCount <= report.samples[0].frame) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                    Capture(1); ValidateSamples();
                    report.phase = AwaitEdit; report.cleanupDeadlineUtcTicks = DateTime.UtcNow.AddSeconds(30).Ticks;
                    DisposeSession(); Persist(); EditorApplication.ExitPlaymode();
                }
                else throw new InvalidDataException("Unknown persisted Play Mode check phase: " + report.phase);
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception error) { Abort(error); }
        }

        static void Capture(int index)
        {
            var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
            Need(controls != null && controls.enabled && controls.animator != null && controls.clips?.Length == 3,
                "The actual preview controls, Animator and three supplied clips must exist in Play Mode.");
            var animator = controls.animator;
            Need(animator.enabled && animator.gameObject.activeInHierarchy && animator.isInitialized
                && animator.runtimeAnimatorController != null && animator.speed > 0 && !controls.paused,
                "The existing Animator must run naturally before sampling.");
            var state = animator.GetCurrentAnimatorStateInfo(0);
            Need(float.IsFinite(state.normalizedTime) && state.fullPathHash != 0, "The existing Animator has no valid active state.");
            var clipInfo = animator.GetCurrentAnimatorClipInfo(0);
            Need(clipInfo.Length > 0 && clipInfo[0].clip != null, "The active Animator state has no supplied clip.");
            Need(controls.clips.Contains(clipInfo[0].clip), "The naturally running state must use one of the three supplied preview clips.");
            var camera = Camera.main;
            Need(camera != null, "The actual Play Mode main camera is missing.");
            float aspectBefore = camera.aspect, fovBefore = camera.fieldOfView;
            int pixelWidth = camera.pixelWidth, pixelHeight = camera.pixelHeight;
            float[] projectionBefore = MatrixValues(camera.projectionMatrix);
            var profile = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset);
            Need(profile != null && profile.Validate(out _) && profile.fixtureSha256 == report.profileFixtureSha256
                && profile.candidates[0].lutSha256 == report.lutSha256, "The saved display profile changed across Play Mode reload.");
            session ??= new EndfieldNativeDisplaySession();
            session.Render(camera, profile, 0, Width, Height);
            var sample = new Sample { name = "play" + index, utc = DateTime.UtcNow.ToString("O"),
                clip = clipInfo[0].clip.name, candidate = profile.candidates[0].label, normalizedTime = state.normalizedTime,
                animatorStateHash = state.fullPathHash, animatorSpeed = animator.speed, animatorEnabled = animator.enabled,
                frame = session.SourceFrame, time = session.SourceTime, editorTime = EditorApplication.timeSinceStartup,
                sourceCameraPixelWidth = pixelWidth, sourceCameraPixelHeight = pixelHeight,
                cameraAspectBefore = aspectBefore, cameraAspectAfter = camera.aspect,
                cameraFovBefore = fovBefore, cameraFovAfter = camera.fieldOfView,
                projectionBefore = projectionBefore, projectionAfter = MatrixValues(camera.projectionMatrix),
                sourceStateRestored = session.SourceStateRestored, sessionRenderCount = session.RenderCount,
                cameraHashBefore = session.CameraHashBefore, cameraHashAfter = session.CameraHashAfter,
                additionalDataHashBefore = session.AdditionalDataHashBefore, additionalDataHashAfter = session.AdditionalDataHashAfter,
                sessionDiagnostic = session.LastDiagnostic, poseSha256 = PoseHash(animator.transform) };
            report.samples.Add(sample); Persist();
            Need(sample.sourceStateRestored && sample.cameraHashBefore == sample.cameraHashAfter
                && sample.additionalDataHashBefore == sample.additionalDataHashAfter
                && sample.cameraAspectBefore.Equals(sample.cameraAspectAfter) && sample.cameraFovBefore.Equals(sample.cameraFovAfter)
                && sample.projectionBefore.SequenceEqual(sample.projectionAfter), "The GPU session did not restore the actual source camera.");
            sample.cameraInput = Save(session.LinearInput, sample.name + "-camera-input", false, out string cameraHash, out int badCamera);
            sample.cameraInputSha256 = cameraHash;
            sample.input = Save(session.NativeInput, sample.name + "-native-input", false, out string inputHash, out int badInput);
            sample.inputSha256 = inputHash;
            sample.encoded = Save(session.EncodedOutput, sample.name + "-encoded", true, out string encodedHash, out int badOutput);
            sample.encodedSha256 = encodedHash; sample.png = Path.Combine(report.output, sample.name + "-encoded.png");
            sample.nonfiniteComponents = badCamera + badInput + badOutput;
            Need(sample.nonfiniteComponents == 0, "A Play Mode input/output contains nonfinite components."); Persist();
        }
        static void ValidateSamples()
        {
            Need(report.samples.Count == 2, "Expected exactly two actual Play Mode samples.");
            Sample a = report.samples[0], b = report.samples[1];
            report.observedSampleInterval = b.time - a.time;
            report.inputPixelsChanged = a.inputSha256 != b.inputSha256 && a.cameraInputSha256 != b.cameraInputSha256;
            report.encodedPixelsChanged = a.encodedSha256 != b.encodedSha256;
            report.animatorTimeAdvanced = a.animatorStateHash == b.animatorStateHash && a.clip == b.clip && b.normalizedTime > a.normalizedTime;
            report.poseChanged = a.poseSha256 != b.poseSha256;
            Need(report.enteredActualPlayMode && b.frame > a.frame && report.observedSampleInterval >= MinimumSampleInterval,
                "Actual Play Mode source frame/time did not advance by at least 0.4 seconds.");
            Need(report.animatorTimeAdvanced, "The same naturally running Animator state did not advance normalizedTime.");
            Need(report.inputPixelsChanged && report.encodedPixelsChanged, "Actual animation-time camera input and encoded output must both change pixels.");
        }
        static string PoseHash(Transform root)
        {
            using (var memory = new MemoryStream())
            {
                using (var writer = new BinaryWriter(memory, System.Text.Encoding.UTF8, true))
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        writer.Write(t.name);
                        foreach (float v in new[] { t.localPosition.x, t.localPosition.y, t.localPosition.z,
                            t.localRotation.x, t.localRotation.y, t.localRotation.z, t.localRotation.w,
                            t.localScale.x, t.localScale.y, t.localScale.z }) writer.Write(v);
                    }
                return Hash(memory.ToArray());
            }
        }
        static string Save(RenderTexture target, string name, bool png, out string hash, out int nonfinite)
        {
            Need(target != null && target.IsCreated(), "The actual GPU target is unavailable.");
            var read = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
            var active = RenderTexture.active;
            try
            {
                RenderTexture.active = target; read.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); read.Apply(false, false);
                byte[] bytes = read.GetRawTextureData<byte>().ToArray(); var floats = new float[bytes.Length / 4]; Buffer.BlockCopy(bytes, 0, floats, 0, bytes.Length);
                nonfinite = floats.Count(x => !float.IsFinite(x)); hash = Hash(bytes);
                string path = Path.Combine(report.output, name + ".rgba32f"); File.WriteAllBytes(path, bytes);
                if (png && nonfinite == 0)
                {
                    var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false, true);
                    try
                    {
                        Color[] topDown = read.GetPixels(), bottomUp = new Color[topDown.Length];
                        for (int y = 0; y < target.height; y++) Array.Copy(topDown, (target.height - 1 - y) * target.width, bottomUp, y * target.width, target.width);
                        image.SetPixels(bottomUp); image.Apply(false, false); File.WriteAllBytes(Path.Combine(report.output, name + ".png"), image.EncodeToPNG());
                    }
                    finally { Object.DestroyImmediate(image); }
                }
                return path;
            }
            finally { RenderTexture.active = active; Object.DestroyImmediate(read); }
        }
        static string Hash(byte[] bytes)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }
        static float[] MatrixValues(Matrix4x4 matrix)
        {
            var values = new float[16]; for (int i = 0; i < values.Length; i++) values[i] = matrix[i]; return values;
        }

        static void AppendError(string error) { report.error = string.IsNullOrEmpty(report.error) ? error : report.error + "\n" + error; }
        static void Abort(Exception error)
        {
            if (report == null || finishing) return;
            AppendError(error.ToString()); DisposeSession();
            report.phase = AwaitEdit; report.cleanupDeadlineUtcTicks = DateTime.UtcNow.AddSeconds(30).Ticks; Persist(); EnsureTick();
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) EditorApplication.ExitPlaymode();
            else Finish();
        }
        static void DisposeSession()
        {
            try { session?.Dispose(); }
            catch (Exception error) { if (report != null) AppendError("Session cleanup: " + error); }
            finally { session = null; if (report != null) report.disposed = true; }
        }
        static void BeforeAssemblyReload() { if (LoadPending()) { DisposeSession(); Persist(); } }
        static void EditorQuitting()
        {
            if (!LoadPending() || finishing) return;
            AppendError("Editor quit before Play Mode validation completed."); DisposeSession(); Persist();
            try { WriteFinalReport(); } catch (Exception error) { Debug.LogException(error); }
        }
        static void Finish()
        {
            if (report == null || finishing) return;
            finishing = true; EditorApplication.update -= Tick; DisposeSession();
            try { WriteFinalReport(); }
            catch (Exception error) { AppendError("Final report: " + error); report.passed = false; Debug.LogException(error); }
            bool passed = report.passed; string output = report.output;
            SessionState.EraseString(PendingKey); report = null;
            Debug.Log("ENDFIELD_NATIVE_DISPLAY_PLAY " + (passed ? "PASS " : "FAIL ") + output);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
            finishing = false;
        }
        static void WriteFinalReport()
        {
            report.exitedPlayMode = !EditorApplication.isPlayingOrWillChangePlaymode && !Application.isPlaying;
            report.sceneAfter = File.Exists(ScenePath) ? EndfieldNativeDisplayImport.Hash(ScenePath) : "missing";
            foreach (var file in report.sourceFiles)
            { file.after = File.Exists(file.path) ? EndfieldNativeDisplayImport.Hash(file.path) : "missing"; file.unchanged = file.before == file.after; }
            bool noNewFiles = Directory.Exists("Assets/EndfieldPreview") && Directory.Exists("Assets/EndfieldDisplay")
                && Directory.GetFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories).Concat(Directory.GetFiles("Assets/EndfieldDisplay", "*", SearchOption.AllDirectories))
                    .Select(x => x.Replace('\\', '/')).OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(report.sourceFiles.Select(x => x.path).OrderBy(x => x, StringComparer.Ordinal));
            report.sourceFilesUnchanged = report.sourceFiles.Count > 0 && noNewFiles && report.sourceFiles.All(x => x.unchanged)
                && report.sceneBefore == report.sceneAfter;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            bool restoredScene = scene.IsValid() && scene.path == ScenePath && !scene.isDirty;
            report.passed = string.IsNullOrEmpty(report.error) && report.enteredActualPlayMode && report.exitedPlayMode && restoredScene
                && report.disposed && report.sourceFilesUnchanged && report.samples.Count == 2
                && report.samples.All(x => x.sourceStateRestored && x.nonfiniteComponents == 0)
                && report.inputPixelsChanged && report.encodedPixelsChanged && report.animatorTimeAdvanced
                && report.observedSampleInterval >= MinimumSampleInterval;
            report.phase = "complete"; report.completedUtc = DateTime.UtcNow.ToString("O");
            File.WriteAllText(Path.Combine(report.output, "native-display-play-checks.json"), JsonUtility.ToJson(report, true));
        }
    }
}
