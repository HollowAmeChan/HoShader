using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Viewer;
using HoShader.ZMDURP.Universal;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>
    /// Installs the source-audited Seraph overview effect roots into the sole
    /// local preview scene. The operation is explicit and idempotent; it never
    /// copies a source-game asset into the UPM package.
    /// </summary>
    public static class EndfieldSeraphEffectSetup
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string EffectRoot = "Assets/EndfieldLocal/Seraph/Effects/Generated";
        const string SequenceEvidence = "Assets/EndfieldLocal/Seraph/Effects/Original/source-reconstruction.json; "
            + "D:/ZMD_unpack/work/seraph_20261116/complete-fx-sequence.json; "
            + "Effects5b remains a source-space partial renderer audit.";
        const string ContainerName = "Seraph ActorLocal Audited Effects";

        [Serializable]
        sealed class Report
        {
            public string schema = "zmd-seraph-effect-scene-setup-v1";
            public string scene = ScenePath;
            public string characterId = "chr_0011_seraph";
            public bool passed, saved, reopened, idempotent, stagePersisted, featurePersisted, legacyPropertyClips;
            public int cueCount, particleSystems, renderers;
            public string status, error;
            public string[] cues;
        }

        sealed class CueSpec
        {
            public string motionId, state, prefab, clip;
            public float duration;
        }

        static readonly CueSpec[] Specs =
        {
            new CueSpec { motionId = "A_actor_seraph_ui_overview_start", state = "Base Layer.A_actor_seraph_ui_overview_start", duration = 6f,
                prefab = "P_fxui_seraph_overview_start_01_partial_source_space.prefab", clip = "P_fxui_seraph_overview_start_01_partial.anim" },
            new CueSpec { motionId = "A_actor_seraph_ui_overview_start", state = "Base Layer.A_actor_seraph_ui_overview_start", duration = 6f,
                prefab = "P_fxui_seraph_overview_start_02_partial_source_space.prefab", clip = "P_fxui_seraph_overview_start_02_partial.anim" },
            new CueSpec { motionId = "A_actor_seraph_ui_overview_start", state = "Base Layer.A_actor_seraph_ui_overview_start", duration = 6f,
                prefab = "P_fxui_seraph_overview_start_03_partial_source_space.prefab", clip = "P_fxui_seraph_overview_start_03_partial.anim" },
            new CueSpec { motionId = "A_actor_seraph_ui_overview_start", state = "Base Layer.A_actor_seraph_ui_overview_start", duration = 6f,
                prefab = "P_fxui_seraph_overview_start_04_partial_source_space.prefab", clip = "P_fxui_seraph_overview_start_04_partial.anim" }
        };

        [MenuItem("HoShader/Endfield Viewer/Install audited Seraph overview effects")]
        public static void InstallMenu() => Install(false);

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
                if (!File.Exists(ScenePath)) throw new FileNotFoundException("Formal preview scene is missing.", ScenePath);
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<EndfieldViewerController>(true)).SingleOrDefault();
                if (viewer == null) throw new InvalidDataException("Viewer controller is missing from the formal scene.");
                var actor = viewer.characters.SingleOrDefault(x => x?.definition != null && x.definition.characterId == "chr_0011_seraph");
                if (actor == null || actor.root == null || actor.animator == null) throw new InvalidDataException("Seraph actor contract is missing.");

                var binding = actor.root.GetComponent<EndfieldEffectBinding>();
                var timeline = actor.root.GetComponent<EndfieldEffectTimeline>();
                var existingContainer = actor.root.transform.Find(ContainerName);
                if (existingContainer != null)
                {
                    if (binding == null || timeline == null || timeline.effectContainer != existingContainer || Quaternion.Angle(existingContainer.localRotation, Quaternion.Euler(0f, 180f, 0f)) > 0.01f)
                        throw new InvalidDataException("An existing Seraph effect container is not the audited binding.");
                }
                else
                {
                    var container = new GameObject(ContainerName);
                    SceneManager.MoveGameObjectToScene(container, scene);
                    container.transform.SetParent(actor.root.transform, false);
                    existingContainer = container.transform;
                    // The source prefab audit uses C=diag(-1,1,-1), represented by a 180-degree Y basis in the actor-local preview.
                    existingContainer.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
                if (timeline == null) timeline = actor.root.AddComponent<EndfieldEffectTimeline>();
                if (binding == null) binding = actor.root.AddComponent<EndfieldEffectBinding>();

                var cues = new List<EndfieldEffectTimeline.Cue>();
                foreach (var spec in Specs)
                {
                    string prefabPath = EffectRoot + "/Prefabs/" + spec.prefab;
                    string clipPath = EffectRoot + "/Clips/" + spec.clip;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    if (prefab == null || clip == null) throw new FileNotFoundException("Audited effect asset is missing.", prefabPath + " / " + clipPath);
                    // These are our converted generic FX property clips, not
                    // original body clips. Compile them as Legacy before build;
                    // a runtime flag change cannot recover Player curve bindings.
                    if (!clip.legacy) { clip.legacy = true; EditorUtility.SetDirty(clip); }
                    if (clip.humanMotion || AnimationUtility.GetCurveBindings(clip).Length == 0)
                        throw new InvalidDataException("Effect property clip has no supported generic curves: " + clipPath);
                    string rootName = spec.prefab.Replace("_partial_source_space.prefab", "");
                    var old = existingContainer.Find(rootName);
                    GameObject root;
                    if (old != null) root = old.gameObject;
                    else
                    {
                        root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                        root.name = rootName;
                        root.transform.SetParent(existingContainer, false);
                    }
                    root.SetActive(false);
                    cues.Add(new EndfieldEffectTimeline.Cue {
                        sourceMotionId = spec.motionId, motion = FindMotion(actor.definition, spec.motionId),
                        previewState = spec.state, root = root, effectClip = clip, delay = 0f,
                        duration = spec.duration, shaderTimeOffset = 0f,
                        sourceEvidence = "Original serialized AnimatorBehaviourPlayEffect; source root and typed native migration in Effects5b.",
                        attachmentEvidence = "Original state Base Layer.Overview.FromOveview; local preview state is the verified imported body clip. Stationary empty mount is staged in an explicit actor-local container; C basis remains a separate contract.",
                        shaderTimeEvidence = "Viewer _EffectTime uses local elapsed seconds. Original shader clock phase remains unverified; this adapter does not claim captured phase parity.",
                        nativeComponentsVerified = true, materialVariantsVerified = true
                    });
                }
                if (cues.Any(x => x.motion == null)) throw new InvalidDataException("Seraph overview body motion is missing from the published definition.");
                timeline.animator = actor.animator;
                timeline.effectContainer = existingContainer;
                timeline.cues = cues.ToArray();
                timeline.visualEnabled = true;
                binding.characterId = "chr_0011_seraph";
                binding.sourceSequence = "endfield-seraph-exact-fx-sequence-v1";
                binding.sourceEvidence = SequenceEvidence;
                binding.timeline = timeline;
                if (!timeline.Prepare()) throw new InvalidDataException("Installed Seraph effect cues rejected: " + timeline.LastStatus);
                if (!binding.IsValid) throw new InvalidDataException("Installed Seraph effect binding is invalid.");
                EnsureEffectRenderStage(actor.controls.previewCamera);

                EditorUtility.SetDirty(actor.root);
                EditorUtility.SetDirty(timeline);
                EditorUtility.SetDirty(binding);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                report.saved = true;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var check = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<EndfieldViewerController>(true)).Single();
                var savedActor = check.characters.Single(x => x?.definition != null && x.definition.characterId == "chr_0011_seraph");
                var savedBinding = savedActor.root.GetComponent<EndfieldEffectBinding>();
                var savedTimeline = savedActor.root.GetComponent<EndfieldEffectTimeline>();
                var savedStage = savedActor.controls.previewCamera.GetComponent<EndfieldEffectStage>();
                var savedRendererData = RendererData(savedActor.controls.previewCamera);
                report.reopened = savedBinding != null && savedBinding.IsValid && savedTimeline != null && savedTimeline.cues.Length == Specs.Length;
                report.idempotent = report.reopened && savedTimeline.effectContainer.Find(Specs[0].prefab.Replace("_partial_source_space.prefab", "")) != null;
                report.stagePersisted = savedStage != null && savedStage.visualEnabled && !string.IsNullOrWhiteSpace(savedStage.stageEvidence);
                report.featurePersisted = savedRendererData.rendererFeatures.OfType<EndfieldEffectRendererFeature>().Count() == 1;
                report.legacyPropertyClips = savedTimeline != null && savedTimeline.cues.All(c => c.effectClip != null && c.effectClip.legacy
                    && AnimationUtility.GetCurveBindings(c.effectClip).Length > 0);
                report.cueCount = savedTimeline != null && savedTimeline.cues != null ? savedTimeline.cues.Length : 0;
                report.particleSystems = savedTimeline?.cues?.Sum(c => c.root != null ? c.root.GetComponentsInChildren<ParticleSystem>(true).Length : 0) ?? 0;
                report.renderers = savedTimeline?.cues?.Sum(c => c.root != null ? c.root.GetComponentsInChildren<Renderer>(true).Length : 0) ?? 0;
                report.cues = savedTimeline?.cues?.Select(c => c.sourceMotionId + " -> " + c.previewState).ToArray() ?? Array.Empty<string>();
                report.passed = report.saved && report.reopened && report.idempotent && report.stagePersisted && report.featurePersisted && report.legacyPropertyClips;
                report.status = savedTimeline != null ? savedTimeline.LastStatus : "reopened binding missing";
                WriteReport(report);
                if (!report.passed) throw new InvalidDataException("Seraph effect scene installation did not survive save/reopen.");
                if (batch) EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                report.error = error.ToString(); report.passed = false; WriteReport(report);
                if (batch) EditorApplication.Exit(1); else throw;
            }
        }

        static void EnsureEffectRenderStage(Camera camera)
        {
            if (camera == null) throw new InvalidDataException("Seraph preview camera is missing.");
            var stage = camera.GetComponent<EndfieldEffectStage>();
            if (stage == null) stage = camera.gameObject.AddComponent<EndfieldEffectStage>();
            stage.visualEnabled = true;
            stage.layerMask = -1;
            stage.stageEvidence = "Seraph exact-fx sequence; local overview roots; EndfieldEffectAfterDOF pass. Weapon effects remain interface-only.";
            var rendererData = RendererData(camera);
            var feature = rendererData.rendererFeatures.OfType<EndfieldEffectRendererFeature>().SingleOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<EndfieldEffectRendererFeature>();
                feature.name = "Endfield original effect after DoF";
                if (AssetDatabase.Contains(rendererData)) AssetDatabase.AddObjectToAsset(feature, rendererData);
                rendererData.rendererFeatures.Add(feature);
            }
            feature.SetActive(true);
            feature.Create();
            UpdateFeatureMap(rendererData);
            EditorUtility.SetDirty(stage);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(rendererData);
        }

        static UniversalRendererData RendererData(Camera camera)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) throw new InvalidDataException("Require the saved URP asset.");
            var pipelineSerialized = new SerializedObject(pipeline);
            var additional = new SerializedObject(camera.GetUniversalAdditionalCameraData());
            int selected = additional.FindProperty("m_RendererIndex").intValue;
            if (selected < 0) selected = pipelineSerialized.FindProperty("m_DefaultRendererIndex").intValue;
            var list = pipelineSerialized.FindProperty("m_RendererDataList");
            if (list == null || selected < 0 || selected >= list.arraySize) throw new InvalidDataException("Camera renderer index is invalid.");
            return list.GetArrayElementAtIndex(selected).objectReferenceValue as UniversalRendererData
                ?? throw new InvalidDataException("Camera renderer data is missing.");
        }

        static void UpdateFeatureMap(UniversalRendererData renderer)
        {
            var serialized = new SerializedObject(renderer);
            var map = serialized.FindProperty("m_RendererFeatureMap");
            if (map == null) throw new InvalidDataException("URP renderer feature map is missing.");
            map.arraySize = renderer.rendererFeatures.Count;
            for (int i = 0; i < renderer.rendererFeatures.Count; i++)
            {
                long localId = 0;
                var feature = renderer.rendererFeatures[i];
                if (feature != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out localId);
                map.GetArrayElementAtIndex(i).longValue = localId;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        static AnimationClip FindMotion(EndfieldCharacterDefinition definition, string id)
        {
            var entry = definition.motions?.SingleOrDefault(x => x != null && x.id == id);
            return entry?.clip;
        }

        static void WriteReport(Report report)
        {
            Directory.CreateDirectory("TestResults/SeraphIntegration/EffectsSceneSetup");
            File.WriteAllText("TestResults/SeraphIntegration/EffectsSceneSetup/scene-effect-setup.json", JsonUtility.ToJson(report, true));
        }
    }
}
