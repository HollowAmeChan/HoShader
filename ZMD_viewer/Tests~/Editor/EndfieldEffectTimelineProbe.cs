using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Synthetic adapter tests only. Does not load, save or validate a game effect.</summary>
    public static class EndfieldEffectTimelineProbe
    {
        [Serializable] sealed class Case
        {
            public string name, detail, error;
            public bool passed;
        }
        [Serializable] sealed class ParticleObservation
        {
            public string label, system;
            public int count;
            public float time;
            public bool activeSelf, activeInHierarchy, playing, paused, emitting, emissionEnabled, previewScene;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-effect-timeline-synthetic-probe-v2", utc, error;
            public bool passed;
            public string boundary = "Synthetic local-only particle/ownership/property-block adapter tests. This report is not source-game component import, source effect material parity or rendered VFX acceptance.";
            public string fixture = "An isolated unsaved preview scene and a temporary Unity AnimatorController with one generated two-second clip supply real Animator state/time APIs for adapter tests. The user's loaded scenes are not switched or saved. This is explicitly synthetic and is not the source character controller or an imported source-motion validation.";
            public List<Case> cases = new List<Case>();
            public List<ParticleObservation> particleObservations = new List<ParticleObservation>();
        }
        sealed class Fixture : IDisposable
        {
            public GameObject actor, container, root;
            public Animator animator;
            public EndfieldEffectTimeline timeline;
            public EndfieldEffectTimeline.Cue cue;
            public ParticleSystem emitter, activation;
            public Material material;
            public AnimationClip effect;
            readonly Scene scene;
            public Fixture(Scene scene, RuntimeAnimatorController controller, AnimationClip motion)
            {
                this.scene = scene;
                actor = NewObject("Synthetic actor"); animator = actor.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind(); animator.Update(0);
                container = NewObject("Explicit stationary effect owner");
                root = NewObject("Isolated source effect"); root.transform.SetParent(container.transform, false);
                var shader = Shader.Find("HoShader/Endfield/URP/Effect");
                Require(shader != null, "The formal Effect shader is required for the _EffectTime contract.");
                material = new Material(shader);
                emitter = Particle("Emitter", root.transform, material, 12345);
                activation = Particle("ActivationEmitter", root.transform, material, 67890);
                activation.gameObject.SetActive(false);
                effect = new AnimationClip { name = "Synthetic effect curves", frameRate = 50, legacy = true };
                AnimationUtility.SetEditorCurve(effect, EditorCurveBinding.FloatCurve("Emitter", typeof(Transform), "m_LocalPosition.x"),
                    AnimationCurve.Linear(0, 0, 2, 1));
                AnimationUtility.SetEditorCurve(effect, EditorCurveBinding.FloatCurve("ActivationEmitter", typeof(GameObject), "m_IsActive"),
                    new AnimationCurve(new Keyframe(0, 0, float.PositiveInfinity, float.PositiveInfinity),
                        new Keyframe(.31f, 1, float.PositiveInfinity, float.PositiveInfinity),
                        new Keyframe(2, 1, float.PositiveInfinity, float.PositiveInfinity)));
                timeline = actor.AddComponent<EndfieldEffectTimeline>(); timeline.animator = animator;
                timeline.effectContainer = container.transform; timeline.simulationStep = .02f;
                cue = Cue(root, motion, effect);
                timeline.cues = new[] { cue };
            }
            public GameObject NewObject(string name)
            {
                var gameObject = EditorUtility.CreateGameObjectWithHideFlags(name, HideFlags.HideAndDontSave);
                SceneManager.MoveGameObjectToScene(gameObject, scene);
                return gameObject;
            }
            public void Prepare() => Require(timeline.Prepare(), timeline.LastStatus);
            public void Sample(float seconds, bool expectActive = true)
            {
                animator.Play("Base Layer.Probe", 0, seconds / cue.motion.length); animator.Update(0);
                var state = animator.GetCurrentAnimatorStateInfo(0);
                Require(state.fullPathHash == Animator.StringToHash("Base Layer.Probe"), "Synthetic Animator did not enter its actual preview state.");
                Tick.Invoke(timeline, null);
                if (expectActive) Require(timeline.ActiveCueCount == 1, timeline.LastStatus);
            }
            public void Dispose()
            {
                if (actor != null) Object.DestroyImmediate(actor);
                if (container != null) Object.DestroyImmediate(container);
                if (material != null) Object.DestroyImmediate(material);
                if (effect != null) Object.DestroyImmediate(effect);
            }
        }
        static readonly MethodInfo Tick = typeof(EndfieldEffectTimeline).GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly int EffectTime = Shader.PropertyToID("_EffectTime"), Sentinel = Shader.PropertyToID("_SyntheticOtherConsumer");

        public static void Run() => Check(true);

        public static bool Check(bool exit = false)
        {
            string requested = Environment.GetEnvironmentVariable("ENDFIELD_EFFECT_TIMELINE_RESULTS");
            string output = Path.GetFullPath(string.IsNullOrWhiteSpace(requested) ? "TestResults/SeraphIntegration/EffectTimeline" : requested);
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            { Debug.LogError("Refusing nonempty effect timeline result directory: " + output); if (exit && Application.isBatchMode) EditorApplication.Exit(1); return false; }
            Directory.CreateDirectory(output);
            var report = new Report { utc = DateTime.UtcNow.ToString("o") };
            string temporaryAssets = null;
            Scene temporary = default;
            try
            {
                Require(Tick != null, "Timeline entrypoint is absent.");
                // A preview scene works even when batch mode starts with an
                // unsaved untitled scene. Never close, switch or save that scene.
                temporary = EditorSceneManager.NewPreviewScene();
                string name = "EffectTimelineSynthetic_" + Guid.NewGuid().ToString("N");
                temporaryAssets = "Assets/EndfieldLocal/" + name;
                Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/EndfieldLocal", name)), "Could not create the isolated synthetic asset folder.");
                var motion = new AnimationClip { name = "Synthetic two-second motion", frameRate = 50 };
                AnimationUtility.SetEditorCurve(motion, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.y"), AnimationCurve.Constant(0, 2, 0));
                AssetDatabase.CreateAsset(motion, temporaryAssets + "/Motion.anim");
                var controller = AnimatorController.CreateAnimatorControllerAtPath(temporaryAssets + "/Controller.controller");
                var state = controller.layers[0].stateMachine.AddState("Probe"); state.motion = motion;
                controller.layers[0].stateMachine.defaultState = state;
                AssetDatabase.SaveAssetIfDirty(controller);

                Reject(report, temporary, controller, motion, "missing_explicit_owner", f => f.timeline.effectContainer = null, "explicit effect container");
                Reject(report, temporary, controller, motion, "nonlegacy_property_clip", f => f.effect.legacy = false, "authored Legacy property clip");
                Reject(report, temporary, controller, motion, "root_outside_owner", f => f.root.transform.SetParent(null), "Effect cue rejected");
                Reject(report, temporary, controller, motion, "container_contains_actor", f => f.timeline.effectContainer = f.actor.transform, "Effect container rejected");
                Reject(report, temporary, controller, motion, "foreign_animator_owner", f => {
                    var foreign = f.NewObject("Foreign actor"); foreign.AddComponent<Animator>(); f.container.transform.SetParent(foreign.transform, false);
                }, "Effect container rejected");
                Reject(report, temporary, controller, motion, "nested_cue_roots", f => {
                    var nested = f.NewObject("Nested cue"); nested.transform.SetParent(f.root.transform, false);
                    f.timeline.cues = new[] { f.cue, Cue(nested, motion, null) };
                }, "may not contain one another");
                Reject(report, temporary, controller, motion, "automatic_seed", f => f.emitter.useAutoRandomSeed = true, "automatic random seed");
                Reject(report, temporary, controller, motion, "world_simulation", f => { var m = f.emitter.main; m.simulationSpace = ParticleSystemSimulationSpace.World; }, "world/custom simulation");
                Reject(report, temporary, controller, motion, "custom_simulation", f => { var m = f.emitter.main; m.customSimulationSpace = f.container.transform; m.simulationSpace = ParticleSystemSimulationSpace.Custom; }, "world/custom simulation");
                Reject(report, temporary, controller, motion, "distance_emission", f => { var m = f.emitter.emission; m.rateOverDistance = 1; }, "rate over distance");
                Reject(report, temporary, controller, motion, "inherited_velocity", f => { var m = f.emitter.inheritVelocity; m.enabled = true; }, "inherited emitter velocity");
                Reject(report, temporary, controller, motion, "skinned_emitter", f => { var m = f.emitter.shape; m.enabled = true; m.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer; }, "renderer/skinned emitter history");
                Reject(report, temporary, controller, motion, "external_forces", f => { var m = f.emitter.externalForces; m.enabled = true; }, "external forces");
                Reject(report, temporary, controller, motion, "world_velocity", f => { var m = f.emitter.velocityOverLifetime; m.enabled = true; m.space = ParticleSystemSimulationSpace.World; }, "world velocity over lifetime");
                Reject(report, temporary, controller, motion, "world_trails", f => { var m = f.emitter.trails; m.enabled = true; m.worldSpace = true; }, "world-space trails");
                Reject(report, temporary, controller, motion, "indexed_property_block", f => {
                    var b = new MaterialPropertyBlock(); b.SetFloat(Sentinel, 1); f.emitter.GetComponent<Renderer>().SetPropertyBlock(b, 0);
                }, "indexed material property blocks");
                Check(report, "optional_native_null_property_clip", () => {
                    using (var f = new Fixture(temporary, controller, motion))
                    {
                        // A destroyed Object is a real managed wrapper whose
                        // native pointer is null, like an optional deserialized
                        // Unity PPtr. ?. would still call SampleAnimation.
                        Object.DestroyImmediate(f.effect);
                        Require(!ReferenceEquals(f.cue.effectClip, null) && f.cue.effectClip == null, "Fixture did not establish Unity native-null semantics.");
                        f.Prepare(); f.Sample(.67f);
                        Require(f.timeline.ActiveParticleCount > 0, "Particle-only cue failed without a property clip.");
                        return "Unity native-null optional clip is skipped; particle-only source still simulates.";
                    }
                });
                Check(report, "local_seek_matches_natural_steps_and_rewind", () => {
                    using (var direct = new Fixture(temporary, controller, motion))
                    using (var stepped = new Fixture(temporary, controller, motion))
                    {
                        direct.Prepare(); stepped.Prepare(); direct.Sample(.67f);
                        Observe(report, "direct_seek_0.67", direct.emitter, direct.activation);
                        for (int i = 1; i <= 33; i++)
                        {
                            stepped.Sample(i * .02f);
                            if (i == 1 || i == 15 || i == 16 || i == 17 || i == 33)
                                Observe(report, "stepped_grid_" + i, stepped.emitter, stepped.activation);
                        }
                        stepped.Sample(.67f);
                        Observe(report, "stepped_exact_0.67", stepped.emitter, stepped.activation);
                        int count = CompareParticles(direct, stepped);
                        stepped.Sample(.17f); stepped.Sample(.67f); CompareParticles(direct, stepped);
                        Observe(report, "stepped_rewind_reseek_0.67", stepped.emitter, stepped.activation);
                        float fixedStep = Time.fixedDeltaTime;
                        try
                        {
                            Time.fixedDeltaTime = .02f;
                            using (var staticSeek = new Fixture(temporary, controller, motion))
                            using (var nativeReference = new Fixture(temporary, controller, motion))
                            {
                                staticSeek.cue.effectClip = null; staticSeek.Prepare(); staticSeek.Sample(.67f);
                                // Independent engine oracle for the static local
                                // emitter: one Unity fixed-step simulation call,
                                // without preparing/ticking its Timeline.
                                nativeReference.emitter.Simulate(.66f, false, true, true);
                                Observe(report, "static_timeline_seek_0.67", staticSeek.emitter, staticSeek.activation);
                                Observe(report, "independent_native_static_0.66", nativeReference.emitter, nativeReference.activation);
                                Require(CompareParticles(staticSeek.emitter, nativeReference.emitter) > 0,
                                    "Independent native particle reference was empty.");
                                // Independently exercise the inactive-to-active
                                // engine transition using the real activation
                                // curve, without Prepare/Tick or forced activation.
                                nativeReference.activation.Simulate(0, false, true, false);
                                Observe(report, "native_activation_initialized_inactive", nativeReference.activation);
                                nativeReference.effect.SampleAnimation(nativeReference.root, .32f);
                                nativeReference.activation.Pause(false);
                                Observe(report, "native_activation_clip_0.32_paused", nativeReference.activation);
                                nativeReference.activation.Simulate(.36f, false, false, true);
                                Observe(report, "native_activation_continue_0.36", nativeReference.activation);
                                nativeReference.activation.Simulate(.36f, false, true, true);
                                Observe(report, "native_activation_restart_0.36", nativeReference.activation);
                                Require(nativeReference.activation.particleCount > 0,
                                    "Independent native activation reference was empty after clip activation and restart.");
                                Require(CompareParticles(direct.activation, nativeReference.activation) > 0,
                                    "The Timeline activation did not match the independent restarted Unity engine reference.");
                            }
                        }
                        finally { Time.fixedDeltaTime = fixedStep; }
                        Require(count > 0 && direct.activation.particleCount > 0,
                            "A vacuous empty particle comparison is not accepted: direct main=" + direct.emitter.particleCount
                            + ", direct activation=" + direct.activation.particleCount + ", stepped main=" + stepped.emitter.particleCount
                            + ", stepped activation=" + stepped.activation.particleCount + "; see particleObservations for engine references.");
                        return "Direct seek, 33 fixed natural steps plus remainder, and rewind/reseek agree for " + count
                            + " live local particles; a static emitter also matches an independent Unity.Simulate(.66,fixedTimeStep=true) reference that never ticks Timeline (position/velocity/lifetime/size/color/seed, tolerance1e-5).";
                    }
                });
                Check(report, "irregular_frame_history_is_independent", () => {
                    using (var direct = new Fixture(temporary, controller, motion))
                    using (var irregular = new Fixture(temporary, controller, motion))
                    {
                        direct.Prepare(); irregular.Prepare(); direct.Sample(.67f);
                        foreach (float t in new[] { .011f, .037f, .102f, .119f, .294f, .315f, .497f, .661f, .67f }) irregular.Sample(t);
                        int count = CompareParticles(direct, irregular);
                        Require(count > 0 && direct.activation.particleCount > 0, "Irregular-history comparison must contain emitted activation particles.");
                        foreach (bool betweenGridPoints in new[] { false, true })
                        {
                            using (var pulseDirect = new Fixture(temporary, controller, motion))
                            using (var pulseIrregular = new Fixture(temporary, controller, motion))
                            {
                                SetActivationPulse(pulseDirect.effect, betweenGridPoints);
                                SetActivationPulse(pulseIrregular.effect, betweenGridPoints);
                                pulseDirect.Prepare(); pulseIrregular.Prepare(); pulseDirect.Sample(.67f);
                                foreach (float t in new[] { .119f, .294f, .295f, .305f, .315f, .497f, .67f })
                                {
                                    pulseIrregular.Sample(t);
                                    if (t == .305f || t == .315f)
                                        Observe(report, "reactivation_" + (betweenGridPoints ? "subgrid" : "grid") + "_" + t,
                                            pulseIrregular.emitter, pulseIrregular.activation);
                                }
                                Require(CompareParticles(pulseDirect, pulseIrregular) > 0 && pulseDirect.activation.particleCount > 0,
                                    "Animation deactivation/reactivation changed results with prior viewer sample times.");
                                pulseIrregular.Sample(.17f); pulseIrregular.Sample(.67f);
                                Require(CompareParticles(pulseDirect, pulseIrregular) > 0,
                                    "Reactivated particles did not survive rewind/reseek consistently.");
                                Observe(report, "reactivation_" + (betweenGridPoints ? "subgrid" : "grid") + "_rewind_reseek",
                                    pulseIrregular.emitter, pulseIrregular.activation);
                            }
                        }
                        return count + " live particle states match despite irregular preceding viewer frames; grid and fractional-only deactivation/reactivation also match direct seek and rewind, including native particle clocks.";
                    }
                });
                Check(report, "final_activation_is_paused", () => {
                    using (var f = new Fixture(temporary, controller, motion))
                    {
                        f.Prepare(); f.Sample(.305f); Require(!f.activation.gameObject.activeSelf, "Activation curve was not sampled before its key.");
                        f.Sample(.315f); Require(f.activation.gameObject.activeInHierarchy, "Activation curve did not enable playOnAwake child in the fractional remainder.");
                        foreach (var system in f.root.GetComponentsInChildren<ParticleSystem>(true))
                            if (system.gameObject.activeInHierarchy) Require(system.isPaused && !system.isPlaying, "A final activation left autonomous particle playback running.");
                        f.Sample(.32f); f.Sample(.4f);
                        Require(f.activation.particleCount > 0 && Mathf.Abs(f.activation.time - .1f) < .00001f,
                            "Fractional final-sample activation missed initialization before the next full simulation step.");
                        return "The .31 activation key falls after the .30 simulation grid; exact .315 sampling pauses every active system, and the following .32/.4 samples emit with a .1-second activation clock.";
                    }
                });
                Check(report, "wide_block_preserved_without_index_shadow", () => {
                    using (var f = new Fixture(temporary, controller, motion))
                    {
                        var renderer = f.emitter.GetComponent<Renderer>(); var b = new MaterialPropertyBlock();
                        b.SetFloat(Sentinel, 7); renderer.SetPropertyBlock(b); f.Prepare(); f.Sample(.27f);
                        renderer.GetPropertyBlock(b); Require(b.GetFloat(Sentinel) == 7 && Mathf.Abs(b.GetFloat(EffectTime) - 3.27f) < .00001f, "Wide property block was not preserved.");
                        b.SetFloat(Sentinel, 11); renderer.SetPropertyBlock(b); f.Sample(.29f);
                        renderer.GetPropertyBlock(b); Require(b.GetFloat(Sentinel) == 11 && Mathf.Abs(b.GetFloat(EffectTime) - 3.29f) < .00001f, "Later wide-consumer updates were shadowed.");
                        b.Clear(); renderer.GetPropertyBlock(b, 0); Require(b.isEmpty, "Timeline created an indexed shadow block.");
                        return "Existing and later renderer-wide properties survive; _EffectTime updates and indexed block stays empty.";
                    }
                });
                Check(report, "late_index_block_fails_closed", () => {
                    using (var f = new Fixture(temporary, controller, motion))
                    {
                        f.Prepare(); f.Sample(.12f); var b = new MaterialPropertyBlock(); b.SetFloat(Sentinel, 5);
                        f.emitter.GetComponent<Renderer>().SetPropertyBlock(b, 0); f.Sample(.14f, false);
                        Require(f.timeline.ActiveCueCount == 0 && !f.root.activeSelf && f.timeline.LastStatus.Contains("indexed material property blocks"), "A late indexed consumer did not stop the incompatible cue.");
                        return "An indexed consumer added after Prepare is detected at evaluation and the owned cue is stopped.";
                    }
                });
                Check(report, "changed_cue_reference_does_not_disable_foreign_root", () => {
                    using (var f = new Fixture(temporary, controller, motion))
                    {
                        f.Prepare(); f.Sample(.12f); var foreign = f.NewObject("Foreign root must stay active");
                        f.cue.root = foreign; Require(!f.timeline.Prepare(), "Rebuilding an out-of-owner cue unexpectedly succeeded.");
                        Require(foreign.activeSelf, "Stopping the old playback followed a mutated Cue.root into a foreign object.");
                        return "Playback retains its prepared owned root while authoring references change; foreign object stays active.";
                    }
                });
                Check(report, "sparse_cues_are_safe", () => {
                    using (var f = new Fixture(temporary, controller, motion))
                    {
                        f.timeline.cues = new[] { null, f.cue };
                        f.Prepare();
                        Require(f.timeline.VariantIds.Length == 2 && f.timeline.VariantIds[0] == "Effect", "Sparse cue labels were not stable.");
                        Require(!f.timeline.SetVariant(0), "A null sparse cue was accepted as a variant.");
                        Require(f.timeline.SetVariant(1) && f.timeline.cues[1].previewEnabled, "The valid sparse cue could not be selected.");
                        return "Null cue entries are ignored by preparation and cannot be selected through the variant API.";
                    }
                });
                Check(report, "rejected_variant_restores_previous", () => {
                    using (var f = new Fixture(temporary, controller, motion))
                    {
                        f.Prepare();
                        var rejectedRoot = f.NewObject("Rejected variant"); rejectedRoot.transform.SetParent(f.container.transform, false);
                        var rejected = Cue(rejectedRoot, motion, null); rejected.nativeComponentsVerified = false;
                        f.timeline.cues = new[] { f.cue, rejected };
                        Require(!f.timeline.SetVariant(1), "An unverified variant was accepted.");
                        Require(f.timeline.cues[0].previewEnabled && !f.timeline.cues[1].previewEnabled,
                            "A rejected variant did not restore the last valid selection.");
                        Require(f.timeline.Prepare(), "Restored valid variant did not prepare.");
                        return "A failed variant switch restores the previous cue and leaves the timeline prepared.";
                    }
                });
                Check(report, "character_switch_clears_unprepared_roots", () => {
                    using (var f = new Fixture(temporary, controller, motion))
                    {
                        f.root.SetActive(true);
                        f.timeline.ClearForCharacterSwitch();
                        Require(!f.root.activeSelf && f.timeline.ActiveCueCount == 0 && f.timeline.ActiveParticleCount == 0,
                            "Character switch cleanup left an unprepared cue root active.");
                        return "Character switch cleanup disables authored roots even before a playback cache exists.";
                    }
                });
                report.passed = report.cases.Count == 26 && report.cases.All(c => c.passed);
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                if (temporary.IsValid() && temporary.isLoaded) EditorSceneManager.ClosePreviewScene(temporary);
                if (!string.IsNullOrEmpty(temporaryAssets) && temporaryAssets.StartsWith("Assets/EndfieldLocal/EffectTimelineSynthetic_", StringComparison.Ordinal)) AssetDatabase.DeleteAsset(temporaryAssets);
                File.WriteAllText(Path.Combine(output, "effect-timeline-synthetic.json"), JsonUtility.ToJson(report, true));
                Debug.Log("ENDFIELD_EFFECT_TIMELINE_SYNTHETIC " + (report.passed ? "PASS" : "FAIL") + " cases=" + report.cases.Count);
                if (exit && Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
            return report.passed;
        }
        static void Reject(Report report, Scene scene, RuntimeAnimatorController controller, AnimationClip motion, string name, Action<Fixture> configure, string reason)
            => Check(report, name, () => { using (var f = new Fixture(scene, controller, motion)) { configure(f); Require(!f.timeline.Prepare(), "Unsupported configuration was accepted."); Require(f.timeline.LastStatus.Contains(reason), "Unexpected rejection: " + f.timeline.LastStatus); return f.timeline.LastStatus; } });
        static void Check(Report report, string name, Func<string> check)
        {
            var entry = new Case { name = name }; report.cases.Add(entry);
            try { entry.detail = check(); entry.passed = true; }
            catch (Exception error) { entry.error = error.ToString(); Debug.LogWarning("Synthetic effect case failed: " + name + ": " + error.Message); }
        }
        static void Observe(Report report, string label, params ParticleSystem[] systems)
        {
            foreach (var system in systems)
                report.particleObservations.Add(new ParticleObservation {
                    label = label, system = system.name, count = system.particleCount, time = system.time,
                    activeSelf = system.gameObject.activeSelf, activeInHierarchy = system.gameObject.activeInHierarchy,
                    playing = system.isPlaying, paused = system.isPaused, emitting = system.isEmitting,
                    emissionEnabled = system.emission.enabled, previewScene = EditorSceneManager.IsPreviewScene(system.gameObject.scene) });
        }
        static void SetActivationPulse(AnimationClip effect, bool betweenGridPoints)
        {
            float off = betweenGridPoints ? .301f : .29f;
            float on = betweenGridPoints ? .309f : .31f;
            AnimationUtility.SetEditorCurve(effect, EditorCurveBinding.FloatCurve("ActivationEmitter", typeof(GameObject), "m_IsActive"),
                new AnimationCurve(new Keyframe(0, 0, float.PositiveInfinity, float.PositiveInfinity),
                    new Keyframe(.11f, 1, float.PositiveInfinity, float.PositiveInfinity),
                    new Keyframe(off, 0, float.PositiveInfinity, float.PositiveInfinity),
                    new Keyframe(on, 1, float.PositiveInfinity, float.PositiveInfinity),
                    new Keyframe(2, 1, float.PositiveInfinity, float.PositiveInfinity)));
        }
        static EndfieldEffectTimeline.Cue Cue(GameObject root, AnimationClip motion, AnimationClip effect) => new EndfieldEffectTimeline.Cue {
            root = root, motion = motion, effectClip = effect, sourceMotionId = "synthetic_probe", previewState = "Base Layer.Probe", duration = 2, shaderTimeOffset = 3,
            sourceEvidence = "Synthetic fixture; no source-game verification claimed.", attachmentEvidence = "Explicit stationary synthetic container.",
            shaderTimeEvidence = "Synthetic offset3 + isolated motion seconds.", nativeComponentsVerified = true, materialVariantsVerified = true };
        static ParticleSystem Particle(string name, Transform parent, Material material, uint seed)
        {
            var go = EditorUtility.CreateGameObjectWithHideFlags(name, HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
            go.transform.SetParent(parent, false); var system = go.AddComponent<ParticleSystem>();
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.loop = false; main.duration = 2;
            main.startLifetime = 1.2f; main.startSpeed = .5f; main.startSize = .1f; main.gravityModifier = 0;
            main.prewarm = false; main.stopAction = ParticleSystemStopAction.None; main.playOnAwake = true; main.maxParticles = 256;
            var emission = system.emission; emission.enabled = true; emission.rateOverTime = 20; emission.rateOverDistance = 0;
            var shape = system.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .1f;
            system.useAutoRandomSeed = false; system.randomSeed = seed; system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material; return system;
        }
        static int CompareParticles(Fixture a, Fixture b) => CompareParticles(a.emitter, b.emitter) + CompareParticles(a.activation, b.activation);
        static int CompareParticles(ParticleSystem a, ParticleSystem b)
        {
            Require(Mathf.Abs(a.time - b.time) < 1e-5f, "Particle clock differs for " + a.name + ": " + a.time + " vs " + b.time);
            var aa = new ParticleSystem.Particle[a.particleCount]; var bb = new ParticleSystem.Particle[b.particleCount];
            int count = a.GetParticles(aa); Require(count == b.GetParticles(bb), "Particle count differs for " + a.name);
            Array.Sort(aa, (x, y) => x.randomSeed.CompareTo(y.randomSeed)); Array.Sort(bb, (x, y) => x.randomSeed.CompareTo(y.randomSeed));
            for (int i = 0; i < count; i++)
                Require(aa[i].randomSeed == bb[i].randomSeed && (aa[i].position - bb[i].position).sqrMagnitude < 1e-10f
                    && (aa[i].velocity - bb[i].velocity).sqrMagnitude < 1e-10f && Mathf.Abs(aa[i].remainingLifetime - bb[i].remainingLifetime) < 1e-5f
                    && Mathf.Abs(aa[i].startLifetime - bb[i].startLifetime) < 1e-5f && Mathf.Abs(aa[i].startSize - bb[i].startSize) < 1e-5f
                    && aa[i].startColor.Equals(bb[i].startColor), "Particle state differs for " + a.name + " seed=" + aa[i].randomSeed);
            return count;
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
