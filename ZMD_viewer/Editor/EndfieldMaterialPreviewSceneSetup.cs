using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Tests;
using HoShader.ZMD.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Registers a formally imported actor without inventing native capture features.</summary>
    public static class EndfieldMaterialPreviewSceneSetup
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string BaselineCharacterId = "chr_0003_endminf";

        [Serializable]
        sealed class Report
        {
            public string schema = "zmd-material-preview-scene-setup-v1";
            public string utc, unity, scene, characterId, groupName, prefabPath, prefabGuid;
            public string originalSelectedCharacterId, selectedCharacterIdAfterReopen;
            public string instanceSourcePath, error;
            public bool passed, saved, reopened, prefabInstanceVerified;
            public bool materialPreviewOnly, actorAvailable, independentCamera, selectionPreserved, existingActorsPreserved;
            public int originalSelectedIndex, selectedIndexAfterReopen, characterCount, playableMotions, renderers, materials;
        }

        sealed class ActorState
        {
            public int index;
            public string characterId;
            public GlobalObjectId root, controls, camera;
            public bool active, controlsEnabled, cameraEnabled;
            public Vector3 cameraPosition;
            public Quaternion cameraRotation;
        }

        public static void Setup(
            string characterId,
            string groupName,
            string prefabPath,
            string definitionPath,
            string reportPath)
        {
            string fullReportPath = Path.GetFullPath(reportPath);
            string reportDirectory = Path.GetDirectoryName(fullReportPath);
            if (!string.IsNullOrEmpty(reportDirectory)) Directory.CreateDirectory(reportDirectory);
            definitionPath = NormalizeAssetPath(definitionPath);
            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("o"),
                unity = Application.unityVersion,
                scene = ScenePath,
                characterId = characterId,
                groupName = groupName,
                prefabPath = NormalizeAssetPath(prefabPath),
                originalSelectedIndex = -1,
                selectedIndexAfterReopen = -1
            };
            Exception failure = null;

            try
            {
                ValidateArguments(characterId, groupName, report.prefabPath, definitionPath);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(report.prefabPath);
                EndfieldCharacterDefinition definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(definitionPath);
                RequireFormalAssets(prefab, definition, characterId);
                for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
                    if (SceneManager.GetSceneAt(sceneIndex).isDirty)
                        throw new InvalidOperationException("Save open scene changes before registering a material-preview actor.");

                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(report.prefabPath);
                definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(definitionPath);
                RequireFormalAssets(prefab, definition, characterId);

                EndfieldViewerController viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                if (viewer == null || viewer.characters == null || viewer.characters.Length == 0)
                    throw new InvalidDataException("The saved viewer or actor registrations are missing.");
                if (viewer.selectedCharacter < 0 || viewer.selectedCharacter >= viewer.characters.Length)
                    throw new InvalidDataException("The saved viewer selection is outside the registered actor list.");

                var originalCharacters = viewer.characters.ToArray();
                EndfieldViewerCharacter originalSelection = originalCharacters[viewer.selectedCharacter];
                if (originalSelection?.definition == null || !originalSelection.IsAvailable)
                    throw new InvalidDataException("The selected viewer actor is unavailable or has no character definition.");
                string[] existingIds = originalCharacters.Where(character => character?.definition != null)
                    .Select(character => character.definition.characterId).ToArray();
                if (existingIds.Any(string.IsNullOrWhiteSpace)
                    || existingIds.Distinct(StringComparer.Ordinal).Count() != existingIds.Length)
                    throw new InvalidDataException("Existing viewer registrations must have unique, non-empty character IDs.");
                report.originalSelectedIndex = viewer.selectedCharacter;
                report.originalSelectedCharacterId = originalSelection.definition.characterId;

                int existingIndex = Array.FindIndex(originalCharacters, actor => actor?.definition?.characterId == characterId);
                int targetIndex = existingIndex >= 0 ? existingIndex : originalCharacters.Length;
                EndfieldViewerCharacter oldActor = existingIndex >= 0 ? originalCharacters[existingIndex] : null;
                if (oldActor != null && !oldActor.materialPreviewOnly)
                    throw new InvalidDataException("A registered native-feature actor cannot be replaced by a material-preview actor.");
                var originalStates = CaptureExistingActors(originalCharacters);

                Camera baselineCamera = FindBaselineCamera(originalCharacters, oldActor)
                    ?? originalCharacters.Where(character => character != oldActor)
                        .Select(character => character?.controls?.previewCamera).FirstOrDefault(camera => camera != null);
                if (baselineCamera == null) throw new InvalidDataException("No saved camera is available as a URP camera-settings source.");

                GameObject viewerRoot = EnsureRoot(scene, "ZMD Viewer");
                GameObject charactersRoot = EnsureChild(viewerRoot, "Characters");
                GameObject group = EnsureChild(charactersRoot, groupName);
                if (originalCharacters.Any(character => character != oldActor && character?.root != null
                    && character.root.transform.IsChildOf(group.transform)))
                    throw new InvalidDataException("The hierarchy group is already occupied by another actor: " + groupName);
                GameObject actorSlot = EnsureChild(group, "Actor");
                GameObject controlsSlot = EnsureChild(group, "Preview Controls");
                GameObject cameraSlot = EnsureChild(group, "Preview Camera");
                if (!ContainsOnlyRegisteredObject(actorSlot.transform, oldActor?.root)
                    || !ContainsOnlyRegisteredObject(controlsSlot.transform, oldActor?.controls?.gameObject)
                    || !ContainsOnlyRegisteredObject(cameraSlot.transform, oldActor?.controls?.previewCamera?.gameObject))
                    throw new InvalidDataException("The destination hierarchy group contains stale objects: " + groupName);

                GameObject actor = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
                if (actor == null) throw new InvalidDataException("The formal actor prefab could not be instantiated.");
                actor.name = groupName + " material preview actor";
                actor.transform.SetParent(actorSlot.transform, true);

                Animator animator = actor.GetComponentInChildren<Animator>(true);
                if (animator == null || animator.runtimeAnimatorController == null)
                    throw new InvalidDataException("The formal actor prefab has no Animator/controller.");

                int firstPlayable = Array.FindIndex(definition.motions, motion => motion != null && motion.IsPlayable);
                if (firstPlayable < 0) throw new InvalidDataException("The formal actor definition has no verified playable motion.");

                Camera camera = CreateIndependentCamera(scene, cameraSlot.transform, baselineCamera, actor.transform, definition.height, groupName);

                var controlsObject = new GameObject(groupName + " material preview controls");
                SceneManager.MoveGameObjectToScene(controlsObject, scene);
                controlsObject.transform.SetParent(controlsSlot.transform, false);
                EndfieldPreviewControls controls = controlsObject.AddComponent<EndfieldPreviewControls>();
                controls.animator = animator;
                controls.clips = definition.motions.Select(motion => motion?.clip).ToArray();
                controls.previewCamera = camera;
                controls.useSourceOverview = false;
                controls.sourceOverview = null;
                controls.cameraTarget = actor.transform;
                controls.fullHeight = definition.height;
                controls.externalInterface = true;
                controls.showControls = false;
                controls.selectedClip = firstPlayable;
                controls.loop = definition.motions[firstPlayable].loop;
                controls.paused = false;

                EndfieldViewerCharacter registered = new EndfieldViewerCharacter
                {
                    definition = definition,
                    root = actor,
                    animator = animator,
                    controls = controls,
                    materialPreviewOnly = true,
                    renderContractEvidence = "Formal source model/material import with an independent material-preview camera. Native capture Feature inputs are not registered by this generic scene setup."
                };
                var characters = originalCharacters.ToList();
                if (targetIndex == characters.Count) characters.Add(registered);
                else characters[targetIndex] = registered;
                viewer.characters = characters.ToArray();
                bool selected = targetIndex == viewer.selectedCharacter;
                actor.SetActive(selected);
                PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
                PrefabUtility.RecordPrefabInstancePropertyModifications(actor.transform);
                controls.enabled = selected;
                camera.enabled = selected;
                EditorUtility.SetDirty(viewer);
                EditorSceneManager.MarkSceneDirty(scene);

                report.materialPreviewOnly = registered.materialPreviewOnly;
                report.actorAvailable = registered.IsAvailable;
                report.playableMotions = definition.motions.Count(motion => motion != null && motion.IsPlayable);
                Renderer[] renderers = actor.GetComponentsInChildren<Renderer>(true);
                report.renderers = renderers.Length;
                report.materials = renderers
                    .SelectMany(renderer => renderer.sharedMaterials ?? Array.Empty<Material>())
                    .Where(material => material != null).Distinct().Count();
                if (!report.actorAvailable || report.renderers == 0 || report.materials == 0)
                    throw new InvalidDataException("The material-preview actor contract is incomplete.");
                if (oldActor != null) DestroyRegisteredActor(oldActor, originalCharacters);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new IOException("The formal viewer scene could not be saved.");
                report.saved = true;

                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                report.reopened = scene.isLoaded;
                viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                if (viewer == null || viewer.characters == null || viewer.characters.Length != characters.Count)
                    throw new InvalidDataException("The viewer or its actor registrations were lost after scene reopen.");
                if (viewer.selectedCharacter != report.originalSelectedIndex)
                    throw new InvalidDataException("The viewer selection index changed during registration.");

                EndfieldViewerCharacter reopened = viewer.characters[targetIndex];
                if (reopened == null || !reopened.IsAvailable || reopened.definition.characterId != characterId
                    || AssetDatabase.GetAssetPath(reopened.definition) != definitionPath)
                    throw new InvalidDataException("The registered actor did not reopen as an available viewer character.");
                report.selectedIndexAfterReopen = viewer.selectedCharacter;
                report.selectedCharacterIdAfterReopen = viewer.characters[viewer.selectedCharacter]?.definition?.characterId;
                report.selectionPreserved = report.originalSelectedCharacterId == report.selectedCharacterIdAfterReopen;

                report.instanceSourcePath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(reopened.root);
                report.prefabGuid = AssetDatabase.AssetPathToGUID(report.prefabPath);
                report.prefabInstanceVerified = PrefabUtility.GetPrefabInstanceStatus(reopened.root) == PrefabInstanceStatus.Connected
                    && PrefabUtility.GetOutermostPrefabInstanceRoot(reopened.root) == reopened.root
                    && string.Equals(report.instanceSourcePath, report.prefabPath, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrEmpty(report.prefabGuid);

                report.existingActorsPreserved = VerifyExistingActors(originalStates, viewer.characters, characterId);
                VerifyHierarchy(scene, reopened, groupName);
                report.independentCamera = viewer.characters.Count(character =>
                    character?.controls?.previewCamera == reopened.controls.previewCamera) == 1;
                if (reopened.root.activeSelf != selected || reopened.controls.enabled != selected
                    || reopened.controls.previewCamera.enabled != selected)
                    throw new InvalidDataException("The registered actor or camera lost its saved activation state.");
                report.characterCount = viewer.characters.Count(character => character != null && character.definition != null);
                report.passed = report.saved && report.reopened && report.prefabInstanceVerified
                    && report.actorAvailable && report.independentCamera && report.selectionPreserved
                    && report.existingActorsPreserved && reopened.materialPreviewOnly && report.playableMotions > 0;
                if (!report.passed) throw new InvalidDataException("The reopened material-preview scene failed one or more registration invariants.");
            }
            catch (Exception error)
            {
                failure = error;
                report.error = error.ToString();
            }

            File.WriteAllText(fullReportPath, JsonUtility.ToJson(report, true));
            if (failure != null) throw new InvalidOperationException("Material-preview scene registration failed. Report: " + fullReportPath, failure);
        }

        static void ValidateArguments(string characterId, string groupName, string prefabPath, string definitionPath)
        {
            if (string.IsNullOrWhiteSpace(characterId)) throw new ArgumentException("A stable character ID is required.", nameof(characterId));
            if (string.IsNullOrWhiteSpace(groupName) || groupName.Contains("/") || groupName.Contains("\\"))
                throw new ArgumentException("The hierarchy group name must be a single path segment.", nameof(groupName));
            if (string.IsNullOrWhiteSpace(prefabPath) || !prefabPath.StartsWith("Assets/", StringComparison.Ordinal))
                throw new ArgumentException("The prefab must be an asset under Assets/.", nameof(prefabPath));
            if (string.IsNullOrWhiteSpace(definitionPath) || !definitionPath.StartsWith("Assets/", StringComparison.Ordinal))
                throw new ArgumentException("The definition must be an asset under Assets/.", nameof(definitionPath));
        }

        static void RequireFormalAssets(GameObject prefab, EndfieldCharacterDefinition definition, string characterId)
        {
            if (prefab == null || PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.Model
                || definition == null || definition.characterId != characterId || definition.motions == null)
                throw new InvalidDataException("The formal prefab and definition do not match character ID " + characterId + ".");
        }

        static string NormalizeAssetPath(string path) => (path ?? string.Empty).Replace('\\', '/');

        static Camera FindBaselineCamera(IEnumerable<EndfieldViewerCharacter> characters, EndfieldViewerCharacter excluded) => characters
            .Where(character => character != excluded && character?.definition?.characterId == BaselineCharacterId)
            .Select(character => character.controls?.previewCamera)
            .FirstOrDefault(camera => camera != null);

        static Camera CreateIndependentCamera(
            Scene scene,
            Transform cameraSlot,
            Camera source,
            Transform subject,
            float fullHeight,
            string groupName)
        {
            var cameraObject = new GameObject(groupName + " material preview camera");
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            cameraObject.transform.SetParent(cameraSlot, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.CopyFrom(source);
            camera.targetTexture = null;
            camera.tag = "Untagged";
            camera.enabled = false;
            UniversalAdditionalCameraData sourceData = source.GetComponent<UniversalAdditionalCameraData>();
            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            if (sourceData != null) EditorUtility.CopySerialized(sourceData, cameraData);
            cameraData.renderType = CameraRenderType.Base;
            cameraData.cameraStack?.Clear();

            float height = Mathf.Max(.1f, fullHeight);
            float halfFov = Mathf.Max(1f, camera.fieldOfView) * Mathf.Deg2Rad * .5f;
            float distance = Mathf.Max(5f, height * .62f / Mathf.Max(.05f, Mathf.Tan(halfFov)));
            Vector3 target = subject.position + Vector3.up * (height * .5f);
            camera.transform.position = target - subject.forward * distance + Vector3.up * (height * .12f);
            camera.transform.LookAt(target, Vector3.up);
            return camera;
        }

        static ActorState[] CaptureExistingActors(EndfieldViewerCharacter[] characters) => characters
            .Select((character, index) => new { character, index })
            .Where(item => item.character?.definition != null && item.character.root != null
                && item.character.controls != null && item.character.controls.previewCamera != null)
            .Select(item => new ActorState
            {
                index = item.index,
                characterId = item.character.definition.characterId,
                root = GlobalObjectId.GetGlobalObjectIdSlow(item.character.root),
                controls = GlobalObjectId.GetGlobalObjectIdSlow(item.character.controls),
                camera = GlobalObjectId.GetGlobalObjectIdSlow(item.character.controls.previewCamera),
                active = item.character.root.activeSelf,
                controlsEnabled = item.character.controls.enabled,
                cameraEnabled = item.character.controls.previewCamera.enabled,
                cameraPosition = item.character.controls.previewCamera.transform.position,
                cameraRotation = item.character.controls.previewCamera.transform.rotation
            }).ToArray();

        static bool VerifyExistingActors(ActorState[] before, EndfieldViewerCharacter[] after, string replacedCharacterId)
        {
            foreach (ActorState state in before.Where(state => state.characterId != replacedCharacterId))
            {
                EndfieldViewerCharacter actor = state.index >= 0 && state.index < after.Length
                    ? after[state.index]
                    : null;
                if (actor?.definition?.characterId != state.characterId)
                    throw new InvalidDataException("Registration changed an existing actor's order: " + state.characterId);
                if (actor == null || actor.root == null || actor.controls == null || actor.controls.previewCamera == null
                    || !GlobalObjectId.GetGlobalObjectIdSlow(actor.root).Equals(state.root)
                    || !GlobalObjectId.GetGlobalObjectIdSlow(actor.controls).Equals(state.controls)
                    || !GlobalObjectId.GetGlobalObjectIdSlow(actor.controls.previewCamera).Equals(state.camera)
                    || actor.root.activeSelf != state.active || actor.controls.enabled != state.controlsEnabled
                    || actor.controls.previewCamera.enabled != state.cameraEnabled
                    || Vector3.Distance(actor.controls.previewCamera.transform.position, state.cameraPosition) > .0001f
                    || Quaternion.Angle(actor.controls.previewCamera.transform.rotation, state.cameraRotation) > .001f)
                    throw new InvalidDataException("Registration changed an existing actor or camera: " + state.characterId);
            }
            return true;
        }

        static bool ContainsOnlyRegisteredObject(Transform slot, GameObject expected)
        {
            return slot.childCount == 0 || (slot.childCount == 1 && expected != null
                && slot.GetChild(0) == expected.transform);
        }

        static void DestroyRegisteredActor(EndfieldViewerCharacter actor, EndfieldViewerCharacter[] originalCharacters)
        {
            var objects = new[] { actor?.controls?.previewCamera?.gameObject, actor?.controls?.gameObject, actor?.root }
                .Where(gameObject => gameObject != null).Distinct().ToArray();
            var retainedObjects = originalCharacters.Where(character => character != actor).SelectMany(character =>
                new[] { character?.root, character?.controls?.gameObject, character?.controls?.previewCamera?.gameObject });
            if (retainedObjects.Where(gameObject => gameObject != null).Any(retained =>
                objects.Any(removed => retained == removed || retained.transform.IsChildOf(removed.transform)
                    || removed.transform.IsChildOf(retained.transform))))
                throw new InvalidDataException("The old actor shares scene objects with another character.");
            foreach (GameObject gameObject in objects)
                if (gameObject != null) Object.DestroyImmediate(gameObject);
        }

        static GameObject EnsureRoot(Scene scene, string name)
        {
            GameObject[] matches = scene.GetRootGameObjects().Where(gameObject => gameObject.name == name).ToArray();
            if (matches.Length > 1) throw new InvalidDataException("Scene has duplicate hierarchy roots named " + name + ".");
            if (matches.Length == 1) return matches[0];
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            return root;
        }

        static GameObject EnsureChild(GameObject parent, string name)
        {
            Transform[] matches = parent.transform.Cast<Transform>().Where(child => child.name == name).ToArray();
            if (matches.Length > 1) throw new InvalidDataException("Hierarchy contains duplicate children named " + name + ".");
            if (matches.Length == 1) return matches[0].gameObject;
            var childObject = new GameObject(name);
            childObject.transform.SetParent(parent.transform, false);
            return childObject;
        }

        static void VerifyHierarchy(Scene scene, EndfieldViewerCharacter actor, string groupName)
        {
            GameObject viewerRoot = scene.GetRootGameObjects().SingleOrDefault(gameObject => gameObject.name == "ZMD Viewer");
            Transform group = viewerRoot != null ? viewerRoot.transform.Find("Characters/" + groupName) : null;
            if (group == null || actor.root.transform.parent != group.Find("Actor")
                || actor.controls.transform.parent != group.Find("Preview Controls")
                || actor.controls.previewCamera.transform.parent != group.Find("Preview Camera"))
                throw new InvalidDataException("The registered actor does not match the established hierarchy layout.");
        }
    }
}
