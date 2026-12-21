using System;
using UnityEngine;
using System.IO;
using System.IO.Compression;

namespace HoUrpExtension.Spatial
{
    // Asset data never references scene objects. The region owns the scene bindings.
    [PreferBinarySerialization]
    public sealed class HoSpatialBake : ScriptableObject
    {
        internal const int CurrentVersion = 1;
        internal const int LightLimit = 4;
        internal const long Budget = 32L * 1024 * 1024;

        [SerializeField] internal int version;
        [SerializeField] internal Matrix4x4 localToWorld;
        [SerializeField] internal Vector3 regionSize;
        [SerializeField] internal float spacing;
        [SerializeField] internal bool renderingLayers;
        [SerializeField] internal string geometryHash;
        [SerializeField, HideInInspector] internal Field[] fields = Array.Empty<Field>();

        [Serializable]
        internal sealed class Field
        {
            public string key;
            public HoSpatialGrid grid;
            public HoSpatialLayout layout;
            internal long Bytes => layout.Bytes(grid.count);
            [SerializeField] internal byte[] packed;
            [SerializeField] internal Hash128 checksum;
            public Vector3 position, direction;
            public LightType type;
            public LightShadows shadows;
            public float range, angle, nearPlane, bias, normalBias;
            public int resolution, layers;
            public int renderingLayers;

            internal Field(Light light, int resolution, HoSpatialGrid grid, string key, byte[] samples, HoSpatialLayout layout = default)
            {
                this.key = key;
                this.grid = grid;
                this.layout = layout;
                if (samples == null || samples.LongLength != Bytes || Bytes <= 0 || Bytes > Budget)
                    throw new ArgumentException("Invalid visibility sample count.", nameof(samples));
                checksum = Hash128.Compute(samples);
                using var output = new MemoryStream();
                using (var deflate = new DeflateStream(output, System.IO.Compression.CompressionLevel.Optimal, true))
                    deflate.Write(samples, 0, samples.Length);
                packed = output.ToArray();
                position = light.transform.position;
                direction = light.transform.forward;
                type = light.type;
                shadows = light.shadows;
                range = light.range;
                angle = light.spotAngle;
                nearPlane = light.shadowNearPlane;
                bias = light.shadowBias;
                normalBias = light.shadowNormalBias;
                this.resolution = resolution;
                layers = light.cullingMask;
                renderingLayers = light.renderingLayerMask;
            }

            internal bool Matches(Light light, int currentResolution)
            {
                // Colour, intensity and shadow weight are still applied live.
                return light && type == light.type && shadows == light.shadows &&
                    position.Equals(light.transform.position) && range == light.range &&
                    (type != LightType.Spot || (direction.Equals(light.transform.forward) && angle == light.spotAngle)) &&
                    bias == light.shadowBias && normalBias == light.shadowNormalBias &&
                    nearPlane == light.shadowNearPlane && layers == light.cullingMask &&
                    renderingLayers == light.renderingLayerMask && currentResolution == resolution;
            }

            internal bool IsComplete(HoSpatialGrid expected)
            {
                return grid.count == expected.count && grid.origin.Equals(expected.origin) && grid.step.Equals(expected.step) &&
                    Bytes > 0 && Bytes <= Budget && packed != null && packed.Length > 0 && checksum.isValid;
            }

            // Pure managed work, also used by the editor to verify a saved asset.
            internal byte[] Unpack()
            {
                if (packed == null || packed.Length == 0 || Bytes <= 0 || Bytes > Budget) return null;
                try
                {
                    using var stream = new MemoryStream(packed, false);
                    using var deflate = new DeflateStream(stream, CompressionMode.Decompress);
                    var samples = new byte[(int)Bytes];
                    int offset = 0;
                    while (offset < samples.Length)
                    {
                        int n = deflate.Read(samples, offset, samples.Length - offset);
                        if (n == 0) return null;
                        offset += n;
                    }
                    return deflate.ReadByte() < 0 ? samples : null;
                }
                catch (InvalidDataException) { return null; }
                catch (IOException) { return null; }
            }

            internal bool Verify(byte[] samples)
            {
                return samples != null && samples.LongLength == Bytes && Hash128.Compute(samples) == checksum;
            }
        }

        internal bool WithinBudget()
        {
            if (fields == null || fields.Length == 0 || fields.Length > LightLimit) return false;
            long total = 0;
            foreach (var field in fields)
            {
                if (field == null || field.Bytes <= 0) return false;
                total += field.Bytes;
            }
            return total <= Budget;
        }

        internal bool Matches(Matrix4x4 transform, Vector3 size, float step, bool layers)
        {
            return version == CurrentVersion && WithinBudget() &&
                step == spacing && size.Equals(regionSize) && localToWorld.Equals(transform) && renderingLayers == layers;
        }
    }
}
