using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Opt-in no-weld Cloth01 base plus original packed tangents; no original importer/asset edit.</summary>
    public static class EndfieldOriginalCloth01Tangents
    {
        const string Input = "ProjectSettings/EndfieldCloth01TangentsInputs.json";
        const string Target = "S_actor_endminf_cloth_01_lod0";
        const string Original = "Assets/EndfieldLocal/Original/endminf.fbx";
        const string Probe = "Assets/__EndfieldCloth01ImportProbe/endminf_no_weld.fbx";
        const double NormalBound = 16.0 / 16777216.0;
#pragma warning disable CS0649
        [Serializable] public sealed class Proof { public string path, sha256; public long bytes; }
        [Serializable] public sealed class Payload { public string path, sha256, scalarType; public long bytes; public int count, components; }
        [Serializable] public sealed class Inputs
        {
            public string schema, evidence, sourceCab, sourceMeshPathId, originalAsset, originalMeshGuid, originalMeshLocalFileId, probeAsset, probeMeshGuid, probeMeshLocalFileId;
            public int sourceVertexCount, unityVertexCount, triangleCount;
            public Proof originalFbx, originalMeta, probeFbx, probeMeta, probeReport, independentAudit, nativeManifest, baselineSnapshot;
            public Payload sourcePositions, sourceNormals, sourceUv0, sourcePacked, sourceIndices, vertexSourceIndices, cornerSourceIndices, sourceCornerToVertex, nativeTangents;
        }
        [Serializable] sealed class NativeMesh { public string name, sourceCab; public long sourceMeshPathId; public int vertexCount; public Proof sourceBundle; public Payload positions, normals, uv0, packed, indices; }
        [Serializable] sealed class NativeManifest { public string schema; public Proof inputReport, decoderLibrary, sourceTool; public NativeMesh[] meshes; }
        [Serializable] sealed class Audit { public string schema; public bool auditPassed, candidateReadyForSeparateTangentOnlyClone; public Proof probe, native; }
        [Serializable] sealed class Attribute { public int attribute, format, dimension, stream, offset, stride; }
        [Serializable] sealed class Stream { public int stream, stride; public Payload data; }
        [Serializable] sealed class Submesh { public int submesh, topology, indexStart, indexCount, baseVertex, firstVertex, vertexCount; public float[] bounds; public Payload indices; }
        [Serializable] sealed class ShapeFrame { public int frame; public float weight; public Payload positions, normals, tangents; }
        [Serializable] sealed class Shape { public string name; public ShapeFrame[] frames; }
        [Serializable] sealed class MeshRecord
        {
            public string label, asset, meshName, guid, localFileId, rootBone; public int vertexCount, indexFormat, subMeshCount, boneWeightCount, blendShapeCount;
            public bool weldVertices, nativePerVertexBasisRecoverable; public string[] bones; public float[] bounds, rendererLocalToWorld, modelLocalToWorld;
            public Payload positions, normals, uv0, tangents, indices, rawIndexBuffer, bonesPerVertex, boneWeights, bindposes;
            public Payload vertexSourceIndices, cornerSourceIndices, sourceCornerToVertex, nativeTangentsPerCorner, nativeTangentsPerVertex;
            public Attribute[] attributes; public Stream[] streams; public Submesh[] submeshes; public Shape[] blendShapes;
        }
        [Serializable] sealed class Comparison { public bool sameBonePathOrder, sameRootBone, sameRendererFrame, exactBindposesByBonePath, exactCornerSkinWeights, exactCornerBlendShapes, safeMeshOnlySkinTransfer; public int skinWeightMismatchCorners, blendShapeMismatchCorners; }
        [Serializable] sealed class ProbeReport { public string schema, status, probeAsset, probeGuid; public bool passed, originalFilesUnchanged, metadataOnlyGuidAndWeldChanged; public MeshRecord[] meshes; public Comparison comparison; }
#pragma warning restore CS0649
        [Serializable] sealed class Report
        {
            public string schema = "endfield-original-cloth01-tangents-import-v1", status = "PREFLIGHT", error, asset, originalGuid, originalLocalFileId, verifiedBaseGuid, verifiedBaseLocalFileId;
            public string beforeImmutableSha256, afterImmutableSha256, nativeTangentsSha256, baseImportedTangentsSha256;
            public string boundary = "Only Cloth01 receives a complete clone of the independently verified copied-FBX no-weld B mesh and original packed-VS tangent decode. The welded A FBX remains untouched. N/UV/topology/skin/bindposes/blendshapes and renderer bone identities are verified; mathematical double decode cast once to float32 is not original GPU float32 bit equivalence or complete material/image parity.";
            public Inputs inputs; public int sourceVertices, originalVertices, actualVertices, triangles, newWMismatches;
            public double maximumNormalizedNormalComponentError; public float maximumNewTangentComponentError;
            public bool configured, rolledBack, exactAllSourceCorners, uniquePackedBasisPerVertex, skinCompatible, immutableNonTangentsUnchanged, rendererAssigned, originalAndProbeFilesUnchanged;
        }
        sealed class Verified
        {
            public Inputs inputs; public MeshRecord a, b; public SkinnedMeshRenderer originalRenderer, baseRenderer; public GameObject originalModel, baseModel;
            public Mesh original, basis; public Vector4[] tangents; public string immutable; public double maximumNormalError;
        }

        public static bool Configure(GameObject actor, string generated, string results)
        {
            if (!File.Exists(Input)) return false;
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            var report = new Report(); Mesh clone = null, previous = null; SkinnedMeshRenderer renderer = null; bool assetAttempted = false;
            try
            {
                var verified = LoadVerified(); report.inputs = verified.inputs;
                renderer = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == Target);
                previous = renderer.sharedMesh;
                Need(previous == verified.original, "Current Cloth01 is not the identified original welded FBX subasset.");
                VerifySkeleton(renderer, actor.transform, verified);
                var bones = renderer.bones; var rootBone = renderer.rootBone; var materials = renderer.sharedMaterials;
                byte[] localBounds = BoundsBytes(renderer.localBounds);
                generated = generated.Replace('\\', '/').TrimEnd('/');
                Need(generated.StartsWith("Assets/", StringComparison.Ordinal) && AssetDatabase.IsValidFolder(generated), "Existing generated Assets directory required.");
                string folder = generated + "/Meshes", asset = folder + "/" + Target + "_NativeTangents.asset"; report.asset = asset;
                Need(!File.Exists(asset) && !File.Exists(asset + ".meta") && AssetDatabase.LoadMainAssetAtPath(asset) == null, "Refusing an existing/unidentified Cloth01 clone: " + asset);
                report.originalGuid = verified.a.guid; report.originalLocalFileId = verified.a.localFileId;
                report.verifiedBaseGuid = verified.b.guid; report.verifiedBaseLocalFileId = verified.b.localFileId;
                report.sourceVertices = verified.inputs.sourceVertexCount; report.originalVertices = verified.original.vertexCount; report.actualVertices = verified.basis.vertexCount; report.triangles = verified.inputs.triangleCount;
                report.maximumNormalizedNormalComponentError = verified.maximumNormalError; report.exactAllSourceCorners = report.uniquePackedBasisPerVertex = report.skinCompatible = true;
                report.beforeImmutableSha256 = verified.immutable; report.baseImportedTangentsSha256 = Hash(VBytes(verified.basis.tangents));
                clone = Object.Instantiate(verified.basis); clone.name = Target + "_NativeTangents"; clone.SetTangents(new List<Vector4>(verified.tangents));
                report.afterImmutableSha256 = ImmutableHash(clone);
                Need(report.beforeImmutableSha256 == report.afterImmutableSha256, "Cloth01 clone changed a non-tangent attribute/buffer/layout/skin/bindpose/blendshape/bounds.");
                Vector4[] actual = clone.tangents;
                Need(actual.Length == verified.tangents.Length && VBytes(actual).SequenceEqual(VBytes(verified.tangents)), "Cloth01 clone tangent bits differ from the verified source decode.");
                for (int i = 0; i < actual.Length; i++) { for (int c = 0; c < 4; c++) report.maximumNewTangentComponentError = Math.Max(report.maximumNewTangentComponentError, Math.Abs(actual[i][c] - verified.tangents[i][c])); if (actual[i].w != verified.tangents[i].w) report.newWMismatches++; }
                report.nativeTangentsSha256 = Hash(VBytes(actual)); report.immutableNonTangentsUnchanged = true;
                if (!AssetDatabase.IsValidFolder(folder)) Need(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(generated, "Meshes")), "Could not create generated Meshes folder.");
                assetAttempted = true; AssetDatabase.CreateAsset(clone, asset); AssetDatabase.SaveAssets();
                Need(ImmutableHash(verified.original) == ImmutableHash(previous) && ImmutableHash(verified.basis) == verified.immutable && ImmutableHash(clone) == verified.immutable, "Asset creation changed an original/base/clone non-tangent buffer.");
                renderer.sharedMesh = clone; EditorUtility.SetDirty(renderer);
                Need(renderer.sharedMesh == clone && renderer.bones.SequenceEqual(bones) && renderer.rootBone == rootBone && renderer.sharedMaterials.SequenceEqual(materials)
                    && BoundsBytes(renderer.localBounds).SequenceEqual(localBounds), "Cloth01 assignment changed renderer skeleton/material/bounds state.");
                Need(VerifySaved(renderer) == verified.basis, "Saved Cloth01 source verification failed.");
                VerifyFiles(verified.inputs); report.originalAndProbeFilesUnchanged = true;
                report.rendererAssigned = true; report.configured = true; report.status = "PASS_CLOTH01_NATIVE_BASIS_CLONE";
                WriteReport(results, report); return true;
            }
            catch (Exception error)
            {
                var cleanupErrors = new List<string>();
                try { if (renderer != null && previous != null) { renderer.sharedMesh = previous; EditorUtility.SetDirty(renderer); Need(renderer.sharedMesh == previous, "Cloth01 renderer rollback failed."); } } catch (Exception cleanup) { cleanupErrors.Add(cleanup.ToString()); }
                try { if (assetAttempted) { AssetDatabase.DeleteAsset(report.asset); Need(!File.Exists(report.asset) && !File.Exists(report.asset + ".meta") && AssetDatabase.LoadMainAssetAtPath(report.asset) == null, "Cloth01 new asset remains after rollback."); } } catch (Exception cleanup) { cleanupErrors.Add(cleanup.ToString()); }
                try { if (clone != null && !AssetDatabase.Contains(clone)) Object.DestroyImmediate(clone); } catch (Exception cleanup) { cleanupErrors.Add(cleanup.ToString()); }
                report.configured = false; report.rolledBack = cleanupErrors.Count == 0; report.status = report.rolledBack ? "FAILED_ROLLED_BACK" : "FAILED_ROLLBACK_INCOMPLETE";
                report.error = error + (cleanupErrors.Count == 0 ? "" : "\nRollback failures:\n" + string.Join("\n", cleanupErrors));
                try { WriteReport(results, report); } catch { }
                throw;
            }
        }

        /// <summary>Read-only saved renderer validation; returns the proven no-weld B source mesh, never the welded A mesh.</summary>
        public static Mesh VerifySaved(SkinnedMeshRenderer renderer)
        {
            Need(renderer != null && renderer.name == Target && File.Exists(Input), "Opt-in Cloth01 renderer and DTO are required.");
            var verified = LoadVerified(); Mesh mesh = renderer.sharedMesh; string asset = mesh == null ? null : AssetDatabase.GetAssetPath(mesh);
            Need(mesh != null && mesh.isReadable && mesh.name == Target + "_NativeTangents" && asset != null && asset.StartsWith("Assets/", StringComparison.Ordinal)
                && asset.EndsWith("/Meshes/" + Target + "_NativeTangents.asset", StringComparison.Ordinal) && AssetDatabase.LoadMainAssetAtPath(asset) == mesh,
                "Expected a persistent isolated Cloth01 native-basis clone.");
            Need(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string _, out long _) && ImmutableHash(mesh) == verified.immutable
                && VBytes(mesh.tangents).SequenceEqual(VBytes(verified.tangents)), "Saved Cloth01 clone does not match verified B non-tangents and source-decoded tangent bits.");
            string relative = AnimationUtility.CalculateTransformPath(verified.originalRenderer.transform, verified.originalModel.transform);
            Transform actor = renderer.transform; for (int i = 0; i < relative.Split('/').Length; i++) actor = actor == null ? null : actor.parent;
            Need(actor != null, "Saved Cloth01 actor root is missing."); VerifySkeleton(renderer, actor, verified);
            return verified.basis;
        }

        static Verified LoadVerified()
        {
            Need(BitConverter.IsLittleEndian && File.Exists(Input), "Cloth01 opt-in DTO and little-endian host are required.");
            Need(Hash(File.ReadAllBytes(Input)) == "2B204DF808B5FE523430E391246EC846CEB169291DB6A545E1FE2976D1BA1F14", "Frozen Cloth01 DTO changed.");
            var input = Read<Inputs>(Input);
            Need(input.schema == "endfield-original-cloth01-tangents-inputs-v1" && !string.IsNullOrWhiteSpace(input.evidence) && input.originalAsset == Original && input.probeAsset == Probe
                && input.sourceVertexCount == 27314 && input.unityVertexCount == 27317 && input.triangleCount == 33998, "Unexpected Cloth01 input scope.");
            VerifyFiles(input);
            Need(input.probeReport.sha256 == "BC2E36F254133D0B7A6E65CA09789FCFB0587ACFACA342F74A58BDAF3F45CD55"
                && input.independentAudit.sha256 == "5A62342BF04FBE6E9A2ACBC288942A34FC94ED4365D761B05C3704D1BE619D25"
                && input.nativeManifest.sha256 == "D236B16F23B4D0F3B419C5248C281DC79761CDF9048A567EFCE17875B6E79FD9", "Frozen Cloth01 probe/source/audit identity changed.");
            Need(Hash(File.ReadAllBytes("Assets/Editor/EndfieldOriginalTangents.cs")) == "B98A0638D6F9C8A7C38036B5186891CA55222D5C5E0D25807DE3A0C823194647", "Verified packed tangent decoder source changed.");
            var audit = Read<Audit>(input.independentAudit.path); var probe = Read<ProbeReport>(input.probeReport.path); var native = Read<NativeManifest>(input.nativeManifest.path);
            Need(audit.schema == "endfield-cloth01-no-weld-independent-audit-v1" && audit.auditPassed && audit.candidateReadyForSeparateTangentOnlyClone
                && audit.probe.sha256 == input.probeReport.sha256 && audit.native.sha256 == input.nativeManifest.sha256, "Independent Cloth01 audit linkage failed.");
            Need(probe.schema == "endfield-cloth01-import-probe-v1" && probe.status == "PASS_NO_WELD_SOURCE_BASIS_RECOVERED" && probe.passed && probe.originalFilesUnchanged && probe.metadataOnlyGuidAndWeldChanged
                && probe.meshes?.Length == 2 && probe.comparison.safeMeshOnlySkinTransfer && probe.comparison.sameBonePathOrder && probe.comparison.sameRootBone
                && probe.comparison.sameRendererFrame && probe.comparison.exactBindposesByBonePath && probe.comparison.exactCornerSkinWeights && probe.comparison.exactCornerBlendShapes
                && probe.comparison.skinWeightMismatchCorners == 0 && probe.comparison.blendShapeMismatchCorners == 0, "Probe did not prove safe Cloth01 base transfer.");
            Need(native.schema == "endfield-native-source-mesh-snapshot-v1", "Unexpected native source schema.");
            Verify(native.inputReport); Verify(native.decoderLibrary); Verify(native.sourceTool);
            var source = native.meshes.Single(m => m.name == Target); Verify(source.sourceBundle);
            Need(source.sourceCab == input.sourceCab && source.sourceMeshPathId.ToString() == input.sourceMeshPathId && source.vertexCount == input.sourceVertexCount
                && SamePayload(source.positions, input.sourcePositions) && SamePayload(source.normals, input.sourceNormals) && SamePayload(source.uv0, input.sourceUv0)
                && SamePayload(source.packed, input.sourcePacked) && SamePayload(source.indices, input.sourceIndices), "Cloth01 DTO source payloads are not the frozen native mesh.");
            var a = probe.meshes.Single(m => m.label == "A_original"); var b = probe.meshes.Single(m => m.label == "B_no_weld");
            Need(a.asset == Original && b.asset == Probe && a.guid == input.originalMeshGuid && a.localFileId == input.originalMeshLocalFileId && b.guid == input.probeMeshGuid
                && b.localFileId == input.probeMeshLocalFileId && a.weldVertices && !b.weldVertices && b.nativePerVertexBasisRecoverable
                && SamePayload(b.vertexSourceIndices, input.vertexSourceIndices) && SamePayload(b.cornerSourceIndices, input.cornerSourceIndices)
                && SamePayload(b.sourceCornerToVertex, input.sourceCornerToVertex) && SamePayload(b.nativeTangentsPerVertex, input.nativeTangents), "Cloth01 probe B payload linkage changed.");
            var verified = new Verified { inputs = input, a = a, b = b, originalModel = AssetDatabase.LoadAssetAtPath<GameObject>(Original), baseModel = AssetDatabase.LoadAssetAtPath<GameObject>(Probe) };
            Need(verified.originalModel != null && verified.baseModel != null, "Original/probe model assets are missing.");
            verified.originalRenderer = verified.originalModel.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == Target);
            verified.baseRenderer = verified.baseModel.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == Target);
            verified.original = verified.originalRenderer.sharedMesh; verified.basis = verified.baseRenderer.sharedMesh;
            string root = Path.GetDirectoryName(input.probeReport.path);
            VerifyMesh(verified.original, verified.originalRenderer, verified.originalModel, a, root);
            VerifyMesh(verified.basis, verified.baseRenderer, verified.baseModel, b, root);
            Need(((ModelImporter)AssetImporter.GetAtPath(Original)).weldVertices && !((ModelImporter)AssetImporter.GetAtPath(Probe)).weldVertices, "Actual A/B importers do not retain their verified weld settings.");
            VerifyCornerTransport(verified, root);
            verified.immutable = ImmutableHash(verified.basis);
            return verified;
        }

        static void VerifyFiles(Inputs input)
        {
            foreach (var proof in new[] { input.originalFbx, input.originalMeta, input.probeFbx, input.probeMeta, input.probeReport, input.independentAudit, input.nativeManifest, input.baselineSnapshot }) Verify(proof);
            Need(Path.GetFullPath(input.originalFbx.path) == Path.GetFullPath(Original) && Path.GetFullPath(input.originalMeta.path) == Path.GetFullPath(Original + ".meta")
                && Path.GetFullPath(input.probeFbx.path) == Path.GetFullPath(Probe) && Path.GetFullPath(input.probeMeta.path) == Path.GetFullPath(Probe + ".meta"), "Source/probe proofs address different assets.");
        }

        static void VerifyMesh(Mesh mesh, SkinnedMeshRenderer renderer, GameObject model, MeshRecord saved, string root)
        {
            Need(mesh != null && mesh.isReadable && mesh.name == saved.meshName && AssetDatabase.GetAssetPath(mesh) == saved.asset && mesh.vertexCount == saved.vertexCount && (int)mesh.indexFormat == saved.indexFormat
                && mesh.subMeshCount == saved.subMeshCount && mesh.blendShapeCount == saved.blendShapeCount && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long id)
                && guid == saved.guid && id.ToString() == saved.localFileId && BoundsBytes(mesh.bounds).SequenceEqual(FloatBytes(saved.bounds)), "Actual imported Cloth01 mesh identity/bounds differs from its verified probe snapshot.");
            Check(VBytes(mesh.vertices), saved.positions, root); Check(VBytes(mesh.normals), saved.normals, root); Check(VBytes(mesh.uv), saved.uv0, root); Check(VBytes(mesh.tangents), saved.tangents, root);
            var descriptors = mesh.GetVertexAttributes(); Need(descriptors.Length == saved.attributes.Length && mesh.vertexBufferCount == saved.streams.Length, "Actual vertex layout changed.");
            for (int i = 0; i < descriptors.Length; i++) { var a = descriptors[i]; var s = saved.attributes[i]; Need((int)a.attribute == s.attribute && (int)a.format == s.format && a.dimension == s.dimension && a.stream == s.stream
                && mesh.GetVertexAttributeOffset(a.attribute) == s.offset && mesh.GetVertexBufferStride(a.stream) == s.stride, "Actual vertex attribute layout changed."); }
            using (var array = Mesh.AcquireReadOnlyMeshData(mesh))
            {
                var data = array[0];
                foreach (var stream in saved.streams) { var native = data.GetVertexData<byte>(stream.stream); var bytes = new byte[native.Length]; for (int i = 0; i < bytes.Length; i++) bytes[i] = native[i]; Need(mesh.GetVertexBufferStride(stream.stream) == stream.stride, "Stream stride changed."); Check(bytes, stream.data, root); }
                byte[] raw = Bytes(w => { if (mesh.indexFormat == IndexFormat.UInt16) { foreach (ushort i in data.GetIndexData<ushort>()) w.Write(i); } else { foreach (uint i in data.GetIndexData<uint>()) w.Write(i); } }); Check(raw, saved.rawIndexBuffer, root);
            }
            var allIndices = new List<int>(); Need(saved.submeshes.Length == mesh.subMeshCount, "Submesh coverage changed.");
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var d = mesh.GetSubMesh(s); var expected = saved.submeshes[s]; int[] indices = mesh.GetIndices(s, true); allIndices.AddRange(indices);
                Need(expected.submesh == s && (int)d.topology == expected.topology && d.indexStart == expected.indexStart && d.indexCount == expected.indexCount && d.baseVertex == expected.baseVertex
                    && d.firstVertex == expected.firstVertex && d.vertexCount == expected.vertexCount && BoundsBytes(d.bounds).SequenceEqual(FloatBytes(expected.bounds)), "Actual submesh descriptor changed."); Check(IBytes(indices), expected.indices, root);
            }
            Check(IBytes(allIndices.ToArray()), saved.indices, root);
            using (var counts = mesh.GetBonesPerVertex()) { byte[] bytes = new byte[counts.Length]; for (int i = 0; i < bytes.Length; i++) bytes[i] = counts[i]; Check(bytes, saved.bonesPerVertex, root); }
            using (var weights = mesh.GetAllBoneWeights()) { Need(weights.Length == saved.boneWeightCount, "Bone weight coverage changed."); Check(Bytes(w => { foreach (var weight in weights) { w.Write(weight.boneIndex); w.Write(weight.weight); } }), saved.boneWeights, root); }
            Check(MatrixBytes(mesh.bindposes), saved.bindposes, root);
            Need(renderer.bones.Select(bone => bone == null ? "<null>" : AnimationUtility.CalculateTransformPath(bone, model.transform)).SequenceEqual(saved.bones)
                && (renderer.rootBone == null ? null : AnimationUtility.CalculateTransformPath(renderer.rootBone, model.transform)) == saved.rootBone
                && MatrixBytes(new[] { renderer.localToWorldMatrix }).SequenceEqual(FloatBytes(saved.rendererLocalToWorld))
                && MatrixBytes(new[] { model.transform.localToWorldMatrix }).SequenceEqual(FloatBytes(saved.modelLocalToWorld)), "Actual imported bone identities or mesh frame changed.");
            Need(saved.blendShapes.Length == mesh.blendShapeCount, "Blendshape coverage changed.");
            for (int s = 0; s < mesh.blendShapeCount; s++)
            {
                var shape = saved.blendShapes[s]; Need(mesh.GetBlendShapeName(s) == shape.name && mesh.GetBlendShapeFrameCount(s) == shape.frames.Length, "Blendshape identity changed.");
                foreach (var frame in shape.frames) { Need(RawBits(mesh.GetBlendShapeFrameWeight(s, frame.frame)) == RawBits(frame.weight), "Blendshape frame weight changed."); var p = new Vector3[mesh.vertexCount]; var n = new Vector3[mesh.vertexCount]; var t = new Vector3[mesh.vertexCount]; mesh.GetBlendShapeFrameVertices(s, frame.frame, p, n, t); Check(VBytes(p), frame.positions, root); Check(VBytes(n), frame.normals, root); Check(VBytes(t), frame.tangents, root); }
            }
        }

        static void VerifyCornerTransport(Verified verified, string root)
        {
            var input = verified.inputs; byte[] p = ReadPayload(input.sourcePositions), n = ReadPayload(input.sourceNormals), uv = ReadPayload(input.sourceUv0), packed = ReadPayload(input.sourcePacked);
            int[] sourceIndices = Ints(ReadPayload(input.sourceIndices));
            Need(sourceIndices.Length == input.triangleCount * 3 && input.sourcePositions.count == input.sourceVertexCount && input.sourceNormals.count == input.sourceVertexCount
                && input.sourceUv0.count == input.sourceVertexCount && input.sourcePacked.count == input.sourceVertexCount, "Incomplete native Cloth01 source arrays.");
            var sourceTriangles = new Dictionary<string, int>();
            for (int c = 0; c < sourceIndices.Length; c += 3) { string key = TriangleKey(SourcePosition(p, sourceIndices[c]), SourcePosition(p, sourceIndices[c + 1]), SourcePosition(p, sourceIndices[c + 2])); Need(!sourceTriangles.ContainsKey(key), "Native position-triangle key is ambiguous."); sourceTriangles.Add(key, c / 3); }
            int[] ai = VerifyMapping(verified.original, verified.a, root, sourceIndices, sourceTriangles, p, null, null, null, null, verified);
            verified.tangents = V4(ReadPayload(input.nativeTangents));
            Need(verified.tangents.Length == input.unityVertexCount && SamePayload(verified.b.nativeTangentsPerVertex, input.nativeTangents), "Incomplete native Cloth01 tangent sidecar.");
            int[] bi = VerifyMapping(verified.basis, verified.b, root, sourceIndices, sourceTriangles, p, n, uv, packed, verified.tangents, verified);
            int[] vertexSource = Ints(ReadPayload(input.vertexSourceIndices)); Need(vertexSource.Length == verified.basis.vertexCount, "Incomplete Cloth01 per-vertex source mapping.");
            var actualP = verified.basis.vertices; var actualN = verified.basis.normals; var actualUv = verified.basis.uv;
            for (int v = 0; v < vertexSource.Length; v++) { CheckSourceCorner(vertexSource[v], actualP[v], actualN[v], actualUv[v], p, n, uv, verified); Need(SameBits(EndfieldOriginalTangents.DecodeNative(U32(packed, vertexSource[v])), verified.tangents[v]), "Per-vertex native decode disagrees with source sidecar."); }
            Need(verified.a.bones.SequenceEqual(verified.b.bones) && verified.a.rootBone == verified.b.rootBone && MatrixBytes(verified.original.bindposes).SequenceEqual(MatrixBytes(verified.basis.bindposes))
                && verified.original.blendShapeCount == 0 && verified.basis.blendShapeCount == 0, "Actual A/B bone order, bindposes or approved zero-blendshape identity changed.");
            string[] ak = WeightKeys(verified.original, verified.a.bones), bk = WeightKeys(verified.basis, verified.b.bones);
            for (int c = 0; c < ai.Length; c++) Need(ak[ai[c]] == bk[bi[c]], "Actual A/B skin influences differ at a source-identified corner.");
        }

        static int[] VerifyMapping(Mesh mesh, MeshRecord saved, string root, int[] sourceIndices, Dictionary<string, int> sourceTriangles,
            byte[] sourceP, byte[] sourceN, byte[] sourceUv, byte[] packed, Vector4[] expected, Verified verified)
        {
            int[] indices = mesh.GetIndices(0, true); Need(mesh.subMeshCount == 1 && mesh.GetTopology(0) == MeshTopology.Triangles && indices.Length == sourceIndices.Length, "Approved Cloth01 triangle coverage changed.");
            int[] corners = Ints(ReadPayload(saved.cornerSourceIndices, root)), inverse = Ints(ReadPayload(saved.sourceCornerToVertex, root));
            Need(corners.Length == indices.Length && inverse.Length == sourceIndices.Length, "Incomplete Cloth01 source corner mappings.");
            var positions = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv; var visited = new bool[sourceIndices.Length / 3]; var referenced = new bool[mesh.vertexCount]; var words = new uint[mesh.vertexCount];
            for (int c = 0; c < indices.Length; c += 3)
            {
                Need(sourceTriangles.TryGetValue(TriangleKey(positions[indices[c]], positions[indices[c + 1]], positions[indices[c + 2]]), out int triangle) && !visited[triangle], "Actual Cloth01 geometry no longer maps one-to-one to native triangles.");
                visited[triangle] = true; int shift = -1, count = 0;
                for (int r = 0; r < 3; r++) if (Enumerable.Range(0, 3).All(j => Exact(positions[indices[c + j]], SourcePosition(sourceP, sourceIndices[triangle * 3 + (j + r) % 3])))) { shift = r; count++; }
                Need(count == 1, "Actual Cloth01 cyclic corner alignment is ambiguous.");
                for (int j = 0; j < 3; j++)
                {
                    int sc = triangle * 3 + (j + shift) % 3, sv = sourceIndices[sc], v = indices[c + j];
                    Need(corners[c + j] == sv && inverse[sc] == v, "Cloth01 sidecar does not reproduce independent exact geometric corner mapping.");
                    if (expected != null) { CheckSourceCorner(sv, positions[v], normals[v], uv[v], sourceP, sourceN, sourceUv, verified); uint word = U32(packed, sv); Need(!referenced[v] || words[v] == word, "No-weld Cloth01 imported vertex has more than one native packed basis."); words[v] = word; Need(SameBits(EndfieldOriginalTangents.DecodeNative(word), expected[v]), "Cloth01 source-corner decode disagrees with target tangent bits."); }
                    referenced[v] = true;
                }
            }
            Need(visited.All(v => v) && referenced.All(v => v), "Cloth01 source triangle or imported vertex coverage is incomplete."); return inverse;
        }

        static void CheckSourceCorner(int source, Vector3 p, Vector3 n, Vector2 uv, byte[] positions, byte[] normals, byte[] uvs, Verified verified)
        {
            Need(source >= 0 && source < verified.inputs.sourceVertexCount && Exact(p, SourcePosition(positions, source)) && uv.x == F32(uvs, source * 2) && uv.y == F32(uvs, source * 2 + 1), "Cloth01 actual P/UV is not its exact native source corner.");
            double x = -F32(normals, source * 3), y = F32(normals, source * 3 + 2), z = F32(normals, source * 3 + 1), a = n.x, b = n.y, c = n.z; Normalize(ref x, ref y, ref z); Normalize(ref a, ref b, ref c);
            double error = Math.Max(Math.Abs(x - a), Math.Max(Math.Abs(y - b), Math.Abs(z - c))); verified.maximumNormalError = Math.Max(verified.maximumNormalError, error); Need(error <= NormalBound, "Cloth01 no-weld normal differs from native source corner.");
        }
        static void VerifySkeleton(SkinnedMeshRenderer renderer, Transform actor, Verified verified)
        {
            string relative = AnimationUtility.CalculateTransformPath(verified.originalRenderer.transform, verified.originalModel.transform);
            Need(renderer.name == Target && AnimationUtility.CalculateTransformPath(renderer.transform, actor) == relative && renderer.bones.Length == verified.b.bones.Length
                && renderer.bones.Select(b => b == null ? "<null>" : AnimationUtility.CalculateTransformPath(b, actor)).SequenceEqual(verified.b.bones)
                && renderer.bones.Where((bone, i) => actor.Find(verified.b.bones[i]) != bone).Count() == 0
                && renderer.rootBone != null && AnimationUtility.CalculateTransformPath(renderer.rootBone, actor) == verified.b.rootBone && actor.Find(verified.b.rootBone) == renderer.rootBone,
                "Current Cloth01 renderer does not retain original-compatible ordered bone paths/rootBone.");
        }
        static string[] WeightKeys(Mesh mesh, string[] bones)
        {
            var result = new string[mesh.vertexCount];
            using (var counts = mesh.GetBonesPerVertex()) using (var weights = mesh.GetAllBoneWeights())
            {
                Need(counts.Length == mesh.vertexCount, "Incomplete skin counts."); int at = 0;
                for (int v = 0; v < result.Length; v++) { var items = new List<string>(); for (int i = 0; i < counts[v]; i++) { Need(at < weights.Length, "Truncated skin influences."); var w = weights[at++]; Need(w.boneIndex >= 0 && w.boneIndex < bones.Length && !float.IsNaN(w.weight) && !float.IsInfinity(w.weight), "Invalid skin influence."); items.Add(bones[w.boneIndex] + "=" + RawBits(w.weight)); } items.Sort(StringComparer.Ordinal); result[v] = string.Join(";", items); } Need(at == weights.Length, "Trailing unbound skin influences.");
            }
            return result;
        }

        static string ImmutableHash(Mesh mesh)
        {
            return Hash(Bytes(w =>
            {
                w.Write(mesh.vertexCount); w.Write(mesh.vertexBufferCount); w.Write((int)mesh.indexFormat); w.Write(BoundsBytes(mesh.bounds));
                using (var array = Mesh.AcquireReadOnlyMeshData(mesh))
                {
                    var data = array[0];
                    foreach (var a in mesh.GetVertexAttributes()) { w.Write((int)a.attribute); w.Write((int)a.format); w.Write(a.dimension); w.Write(a.stream); int stride = mesh.GetVertexBufferStride(a.stream), offset = mesh.GetVertexAttributeOffset(a.attribute); w.Write(stride); w.Write(offset); if (a.attribute == VertexAttribute.Tangent) continue; var bytes = data.GetVertexData<byte>(a.stream); int size = a.dimension * FormatBytes(a.format); for (int v = 0; v < mesh.vertexCount; v++) for (int b = 0; b < size; b++) w.Write(bytes[v * stride + offset + b]); }
                    if (mesh.indexFormat == IndexFormat.UInt16) { foreach (ushort i in data.GetIndexData<ushort>()) w.Write(i); } else { foreach (uint i in data.GetIndexData<uint>()) w.Write(i); }
                }
                w.Write(mesh.subMeshCount); for (int s = 0; s < mesh.subMeshCount; s++) { var d = mesh.GetSubMesh(s); w.Write(d.indexStart); w.Write(d.indexCount); w.Write((int)d.topology); w.Write(d.baseVertex); w.Write(d.firstVertex); w.Write(d.vertexCount); w.Write(BoundsBytes(d.bounds)); }
                using (var counts = mesh.GetBonesPerVertex()) { w.Write(counts.Length); foreach (byte c in counts) w.Write(c); }
                using (var weights = mesh.GetAllBoneWeights()) { w.Write(weights.Length); foreach (var weight in weights) { w.Write(weight.boneIndex); w.Write(weight.weight); } }
                w.Write(mesh.bindposes.Length); w.Write(MatrixBytes(mesh.bindposes)); w.Write(mesh.blendShapeCount);
                for (int s = 0; s < mesh.blendShapeCount; s++) { w.Write(mesh.GetBlendShapeName(s)); w.Write(mesh.GetBlendShapeFrameCount(s)); for (int f = 0; f < mesh.GetBlendShapeFrameCount(s); f++) { w.Write(mesh.GetBlendShapeFrameWeight(s, f)); var p = new Vector3[mesh.vertexCount]; var n = new Vector3[mesh.vertexCount]; var t = new Vector3[mesh.vertexCount]; mesh.GetBlendShapeFrameVertices(s, f, p, n, t); w.Write(VBytes(p)); w.Write(VBytes(n)); w.Write(VBytes(t)); } }
            }));
        }
        static int FormatBytes(VertexAttributeFormat f) { switch (f) { case VertexAttributeFormat.Float32: case VertexAttributeFormat.UInt32: case VertexAttributeFormat.SInt32: return 4; case VertexAttributeFormat.Float16: case VertexAttributeFormat.UNorm16: case VertexAttributeFormat.SNorm16: case VertexAttributeFormat.UInt16: case VertexAttributeFormat.SInt16: return 2; case VertexAttributeFormat.UNorm8: case VertexAttributeFormat.SNorm8: case VertexAttributeFormat.UInt8: case VertexAttributeFormat.SInt8: return 1; default: throw new InvalidDataException("Unsupported vertex format."); } }
        static bool SamePayload(Payload a, Payload b) => a != null && b != null && a.sha256 == b.sha256 && a.count == b.count && a.components == b.components;
        static void Check(byte[] actual, Payload expected, string root) { Need(actual.SequenceEqual(ReadPayload(expected, root)), "Actual Cloth01 buffer differs from pinned probe evidence: " + expected?.path); }
        static byte[] ReadPayload(Payload p, string root = null) { Need(p != null && p.count > 0 && p.components > 0, "Incomplete Cloth01 payload descriptor."); string path = root == null || Path.IsPathRooted(p.path) ? p.path : Path.Combine(root, p.path); byte[] b = File.ReadAllBytes(path); Need(b.LongLength == p.bytes && Hash(b) == p.sha256, "Cloth01 payload length/SHA changed: " + path); return b; }
        static void Verify(Proof p) { Need(p != null && File.Exists(p.path) && new FileInfo(p.path).Length == p.bytes && Hash(File.ReadAllBytes(p.path)) == p.sha256, "Cloth01 proof missing/resized/changed: " + p?.path); }
        static Vector3 SourcePosition(byte[] p, int v) { Need(v >= 0 && (long)(v + 1) * 12 <= p.Length, "Native position index out of range."); return new Vector3(-F32(p, v * 3), F32(p, v * 3 + 2), F32(p, v * 3 + 1)); }
        static string PositionKey(Vector3 p) { Need(!float.IsNaN(p.x) && !float.IsInfinity(p.x) && !float.IsNaN(p.y) && !float.IsInfinity(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.z), "Nonfinite mesh position."); return RawBits(p.x == 0 ? 0 : p.x) + RawBits(p.y == 0 ? 0 : p.y) + RawBits(p.z == 0 ? 0 : p.z); }
        static string TriangleKey(Vector3 a, Vector3 b, Vector3 c) { string x = PositionKey(a), y = PositionKey(b), z = PositionKey(c); return new[] { x + y + z, y + z + x, z + x + y }.OrderBy(s => s, StringComparer.Ordinal).First(); }
        static bool Exact(Vector3 a, Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;
        static bool SameBits(Vector4 a, Vector4 b) => VBytes(new[] { a }).SequenceEqual(VBytes(new[] { b }));
        static void Normalize(ref double x, ref double y, ref double z) { double length = Math.Sqrt(x * x + y * y + z * z); Need(length > 0 && !double.IsNaN(length) && !double.IsInfinity(length), "Nonfinite/degenerate native basis."); x /= length; y /= length; z /= length; }
        static float F32(byte[] a, int scalar) => BitConverter.ToSingle(a, scalar * 4);
        static uint U32(byte[] a, int scalar) { Need(scalar >= 0 && (long)(scalar + 1) * 4 <= a.Length, "Packed native source index out of range."); return BitConverter.ToUInt32(a, scalar * 4); }
        static string RawBits(float v) => BitConverter.ToUInt32(BitConverter.GetBytes(v), 0).ToString("X8");
        static int[] Ints(byte[] b) { Need(b.Length % 4 == 0, "Unaligned int payload."); var a = new int[b.Length / 4]; Buffer.BlockCopy(b, 0, a, 0, b.Length); return a; }
        static Vector4[] V4(byte[] b) { Need(b.Length % 16 == 0, "Unaligned tangent payload."); var a = new Vector4[b.Length / 16]; for (int i = 0; i < a.Length; i++) a[i] = new Vector4(F32(b, i * 4), F32(b, i * 4 + 1), F32(b, i * 4 + 2), F32(b, i * 4 + 3)); return a; }
        static byte[] VBytes(Vector2[] a) => Bytes(w => { foreach (var v in a) { w.Write(v.x); w.Write(v.y); } });
        static byte[] VBytes(Vector3[] a) => Bytes(w => { foreach (var v in a) { w.Write(v.x); w.Write(v.y); w.Write(v.z); } });
        static byte[] VBytes(Vector4[] a) => Bytes(w => { foreach (var v in a) { w.Write(v.x); w.Write(v.y); w.Write(v.z); w.Write(v.w); } });
        static byte[] IBytes(int[] a) => Bytes(w => { foreach (int v in a) w.Write(v); });
        static byte[] FloatBytes(float[] a) => Bytes(w => { foreach (float v in a) w.Write(v); });
        static byte[] MatrixBytes(Matrix4x4[] a) => Bytes(w => { foreach (var m in a) for (int i = 0; i < 16; i++) w.Write(m[i]); });
        static byte[] BoundsBytes(Bounds b) => FloatBytes(new[] { b.center.x, b.center.y, b.center.z, b.extents.x, b.extents.y, b.extents.z });
        static byte[] Bytes(Action<BinaryWriter> write) { using (var m = new MemoryStream()) { using (var w = new BinaryWriter(m, Encoding.UTF8, true)) write(w); return m.ToArray(); } }
        static string Hash(byte[] b) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(b)).Replace("-", ""); }
        static T Read<T>(string path) => JsonUtility.FromJson<T>(File.ReadAllText(path));
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        static void WriteReport(string results, Report report) { Directory.CreateDirectory(results); File.WriteAllText(Path.Combine(results, "original-cloth01-tangents-import.json"), JsonUtility.ToJson(report, true)); }
    }
}
