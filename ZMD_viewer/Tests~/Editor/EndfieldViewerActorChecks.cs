using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Opt-in natural PlayerLoop and camera checks in the one saved scene.</summary>
    [InitializeOnLoad]
    public static class EndfieldViewerActorChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Output = "TestResults/ViewerActors";
        const string Key = "HoShader.ZMD.Viewer.ActorChecks.";
        static readonly Dictionary<string, int> ExpectedMotionCounts = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "chr_0003_endminf", 24 }, { "chr_0011_seraph", 24 },
            { "chr_0015_lifeng", 7 }, { "chr_0016_laevat", 23 }, { "chr_0017_yvonne", 26 }, { "chr_0004_pelica", 19 },
            { "chr_0025_ardelia", 18 }, { "chr_0013_aglina", 20 }, { "chr_0009_azrila", 19 },
            { "chr_0028_wulfa", 20 }, { "chr_0019_karin", 20 }, { "chr_0032_lizhiyan", 20 }
        };

        [Serializable] sealed class MotionProof
        {
            public string id, error;
            public bool played, stateMatched = true, finite = true, progressed, poseChanged, skinChanged, cameraIsolated = true, passed;
            public int frames, samples, bones, skins, vertices;
            public List<int> geometryFrames = new List<int>();
            public float seconds, startNormalizedTime, endNormalizedTime, maximumBoneTravel, maximumBoneAngle, maximumVertexTravel, largestBounds;
        }
        [Serializable] sealed class ActorProof
        {
            public string characterId, controller, avatar;
            public bool available, avatarValid, cameraIsolated;
            public int cameraInstanceId, publishedMotions;
            public bool motionChecksSkipped;
            public bool transparentHairStatesValid = true;
            public int transparentHairMaterialCount;
            public EndfieldViewerActorPlayerProbe.ImageProof image;
            public List<MotionProof> motions = new List<MotionProof>();
        }
        [Serializable] sealed class ReturnProof
        {
            public string characterId, expectedMotion, actualMotion;
            public float expectedTime, actualTime, timeError, expectedSpeed, actualSpeed, cameraPositionError, cameraAngleError;
            public bool expectedPaused, actualPaused, expectedLoop, actualLoop, featureRetained, cameraRetained, passed;
        }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-viewer-natural-animator-check-v1", utc, unity, api, project, error, motionCheckCharacterId;
            public string execution = "Editor Play Mode, natural PlayerLoop and Animator graph, plus a Universal single-camera render request for each actor. No SampleAnimation or manual Animator.Update.";
            public string boundary = "Controller, pose, skin, camera isolation, actor state retention and visible material preview. Original feature parity and Windows Player delivery have separate checks.";
            public bool passed, sceneUnchanged, characterPickerPresent, characterPickerSwitched, returnedPausedTimeStable, returnedPlayingTimeAdvanced;
            public int characterCount, initialSelection, observedFrames;
            public List<ActorProof> actors = new List<ActorProof>();
            public List<ReturnProof> returns = new List<ReturnProof>();
            public List<string> errors = new List<string>();
        }

        static Report report;
        static IEnumerator routine;
        static EndfieldViewerController viewer;
        static string motionCheckCharacterId;
        static int lastFrame = -1;
        static bool logAttached;

        static EndfieldViewerActorChecks()
        {
            if (SessionState.GetBool(Key + "Pending", false) || SessionState.GetBool(Key + "Finishing", false)) Attach();
        }

        [MenuItem("HoShader/Endfield Viewer/Validate natural multi-actor playback")]
        public static void Run() => Begin(null);

        [MenuItem("HoShader/Endfield Viewer/Validate Ardelia natural playback")]
        public static void RunArdelia() => Begin("chr_0025_ardelia");

        [MenuItem("HoShader/Endfield Viewer/Validate Gilberta natural playback")]
        public static void RunGilberta() => Begin("chr_0013_aglina");

        [MenuItem("HoShader/Endfield Viewer/Validate Ember natural playback")]
        public static void RunEmber() => Begin("chr_0009_azrila");

        [MenuItem("HoShader/Endfield Viewer/Validate Rossi natural playback")]
        public static void RunRossi() => Begin("chr_0028_wulfa");

        [MenuItem("HoShader/Endfield Viewer/Validate Akekuri natural playback")]
        public static void RunAkekuri() => Begin("chr_0019_karin");

        [MenuItem("HoShader/Endfield Viewer/Validate Jue natural playback")]
        public static void RunJue() => Begin("chr_0032_lizhiyan");

        static void Begin(string onlyCharacterId)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start actor validation from saved Edit Mode.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save scene edits before actor validation.");
            if (!File.Exists(ScenePath)) throw new FileNotFoundException("The one original preview scene is absent.", ScenePath);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetString(Key + "SceneHash", Hash(ScenePath));
            SessionState.SetBool(Key + "Batch", Application.isBatchMode);
            SessionState.SetBool(Key + "Entered", false);
            SessionState.SetBool(Key + "Finishing", false);
            SessionState.SetBool(Key + "Pending", true);
            SessionState.SetFloat(Key + "Deadline", (float)EditorApplication.timeSinceStartup + 480f);
            SessionState.SetString(Key + "MotionCharacterId", onlyCharacterId ?? string.Empty);
            report = null; routine = null; lastFrame = -1;
            motionCheckCharacterId = onlyCharacterId;
            Attach();
            EditorApplication.EnterPlaymode();
        }

        static void Attach() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }

        static void Tick()
        {
            if (SessionState.GetBool(Key + "Finishing", false))
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                SessionState.SetBool(Key + "Finishing", false);
                EditorApplication.update -= Tick;
                if (SessionState.GetBool(Key + "Batch", false)) EditorApplication.Exit(SessionState.GetInt(Key + "Exit", 1));
                return;
            }
            if (!SessionState.GetBool(Key + "Pending", false)) { EditorApplication.update -= Tick; return; }
            if (EditorApplication.timeSinceStartup > SessionState.GetFloat(Key + "Deadline", 0))
            { Finish(new TimeoutException("Natural multi-actor playback exceeded 480 seconds.")); return; }
            if (!EditorApplication.isPlaying)
            {
                if (SessionState.GetBool(Key + "Entered", false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                    Finish(new InvalidOperationException("Play Mode ended before actor validation completed."));
                return;
            }
            SessionState.SetBool(Key + "Entered", true);
            if (report == null)
            {
                motionCheckCharacterId = SessionState.GetString(Key + "MotionCharacterId", string.Empty);
                report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                    api = SystemInfo.graphicsDeviceType.ToString(), project = Path.GetFullPath(".") };
                Application.logMessageReceived += OnLog; logAttached = true;
                routine = Check();
            }
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount; report.observedFrames++;
            try { if (!routine.MoveNext()) Finish(null); }
            catch (Exception error) { Finish(error); }
        }

        static IEnumerator Check()
        {
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            for (int i = 0; i < 10; i++) yield return null;
            Need(report.api == "Direct3D11", "Use the saved D3D11 graphics contract.");
            viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
            Need(viewer != null && viewer.enabled && viewer.characters != null, "Saved viewer missing.");
            report.characterCount = viewer.characters.Length; report.initialSelection = viewer.selectedCharacter;
            report.motionCheckCharacterId = motionCheckCharacterId ?? "";
            Need(string.IsNullOrEmpty(motionCheckCharacterId)
                || viewer.characters.Any(actor => actor?.definition?.characterId == motionCheckCharacterId),
                "Requested motion-check actor is not registered: " + motionCheckCharacterId);
            string[] savedCharacterIds = viewer.characters.Select(c => c?.definition?.characterId).OrderBy(id => id).ToArray();
            bool savedRosterValid = savedCharacterIds.All(ExpectedMotionCounts.ContainsKey)
                && savedCharacterIds.Distinct(StringComparer.Ordinal).Count() == savedCharacterIds.Length
                && (string.IsNullOrEmpty(motionCheckCharacterId)
                    ? savedCharacterIds.SequenceEqual(ExpectedMotionCounts.Keys.OrderBy(id => id))
                    : savedCharacterIds.Contains(motionCheckCharacterId, StringComparer.Ordinal));
            Need(savedRosterValid, "Saved actor IDs differ from the expected registered actor roster.");
            Need(viewer.characters.All(c => c != null && c.IsAvailable), "A registered actor has an incomplete camera/feature contract.");
            Need(viewer.characters.Select(c => c.controls.previewCamera).Distinct().Count() == viewer.characters.Length, "Actors share a character-specific camera.");
            var picker = viewer.document?.rootVisualElement?.Q<DropdownField>("character-picker");
            report.characterPickerPresent = picker != null && picker.choices.Count == viewer.characters.Length;
            Need(report.characterPickerPresent, "Multi-actor runtime selector is absent or incomplete.");
            int viaUi = (viewer.selectedCharacter + 1) % viewer.characters.Length;
            picker.value = viewer.characters[viaUi].definition.displayName;
            yield return null;
            report.characterPickerSwitched = viewer.selectedCharacter == viaUi;
            Need(report.characterPickerSwitched, "Runtime character selector did not switch the actor.");

            for (int actorIndex = 0; actorIndex < viewer.characters.Length; actorIndex++)
            {
                Need(viewer.SelectCharacter(actorIndex), "Registered actor switch failed: " + actorIndex);
                for (int i = 0; i < 3; i++) yield return null;
                var actor = viewer.Character;
                var proof = new ActorProof { characterId = actor.definition.characterId,
                    available = actor.IsAvailable, controller = actor.animator.runtimeAnimatorController != null ? actor.animator.runtimeAnimatorController.name : "",
                    avatar = actor.animator.avatar != null ? actor.animator.avatar.name : "",
                    avatarValid = actor.animator.avatar != null && actor.animator.avatar.isValid,
                    cameraInstanceId = actor.controls.previewCamera.GetInstanceID(), cameraIsolated = CameraIsolation(actorIndex),
                    publishedMotions = actor.definition.motions.Count(m => m != null && m.IsPlayable) };
                bool evaluateMotions = string.IsNullOrEmpty(motionCheckCharacterId)
                    || proof.characterId == motionCheckCharacterId;
                proof.motionChecksSkipped = !evaluateMotions;
                report.actors.Add(proof);
                Need(ExpectedMotionCounts.TryGetValue(proof.characterId, out int expectedMotions)
                    && (proof.motionChecksSkipped || proof.publishedMotions == expectedMotions),
                    "Published motion count is incomplete for " + proof.characterId + ".");
                Need(proof.avatarValid && !string.IsNullOrEmpty(proof.controller), "Playable Animator avatar/controller missing: " + proof.characterId);
                var transparentHair = actor.root.GetComponentsInChildren<Renderer>(true)
                    .SelectMany(renderer => renderer.sharedMaterials ?? Array.Empty<Material>())
                    .Where(material => material != null && material.HasProperty("_MaterialType")
                        && Mathf.Abs(material.GetFloat("_MaterialType") - 3) < .1f
                        && material.HasProperty("_Surface") && material.GetFloat("_Surface") > .5f)
                    .Distinct().ToArray();
                proof.transparentHairMaterialCount = transparentHair.Length;
                bool sourceStateValidated = new[] { "chr_0004_pelica", "chr_0015_lifeng", "chr_0025_ardelia",
                    "chr_0013_aglina", "chr_0009_azrila", "chr_0028_wulfa", "chr_0019_karin",
                    "chr_0032_lizhiyan" }
                    .Contains(proof.characterId, StringComparer.Ordinal);
                proof.transparentHairStatesValid = !sourceStateValidated || transparentHair.All(material =>
                {
                    float depthWrite = material.GetFloat("_ZWrite");
                    return material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")
                        && (Mathf.Approximately(depthWrite, 0f) || Mathf.Approximately(depthWrite, 1f))
                        && material.rawRenderQueue >= (int)RenderQueue.Transparent;
                });
                Need(proof.transparentHairStatesValid, "Source HairT blend, surface and depth state was not applied: " + proof.characterId);
                using (var sample = new GeometrySampler(actor.animator.transform))
                {
                    for (int motionIndex = 0; motionIndex < actor.definition.motions.Length; motionIndex++)
                    {
                        var motion = actor.definition.motions[motionIndex];
                        if (!evaluateMotions || motion == null || !motion.IsPlayable) continue;
                        var motionProof = new MotionProof { id = motion.id };
                        proof.motions.Add(motionProof);
                        motionProof.played = viewer.PlayMotion(motionIndex);
                        if (!motionProof.played) { motionProof.error = "Published motion has no executable Animator state."; continue; }
                        viewer.SetSpeed(1f);
                        yield return null;
                        sample.Begin(motionProof);
                        var inactiveCamera = new CameraPose(viewer.characters[(actorIndex + 1) % viewer.characters.Length].controls.previewCamera);
                        float start = Time.unscaledTime;
                        int frame = Time.frameCount;
                        bool directPlayback = actor.controls.UsesDirectTransformPlayback;
                        motionProof.startNormalizedTime = directPlayback
                            ? actor.controls.DirectNormalizedTime
                            : actor.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        float window = Mathf.Min(.45f, motion.clip.length * .3f);
                        while (Time.unscaledTime - start < window || Time.frameCount - frame < 6)
                        {
                            yield return null;
                            if (!directPlayback)
                                motionProof.stateMatched &= actor.animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer." + motion.clip.name);
                            motionProof.cameraIsolated &= CameraIsolation(actorIndex) && inactiveCamera.Matches(.00001f, .0001f);
                            if ((Time.frameCount - frame) % 3 == 0) sample.Observe(motionProof);
                        }
                        sample.Observe(motionProof);
                        motionProof.frames = Time.frameCount - frame; motionProof.seconds = Time.unscaledTime - start;
                        motionProof.endNormalizedTime = directPlayback
                            ? actor.controls.DirectNormalizedTime
                            : actor.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        motionProof.progressed = directPlayback
                            ? actor.controls.DirectNormalizedTime > motionProof.startNormalizedTime + .0001f
                            : motionProof.endNormalizedTime - motionProof.startNormalizedTime > .0001f;
                        motionProof.poseChanged = motionProof.maximumBoneTravel > .000001f || motionProof.maximumBoneAngle > .001f;
                        motionProof.skinChanged = motionProof.maximumVertexTravel > .000001f;
                        motionProof.passed = motionProof.played && motionProof.stateMatched && motionProof.progressed && motionProof.finite
                            && motionProof.poseChanged && motionProof.skinChanged && motionProof.cameraIsolated && motionProof.samples >= 3;
                        if (!motionProof.passed) motionProof.error = "Continuous graph/state, finite moving pose/skin, or isolated camera invariant failed.";
                        Debug.Log("ZMD_VIEWER_NATURAL_MOTION " + proof.characterId + " " + motion.id + " passed=" + motionProof.passed);
                    }
                }

                Need(viewer.PlayMotion(0), "Rendered actor has no default playable motion: " + proof.characterId);
                viewer.Seek(.37f);
                viewer.SetPaused(true);
                for (int i = 0; i < 4; i++) yield return null;
                proof.image = RenderActor(actor, proof.characterId);
                Need(proof.image.passed, "Actor render or material check failed: " + proof.characterId);
            }

            int retainedFirstIndex = string.IsNullOrEmpty(motionCheckCharacterId)
                ? 0 : Array.FindIndex(viewer.characters, actor => actor?.definition?.characterId == motionCheckCharacterId);
            int retainedSecondIndex = (retainedFirstIndex + 1) % viewer.characters.Length;
            Need(viewer.SelectCharacter(retainedFirstIndex), "State-retention setup failed.");
            Need(viewer.PlayMotion(0), "State-retention motion missing.");
            viewer.SetSpeed(.75f); viewer.loop = !viewer.Motion.loop; viewer.Seek(.237f); viewer.SetPaused(true);
            viewer.Controls.SetView(2); viewer.SetFeature("AO", false);
            for (int i = 0; i < 3; i++) yield return null;
            var first = new Retained(viewer);
            Need(viewer.SelectCharacter(retainedSecondIndex), "State-retention second actor failed.");
            int longest = Array.FindIndex(viewer.Character.definition.motions, m => m != null && m.IsPlayable
                && m.clip.length == viewer.Character.definition.motions.Where(v => v != null && v.IsPlayable).Max(v => v.clip.length));
            Need(viewer.PlayMotion(longest), "Second state-retention motion missing.");
            viewer.SetSpeed(1.25f); viewer.loop = !viewer.Motion.loop; viewer.Seek(.319f); viewer.SetPaused(false);
            viewer.Controls.SetView(1); viewer.SetFeature("AO", true);
            for (int i = 0; i < 3; i++) yield return null;
            var second = new Retained(viewer);
            Need(viewer.SelectCharacter(retainedFirstIndex), "Paused actor return failed.");
            report.returns.Add(first.Compare(viewer));
            float pausedTime = viewer.NormalizedTime;
            for (int i = 0; i < 8; i++) yield return null;
            report.returnedPausedTimeStable = viewer.Controls.paused && Mathf.Abs(viewer.NormalizedTime - pausedTime) < .0002f;
            Need(viewer.SelectCharacter(retainedSecondIndex), "Playing actor return failed.");
            report.returns.Add(second.Compare(viewer));
            float playingTime = viewer.NormalizedTime;
            for (int i = 0; i < 8; i++) yield return null;
            report.returnedPlayingTimeAdvanced = !viewer.Controls.paused && viewer.NormalizedTime > playingTime + .0001f;
            Need(report.actors.All(a => a.cameraIsolated
                && (a.motionChecksSkipped || (a.motions.Count == a.publishedMotions && a.motions.All(m => m.passed)))),
                "One or more published motions failed natural Animator evaluation.");
            Need(report.returns.All(r => r.passed) && report.returnedPausedTimeStable && report.returnedPlayingTimeAdvanced,
                "Per-actor motion/time/pause/speed/loop/camera/feature state was not retained.");
        }

        static EndfieldViewerActorPlayerProbe.ImageProof RenderActor(EndfieldViewerCharacter actor, string characterId)
        {
            Directory.CreateDirectory(Output);
            var target = new RenderTexture(1280, 768, 24, RenderTextureFormat.ARGB32);
            try
            {
                target.Create();
                RenderPipeline.SubmitRenderRequest(actor.controls.previewCamera,
                    new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var image = EndfieldViewerActorPlayerProbe.InspectImage(actor, target, Output, characterId + ".png");
                image.naturalRenderFrame = Time.frameCount;
                return image;
            }
            finally
            {
                target.Release();
                Object.Destroy(target);
            }
        }

        static bool CameraIsolation(int selected) => viewer.characters.Select((actor, index) => new { actor, index })
            .All(item => item.actor.root.activeSelf == (item.index == selected)
                && item.actor.controls.enabled == (item.index == selected)
                && item.actor.controls.previewCamera.enabled == (item.index == selected)
                && (item.actor.materialPreviewOnly ? item.actor.IsAvailable : item.actor.HasCameraContract));

        sealed class CameraPose
        {
            public readonly Camera camera;
            readonly Vector3 position;
            readonly Quaternion rotation;
            readonly float fov, near, far;
            public CameraPose(Camera camera) { this.camera = camera; position = camera.transform.position; rotation = camera.transform.rotation;
                fov = camera.fieldOfView; near = camera.nearClipPlane; far = camera.farClipPlane; }
            public float PositionError => Vector3.Distance(position, camera.transform.position);
            public float AngleError => Quaternion.Angle(rotation, camera.transform.rotation);
            public bool Matches(float linear, float angular) => PositionError <= linear && AngleError <= angular
                && Mathf.Abs(fov - camera.fieldOfView) <= angular && Mathf.Abs(near - camera.nearClipPlane) <= linear && Mathf.Abs(far - camera.farClipPlane) <= linear;
        }

        sealed class Retained
        {
            readonly string id, character;
            readonly float time, speed;
            readonly bool paused, loop, ao, hasAo;
            readonly CameraPose camera;
            public Retained(EndfieldViewerController current) { id = current.Motion.id; character = current.Character.definition.characterId;
                time = current.NormalizedTime; speed = current.Controls.playbackSpeed; paused = current.Controls.paused; loop = current.loop;
                camera = new CameraPose(current.Controls.previewCamera);
                var aoComponent = camera.camera.GetComponent<EndfieldGroundContactOcclusion>();
                hasAo = aoComponent != null; ao = aoComponent != null && aoComponent.visualEnabled; }
            public ReturnProof Compare(EndfieldViewerController current)
            {
                var proof = new ReturnProof { characterId = character, expectedMotion = id, actualMotion = current.Motion.id,
                    expectedTime = time, actualTime = current.NormalizedTime, expectedSpeed = speed, actualSpeed = current.Controls.playbackSpeed,
                    expectedPaused = paused, actualPaused = current.Controls.paused, expectedLoop = loop, actualLoop = current.loop,
                    cameraPositionError = camera.PositionError, cameraAngleError = camera.AngleError,
                    cameraRetained = camera.camera == current.Controls.previewCamera && camera.Matches(.00001f, .001f),
                    featureRetained = hasAo
                        ? current.Controls.previewCamera.GetComponent<EndfieldGroundContactOcclusion>() != null
                            && ao == current.Controls.previewCamera.GetComponent<EndfieldGroundContactOcclusion>().visualEnabled
                        : current.Controls.previewCamera.GetComponent<EndfieldGroundContactOcclusion>() == null };
                proof.timeError = Mathf.Abs(proof.expectedTime - proof.actualTime);
                proof.passed = proof.characterId == current.Character.definition.characterId && proof.expectedMotion == proof.actualMotion
                    && proof.timeError <= .0002f && Mathf.Abs(speed - proof.actualSpeed) < .00001f && paused == proof.actualPaused
                    && loop == proof.actualLoop && proof.cameraRetained && proof.featureRetained;
                return proof;
            }
        }

        sealed class GeometrySampler : IDisposable
        {
            readonly Transform[] bones;
            readonly SkinnedMeshRenderer[] skins;
            readonly Mesh baked = new Mesh();
            Vector3[] positions;
            Quaternion[] rotations;
            Vector3[][] vertices;
            public GeometrySampler(Transform root) { bones = root.GetComponentsInChildren<Transform>(true);
                skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.sharedMesh != null).ToArray();
                Need(bones.Length > 1 && skins.Length > 0, "No animated skinned actor geometry."); }
            public void Begin(MotionProof proof) { positions = bones.Select(b => b.position).ToArray(); rotations = bones.Select(b => b.rotation).ToArray();
                vertices = new Vector3[skins.Length][]; proof.bones = bones.Length; proof.skins = skins.Length;
                proof.vertices = skins.Sum(s => s.sharedMesh.vertexCount); Observe(proof); }
            public void Observe(MotionProof proof)
            {
                if (proof.geometryFrames.Count > 0 && proof.geometryFrames[proof.geometryFrames.Count - 1] == Time.frameCount) return;
                proof.geometryFrames.Add(Time.frameCount);
                proof.samples++;
                for (int i = 0; i < bones.Length; i++)
                {
                    proof.finite &= Finite(bones[i].position) && Finite(bones[i].localScale) && Finite(bones[i].rotation);
                    proof.maximumBoneTravel = Mathf.Max(proof.maximumBoneTravel, Vector3.Distance(positions[i], bones[i].position));
                    proof.maximumBoneAngle = Mathf.Max(proof.maximumBoneAngle, Quaternion.Angle(rotations[i], bones[i].rotation));
                }
                var bounds = new Bounds(); bool first = true;
                for (int s = 0; s < skins.Length; s++)
                {
                    baked.Clear(); skins[s].BakeMesh(baked); var points = baked.vertices;
                    if (vertices[s] == null) vertices[s] = new Vector3[points.Length];
                    Need(points.Length == vertices[s].Length && points.Length > 0, "Evaluated skinned vertex count changed.");
                    for (int v = 0; v < points.Length; v++)
                    {
                        Vector3 point = skins[s].transform.TransformPoint(points[v]); proof.finite &= Finite(point);
                        if (proof.samples == 1) vertices[s][v] = point;
                        else proof.maximumVertexTravel = Mathf.Max(proof.maximumVertexTravel, Vector3.Distance(vertices[s][v], point));
                        if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
                    }
                }
                proof.largestBounds = Mathf.Max(proof.largestBounds, bounds.size.magnitude);
                proof.finite &= bounds.size.y > .2f && bounds.size.y < 5f && bounds.size.magnitude < 20f;
            }
            public void Dispose() { Object.DestroyImmediate(baked); }
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        static bool Finite(Quaternion value) => Finite(value.x) && Finite(value.y) && Finite(value.z) && Finite(value.w);
        static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static string Hash(string path) { using var sha = SHA256.Create(); using var stream = File.OpenRead(path); return BitConverter.ToString(sha.ComputeHash(stream)); }
        static void OnLog(string text, string stack, LogType type) { if (report != null && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)) report.errors.Add(type + ": " + text); }

        static void Finish(Exception error)
        {
            if (report == null) report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion, project = Path.GetFullPath(".") };
            if (error != null) report.error = error.ToString();
            if (logAttached) Application.logMessageReceived -= OnLog;
            logAttached = false;
            report.sceneUnchanged = File.Exists(ScenePath) && Hash(ScenePath) == SessionState.GetString(Key + "SceneHash", "");
            report.passed = string.IsNullOrEmpty(report.error) && report.errors.Count == 0 && report.sceneUnchanged;
            Directory.CreateDirectory(Output); File.WriteAllText(Output + "/natural-animator.json", JsonUtility.ToJson(report, true));
            SessionState.SetBool(Key + "Pending", false); SessionState.SetBool(Key + "Finishing", true);
            SessionState.SetInt(Key + "Exit", report.passed ? 0 : 1);
            Debug.Log("ZMD_VIEWER_ACTOR_CHECK_FINISHED passed=" + report.passed + " report=" + Output + "/natural-animator.json");
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }
    }
}
