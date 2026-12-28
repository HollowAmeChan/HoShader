using System;
using UnityEngine;

namespace HoLive
{
    [Serializable]
    public sealed class HoFlareFragment
    {
        public string sprite;
        public Vector4 rect;
        public float scale;
        public Vector2 size;
        public Color tint;
        public float position, angle;
        public Vector2 anamorphic, offset;
        public bool rotate;
        public float speed, spin, center, centerAlpha, edge, edgeAlpha;
    }
    [Serializable]
    public class HoFlareProfile
    {
        public string name;
        public Vector3 position, forward;
        public Color tint;
        public float scale;
        public bool multiply, distanceScale, distanceFade;
        public float distance;
        public bool angleScale, angleFade;
        public float angle, fade, center;
        public bool edge;
        public float edgeRange, edgeBias;
        public HoFlareFragment[] fragments;
    }

    /// <summary>Project a timed optical atlas into the active view, without changing a Light.</summary>
    public static class HoFlareAtlas
    {
        public struct Quad
        {
            public Vector4 extent, origin, rect, tint;
        }

        static float Falloff(float t) => Mathf.Clamp01(1 - t);
        /// <summary>Append one light or an independent lens cue. Positions are normalized
        /// to the height of the sensor. Returns the number of visible candidate quads.
        /// The renderer performs the final depth rejection.</summary>
        public static int Append(Camera camera, HoFlareProfile flare, float time, Vector3 point, Vector3 forward,
            Color tint, float scale, Quad[] sprites, int start)
        {
            if (!camera || flare?.fragments == null || sprites == null || (uint)start >= sprites.Length)
                return 0;
            int elements = start;
            if (scale < .01f || flare.scale < .0001f || tint.a < .001f || tint.maxColorComponent < .001f)
                return 0;
            Vector3 p = camera.WorldToViewportPoint(point);
            if (p.z < camera.nearClipPlane)
                return 0;
            float border = Mathf.Max(Mathf.Abs(p.x - .5f), Mathf.Abs(p.y - .5f));
            float fade = Falloff(Mathf.Max(border - .5f, 0) / Mathf.Max(.00001f, flare.fade));
            if (fade <= 0)
                return 0;
            float distance = flare.distance <= 0 ? 1 : Falloff(p.z / flare.distance);
            float angle = flare.angle <= 0 ? 1 : Falloff(2 * Vector3.Angle(forward, camera.transform.position - point) / flare.angle);
            if (flare.angleFade)
                fade *= angle;
            if (flare.distanceFade)
                fade *= distance;
            if (fade <= .0001f)
                return 0;
            float size = flare.scale * (flare.multiply ? scale : 1) * (flare.distanceScale ? distance : 1) *
                (flare.angleScale ? angle : 1);
            if (size <= .00001f)
                return 0;
            float central = Falloff(border / Mathf.Max(.0001f, flare.center));
            float edge = flare.edge ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.5f - flare.edgeBias - flare.edgeRange,
                .5f - flare.edgeBias + flare.edgeRange, border)) : 0;
            var lens = new Vector2((p.x - .5f) * 2 * camera.aspect, (p.y - .5f) * 2);
            foreach (var item in flare.fragments)
            {
                if (item == null)
                    continue;
                Color color = item.tint * tint;
                color.a = (color.a + edge * item.edgeAlpha + central * item.centerAlpha) * fade;
                Color32 value = color;
                if (value.a == 0 || elements >= sprites.Length)
                    continue;
                Vector2 r = item.size * (item.scale * size * Mathf.Max(0, 1 + central * item.center + edge * item.edge));
                Vector2 xy = -item.position * lens;
                xy += Vector2.Scale(lens - xy, item.anamorphic) + item.offset;
                if (Mathf.Abs(xy.x) > camera.aspect + r.magnitude || Mathf.Abs(xy.y) > 1 + r.magnitude)
                    continue;
                float degrees = item.angle + (lens.x + lens.y) * item.speed + time * item.spin;
                if (item.rotate)
                    degrees += Mathf.Atan2(lens.y - xy.y, lens.x - xy.x) * Mathf.Rad2Deg;
                sprites[elements++] = new Quad
                {
                    extent = new Vector4(xy.x, xy.y, r.x, r.y),
                    origin = new Vector4(p.x, p.y, p.z, degrees * Mathf.Deg2Rad),
                    rect = item.rect,
                    tint = (Color)value
                };
            }
            return elements - start;
        }

    }
}
