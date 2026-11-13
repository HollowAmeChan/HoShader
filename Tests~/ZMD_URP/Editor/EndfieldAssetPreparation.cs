using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    /// <summary>Local-only preparation of the user's ENDMINF FBXs. Never ships game assets in the UPM.</summary>
    public static class EndfieldAssetPreparation
    {
        public sealed class PreparedAssets
        {
            public GameObject model;
            public AnimationClip[] clips;
            public AnimationClip overview;
            public string reportPath;
        }

        [Serializable] public sealed class BindingResult
        {
            public string source;
            public string target;
            public string property;
            public string type;
        }

        [Serializable] public sealed class ClipResult
        {
            public string name;
            public float length;
            public int sourceCurves;
            public int matchedCurves;
            public int changedPaths;
            public List<BindingResult> missing = new List<BindingResult>();
            public List<BindingResult> remapped = new List<BindingResult>();
            public float maximumBoneTravel;
            public string mostAnimatedBone;
            public float maximumMeshVertexTravel;
        }

        [Serializable] public sealed class PreparationReport
        {
            public string schema = "zmd-endminf-unity-preparation-v1";
            public string unity;
            public string model;
            public string animation;
            public int transforms;
            public int skinnedRenderers;
            public int vertices;
            public int sourceClipCount;
            public List<ClipResult> clips = new List<ClipResult>();
        }

        public static PreparedAssets Prepare(
            string sourceRoot = "Assets/EndfieldLocal/ENDMINF",
            string destination = "Assets/EndfieldLocal/Prepared",
            string reportPath = null)
        {
            string modelPath = sourceRoot + "/endminf.fbx";
            string animationPath = sourceRoot + "/Anim/chr_0003_endminf_uimodel.fbx";
            Directory.CreateDirectory(destination);
            AssetDatabase.Refresh();
            var modelImporter = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            var animationImporter = AssetImporter.GetAtPath(animationPath) as ModelImporter;
            if (modelImporter == null || animationImporter == null)
                throw new InvalidOperationException("Both supplied ENDMINF FBX files must be imported first.");

            modelImporter.animationType = ModelImporterAnimationType.Generic;
            modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            modelImporter.importAnimation = false;
            modelImporter.optimizeGameObjects = false;
            modelImporter.isReadable = true;
            modelImporter.SaveAndReimport();

            animationImporter.animationType = ModelImporterAnimationType.Generic;
            animationImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            animationImporter.importAnimation = true;
            animationImporter.optimizeGameObjects = false;
            // Source .meta repeats the longest take's end frame for many shorter takes.
            // Use FBX take ranges rather than importing long frozen tails.
            var takes = animationImporter.defaultClipAnimations;
            foreach (var take in takes)
            {
                take.loopTime = take.name.IndexOf("loop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                take.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0;
                take.keepOriginalOrientation = true;
                take.keepOriginalPositionXZ = true;
                take.keepOriginalPositionY = true;
            }
            animationImporter.clipAnimations = takes;
            animationImporter.SaveAndReimport();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var instance = UnityEngine.Object.Instantiate(model);
            instance.name = "ENDMINF_AnimationValidation";
            var animator = instance.GetComponent<Animator>();
            if (animator != null) animator.enabled = false;
            try
            {
                var transforms = instance.GetComponentsInChildren<Transform>(true);
                var paths = transforms.ToDictionary(t => AnimationUtility.CalculateTransformPath(t, instance.transform));
                var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var report = new PreparationReport
                {
                    unity = Application.unityVersion,
                    model = modelPath,
                    animation = animationPath,
                    transforms = transforms.Length,
                    skinnedRenderers = renderers.Length,
                    vertices = renderers.Sum(r => r.sharedMesh != null ? r.sharedMesh.vertexCount : 0)
                };
                var sources = AssetDatabase.LoadAllAssetsAtPath(animationPath).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
                report.sourceClipCount = sources.Length;
                var prepared = new List<AnimationClip>();
                // Three complete original motions are enough for a material preview.
                // Additive layers are deliberately excluded from standalone playback.
                string[] preferred = { "A_actor_endminf_ui_overview_loop", "A_actor_endminf_ui_relax_sp_02", "A_actor_endminf_uiteam_idle_01" };
                foreach (string wanted in preferred)
                {
                    var source = sources.FirstOrDefault(c => c.name == wanted) ??
                                 sources.FirstOrDefault(c => c.name.Contains(wanted));
                    if (source == null) throw new InvalidOperationException("Missing original motion: " + wanted);
                    var result = new ClipResult { name = wanted, length = source.length };
                    var target = new AnimationClip { name = wanted, frameRate = source.frameRate, legacy = false };
                    var bindings = AnimationUtility.GetCurveBindings(source);
                    result.sourceCurves = bindings.Length;
                    foreach (var sourceBinding in bindings)
                    {
                        var binding = sourceBinding;
                        string mapped = ResolvePath(binding.path, paths.Keys);
                        if (mapped == null)
                        {
                            result.missing.Add(new BindingResult { source = binding.path, property = binding.propertyName, type = binding.type.Name });
                            continue;
                        }
                        if (mapped != binding.path)
                        {
                            result.changedPaths++;
                            result.remapped.Add(new BindingResult { source = binding.path, target = mapped, property = binding.propertyName, type = binding.type.Name });
                        }
                        binding.path = mapped;
                        AnimationUtility.SetEditorCurve(target, binding, AnimationUtility.GetEditorCurve(source, sourceBinding));
                        result.matchedCurves++;
                    }
                    foreach (var sourceBinding in AnimationUtility.GetObjectReferenceCurveBindings(source))
                    {
                        var binding = sourceBinding;
                        string mapped = ResolvePath(binding.path, paths.Keys);
                        if (mapped == null) continue;
                        binding.path = mapped;
                        AnimationUtility.SetObjectReferenceCurve(target, binding, AnimationUtility.GetObjectReferenceCurve(source, sourceBinding));
                    }
                    var settings = AnimationUtility.GetAnimationClipSettings(source);
                    settings.loopTime = wanted.Contains("loop") || wanted.Contains("idle");
                    AnimationUtility.SetAnimationClipSettings(target, settings);
                    target.EnsureQuaternionContinuity();
                    string clipPath = destination + "/" + wanted + ".anim";
                    var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    if (existing != null)
                    {
                        EditorUtility.CopySerialized(target, existing);
                        UnityEngine.Object.DestroyImmediate(target);
                        target = existing;
                        EditorUtility.SetDirty(target);
                    }
                    else AssetDatabase.CreateAsset(target, clipPath);
                    ValidateMotion(instance, target, transforms, renderers, result);
                    if (result.maximumBoneTravel < .00001f || result.maximumMeshVertexTravel < .00001f)
                        throw new InvalidOperationException("Original motion produced no visible deformation: " + wanted + "; bone=" + result.maximumBoneTravel + "; vertex=" + result.maximumMeshVertexTravel);
                    prepared.Add(target);
                    report.clips.Add(result);
                }
                AssetDatabase.SaveAssets();
                if (reportPath == null) reportPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Reports/endminf_unity_preparation.json"));
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
                Debug.Log("ZMD_ASSET_PREPARATION " + reportPath + ": " + prepared.Count + " real clips validated.");
                return new PreparedAssets { model = model, clips = prepared.ToArray(), overview = prepared[0], reportPath = reportPath };
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }

        static string ResolvePath(string source, IEnumerable<string> candidates)
        {
            string[] paths = candidates as string[] ?? candidates.ToArray();
            if (paths.Contains(source)) return source;
            if (string.IsNullOrEmpty(source)) return "";
            // Prefer the longest unique hierarchy suffix, never a guessed character rig.
            string[] segments = source.Split('/');
            for (int skip = 0; skip < segments.Length; ++skip)
            {
                string suffix = string.Join("/", segments.Skip(skip));
                string[] matches = paths.Where(p => p == suffix || p.EndsWith("/" + suffix, StringComparison.Ordinal)).ToArray();
                if (matches.Length == 1) return matches[0];
            }
            return null;
        }

        static void ValidateMotion(GameObject instance, AnimationClip clip, Transform[] transforms,
                                   SkinnedMeshRenderer[] renderers, ClipResult result)
        {
            // Sample a complete cycle at distributed times and measure actual skinned geometry,
            // so animation success cannot be inferred from clip count or non-empty curves alone.
            var positions = transforms.Select(t => t.localPosition).ToArray();
            var rotations = transforms.Select(t => t.localRotation).ToArray();
            var scales = transforms.Select(t => t.localScale).ToArray();
            var firstPositions = new Vector3[transforms.Length];
            var meshes = renderers.Select(r => new Mesh()).ToArray();
            Vector3[][] firstVertices = null;
            try
            {
                for (int sample = 0; sample < 7; ++sample)
                {
                    for (int i = 0; i < transforms.Length; ++i)
                    {
                        transforms[i].localPosition = positions[i];
                        transforms[i].localRotation = rotations[i];
                        transforms[i].localScale = scales[i];
                    }
                    clip.SampleAnimation(instance, clip.length * sample / 7f);
                    if (sample == 0)
                    {
                        for (int i = 0; i < transforms.Length; ++i) firstPositions[i] = transforms[i].position;
                        firstVertices = new Vector3[renderers.Length][];
                    }
                    else for (int i = 0; i < transforms.Length; ++i)
                    {
                        float travel = Vector3.Distance(firstPositions[i], transforms[i].position);
                        if (travel > result.maximumBoneTravel)
                        {
                            result.maximumBoneTravel = travel;
                            result.mostAnimatedBone = transforms[i].name;
                        }
                    }
                    for (int r = 0; r < renderers.Length; ++r)
                    {
                        renderers[r].BakeMesh(meshes[r]);
                        var vertices = meshes[r].vertices;
                        if (sample == 0) firstVertices[r] = vertices;
                        else for (int v = 0; v < vertices.Length; ++v)
                            result.maximumMeshVertexTravel = Mathf.Max(result.maximumMeshVertexTravel,
                                Vector3.Distance(vertices[v], firstVertices[r][v]));
                    }
                }
            }
            finally
            {
                for (int i = 0; i < transforms.Length; ++i)
                {
                    transforms[i].localPosition = positions[i];
                    transforms[i].localRotation = rotations[i];
                    transforms[i].localScale = scales[i];
                }
                foreach (var mesh in meshes) UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        public static void RunProbe()
        {
            Prepare(reportPath: Path.GetFullPath(Path.Combine(Application.dataPath, "../../Reports/endminf_unity_probe.json")));
        }
    }
}
