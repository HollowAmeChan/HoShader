using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Hollow.HoUnityTools.Editor.MaterialMigration;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

// Copy with the auditor into a disposable host. Creates fixtures, never run in production.
public static class HoNativeMaterialReferenceAuditChecks
{
    private static int checks;
    public static void Run()
    {
        checks = 0;
        const string folder = "Assets/HoNativeAuditFixture";
        if (!Application.isBatchMode || Environment.GetEnvironmentVariable("HO_NATIVE_AUDIT_FIXTURE") != "1" ||
            AssetDatabase.IsValidFolder(folder) || Directory.Exists(Path.Combine(Application.dataPath, "HoNativeAuditFixture")))
            throw new InvalidOperationException("Fresh disposable batch host with HO_NATIVE_AUDIT_FIXTURE=1 required.");
        string externalPackage = Environment.GetEnvironmentVariable("HO_NATIVE_AUDIT_EXTERNAL_PACKAGE");
        if (string.IsNullOrEmpty(externalPackage))
            throw new InvalidOperationException("Install a private writable local fixture package and set HO_NATIVE_AUDIT_EXTERNAL_PACKAGE to its package ID.");
        string externalFolder = "Packages/" + externalPackage;
        var package = PackageInfo.FindForAssetPath(externalFolder);
        if (package == null || package.source != UnityEditor.PackageManager.PackageSource.Local)
            throw new InvalidOperationException("Cross-boundary fixture requires a local, not embedded, package.");
        string boundaryPath = externalFolder + "/RemapOnly.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(boundaryPath) != null || File.Exists(Path.Combine(package.resolvedPath, "RemapOnly.mat")))
            throw new InvalidOperationException("Use a fresh private external fixture package.");
        AssetDatabase.CreateFolder("Assets", "HoNativeAuditFixture");
        var first = new Material(Shader.Find("HoShader/Cloth URP")) { name = "Original" };
        var second = new Material(first) { name = "Override" };
        AssetDatabase.CreateAsset(first, folder + "/First.mat");AssetDatabase.CreateAsset(second, folder + "/Second.mat");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var original = GameObject.CreatePrimitive(PrimitiveType.Cube);original.name = "Inherited actor";
        original.GetComponent<Renderer>().sharedMaterial = first;
        var prefab = PrefabUtility.SaveAsPrefabAsset(original, folder + "/Base.prefab");Object.DestroyImmediate(original);
        var variant = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        variant.GetComponent<Renderer>().sharedMaterial = second;PrefabUtility.RecordPrefabInstancePropertyModifications(variant.GetComponent<Renderer>());
        var variantAsset = PrefabUtility.SaveAsPrefabAsset(variant, folder + "/Variant.prefab");Object.DestroyImmediate(variant);
        PrefabUtility.InstantiatePrefab(variantAsset, scene);
        EditorSceneManager.SaveScene(scene, folder + "/Native.unity");
        var clip = new AnimationClip();
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Inherited actor", typeof(MeshRenderer), "material._BaseColor.r"), AnimationCurve.Linear(0, 0, 1, 1));
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("Inherited actor", typeof(MeshRenderer), "m_Materials.Array.data[0]"),
            new[] { new ObjectReferenceKeyframe { time = 0, value = first }, new ObjectReferenceKeyframe { time = 1, value = second } });
        AssetDatabase.CreateAsset(clip, folder + "/Native.anim");

        // A real built-in model importer must expose its default slots even without
        // any scene or prefab instance of that model.
        const string modelPath = folder + "/NativeModel.obj";
        File.WriteAllText(folder + "/NativeModel.mtl", "newmtl UsedAudit\nKd 1 1 1\nd 1\n");
        File.WriteAllText(modelPath, "mtllib NativeModel.mtl\no ImportedActor\nv -1 0 0\nv 1 0 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 0.5 1\nvn 0 0 1\nusemtl UsedAudit\nf 1/1/1 2/2/1 3/3/1\n");
        AssetDatabase.ImportAsset(folder + "/NativeModel.mtl", ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceSynchronousImport);
        var modelImporter = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        Require(modelImporter != null, "OBJ uses a real ModelImporter");
        var boundary = new Material(first) { name = "CrossBoundaryRemapOnly" };
        AssetDatabase.CreateAsset(boundary, boundaryPath);
        var unusedId = new AssetImporter.SourceAssetIdentifier(typeof(Material), "UnusedCrossBoundaryAuditMaterial");
        modelImporter.AddRemap(unusedId, boundary);
        EditorUtility.SetDirty(modelImporter);modelImporter.SaveAndReimport();
        modelImporter = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        Require(modelImporter.GetExternalObjectMap().TryGetValue(unusedId, out var mapped) && mapped == boundary,
            "unused cross-boundary remap is retained by native importer");
        var modelRoot = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        Require(modelRoot != null && modelRoot.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Any(m => m != null)) &&
            modelRoot.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m => m != boundary)),
            "model has default material slots and boundary target is only an unused remap");

        // An in-memory edit to this fixture clip exposes two nonpersistent materials
        // through the auditor's real PPtr-key path. Do not serialize those edits.
        var transientClip = new AnimationClip();
        var transientBinding = EditorCurveBinding.PPtrCurve("Transient actor", typeof(MeshRenderer), "m_Materials.Array.data[0]");
        var originalKeys = new[] { new ObjectReferenceKeyframe { time = 0, value = first },
            new ObjectReferenceKeyframe { time = 1, value = second } };
        AnimationUtility.SetObjectReferenceCurve(transientClip, transientBinding, originalKeys);
        AssetDatabase.CreateAsset(transientClip, folder + "/Transient.anim");
        AssetDatabase.SaveAssets();
        string[] files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .Concat(new[] { Path.Combine(package.resolvedPath, "RemapOnly.mat"), Path.Combine(package.resolvedPath, "RemapOnly.mat.meta") })
            .OrderBy(p => p).ToArray();
        string[] before = files.Select(Hash).ToArray();
        string output = Environment.GetEnvironmentVariable("HO_NATIVE_MATERIAL_AUDIT_OUTPUT");
        var transientFirst = new Material(first) { name = "HoAuditTransientFirst" };
        var transientSecond = new Material(first) { name = "HoAuditTransientSecond" };
        HoNativeMaterialReferenceAudit.Report report;
        try
        {
            AnimationUtility.SetObjectReferenceCurve(transientClip, transientBinding,
                new[] { new ObjectReferenceKeyframe { time = 0, value = transientFirst },
                    new ObjectReferenceKeyframe { time = 1, value = transientSecond } });
            report = HoNativeMaterialReferenceAudit.Write(output);
        }
        finally
        {
            AnimationUtility.SetObjectReferenceCurve(transientClip, transientBinding, originalKeys);
            EditorUtility.ClearDirty(transientClip);
            Object.DestroyImmediate(transientFirst);Object.DestroyImmediate(transientSecond);
        }
        Require(report.errors.Count == 0, string.Join("\n", report.errors));
        Require(before.SequenceEqual(files.Select(Hash)), "source asset/meta bytes unchanged by audit");
        Require(report.materials.Count(m => m.asset.path == folder + "/First.mat" || m.asset.path == folder + "/Second.mat") == 2, "material GUID/localID identities");
        Require(report.rendererSlots.Single(s => s.container == folder + "/Variant.prefab").material.path == folder + "/Second.mat", "inherited prefab material override");
        Require(report.rendererSlots.Single(s => s.container == folder + "/Native.unity").material.path == folder + "/Second.mat", "preview scene native override resolution");
        Require(report.materialCurves.Count(c => c.clip.path == folder + "/Native.anim") == 2, "native float and PPtr material bindings");
        Require(report.materialCurves.Single(c => c.clip.path == folder + "/Native.anim" && c.objectReference).materialKeys.Count == 2, "native material keyframe references");
        Require(SceneManager.GetActiveScene() == scene && !scene.isDirty, "original loaded scene retained without dirty changes");
        Require(report.inspectedModels.Contains(modelPath) && report.rendererSlots.Any(s => s.container == modelPath &&
            s.material != null && !string.IsNullOrEmpty(s.rendererGlobalId)), "OBJ default Renderer slots are inventoried without scene instances");
        Require(report.importerRemaps.Any(r => r.model == modelPath && r.sourceName == unusedId.name && r.target.path == boundaryPath),
            "cross-boundary unused remap reference is inventoried");
        var boundaryRow = report.materials.Single(m => m.asset.path == boundaryPath);
        Require(boundaryRow.asset.persistent && boundaryRow.shaderName == first.shader.name && !boundaryRow.missingShader && !boundaryRow.legacy,
            "remap-only local-package material is classified outside enumerated scope");
        Require(!report.rendererSlots.Any(s => s.material != null && s.material.path == boundaryPath),
            "cross-boundary material classification did not come from a Renderer slot");
        var transientRows = report.materials.Where(m => m.asset.name == "HoAuditTransientFirst" || m.asset.name == "HoAuditTransientSecond").ToArray();
        Require(transientRows.Length == 2 && transientRows.All(m => !m.asset.persistent && m.asset.instanceId != 0) &&
            transientRows.Select(m => m.asset.instanceId).Distinct().Count() == 2, "nonpersistent materials are not merged");
        var transientKeys = report.materialCurves.Single(c => c.clip.path == folder + "/Transient.anim").materialKeys;
        Require(transientKeys.Count == 2 && transientKeys.All(k => !k.persistent) && transientKeys.Select(k => k.instanceId).Distinct().Count() == 2,
            "nonpersistent PPtr material-key identities stay distinct");
        Debug.Log("HO_NATIVE_MATERIAL_AUDIT_CHECKS_PASSED " + checks);
    }
    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        checks++;
    }
    private static string Hash(string path) { using var sha = SHA256.Create();return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path))); }
}
