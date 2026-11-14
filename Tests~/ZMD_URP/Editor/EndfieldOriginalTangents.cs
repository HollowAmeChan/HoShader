using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Isolated original packed-basis adapter. Never changes the FBX/importer or production package.</summary>
    public static class EndfieldOriginalTangents
    {
        const string InputPath = "ProjectSettings/EndfieldOriginalTangentsInputs.json";
        const string Model = "Assets/EndfieldLocal/Original/endminf.fbx";
        const string NativeSha = "D236B16F23B4D0F3B419C5248C281DC79761CDF9048A567EFCE17875B6E79FD9";
        const string CaptureSha = "C5FAAFF1D68D6CA39D3E59D4361AC860FE2A6E6CD4A75A06129858291A2E3388";
        // Fixed operation-roundoff bound (16 * float32 unit roundoff), only for
        // imported-normal normalization. Position/UV/topology and tangent bits
        // use exact checks; this is not a widened HLSL/GPU comparison tolerance.
        const double NormalRoundingBound = 16.0 / 16777216.0;
        static readonly string[] Names = { "S_actor_endminf_hair_01_lod0", "S_actor_endminf_cloth_02_lod0",
            "S_actor_endminf_cloth_03_lod0", "S_actor_endminf_cloth_04_lod0" };
#pragma warning disable CS0649
        [Serializable] public sealed class Proof { public string path, sha256; public long bytes; }
        [Serializable] public sealed class Payload { public string path, sha256, scalarType; public int count, components; public long bytes; }
        [Serializable] public sealed class MeshInput
        {
            public string rendererName, sourceCab, sourceMeshPathId;
            public int sourceVertexCount, unityVertexCount, triangleCount;
            public Payload sourcePositions, sourceNormals, sourceUv0, sourcePacked, sourceIndices;
            public Payload expectedPositions, expectedNormals, expectedUv0, expectedOldTangents;
            public Payload vertexSourceIndices, nativeTangents, cornerSourceIndices;
        }
        [Serializable] public sealed class Inputs { public string schema, evidence; public Proof nativeManifest, unitySnapshot, captureAudit; public MeshInput[] meshes; }
        [Serializable] sealed class NativeMesh
        {
            public string name, sourceCab; public long sourceMeshPathId; public int vertexCount;
            public Proof sourceBundle;
            public Payload positions, normals, uv0, packed, indices;
        }
        [Serializable] sealed class NativeManifest { public string schema; public Proof inputReport, decoderLibrary, sourceTool; public NativeMesh[] meshes; }
        [Serializable] sealed class SourceRenderer { public string name, cab, pathId, rootBoneCab, rootBonePathId; }
        [Serializable] sealed class Submesh { public int submesh, topology; public Payload indices; }
        [Serializable] sealed class SnapshotMesh
        {
            public SourceRenderer sourceRenderer; public string rendererName, actorRelativePath, meshAsset, meshGuid, meshLocalFileId;
            public int vertexCount; public Payload positions, normals, tangents, uv0; public Submesh[] submeshes;
        }
        [Serializable] sealed class Snapshot { public string schema, sourceFbxSha256; public SnapshotMesh[] renderers; }
        [Serializable] sealed class OriginalProgram { public string path, sha256, runtimeFNV0; public long bytes; }
        [Serializable] sealed class CapturedDraw { public string capture, mesh, packedChannelSha256; public bool exactlyMatchesOriginalPackedChannel; public int vertexCount; }
        [Serializable] sealed class CaptureAudit
        {
            public string schema, status; public int draws;
            public Proof sourceSemantics, sourceMeshProbe; public OriginalProgram[] originalVertexPrograms; public CapturedDraw[] observations;
        }
#pragma warning restore CS0649
        [Serializable] sealed class MeshResult
        {
            public string renderer, asset, originalMeshGuid, originalMeshLocalFileId, sourceCab, sourceMeshPathId;
            public int sourceVertices, actualVertices, triangles, oldWMismatches, newWMismatches, oldGreaterThan5Degrees, oldGreaterThan20Degrees;
            public float oldMaximumAngleDegrees, oldMedianAngleDegrees, oldPercentile95AngleDegrees, maximumNewTangentComponentError;
            public double maximumNormalizedNormalComponentError;
            public string beforeImmutableSha256, afterImmutableSha256, originalTangentsSha256, nativeTangentsSha256;
            public bool exactPositionUvAndOrientedTopology, immutableAttributesWeightsBindposesBlendshapesUnchanged, rendererAssigned;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-original-packed-tangents-import-v1", status = "PREFLIGHT", error;
            public string boundary = "Only Hair01/Cloth02/03/04 imported Mesh clones receive deterministic original-VS packed tangent decode. Native-to-Unity basis (-x,z,y) has det +1; UV and oriented topology are unchanged, so W is preserved. Mathematical double decode is cast once to float32 and checked by exact bits; no bitwise GPU float32 or complete material/image parity claim. Cloth01 remains untouched because its imported weld/normal corner conflicts are unresolved.";
            public Inputs inputs; public List<MeshResult> meshes = new List<MeshResult>(); public bool configured, rolledBack;
        }
        sealed class Prepared
        {
            public SkinnedMeshRenderer renderer; public Mesh original, clone; public string path; public MeshResult result;
        }

        /// <returns>False only when the isolated opt-in DTO is absent. All evidence/preflight failures throw.</returns>
        public static bool Configure(GameObject actor, string generated, string results)
        {
            if (!File.Exists(InputPath)) return false;
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            var report = new Report(); var prepared = new List<Prepared>(); var created = new List<string>();
            try
            {
                Need(BitConverter.IsLittleEndian, "Original D3D11 payloads require a little-endian host.");
                var input = JsonUtility.FromJson<Inputs>(File.ReadAllText(InputPath)); report.inputs = input;
                Need(input?.schema == "endfield-original-packed-tangents-inputs-v1" && input.meshes?.Length == 4
                    && !string.IsNullOrWhiteSpace(input.evidence) && input.meshes.Select(x => x.rendererName).OrderBy(x => x).SequenceEqual(Names.OrderBy(x => x)), "Expected exactly the four unambiguous native tangent inputs.");
                Need(Same(input.nativeManifest.sha256, NativeSha) && Same(input.captureAudit.sha256, CaptureSha), "Original source/capture evidence identity changed.");
                Verify(input.nativeManifest); Verify(input.unitySnapshot); Verify(input.captureAudit);
                var native = JsonUtility.FromJson<NativeManifest>(File.ReadAllText(input.nativeManifest.path));
                var snapshot = JsonUtility.FromJson<Snapshot>(File.ReadAllText(input.unitySnapshot.path));
                var captured = JsonUtility.FromJson<CaptureAudit>(File.ReadAllText(input.captureAudit.path));
                Need(native?.schema == "endfield-native-source-mesh-snapshot-v1" && native.meshes?.Length == 5
                    && snapshot?.schema == "endfield-readonly-unity-static-mesh-tangents-v1" && snapshot.renderers?.Length == 5
                    && captured?.schema == "endfield-readonly-captured-packed-tangent-audit-v1" && captured.status == "PASS_SOURCE_PACKED_PAYLOAD_IDENTICAL"
                    && captured.draws == 20 && captured.observations?.Length == 20 && captured.originalVertexPrograms?.Length == 2, "Incomplete original geometry/capture evidence schemas.");
                Verify(native.inputReport); Verify(native.decoderLibrary); Verify(native.sourceTool);
                Verify(captured.sourceSemantics); Verify(captured.sourceMeshProbe);
                foreach (var p in captured.originalVertexPrograms)
                {
                    Verify(new Proof { path = p.path, sha256 = p.sha256, bytes = p.bytes });
                    ulong hash = 0; foreach (byte b in File.ReadAllBytes(p.path)) unchecked { hash = hash * 1099511628211UL ^ b; }
                    Need(Same(hash.ToString("x16"), p.runtimeFNV0), "Recovered original vertex bytes do not reproduce captured shader identity.");
                }
                string fbxHash = Hash(File.ReadAllBytes(Model));
                Need(Same(fbxHash, snapshot.sourceFbxSha256), "Actual original FBX differs from verified imported snapshot.");
                generated = generated.Replace('\\', '/').TrimEnd('/');
                Need(generated.StartsWith("Assets/", StringComparison.Ordinal) && AssetDatabase.IsValidFolder(generated), "Existing generated Assets directory required.");
                string folder = generated + "/Meshes";
                var renderers = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (var item in input.meshes)
                {
                    var src = native.meshes.Single(x => x.name == item.rendererName);
                    var saved = snapshot.renderers.Single(x => x.rendererName == item.rendererName);
                    Need(src.sourceCab == item.sourceCab && src.sourceMeshPathId.ToString() == item.sourceMeshPathId
                        && src.vertexCount == item.sourceVertexCount && saved.vertexCount == item.unityVertexCount
                        && SamePayload(src.positions, item.sourcePositions) && SamePayload(src.normals, item.sourceNormals)
                        && SamePayload(src.uv0, item.sourceUv0) && SamePayload(src.packed, item.sourcePacked) && SamePayload(src.indices, item.sourceIndices)
                        && SamePayload(saved.positions, item.expectedPositions) && SamePayload(saved.normals, item.expectedNormals)
                        && SamePayload(saved.uv0, item.expectedUv0) && SamePayload(saved.tangents, item.expectedOldTangents), "DTO source/actual-imported geometry linkage changed: " + item.rendererName);
                    Verify(src.sourceBundle);
                    var observed = captured.observations.Where(x => x.mesh == item.rendererName).ToArray();
                    Need(observed.Length >= 2 && observed.Select(x => x.capture).Distinct().Count() == 2
                        && observed.All(x => x.exactlyMatchesOriginalPackedChannel && x.vertexCount == src.vertexCount && Same(x.packedChannelSha256, src.packed.sha256)), "Original packed payload does not match both captures.");
                    var renderer = renderers.Single(x => x.name == item.rendererName); Mesh mesh = renderer.sharedMesh;
                    Need(mesh != null && mesh.isReadable && mesh.vertexCount == item.unityVertexCount && AssetDatabase.GetAssetPath(mesh) == Model
                        && AnimationUtility.CalculateTransformPath(renderer.transform, actor.transform) == saved.actorRelativePath, "Actual renderer is not the identified original imported static mesh.");
                    Need(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long localId)
                        && guid == saved.meshGuid && localId.ToString() == saved.meshLocalFileId, "Actual imported mesh GUID/localFileID changed.");
                    string asset = folder + "/" + item.rendererName + "_NativeTangents.asset";
                    Need(AssetDatabase.LoadMainAssetAtPath(asset) == null && !File.Exists(asset) && !File.Exists(asset + ".meta"),
                        "Refusing to overwrite an existing/unidentified tangent clone. Rebuild into a fresh generated directory: " + asset);
                    var result = new MeshResult { renderer = item.rendererName, asset = asset, sourceCab = item.sourceCab, sourceMeshPathId = item.sourceMeshPathId,
                        sourceVertices = item.sourceVertexCount, actualVertices = mesh.vertexCount, triangles = item.triangleCount,
                        originalMeshGuid = guid, originalMeshLocalFileId = localId.ToString() };
                    var ready = new Prepared { renderer = renderer, original = mesh, path = asset, result = result }; prepared.Add(ready); report.meshes.Add(result);
                    Vector4[] tangents = ValidateActualGeometry(item, saved, mesh, Path.GetDirectoryName(input.unitySnapshot.path), result);
                    result.beforeImmutableSha256 = ImmutableHash(mesh);
                    ready.clone = Object.Instantiate(mesh); ready.clone.name = item.rendererName + "_NativeTangents";
                    ready.clone.SetTangents(new List<Vector4>(tangents));
                    result.afterImmutableSha256 = ImmutableHash(ready.clone);
                    Need(result.beforeImmutableSha256 == result.afterImmutableSha256, "Clone changed non-tangent buffers, layout, weights, bindposes, blendshapes or metadata.");
                    var newTangents = ready.clone.tangents;
                    Need(Hash(VectorBytes(newTangents)) == result.nativeTangentsSha256, "Clone tangent readback differs from verified native sidecar bits.");
                    for (int i = 0; i < tangents.Length; i++)
                    {
                        for (int c = 0; c < 4; c++) result.maximumNewTangentComponentError = Math.Max(result.maximumNewTangentComponentError, Math.Abs(newTangents[i][c] - tangents[i][c]));
                        if (newTangents[i].w != tangents[i].w) result.newWMismatches++;
                    }
                    Need(result.maximumNewTangentComponentError == 0 && result.newWMismatches == 0, "Clone native tangent readback has a nonzero measured error.");
                    result.immutableAttributesWeightsBindposesBlendshapesUnchanged = true;
                }
                Need(prepared.Count == 4 && Same(Hash(File.ReadAllBytes(Model)), fbxHash), "Preflight changed the original FBX.");
                // All source/current meshes and all in-memory clones passed before
                // any asset is created or any scene renderer is assigned.
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(generated, "Meshes");
                foreach (var p in prepared) { created.Add(p.path); AssetDatabase.CreateAsset(p.clone, p.path); }
                AssetDatabase.SaveAssets();
                foreach (var p in prepared)
                {
                    Need(ImmutableHash(p.original) == p.result.beforeImmutableSha256 && ImmutableHash(p.clone) == p.result.beforeImmutableSha256
                        && Hash(VectorBytes(p.original.tangents)) == p.result.originalTangentsSha256
                        && Hash(VectorBytes(p.clone.tangents)) == p.result.nativeTangentsSha256, "Asset serialization changed a verified mesh buffer.");
                }
                foreach (var p in prepared) { p.renderer.sharedMesh = p.clone; EditorUtility.SetDirty(p.renderer); p.result.rendererAssigned = p.renderer.sharedMesh == p.clone; }
                Need(prepared.All(p => p.result.rendererAssigned) && Same(Hash(File.ReadAllBytes(Model)), fbxHash), "Final clone assignment/source preservation failed.");
                report.status = "PASS_FOUR_NATIVE_TANGENT_CLONES"; report.configured = true;
                WriteReport(results, report); return true;
            }
            catch (Exception error)
            {
                var rollbackErrors = new List<string>();
                foreach (var p in prepared)
                {
                    try
                    {
                        if (p.renderer != null && p.original != null) { p.renderer.sharedMesh = p.original; EditorUtility.SetDirty(p.renderer); Need(p.renderer.sharedMesh == p.original, "Renderer restoration did not persist: " + p.result.renderer); }
                    }
                    catch (Exception cleanup) { rollbackErrors.Add(cleanup.ToString()); }
                }
                foreach (string path in created)
                {
                    try
                    {
                        AssetDatabase.DeleteAsset(path);
                        Need(!File.Exists(path) && !File.Exists(path + ".meta") && AssetDatabase.LoadMainAssetAtPath(path) == null, "New tangent asset remains after rollback: " + path);
                    }
                    catch (Exception cleanup) { rollbackErrors.Add(cleanup.ToString()); }
                }
                foreach (var p in prepared)
                {
                    try { if (p.clone != null && !AssetDatabase.Contains(p.clone)) Object.DestroyImmediate(p.clone); }
                    catch (Exception cleanup) { rollbackErrors.Add(cleanup.ToString()); }
                }
                report.rolledBack = rollbackErrors.Count == 0; report.configured = false;
                report.status = report.rolledBack ? "FAILED_ROLLED_BACK" : "FAILED_ROLLBACK_INCOMPLETE";
                report.error = error + (rollbackErrors.Count == 0 ? "" : "\nRollback failures:\n" + string.Join("\n", rollbackErrors));
                try { WriteReport(results, report); } catch { /* Preserve the original evidence failure. */ }
                throw;
            }
        }

        static Vector4[] ValidateActualGeometry(MeshInput input, SnapshotMesh saved, Mesh actual, string snapshotRoot, MeshResult result)
        {
            byte[] positions = Read(input.sourcePositions, null, 3, 4), normals = Read(input.sourceNormals, null, 3, 4), uv = Read(input.sourceUv0, null, 2, 4);
            byte[] packed = Read(input.sourcePacked, null, 1, 4), sourceIndices = Read(input.sourceIndices, null, 1, 4);
            byte[] mapping = Read(input.vertexSourceIndices, null, 1, 4), corners = Read(input.cornerSourceIndices, null, 1, 4), tangentBytes = Read(input.nativeTangents, null, 4, 4);
            Need(input.sourcePositions.count == input.sourceVertexCount && input.sourceNormals.count == input.sourceVertexCount
                && input.sourceUv0.count == input.sourceVertexCount && input.sourcePacked.count == input.sourceVertexCount
                && input.vertexSourceIndices.count == actual.vertexCount && input.nativeTangents.count == actual.vertexCount
                && input.cornerSourceIndices.count == input.triangleCount * 3 && input.sourceIndices.count == input.triangleCount * 3, "Incomplete per-vertex/corner source payloads.");
            var ap = actual.vertices; var an = actual.normals; var au = actual.uv; var old = actual.tangents;
            Need(ap.Length == actual.vertexCount && an.Length == actual.vertexCount && au.Length == actual.vertexCount && old.Length == actual.vertexCount, "Actual static mesh channels incomplete.");
            CheckActual(VectorBytes(ap), input.expectedPositions, snapshotRoot); CheckActual(VectorBytes(an), input.expectedNormals, snapshotRoot);
            CheckActual(VectorBytes(au), input.expectedUv0, snapshotRoot); CheckActual(VectorBytes(old), input.expectedOldTangents, snapshotRoot);
            Need(actual.subMeshCount == saved.submeshes.Length, "Actual submesh coverage changed.");
            var indices = new List<int>();
            for (int s = 0; s < actual.subMeshCount; s++)
            {
                Need((int)actual.GetTopology(s) == saved.submeshes[s].topology, "Actual primitive topology changed.");
                int[] part = actual.GetIndices(s, true); CheckActual(IntBytes(part), saved.submeshes[s].indices, snapshotRoot); indices.AddRange(part);
            }
            Need(indices.Count == input.triangleCount * 3, "Actual triangle count changed.");
            var sourceTriangles = new Dictionary<string, int>();
            for (int c = 0; c < input.sourceIndices.count; c += 3)
                Count(sourceTriangles, TriangleKey(I32(sourceIndices, c), I32(sourceIndices, c + 1), I32(sourceIndices, c + 2)));
            var visited = new Dictionary<string, int>(); var output = new Vector4[actual.vertexCount]; var angles = new List<float>();
            for (int i = 0; i < actual.vertexCount; i++)
            {
                int source = I32(mapping, i); Need(source >= 0 && source < input.sourceVertexCount, "Vertex mapping exceeds original source mesh.");
                CheckCorner(source, ap[i], an[i], au[i], positions, normals, uv, result);
                uint bits = BitConverter.ToUInt32(packed, source * 4); Need((bits & 0x40000000u) != 0, "Source does not select original packed basis branch.");
                output[i] = Read4(tangentBytes, i);
                Vector4 decoded = DecodeNative(bits);
                Need(SameBits(output[i], decoded), "Sidecar bits differ from deterministic original packed VS decode.");
                angles.Add(Angle(old[i], output[i]));
                if (old[i].w != output[i].w) result.oldWMismatches++;
            }
            for (int c = 0; c < indices.Count; c += 3)
            {
                int a = I32(corners, c), b = I32(corners, c + 1), d = I32(corners, c + 2);
                Need(a >= 0 && b >= 0 && d >= 0 && a < input.sourceVertexCount && b < input.sourceVertexCount && d < input.sourceVertexCount, "Corner mapping exceeds source.");
                Count(visited, TriangleKey(a, b, d));
                foreach (int j in new[] { 0, 1, 2 })
                {
                    int source = I32(corners, c + j), target = indices[c + j];
                    CheckCorner(source, ap[target], an[target], au[target], positions, normals, uv, result);
                    Need(SameBits(DecodeNative(BitConverter.ToUInt32(packed, source * 4)), output[target]), "Imported vertex has multiple original tangent bases; splitting is required instead of a tangent-only clone.");
                }
            }
            Need(sourceTriangles.Count == visited.Count && sourceTriangles.All(x => visited.TryGetValue(x.Key, out int n) && n == x.Value), "Complete oriented source triangle multiset did not match actual renderer.");
            angles.Sort(); result.oldMaximumAngleDegrees = angles.Last(); result.oldMedianAngleDegrees = angles[angles.Count / 2]; result.oldPercentile95AngleDegrees = angles[(int)((angles.Count - 1) * .95)];
            result.oldGreaterThan5Degrees = angles.Count(x => x > 5); result.oldGreaterThan20Degrees = angles.Count(x => x > 20);
            result.originalTangentsSha256 = Hash(VectorBytes(old)); result.nativeTangentsSha256 = Hash(tangentBytes); result.exactPositionUvAndOrientedTopology = true;
            return output;
        }

        static void CheckCorner(int i, Vector3 p, Vector3 n, Vector2 uv, byte[] positions, byte[] normals, byte[] uvs, MeshResult result)
        {
            Need(p.x == -F32(positions, i * 3) && p.y == F32(positions, i * 3 + 2) && p.z == F32(positions, i * 3 + 1)
                && uv.x == F32(uvs, i * 2) && uv.y == F32(uvs, i * 2 + 1), "Actual position/UV is not an exact original transformed source corner.");
            double x = -F32(normals, i * 3), y = F32(normals, i * 3 + 2), z = F32(normals, i * 3 + 1); Normalize(ref x, ref y, ref z);
            double ux = n.x, uy = n.y, uz = n.z; Normalize(ref ux, ref uy, ref uz);
            double error = Math.Max(Math.Abs(x - ux), Math.Max(Math.Abs(y - uy), Math.Abs(z - uz)));
            result.maximumNormalizedNormalComponentError = Math.Max(result.maximumNormalizedNormalComponentError, error);
            Need(error <= NormalRoundingBound, "Actual imported normal disagrees with its original topology-identified corner.");
        }

        /// <summary>Deterministic mathematical source decode, cast once to float32, proper native-to-Unity (-x,z,y).</summary>
        public static Vector4 DecodeNative(uint bits)
        {
            Need((bits & 0x40000000u) != 0, "Packed branch bit30 is required.");
            double a = Signed10(bits) / 511.0, b = Signed10(bits >> 10) / 511.0, angle = Signed10(bits >> 20) / 511.0;
            double z = 1 - Math.Abs(a) - Math.Abs(b), x = z < 0 ? (1 - Math.Abs(b)) * (a >= 0 ? 1 : -1) : a;
            double y = z < 0 ? (1 - Math.Abs(a)) * (b >= 0 ? 1 : -1) : b; Normalize(ref x, ref y, ref z);
            double rx = y - z, ry = z - x, rz = x - y, projection = -(rx * x + ry * y + rz * z);
            rx += projection; ry += projection; rz += projection; Normalize(ref rx, ref ry, ref rz);
            double bx = y * rz - z * ry, by = z * rx - x * rz, bz = x * ry - y * rx; Normalize(ref bx, ref by, ref bz);
            double c = 1 - 2 * Math.Abs(angle), s = (1 - Math.Abs(c)) * (angle >= 0 ? 1 : -1), l = Math.Sqrt(c * c + s * s); c /= l; s /= l;
            return new Vector4((float)-(c * rx + s * bx), (float)(c * rz + s * bz), (float)(c * ry + s * by), (bits >> 31) == 0 ? -1 : 1);
        }
        static int Signed10(uint bits) { int x = (int)(bits & 1023u); return x >= 512 ? x - 1024 : x; }
        static void Normalize(ref double x, ref double y, ref double z)
        {
            double l = Math.Sqrt(x * x + y * y + z * z); Need(l > 0 && !double.IsNaN(l) && !double.IsInfinity(l), "Degenerate/nonfinite source basis."); x /= l; y /= l; z /= l;
        }

        static string ImmutableHash(Mesh mesh)
        {
            using (var memory = new MemoryStream())
            using (var writer = new BinaryWriter(memory))
            {
                writer.Write(mesh.vertexCount); writer.Write(mesh.vertexBufferCount); writer.Write((int)mesh.indexFormat); Write(writer, mesh.bounds);
                using (var array = Mesh.AcquireReadOnlyMeshData(mesh))
                {
                    var data = array[0];
                    foreach (var a in mesh.GetVertexAttributes())
                    {
                        writer.Write((int)a.attribute); writer.Write((int)a.format); writer.Write(a.dimension); writer.Write(a.stream);
                        int stride = mesh.GetVertexBufferStride(a.stream), offset = mesh.GetVertexAttributeOffset(a.attribute); writer.Write(stride); writer.Write(offset);
                        if (a.attribute == VertexAttribute.Tangent) continue;
                        int size = a.dimension * FormatBytes(a.format); var bytes = data.GetVertexData<byte>(a.stream);
                        for (int v = 0; v < mesh.vertexCount; v++) for (int b = 0; b < size; b++) writer.Write(bytes[v * stride + offset + b]);
                    }
                    if (mesh.indexFormat == IndexFormat.UInt16) { var index = data.GetIndexData<ushort>(); foreach (ushort i in index) writer.Write(i); }
                    else { var index = data.GetIndexData<uint>(); foreach (uint i in index) writer.Write(i); }
                }
                writer.Write(mesh.subMeshCount);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var d = mesh.GetSubMesh(s); writer.Write(d.indexStart); writer.Write(d.indexCount); writer.Write((int)d.topology); writer.Write(d.baseVertex); writer.Write(d.firstVertex); writer.Write(d.vertexCount); Write(writer, d.bounds);
                }
                using (var counts = mesh.GetBonesPerVertex()) { writer.Write(counts.Length); foreach (byte b in counts) writer.Write(b); }
                using (var weights = mesh.GetAllBoneWeights()) { writer.Write(weights.Length); foreach (var b in weights) { writer.Write(b.boneIndex); writer.Write(b.weight); } }
                var bindposes = mesh.bindposes; writer.Write(bindposes.Length); foreach (var m in bindposes) for (int i = 0; i < 16; i++) writer.Write(m[i]);
                writer.Write(mesh.blendShapeCount); var dv = new Vector3[mesh.vertexCount]; var dn = new Vector3[mesh.vertexCount]; var dt = new Vector3[mesh.vertexCount];
                for (int s = 0; s < mesh.blendShapeCount; s++)
                {
                    writer.Write(mesh.GetBlendShapeName(s)); int frames = mesh.GetBlendShapeFrameCount(s); writer.Write(frames);
                    for (int f = 0; f < frames; f++) { writer.Write(mesh.GetBlendShapeFrameWeight(s, f)); mesh.GetBlendShapeFrameVertices(s, f, dv, dn, dt); writer.Write(VectorBytes(dv)); writer.Write(VectorBytes(dn)); writer.Write(VectorBytes(dt)); }
                }
                writer.Flush(); return Hash(memory.ToArray());
            }
        }
        static int FormatBytes(VertexAttributeFormat f)
        {
            switch (f) { case VertexAttributeFormat.Float32: case VertexAttributeFormat.UInt32: case VertexAttributeFormat.SInt32: return 4;
                case VertexAttributeFormat.Float16: case VertexAttributeFormat.UNorm16: case VertexAttributeFormat.SNorm16: case VertexAttributeFormat.UInt16: case VertexAttributeFormat.SInt16: return 2;
                case VertexAttributeFormat.UNorm8: case VertexAttributeFormat.SNorm8: case VertexAttributeFormat.UInt8: case VertexAttributeFormat.SInt8: return 1; default: throw new InvalidDataException("Unsupported raw vertex attribute format."); }
        }
        static void Write(BinaryWriter w, Bounds b) { w.Write(b.center.x); w.Write(b.center.y); w.Write(b.center.z); w.Write(b.extents.x); w.Write(b.extents.y); w.Write(b.extents.z); }
        static byte[] VectorBytes(Vector2[] a) { using (var m = new MemoryStream()) { using (var w = new BinaryWriter(m, System.Text.Encoding.UTF8, true)) foreach (var v in a) { w.Write(v.x); w.Write(v.y); } return m.ToArray(); } }
        static byte[] VectorBytes(Vector3[] a) { using (var m = new MemoryStream()) { using (var w = new BinaryWriter(m, System.Text.Encoding.UTF8, true)) foreach (var v in a) { w.Write(v.x); w.Write(v.y); w.Write(v.z); } return m.ToArray(); } }
        static byte[] VectorBytes(Vector4[] a) { using (var m = new MemoryStream()) { using (var w = new BinaryWriter(m, System.Text.Encoding.UTF8, true)) foreach (var v in a) { w.Write(v.x); w.Write(v.y); w.Write(v.z); w.Write(v.w); } return m.ToArray(); } }
        static byte[] IntBytes(int[] a) { var b = new byte[a.Length * 4]; Buffer.BlockCopy(a, 0, b, 0, b.Length); return b; }
        static void Count(Dictionary<string, int> d, string key) { d.TryGetValue(key, out int n); d[key] = n + 1; }
        static string TriangleKey(int a, int b, int c) { if (a <= b && a <= c) return a + ":" + b + ":" + c; if (b <= a && b <= c) return b + ":" + c + ":" + a; return c + ":" + a + ":" + b; }
        static float Angle(Vector4 a, Vector4 b)
        {
            double ax = a.x, ay = a.y, az = a.z, bx = b.x, by = b.y, bz = b.z; Normalize(ref ax, ref ay, ref az); Normalize(ref bx, ref by, ref bz);
            return (float)(Math.Acos(Math.Max(-1, Math.Min(1, ax * bx + ay * by + az * bz))) * 180 / Math.PI);
        }
        static bool SameBits(Vector4 a, Vector4 b) => VectorBytes(new[] { a }).SequenceEqual(VectorBytes(new[] { b }));
        static float F32(byte[] a, int i) => BitConverter.ToSingle(a, i * 4);
        static int I32(byte[] a, int i) => BitConverter.ToInt32(a, i * 4);
        static Vector4 Read4(byte[] a, int i) => new Vector4(F32(a, i * 4), F32(a, i * 4 + 1), F32(a, i * 4 + 2), F32(a, i * 4 + 3));
        static void CheckActual(byte[] actual, Payload expected, string root) { byte[] saved = Read(expected, root, expected.components, 4); Need(actual.SequenceEqual(saved), "Actual renderer buffer differs from the proven static imported snapshot: " + expected.path); }
        static byte[] Read(Payload p, string root, int components, int scalarBytes)
        {
            Need(p != null && p.count > 0 && p.components == components, "Incomplete native payload descriptor."); string path = root == null ? p.path : Path.Combine(root, p.path);
            byte[] b = File.ReadAllBytes(path); Need(b.LongLength == (long)p.count * components * scalarBytes && Same(Hash(b), p.sha256), "Native payload resized or SHA256 changed: " + path); return b;
        }
        static bool SamePayload(Payload a, Payload b) => a != null && b != null && a.path == b.path && Same(a.sha256, b.sha256) && a.count == b.count && a.components == b.components;
        static bool Same(string a, string b) => !string.IsNullOrWhiteSpace(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        static void Verify(Proof p) { Need(p != null && File.Exists(p.path) && new FileInfo(p.path).Length == p.bytes && Same(Hash(File.ReadAllBytes(p.path)), p.sha256), "Missing/resized/changed original tangent evidence: " + p?.path); }
        static string Hash(byte[] b) { using (var s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", ""); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        static void WriteReport(string results, Report report) { Directory.CreateDirectory(results); File.WriteAllText(Path.Combine(results, "original-packed-tangents-import.json"), JsonUtility.ToJson(report, true)); }
    }
}
