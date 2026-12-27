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
            // A free-form local note, resolved only at compile time. Never infer it from the display name.
            public string bindingKey;
            public bool optional;
            public int priority, order;
            public Clip[] clips;
        }

        [Serializable]
        public sealed class Clip
        {
            public string id, op;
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

        internal void ValidateHeader(bool characterLights = false)
        {
            if (version is not (1 or 2) || fpsNum <= 0 || fpsDen <= 0 || tracks == null || tracks.Length == 0)
                throw new FormatException("Expected post timeline version 1 or 2, positive fpsNum/fpsDen and at least one track.");
            // Earlier players ignore unknown JSON properties. Require v2 to prevent relative
            // operands from silently becoming absolute keys when played by a v1 reader.
            for (int i = 0; i < tracks.Length; i++)
            {
                var track = tracks[i];
                if (track == null) throw new FormatException($"tracks[{i}] is null.");
                bool byKey = !string.IsNullOrWhiteSpace(track.bindingKey);
                bool byId = !string.IsNullOrWhiteSpace(track.layerId);
                if (byKey == byId)
                    throw new FormatException($"tracks[{i}] needs exactly one of layerId and bindingKey.");
                if (characterLights && (byKey || track.optional))
                    throw new FormatException($"tracks[{i}] must address a character light by its ID.");
                if (version != 1) continue;
                if (byKey || track.optional)
                    throw new FormatException($"tracks[{i}] needs version 2 for bindingKey or optional.");
                if (track.clips == null) continue;
                foreach (var clip in track.clips)
                    if (!string.IsNullOrEmpty(clip?.op))
                        throw new FormatException($"tracks[{i}] needs version 2 for clip operations.");
            }
        }

        [Serializable] internal sealed class Inventory
        {
            public int version = 1;
            public bool enabled, overridesLayers;
            public List<LayerInfo> layers = new();
        }

        [Serializable] internal sealed class LayerInfo
        {
            public string layerId, bindingKey, name, effect;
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
                    layerId = layer.Id, bindingKey = layer.bindingKey, name = layer.name,
                    effect = layer.effect.ToString(), enabled = layer.enabled,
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
        public IReadOnlyList<string> SkippedTrackIds { get; }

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
            var notes = new Dictionary<string, HoPostLayer>(StringComparer.Ordinal);
            List<string> skipped = null;
            foreach (var layer in Layers(source))
            {
                if (layer == null) continue;
                if (string.IsNullOrWhiteSpace(layer.Id) || !layers.TryAdd(layer.Id, layer))
                    throw new FormatException($"Missing or duplicate post layer ID '{layer.Id}'.");
                if (timeline.version == 1 || string.IsNullOrWhiteSpace(layer.bindingKey)) continue;
                // Repeated notes are harmless until a track actually asks for one.
                string note = layer.bindingKey.Trim();
                if (!notes.TryAdd(note, layer)) notes[note] = null;
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var channels = new Dictionary<(string id, string field), HoPostChannel.Builder>();
            for (int i = 0; i < timeline.tracks.Length; i++)
            {
                var track = timeline.tracks[i];
                string path = $"tracks[{i}]";
                if (string.IsNullOrWhiteSpace(track.id) || !ids.Add(track.id))
                    throw new FormatException($"{path}.id is missing or duplicated.");
                bool byNote = !string.IsNullOrWhiteSpace(track.bindingKey);
                string address = byNote ? track.bindingKey.Trim() : track.layerId;
                if (!(byNote ? notes : layers).TryGetValue(address, out var layer))
                {
                    if (!track.optional)
                        throw new FormatException($"{path}.{(byNote ? "bindingKey" : "layerId")} '{address}' not found.");
                    // Optional only tolerates an absent layer. Validate the authored curve even
                    // on a stage where it cannot be bound, including the field's type and limits.
                    if (!Enum.TryParse(track.effect, out HoPostEffect effect) || effect.ToString() != track.effect ||
                        HoPostFields.Find(new HoPostLayer { effect = effect }, track.field) is not { } missingField)
                        throw new FormatException($"{path}.field '{track.field}' unavailable for {track.effect}.");
                    new HoPostChannel.Builder(missingField).Add(track, path);
                    (skipped ??= new List<string>()).Add(track.id);
                    continue;
                }
                if (layer == null)
                    throw new FormatException($"{path}.bindingKey '{address}' is ambiguous in this volume.");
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
            SkippedTrackIds = skipped == null ? Array.Empty<string>() : skipped.AsReadOnly();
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
