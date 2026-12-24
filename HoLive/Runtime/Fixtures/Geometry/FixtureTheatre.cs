using static HoLive.Fixtures.HoFixtureFinish;
using static HoLive.Fixtures.FixtureFrame;
using U = UnityEngine.Vector2;
using V = UnityEngine.Vector3;

namespace HoLive.Fixtures
{
    public static partial class HoFixtureGeometry
    {
        // Short focus theatre head. The four cut sheets flare out from a
        // square carrier. Beam spread is still controlled on the light itself.
        static void FresnelDoor(FixtureMesh m, FixtureMesh lens)
        {
            int n = m.Compact ? 16 : 48;
            m.Plate(Chassis,Front(z:-.046f),.262f,.268f,.292f,.053f,.013f,5);
            m.Plate(Black,Back(z:-.191f),.244f,.251f,.019f,.034f,.005f,4);
            m.Plate(Black,Front(z:.108f),.281f,.281f,.032f,.023f,.006f,4);
            m.Turn(Chassis,Front(),n,(.12f,.135f),(.14f,.134f),(.146f,.126f),(.146f,.107f),(.125f,.102f));
            m.Turn(Alloy,Front(),n,(.141f,.107f),(.128f,.098f),(.128f,.092f));
            var optic=Front(z:.1283f);
            int rings=m.Compact ? 1 : 8;
            for (int j=0;j<rings;j++)
            {
                float r0=j==0 ? 0 : .24f + .76f * (j-1) / (rings-1);
                float r1=j==rings-1 ? 1 : .24f + .76f * j / (rings-1);
                lens.Lens(optic,.093f,.014f,n,j==0 ? 3 : 1,0,r0,r1-(j==rings-1?0:.011f));
                if (j!=rings-1)
                    m.Turn(Glass,optic,n,(.014f*(1-r1*r1),r1*.093f),(.014f*(1-r1*r1),(r1-.014f)*.093f));
            }
            for (int i=0;i<4;i++)
            {
                var a=Front().Roll(90*i);
                bool tall=(i&1)==0;
                var hinge=a.Shift(0,.133f,.143f);
                var dir=(a.Y * (tall ? .56f : .72f) + a.Z).normalized;
                float len=tall ? .162f : .139f, w=tall ? .199f : .156f;
                var flap=new FixtureFrame(hinge.P+dir*(.5f*len),hinge.X,dir);
                m.Prism(Chassis,flap,new[] { new U(-.123f,-.5f*len),new U(.123f,-.5f*len),
                   new U(w,.38f*len),new U(w-.013f,.5f*len),new U(-w+.013f,.5f*len),new U(-w,.38f*len)},.0042f,.0009f);
                m.Rod(Black,hinge.At(-.123f,0),hinge.At(.123f,0),.008f,12);
                if (m.Compact) continue;
                m.Rod(Black,flap.At(-w+.015f,.5f*len),flap.At(w-.015f,.5f*len),.0027f,6);
                foreach (int s in Both)
                {
                    m.Plate(Black,hinge.Shift(.085f*s,-.004f,-.012f),.032f,.018f,.031f,.003f);
                    m.Rod(Alloy,hinge.At(.061f*s,0),hinge.At(.103f*s,0),.009f,12);
                    Bolt(m,a.Shift(.119f*s,.116f,.1245f),.004f);
                }
                for (int k=-3;k<=3;k++)
                    m.Plate(Black,a.Shift(k*.022f,.133f,-.041f),.009f,.011f,.247f,.003f,.001f);
            }
            foreach (int s in Both)
            {
                m.Drum(Black,Side(s),.046f,.129f,.161f,n/2);
                if (m.Compact) continue;
                m.Drum(Alloy,Side(s),.043f,.144f,.149f,n/2);
                m.Drum(Chassis,Back(s*.081f,-.083f,-.2f),.02f,-.002f,.029f,16);
                m.Drum(Black,Back(s*.081f,-.083f,-.2f),.016f,.028f,.034f,16);
                m.Rod(Black,new V(s*.081f,.082f,-.2f),new V(s*.081f,.082f,-.253f),.009f);
            }
            if (m.Compact) return;
            m.Rod(Chassis,new V(-.086f,.082f,-.253f),new V(.086f,.082f,-.253f),.011f,12);
            Vent(m,Back(0,.008f,-.201f),.166f,.096f,9);
            m.Drum(Black,Back(0,-.081f,-.201f),.024f,0,.013f,20);
            m.Drum(Alloy,Back(0,-.081f,-.201f),.017f,.013f,.016f,20);
        }

        // Low-profile hemispherical edge light with a stepped base and captive rim.
        static void Dome(FixtureMesh m, FixtureMesh lens)
        {
            int n=m.Compact ? 18 : 48;
            m.Turn(Black,Front(),n,(-.068f,0),(-.068f,.093f),(-.053f,.108f),(-.012f,.127f),
                   (.008f,.133f),(.021f,.13f),(.025f,.109f),(.02f,.102f));
            m.Turn(Chassis,Front(),n,(-.028f,.124f),(-.021f,.133f),(.012f,.134f),(.019f,.131f),(.019f,.129f));
            m.Turn(Alloy,Front(),n,(.019f,.128f),(.028f,.122f),(.028f,.109f),(.021f,.106f));
            lens.Globe(Front(z:.022f),.109f,.109f,.096f,0,false);
            foreach (int s in Both) m.Drum(Black, Side(s), .032f, .117f, .151f, n / 2);
            if (m.Compact) return;
            for (int j=0;j<8;j++)
            {
                var radial=Front().Roll(j*45);
                Bolt(m,radial.Shift(0,.116f,.0281f),.0036f);
                for(int i=-1;i<=1;i++)
                    m.Plate(Chassis,radial.Roll(i*9).Shift(0,.112f,-.037f),.007f,.01f,.027f,.002f);
            }
            Sockets(m,Back(z:-.0685f));
        }
    }
}
