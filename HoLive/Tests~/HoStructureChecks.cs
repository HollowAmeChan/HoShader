// Standalone fixture for a Unity host's Assets/Editor. No scene load or rendering is needed.
// -executeMethod HoStructureChecks.Run -fixtureOut Review/Structures -batchmode -quit
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HoLive.Fixtures;
using HoLive.Structures;
using V = UnityEngine.Vector3;

public static class HoStructureChecks
{
    static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }

    static void Reject(Action invalid)
    {
        try { invalid(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Accepted invalid rig dimensions.");
    }

    static void CheckPath(HoTrussPath p)
    {
        const float scale = 1.25f;
        foreach (int side in new[] { -1, 1 })
        foreach (float t in new[] { 0f, .19f, .5f, .87f, 1f })
        {
            Quaternion q = p.ClampRotation(t);
            Require(V.Dot(q * V.right, p.Tangent(t)) > .99999f, "Clamp axis");
            Require(V.Dot(q * V.up, p.Up) < -.99999f, "Hanging axis");
            V root = p.ClampRoot(t, side, scale);
            V center = root + q * (V.up * (HoFixtureGeometry.ClampCentreY * scale));
            Require(V.Distance(center, p.Chord(t, side)) < 1e-5f, "Lower tube seat");
            Require(Mathf.Abs(V.Distance(p.Chord(t, side, 1), center) - p.Width) < 1e-5f, "Width");
            if (!p.Circular) continue;
            V ringCenter = p.Center(t) - (p.Chord(t, 1, 0) - p.Chord(t, -1, 0)).normalized * p.Radius;
            foreach (HoFixtureModel model in Enum.GetValues(typeof(HoFixtureModel)))
            {
                float offset = HoFixtureGeometry.ClampHalfSpan(model);
                root = p.ClampRoot(t, side, scale, offset);
                foreach (int end in new[] { -1, 1 })
                {
                    V bore = root + q * (new V(end * offset, HoFixtureGeometry.ClampCentreY, 0) * scale);
                    float radial = V.Distance(bore + p.Up * (p.Width * .5f), ringCenter);
                    Require(Mathf.Abs(radial - p.Radius - side * p.Width * .5f) < 1e-5f, "Curved tube seat");
                }
            }
        }
    }

    static string CheckMesh(HoFixturePart part, bool compact)
    {
        Mesh m = part.Mesh;
        try
        {
            int n = m.vertexCount;
            Require(n > 0 && m.subMeshCount == part.Slots.Length, m.name + " slots");
            Require(!compact || m.subMeshCount <= 2, m.name + " compact slot count");
            Require(n < 65535 || m.indexFormat == IndexFormat.UInt32, m.name + " index size");
            V[] pos = m.vertices, normal = m.normals;
            Vector4[] tangents = m.tangents;
            Require(m.uv.Length == n && normal.Length == n && tangents.Length == n, m.name + " attributes");
            for (int i = 0; i < n; ++i)
            {
                Require(Mathf.Abs(normal[i].sqrMagnitude - 1) < .001f, "Non-unit normal");
                Require(Mathf.Abs(tangents[i].w) > .99f, "Tangent handedness");
            }
            int[] ids = m.triangles;
            for (int i = 0; i < ids.Length; i += 3)
            {
                int a = ids[i], b = ids[i + 1], c = ids[i + 2];
                V face = V.Cross(pos[b] - pos[a], pos[c] - pos[a]);
                Require(V.Dot(face, normal[a] + normal[b] + normal[c]) > 0, "Geometry winding");
            }
            return $"{m.name}\t{n}\t{ids.Length / 3}\t{m.subMeshCount}";
        }
        finally { UnityEngine.Object.DestroyImmediate(m); }
    }

    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int k = Array.IndexOf(args, "-fixtureOut");
        string folder = k >= 0 ? args[k + 1] : "Review/Structures";
        Directory.CreateDirectory(folder);
        var rows = new List<string> { "name\tvertices\ttriangles\tmaterials" };
        foreach (bool compact in new[] { false, true })
        {
            string mode = compact ? "-compact" : "-full";
            var b = new HoStructureBuilder(compact);
            var horizontal = b.Span(new V(-2, 0, 0), new V(2, 0, 0));
            CheckPath(horizontal);
            CheckPath(b.Span(V.zero, V.up * 3f));
            CheckPath(b.Span(V.zero, new V(-1, 3, 2), .42f, 6, false, V.up));
            b.Hanger(V.up * 3, horizontal.Chord(.5f, 1, 1));
            rows.Add(CheckMesh(b.Build("Span" + mode), compact));

            b = new HoStructureBuilder(compact);
            var loop = b.Ring(new V(0, 2, 0), 2.75f);
            Require(loop.Closed && V.Distance(loop.Center(0), loop.Center(1)) < 1e-6f, "Ring seam");
            Require(V.Distance(loop.Center(.25f), new V(2.75f, 2, 0)) < 1e-5f, "Ring orientation");
            CheckPath(loop);
            CheckPath(b.Ring(new V(0, 1, 0), 1.75f, .28f, 15, 32, -120));
            rows.Add(CheckMesh(b.Build("Ring" + mode), compact));

            b = new HoStructureBuilder(compact);
            b.LineArray(V.up * 4, Quaternion.identity, 8, .86f, 4, 5);
            b.LineArray(V.one, Quaternion.Euler(13, 45, 2), 8, 1.1f, 0, 3);
            rows.Add(CheckMesh(b.Build("LineArray" + mode), compact));
            b = new HoStructureBuilder(compact);
            var p = new V(2, .73f, -1);
            var q = Quaternion.Euler(14, 173, -8);
            var f = b.BassCabinet(p, q, 1.12f);
            b.BassCabinet(-p, Quaternion.identity, .72f);
            Require(V.Distance(f.Center,p)<1e-6f && V.Dot(f.Forward,q*V.forward)>.99999f,"Cabinet rotation");
            Require(V.Dot(f.RailStart-p,f.Forward)>.028f*f.Width &&
                V.Dot(f.RailEnd-p,f.Forward)>.028f*f.Width, "Rail clears trim");
            for (int a = 0; a < 360; a += 15)
            {
                V x = f.Rim(a);
                Require(Mathf.Abs(V.Distance(x,f.RingCenter)-f.RingRadius)<1e-5f &&
                    V.Dot(x-p,f.Forward)>.052f*f.Width, "Concentric ring clears bezel");
            }
            rows.Add(CheckMesh(b.Build("Bass" + mode), compact));
            void Prop(string label, Action<HoStructureBuilder> add)
            {
                var prop = new HoStructureBuilder(compact);
                add(prop);
                rows.Add(CheckMesh(prop.Build(label + mode), compact));
            }
            Prop("Tripod", g => g.TripodPA(p, q));
            Prop("Monitor", g => g.WedgeMonitor(p, q));
            Prop("LampStand", g => g.LightStand(p, q));
            Prop("HalfStack", g => g.AmpStack(p, q, 1));
            Prop("FullStack", g => g.AmpStack(p, q, 2));
            Prop("Case", g => g.RoadCase(p, q));
            Prop("Cart", g => g.PlatformCart(p, q));
            Prop("Barrier", g => g.CrowdBarrier(p, q));
            Prop("MicStand", g => g.MicStand(p, q));
            Prop("Clip", g => g.MicClip(p, q));
            Prop("Mic", g => g.VocalMic(p, q));
        }
        var invalid = new HoStructureBuilder();
        Reject(() => invalid.Span(V.zero, V.zero));
        Reject(() => invalid.Span(V.zero, V.forward, up: V.forward));
        Reject(() => invalid.Ring(V.zero, .15f, .36f));
        Reject(() => invalid.Ring(V.zero, 2, sweepDegrees: 0));
        Reject(() => invalid.LineArray(V.zero, Quaternion.identity, count: 0));
        Reject(() => invalid.Hanger(V.zero, V.zero));
        Reject(() => invalid.BassCabinet(V.zero, Quaternion.identity, .02f));
        Reject(() => invalid.BassCabinet(V.zero, default));
        Reject(() => invalid.BassCabinet(V.zero, Quaternion.identity, float.NaN));
        Reject(() => invalid.WedgeMonitor(V.zero, default));
        Reject(() => invalid.TripodPA(V.positiveInfinity, Quaternion.identity));
        Reject(() => invalid.LightStand(V.zero, new Quaternion(0, float.NaN, 0, 1)));
        Reject(() => invalid.AmpStack(V.zero, Quaternion.identity, 0));
        Reject(() => invalid.AmpStack(V.zero, Quaternion.identity, 3));
        Reject(() => invalid.PlatformCart(V.zero, default));
        Reject(() => invalid.VocalMic(V.zero, default));
        Reject(() => HoFixtureGeometry.ClampHalfSpan((HoFixtureModel)999));
        File.WriteAllLines(Path.Combine(folder, "structures.tsv"), rows);
        Debug.Log($"[HoLive] Checked {rows.Count - 1} structures, curved clamp seats, rotated equipment and mesh attributes.");
    }
}
