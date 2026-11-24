using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMD.Viewer.Editor;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>One-open deployment only. Never switches the selected actor,
    /// samples animation, moves cameras, renders, or restores scene state.
    /// Read-only typed observations guard the existing Viewer references.</summary>
    public static class EndfieldNativePreGBDeploymentChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string ReportPath = "TestResults/ArdeliaFurSource/NativePreGB/scene-deployment.json";

        [Serializable] sealed class ReferenceRow
        {
            public string name, type, globalObjectId;
            public int beforeInstanceId, afterConfigureInstanceId, afterSaveInstanceId;
            public bool sameAfterConfigure, sameAfterSave;
        }
        [Serializable] sealed class MaterialRow
        {
            public string path, guid, beforeSHA256, afterSHA256;
            public int instanceId;
        }
        [Serializable] sealed class BindingRow
        {
            public int sourceEvent, materialSlot, rendererInstanceId, materialInstanceId, normalMode, clipMode;
            public string rendererPath, rendererGlobalObjectId, materialPath, materialGUID, sourceProgram;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-pregb-deployment-v1";
            public string scope = "Deployment in the sole original scene: asset-only source preflight, one OpenScene, "
                + "direct inactive-or-active Ardelia entry, source Configure, targeted material saves and SaveScene. "
                + "Original Viewer entry/root/animator/controls/camera references and typed interaction/camera states "
                + "are observed before/after; no state restoration, actor selection, animation sampling or rendering. "
                + "Successful save is not GPU validation, independent YAML validation or reopen acceptance.";
            public bool passed, saved, materialPreflightPassed, referencesUnchangedAfterConfigure, referencesUnchangedAfterSave;
            public bool typedViewerStateUnchangedAfterConfigure, typedViewerStateUnchangedAfterSave;
            public bool gpuValidated, reopenValidated;
            public string error, scenePath = ScenePath, sceneBeforeSHA256, sceneAfterSHA256;
            public string componentGlobalObjectId, sourceEvidence;
            public int openSceneCount, explicitRenderCalls, selectedCharacterBefore, selectedCharacterAfter;
            public int characterCount, componentInstanceId, componentSubjectInstanceId, ownerCameraInstanceId;
            public bool actorInitiallyActiveSelf, actorInitiallyActiveInHierarchy, componentEnabled;
            public EndfieldArdeliaNativePreGB.Report assetPreflight, installedInputs;
            public List<ReferenceRow> references = new List<ReferenceRow>();
            public List<MaterialRow> materials = new List<MaterialRow>();
            public List<BindingRow> bindings = new List<BindingRow>();
        }

        sealed class StrongReference
        {
            public Object original;
            public Func<Object> read;
            public ReferenceRow audit;
        }
        sealed class TypedCheck
        {
            public string name;
            public Func<bool> unchanged;
        }
        [Serializable] sealed class ComparerRow
        { public string name; public bool expected, actual; }
        [Serializable] sealed class ComparerReport
        {
            public string schema = "endfield-native-pregb-reference-comparer-v1";
            public bool passed;
            public string scope = "Temporary HideAndDontSave objects only; no OpenScene, SaveScene or deployment rerun. "
                + "Unity fake-null is equivalent to real null when the original observation was null. "
                + "Live references still require managed identity and the original instance ID.";
            public List<ComparerRow> rows = new List<ComparerRow>();
        }

        public static void RunReferenceComparerChecks()
        {
            var report = new ComparerReport();
            GameObject first = null, second = null, destroyed = null;
            try
            {
                first = new GameObject("NativePreGBComparerFirst") { hideFlags = HideFlags.HideAndDontSave };
                second = new GameObject("NativePreGBComparerSecond") { hideFlags = HideFlags.HideAndDontSave };
                destroyed = new GameObject("NativePreGBComparerDestroyed") { hideFlags = HideFlags.HideAndDontSave };
                Check("real null / real null", null, null, 0, true);
                Check("same live object", first, first, Id(first), true);
                Check("live / null", first, null, Id(first), false);
                Check("live / another live", first, second, Id(first), false);
                int originalLiveId = Id(destroyed);
                Object.DestroyImmediate(destroyed);
                Need(!ReferenceEquals(destroyed, null) && destroyed == null, "Destroyed control must be a real Unity fake-null wrapper.");
                Check("fake-null wrapper / real null", destroyed, null, Id(destroyed), true);
                Check("real null / fake-null wrapper", null, destroyed, 0, true);
                Check("fake-null wrapper / same wrapper", destroyed, destroyed, Id(destroyed), true);
                Check("originally live object destroyed after observation", destroyed, null, originalLiveId, false);
                report.passed = report.rows.All(row => row.actual == row.expected);
                Need(report.passed, "Unity strong-reference comparer controls failed.");
                Debug.Log("ZMD_NATIVE_PREGB_REFERENCE_COMPARER_PASS checks=" + report.rows.Count);
            }
            finally
            {
                if (first != null) Object.DestroyImmediate(first);
                if (second != null) Object.DestroyImmediate(second);
                if (destroyed != null) Object.DestroyImmediate(destroyed);
                string output = Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                    "TestResults/ArdeliaFurSource/NativePreGB/reference-comparer.json");
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output, JsonUtility.ToJson(report, true));
            }
            void Check(string name, Object before, Object after, int originalId, bool expected)
                => report.rows.Add(new ComparerRow { name = name, expected = expected,
                    actual = SameReference(before, after, originalId) });
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }

        static void Run()
        {
            var report = new Report();
            string project = Directory.GetParent(Application.dataPath).FullName;
            string sceneFile = Path.Combine(project, ScenePath);
            string reportFile = Path.Combine(project, ReportPath);
            try
            {
                Need(!EditorApplication.isPlayingOrWillChangePlaymode, "Deploy only in Edit Mode; never start preview playback.");
                report.sceneBeforeSHA256 = Hash(sceneFile);
                report.assetPreflight = EndfieldArdeliaNativePreGB.ValidateFormalMaterialInputsBatch();
                Need(report.assetPreflight.preflightPassed && report.assetPreflight.sourceDrawCount == 10
                    && report.assetPreflight.mappedNormalDrawCount == 10, "The ten formal source material inputs are not qualified.");
                report.materialPreflightPassed = true;

                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                report.openSceneCount++;
                Need(scene.IsValid() && scene.path == ScenePath, "The unique original Viewer scene did not open.");
                var viewers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<EndfieldViewerController>(true)).ToArray();
                Need(viewers.Length == 1, "Require exactly one Viewer in the original scene.");
                var viewer = viewers[0];
                Need(viewer.characters != null && viewer.characters.Length > 0, "Original Viewer character references are missing.");
                var originalEntries = viewer.characters;
                var entries = originalEntries.ToArray();
                var selected = entries.Where(entry => entry?.definition?.characterId == EndfieldArdeliaNativePreGB.CharacterId).ToArray();
                Need(selected.Length == 1, "Require the single registered Ardelia entry; do not synthesize a replacement.");
                var actor = selected[0];
                Need(actor.root != null && actor.animator != null && actor.controls != null && actor.controls.previewCamera != null,
                    "Registered Ardelia root/animator/controls/camera references must already exist.");
                report.actorInitiallyActiveSelf = actor.root.activeSelf;
                report.actorInitiallyActiveInHierarchy = actor.root.activeInHierarchy;
                report.characterCount = entries.Length;
                report.selectedCharacterBefore = viewer.selectedCharacter;

                var references = new List<StrongReference>();
                var checks = new List<TypedCheck>();
                ObserveReference("viewer", () => viewer);
                ObserveReference("viewer.document", () => viewer.document);
                ObserveReference("viewer.styleSheet", () => viewer.styleSheet);
                Observe(() => ReferenceEquals(viewer.characters, originalEntries), "Viewer character array identity");
                ObserveValue(viewer.selectedCharacter, () => viewer.selectedCharacter, "Viewer selected character");
                ObserveValue(viewer.interfaceVisible, () => viewer.interfaceVisible, "Viewer interface visibility");
                ObserveValue(viewer.loop, () => viewer.loop, "Viewer loop");
                ObserveValue(viewer.cameraLocked, () => viewer.cameraLocked, "Viewer camera lock");
                ObserveValue(viewer.showDiagnostics, () => viewer.showDiagnostics, "Viewer diagnostics visibility");
                ObserveValue(viewer.enabled, () => viewer.enabled, "Viewer enabled");
                if (viewer.document != null) ObserveValue(viewer.document.enabled, () => viewer.document.enabled, "Viewer document enabled");

                for (int index = 0; index < entries.Length; ++index)
                {
                    int slot = index;
                    var entry = entries[slot];
                    string name = "characters[" + slot + "]";
                    Observe(() => ReferenceEquals(viewer.characters[slot], entry), name + " managed entry identity");
                    ObserveReference(name + ".definition", () => viewer.characters[slot]?.definition);
                    ObserveReference(name + ".root", () => viewer.characters[slot]?.root);
                    ObserveReference(name + ".animator", () => viewer.characters[slot]?.animator);
                    ObserveReference(name + ".controls", () => viewer.characters[slot]?.controls);
                    ObserveReference(name + ".previewCamera", () => viewer.characters[slot]?.controls?.previewCamera);
                    if (entry == null) continue;
                    ObserveValue(entry.materialPreviewOnly, () => entry.materialPreviewOnly, name + " material preview mode");
                    if (entry.root != null)
                    {
                        var root = entry.root;
                        ObserveValue(root.activeSelf, () => root.activeSelf, name + " root activeSelf");
                        ObserveValue(root.layer, () => root.layer, name + " root layer");
                        ObserveTransform(root.transform, name + " root transform");
                    }
                    if (entry.animator != null)
                    {
                        var animator = entry.animator;
                        ObserveReference(name + ".animator.avatar", () => animator.avatar);
                        ObserveReference(name + ".animator.controller", () => animator.runtimeAnimatorController);
                        ObserveValue(animator.enabled, () => animator.enabled, name + " animator enabled");
                        ObserveValue(animator.speed, () => animator.speed, name + " animator speed");
                    }
                    if (entry.controls == null) continue;
                    var controls = entry.controls;
                    ObserveReference(name + ".controls.animator", () => controls.animator);
                    ObserveReference(name + ".controls.previewCamera", () => controls.previewCamera);
                    ObserveReference(name + ".controls.sourceOverview", () => controls.sourceOverview);
                    ObserveReference(name + ".controls.cameraTarget", () => controls.cameraTarget);
                    ObserveReference(name + ".controls.keyLight", () => controls.keyLight);
                    ObserveValue(controls.enabled, () => controls.enabled, name + " controls enabled");
                    ObserveValue(controls.paused, () => controls.paused, name + " controls paused");
                    ObserveValue(controls.selectedClip, () => controls.selectedClip, name + " selected clip");
                    ObserveValue(controls.playbackSpeed, () => controls.playbackSpeed, name + " playback speed");
                    ObserveValue(controls.loop, () => controls.loop, name + " controls loop");
                    ObserveValue(controls.showControls, () => controls.showControls, name + " controls visibility");
                    ObserveValue(controls.externalInterface, () => controls.externalInterface, name + " controls interface owner");
                    if (controls.previewCamera == null) continue;
                    var camera = controls.previewCamera;
                    ObserveTransform(camera.transform, name + " camera transform");
                    ObserveValue(camera.enabled, () => camera.enabled, name + " camera enabled");
                    ObserveValue(camera.cullingMask, () => camera.cullingMask, name + " camera culling mask");
                    ObserveValue(camera.fieldOfView, () => camera.fieldOfView, name + " camera FOV");
                    ObserveValue(camera.orthographic, () => camera.orthographic, name + " camera projection mode");
                    ObserveValue(camera.orthographicSize, () => camera.orthographicSize, name + " camera ortho size");
                    ObserveValue(camera.nearClipPlane, () => camera.nearClipPlane, name + " camera near plane");
                    ObserveValue(camera.farClipPlane, () => camera.farClipPlane, name + " camera far plane");
                }

                var configured = EndfieldArdeliaNativePreGB.Configure(actor);
                // Configure dirties memory only. These are still the original
                // material files before the targeted saves below.
                foreach (var material in configured.Bindings.Select(binding => binding.material).Distinct())
                {
                    string path = AssetDatabase.GetAssetPath(material);
                    report.materials.Add(new MaterialRow { path = path, guid = AssetDatabase.AssetPathToGUID(path),
                        instanceId = material.GetInstanceID(), beforeSHA256 = Hash(Path.Combine(project, path)) });
                }
                Need(report.materials.Count == 10, "Deploy only the ten audited distinct source materials.");
                var component = configured.Component;
                Need(component != null && component.enabled && ReferenceEquals(component.subject, actor.root.transform)
                    && configured.DrawCount == 10 && configured.MappedNormalDrawCount == 10
                    && configured.Audit.sourceContractBound, "Native PreGB component/source bindings were not installed.");
                report.installedInputs = configured.Audit;
                report.componentInstanceId = component.GetInstanceID();
                report.componentSubjectInstanceId = component.subject.GetInstanceID();
                report.ownerCameraInstanceId = actor.controls.previewCamera.GetInstanceID();
                report.componentEnabled = component.enabled;
                report.sourceEvidence = component.sourceEvidence;
                foreach (var binding in component.bindings)
                {
                    Need(ReferenceEquals(binding.renderer.sharedMaterials[binding.materialSlot], binding.material), "Installed binding lost its original material reference.");
                    string path = AssetDatabase.GetAssetPath(binding.material);
                    report.bindings.Add(new BindingRow { sourceEvent = binding.sourceEvent, materialSlot = binding.materialSlot,
                        rendererInstanceId = binding.renderer.GetInstanceID(), materialInstanceId = binding.material.GetInstanceID(),
                        rendererPath = AnimationUtility.CalculateTransformPath(binding.renderer.transform, actor.root.transform),
                        rendererGlobalObjectId = GlobalObjectId.GetGlobalObjectIdSlow(binding.renderer).ToString(),
                        materialPath = path, materialGUID = AssetDatabase.AssetPathToGUID(path), sourceProgram = binding.sourceProgram,
                        normalMode = binding.normalMode, clipMode = binding.clipMode });
                }
                VerifyReferences(false);
                report.referencesUnchangedAfterConfigure = true;
                VerifyTypedState();
                report.typedViewerStateUnchangedAfterConfigure = true;

                // Save only the installer-owned materials, never SaveAssets()
                // or a scene-wide serialized-state overwrite/restore.
                foreach (var material in configured.Bindings.Select(binding => binding.material).Distinct())
                    AssetDatabase.SaveAssetIfDirty(material);
                Need(EditorSceneManager.SaveScene(scene, ScenePath, false), "Saving the original scene failed.");
                report.saved = true;
                VerifyReferences(true);
                report.referencesUnchangedAfterSave = true;
                VerifyTypedState();
                report.typedViewerStateUnchangedAfterSave = true;
                Need(ReferenceEquals(component, actor.controls.previewCamera.GetComponent<EndfieldNativePreGB>())
                    && component.GetInstanceID() == report.componentInstanceId, "Saved native component identity changed.");
                report.componentGlobalObjectId = GlobalObjectId.GetGlobalObjectIdSlow(component).ToString();
                report.selectedCharacterAfter = viewer.selectedCharacter;
                foreach (var material in report.materials)
                {
                    Need(AssetDatabase.AssetPathToGUID(material.path) == material.guid, "Saved source material GUID changed.");
                    material.afterSHA256 = Hash(Path.Combine(project, material.path));
                }
                report.sceneAfterSHA256 = Hash(sceneFile);
                report.passed = true;
                Debug.Log("ZMD_NATIVE_PREGB_DEPLOYMENT_PASS saved=true materials=" + report.materials.Count
                    + " bindings=" + report.bindings.Count + " originalReferences=" + report.references.Count);

                void ObserveReference(string name, Func<Object> read)
                {
                    var value = read();
                    var row = new ReferenceRow { name = name, type = value == null ? null : value.GetType().FullName,
                        beforeInstanceId = Id(value), globalObjectId = value == null ? null : GlobalObjectId.GetGlobalObjectIdSlow(value).ToString() };
                    report.references.Add(row);
                    references.Add(new StrongReference { original = value, read = read, audit = row });
                }
                void Observe(Func<bool> check, string name) => checks.Add(new TypedCheck { name = name, unchanged = check });
                void ObserveValue<T>(T before, Func<T> read, string name) => Observe(() => EqualityComparer<T>.Default.Equals(before, read()), name);
                void ObserveTransform(Transform value, string name)
                {
                    ObserveValue(value.localPosition, () => value.localPosition, name + " local position");
                    ObserveValue(value.localRotation, () => value.localRotation, name + " local rotation");
                    ObserveValue(value.localScale, () => value.localScale, name + " local scale");
                }
                void VerifyTypedState()
                {
                    foreach (var check in checks) Need(check.unchanged(), "Original Viewer state changed: " + check.name);
                }
                void VerifyReferences(bool afterSave)
                {
                    VerifyTypedState();
                    foreach (var reference in references)
                    {
                        Object current = reference.read();
                        bool same = SameReference(reference.original, current, reference.audit.beforeInstanceId);
                        if (afterSave) { reference.audit.afterSaveInstanceId = Id(current); reference.audit.sameAfterSave = same; }
                        else { reference.audit.afterConfigureInstanceId = Id(current); reference.audit.sameAfterConfigure = same; }
                        Need(same, "Original Viewer strong reference changed: " + reference.audit.name);
                    }
                }
            }
            catch (Exception error)
            {
                report.error = error.ToString();
                throw;
            }
            finally
            {
                // Report DTO only. No scene or component JSON is captured or
                // restored on success or failure. Failure never saves again.
                Directory.CreateDirectory(Path.GetDirectoryName(reportFile));
                File.WriteAllText(reportFile, JsonUtility.ToJson(report, true));
            }
        }

        static int Id(Object value) => value == null ? 0 : value.GetInstanceID();
        static bool SameReference(Object before, Object after, int originalId)
        {
            // Serialized optional PPtrs can be represented by either a real
            // managed null or Unity's native-null wrapper. A previously live
            // target disappearing is still a failure, even if both wrappers
            // have become Unity-null by the time this comparison runs.
            if (before == null || after == null) return before == null && after == null && originalId == 0;
            return ReferenceEquals(before, after) && before.GetInstanceID() == originalId && after.GetInstanceID() == originalId;
        }
        static string Hash(string path)
        {
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }
}
