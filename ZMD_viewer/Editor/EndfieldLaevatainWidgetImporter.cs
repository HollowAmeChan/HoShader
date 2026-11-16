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
    /// <summary>Publishes the audited Laevatain widget data layer only.
    /// This intentionally creates no scene actor and no EndfieldViewerCharacter.</summary>
    public static class EndfieldLaevatainWidgetImporter
    {
        const string Root = "Assets/EndfieldLocal/Laevatain";
        const string ManifestPath = Root + "/motion-manifest.json";
        const string DefinitionPath = "Assets/EndfieldPreview/Viewer/LaevatainWidget.asset";
        const string ControllerPath = Root + "/LaevatainWidget.controller";
        const string ReportPath = "TestResults/LaevatainIntegration/widget-import.json";

        [Serializable] sealed class Manifest
        {
            public string schema, characterId, sourceManifest, sourceManifestSha256, scope;
            public int selectedCount;
            public Motion[] motions;
        }
        [Serializable] sealed class Motion
        {
            public string name, asset, pathId, sourceBundle, sha256;
            public long bytes;
        }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-laevatain-widget-import-v1", utc, unity, project, error;
            public bool passed, manifestValid, widgetOnly, definitionWritten, controllerWritten;
            public int stagedMotions, importedMotions, controllerStates;
            public string definitionPath, controllerPath;
            public string[] missingAssets = Array.Empty<string>();
        }

        [MenuItem("HoShader/Endfield Viewer/Import Laevatain widget data")]
        public static void ImportMenu() => ImportBatch();

        public static void ImportBatch()
        {
            var report = new Report {
                utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                project = Path.GetFullPath("."), definitionPath = DefinitionPath, controllerPath = ControllerPath
            };
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var manifest = ReadManifest();
                report.manifestValid = manifest != null
                    && manifest.schema == "endfield-laevatain-motion-staging-v1"
                    && manifest.characterId == "chr_0016_laevat"
                    && manifest.selectedCount == 23 && manifest.motions != null
                    && manifest.motions.Length == manifest.selectedCount;
                if (!report.manifestValid) throw new InvalidDataException("Invalid Laevatain widget motion manifest.");
                report.stagedMotions = manifest.motions.Length;
                var missing = new List<string>();
                var entries = new List<EndfieldMotionEntry>();
                foreach (var staged in manifest.motions)
                {
                    if (staged == null || string.IsNullOrWhiteSpace(staged.name) || string.IsNullOrWhiteSpace(staged.asset))
                    { missing.Add("<invalid manifest entry>"); continue; }
                    string path = Root + "/" + staged.asset.Replace('\\', '/').TrimStart('/');
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    if (clip == null || clip.name != staged.name) { missing.Add(path); continue; }
                    entries.Add(new EndfieldMotionEntry {
                        id = staged.name, displayName = DisplayName(staged.name), category = Category(staged.name),
                        source = path, provenance = "Laevatain widget stage; SHA256=" + staged.sha256,
                        bindingStatus = "verified: staged source path audit passed; widget attachment and runtime feature interfaces remain separate",
                        clip = clip, loop = IsLoop(staged.name)
                    });
                }
                report.missingAssets = missing.ToArray();
                if (missing.Count != 0 || entries.Count != report.stagedMotions)
                    throw new InvalidDataException("Laevatain widget clips are incomplete; no definition was published.");

                string modelPath = Root + "/model.fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (model == null) throw new InvalidDataException("Laevatain widget FBX did not import: " + modelPath);
                var textures = new List<Texture2D>();
                foreach (string name in new[] { "T_item_widget_laevat_01_D.png", "T_item_widget_laevat_01_N.png", "T_item_widget_laevat_01_P.png" })
                {
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + name);
                    if (texture == null) throw new InvalidDataException("Missing Laevatain widget texture: " + name);
                    textures.Add(texture);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(DefinitionPath));
                var definition = AssetDatabase.LoadAssetAtPath<EndfieldWidgetDefinition>(DefinitionPath);
                if (definition == null)
                {
                    definition = ScriptableObject.CreateInstance<EndfieldWidgetDefinition>();
                    AssetDatabase.CreateAsset(definition, DefinitionPath);
                }
                definition.characterId = "chr_0016_laevat";
                definition.displayName = "莱万汀 / Laevatain widget";
                definition.rootName = "P_widget_laevat_01";
                definition.model = model;
                definition.textures = textures.ToArray();
                definition.motions = entries.OrderBy(e => e.category).ThenBy(e => e.id).ToArray();
                definition.widgetOnly = true;
                definition.sourceEvidence = "D:/ZMD_unpack/work/laevatain_20261116/viewer_stage/stage-report.json; 27 staged files; 23 selected motions; all source hashes verified.";
                definition.boundary = "Widget-only evidence. Full body, complete HGRP material parity, effect animation, MC1, IK/LookAt, Timeline and root motion are not verified and are not registered here.";
                EditorUtility.SetDirty(definition);
                report.definitionWritten = true;

                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
                if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
                var machine = controller.layers[0].stateMachine;
                foreach (var entry in definition.motions)
                {
                    var state = machine.states.FirstOrDefault(s => s.state.name == entry.clip.name).state;
                    if (state == null) state = machine.AddState(entry.clip.name);
                    state.motion = entry.clip;
                    state.writeDefaultValues = true;
                }
                var defaultState = machine.states.FirstOrDefault(s => s.state.name == "A_actor_laevat_ui_overview_loop").state;
                if (defaultState != null) machine.defaultState = defaultState;
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
                report.controllerWritten = true;
                report.importedMotions = entries.Count;
                report.controllerStates = machine.states.Length;
                report.widgetOnly = definition.widgetOnly;
                report.passed = report.definitionWritten && report.controllerWritten && report.widgetOnly
                    && report.importedMotions == report.stagedMotions;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_LAEVAT_WIDGET_OK" : "ZMD_LAEVAT_WIDGET_REJECTED")
                + " motions=" + report.importedMotions + " report=" + ReportPath);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static Manifest ReadManifest()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(ManifestPath);
            string text = asset != null ? asset.text : (File.Exists(ManifestPath) ? File.ReadAllText(ManifestPath) : null);
            return string.IsNullOrWhiteSpace(text) ? null : JsonUtility.FromJson<Manifest>(text);
        }
        static bool IsLoop(string name) => name.IndexOf("loop", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0;
        static string DisplayName(string name) => name.Replace("A_actor_laevat_", "").Replace('_', ' ');
        static string Category(string name)
        {
            if (name.IndexOf("interact", StringComparison.OrdinalIgnoreCase) >= 0) return "Interaction";
            if (name.IndexOf("uiteam", StringComparison.OrdinalIgnoreCase) >= 0) return "Team";
            if (name.IndexOf("relax", StringComparison.OrdinalIgnoreCase) >= 0) return "Relax";
            if (name.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) >= 0) return "Weapon";
            if (name.IndexOf("skill", StringComparison.OrdinalIgnoreCase) >= 0) return "Skill";
            if (name.IndexOf("equip", StringComparison.OrdinalIgnoreCase) >= 0) return "Equipment";
            if (name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) >= 0) return "Upgrade";
            if (name.IndexOf("_to_", StringComparison.OrdinalIgnoreCase) >= 0 || name.EndsWith("_start", StringComparison.Ordinal)) return "Transition";
            return "Overview";
        }
    }
}
