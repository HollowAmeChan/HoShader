using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Exercises real preview controls with transient materials in an additive empty scene.</summary>
    public static class EndfieldPreviewControlChecks
    {
        [Serializable] sealed class Check { public string name, detail; public bool passed; }
        [Serializable] sealed class Visibility
        {
            public string step;
            public bool requested, visorFlag, geometry, overlay, mixedSlots;
        }
        [Serializable] sealed class SceneTrace
        {
            public string stage, activePath;
            public int sceneCount, activeHandle, temporaryHandle;
            public bool temporaryValid, temporaryLoaded, temporaryActive;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-preview-control-checks-v1", startedUtc, completedUtc, shader, priorScene, error;
            public string boundary = "Real EndfieldPreviewControls, production Character shader and transient type1/type5 shared materials in a temporary additive empty scene. No render, play mode, source asset edit or SaveAssets/SaveScene call. The unconnected overlay is deliberately kept disabled; this does not implement its native overlay/depth pipeline.";
            public bool passed, temporarySceneClosed, activeSceneRestored, preexistingScenesUnchanged, transientMaterialsDestroyed, scratchObjectsDestroyed;
            public List<Check> checks = new List<Check>();
            public List<Visibility> visibility = new List<Visibility>();
            public List<SceneTrace> sceneTrace = new List<SceneTrace>();
        }
        sealed class SceneState
        {
            public Scene scene;
            public bool dirty, loaded;
            public int[] roots;
        }

        public static void Verify(string output)
        {
            if (string.IsNullOrWhiteSpace(output)) throw new ArgumentException("Supply an independent preview-control output directory.");
            output = Path.GetFullPath(output);
            Directory.CreateDirectory(output);
            string path = Path.Combine(output, "preview-control-checks.json");
            if (File.Exists(path)) throw new IOException("Preserve the existing preview-control report: " + path);
            var report = new Report { startedUtc = DateTime.UtcNow.ToString("O") };
            var prior = SceneManager.GetActiveScene();
            var existing = Enumerable.Range(0, SceneManager.sceneCount)
                .Select(i => SceneManager.GetSceneAt(i)).Select(scene => new SceneState { scene = scene, dirty = scene.isDirty, loaded = scene.isLoaded,
                    roots = scene.isLoaded ? scene.GetRootGameObjects().Select(root => root.GetInstanceID()).OrderBy(id => id).ToArray() : Array.Empty<int>() }).ToArray();
            Scene temporary = default;
            GameObject scratchRoot = null;
            Material geometryMaterial = null, overlayMaterial = null;
            Exception failure = null;
            try
            {
                Require(report, !EditorApplication.isPlayingOrWillChangePlaymode, "check runs in edit mode");
                Require(report, prior.IsValid() && prior.isLoaded, "original active scene is loaded");
                report.priorScene = prior.path;
                Require(report, !prior.isDirty, "original active scene initially clean", prior.path);
                Shader shader = Shader.Find("HoShader/Endfield/URP/Character");
                Require(report, shader != null, "production Character shader is available");
                report.shader = shader.name;
                geometryMaterial = new Material(shader) { name = "PreviewControls transient type1", hideFlags = HideFlags.HideAndDontSave };
                overlayMaterial = new Material(shader) { name = "PreviewControls transient type5", hideFlags = HideFlags.HideAndDontSave };
                Require(report, geometryMaterial.HasProperty("_MaterialType") && overlayMaterial.HasProperty("_MaterialType"), "production material type property exists");
                geometryMaterial.SetFloat("_MaterialType", 1f);
                overlayMaterial.SetFloat("_MaterialType", 5f);
                Require(report, !EditorUtility.IsPersistent(geometryMaterial) && !EditorUtility.IsPersistent(overlayMaterial)
                    && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(geometryMaterial)) && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(overlayMaterial)),
                    "scratch materials are transient and have no asset path");

                Trace(report, "before additive creation", temporary);
                temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                Trace(report, "after additive creation", temporary);
                Require(report, temporary.IsValid() && temporary.isLoaded && SceneManager.sceneCount == existing.Length + 1
                    && existing.All(state => state.scene != temporary) && temporary.rootCount == 0,
                    "temporary additive scene is independently valid, loaded and empty", SceneDetail(temporary));
                // Activation is not a precondition for this non-rendering fixture. Place
                // every scratch object explicitly, before adding components or parenting.
                // In particular, do not infer scene ownership from SetActiveScene's bool.
                scratchRoot = new GameObject("PreviewControls scratch root");
                if (scratchRoot.scene != temporary) SceneManager.MoveGameObjectToScene(scratchRoot, temporary);
                Require(report, scratchRoot.scene == temporary, "scratch root explicitly belongs to temporary scene", SceneDetail(temporary));
                Trace(report, "after explicit scratch root placement", temporary);
                var root = scratchRoot;
                var bone = Child(root.transform, "Untargeted root bone");
                bone.localPosition = new Vector3(.17f, .43f, -.29f);
                bone.localRotation = Quaternion.Euler(11f, -23f, 37f);
                bone.localScale = new Vector3(.8f, 1.2f, 1.1f);
                Vector3 bonePosition = bone.localPosition, boneScale = bone.localScale;
                Quaternion boneRotation = bone.localRotation;
                var geometry = Child(root.transform, "Overlay-named geometric visor").gameObject.AddComponent<SkinnedMeshRenderer>();
                geometry.rootBone = bone; geometry.bones = new[] { bone };
                geometry.sharedMaterials = new[] { geometryMaterial };
                var overlay = Child(root.transform, "Geometry-named overlay helper").gameObject.AddComponent<MeshRenderer>();
                overlay.sharedMaterials = new[] { overlayMaterial };
                var mixed = Child(root.transform, "Mixed slots with type5 after null and type1").gameObject.AddComponent<MeshRenderer>();
                mixed.sharedMaterials = new[] { null, geometryMaterial, overlayMaterial };
                var untouchedVisible = Child(root.transform, "Untargeted enabled renderer").gameObject.AddComponent<MeshRenderer>();
                var untouchedHidden = Child(root.transform, "Untargeted disabled renderer").gameObject.AddComponent<MeshRenderer>();
                untouchedVisible.sharedMaterial = geometryMaterial; untouchedVisible.enabled = true;
                untouchedHidden.sharedMaterial = geometryMaterial; untouchedHidden.enabled = false;
                var animator = root.AddComponent<Animator>(); animator.enabled = false;
                var camera = Child(root.transform, "Scratch disabled camera").gameObject.AddComponent<Camera>(); camera.enabled = false;
                var controls = root.AddComponent<EndfieldPreviewControls>();
                controls.animator = animator; controls.previewCamera = camera; controls.cameraTarget = root.transform;
                controls.optionalVisorRenderers = new Renderer[] { geometry, null, overlay, mixed };
                controls.visorVisible = true;
                geometry.enabled = overlay.enabled = mixed.enabled = false;
                var geometrySlots = geometry.sharedMaterials; var overlaySlots = overlay.sharedMaterials; var mixedSlots = mixed.sharedMaterials;

                Action<string, bool> verifyState = (step, visible) =>
                {
                    report.visibility.Add(new Visibility { step = step, requested = visible, visorFlag = controls.visorVisible,
                        geometry = geometry.enabled, overlay = overlay.enabled, mixedSlots = mixed.enabled });
                    Require(report, controls.visorVisible == visible && geometry.enabled == visible, step + ": geometric visor follows requested visibility");
                    Require(report, !overlay.enabled && !mixed.enabled, step + ": any shared type5 slot keeps overlay helper disabled");
                    Require(report, geometry.sharedMaterials.SequenceEqual(geometrySlots) && overlay.sharedMaterials.SequenceEqual(overlaySlots)
                        && mixed.sharedMaterials.SequenceEqual(mixedSlots) && geometryMaterial.GetFloat("_MaterialType") == 1f
                        && overlayMaterial.GetFloat("_MaterialType") == 5f, step + ": shared material references and types are unchanged");
                    Require(report, bone.gameObject.activeSelf && bone.gameObject.activeInHierarchy && bone.parent == root.transform
                        && bone.localPosition.Equals(bonePosition) && bone.localRotation.Equals(boneRotation) && bone.localScale.Equals(boneScale)
                        && geometry.rootBone == bone && geometry.bones.Length == 1 && geometry.bones[0] == bone,
                        step + ": root bone and bone binding are unchanged");
                    Require(report, untouchedVisible.enabled && !untouchedHidden.enabled && !animator.enabled && !camera.enabled
                        && geometry.gameObject.activeSelf && overlay.gameObject.activeSelf && mixed.gameObject.activeSelf,
                        step + ": untargeted components and object activation are unchanged");
                };

                var start = typeof(EndfieldPreviewControls).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
                Require(report, start != null, "real preview Start method exists");
                start.Invoke(controls, null);
                verifyState("Start(visorVisible=true)", true);
                foreach (bool visible in new[] { true, false, true })
                {
                    controls.SetVisorVisible(visible);
                    verifyState("SetVisorVisible(" + visible.ToString().ToLowerInvariant() + ")", visible);
                }
                Require(report, root.scene == temporary && temporary.GetRootGameObjects().Length == 1
                    && root.GetComponentsInChildren<Transform>(true).All(child => child.gameObject.scene == temporary),
                    "all scratch objects belong only to the temporary scene");
                Trace(report, "after real control checks", temporary);
            }
            catch (Exception error) { failure = error; }
            finally
            {
                Action<Action> cleanupStep = action =>
                {
                    try { action(); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException(failure, cleanup); }
                };
                cleanupStep(() => { if (scratchRoot != null) Object.DestroyImmediate(scratchRoot); });
                cleanupStep(() =>
                {
                    if (temporary.IsValid() && temporary.isLoaded)
                        Require(report, EditorSceneManager.CloseScene(temporary, true), "temporary scene closes without save");
                });
                cleanupStep(() =>
                {
                    if (prior.IsValid() && prior.isLoaded) SceneManager.SetActiveScene(prior);
                });
                cleanupStep(() => { if (geometryMaterial != null) Object.DestroyImmediate(geometryMaterial); });
                cleanupStep(() => { if (overlayMaterial != null) Object.DestroyImmediate(overlayMaterial); });
                cleanupStep(() =>
                {
                    report.temporarySceneClosed = !temporary.IsValid() || !temporary.isLoaded;
                    report.activeSceneRestored = prior.IsValid() && prior.isLoaded && SceneManager.GetActiveScene() == prior;
                    report.transientMaterialsDestroyed = geometryMaterial == null && overlayMaterial == null;
                    report.scratchObjectsDestroyed = scratchRoot == null;
                    report.preexistingScenesUnchanged = SceneManager.sceneCount == existing.Length
                        && existing.All(state => state.scene.IsValid() && state.scene.isLoaded == state.loaded && state.scene.isDirty == state.dirty
                            && (!state.loaded || state.scene.GetRootGameObjects().Select(root => root.GetInstanceID()).OrderBy(id => id).SequenceEqual(state.roots)));
                    Trace(report, "after cleanup", temporary);
                    Require(report, report.temporarySceneClosed && report.activeSceneRestored && report.preexistingScenesUnchanged
                        && report.transientMaterialsDestroyed && report.scratchObjectsDestroyed,
                        "cleanup restores active scene and original clean/dirty/root states, destroys all scratch objects and materials");
                });
                report.error = failure?.ToString(); report.passed = failure == null && report.checks.All(check => check.passed);
                report.completedUtc = DateTime.UtcNow.ToString("O");
                File.WriteAllText(path, JsonUtility.ToJson(report, true));
            }
            if (failure != null) throw new InvalidOperationException("Preview control checks failed; see " + path, failure);
        }

        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name);
            try
            {
                if (child.scene != parent.gameObject.scene) SceneManager.MoveGameObjectToScene(child, parent.gameObject.scene);
                child.transform.SetParent(parent, false);
                if (child.scene != parent.gameObject.scene) throw new InvalidDataException("Scratch child scene ownership failed: " + name);
                return child.transform;
            }
            catch { Object.DestroyImmediate(child); throw; }
        }
        static void Trace(Report report, string stage, Scene temporary)
        {
            Scene active = SceneManager.GetActiveScene();
            report.sceneTrace.Add(new SceneTrace { stage = stage, sceneCount = SceneManager.sceneCount,
                activeHandle = active.handle, activePath = active.IsValid() ? active.path : null,
                temporaryHandle = temporary.handle, temporaryValid = temporary.IsValid(),
                temporaryLoaded = temporary.IsValid() && temporary.isLoaded, temporaryActive = active == temporary });
        }
        static string SceneDetail(Scene temporary)
        {
            Scene active = SceneManager.GetActiveScene();
            return "temporary handle=" + temporary.handle + ", valid=" + temporary.IsValid()
                + ", loaded=" + (temporary.IsValid() && temporary.isLoaded) + ", active handle=" + active.handle
                + ", scene count=" + SceneManager.sceneCount;
        }
        static void Require(Report report, bool condition, string name, string detail = null)
        {
            report.checks.Add(new Check { name = name, detail = detail, passed = condition });
            if (!condition) throw new InvalidDataException(name + (detail == null ? "" : ": " + detail));
        }
    }
}
