using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>
    /// Read-only contract check for the first Yvonne Viewer motion set. It does
    /// not import assets or register an actor; staging and render integration
    /// must provide those independently verified inputs.
    /// </summary>
    public static class EndfieldYvonneContractChecks
    {
        const string ManifestPath = "Packages/com.hoshader.zmd-viewer/Documentation~/YvonneViewerMotionManifest.json";

        [Serializable] sealed class Manifest
        {
            public string schema, characterId, displayName, sourceWorkspace;
            public Model model;
            public Attachment[] attachments;
            public Motion[] motions;
            public string[] excludedEffectPrefixes;
            public Runtime runtime;
            public Boundaries boundaries;
        }
        [Serializable] sealed class Model { public string path, root, avatar; public int humanoidBones, materialRecords, exportedTextures; }
        [Serializable] sealed class Attachment { public string id, root, fbx, featureStatus; public string[] animationPrefixes; }
        [Serializable] sealed class Motion { public string id, category; public bool loop; }
        [Serializable] sealed class Runtime
        {
            public int exportedClipCount, excludedEffectClipCount, unknownPathFileCount, nonfiniteValueFileCount;
            public int magicaBoneCloth, magicaCapsuleCollider, lookAtIk, characterUnresolvedReferenceCount;
        }
        [Serializable] sealed class Boundaries
        {
            public string materialParity, mc1, lookAtIk, timeline, rootMotion, effectAnimation;
            public bool baseMapOnlyBlenderPreview;
        }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-yvonne-contract-check-v1", manifestPath, utc, error;
            public bool passed, manifestPresent, schemaValid, modelContractValid, attachmentContractValid;
            public bool motionContractValid, runtimeAuditValid, explicitBoundaries;
            public int motionCount, excludedEffectPrefixCount;
            public string[] invalidMotions = Array.Empty<string>();
        }

        [MenuItem("HoShader/Endfield Viewer/Check Yvonne contract")]
        public static void RunMenu() => Run("TestResults/YvonneContract");

        public static bool Run(string outputDirectory)
        {
            var report = new Report { manifestPath = ManifestPath, utc = DateTime.UtcNow.ToString("o") };
            try
            {
                var text = LoadManifestText();
                report.manifestPresent = !string.IsNullOrWhiteSpace(text);
                if (!report.manifestPresent) throw new InvalidDataException("Yvonne motion manifest is missing: " + ManifestPath);
                var manifest = JsonUtility.FromJson<Manifest>(text);
                report.schemaValid = manifest != null && manifest.schema == "zmd-viewer-character-motion-manifest-v1"
                    && manifest.characterId == "chr_0017_yvonne";
                if (!report.schemaValid) throw new InvalidDataException("Yvonne manifest schema or character identity is invalid.");
                report.modelContractValid = manifest.model != null && manifest.model.root == "chr_0017_yvonne_uimodel"
                    && manifest.model.humanoidBones == 22 && manifest.model.materialRecords == 14
                    && manifest.model.exportedTextures == 40 && !string.IsNullOrWhiteSpace(manifest.model.path);
                report.attachmentContractValid = manifest.attachments != null && manifest.attachments.Length == 1
                    && manifest.attachments[0] != null && manifest.attachments[0].id == "widget_01"
                    && manifest.attachments[0].animationPrefixes != null && manifest.attachments[0].animationPrefixes.Length == 2
                    && manifest.attachments[0].featureStatus == "interface-only";
                var invalid = new List<string>();
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var motion in manifest.motions ?? Array.Empty<Motion>())
                {
                    if (motion == null || string.IsNullOrWhiteSpace(motion.id) || !ids.Add(motion.id)
                        || !motion.id.StartsWith("A_actor_yvonne_", StringComparison.Ordinal)
                        || motion.id.StartsWith("A_fx_", StringComparison.Ordinal)
                        || motion.id.StartsWith("P_", StringComparison.Ordinal))
                        invalid.Add(motion?.id ?? "<null>");
                }
                report.motionCount = ids.Count;
                report.invalidMotions = invalid.ToArray();
                report.motionContractValid = report.motionCount >= 20 && invalid.Count == 0;
                report.excludedEffectPrefixCount = manifest.excludedEffectPrefixes?.Length ?? 0;
                report.runtimeAuditValid = manifest.runtime != null && manifest.runtime.exportedClipCount == 326
                    && manifest.runtime.excludedEffectClipCount == 5 && manifest.runtime.unknownPathFileCount == 0
                    && manifest.runtime.nonfiniteValueFileCount == 0 && manifest.runtime.characterUnresolvedReferenceCount == 0;
                report.explicitBoundaries = manifest.boundaries != null && manifest.boundaries.materialParity == "not-claimed"
                    && manifest.boundaries.baseMapOnlyBlenderPreview
                    && manifest.boundaries.mc1 == "interface-only" && manifest.boundaries.lookAtIk == "interface-only"
                    && manifest.boundaries.timeline == "interface-only" && manifest.boundaries.effectAnimation == "excluded-until-separately-audited";
                report.passed = report.manifestPresent && report.schemaValid && report.modelContractValid
                    && report.attachmentContractValid && report.motionContractValid && report.runtimeAuditValid && report.explicitBoundaries;
            }
            catch (Exception e) { report.error = e.ToString(); Debug.LogException(e); }
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllText(Path.Combine(outputDirectory, "yvonne-contract.json"), JsonUtility.ToJson(report, true));
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            return report.passed;
        }

        static string LoadManifestText()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(ManifestPath);
            if (asset != null) return asset.text;
            var physical = Path.GetFullPath(ManifestPath.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(physical) ? File.ReadAllText(physical) : null;
        }
    }
}
