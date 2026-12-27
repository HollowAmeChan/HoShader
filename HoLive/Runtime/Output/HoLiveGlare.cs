using System;
using System.Collections.Generic;
using System.Reflection;
using HoLive.Control;
using HoLive.Fixtures;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoLive
{
    /// <summary>Optional, per-camera lamp glare. Sample after aiming fixtures and positioning this camera.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(31000), AddComponentMenu("HoLive/Lens Glare")]
    public sealed class HoLiveGlare : MonoBehaviour
    {
        [Header("灯面选择")]
        [InspectorName("演出灯组")] public HoLiveRig rig;
        [InspectorName("组名"), Tooltip("精确匹配 HoLiveRig 的组名。列表为空时取该 Rig 的全部灯具。")]
        public string[] groupIds = Array.Empty<string>();
        [InspectorName("追加单灯"), Tooltip("也可只指定单灯。不重复提交同一灯具。")]
        public HoFixture[] fixtures = Array.Empty<HoFixture>();

        [Header("灯面星芒")]
        [InspectorName("光刺增益"), Min(0)] public float spikeGain = 1;
        [InspectorName("横向长芒")] public bool longStreak = true;
        [InspectorName("星芒长度（1080 高度基准）"), Range(0, 256)] public float lengthAt1080 = 64;
        [InspectorName("近景长度补偿"), Range(0, 1), Tooltip("依照入镜的灯面投影尺寸拉长近景光刺。0 保持固定长度。")]
        public float closeup = 1;
        [InspectorName("镜片柔光增益"), Min(0)] public float glowGain = .7f;
        [InspectorName("柔光朝向衰减"), Range(0, 1)] public float glowDirection = .65f;
        [InspectorName("自动采样"), Tooltip("关闭时由演出脚本在灯具与机位就位后调用 Sample。")]
        public bool automatic = true;

        /// <summary>Whether the installed renderer provides the per-camera optical source list.</summary>
        public static bool Supported => HoLensView.Supported;
        public bool SupportsGlow => view != null && view.SupportsGlow();
        /// <summary>Faces submitted before camera depth testing, not a count of visible pixels.</summary>
        public int Submitted { get; private set; }

        readonly HashSet<HoFixture> visited = new();
        struct Pupil
        {
            internal Vector3 center, forward;
            internal Color tint;
            internal float radius, intensity, glow, zoom;
        }

        readonly List<Pupil> picked = new();
        Camera target;
        HoLensView view;
        MaterialPropertyBlock paint;
        bool bindFailed;

        void OnEnable()
        {
            target = GetComponent<Camera>();
            bindFailed = false;
            if (automatic) Sample();
        }

        void LateUpdate()
        {
            if (automatic) Sample();
        }

        void OnDisable()
        {
            view?.Dispose();
            view = null;
            Submitted = 0;
            visited.Clear();
            picked.Clear();
        }

        /// <summary>Drop just this camera's last snapshot. No lights, materials or other camera views change.</summary>
        public void Clear()
        {
            view?.Clear();
            Submitted = 0;
        }

        bool Ready()
        {
            if (!Supported || !target || target.cameraType != CameraType.Game || target.orthographic ||
                target.stereoEnabled || (target.targetTexture && target.targetTexture.dimension != TextureDimension.Tex2D) ||
                (target.TryGetComponent<UniversalAdditionalCameraData>(out var data) && data.renderType != CameraRenderType.Base))
                return false;
            if (view != null) return true;
            if (bindFailed) return false;
            try
            {
                view = new HoLensView(target);
                paint ??= new MaterialPropertyBlock();
                return true;
            }
            catch (TargetInvocationException e) when (e.InnerException is ArgumentException or InvalidOperationException)
            {
                // A show may already own HoLightOptics on this camera. Never replace that owner.
                bindFailed = true;
                Debug.LogWarning("HoLiveGlare: " + e.InnerException.Message, this);
                return false;
            }
        }

        /// <summary>Submit selected groups and individual fixtures once, in that order. Returns the accepted face count.</summary>
        public int Sample()
        {
            if (!isActiveAndEnabled || !(lengthAt1080 > 0) || (!(spikeGain > 0) && !(glowGain > 0)) ||
                (!rig && (fixtures == null || fixtures.Length == 0)) || !Ready())
            {
                Clear();
                return 0;
            }

            Submitted = 0;
            visited.Clear();
            picked.Clear();
            Vector3 eye = target.transform.position;
            float focal = .5f * Mathf.Abs(target.projectionMatrix.m11);
            if (rig && rig.groups != null)
                foreach (var group in rig.groups)
                    if (group != null && (groupIds == null || groupIds.Length == 0 ||
                        Array.IndexOf(groupIds, group.id) >= 0))
                        Add(group.fixtures, eye, focal);
            Add(fixtures, eye, focal);
            // The diffraction profile is shared by the camera. Let the largest in-frame face set
            // the close-up length and limit the integrated energy of the smaller background pupils.
            float zoom = 1;
            foreach (var pupil in picked) zoom = Mathf.Max(zoom, pupil.zoom);
            float length = lengthAt1080 * zoom;
            try { view.Begin(length, longStreak, spikeGain, glowGain); }
            catch (ObjectDisposedException)
            {
                // Play-mode transitions can release renderer views without reloading the scene.
                view = null;
                if (!Ready()) return 0;
                view.Begin(length, longStreak, spikeGain, glowGain);
            }
            foreach (var pupil in picked)
            {
                float ratio = pupil.zoom / zoom;
                if (view.Add(pupil.center, pupil.forward, pupil.radius, pupil.tint,
                    pupil.intensity * ratio * ratio, pupil.glow)) ++Submitted;
            }
            return Submitted;
        }

        void Add(HoFixture[] lights, Vector3 eye, float focal)
        {
            if (lights == null) return;
            foreach (var lamp in lights)
            {
                if (!lamp || !visited.Add(lamp) || !lamp.lens ||
                    (target.cullingMask & (1 << lamp.lens.gameObject.layer)) == 0 ||
                    !HoFixtureLens.Read(lamp, out var face, paint, true, out var cells)) continue;
                float facing = face.Response(eye, glowDirection, out float glow);
                if (facing <= 0) continue;
                Vector3 uv = target.WorldToViewportPoint(face.Center);
                if (uv.z <= target.nearClipPlane || uv.z >= target.farClipPlane) continue;
                float border = Mathf.Min(Mathf.Min(uv.x, 1 - uv.x) * target.aspect, Mathf.Min(uv.y, 1 - uv.y));
                // Fade grazing frame edges and subpixel sources before they can produce a full-size star.
                float size = face.Radius * focal * 1080 / uv.z;
                float visibility = facing * Ease(-.012f, .045f, border) * Ease(.35f, 3, size);
                if (visibility <= 0) continue;

                Color light = MeanCellColor(face.Color.linear, cells, lamp.CellCount);
                float peak = light.maxColorComponent;
                if (!(peak > 0) || !float.IsFinite(peak)) continue;
                float energy = Mathf.Min(8, 2.5f * Mathf.Sqrt(face.Power * peak)) * visibility;
                float magnification = Mathf.Min(3.6f, Mathf.Sqrt(1 + size * size / 1600));
                picked.Add(new Pupil
                {
                    center = face.Center, forward = face.Forward, radius = face.Radius, tint = light / peak,
                    intensity = energy, glow = glow, zoom = Mathf.Lerp(1, magnification, closeup * Ease(0, 2, energy))
                });
            }
        }

        static float Ease(float lo, float hi, float v) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lo, hi, v));

        // Match the marquee's split between primary, alternate and dark cells, including cell 25.
        static Color MeanCellColor(Color primary, HoLensCells cells, int count)
        {
            if (cells.mix <= 0) return primary;
            int on = cells.onMask & ((1 << count) - 1);
            int alt = on & cells.alternateMask;
            Color sum = primary * Bits(on ^ alt);
            if (alt != 0) sum += cells.alternate.linear * Bits(alt);
            return Color.Lerp(primary, sum / count, cells.mix);
        }

        static int Bits(int mask)
        {
            int n = 0;
            for (; mask != 0; mask &= mask - 1) ++n;
            return n;
        }
    }
}
