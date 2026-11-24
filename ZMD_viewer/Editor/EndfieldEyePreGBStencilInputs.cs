using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Publishes only the verified Eye-family PreGB stencil authoring scalar.
    /// Source DTOs and formal renderer material references are checked before any write.
    /// Does not reimport, change shaders, save assets or save scenes.</summary>
    public static class EndfieldEyePreGBStencilInputs
    {
        public const string PropertyName = "_PreZStencilRefOption";
        public const float SourceDefault = 36f;
        const string SourceShader = "HGRP/CharacterNPR_Eye";
        const string TargetShader = "HoShader/Endfield/URP/Character";
        // This bounded roster is the 24-source inventory in outline-stencil-source-audit.json.
        // A new actor must be audited before it is added here; source values are never forced to 52.
        static readonly string[] Actors = { "Aglina", "Akekuri", "Ardelia", "Azrila", "Jue", "Laevatain",
            "Lifeng", "Pelica", "Wulfa", "Yvonne", "Original", "Seraph" };

        [Serializable] public sealed class Report
        {
            public string schema = "endfield-eye-pregb-stencil-publication-v1";
            public bool dryRun, passed;
            public int sourceEyeCount, validatedMaterialCount, changedCount, alreadyMatchedCount;
            public string scope = "Verified source Eye scalar and formal material binding only; no stencil coverage, GPU or frame-parity claim. No assets or scenes are saved.";
            public List<Row> materials = new List<Row>();
            public int Count => validatedMaterialCount;
            public int ChangedCount => changedCount;
        }

        [Serializable] public sealed class Row
        {
            public string actor, sourcePath, sourceSHA256, sourceMaterial, sourceShader;
            public string targetPath, targetGUID, rendererReferencePath;
            public bool usedSourceDefault, wouldChange;
            public float sourceValue, beforeValue, afterValue;
        }

        [Serializable] sealed class Document { public string schema; public SourceMaterial[] materials; }
        [Serializable] sealed class SourceMaterial { public string name, shader_name, shader; public SourceFloat[] floats; }
        [Serializable] sealed class SourceFloat { public string name; public float value; }
        sealed class Pending
        {
            public Material material;
            public Row row;
            public bool dirty, hadSavedFloat;
            public float savedFloat;
        }

        /// <summary>Preflights all 24 verified materials, then sets this one float.
        /// dryRun returns proposed changes without writing or dirtying anything.
        /// The caller decides whether and when to call AssetDatabase.SaveAssets.</summary>
        public static Report RefreshVerifiedMaterials(bool dryRun = false)
        {
            var report = new Report { dryRun = dryRun };
            var pending = Preflight(report);
            report.validatedMaterialCount = pending.Count;
            report.changedCount = pending.Count(x => x.row.wouldChange);
            report.alreadyMatchedCount = pending.Count - report.changedCount;
            if (dryRun) { report.passed = true; return report; }

            var written = new List<Pending>();
            try
            {
                foreach (var item in pending.Where(x => x.row.wouldChange))
                {
                    // Include the current item before SetFloat so even a partial write is restored.
                    written.Add(item);
                    item.material.SetFloat(PropertyName, item.row.sourceValue);
                    if (item.material.GetFloat(PropertyName) != item.row.sourceValue)
                        throw new InvalidOperationException("Eye stencil scalar did not persist in memory: " + item.row.targetPath);
                    EditorUtility.SetDirty(item.material);
                    item.row.afterValue = item.material.GetFloat(PropertyName);
                }
                report.passed = true;
                return report;
            }
            catch (Exception original)
            {
                var errors = new List<Exception> { original };
                for (int i = written.Count - 1; i >= 0; --i)
                    try { Restore(written[i]); }
                    catch (Exception rollback) { errors.Add(rollback); }
                if (errors.Count > 1)
                    throw new AggregateException("Eye scalar publication failed and rollback also reported an error.", errors);
                throw;
            }
        }

        static List<Pending> Preflight(Report report)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            var result = new List<Pending>();
            var targetGuids = new HashSet<string>(StringComparer.Ordinal);
            var sourceIdentities = new HashSet<string>(StringComparer.Ordinal);
            var referenceText = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string actor in Actors)
            {
                bool special = actor == "Original" || actor == "Seraph";
                string sourcePath = "Assets/EndfieldLocal/" + actor + (special ? "/unity_material_inputs.json" : "/material_properties.json");
                byte[] sourceBytes = File.ReadAllBytes(Path.Combine(projectRoot, sourcePath));
                string sourceSHA = SHA256Hex(sourceBytes);
                string json = System.Text.Encoding.UTF8.GetString(sourceBytes).TrimStart('\uFEFF');
                var document = JsonUtility.FromJson<Document>(json);
                Require(document != null && document.materials != null, "Missing source materials: " + sourcePath);
                if (special) Require(document.schema == "endfield-unity-material-inputs-v1", "Unexpected source schema: " + sourcePath);
                int eyeCount = 0;
                foreach (var source in document.materials)
                {
                    Require(source != null, "Null source material: " + sourcePath);
                    string shader = special ? source.shader : source.shader_name;
                    if (shader != SourceShader) continue;
                    ++eyeCount;
                    ++report.sourceEyeCount;
                    Require(!string.IsNullOrEmpty(source.name) && Regex.IsMatch(source.name, "^[A-Za-z0-9_]+$"), "Invalid source material name: " + sourcePath);
                    Require(sourceIdentities.Add(actor + "/" + source.name), "Duplicate source Eye material: " + source.name);
                    var values = (source.floats ?? Array.Empty<SourceFloat>()).Where(x => x != null && x.name == PropertyName).ToArray();
                    Require(values.Length <= 1, "Duplicate source Eye scalar: " + source.name);
                    float value = values.Length == 0 ? SourceDefault : values[0].value;
                    Require(value == 36f || value == 52f, "Source Eye scalar must be finite 36 or 52: " + source.name + " = " + value);
                    string targetPath = actor == "Original"
                        ? "Assets/EndfieldPreview/Materials/" + source.name + "_ZMD.mat"
                        : "Assets/EndfieldLocal/" + actor + "/Materials/" + source.name + ".mat";
                    // Exact formal path excludes the administrator's old ENDMINF/Material legacy.
                    string[] matches = AssetDatabase.FindAssets(source.name + " t:Material", new[] { "Assets/EndfieldLocal", "Assets/EndfieldPreview/Materials" })
                        .Where(guid => AssetDatabase.GUIDToAssetPath(guid) == targetPath).Distinct().ToArray();
                    Require(matches.Length == 1, "Expected one exact formal material: " + targetPath + ", found " + matches.Length);
                    Require(targetGuids.Add(matches[0]), "Two source Eye rows resolve to one target: " + targetPath);
                    var material = AssetDatabase.LoadAssetAtPath<Material>(targetPath);
                    Require(material != null && AssetDatabase.IsMainAsset(material), "Formal main material missing: " + targetPath);
                    string targetName = source.name + (actor == "Original" ? "_ZMD" : "");
                    Require(material.name == targetName && material.shader != null && material.shader.name == TargetShader,
                        "Formal material identity/shader mismatch: " + targetPath);
                    Require(material.HasProperty("_MaterialType") && material.GetFloat("_MaterialType") == 4f,
                        "Target is not the audited Eye family: " + targetPath);
                    Require(material.HasProperty(PropertyName), "Shared Character shader is missing " + PropertyName + ": " + targetPath);
                    string rendererPath = ResolveRendererReference(projectRoot, actor, matches[0], referenceText);
                    float before = material.GetFloat(PropertyName);
                    Require(!float.IsNaN(before) && !float.IsInfinity(before), "Target Eye scalar is nonfinite: " + targetPath);
                    var row = new Row { actor = actor, sourcePath = sourcePath, sourceSHA256 = sourceSHA,
                        sourceMaterial = source.name, sourceShader = shader, targetPath = targetPath, targetGUID = matches[0],
                        rendererReferencePath = rendererPath, usedSourceDefault = values.Length == 0,
                        sourceValue = value, beforeValue = before, afterValue = before, wouldChange = before != value };
                    var item = new Pending { material = material, row = row, dirty = EditorUtility.IsDirty(material) };
                    ReadSavedFloat(item);
                    result.Add(item);
                    report.materials.Add(row);
                }
                Require(eyeCount == 2, "Audited actor must contain exactly two source Eye materials: " + actor + ", got " + eyeCount);
            }
            Require(result.Count == 24, "The bounded verified Eye inventory is not 24 materials.");
            return result;
        }

        static string ResolveRendererReference(string projectRoot, string actor, string guid, Dictionary<string, string> cache)
        {
            // Read text only: no scene/prefab deserialization or loading the large viewer scene.
            string prefabName = actor == "Laevatain" || actor == "Seraph" ? actor : actor + "Formal";
            string[] candidates = actor == "Original"
                ? new[] { "Assets/EndfieldPreview/EndministratorPreview.unity" }
                : new[] { "Assets/EndfieldLocal/" + actor + "/" + prefabName + ".prefab", "Assets/EndfieldPreview/EndministratorPreview.unity" };
            foreach (string path in candidates)
            {
                if (!cache.TryGetValue(path, out string text))
                {
                    string full = Path.Combine(projectRoot, path);
                    if (!File.Exists(full)) continue;
                    text = File.ReadAllText(full);
                    cache.Add(path, text);
                }
                // Only Renderer material lists or their explicit prefab-instance overrides count;
                // the administrator's final materials live in these scene overrides.
                foreach (Match block in Regex.Matches(text, @"(?m)^  m_Materials:\s*\r?\n(?:  -[^\r\n]*\r?\n)+"))
                    if (block.Value.Contains("guid: " + guid + ",")) return path;
                foreach (Match block in Regex.Matches(text,
                    @"(?m)^      propertyPath: '?m_Materials\.Array\.data\[\d+\]'?\r?\n      value:[^\r\n]*\r?\n      objectReference:[^\r\n]*"))
                    if (block.Value.Contains("guid: " + guid + ",")) return path;
            }
            throw new InvalidOperationException("Formal Eye material GUID is not in the audited actor's renderer material list: " + actor + " / " + guid);
        }

        static void ReadSavedFloat(Pending item)
        {
            var serialized = new SerializedObject(item.material);
            var floats = serialized.FindProperty("m_SavedProperties.m_Floats");
            Require(floats != null && floats.isArray, "Cannot snapshot saved material floats: " + item.row.targetPath);
            int found = 0;
            for (int i = 0; i < floats.arraySize; ++i)
            {
                var pair = floats.GetArrayElementAtIndex(i);
                if (pair.FindPropertyRelative("first").stringValue != PropertyName) continue;
                ++found;
                item.hadSavedFloat = true;
                item.savedFloat = pair.FindPropertyRelative("second").floatValue;
            }
            Require(found <= 1, "Duplicate saved target Eye scalar: " + item.row.targetPath);
        }

        static void Restore(Pending item)
        {
            item.material.SetFloat(PropertyName, item.row.beforeValue);
            var serialized = new SerializedObject(item.material);
            var floats = serialized.FindProperty("m_SavedProperties.m_Floats");
            Require(floats != null && floats.isArray, "Cannot restore saved material floats: " + item.row.targetPath);
            for (int i = floats.arraySize - 1; i >= 0; --i)
            {
                var pair = floats.GetArrayElementAtIndex(i);
                if (pair.FindPropertyRelative("first").stringValue != PropertyName) continue;
                if (item.hadSavedFloat) pair.FindPropertyRelative("second").floatValue = item.savedFloat;
                else floats.DeleteArrayElementAtIndex(i); // Restore absence as well as the effective default.
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (item.dirty) EditorUtility.SetDirty(item.material); else EditorUtility.ClearDirty(item.material);
            Require(item.material.GetFloat(PropertyName) == item.row.beforeValue, "Eye scalar rollback mismatch: " + item.row.targetPath);
            item.row.afterValue = item.row.beforeValue;
        }

        static string SHA256Hex(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
