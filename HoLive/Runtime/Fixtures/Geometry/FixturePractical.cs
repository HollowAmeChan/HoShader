using static HoLive.Fixtures.HoFixtureFinish;
using static HoLive.Fixtures.FixtureFrame;

namespace HoLive.Fixtures
{
    public static partial class HoFixtureGeometry
    {
        // A shallow five-lamp strip for a recessed step or a low stage lip.
        static void Footlights(FixtureMesh head, FixtureMesh lens)
        {
            head.Plate(Chassis, Front(z: -.006f), .309f, .082f, .085f, .012f, .004f, 3);
            head.Plate(Black, Front(z: .037f), .297f, .064f, .006f, .009f);
            for (int i = 0; i < 5; ++i)
                Cell(head, lens, Front((i - 2) * .058f, 0, .045f), .026f, i / 5f, false);
            foreach (int s in Both)
            {
                head.Drum(Black, Side(s, .154f * s), .024f, -.002f, .009f, head.Compact ? 10 : 18);
                head.Plate(Chassis, Front(0, s * .037f, .044f), .298f, .008f, .023f, .003f);
                if (head.Compact) continue;
                Vent(head, Back(s * .124f, 0, -.049f), .046f, .057f, 5);
                Bolt(head, Front(.150f * s, 0, .037f), .0026f);
                for (int k = -2; k <= 2; ++k)
                    head.Plate(Black, Front(0, .041f * s, .013f * k - .009f), .255f, .005f, .006f);
            }
            if (!head.Compact) Sockets(head, Back(z: -.049f));
        }

        // Slim side bracket leaves the diffuser unobstructed. The hinge is at mid-height so a
        // tilted tube stays clear of the foot. Segments run from the socket to the top end cap.
        static void TubeStand(FixtureMesh stand, FixtureMesh pan, FixtureMesh head, FixtureMesh lens,
                              float lift, float clamp, bool hanging)
        {
            stand.Plate(Chassis, Top(y: .013f), .218f, .213f, .017f, .032f, .004f, 4);
            foreach (int s in Both)
            foreach (int r in Both)
            {
                stand.Drum(Black, Top(.080f * s, 0, .076f * r), .014f, 0, .006f, 8);
                Bolt(stand, Top(.080f * s, .0216f, .076f * r), .0034f);
            }
            if (hanging) PipeClamps(stand, clamp);
            stand.Drum(Black, Top(), .041f, .021f, .026f, 16);
            pan.Plate(Chassis, Top(.014f, .007f), .116f, .067f, .014f, .014f, .003f);
            pan.Plate(Chassis, Front(.051f, .5f * lift), .018f, lift, .029f, .005f, .002f);
            var axle = Side(1, .051f, lift);
            pan.Drum(Black, axle, .023f, -.015f, .016f, 16);
            pan.Drum(Chassis, axle, .015f, .015f, .022f, 12);
            Bolt(pan, axle.Shift(z: .0221f), .006f);
            head.Drum(Alloy, Side(1), .011f, .023f, .039f, 12);

            head.Plate(Chassis, Front(), .050f, 1.082f, .035f, .006f, .002f);
            head.Plate(Black, Front(z: .0176f), .046f, 1.009f, .003f, .001f);
            for (int i = 0; i < 16; ++i)
                lens.TubeWindow(Front(0, (i - 7.5f) * .0625f, .0191f), .022f, .06225f, i / 16f);

            foreach (int s in Both)
            {
                float y = .521f * s;
                head.Plate(Black, Front(0, y, .010f), .055f, .042f, .067f, .008f, .003f);
                if (head.Compact) continue;
                head.Plate(Alloy, Front(0, .504f * s, .010f), .056f, .004f, .068f, .001f);
                head.Plate(Black, Back(.015f * s, 0, -.018f), .004f, .99f, .004f);
                Bolt(head, Front(0, y, .0436f), .003f);
                Bolt(head, Back(0, y, -.0236f), .003f);
            }
            if (head.Compact) return;
            var rear = Back(0, -.418f, -.018f);
            head.Plate(Black, rear, .040f, .123f, .005f, .004f);
            head.Panel(Screen, rear.Shift(0, .033f, .003f), .025f, .029f);
            head.Drum(Alloy, rear.Shift(y: -.036f), .013f, .002f, .010f, 12);
            head.Drum(Black, rear.Shift(y: -.036f), .009f, .010f, .011f, 10);
        }
    }
}
