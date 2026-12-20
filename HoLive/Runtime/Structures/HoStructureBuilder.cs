using System;
using UnityEngine;
using HoLive.Fixtures;
using static HoLive.Fixtures.HoFixtureFinish;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HoLive.Structures
{
    /// <summary>
    /// Accumulate a local-space rigging section, then bake one mesh per culling region.
    /// Coordinates are metres, all angles in degrees. Render with HoFixtureLibrary.finishes
    /// indexed by the returned Slots array. Generated meshes are owned by the caller.
    /// </summary>
    public sealed partial class HoStructureBuilder
    {
        public const float TubeRadius = .025f;
        static readonly int[] Signs = { -1, 1 };
        readonly FixtureMesh mesh;
        int components;
        public bool Compact => mesh.Compact;

        public HoStructureBuilder(bool compact = true) : this(compact, false) { }

        /// <summary>Keep distinct finishes on simplified geometry when colour is part of the silhouette.</summary>
        public HoStructureBuilder(bool compact, bool preserveFinishes)
        {
            mesh = new FixtureMesh(compact, preserveFinishes);
        }

        public HoFixturePart Build(string name)
        {
            if (components == 0) throw new InvalidOperationException("A structure needs at least one section.");
            return mesh.Finish(string.IsNullOrEmpty(name) ? "HoLive Structure" : name);
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static void Position(V value, string parameter)
        {
            if (!Finite(value.x) || !Finite(value.y) || !Finite(value.z))
                throw new ArgumentOutOfRangeException(parameter);
        }

        static FixtureFrame UtilityFrame(V foot, Quaternion rotation)
        {
            Position(foot, nameof(foot));
            float norm = Quaternion.Dot(rotation, rotation);
            if (!Finite(norm) || norm < .0001f)
                throw new ArgumentException("Expected a valid rotation.", nameof(rotation));
            rotation = rotation.normalized;
            return new FixtureFrame(foot, rotation * V.right, rotation * V.up);
        }

        static int BayCount(HoTrussPath path, int bays)
        {
            if (!Finite(path.Width) || path.Width < .12f) throw new ArgumentOutOfRangeException("width");
            if (!Finite(path.Length) || path.Length < .08f)
                throw new ArgumentException("A truss section must be at least 8 cm long.");
            if (bays < 0) throw new ArgumentOutOfRangeException(nameof(bays));
            int minimum = path.Circular ? (path.Closed ? 8 : 2) : 1;
            if (bays == 0)
            {
                bays = CeilToInt(path.Length / (1.35f * path.Width));
                if (path.Closed) bays = (bays + 3) / 4 * 4;
                bays = Max(minimum, bays);
            }
            if (bays < minimum || path.Length / bays < .04f) throw new ArgumentOutOfRangeException(nameof(bays));
            return bays;
        }

        /// <summary>Square truss with four 50 mm tubes. Passing bays = 0 sizes the web automatically.</summary>
        public HoTrussPath Span(V start, V end, float width = .36f, int bays = 0, bool flanges = true, V up = default)
        {
            Position(start, nameof(start));
            Position(end, nameof(end));
            Position(up, nameof(up));
            var path = new HoTrussPath(start, end, width, up);
            bays = BayCount(path, bays);
            foreach (int side in Signs)
            foreach (int level in Signs)
                mesh.Rod(Chassis, path.Chord(0, side, level), path.Chord(1, side, level), TubeRadius, Compact ? 8 : 14);

            Web(path, bays, flanges);
            components++;
            return path;
        }

        /// <summary>
        /// Four curved chords, in the XZ plane. A positive sweep runs from +Z to +X.
        /// Reverse sweeps keep the same inside/outside labels. Omit duplicated end joints on closed rings.
        /// </summary>
        public HoTrussPath Ring(V center, float radius, float width = .36f, int bays = 0,
            float startDegrees = 0, float sweepDegrees = 360)
        {
            Position(center, nameof(center));
            if (!Finite(radius) || radius < width * .5f + .10f) throw new ArgumentOutOfRangeException(nameof(radius));
            if (!Finite(startDegrees)) throw new ArgumentOutOfRangeException(nameof(startDegrees));
            if (!(Abs(sweepDegrees) > 0 && Abs(sweepDegrees) <= 360))
                throw new ArgumentOutOfRangeException(nameof(sweepDegrees));
            var path = new HoTrussPath(center, radius, width, startDegrees, sweepDegrees);
            bays = BayCount(path, bays);
            float start = startDegrees % 360 + Min(0, sweepDegrees);
            float sweep = Abs(sweepDegrees);
            // Keep the chords within 1.5 mm (compact) or 0.5 mm (full) of the analytical path.
            // Equal samples per bay make every brace land on a tube cross section.
            float tolerance = Compact ? .0015f : .0005f;
            float maxAngle = 2 * Acos(1 - tolerance / (radius + width * .5f));
            int segments = bays * Max(1, CeilToInt(sweep * Deg2Rad / (bays * maxAngle)));
            foreach (int side in Signs)
            foreach (int level in Signs)
            {
                var plane = new FixtureFrame(center + V.up * (level * .5f * width), V.forward, V.right);
                mesh.ArcTube(Chassis, plane, radius + side * .5f * width, TubeRadius, start, sweep,
                             segments, Compact ? 8 : 12);
            }
            Web(path, bays, true);
            components++;
            return path;
        }

        void Tube(V from, V to, float r, int sides)
        {
            V v = to - from;
            if (v.sqrMagnitude < 1e-9f) return;
            // These ends are buried inside the main tubes.
            mesh.Turn(Chassis, FixtureFrame.Along(from, v), sides, (0, r), (v.magnitude, r));
        }

        void Web(HoTrussPath path, int bays, bool flanges)
        {
            int faces = Compact ? 5 : 8;
            for (int i = 0; i < bays; ++i)
            {
                float a = i / (float)bays, b = (i + 1f) / bays;
                int d = (i & 1) == 0 ? 1 : -1;
                foreach (int s in Signs)
                {
                    Tube(path.Chord(a, s, d * s), path.Chord(b, s, -d * s), .012f, faces);
                    Tube(path.Chord(a, -d * s, s), path.Chord(b, d * s, s), .012f, faces);
                }
            }
            // Spreader frames and bolted sleeves divide long runs into transportable sections.
            int divisions = Max(1, RoundToInt(path.Length / 2.4f));
            divisions = Min(divisions, bays);
            for (int j = 0; j <= divisions; ++j)
            {
                if (j == divisions && path.Closed) break;
                float t = RoundToInt(bays * (j / (float)divisions)) / (float)bays;
                foreach (int s in Signs)
                {
                    Tube(path.Chord(t, -1, s), path.Chord(t, 1, s), .015f, faces);
                    Tube(path.Chord(t, s, -1), path.Chord(t, s, 1), .015f, faces);
                    if (!flanges) continue;
                    foreach (int level in Signs)
                        Sleeve(path, t, s, level);
                }
            }
        }

        void Sleeve(HoTrussPath path, float t, int side, int level)
        {
            V axis = path.Tangent(t);
            var f = new FixtureFrame(path.Chord(t, side, level), V.Cross(path.Up, axis), path.Up);
            bool end = !path.Closed && (t == 0 || t == 1);
            if (end) f = f.Shift(z: t == 0 ? .023f : -.023f);
            if (Compact)
            {
                mesh.Drum(Chassis, f, .033f, -.024f, .024f, 8);
                return;
            }
            mesh.Turn(Alloy, f, 12, (-.024f, 0), (-.024f, .032f), (-.020f, .035f),
                (.020f, .035f), (.024f, .032f), (.024f, 0));
            mesh.Turn(Black, f, 12, (-.003f, .0355f), (.003f, .0355f));
            mesh.Drum(Black, FixtureFrame.Along(f.P, f.X), .006f, -.041f, .041f, 6);
            if (end) mesh.Drum(Black, f, .018f, -.0245f, .0245f, 10);
        }

        /// <summary>Suspension cable between two anchors, including swaged end fittings.</summary>
        public void Hanger(V anchor, V target, float radius = .009f)
        {
            Position(anchor, nameof(anchor));
            Position(target, nameof(target));
            if (!Finite(radius) || radius < .001f) throw new ArgumentOutOfRangeException(nameof(radius));
            float length = (target - anchor).magnitude;
            if (!Finite(length) || length < radius * 2) throw new ArgumentException("Suspension endpoints are too close.");
            float cuff = Min(radius * 6, length * .3f);
            Tube(anchor, target, radius, Compact ? 6 : 10);
            foreach (int s in Signs)
            {
                var frame = FixtureFrame.Along(s > 0 ? anchor : target, s * (target - anchor));
                mesh.Drum(Chassis, frame, radius * 2.5f, 0, cuff, Compact ? 7 : 10);
                if (Compact) continue;
                mesh.Turn(Alloy, frame, 10, (.46f * cuff, radius * 2.6f), (.9f * cuff, radius * 2.6f),
                    (1.15f * cuff, radius * 1.5f), (1.15f * cuff, radius));
                mesh.Drum(Black, FixtureFrame.Along(frame.At(0, 0, cuff * .25f), frame.X),
                          radius * .71f, -radius * 3, radius * 3, 6);
            }
            components++;
        }
    }
}
