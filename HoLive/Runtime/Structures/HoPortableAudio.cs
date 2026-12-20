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
        /// Add a floor monitor, centred between its feet. Point +Z towards the performer.
        /// The baffle is angled about 50 degrees above the horizontal.
        /// </summary>
        public void WedgeMonitor(V foot, Quaternion rotation)
        {
            var f = UtilityFrame(foot, rotation);
            var side = new FixtureFrame(f.P, -f.Z, f.Y);
            // Side elevation in (-Z, Y). The sloping edge joins the two baffle rails.
            mesh.Prism(Chassis, side, new[]
            {
                new U(-.198f,.014f), new U(.175f,.014f), new U(.213f,.052f),
                new U(.213f,.205f), new U(.128f,.303f), new U(.110f,.308f),
                new U(.082f,.308f), new U(.070f,.304f), new U(-.204f,.074f),
                new U(-.210f,.058f), new U(-.210f,.026f)
            }, .536f, .010f);
            var slope = (f.Y * .230f - f.Z * .274f).normalized;
            var face = new FixtureFrame(f.At(0, .189f, .067f), f.X, slope);
            AudioBaffle(face, .516f, .332f, true);

            foreach (int sign in Signs)
            {
                var cheek = new FixtureFrame(f.At(.268f * sign, .159f, -.082f), -sign * f.Z, f.Y);
                AudioGrip(cheek.Roll(14 * sign));
                if (!Compact)
                {
                    var plate = new FixtureFrame(f.At(sign * .268f, .076f, .061f), cheek.X, cheek.Y);
                    mesh.Plate(Black, plate, .095f, .064f, .007f, .009f, .002f);
                    AudioSocket(plate.Shift(z: .0035f));
                    foreach (int end in Signs)
                        mesh.Drum(Chassis, plate.Shift(x: end * .037f), .0034f, .003f, .005f, 6);
                }
                foreach (int end in Signs)
                {
                    var pad = new FixtureFrame(f.At(.214f * sign, 0, .145f * end), f.X, -f.Z);
                    mesh.Drum(Black, pad, .024f, 0, .016f, Compact ? 6 : 12);
                }
            }

            var rear = new FixtureFrame(f.At(0, .127f, -.213f), -f.X, f.Y);
            foreach (int sign in Signs)
            {
                var vent = rear.Shift(x: .139f * sign);
                mesh.Plate(Black, vent, .208f, .087f, .006f, .016f, .002f);
                if (Compact) continue;
                for (int k = -2; k <= 2; ++k)
                    mesh.Plate(Chassis, vent.Shift(0, k * .014f, .005f), .190f, .005f, .007f);
            }
            components++;
        }

        /// <summary>
        /// Add a two-way PA on a braced tripod. Foot is directly beneath the mast on
        /// the floor. The grille and one of the tripod legs face the audience on +Z.
        /// </summary>
        public void TripodPA(V foot, Quaternion rotation)
        {
            var f = UtilityFrame(foot, rotation);
            SupportTripod(f);
            if (!Compact) SpeakerLead(f);
            var box = f.Shift(y: 1.698f);
            var top = new FixtureFrame(box.P, f.X, -f.Z);
            // Horizontal section: straight cheeks ahead of two tapered rear corners.
            mesh.Prism(Chassis, top, new[]
            {
                new U(-.175f,-.154f), new U(.175f,-.154f), new U(.195f,-.134f),
                new U(.195f,.047f), new U(.146f,.146f), new U(.117f,.171f),
                new U(-.117f,.171f), new U(-.146f,.146f), new U(-.195f,.047f),
                new U(-.195f,-.134f)
            }, .652f, .014f);
            AudioBaffle(box.Shift(z: .154f), .353f, .615f, false);
            foreach (int sign in Signs)
            {
                var side = new FixtureFrame(box.At(sign * .195f, .025f, .044f), -sign * f.Z, f.Y);
                AudioGrip(side.Roll(90));
                if (Compact) continue;
                foreach (int end in Signs)
                {
                    var footPad = top.Shift(sign * .131f, .091f * end, -.330f);
                    mesh.Drum(Black, footPad, .018f, -.005f, .005f, 10);
                    var lug = side.Shift(0, .251f * end - .025f);
                    mesh.Drum(Black, lug, .017f, -.001f, .002f, 12);
                    mesh.Drum(Chassis, lug, .009f, .002f, .003f, 6);
                }
            }
            AudioGrip(top.Shift(z: .326f));
            AudioControls(new FixtureFrame(box.At(0, 0, -.171f), -f.X, f.Y));
            components++;
        }

        void AudioGrip(FixtureFrame f)
        {
            mesh.Plate(Black, f, .146f, .077f, .008f, .018f, .003f);
            // The bar returns into the two ends of the dark pocket.
            mesh.Plate(Chassis, f.Shift(z: .009f), .137f, .019f, .014f, .007f, .003f);
            if (Compact) return;
            foreach (int end in Signs)
            {
                mesh.Plate(Chassis, f.Shift(end * .063f, 0, .005f), .012f, .026f, .015f, .004f);
                foreach (int sign in Signs)
                    mesh.Drum(Chassis, f.Shift(.057f * end, .027f * sign), .003f, .0035f, .005f, 6);
            }
        }

        void AudioSocket(FixtureFrame f)
        {
            mesh.Turn(Chassis, f, 16, (-.001f, .020f), (.003f, .020f), (.006f, .017f),
                (.006f, .012f), (0, .012f));
            mesh.Turn(Alloy, f, 16, (.0057f, .015f), (.0065f, .014f), (.0065f, .012f), (.003f, .012f));
            mesh.Drum(Black, f, .010f, 0, .002f, 12);
            mesh.Drum(Chassis, f, .004f, .002f, .004f, 8);
        }

        void AudioControls(FixtureFrame f)
        {
            mesh.Plate(Black, f, .207f, .433f, .008f, .018f, .003f);
            if (Compact) return;
            for (int i = -6; i <= 6; ++i)
                mesh.Plate(Chassis, f.Shift(.014f * i, .132f, .009f), .006f, .131f, .014f);
            foreach (int s in Signs)
            {
                var strip = f.Shift(.051f * s, 0, .004f);
                AudioSocket(strip.Shift(y: -.072f));
                mesh.Drum(Chassis, strip, .016f, 0, .013f, 16);
                mesh.Panel(Alloy, strip.Roll(-35 * s).Shift(0, .010f, .0135f), .002f, .008f);
                mesh.Panel(Alloy, strip.Shift(0, -.036f, .0006f), .023f, .003f);
                foreach (int corner in Signs)
                    mesh.Drum(Chassis, strip.Shift(.040f * s, .202f * corner), .003f, -.001f, .002f, 6);
            }
            var inlet = f.Shift(0, -.160f, .006f);
            mesh.Plate(Chassis, inlet, .061f, .074f, .006f, .005f);
            mesh.Plate(Black, inlet.Shift(z: .005f), .045f, .031f, .009f, .006f);
            mesh.Plate(Chassis, f.Shift(.051f, -.160f, .007f), .025f, .036f, .009f, .005f);
            mesh.Panel(Alloy, f.Shift(.051f, -.153f, .012f), .003f, .008f);
        }

        void AudioBaffle(FixtureFrame face, float width, float height, bool landscape)
        {
            mesh.Plate(Black, face.Shift(z: .002f), width, height, .010f, .017f, .003f);
            var driver = landscape ? face.Shift(-.094f, 0) : face.Shift(y: -.123f);
            var horn = landscape ? face.Shift(.146f, .004f).Roll(90) : face.Shift(y: .165f);
            AudioCone(driver);
            AudioHorn(horn, landscape ? .223f : .273f, landscape ? .148f : .179f);

            // Protect the baffle with a dark woven face recessed inside four return lips.
            float w = width - .023f, h = height - .023f;
            var grille = face.Shift(z: .034f);
            foreach (int s in Signs)
            {
                var yRail = grille.Shift(0, .5f * s * (height - .012f), -.014f);
                var xRail = grille.Shift(.5f * s * (width - .012f), 0, -.014f);
                mesh.Plate(Chassis, yRail, width, .015f, .039f, .005f, .003f);
                mesh.Plate(Chassis, xRail, .014f, height - .019f, .039f, .004f, .003f);
                if (Compact) continue;
                foreach (int end in Signs)
                    mesh.Drum(Black, yRail.Shift(x: end * (width * .5f - .022f)), .0035f, .019f, .021f, 6);
            }
            if (!Compact)
            {
                // Clip crossed, low-contrast ribbons to the aperture. The far LOD
                // drops the weave entirely so it won't shimmer on subpixel grilles.
                float halfX = w * .5f, halfY = h * .5f;
                const float pitch = .016f, slope = .80f;
                float limit = halfX + halfY / slope;
                int rows = FloorToInt(limit / pitch);
                foreach (int sign in Signs)
                for (int k = -rows; k <= rows; ++k)
                {
                    float c = pitch * k;
                    float left = Max(-halfX, c - halfY / slope);
                    float right = Min(halfX, c + halfY / slope);
                    if (right - left < .004f) continue;
                    float x = .5f * (left + right);
                    V tangent = (grille.X + sign * slope * grille.Y).normalized;
                    V p = grille.At(x, sign * slope * (x - c), .0003f * sign);
                    var wire = new FixtureFrame(p, tangent, V.Cross(grille.Z, tangent));
                    mesh.Panel(Black, wire, (right - left) * Sqrt(1 + slope * slope), .0026f);
                }
            }

            var badge = grille.Shift(0, -.5f * h + .017f, .002f);
            mesh.Plate(Black, badge, .052f, .025f, .005f, .004f);
            mesh.Panel(Alloy, badge.Shift(z: .003f), .029f, .008f);
        }

        void AudioCone(FixtureFrame f)
        {
            int n = Compact ? 16 : 36;
            mesh.Turn(Chassis, f, n, (.006f, .146f), (.018f, .143f), (.021f, .129f),
                (.016f, .115f), (.008f, .054f));
            mesh.Turn(Black, f, n, (.008f, .054f), (.021f, .039f), (.026f, .016f), (.026f, 0));
            if (Compact) return;
            mesh.Turn(Black, f, n, (.020f, .131f), (.026f, .128f), (.028f, .122f),
                (.024f, .118f), (.016f, .114f));
            for (int i = 0; i < 8; ++i)
                mesh.Drum(Black, f.Roll(i * 45f + 22.5f).Shift(x: .136f), .004f, .018f, .022f, 6);
        }

        void AudioHorn(FixtureFrame f, float width, float height)
        {
            // Four tapered waveguide surfaces around a recessed circular throat.
            float x = width * .5f, y = height * .5f;
            const float neck = .021f;
            for (int k = 0; k < 4; ++k)
            {
                var side = f.Roll(k * 90f);
                float edge = k % 2 == 0 ? x : y, reach = k % 2 == 0 ? y : x;
                V flare = side.Y * (reach - neck) + side.Z * .021f;
                var panel = new FixtureFrame(side.At(0, neck, .008f), side.X, flare.normalized);
                mesh.Prism(Chassis, panel, new[]
                {
                    new U(-neck, 0), new U(neck, 0),
                    new U(edge, flare.magnitude), new U(-edge, flare.magnitude)
                }, .0015f);
            }
            if (Compact) return;
            mesh.Turn(Black, f, 16, (.009f, .024f), (.012f, .018f), (.007f, .012f));
            mesh.Drum(Chassis, f, .004f, .007f, .010f, 10);
        }

        /// <summary>Local centre of the horizontal 50 mm lighting rail.</summary>
        public const float LightStandHeight = 2.30f;

        /// <summary>Braced lighting tripod with a two-metre crossbar along local X.</summary>
        public void LightStand(V foot, Quaternion rotation)
        {
            var f = UtilityFrame(foot, rotation);
            SupportTripod(f);
            var pole = new FixtureFrame(f.P, f.X, -f.Z);
            var cross = new FixtureFrame(f.At(0, LightStandHeight), -f.Z, f.Y);
            int n = Compact ? 8 : 16;
            mesh.Drum(Chassis, pole, .018f, 1.375f, LightStandHeight, n);
            mesh.Drum(Black, pole, .030f, LightStandHeight - .088f, LightStandHeight, n);
            mesh.Drum(Chassis, cross, TubeRadius, -.99f, .99f, n);
            mesh.Drum(Black, cross, .037f, -.056f, .056f, n);
            foreach (int s in Signs)
            {
                mesh.Drum(Black, cross.Shift(z: .992f * s), .028f, -.008f, .008f, n);
                var start = f.At(0, 1.913f);
                var end = f.At(.429f * s, LightStandHeight);
                mesh.Bar(Chassis, start, end, .013f, .020f);
                mesh.Drum(Black, cross.Shift(z: .429f * s), .029f, -.017f, .017f, n);
                if (Compact) continue;
                mesh.Drum(Alloy, f.Shift(.429f * s, LightStandHeight), .005f, -.035f, .035f, 6);
                mesh.Drum(Alloy, cross.Shift(z: .972f * s), .0255f, -.006f, .006f, n);
            }
            mesh.Drum(Black, pole, .028f, 1.892f, 1.936f, n);
            mesh.Drum(Alloy, f.Shift(y: 1.913f), .005f, -.033f, .033f, 6);
            components++;
        }

        void SupportTripod(FixtureFrame f)
        {
            int n = Compact ? 8 : 16;
            var mast = new FixtureFrame(f.P, f.X, -f.Z);
            mesh.Drum(Chassis, mast, .020f, .118f, .955f, n);
            mesh.Drum(Chassis, mast, .0175f, .950f, 1.375f, n);
            mesh.Drum(Black, mast, .031f, .920f, .973f, n);
            mesh.Drum(Black, mast, .051f, 1.344f, 1.375f, n);
            mesh.Drum(Black, mast, .037f, .490f, .558f, n);
            mesh.Drum(Black, mast, .030f, .143f, .193f, n);

            for (int i = 0; i < 3; ++i)
            {
                var spoke = new FixtureFrame(f.P, mast.Roll(i * 120f).X, f.Y);
                V hip = spoke.At(0, .524f, .031f), toe = spoke.At(0, .023f, .489f);
                V along = (toe - hip).normalized;
                var leg = new FixtureFrame(hip, spoke.X, V.Cross(along, spoke.X));
                float length = (toe - hip).magnitude;
                mesh.Drum(Chassis, leg, .014f, 0, length, n);
                mesh.Plate(Black, spoke.Shift(0, .017f, .489f), .048f, .034f, .068f, .009f, .004f);

                V joint = V.Lerp(hip, toe, .46f);
                var braceStart = spoke.At(0, .167f, .024f);
                var axis = (joint - braceStart).normalized;
                var brace = new FixtureFrame((braceStart + joint) * .5f, spoke.X, V.Cross(axis, spoke.X));
                mesh.Plate(Chassis, brace, .009f, .016f, (joint - braceStart).magnitude);
                if (Compact) continue;

                mesh.Drum(Black, leg, .018f, length - .067f, length, n);
                mesh.Drum(Black, leg, .020f, length * .46f - .019f, length * .46f + .019f, n);
                mesh.Plate(Black, spoke.Shift(0, .524f, .038f), .041f, .051f, .042f, .007f, .003f);
                var pin = new FixtureFrame(hip, -spoke.Z, f.Y);
                mesh.Drum(Alloy, pin, .007f, -.023f, .023f, 6);
                mesh.Drum(Alloy, new FixtureFrame(joint, -spoke.Z, f.Y), .0055f, -.021f, .021f, 6);
            }
            if (Compact) return;
            // Sliding collar with adjustment holes, a cross pin and pull ring.
            mesh.Drum(Alloy, mast, .0215f, .974f, .980f, n);
            for (int k = 0; k < 5; ++k)
                mesh.Drum(Black, f.Shift(y: 1.056f + .053f * k), .0045f, -.018f, .018f, 8);
            var lockPin = new FixtureFrame(f.At(0, .996f), -f.Z, f.Y);
            mesh.Drum(Alloy, lockPin, .005f, -.038f, .039f, 8);
            mesh.ArcTube(Alloy, lockPin.Shift(0, -.016f, .034f), .016f, .0018f, 0, 360, 16, 6);
            mesh.Drum(Chassis, lockPin.Shift(y: -.049f), .006f, -.049f, -.027f, 8);
            mesh.Plate(Black, f.Shift(-.054f, .947f), .015f, .017f, .060f, .005f, .003f);
        }

        void SpeakerLead(FixtureFrame f)
        {
            const int n = 16;
            var mast = new FixtureFrame(f.P, f.X, -f.Z);
            // The lead uses tangent bends in a local plane. Matching the eight-sided
            // tube seams keeps every vertex rigid under arbitrary stand rotations.
            var inlet = new FixtureFrame(f.At(0, 1.538f, -.185f), -f.X, f.Y);
            mesh.Turn(Black, inlet, 10, (0, .012f), (.028f, .012f), (.036f, .007f), (.042f, .007f), (.042f, 0));
            var plane = new FixtureFrame(f.P, -f.Z, f.Y);
            const float wire = .0045f;
            float angle = Atan2(.6f, .8f) * Rad2Deg;
            mesh.ArcTube(Black, plane.Shift(.227f, 1.495f), .043f, wire, -angle, 90 + angle, 14, 8);
            var drop = new FixtureFrame(plane.At(.2614f, 1.4692f), .8f * plane.X - .6f * plane.Y, plane.Z);
            mesh.Turn(Black, drop, 8, (0, wire), (.324f, wire));
            mesh.ArcTube(Black, plane.Shift(.147f, 1.150f), .100f, wire, 180 - angle, angle, 6, 8);
            mesh.Turn(Black, mast.Shift(y: .047f), 8, (.077f, wire), (1.150f, wire));
            mesh.Drum(Black, mast, .045f, 1.136f, 1.150f, n);
            mesh.Drum(Black, mast, .045f, .403f, .417f, n);
            mesh.ArcTube(Black, plane.Shift(.114f, .077f), .067f, wire, 180, 90, 9, 8);
            var plug = f.Shift(y: .010f);
            mesh.Turn(Black, plug, 8, (-.135f, wire), (-.114f, wire));
            mesh.Drum(Black, plug, .010f, -.190f, -.133f, 12);
            mesh.Drum(Alloy, plug, .007f, -.207f, -.188f, 10);
        }
    }
}
