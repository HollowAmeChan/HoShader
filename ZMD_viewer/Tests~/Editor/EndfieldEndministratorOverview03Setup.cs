using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Registers the exact overview_03 source root as a second,
    /// independently owned cue beside the existing overview_04 cue.</summary>
    public static class EndfieldEndministratorOverview03Setup
    {
        public const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        public const string CharacterId = "chr_0003_endminf";
        public const string MotionId = "A_actor_endminf_ui_overview_start";
        public const string RootName = "P_fxui_endminm003_overview_03";
        const string RootIdentity = "CAB-5eb203587bcaa0328a08de4960faeb59:6277198576094749248";
        const string ExistingRootName = "P_fxui_endminm003_overview_04";
        const string ContainerName = "Endministrator Audited Overview Effects";
        const string SequencePath = "Assets/EndfieldLocal/Endministrator/Effects/Original/sequence-evidence.json";
        const string DefaultPrefab = "Assets/EndfieldLocal/Endministrator/Effects/GeneratedOverview03V6/Prefabs/P_fxui_endminm003_overview_03.prefab";

        [Serializable] sealed class CueSource
        { public string sourceState, effectName, exactPrefabIdentity, mountPoint; public int isScreenFx, isStationaryPosition, shouldFollowRotation, finishWhenExit; }
        [Serializable] sealed class Logic { public float duration, delay, randomDelay; public int isLoop, autoFade, timeScaleMode; }
        [Serializable] sealed class Setting { public string root, path; public Logic effectLogicCfg; }
        [Serializable] sealed class Sequence { public string schema; public CueSource[] stateCues; public Setting[] effectSettings; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-endministrator-overview03-scene-setup-v1", scene = ScenePath, characterId = CharacterId;
            public string error, prefab, sourceRootIdentity = RootIdentity;
            public string boundary = "Registers exact overview_03 source-space prefab as an additional local cue beside overview_04. Original particle/material/mesh inputs are preserved; source spawn basis, global shader phase and full sequence parity remain unverified.";
            public bool passed, saved, reopened, bindingValid, existingOverview04Preserved, overview03SourceVerified, timelinePrepared;
            public int cueCount, overview03ParticleSystems, overview03Renderers;
            public float effectDuration, effectDelay;
        }

        public static void RunBatch()
        {
            string output = Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_OVERVIEW03_SETUP_RESULTS")
                ?? "TestResults/EndministratorEffects/Overview03SetupV1";
            string prefab = Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_OVERVIEW03_PREFAB") ?? DefaultPrefab;
            Install(prefab, output);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        public static void Install(string prefabPath, string output)
        {
            Directory.CreateDirectory(output);
            var report = new Report { prefab = prefabPath };
            try
            {
                Need(File.Exists(SequencePath), "Exact sequence source is missing.");
                var sequence = JsonUtility.FromJson<Sequence>(File.ReadAllText(SequencePath));
                Need(sequence != null && sequence.schema == "endfield-endministrator-effect-sequence-sources-v1", "Exact sequence source schema changed.");
                var source = sequence.stateCues.Single(c => c.exactPrefabIdentity == RootIdentity);
                var setting = sequence.effectSettings.Single(s => s.root == RootIdentity && s.path == "").effectLogicCfg;
                Need(source.sourceState == "Base Layer.Overview.FromOveview" && source.effectName == RootName
                    && source.mountPoint == "" && source.isScreenFx == 0 && source.isStationaryPosition == 1
                    && source.shouldFollowRotation == 1 && source.finishWhenExit == 1, "overview_03 source attachment policy changed.");
                Need(setting.duration == 10f && setting.delay == 0f && setting.randomDelay == 0f
                    && setting.isLoop == 0 && setting.autoFade == 0 && setting.timeScaleMode == 0, "overview_03 scheduling changed.");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Need(prefab != null && prefab.name == RootName
                    && prefab.GetComponentsInChildren<ParticleSystem>(true).Length == 6
                    && prefab.GetComponentsInChildren<Renderer>(true).Length == 6, "Exact overview_03 prefab is incomplete.");
                report.overview03SourceVerified = true; report.effectDuration = setting.duration; report.effectDelay = setting.delay;

                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = FindViewer(scene);
                var actor = viewer.characters.Single(c => c?.definition?.characterId == CharacterId);
                var motion = actor.definition.motions.Single(m => m.id == MotionId);
                Need(motion.IsPlayable && actor.animator != null, "The exact overview body motion is unavailable.");
                bool wasActive = actor.root.activeSelf;
                actor.root.SetActive(true); actor.animator.Rebind(); actor.animator.Update(0f);
                Need(actor.animator.HasState(0, Animator.StringToHash("Base Layer." + motion.clip.name)), "Overview body Animator state is unavailable.");
                var timeline = actor.root.GetComponent<EndfieldEffectTimeline>();
                var binding = actor.root.GetComponent<EndfieldEffectBinding>();
                var container = actor.root.transform.Find(ContainerName);
                Need(timeline != null && binding != null && binding.characterId == CharacterId && container != null
                    && timeline.effectContainer == container, "Existing overview04 effect binding is required before adding overview03.");
                var existing04 = container.Find(ExistingRootName);
                Need(existing04 != null && timeline.cues.Any(c => c != null && c.root == existing04.gameObject), "Existing overview04 cue was not preserved.");
                report.existingOverview04Preserved = true;
                var existingCue04 = timeline.cues.Single(c => c != null && c.root == existing04.gameObject);
                existingCue04.variantId = "overview04"; existingCue04.previewEnabled = true;

                var root = container.Find(RootName)?.gameObject;
                var cue = timeline.cues.FirstOrDefault(c => c != null && c.root != null && c.root.name == RootName);
                if (root == null)
                {
                    root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    root.transform.SetParent(container, false); root.name = RootName; root.SetActive(false);
                }
                Need(root.transform.IsChildOf(container), "overview_03 root escaped the owned effect container.");
                if (cue == null)
                {
                    cue = new EndfieldEffectTimeline.Cue {
                        sourceMotionId = MotionId, motion = motion.clip, previewState = "Base Layer." + motion.clip.name,
                        root = root, variantId = "overview03", previewEnabled = false, effectClip = null, delay = setting.delay, duration = setting.duration, shaderTimeOffset = 0f,
                        sourceEvidence = SequencePath + "; exact root=" + RootIdentity + "; 6 exact PS/renderer PPtr bindings.",
                        attachmentEvidence = "Original state has stationary=1, empty mount, followRotation=1. Viewer uses the existing audited actor-local effect container; original spawn-frame world basis remains unverified.",
                        shaderTimeEvidence = "Local elapsed seconds, phase zero: explicit Viewer default, not recovered original global shader phase.",
                        nativeComponentsVerified = true, materialVariantsVerified = true
                    };
                    var cues = timeline.cues.ToList(); cues.Add(cue); timeline.cues = cues.ToArray();
                }
                else
                {
                    Need(cue.root == root && cue.motion == motion.clip && cue.duration == setting.duration && cue.delay == setting.delay,
                        "Existing overview_03 cue differs from the exact source contract.");
                    cue.variantId = "overview03"; cue.previewEnabled = false;
                }
                timeline.animator = actor.animator; timeline.effectContainer = container; timeline.visualEnabled = true;
                binding.timeline = timeline; binding.sourceSequence = "endfield-endministrator-overview03-and-overview04-exact-particle-roots-v1";
                binding.sourceEvidence = SequencePath + "; overview03 and overview04 exact source roots; no other roots registered.";
                Need(timeline.Prepare() && binding.IsValid, "Timeline rejected the combined overview cues: " + timeline.LastStatus);
                report.timelinePrepared = true; report.cueCount = timeline.cues.Length;
                report.overview03ParticleSystems = root.GetComponentsInChildren<ParticleSystem>(true).Length;
                report.overview03Renderers = root.GetComponentsInChildren<Renderer>(true).Length;
                actor.root.SetActive(wasActive);
                EditorUtility.SetDirty(timeline); EditorUtility.SetDirty(binding); AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene); Need(EditorSceneManager.SaveScene(scene, ScenePath), "Formal scene save failed."); report.saved = true;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                actor = FindViewer(scene).characters.Single(c => c?.definition?.characterId == CharacterId);
                timeline = actor.root.GetComponent<EndfieldEffectTimeline>(); binding = actor.root.GetComponent<EndfieldEffectBinding>();
                root = actor.root.transform.Find(ContainerName + "/" + RootName)?.gameObject;
                report.reopened = root != null && timeline != null && timeline.cues.Length == 2 && binding != null && binding.IsValid;
                report.bindingValid = report.reopened && timeline.cues.Any(c => c != null && c.root == root);
                report.cueCount = timeline != null && timeline.cues != null ? timeline.cues.Length : 0;
                report.passed = report.saved && report.reopened && report.bindingValid && report.existingOverview04Preserved && report.overview03SourceVerified && report.timelinePrepared;
                Need(report.passed, "Saved overview03 binding did not survive reopening.");
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally { File.WriteAllText(Path.Combine(output, "scene-overview03-setup.json"), JsonUtility.ToJson(report, true)); }
        }

        static EndfieldViewerController FindViewer(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<EndfieldViewerController>(true)).Single();
        static void Need(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
    }
}
