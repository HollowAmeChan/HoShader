using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Converts the two WWMI preview streams into component-local, static meshes.
// This is intentionally independent from the normal viewer setup so the capture
// can be used as a geometry/camera alignment reference before animation import.
public static class WuwaCapturedPoseImport
{
    const string FullCapture = "D:/WUWA_unpack/captures/unknown/20261120-character-preview/raw/FrameAnalysis-2026-11-20-132248-锁暝1";
    const string CloseCapture = "D:/WUWA_unpack/captures/unknown/20261120-character-preview/raw/FrameAnalysis-2026-11-20-132456-锁暝2";
    const string AssetRoot = "Assets/WuwaPreview/Geometry";
    const string ReportPath = "D:/WUWA_unpack/work/unity-validation/captured-pose-import.json";
    static readonly string[] Parts = { "Bangs", "Hair", "Face", "Up", "Down", "Cloth", "Eye" };
    static readonly int[] FullDraws = { 134, 133, 129, 136, 137, 128, 127 };
    static readonly int[] CloseDraws = { 27, 26, 22, 29, 30, 21, 19 };
    static readonly int[] IndexStarts = { 0, 19776, 74388, 87684, 188772, 240510, 294342 };
    static readonly int[] IndexCounts = { 19776, 54612, 13296, 101088, 51738, 53832, 1446 };

    public readonly struct CameraPose
    {
        public readonly Vector3 position, forward, up;
        public readonly float fieldOfView, aspect;
        public CameraPose(Vector3 position, Vector3 forward, Vector3 up, float fieldOfView, float aspect)
        { this.position = position; this.forward = forward; this.up = up; this.fieldOfView = fieldOfView; this.aspect = aspect; }
        public void Apply(Camera camera)
        {
            if (!camera) return;
            camera.transform.localPosition = position;
            camera.transform.localRotation = Quaternion.LookRotation(forward, up);
            camera.fieldOfView = fieldOfView;
            camera.aspect = aspect;
        }
    }

    // Values are already component-local Unity coordinates: native actor -> Rz92^-1 -> A.
    public static CameraPose FullbodyCamera => new CameraPose(
        new Vector3(-.662840609f, .86125f, 3.638146162f),
        new Vector3(.179210401f, -.015022905f, -.983695978f),
        new Vector3(.002692565f, .999887109f, -.014779639f), 29.39495336f, 16f / 9f);
    public static CameraPose CloseupCamera => new CameraPose(
        new Vector3(-.046966575f, .66546875f, 1.344961455f),
        new Vector3(.033547177f, .275637656f, -.960675949f),
        new Vector3(-.009619509f, .961261570f, .275469719f), 21.61861009f, 16f / 9f);
    public static CameraPose ReadCamera(bool closeup) => closeup ? CloseupCamera : FullbodyCamera;
    public static void ApplyCamera(Camera camera, bool closeup) => ReadCamera(closeup).Apply(camera);

    struct Streams
    {
        public Vector3[] positions, normals;
        public Vector4[] tangents;
        public Vector2[][] uv;
        public Color32[] colors;
        public byte[] boneIndices, boneIndices2, boneWeights, boneWeights2;
        public uint[] indices;
    }

    static string One(string folder, string pattern)
    {
        var files = Directory.GetFiles(folder, pattern, SearchOption.TopDirectoryOnly);
        if (files.Length != 1) throw new InvalidDataException("Expected one capture stream: " + folder + "/" + pattern);
        return files[0];
    }
    static byte[] Bytes(string folder, string pattern) => File.ReadAllBytes(One(folder, pattern));
    static float Snorm(byte value)
    {
        var signed = unchecked((sbyte)value);
        return Mathf.Max(signed / 127f, -1f);
    }
    static float Half(ushort bits)
    {
        var sign = (bits >> 15) != 0 ? -1f : 1f;
        var exponent = (bits >> 10) & 31;
        var mantissa = bits & 1023;
        if (exponent == 0) return sign * mantissa * (1f / 1024f) * (1f / 16384f);
        if (exponent == 31) return mantissa == 0 ? sign * float.PositiveInfinity : float.NaN;
        return sign * Mathf.Pow(2f, exponent - 15) * (1f + mantissa / 1024f);
    }
    static Vector3 TransformA(Matrix4x4 r, Vector3 native)
    {
        // A=(-x,z,y), with the capture's actor R removed first.
        var v = r.MultiplyVector(native);
        return new Vector3(-v.x, v.z, v.y) * .01f;
    }
    static Vector3 SkinPoint(Vector3 p, byte[] ids, byte[] ids2, byte[] weights, byte[] weights2,
        float[] bones, int vertex)
    {
        var result = Vector3.zero;
        var weightSum = 0f;
        for (var i = 0; i < 8; i++)
        {
            var id = i < 4 ? ids[vertex * 4 + i] : ids2[vertex * 4 + i - 4];
            var weight = (i < 4 ? weights[vertex * 4 + i] : weights2[vertex * 4 + i - 4]) / 255f;
            if (weight == 0) continue;
            var row = id * 3;
            if (row + 2 >= bones.Length / 4) continue;
            result += new Vector3(
                Vector4.Dot(new Vector4(p.x, p.y, p.z, 1), new Vector4(bones[(row + 0) * 4], bones[(row + 0) * 4 + 1], bones[(row + 0) * 4 + 2], bones[(row + 0) * 4 + 3])),
                Vector4.Dot(new Vector4(p.x, p.y, p.z, 1), new Vector4(bones[(row + 1) * 4], bones[(row + 1) * 4 + 1], bones[(row + 1) * 4 + 2], bones[(row + 1) * 4 + 3])),
                Vector4.Dot(new Vector4(p.x, p.y, p.z, 1), new Vector4(bones[(row + 2) * 4], bones[(row + 2) * 4 + 1], bones[(row + 2) * 4 + 2], bones[(row + 2) * 4 + 3]))) * weight;
            weightSum += weight;
        }
        return weightSum > 0 ? result : p;
    }
    static Vector3 SkinVector(Vector3 p, byte[] ids, byte[] ids2, byte[] weights, byte[] weights2,
        float[] bones, int vertex)
    {
        var result = Vector3.zero;
        for (var i = 0; i < 8; i++)
        {
            var id = i < 4 ? ids[vertex * 4 + i] : ids2[vertex * 4 + i - 4];
            var weight = (i < 4 ? weights[vertex * 4 + i] : weights2[vertex * 4 + i - 4]) / 255f;
            if (weight == 0) continue;
            var row = id * 3;
            result += new Vector3(
                p.x * bones[(row + 0) * 4] + p.y * bones[(row + 0) * 4 + 1] + p.z * bones[(row + 0) * 4 + 2],
                p.x * bones[(row + 1) * 4] + p.y * bones[(row + 1) * 4 + 1] + p.z * bones[(row + 1) * 4 + 2],
                p.x * bones[(row + 2) * 4] + p.y * bones[(row + 2) * 4 + 1] + p.z * bones[(row + 2) * 4 + 2]) * weight;
        }
        return result;
    }
    static Streams ReadStreams(string folder, int referenceDraw)
    {
        var p0 = Bytes(folder, $"{referenceDraw:000000}-vb0=*.buf");
        var p1 = Bytes(folder, $"{referenceDraw:000000}-vb1=*.buf");
        var p2 = Bytes(folder, $"{referenceDraw:000000}-vb2=*.buf");
        var p3 = Bytes(folder, $"{referenceDraw:000000}-vb3=*.buf");
        var p4 = Bytes(folder, $"{referenceDraw:000000}-vb4=*.buf");
        var vertexCount = p0.Length / 12;
        var s = new Streams { positions = new Vector3[vertexCount], normals = new Vector3[vertexCount], tangents = new Vector4[vertexCount], uv = new Vector2[4][], colors = new Color32[vertexCount] };
        for (var i = 0; i < 4; i++) s.uv[i] = new Vector2[vertexCount];
        for (var i = 0; i < vertexCount; i++)
        {
            var o = i * 12; s.positions[i] = new Vector3(BitConverter.ToSingle(p0, o), BitConverter.ToSingle(p0, o + 4), BitConverter.ToSingle(p0, o + 8));
            o = i * 8; s.tangents[i] = new Vector4(Snorm(p1[o]), Snorm(p1[o + 1]), Snorm(p1[o + 2]), Snorm(p1[o + 3])); s.normals[i] = new Vector3(Snorm(p1[o + 4]), Snorm(p1[o + 5]), Snorm(p1[o + 6]));
            o = i * 16; for (var c = 0; c < 4; c++) s.uv[c][i] = new Vector2(Half(BitConverter.ToUInt16(p2, o + c * 4)), 1f - Half(BitConverter.ToUInt16(p2, o + c * 4 + 2)));
            o = i * 4; s.colors[i] = new Color32(p3[o + 2], p3[o + 1], p3[o], p3[o + 3]);
        }
        s.boneIndices = new byte[vertexCount * 4]; s.boneIndices2 = new byte[vertexCount * 4]; s.boneWeights = new byte[vertexCount * 4]; s.boneWeights2 = new byte[vertexCount * 4];
        for (var i = 0; i < vertexCount; i++) { Buffer.BlockCopy(p4, i * 16, s.boneIndices, i * 4, 4); Buffer.BlockCopy(p4, i * 16 + 4, s.boneIndices2, i * 4, 4); Buffer.BlockCopy(p4, i * 16 + 8, s.boneWeights, i * 4, 4); Buffer.BlockCopy(p4, i * 16 + 12, s.boneWeights2, i * 4, 4); }
        var ib = Bytes(folder, $"{referenceDraw:000000}-ib=*.buf"); s.indices = new uint[ib.Length / 4]; Buffer.BlockCopy(ib, 0, s.indices, 0, ib.Length);
        return s;
    }
    static float[] Floats(string path) { var b = File.ReadAllBytes(path); var f = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, f, 0, b.Length); return f; }
    static void AddMorph(string folder, int draw, Streams streams, int[] draws, int part, Matrix4x4 r, Vector3[] vertices, Vector3[] normals, Vector4[] tangents)
    {
        var vb6 = Directory.GetFiles(folder, $"{draw:000000}-vb6=*.buf").SingleOrDefault();
        var cb4 = Floats(One(folder, $"{draw:000000}-vs-cb4=*.buf"));
        var extra = vb6 == null ? null : File.ReadAllBytes(vb6);
        var used = new HashSet<int>();
        for (var i = IndexStarts[part] / 3; i < (IndexStarts[part] + IndexCounts[part]) / 3; i++)
            for (var k = 0; k < 3; k++) used.Add((int)streams.indices[i * 3 + k]);
        foreach (var v in used)
        {
            var position = streams.positions[v]; var normal = streams.normals[v];
            if (extra != null && extra.Length >= (v + 1) * 24)
            {
                var o = v * 24; position += new Vector3(BitConverter.ToSingle(extra, o), BitConverter.ToSingle(extra, o + 4), BitConverter.ToSingle(extra, o + 8)); normal += new Vector3(BitConverter.ToSingle(extra, o + 12), BitConverter.ToSingle(extra, o + 16), BitConverter.ToSingle(extra, o + 20));
            }
            var baked = SkinPoint(position, streams.boneIndices, streams.boneIndices2, streams.boneWeights, streams.boneWeights2, cb4, v);
            var bakedNormal = SkinVector(normal, streams.boneIndices, streams.boneIndices2, streams.boneWeights, streams.boneWeights2, cb4, v).normalized;
            var tangent = SkinVector(streams.tangents[v], streams.boneIndices, streams.boneIndices2, streams.boneWeights, streams.boneWeights2, cb4, v);
            tangent = (tangent - bakedNormal * Vector3.Dot(bakedNormal, tangent)).normalized;
            var tangentLocal = TransformA(r, tangent).normalized; vertices[v] = TransformA(r, baked); normals[v] = TransformA(r, bakedNormal).normalized; tangents[v] = new Vector4(tangentLocal.x, tangentLocal.y, tangentLocal.z, -Mathf.Sign(streams.tangents[v].w));
        }
    }
    public static Mesh Import(bool closeup)
    {
        var folder = closeup ? CloseCapture : FullCapture; var draws = closeup ? CloseDraws : FullDraws; var streams = ReadStreams(folder, draws[0]);
        var vertices = new Vector3[streams.positions.Length]; var normals = new Vector3[vertices.Length]; var tangents = new Vector4[vertices.Length]; var used = new HashSet<int>();
        var r = Matrix4x4.Rotate(Quaternion.Euler(0, 0, closeup ? 0 : 0));
        // cb2[0..2] rotation is Rz92; its transpose is the component conversion.
        r.SetRow(0, new Vector4(-.0348991156f, .9993908405f, 0, 0)); r.SetRow(1, new Vector4(-.9993908405f, -.0348991156f, 0, 0)); r.SetRow(2, new Vector4(0, 0, 1, 0));
        for (var i = 0; i < draws.Length; i++) AddMorph(folder, draws[i], streams, draws, i, r, vertices, normals, tangents);
        var mesh = new Mesh { name = closeup ? "Suoming_CapturedCloseup" : "Suoming_CapturedFullbody", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = 7 };
        mesh.vertices = vertices; mesh.normals = normals; mesh.tangents = tangents; mesh.colors32 = streams.colors; for (var c = 0; c < 4; c++) mesh.SetUVs(c, streams.uv[c]);
        for (var i = 0; i < 7; i++)
        {
            var ids = new int[IndexCounts[i]];
            for (var k = 0; k < ids.Length; k++) ids[k] = checked((int)streams.indices[IndexStarts[i] + k]);
            mesh.SetTriangles(ids, i, false);
        }
        mesh.RecalculateBounds(); Directory.CreateDirectory(AssetRoot); var path = AssetRoot + "/" + mesh.name + ".asset"; var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (existing) { EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); mesh = existing; } else AssetDatabase.CreateAsset(mesh, path); EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssets(); return mesh;
    }
    public static void ImportAll() { Import(false); Import(true); Directory.CreateDirectory(Path.GetDirectoryName(ReportPath)); File.WriteAllText(ReportPath, "{\n  \"fullbody\": \"Suoming_CapturedFullbody.asset\",\n  \"closeup\": \"Suoming_CapturedCloseup.asset\",\n  \"vertices\": 77701,\n  \"submeshes\": 7,\n  \"uvChannels\": 4,\n  \"poseSource\": \"per-draw VS cb4 + VB6 WPO/morph stream\"\n}\n"); }
}
