using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.VolumeLight
{
    /// <summary>
    /// A single camera's optical sources. Submit a complete snapshot after posing the camera,
    /// outside rendering, then keep it until the next Begin or Clear. Dispose when unbinding.
    /// No scene light, source, renderer data or volume profile is edited.
    /// </summary>
    public sealed class HoLightOptics : IDisposable
    {
        static readonly Dictionary<Camera, HoLightOptics> Views = new();
        static readonly List<HoLightOptics> Dead = new();

        internal readonly struct Shape
        {
            internal readonly float Aperture, Angle, Softness;
            internal Shape(float aperture, float angle, float softness)
            {
                Aperture = aperture;
                Angle = angle;
                Softness = softness;
            }
        }

        readonly Dictionary<HoVolumeLightSource, Shape> shapes = new();
        readonly HoLightOpticsPass pass;
        bool disposed;
        public Camera Camera { get; }
        public bool SupportsGlow => !disposed && pass.SupportsGlow;
        public int GlareCount => disposed ? 0 : pass.Faces.Count;
        public int BeamCount => shapes.Count;

        internal static bool Supports(Camera camera)
        {
            return camera && camera.cameraType == CameraType.Game && !camera.orthographic &&
                !camera.stereoEnabled && (!camera.targetTexture || camera.targetTexture.dimension == TextureDimension.Tex2D) &&
                (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) || data.renderType == CameraRenderType.Base);
        }

        public HoLightOptics(Camera camera)
        {
            if (!Supports(camera))
                throw new ArgumentException("Light optics needs a perspective, single-view URP base game camera.", nameof(camera));
            Collect();
            if (Views.ContainsKey(camera))
                throw new InvalidOperationException("The camera already has an optical source list.");
            Camera = camera;
            pass = new HoLightOpticsPass(camera);
            Views.Add(camera, this);
            if (Views.Count != 1) return;
            RenderPipelineManager.beginCameraRendering += Queue;
            Application.quitting += ReleaseAll;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ReleaseAll;
            UnityEditor.EditorApplication.playModeStateChanged += PlayModeChanged;
#endif
        }

        /// <summary>Start a snapshot. Length is in pixels at 1080 lines. Zero gains bypass the respective layers.</summary>
        public void Begin(float lengthAt1080 = 64, bool longStreak = true, float spikeGain = 1, float glowGain = 0)
        {
            if (disposed) throw new ObjectDisposedException(nameof(HoLightOptics));
            Clear();
            pass.Length = Mathf.Clamp(Positive(lengthAt1080), 0, 1080);
            pass.LongStreak = longStreak;
            pass.SpikeGain = Positive(spikeGain);
            pass.GlowGain = SupportsGlow ? Positive(glowGain) : 0;
        }

        public void Clear()
        {
            shapes.Clear();
            pass.Reset();
        }

        static float Positive(float value) => float.IsFinite(value) && value > 0 ? value : 0;
        static bool Finite(Vector3 v) => float.IsFinite(v.sqrMagnitude);
        static bool ValidFace(Vector3 p, Vector3 axis, float radius, Color tint)
        {
            return Finite(p) && Finite(axis) && axis.sqrMagnitude > 1e-8f && Positive(radius) > 0 &&
                float.IsFinite(tint.r) && float.IsFinite(tint.g) && float.IsFinite(tint.b);
        }

        /// <summary>
        /// Project a luminous disk. Center, axis and radius are world-space values. Strength already
        /// includes any authored view-angle response. GlowScale affects the isolated pupil only.
        /// No Light or volume beam is required.
        /// </summary>
        public bool AddGlare(Vector3 center, Vector3 forward, float radius, Color linearTint,
            float strength, float glowScale = 1)
        {
            if (disposed || !Camera || pass.Length <= 0 || Positive(strength) <= .0001f ||
                !ValidFace(center, forward, radius, linearTint)) return false;
            glowScale = Positive(glowScale);
            if (pass.SpikeGain <= 0 && (pass.GlowGain <= 0 || glowScale <= 0)) return false;
            Vector3 uv = Camera.WorldToViewportPoint(center);
            if (!Finite(uv) || uv.z <= Camera.nearClipPlane || uv.z >= Camera.farClipPlane ||
                Vector3.Dot(forward, Camera.transform.position - center) <= 0) return false;
            float viewRadius = radius * Mathf.Abs(Camera.projectionMatrix.m11) * .5f / uv.z;
            float reach = Mathf.Max(1.94f * pass.Length / 1080, viewRadius);
            if (uv.x < -reach / Camera.aspect || uv.x > 1 + reach / Camera.aspect ||
                uv.y < -reach || uv.y > 1 + reach) return false;
            pass.Faces.Add(new Vector4(center.x, center.y, center.z, radius), forward.normalized,
                new Vector4(0, 0, strength, glowScale), linearTint, new Vector4(uv.x, uv.y, uv.z, viewRadius));
            return true;
        }

        static bool Available(HoVolumeLightSource source)
        {
            if (!source || !source.isActiveAndEnabled || source.quality != HoVolumeLightQuality.SD ||
                source.apertureRadius != 0 || source.intensity <= 0) return false;
            Light light = source.Source;
            return light && light.type == LightType.Spot && light.isActiveAndEnabled && !light.cookie && light.intensity > 0;
        }

        bool CanAdd(HoVolumeLightSource source) =>
            !disposed && Camera && Available(source) && !shapes.ContainsKey(source);

        /// <summary>
        /// Request a full-length physical aperture for an otherwise point-origin SD spot in this view.
        /// Angle is the outer full angle. Zero keeps the existing beam angle. Never overrides an authored aperture.
        /// </summary>
        public bool SetAperture(HoVolumeLightSource source, float radius, float angle = 0, float minimumSoftness = 0)
        {
            if (!CanAdd(source) || Positive(radius) <= 0 || !float.IsFinite(angle) || angle < 0 || angle > 179 ||
                !float.IsFinite(minimumSoftness) || minimumSoftness < 0) return false;
            shapes.Add(source, new Shape(radius, angle > 0 ? angle : source.beamAngle,
                Mathf.Max(minimumSoftness, source.sourceRadius)));
            return true;
        }

        /// <summary>
        /// Fill only the near section, joining the original point cone at distance. This is an
        /// additive artistic layer, mutually exclusive with a physical aperture on the same beam.
        /// </summary>
        public bool AddNearField(HoVolumeLightSource source, Vector3 center, Vector3 forward, float radius,
            Color linearTint, float distance, float strength, float minimumSoftness)
        {
            if (!CanAdd(source) || Positive(distance) <= 0 || Positive(strength) <= 0 ||
                !float.IsFinite(minimumSoftness) || minimumSoftness < 0 || !ValidFace(center, forward, radius, linearTint))
                return false;
            float angle = source.beamAngle > 0 ? source.beamAngle : source.Source.spotAngle;
            if (Positive(angle) <= 0 || angle >= 180) return false;
            float slope = Mathf.Tan(.5f * angle * Mathf.Deg2Rad);
            distance = Mathf.Min(source.Source.range, distance);
            Vector3 axis = forward.normalized;
            Vector3 tip = center + axis * distance;
            if (Mathf.Max(Camera.WorldToViewportPoint(center).z + radius,
                Camera.WorldToViewportPoint(tip).z + distance * slope) <= 0) return false;
            Vector4 a = Bound(center, radius);
            Vector4 b = Bound(tip, distance * slope);
            Vector4 rect = new(Mathf.Max(0, Mathf.Min(a.x, b.x)), Mathf.Max(0, Mathf.Min(a.y, b.y)),
                Mathf.Min(1, Mathf.Max(a.z, b.z)), Mathf.Min(1, Mathf.Max(a.w, b.w)));
            if (rect.z <= rect.x || rect.w <= rect.y) return false;
            shapes.Add(source, new Shape(0, source.beamAngle, Mathf.Max(minimumSoftness, source.sourceRadius)));
            pass.Mouths.Add(new Vector4(center.x, center.y, center.z, radius),
                new Vector4(axis.x, axis.y, axis.z, distance), new Vector4(slope, strength, 0, 0), linearTint, rect);
            return true;
        }

        Vector4 Bound(Vector3 center, float radius)
        {
            Vector3 p = Camera.WorldToViewportPoint(center);
            if (p.z <= radius) return new Vector4(0, 0, 1, 1);
            float k = radius / (p.z - radius);
            Matrix4x4 projection = Camera.projectionMatrix;
            float x = k * (.5f * Mathf.Abs(projection.m00) + Mathf.Abs(p.x - .5f));
            float y = k * (.5f * Mathf.Abs(projection.m11) + Mathf.Abs(p.y - .5f));
            return new Vector4(p.x - x, p.y - y, p.x + x, p.y + y);
        }

        internal static HoLightOptics For(Camera camera) =>
            Views.Count > 0 && camera && Views.TryGetValue(camera, out var view) && Supports(camera) ? view : null;

        internal static Shape Resolve(HoLightOptics view, HoVolumeLightSource source)
        {
            if (view != null && view.shapes.TryGetValue(source, out var shape) && Available(source))
                return shape;
            return new Shape(source.apertureRadius, source.beamAngle, source.sourceRadius);
        }

        static void Queue(ScriptableRenderContext _, Camera camera)
        {
            Collect();
            HoLightOptics view = For(camera);
            if (view == null || !UniversalRenderPipeline.asset ||
                (view.GlareCount == 0 && view.pass.Mouths.Count == 0)) return;
            ScriptableRenderer renderer = camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)
                ? data.scriptableRenderer : UniversalRenderPipeline.asset.scriptableRenderer;
            renderer?.EnqueuePass(view.pass);
        }

        internal static void Collect()
        {
            foreach (var pair in Views)
                if (!pair.Key) Dead.Add(pair.Value);
            foreach (var view in Dead) view.Dispose();
            Dead.Clear();
        }

#if UNITY_EDITOR
        static void PlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) ReleaseAll();
        }
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReleaseAll()
        {
            foreach (var view in Views.Values) Dead.Add(view);
            foreach (var view in Dead) view.Dispose();
            Dead.Clear();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Clear();
            Views.Remove(Camera);
            pass.Dispose();
            if (Views.Count != 0) return;
            RenderPipelineManager.beginCameraRendering -= Queue;
            Application.quitting -= ReleaseAll;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ReleaseAll;
            UnityEditor.EditorApplication.playModeStateChanged -= PlayModeChanged;
#endif
        }
    }
}
