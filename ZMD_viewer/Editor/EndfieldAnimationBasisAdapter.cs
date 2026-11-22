using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Adapts source-space TRS curves to the axis basis of imported actor meshes.</summary>
    public static class EndfieldAnimationBasisAdapter
    {
        [Serializable] sealed class NativeRestPose
        {
            public string schema, characterId;
            public NativeRestNode[] nodes;
        }

        [Serializable] sealed class NativeRestNode
        {
            public string path;
            public float[] position, rotation, scale;
        }

        public static AnimationClip Convert(AnimationClip source)
            => ConvertWithRest(source, null, null, null);

        public static AnimationClip ConvertWithRest(AnimationClip source, TextAsset nativeRestPose,
            string expectedCharacterId, GameObject actor)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var curvesByKey = new Dictionary<string, (EditorCurveBinding binding, AnimationCurve curve)>(StringComparer.Ordinal);
            var bindings = AnimationUtility.GetCurveBindings(source);
            foreach (EditorCurveBinding binding in bindings)
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(source, binding);
                if (curve == null) throw new InvalidOperationException("Animation curve is empty: " + binding.path + "/" + binding.propertyName);
                AnimationCurve converted = binding.type == typeof(Transform) && ComponentSign(binding.propertyName) < 0f
                    ? NegateCurve(curve) : curve;
                curvesByKey[Key(binding)] = (binding, converted);
            }

            if (nativeRestPose != null)
            {
                if (actor == null) throw new ArgumentNullException(nameof(actor));
                NativeRestPose restPose = JsonUtility.FromJson<NativeRestPose>(nativeRestPose.text);
                if (restPose == null || restPose.schema != "zmd-animation-rest-pose-v1"
                    || restPose.characterId != expectedCharacterId || restPose.nodes == null)
                    throw new InvalidDataException("The native animation rest-pose sidecar has the wrong schema or character identity.");
                var actorPaths = actor.GetComponentsInChildren<Transform>(true)
                    .ToDictionary(transform => AnimationUtility.CalculateTransformPath(transform, actor.transform), StringComparer.Ordinal);
                var paths = new HashSet<string>(StringComparer.Ordinal);
                foreach (NativeRestNode node in restPose.nodes)
                {
                    if (node == null || node.path == null || !paths.Add(node.path)
                        || node.position == null || node.position.Length != 3
                        || node.rotation == null || node.rotation.Length != 4
                        || node.scale == null || node.scale.Length != 3)
                        throw new InvalidDataException("The native animation rest-pose sidecar contains an invalid or duplicate node.");
                    if (!actorPaths.TryGetValue(node.path, out Transform target)) continue;

                    bool hasPositionTrack = HasTransformChannel(curvesByKey, node.path, "m_LocalPosition.");
                    bool hasRotationTrack = HasTransformChannel(curvesByKey, node.path, "m_LocalRotation.");
                    bool hasScaleTrack = HasTransformChannel(curvesByKey, node.path, "m_LocalScale.");
                    var sourcePosition = new Vector3(-node.position[0], node.position[1], -node.position[2]);
                    bool preservePositionGroup = hasPositionTrack
                        || (sourcePosition - target.localPosition).sqrMagnitude > 0.000000000001f;
                    var sourceScale = new Vector3(node.scale[0], node.scale[1], node.scale[2]);
                    bool preserveScaleGroup = hasScaleTrack
                        || (sourceScale - target.localScale).sqrMagnitude > 0.000000000001f;

                    AddRestCurveIfNeeded(curvesByKey, node.path, "m_LocalPosition.x", sourcePosition.x, target.localPosition.x, source.length, preservePositionGroup);
                    AddRestCurveIfNeeded(curvesByKey, node.path, "m_LocalPosition.y", sourcePosition.y, target.localPosition.y, source.length, preservePositionGroup);
                    AddRestCurveIfNeeded(curvesByKey, node.path, "m_LocalPosition.z", sourcePosition.z, target.localPosition.z, source.length, preservePositionGroup);

                    var sourceRotation = new Quaternion(-node.rotation[0], node.rotation[1], -node.rotation[2], node.rotation[3]);
                    bool preserveRotationGroup = hasRotationTrack || Quaternion.Angle(sourceRotation, target.localRotation) > .01f;
                    if (preserveRotationGroup)
                    {
                        AddRestCurveIfNeeded(curvesByKey, node.path, "m_LocalRotation.x", sourceRotation.x, target.localRotation.x, source.length, true);
                        AddRestCurveIfNeeded(curvesByKey, node.path, "m_LocalRotation.y", sourceRotation.y, target.localRotation.y, source.length, true);
                        AddRestCurveIfNeeded(curvesByKey, node.path, "m_LocalRotation.z", sourceRotation.z, target.localRotation.z, source.length, true);
                        AddRestCurveIfNeeded(curvesByKey, node.path, "m_LocalRotation.w", sourceRotation.w, target.localRotation.w, source.length, true);
                    }

                    AddRestCurveIfNeeded(curvesByKey, node.path, "m_LocalScale.x", sourceScale.x, target.localScale.x, source.length, preserveScaleGroup);
                    AddRestCurveIfNeeded(curvesByKey, node.path, "m_LocalScale.y", sourceScale.y, target.localScale.y, source.length, preserveScaleGroup);
                    AddRestCurveIfNeeded(curvesByKey, node.path, "m_LocalScale.z", sourceScale.z, target.localScale.z, source.length, preserveScaleGroup);
                }
            }

            var result = new AnimationClip { name = source.name + "_UnityBasis", frameRate = source.frameRate, wrapMode = source.wrapMode };
            var ordered = new List<(EditorCurveBinding binding, AnimationCurve curve)>(curvesByKey.Values);
            ordered.Sort((a, b) => string.CompareOrdinal(Key(a.binding), Key(b.binding)));
            var resultBindings = new EditorCurveBinding[ordered.Count];
            var resultCurves = new AnimationCurve[ordered.Count];
            for (int index = 0; index < ordered.Count; index++)
            {
                resultBindings[index] = ordered[index].binding;
                resultCurves[index] = ordered[index].curve;
            }
            AnimationUtility.SetEditorCurves(result, resultBindings, resultCurves);
            AnimationUtility.SetAnimationClipSettings(result, AnimationUtility.GetAnimationClipSettings(source));

            EditorCurveBinding[] objectBindings = AnimationUtility.GetObjectReferenceCurveBindings(source);
            foreach (EditorCurveBinding binding in objectBindings)
                AnimationUtility.SetObjectReferenceCurve(result, binding, AnimationUtility.GetObjectReferenceCurve(source, binding));
            AnimationUtility.SetAnimationEvents(result, AnimationUtility.GetAnimationEvents(source));
            return result;
        }

        public static AnimationClip PublishWithRest(AnimationClip source, string path, TextAsset nativeRestPose,
            string expectedCharacterId, GameObject actor)
        {
            if (nativeRestPose == null) throw new ArgumentNullException(nameof(nativeRestPose));
            if (string.Equals(AssetDatabase.GetAssetPath(source), path, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The converted motion must have a separate asset path.", nameof(path));

            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            AnimationClip converted = ConvertWithRest(source, nativeRestPose, expectedCharacterId, actor);
            if (existing == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                AssetDatabase.CreateAsset(converted, path);
                return converted;
            }

            try
            {
                EditorUtility.CopySerialized(converted, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(converted);
            }
        }

        public static AnimationClip Publish(AnimationClip source, string path)
        {
            if (string.Equals(AssetDatabase.GetAssetPath(source), path, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The converted motion must have a separate asset path.", nameof(path));

            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            AnimationClip converted = Convert(source);
            if (existing == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                AssetDatabase.CreateAsset(converted, path);
                return converted;
            }

            try
            {
                EditorUtility.CopySerialized(converted, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(converted);
            }
        }

        static float ComponentSign(string property)
        {
            if (property == "m_LocalPosition.x" || property == "m_LocalPosition.z"
                || property == "m_LocalRotation.x" || property == "m_LocalRotation.z") return -1f;
            if (property == "m_LocalPosition.y" || property.StartsWith("m_LocalRotation.", StringComparison.Ordinal)
                || property.StartsWith("m_LocalScale.", StringComparison.Ordinal)) return 1f;
            throw new InvalidOperationException("Unsupported animated Transform property: " + property);
        }

        static AnimationCurve NegateCurve(AnimationCurve source)
        {
            Keyframe[] keys = source.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                Keyframe key = keys[i];
                key.value = -key.value;
                // Infinity encodes a stepped tangent, so only negate finite slopes.
                if (!float.IsInfinity(key.inTangent)) key.inTangent = -key.inTangent;
                if (!float.IsInfinity(key.outTangent)) key.outTangent = -key.outTangent;
                keys[i] = key;
            }
            return new AnimationCurve(keys) { preWrapMode = source.preWrapMode, postWrapMode = source.postWrapMode };
        }

        static bool HasTransformChannel(
            Dictionary<string, (EditorCurveBinding binding, AnimationCurve curve)> curves, string path, string prefix)
            => curves.Values.Any(item => item.binding.type == typeof(Transform) && item.binding.path == path
                && item.binding.propertyName.StartsWith(prefix, StringComparison.Ordinal));

        static void AddRestCurveIfNeeded(Dictionary<string, (EditorCurveBinding binding, AnimationCurve curve)> curves,
            string path, string property, float value, float targetValue, float length, bool preserveGroup)
        {
            if (!preserveGroup && Mathf.Abs(value - targetValue) <= 0.000001f) return;
            var binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), property);
            string key = Key(binding);
            if (!curves.ContainsKey(key))
                curves.Add(key, (binding, new AnimationCurve(new Keyframe(0f, value), new Keyframe(length, value))));
        }

        static string Key(EditorCurveBinding binding) => binding.path + "\n" + binding.type.FullName + "\n" + binding.propertyName;
    }
}
