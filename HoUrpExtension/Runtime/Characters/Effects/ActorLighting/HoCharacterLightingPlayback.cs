using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HoUrpExtension.PostProcessing;
using UnityEngine;

namespace HoUrpExtension.CharacterSpecialization
{
    /// <summary>One camera and one actor per binding. Uses the same clip and overlap rules as Ho Post.</summary>
    public sealed class HoCharacterLightingPlayback : IDisposable
    {
        private const string Effect = "CharacterLight";
        private static readonly HoPostField[] Fields =
        {
            new("intensity", 0, 64, HoPostField.Kind.Number),
            new("colorLinear", 0, 64, HoPostField.Kind.LinearRgb),
            new("normalInfluence", 0, 1, HoPostField.Kind.Number),
            new("azimuth", -180, 180, HoPostField.Kind.Degrees),
            new("elevation", -90, 90, HoPostField.Kind.Number)
        };

        private static ConditionalWeakTable<Camera, ConditionalWeakTable<HoCharacterLighting, HoCharacterLightingPlayback>> bindings = new();
        private readonly Dictionary<string, List<HoPostChannel>> channels = new(StringComparer.Ordinal);
        private readonly HoCharacterLighting actor;
        private readonly Camera camera;
        private readonly int numerator, denominator;
        public double Frame { get; private set; }
        public bool IsBound => actor && camera && ReferenceEquals(Find(camera, actor), this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => bindings = new();

        private static bool CanUse(HoCharacterLight light, string field) =>
            !light.direction || field is not ("azimuth" or "elevation");

        public static string Describe(HoCharacterLighting actor)
        {
            if (!actor) throw new ArgumentNullException(nameof(actor));
            var inventory = new HoPostTimeline.Inventory { enabled = actor.isActiveAndEnabled, overridesLayers = true };
            Add(actor.Key);
            foreach (var fill in actor.Fills) Add(fill);
            return JsonUtility.ToJson(inventory, true);

            void Add(HoCharacterLight light)
            {
                if (light == null) return;
                var row = new HoPostTimeline.LayerInfo
                {
                    layerId = light.Id, name = string.IsNullOrWhiteSpace(light.label) ? light.Id : light.label,
                    effect = Effect, enabled = light.enabled,
                    access = "fields", mask = true
                };
                var values = new Values(light);
                foreach (var field in Fields)
                    if (CanUse(light, field.name)) row.AddField(field, values.Read(field.name), true);
                inventory.layers.Add(row);
            }
        }

        public static HoCharacterLightingPlayback Bind(Camera camera, HoCharacterLighting actor, HoPostTimeline timeline)
        {
            if (!actor) throw new ArgumentNullException(nameof(actor));
            if (!camera) throw new ArgumentNullException(nameof(camera));
            if (timeline == null) throw new ArgumentNullException(nameof(timeline));
            if (Find(camera, actor) != null)
                throw new InvalidOperationException("Dispose the current camera/actor lighting binding first.");
            var playback = new HoCharacterLightingPlayback(camera, actor, timeline);
            bindings.GetOrCreateValue(camera).Add(actor, playback);
            return playback;
        }

        private HoCharacterLightingPlayback(Camera camera, HoCharacterLighting actor, HoPostTimeline timeline)
        {
            this.camera = camera;
            this.actor = actor;
            timeline.ValidateHeader(characterLights: true);
            numerator = timeline.fpsNum;
            denominator = timeline.fpsDen;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var builders = new Dictionary<(string light, string field), HoPostChannel.Builder>();
            for (int i = 0; i < timeline.tracks.Length; ++i)
            {
                var track = timeline.tracks[i];
                string path = $"tracks[{i}]";
                if (track == null || string.IsNullOrWhiteSpace(track.id) || !ids.Add(track.id))
                    throw new FormatException($"{path}.id is missing or duplicated.");
                var light = actor.FindLight(track.layerId);
                if (light == null || track.effect != Effect)
                    throw new FormatException($"{path} must address a {Effect} on this actor.");
                var field = Array.Find(Fields, f => f.name == track.field);
                if (field == null || !CanUse(light, track.field))
                    throw new FormatException($"{path}.field '{track.field}' unavailable for light '{light.Id}'.");
                var key = (light.Id, field.name);
                if (!builders.TryGetValue(key, out var builder))
                    builders.Add(key, builder = new HoPostChannel.Builder(field));
                builder.Add(track, path);
            }
            foreach (var pair in builders)
            {
                if (!channels.TryGetValue(pair.Key.light, out var list))
                    channels.Add(pair.Key.light, list = new List<HoPostChannel>());
                list.Add(pair.Value.Build());
            }
        }

        public void Sample(double seconds) => SetFrame(seconds * numerator / denominator);

        public void SetFrame(double frame)
        {
            if (!IsBound) throw new ObjectDisposedException(nameof(HoCharacterLightingPlayback));
            if (!double.IsFinite(frame)) throw new ArgumentOutOfRangeException(nameof(frame));
            Frame = HoPostClock.Snap(Math.Max(0, frame));
        }

        public void Dispose()
        {
            if (bindings.TryGetValue(camera, out var map) && map.TryGetValue(actor, out var bound) &&
                ReferenceEquals(bound, this)) map.Remove(actor);
        }

        internal static HoCharacterLightingPlayback Find(Camera camera, HoCharacterLighting actor) =>
            bindings.TryGetValue(camera, out var map) && map.TryGetValue(actor, out var result) ? result : null;

        internal struct Values
        {
            internal float intensity, normalInfluence;
            internal Vector3 color;
            internal Vector2 angles;

            internal Values(HoCharacterLight light)
            {
                intensity = light.intensity;
                normalInfluence = light.normalInfluence;
                var c = QualitySettings.activeColorSpace == ColorSpace.Linear ? light.color.linear : light.color;
                color = new Vector3(c.r, c.g, c.b);
                angles = light.cameraAngles;
            }

            internal Vector4 Read(string field) => field switch
            {
                "intensity" => new Vector4(intensity, 0, 0, 0),
                "colorLinear" => color,
                "normalInfluence" => new Vector4(normalInfluence, 0, 0, 0),
                "azimuth" => new Vector4(angles.x, 0, 0, 0),
                "elevation" => new Vector4(angles.y, 0, 0, 0),
                _ => throw new ArgumentOutOfRangeException(nameof(field))
            };
        }

        internal void Apply(HoCharacterLight light, ref Values values)
        {
            if (string.IsNullOrEmpty(light.Id) || !channels.TryGetValue(light.Id, out var tracks)) return;
            foreach (var track in tracks)
            {
                var field = track.field.name;
                if (!CanUse(light, field)) continue;
                Vector4 value = track.Evaluate(Frame, values.Read(field), out _);
                switch (field)
                {
                    case "intensity": values.intensity = value.x; break;
                    case "colorLinear": values.color = value; break;
                    case "normalInfluence": values.normalInfluence = value.x; break;
                    case "azimuth": values.angles.x = value.x; break;
                    case "elevation": values.angles.y = value.x; break;
                }
            }
        }
    }
}
