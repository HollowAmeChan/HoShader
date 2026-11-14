// Optional read-only snippet for the existing isolated reload validation.
// Copy into that project's Editor compilation and call Export(actor, results).
// Does not alter importers, mesh data, animation, scene state, or assets.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    public static class EndfieldStaticMeshTangentSnapshot
    {
        const string Model = "Assets/EndfieldLocal/Original/endminf.fbx";
        const string Cloth01 = "S_actor_endminf_cloth_01_lod0";
        const string Cloth01VerifiedBase = "Assets/__EndfieldCloth01ImportProbe/endminf_no_weld.fbx";
        const string IdentityPath = "ProjectSettings/EndfieldSkinningFrames.json";
        static readonly string[] Targets = { "S_actor_endminf_hair_01_lod0", "S_actor_endminf_cloth_01_lod0",
            "S_actor_endminf_cloth_02_lod0", "S_actor_endminf_cloth_03_lod0", "S_actor_endminf_cloth_04_lod0" };
        static readonly string[] NativeTangentTargets = { "S_actor_endminf_hair_01_lod0",
            "S_actor_endminf_cloth_02_lod0", "S_actor_endminf_cloth_03_lod0", "S_actor_endminf_cloth_04_lod0" };
        [Serializable] sealed class SourceRenderer { public string name, cab, pathId, rootBoneCab, rootBonePathId; }
        [Serializable] sealed class Source { public string schema, source, sha256; public SourceRenderer[] renderers; }
        [Serializable] sealed class Payload { public string path, sha256, scalarType; public int count, components; }
        [Serializable] sealed class Submesh { public int submesh, topology; public Payload indices; }
        [Serializable] sealed class Snapshot
        {
            public SourceRenderer sourceRenderer;
            public string rendererName, actorRelativePath, meshName, meshAsset, meshGuid, meshLocalFileId, rootBone;
            public string sourceMeshAsset, sourceMeshGuid, sourceMeshLocalFileId;
            public string verifiedBaseMeshAsset, verifiedBaseMeshGuid, verifiedBaseMeshLocalFileId;
            public bool nativeTangentClone;
            public bool nonTangentStaticGeometryMatchesOriginal;
            public bool nonTangentStaticGeometryMatchesVerifiedBase;
            public string[] materials;
            public int vertexCount;
            public float[] localToWorld;
            public Payload positions, normals, tangents, uv0;
            public List<Submesh> submeshes = new List<Submesh>();
        }
        [Serializable] sealed class Manifest
        {
            public string schema = "endfield-readonly-unity-static-mesh-tangents-v1";
            public string boundary = "Actual saved renderer.sharedMesh buffers in imported vertex order and mesh-local coordinates, before skinning. No BakeMesh/RecalculateTangents/import changes. sourceMesh identifies the original imported FBX; verifiedBase separately identifies the strictly verified no-weld Cloth01 base when used. Non-tangent equality to that base must not be mislabeled as equality to the older welded import. Compare positions+indices to source/capture before comparing tangent signs or angles; native packed decode and coordinate-frame parity remain separate checks.";
            public string unity, sourceIdentity, sourceIdentitySha256, sourceFbxSha256;
            public List<Snapshot> renderers = new List<Snapshot>();
        }

        public static string Export(GameObject actor, string results)
        {
            if (actor == null || !BitConverter.IsLittleEndian) throw new InvalidOperationException("Actor and little-endian host required.");
            string output = Path.GetFullPath(Path.Combine(results, "static-mesh-tangents"));
            if (Directory.Exists(output)) throw new IOException("Use a fresh snapshot directory: " + output);
            var source = JsonUtility.FromJson<Source>(File.ReadAllText(IdentityPath));
            if (source?.schema != "endfield-isolated-skinning-frames-v1" || source.renderers?.Length != 12)
                throw new InvalidDataException("Expected exact original renderer identity DTO.");
            if (!File.Exists(source.source) || !string.Equals(Hash(File.ReadAllBytes(source.source)), source.sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Original renderer identity source no longer matches its DTO.");
            var renderers = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var selected = Targets.Select(name => renderers.Single(r => r.name == name)).ToArray();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            if (model == null) throw new InvalidDataException("Original imported model missing.");
            var importedRenderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var verifiedBases = new Dictionary<string, Mesh>();
            foreach (var renderer in selected)
            {
                Mesh mesh = renderer.sharedMesh;
                Mesh sourceMesh = importedRenderers.Single(r => r.name == renderer.name).sharedMesh;
                string expectedClone = "Assets/EndfieldPreview/Meshes/" + renderer.name + "_NativeTangents.asset";
                bool allowedClone = NativeTangentTargets.Contains(renderer.name)
                    && AssetDatabase.GetAssetPath(mesh) == expectedClone;
                bool cloth01Clone = renderer.name == Cloth01 && AssetDatabase.GetAssetPath(mesh) == expectedClone;
                if (cloth01Clone)
                {
                    sourceMesh = EndfieldOriginalCloth01Tangents.VerifySaved(renderer);
                    if (sourceMesh == null || AssetDatabase.GetAssetPath(sourceMesh) != Cloth01VerifiedBase)
                        throw new InvalidDataException("Verified Cloth01 no-weld base is missing.");
                }
                if (mesh == null || !mesh.isReadable || (AssetDatabase.GetAssetPath(mesh) != Model && !allowedClone && !cloth01Clone))
                    throw new InvalidDataException("Expected readable imported mesh or isolated native-tangent clone: " + renderer.name);
                if ((allowedClone || cloth01Clone) && mesh.name != renderer.name + "_NativeTangents")
                    throw new InvalidDataException("Unexpected native-tangent clone name: " + renderer.name);
                if (mesh.vertices.Length != mesh.vertexCount || mesh.normals.Length != mesh.vertexCount
                    || mesh.tangents.Length != mesh.vertexCount || mesh.uv.Length != mesh.vertexCount)
                    throw new InvalidDataException("Incomplete imported static mesh channels: " + renderer.name);
                if (mesh.vertexCount != sourceMesh.vertexCount || mesh.subMeshCount != sourceMesh.subMeshCount
                    || !mesh.vertices.SequenceEqual(sourceMesh.vertices) || !mesh.normals.SequenceEqual(sourceMesh.normals)
                    || !mesh.uv.SequenceEqual(sourceMesh.uv)
                    || Enumerable.Range(0, mesh.subMeshCount).Any(s => mesh.GetTopology(s) != sourceMesh.GetTopology(s)
                        || !mesh.GetIndices(s, true).SequenceEqual(sourceMesh.GetIndices(s, true))))
                    throw new InvalidDataException("Current non-tangent static geometry differs from its verified imported base: " + renderer.name);
                verifiedBases.Add(renderer.name, sourceMesh);
            }
            Directory.CreateDirectory(output);
            var report = new Manifest { unity = Application.unityVersion, sourceIdentity = source.source,
                sourceIdentitySha256 = source.sha256, sourceFbxSha256 = Hash(File.ReadAllBytes(Model)) };
            foreach (var renderer in selected)
            {
                Mesh mesh = renderer.sharedMesh;
                Mesh sourceMesh = importedRenderers.Single(r => r.name == renderer.name).sharedMesh;
                Mesh verifiedBase = verifiedBases[renderer.name];
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long localId))
                    throw new InvalidDataException("Imported mesh asset identity missing: " + renderer.name);
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sourceMesh, out string sourceGuid, out long sourceId)
                    || AssetDatabase.GetAssetPath(sourceMesh) != Model)
                    throw new InvalidDataException("Original mesh asset identity missing: " + renderer.name);
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(verifiedBase, out string baseGuid, out long baseId))
                    throw new InvalidDataException("Verified base mesh asset identity missing: " + renderer.name);
                var row = new Snapshot { sourceRenderer = source.renderers.Single(x => x.name == renderer.name),
                    rendererName = renderer.name, actorRelativePath = AnimationUtility.CalculateTransformPath(renderer.transform, actor.transform),
                    meshName = mesh.name, meshAsset = AssetDatabase.GetAssetPath(mesh), meshGuid = guid, meshLocalFileId = localId.ToString(),
                    sourceMeshAsset = Model, sourceMeshGuid = sourceGuid, sourceMeshLocalFileId = sourceId.ToString(),
                    verifiedBaseMeshAsset = AssetDatabase.GetAssetPath(verifiedBase), verifiedBaseMeshGuid = baseGuid,
                    verifiedBaseMeshLocalFileId = baseId.ToString(),
                    nativeTangentClone = AssetDatabase.GetAssetPath(mesh) != Model,
                    nonTangentStaticGeometryMatchesOriginal = verifiedBase == sourceMesh,
                    nonTangentStaticGeometryMatchesVerifiedBase = true,
                    rootBone = renderer.rootBone == null ? null : AnimationUtility.CalculateTransformPath(renderer.rootBone, actor.transform),
                    materials = renderer.sharedMaterials.Select(m => m == null ? null : m.name).ToArray(), vertexCount = mesh.vertexCount,
                    localToWorld = Enumerable.Range(0, 16).Select(i => renderer.localToWorldMatrix[i]).ToArray() };
                string prefix = renderer.name;
                row.positions = Write(output, prefix + ".positions.f32", mesh.vertices.SelectMany(v => new[] { v.x, v.y, v.z }), 3);
                row.normals = Write(output, prefix + ".normals.f32", mesh.normals.SelectMany(v => new[] { v.x, v.y, v.z }), 3);
                row.tangents = Write(output, prefix + ".tangents.f32", mesh.tangents.SelectMany(v => new[] { v.x, v.y, v.z, v.w }), 4);
                row.uv0 = Write(output, prefix + ".uv0.f32", mesh.uv.SelectMany(v => new[] { v.x, v.y }), 2);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    int[] indices = mesh.GetIndices(s, true);
                    byte[] bytes;
                    using (var memory = new MemoryStream())
                    {
                        using (var writer = new BinaryWriter(memory, System.Text.Encoding.UTF8, true)) foreach (int i in indices) writer.Write(i);
                        bytes = memory.ToArray();
                    }
                    string name = prefix + ".submesh" + s + ".indices.i32";
                    File.WriteAllBytes(Path.Combine(output, name), bytes);
                    row.submeshes.Add(new Submesh { submesh = s, topology = (int)mesh.GetTopology(s),
                        indices = new Payload { path = name, sha256 = Hash(bytes), count = indices.Length, components = 1, scalarType = "int32-le" } });
                }
                report.renderers.Add(row);
            }
            string path = Path.Combine(output, "manifest.json");
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            return path;
        }
        static Payload Write(string output, string name, IEnumerable<float> values, int components)
        {
            byte[] bytes;
            using (var memory = new MemoryStream())
            {
                using (var writer = new BinaryWriter(memory, System.Text.Encoding.UTF8, true)) foreach (float x in values) writer.Write(x);
                bytes = memory.ToArray();
            }
            File.WriteAllBytes(Path.Combine(output, name), bytes);
            return new Payload { path = name, sha256 = Hash(bytes), count = bytes.Length / 4 / components, components = components, scalarType = "float32-le" };
        }
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
    }
}
