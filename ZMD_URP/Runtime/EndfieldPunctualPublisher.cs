using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Publishes decoded source punctual inputs. This is not the native tiled
    /// LightDataBuffer: shadow/cache indices, cookies and cluster masks are not invented.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class EndfieldPunctualPublisher : MonoBehaviour
    {
        public const int MaximumLights = 32;
        public enum Kind { Spot, Point }
        public enum NprKind { Default, Ramp, Spec, Rim, Fog }
        public enum FollowMode { Static, FixedWorldOffset, ParentWithoutScale }
        public enum OrderMode { SourcePriorityDistance, CapturedSequenceAdapter }

        [Serializable]
        public sealed class Entry
        {
            public string sourceId;
            public bool enabled = true;
            public Kind kind;
            public NprKind nprKind;
            public int priority;
            [Tooltip("VisibleLight.finalColor RGB after native distance fade and flicker. Already linear; never converted again.")]
            public Vector3 publishedRGB;
            public float range = 1;
            public float falloffExponent = -1;
            public float specularMultiplier = 1;
            public Vector4 npr;
            public bool characterOnly = true;
            [Min(0), Tooltip("Source tube length for a point-type light. Zero selects its point attenuation path.")]
            public float tubeLength;
            public float cosineOuter;
            public float inverseCosineGap = 1;
            [Tooltip("Explicit captured hard-cone input only. Retains original +Infinity when the source inner and outer cosine are equal; never substitutes a finite approximation.")]
            public bool permitCapturedInfiniteSpotGap;
            public bool requiresShadow;
            [Tooltip("Stable slice of the explicitly bound current-camera, final punctual visibility texture array.")]
            public int shadowVisibilitySlice;
            public FollowMode follow;
            public Vector3 authoredSourcePosition;
            public Vector3 authoredSourceForward = Vector3.forward;
            public Transform followedReference;
            public Matrix4x4 nativeToReference = Matrix4x4.identity;
            public Vector3 positionOffset;
            public Quaternion parentRotationOffset = Quaternion.identity;
        }

        public Entry[] lights = Array.Empty<Entry>();
        public Renderer[] targetRenderers;
        [Tooltip("Rigid source coordinates to preview world. Source scene-origin rebasing must be consistent for actor, lights and camera.")]
        public Matrix4x4 sourceToWorld = Matrix4x4.identity;
        [TextArea] public string sourceEvidence;
        [TextArea] public string orderEvidence;
        [Tooltip("Default uses the recovered live sort. CapturedSequenceAdapter preserves an explicitly recorded frame order without claiming source priorities or live cluster culling.")]
        public OrderMode orderMode;
        [Tooltip("Enable only for the independently recovered priority-descending, camera-distance-ascending source sort algorithm.")]
        public bool verifiedPriorityDistanceSort;
        [Tooltip("Explicit study override: retain source Rim lights with visibility=1 while cast-shadow producers are deferred. Default off. Does not supply Hair's required depth or claim original shadow parity.")]
        public bool disableRimShadowOcclusionForPreview;
        public string LastPublicationStatus { get; private set; }
        public int LastPublishedCount { get; private set; }
        public int LastShadowDependentCount { get; private set; }
        public int LastPreviewUnshadowedRimCount { get; private set; }

        static readonly int StateId = Shader.PropertyToID("_EndfieldPunctualState");
        static readonly int RecordsId = Shader.PropertyToID("_EndfieldPunctualRecords");
        static readonly int MetadataId = Shader.PropertyToID("_EndfieldPunctualMetadata");
        readonly Vector4[] records = new Vector4[MaximumLights * 8];
        readonly Vector4[] metadata = new Vector4[MaximumLights];
        readonly List<Resolved> sorted = new List<Resolved>();
        readonly HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<Renderer> previous = new HashSet<Renderer>();
        readonly HashSet<Renderer> current = new HashSet<Renderer>();
        MaterialPropertyBlock block;

        struct Resolved
        {
            public Entry entry;
            public Vector3 position, forward;
            public float squaredCameraDistance;
            public int identityIndex;
        }
        /// <summary>The same resolved source geometry and stable slice used by
        /// Apply. Shadow producers must not infer positions from Unity Lights.</summary>
        public struct ShadowLight
        {
            public string sourceId;
            public Kind kind;
            public NprKind nprKind;
            public Vector3 position, forward;
            public float range, cosineOuter;
            public int slice;
        }

        public bool TryGetShadowLights(Camera camera, out ShadowLight[] result, out string reason)
        {
            result = Array.Empty<ShadowLight>();
            if (!isActiveAndEnabled) { reason = "Punctual publisher is disabled."; return false; }
            if (!Resolve(camera, out reason)) return false;
            var lightsToShadow = new List<ShadowLight>();
            var slices = new HashSet<int>();
            foreach (var resolved in sorted)
            {
                var entry = resolved.entry;
                if (!entry.requiresShadow) continue;
                if (!slices.Add(entry.shadowVisibilitySlice))
                { reason = "Two shadow-dependent source lights share a visibility slice."; return false; }
                lightsToShadow.Add(new ShadowLight { sourceId = entry.sourceId, kind = entry.kind,
                    nprKind = entry.nprKind, position = resolved.position, forward = resolved.forward.normalized,
                    range = entry.range, cosineOuter = entry.cosineOuter, slice = entry.shadowVisibilitySlice });
            }
            result = lightsToShadow.ToArray(); reason = null; return true;
        }
        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.beginCameraRendering += BeginCamera;
        }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= BeginCamera; Clear(); }
        void OnDestroy() { RenderPipelineManager.beginCameraRendering -= BeginCamera; Clear(); }
        void BeginCamera(ScriptableRenderContext context, Camera camera) { Apply(camera); }

        public void Apply(Camera camera)
        {
            if (block == null) block = new MaterialPropertyBlock();
            current.Clear();
            foreach (var renderer in targetRenderers ?? Array.Empty<Renderer>()) if (renderer != null) current.Add(renderer);
            foreach (var renderer in previous) if (renderer != null && !current.Contains(renderer)) ClearTarget(renderer);
            string reason = null;
            bool valid = isActiveAndEnabled && Resolve(camera, out reason);
            LastPublishedCount = valid ? sorted.Count : 0;
            LastShadowDependentCount = 0;
            LastPreviewUnshadowedRimCount = 0;
            if (valid)
            {
                Array.Clear(records, 0, records.Length); Array.Clear(metadata, 0, metadata.Length);
                for (int i = 0; i < sorted.Count; i++)
                {
                    Resolved resolved = sorted[i]; Entry entry = resolved.entry;
                    int offset = i * 8;
                    records[offset] = new Vector4(entry.publishedRGB.x, entry.publishedRGB.y, entry.publishedRGB.z, (float)entry.kind);
                    records[offset + 1] = new Vector4(resolved.position.x, resolved.position.y, resolved.position.z, 1 / entry.range);
                    Vector2 axis = EncodeAxis(resolved.forward);
                    records[offset + 2] = new Vector4(axis.x, axis.y,
                        entry.kind == Kind.Spot ? entry.cosineOuter : entry.tubeLength > 0 ? entry.tubeLength : -1,
                        entry.kind == Kind.Spot ? entry.inverseCosineGap : 0);
                    records[offset + 3] = new Vector4(0, 0, entry.characterOnly ? 1 : 0,
                        BitConverter.Int32BitsToSingle((int)entry.nprKind));
                    records[offset + 4] = entry.npr;
                    records[offset + 6] = new Vector4(0, 0, 0, entry.falloffExponent);
                    records[offset + 7] = new Vector4(0, 0, entry.specularMultiplier, 0);
                    // Only geometry-consumed source fields above are transported.
                    // All zero reserved components are NOT native shadow/cookie indices.
                    // Unity's float constant-buffer route does not reliably preserve
                    // subnormal enum bit payloads in the actual fragment consumer.
                    // This decoded transport carries the enum numerically and the
                    // shader reconstructs the source bits before native geometry.
                    bool previewUnshadowedRim = disableRimShadowOcclusionForPreview && entry.requiresShadow && entry.nprKind == NprKind.Rim;
                    metadata[i] = new Vector4(entry.requiresShadow && !previewUnshadowedRim ? 1 : 0, entry.shadowVisibilitySlice, (int)entry.nprKind, resolved.identityIndex);
                    if (previewUnshadowedRim) LastPreviewUnshadowedRimCount++;
                    if (entry.requiresShadow) LastShadowDependentCount++;
                }
            }
            LastPublicationStatus = valid
                ? "Published decoded source lights; full enumeration replaces native cluster culling. Shadow-dependent contributions require an explicit current-camera producer."
                : reason ?? "Publisher is disabled.";
            if (valid && orderMode == OrderMode.CapturedSequenceAdapter)
                LastPublicationStatus += " Explicit captured-sequence adapter: supplied order is frozen; source priorities, animator followers and arbitrary-camera cluster membership are not reconstructed.";
            if (valid && LastPreviewUnshadowedRimCount > 0)
                LastPublicationStatus += " Explicit preview override: " + LastPreviewUnshadowedRimCount + " Rim lights use visibility=1; original shadow inputs are not reproduced. Hair depth remains required.";
            foreach (var renderer in current)
                EndfieldPropertyBlocks.Modify(renderer, block, destination =>
                {
                    destination.SetVector(StateId, valid ? new Vector4(1, sorted.Count, 1, LastShadowDependentCount) : Vector4.zero);
                    if (valid) { destination.SetVectorArray(RecordsId, records); destination.SetVectorArray(MetadataId, metadata); }
                });
            previous.Clear(); foreach (var renderer in current) previous.Add(renderer);
        }

        bool Resolve(Camera camera, out string reason)
        {
            reason = null; sorted.Clear(); identities.Clear();
            if (camera == null || !Finite(camera.transform.position)) { reason = "A finite current camera is required."; return false; }
            if ((int)orderMode < 0 || (int)orderMode > 1
                || orderMode == OrderMode.SourcePriorityDistance && !verifiedPriorityDistanceSort
                || string.IsNullOrWhiteSpace(orderEvidence) || string.IsNullOrWhiteSpace(sourceEvidence))
            { reason = "Verified source/order evidence is missing."; return false; }
            if (!RigidFrame(sourceToWorld)) { reason = "Source-to-world mapping must be finite, rigid and right handed."; return false; }
            if (lights == null || lights.Length > MaximumLights) { reason = "Punctual input capacity exceeded or missing."; return false; }
            for (int index = 0; index < lights.Length; index++)
            {
                Entry entry = lights[index];
                if (entry == null || string.IsNullOrWhiteSpace(entry.sourceId) || !identities.Add(entry.sourceId))
                { reason = "Source light identities must be nonempty and unique."; return false; }
                if (!entry.enabled) continue;
                if (!Validate(entry, orderMode == OrderMode.CapturedSequenceAdapter)) { reason = "Unsupported or nonfinite source light: " + entry.sourceId; return false; }
                Vector3 position, forward;
                if (entry.follow == FollowMode.Static)
                {
                    position = sourceToWorld.MultiplyPoint3x4(entry.authoredSourcePosition);
                    forward = sourceToWorld.MultiplyVector(entry.authoredSourceForward);
                }
                else
                {
                    if (entry.followedReference == null) { reason = "Missing followed reference: " + entry.sourceId; return false; }
                    Matrix4x4 frame = entry.followedReference.localToWorldMatrix * entry.nativeToReference;
                    if (!RigidFrame(frame)) { reason = "Invalid followed source frame: " + entry.sourceId; return false; }
                    Vector3 origin = frame.GetColumn(3);
                    if (entry.follow == FollowMode.FixedWorldOffset)
                    {
                        position = origin + sourceToWorld.MultiplyVector(entry.positionOffset);
                        // The native FixedOffset producer never writes the light rotation.
                        forward = sourceToWorld.MultiplyVector(entry.authoredSourceForward);
                    }
                    else
                    {
                        Quaternion rotation = frame.rotation;
                        position = origin + rotation * entry.positionOffset;
                        forward = (rotation * entry.parentRotationOffset) * Vector3.forward;
                    }
                }
                float distance = (position - camera.transform.position).sqrMagnitude;
                if (!Finite(position) || !Finite(forward) || forward.sqrMagnitude < 1e-12f || !Finite(distance))
                { reason = "Invalid resolved light geometry: " + entry.sourceId; return false; }
                sorted.Add(new Resolved { entry = entry, position = position, forward = forward,
                    squaredCameraDistance = distance, identityIndex = index });
            }
            if (orderMode == OrderMode.SourcePriorityDistance)
            {
                sorted.Sort((a, b) =>
                {
                    int priority = b.entry.priority.CompareTo(a.entry.priority);
                    return priority != 0 ? priority : a.squaredCameraDistance.CompareTo(b.squaredCameraDistance);
                });
                // The native comparer has no identity tie breaker. An arbitrary
                // managed stable order would manufacture observable Fog ordering.
                for (int i = 1; i < sorted.Count; i++)
                    if (sorted[i - 1].entry.priority == sorted[i].entry.priority
                        && sorted[i - 1].squaredCameraDistance == sorted[i].squaredCameraDistance
                        && (sorted[i - 1].entry.nprKind == NprKind.Fog || sorted[i].entry.nprKind == NprKind.Fog))
                    { reason = "Unresolved equal-key Fog ordering."; return false; }
            }
            return true;
        }
        static bool Validate(Entry e, bool capturedSequence)
        {
            if ((int)e.kind < 0 || (int)e.kind > 1 || (int)e.nprKind < 0 || (int)e.nprKind > 4
                || (int)e.follow < 0 || (int)e.follow > 2 || !Finite(e.publishedRGB) || e.publishedRGB.x < 0
                || e.publishedRGB.y < 0 || e.publishedRGB.z < 0 || !Finite(e.range) || e.range <= 0
                || !Finite(e.falloffExponent) || !Finite(e.specularMultiplier) || e.specularMultiplier < 0
                || !Finite(e.tubeLength) || e.tubeLength < 0 || e.kind == Kind.Spot && e.tubeLength != 0
                || !Finite(e.npr) || !Finite(e.authoredSourcePosition) || !Finite(e.authoredSourceForward)
                || !Finite(e.positionOffset) || !Finite(e.parentRotationOffset.x) || !Finite(e.parentRotationOffset.y)
                || !Finite(e.parentRotationOffset.z) || !Finite(e.parentRotationOffset.w)
                || Mathf.Abs(Quaternion.Dot(e.parentRotationOffset, e.parentRotationOffset) - 1) > 1e-4f
                || e.shadowVisibilitySlice < 0 || e.shadowVisibilitySlice >= MaximumLights) return false;
            return e.kind != Kind.Spot || Finite(e.cosineOuter) && e.cosineOuter >= -1 && e.cosineOuter <= 1
                && e.inverseCosineGap > 0 && (Finite(e.inverseCosineGap)
                    || capturedSequence && e.permitCapturedInfiniteSpotGap && float.IsPositiveInfinity(e.inverseCosineGap));
        }
        public static Vector2 EncodeAxis(Vector3 forward)
        {
            Vector3 value = forward / (Mathf.Abs(forward.x) + Mathf.Abs(forward.y) + Mathf.Abs(forward.z));
            float folded = Mathf.Clamp01((.5f - value.x * .5f) + value.y * .5f);
            return new Vector2(value.z >= 0 ? Mathf.Abs(folded) : -Mathf.Abs(folded), value.y + value.x);
        }
        static bool RigidFrame(Matrix4x4 value)
        {
            for (int i = 0; i < 16; i++) if (!Finite(value[i])) return false;
            Vector3 x = value.GetColumn(0), y = value.GetColumn(1), z = value.GetColumn(2);
            return Mathf.Abs(x.sqrMagnitude - 1) < 1e-3f && Mathf.Abs(y.sqrMagnitude - 1) < 1e-3f
                && Mathf.Abs(z.sqrMagnitude - 1) < 1e-3f && Mathf.Abs(Vector3.Dot(x, y)) < 1e-3f
                && Mathf.Abs(Vector3.Dot(x, z)) < 1e-3f && Mathf.Abs(Vector3.Dot(y, z)) < 1e-3f
                && Vector3.Dot(Vector3.Cross(x, y), z) > .999f && Mathf.Abs(value.m30) < 1e-6f
                && Mathf.Abs(value.m31) < 1e-6f && Mathf.Abs(value.m32) < 1e-6f && Mathf.Abs(value.m33 - 1) < 1e-6f;
        }
        static bool Finite(float value) => EndfieldPropertyBlocks.Finite(value);
        static bool Finite(Vector3 value) => EndfieldPropertyBlocks.Finite(value);
        static bool Finite(Vector4 value) => Finite(value.x) && Finite(value.y) && Finite(value.z) && Finite(value.w);
        void ClearTarget(Renderer renderer)
        {
            if (renderer != null) EndfieldPropertyBlocks.Modify(renderer, block, destination => destination.SetVector(StateId, Vector4.zero));
        }
        void Clear()
        {
            if (block == null) block = new MaterialPropertyBlock();
            foreach (var renderer in previous) ClearTarget(renderer);
            previous.Clear(); LastPublishedCount = LastShadowDependentCount = LastPreviewUnshadowedRimCount = 0;
            LastPublicationStatus = "Publication cleared.";
        }
    }
}
