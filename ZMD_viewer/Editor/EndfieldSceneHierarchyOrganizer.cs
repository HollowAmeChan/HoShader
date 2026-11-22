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

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>
    /// Keeps the formal preview scene readable without touching a character
    /// prefab's internal hierarchy, bind poses, or animation paths.
    /// </summary>
    public static class EndfieldSceneHierarchyOrganizer
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string ReportPath = "TestResults/Maintenance/scene-hierarchy.json";

        [Serializable]
        sealed class Report
        {
            public string schema = "zmd-viewer-scene-hierarchy-v1";
            public string utc;
            public string scene;
            public string unity;
            public bool passed;
            public string error;
            public string[] characterGroups = Array.Empty<string>();
            public string[] movedObjects = Array.Empty<string>();
            public string[] remainingRoots = Array.Empty<string>();
        }

        sealed class TransformProof
        {
            public string characterId;
            public string path;
            public Matrix4x4 world;
        }

        [MenuItem("HoShader/Endfield Viewer/Organize formal scene hierarchy")]
        public static void OrganizeMenu() => OrganizeBatch();

        public static void OrganizeBatch()
        {
            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("o"),
                scene = ScenePath,
                unity = Application.unityVersion
            };
            var moved = new List<string>();
            var groups = new List<string>();
            var proofs = new List<TransformProof>();

            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                if (viewer == null || viewer.characters == null || viewer.characters.Length == 0)
                    throw new InvalidDataException("The formal viewer or its character registrations are missing.");
                var registered = viewer.characters.Where(c => c != null && c.definition != null).ToArray();

                var sceneRoot = EnsureRoot(scene, "ZMD Viewer");
                var charactersRoot = EnsureChild(sceneRoot, "Characters");
                var stageRoot = EnsureChild(sceneRoot, "Stage");
                var lightingRoot = EnsureChild(sceneRoot, "Lighting");
                var renderingRoot = EnsureChild(sceneRoot, "Rendering");
                var uiRoot = EnsureChild(sceneRoot, "UI");

                var usedTransforms = new HashSet<int>();
                foreach (var character in registered)
                {
                    string characterId = character.definition.characterId ?? string.Empty;
                    string groupName = CharacterGroupName(characterId, character.definition.displayName);
                    if (!character.IsAvailable)
                        throw new InvalidDataException("Registered character is unavailable before organization: " + characterId);
                    if (string.IsNullOrWhiteSpace(characterId))
                        throw new InvalidDataException("A registered character has no stable character ID.");
                    var group = EnsureChild(charactersRoot, groupName);
                    groups.Add(groupName);

                    var actorSlot = EnsureChild(group, "Actor");
                    var controlsSlot = EnsureChild(group, "Preview Controls");
                    var cameraSlot = EnsureChild(group, "Preview Camera");
                    var anchor = character.root.transform;
                    // The administrator actor intentionally lives below the
                    // captured presentation frame. Move that frame as one
                    // unit so its local native basis remains intact.
                    if (anchor.parent != null && anchor.parent.name == "Endfield native presentation frame")
                        anchor = anchor.parent;

                    CaptureProofs(characterId, character.root.transform, character.controls.transform,
                        character.controls.previewCamera.transform, anchor, proofs);
                    MovePreservingWorld(anchor, actorSlot.transform, usedTransforms, moved);
                    MovePreservingWorld(character.controls.transform, controlsSlot.transform, usedTransforms, moved);
                    MovePreservingWorld(character.controls.previewCamera.transform, cameraSlot.transform, usedTransforms, moved);
                }

                MoveNamed(scene, "Endfield original character menu stage", stageRoot.transform, moved);
                MoveNamed(scene, "Endfield original GridFar", stageRoot.transform, moved);
                MoveNamed(scene, "Character reflection", renderingRoot.transform, moved);
                MoveNamed(scene, "Temporary neutral display - native post pending", renderingRoot.transform, moved);
                MoveNamed(scene, "Preview Camera", renderingRoot.transform, moved);
                MoveMatching(scene, name => name.IndexOf("source sun", StringComparison.OrdinalIgnoreCase) >= 0,
                    lightingRoot.transform, moved);
                MoveNamed(scene, "Endfield character viewer", uiRoot.transform, moved);

                // Any existing empty maintenance groups are kept and reused;
                // only the known formal roots are moved. This avoids guessing
                // about hidden source objects or research probes.
                report.characterGroups = groups.Distinct().OrderBy(x => x).ToArray();
                report.movedObjects = moved.Distinct().OrderBy(x => x).ToArray();
                report.remainingRoots = scene.GetRootGameObjects()
                    .Where(go => go != sceneRoot)
                    .Select(go => go.name)
                    .OrderBy(x => x)
                    .ToArray();

                EditorUtility.SetDirty(viewer);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new IOException("The formal preview scene could not be saved.");

                // A reopen catches invalid serialized parent references before
                // the maintenance command reports success.
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var reopened = Object.FindFirstObjectByType<EndfieldViewerController>();
                if (reopened == null || reopened.characters == null
                    || reopened.characters.Count(c => c != null && c.definition != null) != registered.Length)
                    throw new InvalidDataException("Scene reopen lost one or more registered characters.");
                var reopenedRoot = scene.GetRootGameObjects()
                    .FirstOrDefault(go => go.name == "ZMD Viewer");
                if (reopenedRoot == null)
                    throw new InvalidDataException("The organized scene root was not restored after reopen.");
                foreach (var character in reopened.characters.Where(c => c != null && c.definition != null))
                {
                    if (!character.IsAvailable)
                        throw new InvalidDataException("Registered character is unavailable after scene reopen: "
                            + character.definition.characterId);
                    var group = reopenedRoot.transform.Find("Characters/" + CharacterGroupName(
                        character.definition.characterId, character.definition.displayName));
                    if (group == null || !character.root.transform.IsChildOf(group)
                        || !character.controls.transform.IsChildOf(group)
                        || !character.controls.previewCamera.transform.IsChildOf(group))
                        throw new InvalidDataException("Character components did not reopen under one group: "
                            + character.definition.characterId);
                    VerifyProofs(character, proofs);
                }
                report.remainingRoots = scene.GetRootGameObjects()
                    .Where(go => go != reopenedRoot)
                    .Select(go => go.name)
                    .OrderBy(x => x)
                    .ToArray();
                if (report.remainingRoots.Length != 0)
                    throw new InvalidDataException("Unexpected ungrouped scene roots remain: "
                        + string.Join(", ", report.remainingRoots));

                report.passed = true;
            }
            catch (Exception error)
            {
                report.error = error.ToString();
                Debug.LogException(error);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_SCENE_HIERARCHY_OK" : "ZMD_SCENE_HIERARCHY_REJECTED")
                + " report=" + ReportPath);
            if (Application.isBatchMode)
                EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static string CharacterGroupName(string characterId, string displayName)
        {
            if (characterId == "chr_0003_endminf") return "Endministrator";
            if (characterId == "chr_0004_pelica") return "Pelica";
            if (characterId == "chr_0011_seraph") return "Seraph";
            if (characterId == "chr_0015_lifeng") return "Lifeng";
            if (characterId == "chr_0025_ardelia") return "Ardelia";
            if (characterId == "chr_0013_aglina") return "Gilberta";
            if (characterId == "chr_0009_azrila") return "Ember";
            if (characterId == "chr_0028_wulfa") return "Rossi";
            if (characterId == "chr_0019_karin") return "Akekuri";
            if (characterId == "chr_0032_lizhiyan") return "Jue";
            if (characterId == "chr_0016_laevat") return "Laevatain";
            if (characterId == "chr_0017_yvonne") return "Yvonne";
            return string.IsNullOrWhiteSpace(displayName) ? characterId : displayName;
        }

        static GameObject EnsureRoot(Scene scene, string name)
        {
            var existing = scene.GetRootGameObjects().FirstOrDefault(go => go.name == name);
            if (existing != null) return existing;
            var created = new GameObject(name);
            SceneManager.MoveGameObjectToScene(created, scene);
            return created;
        }

        static GameObject EnsureChild(GameObject parent, string name)
        {
            var existing = parent.transform.Cast<Transform>()
                .FirstOrDefault(child => child.name == name);
            if (existing != null) return existing.gameObject;
            var created = new GameObject(name);
            created.transform.SetParent(parent.transform, false);
            return created;
        }

        static void MoveNamed(Scene scene, string name, Transform parent, List<string> moved)
        {
            MoveMatching(scene, candidate => candidate == name, parent, moved);
        }

        static void CaptureProofs(
            string characterId,
            Transform actorRoot,
            Transform controls,
            Transform camera,
            Transform anchor,
            List<TransformProof> proofs)
        {
            foreach (var transform in actorRoot.GetComponentsInChildren<Transform>(true))
                proofs.Add(new TransformProof
                {
                    characterId = characterId,
                    path = "Actor/" + RelativePath(actorRoot, transform),
                    world = transform.localToWorldMatrix
                });
            proofs.Add(new TransformProof { characterId = characterId, path = "Anchor", world = anchor.localToWorldMatrix });
            proofs.Add(new TransformProof { characterId = characterId, path = "Controls", world = controls.localToWorldMatrix });
            proofs.Add(new TransformProof { characterId = characterId, path = "Camera", world = camera.localToWorldMatrix });
        }

        static void VerifyProofs(EndfieldViewerCharacter character, List<TransformProof> proofs)
        {
            string characterId = character.definition.characterId;
            var current = new Dictionary<string, Transform>(StringComparer.Ordinal);
            var root = character.root.transform;
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                current["Actor/" + RelativePath(root, transform)] = transform;
            var anchor = root;
            if (root.parent != null && root.parent.name == "Endfield native presentation frame")
                anchor = root.parent;
            current["Anchor"] = anchor;
            current["Controls"] = character.controls.transform;
            current["Camera"] = character.controls.previewCamera.transform;

            foreach (var proof in proofs.Where(item => item.characterId == characterId))
            {
                if (!current.TryGetValue(proof.path, out var transform))
                    throw new InvalidDataException("A character transform path changed during organization: "
                        + characterId + " / " + proof.path);
                var matrix = transform.localToWorldMatrix;
                for (int i = 0; i < 16; i++)
                    if (Mathf.Abs(matrix[i] - proof.world[i]) > 0.0005f)
                        throw new InvalidDataException("A character world transform changed during organization: "
                            + characterId + " / " + proof.path);
            }
        }

        static string RelativePath(Transform root, Transform target)
        {
            if (root == target) return ".";
            var segments = new List<string>();
            for (var current = target; current != null && current != root; current = current.parent)
                segments.Add(current.name + "[" + current.GetSiblingIndex() + "]");
            if (segments.Count == 0 || target != root && !target.IsChildOf(root))
                throw new InvalidDataException("A transform is not under its expected character root.");
            segments.Reverse();
            return string.Join("/", segments);
        }

        static void MoveMatching(Scene scene, Func<string, bool> predicate, Transform parent, List<string> moved)
        {
            foreach (var root in scene.GetRootGameObjects()
                .Where(go => go.transform.parent == null && predicate(go.name))
                .ToArray())
            {
                MovePreservingWorld(root.transform, parent, null, moved);
            }
        }

        static void MovePreservingWorld(
            Transform target,
            Transform parent,
            HashSet<int> usedTransforms,
            List<string> moved)
        {
            if (target == null || parent == null || target == parent || target.IsChildOf(parent))
                return;
            if (usedTransforms != null && !usedTransforms.Add(target.GetInstanceID()))
                return;
            target.SetParent(parent, true);
            target.SetSiblingIndex(parent.childCount - 1);
            moved.Add(target.name);
        }
    }
}
