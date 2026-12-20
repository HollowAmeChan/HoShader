using static HoLive.Fixtures.HoFixtureFinish;
using static HoLive.Fixtures.FixtureFrame;
using V = UnityEngine.Vector3;

namespace HoLive.Fixtures
{
    public static partial class HoFixtureGeometry
    {
        static void CoolingFan(FixtureMesh m, FixtureFrame f, float r)
        {
            int n = m.Compact ? 12 : 22;
            m.Drum(Black, f, r, -.002f, .002f, n);
            if (m.Compact) return;
            m.Turn(Chassis, f, n, (0, r * 1.07f), (.007f, r * 1.05f), (.007f, r * .96f), (.002f, r * .96f));
            m.Drum(Chassis, f, r * .24f, .002f, .006f, 16);
            m.Drum(Black, f, r * .18f, .006f, .007f, 12);
            for (int i = 0; i < 3; ++i)
            {
                float radius = r * (.37f + .21f * i);
                m.Turn(Chassis, f, n, (.003f, radius), (.005f, radius), (.005f, radius - r * .041f));
            }
            for (int i = 0; i < 6; ++i)
            {
                var ray = f.Roll(i * 60);
                m.Plate(Chassis, ray.Shift(0, r * .6f, .0054f), .004f, r * .8f, .002f);
            }
        }

        static void MovingHead(FixtureMesh m, FixtureMesh lens, bool wash)
        {
            var axis = Front();
            int n = m.Compact ? 16 : 28;
            float radius = wash ? .153f : .136f;
            float shoulder = wash ? .071f : .115f;
            float rear = wash ? -.132f : -.192f;
            m.Turn(Chassis, axis, n, (rear, 0), (rear, .092f), (rear + .029f, .119f),
                (rear + .074f, radius), (.033f, radius), (shoulder, radius - .010f));
            m.Turn(Chassis, axis, n, (shoulder, radius - .010f),
                (wash ? .083f : .129f, wash ? .159f : .123f));
            CoolingFan(m, Back(0, 0, rear), .077f);

            // Moulded shoulder covers, gaskets and the tilt bearing interface.
            foreach (int s in Both)
            {
                var axle = Side(s, s * radius, 0, 0);
                float w = wash ? .127f : .172f;
                m.Plate(Chassis, axle.Shift(z: -.008f), w, .133f, .029f, .032f, .010f);
                m.Drum(Black, axle, .056f, .006f, .012f, m.Compact ? 12 : 24);
                m.Drum(Chassis, axle, .044f, .011f, .023f, m.Compact ? 10 : 24);
                if (m.Compact) continue;
                for (int i = 0; i < 4; ++i)
                    Bolt(m, axle.Roll(90 * i + 45).Shift(0, .069f, .0068f), .0047f);
                m.Plate(Chassis, Top(0, s * (radius - .007f), wash ? -.004f : -.025f),
                    .145f, wash ? .122f : .21f, .024f, .026f, .007f, 2);
                var spine = new FixtureFrame(new V(0, s * (radius + .0055f), wash ? -.004f : -.025f),
                                             V.right, -s * V.forward);
                Vent(m, spine, .092f, wash ? .072f : .137f, wash ? 7 : 11);
                foreach (int q in Both)
                    m.Plate(Black, spine.Shift(.056f * q, 0, .0004f), .006f, wash ? .080f : .15f, .003f, .002f);

                // The fasteners sit on a rib that follows the barrel profile.
                foreach (int q in Both)
                {
                    var diagonal = axis.Roll(s * (q > 0 ? 46 : 134));
                    var rib = new FixtureFrame(diagonal.At(0, radius - .004f, wash ? -.015f : -.036f),
                                               diagonal.X, -diagonal.Z);
                    m.Plate(Black, rib, .038f, wash ? .105f : .186f, .012f, .008f, .003f);
                    m.Plate(Chassis, rib.Shift(z: .006f), .019f, wash ? .089f : .164f, .009f, .005f, .002f);
                    foreach (int end in Both)
                        Bolt(m, rib.Shift(0, end * (wash ? .032f : .070f), .0106f), .0038f);
                }
            }
            if (!m.Compact)
            {
                var tail = Back(0, 0, rear);
                for (int i = 0; i < 6; ++i)
                    Bolt(m, tail.Roll(i * 60).Shift(0, .086f, .0002f), .0038f);
                int count = wash ? 2 : 4;
                for (int j = 0; j < count; ++j)
                {
                    float z = rear + .037f + j * .010f;
                    float r = .119f + (radius - .119f) * (z - rear - .029f) / .045f;
                    m.Turn(Black, axis, n, (z - .002f, r - .002f), (z, r + .004f),
                        (z + .004f, r + .004f), (z + .006f, r - .002f));
                }
            }
            if (wash) WashArray(m, lens, axis);
            else Fresnel(m, lens, axis);
        }

        static void QuadBlinder(FixtureMesh m, FixtureMesh lens)
        {
            m.Plate(Chassis, Front(0, 0, -.012f), .398f, .398f, .182f, .023f, .013f);
            m.Plate(Black, Front(0, 0, .078f), .386f, .386f, .011f, .018f, .003f);
            m.Plate(Black, Back(0, 0, -.104f), .360f, .353f, .018f, .024f, .006f);

            foreach (int s in Both)
            {
                m.Drum(Black, Side(s, s * .197f), .039f, -.005f, .011f, m.Compact ? 10 : 20);
                if (m.Compact) continue;
                Vent(m, Side(s, s * .1994f, .107f), .105f, .09f, 9);
                Vent(m, Side(s, s * .1994f, -.107f), .105f, .09f, 9);
                m.Plate(Chassis, Front(s * .193f, 0, .081f), .010f, .355f, .009f, .004f, .002f);
                m.Plate(Chassis, Front(0, s * .193f, .081f), .355f, .010f, .009f, .004f, .002f);
                m.Plate(Chassis, Front(0, s * .096f, .088f), .006f, .182f, .010f);
                m.Plate(Chassis, Front(s * .096f, 0, .088f), .182f, .006f, .010f);
                CoolingFan(m, Back(.095f * s, .078f, -.114f), .055f);
                foreach (int q in Both) Bolt(m, Front(.184f * s, .184f * q, .084f), .005f);
            }
            if (!m.Compact)
            {
                Display(m, Back(0, -.028f, -.1138f));
                Sockets(m, Back(0, -.109f, -.1138f));
                Bolt(m, Front(0, 0, .0935f), .007f);
                Bolt(m, Front(0, .191f, .0858f), .004f);
                Bolt(m, Front(0, -.191f, .0858f), .004f);
            }
            for (int i = 0; i < 4; ++i)
            {
                float x = (i & 1) == 0 ? -.094f : .094f;
                float y = i < 2 ? .094f : -.094f;
                ParReflector(m, lens, Front(x, y), i * .25f);
            }
        }

        static void Batten(FixtureMesh m, FixtureMesh lens)
        {
            m.Plate(Chassis, Front(0, 0, -.008f), .994f, .117f, .117f, .013f, .006f);
            m.Plate(Black, Front(0, 0, .052f), .961f, .094f, .009f, .013f, .003f);
            foreach (int s in Both)
            {
                var end = Side(s, .498f * s);
                m.Plate(Black, end, .138f, .128f, .010f, .012f, .003f);
                // Slightly flared barn doors keep light off the truss.
                var flap = new FixtureFrame(new V(0, .061f * s, .058f), V.right,
                    new V(0, .182f * s, .9833f).normalized);
                m.Plate(Chassis, flap, .972f, .054f, .004f, .005f, .001f);
                if (m.Compact) continue;
                foreach (int q in Both)
                {
                    Bolt(m, end.Shift(.045f * q, .042f, .0051f), .004f);
                    Bolt(m, end.Shift(.045f * q, -.042f, .0051f), .004f);
                }
                for (int i = 0; i < 3; ++i)
                    m.Plate(Black, Top(0, s * .061f, -.046f + i * .025f), .960f, .009f, .008f);
                Vent(m, Back(.336f * s, 0, -.067f), .208f, .071f, 6);
            }
            if (!m.Compact)
            {
                Display(m, Back(.102f, 0, -.067f));
                Sockets(m, Back(-.105f, 0, -.067f));
            }
            for (int i = 0; i < 12; ++i)
            {
                var socket = Front((i - 5.5f) * .078f, 0, .063f);
                Cell(m, lens, socket, .0355f, i / 12f, false);
                if (m.Compact || i == 11) continue;
                m.Plate(Chassis, socket.Shift(.039f, 0, -.003f), .003f, .083f, .009f);
            }
        }
    }
}
