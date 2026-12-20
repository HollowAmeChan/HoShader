using static HoLive.Fixtures.HoFixtureFinish;
using static HoLive.Fixtures.FixtureFrame;
using V = UnityEngine.Vector3;

namespace HoLive.Fixtures
{
    public static partial class HoFixtureGeometry
    {
        // Long-throw head with a ventilated rear housing, sliding barrel and large exit pupil.
        static void BeamHead(FixtureMesh m, FixtureMesh lens)
        {
            var axis = Front();
            int n = m.Compact ? 20 : 48;
            m.Turn(Chassis, axis, n, (-.233f, 0), (-.233f, .092f), (-.219f, .116f),
                (-.167f, .145f), (-.103f, .157f), (.036f, .157f), (.09f, .139f),
                (.103f, .128f), (.103f, .108f));
            m.Turn(Black, axis, n, (.080f, .116f), (.119f, .119f), (.122f, .126f),
                (.259f, .131f), (.265f, .140f), (.301f, .14f), (.309f, .133f),
                (.309f, .121f), (.289f, .117f));
            m.Turn(Glass, axis, n, (.289f, .117f), (.284f, .111f), (.287f, .109f), (.287f, 0));
            lens.Lens(axis.Shift(z: .288f), .109f, .028f, n, m.Compact ? 3 : 8);
            CoolingFan(m, Back(z: -.233f), .081f);
            foreach (int s in Both)
            {
                var boss = Side(s, .148f * s);
                m.Plate(Chassis, boss, .184f, .143f, .025f, .047f, .008f);
                m.Drum(Black, boss, .058f, .011f, .023f, m.Compact ? 12 : 28);
                if (m.Compact) continue;
                for (int k = 0; k < 4; k++)
                    Bolt(m, boss.Roll(45 + 90 * k).Shift(0, .073f, .013f), .004f);
                var spine = new FixtureFrame(new V(0,.151f * s,-.052f), V.right, -s * V.forward);
                m.Plate(Chassis, spine, .154f, .197f, .022f, .029f, .006f);
                Vent(m, spine.Shift(z: .0118f), .109f, .155f, 12);
                foreach (int q in Both)
                    m.Plate(Black, spine.Shift(.0625f*q, 0, .012f), .009f, .143f, .003f, .003f);
            }
            if (m.Compact) return;
            m.Turn(Alloy, axis, n, (.3092f,.131f), (.3092f,.127f));
            m.Turn(Accent, axis, n, (.243f,.131f), (.245f,.133f), (.253f,.133f), (.255f,.131f));
            m.Turn(Alloy, axis, n, (.289f,.116f), (.289f,.11f));
            // Rubber grip ribs around the objective and six cooling rings on the shoulder.
            for (int i = 0; i < 16; i++)
            {
                var spoke = axis.Roll(i * 22.5f);
                m.Plate(Chassis, spoke.Shift(0,.13f,.178f), .016f, .012f, .109f, .004f, .002f);
                if ((i & 1) == 0) Bolt(m, spoke.Shift(0,.124f,.3095f), .0027f);
            }
            for (int k = 0; k < 6; k++)
            {
                float z = -.161f + k * .010f, r = .148f + k * .002f;
                m.Turn(Black, axis, 28, (z,r-.005f), (z+.002f,r+.005f),
                    (z+.005f,r+.005f), (z+.007f,r-.005f));
            }
        }

        // Short seven-emitter wash and snooted single-emitter uplight share their trunnions.
        static void ParCan(FixtureMesh m, FixtureMesh lens, bool seven)
        {
            var axis = Front();
            int n = m.Compact ? 16 : 36;
            float r = seven ? .106f : .094f;
            float z = seven ? -.093f : -.135f;
            m.Turn(Chassis, axis, n, (z,0), (z,r*.76f), (z+.014f,r*.88f),
                (z+.039f,r), (.032f,r), (.04f,r-.004f));
            CoolingFan(m, Back(z:z), r*.49f);
            foreach (int s in Both)
            {
                var trunnion = Side(s, r*s);
                m.Drum(Chassis, trunnion, .036f, -.011f, .011f, m.Compact ? 8 : 18);
                m.Drum(Black, trunnion, .026f, .010f, .023f, 12);
                if (m.Compact) continue;
                var socket = Back(.061f * s,0,z);
                m.Drum(Black, socket, .012f, -.001f, .004f, 12);
                m.Turn(s > 0 ? Alloy : Accent, socket, 12, (.003f,.012f), (.007f,.012f),
                    (.007f,.009f), (.003f,.009f));
                for (int j = 0; j < 3; j++)
                    m.Drum(Alloy, socket.Roll(120*j).Shift(y:.004f), .0012f, .004f, .006f, 6);
            }
            if (!m.Compact)
            {
                for (int i = 0; i < 4; i++)
                {
                    float start = z + .043f + i*.009f;
                    m.Turn(Black, axis, n, (start,r-.001f), (start+.001f,r+.004f),
                        (start+.005f,r+.004f), (start+.006f,r-.001f));
                    var hole = Back(z:z).Roll(i*90 + 45);
                    Bolt(m, hole.Shift(y:r*.65f), .0035f);
                }
                m.Plate(Black, Back(0,-.060f,z), .048f, .014f, .004f, .002f);
                m.Panel(Screen, Back(0,-.060f,z-.0022f), .032f, .006f);
                m.Turn(Accent, axis, n, (.018f,r+.0005f), (.024f,r+.0005f));
            }
            if (seven)
            {
                m.Turn(Black, axis, n, (.034f,.104f), (.059f,.11f), (.071f,.105f),
                    (.071f,.098f), (.051f,.096f), (.051f,0));
                var face = Front(z:.058f);
                Cell(m,lens,face,.0298f,0,true);
                for (int i = 0; i < 6; i++)
                {
                    Cell(m,lens,face.Roll(60*i).Shift(y:.062f),.0298f,(i+1)/7f,true);
                    if (!m.Compact) Bolt(m,face.Roll(60*i + 30).Shift(0,.102f,.0135f),.0028f);
                }
                return;
            }

            // Recess the lens far enough for a visibly dark snoot in three-quarter views.
            m.Turn(Black, axis,n, (.034f,.093f), (.132f,.098f), (.139f,.103f),
                (.169f,.103f), (.176f,.099f), (.176f,.093f), (.118f,.087f));
            m.Turn(Alloy,axis,n, (.118f,.087f), (.101f,.080f), (.097f,.069f), (.104f,.064f));
            m.Drum(Glass,axis,.064f,.099f,.104f,n);
            lens.Lens(Front(z:.105f), .063f, .018f, n, m.Compact ? 2 : 6);
            if (m.Compact) return;
            m.Turn(Alloy,axis,n,(.1763f,.098f),(.1763f,.095f));
            for (int j = 0; j < 4; j++)
            {
                var clip = axis.Roll(90*j + 45);
                m.Plate(Chassis,clip.Shift(0,.103f,.155f),.036f,.009f,.040f,.004f,.002f);
                m.Plate(Black,clip.Shift(0,.098f,.178f),.036f,.018f,.003f,.003f);
                Bolt(m,clip.Shift(0,.099f,.180f),.0035f);
            }
        }
    }
}
