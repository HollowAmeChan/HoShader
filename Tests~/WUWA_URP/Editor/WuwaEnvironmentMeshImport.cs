using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Imports verified, locally extracted ActorX stage meshes without FBX conversion.</summary>
public static class WuwaEnvironmentMeshImport
{
    public const string GeometryRoot = "Assets/WuwaPreview/Geometry/Environment";
    const string ExternalRoot = "Assets/WuwaPreview/External/Environment";
    const string SourceRoot = "D:/WUWA_unpack/extracted/3.8.0-resource3.8.12/environment/converted/";
    const string ReportRoot = "D:/WUWA_unpack/work/environment-research";

    sealed class Source
    {
        public string name, relativePath;
        public int vertices, triangles;
        public Source(string name, string relativePath, int vertices, int triangles)
        { this.name = name; this.relativePath = relativePath; this.vertices = vertices; this.triangles = triangles; }
    }

    static readonly Source[] Sources = {
        new Source("SM_SkySphere", "Client/Content/Aki/Render/RuntimeBP/GI/Skybox/SM_SkySphere.pskx", 8064, 3968),
        new Source("SM_MilkyWay", "Client/Content/Aki/Render/RuntimeBP/GI/Skybox/Mesh/SM_MilkyWay.pskx", 252, 440),
        new Source("Plane", "Engine/Content/BasicShapes/Plane.pskx", 4, 2)
    };

    sealed class Chunk { public long offset; public int size, count; }
    [Serializable] public sealed class MeshReport
    {
        public string name, source, sha256, retainedSource, asset;
        public int vertices, triangles, submeshes, uvChannels, normals, colors;
        public Vector3 boundsCenter, boundsSize;
        public bool readBackPassed;
    }
    [Serializable] public sealed class ImportManifest
    {
        public string build = "3.8.0-resource3.8.12";
        public string exporter = "CUE4Parse ActorX; original UE vertex indices retained";
        public string coordinates = "PSK=(UE.x,-UE.y,UE.z); Unity=(-PSK.x,PSK.z,-PSK.y)*0.01 = (-UE.x,UE.z,UE.y)*0.01";
        public string winding = "ActorX face order is converted to the captured GPU winding by swapping first two wedges per triangle (a,b,c -> b,a,c)";
        public string uv = "Every source UV (u,v) becomes Unity (u,1-v), matching exported PNG and character import";
        public string attributes = "No welding, optimization, normal or tangent recalculation. Missing vertex colors remain absent.";
        public MeshReport[] meshes;
    }

    [MenuItem("HoShader/WUWA/Import Original Preview Stage Meshes")]
    public static void ImportAll()
    {
        Directory.CreateDirectory(GeometryRoot);
        Directory.CreateDirectory(ExternalRoot + "/Meshes");
        Directory.CreateDirectory(ReportRoot);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var manifest = new ImportManifest { meshes = Sources.Select(ImportOne).ToArray() };
        string json = JsonUtility.ToJson(manifest, true);
        File.WriteAllText(ExternalRoot + "/mesh-import-manifest.json", json);
        File.WriteAllText(ReportRoot + "/mesh-import-report.json", json);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("Imported and read back the three original WUWA preview stage meshes.");
    }

    /// <summary>Separate batch entry; ImportAll remains safe to call inside a scene builder.</summary>
    public static void ImportBatch()
    {
        try { ImportAll(); if (Application.isBatchMode) EditorApplication.Exit(0); }
        catch (Exception error) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); else throw; }
    }

    public static Mesh Load(string meshName)
    {
        if (!Sources.Any(source => source.name == meshName)) throw new ArgumentException("Unknown verified stage mesh", nameof(meshName));
        return AssetDatabase.LoadAssetAtPath<Mesh>(GeometryRoot + "/" + meshName + ".asset");
    }

    static MeshReport ImportOne(Source source)
    {
        string path = SourceRoot + source.relativePath;
        byte[] bytes = File.ReadAllBytes(path);
        var chunks = ReadChunks(bytes);
        var points = Required(chunks, "PNTS0000", 12);
        var wedges = Required(chunks, "VTXW0000", 16);
        var normalChunk = Required(chunks, "VTXNORMS", 12);
        if (points.count != source.vertices || wedges.count != points.count || normalChunk.count != points.count)
            throw new InvalidDataException(source.name + " does not match its verified source vertex identity.");

        using var reader = new BinaryReader(new MemoryStream(bytes));
        var vertices = new Vector3[points.count];
        var normals = new Vector3[points.count];
        reader.BaseStream.Position = points.offset;
        for (int i = 0; i < vertices.Length; i++) vertices[i] = ConvertVector(ReadVector(reader)) * .01f;
        reader.BaseStream.Position = normalChunk.offset;
        for (int i = 0; i < normals.Length; i++) normals[i] = ConvertVector(ReadVector(reader));

        var wedgeToPoint = new int[wedges.count];
        var seen = new HashSet<int>();
        var uvs = new List<Vector2[]> { new Vector2[points.count] };
        for (int i = 0; i < wedges.count; i++)
        {
            reader.BaseStream.Position = wedges.offset + i * wedges.size;
            int point = reader.ReadInt32();
            if (point < 0 || point >= points.count || !seen.Add(point))
                throw new InvalidDataException(source.name + " wedge mapping is not one-to-one; refusing to weld or split.");
            wedgeToPoint[i] = point;
            uvs[0][point] = new Vector2(reader.ReadSingle(), 1 - reader.ReadSingle());
        }
        for (int channel = 0; chunks.TryGetValue("EXTRAUVS" + channel, out var extra); channel++)
        {
            if (extra.size != 8 || extra.count != wedges.count) throw new InvalidDataException("Unexpected source extra UV layout.");
            var values = new Vector2[points.count];
            reader.BaseStream.Position = extra.offset;
            for (int i = 0; i < extra.count; i++) values[wedgeToPoint[i]] = new Vector2(reader.ReadSingle(), 1 - reader.ReadSingle());
            uvs.Add(values);
        }

        bool wide = chunks.TryGetValue("FACE3200", out var faces);
        if (!wide) faces = Required(chunks, "FACE0000", 12);
        if (faces.size != (wide ? 18 : 12) || faces.count != source.triangles) throw new InvalidDataException("Source face identity mismatch.");
        var sections = new SortedDictionary<int, List<int>>();
        for (int i = 0; i < faces.count; i++)
        {
            reader.BaseStream.Position = faces.offset + i * faces.size;
            int a = wide ? reader.ReadInt32() : reader.ReadUInt16();
            int b = wide ? reader.ReadInt32() : reader.ReadUInt16();
            int c = wide ? reader.ReadInt32() : reader.ReadUInt16();
            int material = reader.ReadByte();
            if (!sections.TryGetValue(material, out var indices)) sections[material] = indices = new List<int>();
            // CUE4Parse ActorX keeps the UE source order. WWMI's captured D3D index
            // stream uses the opposite handedness after the UE->Unity reflection.
            foreach (int wedge in new[] { b, a, c })
            {
                if (wedge < 0 || wedge >= wedgeToPoint.Length) throw new InvalidDataException("Source face index exceeds source wedge count.");
                indices.Add(wedgeToPoint[wedge]);
            }
        }
        var mesh = new Mesh { name = source.name, indexFormat = points.count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.vertices = vertices;
        mesh.normals = normals;
        for (int channel = 0; channel < uvs.Count; channel++) mesh.SetUVs(channel, uvs[channel]);
        mesh.subMeshCount = sections.Keys.Max() + 1;
        foreach (var section in sections) mesh.SetTriangles(section.Value, section.Key, false);
        int colorCount = 0;
        if (chunks.TryGetValue("VERTEXCOLOR", out var colors))
        {
            if (colors.size != 4 || colors.count != points.count) throw new InvalidDataException("Unexpected source color layout.");
            var values = new Color32[points.count];
            reader.BaseStream.Position = colors.offset;
            // CUE4Parse FColor.Serialize writes RGBA bytes in the ActorX stream.
            for (int i = 0; i < values.Length; i++) values[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
            mesh.colors32 = values;
            colorCount = values.Length;
        }
        mesh.RecalculateBounds();
        string asset = GeometryRoot + "/" + source.name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(asset);
        if (existing) { EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); }
        else AssetDatabase.CreateAsset(mesh, asset);
        AssetDatabase.SaveAssets();
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(asset);
        bool matches = saved && saved.vertices.SequenceEqual(vertices) && saved.normals.SequenceEqual(normals)
            && saved.vertexCount == source.vertices && saved.triangles.Length == source.triangles * 3;
        for (int channel = 0; matches && channel < uvs.Count; channel++)
        {
            var values = new List<Vector2>(); saved.GetUVs(channel, values); matches &= values.SequenceEqual(uvs[channel]);
        }
        foreach (var section in sections) matches &= saved.GetIndices(section.Key).SequenceEqual(section.Value);
        if (!matches) throw new InvalidDataException(source.name + " native Mesh read-back differs from parsed original source.");
        string retained = ExternalRoot + "/Meshes/" + source.name + ".pskx";
        File.WriteAllBytes(retained, bytes);
        string hash; using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        return new MeshReport { name = source.name, source = path, sha256 = hash, retainedSource = retained, asset = asset,
            vertices = saved.vertexCount, triangles = saved.triangles.Length / 3, submeshes = saved.subMeshCount,
            uvChannels = uvs.Count, normals = normals.Length, colors = colorCount,
            boundsCenter = saved.bounds.center, boundsSize = saved.bounds.size, readBackPassed = matches };
    }

    static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    static Vector3 ConvertVector(Vector3 psk) => new Vector3(-psk.x, psk.z, -psk.y);
    static Chunk Required(Dictionary<string, Chunk> chunks, string name, int size)
    {
        if (!chunks.TryGetValue(name, out var chunk) || chunk.size != size) throw new InvalidDataException("Missing or unsupported ActorX chunk: " + name);
        return chunk;
    }
    static Dictionary<string, Chunk> ReadChunks(byte[] bytes)
    {
        var result = new Dictionary<string, Chunk>();
        using var reader = new BinaryReader(new MemoryStream(bytes));
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            if (reader.BaseStream.Length - reader.BaseStream.Position < 32) throw new InvalidDataException("Truncated ActorX header.");
            string name = Encoding.ASCII.GetString(reader.ReadBytes(20)).TrimEnd('\0');
            reader.ReadInt32();
            int size = reader.ReadInt32(), count = reader.ReadInt32();
            long end = reader.BaseStream.Position + (long)size * count;
            if (size < 0 || count < 0 || end < reader.BaseStream.Position || end > reader.BaseStream.Length || result.ContainsKey(name))
                throw new InvalidDataException("Invalid ActorX chunk: " + name);
            result.Add(name, new Chunk { offset = reader.BaseStream.Position, size = size, count = count });
            reader.BaseStream.Position = end;
        }
        if (!result.ContainsKey("ACTRHEAD")) throw new InvalidDataException("Not an ActorX mesh.");
        return result;
    }
}
