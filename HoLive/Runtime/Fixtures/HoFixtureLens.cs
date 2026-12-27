using UnityEngine;

namespace HoLive.Fixtures
{
    /// <summary>One optical face in world space, independent of surface light and volume output.</summary>
    public readonly struct HoFixtureLens
    {
        public readonly Vector3 Center, Forward;
        public readonly float Radius, Power;
        public readonly Color Color;

        HoFixtureLens(Vector3 center, Vector3 forward, float radius, Color color, float power)
        {
            Center = center;
            Forward = forward;
            Radius = radius;
            Color = color;
            Power = power;
        }

        static readonly int Tint = Shader.PropertyToID("_BaseColor");
        static readonly int Gain = Shader.PropertyToID("_Intensity");
        static readonly int Cells = Shader.PropertyToID("_CellMap");
        static readonly int Alternate = Shader.PropertyToID("_CellColor");
        static readonly int High = Shader.PropertyToID("_CellMapHigh");

        /// <summary>
        /// Sample after Aim and Apply. Supply a reusable block to include PaintLens overrides.
        /// A multi-cell head is a single optical source. Its mask can turn the whole source off.
        /// This does not enable the Light, change the lens material or touch the cue.
        /// </summary>
        public static bool TryRead(HoFixture fixture, out HoFixtureLens face, MaterialPropertyBlock paint = null)
            => Read(fixture, out face, paint, false, out _);

        internal static bool Read(HoFixture fixture, out HoFixtureLens face, MaterialPropertyBlock paint,
            bool previewInitial, out HoLensCells cells)
        {
            cells = default;
            face = default;
            if (!fixture || !fixture.isActiveAndEnabled) return false;
            Renderer lens = fixture.lens;
            Transform emitter = fixture.emitter;
            if (!lens || !emitter || !lens.enabled || lens.forceRenderingOff || !lens.gameObject.activeInHierarchy)
                return false;

            if (paint != null) lens.GetPropertyBlock(paint);
            HoFixtureState state = fixture.LastState;
#if UNITY_EDITOR
            // On scene load a non-running fixture has no LastState. A painted zero still means blackout.
            if (previewInitial && fixture.applyOnEnable && paint != null && !paint.HasFloat(Gain) &&
                !Application.IsPlaying(fixture.gameObject))
                state = fixture.initial;
#endif
            cells = state.cells;
            float power = state.lensPower;
            Color color = state.color;
            if (paint != null)
            {
                if (paint.HasFloat(Gain)) power = paint.GetFloat(Gain);
                if (paint.HasColor(Tint)) color = paint.GetColor(Tint);
                if (paint.HasVector(Cells))
                {
                    Vector4 mask = paint.GetVector(Cells);
                    Vector4 hi = mask.x > 24 && paint.HasVector(High) ? paint.GetVector(High) : Vector4.zero;
                    int on = (int)mask.y | (int)hi.x << 24;
                    int alt = (int)mask.z | (int)hi.y << 24;
                    cells = new HoLensCells(on, alt, alt != 0 ? paint.GetColor(Alternate) : Color.black, mask.w);
                }
            }
            bool dark = cells.mix >= 1 && (cells.onMask & ((1 << fixture.CellCount) - 1)) == 0;
            if (dark || !float.IsFinite(power) || power <= 0) return false;

            float radius = HoFixtureAperture.Measure(lens, emitter);
            if (radius <= 0) return false;
            Bounds bounds = lens.localBounds;
            Matrix4x4 matrix = lens.localToWorldMatrix;
            Vector3 axis = emitter.forward;
            Vector3 center = matrix.MultiplyPoint3x4(bounds.center);
            // Sample just beyond the front cap to avoid self-occlusion on curved glass.
            float cap = Mathf.Abs(Vector3.Dot(matrix.MultiplyVector(Vector3.forward * bounds.extents.z), axis));
            face = new HoFixtureLens(center + (cap + .001f) * axis, axis, radius, color, power);
            return true;
        }

        /// <summary>Cosine of the viewing angle. A head pointing at the camera returns one.</summary>
        public float Facing(Vector3 viewer) => Vector3.Dot(Forward, (viewer - Center).normalized);

        /// <summary>Unit-peak linear tint for an optical layer whose strength is supplied separately.</summary>
        public Color LinearTint
        {
            get
            {
                Color linear = Color.linear;
                return linear / Mathf.Max(linear.maxColorComponent, .001f);
            }
        }

        /// <summary>
        /// Broad star response and optionally tighter halo. Multiply the source strength by the
        /// return value and apply glowScale only to its halo. This never dims the physical lens.
        /// </summary>
        public float Response(Vector3 viewer, float narrowMix, out float glowScale, float exponent = 8.35f)
        {
            float cosine = Mathf.Clamp01(Facing(viewer));
            float wide = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.035f, .86f, cosine));
            float narrow = Mathf.Pow(cosine, float.IsFinite(exponent) ? Mathf.Max(1, exponent) : 8.35f);
            glowScale = Mathf.Lerp(1, narrow / Mathf.Max(.001f, wide),
                float.IsFinite(narrowMix) ? Mathf.Clamp01(narrowMix) : 0);
            return wide;
        }

        /// <summary>Match the old visible beam width at a given distance. Angles are full angles in degrees.</summary>
        public static float MatchBeamAngle(float angle, float radius, float distance, float minimumSlopeRatio = 0)
        {
            if (!float.IsFinite(angle) || angle <= 0 || angle >= 180) return 0;
            if (!(radius > 0) || !(distance > 0) || !float.IsFinite(radius) || !float.IsFinite(distance))
                return angle;
            float slope = Mathf.Tan(angle * Mathf.Deg2Rad * .5f);
            float bound = float.IsFinite(minimumSlopeRatio) ? Mathf.Clamp01(minimumSlopeRatio) : 0;
            // A zero air angle tells the volume to use the surface light's cone.
            float target = Mathf.Max(slope * bound, slope - radius / distance);
            return Mathf.Clamp(2 * Mathf.Rad2Deg * Mathf.Atan(target), .1f, 179);
        }
    }
}
