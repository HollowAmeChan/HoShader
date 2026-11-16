using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HoShader.ZMD.Viewer;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Installs the audited Endministrator overview effects into the
    /// formal Viewer scene. The source assets remain in the local test project;
    /// this package only supplies the deterministic scene adapter.</summary>
    public static class EndfieldEndministratorEffectSetup
    {
        public const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        public const string CharacterId = "chr_0003_endminf";
        public const string MotionId = "A_actor_endminf_ui_overview_start";
        const string ContainerName = "Endministrator Audited Overview Effects";
        const string SequencePath = "Assets/EndfieldLocal/Endministrator/Effects/Original/sequence-evidence.json";
        const string Overview04PrefabPath = "Assets/EndfieldLocal/Endministrator/Effects/GeneratedOverview04/Prefabs/P_fxui_endminm003_overview_04.prefab";
        const string Overview03PrefabPath = "Assets/EndfieldLocal/Endministrator/Effects/GeneratedOverview03V6/Prefabs/P_fxui_endminm003_overview_03.prefab";
        const string Overview04Name = "P_fxui_endminm003_overview_04";
        const string Overview03Name = "P_fxui_endminm003_overview_03";
        const string Overview04Identity = "CAB-7531196c6b7978a640fb61d6a93463b9:-3166230417407544182";
        const string Overview03Identity = "CAB-5eb203587bcaa0328a08de4960faeb59:6277198576094749248";

        [Serializable] sealed class CueSource
        { public string sourceState, effectName, exactPrefabIdentity, mountPoint; public int isScreenFx, isStationaryPosition, shouldFollowRotation, finishWhenExit; }
        [Serializable] sealed class Logic
        { public float duration, delay, randomDelay; public int isLoop, autoFade, timeScaleMode; }
        [Serializable] sealed class Setting
        { public string root, path; public Logic effectLogicCfg; }
        [Serializable] sealed class Sequence
        { public string schema; public CueSource[] stateCues; public Setting[] effectSettings; }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-endministrator-effect-scene-setup-v1";
            public string scene = ScenePath, characterId = CharacterId, error;
            public bool passed, saved, reopened, bindingValid, stagePersisted, featurePersisted;
            public int cueCount, particleSystems, renderers;
        }

        [MenuItem("HoShader/Endfield Viewer/Install audited Endministrator overview effects")]
        public static void InstallMenu() => Install(false);

        /// <summary>Batch entry used by the isolated local project.</summary>
        public static void InstallBatch()
        {
            try { Install(true); }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        static void Install(bool batch)
        {
            var report = new Report();
            try
            {
                Need(File.Exists(ScenePath), "Formal Endministrator preview scene is missing.");
                Need(File.Exists(SequencePath), "Audited Endministrator effect sequence is missing.");
                var sequence = JsonUtility.FromJson<Sequence>(File.ReadAllText(SequencePath));
                Need(sequence != null && sequence.schema == "endfield-endministrator-effect-sequence-sources-v1", "Effect sequence schema changed.");
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = FindViewer(scene);
                var actor = viewer.characters.SingleOrDefault(c => c?.definition?.characterId == CharacterId);
                Need(actor != null && actor.root != null && actor.animator != null && actor.controls != null, "Formal Endministrator actor is missing.");
                var motion = actor.definition.motions.SingleOrDefault(m => m != null && m.id == MotionId);
                Need(motion != null && motion.IsPlayable, "Overview body motion is missing.");
                var prefab04 = AssetDatabase.LoadAssetAtPath<GameObject>(Overview04PrefabPath);
                var prefab03 = AssetDatabase.LoadAssetAtPath<GameObject>(Overview03PrefabPath);
                Need(prefab04 != null && prefab04.name == Overview04Name
                    && prefab04.GetComponentsInChildren<ParticleSystem>(true).Length == 13
                    && prefab04.GetComponentsInChildren<Renderer>(true).Length == 13, "Overview04 prefab is incomplete.");
                Need(prefab03 != null && prefab03.name == Overview03Name
                    && prefab03.GetComponentsInChildren<ParticleSystem>(true).Length == 6
                    && prefab03.GetComponentsInChildren<Renderer>(true).Length == 6, "Overview03 prefab is incomplete.");
                var source04 = sequence.stateCues.Single(c => c.exactPrefabIdentity == Overview04Identity);
                var source03 = sequence.stateCues.Single(c => c.exactPrefabIdentity == Overview03Identity);
                var setting04 = sequence.effectSettings.Single(s => s.root == Overview04Identity && s.path == "").effectLogicCfg;
                var setting03 = sequence.effectSettings.Single(s => s.root == Overview03Identity && s.path == "").effectLogicCfg;
                ValidateSource(source04, Overview04Name); ValidateSource(source03, Overview03Name);
                ValidateTiming(setting04); ValidateTiming(setting03);

                bool wasActive = actor.root.activeSelf;
                actor.root.SetActive(true); actor.animator.Rebind(); actor.animator.Update(0f);
                Need(actor.animator.HasState(0, Animator.StringToHash("Base Layer." + motion.clip.name)), "Overview body Animator state is unavailable.");
                var container = actor.root.transform.Find(ContainerName);
                var timeline = actor.root.GetComponent<EndfieldEffectTimeline>();
                var binding = actor.root.GetComponent<EndfieldEffectBinding>();
                if (container == null)
                {
                    Need(timeline == null && binding == null, "An unowned effect binding already exists on the actor.");
                    var go = new GameObject(ContainerName); SceneManager.MoveGameObjectToScene(go, scene);
                    container = go.transform; container.SetParent(actor.root.transform, false);
                    timeline = actor.root.AddComponent<EndfieldEffectTimeline>();
                    binding = actor.root.AddComponent<EndfieldEffectBinding>();
                }
                else
                {
                    Need(timeline != null && binding != null && timeline.effectContainer == container,
                        "Existing Endministrator effect container is not owned by its binding.");
                    for (int i = container.childCount - 1; i >= 0; i--)
                        UnityEngine.Object.DestroyImmediate(container.GetChild(i).gameObject);
                }
                container.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
                container.localScale = Vector3.one;
                var root04 = (GameObject)PrefabUtility.InstantiatePrefab(prefab04, scene);
                var root03 = (GameObject)PrefabUtility.InstantiatePrefab(prefab03, scene);
                root04.name = Overview04Name; root03.name = Overview03Name;
                root04.transform.SetParent(container, false); root03.transform.SetParent(container, false);
                root04.SetActive(false); root03.SetActive(false);
                timeline.animator = actor.animator; timeline.effectContainer = container; timeline.visualEnabled = true;
                timeline.cues = new[] {
                    Cue(motion.clip, root04, "overview04", setting04, Overview04Identity, 13),
                    Cue(motion.clip, root03, "overview03", setting03, Overview03Identity, 6)
                };
                binding.characterId = CharacterId;
                binding.sourceSequence = "endfield-endministrator-overview03-overview04-variant-roots-v1";
                binding.sourceEvidence = SequencePath + "; exact audited overview03 and overview04 roots; variants are mutually exclusive.";
                binding.timeline = timeline;
                Need(timeline.Prepare() && binding.IsValid, "Effect timeline rejected the audited roots: " + timeline.LastStatus);
                EnsureEffectRenderStage(actor.controls.previewCamera);
                actor.root.SetActive(wasActive);
                EditorUtility.SetDirty(actor.root); EditorUtility.SetDirty(timeline); EditorUtility.SetDirty(binding);
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
                Need(EditorSceneManager.SaveScene(scene, ScenePath), "Formal preview scene save failed."); report.saved = true;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var reopened = FindViewer(scene).characters.Single(c => c?.definition?.characterId == CharacterId);
                var savedTimeline = reopened.root.GetComponent<EndfieldEffectTimeline>();
                var savedBinding = reopened.root.GetComponent<EndfieldEffectBinding>();
                report.reopened = savedTimeline != null && savedTimeline.cues != null && savedTimeline.cues.Length == 2;
                report.bindingValid = report.reopened && savedBinding != null && savedBinding.IsValid
                    && savedTimeline.cues.Count(c => c != null && c.previewEnabled) == 1;
                report.stagePersisted = reopened.controls.previewCamera.GetComponent<EndfieldEffectStage>()?.visualEnabled == true;
                report.featurePersisted = RendererData(reopened.controls.previewCamera).rendererFeatures.OfType<EndfieldEffectRendererFeature>().Count(f => f != null && f.isActive) == 1;
                report.cueCount = savedTimeline?.cues?.Length ?? 0;
                report.particleSystems = savedTimeline?.cues?.Sum(c => c?.root != null ? c.root.GetComponentsInChildren<ParticleSystem>(true).Length : 0) ?? 0;
                report.renderers = savedTimeline?.cues?.Sum(c => c?.root != null ? c.root.GetComponentsInChildren<Renderer>(true).Length : 0) ?? 0;
                report.passed = report.saved && report.reopened && report.bindingValid && report.stagePersisted && report.featurePersisted;
                Need(report.passed, "Saved Endministrator effect binding did not survive reopening.");
                WriteReport(report);
                if (batch) EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                report.error = error.ToString(); report.passed = false; WriteReport(report);
                if (batch) EditorApplication.Exit(1); else throw;
            }
        }

        static EndfieldEffectTimeline.Cue Cue(AnimationClip motion, GameObject root, string variant, Logic setting, string identity, int rendererCount)
        {
            return new EndfieldEffectTimeline.Cue {
                sourceMotionId = MotionId, variantId = variant, previewEnabled = variant == "overview04", motion = motion,
                previewState = "Base Layer." + motion.name, root = root, effectClip = null,
                delay = setting.delay, duration = setting.duration, shaderTimeOffset = 0f,
                sourceEvidence = SequencePath + "; exact root=" + identity + "; native ParticleSystem/Renderer PPtr closure (" + rendererCount + " renderers).",
                attachmentEvidence = "Original Overview.FromOveview state: stationary=1, empty mount, followRotation=1, finishWhenExit=1. Viewer uses the audited actor-local C basis container.",
                shaderTimeEvidence = "Viewer local elapsed seconds, phase zero; original global shader phase remains unverified.",
                nativeComponentsVerified = true, materialVariantsVerified = true
            };
        }

        static void ValidateSource(CueSource source, string name)
        {
            Need(source != null && source.sourceState == "Base Layer.Overview.FromOveview" && source.effectName == name
                && string.IsNullOrEmpty(source.mountPoint) && source.isScreenFx == 0 && source.isStationaryPosition == 1
                && source.shouldFollowRotation == 1 && source.finishWhenExit == 1, "Source attachment contract changed for " + name + ".");
        }
        static void ValidateTiming(Logic setting)
        {
            Need(setting != null && setting.duration == 10f && setting.delay == 0f && setting.randomDelay == 0f
                && setting.isLoop == 0 && setting.autoFade == 0 && setting.timeScaleMode == 0, "Source EffectSetting contract changed.");
        }
        static EndfieldViewerController FindViewer(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<EndfieldViewerController>(true)).Single();

        static void EnsureEffectRenderStage(Camera camera)
        {
            Need(camera != null, "Endministrator preview camera is missing.");
            var stage = camera.GetComponent<EndfieldEffectStage>() ?? camera.gameObject.AddComponent<EndfieldEffectStage>();
            stage.visualEnabled = stage.beforeDoFEnabled = stage.afterDoFEnabled = true; stage.layerMask = -1;
            stage.stageEvidence = "Exact Endministrator overview03/04 materials use shared Endfield Effect Feature with native before/after DoF selection.";
            var data = RendererData(camera);
            var feature = data.rendererFeatures.OfType<EndfieldEffectRendererFeature>().SingleOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<EndfieldEffectRendererFeature>(); feature.name = "Endfield original effect after DoF";
                AssetDatabase.AddObjectToAsset(feature, data); data.rendererFeatures.Add(feature);
            }
            feature.SetActive(true); feature.Create(); UpdateFeatureMap(data);
            EditorUtility.SetDirty(stage); EditorUtility.SetDirty(feature); EditorUtility.SetDirty(data);
        }

        static UniversalRendererData RendererData(Camera camera)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Need(pipeline != null, "Saved URP pipeline is missing.");
            var p = new SerializedObject(pipeline); var additional = new SerializedObject(camera.GetUniversalAdditionalCameraData());
            int index = additional.FindProperty("m_RendererIndex").intValue; if (index < 0) index = p.FindProperty("m_DefaultRendererIndex").intValue;
            var list = p.FindProperty("m_RendererDataList");
            Need(list != null && index >= 0 && index < list.arraySize, "Saved URP renderer index is invalid.");
            return list.GetArrayElementAtIndex(index).objectReferenceValue as UniversalRendererData
                ?? throw new InvalidDataException("Saved URP renderer data is missing.");
        }
        static void UpdateFeatureMap(UniversalRendererData data)
        {
            var serialized = new SerializedObject(data); var map = serialized.FindProperty("m_RendererFeatureMap");
            Need(map != null, "URP renderer feature map is missing."); map.arraySize = data.rendererFeatures.Count;
            for (int i = 0; i < data.rendererFeatures.Count; i++)
            {
                long id = 0; if (data.rendererFeatures[i] != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data.rendererFeatures[i], out string _, out id);
                map.GetArrayElementAtIndex(i).longValue = id;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        static void WriteReport(Report report)
        {
            Directory.CreateDirectory("TestResults/ViewerSetup/EndministratorEffects");
            File.WriteAllText("TestResults/ViewerSetup/EndministratorEffects/scene-effect-setup.json", JsonUtility.ToJson(report, true));
        }
        static void Need(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
    }
}
