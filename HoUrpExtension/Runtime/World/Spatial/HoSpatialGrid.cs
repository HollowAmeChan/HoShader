using System;
using UnityEngine;

namespace HoUrpExtension.Spatial
{
    // A fixed lattice in region coordinates. The transform can include non-uniform scale.
    [Serializable]
    internal struct HoSpatialGrid
    {
        public Vector3 origin;
        public Vector3 step;
        public Vector3Int count;

        public long Bytes => (long)count.x * count.y * count.z;
        public Vector3 InverseSize => new(1 / (step.x * count.x), 1 / (step.y * count.y), 1 / (step.z * count.z));

        // Maximum projection of a finite cone intersected with a sphere along a unit axis.
        private static float Extent(float cosine, float angle)
        {
            if (angle >= Mathf.PI) return 1;
            float separation = Mathf.Acos(Mathf.Clamp(cosine, -1, 1)) - angle;
            return Mathf.Clamp01(Mathf.Cos(Mathf.Max(0, separation)));
        }

        internal static bool TryCreate(Matrix4x4 localToWorld, Vector3 size, float spacing, Light light, out HoSpatialGrid grid)
        {
            grid = default;
            if (!light || (light.type != LightType.Point && light.type != LightType.Spot) ||
                !float.IsFinite(spacing) || spacing <= 0 || !(light.range > 0) ||
                !(Mathf.Abs(localToWorld.determinant) > 1e-10f))
                return false;

            var inverse = localToWorld.inverse;
            var p = inverse.MultiplyPoint3x4(light.transform.position);
            var direction = light.transform.forward;
            float angle = light.type == LightType.Point ? Mathf.PI : light.spotAngle * Mathf.Deg2Rad * .5f;
            for (int i = 0; i < 3; i++)
            {
                float h = spacing / ((Vector3)localToWorld.GetColumn(i)).magnitude;
                Vector3 axis = inverse.GetRow(i);
                float distance = light.range * axis.magnitude;
                float cosine = Vector3.Dot(axis.normalized, direction);
                float half = size[i] * .5f;
                float lo = Mathf.Max(-half, p[i] - distance * Extent(-cosine, angle));
                float hi = Mathf.Min(half, p[i] + distance * Extent(cosine, angle));
                if (!(h > 0 && hi > lo && size[i] / h < 1e7f) || !float.IsFinite(h))
                    return false;
                // Anchor to the region, not to a moving camera or the light's crop.
                int first = Mathf.Max(0, Mathf.FloorToInt((lo + half) / h) - 1);
                int end = Mathf.Min(Mathf.CeilToInt(size[i] / h), Mathf.CeilToInt((hi + half) / h) + 1);
                if (end <= first || end - first > 2048)
                    return false;
                grid.origin[i] = first * h - half;
                grid.step[i] = h;
                grid.count[i] = end - first;
            }
            return true;
        }
    }
}
