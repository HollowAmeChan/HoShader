using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMD.Tests;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    public static class EndfieldViewerSetup
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Root = "Assets/EndfieldPreview/Viewer";
        const string Package = "Packages/com.hoshader.zmd-viewer";
        const string OriginalEnvironment = "Assets/EndfieldLocal/CharInfoCubemap/T_hdri_reflection_char_01.asset";
        const string EndministratorId = "chr_0003_endminf";

        [Serializable] sealed class Report
        {
            public string schema = "zmd-viewer-setup-v1", unity, project, scene = ScenePath;
            public int playableMotions, characterCount, selectedCharacter, unpackedLegacyStages, environmentFallbacksReplaced;
            public bool materialsUnchanged, baselineClipsUnchanged, preservedControlsGuid, preservedCameraGuid, preservedRegisteredActors, preservedSelection, legacyStageAssetDependencyRemoved, legacyEnvironmentDependencyRemoved;
            public string[] sceneDependencies, features;
        }

        [MenuItem("HoShader/Endfield Viewer/Configure saved original preview")]
        public static void Configure()
        {
            if (!File.Exists(ScenePath)) throw new InvalidOperationException("Install the original local preview assets first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save the current scene before explicit viewer configuration.");
            var materialHashes = Directory.GetFiles("Assets/EndfieldPreview/Materials", "*.mat").ToDictionary(p => p, Hash);
            var baselineHashes = Directory.GetFiles("Assets/EndfieldLocal/PreparedOriginal", "*.anim").ToDictionary(p => p, Hash);
            var motionReport = EndfieldMotionImporter.Import();
            if (motionReport.playableClipCount < 12 || motionReport.failed.Count > 0)
                throw new InvalidOperationException("Review the motion import report before configuring an incomplete viewer.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var profile = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(Root + "/Endministrator.asset");
            if (profile == null || profile.characterId != EndministratorId) throw new InvalidOperationException("The Endministrator profile is missing or has a different actor identity.");
            var viewer = FindViewer(scene);
            var registered = viewer != null && viewer.characters != null ? viewer.characters : Array.Empty<EndfieldViewerCharacter>();
            int previousSelection = viewer != null ? viewer.selectedCharacter : 0;
            var matches = registered.Select((character, index) => new { character, index })
                .Where(item => item.character?.definition != null && item.character.definition.characterId == EndministratorId).ToArray();
            if (matches.Length > 1) throw new InvalidOperationException("Duplicate Endministrator registrations require explicit review.");
            int formalIndex = matches.Length == 1 ? matches[0].index : registered.Length;
            // In a multi-actor scene FindFirstObjectByType may select the other actor
            // or miss the inactive Endministrator. Resolve the registered identity first.
            var controls = matches.Length == 1 ? matches[0].character.controls : scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<EndfieldPreviewControls>(true)).SingleOrDefault();
            if (controls == null || controls.animator == null || controls.gameObject.scene != scene)
                throw new InvalidOperationException("The saved formal Endministrator actor is missing or ambiguous.");
            int unpacked = 0;
            // The original floor/wall meshes and shaders were already installed on this
            // instance. Remove only its obsolete external prefab inheritance, retaining
            // transforms, original mesh/material overrides and every feature reference.
            foreach (var candidate in controls.gameObject.scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray())
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(candidate)) continue;
                string prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(candidate);
                if (prefab.IndexOf("/MenuStage/EndfieldUIStage.fbx", StringComparison.OrdinalIgnoreCase) < 0) continue;
                PrefabUtility.UnpackPrefabInstance(candidate, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                candidate.transform.root.name = "Endfield original character menu stage";
                unpacked++;
            }
            int environments = BindOriginalEnvironmentFallback();
            if (viewer == null) viewer = new GameObject("Endfield character viewer").AddComponent<EndfieldViewerController>();
            var doc = viewer.GetComponent<UIDocument>(); if (doc == null) doc = viewer.gameObject.AddComponent<UIDocument>();
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Root + "/ViewerPanel.asset");
            if (panel == null) { panel = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(panel, Root + "/ViewerPanel.asset"); }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Package + "/Runtime/UI/EndfieldViewer.tss");
            if (panel.themeStyleSheet == null) throw new InvalidOperationException("Viewer runtime theme missing.");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1600, 900);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = .5f;
            panel.sortingOrder = 100;
            doc.panelSettings = panel;
            viewer.document = doc;
            viewer.styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(Package + "/Runtime/UI/EndfieldViewer.uss");
            var updated = registered.ToList();
            var formal = new EndfieldViewerCharacter {
                definition = profile, root = controls.animator.gameObject, animator = controls.animator, controls = controls,
                renderContractEvidence = "Original saved formal actor/camera contract; TestResults/ViewerSetup and capability/Player evidence. Endministrator-specific capsules, capture matrices and source lighting; never reuse for another actor."
            };
            if (formalIndex < updated.Count) updated[formalIndex] = formal;
            else updated.Add(formal);
            viewer.characters = updated.ToArray();
            bool hadSelection = previousSelection >= 0 && previousSelection < registered.Length;
            viewer.selectedCharacter = hadSelection ? previousSelection : formalIndex;
            bool preservedActors = registered.Where((character, index) => index != formalIndex)
                .All(character => viewer.characters.Contains(character));
            int expectedCharacters = viewer.characters.Length;
            int expectedSelection = viewer.selectedCharacter;
            controls.clips = profile.motions.Select(m => m.clip).ToArray();
            controls.selectedClip = Mathf.Clamp(controls.selectedClip, 0, Mathf.Max(0, controls.clips.Length - 1));
            controls.externalInterface = true;
            controls.showControls = false;
            EditorUtility.SetDirty(controls); EditorUtility.SetDirty(viewer); EditorUtility.SetDirty(doc); EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(viewer.gameObject.scene);
            EditorSceneManager.SaveScene(viewer.gameObject.scene, ScenePath);
            scene = EditorSceneManager.OpenScene(ScenePath);
            viewer = FindViewer(scene);
            var savedFormal = viewer.characters.Single(character => character?.definition != null && character.definition.characterId == EndministratorId);
            var dependencies = AssetDatabase.GetDependencies(ScenePath, true);
            var report = new Report {
                unity = Application.unityVersion, project = Path.GetFullPath("."), playableMotions = profile.motions.Count(m => m != null && m.IsPlayable),
                characterCount = viewer.characters.Length, selectedCharacter = viewer.selectedCharacter,
                preservedRegisteredActors = preservedActors && viewer.characters.Length == expectedCharacters,
                preservedSelection = viewer.selectedCharacter == expectedSelection,
                unpackedLegacyStages = unpacked,
                environmentFallbacksReplaced = environments,
                materialsUnchanged = materialHashes.All(p => Hash(p.Key) == p.Value),
                baselineClipsUnchanged = baselineHashes.All(p => Hash(p.Key) == p.Value),
                preservedControlsGuid = AssetDatabase.AssetPathToGUID(Package + "/Runtime/Compatibility/EndfieldPreviewControls.cs") == "c899a4410206a354495251f3b5dd6a51",
                preservedCameraGuid = AssetDatabase.AssetPathToGUID(Package + "/Runtime/Compatibility/EndfieldSourceOverviewCamera.cs") == "58d0affc13d430a499d5c5582739f6cf",
                legacyStageAssetDependencyRemoved = !dependencies.Any(p => p.IndexOf("/MenuStage/", StringComparison.OrdinalIgnoreCase) >= 0),
                legacyEnvironmentDependencyRemoved = !dependencies.Any(p => p.EndsWith("/StudioReflection.cubemap", StringComparison.OrdinalIgnoreCase)),
                sceneDependencies = dependencies,
                features = savedFormal.controls.previewCamera.GetComponents<MonoBehaviour>().Where(c => c != null).Select(c => c.GetType().FullName).ToArray()
            };
            Directory.CreateDirectory("TestResults/ViewerSetup");
            File.WriteAllText("TestResults/ViewerSetup/viewer-setup.json", JsonUtility.ToJson(report, true));
            if (!report.materialsUnchanged || !report.baselineClipsUnchanged || !report.preservedControlsGuid || !report.preservedCameraGuid || !report.preservedRegisteredActors || !report.preservedSelection || !report.legacyStageAssetDependencyRemoved || !report.legacyEnvironmentDependencyRemoved)
                throw new InvalidOperationException("Viewer migration invariants failed. Inspect TestResults/ViewerSetup/viewer-setup.json.");
            Debug.Log("ZMD_VIEWER_SETUP_OK motions=" + report.playableMotions + " legacyPrefabRemoved=" + report.legacyStageAssetDependencyRemoved);
        }

        static EndfieldViewerController FindViewer(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<EndfieldViewerController>(true)).SingleOrDefault();

        static int BindOriginalEnvironmentFallback()
        {
            var legacy = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/EndfieldPreview/StudioReflection.cubemap");
            if (legacy == null) return 0;
            var original = AssetDatabase.LoadAssetAtPath<Cubemap>(OriginalEnvironment);
            if (original == null) throw new InvalidOperationException("Original CharInfo environment cube is required: " + OriginalEnvironment);
            int replaced = 0;
            if (RenderSettings.customReflection == legacy) { RenderSettings.customReflection = original; replaced++; }
            foreach (var probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (probe.gameObject.scene.path != ScenePath || probe.customBakedTexture != legacy) continue;
                probe.customBakedTexture = original;
                EditorUtility.SetDirty(probe);
                replaced++;
            }
            return replaced;
        }

        public static void ConfigureBatch()
        {
            try { Configure(); if (Application.isBatchMode) EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); if (Application.isBatchMode) EditorApplication.Exit(1); else throw; }
        }
        static string Hash(string file)
        {
            using (var sha = SHA256.Create()) using (var stream = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(stream));
        }
    }
}
