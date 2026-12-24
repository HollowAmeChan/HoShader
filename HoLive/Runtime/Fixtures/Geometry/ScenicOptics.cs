using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HoLive.Fixtures
{
    internal sealed partial class FixtureMesh
    {
        // Ellipsoid cap pointing down the frame's positive Z axis. A full globe has
        // two poles and no coincident degenerate triangles along its seams.
        public void Globe(FixtureFrame f, float rx, float ry, float rz, float channel, bool full)
        {
            phase = channel;
            var t = Slot(HoFixtureFinish.Chassis);
            int sides = Compact ? 12 : 32;
            int steps = (Compact ? 4 : 9) * (full ? 2 : 1);
            int pole = vertices.Count;
            Vertex(f.At(0, 0, rz), f.Z, .5f, .5f);
            for (int j = 1; j <= steps; j++)
            {
                float a = (full ? PI : PI * .5f) * j / steps;
                float z = Cos(a), r = Sin(a);
                int k0 = vertices.Count;
                if (full && j == steps)
                {
                    Vertex(f.At(0, 0, -rz), -f.Z, .5f, .5f);
                    for (int i = 0; i < sides; i++)
                        Triangle(t, k0, k0 - sides + (i + 1) % sides, k0 - sides + i);
                    break;
                }
                for (int i = 0; i < sides; i++)
                {
                    float b = 2 * PI * i / sides, x = r * Cos(b), y = r * Sin(b);
                    V n = (x / rx * f.X + y / ry * f.Y + z / rz * f.Z).normalized;
                    // Frosted globes are luminous from the sides as well as the front.
                    float spread = full ? .30f : .45f;
                    Vertex(f.At(x * rx, y * ry, z * rz), n, .5f + spread * x, .5f + spread * y);
                    int k = k0 + i, next = k0 + (i + 1) % sides;
                    if (j == 1) Triangle(t, pole, k, next);
                    else Two(t, k - sides, k, next, next - sides);
                }
            }
            phase = 0;
        }

        // A curved diffuser bounded by two black partitions. Subdivide both axes
        // evenly, so the centre of every segment can be addressed in screen tests.
        public void HaloWindow(FixtureFrame f, float radius, float halfWidth, float channel)
        {
            phase = channel;
            var t = Slot(HoFixtureFinish.Chassis);
            int n = Compact ? 4 : 10, w = Compact ? 2 : 6;
            for (int i = 0; i <= n; i++)
            {
                float x = 2f * i / n - 1, a = x * 14.68f * Deg2Rad;
                V radial = f.X * Sin(a) + f.Y * Cos(a);
                for (int j = 0; j <= w; j++)
                {
                    float y = 2f * j / w - 1;
                    V p = f.P + (radius + halfWidth * y) * radial + (.007f * (1 - y * y)) * f.Z;
                    int k = vertices.Count;
                    Vertex(p, (f.Z + y * (.014f / halfWidth) * radial).normalized, .5f + .15f * x, .5f + .35f * y);
                    if (i > 0 && j > 0) Two(t, k - w - 2, k - 1, k, k - w - 1);
                }
            }
            phase = 0;
        }

        // Tapered fluted leaf with a raised centre rib. The one-piece lens uses a
        // separate footprint for each petal while retaining a single draw call.
        public void Petal(FixtureFrame f, float channel)
        {
            phase = channel;
            var t = Slot(HoFixtureFinish.Chassis);
            int n = Compact ? 6 : 14, w = Compact ? 4 : 10;
            V Point(float x, float y)
            {
                float width = .012f + .057f * Pow(Max(0, Sin(y * PI)), .68f) * (.78f + .39f * y);
                float crown = .018f * (1 - x * x) + .008f * (1 - Abs(x));
                return f.At(x * width, .052f + .193f * y, .011f + .038f * y * y + crown);
            }
            for (int i = 0; i <= n; i++)
            for (int j = 0; j <= w; j++)
            {
                float x = 2f * j / w - 1, y = i / (float)n;
                V dx = Point(x + .01f, y) - Point(x - .01f, y);
                V dy = Point(x, Min(1, y + .01f)) - Point(x, Max(0, y - .01f));
                int k = vertices.Count;
                Vertex(Point(x, y), Normal(dx, dy), .5f + .37f * x, .5f + .72f * (y - .5f));
                if (i > 0 && j > 0) Two(t, k - w - 2, k - w - 1, k, k - 1);
            }
            phase = 0;
        }
    }
}
