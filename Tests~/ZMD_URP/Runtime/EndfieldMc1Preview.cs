using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>
    /// Explicit preview integration for the locally installed MC1 runtime.
    /// It preserves original data and lets MC1 Start/PlayerLoop own simulation.
    /// No compile-time MC1 dependency is required.
    /// </summary>
    public sealed class EndfieldMc1Preview : MonoBehaviour
    {
        const string ClothType = "MagicaCloth.MagicaBoneCloth";
        const string ColliderType = "MagicaCloth.MagicaCapsuleCollider";
        const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;
        static readonly string[] ExpectedNames = { "MC_Endminf_Hat", "MC_Endminf_Coat", "MC_Endminf_SideHair", "MC_Endminf_Ribbon2", "MC_Endminf_Ribbon" };

        [Tooltip("The imported character Animator root containing the original five MC1 cloth groups and three capsule colliders.")]
        public Transform subject;
        [Tooltip("Explicit opt-in. Leave false for import/independent Activation checks. Enable only in the accepted preview scene.")]
        public bool explicitEnable;
        public const string RequiredCoordinateAdapter = "endfield-mc1-source-to-fbx-y180-v1";
        [Tooltip("Set by the audited source-to-exported-FBX coordinate adapter, not by raw MC1 import.")]
        public string coordinateAdapterId;
        public TextAsset coordinateAdapterEvidence;

        [Serializable] public sealed class Verification
        {
            public string name, type, result, message, error;
            public int code = -1;
            public bool passed;
        }
        [Serializable] public sealed class ComponentState
        {
            public string name, path, skippedReason;
            public Verification verification;
            public List<Verification> dependencies = new List<Verification>();
            public bool verified, enabled, initStarted, initComplete, initSuccess, initError, active, calculating;
            public int teamId = -1, particleCount;
            public float previewUserBlendWeight;
        }
        [Serializable] public sealed class SkippedGroup { public string name, reason; }

        public bool activationAttempted, allCollidersVerified, availableGroupsEnabled, allFiveGroupsEnabled;
        public bool unusedInvalidSlotSdkCompatibility;
        public string activationError;
        public string runtimeBoundary = "Local MC1 with explicit exported-FBX coordinate adaptation. Original parameters and raw data are preserved separately. HG userPhysicsBlendWeight=1, syncBlendWeightToPoseBlendWeight=true and userCloseThreshold=0.001 remain documented; local UserBlendWeight must already be 1. Correct initialization does not establish game motion parity.";
        public List<ComponentState> groups = new List<ComponentState>();
        public List<Verification> colliders = new List<Verification>();
        public List<string> verifiedNames = new List<string>(), enabledNames = new List<string>();
        public List<SkippedGroup> skipped = new List<SkippedGroup>();

        readonly List<Behaviour> ownedCloths = new List<Behaviour>(), ownedColliders = new List<Behaviour>();
        readonly Dictionary<Behaviour, ComponentState> states = new Dictionary<Behaviour, ComponentState>();

        void Start()
        {
            if (Application.isPlaying && explicitEnable) ActivateForPreview();
        }

        /// <summary>
        /// Optional explicit runtime entry, also used by natural Start. Configure
        /// subject and explicitEnable before calling; a second call only refreshes.
        /// </summary>
        public void ActivateForPreview()
        {
            if (!Application.isPlaying || !explicitEnable) return;
            if (activationAttempted) { RefreshStatus(); return; }
            activationAttempted = true;
            try
            {
                Require(subject != null, "Assign the imported character subject before enabling MC1 preview.");
                Require(coordinateAdapterId == RequiredCoordinateAdapter && coordinateAdapterEvidence != null,
                    "Raw game MC1 rest/constraint axes do not match the exported FBX. Run EndfieldMc1ExportSpaceAdapter before enabling physics.");
                var cloths = Components(ClothType); var capsules = Components(ColliderType);
                Require(cloths.Length == 5 && ExpectedNames.All(n => cloths.Count(c => c.name == n) == 1), "Require the five original Endminf MC1 groups.");
                Require(capsules.Length == 3, "Require all three original MC1 capsule colliders.");
                Require(cloths.Concat(capsules).All(c => !c.enabled), "MC1 preview must start from the disabled import; an enabled component is already owned elsewhere.");

                foreach (var capsule in capsules) colliders.Add(Verify(capsule));
                allCollidersVerified = colliders.All(c => c.passed);
                foreach (var cloth in cloths.OrderBy(c => c.name, StringComparer.Ordinal))
                {
                    var state = new ComponentState { name = cloth.name, path = Path(cloth.transform), verification = Verify(cloth) };
                    states.Add(cloth, state); groups.Add(state);
                    if (cloth.name == "MC_Endminf_Coat" && state.verification.passed)
                    {
                        var guard = cloth.GetType().GetMethod("EndfieldSourceCoatUnusedSlot38IsSafe", BindingFlags.Instance | BindingFlags.NonPublic);
                        unusedInvalidSlotSdkCompatibility = guard != null && guard.Invoke(cloth, null) is bool safe && safe;
                    }
                    foreach (string property in new[] { "ClothData", "ClothSelection", "MeshData" })
                    {
                        Object data = Get(cloth, property) as Object;
                        state.dependencies.Add(data != null ? Verify(data) : new Verification { name = property, result = "MissingDependency", error = "Missing original " + property });
                    }
                    state.previewUserBlendWeight = Convert.ToSingle(Get(cloth, "UserBlendWeight"));
                    state.verified = state.verification.passed && state.dependencies.All(d => d.passed);
                    if (state.verified) verifiedNames.Add(state.name);
                    if (!state.verification.passed) state.skippedReason = Reason(state.verification);
                    else if (state.dependencies.Any(d => !d.passed)) state.skippedReason = string.Join("; ", state.dependencies.Where(d => !d.passed).Select(Reason));
                    else if (!allCollidersVerified) state.skippedReason = "Original collider validation failed: " + string.Join("; ", colliders.Where(c => !c.passed).Select(Reason));
                    else if (!float.IsFinite(state.previewUserBlendWeight) || Mathf.Abs(state.previewUserBlendWeight - 1f) >= 1e-6f)
                        state.skippedReason = "Original preview requires local UserBlendWeight=1; actual=" + state.previewUserBlendWeight + ". No override applied.";
                    if (!string.IsNullOrEmpty(state.skippedReason)) skipped.Add(new SkippedGroup { name = state.name, reason = state.skippedReason });
                }

                // Complete every verification before enabling anything. Runtime
                // initialization occurs naturally when the accepted behaviours Start.
                if (allCollidersVerified && groups.Any(g => string.IsNullOrEmpty(g.skippedReason)))
                {
                    foreach (var capsule in capsules) { ownedColliders.Add(capsule); capsule.enabled = true; }
                    foreach (var pair in states.Where(p => string.IsNullOrEmpty(p.Value.skippedReason)))
                    {
                        ownedCloths.Add(pair.Key); pair.Key.enabled = true;
                    }
                }
                RefreshStatus();
                Debug.Log("MC1 preview: enabled " + enabledNames.Count + "/5 original groups. " +
                    (skipped.Count > 0 ? string.Join("; ", skipped.Select(s => s.name + ": " + s.reason)) : "All original groups verified."), this);
            }
            catch (Exception error)
            {
                activationError = Unwrap(error).ToString();
                DisableOwnedComponents();
                Debug.LogWarning("MC1 preview remained disabled: " + activationError, this);
            }
        }

        void LateUpdate()
        {
            if (Application.isPlaying && activationAttempted && states.Count > 0) RefreshStatus();
        }

        /// <summary>Read-only status refresh for the scene player/diagnostics.</summary>
        public void RefreshStatus()
        {
            if (!Application.isPlaying) return;
            enabledNames.Clear();
            foreach (var pair in states)
            {
                Behaviour component = pair.Key; ComponentState state = pair.Value;
                if (component == null) { state.enabled = false; continue; }
                state.enabled = component.enabled;
                if (state.enabled) enabledNames.Add(state.name);
                object status = Get(component, "Status");
                state.initStarted = Convert.ToBoolean(Get(status, "IsInitStart"));
                state.initComplete = Convert.ToBoolean(Get(status, "IsInitComplete"));
                state.initSuccess = Convert.ToBoolean(Get(status, "IsInitSuccess"));
                state.initError = Convert.ToBoolean(Get(status, "IsInitError"));
                state.active = Convert.ToBoolean(Get(status, "IsActive"));
                state.calculating = Convert.ToBoolean(Get(component, "IsCalculate"));
                state.teamId = Convert.ToInt32(Get(component, "TeamId"));
                state.particleCount = Convert.ToInt32(Get(Get(component, "ParticleChunk"), "dataLength"));
            }
            allFiveGroupsEnabled = groups.Count == 5 && groups.All(g => g.enabled);
            availableGroupsEnabled = ownedCloths.Count > 0 && groups.Where(g => string.IsNullOrEmpty(g.skippedReason)).All(g => g.enabled);
        }

        /// <summary>Disables only components enabled by this preview instance.</summary>
        public void DisableOwnedComponents()
        {
            foreach (var component in ownedCloths) if (component != null) component.enabled = false;
            foreach (var component in ownedColliders) if (component != null) component.enabled = false;
            foreach (var state in groups) state.enabled = false;
            enabledNames.Clear(); allFiveGroupsEnabled = availableGroupsEnabled = false;
        }

        void OnDisable()
        {
            if (Application.isPlaying) DisableOwnedComponents();
        }

        Behaviour[] Components(string type) => subject.GetComponentsInChildren<Behaviour>(true).Where(c => c != null && c.GetType().FullName == type).ToArray();
        static Verification Verify(Object value)
        {
            var result = new Verification { name = value.name, type = value.GetType().FullName };
            try
            {
                MethodInfo method = value.GetType().GetMethod("VerifyData", PublicInstance, null, Type.EmptyTypes, null);
                Require(method != null, "Missing public MC1 VerifyData(): " + result.type);
                object verdict = method.Invoke(value, null);
                Require(verdict != null, "MC1 VerifyData returned null: " + result.type);
                result.result = verdict.ToString();
                if (verdict is bool boolean) { result.code = boolean ? 0 : 1; result.passed = boolean; }
                else
                {
                    result.code = Convert.ToInt32(verdict); result.passed = result.code == 0;
                    Type define = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("MagicaCloth.Define", false)).FirstOrDefault(t => t != null);
                    var message = define?.GetMethod("GetErrorMessage", BindingFlags.Public | BindingFlags.Static, null, new[] { verdict.GetType() }, null);
                    result.message = message?.Invoke(null, new[] { verdict }) as string;
                }
            }
            catch (Exception error) { result.error = Unwrap(error).ToString(); }
            return result;
        }
        static string Reason(Verification value) => value.name + ": " + value.result + " (" + value.code + ")" +
            (!string.IsNullOrEmpty(value.error) ? " " + value.error : !string.IsNullOrEmpty(value.message) ? " " + value.message : "");
        static string Path(Transform value) => value.parent == null ? value.name : Path(value.parent) + "/" + value.name;
        static object Get(object value, string name)
        {
            Require(value != null, "Null MC1 object for " + name);
            Type type = value.GetType(); var property = type.GetProperty(name, PublicInstance);
            if (property != null) return property.GetValue(value);
            var field = type.GetField(name, PublicInstance);
            if (field != null) return field.GetValue(value);
            throw new MissingMemberException(type.FullName, name);
        }
        static Exception Unwrap(Exception error) => error is TargetInvocationException wrapped && wrapped.InnerException != null ? wrapped.InnerException : error;
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
