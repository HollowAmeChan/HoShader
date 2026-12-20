using System;
using UnityEngine;
using HoLive.Fixtures;
using static HoLive.Fixtures.HoFixtureFinish;
using V = UnityEngine.Vector3;

namespace HoLive.Structures
{
    public sealed partial class HoStructureBuilder
    {
        /// <summary>Wheeled flight case. Foot is the floor point under the centre, latches face +Z.</summary>
        public void RoadCase(V foot, Quaternion rotation)
        {
            var f = UtilityFrame(foot, rotation);
            var body = f.Shift(y: .346f);
            BacklineShell(body, Black, .824f, .448f, .496f, -.054f);

            // Split lid extrusion, dark gasket and wraparound frame rails.
            mesh.Plate(Alloy, f.Shift(y: .464f), .843f, .033f, .516f, .009f, .003f);
            mesh.Plate(Black, f.Shift(y: .464f), .844f, .004f, .517f, .009f);
            foreach (int s in Signs)
            {
                var face = new FixtureFrame(f.At(0, .464f, s * .248f), s * f.X, f.Y);
                foreach (int t in Signs)
                {
                    var rail = body.Shift(y: t * .211f);
                    mesh.Plate(Alloy, rail.Shift(z: s * .241f), .795f, .028f, .028f, .004f, .002f);
                    mesh.Plate(Alloy, rail.Shift(x: s * .406f), .028f, .028f, .468f, .003f, .002f);
                    var post = body.Shift(s * .407f, 0, t * .242f);
                    mesh.Plate(Alloy, post, .028f, .441f, .028f, .005f, .002f);
                    foreach (int end in Signs)
                    {
                        var corner = body.Shift(s * .397f, end * .210f, t * .233f);
                        mesh.Plate(Alloy, corner, .056f, .050f, .056f, .012f, .007f);
                        if (!Compact)
                        {
                            var pin = new FixtureFrame(corner.At(-s * .010f, 0, t * .028f), t * f.X, f.Y);
                            mesh.Drum(Chassis, pin, .004f, -.001f, .0015f, 8);
                        }
                    }
                    CaseFastener(face.Shift(x: t * .265f), s > 0);
                    CaseCaster(f.Shift(s * .332f, 0, t * .168f), s * t);
                }
            }
            components++;
        }

        void CaseFastener(FixtureFrame f, bool latch)
        {
            if (!latch)
            {
                mesh.Plate(Alloy, f.Shift(z: .007f), .100f, .074f, .013f, .007f, .002f);
                mesh.Rod(Chassis, f.At(-.046f, 0, .015f), f.At(.046f, 0, .015f), .008f, Compact ? 6 : 12);
                return;
            }
            mesh.Plate(Alloy, f.Shift(0, -.011f, .007f), .080f, .110f, .016f, .009f, .003f);
            mesh.Plate(Black, f.Shift(0, -.011f, .015f), .064f, .093f, .003f, .007f);
            mesh.Plate(Alloy, f.Shift(0, .003f, .018f), .023f, .059f, .006f, .004f);
            if (Compact) return;
            mesh.Rod(Chassis, f.At(-.024f, .022f, .021f), f.At(.024f, .022f, .021f), .005f);
            mesh.Drum(Chassis, f.Shift(y: -.025f), .019f, .015f, .022f, 12);
            mesh.Plate(Alloy, f.Shift(0, -.025f, .024f).Roll(24), .044f, .014f, .007f, .005f, .002f);
            mesh.Drum(Black, f.Shift(y: -.025f), .004f, .027f, .029f, 8);
        }

        void CaseCaster(FixtureFrame f, int sign)
        {
            // Yaw adjacent wheels in opposite directions. A sample at the bottom of the tyre touches Y = 0.
            var wheel = new FixtureFrame(f.At(0, .042f), .8f * f.X + (.6f * sign) * f.Z, f.Y);
            var kingpin = new FixtureFrame(wheel.At(.014f, .061f), f.X, -f.Z);
            mesh.Drum(Chassis, kingpin, .026f, -.009f, .022f, Compact ? 8 : 16);
            if (Compact)
            {
                mesh.Drum(Black, wheel, .042f, -.017f, .017f, 8);
                mesh.Plate(Chassis, wheel.Shift(.008f, .027f), .033f, .065f, .046f);
                return;
            }
            mesh.Turn(Black, wheel, 20, (-.017f, 0), (-.017f, .037f), (-.012f, .042f),
                      (.012f, .042f), (.017f, .037f), (.017f, 0));
            foreach (int s in Signs)
            {
                var fork = wheel.Shift(.006f, .021f, s * .021f);
                mesh.Plate(Alloy, fork.Roll(-15), .031f, .071f, .006f, .009f, .001f);
            }
            mesh.Drum(Chassis, wheel, .013f, -.020f, .020f, 12);
            mesh.Drum(Black, wheel, .007f, -.028f, .028f, 6);
            mesh.Plate(Alloy, wheel.Shift(.014f, .052f), .043f, .008f, .050f);
            mesh.Plate(Alloy, kingpin.Shift(z: .016f), .084f, .076f, .009f, .008f);
            var cup = new FixtureFrame(f.At(0, .571f), f.X, -f.Z);
            mesh.Plate(Chassis, cup, .125f, .114f, .005f, .015f, .001f);
            mesh.Panel(Black, cup.Shift(z: .003f), .096f, .084f);
        }

        // Each shell has a 22 mm deep recess in both end panels. The folded handle fits inside the pocket.
        void BacklineShell(FixtureFrame f, HoFixtureFinish finish, float w, float h, float d, float gripHeight)
        {
            float halfCore = w * .5f - .022f;
            mesh.Plate(finish, f, 2 * halfCore, h, d);
            foreach (int s in Signs)
            {
                var side = new FixtureFrame(f.At(s * halfCore, gripHeight), -s * f.Z, f.Y);
                foreach (int t in Signs)
                {
                    float edge = d * .5f - .093f;
                    float cover = h * .5f - t * gripHeight - .052f;
                    mesh.Plate(finish, side.Shift(t * (.093f + edge * .5f), 0, .011f), edge, .104f, .022f);
                    mesh.Plate(finish, side.Shift(0, t * (.052f + cover * .5f), .011f), d, cover, .022f);
                    var trim = finish == Black ? Alloy : Black;
                    mesh.Plate(trim, side.Shift(0, t * .059f, .023f), .218f, .016f, .007f, .003f);
                    mesh.Plate(trim, side.Shift(t * .101f, 0, .022f), .016f, .104f, .007f);
                    var hinge = side.Shift(x: t * .070f);
                    if (Compact)
                    {
                        mesh.Plate(Chassis, hinge.Shift(z: .008f), .021f, .054f, .018f);
                        continue;
                    }
                    mesh.Plate(Chassis, hinge.Shift(0, .024f, .008f), .042f, .025f, .018f, .006f);
                    mesh.Rod(Alloy, hinge.At(0, .026f, .011f), hinge.At(0, -.020f, .011f), .006f);
                    foreach (int end in Signs)
                        mesh.Drum(Chassis, side.Shift(t * .100f, end * .059f), .0035f, .026f, .028f, 7);
                }
                mesh.Panel(Black, side.Shift(z: .0008f), .186f, .104f);
                mesh.Rod(Alloy, side.At(-.076f, -.019f, .011f), side.At(.076f, -.019f, .011f), .007f);
                if (!Compact) mesh.Rod(Chassis, side.At(-.052f, -.019f, .011f), side.At(.052f, -.019f, .011f), .010f);
            }
        }

        /// <summary>
        /// One or two four-driver cabinets with an amplifier head. Foot is the floor point under the
        /// cabinet centre. +Z faces the audience. Leave room behind the stack for the patch leads.
        /// </summary>
        public void AmpStack(V foot, Quaternion rotation, int cabinets = 2)
        {
            if (cabinets < 1 || cabinets > 2) throw new ArgumentOutOfRangeException(nameof(cabinets));
            var floor = UtilityFrame(foot, rotation);
            var top = floor.Shift(y: cabinets * .672f);
            AmpHead(top);
            V source = top.At(-.175f, .092f, -.159f);
            for (int i = cabinets - 1; i >= 0; --i)
            {
                var f = floor.Shift(y: i * .672f);
                AmpFeet(f, .283f, .115f);
                BacklineShell(f.Shift(0, .344f, -.020f), Chassis, .704f, .656f, .320f, .047f);
                AmpBaffle(f.Shift(0, .344f, .140f));
                var rear = new FixtureFrame(f.At(0, .394f, -.180f), -f.X, f.Y);
                mesh.Plate(Black, rear, .174f, .106f, .012f, .010f, .003f);
                AmpSocket(rear.Shift(x: -.042f), true);
                AmpSocket(rear.Shift(x: .042f), i != 0);
                V input = rear.At(-.042f, 0, .035f);
                mesh.Cable(Black, source, source - f.Z * .126f,
                    input - f.Z * .126f - f.Y * .094f, input, .005f, Compact ? 6 : 14, Compact ? 5 : 8);
                source = rear.At(.042f, 0, .035f);
            }
            components++;
        }

        void AmpFeet(FixtureFrame f, float x, float z)
        {
            foreach (int side in Signs)
            foreach (int end in Signs)
                mesh.Drum(Black, new FixtureFrame(f.At(x * side, 0, z * end), f.X, -f.Z),
                          .024f, 0, .018f, Compact ? 6 : 12);
        }

        void AmpSocket(FixtureFrame f, bool plugged)
        {
            mesh.Drum(Alloy, f, .015f, .004f, .012f, Compact ? 6 : 10);
            mesh.Drum(Black, f, .009f, .011f, plugged ? .038f : .013f, Compact ? 6 : 10);
        }

        void AmpBaffle(FixtureFrame f)
        {
            // The cabinet rim projects ahead of the piping, drivers and grille cloth.
            mesh.Plate(Alloy, f, .654f, .606f, .010f, .014f);
            mesh.Plate(Black, f.Shift(z: .005f), .626f, .578f, .010f, .010f);
            foreach (int s in Signs)
            {
                mesh.Plate(Chassis, f.Shift(0, s * .313f, .017f), .700f, .030f, .046f, .009f, .003f);
                mesh.Plate(Chassis, f.Shift(s * .337f, 0, .0165f), .030f, .595f, .045f, .005f, .003f);
                foreach (int t in Signs)
                {
                    var cone = f.Shift(s * .154f, t * .144f, .010f);
                    if (Compact)
                    {
                        mesh.Turn(Chassis, cone, 12, (0, .133f), (.012f, .120f), (.003f, .053f), (.003f, 0));
                        continue;
                    }
                    mesh.Turn(Chassis, cone, 32, (-.002f, .133f), (.015f, .129f), (.016f, .112f),
                              (.002f, .053f), (.013f, .033f), (.013f, 0));
                    mesh.Turn(Black, cone, 32, (.011f, .130f), (.020f, .125f), (.020f, .112f), (.012f, .106f));
                    mesh.Drum(Black, f.Shift(s * .318f, t * .312f), .006f, .037f, .042f, 7);
                }
            }
            int rows = Compact ? 6 : 32;
            for (int i = -rows; i <= rows; ++i)
                mesh.Panel(Black, f.Shift(0, i * (.28f / rows), .033f), .617f, Compact ? .012f : .0036f);
            if (Compact) return;
            for (int i = -19; i <= 19; ++i)
                mesh.Panel(Black, f.Shift(i * .016f, 0, .034f), .003f, .569f);
        }

        void AmpHead(FixtureFrame f)
        {
            AmpFeet(f, .239f, .093f);
            mesh.Plate(Chassis, f.Shift(0, .124f, .008f), .618f, .216f, .264f, .023f, .009f, 3);
            var controls = f.Shift(0, .077f, .140f);
            mesh.Plate(Black, controls, .575f, .081f, .012f, .007f);
            mesh.Plate(Accent, controls.Shift(z: .006f), .555f, .067f, .004f, .005f);
            mesh.Plate(Black, f.Shift(0, .165f, .140f), .571f, .084f, .009f, .011f);
            for (int i = 0; i < 8; ++i)
            {
                var dial = controls.Shift(-.175f + .050f * i, 0, .007f);
                mesh.Drum(Black, dial, .015f, 0, .018f, Compact ? 8 : 16);
                if (Compact) continue;
                mesh.Drum(Alloy, dial, .012f, .016f, .020f, 16);
                var mark = dial.Roll(-84 + (i * 71) % 167);
                mesh.Panel(Black, mark.Shift(0, .007f, .0205f), .0025f, .010f);
            }
            AmpSocket(controls.Shift(x: -.240f), false);
            mesh.Plate(Black, controls.Shift(.243f, 0, .010f), .022f, .036f, .016f, .003f);
            var rear = new FixtureFrame(f.At(0, .092f, -.124f), -f.X, f.Y);
            mesh.Plate(Black, rear, .528f, .084f, .012f, .009f);
            AmpSocket(rear.Shift(x: .175f), true);
            var handle = new FixtureFrame(f.At(0, .232f), f.X, -f.Z);
            foreach (int s in Signs)
                mesh.Plate(Alloy, handle.Shift(x: s * .101f), .044f, .049f, .017f, .006f, .003f);
            mesh.Cable(Black, f.At(-.101f, .233f), f.At(-.078f, .278f),
                f.At(.078f, .278f), f.At(.101f, .233f), .011f, Compact ? 6 : 14, Compact ? 6 : 8);
            if (Compact) return;
            for (int i = -2; i <= 2; ++i)
            {
                mesh.Panel(Chassis, f.Shift(0, .165f + i * .014f, .145f), .550f, .005f);
                mesh.Panel(Black, rear.Shift(0, .083f + i * .010f, .001f), .470f, .006f);
            }
        }
    }
}
