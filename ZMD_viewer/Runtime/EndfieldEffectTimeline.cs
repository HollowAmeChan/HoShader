using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoShader.ZMD.Viewer
{
    /// <summary>
    /// Optional effects for isolated motion previews. Importers supply audited,
    /// actor-local instances; this component does not infer attachments or port
    /// particle modules, materials, time sources, or the original state machine.
    /// </summary>
    [DefaultExecutionOrder(12000)]
    [DisallowMultipleComponent]
    public sealed class EndfieldEffectTimeline : MonoBehaviour
    {
        [Serializable]
        public sealed class Cue
        {
            public string sourceMotionId;
            [Tooltip("Stable local variant key used by the Viewer FX selector.")]
            public string variantId;
            public bool previewEnabled = true;
            public AnimationClip motion;
            [Tooltip("Exact state in the preview controller, including its layer path.")]
            public string previewState;
            public GameObject root;
            [Tooltip("Converted transform, activation and supported material curves, relative to this effect root. May be empty for particle-only source effects.")]
            public AnimationClip effectClip;
            [Min(0)] public float delay;
            [Min(.0001f)] public float duration;
            public float shaderTimeOffset;
            [TextArea] public string sourceEvidence;
            [TextArea] public string attachmentEvidence;
            [TextArea] public string shaderTimeEvidence;
            public bool nativeComponentsVerified;
            public bool materialVariantsVerified;
        }

        public Animator animator;
        [Tooltip("Explicitly owned effect container. Cue roots must be separate strict children. A stationary world container may be outside the actor, but may not contain the actor or belong to another Animator.")]
        public Transform effectContainer;
        public Cue[] cues = Array.Empty<Cue>();
        [Tooltip("Deterministic viewer resimulation step, in seconds. This is an explicit preview adapter, not a recovered original engine tick.")]
        [Range(.001f, .05f)] public float simulationStep = .02f;
        public bool visualEnabled = true;
        public string LastStatus { get; private set; }
        public int ActiveCueCount { get; private set; }
        public int ActiveParticleCount { get; private set; }

        public string[] VariantIds => cues == null ? Array.Empty<string>() :
            Array.ConvertAll(cues, cue => string.IsNullOrWhiteSpace(cue?.variantId) ? cue?.root?.name ?? "Effect" : cue.variantId);

        public bool SetVariant(int index)
        {
            if (cues == null || index < 0 || index >= cues.Length || cues[index] == null) return false;
            int previous = -1;
            for (int i = 0; i < cues.Length; i++)
                if (cues[i] != null && cues[i].previewEnabled) { previous = i; break; }
            for (int i = 0; i < cues.Length; i++)
                if (cues[i] != null) cues[i].previewEnabled = i == index;
            if (Prepare()) return true;
            // A rejected variant must not leave the actor with an empty or
            // partially prepared timeline. Restore the last known-good cue.
            for (int i = 0; i < cues.Length; i++)
                if (cues[i] != null) cues[i].previewEnabled = i == previous;
            Prepare();
            return false;
        }

        static readonly int EffectTime = Shader.PropertyToID("_EffectTime");
        readonly List<Playback> playbacks = new List<Playback>();
        MaterialPropertyBlock timeBlock;
        // MaterialPropertyBlock owns a native resource and cannot be created
        // by a MonoBehaviour field initializer. Prepare is also called by
        // editor importers, so initialize at use rather than relying on Awake.
        MaterialPropertyBlock TimeBlock => timeBlock ?? (timeBlock = new MaterialPropertyBlock());
        int previousState;
        float previousNormalized = -1;
        bool initialized;

        sealed class Pose
        {
            public Transform transform;
            public Vector3 position, scale;
            public Quaternion rotation;
            public bool active;
        }
        sealed class Playback
        {
            public Cue cue;
            public GameObject root;
            public int stateHash;
            public Pose[] rest;
            public ParticleSystem[] particles;
            public bool[] particleActive;
            public Renderer[] renderers;
            public float time = -1;
            public int step;
            public bool active, requiresResimulation;
        }

        void OnEnable() { previousNormalized = -1; }
        void OnDisable()
        {
            foreach (var playback in playbacks) Stop(playback);
            ActiveCueCount = ActiveParticleCount = 0;
        }

        void OnDestroy() => ReleasePlaybacks();

        /// <summary>Clears cached preview state when the Viewer changes actors.
        /// This is explicit because a disabled hierarchy may not run another
        /// PlayerLoop tick before diagnostics inspect its counters.</summary>
        public void ClearForCharacterSwitch()
        {
            ReleasePlaybacks();
            // Stop also handles prepared roots, but a cue can be unprepared
            // after a failed variant switch or external scene edit. Disable
            // every authored root so a hidden actor cannot leak FX into the
            // next character selection.
            if (cues != null)
                foreach (var cue in cues)
                    if (cue?.root != null) cue.root.SetActive(false);
            initialized = false;
            previousState = 0;
            previousNormalized = -1;
            ActiveCueCount = ActiveParticleCount = 0;
        }

        void ReleasePlaybacks()
        {
            foreach (var playback in playbacks)
            {
                Stop(playback);
            }
            playbacks.Clear();
        }

        /// <summary>Rebuilds the isolated preview contract after an importer changes its cues.</summary>
        public bool Prepare()
        {
            ReleasePlaybacks();
            initialized = false; previousNormalized = -1; ActiveCueCount = ActiveParticleCount = 0;
            if (animator == null || effectContainer == null || cues == null || !Finite(simulationStep) || simulationStep < .001f || simulationStep > .05f)
            { LastStatus = "Effect preview requires an Animator, explicit effect container and a finite simulation step."; return false; }
            var containerAnimator = effectContainer.GetComponentInParent<Animator>();
            if (animator.transform.IsChildOf(effectContainer)
                || containerAnimator != null && containerAnimator != animator
                || effectContainer.GetComponentsInChildren<Animator>(true).Length != 0)
            { LastStatus = "Effect container rejected: it must not contain the actor or belong to another Animator."; return false; }
            var roots = new HashSet<GameObject>();
            foreach (var cue in cues)
            {
                if (cue == null || !cue.previewEnabled) continue;
                if (cue.motion == null || string.IsNullOrWhiteSpace(cue.sourceMotionId)
                    || cue.effectClip != null && (!cue.effectClip.legacy || cue.effectClip.humanMotion)
                    || string.IsNullOrWhiteSpace(cue.previewState) || cue.root == null
                    || cue.root.transform == effectContainer || !cue.root.transform.IsChildOf(effectContainer)
                    || cue.root.transform == animator.transform || animator.transform.IsChildOf(cue.root.transform)
                    || transform.IsChildOf(cue.root.transform)
                    || !roots.Add(cue.root) || !Finite(cue.delay) || cue.delay < 0
                    || !Finite(cue.duration) || cue.duration <= 0 || !Finite(cue.shaderTimeOffset)
                    || string.IsNullOrWhiteSpace(cue.sourceEvidence) || string.IsNullOrWhiteSpace(cue.attachmentEvidence)
                    || string.IsNullOrWhiteSpace(cue.shaderTimeEvidence)
                    || !cue.nativeComponentsVerified || !cue.materialVariantsVerified
                    || !animator.HasState(0, Animator.StringToHash(cue.previewState)))
                {
                    LastStatus = "Effect cue rejected: require unique, independently verified source components, material variants, attachment/time mappings, an authored Legacy property clip and a real preview state.";
                    return false;
                }
                foreach (var other in roots)
                    if (other != cue.root && (other.transform.IsChildOf(cue.root.transform) || cue.root.transform.IsChildOf(other.transform)))
                    { LastStatus = "Effect cue rejected: cue roots may not contain one another."; return false; }
                foreach (var system in cue.root.GetComponentsInChildren<ParticleSystem>(true))
                    if (!SeekSafe(system, out string reason)) { LastStatus = reason; return false; }
                foreach (var renderer in cue.root.GetComponentsInChildren<Renderer>(true))
                    if (!TimeBlockCompatible(renderer, out string reason)) { LastStatus = reason; return false; }
            }
            foreach (var cue in cues)
            {
                if (cue == null || !cue.previewEnabled)
                {
                    if (cue?.root != null) cue.root.SetActive(false);
                    continue;
                }
                var transforms = cue.root.GetComponentsInChildren<Transform>(true);
                var rest = new Pose[transforms.Length];
                for (int i = 0; i < transforms.Length; i++)
                {
                    var t = transforms[i];
                    rest[i] = new Pose { transform = t, position = t.localPosition, rotation = t.localRotation,
                        scale = t.localScale, active = t.gameObject.activeSelf };
                }
                // Legacy must be set by the importer before the Player build.
                // Flipping a non-Legacy clone at runtime does not rebuild its
                // generic property bindings and silently loses activation curves.
                var playback = new Playback { cue = cue, root = cue.root,
                    stateHash = Animator.StringToHash(cue.previewState), rest = rest,
                    particles = cue.root.GetComponentsInChildren<ParticleSystem>(true),
                    renderers = cue.root.GetComponentsInChildren<Renderer>(true) };
                playback.particleActive = new bool[playback.particles.Length];
                playbacks.Add(playback);
                Stop(playback);
            }
            initialized = true;
            LastStatus = "Verified local-only cues ready; isolated motion preview uses fixed-grid particle resimulation. Actor-history modules, original cross-state lifetimes and unresolved source behaviours are unsupported.";
            return true;
        }

        void LateUpdate()
        {
            if (!initialized && !Prepare()) return;
            ActiveCueCount = ActiveParticleCount = 0;
            if (!visualEnabled || !animator.isActiveAndEnabled)
            { foreach (var playback in playbacks) Stop(playback); previousNormalized = -1; return; }
            if (animator.IsInTransition(0))
            {
                foreach (var playback in playbacks) Stop(playback);
                previousNormalized = -1;
                LastStatus = "Effect preview withheld during an unaudited Animator blend.";
                return;
            }
            var state = animator.GetCurrentAnimatorStateInfo(0);
            float normalized = state.normalizedTime;
            if (!Finite(normalized))
            {
                foreach (var playback in playbacks) Stop(playback);
                previousNormalized = -1;
                LastStatus = "Effect preview rejected a non-finite motion time."; return;
            }
            bool reset = previousNormalized < 0 || state.fullPathHash != previousState
                || normalized + .000001f < previousNormalized
                || Mathf.FloorToInt(normalized) != Mathf.FloorToInt(previousNormalized);
            foreach (var playback in playbacks)
            {
                var cue = playback.cue;
                if (!cue.previewEnabled) { Stop(playback); continue; }
                if (state.fullPathHash != playback.stateHash) { Stop(playback); continue; }
                float motionProgress = cue.motion.isLooping ? Mathf.Repeat(normalized, 1) : Mathf.Clamp01(normalized);
                // Body clip time and effect lifetime are independent source values.
                // Stretching the full body action to the lifetime changes FX speed.
                float motionTime = motionProgress * cue.motion.length;
                float effectTime = motionTime - cue.delay;
                if (effectTime < 0 || effectTime >= cue.duration) { Stop(playback); continue; }
                if (!Evaluate(playback, effectTime, reset))
                {
                    foreach (var value in playbacks) Stop(value);
                    ActiveCueCount = ActiveParticleCount = 0; previousNormalized = -1;
                    return;
                }
                ActiveCueCount++;
                foreach (var system in playback.particles) if (system != null) ActiveParticleCount += system.particleCount;
            }
            previousState = state.fullPathHash; previousNormalized = normalized;
            LastStatus = "Effect preview evaluated " + ActiveCueCount + " verified cue(s) at the current Animator time; deterministic viewer resimulation is an explicit adapter.";
        }

        bool Evaluate(Playback playback, float time, bool reset)
        {
            var cue = playback.cue;
            var root = playback.root;
            if (root == null || effectContainer == null || !root.transform.IsChildOf(effectContainer)
                || root.transform == effectContainer || animator.transform.IsChildOf(root.transform) || transform.IsChildOf(root.transform))
            { LastStatus = "Effect cue rejected: its prepared root no longer has the explicit container ownership."; return false; }
            foreach (var renderer in playback.renderers)
                if (!TimeBlockCompatible(renderer, out string reason)) { LastStatus = reason; return false; }
            if (reset || !playback.active || playback.requiresResimulation || time + .000001f < playback.time)
            {
                Stop(playback);
                foreach (var pose in playback.rest)
                {
                    if (pose.transform == null) continue;
                    pose.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
                    pose.transform.localScale = pose.scale;
                    if (pose.transform != root.transform) pose.transform.gameObject.SetActive(pose.active);
                }
                root.SetActive(true);
                // Unity deserializes an empty optional PPtr as a managed
                // Object wrapper. ?. does not apply Unity's native-null check.
                if (cue.effectClip != null) cue.effectClip.SampleAnimation(root, 0);
                SynchronizeParticleActivation(playback);
                playback.time = 0; playback.step = 0; playback.active = true;
            }
            // A fixed grid makes seeking independent of the viewer's preceding
            // frame cadence. Particles can trail the exact curve time by less
            // than one explicit simulation step; do not integrate a variable
            // remainder that would change the next step's initial conditions.
            int target = Mathf.FloorToInt((time + .0000001f) / simulationStep);
            while (playback.step < target)
            {
                float next = (playback.step + 1) * simulationStep;
                if (cue.effectClip != null) cue.effectClip.SampleAnimation(root, next);
                SynchronizeParticleActivation(playback);
                foreach (var system in playback.particles)
                {
                    if (!SeekSafe(system, out string reason)) { LastStatus = reason; return false; }
                    if (system.gameObject.activeInHierarchy) system.Simulate(simulationStep, false, false, false);
                }
                playback.time = next; playback.step++;
            }
            if (cue.effectClip != null) cue.effectClip.SampleAnimation(root, time);
            // Final curve samples can activate a system between grid points.
            // Initialize and pause it even if no simulation step is due. A
            // fractional deactivation may destroy native particle history;
            // rebuild the canonical grid before the next evaluation instead
            // of making later results depend on earlier viewer sample times.
            if (SynchronizeParticleActivation(playback)) playback.requiresResimulation = true;
            foreach (var system in playback.particles)
                if (!SeekSafe(system, out string reason)) { LastStatus = reason; return false; }
            // A renderer-wide time preserves the complete existing wide block.
            // Indexed blocks override it in Unity, so they are rejected rather
            // than copied into a stale shadow of another consumer's wide data.
            foreach (var renderer in playback.renderers) if (renderer != null)
            {
                if (!TimeBlockCompatible(renderer, out string reason)) { LastStatus = reason; return false; }
                var materials = renderer.sharedMaterials;
                bool usesTime = false;
                for (int i = 0; i < materials.Length; i++)
                    usesTime |= materials[i] != null && materials[i].HasProperty(EffectTime);
                if (usesTime)
                {
                    var block = TimeBlock;
                    block.Clear(); renderer.GetPropertyBlock(block);
                    block.SetFloat(EffectTime, cue.shaderTimeOffset + time);
                    renderer.SetPropertyBlock(block);
                }
            }
            return true;
        }

        bool TimeBlockCompatible(Renderer renderer, out string reason)
        {
            reason = null;
            if (renderer == null || !renderer.HasPropertyBlock()) return true;
            var materials = renderer.sharedMaterials;
            bool usesTime = false;
            foreach (var material in materials) usesTime |= material != null && material.HasProperty(EffectTime);
            if (!usesTime) return true;
            var block = TimeBlock;
            for (int index = 0; index < materials.Length; index++)
            {
                block.Clear(); renderer.GetPropertyBlock(block, index);
                if (!block.isEmpty)
                { reason = "Effect cue rejected: indexed material property blocks override renderer-wide _EffectTime; an explicit material-block compositor is required (" + renderer.name + ")."; return false; }
            }
            return true;
        }

        static bool SeekSafe(ParticleSystem system, out string reason)
        {
            reason = null;
            if (system == null) { reason = "Effect cue rejected: a particle system was removed after preparation."; return false; }
            string unsupported = null;
            var main = system.main; var emission = system.emission; var shape = system.shape;
            if (system.useAutoRandomSeed) unsupported = "automatic random seed";
            else if (main.simulationSpace != ParticleSystemSimulationSpace.Local) unsupported = "world/custom simulation space";
            else if (main.prewarm || main.stopAction != ParticleSystemStopAction.None) unsupported = "prewarm or autonomous stop action";
            else if (main.gravityModifier.mode != ParticleSystemCurveMode.Constant || main.gravityModifier.constant != 0) unsupported = "world gravity";
            else if (emission.enabled && (emission.rateOverDistance.mode != ParticleSystemCurveMode.Constant || emission.rateOverDistance.constant != 0)) unsupported = "rate over distance";
            else if (system.inheritVelocity.enabled) unsupported = "inherited emitter velocity";
            else if (shape.enabled && (shape.skinnedMeshRenderer != null || shape.meshRenderer != null || shape.spriteRenderer != null
                || shape.shapeType == ParticleSystemShapeType.SkinnedMeshRenderer || shape.shapeType == ParticleSystemShapeType.MeshRenderer || shape.shapeType == ParticleSystemShapeType.SpriteRenderer)) unsupported = "renderer/skinned emitter history";
            else if (system.externalForces.enabled || system.collision.enabled || system.trigger.enabled || system.subEmitters.enabled) unsupported = "external forces, collision, triggers or sub-emitters";
            else if (system.velocityOverLifetime.enabled && system.velocityOverLifetime.space != ParticleSystemSimulationSpace.Local) unsupported = "world velocity over lifetime";
            else if (system.forceOverLifetime.enabled && system.forceOverLifetime.space != ParticleSystemSimulationSpace.Local) unsupported = "world force over lifetime";
            else if (system.limitVelocityOverLifetime.enabled && system.limitVelocityOverLifetime.space != ParticleSystemSimulationSpace.Local) unsupported = "world velocity limit";
            else if (system.trails.enabled && system.trails.worldSpace) unsupported = "world-space trails";
            if (unsupported == null) return true;
            reason = "Effect cue rejected: " + system.name + " uses unsupported " + unsupported
                + "; this local-only seek adapter does not invent actor or external-scene history.";
            return false;
        }

        static bool SynchronizeParticleActivation(Playback playback)
        {
            bool changed = false;
            for (int i = 0; i < playback.particles.Length; i++)
            {
                var system = playback.particles[i];
                if (system == null) continue;
                bool active = system.gameObject.activeInHierarchy;
                bool previous = playback.particleActive[i];
                changed |= active != previous;
                if (active && !previous)
                {
                    // Simulate(restart:true) while inactive is ignored by
                    // Unity. Initialize only after the clip actually enables
                    // this system, including after rewind or reactivation.
                    system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    system.Simulate(0, false, true, false);
                }
                else if (!active && previous)
                    system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                playback.particleActive[i] = active;
                system.Pause(false);
            }
            return changed;
        }

        static void Stop(Playback playback)
        {
            for (int i = 0; i < playback.particles.Length; i++)
            {
                if (playback.particles[i] != null)
                    playback.particles[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                playback.particleActive[i] = false;
            }
            if (playback.root != null) playback.root.SetActive(false);
            playback.time = -1; playback.step = 0; playback.active = false; playback.requiresResimulation = false;
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
