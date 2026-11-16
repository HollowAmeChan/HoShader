using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Viewer;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>
    /// Publishes a staged Yvonne definition and an actor-local AnimatorController.
    /// This importer deliberately stops at the data contract: it does not create
    /// a scene actor or infer camera, material, MC1, IK, or effect bindings.
    /// </summary>
    public static class EndfieldYvonneDefinitionImporter
    {
        const string SourceRoot = "Assets/EndfieldLocal/Yvonne";
        const string MotionManifest = SourceRoot + "/motion-manifest.json";
        const string ProfilePath = "Assets/EndfieldPreview/Viewer/Yvonne.asset";
        const string ControllerPath = SourceRoot + "/Yvonne.controller";
        const string ReportPath = "TestResults/YvonneIntegration/definition-import.json";

        [Serializable] sealed class StagedManifest
        {
            public string schema, sourceReport, sourceReportSha256, scope;
            public int selectedCount, availableExportedCount, excludedEffectClipCount;
            public StagedMotion[] motions;
        }
        [Serializable] sealed class StagedMotion
        {
            public string name, asset, pathId, sourceAssetFile, sourceBundle, sha256;
            public long bytes;
        }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-yvonne-definition-import-v1", utc, unity, project, error;
            public bool passed, manifestValid, profileWritten, controllerWritten;
            public int stagedMotions, importedMotions, controllerStates;
            public string profilePath, controllerPath;
            public string[] missingAssets = Array.Empty<string>();
            public string[] rejectedAssets = Array.Empty<string>();
        }

        [MenuItem("HoShader/Endfield Viewer/Import Yvonne definition (staged)")]
        public static void ImportMenu() => ImportBatch();

        public static void ImportBatch()
        {
            var report = new Report {
                utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                project = Path.GetFullPath("."), profilePath = ProfilePath, controllerPath = ControllerPath
            };
            try
            {
                EnsureDirectory(ProfilePath);
                var manifest = ReadManifest();
                report.manifestValid = manifest != null
                    && manifest.schema == "endfield-yvonne-motion-staging-v1"
                    && manifest.motions != null && manifest.selectedCount == manifest.motions.Length;
                if (!report.manifestValid) throw new InvalidDataException("Invalid staged Yvonne motion manifest: " + MotionManifest);
                report.stagedMotions = manifest.motions.Length;
                if (manifest.availableExportedCount != 326 || manifest.excludedEffectClipCount != 5)
                    throw new InvalidDataException("Yvonne staging counts do not match the audited current build.");

                var missing = new List<string>();
                var rejected = new List<string>();
                var entries = new List<EndfieldMotionEntry>();
                var clips = new List<AnimationClip>();
                foreach (var staged in manifest.motions)
                {
                    if (staged == null || string.IsNullOrWhiteSpace(staged.name) || string.IsNullOrWhiteSpace(staged.asset))
                    { rejected.Add(staged?.name ?? "<null>"); continue; }
                    if (!staged.name.StartsWith("A_actor_yvonne_", StringComparison.Ordinal)
                        || staged.name.StartsWith("A_fx_", StringComparison.Ordinal)
                        || staged.name.StartsWith("P_", StringComparison.Ordinal))
                    { rejected.Add(staged.name); continue; }
                    string assetPath = SourceRoot + "/" + staged.asset.Replace('\\', '/').TrimStart('/');
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
                    if (clip == null) { missing.Add(assetPath); continue; }
                    if (clip.name != staged.name) { rejected.Add(staged.name + " (clip name mismatch)"); continue; }
                    clips.Add(clip);
                    entries.Add(new EndfieldMotionEntry {
                        id = staged.name,
                        displayName = DisplayName(staged.name),
                        category = Category(staged.name),
                        source = assetPath,
                        provenance = "Current unpack build 20260711_22ed0593; staged SHA256=" + staged.sha256,
                        bindingStatus = "verified: staged original clip; source path audit and finite-value audit passed; runtime features remain separate",
                        clip = clip,
                        loop = IsLoop(staged.name)
                    });
                }
                report.missingAssets = missing.ToArray(); report.rejectedAssets = rejected.ToArray();
                if (missing.Count != 0 || rejected.Count != 0 || entries.Count != manifest.selectedCount)
                    throw new InvalidDataException("Yvonne staged motions are incomplete; no definition was published.");

                var profile = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(ProfilePath);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<EndfieldCharacterDefinition>();
                    AssetDatabase.CreateAsset(profile, ProfilePath);
                }
                profile.characterId = "chr_0017_yvonne";
                profile.displayName = "伊冯 / Yvonne";
                profile.height = 1.7f;
                profile.sourceEvidence = "Current unpack build 20260711_22ed0593; source workspace chr_0017_yvonne; "
                    + "staged model/animation contract and YvonneViewerMotionManifest. Material parity, MC1, IK, "
                    + "Timeline and effect-animation timing are explicit interfaces and are not claimed by this definition.";
                profile.motions = entries.OrderBy(e => e.category).ThenBy(e => e.id).ToArray();
                EditorUtility.SetDirty(profile);
                report.profileWritten = true;

                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
                if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
                var machine = controller.layers[0].stateMachine;
                var retained = machine.states.ToDictionary(state => state.state.name, state => state.state);
                foreach (var entry in profile.motions)
                {
                    if (!retained.TryGetValue(entry.clip.name, out var state)) state = machine.AddState(entry.clip.name);
                    state.motion = entry.clip;
                    state.iKOnFeet = false;
                }
                var defaultEntry = profile.motions.FirstOrDefault(e => e.loop) ?? profile.motions[0];
                if (defaultEntry != null)
                {
                    var defaultState = machine.states.FirstOrDefault(s => s.state.name == defaultEntry.clip.name).state;
                    if (defaultState != null) machine.defaultState = defaultState;
                }
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
                report.controllerWritten = true;
                report.importedMotions = entries.Count;
                report.controllerStates = machine.states.Length;
                report.passed = report.profileWritten && report.controllerWritten && report.importedMotions == report.stagedMotions;
            }
            catch (Exception error)
            {
                report.error = error.ToString();
                Debug.LogException(error);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_YVONNE_DEFINITION_OK" : "ZMD_YVONNE_DEFINITION_REJECTED")
                + " motions=" + report.importedMotions + " report=" + ReportPath);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static StagedManifest ReadManifest()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(MotionManifest);
            string text = asset != null ? asset.text : (File.Exists(MotionManifest) ? File.ReadAllText(MotionManifest) : null);
            return string.IsNullOrWhiteSpace(text) ? null : JsonUtility.FromJson<StagedManifest>(text);
        }

        static string Category(string name)
        {
            if (name.IndexOf("uiteam", StringComparison.OrdinalIgnoreCase) >= 0) return "Team";
            if (name.IndexOf("gacha", StringComparison.OrdinalIgnoreCase) >= 0) return "Gacha";
            if (name.IndexOf("relax", StringComparison.OrdinalIgnoreCase) >= 0) return "Relax";
            if (name.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) >= 0) return "Weapon";
            if (name.IndexOf("skill", StringComparison.OrdinalIgnoreCase) >= 0) return "Skill";
            if (name.IndexOf("equip", StringComparison.OrdinalIgnoreCase) >= 0) return "Equipment";
            if (name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) >= 0) return "Upgrade";
            if (name.IndexOf("_to_", StringComparison.OrdinalIgnoreCase) >= 0) return "Transition";
            return "Overview";
        }

        static bool IsLoop(string name) => name.IndexOf("loop", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0;

        static string DisplayName(string name) => name.Replace("A_actor_yvonne_", "").Replace('_', ' ');

        static void EnsureDirectory(string assetPath)
        {
            string directory = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
        }
    }
}
