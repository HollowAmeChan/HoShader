using System;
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
        /// <summary>
        /// Adds a curved flown line array. Top is the centre of the top mounting frame.
        /// Rotation sets the frame orientation. The first enclosure faces local +Z, tilted
        /// down by firstDown degrees. Each succeeding module adds splay degrees.
        /// </summary>
        public void LineArray(V top, Quaternion rotation, int count = 8, float width = .86f,
                              float firstDown = 3, float splay = 3)
        {
            Position(top, nameof(top));
            if (count < 1 || count > 80) throw new ArgumentOutOfRangeException(nameof(count));
            if (!Finite(width) || width < .18f) throw new ArgumentOutOfRangeException(nameof(width));
            if (!(splay >= 0 && splay <= 15)) throw new ArgumentOutOfRangeException(nameof(splay));
            if (!(firstDown >= -45 && firstDown + (count - 1) * splay <= 100))
                throw new ArgumentOutOfRangeException(nameof(firstDown), "Keep cabinet angles between -45 and 100 degrees.");
            float norm = Quaternion.Dot(rotation, rotation);
            if (!Finite(norm) || norm < .0001f) throw new ArgumentException("Expected a valid rotation.", nameof(rotation));
            rotation = rotation.normalized;
            var frame = new FixtureFrame(top, rotation * V.right, rotation * V.up);
            FlyBar(frame, width);
            float depth = .485f * width, height = .274f * width;
            float taper = depth * Tan((.9f + splay * .5f) * Deg2Rad);
            float gap = .009f * width;
            // Each cabinet pivots around the front bottom hinge of its predecessor.
            V hinge = frame.At(0, -.088f * width, depth * .5f);
            V previousSocket = V.zero, previousRear = frame.At(0, -.026f * width, -.191f * width);
            for (int i = 0; i < count; ++i)
            {
                float a = (firstDown + splay * i) * Deg2Rad;
                V up = frame.Y * Cos(a) + frame.Z * Sin(a);
                var face = new FixtureFrame(hinge - .5f * height * up, frame.X, up);
                Cabinet(face, width, height, depth, taper);
                var rear = face.Shift(z: -depth);
                V pickup = rear.At(0, height * .45f - taper, .048f * width);
                // Hinged side links carry the changing rear gap.
                foreach (int s in Signs)
                {
                    V side = frame.X * (s * .483f * width);
                    mesh.Bar(Chassis, previousRear + side, pickup + side, width * .025f, width * .036f);
                }
                previousRear = rear.At(0, -height * .45f + taper, .048f * width);
                if (!Compact)
                {
                    V socket = rear.At(.233f * width, .036f * width, -.016f * width);
                    if (i > 0)
                    {
                        V entry = face.Z * (.130f * width);
                        mesh.Cable(Black, previousSocket, previousSocket - entry, socket - entry, socket, width * .006f, 10);
                    }
                    previousSocket = rear.At(.233f * width, -.036f * width, -.016f * width);
                }
                hinge -= up * (height + gap);
            }
            components++;
        }

        void FlyBar(FixtureFrame f, float w)
        {
            foreach (int s in Signs)
            {
                var edge = f.Shift(z: .222f * w * s);
                mesh.Plate(Chassis, edge, w, .061f * w, .046f * w, .012f * w, .005f * w);
                mesh.Plate(Chassis, f.Shift(x: .475f * w * s), .046f * w, .058f * w, .425f * w);
                mesh.Plate(Black, f.Shift(.470f * w * s, -.065f * w, .220f * w),
                           .038f * w, .125f * w, .037f * w, .006f * w);
                mesh.Rod(Alloy, edge.At(-.37f * w, .015f * w), edge.At(.37f * w, .015f * w), .019f * w, 8);
            }
            mesh.Plate(Chassis, f.Shift(y: .016f * w), .048f * w, .096f * w, .442f * w);
            if (Compact) return;
            for (int k = -3; k <= 3; ++k)
                mesh.Rod(Black, f.At(-.026f * w, .038f * w, k * .055f * w),
                                f.At(.026f * w, .038f * w, k * .055f * w), .014f * w, 10);
        }

        void Cabinet(FixtureFrame face, float w, float h, float d, float taper)
        {
            // The rear of a flown loudspeaker is narrower in elevation. The wedge
            // keeps consecutive modules from intersecting as the array curls down.
            float x = .5f * d, y = .5f * h;
            var side = new FixtureFrame(face.At(0, 0, -x), -face.Z, face.Y);
            mesh.Prism(Chassis, side, new[]
            {
                new U(-x, -y), new U(x, -y + taper), new U(x, y - taper), new U(-x, y)
            }, .962f * w, .009f * w);
            mesh.Plate(Black, face, .944f * w, .250f * w, .014f * w, .019f * w, .005f * w);
            foreach (int sign in Signs)
            {
                var panel = new FixtureFrame(side.At(0, 0, .481f * w * sign), sign * side.X, side.Y);
                CabinetSide(panel, w, d, sign);
                Woofer(face.Shift(sign * .275f * w, 0, .008f * w), w);
                mesh.Plate(Chassis, face.Shift(0, .126f * w * sign, .008f * w),
                           .939f * w, .013f * w, .022f * w, .004f * w, .002f * w);
            }
            var throat = face.Shift(z: .008f * w);
            mesh.Plate(Black, throat, .222f * w, .217f * w, .012f * w, .015f * w);
            foreach (int sign in Signs)
            {
                V xWing = (face.X + face.Z * (.135f * sign)).normalized;
                var wing = new FixtureFrame(throat.At(sign * .062f * w, 0, .010f * w), xWing, face.Y);
                mesh.Panel(Chassis, wing, .084f * w, .201f * w);
                mesh.Plate(Black, face.Shift(.421f * w * sign, 0, .013f * w),
                           .067f * w, .195f * w, .012f * w, .015f * w);
            }
            Grille(face.Shift(z: .029f * w), w);
            CabinetBack(new FixtureFrame(face.At(0, 0, -d), -face.X, face.Y), w);
        }

        void CabinetSide(FixtureFrame f, float w, float depth, int sign)
        {
            // Recessed grab handle, two hinge plates and bright locking pins.
            mesh.Plate(Black, f, w * .152f, w * .108f, w * .011f, .022f * w, .003f * w);
            mesh.Plate(Chassis, f.Shift(z: w * .008f), w * .026f, w * .113f, w * .020f, .006f * w);
            foreach (int end in Signs)
            {
                var lug = f.Shift(end * sign * (depth * .5f - .048f * w), 0, .007f * w);
                mesh.Plate(Black, lug, w * .058f, w * .160f, w * .015f, w * .013f, .002f * w);
                if (Compact) continue;
                foreach (int up in Signs)
                {
                    var pin = lug.Shift(y: up * w * .050f);
                    mesh.Drum(Alloy, pin, .014f * w, .007f * w, .014f * w, 9);
                    mesh.Panel(Black, pin.Shift(z: .0142f * w), .010f * w, .006f * w);
                }
                mesh.Panel(Accent, lug.Shift(z: w * .0076f), w * .020f, w * .006f);
            }
        }

        void Woofer(FixtureFrame f, float w)
        {
            int n = Compact ? 12 : 24;
            mesh.Turn(Chassis, f, n, (0, w * .106f), (.012f * w, w * .102f),
                (.017f * w, .090f * w), (.001f * w, .047f * w));
            mesh.Turn(Black, f, n, (.001f * w, .048f * w), (.012f * w, .030f * w), (.016f * w, 0));
            if (Compact) return;
            mesh.Turn(Black, f, n, (.012f * w, .101f * w), (.018f * w, .098f * w),
                (.018f * w, .085f * w), (.009f * w, .084f * w));
            for (int i = 0; i < 6; ++i)
                mesh.Drum(Chassis, f.Roll(60 * i).Shift(0, w * .103f), .004f * w, .008f * w, .014f * w, 6);
        }

        void Grille(FixtureFrame f, float w)
        {
            if (Compact)
            {
                for (int row = -3; row <= 3; ++row)
                    mesh.Panel(Black, f.Shift(y: row * .031f * w), .925f * w, .011f * w);
            }
            else
            {
                // Crossed wire bands clipped to the opening. Each band is two triangles.
                float x = w * .46f, y = w * .118f;
                foreach (int sign in Signs)
                for (int j = -27; j <= 27; ++j)
                {
                    float c = .021f * w * j;
                    float a = Max(-x, c - y), b = Min(x, c + y);
                    if (b - a < .006f * w) continue;
                    V from = f.At(a, (a - c) * sign), to = f.At(b, (b - c) * sign);
                    V v = (to - from).normalized;
                    var strip = new FixtureFrame((from + to) * .5f + f.Z * (sign * w * .00025f),
                                                 v, V.Cross(f.Z, v));
                    mesh.Panel(Black, strip, (to - from).magnitude, .0048f * w);
                }
            }
            foreach (int s in Signs)
            {
                mesh.Plate(Black, f.Shift(x: s * w * .461f), w * .016f, w * .240f,
                           w * .022f, .005f * w, .002f * w);
                mesh.Plate(Chassis, f.Shift(y: s * w * .119f), w * .927f, w * .008f, .009f * w);
            }
            if (Compact) return;
            mesh.Plate(Black, f.Shift(0, -.082f * w, .004f * w), w * .067f, w * .032f, w * .007f);
            mesh.Panel(Alloy, f.Shift(0, -.082f * w, .008f * w), w * .034f, w * .006f);
        }

        void CabinetBack(FixtureFrame f, float w)
        {
            mesh.Plate(Black, f, w * .625f, w * .110f, w * .013f, w * .020f, w * .004f);
            if (Compact) return;
            for (int i = -6; i <= 6; ++i)
                mesh.Plate(Chassis, f.Shift(.027f * i * w, 0, .013f * w), .011f * w, .102f * w, .019f * w);
            foreach (int s in Signs)
            {
                var socket = f.Shift(-.233f * w, .036f * w * s, .006f * w);
                mesh.Turn(Alloy, socket, 14, (0, .017f * w), (.012f * w, .017f * w),
                    (.012f * w, .012f * w), (0, .012f * w));
                mesh.Panel(s < 0 ? HoFixtureFinish.Screen : Black, f.Shift(.240f * w, .025f * s * w, .007f * w),
                           w * .026f, w * .009f);
            }
        }
    }
}
