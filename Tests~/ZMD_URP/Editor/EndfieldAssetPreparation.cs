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
            public string retargetMethod;
            public int retargetedTransforms;
            public int bakedTransformCurves;
            public int retargetSampleCount;
            public float maximumLocalTRSReconstructionError;
            public float maximumBoneWorldPositionError;
            public float maximumBoneWorldMatrixError;
            public float maximumAnimatedBoundsWidth;
            public float maximumAnimatedBoundsHeight;
            public float maximumAnimatedBoundsDepth;
            public int unmappedSourceTransformCurves;
            public List<string> unmappedTargetDeformBones = new List<string>();
            public string unmappedTargetDeformPolicy;
            public List<string> unmappedTargetDeformAncestors = new List<string>();
            public Vector3 sourceRestHeadWorldPosition;
            public Vector3 targetRestHeadWorldPosition;
            public float sourceRestPelvisToHeadMeters;
            public float targetRestPelvisToHeadMeters;
            public int bakedClipValidationSamples;
            public float maximumBakedClipBonePositionError;
            public float maximumBakedClipBoneMatrixError;
            public string worldBasisAnchors;
            public float[] sourceToTargetWorldMatrix;
            public int worldBasisValidationBones;
            public float worldBasisRestPositionRms;
            public float worldBasisRestPositionMaximum;
            public List<BindingResult> auditedBoneAliases = new List<BindingResult>();
            public string sourceReferencePosePolicy;
            public int sourceBindingReferenceBones;
            public float sourceBindingSharedMatrixMaximumConflict;
            public float sourceDefaultToBindingMaximumMatrixDifference;
            public float sourceDefaultToBindingMaximumPositionDifference;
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
            public float restSkinMaximumVertexDelta;
            public string restSkinWorstRenderer;
            public List<ClipResult> clips = new List<ClipResult>();
        }

        public static PreparedAssets Prepare(
            string sourceRoot = "Assets/EndfieldLocal/ENDMINF",
            string destination = "Assets/EndfieldLocal/Prepared",
            string reportPath = null,
            string modelPathOverride = null)
        {
            string modelPath = modelPathOverride ?? sourceRoot + "/endminf.fbx";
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
            if (modelPathOverride != null)
            {
                // The corrected exporter declares its Unity metre coordinates
                // as metres. Bake the FBX axis transform so root animation
                // cannot overwrite a conversion at the imported model root.
                modelImporter.useFileScale = true;
                modelImporter.bakeAxisConversion = true;
            }
            modelImporter.SaveAndReimport();

            animationImporter.animationType = ModelImporterAnimationType.Generic;
            animationImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            animationImporter.importAnimation = true;
            animationImporter.optimizeGameObjects = false;
            // This supplied animation FBX incorrectly declares centimetres:
            // its bind-node positions become 100x too small when that file
            // scale is applied. Its supplied .meta disables file scaling;
            // preserve that measured metre-space contract explicitly.
            animationImporter.useFileScale = false;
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
            GameObject sourceRig = null;
            try
            {
                if (modelPathOverride != null)
                {
                    var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(animationPath);
                    if (sourcePrefab == null) throw new InvalidOperationException("Animation FBX has no source hierarchy: " + animationPath);
                    sourceRig = UnityEngine.Object.Instantiate(sourcePrefab);
                    sourceRig.name = "ENDMINF_SourceMotionSampling";
                    sourceRig.hideFlags = HideFlags.HideAndDontSave;
                    foreach (var sourceAnimator in sourceRig.GetComponentsInChildren<Animator>(true)) sourceAnimator.enabled = false;
                }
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
                if (modelPathOverride != null)
                {
                    ValidateRestSkin(renderers, report);
                    if (report.restSkinMaximumVertexDelta > .02f)
                        throw new InvalidOperationException("Original FBX rest skin differs from its mesh by "
                            + report.restSkinMaximumVertexDelta + " m at " + report.restSkinWorstRenderer
                            + ". Export/bind-pose verification is required before preview acceptance.");
                }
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
                    var target = sourceRig != null
                        ? EndfieldRestDeltaRetargeter.Bake(source, sourceRig, instance, wanted, result)
                        : new AnimationClip { name = wanted, frameRate = source.frameRate, legacy = false };
                    var bindings = AnimationUtility.GetCurveBindings(source);
                    result.sourceCurves = bindings.Length;
                    foreach (var sourceBinding in bindings)
                    {
                        var binding = sourceBinding;
                        string mapped = sourceRig != null ? EndfieldRestDeltaRetargeter.ResolveNativePath(binding.path, paths.Keys)
                            : ResolvePath(binding.path, paths.Keys);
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
                        // Native and legacy FBXs do not share local rest frames or
                        // unit scales. The native branch bakes their world-space
                        // rest delta instead of copying absolute Transform values.
                        if (sourceRig == null || sourceBinding.type != typeof(Transform))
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
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
                if (sourceRig != null) UnityEngine.Object.DestroyImmediate(sourceRig);
            }
        }

        internal static string ResolvePath(string source, IEnumerable<string> candidates)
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

        static void ValidateRestSkin(SkinnedMeshRenderer[] renderers, PreparationReport report)
        {
            foreach (var renderer in renderers)
            {
                var baked = new Mesh();
                try
                {
                    renderer.BakeMesh(baked);
                    var source = renderer.sharedMesh.vertices; var result = baked.vertices;
                    if (source.Length != result.Length) throw new InvalidOperationException("Rest skin vertex count changed: " + renderer.name);
                    for (int i=0;i<source.Length;i++)
                    {
                        float error=renderer.transform.TransformVector(result[i]-source[i]).magnitude;
                        if (float.IsNaN(error)||float.IsInfinity(error)) throw new InvalidOperationException("Nonfinite rest skin: " + renderer.name);
                        if (error>report.restSkinMaximumVertexDelta)
                        {report.restSkinMaximumVertexDelta=error;report.restSkinWorstRenderer=renderer.name;}
                    }
                }
                finally {UnityEngine.Object.DestroyImmediate(baked);}
            }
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
                    var characterBounds = new Bounds(); bool hasCharacterPoint = false;
                    for (int r = 0; r < renderers.Length; ++r)
                    {
                        renderers[r].BakeMesh(meshes[r]);
                        var vertices = meshes[r].vertices;
                        foreach (var vertex in vertices)
                        {
                            Vector3 world = renderers[r].transform.TransformPoint(vertex);
                            if (!hasCharacterPoint) { characterBounds = new Bounds(world, Vector3.zero); hasCharacterPoint = true; }
                            else characterBounds.Encapsulate(world);
                        }
                        if (sample == 0) firstVertices[r] = vertices;
                        else for (int v = 0; v < vertices.Length; ++v)
                            result.maximumMeshVertexTravel = Mathf.Max(result.maximumMeshVertexTravel,
                                Vector3.Distance(vertices[v], firstVertices[r][v]));
                    }
                    if (hasCharacterPoint)
                    {
                        result.maximumAnimatedBoundsWidth = Mathf.Max(result.maximumAnimatedBoundsWidth, characterBounds.size.x);
                        result.maximumAnimatedBoundsHeight = Mathf.Max(result.maximumAnimatedBoundsHeight, characterBounds.size.y);
                        result.maximumAnimatedBoundsDepth = Mathf.Max(result.maximumAnimatedBoundsDepth, characterBounds.size.z);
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
