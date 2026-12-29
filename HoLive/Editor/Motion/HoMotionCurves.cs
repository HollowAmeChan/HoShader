using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoLive.Motion
{
    // Split the boundary segments instead of baking the rest of a sparse or weighted source.
    internal static class HoMotionCurves
    {
        public static float[] Grid(HoMotionLayer layer, float rate, AnimationCurve[] curves)
        {
            float a = layer.start, b = layer.end;
            var values = new List<float>();
            for (int i = Mathf.CeilToInt(a * rate); i <= Mathf.FloorToInt(b * rate); i++) values.Add(i / rate);
            foreach (var curve in curves)
                foreach (var k in curve.keys)
                    if (k.time > a && k.time < b) values.Add(k.time);
            if (layer.UsesKeys)
                foreach (var k in layer.keys) values.Add(Mathf.Lerp(a, b, k.u));
            values.Sort();
            var grid = new List<float> { a };
            // Ignore near-identical times from rational frame rates and normalized key positions.
            float eps = Mathf.Max(1e-6f, .0005f / rate);
            foreach (float t in values)
                if (t > grid[grid.Count - 1] + eps && t < b - eps) grid.Add(t);
            if (grid.Count == 1) grid.Add((a + b) * .5f);
            grid.Add(b);
            return grid.ToArray();
        }

        public static AnimationCurve Splice(AnimationCurve source, float[] times, float[] values)
        {
            var old = new List<Keyframe>(source.keys);
            int first = Split(old, times[0]);
            int last = Split(old, times[times.Length - 1]);
            var keys = new List<Keyframe>(old.Count + times.Length);
            keys.AddRange(old.GetRange(0, first));
            for (int i = 0; i < values.Length; i++)
            {
                if (!float.IsFinite(values[i])) throw new ArgumentException("发现非有限动画值。");
                float In(int n) => (values[n] - values[n - 1]) / (times[n] - times[n - 1]);
                float x = In(Mathf.Max(1, i)), y = In(Mathf.Min(i + 1, times.Length - 1));
                float slope = x * y > 0 ? 2 * x * y / (x + y) : 0;
                var k = new Keyframe(times[i], values[i], slope, slope);
                if (i == 0)
                {
                    k.inTangent = old[first].inTangent;
                    k.inWeight = old[first].inWeight;
                    k.weightedMode = old[first].weightedMode & WeightedMode.In;
                }
                if (i == values.Length - 1)
                {
                    k.outTangent = old[last].outTangent;
                    k.outWeight = old[last].outWeight;
                    k.weightedMode |= old[last].weightedMode & WeightedMode.Out;
                }
                keys.Add(k);
            }
            keys.AddRange(old.GetRange(last + 1, old.Count - last - 1));
            return new AnimationCurve(keys.ToArray()) { preWrapMode = source.preWrapMode, postWrapMode = source.postWrapMode };
        }

        public static AnimationCurve Excerpt(AnimationCurve curve, float start, float end, float rate = 0f)
        {
            var input = curve.keys;
            // A long imported take may store frame n as n * (1/fps) while the caller
            // passed n/fps. Do not invent an interpolated boundary at the neighbouring ULP.
            if (rate > 0f)
            {
                int a = Mathf.RoundToInt(start * rate);
                int b = Mathf.RoundToInt(end * rate);
                bool At(float t, int i) => Mathf.Abs(t - i / rate) <=
                    Mathf.Min(.003f / rate, Mathf.Max(2e-7f, Mathf.Abs(t) * 1.5e-7f));
                bool dense = a >= 0 && b > a && b < input.Length && At(start, a) && At(end, b);
                for (int i = a; dense && i <= b; i++) dense &= At(input[i].time, i);
                if (dense)
                {
                    var result = new Keyframe[b - a + 1];
                    for (int i = 0; i < result.Length; i++)
                    {
                        result[i] = input[a + i];
                        result[i].time = i / rate;
                    }
                    return new AnimationCurve(result) { preWrapMode = curve.preWrapMode, postWrapMode = curve.postWrapMode };
                }
            }
            var keys = new List<Keyframe>(input);
            if (keys.Count == 0) return curve;
            int first = Split(keys, start), last = Split(keys, end);
            var keep = new Keyframe[last - first + 1];
            for (int i = first; i <= last; i++)
            {
                var key = keys[i];
                key.time -= start;
                keep[i - first] = key;
            }
            return new AnimationCurve(keep) { preWrapMode = curve.preWrapMode, postWrapMode = curve.postWrapMode };
        }

        static int Split(List<Keyframe> keys, float t)
        {
            int i = keys.FindIndex(k => k.time >= t);
            if (i >= 0 && keys[i].time == t) return i;
            if (i < 0 || i == 0)
            {
                // Extend a held endpoint. Neither tangent on the original interval may change.
                bool append = i < 0;
                int n = append ? keys.Count - 1 : 0;
                var k = keys[n];
                if (append) k.outTangent = 0;
                else k.inTangent = 0;
                keys[n] = k;
                i = append ? keys.Count : 0;
                keys.Insert(i, new Keyframe(t, k.value));
                return i;
            }
            var a = keys[i - 1];
            var b = keys[i];
            if (float.IsInfinity(a.outTangent) || float.IsInfinity(b.inTangent))
            {
                keys.Insert(i, new Keyframe(t, a.value, float.PositiveInfinity, float.PositiveInfinity));
                return i;
            }

            float dt = b.time - a.time;
            bool weighted = (a.weightedMode & WeightedMode.Out) != 0 || (b.weightedMode & WeightedMode.In) != 0;
            float x = (a.weightedMode & WeightedMode.Out) != 0 ? a.outWeight : 1f / 3;
            float y = (b.weightedMode & WeightedMode.In) != 0 ? b.inWeight : 1f / 3;
            var p = new Vector2(0, a.value);
            var q = new Vector2(x, a.value + dt * x * a.outTangent);
            var r = new Vector2(1 - y, b.value - dt * y * b.inTangent);
            var s = new Vector2(1, b.value);
            float v = (t - a.time) / dt, u = v;
            if (weighted)
            {
                float lo = 0, hi = 1;
                for (int j = 0; j < 28; j++)
                {
                    u = (lo + hi) * .5f;
                    float w = 1 - u;
                    if (u * (3 * w * (w * x + u * (1 - y)) + u * u) < v) lo = u;
                    else hi = u;
                }
            }
            Vector2 ab = Vector2.Lerp(p, q, u), bc = Vector2.Lerp(q, r, u), cd = Vector2.Lerp(r, s, u);
            Vector2 e = Vector2.Lerp(ab, bc, u), f = Vector2.Lerp(bc, cd, u), m = Vector2.Lerp(e, f, u);
            float slope = (f.y - e.y) / (Mathf.Max(1e-12f, f.x - e.x) * dt);
            var mid = new Keyframe(t, m.y, slope, slope);
            if (weighted)
            {
                a.outWeight = Mathf.Clamp01(ab.x / v);
                b.inWeight = Mathf.Clamp01((1 - cd.x) / (1 - v));
                a.weightedMode |= WeightedMode.Out;
                b.weightedMode |= WeightedMode.In;
                mid.weightedMode = WeightedMode.Both;
                mid.inWeight = Mathf.Clamp01((v - e.x) / v);
                mid.outWeight = Mathf.Clamp01((f.x - v) / (1 - v));
                keys[i - 1] = a;
                keys[i] = b;
            }
            keys.Insert(i, mid);
            return i;
        }
    }
}
