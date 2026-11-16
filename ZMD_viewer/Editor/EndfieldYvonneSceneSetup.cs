using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Tests;
using HoShader.ZMD.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>
    /// Registers the formal Yvonne body as a material-preview actor in the
    /// existing saved stage. Native capture features remain separate contracts.
    /// </summary>
    public static class EndfieldYvonneSceneSetup
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string PrefabPath = "Assets/EndfieldLocal/Yvonne/YvonneFormal.prefab";
        const string ProfilePath = "Assets/EndfieldPreview/Viewer/Yvonne.asset";
        const string CharacterId = "chr_0017_yvonne";
        const string ReportPath = "TestResults/YvonneIntegration/scene-setup.json";

        [Serializable] sealed class Report
        {
            public string schema = "zmd-yvonne-scene-setup-v1";
            public string utc, unity, scene, error, boundary;
            public bool passed, saved, reopened, materialPreviewOnly, actorAvailable, independentCamera;
            public int characters, motions, renderers, materials;
        }

        [MenuItem("HoShader/Endfield Viewer/Register Yvonne material preview")]
        public static void SetupMenu() => SetupBatch();

        public static void SetupBatch()
        {
            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("o"),
                unity = Application.unityVersion,
                scene = ScenePath,
                boundary = "Yvonne is registered as a material-preview actor with an independent camera and staged body motions. Native capture lighting, AO, DoF, overlay, receiver, role/floor shadow, VFX timing and pixel parity remain unverified interfaces."
            };
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                var definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(ProfilePath);
                RequireFormalAssets(prefab, definition);

                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                // Scene loading may unload editor-only references acquired before
                // the open; resolve the formal assets again before assignment.
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(ProfilePath);
                RequireFormalAssets(prefab, definition);

                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                if (viewer == null) throw new InvalidDataException("The saved Endfield viewer is absent.");
                int existingIndex = viewer.characters == null ? -1 : Array.FindIndex(viewer.characters,
                    c => c?.definition != null && c.definition.characterId == CharacterId);
                EndfieldViewerCharacter registered;
                if (existingIndex >= 0 && viewer.characters[existingIndex]?.root != null
                    && viewer.characters[existingIndex].controls != null
                    && viewer.characters[existingIndex].controls.previewCamera != null
                    && viewer.characters[existingIndex].root.GetComponentInChildren<Animator>(true) != null)
                {
                    registered = viewer.characters[existingIndex];
                    registered.root.SetActive(true);
                    registered.definition = definition;
                    var existingAnimator = registered.root.GetComponentInChildren<Animator>(true);
                    if (existingAnimator != null) registered.animator = existingAnimator;
                    if (registered.controls != null)
                    {
                        registered.controls.gameObject.SetActive(true);
                        registered.controls.animator = registered.animator;
                        registered.controls.clips = definition.motions?.Select(m => m?.clip).ToArray();
                        registered.controls.cameraTarget = registered.root.transform;
                        registered.controls.fullHeight = definition.height;
                        registered.controls.externalInterface = true;
                        registered.controls.showControls = false;
                        if (registered.controls.previewCamera != null)
                            registered.controls.previewCamera.gameObject.SetActive(true);
                    }
                    registered.materialPreviewOnly = true;
                    registered.renderContractEvidence = "Complete local Yvonne body/material source import; independent preview camera only. Native capture feature contract is intentionally withheld.";
                }
                else
                {
                    // A partially serialized slot can retain an active root while
                    // losing its controls/camera. Disable that stale object before
                    // replacing the slot so two preview actors cannot render together.
                    if (existingIndex >= 0 && existingIndex < (viewer.characters?.Length ?? 0))
                    {
                        var stale = viewer.characters[existingIndex];
                        if (stale?.controls != null) stale.controls.gameObject.SetActive(false);
                        if (stale?.root != null) stale.root.SetActive(false);
                    }
                    var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    actor.name = "Yvonne material preview actor";
                    actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var animator = actor.GetComponentInChildren<Animator>(true);
                    if (animator == null || animator.runtimeAnimatorController == null)
                        throw new InvalidDataException("Yvonne prefab has no Animator controller.");

                    var baseline = viewer.characters?.FirstOrDefault(c => c?.definition != null && c.definition.characterId == "chr_0003_endminf");
                    var baselineCamera = baseline?.controls?.previewCamera;
                    var cameraObject = new GameObject("Yvonne material preview camera");
                    SceneManager.MoveGameObjectToScene(cameraObject, scene);
                    var camera = cameraObject.AddComponent<Camera>();
                    if (baselineCamera != null)
                    {
                        camera.CopyFrom(baselineCamera);
                        var sourceData = baselineCamera.GetUniversalAdditionalCameraData();
                        var targetData = camera.GetUniversalAdditionalCameraData();
                        EditorUtility.CopySerialized(sourceData, targetData);
                    }
                    else
                    {
                        camera.fieldOfView = 35f;
                        camera.nearClipPlane = .03f;
                        camera.farClipPlane = 100f;
                    }
                    camera.tag = "Untagged";
                    camera.transform.position = new Vector3(0f, 1.05f, -3.2f);
                    camera.transform.LookAt(new Vector3(0f, .85f, 0f), Vector3.up);

                    var controlsObject = new GameObject("Yvonne material preview controls");
                    SceneManager.MoveGameObjectToScene(controlsObject, scene);
                    var controls = controlsObject.AddComponent<EndfieldPreviewControls>();
                    controls.animator = animator;
                    controls.clips = definition.motions.Select(m => m?.clip).ToArray();
                    controls.previewCamera = camera;
                    controls.cameraTarget = actor.transform;
                    controls.fullHeight = definition.height;
                    controls.externalInterface = true;
                    controls.showControls = false;
                    controls.selectedClip = 0;
                    registered = new EndfieldViewerCharacter
                    {
                        definition = definition,
                        root = actor,
                        animator = animator,
                        controls = controls,
                        materialPreviewOnly = true,
                        renderContractEvidence = "Complete local Yvonne body/material source import; independent preview camera only. Native capture feature contract is intentionally withheld."
                    };
                    var list = viewer.characters?.ToList() ?? new List<EndfieldViewerCharacter>();
                    // Replace a stale serialized Yvonne slot instead of appending a
                    // duplicate that would make the first-id reopen check ambiguous.
                    if (existingIndex >= 0 && existingIndex < list.Count) list[existingIndex] = registered;
                    else { list.Add(registered); existingIndex = list.Count - 1; }
                    viewer.characters = list.ToArray();
                }

                report.materialPreviewOnly = registered.materialPreviewOnly;
                report.actorAvailable = registered.IsAvailable;
                report.independentCamera = registered.controls != null && registered.controls.previewCamera != null
                    && (viewer.characters == null || viewer.characters.All(c => c == null || c.controls == null || c == registered
                        || c.controls.previewCamera != registered.controls.previewCamera));
                report.renderers = registered.root.GetComponentsInChildren<Renderer>(true).Length;
                report.materials = registered.root.GetComponentsInChildren<Renderer>(true)
                    .SelectMany(r => r.sharedMaterials ?? Array.Empty<Material>())
                    .Where(m => m != null).Distinct().Count();
                report.motions = definition.motions?.Count(m => m != null && m.IsPlayable) ?? 0;
                report.characters = viewer.characters.Length;
                if (!report.actorAvailable || !report.independentCamera || report.renderers == 0 || report.materials == 0 || report.motions == 0)
                    throw new InvalidDataException("Yvonne material-preview actor contract is incomplete.");

                viewer.selectedCharacter = existingIndex;
                foreach (var character in viewer.characters)
                    if (character?.root != null) character.root.SetActive(character == registered);
                EditorUtility.SetDirty(viewer);
                EditorSceneManager.MarkSceneDirty(scene);
                report.saved = EditorSceneManager.SaveScene(scene);
                if (!report.saved) throw new InvalidDataException("Yvonne preview scene did not save.");

                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                report.reopened = scene.isLoaded;
                viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                var reopened = viewer?.characters?.FirstOrDefault(c => c?.definition != null && c.definition.characterId == CharacterId);
                report.passed = report.saved && report.reopened && reopened != null && reopened.IsAvailable && reopened.materialPreviewOnly;
            }
            catch (Exception error)
            {
                report.error = error.ToString();
                Debug.LogException(error);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_YVONNE_SCENE_SETUP_OK" : "ZMD_YVONNE_SCENE_SETUP_REJECTED")
                + " report=" + ReportPath);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static void RequireFormalAssets(GameObject prefab, EndfieldCharacterDefinition definition)
        {
            if (prefab == null || definition == null || definition.characterId != CharacterId || definition.motions == null)
                throw new InvalidDataException("Import the Yvonne formal actor before scene registration.");
        }
    }
}
