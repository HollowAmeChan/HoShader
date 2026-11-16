using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Tests;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    // Local-source integration only. No extracted assets are distributed in the UPM.
    public static partial class EndfieldSeraphIntegration
    {
        public const string Source = "Assets/EndfieldLocal/Seraph";
        const string Output = "TestResults/SeraphIntegration";
        [Serializable] public sealed class Node
        {
            public string path, name, identity;
            public float[] position, rotation, scale;
        }
        [Serializable] public sealed class RendererSource { public string path, name; public string[] materials; }
        [Serializable] public sealed class Hierarchy
        {
            public string schema, characterId;
            public Node[] nodes;
            public RendererSource[] renderers;
        }
        [Serializable] sealed class Frame
        {
            public string path;
            public Vector3 position, worldPosition, scale;
            public Quaternion rotation, worldRotation;
            public Matrix4x4 localToWorld;
        }
        [Serializable] sealed class MeshReport
        {
            public string path, mesh;
            public int vertices, submeshes, bones, bindposes, normals, tangents, colors;
            public string[] bonePaths, materialNames;
            public Bounds bakedBounds;
            public float maximumBindIdentityError, maximumWeightedBindIdentityError, maximumRestVertexDelta;
        }
        [Serializable] sealed class CurveReport { public string path, type, property; public int keys; }
        [Serializable] sealed class PoseReport { public float time, maximumNativeWorldPositionError, maximumNativeWorldMatrixError; public string worstPositionPath, worstMatrixPath; public bool nativePoseConformant; public Frame[] source; public Bounds directlySampledFbxBounds; }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-seraph-integration-probe-v1", utc, unity, project, api, error;
            public string scope = "Import and native/FBX coordinate diagnostics only; not animation publication or render parity.";
            public bool passed;
            public Frame[] importedRest, nativeRest;
            public MeshReport[] meshes;
            public CurveReport[] curves;
            public EndfieldOriginalMeshStreams.Result[] originalSurfaceStreams;
            public PoseReport[] sampledPoses;
            public string[] missingImportedPaths;
            public float rawClipLength, rawClipRate, sourceToImportedRestPositionError;
            public int importedMaterials;
        }

        public static void Probe()
        {
            Directory.CreateDirectory(Output);
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                project = Path.GetFullPath("."), api = SystemInfo.graphicsDeviceType.ToString() };
            GameObject instance = null, native = null;
            try
            {
                if (Application.unityVersion != "6000.3.15f1") throw new InvalidOperationException("Use the agreed Unity version.");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(Source + "/model.fbx") as ModelImporter;
                if (importer == null) throw new InvalidOperationException("Actor-local strict source FBX is absent.");
                importer.globalScale = 1; importer.useFileScale = true;
                importer.bakeAxisConversion = true; importer.preserveHierarchy = true;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = false; importer.isReadable = true;
                importer.optimizeGameObjects = false; importer.optimizeBones = false;
                importer.weldVertices = false; importer.meshCompression = ModelImporterMeshCompression.Off;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.Import;
                importer.SaveAndReimport();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/model.fbx");
                if (prefab == null) throw new InvalidOperationException("Strict source FBX did not import.");
                var hierarchy = JsonUtility.FromJson<Hierarchy>(File.ReadAllText(Source + "/source-hierarchy.json"));
                instance = Object.Instantiate(prefab);
                // preserveHierarchy retains the exact exported root inside the importer wrapper.
                var exportedRoot = instance.transform.Find(hierarchy.characterId + "_uimodel");
                if (exportedRoot != null)
                {
                    var wrapper = instance; exportedRoot.SetParent(null, true);
                    instance = exportedRoot.gameObject; Object.DestroyImmediate(wrapper);
                }
                instance.name = "SeraphImportedProbe";
                report.importedRest = Frames(instance);
                report.missingImportedPaths = hierarchy.nodes.Where(n => Find(instance, n.path) == null).Select(n => n.path).ToArray();
                report.meshes = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => Inspect(r, instance.transform)).ToArray();
                if (report.meshes.Length != 13 || report.meshes.Sum(m => m.vertices) < 47000)
                    throw new InvalidOperationException("Unexpected source mesh inventory.");
                EndfieldOriginalMaterials.BeginImport(Output, Source);
                EndfieldOriginalMaterials.ImportTextures();
                Directory.CreateDirectory(Source + "/Materials"); AssetDatabase.Refresh();
                foreach (var rs in hierarchy.renderers)
                {
                    var tr = Find(instance, rs.path);
                    var renderer = tr != null ? tr.GetComponent<SkinnedMeshRenderer>() : null;
                    if (renderer == null) throw new InvalidOperationException("Renderer path mismatch: " + rs.path);
                    var materials = new List<Material>();
                    foreach (string name in rs.materials)
                    {
                        string path = Source + "/Materials/" + name + ".mat";
                        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (material == null)
                        {
                            material = new Material(Shader.Find("HoShader/Endfield/URP/Character")) { name = name };
                            AssetDatabase.CreateAsset(material, path);
                        }
                        if (!EndfieldOriginalMaterials.Apply(material, name, Output))
                            throw new InvalidOperationException("Unmapped original material: " + name);
                        EditorUtility.SetDirty(material); materials.Add(material); report.importedMaterials++;
                    }
                    // Unity repeats the last submesh for additional material slots.
                    // The source intentionally layers EyeWhite/EyeShadow and Hair/HairT.
                    if (materials.Count < renderer.sharedMesh.subMeshCount)
                        throw new InvalidOperationException("Material/submesh mismatch: " + rs.path);
                    renderer.sharedMaterials = materials.ToArray();
                }
                AssetDatabase.SaveAssets();
                report.originalSurfaceStreams = EndfieldOriginalMeshStreams.Apply(instance, Source + "/native-mesh-streams.json", Source + "/Meshes");
                native = BuildSourceHierarchy(hierarchy);
                report.nativeRest = Frames(native);
                var sourceToImported = Matrix4x4.Scale(new Vector3(-1, 1, -1));
                foreach (var sourceFrame in report.nativeRest)
                {
                    var target = Find(instance, sourceFrame.path);
                    if (target != null) report.sourceToImportedRestPositionError = Mathf.Max(report.sourceToImportedRestPositionError,
                        Vector3.Distance(sourceToImported.MultiplyPoint3x4(sourceFrame.worldPosition), target.position));
                }
                var raw = AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + "/RawMotions/A_actor_seraph_ui_overview_loop.anim");
                if (raw == null) throw new InvalidOperationException("Raw native clip failed Unity YAML import.");
                report.rawClipLength = raw.length; report.rawClipRate = raw.frameRate;
                report.curves = AnimationUtility.GetCurveBindings(raw).Select(b => new CurveReport {
                    path = b.path, type = b.type.FullName, property = b.propertyName,
                    keys = AnimationUtility.GetEditorCurve(raw, b)?.length ?? 0 }).ToArray();
                var rest = Snapshot(instance);
                var converted = ConvertNativeBasis(raw, hierarchy);
                var poses = new List<PoseReport>();
                foreach (float fraction in new[] { 0f, .237f, .513f, .839f, .999f })
                {
                    Restore(rest);
                    float time = raw.length * fraction;
                    raw.SampleAnimation(native, time); converted.SampleAnimation(instance, time);
                    var pose = new PoseReport { time = time, source = Frames(native), directlySampledFbxBounds = BakeBounds(instance) };
                    foreach (var sourceFrame in pose.source)
                    {
                        var target = Find(instance, sourceFrame.path);
                        var expected = sourceToImported * sourceFrame.localToWorld * sourceToImported.inverse;
                        float distance = Vector3.Distance(expected.GetColumn(3), target.position);
                        if (distance > pose.maximumNativeWorldPositionError) { pose.maximumNativeWorldPositionError = distance; pose.worstPositionPath = sourceFrame.path; }
                        for (int j = 0; j < 16; j++)
                        {
                            float delta = Mathf.Abs(expected[j] - target.localToWorldMatrix[j]);
                            if (delta > pose.maximumNativeWorldMatrixError) { pose.maximumNativeWorldMatrixError = delta; pose.worstMatrixPath = sourceFrame.path; }
                        }
                    }
                    pose.nativePoseConformant = pose.maximumNativeWorldPositionError <= .00001f && pose.maximumNativeWorldMatrixError <= .00002f;
                    poses.Add(pose);
                }
                report.sampledPoses = poses.ToArray();
                if (poses.Any(p => !p.nativePoseConformant)) throw new InvalidDataException("Native transform interpolation differs; candidate was not published.");
                Restore(rest);
                string clipPath = Source + "/OverviewBasisCandidate.anim";
                var prior = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (prior != null) { EditorUtility.CopySerialized(converted, prior); Object.DestroyImmediate(converted); EditorUtility.SetDirty(prior); }
                else AssetDatabase.CreateAsset(converted, clipPath);
                PrefabUtility.SaveAsPrefabAsset(instance, Source + "/SeraphMaterialCandidate.prefab");
                AssetDatabase.SaveAssets();
                report.passed = true;
            }
            catch (Exception e) { report.error = e.ToString(); Debug.LogException(e); }
            finally
            {
                if (instance != null) Object.DestroyImmediate(instance);
                if (native != null) Object.DestroyImmediate(native);
                File.WriteAllText(Output + "/probe.json", JsonUtility.ToJson(report, true));
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        // Explicit candidate coordinate adapter, validated separately against source skinning.
        public static AnimationClip ConvertNativeBasis(AnimationClip source, Hierarchy hierarchy)
        {
            var target = new AnimationClip { name = source.name, frameRate = source.frameRate };
            var bindings = new Dictionary<string, EditorCurveBinding>();
            var curves = new Dictionary<string, AnimationCurve>();
            void Add(EditorCurveBinding binding, AnimationCurve curve)
            { string key = binding.path + "\n" + binding.propertyName; bindings[key] = binding; curves[key] = curve; }
            foreach (var node in hierarchy.nodes)
            {
                float[] values = { -node.position[0], node.position[1], -node.position[2], -node.rotation[0], node.rotation[1], -node.rotation[2], node.rotation[3], node.scale[0], node.scale[1], node.scale[2] };
                string[] properties = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z", "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w", "m_LocalScale.x", "m_LocalScale.y", "m_LocalScale.z" };
                for (int i = 0; i < properties.Length; i++) Add(EditorCurveBinding.FloatCurve(node.path, typeof(Transform), properties[i]), AnimationCurve.Constant(0, source.length, values[i]));
            }
            foreach (var binding in AnimationUtility.GetCurveBindings(source))
            {
                if (binding.type != typeof(Transform))
                {
                    string semantic = binding.propertyName == "typetree_2765131272" ? "WeaponHide"
                        : binding.propertyName == "typetree_3423551091" ? "MagicaClothWeight"
                        : binding.propertyName == "typetree_3506614431" ? "StaticWeaponHide" : null;
                    if (binding.type == typeof(Animator) && semantic != null)
                        Add(EditorCurveBinding.FloatCurve(binding.path, typeof(Animator), semantic), AnimationUtility.GetEditorCurve(source, binding));
                    continue;
                }
                if (!hierarchy.nodes.Any(n => n.path == binding.path)) throw new InvalidDataException("Native clip path is absent from source hierarchy: " + binding.path);
                bool reverse = binding.propertyName == "m_LocalPosition.x" || binding.propertyName == "m_LocalPosition.z"
                    || binding.propertyName == "m_LocalRotation.x" || binding.propertyName == "m_LocalRotation.z";
                var curve = AnimationUtility.GetEditorCurve(source, binding);
                if (reverse)
                {
                    var keys = curve.keys;
                    for (int i = 0; i < keys.Length; i++)
                    { var key = keys[i]; key.value = -key.value; key.inTangent = -key.inTangent; key.outTangent = -key.outTangent; keys[i] = key; }
                    curve.keys = keys;
                }
                Add(binding, curve);
            }
            // One batch preserves the original quaternion component tangents. Per-curve
            // editor post-processing/EnsureQuaternionContinuity may change interpolation.
            var order = bindings.Keys.ToArray();
            AnimationUtility.SetEditorCurves(target, order.Select(k => bindings[k]).ToArray(), order.Select(k => curves[k]).ToArray());
            var settings = AnimationUtility.GetAnimationClipSettings(source);
            AnimationUtility.SetAnimationClipSettings(target, settings);
            return target;
        }

        public static GameObject BuildSourceHierarchy(Hierarchy source)
        {
            var root = new GameObject(source.characterId + "_native_source");
            var map = new Dictionary<string, Transform> { [""] = root.transform };
            foreach (var node in source.nodes.OrderBy(n => n.path.Count(c => c == '/')).ThenBy(n => n.path.Length))
            {
                Transform transform;
                if (node.path.Length == 0) transform = root.transform;
                else
                {
                    int cut = node.path.LastIndexOf('/');
                    string parent = cut < 0 ? "" : node.path.Substring(0, cut);
                    transform = new GameObject(node.name).transform; transform.SetParent(map[parent], false);
                    map.Add(node.path, transform);
                }
                transform.localPosition = new Vector3(node.position[0], node.position[1], node.position[2]);
                transform.localRotation = new Quaternion(node.rotation[0], node.rotation[1], node.rotation[2], node.rotation[3]);
                transform.localScale = new Vector3(node.scale[0], node.scale[1], node.scale[2]);
            }
            return root;
        }
        static Transform Find(GameObject root, string path) => path.Length == 0 ? root.transform : root.transform.Find(path);
        static Frame[] Frames(GameObject root) => root.GetComponentsInChildren<Transform>(true).Select(t => new Frame {
            path = AnimationUtility.CalculateTransformPath(t, root.transform), position = t.localPosition,
            rotation = t.localRotation, scale = t.localScale, worldPosition = t.position,
            worldRotation = t.rotation, localToWorld = t.localToWorldMatrix }).ToArray();
        static MeshReport Inspect(SkinnedMeshRenderer renderer, Transform root)
        {
            var mesh = renderer.sharedMesh;
            float error = 0, weightedError = 0;
            var used = new HashSet<int>();
            foreach (var weight in mesh.boneWeights)
            {
                if (weight.weight0 > 0) used.Add(weight.boneIndex0);
                if (weight.weight1 > 0) used.Add(weight.boneIndex1);
                if (weight.weight2 > 0) used.Add(weight.boneIndex2);
                if (weight.weight3 > 0) used.Add(weight.boneIndex3);
            }
            for (int i = 0; i < mesh.bindposes.Length; i++)
            {
                Matrix4x4 actual = renderer.transform.worldToLocalMatrix * renderer.bones[i].localToWorldMatrix * mesh.bindposes[i];
                for (int j = 0; j < 16; j++)
                {
                    float delta = Mathf.Abs(actual[j] - Matrix4x4.identity[j]);
                    error = Mathf.Max(error, delta);
                    if (used.Contains(i)) weightedError = Mathf.Max(weightedError, delta);
                }
            }
            var baked = new Mesh(); renderer.BakeMesh(baked);
            float vertexDelta = 0; var original = mesh.vertices; var evaluated = baked.vertices;
            for (int i = 0; i < original.Length; i++) vertexDelta = Mathf.Max(vertexDelta, Vector3.Distance(original[i], evaluated[i]));
            var report = new MeshReport { path = AnimationUtility.CalculateTransformPath(renderer.transform, root), mesh = mesh.name,
                vertices = mesh.vertexCount, submeshes = mesh.subMeshCount, bones = renderer.bones.Length, bindposes = mesh.bindposes.Length,
                normals = mesh.normals.Length, tangents = mesh.tangents.Length, colors = mesh.colors.Length,
                bonePaths = renderer.bones.Select(b => AnimationUtility.CalculateTransformPath(b, root)).ToArray(),
                materialNames = renderer.sharedMaterials.Select(m => m != null ? m.name : "null").ToArray(),
                bakedBounds = baked.bounds, maximumBindIdentityError = error,
                maximumWeightedBindIdentityError = weightedError, maximumRestVertexDelta = vertexDelta };
            Object.DestroyImmediate(baked); return report;
        }
        static Bounds BakeBounds(GameObject root)
        {
            var result = new Bounds(); bool first = true;
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var baked = new Mesh(); renderer.BakeMesh(baked);
                foreach (var vertex in baked.vertices)
                {
                    Vector3 point = renderer.transform.TransformPoint(vertex);
                    if (first) { result = new Bounds(point, Vector3.zero); first = false; } else result.Encapsulate(point);
                }
                Object.DestroyImmediate(baked);
            }
            return result;
        }
        sealed class SavedTransform { public Transform transform; public Vector3 position, scale; public Quaternion rotation; }
        static SavedTransform[] Snapshot(GameObject root) => root.GetComponentsInChildren<Transform>(true)
            .Select(t => new SavedTransform { transform = t, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
        static void Restore(SavedTransform[] snapshot)
        {
            foreach (var item in snapshot)
            { item.transform.SetLocalPositionAndRotation(item.position, item.rotation); item.transform.localScale = item.scale; }
        }
    }
}
