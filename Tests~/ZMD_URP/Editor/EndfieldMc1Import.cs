using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>
    /// Explicit offline reconstruction of the local game's MC1 serialized data.
    /// No compile-time MC1 reference, simulation, BuildManager call, hash rebuild,
    /// automatic menu invocation or replacement with a generic spring solver.
    /// </summary>
    public static class EndfieldMc1Import
    {
#pragma warning disable 0649 // JsonUtility populates these local input DTOs.
        [Serializable] sealed class Manifest
        {
            public string schema, sourceCab, sourceBundleDirectory, sourceManifestPath, sourceManifestSha256;
            public bool disabledImportOnly;
            public string[] gameOnlyFields;
            public Record[] records;
            public TransformReference[] transforms;
        }
        [Serializable] sealed class TransformReference { public string pathId, path; }
        [Serializable] sealed class Record
        {
            public string pathId, className, assetName, hostPath, parentPath;
            public bool isComponent;
            public float[] position, rotation, scale;
            public Field[] fields;
        }
        [Serializable] sealed class Field { public string path, kind, value; public int fileId; }
#pragma warning restore 0649
        [Serializable] public sealed class UnmappedField
        {
            public string pathId, assetName, path, kind, originalValue;
            public bool declaredGameExtension;
        }
        [Serializable] public sealed class ArrayCheck
        {
            public string pathId, assetName, path;
            public int sourceLength, importedLength;
        }
        [Serializable] public sealed class ObjectCheck
        {
            public string sourcePathId, className, name, assetOrHostPath;
            public int fieldsApplied, fieldsVerified, referencesApplied, originalNullReferences;
            public bool component, disabled;
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-mc1-disabled-import-report-v1";
            public string manifestPath, manifestSha256, originalManifestSha256, sourceCab, subjectPath, assetDirectory, error;
            public bool allMappedBonesResolved, arraysVerified, allComponentsDisabled, simulationStarted, nativeRuntimeEquivalent;
            public bool importedWithoutUnexpectedFields;
            public string boundary = "Original serialized assets and disabled components only. No MC1 Build, verify-hash regeneration, Manager initialization, simulation or game-only runtime behavior equivalence is asserted. Missing fields retain their exact original values in this report and input manifest.";
            public List<ObjectCheck> objects = new List<ObjectCheck>();
            public List<ArrayCheck> arrays = new List<ArrayCheck>();
            public List<UnmappedField> unmappedFields = new List<UnmappedField>();
        }

        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>
        /// Call explicitly after preparing the local MC1 source dependency.
        /// The caller owns scene/asset saving. All imported behaviours stay disabled.
        /// </summary>
        public static Report ImportDisabled(GameObject characterRoot, string manifestPath,
            string assetDirectory = "Assets/EndfieldPreview/MC1Data")
        {
            if (Application.isPlaying) throw new InvalidOperationException("Import MC1 only outside Play Mode.");
            if (characterRoot == null) throw new ArgumentNullException(nameof(characterRoot));
            if (!characterRoot.scene.IsValid()) throw new ArgumentException("Use a scene character instance.", nameof(characterRoot));
            assetDirectory = assetDirectory.Replace('\\', '/').TrimEnd('/');
            if (!assetDirectory.StartsWith("Assets/", StringComparison.Ordinal) || assetDirectory.Contains(".."))
                throw new ArgumentException("Write generated data to a scoped Assets folder.", nameof(assetDirectory));
            manifestPath = Path.GetFullPath(manifestPath);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
            if (manifest == null || manifest.schema != "endfield-mc1-disabled-import-v1" || !manifest.disabledImportOnly
                || manifest.records == null || manifest.records.Length != 23 || manifest.transforms == null)
                throw new InvalidDataException("Expected the complete disabled MC1 import manifest.");
            if (!File.Exists(manifest.sourceManifestPath) || Hash(manifest.sourceManifestPath) != manifest.sourceManifestSha256)
                throw new InvalidDataException("The exact original prepared manifest is unavailable or changed.");

            var report = new Report {
                manifestPath = manifestPath, manifestSha256 = Hash(manifestPath), originalManifestSha256 = manifest.sourceManifestSha256,
                sourceCab = manifest.sourceCab, subjectPath = HierarchyPath(characterRoot.transform), assetDirectory = assetDirectory
            };
            var objects = new Dictionary<string, Object>();
            var types = new Dictionary<string, Type>();
            var extensions = new HashSet<string>(manifest.gameOnlyFields ?? Array.Empty<string>(), StringComparer.Ordinal);
            // Resolve every non-null bone before touching the scene or asset database.
            foreach (var reference in manifest.transforms)
            {
                var transform = characterRoot.transform.Find(reference.path);
                if (transform == null) throw new InvalidDataException("Missing exact MC1 bone: " + reference.path);
                if (objects.ContainsKey(reference.pathId)) throw new InvalidDataException("Duplicate MC1 Transform identity.");
                objects.Add(reference.pathId, transform);
            }
            report.allMappedBonesResolved = true;
            foreach (var record in manifest.records)
            {
                if (!types.TryGetValue(record.className, out var type))
                {
                    string qualifiedName = "MagicaCloth." + record.className;
                    type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(qualifiedName, false)).FirstOrDefault(t => t != null);
                    if (type == null) throw new InvalidOperationException("The local MC1 dependency is not installed: " + qualifiedName);
                    if (record.isComponent ? !typeof(Behaviour).IsAssignableFrom(type) : !typeof(ScriptableObject).IsAssignableFrom(type))
                        throw new InvalidDataException("Unexpected MC1 serialized class: " + qualifiedName);
                    types.Add(record.className, type);
                }
                if (record.isComponent && characterRoot.transform.Find(record.parentPath) == null && record.parentPath.Length > 0)
                    throw new InvalidDataException("Missing exact MC1 host parent: " + record.parentPath);
            }

            EnsureFolder(assetDirectory);
            try
            {
                // Reimporting raw data invalidates any earlier exported-rig
                // coordinate evidence. Never enable raw axes on the FBX rig.
                var preview = characterRoot.GetComponent<EndfieldMc1Preview>();
                if (preview != null)
                {
                    preview.explicitEnable = false;
                    preview.coordinateAdapterId = "";
                    preview.coordinateAdapterEvidence = null;
                    EditorUtility.SetDirty(preview);
                }
                // Create all identities first so original PPtrs can be remapped
                // without null substitutions or dependency-order assumptions.
                foreach (var record in manifest.records.Where(r => !r.isComponent))
                {
                    string path = AssetPath(assetDirectory, record);
                    var asset = AssetDatabase.LoadMainAssetAtPath(path);
                    if (asset != null && asset.GetType() != types[record.className])
                        throw new InvalidDataException("Preserve the different existing asset: " + path);
                    if (asset == null)
                    {
                        asset = ScriptableObject.CreateInstance(types[record.className]);
                        asset.name = record.assetName;
                        AssetDatabase.CreateAsset(asset, path);
                    }
                    objects.Add(record.pathId, asset);
                }
                foreach (var record in manifest.records.Where(r => r.isComponent))
                {
                    var host = characterRoot.transform.Find(record.hostPath);
                    bool created = host == null;
                    if (created)
                    {
                        var parent = record.parentPath.Length == 0 ? characterRoot.transform : characterRoot.transform.Find(record.parentPath);
                        var go = new GameObject(record.assetName);
                        go.SetActive(false);
                        go.transform.SetParent(parent, false);
                        host = go.transform;
                    }
                    bool active = host.gameObject.activeSelf;
                    var components = host.GetComponents(types[record.className]);
                    if (components.Length > 1) throw new InvalidDataException("Ambiguous existing MC1 components: " + record.hostPath);
                    if (components.Length == 1 && ((Behaviour)components[0]).enabled)
                        throw new InvalidOperationException("Preserve an existing enabled MC1 component: " + record.hostPath);
                    host.gameObject.SetActive(false);
                    try
                    {
                        // These are only MC_*/collider helper hosts, never actor bones.
                        host.localPosition = V3(record.position);
                        host.localRotation = Q4(record.rotation);
                        host.localScale = V3(record.scale);
                        var component = components.Length == 0 ? host.gameObject.AddComponent(types[record.className]) : components[0];
                        ((Behaviour)component).enabled = false;
                        objects.Add(record.pathId, component);
                    }
                    finally { host.gameObject.SetActive(created || active); }
                }

                foreach (var record in manifest.records)
                {
                    var target = objects[record.pathId];
                    var serialized = new SerializedObject(target);
                    var check = new ObjectCheck { sourcePathId = record.pathId, className = record.className,
                        name = record.assetName, component = record.isComponent,
                        assetOrHostPath = record.isComponent ? record.hostPath : AssetPath(assetDirectory, record) };
                    foreach (var field in record.fields)
                    {
                        var property = serialized.FindProperty(field.path);
                        if (property == null)
                        {
                            report.unmappedFields.Add(new UnmappedField { pathId = record.pathId, assetName = record.assetName,
                                path = field.path, kind = field.kind, originalValue = field.value,
                                declaredGameExtension = extensions.Contains(field.path) });
                            continue;
                        }
                        Assign(property, field, objects);
                        check.fieldsApplied++;
                        if (field.kind == "reference")
                        {
                            check.referencesApplied++;
                            if (field.value == "0") check.originalNullReferences++;
                        }
                    }
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    if (target is Behaviour behaviour) behaviour.enabled = false;
                    serialized.Update();
                    foreach (var field in record.fields)
                    {
                        var property = serialized.FindProperty(field.path);
                        if (property == null) continue;
                        Verify(property, field, objects);
                        check.fieldsVerified++;
                    }
                    foreach (var field in record.fields.Where(f => f.kind == "array"))
                    {
                        var property = serialized.FindProperty(field.path);
                        if (property == null) continue; // Preserved explicitly in unmappedFields.
                        int expected = int.Parse(field.value, Invariant);
                        report.arrays.Add(new ArrayCheck { pathId = record.pathId, assetName = record.assetName,
                            path = field.path, sourceLength = expected, importedLength = property.arraySize });
                        if (property.arraySize != expected) throw new InvalidDataException("MC1 array length changed: " + field.path);
                    }
                    foreach (var field in record.fields.Where(f => f.kind == "reference"))
                    {
                        var property = serialized.FindProperty(field.path);
                        if (property == null) continue;
                        Object expected = field.value == "0" ? null : objects[field.value];
                        if (property.objectReferenceValue != expected)
                            throw new InvalidDataException("MC1 reference did not roundtrip: " + record.assetName + "." + field.path);
                    }
                    check.disabled = !(target is Behaviour imported) || !imported.enabled;
                    report.objects.Add(check);
                    EditorUtility.SetDirty(target);
                }
                report.arraysVerified = report.arrays.All(a => a.sourceLength == a.importedLength);
                report.allComponentsDisabled = report.objects.Where(o => o.component).All(o => o.disabled);
                report.importedWithoutUnexpectedFields = report.unmappedFields.All(f => f.declaredGameExtension);
                EditorSceneManager.MarkSceneDirty(characterRoot.scene);
                if (!report.importedWithoutUnexpectedFields)
                    Debug.LogWarning("MC1 remains disabled. Unexpected serialized fields were retained in the import report; inspect before enabling.");
                return report;
            }
            catch (Exception error)
            {
                report.error = error.ToString();
                throw;
            }
            finally
            {
                // No input field is silently discarded, including HG-only fields.
                File.WriteAllText(assetDirectory + "/mc1-disabled-import-report.json", JsonUtility.ToJson(report, true));
                AssetDatabase.ImportAsset(assetDirectory + "/mc1-disabled-import-report.json");
            }
        }

        static void Assign(SerializedProperty property, Field field, Dictionary<string, Object> objects)
        {
            if (field.kind == "array")
            {
                if (!property.isArray || property.propertyType == SerializedPropertyType.String)
                    throw new InvalidDataException("MC1 source array differs from target schema: " + field.path);
                property.arraySize = int.Parse(field.value, Invariant);
                return;
            }
            if (field.kind == "reference")
            {
                if (field.fileId != 0 || property.propertyType != SerializedPropertyType.ObjectReference)
                    throw new InvalidDataException("Unexpected MC1 reference schema: " + field.path);
                if (field.value == "0") property.objectReferenceValue = null;
                else if (objects.TryGetValue(field.value, out var reference)) property.objectReferenceValue = reference;
                else throw new InvalidDataException("Unresolved MC1 source reference: " + field.value);
                return;
            }
            switch (property.propertyType)
            {
                case SerializedPropertyType.Boolean:
                    property.boolValue = field.value == "true" || field.value == "1";
                    break;
                case SerializedPropertyType.Enum:
                    property.intValue = int.Parse(field.value, Invariant);
                    break;
                case SerializedPropertyType.Integer:
                    if (field.value.StartsWith("-", StringComparison.Ordinal)) property.longValue = long.Parse(field.value, Invariant);
                    else property.ulongValue = ulong.Parse(field.value, Invariant);
                    break;
                case SerializedPropertyType.Float:
                    property.doubleValue = double.Parse(field.value, Invariant);
                    break;
                case SerializedPropertyType.String:
                    property.stringValue = field.value;
                    break;
                default:
                    throw new InvalidDataException("Unsupported exact MC1 value schema: " + field.path + " -> " + property.propertyType);
            }
        }

        static void Verify(SerializedProperty property, Field field, Dictionary<string, Object> objects)
        {
            bool agrees;
            if (field.kind == "array") agrees = property.arraySize == int.Parse(field.value, Invariant);
            else if (field.kind == "reference") agrees = property.objectReferenceValue == (field.value == "0" ? null : objects[field.value]);
            else switch (property.propertyType)
            {
                case SerializedPropertyType.Boolean:
                    agrees = property.boolValue == (field.value == "true" || field.value == "1"); break;
                case SerializedPropertyType.Enum:
                    agrees = property.intValue == int.Parse(field.value, Invariant); break;
                case SerializedPropertyType.Integer:
                    agrees = field.value.StartsWith("-", StringComparison.Ordinal)
                        ? property.longValue == long.Parse(field.value, Invariant)
                        : property.ulongValue == ulong.Parse(field.value, Invariant); break;
                case SerializedPropertyType.Float:
                    double expected = double.Parse(field.value, Invariant);
                    agrees = property.type == "double" ? property.doubleValue == expected : property.floatValue == (float)expected; break;
                case SerializedPropertyType.String:
                    agrees = property.stringValue == field.value; break;
                default:
                    agrees = false; break;
            }
            if (!agrees) throw new InvalidDataException("MC1 field did not roundtrip exactly: " + field.path);
        }

        static Vector3 V3(float[] v)
        {
            if (v == null || v.Length != 3 || v.Any(f => !float.IsFinite(f))) throw new InvalidDataException("Invalid MC1 host Vector3.");
            return new Vector3(v[0], v[1], v[2]);
        }
        static Quaternion Q4(float[] v)
        {
            if (v == null || v.Length != 4 || v.Any(f => !float.IsFinite(f))) throw new InvalidDataException("Invalid MC1 host quaternion.");
            return new Quaternion(v[0], v[1], v[2], v[3]);
        }
        static string AssetPath(string directory, Record record) => directory + "/" + record.className + "_" + record.pathId + ".asset";
        static string HierarchyPath(Transform transform)
        {
            var names = new List<string>();
            for (var current = transform; current != null; current = current.parent) names.Add(current.name);
            names.Reverse(); return string.Join("/", names);
        }
        static string Hash(string path)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
        }
        static void EnsureFolder(string path)
        {
            var parts = path.Split('/'); string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
        static string Arg(string[] args, string name, string fallback = null)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        /// <summary>Explicit batch entry point. Never called by automatic initialization.</summary>
        public static void Run()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                string manifestPath = Arg(args, "-endfieldMc1Manifest");
                if (string.IsNullOrEmpty(manifestPath)) throw new ArgumentException("Supply -endfieldMc1Manifest.");
                string scenePath = Arg(args, "-endfieldMc1Scene", "Assets/EndfieldPreview/EndministratorPreview.unity");
                var scene = EditorSceneManager.OpenScene(scenePath);
                string subjectName = Arg(args, "-endfieldMc1Subject");
                var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
                string firstBone = manifest.transforms.First().path;
                var candidates = Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)
                    .Where(a => a.gameObject.scene == scene && a.transform.Find(firstBone) != null
                        && (string.IsNullOrEmpty(subjectName) || a.name == subjectName)).ToArray();
                if (candidates.Length != 1) throw new InvalidDataException("Expected exactly one matching displayed character Animator.");
                var report = ImportDisabled(candidates[0].gameObject, manifestPath,
                    Arg(args, "-endfieldMc1AssetDirectory", "Assets/EndfieldPreview/MC1Data"));
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the disabled MC1 scene.");
                Debug.Log("MC1 disabled import: " + report.objects.Count + " objects; unmapped fields=" + report.unmappedFields.Count);
                if (Application.isBatchMode) EditorApplication.Exit(report.importedWithoutUnexpectedFields && report.allComponentsDisabled ? 0 : 1);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
    }
}
