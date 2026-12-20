using static HoLive.Fixtures.HoFixtureFinish;
using static HoLive.Fixtures.FixtureFrame;
using V = UnityEngine.Vector3;
using U = UnityEngine.Vector2;

namespace HoLive.Fixtures
{
    public static partial class HoFixtureGeometry
    {
        static void Bolt(FixtureMesh m, FixtureFrame f, float radius = .005f)
        {
            if (m.Compact) return;
            m.Turn(Alloy, f, 6, (-.001f, radius), (.0014f, radius), (.002f, radius * .84f), (.002f, 0));
            m.Panel(Black, f.Roll(30).Shift(z: .0021f), radius * 1.2f, radius * .25f);
        }

        static void Vent(FixtureMesh m, FixtureFrame f, float width, float height, int count)
        {
            if (m.Compact)
            {
                m.Panel(Black, f, width, height);
                return;
            }
            m.Plate(Black, f, width, height, .002f, .005f, 0, 1);
            for (int i = 1; i <= count; ++i)
            {
                float pitch = height / (count + 1);
                float y = i * pitch - height * .5f;
                m.Plate(Chassis, f.Shift(y: y, z: .0025f), width * .94f, pitch * .39f, .0045f);
            }
        }

        static void Display(FixtureMesh m, FixtureFrame f)
        {
            m.Plate(Black, f, .197f, .062f, .005f, .008f, .001f, 1);
            if (m.Compact) return;
            var screen = f.Shift(-.037f, 0, .003f);
            m.Plate(Glass, screen, .091f, .041f, .0015f, .003f);
            // Seven-segment address and small status lights, independent from the output lens.
            for (int i = 0; i < 3; i++)
            {
                // The viewing camera looks along -Z, so increasing local X runs right to left.
                var digit = screen.Shift(.019f - i * .019f, 0, .001f);
                for (int s = -1; s <= 1; s += 2)
                {
                    if (i < 2) m.Panel(Screen, digit.Shift(y: .0112f * s), .009f, .0016f);
                    m.Panel(Screen, digit.Shift(-.0055f, s * .0056f), .0018f, .009f);
                    if (i < 2) m.Panel(Screen, digit.Shift(.0055f, s * .0056f), .0018f, .009f);
                }
            }
            for (int i = 0; i < 4; ++i)
            {
                var key = f.Shift(.023f + i * .018f, -.005f, .003f);
                m.Plate(Chassis, key, .014f, .017f, .006f, .002f, .0007f, 1);
                m.Panel(i == 3 ? Accent : Alloy, key.Shift(z: .0032f), .006f, .0014f);
                m.Drum(i < 2 ? Screen : Black, key.Shift(y: .021f), .0021f, 0, .0007f, 8);
            }
            for (int s = -1; s <= 1; s += 2) Bolt(m, f.Shift(s * .09f, 0, .0026f), .0033f);
        }

        static void Sockets(FixtureMesh m, FixtureFrame f)
        {
            m.Plate(Black, f, .175f, .058f, .004f, .004f, 0, 1);
            if (m.Compact) return;
            for (int i = 0; i < 4; ++i)
            {
                var port = f.Shift(-.063f + i * .042f);
                var rim = i == 0 ? Accent : i == 1 ? Glass : Alloy;
                m.Turn(rim, port, 14, (.002f, .0165f), (.007f, .0165f), (.008f, .015f), (.008f, .012f), (.002f, .012f));
                for (int k = 0; k < 3; ++k)
                    m.Drum(i < 2 ? Alloy : Accent, port.Roll(k * 120).Shift(y: .006f), .0015f, .002f, .005f, 5);
            }
            foreach (int s in Both) Bolt(m, f.Shift(.08f * s, .02f, .0021f), .003f);
        }

        static readonly int[] Both = { -1, 1 };

        static void PipeClamps(FixtureMesh m, float offset)
        {
            foreach (int s in Both)
            {
                float x = s * offset;
                var ring = Side(s, x, ClampCentreY);
                // Closed hook with a 51 mm bore. The pipe runs through both clamps.
                int sides = m.Compact ? 10 : 24;
                float bore = .0255f / UnityEngine.Mathf.Cos(UnityEngine.Mathf.PI / sides);
                m.Turn(Chassis, ring, sides,
                    (-.013f, bore), (-.013f, .036f), (.013f, .036f), (.013f, bore), (-.013f, bore));
                m.Plate(Chassis, Top(x, -.043f), .033f, .042f, .026f, .004f, .003f);
                m.Drum(Alloy, Top(x), .011f, -.041f, .014f, 8);
                if (m.Compact) continue;
                m.Plate(Alloy, ring.Shift(-.036f, .001f), .018f, .028f, .026f, .003f);
                m.Drum(Black, Top(x, ClampCentreY, s * .038f), .0045f, -.025f, .026f, 8);
                m.Bar(Accent, new V(x - .017f, -.061f, s * .038f), new V(x + .017f, -.061f, s * .038f), .009f, .008f);
                m.Drum(Alloy, ring.Shift(x: .029f), .006f, -.014f, .014f, 10);
                Bolt(m, ring.Shift(.029f, 0, .014f), .004f);
            }
            if (m.Compact) return;
            // Slack safety wire on one side of the pipe. It belongs to the fixed base.
            V a = new V(-offset, .013f, -.051f), b = new V(offset, .013f, -.051f);
            m.Cable(Black, a, new V(-offset, -.166f, -.084f), new V(offset, -.166f, -.084f), b, .0038f);
            foreach (int s in Both) m.Drum(Alloy, Top(s * offset, 0, -.051f), .008f, -.022f, .013f, 8);
        }

        static void MotorBase(FixtureMesh m, bool hanging, float clamp)
        {
            var top = Top();
            m.Plate(Black, top.Shift(z: .021f), .404f, .268f, .025f, .045f, .004f);
            m.Plate(Chassis, top.Shift(z: .062f), .430f, .294f, .082f, .038f, .010f);
            m.Plate(Black, top.Shift(z: .103f), .387f, .255f, .007f, .035f, .002f);
            m.Turn(Chassis, top, m.Compact ? 16 : 32, (.105f, .126f), (.115f, .120f), (.116f, 0));
            m.Drum(Black, top, .097f, .114f, .122f, m.Compact ? 12 : 32);
            Display(m, Front(0, .060f, .148f));
            if (!m.Compact) Sockets(m, Back(0, .061f, -.148f));
            foreach (int s in Both)
            {
                foreach (int q in Both)
                {
                    if (!hanging) m.Drum(Black, Top(s * .164f, 0, q * .098f), .022f, 0, .014f, m.Compact ? 6 : 12);
                    if (m.Compact) continue;
                    Bolt(m, Top(s * .158f, .1066f, q * .091f));
                    m.Plate(Black, Side(s, s * .217f, .062f, q * .063f), .026f, .038f, .023f, .004f);
                }
                if (m.Compact) continue;
                // Recessed grab handle, with the frame returning into the two mounting lugs.
                m.Rod(Black, new V(s * .226f, .062f, -.065f), new V(s * .226f, .062f, .065f), .0105f, 10);
                Vent(m, Front(s * .139f, .062f, .1474f), .051f, .049f, 5);
                m.Plate(Alloy, Back(s * .134f, .061f, -.148f), .045f, .030f, .003f, .003f);
                m.Plate(Black, Back(s * .134f, .061f, -.152f), .033f, .017f, .009f, .002f);
            }
            if (hanging) PipeClamps(m, clamp);
        }

        static void MotorYoke(FixtureMesh m, float lift, bool wide)
        {
            float x = wide ? .206f : .188f;
            int n = m.Compact ? 12 : 28;
            m.Drum(Chassis, Top(), .107f, 0, .032f, n);
            m.Plate(Chassis, Top(0, .045f), 2 * x + .047f, .158f, .062f, .043f, .011f, 3);
            m.Plate(Black, Top(0, .075f), x * 2f, .116f, .009f, .025f, .003f);
            if (!m.Compact)
            {
                m.Turn(Accent, Top(), 32, (.004f, .108f), (.008f, .108f));
                for (int j = -2; j <= 2; ++j)
                    m.Panel(j == 0 ? Accent : Black, Front(j * .016f, .047f, .0793f), .007f, .018f);
            }
            foreach (int s in Both)
            {
                var shaft = Side(s, s * x, lift);
                var outer = shaft.Shift(z: .027f);
                var shape = new[]
                {
                    new U(-.070f, .037f - lift), new U(.070f, .037f - lift),
                    new U(.080f, .090f - lift), new U(.059f, .005f),
                    new U(.043f, .046f), new U(.019f, .061f), new U(-.022f, .061f),
                    new U(-.049f, .041f), new U(-.061f, .007f), new U(-.079f, .105f - lift)
                };
                m.Prism(Chassis, shaft, shape, .054f, .007f);
                // The cylindrical trunnion overlaps a boss on the rotating barrel.
                m.Drum(Black, shaft, .049f, -.058f, .034f, n);
                m.Drum(Chassis, shaft, .036f, .033f, .039f, n);
                if (m.Compact) continue;

                // Narrow faceted edges of the yoke face the stage camera. Align a slotted
                // service strip and its captive screws to the actual tapered profile.
                foreach (int edge in Both)
                {
                    int k = edge > 0 ? 2 : 8;
                    var a = shaft.At(shape[k], 0);
                    var b = shaft.At(shape[k + 1], 0);
                    var rise = (edge * (b - a)).normalized;
                    var panel = new FixtureFrame((a + b) * .5f, -edge * s * V.right, rise);
                    float length = (a - b).magnitude - .045f;
                    m.Plate(Black, panel.Shift(z: .0005f), .021f, length, .003f, .006f);
                    m.Plate(Chassis, panel.Shift(z: .002f), .014f, length - .055f, .003f, .004f);
                    for (int row = 0; row < 4; ++row)
                        m.Panel(Black, panel.Shift(0, length * .5f - .039f - row * .009f, .0037f), .010f, .0035f);
                    m.Panel(Accent, panel.Shift(0, -length * .5f + .039f, .0037f), .011f, .005f);
                    foreach (int end in Both)
                        Bolt(m, panel.Shift(0, end * (length * .5f - .012f), .0021f), .0035f);
                }

                var cheek = outer.Shift(y: (.06f - lift) * .5f);
                m.Plate(Black, cheek, .109f, lift - .076f, .009f, .024f, .003f, 2);
                m.Plate(Chassis, cheek.Shift(z: .004f), .092f, lift - .095f, .009f, .020f, .003f, 2);
                Vent(m, outer.Shift(0, -.105f, .009f), .059f, .061f, 6);
                m.Plate(Accent, outer.Shift(-.030f, .120f - lift, .009f), .005f, .054f, .002f);
                m.Plate(Black, outer.Shift(.007f, .120f - lift, .009f), .040f, .012f, .002f);
                m.Turn(Alloy, shaft, n, (.038f, .037f), (.040f, .035f), (.040f, .030f));
                m.Drum(Black, shaft, .026f, .039f, .040f, n);
                Bolt(m, shaft.Shift(z: .040f), .010f);
                for (int i = -2; i <= 2; ++i)
                    m.Panel(i == 0 ? Accent : Alloy, shaft.Roll(i * 19).Shift(0, .043f, .0342f), .002f, i == 0 ? .009f : .005f);
                for (int i = -1; i <= 1; i += 2)
                    Bolt(m, outer.Shift(.033f * i, .090f - lift, .0087f), .0034f);
            }
        }

        static void FloorStand(FixtureMesh stand, FixtureMesh pan, float lift,
            float x, float depth, float clamp, bool hanging)
        {
            stand.Plate(Chassis, Top(0, .013f), 2 * x + .012f, depth, .016f, .018f, .004f);
            foreach (int s in Both)
            {
                if (!hanging)
                    stand.Plate(Black, Top(s * (x - .035f), .003f), .049f, depth - .024f, .006f, .005f);
                else
                    stand.Plate(Black, Top(s * (x - .035f), .004f), .049f, depth - .024f, .008f, .005f);
                foreach (int d in Both) Bolt(stand, Top((x - .031f) * s, .0211f, (depth * .5f - .03f) * d));
            }
            if (hanging) PipeClamps(stand, clamp);
            stand.Drum(Black, Top(), .051f, .021f, .026f, 14);
            pan.Plate(Chassis, Top(0, .007f), 2 * x + .018f, .076f, .014f, .009f, .003f);
            foreach (int s in Both)
            {
                var arm = Side(s, s * x, lift);
                pan.Plate(Chassis, arm.Shift(y: -.5f * lift + .016f), .072f, lift + .032f, .019f, .032f, .003f, 3);
                pan.Drum(Black, arm, .031f, -.028f, .014f, 12);
                pan.Drum(Chassis, arm, .022f, .013f, .022f, 10);
                if (pan.Compact) continue;
                pan.Plate(Black, arm.Shift(0, -.5f * lift, .010f), .015f, lift - .079f, .002f, .006f);
                pan.Turn(Alloy, arm, 16, (.014f, .027f), (.014f, .022f));
                Bolt(pan, arm.Shift(z: .0221f), .009f);
                for (int k = 0; k < 5; ++k)
                    pan.Panel(k == 2 ? Accent : Alloy, arm.Roll((k - 2) * 21).Shift(0, -.026f, .0143f), .002f, .005f);
            }
        }
    }
}
