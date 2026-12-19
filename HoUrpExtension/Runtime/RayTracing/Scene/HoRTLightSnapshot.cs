using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoUrpExtension.RT
{
    internal enum HoRTLightOrder
    {
        InstanceId,
        LocalThenDirectional
    }

    // The arrays belong to the recorded pass. They must survive a camera switch.
    internal readonly struct HoRTLightInputs
    {
        internal readonly HoRTAnalyticLight[] values;
        internal readonly Light[] keys;
        internal readonly int count, localCount, excluded, signature;

        internal HoRTLightInputs(HoRTAnalyticLight[] values, Light[] keys, int count, int localCount,
            int excluded, int signature)
        {
            this.values = values;
            this.keys = keys;
            this.count = count;
            this.localCount = localCount;
            this.excluded = excluded;
            this.signature = signature;
        }
    }

    // One snapshot per camera invocation. Shadow-only requests never enumerate lights here.
    internal sealed class HoRTLightSnapshot
    {
        private readonly List<(int layer, Light light, HoRTAnalyticLight value, bool supported)> lights = new();
        private bool captured;

        internal void Reset()
        {
            lights.Clear();
            captured = false;
        }

        internal HoRTLightInputs Select(int layerMask, HoRTLightOrder order)
        {
            if (!captured) Capture();

            int count = 0, localCount = 0, excluded = 0;
            foreach (var entry in lights)
            {
                if ((entry.layer & layerMask) == 0) continue;
                if (!entry.supported)
                {
                    excluded++;
                    continue;
                }
                count++;
                if (!entry.value.IsDirectional) localCount++;
            }

            bool groupDirectional = order == HoRTLightOrder.LocalThenDirectional;
            // The shader needs a valid buffer binding even when no lights passed the filter.
            var values = new HoRTAnalyticLight[Math.Max(count, 1)];
            var keys = groupDirectional ? new Light[count] : Array.Empty<Light>();
            int next = 0, directional = localCount, signature = 0;
            foreach (var entry in lights)
            {
                if (!entry.supported || (entry.layer & layerMask) == 0) continue;
                var value = entry.value;
                if (groupDirectional)
                {
                    // RTXDI's local and infinite ranges must stay contiguous. Preserve
                    // instance order within each range for identity-based temporal maps.
                    int slot = value.IsDirectional ? directional++ : next++;
                    keys[slot] = entry.light;
                    values[slot] = value;
                }
                else
                {
                    values[next++] = value;
                    unchecked
                    {
                        signature = signature * 397 ^ entry.light.GetInstanceID();
                        signature = signature * 397 ^ value.positionRange.GetHashCode();
                        signature = signature * 397 ^ value.radianceType.GetHashCode();
                        signature = signature * 397 ^ value.directionOuter.GetHashCode();
                        signature = signature * 397 ^ value.innerShadow.GetHashCode();
                    }
                }
            }
            return new HoRTLightInputs(values, keys, count, localCount, excluded, signature);
        }

        private void Capture()
        {
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.InstanceID))
            {
                if (!light.isActiveAndEnabled) continue;
                bool supported = Supports(light);
                lights.Add((1 << light.gameObject.layer, light, supported ? Encode(light) : default, supported));
            }
            captured = true;
        }

        private static bool Supports(Light light)
        {
            if (light.type != LightType.Directional && light.type != LightType.Point && light.type != LightType.Spot)
                return false;
            if (light.cookie != null || light.cullingMask != -1) return false;
#if UNITY_EDITOR
            // Before baking, the requested mode is the authoritative value in the Editor.
            return light.lightmapBakeType != LightmapBakeType.Baked;
#else
            return light.bakingOutput.lightmapBakeType != LightmapBakeType.Baked;
#endif
        }

        private static HoRTAnalyticLight Encode(Light light)
        {
            var color = QualitySettings.activeColorSpace == ColorSpace.Linear ? light.color.linear : light.color;
            if (light.useColorTemperature) color *= Mathf.CorrelatedColorTemperatureToRGB(light.colorTemperature);
            color *= Mathf.Max(0, light.intensity);
            Vector3 position = light.transform.position;
            Vector3 direction = light.transform.forward;
            int type = light.type == LightType.Point ? 0 : light.type == LightType.Spot ? 1 : 2;
            return new HoRTAnalyticLight
            {
                positionRange = new Vector4(position.x, position.y, position.z, Mathf.Max(.001f, light.range)),
                radianceType = new Vector4(color.r, color.g, color.b, type),
                directionOuter = new Vector4(direction.x, direction.y, direction.z, Mathf.Cos(light.spotAngle * Mathf.Deg2Rad * .5f)),
                innerShadow = new Vector4(Mathf.Cos(light.innerSpotAngle * Mathf.Deg2Rad * .5f), 0, 0, 0)
            };
        }
    }
}
