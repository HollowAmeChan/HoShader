using System;
using HoUrpExtension.AttributeComposite;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoUrpExtension.CharacterSpecialization
{
    // Per camera, per graph. The first 256 entries map AC scopes to contiguous source ranges.
    // Every light stores world direction + normal weight, selection + ramp mode, then its RGB ramp.
    internal sealed class HoCharacterLightingFrame : ContextItem
    {
        internal const int ScopeCount = 256;
        internal const int RampSamples = 32;
        internal const int Stride = 2 + RampSamples;
        internal Vector4[] table = new Vector4[ScopeCount + 8 * Stride];
        internal int count;
        internal Vector4[] keys;
        internal bool hasKeys;

        public override void Reset()
        {
            count = 0;
            hasKeys = false;
        }

        internal bool Capture(Camera camera, bool collectKeys)
        {
            count = ScopeCount;
            Array.Clear(table, 0, ScopeCount);
            hasKeys = false;
            foreach (var actor in HoCharacterLighting.Active)
            {
                if (!actor || !actor.isActiveAndEnabled) continue;
                var owner = actor.Owner;
                if (!HoACSurfaceCatalog.TryGetScope(owner, out int scope)) continue;

                int first = count;
                var playback = HoCharacterLightingPlayback.Find(camera, actor);
                if (Append(camera, owner, actor.Key, playback) && collectKeys && actor.followKey)
                {
                    if (!hasKeys)
                    {
                        keys ??= new Vector4[ScopeCount];
                        Array.Clear(keys, 0, ScopeCount);
                        hasKeys = true;
                    }
                    Vector4 key = table[first];
                    key.w = 1;
                    keys[scope] = key;
                }
                for (int i = 0; i < actor.Fills.Count; ++i)
                    Append(camera, owner, actor.Fills[i], playback);
                if (count != first) table[scope] = new Vector4(first, count, 0, 0);
            }
            return count > ScopeCount;
        }

        private bool Append(Camera camera, ObjectBuffer.HoObjectBufferGroup owner, HoCharacterLight light,
            HoCharacterLightingPlayback playback)
        {
            if (light == null || !light.enabled || light.ramp == null) return false;
            var values = new HoCharacterLightingPlayback.Values(light);
            playback?.Apply(light, ref values);
            if (!(values.intensity > 0) || !float.IsFinite(values.intensity) || !float.IsFinite(values.normalInfluence))
                return false;
            int selection = 0;
            if (!string.IsNullOrEmpty(light.selectionId))
            {
                selection = HoACSurfaceCatalog.ResolveLocalSelection(owner, light.selectionId);
                if (selection <= 0) return false;
            }

            if (light.direction == null && (!float.IsFinite(values.angles.x) || !float.IsFinite(values.angles.y)))
                return false;
            Vector3 direction = light.LightDirection(camera, values.angles);
            if (!float.IsFinite(direction.sqrMagnitude) || direction.sqrMagnitude < .0001f) return false;
            Vector3 rgb = values.color * values.intensity;
            if (!Finite(rgb)) return false;
            rgb = Vector3.Max(Vector3.zero, rgb);
            if (rgb.x <= 0 && rgb.y <= 0 && rgb.z <= 0) return false;

            if (count + Stride > table.Length) Array.Resize(ref table, table.Length * 2);
            table[count] = new Vector4(direction.x, direction.y, direction.z, Mathf.Clamp01(values.normalInfluence));
            table[count + 1] = new Vector4(selection, light.ramp.mode == GradientMode.Fixed ? 1 : 0, 0, 0);
            bool contributes = false;
            for (int i = 0; i < RampSamples; i++)
            {
                Color sample = light.ramp.Evaluate(i / (RampSamples - 1f));
                Vector3 value = Vector3.Scale(rgb, new Vector3(sample.r, sample.g, sample.b)) * Mathf.Clamp01(sample.a);
                if (!Finite(value)) return false;
                value = Vector3.Max(Vector3.zero, value);
                contributes |= value.x > 0 || value.y > 0 || value.z > 0;
                table[count + 2 + i] = value;
            }
            if (!contributes) return false;
            count += Stride;
            return true;
        }

        private static bool Finite(Vector3 value) =>
            float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }
}
