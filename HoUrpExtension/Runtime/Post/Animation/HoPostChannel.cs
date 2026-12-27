using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    // Each priority owns a balanced interval tree in start-time order. The maximum
    // end in each subtree keeps seeks independent of the number of elapsed clips.
    internal sealed class HoPostChannel
    {
        internal readonly HoPostField field;
        readonly Span[][] groups;
        enum Operation : byte { Set, Add, Subtract, Multiply }

        HoPostChannel(HoPostField field, Span[][] groups)
        {
            this.field = field;
            this.groups = groups;
        }

        internal sealed class Builder
        {
            readonly HoPostField field;
            readonly SortedDictionary<int, List<Span>> groups = new();

            internal Builder(HoPostField field) => this.field = field;

            internal void Add(HoPostTimeline.Track track, string path)
            {
                if (track.clips == null || track.clips.Length == 0)
                    throw new FormatException($"{path}.clips is empty.");
                if (!groups.TryGetValue(track.priority, out var group))
                    groups.Add(track.priority, group = new List<Span>());
                var ids = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < track.clips.Length; i++)
                {
                    var clip = track.clips[i];
                    string key = $"{path}.clips[{i}]";
                    if (clip == null || string.IsNullOrWhiteSpace(clip.id) || !ids.Add(clip.id))
                        throw new FormatException($"{key}.id is missing or duplicated in this track.");
                    if (clip.start < 0 || clip.end <= clip.start || clip.fadeIn < 0 || clip.fadeOut < 0 ||
                        (long)clip.fadeIn + clip.fadeOut > clip.end - clip.start)
                        throw new FormatException($"{key} has an invalid frame interval or fade duration.");
                    if (!float.IsFinite(clip.weight) || clip.weight < 0 || clip.weight > 1)
                        throw new FormatException($"{key}.weight must be between 0 and 1.");
                    var op = clip.op switch
                    {
                        null or "" or "set" => Operation.Set,
                        "add" => Operation.Add,
                        "subtract" => Operation.Subtract,
                        "multiply" => Operation.Multiply,
                        _ => throw new FormatException($"{key}.op '{clip.op}' is not a post operation.")
                    };
                    bool relative = op != Operation.Set;
                    if (relative && field.kind == HoPostField.Kind.Step)
                        throw new FormatException($"{key}.op must be set for a discrete field.");
                    Vector4 from = field.Validate(clip.value, key + ".value", relative);
                    bool ramp = clip.to != null && clip.to.Length > 0;
                    if (ramp && field.kind == HoPostField.Kind.Step)
                        throw new FormatException($"{key}.to is not valid for a discrete field.");
                    Vector4 to = ramp ? field.Validate(clip.to, key + ".to", relative) : from;
                    if (!relative && field.kind == HoPostField.Kind.Degrees)
                        to.x = from.x + Mathf.DeltaAngle(from.x, to.x);
                    group.Add(new Span
                    {
                        track = track.id, id = clip.id, order = track.order, op = op,
                        start = clip.start, end = clip.end, fadeIn = clip.fadeIn, fadeOut = clip.fadeOut,
                        smooth = clip.smooth, weight = clip.weight, from = from, to = to
                    });
                }
            }

            internal HoPostChannel Build()
            {
                var result = new Span[groups.Count][];
                int i = 0;
                foreach (var clips in groups.Values)
                {
                    clips.Sort((a, b) => a.start != b.start ? a.start.CompareTo(b.start) : a.Compare(b));
                    Span[] spans = clips.ToArray();
                    Index(spans, 0, spans.Length);
                    result[i++] = spans;
                }
                return new HoPostChannel(field, result);
            }

            static int Index(Span[] spans, int lo, int hi)
            {
                if (lo >= hi) return 0;
                int mid = lo + ((hi - lo) >> 1);
                return spans[mid].maxEnd = Math.Max(spans[mid].end,
                    Math.Max(Index(spans, lo, mid), Index(spans, mid + 1, hi)));
            }
        }

        struct Span
        {
            internal int start, end, fadeIn, fadeOut, order, maxEnd;
            internal string track, id;
            internal Operation op;
            internal bool smooth;
            internal float weight;
            internal Vector4 from, to;

            internal int Compare(in Span other)
            {
                if (order != other.order) return order.CompareTo(other.order);
                int cmp = string.CompareOrdinal(track, other.track);
                return cmp == 0 ? string.CompareOrdinal(id, other.id) : cmp;
            }

            internal float Ease(double x)
            {
                float t = Mathf.Clamp01((float)x);
                return smooth ? t * t * (3 - 2 * t) : t;
            }

            // Operands can exceed the output range (e.g. intensity * 1.5). Interpolate
            // in double before applying the operation, then blend legal targets as usual.
            internal Vector4 Value(HoPostField field, in Vector4 basis, float t)
            {
                if (op == Operation.Set) return Vector4.LerpUnclamped(from, to, t);
                Vector4 output = default;
                for (int i = 0; i < field.Size; i++)
                {
                    double operand = from[i] + ((double)to[i] - from[i]) * t;
                    double value = op switch
                    {
                        Operation.Add => basis[i] + operand,
                        Operation.Subtract => basis[i] - operand,
                        _ => basis[i] * operand
                    };
                    output[i] = field.kind == HoPostField.Kind.Degrees
                        ? (float)(value % 360.0) : (float)Math.Clamp(value, field.min, field.max);
                }
                return output;
            }

            internal float Weight(double frame) =>
                weight * Ease(Math.Min(fadeIn == 0 ? 1 : (frame - start) / fadeIn,
                              fadeOut == 0 ? 1 : (end - frame) / fadeOut));
        }

        struct Mix
        {
            internal float total, best, anchor;
            internal Vector4 sum, basis;
            internal int winner;
        }

        void Collect(Span[] spans, int lo, int hi, double frame, ref Mix mix)
        {
            if (lo >= hi || spans[lo].start > frame) return;
            int mid = lo + ((hi - lo) >> 1);
            ref readonly var item = ref spans[mid];
            if (frame >= item.maxEnd) return;
            Collect(spans, lo, mid, frame, ref mix);
            if (frame < item.start) return;
            if (frame < item.end)
            {
                float w = item.Weight(frame);
                if (w > 0)
                {
                    if (field.kind == HoPostField.Kind.Step)
                    {
                        if (w > mix.best || w == mix.best && item.Compare(spans[mix.winner]) > 0)
                        {
                            mix.best = w;
                            mix.winner = mid;
                        }
                    }
                    else
                    {
                        float t = item.Ease((frame - item.start) / (item.end - item.start));
                        var value = item.Value(field, mix.basis, t);
                        if (field.kind == HoPostField.Kind.Degrees)
                        {
                            if (mix.total == 0) mix.anchor = value.x;
                            value.x = mix.anchor + Mathf.DeltaAngle(mix.anchor, value.x);
                        }
                        mix.sum += value * w;
                    }
                    mix.total += w;
                }
            }
            Collect(spans, mid + 1, hi, frame, ref mix);
        }

        internal Vector4 Evaluate(double frame, HoPostLayer layer) => Evaluate(frame, layer, out _);

        internal Vector4 Evaluate(double frame, HoPostLayer layer, out bool written) =>
            Evaluate(frame, field.Read(layer), out written);

        // Non-filter sources supply a live baseline without manufacturing a post layer.
        internal Vector4 Evaluate(double frame, Vector4 result, out bool written)
        {
            written = false;
            foreach (var spans in groups)
            {
                // Same-priority peers see the same input. Higher priorities consume the mixed result.
                var mix = new Mix { basis = result };
                Collect(spans, 0, spans.Length, frame, ref mix);
                if (mix.total <= 0) continue;
                written = true;
                if (field.kind == HoPostField.Kind.Step)
                {
                    if (mix.total >= .5f) result = spans[mix.winner].from;
                    continue;
                }
                var target = mix.sum / mix.total;
                if (field.kind == HoPostField.Kind.Degrees)
                    target.x = result.x + Mathf.DeltaAngle(result.x, target.x);
                result = mix.total >= 1 ? target : Vector4.LerpUnclamped(result, target, mix.total);
                if (field.kind == HoPostField.Kind.Degrees)
                    result.x = field.min < 0 ? Mathf.DeltaAngle(0, result.x) : Mathf.Repeat(result.x, 360);
            }
            return result;
        }
    }
}
