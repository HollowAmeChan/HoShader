using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoLive.Audience
{
    /// <summary>
    /// Low-poly bodies, jointed arms, grips and rods. Position and pose data stay on the GPU.
    /// UV0 = part/side, UV1 = shoulder/upper arm length, UV2 = local right XZ/seat/row.
    /// Color = phase, palette index, intensity variance, reflectance. One draw per section per pass.
    /// </summary>
    public static class HoAudienceMesh
    {
        struct Ring
        {
            public float y, x, z;
            public Ring(float y, float x, float z) { this.y = y; this.x = x; this.z = z; }
        }
        static readonly Ring[] Torso =
        {
            new(.77f,.157f,.094f), new(1.14f,.186f,.118f), new(1.337f,.204f,.11f), new(1.414f,.086f,.075f)
        };
        static readonly Ring[] Head =
        {
            new(1.385f,.055f,.060f), new(1.46f,.09f,.093f), new(1.59f,.109f,.121f),
            new(1.68f,.095f,.111f), new(1.726f,.037f,.041f)
        };
        static readonly Ring[] Fringe =
        {
            new(1.335f,.119f,.074f), new(1.52f,.102f,.071f), new(1.64f,.085f,.07f)
        };

        public static Mesh Build(HoAudienceLayout layout, out int people, out int sticks)
        {
            int rows = Mathf.Clamp(layout.rows, 1, 60), count = Mathf.Clamp(layout.columns, 1, 160);
            if (rows * count > 2400)
                throw new ArgumentOutOfRangeException(nameof(layout), "Split large audiences into cullable sections of at most 2400 seats.");
            int capacity = rows * count * (layout.distant ? 84 : 155);
            var vertices = new List<Vector3>(capacity);
            var normals = new List<Vector3>(capacity);
            var uv = new List<Vector2>(capacity);
            var pivots = new List<Vector4>(capacity);
            var seats = new List<Vector4>(capacity);
            var palette = new List<Color32>(capacity);
            var triangles = new List<int>(capacity * 5);
            float spacing = Mathf.Max(.38f, layout.spacing), depth = Mathf.Max(.45f, layout.rowDepth);
            int aisles = layout.aisleEvery > 0 ? (count - 1) / layout.aisleEvery : 0;
            float width = (count - 1) * spacing + aisles * layout.aisleWidth;
            int facets = layout.distant ? 4 : 6;
            uint random = unchecked((uint)layout.seed * 747796405u + 2891336453u);
            float Rand()
            {
                unchecked { random = random * 1664525u + 1013904223u; }
                return (random >> 8) * (1f / 16777216f);
            }
            Vector3 right = Vector3.right, front = Vector3.forward, basePoint = default;
            Vector4 shoulder = default, seat = default;
            Color32 tint = default;
            Vector2 part = default;
            float scale = 1;
            Vector3 Position(float x, float y, float z) =>
                basePoint + (right * x + Vector3.up * y + front * z) * scale;

            void Slice(Vector3 origin, Ring ring, int level, int sides)
            {
                int first = vertices.Count;
                for (int n = 0; n < sides; n++)
                {
                    float a = 2 * Mathf.PI * n / sides;
                    Vector3 dx = Mathf.Cos(a) * right, dz = Mathf.Sin(a) * front;
                    vertices.Add(origin + (dx * ring.x + dz * ring.z + Vector3.up * ring.y) * scale);
                    normals.Add(dx + dz);
                    uv.Add(part); pivots.Add(shoulder); seats.Add(seat); palette.Add(tint);
                    if (level == 0) continue;
                    int i = first + n, j = first + (n + 1) % sides;
                    triangles.Add(i - sides); triangles.Add(i); triangles.Add(j);
                    triangles.Add(i - sides); triangles.Add(j); triangles.Add(j - sides);
                }
            }
            void Cap(int first, int sides, bool top)
            {
                for (int n = 1; n < sides - 1; n++)
                {
                    triangles.Add(first);
                    triangles.Add(first + n + (top ? 1 : 0));
                    triangles.Add(first + n + (top ? 0 : 1));
                }
            }
            void Body(Vector3 origin, Ring[] rings, byte tone)
            {
                tint.a = tone;
                for (int i = 0; i < rings.Length; ++i)
                {
                    if (layout.distant && i == 1) continue;
                    Slice(origin, rings[i], i, facets);
                }
                Cap(vertices.Count - facets, facets, true);
            }
            void Tube(Vector3 origin, float low, float high, float r, float tip, int n)
            {
                Slice(origin, new Ring(low, r, r), 0, n);
                Slice(origin, new Ring(high, tip, tip), 1, n);
                Cap(vertices.Count - n, n, true);
            }

            people = sticks = 0;
            for (int row = 0; row < rows; ++row)
            for (int column = 0; column < count; ++column)
            {
                // Per-seat stream keeps the other seats stable when occupancy or a hand setting changes.
                unchecked { random = ((uint)layout.seed ^ ((uint)(row * 257 + column + 1) * 0x9e3779b9u)) + 17u; }
                if (Rand() >= Mathf.Clamp01(layout.occupancy)) continue;
                float lateral = column * spacing - .5f * width + ((row & 1) - .5f) * spacing * .35f;
                if (aisles > 0) lateral += (column / layout.aisleEvery) * layout.aisleWidth;
                float z = -row * depth + (Rand() - .5f) * .1f;
                lateral += (Rand() - .5f) * .075f;
                float x = lateral;
                float a = 0;
                if (layout.radius > .1f)
                {
                    a = lateral / layout.radius;
                    x = Mathf.Sin(a) * (layout.radius - z);
                    z = layout.radius - Mathf.Cos(a) * (layout.radius - z);
                }
                basePoint = new Vector3(x, row * layout.step, z);
                a += (Rand() - .5f) * .28f;
                right = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                front = new Vector3(-right.z, 0, right.x);
                scale = .898f + .16f * Rand();
                seat = new Vector4(right.x, right.z, (column + .5f) / count, (row + .5f) / rows);
                tint = new Color(Rand(), Rand(), Rand(), 1);
                part = Vector2.zero; shoulder = default;
                if (layout.distant)
                {
                    tint.a = 82;
                    Tube(basePoint,.16f,1.38f,.128f,.20f,4);
                }
                else
                {
                    tint.a = 52;
                    Tube(Position(-.093f,0,0),0,.82f,.062f,.091f,4);
                    Tube(Position(.093f,0,0),0,.82f,.062f,.091f,4);
                    Body(basePoint,Torso,(byte)(82+Rand()*98));
                }
                Body(Position(0,0,.018f), Head, (byte)(28 + 60 * Rand()));
                if (!layout.distant && Rand() < .29f) Body(Position(0,0,-.057f), Fringe, tint.a);
                ++people;
                int leading = Rand() < .72f ? 1 : -1;
                bool pair = Rand() < layout.doubleSticks;
                float rodLength = .202f + .095f * Rand();
                for (int k = 0; k < 2; ++k)
                {
                    int side = k == 0 ? leading : -leading;
                    bool raised = k == 0 || pair;
                    if (!raised && layout.distant) continue;
                    var origin = Position(side * .184f, 1.32f, .023f);
                    shoulder = new Vector4(origin.x, origin.y, origin.z, .275f * scale);
                    tint.a = 102;
                    if (!raised)
                    {
                        part = Vector2.zero;
                        Tube(origin, -.49f, .019f, .043f,.065f,4);
                        continue;
                    }
                    part = new Vector2(1,side);
                    Tube(origin, -.025f, .29f, .055f,.041f,4);
                    part.x = 2;
                    Tube(origin, .257f, .535f, .042f,.031f,4);
                    if (!layout.distant)
                    {
                        tint.a = 168;
                        Tube(origin,.5f,.585f,.042f,.04f,5);
                        tint.a = 72;
                        Tube(origin,.47f,.617f,.021f,.024f,5);
                    }
                    part.x = 3;
                    tint.a = 255;
                    float half = layout.distant ? .027f : .022f;
                    Tube(origin, .608f, .608f + rodLength, half,half,layout.distant ? 4 : 6);
                    ++sticks;
                }
            }
            var mesh = new Mesh { name = "HoLive Audience " + layout.seed,
                indexFormat = vertices.Count > 65534 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(palette);
            mesh.SetUVs(0,uv);mesh.SetUVs(1,pivots);mesh.SetUVs(2,seats);
            mesh.SetTriangles(triangles,0,true);
            var bounds = mesh.bounds;
            bounds.Expand(new Vector3(2.3f, .72f, 2.3f));
            mesh.bounds = bounds;
            return mesh;
        }
    }
}
