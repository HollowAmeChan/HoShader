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
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>
    /// Explicit local MC1 validation and a natural PlayerLoop observation. Merely
    /// importing this editor file never enables a cloth or starts a test.
    /// </summary>
    [InitializeOnLoad]
    public static class EndfieldMc1ActivationChecks
    {
        const string PendingKey = "HoShader.ZMD.Mc1Activation.Pending.v1";
        const string ClothType = "MagicaCloth.MagicaBoneCloth";
        const string ColliderType = "MagicaCloth.MagicaCapsuleCollider";
        const BindingFlags Public = BindingFlags.Public | BindingFlags.Instance;
        static readonly string[] ExpectedGroups = { "MC_Endminf_Hat", "MC_Endminf_Coat", "MC_Endminf_SideHair", "MC_Endminf_Ribbon2", "MC_Endminf_Ribbon" };

        [Serializable] public sealed class VerifyResult
        {
            public string key, type, result, message, error;
            public int code;
            public bool passed;
        }
        [Serializable] public sealed class HashValue
        {
            public string key, path;
            public long before, after;
            public bool unchanged;
        }
        [Serializable] public sealed class FileProof
        {
            public string path, before, after;
            public bool unchanged;
        }
        [Serializable] public sealed class Group
        {
            public string name, path, error;
            public VerifyResult verification;
            public List<VerifyResult> dependencies = new List<VerifyResult>();
            public int transformCount, nullTransformCount, teamId = -1, particleStart, particleCount, movableParticles, postSamples;
            public bool verified, enabled, initStarted, initComplete, initSuccess, initError, active, calculating, allFinite = true;
            public bool simulationObserved, physicalOffsetObserved, physicalOffsetChanged, localBoneWritebackObserved, passed;
            public float previewUserBlendWeight, maxPhysicalOffset, maxPhysicalOffsetChange, maxLocalPositionWriteback, maxLocalRotationWritebackDegrees;
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-mc1-activation-checks-v1";
            public string startedUtc, completedUtc, scene, subject, output, phase, error, managerType;
            public string boundary = "Original MC1 serialized data, independently verified before explicit enable. No Build, CreateVerifyData, hash/version regeneration, manual solver call, manual animation evaluation or bone assignment. Local MC1 is not the game's HG runtime.";
            public string gameExtensions = "Original userPhysicsBlendWeight=1, syncBlendWeightToPoseBlendWeight=true, userCloseThreshold=0.001 are retained by the import manifest. This preview requires local UserBlendWeight=1 and applies no poseBlend override; HG synchronization and close-threshold behavior are not reproduced or asserted equivalent.";
            public bool allFiveGroupsVerified, allFiveGroupsEnabled, allCollidersVerified, availableGroupsEnabled, managerDelayed;
            public bool enteredPlay, exitedPlay, hashesUnchanged, sourceFilesUnchanged, componentsRestoredDisabled;
            public bool animatorEnabled, animatorAdvanced, solverExecuted, availableGroupsSimulationPassed, passed;
            public int preUpdates, postUpdates, animatorState, animatorTransitions, enabledGroups, skippedGroups;
            public float animatorNormalizedTime, animatorSpeed;
            public double firstGameTime, observedGameSeconds, naturalAnimationSeconds;
            public long deadlineUtcTicks;
            public List<Group> groups = new List<Group>();
            public List<VerifyResult> colliders = new List<VerifyResult>();
            public List<HashValue> hashes = new List<HashValue>();
            public List<FileProof> files = new List<FileProof>();
        }

        sealed class GroupRuntime
        {
            public Behaviour component;
            public Group report;
            public Transform[] bones;
            public int[] particleToBone;
            public Vector3[] prePositions;
            public Quaternion[] preRotations;
            public readonly Dictionary<int, Vector3> previousOffsets = new Dictionary<int, Vector3>();
        }
        static Report pending;
        static Animator animator;
        static object manager;
        static UnityEvent preEvent, postEvent;
        static GroupRuntime[] runtime;
        static int preFrame = -1, priorAnimatorState;
        static float priorNormalizedTime;
        static bool animatorSampled, finishing;

        static EndfieldMc1ActivationChecks()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
            if (!string.IsNullOrEmpty(SessionState.GetString(PendingKey, ""))) EditorApplication.delayCall += Resume;
        }

        /// <summary>Read-only VerifyData. This works in Edit Mode and never creates a Manager.</summary>
        public static Report Verify(GameObject root)
        {
            Need(root != null && root.scene.IsValid(), "Select the imported scene character.");
            var cloths = Components(root, ClothType);
            var colliders = Components(root, ColliderType);
            Need(cloths.Length == 5 && ExpectedGroups.All(n => cloths.Count(c => c.name == n) == 1), "Require exactly the five original Endminf MC1 groups.");
            Need(colliders.Length == 3, "Require all three original MC1 capsule colliders.");
            Need(cloths.Concat(colliders).All(c => !c.enabled), "Start from the disabled import; preserve existing enabled components.");
            var result = new Report { startedUtc = DateTime.UtcNow.ToString("O"), scene = root.scene.path, subject = HierarchyPath(root.transform) };
            foreach (var cloth in cloths.OrderBy(c => c.name, StringComparer.Ordinal))
            {
                var bones = Bones(cloth);
                var group = new Group { name = cloth.name, path = HierarchyPath(cloth.transform),
                    transformCount = bones.Length, nullTransformCount = bones.Count(b => b == null), verification = Check(cloth) };
                foreach (string property in new[] { "ClothData", "ClothSelection", "MeshData" })
                {
                    var data = Get(cloth, property) as Object;
                    group.dependencies.Add(data == null ? new VerifyResult { key = group.path + "." + property, result = "MissingDependency", code = -1 }
                        : Check(data));
                }
                group.verified = group.verification.passed && group.dependencies.All(d => d.passed);
                result.groups.Add(group);
            }
            result.colliders = colliders.Select(Check).ToList();
            result.allFiveGroupsVerified = result.groups.All(g => g.verified);
            result.allCollidersVerified = result.colliders.All(c => c.passed);
            CaptureHashesAndFiles(result, root);
            return result;
        }

        /// <summary>
        /// Explicit Play-only activation. Every failing group stays disabled.
        /// Start and the ordinary MC1 PlayerLoop perform initialization/solving.
        /// The caller owns disabling the accepted preview components afterwards.
        /// </summary>
        public static Report VerifyAndEnable(GameObject root)
        {
            Need(Application.isPlaying, "Enable MC1 only during an explicit Play preview.");
            var result = Verify(root);
            EnableVerified(root, result);
            CheckHashesAndFiles(result, root);
            return result;
        }

        static void EnableVerified(GameObject root, Report result)
        {
            var colliders = Components(root, ColliderType);
            // A missing collider must not silently change the original collision setup.
            if (result.allCollidersVerified)
                foreach (var collider in colliders) collider.enabled = true;
            foreach (var cloth in Components(root, ClothType))
            {
                var group = result.groups.Single(g => g.path == HierarchyPath(cloth.transform));
                float weight = Convert.ToSingle(Get(cloth, "UserBlendWeight"));
                group.previewUserBlendWeight = weight;
                bool weightAccepted = float.IsFinite(weight) && Mathf.Abs(weight - 1f) < 1e-6f;
                if (!weightAccepted) group.error = "Local UserBlendWeight must already equal the original preview weight 1; no override was applied.";
                cloth.enabled = group.verified && result.allCollidersVerified && weightAccepted;
                group.enabled = cloth.enabled;
            }
            result.enabledGroups = result.groups.Count(g => g.enabled);
            result.skippedGroups = result.groups.Count - result.enabledGroups;
            result.allFiveGroupsEnabled = result.groups.All(g => g.enabled);
            result.availableGroupsEnabled = result.enabledGroups > 0 && result.groups.Where(g => g.verified).All(g => g.enabled);
        }

        /// <summary>
        /// CLI: -executeMethod HoShader.ZMD.Tests.EndfieldMc1ActivationChecks.Run
        /// -endfieldMc1CheckOutput absolute-new-directory [-endfieldMc1Scene Assets/...unity]
        /// [-endfieldMc1Subject AnimatorName]. No scene or asset is saved.
        /// </summary>
        public static void Run()
        {
            try
            {
                Need(Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode, "Run only in a separate batch Edit Mode process.");
                Need(string.IsNullOrEmpty(SessionState.GetString(PendingKey, "")), "An MC1 check is already pending.");
                string[] args = Environment.GetCommandLineArgs();
                string output = Path.GetFullPath(Arg(args, "-endfieldMc1CheckOutput"));
                Need(!Directory.Exists(output) && !File.Exists(output), "Use a new evidence directory; preserve prior results.");
                string scene = Arg(args, "-endfieldMc1Scene", "Assets/EndfieldPreview/EndministratorPreview.unity").Replace('\\', '/');
                Need(scene.StartsWith("Assets/", StringComparison.Ordinal) && scene.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) && !scene.Contains(".."), "Use a scoped saved preview scene.");
                EditorSceneManager.OpenScene(scene);
                animator = FindAnimator(Arg(args, "-endfieldMc1Subject", ""));
                Need(!animator.gameObject.scene.isDirty, "Start from the clean saved disabled-import scene.");
                // The product preview owns automatic activation in normal Play.
                // This independent observer must explicitly take ownership first.
                foreach (var preview in animator.GetComponentsInChildren<EndfieldMc1Preview>(true))
                { preview.explicitEnable = false; preview.enabled = false; }
                pending = Verify(animator.gameObject);
                Directory.CreateDirectory(output);
                pending.output = output; pending.phase = "await-play";
                pending.deadlineUtcTicks = DateTime.UtcNow.AddMinutes(3).Ticks;
                Persist(); EnsureTick();
                EditorApplication.EnterPlaymode();
            }
            catch (Exception error) { Fail(error); }
        }

        static void Resume()
        {
            if (pending == null)
            {
                string saved = SessionState.GetString(PendingKey, "");
                if (string.IsNullOrEmpty(saved)) return;
                pending = JsonUtility.FromJson<Report>(saved);
            }
            EnsureTick();
            if (EditorApplication.isPlaying && pending.phase == "await-play") BeginObservation();
            else if (EditorApplication.isPlaying && pending.phase == "observing" && runtime == null)
                Fail(new InvalidOperationException("Unexpected domain reload interrupted the observation; restart the explicit check instead of inventing missing simulation evidence."));
            else if (!EditorApplication.isPlayingOrWillChangePlaymode && pending.phase == "await-edit") FinishInEdit();
        }

        static void BeginObservation()
        {
            try
            {
                Need(Application.isPlaying && pending != null, "A pending real Play session is required.");
                animator = FindAnimator(pending.subject);
                Need(animator.enabled && animator.gameObject.activeInHierarchy && animator.runtimeAnimatorController != null && animator.speed > 0,
                    "The saved scene must naturally play its existing Animator; this checker does not alter animation or pose.");
                var live = Verify(animator.gameObject);
                Need(HashesMatch(pending.hashes, live.hashes), "Original serialized MC1 hash/version values changed on entering Play.");
                pending.groups = live.groups; pending.colliders = live.colliders;
                pending.allFiveGroupsVerified = live.allFiveGroupsVerified; pending.allCollidersVerified = live.allCollidersVerified;
                var managerType = FindType("MagicaCloth.MagicaPhysicsManager");
                manager = managerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)?.GetValue(null);
                Need(manager != null, "The installed local MC1 public Manager.Instance is unavailable.");
                pending.managerType = manager.GetType().AssemblyQualifiedName;
                pending.managerDelayed = Convert.ToBoolean(Get(manager, "IsDelay"));
                preEvent = Get(manager, "OnPreUpdate") as UnityEvent; postEvent = Get(manager, "OnPostUpdate") as UnityEvent;
                Need(preEvent != null && postEvent != null, "Require the real MC1 pre/post simulation events.");
                runtime = Components(animator.gameObject, ClothType).Select(c => {
                    var bones = Bones(c);
                    var clothData = Get(c, "ClothData");
                    var indices = ((IEnumerable)Get(clothData, "useVertexList")).Cast<object>().Select(Convert.ToInt32).ToArray();
                    return new GroupRuntime { component = c, report = pending.groups.Single(g => g.path == HierarchyPath(c.transform)), bones = bones,
                        particleToBone = indices, prePositions = new Vector3[bones.Length], preRotations = new Quaternion[bones.Length] };
                }).ToArray();
                preEvent.AddListener(PreUpdate); postEvent.AddListener(PostUpdate);
                EnableVerified(animator.gameObject, pending);
                Need(pending.availableGroupsEnabled, "No valid complete MC1 collision/weight group can be enabled; inspect individual VerifyData results.");
                pending.enteredPlay = true; pending.phase = "observing";
                pending.firstGameTime = Time.timeAsDouble; pending.animatorEnabled = animator.enabled;
                animatorSampled = false; Persist();
            }
            catch (Exception error) { Fail(error); }
        }

        static void PreUpdate()
        {
            if (pending == null || pending.phase != "observing" || runtime == null) return;
            try
            {
                pending.preUpdates++; preFrame = Time.frameCount;
                foreach (var group in runtime.Where(g => g.report.enabled))
                    for (int i = 0; i < group.bones.Length; i++)
                        if (group.bones[i] != null)
                        {
                            group.prePositions[i] = group.bones[i].localPosition;
                            group.preRotations[i] = group.bones[i].localRotation;
                        }
            }
            catch (Exception error) { Fail(error); }
        }

        static void PostUpdate()
        {
            if (pending == null || pending.phase != "observing" || runtime == null) return;
            try
            {
                pending.postUpdates++;
                object particles = Get(manager, "Particle");
                object positions = Get(particles, "posList"), bases = Get(particles, "basePosList"), flags = Get(particles, "flagList");
                foreach (var group in runtime.Where(g => g.report.enabled))
                {
                    var r = group.report;
                    ReadStatus(group.component, r);
                    if (!r.initSuccess || r.teamId < 0 || r.particleCount <= 0) continue;
                    r.postSamples++; r.movableParticles = 0;
                    Need(group.particleToBone.Length == r.particleCount, "ClothData.useVertexList / runtime particle chunk mismatch: " + r.name);
                    for (int i = 0; i < r.particleCount; i++)
                    {
                        int index = r.particleStart + i;
                        uint flag = Convert.ToUInt32(Get(Index(flags, index), "flag"));
                        Vector3 position = Float3(Index(positions, index)), baseline = Float3(Index(bases, index));
                        if (!Finite(position) || !Finite(baseline)) { r.allFinite = false; continue; }
                        // Only enabled, non-kinematic, non-held, non-collider particles prove cloth motion.
                        if ((flag & 1u) == 0 || (flag & (2u | 4u | 16u)) != 0) continue;
                        r.movableParticles++;
                        Vector3 offset = position - baseline;
                        r.maxPhysicalOffset = Mathf.Max(r.maxPhysicalOffset, offset.magnitude);
                        if (group.previousOffsets.TryGetValue(index, out var previous))
                            r.maxPhysicalOffsetChange = Mathf.Max(r.maxPhysicalOffsetChange, (offset - previous).magnitude);
                        group.previousOffsets[index] = offset;
                        int boneIndex = group.particleToBone[i];
                        Need(boneIndex >= 0 && boneIndex < group.bones.Length && group.bones[boneIndex] != null, "Invalid original movable-particle bone mapping: " + r.name);
                    }
                    // MC1 can rotate a fixed parent towards a moving child. Observe all
                    // original participant bones, independently of the movable-particle proof.
                    for (int i = 0; i < group.bones.Length; i++)
                    {
                        Transform bone = group.bones[i];
                        if (bone == null) continue;
                        if (!Finite(bone.localPosition) || !Finite(bone.localRotation)) r.allFinite = false;
                        if (preFrame == Time.frameCount)
                        {
                            r.maxLocalPositionWriteback = Mathf.Max(r.maxLocalPositionWriteback, Vector3.Distance(group.prePositions[i], bone.localPosition));
                            r.maxLocalRotationWritebackDegrees = Mathf.Max(r.maxLocalRotationWritebackDegrees, Quaternion.Angle(group.preRotations[i], bone.localRotation));
                        }
                    }
                    r.simulationObserved |= r.active && r.calculating && r.movableParticles > 0;
                }
            }
            catch (Exception error) { Fail(error); }
        }

        static void Tick()
        {
            if (pending == null || finishing) return;
            try
            {
                if (DateTime.UtcNow.Ticks > pending.deadlineUtcTicks) throw new TimeoutException("Natural MC1 Play observation timed out; no motion or solver evidence is synthesized.");
                if (pending.phase != "observing" || !Application.isPlaying) return;
                Need(animator != null && animator.enabled && animator.speed > 0 && animator.gameObject.activeInHierarchy, "The existing Animator stopped during natural observation.");
                var state = animator.GetCurrentAnimatorStateInfo(0);
                Need(float.IsFinite(state.normalizedTime) && float.IsFinite(state.length), "Nonfinite natural Animator state.");
                if (animatorSampled && state.fullPathHash == priorAnimatorState)
                {
                    float elapsed = (state.normalizedTime - priorNormalizedTime) * state.length;
                    if (elapsed >= 0 && elapsed < 1) pending.naturalAnimationSeconds += elapsed;
                }
                else if (animatorSampled) pending.animatorTransitions++;
                animatorSampled = true; priorAnimatorState = state.fullPathHash; priorNormalizedTime = state.normalizedTime;
                pending.animatorState = state.fullPathHash; pending.animatorNormalizedTime = state.normalizedTime; pending.animatorSpeed = animator.speed;
                pending.observedGameSeconds = Time.timeAsDouble - pending.firstGameTime;
                // At least two seconds of actual animation as well as actual Play time.
                if (pending.observedGameSeconds >= 2.2 && pending.naturalAnimationSeconds >= 2.0) EndObservation();
            }
            catch (Exception error) { Fail(error); }
        }

        static void EndObservation()
        {
            if (pending == null || pending.phase == "await-edit") return;
            pending.phase = "finishing";
            pending.animatorAdvanced = pending.observedGameSeconds >= 2 && pending.naturalAnimationSeconds >= 2;
            pending.solverExecuted = pending.preUpdates > 1 && pending.postUpdates > 1;
            foreach (var group in pending.groups)
            {
                group.physicalOffsetObserved = group.maxPhysicalOffset > 1e-6f;
                group.physicalOffsetChanged = group.maxPhysicalOffsetChange > 1e-7f;
                group.localBoneWritebackObserved = group.maxLocalPositionWriteback > 1e-6f || group.maxLocalRotationWritebackDegrees > .0001f;
                group.passed = group.enabled && group.verified && group.initSuccess && group.simulationObserved && group.allFinite
                    && group.postSamples > 1 && group.physicalOffsetObserved && group.physicalOffsetChanged && group.localBoneWritebackObserved;
            }
            pending.availableGroupsSimulationPassed = pending.animatorAdvanced && pending.solverExecuted && pending.availableGroupsEnabled
                && pending.groups.Where(g => g.enabled).All(g => g.passed);
            Detach();
            try
            {
                if (animator != null) CheckHashesAndFiles(pending, animator.gameObject);
            }
            catch (Exception error) { pending.error = Append(pending.error, "Cleanup hash check: " + error); }
            finally
            {
                if (animator != null)
                    foreach (var component in Components(animator.gameObject, ClothType).Concat(Components(animator.gameObject, ColliderType))) component.enabled = false;
            }
            pending.phase = "await-edit"; Persist();
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
            else FinishInEdit();
        }

        static void FinishInEdit()
        {
            if (pending == null || finishing) return;
            finishing = true;
            try
            {
                Need(!EditorApplication.isPlayingOrWillChangePlaymode, "Wait for actual Edit Mode before final evidence.");
                animator = FindAnimator(pending.subject);
                pending.exitedPlay = true;
                CheckHashesAndFiles(pending, animator.gameObject);
                pending.componentsRestoredDisabled = Components(animator.gameObject, ClothType).Concat(Components(animator.gameObject, ColliderType)).All(c => !c.enabled);
                pending.passed = string.IsNullOrEmpty(pending.error) && pending.allFiveGroupsEnabled && pending.availableGroupsSimulationPassed
                    && pending.hashesUnchanged && pending.sourceFilesUnchanged && pending.componentsRestoredDisabled && pending.exitedPlay;
                pending.phase = "complete"; pending.completedUtc = DateTime.UtcNow.ToString("O");
                File.WriteAllText(Path.Combine(pending.output, "mc1-activation-checks.json"), JsonUtility.ToJson(pending, true));
                Debug.Log("MC1 check: enabled=" + pending.enabledGroups + "/5, available-groups simulation=" + pending.availableGroupsSimulationPassed
                    + ", all-five accepted=" + pending.passed + ". Exact rejection reasons are retained in mc1-activation-checks.json.");
            }
            catch (Exception error)
            {
                pending.error = Append(pending.error, error.ToString());
                if (!string.IsNullOrEmpty(pending.output)) File.WriteAllText(Path.Combine(pending.output, "mc1-activation-checks.json"), JsonUtility.ToJson(pending, true));
                Debug.LogException(error);
            }
            finally
            {
                bool passed = pending.passed;
                SessionState.EraseString(PendingKey); EditorApplication.update -= Tick; pending = null; finishing = false;
                if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
            }
        }

        static void ReadStatus(Behaviour component, Group result)
        {
            object status = Get(component, "Status"), chunk = Get(component, "ParticleChunk");
            result.initStarted = Convert.ToBoolean(Get(status, "IsInitStart"));
            result.initComplete = Convert.ToBoolean(Get(status, "IsInitComplete"));
            result.initSuccess = Convert.ToBoolean(Get(status, "IsInitSuccess"));
            result.initError = Convert.ToBoolean(Get(status, "IsInitError"));
            result.active = Convert.ToBoolean(Get(status, "IsActive"));
            result.calculating = Convert.ToBoolean(Get(component, "IsCalculate"));
            result.teamId = Convert.ToInt32(Get(component, "TeamId"));
            result.particleStart = Convert.ToInt32(Get(chunk, "startIndex")); result.particleCount = Convert.ToInt32(Get(chunk, "dataLength"));
        }

        static VerifyResult Check(Object value)
        {
            var result = new VerifyResult { key = Key(value), type = value.GetType().FullName, code = -1 };
            try
            {
                MethodInfo method = value.GetType().GetMethod("VerifyData", Public, null, Type.EmptyTypes, null);
                Need(method != null, "The installed MC1 type has no public VerifyData(): " + result.type);
                object verdict = method.Invoke(value, null);
                result.result = verdict.ToString();
                if (verdict is bool boolean) { result.code = boolean ? 0 : 1; result.passed = boolean; }
                else
                {
                    result.code = Convert.ToInt32(verdict); result.passed = result.code == 0;
                    var define = FindType("MagicaCloth.Define");
                    var message = define.GetMethod("GetErrorMessage", BindingFlags.Public | BindingFlags.Static, null, new[] { verdict.GetType() }, null);
                    result.message = message?.Invoke(null, new[] { verdict }) as string;
                }
            }
            catch (Exception error) { result.error = (error is TargetInvocationException tie ? tie.InnerException ?? tie : error).ToString(); }
            return result;
        }

        static IEnumerable<Object> TrackedObjects(GameObject root)
        {
            var components = Components(root, ClothType).Concat(Components(root, ColliderType)).Cast<Object>().ToList();
            foreach (var cloth in Components(root, ClothType))
                foreach (string property in new[] { "ClothData", "ClothSelection", "MeshData" })
                    if (Get(cloth, property) is Object data && data != null) components.Add(data);
            return components.Distinct();
        }
        static List<HashValue> ReadHashes(GameObject root)
        {
            var result = new List<HashValue>();
            foreach (var value in TrackedObjects(root))
            {
                var serialized = new SerializedObject(value); var property = serialized.GetIterator();
                while (property.Next(true))
                    if (property.propertyType == SerializedPropertyType.Integer &&
                        (property.propertyPath.IndexOf("hash", StringComparison.OrdinalIgnoreCase) >= 0 || property.propertyPath.IndexOf("version", StringComparison.OrdinalIgnoreCase) >= 0))
                        result.Add(new HashValue { key = Key(value), path = property.propertyPath, before = property.longValue });
            }
            return result;
        }
        static void CaptureHashesAndFiles(Report result, GameObject root)
        {
            result.hashes = ReadHashes(root);
            foreach (string path in TrackedObjects(root).Select(AssetDatabase.GetAssetPath).Concat(new[] { root.scene.path }).Where(p => !string.IsNullOrEmpty(p)).Distinct())
                result.files.Add(new FileProof { path = path, before = HashFile(path) });
            Need(result.hashes.Count > 0 && result.files.Count >= 16, "Require all original data assets and serialized hash/version stamps.");
        }
        static void CheckHashesAndFiles(Report result, GameObject root)
        {
            var current = ReadHashes(root).ToDictionary(h => h.key + "\n" + h.path, h => h.before, StringComparer.Ordinal);
            foreach (var original in result.hashes)
            {
                original.unchanged = current.TryGetValue(original.key + "\n" + original.path, out original.after) && original.before == original.after;
            }
            result.hashesUnchanged = current.Count == result.hashes.Count && result.hashes.All(h => h.unchanged);
            foreach (var file in result.files) { file.after = File.Exists(file.path) ? HashFile(file.path) : null; file.unchanged = file.before == file.after; }
            result.sourceFilesUnchanged = result.files.All(f => f.unchanged);
        }
        static bool HashesMatch(List<HashValue> before, List<HashValue> after) => before.Count == after.Count && before.All(b => after.Any(a => a.key == b.key && a.path == b.path && a.before == b.before));
        static string HashFile(string path) { using (var sha = SHA256.Create()) using (var input = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", ""); }
        static string Key(Object value) => value is Component c ? value.GetType().FullName + ":" + HierarchyPath(c.transform) : value.GetType().FullName + ":" + AssetDatabase.GetAssetPath(value);
        static string HierarchyPath(Transform value) => value.parent == null ? value.name : HierarchyPath(value.parent) + "/" + value.name;
        static Behaviour[] Components(GameObject root, string type) => root.GetComponentsInChildren<Behaviour>(true).Where(c => c != null && c.GetType().FullName == type).ToArray();
        static Transform[] Bones(Behaviour cloth)
        {
            var source = new SerializedObject(cloth).FindProperty("useTransformList");
            Need(source != null && source.isArray, "Missing original useTransformList.");
            return Enumerable.Range(0, source.arraySize).Select(i => source.GetArrayElementAtIndex(i).objectReferenceValue as Transform).ToArray();
        }
        static Animator FindAnimator(string nameOrPath)
        {
            var candidates = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(a => a.gameObject.scene.path == pending?.scene || pending == null)
                .Where(a => Components(a.gameObject, ClothType).Length == 5)
                .Where(a => string.IsNullOrEmpty(nameOrPath) || a.name == nameOrPath || HierarchyPath(a.transform) == nameOrPath).ToArray();
            Need(candidates.Length == 1, "Expected one scene Animator with the five original imported MC1 groups.");
            return candidates[0];
        }
        static Type FindType(string fullName) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName, false)).FirstOrDefault(t => t != null)
            ?? throw new InvalidOperationException("Install the explicit local MC1 dependency first: " + fullName);
        static object Get(object value, string name)
        {
            Need(value != null, "Null MC1 reflection target for " + name);
            Type type = value.GetType();
            var property = type.GetProperty(name, Public);
            if (property != null) return property.GetValue(value);
            var field = type.GetField(name, Public);
            if (field != null) return field.GetValue(value);
            throw new MissingMemberException(type.FullName, name);
        }
        static object Index(object list, int index) => list.GetType().GetProperty("Item", Public, null, null, new[] { typeof(int) }, null)?.GetValue(list, new object[] { index })
            ?? throw new MissingMemberException(list.GetType().FullName, "Item[int]");
        static Vector3 Float3(object value) => new Vector3(Convert.ToSingle(Get(value, "x")), Convert.ToSingle(Get(value, "y")), Convert.ToSingle(Get(value, "z")));
        static bool Finite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        static bool Finite(Quaternion value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z) && float.IsFinite(value.w);
        static string Arg(string[] args, string key, string fallback = null) { int index = Array.IndexOf(args, key); if (index >= 0 && index + 1 < args.Length) return args[index + 1]; if (fallback != null) return fallback; throw new ArgumentException("Supply " + key); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static string Append(string prior, string next) => string.IsNullOrEmpty(prior) ? next : prior + "\n" + next;
        static void EnsureTick() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
        static void Persist() { if (pending != null) SessionState.SetString(PendingKey, JsonUtility.ToJson(pending)); }
        static void Detach() { preEvent?.RemoveListener(PreUpdate); postEvent?.RemoveListener(PostUpdate); preEvent = postEvent = null; }
        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode) Resume();
            if (state == PlayModeStateChange.EnteredEditMode && pending?.phase == "await-edit") FinishInEdit();
        }
        static void BeforeReload() { Detach(); Persist(); }
        static void Fail(Exception error)
        {
            Debug.LogException(error);
            if (pending == null) { if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            pending.error = Append(pending.error, error.ToString());
            if (pending.phase == "await-edit") { Persist(); return; }
            EndObservation();
        }
    }
}
