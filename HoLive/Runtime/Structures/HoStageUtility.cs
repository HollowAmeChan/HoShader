using UnityEngine;
using HoLive.Fixtures;
using static HoLive.Fixtures.HoFixtureFinish;
using V = UnityEngine.Vector3;
using U = UnityEngine.Vector2;

namespace HoLive.Structures
{
    public sealed partial class HoStructureBuilder
    {
        // No overlapping caps at the bends. Align the straight sections' tube seams
        // with the elbows by using the same local axes and a multiple of four sides.
        void InvertedU(FixtureFrame f, HoFixtureFinish finish, float half, float bottom,
                       float top, float bend, float tube)
        {
            int sides = Compact ? 8 : 12;
            float x = half - bend, y = top - bend;
            mesh.Turn(finish, new FixtureFrame(f.At(0, top), f.Y, f.Z), sides, (-x, tube), (x, tube));
            foreach (int s in Signs)
            {
                mesh.Turn(finish, new FixtureFrame(f.At(s * half, 0), f.X, -f.Z), sides,
                          (bottom, tube), (y, tube));
                mesh.ArcTube(finish, f.Shift(s * x, y), bend, tube, s > 0 ? 0 : 90, 90,
                             Compact ? 3 : 7, sides);
            }
        }

        /// <summary>
        /// Three-rail barrier, 2.00 m pitch along local X, 1.06 m tall and 0.62 m deep.
        /// The origin is the floor centre, with +Z toward the crowd.
        /// </summary>
        public void CrowdBarrier(V foot, Quaternion rotation)
        {
            var f = UtilityFrame(foot, rotation);
            const float post = .936f, lower = .368f, middle = .704f, top = 1.036f;
            InvertedU(f, Chassis, post, .039f, top, .068f, .024f);
            var across = new FixtureFrame(f.P, f.Y, f.Z);
            foreach (float y in new[] { lower, middle })
                mesh.Turn(Chassis, across.Shift(x: y), Compact ? 8 : 12, (-post, .022f), (post, .022f));
            foreach (int s in Signs)
            {
                var divider = new FixtureFrame(f.At(.312f * s, 0), f.X, -f.Z);
                mesh.Turn(Chassis, divider, Compact ? 8 : 12, (lower, .016f), (top, .016f));
                if (!Compact)
                {
                    // Swaged collars lock the two internal stiles to the rails.
                    foreach (float y in new[] { lower, middle, top })
                    {
                        mesh.Drum(Black, divider, .021f, y == lower ? y : y - .042f,
                                  y == top ? y : y + .042f, 12);
                        mesh.Drum(Alloy, f.Shift(.312f * s, y), .008f, -.028f, .028f, 6);
                    }
                }

                var leg = f.Shift(x: s * post);
                BarrierFoot(leg);
                BarrierLatch(leg.Shift(y: lower), s);
                BarrierLatch(leg.Shift(y: middle), s);
            }
            components++;
        }

        void BarrierFoot(FixtureFrame leg)
        {
            var basePlate = new FixtureFrame(leg.P, leg.X, -leg.Z);
            mesh.Plate(Chassis, basePlate.Shift(z: .034f), .098f, .606f, .036f, .019f, .004f);
            mesh.Drum(Black, basePlate, .036f, .048f, .207f, Compact ? 8 : 12);
            if (!Compact)
            {
                mesh.Drum(Alloy, basePlate, .031f, .207f, .221f, 12);
                mesh.Drum(Accent, leg.Shift(y: .182f), .009f, -.04f, .04f, 6);
            }
            foreach (int d in Signs)
            {
                // Each gusset runs along the T-foot. Keep shoes inside the 2 m module.
                var side = new FixtureFrame(leg.At(0, .049f, .018f * d), leg.Z * d, leg.Y);
                mesh.Prism(Chassis, side, new[] {
                    new U(0, 0), new U(.173f, 0), new U(.173f, .012f),
                    new U(.021f, .122f), new U(0, .122f)
                }, .028f, .002f);
                mesh.Plate(Black, basePlate.Shift(y: d * .253f, z: .010f),
                           .112f, .114f, .020f, .016f, .002f);
                if (!Compact)
                    mesh.Drum(Alloy, basePlate.Shift(y: d * .253f), .011f, .050f, .057f, 6);
            }
        }

        void BarrierLatch(FixtureFrame f, int s)
        {
            var clamp = new FixtureFrame(f.P, f.X, -f.Z);
            mesh.Drum(Black, clamp, .031f, -.043f, .043f, Compact ? 8 : 12);
            var link = new FixtureFrame(f.P, f.Y, f.Z * s);
            // The pin on the right meets the wider left socket of the next section.
            mesh.Drum(Alloy, link, s > 0 ? .014f : .020f, .020f, .064f, Compact ? 8 : 12);
            if (Compact) return;
            mesh.Drum(Chassis, link, .023f, .024f, .041f, 12);
            mesh.Drum(Accent, f, .009f, -.034f, .034f, 6);
        }

        /// <summary>
        /// Wheeled platform cart. The 0.70 x 1.15 m deck is centred above foot.
        /// Load surface at local Y = 0.20 m. Push handle on the -Z end, 1.04 m high.
        /// </summary>
        public void PlatformCart(V foot, Quaternion rotation)
        {
            var f = UtilityFrame(foot, rotation);
            var deck = new FixtureFrame(f.P, f.X, -f.Z);
            mesh.Plate(Alloy, deck.Shift(z: .171f), .678f, 1.128f, .042f, .058f, .004f, 5);
            mesh.Plate(Black, deck.Shift(y: -.042f, z: Compact ? .196f : .195f),
                       .624f, .988f, Compact ? .008f : .006f, .031f, .001f);
            if (!Compact)
            {
                foreach (int s in Signs)
                    mesh.Plate(Chassis, deck.Shift(s * .264f, 0, .142f), .038f, .799f, .019f, .004f, .002f);
                // Raised anti-slip strips define the same flat loading height as the compact mat.
                for (int i = -5; i <= 5; ++i)
                    mesh.Plate(Chassis, deck.Shift(i * .054f, -.042f, .199f),
                               .022f, .932f, .002f, .010f);
            }
            foreach (int x in Signs)
            foreach (int z in Signs)
            {
                var corner = new FixtureFrame(f.At(x * .278f, .171f, z * .503f), x * f.X, z * f.Z);
                int sides = Compact ? 8 : 12;
                mesh.ArcTube(Black, corner, .058f, .014f, 0, 90, Compact ? 3 : 7, sides);
                mesh.Drum(Black, new FixtureFrame(corner.At(.058f, 0), corner.X, -corner.Z), .014f, -.079f, 0, sides);
                mesh.Drum(Black, new FixtureFrame(corner.At(0, .058f), corner.Y, corner.Z), .014f, -.079f, 0, sides);
                CartCaster(f.Shift(x * .264f, 0, z * .452f), z > 0);
            }
            CartHandle(f.Shift(z: -.508f));
            components++;
        }

        void CartHandle(FixtureFrame f)
        {
            const float half = .258f, grip = 1.018f;
            InvertedU(f, Alloy, half, .232f, grip, .064f, .016f);
            var cross = new FixtureFrame(f.P, f.Y, f.Z);
            mesh.Drum(Black, cross.Shift(x: grip), Compact ? .022f : .0214f, -.178f, .178f, Compact ? 8 : 16);
            mesh.Turn(Alloy, cross.Shift(x: .476f), Compact ? 8 : 12, (-half, .012f), (half, .012f));
            mesh.Drum(Chassis, cross.Shift(x: .235f), .014f, -half, half, Compact ? 8 : 12);
            foreach (int s in Signs)
            {
                var hinge = new FixtureFrame(f.At(s * half, .235f), -f.Z, f.Y);
                if (Compact)
                {
                    mesh.Plate(Chassis, hinge.Shift(y: -.012f), .081f, .066f, .072f, .012f);
                    continue;
                }
                mesh.Plate(Chassis, hinge.Shift(y: -.034f), .092f, .022f, .087f, .008f, .002f);
                foreach (int side in Signs)
                    mesh.Plate(Chassis, hinge.Shift(y: -.001f, z: side * .023f),
                               .065f, .076f, .010f, .016f, .0015f);
                mesh.Drum(Black, hinge, .018f, -.033f, .033f, 12);
                mesh.Drum(Accent, hinge, .010f, -.036f, .036f, 6);
                mesh.Drum(Accent, cross.Shift(x: grip, z: s * .169f), .022f, -.004f, .004f, 16);
            }
        }

        void CartCaster(FixtureFrame f, bool swivel)
        {
            // The forward pair trails its swivel plates. The fixed rear pair has brake pedals.
            var crown = new FixtureFrame(f.At(0, .146f), f.X, -f.Z);
            mesh.Plate(Chassis, crown, .092f, .108f, .012f, .008f, .001f);
            mesh.Drum(Alloy, crown, .036f, -.018f, -.005f, Compact ? 8 : 16);
            float trail = swivel ? .026f : 0;
            var axle = new FixtureFrame(f.At(0, .060f, -trail), -f.Z, f.Y);
            if (Compact)
            {
                mesh.Drum(Black, axle, .060f, -.020f, .020f, 12);
                mesh.Drum(Chassis, axle, .016f, -.034f, .034f, 8);
            }
            else
            {
                mesh.Turn(Black, axle, 24, (-.018f, .033f), (-.020f, .041f), (-.020f, .055f),
                    (-.015f, .060f), (.015f, .060f), (.020f, .055f), (.020f, .041f), (.018f, .033f));
                mesh.Drum(Alloy, axle, .034f, -.019f, .019f, 20);
                mesh.Drum(Chassis, axle, .024f, -.021f, .021f, 16);
                mesh.Drum(Black, axle, .014f, -.034f, .034f, 12);
                mesh.Drum(Alloy, axle, .009f, -.037f, .037f, 6);
                if (!swivel)
                {
                    var pedal = axle.Shift(.054f, .058f).Roll(-16);
                    mesh.Plate(Chassis, pedal, .071f, .009f, .062f, .003f);
                    mesh.Plate(Black, pedal.Shift(.011f, .006f), .044f, .007f, .069f, .003f);
                }
            }
            foreach (int s in Signs)
            {
                var cheek = axle.Shift(z: s * .026f);
                mesh.Prism(Alloy, cheek, new[] {
                    new U(-.017f, -.015f), new U(.017f, -.015f),
                    new U(.032f - trail, .071f), new U(-.032f - trail, .071f)
                }, .008f, .001f);
            }
        }
    }
}
