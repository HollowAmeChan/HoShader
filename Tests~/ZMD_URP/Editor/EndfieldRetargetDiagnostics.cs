using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Small, read-only asset probe. No importer mutation or full preview build.</summary>
    public static class EndfieldRetargetDiagnostics
    {
        [Serializable] sealed class Bone
        {
            public string path;
            public Vector3 localPosition;
            public Quaternion localRotation;
            public Vector3 localScale;
            public float[] world;
        }
        [Serializable] sealed class BindFrame
        {
            public string bonePath;
            public float[] world;
        }
        [Serializable] sealed class Skin
        {
            public string name;
            public int vertices;
            public Vector3 worldMin;
            public Vector3 worldMax;
            public int[] sampleIndices;
            public Vector3[] sampleWorldVertices;
            public string[] bonePaths;
            public BindFrame[] bindFrames;
            public float defaultBindMatrixMaximumError;
            public bool rawDefaultSkinCompared;
            public float rawDefaultSkinMaximumDelta;
            public string rawDefaultSkinNote;
            public Vector3[] fullWorldVertices;
            public Vector3[] rawWorldVertices;
        }
        [Serializable] sealed class Pose
        {
            public string rig;
            public string state;
            public float time;
            public Bone[] bones;
            public Skin[] skins;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-retarget-world-diagnostic-v1";
            public string unity;
            public string sourceAnimation;
            public string legacyModel;
            public string nativeModel;
            public string clip;
            public EndfieldAssetPreparation.ClipResult retarget;
            public List<Pose> poses = new List<Pose>();
        }
        sealed class Rest
        {
            public Transform[] transforms;
            public Vector3[] positions;
            public Quaternion[] rotations;
            public Vector3[] scales;
            public Rest(GameObject rig)
            {
                transforms = rig.GetComponentsInChildren<Transform>(true);
                positions = transforms.Select(t => t.localPosition).ToArray();
                rotations = transforms.Select(t => t.localRotation).ToArray();
                scales = transforms.Select(t => t.localScale).ToArray();
            }
            public void Restore()
            {
                for (int i = 0; i < transforms.Length; i++)
                { transforms[i].localPosition = positions[i]; transforms[i].localRotation = rotations[i]; transforms[i].localScale = scales[i]; }
            }
        }

        public static void Run() { RunClip("A_actor_endminf_ui_overview_loop", "RetargetDiagnostics"); }
        public static void RunRelax() { RunClip("A_actor_endminf_ui_relax_sp_02", "RetargetDiagnostics-relax"); }
        public static void RunTeamIdle() { RunClip("A_actor_endminf_uiteam_idle_01", "RetargetDiagnostics-team-idle"); }

        static void RunClip(string clipName, string outputName)
        {
            string output = Path.GetFullPath("TestResults/" + outputName);
            Directory.CreateDirectory(output);
            var rigs = new List<GameObject>();
            var temporary = new List<AnimationClip>();
            var report = new Report
            {
                unity = Application.unityVersion,
                sourceAnimation = "Assets/EndfieldLocal/ENDMINF/Anim/chr_0003_endminf_uimodel.fbx",
                legacyModel = "Assets/EndfieldLocal/ENDMINF/endminf.fbx",
                nativeModel = "Assets/EndfieldLocal/Original/endminf.fbx",
                clip = clipName
            };
            try
            {
                var source = LoadRig(report.sourceAnimation, rigs);
                var legacy = LoadRig(report.legacyModel, rigs);
                var native = LoadRig(report.nativeModel, rigs);
                var sourceRest = new Rest(source); var legacyRest = new Rest(legacy); var nativeRest = new Rest(native);
                report.poses.Add(Capture(source, "source", "prefab-rest", -1));
                report.poses.Add(Capture(legacy, "legacy", "prefab-rest", -1));
                report.poses.Add(Capture(native, "native", "prefab-rest", -1));
                Write(output, report);
                var clip = AssetDatabase.LoadAllAssetsAtPath(report.sourceAnimation).OfType<AnimationClip>()
                    .First(c => c.name == report.clip || c.name.Contains(report.clip));
                var legacyClip = CopyPaths(clip, legacy); temporary.Add(legacyClip);
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/EndfieldLocal/PreparedOriginal/" + report.clip + ".anim");
                foreach (float time in new[] { 0f, .5f, clip.length * .5f })
                {
                    sourceRest.Restore(); legacyRest.Restore(); nativeRest.Restore();
                    clip.SampleAnimation(source, time); legacyClip.SampleAnimation(legacy, time);
                    report.poses.Add(Capture(source, "source", "original-curves", time));
                    report.poses.Add(Capture(legacy, "legacy", "original-curves-path-only", time));
                    if (existing != null)
                    {
                        existing.SampleAnimation(native, time);
                        report.poses.Add(Capture(native, "native", "previous-prepared-clip", time));
                    }
                }
                sourceRest.Restore(); nativeRest.Restore();
                Write(output, report);
                report.retarget = new EndfieldAssetPreparation.ClipResult { name = report.clip, length = clip.length };
                var retarget = EndfieldRestDeltaRetargeter.Bake(clip, source, native, report.clip, report.retarget);
                temporary.Add(retarget);
                foreach (float time in new[] { 0f, .5f, clip.length * .5f })
                {
                    nativeRest.Restore(); retarget.SampleAnimation(native, time);
                    report.poses.Add(Capture(native, "native", "new-rest-delta-clip", time));
                }
                Write(output, report);
                Debug.Log("ZMD_RETARGET_DIAGNOSTICS " + output);
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Write(output, report);
                File.WriteAllText(Path.Combine(output, "failure.txt"), exception.ToString());
                Debug.LogException(exception); EditorApplication.Exit(1);
            }
            finally
            {
                foreach (var clip in temporary) Object.DestroyImmediate(clip);
                foreach (var rig in rigs) Object.DestroyImmediate(rig);
            }
        }

        static GameObject LoadRig(string path, List<GameObject> rigs)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new InvalidOperationException("Missing diagnostic prefab: " + path);
            var rig = Object.Instantiate(prefab);
            foreach (var animator in rig.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            rig.hideFlags = HideFlags.HideAndDontSave; rigs.Add(rig); return rig;
        }

        static AnimationClip CopyPaths(AnimationClip source, GameObject rig)
        {
            var target = new AnimationClip { name = "LegacyPathOnlyDiagnostic", frameRate = source.frameRate };
            var paths = rig.GetComponentsInChildren<Transform>(true).Select(t => AnimationUtility.CalculateTransformPath(t, rig.transform)).ToArray();
            var bindings = new List<EditorCurveBinding>(); var curves = new List<AnimationCurve>();
            foreach (var original in AnimationUtility.GetCurveBindings(source))
            {
                var binding = original;
                string path = EndfieldAssetPreparation.ResolvePath(binding.path, paths);
                if (path == null) continue;
                binding.path = path; bindings.Add(binding); curves.Add(AnimationUtility.GetEditorCurve(source, original));
            }
            AnimationUtility.SetEditorCurves(target, bindings.ToArray(), curves.ToArray()); return target;
        }

        static Pose Capture(GameObject rig, string name, string state, float time)
        {
            var skins = new List<Skin>();
            foreach (var renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = new Mesh();
                try
                {
                    renderer.BakeMesh(mesh);
                    var vertices = mesh.vertices.Select(v => renderer.transform.TransformPoint(v)).ToArray();
                    if (vertices.Length == 0) continue;
                    Vector3 lo = vertices[0], hi = lo;
                    foreach (var v in vertices) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
                    var indices = Enumerable.Range(0, vertices.Length).Where(i => i % Math.Max(vertices.Length / 128, 1) == 0).ToArray();
                    var skin = new Skin { name = renderer.name, vertices = vertices.Length, worldMin = lo, worldMax = hi,
                        sampleIndices = indices, sampleWorldVertices = indices.Select(i => vertices[i]).ToArray() };
                    bool compareDeformation = renderer.name.Contains("_cloth_01_") || renderer.name.Contains("_body_01_");
                    if (compareDeformation) skin.fullWorldVertices = vertices;
                    if (state == "prefab-rest")
                    {
                        var binds = renderer.sharedMesh.bindposes;
                        skin.bonePaths = renderer.bones.Select(b => b == null ? "<null>" : AnimationUtility.CalculateTransformPath(b, rig.transform)).ToArray();
                        skin.bindFrames = binds.Select((b, index) => new BindFrame
                        {
                            bonePath = index < skin.bonePaths.Length ? skin.bonePaths[index] : "<no-bone>",
                            world = Flatten(renderer.transform.localToWorldMatrix * b.inverse)
                        }).ToArray();
                        for (int b = 0; b < binds.Length && b < renderer.bones.Length; b++)
                        {
                            if (renderer.bones[b] == null) continue;
                            var residual = renderer.transform.worldToLocalMatrix * renderer.bones[b].localToWorldMatrix * binds[b];
                            for (int k = 0; k < 16; k++) skin.defaultBindMatrixMaximumError = Mathf.Max(skin.defaultBindMatrixMaximumError,
                                Mathf.Abs(residual[k] - Matrix4x4.identity[k]));
                        }
                        try
                        {
                            var raw = renderer.sharedMesh.vertices;
                            if (raw.Length != vertices.Length) throw new InvalidOperationException("Raw/baked vertex count differs.");
                            for (int v = 0; v < raw.Length; v++) skin.rawDefaultSkinMaximumDelta = Mathf.Max(skin.rawDefaultSkinMaximumDelta,
                                Vector3.Distance(renderer.transform.TransformPoint(raw[v]), vertices[v]));
                            if (compareDeformation) skin.rawWorldVertices = raw.Select(v => renderer.transform.TransformPoint(v)).ToArray();
                            skin.rawDefaultSkinCompared = true;
                        }
                        catch (Exception exception) { skin.rawDefaultSkinNote = exception.Message; }
                    }
                    skins.Add(skin);
                }
                finally { Object.DestroyImmediate(mesh); }
            }
            return new Pose { rig = name, state = state, time = time, skins = skins.ToArray(),
                bones = rig.GetComponentsInChildren<Transform>(true).Select(t => new Bone
                {
                    path = AnimationUtility.CalculateTransformPath(t, rig.transform), localPosition = t.localPosition,
                    localRotation = t.localRotation, localScale = t.localScale,
                    world = Enumerable.Range(0, 16).Select(i => t.localToWorldMatrix[i]).ToArray()
                }).ToArray() };
        }

        static void Write(string output, Report report)
        { File.WriteAllText(Path.Combine(output, "world-pose-diagnostic.json"), JsonUtility.ToJson(report, true)); }
        static float[] Flatten(Matrix4x4 matrix)
        { return Enumerable.Range(0, 16).Select(i => matrix[i]).ToArray(); }
    }
}
