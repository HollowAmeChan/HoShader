using UnityEngine;
using HoLive.Fixtures;
using static HoLive.Fixtures.HoFixtureFinish;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;
using U = UnityEngine.Vector2;

namespace HoLive.Structures
{
    public sealed partial class HoStructureBuilder
    {
        /// <summary>Local pivot in the stand, grip in the clip, and grille in the microphone, in metres.</summary>
        public static readonly V MicStandPivot = new V(0, 1.41f, 0);
        public static readonly V MicGripOffset = new V(0, .057f, 0);
        public static readonly V MicGrilleCenter = new V(0, 0, .106f);
        public const float MicGrilleRadius = .025f;

        /// <summary>Round-base telescoping stand with a stationary fork and a local X pitch axle.</summary>
        public void MicStand(V foot, Quaternion rotation)
        {
            var f = UtilityFrame(foot, rotation);
            var pole = new FixtureFrame(f.P, f.X, -f.Z);
            int rim = Compact ? 16 : 40, sides = Compact ? 8 : 20;

            mesh.Drum(Black, pole, .124f, 0, .013f, rim);
            mesh.Turn(Chassis, pole, rim, (.011f, 0), (.011f, .127f), (.016f, .13f),
                (.023f, .123f), (.033f, .052f), (.038f, .029f), (.038f, .015f));
            mesh.Turn(Black, pole, sides, (.035f, .023f), (.054f, .022f), (.059f, .016f),
                (.066f, .013f), (.066f, .012f));
            mesh.Turn(Chassis, pole, sides, (.041f, .0125f), (.85f, .0125f),
                (.85f, .0085f), (1.387f, .0085f));
            mesh.Turn(Black, pole, sides, (.826f, .012f), (.832f, .017f), (.900f, .017f), (.907f, .008f));
            if (!Compact)
            {
                mesh.Drum(Alloy, pole, .0225f, .047f, .050f, sides);
                mesh.Drum(Alloy, pole, .013f, .907f, .912f, sides);
                for (int i = 0; i < 5; ++i)
                    mesh.Drum(Chassis, pole, .0177f, .840f + .012f * i, .846f + .012f * i, sides);
            }

            var pivot = new FixtureFrame(f.At(0, MicStandPivot.y), -f.Z, f.Y);
            mesh.Plate(Black, pivot.Shift(y: -.028f), .022f, .013f, .030f, .004f, .001f);
            mesh.Drum(Alloy, pivot, .005f, -.016f, .016f, sides);
            foreach (int s in Signs)
            {
                mesh.Plate(Black, pivot.Shift(y: -.009f, z: s * .012f),
                    .022f, .039f, .005f, .010f, .0006f, 4);
                if (Compact) continue;
                var face = new FixtureFrame(pivot.At(0, 0, s * .014f), pivot.X * s, pivot.Y);
                mesh.Drum(Chassis, face, .009f, 0, .0015f, 16);
                mesh.Drum(Alloy, face, .0065f, .0015f, .0035f, 16);
                mesh.Drum(Black, face, .0029f, .0034f, .0037f, 6);
            }
            components++;
        }

        /// <summary>
        /// Rotating cradle, pivoted on the stand axle. Local -20 degrees about X raises
        /// the +Z microphone by 20 degrees. Seat the handle centre at MicGripOffset.
        /// </summary>
        public void MicClip(V pivot, Quaternion rotation)
        {
            var f = UtilityFrame(pivot, rotation);
            var axle = new FixtureFrame(f.P, -f.Z, f.Y);
            // The 11 mm bore clears the stationary 10 mm axle throughout the swing.
            mesh.Turn(Chassis, axle, Compact ? 10 : 20, (-.009f, .0055f), (-.009f, .0105f),
                (.009f, .0105f), (.009f, .0055f), (-.009f, .0055f));
            mesh.Prism(Black, axle, new[] {
                new U(-.008f, .006f), new U(.008f, .006f), new U(.019f, .034f),
                new U(.019f, .038f), new U(-.019f, .038f), new U(-.019f, .034f)
            }, .016f, .001f);

            var grip = f.Shift(y: MicGripOffset.y);
            const float start = 145, sweep = 250, outer = .0215f;
            int segments = Compact ? 12 : 24;
            // The inside flats, not their corners, seat against the 35 mm handle.
            float inner = .0175f / Cos(.5f * Deg2Rad * sweep / segments);
            U Ray(int i)
            {
                float a = (start + sweep * i / segments) * Deg2Rad;
                return new U(Cos(a), Sin(a));
            }
            for (int i = 0; i < segments; ++i)
            {
                U a = Ray(i), b = Ray(i + 1);
                mesh.Prism(Black, grip, new[] { a * inner, a * outer, b * outer, b * inner }, .046f);
            }
            if (!Compact)
            {
                foreach (int s in Signs)
                {
                    U lip = Ray(s > 0 ? 0 : segments) * .01995f;
                    mesh.Drum(Chassis, grip.Shift(lip.x, lip.y), .0023f, -.0233f, .0233f, 10);
                    mesh.ArcTube(Chassis, grip.Shift(z: .0175f * s), .0213f, .0012f, start, sweep, segments, 6);
                }
            }
            components++;
        }

        /// <summary>Handheld wireless microphone, origin at the handle centre, grille toward local +Z.</summary>
        public void VocalMic(V grip, Quaternion rotation)
        {
            var f = UtilityFrame(grip, rotation);
            int n = Compact ? 12 : 32;
            mesh.Turn(Chassis, f, n, (-.113f, .015f), (-.070f, .0165f), (-.030f, .0175f),
                (.030f, .0175f), (.067f, .0185f), (.077f, .0185f), (.084f, .0175f));
            mesh.Turn(Black, f, n, (-.117f, 0), (-.117f, .009f), (-.118f, .0095f),
                (-.118f, .0135f), (-.114f, .016f), (-.093f, .0162f), (-.093f, .015f));
            mesh.Turn(Black, f, n, (.074f, .0183f), (.077f, .019f), (.083f, .018f),
                (.086f, .018f), (.089f, .0202f), (.091f, .0202f), (.091f, .016f));
            mesh.Drum(Alloy, f, .01895f, .068f, .072f, n);
            if (!Compact)
            {
                mesh.Drum(Accent, f, .0165f, -.094f, -.092f, n);
                mesh.Drum(Alloy, f, .0184f, .082f, .0835f, n);
                var key = new FixtureFrame(f.At(0, .0177f, .048f), f.X, -f.Z);
                mesh.Plate(Black, key, .011f, .024f, .003f, .005f, .0004f);
                mesh.Plate(Alloy, key.Shift(y: -.002f, z: .0018f), .006f, .009f, .0015f, .002f, .0003f);
                mesh.Drum(Accent, key.Shift(y: -.0085f), .0012f, .0014f, .0018f, 10);
            }
            MicHead(f.Shift(z: MicGrilleCenter.z));
            components++;
        }

        void MicHead(FixtureFrame f)
        {
            // A foam backing closes the gaps between the wire strands.
            int rings = Compact ? 7 : 14, sides = Compact ? 16 : 32;
            float foam = Compact ? .02487f : .0232f;
            var profile = new (float z, float r)[rings + 2];
            for (int i = 0; i <= rings; ++i)
            {
                float a = Deg2Rad * Lerp(-45, 88, i / (float)rings);
                profile[i] = (foam * Sin(a), foam * Cos(a));
            }
            profile[rings + 1] = (foam, 0);
            mesh.Turn(Compact ? Chassis : Black, f, sides, profile);
            if (Compact)
            {
                mesh.Drum(Black, f, MicGrilleRadius, -.0016f, .0016f, sides);
                return;
            }
            mesh.Turn(Black, f, sides * 2, (-.0021f, .023f), (-.0018f, .0249f),
                (.0018f, .0249f), (.0021f, .023f));
            mesh.Turn(Alloy, f, sides * 2, (-.0016f, .0245f), (-.0013f, MicGrilleRadius),
                (.0013f, MicGrilleRadius), (.0016f, .0245f));

            // Map a square weave onto two hemispheres with an equal-area projection.
            // Every crossing alternates over/under. The collar hides the lower cutout,
            // and the equatorial band covers the ends of both pieces of cloth.
            var cloth = f.Roll(32);
            const int half = 16;
            const float radius = MicGrilleRadius - .001f;
            foreach (int side in Signs)
            for (int axis = 0; axis < 2; ++axis)
            for (int i = 1 - half; i < half; ++i)
            {
                float offset = i / (float)half;
                float edge = Sqrt(1 - .0006f / radius - offset * offset);
                float cut = side < 0 ? Sqrt(Max(0, 1 - .0165f / radius - offset * offset)) : 0;
                for (int j = -half; j < half; ++j)
                {
                    float a = Max(j / (float)half, j < 0 ? -edge : cut);
                    float b = Min((j + 1f) / half, j < 0 ? -cut : edge);
                    if (b - a < .002f) continue;
                    float lift = ((i + j + axis) & 1) == 0 ? .00037f : -.00037f;
                    V Wire(float u)
                    {
                        float x = axis == 0 ? u : offset, y = axis == 0 ? offset : u;
                        float q = x * x + y * y, k = Sqrt(2 - q);
                        float r = radius + lift * (1 - 2 * (half * u - j));
                        return cloth.At(r * k * x, r * k * y, side * r * (1 - q));
                    }
                    V from = Wire(a), to = Wire(b), mid = (from + to) * .5f;
                    V tangent = (to - from).normalized;
                    V across = V.Cross(tangent, (mid - f.P).normalized).normalized;
                    var strand = new FixtureFrame(mid, V.Cross(across, tangent), across);
                    float span = .5f * V.Distance(from, to) + .00018f;
                    mesh.Turn(Alloy, strand, 3, (-span, .00046f), (span, .00046f));
                }
            }
        }
    }
}
