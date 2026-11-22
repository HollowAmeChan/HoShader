using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    // Restore attributes lost by FBX only after exact source-corner correspondence.
    public static class EndfieldOriginalMeshStreams
    {
        [Serializable] sealed class Payload { public string path, sha256; public int count, components, bytes; }
        [Serializable] sealed class Uv { public int index; public Payload payload; }
        [Serializable] sealed class SourceMesh { public string name, cab, pathId, rendererPath; public int vertexCount; public Payload positions, normals, packed, tangents, indices; public Uv[] uv; }
        [Serializable] sealed class Document { public string schema; public SourceMesh[] meshes; }
        [Serializable] public sealed class Result
        {
            public string mesh, cab, pathId, asset, basis;
            public int sourceVertices, importedVertices, triangles, exactCorners;
            public int sourceTriangleCount, importedTriangleCount, restoredTriangleCount;
            public int[] restoredUvDimensions;
            public float maximumNormalError;
            public bool completeOrientedTopology, packedTangentRestored;
        }

        public static Result[] Apply(GameObject actor, string manifest, string destination)
        {
            var document = JsonUtility.FromJson<Document>(File.ReadAllText(manifest));
            if (document.schema != "endfield-original-mesh-streams-v1" || document.meshes.Length == 0)
                throw new InvalidDataException("Require exact original mesh stream export.");
            Directory.CreateDirectory(destination); AssetDatabase.Refresh();
            var results = new List<Result>();
            foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var rendererMatches = document.meshes.Where(m => m.name == renderer.name
                    || (!string.IsNullOrEmpty(m.rendererPath)
                        && m.rendererPath.EndsWith("/" + renderer.name, StringComparison.Ordinal))).ToArray();
                if (rendererMatches.Length != 1)
                    throw new InvalidDataException("Renderer does not map to exactly one audited source mesh: " + renderer.name);
                var source = rendererMatches[0];
                var mesh = renderer.sharedMesh;
                var result = new Result { mesh = source.name, cab = source.cab, pathId = source.pathId,
                    sourceVertices = source.vertexCount, importedVertices = mesh.vertexCount,
                    restoredUvDimensions = new int[8] };
                var positions = Floats(source.positions); var normals = Floats(source.normals);
                var uv0 = Floats(source.uv.Single(u => u.index == 0).payload);
                var packedBytes = source.packed == null || string.IsNullOrEmpty(source.packed.path) ? null : Read(source.packed); var sourceIndices = Ints(source.indices);
                if (sourceIndices.Length % 3 != 0) throw new InvalidDataException("Source index stream is not a triangle list: " + source.name);
                result.sourceTriangleCount = sourceIndices.Length / 3;
                bool hasPackedTangent = packedBytes != null;
                if (source.positions.components != 3 || source.normals.components != 3
                    || (hasPackedTangent && packedBytes.Length != source.vertexCount * 4)
                    || (!hasPackedTangent && (source.tangents == null || source.tangents.components != 4)))
                    throw new InvalidDataException("Unexpected source vertex layout: " + source.name);
                var targetPositions = mesh.vertices; var targetNormals = mesh.normals; var targetUv = mesh.uv;
                var basisCandidates = new (string name, Func<Vector3, Vector3> convert)[] {
                    ("model-export", Basis),
                    ("skin-repair", RepairBasis),
                    ("diagonal", DiagonalBasis),
                    ("identity", v => v)
                };
                Dictionary<string, int> groups = null;
                Vector3[] nativePositions = null, nativeNormals = null;
                int[] nativeGroups = null;
                int bestHits = -1; string selectedBasis = null;
                foreach (var candidate in basisCandidates)
                {
                    var candidateGroups = new Dictionary<string, int>();
                    var candidateNativeGroups = new int[source.vertexCount];
                    var candidatePositions = new Vector3[source.vertexCount];
                    var candidateNormals = new Vector3[source.vertexCount];
                    for (int v = 0; v < source.vertexCount; v++)
                    {
                        candidatePositions[v] = candidate.convert(new Vector3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]));
                        candidateNormals[v] = candidate.convert(new Vector3(normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2])).normalized;
                        string key = VertexKey(candidatePositions[v], new Vector2(uv0[v * 2], uv0[v * 2 + 1]));
                        if (!candidateGroups.TryGetValue(key, out int group)) candidateGroups.Add(key, group = candidateGroups.Count);
                        candidateNativeGroups[v] = group;
                    }
                    int hits = targetPositions.Select((p, v) => candidateGroups.ContainsKey(VertexKey(p, targetUv[v]))).Count(hit => hit);
                    if (hits > bestHits)
                    {
                        bestHits = hits; groups = candidateGroups; nativeGroups = candidateNativeGroups;
                        nativePositions = candidatePositions; nativeNormals = candidateNormals; selectedBasis = candidate.name;
                    }
                    if (hits == targetPositions.Length) break;
                }
                if (bestHits != targetPositions.Length)
                    throw new InvalidDataException("Imported/source position+UV correspondence incomplete: " + source.name
                        + " basis=" + selectedBasis + " hits=" + bestHits + "/" + targetPositions.Length);
                result.basis = selectedBasis;
                var nativePacked = new uint[source.vertexCount];
                for (int v = 0; v < source.vertexCount; v++) nativePacked[v] = hasPackedTangent ? BitConverter.ToUInt32(packedBytes, v * 4) : 0;
                var importedGroups = targetPositions.Select((p, v) => groups[VertexKey(p, targetUv[v])]).ToArray();
                var originalTriangles = new Dictionary<string, List<int[]>>();
                for (int i = 0; i < sourceIndices.Length; i += 3)
                {
                    int[] triangle = { sourceIndices[i], sourceIndices[i + 1], sourceIndices[i + 2] };
                    string key = Canonical(triangle.Select(v => nativeGroups[v]).ToArray(), out int rotation);
                    var canonical = Enumerable.Range(0, 3).Select(j => triangle[(j + rotation) % 3]).ToArray();
                    if (!originalTriangles.TryGetValue(key, out var list)) originalTriangles.Add(key, list = new List<int[]>());
                    list.Add(canonical);
                }
                var mapping = Enumerable.Repeat(-1, mesh.vertexCount).ToArray();
                // Do not arbitrarily choose a corner when identical position/UV0
                // triangles carry different extra channels. Exact index duplicates
                // have one unambiguous source channel assignment.
                var repeatedTriangles = originalTriangles.Values.Where(triangles => triangles.Count > 1).ToArray();
                if (repeatedTriangles.Length > 1 || repeatedTriangles.Any(triangles =>
                    triangles.Count != 2 || !triangles[0].SequenceEqual(triangles[1])))
                    throw new InvalidDataException("Ambiguous original triangles require an explicit full-attribute correspondence: " + source.name);
                var observed = new Dictionary<string, int>();
                foreach (int submesh in Enumerable.Range(0, mesh.subMeshCount))
                {
                    if (mesh.GetTopology(submesh) != MeshTopology.Triangles) throw new InvalidDataException("Require triangle-list FBX.");
                    var indices = mesh.GetIndices(submesh);
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        int[] triangle = { indices[i], indices[i + 1], indices[i + 2] };
                        string key = Canonical(triangle.Select(v => importedGroups[v]).ToArray(), out int rotation);
                        if (!originalTriangles.TryGetValue(key, out var candidates)) throw new InvalidDataException("Oriented triangle absent from source: " + source.name);
                        observed[key] = observed.TryGetValue(key, out int previous) ? previous + 1 : 1;
                        for (int j = 0; j < 3; j++)
                        {
                            int target = triangle[j]; int corner = (j - rotation + 3) % 3;
                            var possible = hasPackedTangent
                                ? candidates.Select(t => t[corner]).Distinct().Where(v =>
                                    (nativeNormals[v] - targetNormals[target].normalized).magnitude <= 16f / 16777216f).ToArray()
                                : candidates.Select(t => t[corner]).Distinct().ToArray();
                            if (possible.Length == 0 || (hasPackedTangent && possible.Select(v => nativePacked[v]).Distinct().Count() != 1))
                                throw new InvalidDataException("No unique original packed frame for imported corner: " + source.name + ":" + target);
                            int selected = possible[0];
                            if (hasPackedTangent && mapping[target] >= 0 && nativePacked[mapping[target]] != nativePacked[selected])
                                throw new InvalidDataException("FBX welded distinct original tangent frames: " + source.name);
                            mapping[target] = selected;
                            result.maximumNormalError = Mathf.Max(result.maximumNormalError, (nativeNormals[selected] - targetNormals[target].normalized).magnitude);
                            result.exactCorners++;
                        }
                        result.triangles++;
                    }
                }
                result.importedTriangleCount = result.triangles;
                if (mapping.Any(v => v < 0) || originalTriangles.Count != observed.Count
                    || originalTriangles.Any(t => !observed.TryGetValue(t.Key, out int n) || n != t.Value.Count))
                    throw new InvalidDataException("Original/imported oriented topology differs: " + source.name);
                var clone = Object.Instantiate(mesh); clone.name = source.name + "_OriginalStreams";
                result.restoredTriangleCount = Enumerable.Range(0, clone.subMeshCount)
                    .Sum(submesh => (int)clone.GetIndexCount(submesh) / 3);
                if (result.restoredTriangleCount != result.sourceTriangleCount)
                    throw new InvalidDataException("Restored triangle count differs from source: " + source.name);
                result.completeOrientedTopology = true;
                if (hasPackedTangent)
                {
                    clone.tangents = mapping.Select(v => DecodeTangent(nativePacked[v])).ToArray();
                    result.packedTangentRestored = true;
                }
                foreach (var channel in source.uv)
                {
                    var payload = channel.payload; var values = Floats(payload);
                    if (payload.components < 2 || payload.components > 4) throw new InvalidDataException("Unsupported authored UV dimension.");
                    int c = payload.components;
                    if (c == 2) clone.SetUVs(channel.index, mapping.Select(v => new Vector2(values[v * c], values[v * c + 1])).ToArray());
                    if (c == 3) clone.SetUVs(channel.index, mapping.Select(v => new Vector3(values[v * c], values[v * c + 1], values[v * c + 2])).ToArray());
                    if (c == 4) clone.SetUVs(channel.index, mapping.Select(v => new Vector4(values[v * c], values[v * c + 1], values[v * c + 2], values[v * c + 3])).ToArray());
                    result.restoredUvDimensions[channel.index] = c;
                }
                result.asset = destination + "/" + source.name + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(result.asset);
                if (existing != null) { EditorUtility.CopySerialized(clone, existing); Object.DestroyImmediate(clone); EditorUtility.SetDirty(existing); }
                else { existing = clone; AssetDatabase.CreateAsset(existing, result.asset); }
                renderer.sharedMesh = existing; results.Add(result);
            }
            AssetDatabase.SaveAssets(); return results.ToArray();
        }

        // Source shader packed NORMAL.x: signed 10+10 oct normal, signed 10 diamond angle,
        // bit31 tangent handedness. Double reference computation, single final float cast.
        static Vector4 DecodeTangent(uint bits)
        {
            if ((bits & 0x40000000u) == 0) throw new InvalidDataException("Unpacked source normal requires its original tangent channel.");
            double Signed(uint value) => ((value & 1023) >= 512 ? (int)(value & 1023) - 1024 : (int)(value & 1023)) / 511.0;
            double x = Signed(bits), y = Signed(bits >> 10), angle = Signed(bits >> 20), z = 1 - Math.Abs(x) - Math.Abs(y);
            double[] n = Normalize(new[] { z < 0 ? (1 - Math.Abs(y)) * (x >= 0 ? 1 : -1) : x,
                z < 0 ? (1 - Math.Abs(x)) * (y >= 0 ? 1 : -1) : y, z });
            double[] r = { n[1] - n[2], n[2] - n[0], n[0] - n[1] };
            double projection = -(r[0] * n[0] + r[1] * n[1] + r[2] * n[2]);
            r = Normalize(r.Select(v => v + projection).ToArray());
            double[] p = Normalize(new[] { n[1] * r[2] - n[2] * r[1], n[2] * r[0] - n[0] * r[2], n[0] * r[1] - n[1] * r[0] });
            double cosine = 1 - 2 * Math.Abs(angle), sine = (1 - Math.Abs(cosine)) * (angle >= 0 ? 1 : -1);
            double length = Math.Sqrt(cosine * cosine + sine * sine); cosine /= length; sine /= length;
            var t = Basis(new Vector3((float)(cosine * r[0] + sine * p[0]), (float)(cosine * r[1] + sine * p[1]), (float)(cosine * r[2] + sine * p[2])));
            return new Vector4(t.x, t.y, t.z, (bits >> 31) != 0 ? 1 : -1);
        }
        static double[] Normalize(double[] a) { double length = Math.Sqrt(a.Sum(v => v * v)); if (!(length > 0)) throw new InvalidDataException("Degenerate packed tangent reference."); return a.Select(v => v / length).ToArray(); }
        static Vector3 Basis(Vector3 v) => new Vector3(-v.x, v.z, v.y);
        static Vector3 RepairBasis(Vector3 v) => new Vector3(v.x, v.z, -v.y);
        static Vector3 DiagonalBasis(Vector3 v) => new Vector3(-v.x, v.y, -v.z);
        static string VertexKey(Vector3 p, Vector2 uv) => string.Join(",", new[] { p.x, p.y, p.z, uv.x, uv.y }.Select(v => v == 0 ? 0 : BitConverter.SingleToInt32Bits(v)));
        static string Canonical(int[] g, out int rotation)
        {
            rotation = 0;
            for (int r = 1; r < 3; r++)
                for (int j = 0; j < 3; j++)
                { if (g[(r + j) % 3] < g[(rotation + j) % 3]) { rotation = r; break; } if (g[(r + j) % 3] > g[(rotation + j) % 3]) break; }
            int start = rotation; return string.Join(",", Enumerable.Range(0, 3).Select(j => g[(start + j) % 3]));
        }
        static byte[] Read(Payload payload)
        {
            byte[] bytes = File.ReadAllBytes(payload.path);
            using var sha = SHA256.Create(); string actual = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            if (bytes.Length != payload.bytes || !actual.Equals(payload.sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Original stream hash differs: " + payload.path);
            return bytes;
        }
        static float[] Floats(Payload payload) { var bytes = Read(payload); var data = new float[bytes.Length / 4]; Buffer.BlockCopy(bytes, 0, data, 0, bytes.Length); return data; }
        static int[] Ints(Payload payload) { var bytes = Read(payload); var data = new int[bytes.Length / 4]; Buffer.BlockCopy(bytes, 0, data, 0, bytes.Length); return data; }
    }
}
