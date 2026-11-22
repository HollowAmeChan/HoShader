using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HoShader.ZMD.Viewer.Tests.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldViewerDeliveryChecks
    {
        static readonly Dictionary<string, int> ExpectedMotionCounts = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "chr_0003_endminf", 24 }, { "chr_0011_seraph", 24 },
            { "chr_0015_lifeng", 7 }, { "chr_0016_laevat", 23 }, { "chr_0017_yvonne", 26 }, { "chr_0004_pelica", 19 },
            { "chr_0025_ardelia", 18 }, { "chr_0013_aglina", 20 }, { "chr_0009_azrila", 19 },
            { "chr_0028_wulfa", 20 }, { "chr_0019_karin", 20 }, { "chr_0032_lizhiyan", 20 }
        };
        [Serializable] sealed class Report
        {
            public string schema = "zmd-viewer-editor-delivery-v2", utc, unity, project, api, error, environmentBindingsReport;
            public string scope = "Saved multi-actor scene integration, read-only environment resource bindings, Inspector validation and Player build. Environment validation does not render, migrate bindings or assert pixel equivalence; historical pixel-migration evidence under TestResults/ViewerEnvironment is preserved separately.";
            public bool passed, shaderSourceRepairPassed, environmentSavedBindingsPassed, inspectorPassed, renderContractValid, sceneReopened, noMissingScripts, noLegacyStageDependency, playerBuildSucceeded;
            public int motions, endministratorMotions, characterCount, selectedCharacter, missingScripts;
            public string[] characterIds;
            public int[] characterMotionCounts;
            public List<string> sceneTemplates = new List<string>();
        }
        public static void Run()
        {
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                project = Path.GetFullPath("."), api = SystemInfo.graphicsDeviceType.ToString() };
            const string output = "TestResults/ViewerDelivery";
            Directory.CreateDirectory(output);
            try
            {
                report.shaderSourceRepairPassed = EndfieldMovedShaderSourceRepair.VerifyCompleted();
                if (!report.shaderSourceRepairPassed)
                    throw new InvalidOperationException("Run EndfieldMovedShaderSourceRepair.Run in a separate Editor process first. Inspect TestResults/MovedPackageRepair.");
                // Explicitly exercise previously broken moved-project type/cache paths.
                foreach (string guid in AssetDatabase.FindAssets("t:SceneTemplateAsset"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var asset = AssetDatabase.LoadMainAssetAtPath(path);
                    var method = asset?.GetType().GetMethod("CreatePipeline", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (method != null) method.Invoke(asset, null);
                    report.sceneTemplates.Add(path);
                }
                report.environmentSavedBindingsPassed = EndfieldViewerEnvironmentCleanup.VerifySavedBindings(out report.environmentBindingsReport);
                if (!report.environmentSavedBindingsPassed)
                    throw new InvalidOperationException("Read-only saved environment binding verification failed. Inspect " + report.environmentBindingsReport);
                var scene = EditorSceneManager.OpenScene("Assets/EndfieldPreview/EndministratorPreview.unity");
                report.sceneReopened = scene.isLoaded;
                foreach (var go in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject))
                    report.missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                report.noMissingScripts = report.missingScripts == 0;
                var viewer = UnityEngine.Object.FindFirstObjectByType<EndfieldViewerController>();
                var characters = viewer?.characters ?? Array.Empty<EndfieldViewerCharacter>();
                report.characterCount = characters.Length;
                report.selectedCharacter = viewer != null ? viewer.selectedCharacter : -1;
                report.characterIds = characters.Select(character => character?.definition?.characterId ?? "").ToArray();
                report.characterMotionCounts = characters.Select(character => character?.definition?.motions == null ? 0
                    : character.definition.motions.Count(m => m != null && m.IsPlayable)).ToArray();
                report.renderContractValid = viewer != null && viewer.Character != null && characters.Length > 0
                    && characters.All(character => character != null && character.IsAvailable)
                    && report.characterIds.Distinct().Count() == characters.Length
                    && characters.Select(character => character.controls.previewCamera).Distinct().Count() == characters.Length;
                report.motions = viewer != null && viewer.Character?.definition?.motions != null ? viewer.Character.definition.motions.Count(m => m != null && m.IsPlayable) : 0;
                var endministrator = characters.SingleOrDefault(character => character?.definition?.characterId == "chr_0003_endminf");
                report.endministratorMotions = endministrator?.definition?.motions?.Count(m => m != null && m.IsPlayable) ?? 0;
                bool idsAndMotionCountsValid = report.characterIds.OrderBy(id => id, StringComparer.Ordinal)
                    .SequenceEqual(ExpectedMotionCounts.Keys.OrderBy(id => id, StringComparer.Ordinal))
                    && characters.All(character => character?.definition != null
                        && ExpectedMotionCounts.TryGetValue(character.definition.characterId, out int expected)
                        && character.definition.motions != null
                        && character.definition.motions.Count(m => m != null && m.IsPlayable) == expected);
                report.noLegacyStageDependency = !AssetDatabase.GetDependencies(scene.path, true).Any(p => p.Contains("/MenuStage/"));
                var audit = EndfieldViewerInspectorAudit.Audit("TestResults/ViewerInspector");
                report.inspectorPassed = audit.passed;
                if (!report.sceneReopened || !report.noMissingScripts || !report.renderContractValid || !idsAndMotionCountsValid
                    || !report.noLegacyStageDependency || !report.inspectorPassed || report.api != "Direct3D11")
                    throw new InvalidOperationException("Viewer Editor integration invariant failed. Inspect the audit reports.");
                HoShader.ZMD.Tests.EndfieldPlayerBuild.Build();
                report.playerBuildSucceeded = true;
                report.passed = true;
            }
            catch (Exception e) { report.error = e.ToString(); Debug.LogException(e); }
            File.WriteAllText(Path.Combine(output, "editor-delivery.json"), JsonUtility.ToJson(report, true));
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }
    }
}
