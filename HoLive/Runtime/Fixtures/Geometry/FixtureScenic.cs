using static HoLive.Fixtures.HoFixtureFinish;
using static HoLive.Fixtures.FixtureFrame;
using V = UnityEngine.Vector3;
using U = UnityEngine.Vector2;

namespace HoLive.Fixtures
{
    public static partial class HoFixtureGeometry
    {
        // Four individually lipped pairs. UV1 addresses progress from the top row
        // down, -X then +X in the local frame (the performer's left and right).
        static void Bank8(FixtureMesh m, FixtureMesh lens)
        {
            int n = m.Compact ? 14 : 32;
            m.Plate(Chassis, Front(z: -.016f), .406f, .776f, .159f, .023f, .009f, 4);
            foreach (int s in Both)
            {
                m.Drum(Black, Side(s, s * .202f), .035f, -.004f, .017f, n);
                m.Plate(Black, Front(.195f * s, 0, .063f), .014f, .739f, .097f, .006f, .002f);
                m.Plate(Black, Front(0, .38f * s, .063f), .384f, .014f, .097f, .006f, .002f);
                if (m.Compact) continue;
                var handle = Back(0, s * .265f, -.095f);
                m.Rod(Chassis, handle.At(-.085f, 0, .041f), handle.At(.085f, 0, .041f), .011f, 12);
                foreach (int t in Both)
                {
                    m.Drum(Black, handle.Shift(x: t * .084f), .014f, -.002f, .044f, 10);
                    m.Plate(Black, Front(0, s * .311f, t * .035f - .017f), .41f, .026f, .029f, .005f);
                    Vent(m, Side(s, s * .2031f, .182f * t, -.019f), .115f, .148f, 9);
                }
            }
            for (int row = 0; row < 4; row++)
            {
                var axis = Front(0, (1.5f - row) * .186f, .066f);
                m.Plate(Black, axis, .37f, .182f, .021f, .014f, .004f);
                for (int col = 0; col < 2; col++)
                {
                    var seat = axis.Shift(x: (col - .5f) * .186f);
                    m.Turn(Chassis, seat, n, (.009f,.089f), (.046f,.087f), (.05f,.083f), (.05f,.073f), (.026f,.07f));
                    m.Turn(Alloy, seat, n, (.042f,.074f), (.023f,.063f), (.019f,.059f));
                    lens.Lens(seat.Shift(z:.020f), .060f, .024f, n, m.Compact ? 2 : 5, (row * 2 + col) / 8f);
                    if (m.Compact) continue;
                    m.Turn(Glass, seat, n, (.018f,.061f), (.018f,0));
                    m.Turn(Alloy, seat, n, (.0502f,.082f), (.0502f,.079f));
                    foreach (int k in Both)
                    {
                        m.Rod(Black, seat.At(-.068f, .027f * k, .051f), seat.At(.068f, .027f * k, .051f), .0016f);
                        foreach (int b in Both) Bolt(m, seat.Shift(b * .076f, k * .076f, .011f), .003f);
                    }
                }
            }
            if (m.Compact) return;
            Display(m, Back(0, .062f, -.096f));
            Sockets(m, Back(0, -.055f, -.096f));
            foreach (int s in Both) Vent(m, Back(0, .168f * s, -.096f), .319f, .081f, 7);
        }

        // Scalloped theatre strip. The globe, spun reflector, rolled lip, back
        // rail and two suspension eyes remain separate parts of the silhouette.
        static void Marquee8(FixtureMesh m, FixtureMesh lens)
        {
            m.Plate(Chassis, Front(z: -.033f), .973f,.084f,.077f,.013f,.004f);
            m.Plate(Black, Front(z: .002f), .966f,.062f,.015f,.008f);
            int n = m.Compact ? 12 : 28;
            for (int i = 0; i < 8; i++)
            {
                var f = Front((i - 3.5f) * .12f);
                m.Turn(Black, f, n, (.007f,.037f),(.032f,.056f),(.043f,.058f),(.043f,.052f),(.018f,.032f));
                m.Turn(Alloy, f, n, (.042f,.054f),(.029f,.049f),(.017f,.03f),(.016f,.018f));
                m.Drum(Chassis, f, .021f,.009f,.031f,n);
                if (!m.Compact)
                {
                    m.ArcTube(Alloy, f.Shift(z:.043f),.056f,.0024f,0,360,n,6);
                    for (int j = 0; j < 3; j++)
                        m.ArcTube(Alloy, f.Shift(z:.021f+.004f*j),.021f,.0013f,0,360,16,5);
                }
                lens.Globe(f.Shift(z:.054f),.034f,.034f,.037f,i / 8f,true);
            }
            foreach (int s in Both)
            {
                m.Drum(Black, Side(s, s * .484f),.027f,0,.017f,16);
                m.Plate(Chassis, Front(.481f * s, 0, -.009f),.018f,.077f,.062f,.006f);
                var eye = Front(.384f * s, .055f, -.033f);
                m.ArcTube(Chassis,eye,.017f,.004f,0,360,m.Compact ? 10 : 20,6);
                if (m.Compact) continue;
                Bolt(m,Top(s * .384f,.0422f,-.033f));
                var back = Back(.44f * s, 0, -.072f);
                m.Drum(Alloy,back,.021f,0,.007f,16);
                m.Drum(Black,back,.016f,.006f,.01f,16);
                Vent(m, Back(.245f * s,0,-.072f), .284f,.055f,6);
            }
            if (!m.Compact) Sockets(m,Back(z:-.072f));
        }

        // Open annulus, independent curved windows clockwise from local twelve.
        static void Halo12(FixtureMesh m, FixtureMesh lens)
        {
            int n = m.Compact ? 48 : 120;
            m.Turn(Chassis,Front(),n,(-.041f,.229f),(-.041f,.302f),(-.035f,.31f),
                   (.042f,.31f),(.049f,.304f),(.049f,.295f),(.041f,.294f),(.041f,.236f),
                   (.049f,.235f),(.049f,.227f),(.043f,.221f),(-.034f,.221f),(-.041f,.229f));
            foreach (int s in Both)
                m.Drum(Black,Side(s),.033f,.306f,.327f,m.Compact ? 10 : 20);
            if (!m.Compact)
            {
                foreach (float r in new[] { .23f,.30f }) m.ArcTube(Alloy,Front(z:.049f),r,.0018f,0,360,n,6);
                for (int i=0; i<3; i++)
                    m.Turn(Black,Front(),n,(-.027f+i*.014f,.3105f),(-.021f+i*.014f,.3105f));
                Sockets(m, Back(0,-.265f,-.042f));
            }
            for (int i=0; i<12; i++)
            {
                var sector=Front().Roll(-30 * i);
                lens.HaloWindow(sector.Shift(z:.044f),.265f,.029f,i/12f);
                var seam=sector.Roll(-15).Shift(y:.265f);
                m.Plate(Black,seam.Shift(z:.046f),.0034f,.059f,.011f);
                if (m.Compact) continue;
                var back=seam.Shift(z:-.043f).Roll(180);
                m.Plate(Black,back,.058f,.064f,.006f,.009f,.002f);
                foreach (int s in Both)
                {
                    Bolt(m,BackAt(seam.Shift(0,s*.021f,-.0465f)),.0034f);
                    Bolt(m,seam.Shift(0,s*.035f,.0491f),.0027f);
                }
            }
        }

        static FixtureFrame BackAt(FixtureFrame f) => new FixtureFrame(f.P, -f.X, f.Y);
    }
}
