using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Checks that imported skin data still describes the current rig.</summary>
    public static class EndfieldSkinningAudit
    {
        [Serializable]
        public sealed class Record
        {
            public string rendererPath, rootBonePath;
            public int bones, bindposes;
            public float maxBindPoseError;
            public float rendererSpaceError, rootBoneSpaceError, actorSpaceError;
            public string bindPoseReference;
            public bool valid;
            public string[] missingBones = Array.Empty<string>();
        }

        [Serializable]
        public sealed class Result
        {
            public bool valid;
            public bool structureValid, bindPoseConsistent;
            public int rendererCount, skinnedRendererCount;
            public string[] failures = Array.Empty<string>();
            public Record[] records = Array.Empty<Record>();
        }

        [Serializable]
        sealed class FormalReport
        {
            public string schema = "zmd-formal-skinning-audit-v1";
            public string utc, error;
            public bool passed;
            public Actor[] actors = Array.Empty<Actor>();
        }

        [Serializable]
        sealed class Actor
        {
            public string characterId, prefab;
            public Result result;
        }

        [MenuItem("HoShader/Endfield Viewer/Audit formal character skinning")]
        public static void RunBatch()
        {
            var report = new FormalReport { utc = DateTime.UtcNow.ToString("o") };
            try
            {
                var actors = new List<Actor>();
                foreach (var item in new[] {
                    new { id = "chr_0016_laevat", path = "Assets/EndfieldLocal/Laevatain/Laevatain.prefab", source = "Assets/EndfieldLocal/Laevatain/model.fbx" },
                    new { id = "chr_0017_yvonne", path = "Assets/EndfieldLocal/Yvonne/YvonneFormal.prefab", source = "Assets/EndfieldLocal/Yvonne/model.fbx" }
                })
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(item.path);
                    if (prefab == null) throw new InvalidDataException("Formal prefab missing: " + item.path);
                    var source = AssetDatabase.LoadAssetAtPath<GameObject>(item.source);
                    if (source == null) throw new InvalidDataException("Source model missing: " + item.source);
                    var instance = UnityEngine.Object.Instantiate(prefab);
                    var sourceInstance = UnityEngine.Object.Instantiate(source);
                    try { actors.Add(new Actor { characterId = item.id, prefab = item.path, result = Inspect(instance, sourceInstance) }); }
                    finally { UnityEngine.Object.DestroyImmediate(instance); UnityEngine.Object.DestroyImmediate(sourceInstance); }
                }
                report.actors = actors.ToArray();
                report.passed = report.actors.All(a => a.result != null && a.result.valid);
            }
            catch (Exception error) { report.error = error.ToString(); }
            const string output = "TestResults/RigDiagnostics/formal-skinning.json";
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output));
            File.WriteAllText(output, JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_FORMAL_SKINNING_OK" : "ZMD_FORMAL_SKINNING_REJECTED") + " report=" + output);
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(report.passed ? 0 : 1);
        }

        public static Result Inspect(GameObject root, GameObject reference = null)
        {
            foreach (var animator in root.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            // ModelImporter preserves the FBX wrapper while the formal prefab
            // publishes the audited *_uimodel child as its root. Compare both
            // against that normalized child; otherwise every record is falsely
            // reported as missing its source renderer/bindpose reference.
            Transform referenceRoot = ReferenceRoot(reference);
            var referenceRenderers = reference == null ? new Dictionary<string, SkinnedMeshRenderer>(StringComparer.Ordinal)
                : reference.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r => Path(referenceRoot, r.transform), StringComparer.Ordinal);
            var failures = new List<string>();
            var structuralFailures = new List<string>();
            var bindPoseFailures = new List<string>();
            var records = new List<Record>();
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                var record = new Record {
                    rendererPath = Path(root.transform, renderer.transform),
                    rootBonePath = renderer.rootBone == null ? "" : Path(root.transform, renderer.rootBone),
                    bones = renderer.bones?.Length ?? 0,
                    bindposes = mesh == null ? 0 : mesh.bindposes.Length
                };
                var missing = new List<string>();
                if (mesh == null) { var failure = record.rendererPath + ": mesh missing"; failures.Add(failure); structuralFailures.Add(failure); }
                if (renderer.rootBone == null) { var failure = record.rendererPath + ": rootBone missing"; failures.Add(failure); structuralFailures.Add(failure); }
                if (record.bones != record.bindposes)
                {
                    var failure = record.rendererPath + ": bones=" + record.bones + " bindposes=" + record.bindposes;
                    failures.Add(failure); structuralFailures.Add(failure);
                }
                if (renderer.bones != null)
                {
                    foreach (var bone in renderer.bones)
                    {
                        if (bone == null) missing.Add("<null>");
                        else if (!bone.IsChildOf(root.transform) && bone != root.transform) missing.Add(Path(root.transform, bone));
                    }
                }
                record.missingBones = missing.ToArray();
                if (missing.Count != 0) { var failure = record.rendererPath + ": bones outside actor hierarchy"; failures.Add(failure); structuralFailures.Add(failure); }
                if (mesh != null && renderer.bones != null && renderer.bones.Length == mesh.bindposes.Length)
                {
                    // The authored rest pose is not an identity palette for
                    // these FBX exports. Compare the formal binding against the
                    // source model's serialized mesh/bone contract instead of
                    // assuming every current transform is a bind-pose matrix.
                    if (referenceRenderers.TryGetValue(record.rendererPath, out var sourceRenderer)
                        && sourceRenderer.sharedMesh != null
                        && sourceRenderer.sharedMesh.bindposes.Length == mesh.bindposes.Length)
                    {
                        if (renderer.bones == null || sourceRenderer.bones == null || renderer.bones.Length != sourceRenderer.bones.Length)
                        {
                            var failure = record.rendererPath + ": formal/source bone palette length differs";
                            failures.Add(failure); structuralFailures.Add(failure);
                        }
                        else
                        {
                            for (int i = 0; i < renderer.bones.Length; i++)
                            {
                                string formalBone = renderer.bones[i] == null ? "<null>" : Path(root.transform, renderer.bones[i]);
                                string sourceBone = sourceRenderer.bones[i] == null ? "<null>" : Path(referenceRoot, sourceRenderer.bones[i]);
                                if (!string.Equals(formalBone, sourceBone, StringComparison.Ordinal))
                                {
                                    var failure = record.rendererPath + ": bone[" + i + "] formal=" + formalBone + " source=" + sourceBone;
                                    failures.Add(failure); structuralFailures.Add(failure);
                                }
                            }
                        }
                        float best = 0f;
                        for (int i = 0; i < mesh.bindposes.Length; i++)
                            best = Mathf.Max(best, MatrixDifference(mesh.bindposes[i], sourceRenderer.sharedMesh.bindposes[i]));
                        record.maxBindPoseError = best;
                        record.bindPoseReference = "source-model";
                        record.rendererSpaceError = best;
                        record.rootBoneSpaceError = 0f;
                        record.actorSpaceError = 0f;
                        if (best > 0.001f)
                        {
                            var failure = record.rendererPath + ": formal/source bindpose error=" + best.ToString("R");
                            failures.Add(failure); bindPoseFailures.Add(failure);
                        }
                    }
                    else
                    {
                        var failure = record.rendererPath + ": source renderer/bindpose reference missing";
                        failures.Add(failure); bindPoseFailures.Add(failure);
                    }
                }
                record.valid = !failures.Any(f => f.StartsWith(record.rendererPath + ":", StringComparison.Ordinal));
                records.Add(record);
            }
            return new Result {
                valid = failures.Count == 0,
                structureValid = structuralFailures.Count == 0,
                bindPoseConsistent = bindPoseFailures.Count == 0,
                rendererCount = root.GetComponentsInChildren<Renderer>(true).Length,
                skinnedRendererCount = records.Count,
                failures = failures.ToArray(),
                records = records.ToArray()
            };
        }

        static string Path(Transform root, Transform target)
            => target == root ? "" : AnimationUtility.CalculateTransformPath(target, root);

        static Transform ReferenceRoot(GameObject reference)
        {
            if (reference == null) return null;
            return reference.GetComponentsInChildren<Transform>(true)
                .Where(t => t != reference.transform
                    && t.name.EndsWith("_uimodel", StringComparison.OrdinalIgnoreCase))
                .OrderBy(t => AnimationUtility.CalculateTransformPath(t, reference.transform).Count(c => c == '/'))
                .FirstOrDefault() ?? reference.transform;
        }

        static float MatrixError(List<Matrix4x4> values, Matrix4x4 reference)
        {
            float error = 0f;
            foreach (var value in values)
                for (int row = 0; row < 4; row++)
                    for (int column = 0; column < 4; column++)
                        error = Mathf.Max(error, Mathf.Abs(value[row, column] - reference[row, column]));
            return error;
        }

        static float MatrixDifference(Matrix4x4 a, Matrix4x4 b)
        {
            float error = 0f;
            for (int row = 0; row < 4; row++) for (int column = 0; column < 4; column++)
                error = Mathf.Max(error, Mathf.Abs(a[row, column] - b[row, column]));
            return error;
        }
    }
}
