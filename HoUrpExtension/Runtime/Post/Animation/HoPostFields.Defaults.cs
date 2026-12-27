using System;
using UnityEngine;
using Kind = HoUrpExtension.PostProcessing.HoPostField.Kind;

namespace HoUrpExtension.PostProcessing
{
    internal static partial class HoPostFields
    {
        // A few old profiles predate the inspector bounds. Start a fade at the actual
        // renderer limit, without rewriting that profile or accepting out-of-range keys.
        static HoPostField ClampedNumber(string name, float min, float max, HoPostField.Scalar slot) =>
            new(name, min, max, Kind.Number,
                l => new Vector4(Mathf.Clamp(slot(l), min, max), 0, 0, 0),
                (l, v) => slot(l) = v.x);

        // Match the shader's legacy fallback for fades from the authored value.
        // A zero on an active channel is literal. No flags are stored in the Volume.
        static HoPostField WithZeroDefault(string name, HoPostField.Scalar slot, float fallback, int flag = 0) =>
            new(name, 0, 1, Kind.Number,
                l => new Vector4(l.explicitValues[flag] > 0 || slot(l) > .0001f ? slot(l) : fallback, 0, 0, 0),
                (l, v) => { slot(l) = v.x; l.explicitValues[flag] = 1; });

        // Materialize all siblings on the first write. If a vector is unset, changing
        // one of its fields must not turn the other three defaults into literal zeros.
        static HoPostField WithVectorDefault(string name, float min, float max,
            HoPostField.Vector slot, Func<Vector4, bool> unset, Vector4 fallback, int offset, Kind kind = Kind.Number)
        {
            Vector4 Resolve(HoPostLayer l)
            {
                Vector4 value = slot(l);
                return l.explicitValues.x == 0 && unset(value) ? fallback : value;
            }

            return new HoPostField(name, min, max, kind,
                l =>
                {
                    Vector4 v = Resolve(l);
                    return new Vector4(v[offset], kind == Kind.Pair ? v[offset + 1] : 0, 0, 0);
                },
                (l, v) =>
                {
                    Vector4 result = Resolve(l);
                    result[offset] = v.x;
                    if (kind == Kind.Pair) result[offset + 1] = v.y;
                    slot(l) = result;
                    l.explicitValues.x = 1;
                });
        }

        static float AbsSum(Vector4 v) => Mathf.Abs(v.x) + Mathf.Abs(v.y) + Mathf.Abs(v.z) + Mathf.Abs(v.w);

        static HoPostField RimTuning(string name, float max, int index) =>
            WithVectorDefault(name, 0, max, l => ref l.parameters2, v => AbsSum(v) <= .0001f,
                new Vector4(1, .65f, .45f, 1), index);

        static HoPostField WeatherMotion(string name, float max, int index) =>
            WithVectorDefault(name, 0, max, l => ref l.parameters3,
                v => v.x <= .0001f && v.y <= .0001f && v.z <= .0001f && v.w <= .0001f,
                Vector4.one, index);

        static HoPostField RayShape(string name, float min, float max, int index, Kind kind = Kind.Number) =>
            WithVectorDefault(name, min, max, l => ref l.parameters0, v => AbsSum(v) <= .00001f,
                new Vector4(1.22f, .99f, 181, 1.08f), index, kind);

        static HoPostField RayTint() => new("tintLinear", 0, 64, Kind.LinearRgb,
            l =>
            {
                Vector4 rgb = Tint.Read(l);
                return l.explicitValues.y == 0 && AbsSum(rgb) <= .00001f ? new Vector4(1, 1, 1, 0) : rgb;
            },
            (l, v) => { Tint.Write(l, v); l.explicitValues.y = 1; });
    }
}
