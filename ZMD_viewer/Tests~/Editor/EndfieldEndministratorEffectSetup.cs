using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Publishes one exact particle-only source root into the sole Viewer.
    /// Other Endministrator cues remain explicitly unregistered.</summary>
    public static class EndfieldEndministratorEffectSetup
    {
        public const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        public const string CharacterId = "chr_0003_endminf";
        public const string MotionId = "A_actor_endminf_ui_overview_start";
        public const string RootName = "P_fxui_endminm003_overview_04";
        const string RootIdentity = "CAB-7531196c6b7978a640fb61d6a93463b9:-3166230417407544182";
        const string Overview03PrefabPath = "Assets/EndfieldLocal/Endministrator/Effects/GeneratedOverview03V6/Prefabs/P_fxui_endminm003_overview_03.prefab";
        const string Overview03RootIdentity = "CAB-5eb203587bcaa0328a08de4960faeb59:6277198576094749248";
        const string Overview03RootName = "P_fxui_endminm003_overview_03";
        const string ContainerName = "Endministrator Audited Overview Effects";
        const string SequencePath = "Assets/EndfieldLocal/Endministrator/Effects/Original/sequence-evidence.json";
        [Serializable] sealed class CueSource
        { public string sourceState, effectName, exactPrefabIdentity, mountPoint; public int isScreenFx, isStationaryPosition, shouldFollowRotation, finishWhenExit; }
        [Serializable] sealed class Logic { public float duration, delay, randomDelay; public int isLoop, autoFade, timeScaleMode; }
        [Serializable] sealed class Setting { public string root, path; public Logic effectLogicCfg; }
        [Serializable] sealed class Sequence { public string schema; public CueSource[] stateCues; public Setting[] effectSettings; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-endministrator-overview04-scene-setup-v1", scene = ScenePath, characterId = CharacterId;
            public string error, prefab, sourceRootIdentity = RootIdentity;
            public string boundary = "One of four exact overview source roots. Original source PS delays and EffectSetting lifetime are preserved. Explicit actor-local C basis and local shader clock are Viewer adapters; original spawn-frame world basis, global shader phase and full source sequence parity remain unverified.";
            public bool passed, saved, reopened, stagePersisted, featurePersisted, sourceInputsReadback, renderParityVerified, fullSequenceVerified;
            public int cueCount, particleSystems, renderers;
            public float bodyDuration, originalBodyDuration = 5.866667f, effectDuration, effectDelay;
        }

        public static void Install(string prefabPath, string output)
        {
            var report = new Report { prefab = prefabPath };
            Directory.CreateDirectory(output);
            try
            {
                var sequence = JsonUtility.FromJson<Sequence>(File.ReadAllText(SequencePath));
                Need(sequence.schema == "endfield-endministrator-effect-sequence-sources-v1", "Exact sequence source missing.");
                var source = sequence.stateCues.Single(c => c.exactPrefabIdentity == RootIdentity);
                var setting = sequence.effectSettings.Single(s => s.root == RootIdentity && s.path == "").effectLogicCfg;
                Need(source.sourceState == "Base Layer.Overview.FromOveview" && source.effectName == RootName
                    && source.mountPoint == "" && source.isScreenFx == 0 && source.isStationaryPosition == 1
                    && source.shouldFollowRotation == 1 && source.finishWhenExit == 1, "Source state/attachment policy changed; review required.");
                Need(setting.duration == 10f && setting.delay == 0f && setting.randomDelay == 0f && setting.isLoop == 0
                    && setting.autoFade == 0 && setting.timeScaleMode == 0, "Unreviewed source EffectSetting scheduling.");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                var overview03Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Overview03PrefabPath);
                Need(prefab != null && prefab.name == RootName && prefab.GetComponentsInChildren<ParticleSystem>(true).Length == 13
                    && prefab.GetComponentsInChildren<Renderer>(true).Length == 13, "Exact overview04 prefab is incomplete.");
                Need(overview03Prefab != null && overview03Prefab.name == Overview03RootName
                    && overview03Prefab.GetComponentsInChildren<ParticleSystem>(true).Length == 6
                    && overview03Prefab.GetComponentsInChildren<Renderer>(true).Length == 6, "Exact overview03 prefab is incomplete.");
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = FindViewer(scene);
                var actor = viewer.characters.Single(c => c?.definition?.characterId == CharacterId);
                var motion = actor.definition.motions.Single(m => m.id == MotionId);
                Need(motion.IsPlayable && actor.animator != null, "The existing body motion is unavailable.");
                // An inactive actor's Animator has not initialized its states
                // when a saved scene is opened by batchmode. Initialize the
                // existing controller before checking HasState; restore scene
                // activation before saving so registration does not select it.
                bool wasActive = actor.root.activeSelf;
                actor.root.SetActive(true); actor.animator.Rebind(); actor.animator.Update(0f);
                Need(actor.animator.HasState(0, Animator.StringToHash("Base Layer." + motion.clip.name)),
                    "Initialized body controller has no exact Viewer state: Base Layer." + motion.clip.name);
                var timeline = actor.root.GetComponent<EndfieldEffectTimeline>();
                var binding = actor.root.GetComponent<EndfieldEffectBinding>();
                var container = actor.root.transform.Find(ContainerName);
                var source03 = sequence.stateCues.Single(c => c.exactPrefabIdentity == Overview03RootIdentity);
                var setting03 = sequence.effectSettings.Single(s => s.root == Overview03RootIdentity && s.path == "").effectLogicCfg;
                Need(source03.sourceState == "Base Layer.Overview.FromOveview" && source03.effectName == Overview03RootName
                    && source03.mountPoint == "" && source03.isScreenFx == 0 && source03.isStationaryPosition == 1
                    && source03.shouldFollowRotation == 1 && source03.finishWhenExit == 1
                    && setting03.duration == 10f && setting03.delay == 0f && setting03.isLoop == 0,
                    "Overview03 source cue/scheduling policy changed; review required.");
                if (container != null)
                {
                    Need(timeline != null && binding != null && binding.characterId == CharacterId && timeline.effectContainer == container
                        && container.childCount >= 1 && container.GetChild(0).name == RootName, "Existing effect ownership differs; refusing replacement.");
                    for (int i = container.childCount - 1; i >= 0; i--) Object.DestroyImmediate(container.GetChild(i).gameObject);
                }
                else
                {
                    Need(timeline == null && binding == null, "Another effect binding already owns this actor.");
                    var go = new GameObject(ContainerName); SceneManager.MoveGameObjectToScene(go, scene);
                    container = go.transform; container.SetParent(actor.root.transform, false);
                    timeline = actor.root.AddComponent<EndfieldEffectTimeline>(); binding = actor.root.AddComponent<EndfieldEffectBinding>();
                }
                container.localPosition = Vector3.zero; container.localScale = Vector3.one;
                container.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                root.transform.SetParent(container, false); root.name = RootName; root.SetActive(false);
                var root03 = (GameObject)PrefabUtility.InstantiatePrefab(overview03Prefab, scene);
                root03.transform.SetParent(container, false); root03.name = Overview03RootName; root03.SetActive(false);
                timeline.animator = actor.animator; timeline.effectContainer = container; timeline.visualEnabled = true;
                timeline.cues = new[] { new EndfieldEffectTimeline.Cue {
                    sourceMotionId = MotionId, motion = motion.clip, previewState = "Base Layer." + motion.clip.name, root = root,
                    variantId = "overview04", previewEnabled = true,
                    effectClip = null, delay = setting.delay, duration = setting.duration, shaderTimeOffset = 0f,
                    sourceEvidence = SequencePath + "; exact root=" + RootIdentity + "; original EffectSetting; 13 exact PS/renderer PPtr bindings.",
                    attachmentEvidence = "Original state has stationary=1, empty mount, followRotation=1. Isolated Viewer stages the source root in an explicitly owned actor-local C=diag(-1,1,-1) container; original spawn-frame world transform remains unverified.",
                    shaderTimeEvidence = "Local elapsed seconds, phase zero: explicit Viewer default, not recovered original global shader phase. Original PS startDelay 2.57-2.97 seconds is retained separately.",
                    nativeComponentsVerified = true, materialVariantsVerified = true
                }, new EndfieldEffectTimeline.Cue {
                    sourceMotionId = MotionId, motion = motion.clip, previewState = "Base Layer." + motion.clip.name, root = root03,
                    variantId = "overview03", previewEnabled = false,
                    effectClip = null, delay = setting03.delay, duration = setting03.duration, shaderTimeOffset = 0f,
                    sourceEvidence = SequencePath + "; exact root=" + Overview03RootIdentity + "; original EffectSetting; 6 exact PS/renderer PPtr bindings.",
                    attachmentEvidence = "Original state has stationary=1, empty mount, followRotation=1. Isolated Viewer stages overview03 in the same explicitly owned actor-local container.",
                    shaderTimeEvidence = "Local elapsed seconds, phase zero: explicit Viewer default, not recovered original global shader phase.",
                    nativeComponentsVerified = true, materialVariantsVerified = true
                }};
                binding.characterId = CharacterId; binding.timeline = timeline;
                binding.sourceSequence = "endfield-endministrator-overview03-overview04-variant-roots-v1";
                binding.sourceEvidence = SequencePath + "; overview03 and overview04 are explicit mutually-exclusive Viewer variants; other source roots remain unregistered.";
                Need(timeline.Prepare() && binding.IsValid, "Timeline rejected overview04: " + timeline.LastStatus);
                Need(EndfieldEffectPlayerProbe.EndministratorSourceInputs(timeline), "Original PS sentinel/mesh/material read-back failed.");
                var camera = actor.controls.previewCamera;
                var renderer = RendererData(camera);
                Need(renderer.rendererFeatures.OfType<EndfieldEffectRendererFeature>().Count() == 1
                    && renderer.rendererFeatures.OfType<EndfieldEffectRendererFeature>().Single().isActive, "Existing shared effect Feature is unavailable.");
                var stage = camera.GetComponent<EndfieldEffectStage>() ?? camera.gameObject.AddComponent<EndfieldEffectStage>();
                stage.visualEnabled = stage.beforeDoFEnabled = stage.afterDoFEnabled = true; stage.layerMask = -1;
                stage.stageEvidence = "Exact Endministrator overview04 source materials choose before/after native DoF individually via _RenderTransparentAfterDOF; same shared Effect Shader and renderer Feature.";
                actor.root.SetActive(wasActive);
                EditorUtility.SetDirty(timeline); EditorUtility.SetDirty(binding); EditorUtility.SetDirty(stage);
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
                Need(EditorSceneManager.SaveScene(scene, ScenePath), "Formal scene save failed."); report.saved = true;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                actor = FindViewer(scene).characters.Single(c => c?.definition?.characterId == CharacterId);
                timeline = actor.root.GetComponent<EndfieldEffectTimeline>(); binding = actor.root.GetComponent<EndfieldEffectBinding>();
                stage = actor.controls.previewCamera.GetComponent<EndfieldEffectStage>();
                report.reopened = binding != null && binding.IsValid && timeline != null && timeline.cues.Length == 2
                    && timeline.cues.Count(c => c != null && c.previewEnabled) == 1;
                report.sourceInputsReadback = report.reopened && EndfieldEffectPlayerProbe.EndministratorSourceInputs(timeline);
                report.stagePersisted = stage != null && stage.visualEnabled && stage.beforeDoFEnabled && stage.afterDoFEnabled;
                report.featurePersisted = RendererData(actor.controls.previewCamera).rendererFeatures.OfType<EndfieldEffectRendererFeature>().Count() == 1;
                report.cueCount = timeline.cues.Length; report.particleSystems = timeline.cues.Sum(c => c.root.GetComponentsInChildren<ParticleSystem>(true).Length);
                report.renderers = timeline.cues.Sum(c => c.root.GetComponentsInChildren<Renderer>(true).Length);
                report.bodyDuration = timeline.cues[0].motion.length; report.effectDuration = setting.duration; report.effectDelay = setting.delay;
                report.passed = report.saved && report.reopened && report.sourceInputsReadback && report.stagePersisted && report.featurePersisted;
                Need(report.passed, "Saved overview04 binding did not survive reopening.");
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally { File.WriteAllText(Path.Combine(output, "scene-effect-setup.json"), JsonUtility.ToJson(report, true)); }
        }

        static EndfieldViewerController FindViewer(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<EndfieldViewerController>(true)).Single();
        public static UniversalRendererData RendererData(Camera camera)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Need(pipeline != null && camera != null, "Saved URP pipeline/camera missing.");
            var serialized = new SerializedObject(pipeline);
            int index = new SerializedObject(camera.GetUniversalAdditionalCameraData()).FindProperty("m_RendererIndex").intValue;
            if (index < 0) index = serialized.FindProperty("m_DefaultRendererIndex").intValue;
            var list = serialized.FindProperty("m_RendererDataList");
            Need(list != null && index >= 0 && index < list.arraySize, "Saved renderer index invalid.");
            return list.GetArrayElementAtIndex(index).objectReferenceValue as UniversalRendererData
                ?? throw new InvalidDataException("Saved renderer missing.");
        }
        static void Need(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
    }
}
