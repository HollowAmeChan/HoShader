using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Captures the exact rig state at rest, direct clip sampling, and Animator playback.</summary>
    public static class EndfieldRigRuntimeProbe
    {
        const string Output = "TestResults/RigDiagnostics/runtime-probe.json";

        [Serializable] public sealed class Sample
        {
            public string character, source, clip, mode;
            public float time, boundsMagnitude, boundsHeight, maxSkinError;
            public string bounds, root, avatar, avatarName;
            public string state, rootBone, headBone;
            public bool hasState;
            public bool avatarValid, avatarHuman, finite;
            public float humanScale;
            public string hipsPath, animatorRootPosition, hipsPosition;
        }

        [Serializable] sealed class Report
        {
            public string utc, unity, error;
            public Sample[] samples = Array.Empty<Sample>();
            public string[] assets = Array.Empty<string>();
            public string[] clipBindingSummary = Array.Empty<string>();
        }

        [MenuItem("HoShader/Endfield Viewer/Probe formal rig runtime playback")]
        public static void RunBatch()
        {
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion };
            try
            {
                var assets = new List<string>();
                foreach (var assetPath in new[] { "Assets/EndfieldLocal/Laevatain/model.fbx", "Assets/EndfieldLocal/Yvonne/model.fbx" })
                {
                    foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                    {
                        if (asset is Avatar || asset is AnimationClip || asset is GameObject)
                            assets.Add(assetPath + " -> " + asset.GetType().Name + ":" + asset.name);
                    }
                }
                report.assets = assets.ToArray();
                Probe(report, "Laevatain", "Assets/EndfieldLocal/Laevatain/model.fbx", "Assets/EndfieldLocal/Laevatain/Laevatain.prefab", "interact_sit_end");
                Probe(report, "Yvonne", "Assets/EndfieldLocal/Yvonne/model.fbx", "Assets/EndfieldLocal/Yvonne/YvonneFormal.prefab", "overview");
            }
            catch (Exception error) { report.error = error.ToString(); }
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            File.WriteAllText(Output, JsonUtility.ToJson(report, true));
            Debug.Log((string.IsNullOrEmpty(report.error) ? "ZMD_RUNTIME_RIG_PROBE_OK" : "ZMD_RUNTIME_RIG_PROBE_REJECTED") + " report=" + Output);
            if (Application.isBatchMode) EditorApplication.Exit(string.IsNullOrEmpty(report.error) ? 0 : 1);
        }

        static void Probe(Report report, string character, string sourcePath, string prefabPath, string clipNeedle)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (source == null || prefab == null) throw new InvalidDataException("Missing rig: " + sourcePath + " / " + prefabPath);
            var searchRoot = sourcePath.Replace("/model.fbx", "/RawMotions");
            var clips = AssetDatabase.FindAssets("t:AnimationClip", new[] { searchRoot })
                .Select(guid => AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(c => c != null && c.name.IndexOf(clipNeedle, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            if (clips.Length == 0) clips = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<AnimationClip>().Where(c => c.name.IndexOf(clipNeedle, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            var sourceInstance = Object.Instantiate(source);
            var formalInstance = Object.Instantiate(prefab);
            var nativeAvatar = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<Avatar>().FirstOrDefault(a => a != null && a.isValid);
            var nativeInstance = nativeAvatar == null ? null : Object.Instantiate(prefab);
            try
            {
                EnableRenderers(sourceInstance);
                EnableRenderers(formalInstance);
                if (nativeInstance != null) EnableRenderers(nativeInstance);
                var sourceAnimator = sourceInstance.GetComponentInChildren<Animator>(true);
                var formalAnimator = formalInstance.GetComponentInChildren<Animator>(true);
                var nativeAnimator = nativeInstance == null ? null : nativeInstance.GetComponentInChildren<Animator>(true);
                if (nativeAnimator != null) { nativeAnimator.avatar = nativeAvatar; nativeAnimator.Rebind(); nativeAnimator.Update(0); }
                Add(report, character, "source", "rest", null, 0, sourceInstance, sourceAnimator);
                Add(report, character, "formal", "rest", null, 0, formalInstance, formalAnimator, sourceInstance);
                foreach (var clip in clips.Take(3))
                {
                    var bindings = AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Transform)).ToArray();
                    var sourcePaths = new HashSet<string>(sourceInstance.GetComponentsInChildren<Transform>(true).Select(t => AnimationUtility.CalculateTransformPath(t, sourceInstance.transform)), StringComparer.Ordinal);
                    var missing = bindings.Select(b => b.path).Where(p => !sourcePaths.Contains(p)).Distinct(StringComparer.Ordinal).Take(12).ToArray();
                    report.clipBindingSummary = report.clipBindingSummary.Concat(new[] { character + "/" + clip.name + ": transformBindings=" + bindings.Length + ", missing=" + missing.Length + ", first=" + string.Join("|", bindings.Take(6).Select(b => b.path + "/" + b.propertyName)) + ", missingPaths=" + string.Join("|", missing) }).ToArray();
                    foreach (var time in new[] { 0f, clip.length * .5f, Mathf.Max(0, clip.length - .001f) })
                    {
                        clip.SampleAnimation(sourceInstance, time);
                        Add(report, character, "source", "SampleAnimation", clip.name, time, sourceInstance, sourceAnimator);
                        clip.SampleAnimation(formalInstance, time);
                        Add(report, character, "formal", "SampleAnimation", clip.name, time, formalInstance, formalAnimator, sourceInstance);
                        formalAnimator.Rebind(); formalAnimator.Update(0);
                        formalAnimator.Play(clip.name, 0, clip.length <= 0 ? 0 : time / clip.length);
                        formalAnimator.Update(0.0001f);
                        Add(report, character, "formal", "Animator", clip.name, time, formalInstance, formalAnimator, sourceInstance);
                        if (nativeAnimator != null)
                        {
                            nativeAnimator.Rebind(); nativeAnimator.Update(0);
                            nativeAnimator.Play(clip.name, 0, clip.length <= 0 ? 0 : time / clip.length);
                            nativeAnimator.Update(0.0001f);
                            Add(report, character, "formal-native-avatar", "Animator", clip.name, time, nativeInstance, nativeAnimator, sourceInstance);
                        }
                    }
                }
            }
            finally { Object.DestroyImmediate(sourceInstance); Object.DestroyImmediate(formalInstance); if (nativeInstance != null) Object.DestroyImmediate(nativeInstance); }
        }

        static void Add(Report report, string character, string source, string mode, string clip, float time, GameObject root, Animator animator, GameObject reference = null)
        {
            var bounds = new Bounds(root.transform.position, Vector3.zero);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)) bounds.Encapsulate(renderer.bounds);
            // Authored FBX rest poses are not identity matrices. Compare the
            // formal instance with the source at the same sampled time.
            float skinError = reference == null ? 0 : ComparePose(root, reference);
            var avatar = animator == null ? null : animator.avatar;
            var rootPath = animator == null ? "" : AnimationUtility.CalculateTransformPath(animator.transform, root.transform);
            var hips = animator == null || !animator.isHuman ? null : animator.GetBoneTransform(HumanBodyBones.Hips);
            var state = animator == null ? "" : animator.GetCurrentAnimatorStateInfo(0).shortNameHash.ToString();
            var hasState = animator != null && !string.IsNullOrEmpty(clip) && animator.HasState(0, Animator.StringToHash("Base Layer." + clip));
            var rootBone = root.transform.Find("Root/Bip001/Bip001_Pelvis");
            var headBone = root.transform.Find("Root/Bip001/Bip001_Pelvis/Bip001_Spine/Bip001_Spine1/Bip001_Spine2/Bip001_Neck/Bip001_Head");
            var finite = IsFinite(bounds.center) && IsFinite(bounds.size) && !float.IsNaN(skinError) && !float.IsInfinity(skinError);
            report.samples = report.samples.Concat(new[] { new Sample {
                character = character, source = source, mode = mode, clip = clip ?? "", time = time,
                bounds = bounds.ToString(), boundsMagnitude = bounds.size.magnitude, boundsHeight = bounds.size.y,
                maxSkinError = skinError, root = rootPath, avatar = avatar == null ? "<null>" : avatar.name,
                avatarName = avatar == null ? "" : avatar.name, avatarValid = avatar != null && avatar.isValid,
                avatarHuman = avatar != null && avatar.isHuman, humanScale = animator == null ? 0 : animator.humanScale,
                hipsPath = hips == null ? "" : AnimationUtility.CalculateTransformPath(hips, root.transform),
                animatorRootPosition = animator == null ? "" : animator.transform.localPosition.ToString("R"),
                hipsPosition = hips == null ? "" : hips.localPosition.ToString("R"), finite = finite,
                state = state, hasState = hasState,
                rootBone = rootBone == null ? "" : rootBone.localPosition.ToString("R"),
                headBone = headBone == null ? "" : headBone.localPosition.ToString("R")
            }}).ToArray();
        }

        static bool IsFinite(Vector3 value) => IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        static void EnableRenderers(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
        }

        static float ComparePose(GameObject actual, GameObject reference)
        {
            var referenceTransforms = reference.GetComponentsInChildren<Transform>(true)
                .ToDictionary(t => AnimationUtility.CalculateTransformPath(t, reference.transform), StringComparer.Ordinal);
            float error = 0;
            foreach (var transform in actual.GetComponentsInChildren<Transform>(true))
            {
                string path = AnimationUtility.CalculateTransformPath(transform, actual.transform);
                if (!referenceTransforms.TryGetValue(path, out var other)) { error = Mathf.Max(error, 1); continue; }
                error = Mathf.Max(error, Vector3.Distance(transform.localPosition, other.localPosition));
                error = Mathf.Max(error, Quaternion.Angle(transform.localRotation, other.localRotation) / 180f);
                error = Mathf.Max(error, Vector3.Distance(transform.localScale, other.localScale));
            }
            return error;
        }
    }
}
