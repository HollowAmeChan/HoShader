using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoLive.Motion
{
    /// <summary>Editor only. All writes are to a new in-memory clip owned by the caller.</summary>
    public static class HoMotionEdit
    {
        public static AnimationClip Bake(AnimationClip source, HoMotionPlan plan) => Bake(source, plan, out _);

        public static AnimationClip Bake(AnimationClip source, HoMotionPlan plan, out EditorCurveBinding[] edited)
        {
            if (!source || source.length <= 0 || source.frameRate <= 0) throw new ArgumentException("请选择有时长的动画。");
            if (plan == null || plan.version != 1 || plan.layers == null) throw new ArgumentException("动作方案版本或层列表无效。");
            var curves = new Dictionary<EditorCurveBinding, AnimationCurve>();
            for (int i = 0; i < plan.layers.Length; i++)
            {
                var l = plan.layers[i];
                if (l == null) throw new ArgumentException($"第 {i + 1} 层为空。");
                if (l.muted) continue;
                try
                {
                    Validate(l, source);
                    if (l.strength == 0) continue;
                    var bindings = HoMotionTargets.Bindings(l.target);
                    AnimationCurve Find(EditorCurveBinding b)
                    {
                        if (curves.TryGetValue(b, out var previous)) return previous;
                        var c = AnimationUtility.GetEditorCurve(source, b);
                        if (c != null && c.length > 0) return c;
                        // Humanoid motion without a hand capture can still be authored from neutral.
                        if (HoMotionTargets.IsDigits(l.target) && (l.mode == "pose" || l.mode == "hand"))
                            return AnimationCurve.Constant(0, source.length, 0);
                        throw new ArgumentException($"没有 {b.path} {b.propertyName} 曲线。");
                    }
                    var input = bindings.Select(Find).ToArray();
                    var output = Apply(l, source.frameRate, source.length, input);
                    for (int j = 0; j < bindings.Length; j++) curves[bindings[j]] = output[j];
                }
                catch (ArgumentException ex)
                {
                    throw new ArgumentException($"第 {i + 1} 层「{l.name}」 {ex.Message}", ex);
                }
            }
            edited = curves.Keys.ToArray();
            var copy = Object.Instantiate(source);
            try
            {
                copy.hideFlags = HideFlags.None;
                copy.name = source.name + "_Motion";
                if (edited.Length > 0)
                    AnimationUtility.SetEditorCurves(copy, edited, edited.Select(b => curves[b]).ToArray());
                return copy;
            }
            catch { Object.DestroyImmediate(copy); throw; }
        }

        public static float[] Capture(AnimationClip clip, string target, float time)
        {
            if (!clip || !(time >= 0 && time <= clip.length)) throw new ArgumentException("请在参考片时长内取姿。");
            if (clip.humanMotion == HoMotionTargets.IsBone(target))
                throw new ArgumentException("取姿通道与动画骨架类型不匹配。");
            var values = HoMotionTargets.Bindings(target).Select(b =>
            {
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null && !HoMotionTargets.IsDigits(target)) throw new ArgumentException("没有曲线 " + b.propertyName);
                return curve?.Evaluate(time) ?? 0f;
            }).ToArray();
            if (HoMotionTargets.IsBone(target)) return HoMotionControls.Values(HoMotionControls.Q(values));
            return values;
        }

        /// <summary>Sample a selected group once. Returned pose keys are independent of the reference asset.</summary>
        public static HoMotionKey[] Borrow(AnimationClip reference, string target, float from, float to, int stride = 1)
        {
            if (!reference || !(reference.frameRate > 0 && from >= 0 && from <= reference.length &&
                to >= 0 && to <= reference.length && Mathf.Abs(to - from) > 1e-6f && stride > 0))
                throw new ArgumentException("请在参考片内指定两个不同的秒数和正的采样间隔。");
            if (reference.humanMotion == HoMotionTargets.IsBone(target))
                throw new ArgumentException("参考片必须与取姿轨使用相同的骨架类型。");
            var curves = HoMotionTargets.Bindings(target).Select(b =>
            {
                var curve = AnimationUtility.GetEditorCurve(reference, b);
                if (curve == null || curve.length == 0)
                    throw new ArgumentException("参考片缺少轨道 " + b.path + "/" + b.propertyName);
                return curve;
            }).ToArray();
            bool rotation = HoMotionTargets.IsBone(target);
            double frames = Math.Abs((double)to - from) * reference.frameRate;
            // Keep source frame timing even when a final partial interval is needed.
            var keys = new List<HoMotionKey>();
            void Append(float u)
            {
                float t = u == 0 ? from : u == 1 ? to : Mathf.Lerp(from, to, u);
                var v = curves.Select(c => c.Evaluate(t)).ToArray();
                if (rotation)
                {
                    var q = HoMotionControls.Q(v);
                    if (keys.Count > 0 && Quaternion.Dot(q, HoMotionControls.Q(keys[keys.Count - 1].values)) < 0)
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    v = HoMotionControls.Values(q);
                }
                keys.Add(new HoMotionKey(u, v));
            }
            Append(0);
            for (double i = stride; i < frames; i += stride)
            {
                float u = (float)(i / frames);
                if (1 - u <= 2e-6f || frames - i < .0001) break;
                if (u - keys[keys.Count - 1].u < 1e-6f)
                    throw new ArgumentException("参考段采样过密，请增大间隔或缩短范围。");
                Append(u);
            }
            Append(1);
            return keys.ToArray();
        }

        /// <summary>Turn a repair into three editable poses. Leave both anchors on the input of this layer.</summary>
        public static HoMotionLayer PinRepair(AnimationClip source, HoMotionPlan plan, int index, float seconds)
        {
            if (plan?.layers == null || plan.version != 1 || index < 0 || index >= plan.layers.Length ||
                plan.layers[index]?.mode != "heal")
                throw new ArgumentException("请先选中一个补帧层。");
            var l = plan.layers[index];
            if (!(seconds > l.start && seconds < l.end))
                throw new ArgumentException("请把播放头放在补帧区间内部。");
            float u = Mathf.InverseLerp(l.start, l.end, seconds);
            if (u < .0001f || u > .9999f) throw new ArgumentException("中间帧太接近边界。");
            // Sample the full repair, before strength mixing. Do not sample damaged interior data,
            // following layers or the same smoothing twice.
            var full = new HoMotionLayer { mode = "heal", target = l.target, start = l.start, end = l.end, strength = 1 };
            var input = Bake(source, new HoMotionPlan { layers = plan.layers.Take(index).Append(full).ToArray() });
            try
            {
                return new HoMotionLayer
                {
                    name = l.name, mode = "pose", target = l.target, start = l.start, end = l.end,
                    fade = 0, strength = l.strength, muted = l.muted,
                    keys = new[]
                    {
                        new HoMotionKey(0, Capture(input, l.target, l.start)),
                        new HoMotionKey(u, Capture(input, l.target, seconds)),
                        new HoMotionKey(1, Capture(input, l.target, l.end))
                    }
                };
            }
            finally { Object.DestroyImmediate(input); }
        }

        /// <summary>Create a short audition copy. The caller keeps the editing plan on the original clock.</summary>
        public static AnimationClip Excerpt(AnimationClip source, float start, float end)
        {
            if (!source || !(start >= 0 && start < end && end <= source.length))
                throw new ArgumentException("小样区间必须在动画内。");
            if (AnimationUtility.GetObjectReferenceCurveBindings(source).Length != 0)
                throw new ArgumentException("含对象引用曲线时请直接导出完整动画。");
            var clip = new AnimationClip { name = source.name, frameRate = source.frameRate, legacy = source.legacy,
                wrapMode = source.wrapMode, localBounds = source.localBounds };
            try
            {
                var all = AnimationUtility.GetCurveBindings(source);
                AnimationUtility.SetEditorCurves(clip, all, all.Select(b =>
                    HoMotionCurves.Excerpt(AnimationUtility.GetEditorCurve(source, b), start, end, source.frameRate)).ToArray());
                var events = AnimationUtility.GetAnimationEvents(source).Where(e => e.time >= start && e.time <= end).ToArray();
                foreach (var e in events) e.time -= start;
                AnimationUtility.SetAnimationEvents(clip, events);
                var settings = AnimationUtility.GetAnimationClipSettings(source);
                settings.startTime = 0;
                settings.stopTime = end - start;
                settings.loopTime = false;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                return clip;
            }
            catch { Object.DestroyImmediate(clip); throw; }
        }

        static void Validate(HoMotionLayer l, AnimationClip source)
        {
            if (!(l.start >= 0 && l.start < l.end && l.end <= source.length && l.end - l.start >= .5f / source.frameRate))
                throw new ArgumentException($"选区需位于 0 … {source.length:0.###} 秒内，长度至少为半帧。");
            HoMotionPlan.ValidateLayer(l);
            if (source.humanMotion == HoMotionTargets.IsBone(l.target))
                throw new ArgumentException(source.humanMotion ? "Humanoid 请选择肌肉通道。" : "Generic 请选择完整旋转路径。");
        }

        static AnimationCurve[] Apply(HoMotionLayer l, float fps, float duration, AnimationCurve[] input)
        {
            var controls = l.UsesKeys ? new HoMotionControls(l, l.keys) : null;
            if (l.useCandidate) controls = new HoMotionControls(l, l.candidate.samples);
            int n = input.Length;
            float[] grid = HoMotionCurves.Grid(l, fps, input);
            var values = input.Select(_ => new float[grid.Length]).ToArray();
            bool bone = HoMotionTargets.IsBone(l.target);
            float dt = l.end - l.start, step = 1f / fps;
            float[] Read(float t)
            {
                var v = new float[n];
                for (int j = 0; j < n; j++) v[j] = input[j].Evaluate(Mathf.Clamp(t, 0, duration));
                return v;
            }
            var a = Read(l.start);
            var b = Read(l.end);
            var before = Read(l.start - step);
            var after = Read(l.end + step);
            Quaternion previous = bone ? HoMotionControls.Q(a) : Quaternion.identity;
            for (int i = 0; i < grid.Length; i++)
            {
                float t = grid[i], u = Mathf.InverseLerp(l.start, l.end, t);
                float w = l.strength;
                if (l.mode != "heal" && l.fade > 0)
                {
                    float v = Mathf.Clamp01(Mathf.Min(t - l.start, l.end - t) / Mathf.Min(l.fade, dt * .5f));
                    w *= v * v * v * (10 + v * (-15 + 6 * v));
                }
                bool boundary = (i == 0 && l.start > 0) || (i == grid.Length - 1 && l.end < duration);
                if (boundary || (l.mode == "heal" && (i == 0 || i == grid.Length - 1))) w = 0;
                var old = Read(t);
                var target = controls?.Evaluate(u);
                if (l.mode == "hand") target = HoMotionHands.Muscles(target);
                if (l.mode == "limit") target = old.Select(x => Mathf.Clamp(x, -1, 1)).ToArray();
                if (l.mode == "smooth") target = Smooth(Read, t, l.radius, step, old, bone);
                if (l.mode == "heal") target = Heal(a, b, before, after, u, dt / step, bone);
                if (bone)
                {
                    Quaternion src = HoMotionControls.Q(old);
                    Quaternion dst = l.mode == "offset"
                        ? src * Quaternion.Euler(target[0], target[1], target[2])
                        : HoMotionControls.Q(target);
                    Quaternion q = Quaternion.Slerp(src, dst, w);
                    if (Quaternion.Dot(q, previous) < 0)
                    {
                        if (boundary && i == grid.Length - 1)
                            throw new ArgumentException("旋转跨越了不同圈数，请拆分选区或增加中间姿态。");
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    }
                    previous = q;
                    for (int j = 0; j < n; j++) values[j][i] = boundary ? old[j] : q[j];
                }
                else
                {
                    for (int j = 0; j < n; j++)
                    {
                        float v = target[j];
                        if (l.mode == "offset")
                            v = Mathf.Clamp(old[j] + v, Mathf.Min(-1, old[j]), Mathf.Max(1, old[j]));
                        values[j][i] = Mathf.Lerp(old[j], v, w);
                    }
                }
            }
            return input.Select((c, j) => HoMotionCurves.Splice(c, grid, values[j])).ToArray();
        }

        static float[] Smooth(Func<float, float[]> read, float t, int radius, float step, float[] center, bool bone)
        {
            var sum = new float[center.Length];
            float weight = 0;
            for (int i = -radius; i <= radius; i++)
            {
                float w = Mathf.Exp(-2f * i * i / (radius * radius));
                var v = read(t + i * step);
                weight += w;
                if (bone && Quaternion.Dot(HoMotionControls.Q(v), HoMotionControls.Q(center)) < 0) w = -w;
                for (int j = 0; j < sum.Length; j++) sum[j] += w * v[j];
            }
            for (int j = 0; j < sum.Length; j++) sum[j] /= weight;
            return sum;
        }

        static Vector3 Log(Quaternion q)
        {
            q.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180) angle -= 360;
            return angle * axis;
        }

        static float[] Heal(float[] a, float[] b, float[] before, float[] after, float u, float frames, bool bone)
        {
            if (bone)
            {
                Quaternion qa = HoMotionControls.Q(a), qb = HoMotionControls.Q(b);
                Vector3 d = Log(Quaternion.Inverse(qa) * qb);
                Vector3 x = -Log(Quaternion.Inverse(qa) * HoMotionControls.Q(before)) * frames;
                Vector3 y = Log(Quaternion.Inverse(qb) * HoMotionControls.Q(after)) * frames;
                float cap = Mathf.Min(1.5f * d.magnitude, 90);
                Vector3 shift = d * (u * u * (3 - 2 * u)) +
                    u * (1 - u) * ((1 - u) * Vector3.ClampMagnitude(x, cap) - u * Vector3.ClampMagnitude(y, cap));
                Quaternion delta = shift.sqrMagnitude < 1e-10f ? Quaternion.identity : Quaternion.AngleAxis(shift.magnitude, shift.normalized);
                return HoMotionControls.Values(qa * delta);
            }
            var r = new float[a.Length];
            for (int j = 0; j < r.Length; j++)
            {
                float diff = b[j] - a[j];
                float Bound(float x) => Mathf.Sign(x) * Mathf.Min(1.5f * Mathf.Abs(diff), Mathf.Abs(x) * frames);
                r[j] = HoMotionControls.Hermite(a[j], b[j], Bound(a[j] - before[j]), Bound(after[j] - b[j]), u);
                r[j] = Mathf.Clamp(r[j], Mathf.Min(a[j], b[j]), Mathf.Max(a[j], b[j]));
            }
            return r;
        }
    }
}
