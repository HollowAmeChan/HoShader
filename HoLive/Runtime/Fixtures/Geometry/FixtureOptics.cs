using static HoLive.Fixtures.HoFixtureFinish;

namespace HoLive.Fixtures
{
    public static partial class HoFixtureGeometry
    {
        static void Fresnel(FixtureMesh m, FixtureMesh lens, FixtureFrame f)
        {
            // Hood, chamfered black bezel, retaining ring and the optical barrel behind it.
            int n = m.Compact ? 20 : 56;
            m.Turn(Black, f, n, (.124f, .123f), (.146f, .129f), (.202f, .128f),
                (.212f, .119f), (.212f, .106f), (.192f, .100f));
            m.Turn(m.Compact ? Black : Glass, f, n, (.192f, .101f), (.192f, .087f), (.202f, .087f), (.202f, 0));
            const float radius = .086f, sag = .014f;
            var optic = f.Shift(z: .203f);
            if (m.Compact)
            {
                lens.Lens(optic, radius, sag, n, 2);
                return;
            }
            // Thin retaining rings interrupt the illuminated surface. A common radial
            // UV footprint keeps falloff continuous when the light is at full power.
            m.Turn(Accent, f, n, (.164f, .1297f), (.177f, .1297f), (.178f, .1285f));
            m.Turn(Alloy, f, n, (.209f, .1225f), (.2126f, .119f), (.2126f, .116f));
            m.Turn(Alloy, f, n, (.195f, .097f), (.195f, .093f), (.202f, .089f), (.203f, .0865f));
            float inner = 0;
            for (int j = 0; j <= 5; ++j)
            {
                float edge = j == 5 ? 1f : .385f + .131f * j;
                lens.Lens(optic, radius, sag, n, j == 0 ? 3 : 1, 0, inner, edge);
                if (j == 5) break;
                inner = edge + .007f;
                m.Turn(Glass, optic, n, (sag * (1 - inner * inner), inner * radius),
                    (sag * (1 - edge * edge), edge * radius));
            }
            for (int i = 0; i < 12; ++i)
            {
                var radial = f.Roll(30 * i);
                m.Plate(Chassis, radial.Shift(0, .1285f, .151f), .012f, .0045f, .022f, .001f);
                if ((i & 1) == 0) Bolt(m, radial.Shift(0, .111f, .2121f), .003f);
            }
        }

        // One optical cell with a black socket, reflector, blue-black optic and emissive dome.
        static void Cell(FixtureMesh m, FixtureMesh lens, FixtureFrame f, float r, float phase, bool wash)
        {
            int n = m.Compact ? 10 : wash ? 18 : 20;
            float core = r * .76f;
            if (!m.Compact)
            {
                m.Turn(Chassis, f, n, (-r * .22f, r), (0, r), (r * .08f, r * .94f), (r * .08f, r * .89f));
                m.Turn(Alloy, f, n, (r * .08f, r * .89f), (-r * .09f, r * .83f));
                m.Turn(Glass, f, n, (-r * .09f, r * .83f), (0, core), (0, 0));
            }
            else
            {
                m.Turn(Chassis, f, n, (-r * .23f, r), (0, r), (0, core));
            }
            lens.Lens(f.Shift(z: .0003f), core, r * .34f, n, m.Compact ? 1 : 3, phase);
        }

        static void WashArray(FixtureMesh m, FixtureMesh lens, FixtureFrame f)
        {
            int n = m.Compact ? 24 : 48;
            m.Turn(Black, f, n, (.077f, .156f), (.120f, .160f), (.135f, .155f), (.135f, .146f),
                (.119f, .145f), (.119f, 0));
            if (!m.Compact)
            {
                m.Turn(Accent, f, n, (.090f, .1587f), (.101f, .1594f));
                m.Turn(Alloy, f, n, (.1355f, .153f), (.1355f, .150f));
            }
            // Hexagonal close packing. Six inner cells and a staggered twelve-cell outer ring.
            var plate = f.Shift(z: .124f);
            Cell(m, lens, plate, .0265f, 0, true);
            for (int i = 0; i < 6; ++i)
            {
                var radial = plate.Roll(60 * i);
                var gap = plate.Roll(60 * i + 30);
                Cell(m, lens, radial.Shift(y: .056f), .0265f, (i + 1) / 19f, true);
                Cell(m, lens, radial.Shift(y: .112f), .0265f, (7 + i * 2) / 19f, true);
                Cell(m, lens, gap.Shift(y: .096995f), .0265f, (8 + i * 2) / 19f, true);
                if (m.Compact) continue;
                Bolt(m, gap.Shift(0, .134f, -.0046f), .004f);
                m.Plate(Chassis, gap.Shift(0, .159f, -.016f), .018f, .006f, .026f, .002f);
            }
        }

        static void ParReflector(FixtureMesh m, FixtureMesh lens, FixtureFrame f, float phase)
        {
            int n = m.Compact ? 14 : 32;
            m.Turn(Black, f, n, (.077f, .092f), (.105f, .091f), (.116f, .084f),
                (.116f, .077f), (.089f, .077f));
            if (m.Compact)
            {
                m.Turn(Chassis, f, n, (.089f, .077f), (.095f, .063f));
            }
            else
            {
                m.Turn(Alloy, f, n, (.1164f, .083f), (.1164f, .080f));
                m.Turn(Alloy, f, n, (.090f, .077f), (.086f, .069f), (.094f, .063f));
                m.Turn(Glass, f, n, (.094f, .063f), (.094f, 0));
                // A pair of wire guards is placed in front of the convex lens.
                for (int s = -1; s <= 1; s += 2)
                    m.Rod(Black, f.At(-.074f, .026f * s, .117f), f.At(.074f, .026f * s, .117f), .0017f);
                for (int j = 0; j < 4; ++j) Bolt(m, f.Roll(j * 90 + 45).Shift(0, .080f, .1165f), .0028f);
            }
            lens.Lens(f.Shift(z: .095f), .063f, .015f, n, m.Compact ? 2 : 5, phase);
        }
    }
}
