using static HoLive.Fixtures.HoFixtureFinish;
using static HoLive.Fixtures.FixtureFrame;

namespace HoLive.Fixtures
{
    public static partial class HoFixtureGeometry
    {
        // Face is the recessed optical deck. The rear cap and side bearings are part of the head.
        static void Housing(FixtureMesh m, float w, float h, float rear, float face, bool small = false)
        {
            float r = small ? .012f : .018f;
            m.Plate(Chassis, Front(z:(face-rear)*.5f), w,h,rear+face, r,.006f,3);
            m.Plate(Black, Front(z:face), w-.017f,h-.017f,.005f,r*.72f,.001f);
            m.Plate(Black, Back(z:-rear), w-.015f,h-.015f,.009f,r*.75f,.002f);
            foreach (int s in Both)
            {
                var end = Side(s, w*.5f*s);
                m.Drum(Black, end, .032f,-.004f,.012f, m.Compact ? 10 : 18);
                if (m.Compact) continue;
                foreach (int q in Both)
                {
                    float x = s*(w*.5f-.014f), y = q*(h*.5f-.014f);
                    Bolt(m, Front(x,y,face+.0026f),.0035f);
                    Bolt(m, Back(x,y,-rear-.0046f),.0035f);
                }
                // Service lips and edge protection.
                var side = Top(0,s*h*.5f,(face-rear)*.5f);
                for (int i = -1; i <= 1; ++i)
                    m.Plate(Black, side.Shift(y: i*(rear+face)*.21f), w*.91f,.011f,.006f,.003f,.001f);
                m.Plate(Chassis, Front(0,s*(h*.5f-.006f),face+.004f),w-.036f,.009f,.011f,.003f,.001f);
                if (h>.2f)
                    foreach (int q in Both)
                        Vent(m,end.Shift(y:q*(h*.25f+.014f),z:.0006f),(rear+face)*.59f,h*.24f,6);
            }
            if (m.Compact) return;

            var cover = Back(z:-rear-.005f);
            if (small)
            {
                Display(m,cover.Shift(y:.038f));
                Sockets(m,cover.Shift(y:-.039f));
            }
            else if (h > .4f)
            {
                foreach (int s in Both)
                {
                    CoolingFan(m,cover.Shift(s*.138f,.119f),.103f);
                    Vent(m,cover.Shift(s*.144f,-.183f),.207f,.099f,8);
                }
                Display(m,cover.Shift(.116f,-.060f));
                Sockets(m,cover.Shift(-.116f,-.060f));
            }
            else
            {
                Display(m,cover.Shift(.102f));
                Sockets(m,cover.Shift(-.103f));
                if (w > .55f)
                    foreach (int s in Both)
                    {
                        if (w > .8f)
                        {
                            Vent(m,cover.Shift(s*.355f),.124f,h*.6f,7);
                            CoolingFan(m,cover.Shift(.245f*s),.033f);
                        }
                        else Vent(m,cover.Shift(s*.25f),.066f,h*.6f,7);
                    }
                else
                    foreach (int s in Both) Vent(m,cover.Shift(y:s*.064f),w*.8f,.041f,3);
            }
        }

        static void DualHead(FixtureMesh m, FixtureMesh lens)
        {
            Housing(m,.427f,.225f,.087f,.079f);
            foreach (int s in Both)
            {
                ParReflector(m,lens, Front(s*.101f), s<0 ? 0 : .5f);
                if (!m.Compact)
                    m.Plate(Black,Top(.155f*s,.119f,-.019f),.056f,.066f,.018f,.01f,.003f);
            }
            m.Plate(Chassis,Front(0,0,.088f),.008f,.191f,.017f,.003f);
        }

        static void Matrix(FixtureMesh m, FixtureMesh lens, int columns)
        {
            bool small = columns==3;
            float size = small ? .209f : .594f;
            float pitch = small ? .0585f : .112f;
            float face = small ? .035f : .057f;
            float radius = pitch*.443f;
            Housing(m,size,size,small ? .064f : .082f,face,small);
            // Number along local +X, starting at the upper (-X, +Y) corner.
            int half = columns/2;
            for (int y=0; y<columns; y++)
            for (int x=0; x<columns; x++)
            {
                var cell = Front((x-half)*pitch,(half-y)*pitch,face+radius*.19f+.003f);
                Cell(m,lens,cell,radius,(y*columns+x)/(float)(columns*columns),true);
                if (m.Compact || x==0 || y==0) continue;
                Bolt(m,cell.Shift(-pitch*.5f,pitch*.5f,.0007f),small ? .0027f : .0035f);
            }
            if (m.Compact) return;
            float span = columns*pitch;
            for (int k=1; k<columns; k++)
            {
                float offset = k*pitch-span*.5f;
                m.Plate(Chassis,Front(offset,0,face+.007f),.004f,span,.012f);
                m.Plate(Chassis,Front(0,offset,face+.0071f),span,.004f,.012f);
            }
        }

        static void SplitBar(FixtureMesh m, FixtureMesh lens)
        {
            Housing(m,.878f,.170f,.077f,.050f);
            for (int bank = 0; bank < 2; bank++)
            {
                var f = Front((bank-.5f)*.448f,0,.054f);
                m.Plate(Chassis,f,.403f,.144f,.005f,.009f);
                m.Plate(Black,f.Shift(z:.0026f),.389f,.133f,.003f,.007f);
                for (int j=0; j<12; j++)
                {
                    var c = f.Shift((j%6 - 2.5f)*.064f, (.5f-j/6)*.065f,.009f);
                    Cell(m,lens,c,.029f,(12*bank+j)/24f,true);
                }
            }
            if (m.Compact) return;
            m.Plate(Chassis,Front(z:.058f),.029f,.143f,.015f,.006f,.002f);
            foreach (int s in Both)
            {
                Bolt(m,Front(0,.047f*s,.0656f));
                for (int i = 0; i < 6; i++)
                    m.Plate(Black,Top(0,s*.075f,.067f-i*.018f),.031f,.008f,.024f,.003f);
            }
        }

        // One broad light window with eight diffusers and two rows of louvres.
        static void FlashPanel(FixtureMesh m, FixtureMesh lens)
        {
            Housing(m,.604f,.163f,.073f,.051f);
            m.Plate(Glass,Front(z:.056f),.551f,.082f,.007f,.007f);
            foreach (int s in Both)
            {
                var lip = Front(0,.045f*s,.061f);
                m.Plate(Alloy,lip,.546f,.005f,.012f,.002f);
                m.Plate(Chassis,Front(.277f*s,0,.061f),.009f,.120f,.018f,.003f);
                if (m.Compact) continue;
                for (int j=0;j<24;j++)
                    m.Plate(Chassis,Front((j-11.5f)*.0225f,.058f*s,.059f),.013f,.019f,.016f,.003f,.001f,1);
                foreach (int q in Both)
                    Bolt(m,Front(.278f*s,q*.051f,.0702f),.0035f);
            }
            for (int i=0;i<8;i++)
                lens.Window(Front((i-3.5f)*.0676f,0,.062f),.067f,.076f,i/8f);
        }
    }
}
