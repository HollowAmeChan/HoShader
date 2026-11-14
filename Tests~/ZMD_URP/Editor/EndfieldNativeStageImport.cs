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
    /// <summary>Original CharInfo geometry only. No stage material, draw-state or image acceptance.</summary>
    public static class EndfieldNativeStageImport
    {
        const string DtoSha = "2FFD11880827A4436585397BA8B1DD31A6715D095CDB839241A23BD13E10D4C6";
        const string ManifestSha = "A18AA92B7E1BA2CC54BD39BE698ED0BCA5697684B961AF03A556C278F7ABC22C";
        const string SourceSha = "80EDAF543EE2754E47566283DF1F8332695C2A6889FF9271D065B3CB7D27A6FE";
        const string MetadataSha = "37017C3052121ADF231C3E78C8779458DDC9C6437511AC76F1D56E1D9C2C9854";
        const string AssetRoot = "Assets/EndfieldPreview/NativeStage061736";
        const string PrefabName = "CharInfoChar_SourceAbsolute061736";
        const double MatrixBound = 1e-4;
        static readonly string[] Names = { "GeoSphere001", "CharFloorEffect", "ShadowPlane", "SphereOutside" };
        static readonly int[] Events = { 53, 54, 86, 87, 105 };

#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Freeze { public string schema, status, entryPoint; public int meshCount, drawCount; public bool hashReadbackValidated; public FileId[] files; }
        [Serializable] sealed class V3 { public float X, Y, Z; public Vector3 Value => new Vector3(X, Y, Z); }
        [Serializable] sealed class Q4 { public float X, Y, Z, W; public Quaternion Value => new Quaternion(X, Y, Z, W); }
        [Serializable] sealed class Trs { public V3 position, scale; public Q4 rotation; }
        [Serializable] sealed class Node { public string name; public Trs localTRS; }
        [Serializable] sealed class Hierarchy { public float[] rootTranslationFromLua; public Trs meshParent; public Node[] nodes; }
        [Serializable] sealed class Geometry
        {
            public int vertexCount, indexCount; public bool exactPositionFloat32InOriginalOrder, exactIndexOrder;
            public string sourceMesh, sourceMeshSha256, livePositionBytesSha256, originalPositionBytesSha256;
        }
        [Serializable] sealed class PerDraw { public string first256, first256Sha256; public float[] objectToWorldColumnMajorFloat32; public bool sourceTRSWithin1eMinus4; }
        [Serializable] sealed class Draw { public int @event; public string node; public Geometry originalGeometryIdentity; public PerDraw perDraw; }
        [Serializable] sealed class Dto { public string schema, status, sourceDTO, sourceDTOSHA256; public Hierarchy stageHierarchy; public Draw[] draws; }
        [Serializable] sealed class Aabb { public V3 m_Center, m_Extent; }
        [Serializable] sealed class Submesh
        {
            public int firstByte, indexCount, topology, triangleCount, baseVertex, firstVertex, vertexCount; public Aabb localAABB;
        }
        [Serializable] sealed class MeshJson
        {
            public int m_VertexCount; public float[] positions, normals, tangents, colors, uv0, uv1, uv2, uv3;
            public int[] indices; public Submesh[] submeshes;
        }
        [Serializable] sealed class MeshMetadata
        {
            public string name, rawIndexSha256; public FileId meshJson; public int indexFormat; public Aabb localAABB;
            public long exactObjectBytesConsumed, originalObjectBytes;
        }
        [Serializable] sealed class Metadata
        {
            public string schema; public FileId sourceDto, decoderLibrary, sourceProbe; public FileId[] sourceFiles, proofFiles; public MeshMetadata[] meshes;
        }
#pragma warning restore CS0649
        [Serializable] sealed class AttributeResult
        {
            public string name, expectedSha256, actualSha256; public int components, values, dimension; public bool exactFloat32, present;
        }
        [Serializable] sealed class MeshResult
        {
            public string node, asset, copiedSource, sourceSha256, sourcePositionSha256, actualPositionSha256, indicesSha256;
            public int vertexCount, indexCount, submeshCount, sourceIndexFormat, actualIndexFormat;
            public bool exactIndices, exactSubmeshes, exactBounds, exactLocalTrs, rendererDisabled, noMaterials, castShadowsDisabled;
            public List<AttributeResult> attributes = new List<AttributeResult>();
        }
        [Serializable] sealed class DrawResult { public int @event; public string node; public double maximumObjectToWorldError; public bool withinFixedMatrixBound; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-stage-geometry-import-v1", action, output, assetRoot = AssetRoot, prefab;
            public string dto, dtoSha256, manifest, manifestSha256, metadata, metadataSha256, error, unity;
            public string boundary = "Four source mesh semantic arrays, original index format/submeshes/bounds and source absolute hierarchy only. Renderers are disabled, unshadowed and contain no materials. No material, native vertex-packing, shadow/AO producer, live texture payload, render state or image parity acceptance. No current preview scene or existing material is changed.";
            public bool passed, sourceFilesUnchanged, existingPreviewFilesUnchanged, exactRootTrs, exactParentTrs, savedPrefabReadback, rollbackSucceeded;
            public double fixedMatrixComparisonBound = MatrixBound;
            public int sourceFilesVerified, existingPreviewFilesVerified; public List<MeshResult> meshes = new List<MeshResult>(); public List<DrawResult> draws = new List<DrawResult>();
        }
        sealed class Input
        {
            public Dto dto; public Metadata metadata; public Dictionary<string, string> hashes;
            public Dictionary<string, MeshJson> meshes; public Dictionary<string, Geometry> geometry;
        }

        /// <summary>Requires a fresh fixed asset directory and fresh external result directory.</summary>
        public static void Run() => Execute(true);

        /// <summary>Reads existing saved assets/prefab only; does not create, import, edit or save them.</summary>
        public static void CheckSaved() => Execute(false);

        static void Execute(bool create)
        {
            var report = new Report { action = create ? "ImportOriginalGeometry" : "CheckSavedOriginalGeometry", unity = Application.unityVersion };
            GameObject root = null, saved = null; bool createdFolder = false, ownedOutput = false;
            var unownedMeshes = new List<Mesh>();
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                report.output = RequiredPath(args, "-endfieldNativeStageResults");
                Need(!Directory.Exists(report.output) && !File.Exists(report.output), "A fresh result directory is required.");
                Need(!Inside(report.output, Path.GetFullPath("Assets")) && !Inside(report.output, Path.GetFullPath("Packages")), "Results must stay outside Unity Assets and Packages.");
                Directory.CreateDirectory(report.output); ownedOutput = true;
                report.dto = RequiredPath(args, "-endfieldNativeStageDto"); report.manifest = RequiredPath(args, "-endfieldNativeStageManifest");
                report.metadata = RequiredPath(args, "-endfieldNativeStageMetadata");
                report.prefab = AssetRoot + "/" + PrefabName + ".prefab";
                Need(BitConverter.IsLittleEndian, "Little-endian original float32/index payloads are required.");
                var input = Load(report);
                Need(Path.GetFullPath(Application.dataPath).Replace('\\', '/').EndsWith("/Tests~/ZMD_URP/UnityProject/Assets", StringComparison.OrdinalIgnoreCase), "Use only the isolated ZMD_URP UnityProject.");
                var previewHashes = Directory.EnumerateFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories)
                    .Where(p => !Inside(p, AssetRoot)).ToDictionary(Path.GetFullPath, Hash, StringComparer.OrdinalIgnoreCase);
                report.existingPreviewFilesVerified = previewHashes.Count;
                if (create)
                {
                    Need(!Directory.Exists(AssetRoot) && !File.Exists(AssetRoot + ".meta") && !AssetDatabase.IsValidFolder(AssetRoot), "Refusing to overwrite any existing native-stage assets.");
                    Need(AssetDatabase.IsValidFolder("Assets/EndfieldPreview"), "The isolated EndfieldPreview parent directory must already exist.");
                    // All frozen inputs are verified before persistent assets are created.
                    root = new GameObject(PrefabName); ApplyRoot(root.transform, input.dto.stageHierarchy);
                    var parent = new GameObject("Mesh"); parent.transform.SetParent(root.transform, false); Apply(parent.transform, input.dto.stageHierarchy.meshParent);
                    foreach (var node in input.dto.stageHierarchy.nodes)
                    {
                        var go = new GameObject(node.name); go.transform.SetParent(parent.transform, false); Apply(go.transform, node.localTRS);
                        Mesh mesh = BuildMesh(node.name, input.meshes[node.name], input.metadata.meshes.Single(m => m.name == node.name)); unownedMeshes.Add(mesh);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var renderer = go.AddComponent<MeshRenderer>(); renderer.enabled = false; renderer.sharedMaterials = Array.Empty<Material>();
                        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                        renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    }
                    Validate(root, input, report, false);
                    Need(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/EndfieldPreview", "NativeStage061736")), "Could not create isolated stage directory."); createdFolder = true;
                    Need(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(AssetRoot, "Meshes")) && !string.IsNullOrEmpty(AssetDatabase.CreateFolder(AssetRoot, "SourceMeshJson")), "Could not create isolated geometry directories.");
                    foreach (var node in input.dto.stageHierarchy.nodes)
                    {
                        var geometry = input.geometry[node.name]; string copy = AssetRoot + "/SourceMeshJson/" + node.name + ".mesh.json";
                        File.Copy(geometry.sourceMesh, copy, false); Need(Hash(copy) == geometry.sourceMeshSha256, "Source JSON copy changed.");
                        Mesh mesh = root.transform.Find("Mesh/" + node.name).GetComponent<MeshFilter>().sharedMesh;
                        AssetDatabase.CreateAsset(mesh, AssetRoot + "/Meshes/" + node.name + ".asset"); unownedMeshes.Remove(mesh);
                    }
                    AssetDatabase.SaveAssets();
                    saved = PrefabUtility.SaveAsPrefabAsset(root, report.prefab, out bool success); Need(success && saved != null, "Could not save independent original-stage prefab.");
                    AssetDatabase.SaveAssets(); Object.DestroyImmediate(root); root = null;
                    AssetDatabase.ImportAsset(report.prefab, ImportAssetOptions.ForceSynchronousImport);
                    saved = AssetDatabase.LoadAssetAtPath<GameObject>(report.prefab);
                }
                else saved = AssetDatabase.LoadAssetAtPath<GameObject>(report.prefab);
                Need(saved != null && PrefabUtility.GetPrefabAssetType(saved) == PrefabAssetType.Regular && AssetDatabase.GetAssetPath(saved) == report.prefab, "Expected an independent regular saved stage prefab.");
                report.meshes.Clear(); report.draws.Clear(); Validate(saved, input, report, true); report.savedPrefabReadback = true;
                report.sourceFilesUnchanged = input.hashes.All(p => File.Exists(p.Key) && Hash(p.Key) == p.Value);
                Need(report.sourceFilesUnchanged, "A frozen source/evidence file changed.");
                report.existingPreviewFilesUnchanged = previewHashes.All(p => File.Exists(p.Key) && Hash(p.Key) == p.Value);
                Need(report.existingPreviewFilesUnchanged, "An existing preview file outside the independent stage directory changed.");
                report.passed = true;
            }
            catch (Exception error)
            {
                report.error = error.ToString(); Debug.LogException(error);
                if (create && createdFolder)
                {
                    try { Need(AssetDatabase.DeleteAsset(AssetRoot), "Could not remove only this import's new asset directory."); report.rollbackSucceeded = !Directory.Exists(AssetRoot) && !File.Exists(AssetRoot + ".meta"); }
                    catch (Exception cleanup) { report.error += "\nRollback: " + cleanup; }
                }
            }
            finally
            {
                if (root != null) Object.DestroyImmediate(root);
                foreach (var mesh in unownedMeshes) if (mesh != null && !AssetDatabase.Contains(mesh)) Object.DestroyImmediate(mesh);
                if (ownedOutput) File.WriteAllText(Path.Combine(report.output, "native-stage-geometry.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static Input Load(Report report)
        {
            report.dtoSha256 = Hash(report.dto); report.manifestSha256 = Hash(report.manifest); report.metadataSha256 = Hash(report.metadata);
            Need(report.dtoSha256 == DtoSha && report.manifestSha256 == ManifestSha && report.metadataSha256 == MetadataSha, "Frozen stage DTO/manifest/metadata identity changed.");
            var freeze = Read<Freeze>(report.manifest); var dto = Read<Dto>(report.dto); var metadata = Read<Metadata>(report.metadata);
            Need(freeze.schema == "endfield-stage-handoff-freeze-v1" && freeze.status == "PASS_EVIDENCE_FROZEN" && freeze.hashReadbackValidated
                && freeze.meshCount == 4 && freeze.drawCount == 5 && freeze.files?.Length == 50 && Path.GetFullPath(freeze.entryPoint) == report.dto, "Unexpected frozen stage handoff.");
            var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in freeze.files)
            {
                Need(file != null && file.bytes > 0 && File.Exists(file.path) && new FileInfo(file.path).Length == file.bytes && Hash(file.path) == file.sha256, "Frozen stage file mismatch: " + file?.path);
                Need(!hashes.ContainsKey(Path.GetFullPath(file.path)), "Duplicate frozen stage path."); hashes.Add(Path.GetFullPath(file.path), file.sha256);
            }
            foreach (string path in new[] { report.dto, report.manifest, report.metadata }) hashes[Path.GetFullPath(path)] = Hash(path);
            Need(dto.schema == "endfield-original-charinfo-stage-consumer-v1" && dto.status == "PASS_EVIDENCE_ONLY" && dto.sourceDTOSHA256 == SourceSha
                && Hash(dto.sourceDTO) == SourceSha && hashes.TryGetValue(Path.GetFullPath(dto.sourceDTO), out string source) && source == SourceSha, "Unexpected original source DTO identity.");
            Need(dto.stageHierarchy?.nodes?.Length == 4 && dto.stageHierarchy.nodes.Select(x => x.name).OrderBy(x => x).SequenceEqual(Names.OrderBy(x => x))
                && dto.stageHierarchy.rootTranslationFromLua?.Length == 3 && Exact(FloatBytes(dto.stageHierarchy.rootTranslationFromLua), FloatBytes(new[] { -300f, 300f, -300f }))
                && dto.draws?.Length == 5 && dto.draws.Select(x => x.@event).SequenceEqual(Events), "Unexpected original stage hierarchy/draw inventory.");
            Need(metadata.schema == "endfield-stage-native-mesh-metadata-v1" && metadata.sourceDto != null && metadata.sourceDto.sha256 == SourceSha
                && Path.GetFullPath(metadata.sourceDto.path) == Path.GetFullPath(dto.sourceDTO) && metadata.meshes?.Length == 4
                && metadata.meshes.Select(x => x.name).OrderBy(x => x).SequenceEqual(Names.OrderBy(x => x)) && metadata.sourceFiles?.Length == 3 && metadata.proofFiles?.Length == 8,
                "Original native mesh metadata inventory changed.");
            foreach (var file in metadata.sourceFiles.Concat(metadata.proofFiles).Concat(new[] { metadata.decoderLibrary, metadata.sourceProbe }))
            {
                Need(file != null && file.bytes > 0 && File.Exists(file.path) && new FileInfo(file.path).Length == file.bytes && Hash(file.path) == file.sha256, "Original native metadata source/proof mismatch: " + file?.path);
                string path = Path.GetFullPath(file.path);
                Need(!hashes.TryGetValue(path, out string previous) || previous == file.sha256, "Conflicting original metadata file identities."); hashes[path] = file.sha256;
            }
            var input = new Input { dto = dto, metadata = metadata, hashes = hashes, meshes = new Dictionary<string, MeshJson>(), geometry = new Dictionary<string, Geometry>() };
            foreach (string name in Names)
            {
                var observations = dto.draws.Where(d => d.node == name).ToArray(); Need(observations.Length == (name == "CharFloorEffect" ? 2 : 1), "Unexpected original mesh/draw association.");
                Geometry geometry = observations[0].originalGeometryIdentity; MeshMetadata meta = metadata.meshes.Single(x => x.name == name);
                Need(geometry != null && geometry.exactIndexOrder && geometry.exactPositionFloat32InOriginalOrder
                    && geometry.livePositionBytesSha256 == geometry.originalPositionBytesSha256
                    && observations.All(x => x.originalGeometryIdentity.sourceMesh == geometry.sourceMesh && x.originalGeometryIdentity.sourceMeshSha256 == geometry.sourceMeshSha256)
                    && Hash(geometry.sourceMesh) == geometry.sourceMeshSha256 && hashes.TryGetValue(Path.GetFullPath(geometry.sourceMesh), out string meshSha) && meshSha == geometry.sourceMeshSha256
                    && meta.meshJson != null && Path.GetFullPath(meta.meshJson.path) == Path.GetFullPath(geometry.sourceMesh) && meta.meshJson.sha256 == geometry.sourceMeshSha256,
                    "Original source/captured mesh identity mismatch: " + name);
                MeshJson mesh = Read<MeshJson>(geometry.sourceMesh); CheckInput(mesh, meta, geometry, name); input.meshes.Add(name, mesh); input.geometry.Add(name, geometry);
                foreach (var draw in observations)
                {
                    Need(draw.perDraw != null && draw.perDraw.sourceTRSWithin1eMinus4 && draw.perDraw.objectToWorldColumnMajorFloat32?.Length == 16
                        && Hash(draw.perDraw.first256) == draw.perDraw.first256Sha256,
                        "Captured object matrix proof mismatch.");
                    // These five CB slices are pinned by the immutable DTO, rather than
                    // listed separately in the earlier 50-file handoff. Preserve both authorities.
                    string matrixPath = Path.GetFullPath(draw.perDraw.first256);
                    Need(!hashes.TryGetValue(matrixPath, out string perDrawSha) || perDrawSha == draw.perDraw.first256Sha256,
                        "Conflicting captured object matrix identities.");
                    hashes[matrixPath] = draw.perDraw.first256Sha256;
                    byte[] raw = File.ReadAllBytes(draw.perDraw.first256); Need(raw.Length == 256 && FloatBytes(draw.perDraw.objectToWorldColumnMajorFloat32).SequenceEqual(raw.Take(64)), "Captured object matrix text/bytes differ.");
                }
            }
            report.sourceFilesVerified = hashes.Count; return input;
        }

        static void CheckInput(MeshJson mesh, MeshMetadata meta, Geometry geometry, string name)
        {
            Need(mesh != null && mesh.m_VertexCount == geometry.vertexCount && mesh.indices?.Length == geometry.indexCount && mesh.m_VertexCount > 0
                && mesh.submeshes?.Length == 1 && meta.localAABB != null && (meta.indexFormat == 0 || meta.indexFormat == 1)
                && meta.exactObjectBytesConsumed > 0 && meta.exactObjectBytesConsumed == meta.originalObjectBytes, "Unsupported original mesh inventory or incomplete source-object consumption: " + name);
            Need(mesh.positions?.Length == mesh.m_VertexCount * 3 && mesh.normals?.Length == mesh.m_VertexCount * 3 && Hash(FloatBytes(mesh.positions)) == geometry.originalPositionBytesSha256, "Original position/normal array or float32 bits changed: " + name);
            CheckArray(mesh.positions, 3, mesh.m_VertexCount, false); CheckArray(mesh.normals, 3, mesh.m_VertexCount, false); CheckArray(mesh.tangents, 4, mesh.m_VertexCount, true); CheckArray(mesh.colors, 4, mesh.m_VertexCount, true);
            foreach (float[] uv in new[] { mesh.uv0, mesh.uv1, mesh.uv2, mesh.uv3 }) CheckArray(uv, 2, mesh.m_VertexCount, true);
            Need(mesh.indices.All(i => i >= 0 && (meta.indexFormat != 0 || i <= ushort.MaxValue)), "Source index value does not fit its native index format.");
            Need(Hash(Bytes(w => { foreach (int index in mesh.indices) { if (meta.indexFormat == 0) w.Write(checked((ushort)index)); else w.Write(index); } })) == meta.rawIndexSha256,
                "Exported index width/values/order differ from the original native raw index-buffer proof.");
            foreach (var sub in mesh.submeshes)
            {
                int size = meta.indexFormat == 0 ? 2 : 4;
                Need(sub.topology == 0 && sub.firstByte >= 0 && sub.firstByte % size == 0 && sub.indexCount > 0 && sub.indexCount % 3 == 0
                    && sub.firstByte / size + sub.indexCount <= mesh.indices.Length && sub.baseVertex >= 0 && sub.firstVertex >= 0 && sub.vertexCount > 0
                    && sub.firstVertex + sub.vertexCount <= mesh.m_VertexCount && sub.localAABB != null, "Unsupported or invalid original submesh metadata.");
                Need(mesh.indices.Skip(sub.firstByte / size).Take(sub.indexCount).All(i => i + sub.baseVertex >= sub.firstVertex && i + sub.baseVertex < sub.firstVertex + sub.vertexCount), "Original submesh index range changed.");
                CheckBounds(sub.localAABB);
            }
            CheckBounds(meta.localAABB);
        }

        static Mesh BuildMesh(string name, MeshJson src, MeshMetadata meta)
        {
            var mesh = new Mesh { name = name, indexFormat = meta.indexFormat == 0 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            try
            {
                mesh.SetVertices(Vectors3(src.positions)); mesh.SetNormals(Vectors3(src.normals));
                if (src.tangents != null && src.tangents.Length != 0) mesh.SetTangents(Vectors4(src.tangents));
                if (src.colors != null && src.colors.Length != 0) mesh.SetColors(Colors(src.colors));
                float[][] uvs = { src.uv0, src.uv1, src.uv2, src.uv3 };
                for (int channel = 0; channel < uvs.Length; channel++) if (uvs[channel] != null && uvs[channel].Length != 0) mesh.SetUVs(channel, Vectors2(uvs[channel]));
                mesh.SetIndexBufferParams(src.indices.Length, mesh.indexFormat);
                if (meta.indexFormat == 0) mesh.SetIndexBufferData(src.indices.Select(x => checked((ushort)x)).ToArray(), 0, 0, src.indices.Length, MeshUpdateFlags.DontRecalculateBounds);
                else mesh.SetIndexBufferData(src.indices, 0, 0, src.indices.Length, MeshUpdateFlags.DontRecalculateBounds);
                mesh.subMeshCount = src.submeshes.Length;
                for (int i = 0; i < src.submeshes.Length; i++)
                {
                    var s = src.submeshes[i]; var descriptor = new SubMeshDescriptor(s.firstByte / (meta.indexFormat == 0 ? 2 : 4), s.indexCount, MeshTopology.Triangles) {
                        baseVertex = s.baseVertex, firstVertex = s.firstVertex, vertexCount = s.vertexCount, bounds = Bounds(s.localAABB) };
                    mesh.SetSubMesh(i, descriptor, MeshUpdateFlags.DontRecalculateBounds);
                }
                mesh.bounds = Bounds(meta.localAABB); return mesh;
            }
            catch { Object.DestroyImmediate(mesh); throw; }
        }

        static void Validate(GameObject root, Input input, Report report, bool persistent)
        {
            Need(root.name == PrefabName && root.transform.childCount == 1 && root.transform.GetChild(0).name == "Mesh", "Unexpected stage prefab root/hierarchy.");
            var parent = root.transform.GetChild(0); Need(parent.childCount == 4 && root.GetComponentsInChildren<Transform>(true).Length == 6, "Stage prefab has additional/missing transforms.");
            Need(root.GetComponents<Component>().Length == 1 && parent.GetComponents<Component>().Length == 1, "Stage root/parent acquired non-transform components.");
            var h = input.dto.stageHierarchy;
            report.exactRootTrs = Same(root.transform.localPosition, new Vector3(h.rootTranslationFromLua[0], h.rootTranslationFromLua[1], h.rootTranslationFromLua[2])) && Same(root.transform.localRotation, Quaternion.identity) && Same(root.transform.localScale, Vector3.one);
            report.exactParentTrs = Same(parent, h.meshParent); Need(report.exactRootTrs && report.exactParentTrs, "Source root or mesh-parent TRS bits changed.");
            foreach (var node in h.nodes)
            {
                var t = parent.Find(node.name); Need(t != null && t.childCount == 0 && t.GetComponents<Component>().Length == 3, "Original node component/hierarchy mismatch.");
                var filter = t.GetComponent<MeshFilter>(); var renderer = t.GetComponent<MeshRenderer>(); var src = input.meshes[node.name]; var meta = input.metadata.meshes.Single(x => x.name == node.name); var geometry = input.geometry[node.name];
                Need(filter != null && renderer != null && filter.sharedMesh != null && filter.sharedMesh.name == node.name, "Expected native mesh/filter/renderer association.");
                Mesh mesh = filter.sharedMesh; string asset = AssetRoot + "/Meshes/" + node.name + ".asset", copy = AssetRoot + "/SourceMeshJson/" + node.name + ".mesh.json";
                if (persistent) Need(AssetDatabase.GetAssetPath(mesh) == asset && AssetDatabase.LoadMainAssetAtPath(asset) == mesh && Hash(copy) == geometry.sourceMeshSha256, "Saved mesh/source-copy identity mismatch.");
                var row = new MeshResult { node = node.name, asset = asset, copiedSource = copy, sourceSha256 = geometry.sourceMeshSha256, sourcePositionSha256 = geometry.originalPositionBytesSha256,
                    vertexCount = mesh.vertexCount, indexCount = checked((int)mesh.GetIndexCount(0)), submeshCount = mesh.subMeshCount, sourceIndexFormat = meta.indexFormat, actualIndexFormat = (int)mesh.indexFormat,
                    exactLocalTrs = Same(t, node.localTRS), rendererDisabled = !renderer.enabled, noMaterials = renderer.sharedMaterials.Length == 0, castShadowsDisabled = renderer.shadowCastingMode == ShadowCastingMode.Off && !renderer.receiveShadows };
                report.meshes.Add(row);
                Need(mesh.isReadable && mesh.vertexCount == src.m_VertexCount && mesh.subMeshCount == src.submeshes.Length && (int)mesh.indexFormat == meta.indexFormat
                    && row.exactLocalTrs && row.rendererDisabled && row.noMaterials && row.castShadowsDisabled, "Saved node geometry/transform/disabled-renderer state changed.");
                CheckAttribute(mesh, row, "positions", VertexAttribute.Position, src.positions, Flatten(mesh.vertices), 3);
                CheckAttribute(mesh, row, "normals", VertexAttribute.Normal, src.normals, Flatten(mesh.normals), 3);
                CheckAttribute(mesh, row, "tangents", VertexAttribute.Tangent, src.tangents, Flatten(mesh.tangents), 4);
                CheckAttribute(mesh, row, "colors", VertexAttribute.Color, src.colors, Flatten(mesh.colors), 4);
                float[][] sourceUvs = { src.uv0, src.uv1, src.uv2, src.uv3 };
                for (int channel = 0; channel < 4; channel++)
                {
                    var uv = new List<Vector2>(); mesh.GetUVs(channel, uv);
                    CheckAttribute(mesh, row, "uv" + channel, VertexAttribute.TexCoord0 + channel, sourceUvs[channel], Flatten(uv.ToArray()), 2);
                }
                row.actualPositionSha256 = Hash(FloatBytes(Flatten(mesh.vertices))); Need(row.actualPositionSha256 == row.sourcePositionSha256, "Saved POSITION bits differ from original/capture.");
                var attributes = mesh.GetVertexAttributes(); Need(attributes.Length == row.attributes.Count(a => a.present), "Saved mesh has unexpected additional vertex attributes.");
                using (var data = Mesh.AcquireReadOnlyMeshData(mesh))
                {
                    byte[] actual;
                    if (meta.indexFormat == 0) { var native = data[0].GetIndexData<ushort>(); actual = Bytes(w => { for (int i = 0; i < native.Length; i++) w.Write(native[i]); }); }
                    else { var native = data[0].GetIndexData<uint>(); actual = Bytes(w => { for (int i = 0; i < native.Length; i++) w.Write(native[i]); }); }
                    byte[] expected = Bytes(w => { foreach (int index in src.indices) { if (meta.indexFormat == 0) w.Write(checked((ushort)index)); else w.Write(index); } });
                    row.exactIndices = Exact(expected, actual); row.indicesSha256 = Hash(actual); Need(row.exactIndices, "Saved native index-buffer values/order/width changed.");
                }
                row.exactSubmeshes = true;
                for (int i = 0; i < src.submeshes.Length; i++)
                {
                    SubMeshDescriptor a = mesh.GetSubMesh(i); Submesh b = src.submeshes[i];
                    row.exactSubmeshes &= a.indexStart == b.firstByte / (meta.indexFormat == 0 ? 2 : 4) && a.indexCount == b.indexCount && (int)a.topology == b.topology
                        && a.baseVertex == b.baseVertex && a.firstVertex == b.firstVertex && a.vertexCount == b.vertexCount && Same(a.bounds, Bounds(b.localAABB));
                }
                row.exactBounds = Same(mesh.bounds, Bounds(meta.localAABB)); Need(row.exactSubmeshes && row.exactBounds, "Saved original submesh metadata/bounds changed.");
            }
            foreach (var draw in input.dto.draws)
            {
                Matrix4x4 actual = parent.Find(draw.node).localToWorldMatrix; double maximum = 0;
                for (int i = 0; i < 16; i++) maximum = Math.Max(maximum, Math.Abs((double)actual[i] - draw.perDraw.objectToWorldColumnMajorFloat32[i]));
                var row = new DrawResult { @event = draw.@event, node = draw.node, maximumObjectToWorldError = maximum, withinFixedMatrixBound = maximum <= MatrixBound };
                report.draws.Add(row); Need(row.withinFixedMatrixBound, "Original source TRS hierarchy exceeds the fixed captured-object-matrix sanity bound.");
            }
            Need(root.GetComponentsInChildren<Renderer>(true).Length == 4 && root.GetComponentsInChildren<Camera>(true).Length == 0 && root.GetComponentsInChildren<Light>(true).Length == 0, "The geometry prefab contains unrelated rendering components.");
        }

        static void CheckAttribute(Mesh mesh, MeshResult row, string name, VertexAttribute attribute, float[] expected, float[] actual, int components)
        {
            expected = expected ?? Array.Empty<float>(); actual = actual ?? Array.Empty<float>(); bool present = expected.Length != 0;
            var result = new AttributeResult { name = name, present = present, components = components, values = actual.Length, dimension = mesh.HasVertexAttribute(attribute) ? mesh.GetVertexAttributeDimension(attribute) : 0,
                expectedSha256 = Hash(FloatBytes(expected)), actualSha256 = Hash(FloatBytes(actual)), exactFloat32 = Exact(FloatBytes(expected), FloatBytes(actual)) };
            row.attributes.Add(result);
            Need(result.exactFloat32 && mesh.HasVertexAttribute(attribute) == present && (!present || mesh.GetVertexAttributeFormat(attribute) == VertexAttributeFormat.Float32 && result.dimension == components), "Saved original attribute changed: " + row.node + "/" + name);
        }
        static void CheckArray(float[] data, int dimension, int vertices, bool optional) => Need(data == null ? optional : (optional && data.Length == 0 || data.Length == vertices * dimension) && data.All(float.IsFinite), "Invalid/nonfinite source attribute array.");
        static void CheckBounds(Aabb data) => Need(data?.m_Center != null && data.m_Extent != null && Float(data.m_Center.Value) && Float(data.m_Extent.Value) && data.m_Extent.X >= 0 && data.m_Extent.Y >= 0 && data.m_Extent.Z >= 0, "Invalid original source bounds.");
        static bool Float(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        static Bounds Bounds(Aabb data) => new Bounds(data.m_Center.Value, data.m_Extent.Value * 2);
        static void ApplyRoot(Transform t, Hierarchy h) { t.localPosition = new Vector3(h.rootTranslationFromLua[0], h.rootTranslationFromLua[1], h.rootTranslationFromLua[2]); t.localRotation = Quaternion.identity; t.localScale = Vector3.one; }
        static void Apply(Transform t, Trs src) { Need(src?.position != null && src.rotation != null && src.scale != null, "Missing source TRS."); t.localPosition = src.position.Value; t.localRotation = src.rotation.Value; t.localScale = src.scale.Value; }
        static bool Same(Transform t, Trs src) => Same(t.localPosition, src.position.Value) && Same(t.localRotation, src.rotation.Value) && Same(t.localScale, src.scale.Value);
        static bool Same(Vector3 a, Vector3 b) => Exact(FloatBytes(new[] { a.x, a.y, a.z }), FloatBytes(new[] { b.x, b.y, b.z }));
        static bool Same(Quaternion a, Quaternion b) => Exact(FloatBytes(new[] { a.x, a.y, a.z, a.w }), FloatBytes(new[] { b.x, b.y, b.z, b.w }));
        static bool Same(Bounds a, Bounds b) => Same(a.center, b.center) && Same(a.extents, b.extents);
        static List<Vector2> Vectors2(float[] data) { var result = new List<Vector2>(data.Length / 2); for (int i = 0; i < data.Length; i += 2) result.Add(new Vector2(data[i], data[i + 1])); return result; }
        static List<Vector3> Vectors3(float[] data) { var result = new List<Vector3>(data.Length / 3); for (int i = 0; i < data.Length; i += 3) result.Add(new Vector3(data[i], data[i + 1], data[i + 2])); return result; }
        static List<Vector4> Vectors4(float[] data) { var result = new List<Vector4>(data.Length / 4); for (int i = 0; i < data.Length; i += 4) result.Add(new Vector4(data[i], data[i + 1], data[i + 2], data[i + 3])); return result; }
        static List<Color> Colors(float[] data) { var result = new List<Color>(data.Length / 4); for (int i = 0; i < data.Length; i += 4) result.Add(new Color(data[i], data[i + 1], data[i + 2], data[i + 3])); return result; }
        static float[] Flatten(Vector2[] data) => data.SelectMany(v => new[] { v.x, v.y }).ToArray();
        static float[] Flatten(Vector3[] data) => data.SelectMany(v => new[] { v.x, v.y, v.z }).ToArray();
        static float[] Flatten(Vector4[] data) => data.SelectMany(v => new[] { v.x, v.y, v.z, v.w }).ToArray();
        static float[] Flatten(Color[] data) => data.SelectMany(v => new[] { v.r, v.g, v.b, v.a }).ToArray();
        static string RequiredPath(string[] args, string key) { int i = Array.IndexOf(args, key); Need(i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal), "Supply " + key); return Path.GetFullPath(args[i + 1]); }
        static bool Inside(string candidate, string directory) => Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFullPath(candidate), Path.GetFullPath(directory), StringComparison.OrdinalIgnoreCase);
        static T Read<T>(string path) where T : class => JsonUtility.FromJson<T>(File.ReadAllText(path)) ?? throw new InvalidDataException("Invalid JSON " + path);
        static byte[] FloatBytes(float[] values) { var data = new byte[values.Length * 4]; Buffer.BlockCopy(values, 0, data, 0, data.Length); return data; }
        static byte[] Bytes(Action<BinaryWriter> write) { using (var stream = new MemoryStream()) { using (var writer = new BinaryWriter(stream, Encoding.UTF8, true)) write(writer); return stream.ToArray(); } }
        static bool Exact(byte[] a, byte[] b) => a.SequenceEqual(b);
        static string Hash(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] data) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", ""); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
