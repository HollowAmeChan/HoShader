using System.Reflection;
using HoUrpExtension.VolumeLight;
using UnityEngine;

namespace HoLive.Fixtures
{
    /// <summary>Opt in to a circular volume aperture inscribed in the luminous face.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(HoFixture))]
    [AddComponentMenu("HoLive/Fixture Aperture")]
    public sealed class HoFixtureAperture : MonoBehaviour
    {
        // Older HoUrpExtension checkouts have the same package version, but no aperture.
        // Bind once. A steady beam does not box, read or write a field through reflection.
        static readonly FieldInfo Radius = typeof(HoVolumeLightSource).GetField("apertureRadius", BindingFlags.Public | BindingFlags.Instance);
        public static bool Supported { get; } = Radius?.FieldType == typeof(float);

        HoFixture fixture;
        HoVolumeLightSource assigned;
        float lastRadius;

        /// <summary>Project the two lens half-axes onto the light exit plane, in world metres.</summary>
        public static float Measure(Renderer lens, Transform emitter)
        {
            if (!lens || !emitter) return 0;
            Vector3 e = lens.localBounds.extents;
            var matrix = lens.localToWorldMatrix;
            Vector3 n = emitter.forward;
            Vector3 x = Vector3.ProjectOnPlane(matrix.MultiplyVector(Vector3.right * e.x), n);
            Vector3 y = Vector3.ProjectOnPlane(matrix.MultiplyVector(Vector3.up * e.y), n);

            // Minor semi-axis of the transformed ellipse. The axes can cease to be
            // orthogonal when pan/tilt rotates under a non-uniformly scaled truss.
            float a = x.sqrMagnitude, b = y.sqrMagnitude, c = Vector3.Dot(x, y);
            float majorSq = .5f * (a + b + Mathf.Sqrt((a - b) * (a - b) + 4 * c * c));
            if (!(majorSq > 0)) return 0;
            float radius = Mathf.Abs(Vector3.Dot(Vector3.Cross(x, y), n)) / Mathf.Sqrt(majorSq);
            return float.IsFinite(radius) ? radius : 0;
        }

        void OnEnable()
        {
            fixture = GetComponent<HoFixture>();
            fixture.aperture = this;
            Refresh();
        }

        void OnDisable()
        {
            if (fixture && fixture.aperture == this) fixture.aperture = null;
            if (!enabled && assigned && Supported) Radius.SetValue(assigned, 0f);
            assigned = null;
        }

        // Also follow manual scaling in Scene view and animations without a cue track.
        void LateUpdate() => Sync();

        /// <summary>Force a fresh measurement, including for inactive, newly built fixtures.</summary>
        public void Refresh()
        {
            if (!fixture) fixture = GetComponent<HoFixture>();
            assigned = null;
            Sync();
        }

        internal void Sync()
        {
            if (!enabled || !Supported || !fixture || !fixture.volume) return;
            var source = fixture.volume;
            float radius = Measure(fixture.lens, source.transform);
            if (assigned == source && Mathf.Approximately(radius, lastRadius)) return;
            Radius.SetValue(source, radius);
            assigned = source;
            lastRadius = radius;
        }
    }
}
