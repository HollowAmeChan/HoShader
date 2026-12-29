using System;
using UnityEngine;

namespace HoLive.Motion
{
    // Independent normalized curls run from open (0) to closed (1).
    public static class HoMotionHands
    {
        public static float[] Preset(string name)
        {
            switch (name)
            {
                case "open": return new[] { .08f, .03f, .02f, .04f, .06f, .65f };
                case "fist": return new[] { .85f, .93f, .95f, .94f, .93f, .02f };
                case "point": return new[] { .74f, .02f, .9f, .91f, .9f, .08f };
                case "peace": return new[] { .74f, .03f, .025f, .92f, .91f, .98f };
                case "soft": return new[] { .26f, .17f, .23f, .3f, .34f, .26f };
                case "thumb": return new[] { 0f, .91f, .93f, .94f, .93f, .04f };
                default: throw new ArgumentException("未知手型 " + name);
            }
        }

        public static float[] Muscles(float[] shape)
        {
            var result = new float[20];
            float thumb = shape[0], spread = shape[5];
            // Fold over the nearest curled digit. A fist and a two-finger sign need different opposition.
            float index = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.14f, .84f, shape[1]));
            float middle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.14f, .84f, shape[2]));
            float fold = Mathf.Clamp01(thumb / .77f);
            result[0] = Mathf.Lerp(.33f, -.83f + .42f * middle + .60f * index, fold);
            result[1] = Mathf.Lerp(.38f, -.99f, fold);
            result[2] = Mathf.Lerp(.52f, -.8f + .36f * middle + .05f * index, fold);
            result[3] = Mathf.Lerp(.51f, -.8f - .15f * middle, thumb);
            for (int d = 1; d < 5; d++)
            {
                float curl = shape[d];
                int j = d * 4;
                result[j] = Mathf.Lerp(.78f, -.87f, curl);
                float fan = d == 1 ? 1 : d == 2 ? -.46f : d == 3 ? .21f : .59f;
                result[j + 1] = fan * spread * (1 - .84f * curl);
                result[j + 2] = Mathf.Lerp(.79f, -.97f, curl);
                result[j + 3] = Mathf.Lerp(.75f, -.73f, curl);
            }
            return result;
        }
    }

    // Bounded non-uniform Hermite interpolation. Stop at reversals, with no overshoot on held poses.
    internal sealed class HoMotionControls
    {
        readonly HoMotionKey[] keys;
        readonly float[][] slopes;
        readonly bool rotation;

        public HoMotionControls(HoMotionLayer layer, HoMotionKey[] keys)
        {
            this.keys = keys;
            rotation = HoMotionTargets.IsBone(layer.target) && layer.mode == "pose";
            int size = Width(layer);
            if (keys == null || keys.Length == 0) throw new ArgumentException("至少给一帧手型或局部控制。");
            slopes = new float[keys.Length][];
            for (int i = 0; i < keys.Length; i++)
            {
                var key = keys[i];
                if (key?.values == null || key.values.Length != size)
                    throw new ArgumentException($"第 {i + 1} 键需要 {size} 个控制量。");
                if (!(key.u >= 0 && key.u <= 1) || (i > 0 && key.u - keys[i - 1].u < 1e-6f))
                    throw new ArgumentException("键位 u 必须位于 0 到 1 之间，递增且不能重叠。");
                foreach (float x in key.values)
                {
                    // Imported muscles can legitimately exceed the nominal range. Keep captured poses exact.
                    if (layer.mode == "pose" && !rotation && float.IsFinite(x)) continue;
                    float limit = HoMotionTargets.IsBone(layer.target) && !rotation ? 180 : 1;
                    float low = layer.mode == "hand" ? 0 : -limit;
                    if (!(x >= low && x <= limit))
                        throw new ArgumentException($"控制量超出范围 {low} … {limit}。");
                }
                if (rotation) Q(key.values);
                slopes[i] = new float[size];
            }
            if (rotation) return;
            for (int k = 1; k < keys.Length - 1; k++)
            {
                var a = keys[k - 1];
                var b = keys[k];
                var c = keys[k + 1];
                float l = b.u - a.u, r = c.u - b.u;
                for (int j = 0; j < size; j++)
                {
                    float x = (b.values[j] - a.values[j]) / l;
                    float y = (c.values[j] - b.values[j]) / r;
                    if (x * y > 0) slopes[k][j] = 3 * (l + r) / ((l + 2 * r) / x + (2 * l + r) / y);
                }
            }
        }

        public static int Width(HoMotionLayer layer) => layer.mode == "hand" ? 6 :
            HoMotionTargets.IsBone(layer.target) && layer.mode == "offset" ? 3 : HoMotionTargets.Channels(layer.target).Length;

        public float[] Evaluate(float u)
        {
            if (u <= keys[0].u) return keys[0].values;
            if (u >= keys[keys.Length - 1].u) return keys[keys.Length - 1].values;
            int lo = 0, hi = keys.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (keys[mid].u < u) lo = mid;
                else hi = mid;
            }
            var a = keys[lo];
            var b = keys[hi];
            float h = b.u - a.u, t = (u - a.u) / h;
            if (rotation) return Values(Quaternion.Slerp(Q(a.values), Q(b.values), t));
            var values = new float[a.values.Length];
            for (int j = 0; j < values.Length; j++)
                values[j] = Hermite(a.values[j], b.values[j], slopes[lo][j] * h, slopes[hi][j] * h, t);
            return values;
        }

        public static float Hermite(float a, float b, float va, float vb, float t) =>
            a + t * (va + t * (3 * (b - a) - 2 * va - vb + t * (va + vb - 2 * (b - a))));

        public static Quaternion Q(float[] v)
        {
            var q = new Quaternion(v[0], v[1], v[2], v[3]);
            if (!(Quaternion.Dot(q, q) > .000001f)) throw new ArgumentException("四元数为零或无效，请检查骨骼路径和旋转轨。");
            return q.normalized;
        }

        public static float[] Values(Quaternion q) => new[] { q.x, q.y, q.z, q.w };
    }
}
