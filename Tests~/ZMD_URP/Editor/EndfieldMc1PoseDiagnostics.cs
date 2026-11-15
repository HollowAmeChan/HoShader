using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Explicit natural-Play A/B evidence. Completion is not visual acceptance.</summary>
    [InitializeOnLoad]
    public static class EndfieldMc1PoseDiagnostics
    {
        const string Key = "HoShader.ZMD.Mc1PoseDiagnostics.v1";
        const string Cloth = "MagicaCloth.MagicaBoneCloth", Capsule = "MagicaCloth.MagicaCapsuleCollider";
        const BindingFlags Public = BindingFlags.Public | BindingFlags.Instance;
        static readonly double[] SampleTimes = { 0, .5, 1, 1.5, 2, 2.5, 3, 3.5, 4 };

        [Serializable] public sealed class FileProof { public string path, before, after; public bool unchanged; }
        [Serializable] public sealed class Pose
        {
            public string path;
            public Vector3 localPosition, localScale, worldPosition, lossyScale;
            public Quaternion localRotation, worldRotation;
        }
        [Serializable] public sealed class Bone
        {
            public string group, path;
            public int preFrame;
            public bool sameFramePrePost;
            public Vector3 preLocalPosition, postLocalPosition, preWorldPosition, postWorldPosition;
            public Quaternion preLocalRotation, postLocalRotation;
            public float preParentDistance, postParentDistance, localPositionWriteback, localRotationWritebackDegrees;
        }
        [Serializable] public sealed class Group
        {
            public string name, skipReason;
            public bool selected, verified, enabled, initSuccess, initError;
            public int teamId = -1, particles, preSamples, postSamples;
            public float maxLocalPositionWriteback, maxLocalRotationWritebackDegrees, maxParentDistanceChange;
        }
        [Serializable] public sealed class ColliderPose
        {
            public string name, path;
            public bool enabled;
            public int axis;
            public Vector3 center, worldCenter, worldAxis, lossyScale;
            public float length, startRadius, endRadius;
        }
        [Serializable] public sealed class Sample
        {
            public string png;
            public double requestedTime, actualTime;
            public float animatorNormalizedTime, deltaTime;
            public int frame, finitePixels;
            public List<Bone> bones = new List<Bone>();
            public List<Pose> roots = new List<Pose>();
            public List<ColliderPose> colliders = new List<ColliderPose>();
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-mc1-pose-diagnostics-v1", mode, output, scene, phase, error, startedUtc, completedUtc;
            public string boundary = "Controlled natural Play at requested targetFrameRate=60. Original VerifyData gates each selected group. No simulation Build/hash regeneration, bone assignment or manual Animator evaluation. Diagnostic completion is not proof of correct physics or game parity.";
            public bool diagnosticCompleted, visualAccepted, sourceFilesUnchanged, enteredPlay, exitedPlay;
            public int requestedTargetFrameRate = 60, observedFrames, preUpdates, postUpdates;
            public float minDeltaTime = float.MaxValue, maxDeltaTime, meanDeltaTime, animationSeconds;
            public double firstGameTime, observedGameSeconds, sumDeltaTime;
            public long deadlineUtcTicks;
            public EndfieldMc1ActivationChecks.Report verification;
            public List<Group> groups = new List<Group>();
            public List<Sample> samples = new List<Sample>();
            public List<FileProof> files = new List<FileProof>();
            public List<string> runtimeErrors = new List<string>();
        }
        sealed class RuntimeGroup
        {
            public Behaviour component;
            public Group report;
            public Transform[] bones;
            public Vector3[] localPositions, worldPositions;
            public Quaternion[] localRotations;
            public float[] parentDistances;
            public int preFrame = -1;
        }

        static Report pending;
        static Animator animator;
        static Camera camera;
        static RuntimeGroup[] runtime;
        static Behaviour[] capsules;
        static UnityEvent preEvent, postEvent;
        static int firstFrame, lastFrame = -1, sampleIndex;
        static float firstNormalizedTime, clipLength;
        static bool sampling, ending;

        static EndfieldMc1PoseDiagnostics()
        {
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.EnteredPlayMode) Resume();
                if (state == PlayModeStateChange.EnteredEditMode && pending?.phase == "await-edit") FinishInEdit();
            };
            AssemblyReloadEvents.beforeAssemblyReload += () => { Detach(); Persist(); };
            if (!string.IsNullOrEmpty(SessionState.GetString(Key, ""))) EditorApplication.delayCall += Resume;
        }

        public static void Run()
        {
            try
            {
                Need(Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode, "Use a separate batch Edit Mode process.");
                Need(string.IsNullOrEmpty(SessionState.GetString(Key, "")), "A pose diagnostic is already pending.");
                var args = Environment.GetCommandLineArgs();
                string mode = Arg(args, "-endfieldMc1PoseMode", "all").ToLowerInvariant();
                Need(new[] { "all", "none", "sidehair", "hat", "ribbons" }.Contains(mode), "Use all / none / sidehair / hat / ribbons mode.");
                string output = Path.GetFullPath(Arg(args, "-endfieldMc1PoseOutput"));
                Need(!Directory.Exists(output) && !File.Exists(output), "Preserve earlier outputs; use a new directory.");
                Directory.CreateDirectory(output);
                pending = new Report { mode = mode, output = output, startedUtc = DateTime.UtcNow.ToString("O"),
                    scene = Arg(args, "-endfieldMc1PoseScene", "Assets/EndfieldPreview/EndministratorPreview.unity"), phase = "await-play",
                    deadlineUtcTicks = DateTime.UtcNow.AddMinutes(3).Ticks };
                EditorSceneManager.OpenScene(pending.scene);
                animator = FindAnimator();
                foreach (var preview in animator.GetComponentsInChildren<EndfieldMc1Preview>(true))
                { preview.explicitEnable = false; preview.enabled = false; }
                pending.verification = EndfieldMc1ActivationChecks.Verify(animator.gameObject);
                pending.files.Add(new FileProof { path = pending.scene, before = Hash(pending.scene) });
                foreach (string file in Directory.GetFiles("Assets/EndfieldPreview/MC1Data", "*.asset"))
                    pending.files.Add(new FileProof { path = file, before = Hash(file) });
                Persist(); EnsureTick();
                EditorApplication.EnterPlaymode();
            }
            catch (Exception error) { Fail(error); }
        }

        static void Resume()
        {
            if (pending == null)
            {
                string saved = SessionState.GetString(Key, "");
                if (string.IsNullOrEmpty(saved)) return;
                pending = JsonUtility.FromJson<Report>(saved);
            }
            EnsureTick();
            if (EditorApplication.isPlaying && pending.phase == "await-play") Begin();
            else if (!EditorApplication.isPlayingOrWillChangePlaymode && pending.phase == "await-edit") FinishInEdit();
            else if (pending.phase == "observing" && runtime == null) Fail(new InvalidOperationException("Unexpected reload during observation."));
        }

        static void Begin()
        {
            try
            {
                animator = FindAnimator(); camera = Camera.main;
                Need(camera != null && animator.enabled && animator.runtimeAnimatorController != null, "Require the saved camera and naturally playing Animator.");
                foreach (var preview in animator.GetComponentsInChildren<EndfieldMc1Preview>(true))
                { Need(!preview.activationAttempted, "Automatic preview activation ran before the diagnostic; do not compare contaminated poses."); preview.explicitEnable = false; preview.enabled = false; }
                var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
                if (controls != null) controls.showControls = false;
                QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
                pending.verification = EndfieldMc1ActivationChecks.Verify(animator.gameObject);
                capsules = Components(Capsule);
                runtime = Components(Cloth).OrderBy(c => c.name, StringComparer.Ordinal).Select(c => {
                    var verification = pending.verification.groups.Single(g => g.name == c.name);
                    var group = new Group { name = c.name, selected = Selected(c.name), verified = verification.verified };
                    float weight = Convert.ToSingle(Get(c, "UserBlendWeight"));
                    if (!group.verified) group.skipReason = verification.verification.result;
                    else if (!pending.verification.allCollidersVerified) group.skipReason = "Original colliders did not verify.";
                    else if (!float.IsFinite(weight) || Mathf.Abs(weight - 1f) >= 1e-6f) group.skipReason = "Original UserBlendWeight is not 1.";
                    else if (!group.selected) group.skipReason = "Disabled by diagnostic mode.";
                    pending.groups.Add(group);
                    var bones = ReadBones(c);
                    return new RuntimeGroup { component = c, report = group, bones = bones,
                        localPositions = bones.Select(b => b != null ? b.localPosition : Vector3.zero).ToArray(),
                        localRotations = bones.Select(b => b != null ? b.localRotation : Quaternion.identity).ToArray(),
                        worldPositions = bones.Select(b => b != null ? b.position : Vector3.zero).ToArray(),
                        parentDistances = bones.Select(ParentDistance).ToArray() };
                }).ToArray();
                Type managerType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("MagicaCloth.MagicaPhysicsManager", false)).FirstOrDefault(t => t != null);
                Need(managerType != null, "MC1 local Manager is missing.");
                var manager = managerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)?.GetValue(null);
                preEvent = Get(manager, "OnPreUpdate") as UnityEvent; postEvent = Get(manager, "OnPostUpdate") as UnityEvent;
                Need(preEvent != null && postEvent != null, "MC1 pre/post events are unavailable.");
                preEvent.AddListener(Pre); postEvent.AddListener(Post);
                bool any = runtime.Any(g => string.IsNullOrEmpty(g.report.skipReason));
                foreach (var capsule in capsules) capsule.enabled = any;
                foreach (var group in runtime)
                { group.component.enabled = string.IsNullOrEmpty(group.report.skipReason); group.report.enabled = group.component.enabled; }
                firstFrame = Time.frameCount; lastFrame = -1; sampleIndex = 0; sampling = false;
                pending.enteredPlay = true; pending.phase = "observing"; Persist();
                Application.logMessageReceived += Log;
            }
            catch (Exception error) { Fail(error); }
        }

        static void Pre()
        {
            if (pending?.phase != "observing" || runtime == null) return;
            pending.preUpdates++;
            foreach (var group in runtime)
            {
                group.preFrame = Time.frameCount; group.report.preSamples++;
                for (int i = 0; i < group.bones.Length; i++)
                {
                    var bone = group.bones[i]; if (bone == null) continue;
                    group.localPositions[i] = bone.localPosition; group.localRotations[i] = bone.localRotation;
                    group.worldPositions[i] = bone.position; group.parentDistances[i] = ParentDistance(bone);
                }
            }
        }
        static void Post()
        {
            if (pending?.phase != "observing" || runtime == null) return;
            pending.postUpdates++;
            foreach (var group in runtime)
            {
                group.report.postSamples++;
                if (group.preFrame != Time.frameCount) continue;
                for (int i = 0; i < group.bones.Length; i++)
                {
                    var bone = group.bones[i]; if (bone == null) continue;
                    group.report.maxLocalPositionWriteback = Mathf.Max(group.report.maxLocalPositionWriteback, Vector3.Distance(group.localPositions[i], bone.localPosition));
                    group.report.maxLocalRotationWritebackDegrees = Mathf.Max(group.report.maxLocalRotationWritebackDegrees, Quaternion.Angle(group.localRotations[i], bone.localRotation));
                    group.report.maxParentDistanceChange = Mathf.Max(group.report.maxParentDistanceChange, Mathf.Abs(group.parentDistances[i] - ParentDistance(bone)));
                }
            }
        }

        static void Tick()
        {
            try
            {
                if (pending == null) return;
                Need(DateTime.UtcNow.Ticks < pending.deadlineUtcTicks, "Pose diagnostic timed out.");
                if (pending.phase != "observing" || !EditorApplication.isPlaying || runtime == null) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                if (Time.frameCount == lastFrame || Time.frameCount < firstFrame + 2) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                lastFrame = Time.frameCount;
                pending.observedFrames++; pending.sumDeltaTime += Time.deltaTime;
                pending.minDeltaTime = Mathf.Min(pending.minDeltaTime, Time.deltaTime); pending.maxDeltaTime = Mathf.Max(pending.maxDeltaTime, Time.deltaTime);
                if (!sampling)
                {
                    sampling = true; pending.firstGameTime = Time.timeAsDouble;
                    firstNormalizedTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    var clips = animator.GetCurrentAnimatorClipInfo(0);
                    clipLength = clips.Length > 0 ? clips[0].clip.length : 0;
                }
                pending.observedGameSeconds = Time.timeAsDouble - pending.firstGameTime;
                pending.animationSeconds = (animator.GetCurrentAnimatorStateInfo(0).normalizedTime - firstNormalizedTime) * clipLength;
                if (sampleIndex < SampleTimes.Length && pending.observedGameSeconds >= SampleTimes[sampleIndex])
                { Capture(SampleTimes[sampleIndex]); sampleIndex++; }
                if (sampleIndex == SampleTimes.Length) { End(); return; }
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception error) { Fail(error); }
        }

        static void Capture(double requestedTime)
        {
            var sample = new Sample { requestedTime = requestedTime, actualTime = pending.observedGameSeconds,
                animatorNormalizedTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime, frame = Time.frameCount, deltaTime = Time.deltaTime };
            var rt = new RenderTexture(960, 640, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active; float aspect = camera.aspect; Texture2D read = null, png = null;
            try
            {
                rt.Create(); camera.aspect = 1.5f;
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = rt });
                RenderTexture.active = rt; read = new Texture2D(960, 640, TextureFormat.RGBAFloat, false, true);
                read.ReadPixels(new Rect(0, 0, 960, 640), 0, 0); read.Apply();
                var pixels = read.GetPixels();
                for (int i = 0; i < pixels.Length; i++)
                { Color c = pixels[i]; if (float.IsFinite(c.r) && float.IsFinite(c.g) && float.IsFinite(c.b)) sample.finitePixels++; pixels[i] = c.gamma; }
                png = new Texture2D(960, 640, TextureFormat.RGB24, false); png.SetPixels(pixels); png.Apply();
                sample.png = Path.Combine(pending.output, "pose-" + sampleIndex.ToString("D2") + "-" + requestedTime.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ".png");
                File.WriteAllBytes(sample.png, png.EncodeToPNG());
            }
            finally { camera.aspect = aspect; RenderTexture.active = previous; if (read != null) Object.DestroyImmediate(read); if (png != null) Object.DestroyImmediate(png); rt.Release(); Object.DestroyImmediate(rt); }
            foreach (var group in runtime)
            {
                ReadStatus(group);
                for (int i = 0; i < group.bones.Length; i++)
                {
                    var bone = group.bones[i]; if (bone == null) continue;
                    bool sameFrame = group.preFrame == Time.frameCount;
                    sample.bones.Add(new Bone { group = group.report.name, path = HierarchyPath(bone), preFrame = group.preFrame,
                        sameFramePrePost = sameFrame,
                        preLocalPosition = sameFrame ? group.localPositions[i] : bone.localPosition, postLocalPosition = bone.localPosition,
                        preLocalRotation = sameFrame ? group.localRotations[i] : bone.localRotation, postLocalRotation = bone.localRotation,
                        preWorldPosition = sameFrame ? group.worldPositions[i] : bone.position, postWorldPosition = bone.position,
                        preParentDistance = sameFrame ? group.parentDistances[i] : ParentDistance(bone), postParentDistance = ParentDistance(bone),
                        localPositionWriteback = sameFrame ? Vector3.Distance(group.localPositions[i], bone.localPosition) : 0,
                        localRotationWritebackDegrees = sameFrame ? Quaternion.Angle(group.localRotations[i], bone.localRotation) : 0 });
                }
            }
            sample.roots.Add(ReadPose(animator.transform));
            if (animator.transform.parent != null) sample.roots.Add(ReadPose(animator.transform.parent));
            sample.roots.Add(ReadPose(camera.transform));
            foreach (var capsule in capsules)
            {
                var serialized = new SerializedObject(capsule); Vector3 center = serialized.FindProperty("center").vector3Value;
                int axis = serialized.FindProperty("axis").intValue;
                sample.colliders.Add(new ColliderPose { name = capsule.name, path = HierarchyPath(capsule.transform), enabled = capsule.enabled,
                    center = center, worldCenter = capsule.transform.TransformPoint(center), axis = axis,
                    worldAxis = capsule.transform.TransformDirection(axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward).normalized,
                    lossyScale = capsule.transform.lossyScale, length = serialized.FindProperty("length").floatValue,
                    startRadius = serialized.FindProperty("startRadius").floatValue, endRadius = serialized.FindProperty("endRadius").floatValue });
            }
            pending.samples.Add(sample); Persist();
        }

        static void ReadStatus(RuntimeGroup group)
        {
            object status = Get(group.component, "Status");
            group.report.initSuccess = Convert.ToBoolean(Get(status, "IsInitSuccess"));
            group.report.initError = Convert.ToBoolean(Get(status, "IsInitError"));
            group.report.teamId = Convert.ToInt32(Get(group.component, "TeamId"));
            group.report.particles = Convert.ToInt32(Get(Get(group.component, "ParticleChunk"), "dataLength"));
        }
        static bool Selected(string name) => pending.mode == "all" || pending.mode == "sidehair" && name == "MC_Endminf_SideHair"
            || pending.mode == "hat" && name == "MC_Endminf_Hat" || pending.mode == "ribbons" && (name == "MC_Endminf_Ribbon" || name == "MC_Endminf_Ribbon2");
        static void End()
        {
            if (ending) return; ending = true;
            Detach(); Application.logMessageReceived -= Log;
            if (runtime != null) foreach (var group in runtime) if (group.component != null) group.component.enabled = false;
            if (capsules != null) foreach (var capsule in capsules) if (capsule != null) capsule.enabled = false;
            pending.meanDeltaTime = pending.observedFrames > 0 ? (float)(pending.sumDeltaTime / pending.observedFrames) : 0;
            pending.phase = "await-edit"; Persist(); EditorApplication.ExitPlaymode();
        }
        static void FinishInEdit()
        {
            try
            {
                pending.exitedPlay = true;
                foreach (var file in pending.files) { file.after = Hash(file.path); file.unchanged = file.before == file.after; }
                pending.sourceFilesUnchanged = pending.files.All(f => f.unchanged);
                pending.diagnosticCompleted = string.IsNullOrEmpty(pending.error) && pending.sourceFilesUnchanged && pending.samples.Count == SampleTimes.Length
                    && pending.samples.All(s => s.finitePixels == 960 * 640) && pending.animationSeconds >= 3.9f;
                pending.phase = "complete"; pending.completedUtc = DateTime.UtcNow.ToString("O");
                File.WriteAllText(Path.Combine(pending.output, "mc1-pose-diagnostics.json"), JsonUtility.ToJson(pending, true));
                EditorSceneManager.OpenScene(pending.scene);
            }
            catch (Exception error) { pending.error += "\n" + error; pending.diagnosticCompleted = false; File.WriteAllText(Path.Combine(pending.output, "mc1-pose-diagnostics.json"), JsonUtility.ToJson(pending, true)); }
            finally { EditorApplication.update -= Tick; SessionState.EraseString(Key); if (Application.isBatchMode) EditorApplication.Exit(pending.diagnosticCompleted ? 0 : 1); }
        }
        static void Fail(Exception error)
        {
            Debug.LogException(error);
            if (pending == null) { if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            pending.error = (pending.error ?? "") + "\n" + error;
            if (EditorApplication.isPlayingOrWillChangePlaymode) End();
            else { pending.phase = "await-edit"; FinishInEdit(); }
        }
        static void Log(string message, string stack, LogType type) { if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && pending.runtimeErrors.Count < 30) pending.runtimeErrors.Add(type + ": " + message); }
        static Transform[] ReadBones(Behaviour component) { var property = new SerializedObject(component).FindProperty("useTransformList"); return Enumerable.Range(0, property.arraySize).Select(i => property.GetArrayElementAtIndex(i).objectReferenceValue as Transform).ToArray(); }
        static Behaviour[] Components(string type) => animator.GetComponentsInChildren<Behaviour>(true).Where(c => c != null && c.GetType().FullName == type).ToArray();
        static Animator FindAnimator() { var found = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(a => a.gameObject.scene.path == pending.scene && a.GetComponentsInChildren<Behaviour>(true).Count(c => c != null && c.GetType().FullName == Cloth) == 5).ToArray(); Need(found.Length == 1, "Require one saved Animator with the five imported MC1 groups."); return found[0]; }
        static Pose ReadPose(Transform transform) => new Pose { path = HierarchyPath(transform), localPosition = transform.localPosition, localRotation = transform.localRotation, localScale = transform.localScale, worldPosition = transform.position, worldRotation = transform.rotation, lossyScale = transform.lossyScale };
        static float ParentDistance(Transform transform) => transform != null && transform.parent != null ? Vector3.Distance(transform.position, transform.parent.position) : 0;
        static string HierarchyPath(Transform transform) => transform.parent == null ? transform.name : HierarchyPath(transform.parent) + "/" + transform.name;
        static object Get(object value, string name) { Need(value != null, "Null MC1 object for " + name); var type = value.GetType(); var property = type.GetProperty(name, Public); if (property != null) return property.GetValue(value); var field = type.GetField(name, Public); if (field != null) return field.GetValue(value); throw new MissingMemberException(type.FullName, name); }
        static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }
        static string Arg(string[] args, string key, string fallback = null) { int i = Array.IndexOf(args, key); if (i >= 0 && i + 1 < args.Length) return args[i + 1]; if (fallback != null) return fallback; throw new ArgumentException("Supply " + key); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static void EnsureTick() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
        static void Persist() { if (pending != null) SessionState.SetString(Key, JsonUtility.ToJson(pending)); }
        static void Detach() { preEvent?.RemoveListener(Pre); postEvent?.RemoveListener(Post); preEvent = postEvent = null; }
    }
}
