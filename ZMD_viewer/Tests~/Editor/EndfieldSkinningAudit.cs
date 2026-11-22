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
        const float WeightTolerance = 0.000001f;

        [Serializable]
        public sealed class Record
        {
            public string rendererPath, rootBonePath, sourceRootBonePath;
            public int bones, bindposes;
            public int vertexCount, sourceVertexCount, comparedInfluences, mismatchedWeightVertices;
            public int firstMismatchedWeightVertex = -1;
            public float maxBindPoseError;
            public float maxBoneWeightError;
            public float rendererSpaceError, rootBoneSpaceError, actorSpaceError;
            public string bindPoseReference;
            public bool valid, rootBoneMatchesSource, bonePaletteMatchesSource, weightsMatchSource;
            public string[] missingBones = Array.Empty<string>();
        }

        [Serializable]
        public sealed class Result
        {
            public bool valid;
            public bool structureValid, bindPoseConsistent;
            public bool rootBonesMatchSource, bonePalettesMatchSource, weightsMatchSource;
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
                var bones = renderer.bones;
                var bindposes = mesh == null ? Array.Empty<Matrix4x4>() : mesh.bindposes;
                var record = new Record {
                    rendererPath = Path(root.transform, renderer.transform),
                    rootBonePath = renderer.rootBone == null ? "" : Path(root.transform, renderer.rootBone),
                    bones = bones?.Length ?? 0,
                    bindposes = bindposes.Length,
                    vertexCount = mesh == null ? 0 : mesh.vertexCount
                };
                var missing = new List<string>();
                if (mesh == null) { var failure = record.rendererPath + ": mesh missing"; failures.Add(failure); structuralFailures.Add(failure); }
                if (renderer.rootBone == null) { var failure = record.rendererPath + ": rootBone missing"; failures.Add(failure); structuralFailures.Add(failure); }
                if (record.bones != record.bindposes)
                {
                    var failure = record.rendererPath + ": bones=" + record.bones + " bindposes=" + record.bindposes;
                    failures.Add(failure); structuralFailures.Add(failure);
                }
                if (bones != null)
                {
                    foreach (var bone in bones)
                    {
                        if (bone == null) missing.Add("<null>");
                        else if (!bone.IsChildOf(root.transform) && bone != root.transform) missing.Add(Path(root.transform, bone));
                    }
                }
                record.missingBones = missing.ToArray();
                if (missing.Count != 0) { var failure = record.rendererPath + ": bones outside actor hierarchy"; failures.Add(failure); structuralFailures.Add(failure); }
                if (mesh != null && bones != null && bones.Length == bindposes.Length)
                {
                    // The authored rest pose is not an identity palette for
                    // these FBX exports. Compare the formal binding against the
                    // source model's serialized mesh/bone contract instead of
                    // assuming every current transform is a bind-pose matrix.
                    if (referenceRenderers.TryGetValue(record.rendererPath, out var sourceRenderer)
                        && sourceRenderer.sharedMesh != null)
                    {
                        var sourceBones = sourceRenderer.bones;
                        var sourceMesh = sourceRenderer.sharedMesh;
                        var sourceBindposes = sourceMesh.bindposes;
                        record.sourceVertexCount = sourceMesh.vertexCount;
                        record.sourceRootBonePath = sourceRenderer.rootBone == null ? "<null>" : Path(referenceRoot, sourceRenderer.rootBone);
                        record.rootBoneMatchesSource = renderer.rootBone != null && sourceRenderer.rootBone != null
                            && (renderer.rootBone == root.transform || renderer.rootBone.IsChildOf(root.transform))
                            && (sourceRenderer.rootBone == referenceRoot || sourceRenderer.rootBone.IsChildOf(referenceRoot))
                            && string.Equals(record.rootBonePath, record.sourceRootBonePath, StringComparison.Ordinal);
                        if (!record.rootBoneMatchesSource)
                        {
                            var failure = record.rendererPath + ": rootBone formal=" + (renderer.rootBone == null ? "<null>" : record.rootBonePath)
                                + " source=" + record.sourceRootBonePath;
                            failures.Add(failure); structuralFailures.Add(failure);
                        }

                        if (sourceBones == null || bones.Length != sourceBones.Length)
                        {
                            var failure = record.rendererPath + ": formal/source bone palette length differs";
                            failures.Add(failure); structuralFailures.Add(failure);
                        }
                        else
                        {
                            record.bonePaletteMatchesSource = true;
                            for (int i = 0; i < bones.Length; i++)
                            {
                                string formalBone = bones[i] == null ? "<null>" : Path(root.transform, bones[i]);
                                string sourceBone = sourceBones[i] == null ? "<null>" : Path(referenceRoot, sourceBones[i]);
                                if (bones[i] == null || sourceBones[i] == null
                                    || !string.Equals(formalBone, sourceBone, StringComparison.Ordinal))
                                {
                                    record.bonePaletteMatchesSource = false;
                                    var failure = record.rendererPath + ": bone[" + i + "] formal=" + formalBone + " source=" + sourceBone;
                                    failures.Add(failure); structuralFailures.Add(failure);
                                }
                            }
                            string weightFailure = CompareWeights(mesh, sourceMesh, record);
                            record.weightsMatchSource = weightFailure == null && record.bonePaletteMatchesSource;
                            if (weightFailure != null) failures.Add(record.rendererPath + ": " + weightFailure);
                        }

                        if (bindposes.Length != sourceBindposes.Length)
                        {
                            var failure = record.rendererPath + ": formal/source bindpose count differs";
                            failures.Add(failure); bindPoseFailures.Add(failure);
                        }
                        else
                        {
                            float best = 0f;
                            for (int i = 0; i < bindposes.Length; i++)
                                best = Mathf.Max(best, MatrixDifference(bindposes[i], sourceBindposes[i]));
                            record.maxBindPoseError = best;
                            record.bindPoseReference = "source-model";
                            record.rendererSpaceError = best;
                            if (best > 0.001f)
                            {
                                var failure = record.rendererPath + ": formal/source bindpose error=" + best.ToString("R");
                                failures.Add(failure); bindPoseFailures.Add(failure);
                            }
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
                rootBonesMatchSource = records.Count > 0 && records.All(record => record.rootBoneMatchesSource),
                bonePalettesMatchSource = records.Count > 0 && records.All(record => record.bonePaletteMatchesSource),
                weightsMatchSource = records.Count > 0 && records.All(record => record.weightsMatchSource),
                rendererCount = root.GetComponentsInChildren<Renderer>(true).Length,
                skinnedRendererCount = records.Count,
                failures = failures.ToArray(),
                records = records.ToArray()
            };
        }

        static string CompareWeights(Mesh mesh, Mesh source, Record record)
        {
            if (mesh.vertexCount != source.vertexCount)
                return "formal/source vertex counts differ";

            // These views borrow the mesh's storage. The formal mesh is cloned from the FBX,
            // so each vertex carries the same ordinal and each influence uses the audited bone palette.
            var counts = mesh.GetBonesPerVertex();
            var sourceCounts = source.GetBonesPerVertex();
            var weights = mesh.GetAllBoneWeights();
            var sourceWeights = source.GetAllBoneWeights();
            if (counts.Length != mesh.vertexCount || sourceCounts.Length != source.vertexCount
                || weights.Length == 0 || sourceWeights.Length == 0)
                return "formal/source bone-weight stream is missing or incomplete";

            var formalVertex = new List<BoneWeight1>();
            var sourceVertex = new List<BoneWeight1>();
            Comparison<BoneWeight1> byInfluence = (a, b) =>
            {
                int indexOrder = a.boneIndex.CompareTo(b.boneIndex);
                return indexOrder != 0 ? indexOrder : a.weight.CompareTo(b.weight);
            };
            int formalCursor = 0;
            int sourceCursor = 0;
            for (int vertex = 0; vertex < counts.Length; vertex++)
            {
                int formalCount = counts[vertex];
                int sourceCount = sourceCounts[vertex];
                if (formalCursor + formalCount > weights.Length || sourceCursor + sourceCount > sourceWeights.Length)
                    return "formal/source bone-weight stream ends at vertex " + vertex;

                bool match = formalCount == sourceCount;
                if (match)
                {
                    formalVertex.Clear();
                    sourceVertex.Clear();
                    for (int i = 0; i < formalCount; i++)
                    {
                        formalVertex.Add(weights[formalCursor + i]);
                        sourceVertex.Add(sourceWeights[sourceCursor + i]);
                    }
                    formalVertex.Sort(byInfluence);
                    sourceVertex.Sort(byInfluence);
                    for (int i = 0; i < formalCount; i++)
                    {
                        var actual = formalVertex[i];
                        var expected = sourceVertex[i];
                        float error = Mathf.Abs(actual.weight - expected.weight);
                        if (actual.boneIndex != expected.boneIndex || (uint)actual.boneIndex >= (uint)record.bones
                            || float.IsNaN(error) || float.IsInfinity(error))
                        {
                            match = false;
                            continue;
                        }

                        record.comparedInfluences++;
                        record.maxBoneWeightError = Mathf.Max(record.maxBoneWeightError, error);
                        if (error > WeightTolerance) match = false;
                    }
                }

                if (!match)
                {
                    if (record.firstMismatchedWeightVertex < 0) record.firstMismatchedWeightVertex = vertex;
                    record.mismatchedWeightVertices++;
                }
                formalCursor += formalCount;
                sourceCursor += sourceCount;
            }

            if (formalCursor != weights.Length || sourceCursor != sourceWeights.Length)
                return "formal/source bone-weight stream has unused influences";
            if (record.mismatchedWeightVertices == 0) return null;
            return "formal/source bone weights differ on " + record.mismatchedWeightVertices + " vertices (first="
                + record.firstMismatchedWeightVertex + ", max matched-influence error=" + record.maxBoneWeightError.ToString("R") + ")";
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
