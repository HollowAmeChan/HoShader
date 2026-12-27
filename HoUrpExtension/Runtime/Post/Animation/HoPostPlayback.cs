using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    /// <summary>One owner per camera. Sample on the main thread before camera rendering, then dispose to unbind.</summary>
    public sealed class HoPostPlayback : IDisposable
    {
        static ConditionalWeakTable<Camera, HoPostPlayback> bindings = new();
        readonly Camera camera;
        readonly LayerIndex layers = new();
        HoPostPlan plan;
        object epoch = new();
        internal HoPostClock Clock => new(epoch, Seconds, (double)plan.denominator / plan.numerator);
        public double Seconds { get; private set; }
        public double Frame { get; private set; }
        public bool IsBound => camera && bindings.TryGetValue(camera, out var current) && ReferenceEquals(current, this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => bindings = new();

        internal HoPostPlayback(Camera camera, HoPostPlan plan)
        {
            if (!camera) throw new ArgumentNullException(nameof(camera));
            if (!plan.source) throw new ArgumentException("The source volume has been destroyed.");
            if (bindings.TryGetValue(camera, out _))
                throw new InvalidOperationException("The camera already has a post timeline. Replace or dispose that binding first.");
            this.camera = camera;
            this.plan = plan;
            bindings.Add(camera, this);
        }

        static double FrameAt(double seconds, HoPostPlan plan)
        {
            double frame = seconds * plan.numerator / plan.denominator;
            if (!double.IsFinite(frame) || seconds > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(seconds));
            return HoPostClock.Snap(frame);
        }

        void Check()
        {
            if (!IsBound) throw new ObjectDisposedException(nameof(HoPostPlayback));
        }

        public void Sample(double seconds)
        {
            Check();
            if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            seconds = Math.Max(0, seconds);
            Frame = FrameAt(seconds, plan);
            Seconds = seconds;
        }

        public void SetFrame(double frame)
        {
            Check();
            if (!double.IsFinite(frame)) throw new ArgumentOutOfRangeException(nameof(frame));
            frame = Math.Max(0, frame);
            double seconds = frame * plan.denominator / plan.numerator;
            if (!double.IsFinite(seconds) || seconds > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(frame));
            Frame = frame;
            Seconds = seconds;
        }

        public void Replace(HoPostTimeline timeline)
        {
            Check();
            if (timeline == null) throw new ArgumentNullException(nameof(timeline));
            var replacement = timeline.Compile(plan.source);
            double frame = FrameAt(Seconds, replacement);
            epoch = new object();
            plan = replacement;
            Frame = frame;
        }

        public void Dispose()
        {
            if (bindings.TryGetValue(camera, out var owner) && ReferenceEquals(owner, this))
                bindings.Remove(camera);
            layers.Clear();
            plan = null;
        }

        // An overlapping local volume may own the entire resolved list. IDs alone are
        // insufficient because a duplicated profile can contain the very same IDs.
        internal static HoPostPlayback Resolve(Camera camera, HoPostVolume volume)
        {
            if (!camera || !volume || !bindings.TryGetValue(camera, out var playback)) return null;
            // A table made entirely of missing optional layers must not change
            // unrelated noise, motion or hold effects to the timeline clock.
            if (playback.plan.targets.Count == 0) return null;
            var source = playback.plan.source;
            return source && source.active && source.layers?.value != null &&
                ReferenceEquals(source.layers.value, volume.layers?.value) ? playback : null;
        }

        // Rebuild once per submission. IDs survive reorder, undo and preset replacement.
        // Only the returned value-type samples may outlive BuildRuntimeLayers.
        internal LayerIndex IndexLayers()
        {
            layers.Build(plan, Frame);
            return layers;
        }

        internal sealed class LayerIndex
        {
            readonly Dictionary<string, HoPostSample> samples = new(StringComparer.Ordinal);

            internal void Clear() => samples.Clear();

            internal void Build(HoPostPlan plan, double frame)
            {
                samples.Clear();
                if (plan == null || !plan.source || plan.source.layers?.value == null) return;
                foreach (var layer in plan.source.layers.value)
                {
                    if (layer?.Id == null || !plan.targets.TryGetValue(layer.Id, out var target)) continue;
                    // An invalid or duplicate ID invalidates *all* copies, even if one is muted.
                    var sample = target.Matches(layer) ? new HoPostSample(target, frame) : default;
                    if (!samples.TryAdd(layer.Id, sample)) samples[layer.Id] = default;
                }
            }

            internal HoPostSample ForLayer(HoPostLayer layer) =>
                layer?.Id != null && samples.TryGetValue(layer.Id, out var value) ? value : default;
        }
    }

    // Capture the time and immutable channels here. A subsequent seek or hot swap
    // cannot change a draw that has already been scheduled.
    internal readonly struct HoPostSample
    {
        readonly HoPostPlan.Target target;
        readonly double frame;

        internal HoPostSample(HoPostPlan.Target target, double frame)
        {
            this.target = target;
            this.frame = frame;
        }

        internal bool Bound => target != null;
        internal bool ControlsIntensity => target?.intensity != null;

        internal float Intensity(HoPostLayer layer) => target?.intensity == null
            ? layer.intensity : target.intensity.Evaluate(frame, layer).x;

        // Some sampled fields change the resources required before the graph is recorded.
        internal float Scalar(HoPostLayer layer, string name, float fallback)
        {
            if (target != null)
                foreach (var channel in target.channels)
                    if (channel.field.name == name) return channel.Evaluate(frame, layer).x;
            return fallback;
        }

        internal void Apply(HoPostLayer copy)
        {
            foreach (var channel in target.channels)
            {
                Vector4 value = channel.Evaluate(frame, copy, out bool written);
                if (written) channel.field.Write(copy, value);
            }
        }
    }
}
