using System;
using UnityEngine;
using HoLive.Fixtures;
using V = UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace HoLive.Structures
{
    /// <summary>Local coordinates for one straight section or horizontal arc, in metres.
    /// Width measures the centres of opposite tubes. A full ring runs from +Z toward +X.
    /// Vertical spans default to a +Z reference up vector.</summary>
    public readonly struct HoTrussPath
    {
        readonly V origin, direction, sideAxis;
        readonly float startAngle, sweepAngle;
        public readonly float Width, Length, Radius;
        public readonly V Up;
        public bool Circular => Radius > 0;
        public bool Closed => Circular && Abs(sweepAngle) == 360;

        internal HoTrussPath(V start, V end, float width, V up)
        {
            origin = start;
            direction = (end - start).normalized;
            Length = (end - start).magnitude;
            Width = width;
            if (up.sqrMagnitude < 1e-10f)
                up = Abs(direction.y) > .999f ? V.forward : V.up;
            sideAxis = V.Cross(direction, up.normalized).normalized;
            if (sideAxis.sqrMagnitude < .5f)
                throw new ArgumentException("The truss up vector must not be parallel to the span.", nameof(up));
            Up = V.Cross(sideAxis, direction);
            Radius = startAngle = sweepAngle = 0;
        }

        internal HoTrussPath(V center, float radius, float width, float start, float sweep)
        {
            origin = center;
            direction = sideAxis = V.zero;
            Up = V.up;
            Radius = radius;
            Width = width;
            startAngle = start % 360;
            sweepAngle = sweep;
            Length = radius * Abs(sweep) * Deg2Rad;
        }

        float Radians(float t)
        {
            t = Clamp01(t);
            if (Closed && t >= 1) t = 0;
            return (startAngle + sweepAngle * t) * Deg2Rad;
        }

        public V Tangent(float t)
        {
            if (!Circular) return direction;
            float r = Radians(t);
            return new V(Cos(r), 0, -Sin(r)) * Sign(sweepAngle);
        }

        V Side(float t)
        {
            if (!Circular) return sideAxis;
            float r = Radians(t);
            return new V(Sin(r), 0, Cos(r));
        }

        public V Center(float t) => Circular ? origin + Side(t) * Radius : origin + direction * (Clamp01(t) * Length);

        /// <summary>side +1 is outward on a ring, or cross(tangent, up) on a span.
        /// level -1 selects the lower chord. Both arguments allow zero for the midpoint.</summary>
        public V Chord(float t, int side = 1, int level = -1)
            => Center(t) + (side * Side(t) + level * Up) * (.5f * Width);

        /// <summary>Root position for a hanging HoFixture. On a tight curve optionally supply
        /// half the fixture's clamp spacing in unscaled metres to seat both on the circular rail.</summary>
        public V ClampRoot(float t, int side = 1, float scale = 1f, float clampHalfSpan = 0)
        {
            if (side != -1 && side != 1) throw new ArgumentOutOfRangeException(nameof(side));
            if (!(scale > 0) || float.IsInfinity(scale)) throw new ArgumentOutOfRangeException(nameof(scale));
            if (!(clampHalfSpan >= 0)) throw new ArgumentOutOfRangeException(nameof(clampHalfSpan));
            V p = Chord(t, side) + Up * (HoFixtureGeometry.ClampCentreY * scale);
            if (Circular && clampHalfSpan > 0)
            {
                float r = Radius + .5f * Width * side, x = scale * clampHalfSpan;
                if (!(x < r)) throw new ArgumentOutOfRangeException(nameof(clampHalfSpan));
                p -= Side(t) * (r - Sqrt(r * r - x * x));
            }
            return p;
        }

        /// <summary>Apply as the complete root rotation. Local X follows the rail and local Y hangs down.</summary>
        public Quaternion ClampRotation(float t) => Quaternion.LookRotation(V.Cross(Tangent(t), -Up), -Up);
    }
}
