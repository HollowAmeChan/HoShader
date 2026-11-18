using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldRigCompare
    {
        const string Report = "TestResults/RigDiagnostics/instance-compare.txt";
        const float Tolerance = 0.0001f;

        public static void RunBatch() => RunReport(Report, writer =>
        {
            GameObject reference = null, candidate = null;
            try
            {
                reference = Object.Instantiate(Load<GameObject>("--rig-reference"));
                candidate = Object.Instantiate(Load<GameObject>("--rig-candidate"));
                Compare(writer, FindRoot(reference, "--rig-reference-root"),
                    FindRoot(candidate, "--rig-candidate-root"), Load<AnimationClip>("--rig-clip"));
            }
            finally
            {
                Object.DestroyImmediate(candidate);
                Object.DestroyImmediate(reference);
            }
        });

        static void RunReport(string path, Action<TextWriter> compare)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool passed = false;
            using (var writer = new StreamWriter(path, false))
            {
                writer.WriteLine($"Unity {Application.unityVersion} / {DateTime.UtcNow:O}");
                try
                {
                    compare(writer);
                    passed = true;
                }
                catch (Exception error)
                {
                    writer.WriteLine(error);
                    Debug.LogException(error);
                }
                writer.WriteLine($"passed={passed}");
            }
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        static T Load<T>(string option) where T : Object
        {
            string path = Argument(option);
            var asset = string.IsNullOrWhiteSpace(path) ? null : AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new InvalidDataException($"Require {option} with a {typeof(T).Name} asset path.");
        }

        static string Argument(string option)
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, option);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        static Transform FindRoot(GameObject instance, string option)
        {
            var path = Argument(option);
            if (string.IsNullOrEmpty(path)) return instance.transform;
            return instance.transform.Find(path) ?? throw new InvalidDataException($"Unknown root for {option}: {path}");
        }

        static void Compare(TextWriter writer, Transform reference, Transform candidate, AnimationClip clip)
        {
            foreach (var root in new[] { reference, candidate })
                foreach (var animator in root.root.GetComponentsInChildren<Animator>(true))
                    animator.enabled = false;

            var sourceNodes = Index(reference.GetComponentsInChildren<Transform>(true), reference);
            var targetNodes = Index(candidate.GetComponentsInChildren<Transform>(true), candidate);
            var sourceSkins = Index(reference.GetComponentsInChildren<SkinnedMeshRenderer>(true), reference);
            var targetSkins = Index(candidate.GetComponentsInChildren<SkinnedMeshRenderer>(true), candidate);
            RequireSamePaths("transform", sourceNodes, targetNodes);
            RequireSamePaths("skinned renderer", sourceSkins, targetSkins);
            if (sourceSkins.Count == 0) throw new InvalidDataException("No skinned renderers to compare.");
            if (!(clip.length > 0) || !float.IsFinite(clip.length))
                throw new InvalidDataException("The comparison clip needs a finite, positive duration.");
            var curvePaths = AnimationUtility.GetCurveBindings(clip)
                .Where(binding => binding.type == typeof(Transform)).Select(binding => binding.path).Distinct().ToArray();
            if (curvePaths.Length == 0)
                throw new InvalidDataException("The comparison clip needs explicit Transform curves.");
            var missing = curvePaths.Where(path => !sourceNodes.ContainsKey(path)).ToArray();
            if (missing.Length > 0) throw new InvalidDataException("Unbound clip paths: " + string.Join(", ", missing));

            foreach (var (path, source) in sourceSkins)
            {
                Mesh a = source.sharedMesh, b = targetSkins[path].sharedMesh;
                if (a == null || b == null || a.vertexCount == 0 || a.vertexCount != b.vertexCount
                    || a.subMeshCount != b.subMeshCount)
                    throw new InvalidDataException($"Mesh layout differs at {path}.");
                for (int i = 0; i < a.subMeshCount; i++)
                    if (a.GetTopology(i) != b.GetTopology(i) || !a.GetIndices(i).SequenceEqual(b.GetIndices(i)))
                        throw new InvalidDataException($"Vertex order or topology differs at {path}, submesh {i}.");
            }

            var sourceBake = new Mesh();
            var targetBake = new Mesh();
            try
            {
                writer.WriteLine($"reference={reference.name} candidate={candidate.name} clip={clip.name} nodes={sourceNodes.Count} meshes={sourceSkins.Count}");
                bool different = false;
                CheckSample("rest");
                foreach (float fraction in new[] { 0f, .237f, .513f, .839f, .999f })
                {
                    float time = clip.length * fraction;
                    clip.SampleAnimation(reference.gameObject, time);
                    clip.SampleAnimation(candidate.gameObject, time);
                    CheckSample($"t={time:R}");
                }
                if (different) throw new InvalidDataException("Pose or baked skinning differs beyond tolerance.");

                void CheckSample(string label)
                {
                    var sourceInverse = reference.worldToLocalMatrix;
                    var targetInverse = candidate.worldToLocalMatrix;
                    float matrixError = 0f, vertexError = 0f;
                    string matrixPath = "", vertexPath = "";
                    foreach (var (path, source) in sourceNodes)
                    {
                        var a = sourceInverse * source.localToWorldMatrix;
                        var b = targetInverse * targetNodes[path].localToWorldMatrix;
                        for (int i = 0; i < 16; i++)
                            TrackError(Mathf.Abs(a[i] - b[i]), path, ref matrixError, ref matrixPath);
                    }
                    foreach (var (path, source) in sourceSkins)
                    {
                        var target = targetSkins[path];
                        source.BakeMesh(sourceBake, false);
                        target.BakeMesh(targetBake, false);
                        var a = sourceBake.vertices;
                        var b = targetBake.vertices;
                        if (a.Length != source.sharedMesh.vertexCount || b.Length != a.Length)
                            throw new InvalidDataException($"BakeMesh returned an incomplete vertex array at {path}.");
                        var sourceToRoot = sourceInverse * source.localToWorldMatrix;
                        var targetToRoot = targetInverse * target.localToWorldMatrix;
                        for (int i = 0; i < a.Length; i++)
                        {
                            float error = Vector3.Distance(sourceToRoot.MultiplyPoint3x4(a[i]), targetToRoot.MultiplyPoint3x4(b[i]));
                            if (!float.IsFinite(error) || error > vertexError)
                                TrackError(error, $"{path}[{i}]", ref vertexError, ref vertexPath);
                        }
                    }
                    writer.WriteLine($"{label} matrixError={matrixError:R} ({matrixPath}) vertexError={vertexError:R} ({vertexPath})");
                    different |= matrixError > Tolerance || vertexError > Tolerance;
                }
            }
            finally
            {
                Object.DestroyImmediate(sourceBake);
                Object.DestroyImmediate(targetBake);
            }
        }

        static void TrackError(float error, string path, ref float maximum, ref string worst)
        {
            if (!float.IsFinite(error)) throw new InvalidDataException($"Nonfinite pose or vertex at {path}.");
            if (error <= maximum) return;
            maximum = error;
            worst = path;
        }

        static Dictionary<string, T> Index<T>(IEnumerable<T> components, Transform root) where T : Component
        {
            var index = new Dictionary<string, T>(StringComparer.Ordinal);
            foreach (var item in components)
            {
                string path = AnimationUtility.CalculateTransformPath(item.transform, root);
                if (!index.TryAdd(path, item)) throw new InvalidDataException($"Ambiguous {typeof(T).Name} path: {path}");
            }
            return index;
        }

        static void RequireSamePaths<T>(string kind, Dictionary<string, T> source, Dictionary<string, T> candidate)
        {
            var missing = source.Keys.Except(candidate.Keys, StringComparer.Ordinal).ToArray();
            var extra = candidate.Keys.Except(source.Keys, StringComparer.Ordinal).ToArray();
            if (missing.Length + extra.Length != 0)
                throw new InvalidDataException($"{kind} paths differ. Missing: {string.Join(", ", missing)}. Extra: {string.Join(", ", extra)}.");
        }

        public static void RunSelfCheck() => RunReport("TestResults/RigDiagnostics/rig-compare-self-check.txt", writer =>
        {
            var wrapper = new GameObject("Import wrapper");
            var reference = new GameObject("Reference");
            var candidate = new GameObject("Candidate");
            var mesh = new Mesh();
            var wrongWeights = new Mesh();
            var clip = new AnimationClip { name = "Move one bone" };
            try
            {
                reference.transform.SetParent(wrapper.transform, false);
                wrapper.transform.SetPositionAndRotation(new Vector3(2, 3, 4), Quaternion.Euler(25, 75, 10));
                PrepareTriangle(reference, mesh, 1);
                var skin = PrepareTriangle(candidate, wrongWeights, 0);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Moving Bone", typeof(Transform), "m_LocalPosition.x"),
                    AnimationCurve.Linear(0, 0, 1, 0.5f));

                skin.sharedMesh = mesh;
                Compare(writer, reference.transform, candidate.transform, clip);
                reference.transform.Find("Moving Bone").localPosition = Vector3.zero;
                candidate.transform.Find("Moving Bone").localPosition = Vector3.zero;
                skin.sharedMesh = wrongWeights;
                ExpectFailure("baked skinning differs");
                skin.name = "Renamed Renderer";
                ExpectFailure("paths differ");
            }
            finally
            {
                Object.DestroyImmediate(wrapper);
                Object.DestroyImmediate(candidate);
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(wrongWeights);
                Object.DestroyImmediate(clip);
            }

            void ExpectFailure(string message)
            {
                try { Compare(writer, reference.transform, candidate.transform, clip); }
                catch (InvalidDataException error) when (error.Message.Contains(message, StringComparison.Ordinal))
                {
                    writer.WriteLine($"Rejected as expected: {error.Message}");
                    return;
                }
                throw new InvalidDataException($"Expected comparison to reject: {message}");
            }
        });

        static SkinnedMeshRenderer PrepareTriangle(GameObject root, Mesh mesh, int tipBone)
        {
            var fixedBone = new GameObject("Fixed Bone").transform;
            var movingBone = new GameObject("Moving Bone").transform;
            var skin = new GameObject("Triangle").AddComponent<SkinnedMeshRenderer>();
            foreach (var child in new[] { fixedBone, movingBone, skin.transform })
                child.SetParent(root.transform, false);
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity };
            mesh.boneWeights = new[] {
                new BoneWeight { weight0 = 1 }, new BoneWeight { weight0 = 1 },
                new BoneWeight { boneIndex0 = tipBone, weight0 = 1 }
            };
            skin.bones = new[] { fixedBone, movingBone };
            skin.rootBone = root.transform;
            skin.sharedMesh = mesh;
            return skin;
        }
    }
}
