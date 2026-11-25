using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.EnvironmentURP.Editor
{
    public static class EnvironmentMaterialMigration
    {
        internal const string Destination = "HoShader/Environment URP";
        private const string Menu = "Tools/HoShader/Environment URP/Migration/";

        [Serializable]
        internal sealed class Plan
        {
            public int version = 0;
            public PlanRow[] materials = null;
        }

        [Serializable]
        internal sealed class PlanRow
        {
            public string path = null;
            public string guid = null;
            public string shaderGuid = null;
            public long shaderFileId = 0;
            public string sourceProfile = null;
            public string role = null;
            public string parentGuid = null;
            public bool linkedVariant = false;
            public string sha256 = null;
            public string metaSha256 = null;
            public bool approved = false;
            public string[] blockers = null;
            public string[] warnings = null;
        }

        [Serializable]
        private sealed class Backup
        {
            public string projectRoot;
            public BackupRow[] materials;
        }

        [Serializable]
        private sealed class BackupRow
        {
            public string path;
            public string guid;
            public string beforeHash;
            public string beforeMetaHash;
            public string afterHash;
        }

        private sealed class Pending
        {
            public PlanRow Row;
            public Material Material;
            public Shader Shader;
            public Pending Parent;
            public bool CullOverride;
            public float Cull;
            public bool DepthOnly;
        }

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [MenuItem(Menu + "Preview inventory")]
        private static void PreviewMenu()
        {
            string plan = EditorUtility.OpenFilePanel("Select environment materials inventory", "", "json");
            if (!string.IsNullOrEmpty(plan))
                Run(false, plan, null);
        }

        [MenuItem(Menu + "Apply approved inventory")]
        private static void ApplyMenu()
        {
            string plan = EditorUtility.OpenFilePanel("Select approved environment materials inventory", "", "json");
            if (string.IsNullOrEmpty(plan))
                return;
            string backupParent = EditorUtility.OpenFolderPanel("Select external location for exact material backups", "", "");
            if (string.IsNullOrEmpty(backupParent))
                return;
            string backup = Path.Combine(backupParent, "EnvironmentMigration-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            if (EditorUtility.DisplayDialog("Apply environment migration", "Apply approved entries in the selected inventory? An exact per-material backup will be written before any conversion.", "Apply", "Cancel"))
                Run(true, plan, backup);
        }

        [MenuItem(Menu + "Restore material backup")]
        private static void RestoreMenu()
        {
            string backup = EditorUtility.OpenFolderPanel("Select EnvironmentMigration backup directory", "", "");
            if (string.IsNullOrEmpty(backup))
                return;
            if (EditorUtility.DisplayDialog("Restore material backup", "Restore this backup if all migrated assets still match their saved checksums?", "Restore", "Cancel"))
                Restore(backup);
        }

        public static void PreviewFromCommandLine()
        {
            Run(false, CommandLineValue("-hoEnvironmentPlan"), null);
        }

        public static void ApplyFromCommandLine()
        {
            Run(true, CommandLineValue("-hoEnvironmentPlan"), CommandLineValue("-hoEnvironmentBackup"));
        }

        public static void RestoreFromCommandLine()
        {
            Restore(CommandLineValue("-hoEnvironmentBackup"));
        }

        private static string CommandLineValue(string option)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, option);
            if (index < 0 || index + 1 >= arguments.Length || arguments[index + 1].StartsWith("-", StringComparison.Ordinal))
                throw new ArgumentException("Missing " + option);
            return arguments[index + 1];
        }

        private static void Run(bool apply, string planPath, string backupDirectory)
        {
            Plan plan = JsonUtility.FromJson<Plan>(File.ReadAllText(planPath));
            if (plan == null || plan.version != 1 || plan.materials == null)
                throw new InvalidDataException("Expected an environment migration inventory with version 1.");

            PlanRow[] approved = plan.materials.Where(row => row.approved).ToArray();
            PlanRow[] candidates = apply || approved.Length != 0
                ? approved
                : plan.materials.Where(row => IsEligible(row) &&
                    row.blockers is { Length: 0 }).ToArray();
            if (apply && candidates.Length == 0)
                throw new InvalidOperationException("The inventory does not approve any materials.");

            var pending = new List<Pending>();
            var shaders = new Dictionary<string, Shader>(StringComparer.Ordinal);
            var errors = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PlanRow row in candidates)
            {
                try
                {
                    if (!seen.Add(row.path))
                        throw new InvalidDataException("The inventory lists this material more than once.");
                    Material material = ValidateRow(row);
                    string shaderName = EnvironmentMaterialMapping.DestinationFor(row.sourceProfile);
                    if (!shaders.TryGetValue(shaderName, out Shader shader))
                    {
                        shader = Shader.Find(shaderName);
                        if (shader == null || ShaderUtil.ShaderHasError(shader))
                            throw new InvalidOperationException("Destination shader is unavailable or has compile errors: " + shaderName);
                        shaders.Add(shaderName, shader);
                    }
                    var diagnostics = EnvironmentMaterialMapping.Diagnostics(material, row.sourceProfile, shader).ToList();
                    diagnostics.AddRange(row.warnings ?? Array.Empty<string>());
                    foreach (string diagnostic in diagnostics.Distinct())
                        Debug.LogWarning("[Environment URP migration] " + row.path + " • " + diagnostic, material);
                    pending.Add(new Pending { Row = row, Material = material, Shader = shader });
                }
                catch (Exception exception)
                {
                    errors.Add(row.path + " • " + exception.Message);
                }
            }

            var pendingByGuid = pending.ToDictionary(item => item.Row.guid, StringComparer.Ordinal);
            foreach (Pending item in pending.Where(item => item.Row.linkedVariant))
            {
                if (!pendingByGuid.TryGetValue(item.Row.parentGuid, out Pending parent))
                    errors.Add(item.Row.path + " • A linked material variant requires its approved source material in the same inventory.");
                else
                {
                    try
                    {
                        ValidateVariant(item, parent);
                    }
                    catch (Exception exception)
                    {
                        errors.Add(item.Row.path + " • " + exception.Message);
                    }
                }
            }

            pending = pending.OrderBy(item => item.Parent != null).ToList();
            Debug.Log($"[Environment URP migration] {(apply ? "Apply preflight" : "Preview")}: {pending.Count} eligible, " +
                $"{errors.Count} invalid, {approved.Length} approved, " +
                $"{plan.materials.Count(row => row.blockers is { Length: > 0 })} blocked in inventory.");
            if (errors.Count != 0)
                throw new InvalidOperationException("Environment migration preflight failed:\n" + string.Join("\n", errors));
            if (!apply)
                return;

            backupDirectory = RequireExternalBackup(backupDirectory);
            if (Directory.Exists(backupDirectory) && Directory.EnumerateFileSystemEntries(backupDirectory).Any())
                throw new IOException("Backup directory must be empty: " + backupDirectory);
            Directory.CreateDirectory(backupDirectory);
            var backup = new Backup
            {
                projectRoot = ProjectRoot,
                materials = pending.Select(item => new BackupRow
                {
                    path = item.Row.path,
                    guid = item.Row.guid,
                    beforeHash = item.Row.sha256,
                    beforeMetaHash = item.Row.metaSha256,
                }).ToArray(),
            };
            foreach (BackupRow row in backup.materials)
            {
                string source = ProjectAsset(row.path);
                string target = BackupAsset(backupDirectory, row.path);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                CopyVerified(source, target, row.beforeHash);
                CopyVerified(source + ".meta", target + ".meta", row.beforeMetaHash);
            }
            string manifest = Path.Combine(backupDirectory, "environment-backup.json");
            WriteManifest(manifest, backup);

            var attempted = new List<BackupRow>();
            try
            {
                for (int index = 0; index < pending.Count; index++)
                {
                    Pending item = pending[index];
                    BackupRow row = backup.materials[index];
                    if (item.Parent == null)
                    {
                        ValidateRow(item.Row);
                        var variants = new List<BackupRow>();
                        for (int variantIndex = index + 1; variantIndex < pending.Count; variantIndex++)
                        {
                            if (pending[variantIndex].Parent != item)
                                continue;
                            ValidateRow(pending[variantIndex].Row);
                            variants.Add(backup.materials[variantIndex]);
                        }
                        attempted.Add(row);
                        attempted.AddRange(variants);
                        EnvironmentMaterialMapping.Apply(item.Material, item.Shader, item.Row.sourceProfile);
                    }
                    else
                    {
                        VerifyHash(ProjectAsset(row.path), row.beforeHash);
                        VerifyHash(ProjectAsset(row.path) + ".meta", row.beforeMetaHash);
                        RetargetVariant(item);
                    }
                    EditorUtility.SetDirty(item.Material);
                    AssetDatabase.SaveAssetIfDirty(item.Material);
                    if (EditorUtility.IsDirty(item.Material) || item.Material.shader != item.Shader)
                        throw new InvalidOperationException("Unity did not save the material: " + row.path);
                    string asset = ProjectAsset(row.path);
                    VerifyHash(asset + ".meta", row.beforeMetaHash);
                    row.afterHash = Hash(File.ReadAllBytes(asset));
                    if (row.afterHash == row.beforeHash)
                        throw new IOException("The material file was not rewritten: " + row.path);
                    WriteManifest(manifest, backup);
                }
            }
            catch (Exception failure)
            {
                try
                {
                    RestoreFiles(backupDirectory, attempted);
                }
                catch (Exception restoreFailure)
                {
                    throw new AggregateException("Migration and recovery failed. Exact backups are in " + backupDirectory, failure, restoreFailure);
                }
                throw;
            }

            Debug.Log($"[Environment URP migration] Applied {pending.Count} materials. Backup: {backupDirectory}");
        }

        private static bool IsEligible(PlanRow row)
        {
            if (!EnvironmentMaterialMapping.IsSupported(row.sourceProfile))
                return false;
            return EnvironmentMaterialMapping.IsSky(row.sourceProfile)
                ? row.role is "sky" or "scene-sky"
                : row.role is "stage-surface" or "shadow-caster" or "water" or "scene-environment";
        }

        private static Material ValidateRow(PlanRow row)
        {
            if (!IsEligible(row) || row.blockers is not { Length: 0 })
                throw new InvalidDataException("Material is blocked or has an unsupported source profile.");
            string fullPath = ProjectAsset(row.path);
            VerifyHash(fullPath, row.sha256);
            VerifyHash(fullPath + ".meta", row.metaSha256);
            Material material = AssetDatabase.LoadMainAssetAtPath(row.path) as Material;
            if (material == null || AssetDatabase.AssetPathToGUID(row.path) != row.guid || !AssetDatabase.IsMainAsset(material))
                throw new InvalidDataException("Main material asset or GUID does not match the inventory.");
            if (material.parent == null && row.linkedVariant ||
                material.parent != null && (!row.linkedVariant ||
                    AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(material.parent)) != row.parentGuid))
                throw new InvalidDataException("The current variant relation does not match an approved linked migration.");
            if (EditorUtility.IsDirty(material))
                throw new InvalidOperationException("Material has unsaved changes.");
            if (!EnvironmentMaterialMapping.IsExactSource(material.shader, row.shaderGuid, row.shaderFileId, row.sourceProfile))
                throw new InvalidDataException("Current source shader GUID, name or built-in ID does not match the inventory.");
            if (row.sourceProfile is "CubemapSky" or "SixSidedSky")
            {
                Match source = Regex.Match(File.ReadAllText(fullPath),
                    @"^[ \t]*m_Shader:[ \t]*\{fileID:[ \t]*([0-9]+),[ \t]*guid:[ \t]*([0-9a-f]{32}),[ \t]*type:[ \t]*0\}",
                    RegexOptions.Multiline | RegexOptions.CultureInvariant);
                if (!source.Success || !long.TryParse(source.Groups[1].Value, out long fileId) ||
                    fileId != row.shaderFileId || source.Groups[2].Value != row.shaderGuid)
                    throw new InvalidDataException("Serialized built-in shader pointer does not match the inventory.");
            }
            return material;
        }

        private static void ValidateVariant(Pending item, Pending parent)
        {
            Material variant = item.Material;
            Material source = parent.Material;
            if (source.isVariant || variant.parent != source || variant.shader != source.shader ||
                item.Shader != parent.Shader || EnvironmentMaterialMapping.IsSky(item.Row.sourceProfile))
                throw new InvalidDataException("Expected a direct, same-shader surface variant.");
            if (variant.rawRenderQueue != source.rawRenderQueue || variant.enableInstancing != source.enableInstancing ||
                variant.doubleSidedGI != source.doubleSidedGI || variant.globalIlluminationFlags != source.globalIlluminationFlags)
                throw new InvalidDataException("Variant has a distinct queue, instancing, double-sided GI or lightmap flag.");

            for (int index = 0; index < source.shader.GetPropertyCount(); index++)
            {
                string property = source.shader.GetPropertyName(index);
                if (variant.IsPropertyLocked(property) || source.IsPropertyLocked(property))
                    throw new InvalidDataException("Locked material property requires manual migration: " + property);
                if (!variant.IsPropertyOverriden(property) || property == "_Cull")
                    continue;
                if (!SamePropertyValue(variant, source, property, source.shader.GetPropertyType(index)))
                    throw new InvalidDataException("Unsupported distinct variant override: " + property);
            }

            item.Parent = parent;
            item.CullOverride = variant.IsPropertyOverriden("_Cull");
            item.Cull = variant.GetFloat("_Cull");
            item.DepthOnly = variant.GetShaderPassEnabled("DepthOnly");
        }

        private static void RetargetVariant(Pending item)
        {
            Material variant = item.Material;
            if (variant.parent != item.Parent.Material || item.Parent.Material.shader != item.Shader)
                throw new InvalidOperationException("Variant source did not reach its destination shader: " + item.Row.path);

            // Unity can retain the child's cached legacy shader after the parent
            // saves. Write only the shader pointer, retaining the variant data.
            var serialized = new SerializedObject(variant);
            serialized.FindProperty("m_Shader").objectReferenceValue = item.Shader;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            if (variant.shader != item.Shader || variant.parent != item.Parent.Material ||
                variant.IsPropertyOverriden("_Cull") != item.CullOverride ||
                variant.GetFloat("_Cull") != item.Cull ||
                variant.GetShaderPassEnabled("DepthOnly") != item.DepthOnly)
                throw new InvalidOperationException("Variant cull, depth or inheritance state changed: " + item.Row.path);
        }

        private static bool SamePropertyValue(Material left, Material right, string name, ShaderPropertyType type)
        {
            return type switch
            {
                ShaderPropertyType.Texture => left.GetTexture(name) == right.GetTexture(name) &&
                    left.GetTextureScale(name) == right.GetTextureScale(name) && left.GetTextureOffset(name) == right.GetTextureOffset(name),
                ShaderPropertyType.Color => left.GetColor(name) == right.GetColor(name),
                ShaderPropertyType.Vector => left.GetVector(name) == right.GetVector(name),
                ShaderPropertyType.Int => left.GetInteger(name) == right.GetInteger(name),
                _ => left.GetFloat(name) == right.GetFloat(name),
            };
        }

        private static void Restore(string backupDirectory)
        {
            backupDirectory = RequireExternalBackup(backupDirectory);
            Backup backup = JsonUtility.FromJson<Backup>(File.ReadAllText(Path.Combine(backupDirectory, "environment-backup.json")));
            if (backup == null || backup.materials == null ||
                !string.Equals(ProjectRoot, backup.projectRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Backup is incomplete or belongs to another project.");

            var changed = new List<BackupRow>();
            foreach (BackupRow row in backup.materials)
            {
                string current = ProjectAsset(row.path);
                string original = BackupAsset(backupDirectory, row.path);
                if (AssetDatabase.AssetPathToGUID(row.path) != row.guid)
                    throw new InvalidDataException("Current asset GUID does not match the backup: " + row.path);
                Object asset = AssetDatabase.LoadMainAssetAtPath(row.path);
                if (asset == null || EditorUtility.IsDirty(asset))
                    throw new InvalidOperationException("Asset is unavailable or has unsaved changes: " + row.path);
                VerifyHash(original, row.beforeHash);
                VerifyHash(original + ".meta", row.beforeMetaHash);
                VerifyHash(current + ".meta", row.beforeMetaHash);
                string currentHash = Hash(File.ReadAllBytes(current));
                if (currentHash == row.beforeHash)
                    continue;
                if (currentHash != row.afterHash)
                    throw new IOException("Current file differs from the exact migration snapshot: " + row.path);
                changed.Add(row);
            }

            RestoreFiles(backupDirectory, changed, backup.materials);
            Debug.Log($"[Environment URP migration] Restored {changed.Count} materials and refreshed {backup.materials.Length} imports.");
        }

        private static void RestoreFiles(string directory, IEnumerable<BackupRow> rows, BackupRow[] importRows = null)
        {
            BackupRow[] assets = rows.ToArray();
            foreach (BackupRow row in assets)
            {
                string current = ProjectAsset(row.path);
                string original = BackupAsset(directory, row.path);
                CopyVerified(original, current, row.beforeHash);
                VerifyHash(current + ".meta", row.beforeMetaHash);
            }
            BackupRow[] pendingImports = importRows ?? assets;
            if (pendingImports.Length == 0)
                return;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (BackupRow row in pendingImports)
                    AssetDatabase.ImportAsset(row.path, ImportAssetOptions.ForceUpdate);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static string ProjectAsset(string path)
        {
            return MaterialPath(ProjectRoot, path);
        }

        private static string BackupAsset(string directory, string path)
        {
            return MaterialPath(directory, path);
        }

        private static string MaterialPath(string root, string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !string.Equals(Path.GetExtension(path), ".mat", StringComparison.OrdinalIgnoreCase) ||
                path.Contains("\\") || path.Split('/').Any(segment => segment is "." or ".." or ""))
                throw new InvalidDataException("Expected a canonical Assets-relative .mat path.");
            return Path.Combine(root, path);
        }

        private static string RequireExternalBackup(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("Supply an external backup directory.");
            string backup = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.Equals(backup, ProjectRoot, StringComparison.OrdinalIgnoreCase) ||
                backup.StartsWith(ProjectRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Backup must be outside the Unity project.");
            return backup;
        }

        private static void CopyVerified(string source, string destination, string expectedHash)
        {
            byte[] bytes = File.ReadAllBytes(source);
            if (Hash(bytes) != expectedHash)
                throw new IOException("Checksum changed: " + source);
            File.WriteAllBytes(destination, bytes);
        }

        private static void VerifyHash(string path, string expectedHash)
        {
            if (string.IsNullOrEmpty(expectedHash) || Hash(File.ReadAllBytes(path)) != expectedHash)
                throw new IOException("Checksum changed: " + path);
        }

        private static string Hash(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        private static void WriteManifest(string path, Backup backup)
        {
            string temporary = path + ".writing";
            File.WriteAllText(temporary, JsonUtility.ToJson(backup, true) + "\n");
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }
    }
}

