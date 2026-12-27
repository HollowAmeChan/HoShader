using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    /// <summary>Versioned, script-authored automation. Each track controls one field on one layer.</summary>
    [Serializable]
    public sealed class HoPostTimeline
    {
        public int version = 1;
        public int fpsNum = 30, fpsDen = 1;
        public Track[] tracks;

        [Serializable]
        public sealed class Track
        {
            public string id, layerId, effect, field;
            public int priority, order;
            public Clip[] clips;
        }

        [Serializable]
        public sealed class Clip
        {
            public string id;
            public int start, end, fadeIn, fadeOut;
            public bool smooth;
            public float weight = 1;
            public float[] value, to;
        }

        public static HoPostTimeline Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new FormatException("Empty post timeline.");
            var timeline = new HoPostTimeline { version = 0, fpsNum = 0, fpsDen = 0 };
            JsonUtility.FromJsonOverwrite(json, timeline);
            return timeline;
        }

        /// <summary>Validate all targets and copy the authored keys before changing any active binding.</summary>
        public HoPostPlan Compile(HoPostVolume source) => new(this, source);

        internal void ValidateHeader()
        {
            if (version != 1 || fpsNum <= 0 || fpsDen <= 0 || tracks == null || tracks.Length == 0)
                throw new FormatException("Expected post timeline version 1, positive fpsNum/fpsDen and at least one track.");
        }

        [Serializable] internal sealed class Inventory
        {
            public int version = 1;
            public bool enabled, overridesLayers;
            public List<LayerInfo> layers = new();
        }

        [Serializable] internal sealed class LayerInfo
        {
            public string layerId, name, effect;
            public bool enabled, mask, maskPreview, history, clock;
            public int passIndex;
            public string access;
            public List<FieldInfo> fields = new();

            internal void AddField(HoPostField parameter, Vector4 raw, bool active)
            {
                var data = new float[parameter.Size];
                for (int i = 0; i < data.Length; i++) data[i] = raw[i];
                fields.Add(new FieldInfo { field = parameter.name, kind = parameter.kind.ToString(),
                    activeInMode = active, min = parameter.min, max = parameter.max, value = data });
            }
        }

        [Serializable] internal sealed class FieldInfo
        {
            public string field, kind;
            public bool activeInMode;
            public float min, max;
            public float[] value;
        }

        /// <summary>Machine-readable authoring inventory. An empty field list means this layer is read-only.</summary>
        public static string Describe(HoPostVolume source)
        {
            var layers = HoPostPlan.Layers(source);
            var inventory = new Inventory
            {
                enabled = HoVolumeActivation.IsEnabled(source, source.Enable),
                overridesLayers = source.layers.overrideState
            };
            foreach (var layer in layers)
            {
                if (layer == null) continue;
                bool writable = HoPostFields.Supported(layer);
                var row = new LayerInfo
                {
                    layerId = layer.Id, name = layer.name, effect = layer.effect.ToString(), enabled = layer.enabled,
                    passIndex = layer.passIndex, mask = layer.NeedsMask, maskPreview = layer.PreviewMask,
                    history = layer.effect is HoPostEffect.ChangeFrameRate or HoPostEffect.MotionBlur,
                    clock = writable && (layer.effect == HoPostEffect.MotionBlur || HoPostClock.UsesShaderTime(layer.effect)),
                    access = writable ? "fields" : HoPostCatalog.IsRTLightingEffect(layer.effect) ? "lighting" : "readOnly"
                };
                foreach (var parameter in HoPostFields.For(layer))
                    row.AddField(parameter, parameter.Read(layer), HoPostFields.ActiveInMode(layer, parameter.name));
                inventory.layers.Add(row);
            }
            return JsonUtility.ToJson(inventory, true);
        }
    }

    /// <summary>A compiled set of curves, bound to an explicit source volume. Never writes into the source.</summary>
    public sealed class HoPostPlan
    {
        internal sealed class Target
        {
            internal readonly string layerId;
            internal readonly HoPostEffect effect;
            internal readonly int pass;
            internal readonly List<HoPostChannel> channels = new();
            internal HoPostChannel intensity;

            internal Target(HoPostLayer source)
            {
                layerId = source.Id;
                effect = source.effect;
                pass = source.passIndex;
            }

            internal bool Matches(HoPostLayer item) =>
                item.effect == effect && item.passIndex == pass && HoPostFields.Supported(item);

            // An editor reset, undo or preset can replace the object and keep its ID.
            // Re-resolve against the chosen source. Never guess on duplicate IDs.
            internal HoPostLayer Find(HoPostVolume volume)
            {
                if (!volume || volume.layers?.value == null) return null;
                HoPostLayer match = null;
                foreach (var item in volume.layers.value)
                {
                    if (item == null || item.Id != layerId) continue;
                    if (match != null || !Matches(item))
                        return null;
                    match = item;
                }
                return match;
            }
        }

        internal readonly HoPostVolume source;
        internal readonly Dictionary<string, Target> targets = new(StringComparer.Ordinal);
        internal readonly int numerator, denominator;

        internal static List<HoPostLayer> Layers(HoPostVolume source)
        {
            if (!source || source.layers?.value == null)
                throw new ArgumentException("A live Ho Post volume with a layer list is required.", nameof(source));
            return source.layers.value;
        }

        internal HoPostPlan(HoPostTimeline timeline, HoPostVolume source)
        {
            this.source = source;
            numerator = timeline.fpsNum;
            denominator = timeline.fpsDen;
            timeline.ValidateHeader();

            var layers = new Dictionary<string, HoPostLayer>(StringComparer.Ordinal);
            foreach (var layer in Layers(source))
            {
                if (layer == null) continue;
                if (string.IsNullOrWhiteSpace(layer.Id) || !layers.TryAdd(layer.Id, layer))
                    throw new FormatException($"Missing or duplicate post layer ID '{layer.Id}'.");
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var channels = new Dictionary<(string id, string field), HoPostChannel.Builder>();
            for (int i = 0; i < timeline.tracks.Length; i++)
            {
                var track = timeline.tracks[i];
                string path = $"tracks[{i}]";
                if (track == null || string.IsNullOrWhiteSpace(track.id) || !ids.Add(track.id))
                    throw new FormatException($"{path}.id is missing or duplicated.");
                if (string.IsNullOrWhiteSpace(track.layerId) || !layers.TryGetValue(track.layerId, out var layer))
                    throw new FormatException($"{path}.layerId '{track.layerId}' not found.");
                if (track.effect != layer.effect.ToString())
                    throw new FormatException($"{path}.effect '{track.effect}' does not match {layer.effect}.");
                var field = HoPostFields.Find(layer, track.field);
                if (field == null)
                    throw new FormatException($"{path}.field '{track.field}' unavailable for {track.effect} on layer {layer.Id}.");
                if (!targets.ContainsKey(layer.Id)) targets.Add(layer.Id, new Target(layer));
                var key = (layer.Id, field.name);
                if (!channels.TryGetValue(key, out var builder))
                    channels.Add(key, builder = new HoPostChannel.Builder(field));
                builder.Add(track, path);
            }
            foreach (var pair in channels)
            {
                var target = targets[pair.Key.id];
                var channel = pair.Value.Build();
                target.channels.Add(channel);
                if (pair.Key.field == "intensity") target.intensity = channel;
            }
        }

        public HoPostPlayback Bind(Camera camera) => new(camera, this);

        /// <summary>Inspect an animated field without advancing the camera or modifying its profile.</summary>
        public bool TryEvaluate(double frame, string layerId, string field, out Vector4 value)
        {
            if (!double.IsFinite(frame) || frame < 0) throw new ArgumentOutOfRangeException(nameof(frame));
            value = default;
            if (layerId == null || !targets.TryGetValue(layerId, out var target)) return false;
            var layer = target.Find(source);
            if (layer == null) return false;
            foreach (var channel in target.channels)
            {
                if (channel.field.name != field) continue;
                value = channel.Evaluate(frame, layer);
                return true;
            }
            return false;
        }
    }
}
