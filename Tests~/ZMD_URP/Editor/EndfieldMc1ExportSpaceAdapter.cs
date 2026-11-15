using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Explicit rigid export-basis conversion of original MC1 data.
    /// The original fifteen data assets and input manifest are never modified.</summary>
    public static class EndfieldMc1ExportSpaceAdapter
    {
        const string ClothType = "MagicaCloth.MagicaBoneCloth";
        const string ColliderType = "MagicaCloth.MagicaCapsuleCollider";
        const string DefaultScene = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string DefaultAssets = "Assets/EndfieldPreview/MC1ExportSpaceData";
        const string OriginalAssets = "Assets/EndfieldPreview/MC1Data";
        const string DefaultManifest = "Assets/EndfieldLocal/MC1/endminf-mc1-import.json";
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        static readonly Regex RestVector = new Regex(@"^useTransform(Position|Rotation)List\.Array\.data\[\d+\]\.(x|z)$");
        static readonly Regex BakedVector = new Regex(@"^(compositeRotationDataList|lineRotationDataList)\.Array\.data\[\d+\]\.local(Pos\.(x|z)|Rot\.value\.(x|z))$");

#pragma warning disable 0649
        [Serializable] sealed class Manifest
        {
            public string schema, sourceCab, sourceBundleDirectory, sourceManifestPath, sourceManifestSha256;
            public string adaptation, originalInputManifestSha256;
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
        [Serializable] public sealed class Change { public string objectName, field, before, after; }
        [Serializable] public sealed class SourceFile { public string path, before, after; public bool unchanged; }
        [Serializable] public sealed class RestCheck
        {
            public string group, bone;
            public int index;
            public double positionError, rotationErrorDegrees;
        }
        [Serializable] public sealed class Verification { public string name, type, result; public int code; public bool accepted; }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-mc1-export-space-adapter-v1", utc, scene, output, assets, originalManifestSha256, adaptedManifestSha256, error;
            public string adapterId = "endfield-mc1-source-to-fbx-y180-v1";
            public string conversion = "S=diag(-1,1,-1), determinant +1. Local points/directions S*p; local quaternions S*R*S^-1=(-qx,qy,-qz,qw). Scalar distances, topology, selection, scale and physics coefficients unchanged. X/Z capsule endpoints reversed by swapping start/end radii.";
            public string boundary = "Rigid FBX export-coordinate adapter, not raw unchanged game data or HG runtime parity. No Build, topology reconstruction, selection trimming, simulated pose bake, manual solver or bone write. Coat keeps its original unused null slot and requires the separately audited local SDK compatibility guard before activation.";
            public bool adaptationPassed, allFiveGroupsVerified, allDataAssetsVerified, originalFilesUnchanged, allNonSpatialFieldsIdentical, allComponentsDisabled;
            public bool createVerifyDataCalled, simulationStarted;
            public bool unusedInvalidSlotSdkCompatibility;
            public int expectedAcceptedCloths = 4, acceptedCloths;
            public double maximumRestPositionError, maximumRestRotationErrorDegrees;
            public List<Change> changes = new List<Change>();
            public List<SourceFile> sourceFiles = new List<SourceFile>();
            public List<RestCheck> restChecks = new List<RestCheck>();
            public List<Verification> verification = new List<Verification>();
        }

        /// <summary>CLI: -executeMethod HoShader.ZMD.Tests.EndfieldMc1ExportSpaceAdapter.Run
        /// -endfieldMc1AdapterOutput NEW_ABSOLUTE_DIRECTORY. Optional -endfieldMc1AdapterAssets / -endfieldMc1Manifest / -endfieldMc1Scene.</summary>
        public static void Run()
        {
            Report report = null;
            try
            {
                Need(!Application.isPlaying, "Run the coordinate adapter only in Edit Mode.");
                string[] args = Environment.GetCommandLineArgs();
                string output = Path.GetFullPath(Arg(args, "-endfieldMc1AdapterOutput"));
                Need(!Directory.Exists(output), "Use a new output directory; preserve prior evidence.");
                string assets = Arg(args, "-endfieldMc1AdapterAssets", DefaultAssets).Replace('\\', '/').TrimEnd('/');
                Need(assets.StartsWith("Assets/", StringComparison.Ordinal) && !assets.Contains("..") && assets != OriginalAssets,
                    "Use a separate scoped export-space asset directory.");
                Need(!Directory.Exists(assets), "Preserve existing adapter assets; use a new derived asset directory.");
                string manifestPath = Path.GetFullPath(Arg(args, "-endfieldMc1Manifest", DefaultManifest));
                string scene = Arg(args, "-endfieldMc1Scene", DefaultScene).Replace('\\', '/');
                Need(scene.StartsWith("Assets/", StringComparison.Ordinal) && scene.EndsWith(".unity", StringComparison.Ordinal) && !scene.Contains(".."), "Use the saved isolated preview scene.");
                Directory.CreateDirectory(output);
                report = new Report { utc = DateTime.UtcNow.ToString("o"), scene = scene, output = output, assets = assets, originalManifestSha256 = Hash(manifestPath) };
                File.Copy(scene, Path.Combine(output, "SourceScene.unity"));
                foreach (string path in Directory.GetFiles(OriginalAssets, "*.asset").Concat(new[] { manifestPath }))
                    report.sourceFiles.Add(new SourceFile { path = Path.GetFullPath(path), before = Hash(path) });
                Need(report.sourceFiles.Count == 16, "Require fifteen original MC1 data assets and original manifest.");

                var source = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
                Need(source != null && source.schema == "endfield-mc1-disabled-import-v1" && source.disabledImportOnly && source.records?.Length == 23,
                    "Expected the complete original disabled-import manifest.");
                report.sourceFiles.Add(new SourceFile { path = source.sourceManifestPath, before = Hash(source.sourceManifestPath) });
                var adapted = JsonUtility.FromJson<Manifest>(JsonUtility.ToJson(source));
                adapted.adaptation = report.conversion;
                adapted.originalInputManifestSha256 = report.originalManifestSha256;
                ConvertManifest(source, adapted, report);
                CheckRest(adapted, report);
                Need(report.maximumRestPositionError < .00005 && report.maximumRestRotationErrorDegrees < .02,
                    "The source-to-FBX rigid basis is not valid for this model; do not apply a guessed conversion.");
                string adaptedPath = Path.Combine(output, "endminf-mc1-export-space-import.json");
                File.WriteAllText(adaptedPath, JsonUtility.ToJson(adapted, true));
                report.adaptedManifestSha256 = Hash(adaptedPath);

                EditorSceneManager.OpenScene(scene);
                var actors = Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)
                    .Where(a => a.GetComponentsInChildren<Behaviour>(true).Count(b => b != null && b.GetType().FullName == ClothType) == 5).ToArray();
                Need(actors.Length == 1, "Require exactly one imported character containing the five original cloth groups.");
                var actor = actors[0];
                Need(actor.GetComponentsInChildren<Behaviour>(true).Where(b => b != null && (b.GetType().FullName == ClothType || b.GetType().FullName == ColliderType)).All(b => !b.enabled),
                    "Start from the disabled serialized import; do not write into an owned live simulation.");
                var imported = EndfieldMc1Import.ImportDisabled(actor.gameObject, adaptedPath, assets);
                Need(imported.importedWithoutUnexpectedFields && imported.arraysVerified && imported.allComponentsDisabled, "Adapted import did not round-trip.");
                VerifyDerived(actor.gameObject, assets, report);
                report.allComponentsDisabled = actor.GetComponentsInChildren<Behaviour>(true)
                    .Where(b => b != null && (b.GetType().FullName == ClothType || b.GetType().FullName == ColliderType)).All(b => !b.enabled);
                Need(report.acceptedCloths == report.expectedAcceptedCloths && report.allDataAssetsVerified && report.allComponentsDisabled,
                    "Derived data did not pass the official local MC1 VerifyData; inspect the report before enabling.");
                AssetDatabase.SaveAssets();
                foreach (var file in report.sourceFiles)
                {
                    file.after = Hash(file.path);
                    file.unchanged = file.before == file.after;
                }
                report.originalFilesUnchanged = report.sourceFiles.All(f => f.unchanged);
                Need(report.originalFilesUnchanged, "Original MC1 source files changed unexpectedly.");
                report.adaptationPassed = true;
                string evidencePath = assets + "/coordinate-space-adapter.json";
                File.WriteAllText(evidencePath, JsonUtility.ToJson(report, true));
                AssetDatabase.ImportAsset(evidencePath, ImportAssetOptions.ForceSynchronousImport);
                var helper = actor.GetComponents<MonoBehaviour>().SingleOrDefault(b => b != null && b.GetType().FullName == "HoShader.ZMD.Tests.EndfieldMc1Preview");
                Need(helper != null, "The formal MC1 preview helper is missing.");
                var preview = new SerializedObject(helper);
                var idProperty = preview.FindProperty("coordinateAdapterId");
                var evidenceProperty = preview.FindProperty("coordinateAdapterEvidence");
                var enableProperty = preview.FindProperty("explicitEnable");
                Need(idProperty != null && evidenceProperty != null && enableProperty != null, "The preview must contain the coordinate-adapter regression guard.");
                idProperty.stringValue = report.adapterId;
                evidenceProperty.objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(evidencePath);
                Need(evidenceProperty.objectReferenceValue != null, "The coordinate audit TextAsset did not import.");
                enableProperty.boolValue = true;
                preview.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(helper);
                EditorSceneManager.SaveScene(actor.gameObject.scene, scene);
                Debug.Log("MC1 export-basis adapter saved: " + report.acceptedCloths + " groups verify, Coat original null retained; original data SHA unchanged. " + output);
            }
            catch (Exception error)
            {
                if (report != null) { report.adaptationPassed = false; report.error = error.ToString(); }
                Debug.LogException(error);
            }
            finally
            {
                if (report != null) File.WriteAllText(Path.Combine(report.output, "mc1-export-space-adapter.json"), JsonUtility.ToJson(report, true));
                if (Application.isBatchMode) EditorApplication.Exit(report != null && report.adaptationPassed ? 0 : 1);
            }
        }

        static void ConvertManifest(Manifest source, Manifest adapted, Report report)
        {
            Need(source.records.Length == adapted.records.Length, "Record count changed.");
            for (int i = 0; i < source.records.Length; i++)
            {
                var original = source.records[i]; var record = adapted.records[i];
                Need(original.pathId == record.pathId && original.fields.Length == record.fields.Length, "Original record identity changed.");
                var allowed = new HashSet<string>();
                foreach (var field in record.fields)
                {
                    bool negate = record.className == "MagicaBoneCloth" && RestVector.IsMatch(field.path)
                        || record.className == "ClothData" && BakedVector.IsMatch(field.path)
                        || record.className == "MagicaCapsuleCollider" && (field.path == "center.x" || field.path == "center.z");
                    if (!negate) continue;
                    Need(field.kind == "number", "Spatial field is not numeric: " + field.path);
                    string before = field.value;
                    field.value = (-double.Parse(field.value, Invariant)).ToString("R", Invariant);
                    allowed.Add(field.path);
                    if (before != field.value) report.changes.Add(new Change { objectName = record.assetName, field = field.path, before = before, after = field.value });
                }
                if (record.className == "MagicaCapsuleCollider")
                {
                    int axis = int.Parse(record.fields.Single(f => f.path == "axis").value, Invariant);
                    if (axis == 0 || axis == 2)
                    {
                        var start = record.fields.Single(f => f.path == "startRadius");
                        var end = record.fields.Single(f => f.path == "endRadius");
                        string oldStart = start.value, oldEnd = end.value;
                        start.value = oldEnd; end.value = oldStart;
                        allowed.Add(start.path); allowed.Add(end.path);
                        if (oldStart != start.value) report.changes.Add(new Change { objectName = record.assetName, field = start.path, before = oldStart, after = start.value });
                        if (oldEnd != end.value) report.changes.Add(new Change { objectName = record.assetName, field = end.path, before = oldEnd, after = end.value });
                    }
                }
                if (record.isComponent)
                {
                    NegateHost(record, record.position, "host.localPosition", report);
                    NegateHost(record, record.rotation, "host.localRotation", report);
                }
                for (int j = 0; j < record.fields.Length; j++)
                {
                    var before = original.fields[j]; var after = record.fields[j];
                    Need(before.path == after.path && before.kind == after.kind && before.fileId == after.fileId, "Field schema or reference identity changed.");
                    Need(before.value == after.value || allowed.Contains(after.path), "Non-spatial source field changed: " + after.path);
                    Need(before.kind != "array" || before.value == after.value, "Topology/selection array length changed.");
                }
                Need(original.scale.SequenceEqual(record.scale), "Component scale changed.");
            }
            report.allNonSpatialFieldsIdentical = true;
        }

        static void NegateHost(Record record, float[] values, string name, Report report)
        {
            Need(values != null && values.Length >= 3, "Missing helper host spatial values.");
            foreach (int axis in new[] { 0, 2 })
            {
                float before = values[axis]; values[axis] = -before;
                if (before != values[axis]) report.changes.Add(new Change { objectName = record.assetName, field = name + "." + (axis == 0 ? "x" : "z"), before = before.ToString("R", Invariant), after = values[axis].ToString("R", Invariant) });
            }
        }

        static void CheckRest(Manifest manifest, Report report)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/EndfieldLocal/Original/endminf.fbx");
            Need(prefab != null, "Require the exact formal FBX prefab for export-space validation.");
            var transforms = manifest.transforms.ToDictionary(t => t.pathId, t => t.path);
            foreach (var record in manifest.records.Where(r => r.className == "MagicaBoneCloth"))
            {
                var fields = record.fields.ToDictionary(f => f.path);
                int count = int.Parse(fields["useTransformList"].value, Invariant);
                for (int i = 0; i < count; i++)
                {
                    string id = fields["useTransformList.Array.data[" + i + "]"].value;
                    if (id == "0") continue; // Retain the original invalid Coat selection hole.
                    string path = transforms[id]; var bone = prefab.transform.Find(path);
                    Need(bone != null, "Original participating bone is absent in the fresh FBX: " + path);
                    string p = "useTransformPositionList.Array.data[" + i + "]";
                    string q = "useTransformRotationList.Array.data[" + i + "]";
                    double positionError = Vector3.Distance(bone.localPosition, new Vector3(Number(fields, p + ".x"), Number(fields, p + ".y"), Number(fields, p + ".z")));
                    var rotation = new Quaternion(Number(fields, q + ".x"), Number(fields, q + ".y"), Number(fields, q + ".z"), Number(fields, q + ".w"));
                    double rotationError = QuaternionDistance(bone.localRotation, rotation);
                    report.restChecks.Add(new RestCheck { group = record.assetName, bone = path, index = i, positionError = positionError, rotationErrorDegrees = rotationError });
                    report.maximumRestPositionError = Math.Max(report.maximumRestPositionError, positionError);
                    report.maximumRestRotationErrorDegrees = Math.Max(report.maximumRestRotationErrorDegrees, rotationError);
                }
            }
        }

        static void VerifyDerived(GameObject actor, string directory, Report report)
        {
            var assetVerdicts = new List<Verification>();
            foreach (string path in Directory.GetFiles(directory, "*.asset"))
                assetVerdicts.Add(OfficialVerify(AssetDatabase.LoadMainAssetAtPath(path)));
            Need(assetVerdicts.Count == 15, "Require all fifteen derived data assets.");
            report.verification.AddRange(assetVerdicts);
            report.allDataAssetsVerified = assetVerdicts.All(v => v.accepted);
            foreach (var component in actor.GetComponentsInChildren<Behaviour>(true).Where(b => b != null && (b.GetType().FullName == ClothType || b.GetType().FullName == ColliderType)))
            {
                var verdict = OfficialVerify(component); report.verification.Add(verdict);
                if (component.GetType().FullName == ClothType)
                {
                    if (verdict.accepted) report.acceptedCloths++;
                    else Need(component.name == "MC_Endminf_Coat" && verdict.result == "UseTransformNull" && verdict.code == 600,
                        "Unexpected derived cloth VerifyData failure: " + component.name + " " + verdict.result);
                }
                else Need(verdict.accepted, "A converted original collider failed VerifyData.");
            }
            report.allFiveGroupsVerified = report.acceptedCloths == 5;
            if (report.allFiveGroupsVerified)
            {
                var coat = actor.GetComponentsInChildren<Behaviour>(true).Single(b => b != null
                    && b.GetType().FullName == ClothType && b.name == "MC_Endminf_Coat");
                var guard = coat.GetType().GetMethod("EndfieldSourceCoatUnusedSlot38IsSafe", BindingFlags.Instance | BindingFlags.NonPublic);
                Need(guard != null && guard.Invoke(coat, null) is bool safe && safe,
                    "The original Coat null slot requires the explicit audited local SDK compatibility guard.");
                report.unusedInvalidSlotSdkCompatibility = true;
                report.expectedAcceptedCloths = 5;
            }
            // No hash values are fabricated. Current MC1 verifies this rigid
            // conversion with its existing official count/version metadata.
            // There is deliberately no CreateVerifyData fallback here.
        }

        static Verification OfficialVerify(Object value)
        {
            Need(value != null, "Missing derived MC1 object.");
            var method = value.GetType().GetMethod("VerifyData", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            Need(method != null, "The local MC1 official VerifyData API is missing.");
            object result = method.Invoke(value, null);
            // ColliderComponent.VerifyData returns bool; cloth/data return
            // Define.Error. True is success, whereas enum zero is success.
            int code = result is bool success ? (success ? 0 : 1) : Convert.ToInt32(result, Invariant);
            return new Verification { name = value.name, type = value.GetType().FullName, code = code, result = result.ToString(), accepted = code == 0 };
        }
        static float Number(Dictionary<string, Field> fields, string path) => float.Parse(fields[path].value, Invariant);
        static double QuaternionDistance(Quaternion a, Quaternion b)
        {
            double dot = (double)a.x * b.x + (double)a.y * b.y + (double)a.z * b.z + (double)a.w * b.w;
            double an = (double)a.x * a.x + (double)a.y * a.y + (double)a.z * a.z + (double)a.w * a.w;
            double bn = (double)b.x * b.x + (double)b.y * b.y + (double)b.z * b.z + (double)b.w * b.w;
            return 2 * Math.Acos(Math.Min(1, Math.Abs(dot) / Math.Sqrt(an * bn))) * 180 / Math.PI;
        }
        static string Hash(string path)
        {
            using (var sha = SHA256.Create()) using (var file = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
        }
        static string Arg(string[] args, string key, string fallback = null)
        {
            int i = Array.IndexOf(args, key);
            if (i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal)) return args[i + 1];
            if (fallback != null) return fallback;
            throw new ArgumentException("Supply " + key);
        }
        static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
