using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using F = HoLive.Fixtures.HoFixtureFinish;
using V = UnityEngine.Vector3;
using U = UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace HoLive.Fixtures
{
    // A right-handed local basis. Parts modelled looking down +Z can be reused
    // on a side, on top or between the ends of a support without negative scales.
    internal readonly struct FixtureFrame
    {
        public readonly V P, X, Y, Z;

        public FixtureFrame(V p, V x, V y)
        {
            P = p;
            X = x;
            Y = y;
            Z = V.Cross(x, y);
        }

        public static FixtureFrame Front(float x = 0, float y = 0, float z = 0)
            => new FixtureFrame(new V(x, y, z), V.right, V.up);
        public static FixtureFrame Back(float x = 0, float y = 0, float z = 0)
            => new FixtureFrame(new V(x, y, z), -V.right, V.up);
        public static FixtureFrame Top(float x = 0, float y = 0, float z = 0)
            => new FixtureFrame(new V(x, y, z), V.right, -V.forward);
        public static FixtureFrame Side(int sign, float x = 0, float y = 0, float z = 0)
            => new FixtureFrame(new V(x, y, z), -sign * V.forward, V.up);

        public static FixtureFrame Along(V p, V direction)
        {
            V z = direction.normalized;
            V x = V.Cross(Abs(z.y) > .98f ? V.forward : V.up, z).normalized;
            return new FixtureFrame(p, x, V.Cross(z, x));
        }

        public V At(float x, float y, float z = 0) => P + X * x + Y * y + Z * z;
        public V At(U v, float z) => At(v.x, v.y, z);
        public FixtureFrame Shift(float x = 0, float y = 0, float z = 0) => new FixtureFrame(At(x, y, z), X, Y);

        public FixtureFrame Roll(float degrees)
        {
            float a = degrees * Deg2Rad, c = Cos(a), s = Sin(a);
            return new FixtureFrame(P, X * c + Y * s, Y * c - X * s);
        }
    }

    /// <summary>One writer per articulating part. All surfaces of each finish share one submesh.</summary>
    internal sealed partial class FixtureMesh
    {
        readonly List<V> vertices = new List<V>();
        readonly List<V> normals = new List<V>();
        readonly List<U> uv = new List<U>();
        readonly List<U> channels = new List<U>();
        readonly List<int>[] indices = new List<int>[(int)F.Screen + 1];
        public readonly bool Compact;
        float phase;

        readonly bool preserveFinishes;

        public FixtureMesh(bool compact, bool preserveFinishes = false)
        {
            Compact = compact;
            this.preserveFinishes = preserveFinishes;
        }

        List<int> Slot(F finish)
        {
            // Distant units use at most two body slots per articulating part.
            if (Compact && !preserveFinishes && finish > F.Black)
                finish = finish == F.Glass || finish == F.Screen ? F.Black : F.Chassis;
            int n = (int)finish;
            return indices[n] ?? (indices[n] = new List<int>());
        }

        public HoFixturePart Finish(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count >= 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, channels);
            var slots = new List<F>();
            for (int i = 0; i < indices.Length; ++i)
                if (indices[i] != null && indices[i].Count > 0) slots.Add((F)i);
            mesh.subMeshCount = slots.Count;
            for (int i = 0; i < slots.Count; ++i) mesh.SetTriangles(indices[(int)slots[i]], i, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return new HoFixturePart { Mesh = mesh, Slots = slots.ToArray() };
        }

        void Vertex(V p, V n, float u, float v)
        {
            vertices.Add(p);
            normals.Add(n);
            uv.Add(new U(u, v));
            channels.Add(new U(phase, 0));
        }

        static void Triangle(List<int> tris, int a, int b, int c)
        {
            tris.Add(a);
            tris.Add(b);
            tris.Add(c);
        }

        static void Two(List<int> tris, int a, int b, int c, int d)
        {
            Triangle(tris, a, b, c);
            Triangle(tris, a, c, d);
        }

        // Use a scale-independent cross product. Hardware details can be below 1 mm.
        static V Normal(V a, V b) => V.Cross(a.normalized, b.normalized).normalized;

        void Face(List<int> t, V a, V b, V c, V d)
        {
            V n = Normal(b - a, d - a);
            int i = vertices.Count;
            Vertex(a, n, 0, 0); Vertex(b, n, 1, 0); Vertex(c, n, 1, 1); Vertex(d, n, 0, 1);
            Two(t, i, i + 1, i + 2, i + 3);
        }

        public void Panel(F finish, FixtureFrame f, float width, float height)
        {
            float x = width * .5f, y = height * .5f;
            Face(Slot(finish), f.At(-x, -y), f.At(x, -y), f.At(x, y), f.At(-x, y));
        }

        public void Plate(F finish, FixtureFrame f, float width, float height, float depth,
            float corner = 0, float bevel = 0, int steps = 2)
        {
            float x = width * .5f, y = height * .5f;
            if (Compact && corner < .009f) corner = 0;
            if (Compact)
            {
                bevel = 0;
                steps = 1;
            }
            if (corner <= 0)
            {
                Prism(finish, f, new[] { new U(-x, -y), new U(x, -y), new U(x, y), new U(-x, y) }, depth, bevel);
                return;
            }

            float r = Min(corner, Min(x, y) * .95f);
            var rim = new U[(steps + 1) * 4];
            int index = 0;
            for (int side = 0; side < 4; ++side)
            {
                float a = (side == 0 || side == 3 ? 1f : -1f) * (x - r);
                float b = (side < 2 ? 1f : -1f) * (y - r);
                for (int i = 0; i <= steps; ++i)
                {
                    float theta = (side + i / (float)steps) * PI * .5f;
                    rim[index++] = new U(a + r * Cos(theta), b + r * Sin(theta));
                }
            }
            Prism(finish, f, rim, depth, bevel);
        }

        // Centred convex profile in counterclockwise order. A bevel produces two inset end caps.
        public void Prism(F finish, FixtureFrame f, U[] rim, float depth, float bevel = 0)
        {
            var t = Slot(finish);
            float lo = -depth * .5f, hi = depth * .5f;
            float x0 = rim[0].x, x1 = x0, y0 = rim[0].y, y1 = y0;
            for (int i = 1; i < rim.Length; ++i)
            {
                x0 = Min(x0, rim[i].x); x1 = Max(x1, rim[i].x);
                y0 = Min(y0, rim[i].y); y1 = Max(y1, rim[i].y);
            }
            float w = x1 - x0, h = y1 - y0;
            float b = Compact ? 0 : Min(bevel, Min(depth, Min(w, h)) * .44f);
            U[] cap = rim;
            if (b > 0)
            {
                cap = new U[rim.Length];
                for (int i = 0; i < rim.Length; ++i)
                    cap[i] = new U(x0 + b + (rim[i].x - x0) * (1f - 2f * b / w),
                                   y0 + b + (rim[i].y - y0) * (1f - 2f * b / h));
            }

            int bottom = vertices.Count;
            for (int i = 0; i < cap.Length; ++i)
            {
                float u = (cap[i].x - x0) / w, v = (cap[i].y - y0) / h;
                Vertex(f.At(cap[i], lo), -f.Z, 1 - u, v);
                Vertex(f.At(cap[i], hi), f.Z, u, v);
                if (i < 2) continue;
                int a = bottom + i * 2;
                Triangle(t, bottom, a, a - 2);
                Triangle(t, bottom + 1, a - 1, a + 1);
            }
            for (int i = 0; i < rim.Length; ++i)
            {
                int j = (i + 1) % rim.Length;
                V a = f.At(rim[i], lo + b), aa = f.At(rim[i], hi - b);
                V c = f.At(rim[j], lo + b), cc = f.At(rim[j], hi - b);
                Face(t, a, c, cc, aa);
                if (b <= 0) continue;
                Face(t, f.At(cap[i], lo), f.At(cap[j], lo), c, a);
                Face(t, aa, cc, f.At(cap[j], hi), f.At(cap[i], hi));
            }
        }

        public void Rod(F finish, V a, V b, float radius, int sides = 8)
        {
            var f = FixtureFrame.Along(a, b - a);
            Drum(finish, f, radius, 0, (b - a).magnitude, sides);
        }

        public void Bar(F finish, V a, V b, float width, float height)
            => Plate(finish, FixtureFrame.Along((a + b) * .5f, b - a), width, height, (b - a).magnitude);

        public void Drum(F finish, FixtureFrame f, float radius, float start, float end, int steps)
            => Turn(finish, f, steps, (start, 0), (start, radius), (end, radius), (end, 0));

        // Revolve an open or closed sequence of (axis distance, radius) points.
        // Positive Z is the exterior for a ring going from its outer to its inner radius.
        public void Turn(F finish, FixtureFrame f, int steps, params (float z, float r)[] points)
        {
            var t = Slot(finish);
            for (int p = 1; p < points.Length; ++p)
            {
                var a = points[p - 1];
                var b = points[p];
                if (a.r == 0 || b.r == 0)
                {
                    Disc(t, f, Max(a.r, b.r), a.r == 0 ? b.z : a.z, steps, b.r == 0);
                    continue;
                }
                V slope = new V(b.z - a.z, a.r - b.r, 0).normalized;
                int start = vertices.Count;
                for (int i = 0; i <= steps; ++i)
                {
                    float u = i / (float)steps;
                    float theta = i == steps ? 0 : 2 * PI * u;
                    V radial = f.X * Cos(theta) + f.Y * Sin(theta);
                    V n = radial * slope.x + f.Z * slope.y;
                    Vertex(f.P + radial * a.r + f.Z * a.z, n, u, 0);
                    Vertex(f.P + radial * b.r + f.Z * b.z, n, u, 1);
                    if (i == 0) continue;
                    int v = start + i * 2;
                    Two(t, v - 2, v, v + 1, v - 1);
                }
            }
        }

        void Disc(List<int> tris, FixtureFrame f, float r, float z, int steps, bool forward)
        {
            V n = forward ? f.Z : -f.Z;
            int start = vertices.Count;
            Vertex(f.At(0, 0, z), n, .5f, .5f);
            for (int i = 0; i < steps; ++i)
            {
                float theta = 2 * PI * i / steps;
                float x = Cos(theta), y = Sin(theta);
                Vertex(f.At(x * r, y * r, z), n, .5f + x * .5f, .5f + y * .5f);
                int a = start + 1 + i, b = start + 1 + (i + 1) % steps;
                Triangle(tris, start, forward ? a : b, forward ? b : a);
            }
        }

        // Paraboloidal emitter. The whole lens has one UV0 footprint, even across a
        // recessed Fresnel seam. UV1.x is constant per optical cell, UV1.y stays zero.
        public void Lens(FixtureFrame f, float radius, float sag, int sides, int rings,
            float channel = 0, float from = 0, float to = 1)
        {
            phase = channel;
            var t = Slot(F.Chassis);
            bool center = from <= 0;
            int origin = vertices.Count;
            if (center) Vertex(f.At(0, 0, sag), f.Z, .5f, .5f);
            for (int j = center ? 1 : 0; j <= rings; ++j)
            {
                float r = Lerp(from, to, j / (float)rings);
                int first = vertices.Count;
                for (int i = 0; i < sides; ++i)
                {
                    float a = 2 * PI * i / sides;
                    float x = r * Cos(a), y = r * Sin(a);
                    V normal = (f.Z + (f.X * x + f.Y * y) * (2 * sag / radius)).normalized;
                    Vertex(f.At(radius * x, radius * y, sag * (1 - r * r)), normal, .5f + .5f * x, .5f + .5f * y);
                    int k = first + i, next = first + (i + 1) % sides;
                    if (center && j == 1) Triangle(t, origin, k, next);
                    else if (j != 0) Two(t, k - sides, k, next, next - sides);
                }
            }
            phase = 0;
        }

        // One addressable diffuser. A centre vertex preserves the optical sampling point.
        public void Window(FixtureFrame f, float width, float height, float channel)
        {
            phase = channel;
            var t = Slot(F.Chassis);
            int k = vertices.Count;
            Vertex(f.P, f.Z, .5f, .5f);
            for (int i = 0; i < 4; i++)
            {
                float u = i == 1 || i == 2 ? 1 : 0, v = i >= 2 ? 1 : 0;
                Vertex(f.At((u - .5f) * width, (v - .5f) * height), f.Z, .43f + .14f*u, .24f + .52f*v);
                Triangle(t, k, k + 1 + i, k + 1 + (i + 1) % 4);
            }
            phase = 0;
        }

        // One segment of a half-round opal cover. Constant vertical falloff avoids repeating hot spots.
        public void TubeWindow(FixtureFrame f, float radius, float height, float channel)
        {
            phase = channel;
            var t = Slot(F.Chassis);
            int spans = Compact ? 6 : 12;
            for (int i = 0; i <= spans; ++i)
            {
                float angle = PI * (i / (float)spans - .5f);
                V n = f.X * Sin(angle) + f.Z * Cos(angle);
                V p = f.P + radius * n;
                int first = vertices.Count;
                for (int j = -1; j <= 1; ++j)
                    Vertex(p + f.Y * (j * height * .5f), n, .5f + .25f * Sin(angle), .5f + j * .025f);
                if (i == 0) continue;
                Two(t, first - 3, first, first + 1, first - 2);
                Two(t, first - 2, first + 1, first + 2, first - 1);
            }
            phase = 0;
        }

        // Sweep a smooth round tube in the frame's XY plane. Adjacent arc samples
        // share vertices so a truss hoop has no stacked caps, gaps or hard joins.
        public void ArcTube(F finish, FixtureFrame f, float major, float minor,
            float start, float sweep, int samples, int sides)
        {
            var tris = Slot(finish);
            bool closed = Abs(sweep - 360) < .0001f;
            for (int i = 0; i <= samples; ++i)
            {
                float u = i / (float)samples;
                float a = (closed && i == samples ? start : start + u * sweep) * Deg2Rad;
                V radial = f.X * Cos(a) + f.Y * Sin(a);
                V center = f.P + radial * major;
                int first = vertices.Count;
                for (int j = 0; j <= sides; ++j)
                {
                    float v = j / (float)sides;
                    float b = j == sides ? 0 : v * 2 * PI;
                    V n = radial * Cos(b) + f.Z * Sin(b);
                    Vertex(center + minor * n, n, u, v);
                    if (i == 0 || j == 0) continue;
                    int k = first + j;
                    Two(tris, k - sides - 2, k - 1, k, k - sides - 1);
                }
            }
        }

        public void Cable(F finish, V a, V b, V c, V d, float radius, int samples = 12, int sides = 7)
        {
            var t = Slot(finish);
            V across = FixtureFrame.Along(a, b - a).X;
            for (int j = 0; j <= samples; ++j)
            {
                float v = j / (float)samples, u = 1 - v;
                V p = a * (u * u * u) + b * (3 * u * u * v) + c * (3 * u * v * v) + d * (v * v * v);
                V tangent = ((b - a) * (u * u) + (c - b) * (2 * u * v) + (d - c) * (v * v)).normalized;
                V up = V.Cross(tangent, across).normalized;
                across = V.Cross(up, tangent);
                int start = vertices.Count;
                for (int i = 0; i <= sides; ++i)
                {
                    float theta = i == sides ? 0 : 2 * PI * i / sides;
                    V n = across * Cos(theta) + up * Sin(theta);
                    Vertex(p + n * radius, n, i / (float)sides, v);
                    if (i == 0 || j == 0) continue;
                    int k = start + i;
                    Two(t, k - sides - 2, k - sides - 1, k, k - 1);
                }
            }
        }
    }
}
