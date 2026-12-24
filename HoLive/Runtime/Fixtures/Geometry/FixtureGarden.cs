using static HoLive.Fixtures.HoFixtureFinish;
using static HoLive.Fixtures.FixtureFrame;
using V = UnityEngine.Vector3;
using U = UnityEngine.Vector2;

namespace HoLive.Fixtures
{
    public static partial class HoFixtureGeometry
    {
        // Both practicals turn on a concealed centre post. The lantern hangs from
        // two cheeks, whereas the flower uses a rear offset arm to free its outline.
        static void StemStand(FixtureMesh stand, FixtureMesh pan, FixtureMesh head, FixtureMesh lens,
                              float lift, float clamp, bool hanging, HoFixtureModel model)
        {
            bool flower=model==HoFixtureModel.Petal7;
            float w=flower ? .223f : .162f;
            int n=stand.Compact ? 12 : 32;
            stand.Plate(Chassis,Top(y:.012f),w*2,w*1.43f,.016f,.054f,.003f,4);
            foreach (int s in Both)
            foreach (int t in Both)
            {
                var corner=Top(clamp*s,0,w*.49f*t);
                stand.Drum(Black,corner,.019f,0,.006f,10);
                Bolt(stand,corner.Shift(z:.0202f),.005f);
            }
            if (hanging) PipeClamps(stand,clamp);
            stand.Drum(Black,Top(),.084f,.02f,.026f,n);
            pan.Turn(Chassis,Top(),n,(0,0),(0,.078f),(.01f,.077f),(.025f,.061f),(.03f,.043f),(.03f,0));
            if (!flower)
            {
                pan.Plate(Chassis,Top(y:.014f),.341f,.064f,.024f,.021f,.003f);
                foreach(int s in Both)
                {
                    var arm=Side(s,.163f*s,lift);
                    pan.Plate(Chassis,arm.Shift(y:-.49f*lift),.048f,lift+.039f,.016f,.022f,.003f,4);
                    pan.Drum(Black,arm,.029f,-.022f,.012f,n);
                    pan.Drum(Accent,arm,.021f,.012f,.015f,n);
                    Bolt(pan,arm.Shift(z:.0151f),.008f);
                    head.Drum(Chassis,Side(s),.021f,.114f,.147f,n);
                }
                Lantern(head,lens);
                return;
            }
            pan.Plate(Chassis,Top(0,.025f,-.06f),.082f,.18f,.032f,.018f,.007f);
            var post=Top(0,0,-.115f);
            pan.Drum(Chassis,post,.02f,.036f,lift,n);
            pan.Turn(Black,post,n,(.041f,.037f),(.068f,.036f),(.11f,.023f),(.11f,.02f));
            pan.Drum(Accent,post,.023f,.11f,.122f,n);
            pan.Drum(Black,Side(1,0,lift,-.115f),.032f,-.034f,.034f,n);
            foreach (int s in Both) Bolt(pan,Side(s,.034f*s,lift,-.115f),.008f);
            head.Drum(Chassis,Front(),.026f,-.115f,-.024f,n);
            head.Turn(Black,Front(),n,(-.054f,.025f),(-.016f,.073f),(.007f,.078f),(.007f,.026f));
            if (!pan.Compact)
            {
                pan.Cable(Black,post.At(.015f,0,.04f),post.At(.052f,-.044f,.25f),
                  post.At(.017f,-.038f,lift-.125f),post.At(0,0,lift-.025f),.004f);
                pan.Drum(Accent,post,.024f,lift-.079f,lift-.069f,n);
            }
            Petal7(head,lens);
        }

        static void Lantern(FixtureMesh m, FixtureMesh lens)
        {
            int n=m.Compact ? 16 : 48;
            // Eight ribs over a continuous diffuser. Rotate by half a pitch so
            // both front and rear elevations have an unobstructed central pane.
            lens.Globe(Front(),.117f,.209f,.117f,0,true);
            for (int i=0;i<8;i++)
            {
                var f=Top().Roll(45*i+22.5f);
                m.Rod(Chassis, f.At(0,.132f,-.154f),f.At(0,.132f,.154f),.005f,8);
                foreach (int s in Both)
                    m.Rod(Chassis,f.At(0,.132f,.154f*s),f.At(0,.083f,.194f*s),.005f,8);
            }
            foreach (int s in Both)
            {
                var end=new FixtureFrame(new V(0,.154f*s,0),V.right,-V.forward*s);
                m.Turn(Chassis,end,n,(-.01f,.118f),(-.01f,.137f),(.008f,.139f),
                        (.047f,.083f),(.058f,.077f),(.058f,0));
                m.Drum(Black,end,.05f,.057f,.081f,n);
                m.Drum(Accent,end,.053f,.061f,.066f,n);
                if (m.Compact) continue;
                m.ArcTube(Accent,end,.138f,.0024f,0,360,n,6);
                m.ArcTube(Chassis,Top(y:s*.071f),.132f,.004f,0,360,n,6);
                m.Drum(Chassis,end,.028f,.081f,.09f,n);
                for(int i=0;i<8;i++) Bolt(m,end.Roll(i*45).Shift(0,.067f,.0581f),.003f);
            }
            m.ArcTube(Black,Front(y:.256f),.024f,.004f,0,360,n,7);
            if (!m.Compact) m.ArcTube(Alloy,Top(),.132f,.002f,0,360,n,6);
        }

        static void Petal7(FixtureMesh m, FixtureMesh lens)
        {
            int n=m.Compact ? 16 : 40;
            for (int i=0;i<6;i++)
            {
                var f=Front().Roll(-60*i);
                // A faceted open bezel above a dark brass backing plate.
                var offsets=new[] { new U(.018f,.043f),new U(.056f,.099f),new U(.077f,.155f),
                                    new U(.074f,.186f),new U(.05f,.225f),new U(.014f,.255f) };
                var rim=new U[offsets.Length*2];
                for(int j=0;j<offsets.Length;j++)
                {
                    rim[j]=offsets[j];
                    rim[rim.Length-1-j]=new U(-offsets[j].x,offsets[j].y);
                }
                var carrier=new FixtureFrame(f.At(0,0,-.009f),f.X,(f.Y+f.Z*.18f).normalized);
                m.Prism(Chassis,carrier,rim,.014f,.003f);
                lens.Petal(f,(i+1)/7f);
                if (m.Compact) continue;
                foreach (int s in Both)
                {
                    V p=carrier.At(.017f*s,.049f,.009f);
                    for(int j=1;j<offsets.Length;j++)
                    {
                        V q=carrier.At(s*offsets[j].x,offsets[j].y,.009f);
                        m.Rod(Alloy,p,q,.0024f,6);
                        p=q;
                    }
                    m.Rod(Black,carrier.At(0,.055f,-.008f),carrier.At(.047f*s,.154f,-.008f),.003f,6);
                }
                Bolt(m,carrier.Shift(0,.069f,-.009f),.003f);
            }
            m.Turn(Chassis,Front(),n,(0,.069f),(.033f,.07f),(.05f,.065f),(.05f,.051f),(.042f,.049f));
            m.ArcTube(Alloy,Front(z:.049f),.06f,.004f,0,360,n,7);
            lens.Globe(Front(z:.045f),.052f,.052f,.047f,0,false);
        }
    }
}
