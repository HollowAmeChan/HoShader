using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HoShader.ZMD.Tests
{
    /// <summary>Isolated copied-FBX weld A/B. Never assigns a mesh or changes the original importer/scene.</summary>
    public static class EndfieldCloth01ImportProbe
    {
        const string Original = "Assets/EndfieldLocal/Original/endminf.fbx";
        const string Preview = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Folder = "Assets/__EndfieldCloth01ImportProbe";
        const string Probe = Folder + "/endminf_no_weld.fbx";
        const string Target = "S_actor_endminf_cloth_01_lod0";
        const string InputsPath = "ProjectSettings/EndfieldOriginalTangentsInputs.json";
        const string FbxSha = "D43D45125EBD98B73CBD8B811E6F281640AC48C335BD8C227A6A9BD6CE588E4D";
        const string NativeSha = "D236B16F23B4D0F3B419C5248C281DC79761CDF9048A567EFCE17875B6E79FD9";
        const double NormalBound = 16.0 / 16777216.0;

#pragma warning disable CS0649
        [Serializable] public sealed class Proof { public string path, sha256; public long bytes; }
        [Serializable] public sealed class Payload { public string path, sha256, scalarType; public long bytes; public int count, components; }
        [Serializable] sealed class Inputs { public string schema; public Proof nativeManifest, unitySnapshot; }
        [Serializable] sealed class NativeMesh
        {
            public string name, sourceCab; public long sourceMeshPathId; public int vertexCount;
            public Proof sourceBundle; public Payload positions, normals, uv0, packed, indices;
        }
        [Serializable] sealed class NativeManifest { public string schema; public Proof inputReport, decoderLibrary, sourceTool; public NativeMesh[] meshes; }
        [Serializable] sealed class OldSubmesh { public int submesh, topology; public Payload indices; }
        [Serializable] sealed class OldMesh { public string rendererName, meshGuid, meshLocalFileId; public Payload positions, normals, uv0, tangents; public OldSubmesh[] submeshes; }
        [Serializable] sealed class OldSnapshot { public string schema, sourceFbxSha256; public OldMesh[] renderers; }
#pragma warning restore CS0649
        [Serializable] sealed class FileState { public string path, beforeSha256, afterSha256; public long beforeBytes, afterBytes; public bool unchanged; }
        [Serializable] sealed class Attribute { public int attribute, format, dimension, stream, offset, stride; }
        [Serializable] sealed class Stream { public int stream, stride; public Payload data; }
        [Serializable] sealed class Submesh
        {
            public int submesh, topology, indexStart, indexCount, baseVertex, firstVertex, vertexCount;
            public float[] bounds; public Payload indices;
        }
        [Serializable] sealed class ShapeFrame { public int frame; public float weight; public Payload positions, normals, tangents; }
        [Serializable] sealed class Shape { public string name; public List<ShapeFrame> frames = new List<ShapeFrame>(); }
        [Serializable] sealed class MeshResult
        {
            public string label, asset, meshName, guid, localFileId, rootBone, layoutSha256;
            public int vertexCount, indexFormat, subMeshCount, boneWeightCount, blendShapeCount;
            public bool weldVertices;
            public string[] bones; public float[] bounds, rendererLocalToWorld, modelLocalToWorld;
            public Payload positions, normals, uv0, tangents, indices, rawIndexBuffer, bonesPerVertex, boneWeights, bindposes;
            public List<Attribute> attributes = new List<Attribute>(); public List<Stream> streams = new List<Stream>();
            public List<Submesh> submeshes = new List<Submesh>(); public List<Shape> blendShapes = new List<Shape>();
            public Payload vertexSourceIndices, cornerSourceIndices, sourceCornerToVertex, nativeTangentsPerCorner, nativeTangentsPerVertex;
            public int triangleCount, normalMismatchCorners, normalMismatchTriangles, uvMismatchCorners, uvMismatchTriangles, attributeMismatchTriangles;
            public int unreferencedVertices, verticesWithMultiplePackedWords, verticesWithMultipleDecodedTangents, importedNativeWMismatchCorners;
            public double maximumNormalizedNormalComponentError, maximumUvComponentError, maximumImportedNativeAngleDegrees;
            public bool exactOrientedPositionTopology, allCornerNormalsAndUvCorrect, nativePerVertexBasisRecoverable;
        }
        [Serializable] sealed class Comparison
        {
            public bool sameBonePathOrder, sameRootBone, sameRendererFrame, exactBindposesByBonePath, exactCornerSkinWeights, exactCornerBlendShapes;
            public bool sameVertexLayout, safeMeshOnlySkinTransfer;
            public int skinWeightMismatchCorners, blendShapeMismatchCorners;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-cloth01-import-probe-v1", status = "PREFLIGHT", startedUtc, completedUtc, unity, output, error;
            public string sourceCab, sourceMeshPathId, probeAsset = Probe, probeGuid, expectedProbeMetaSha256, actualProbeMetaSha256;
            public string boundary = "Copied original FBX and metadata, with only a fresh GUID and weldVertices 1->0. No original importer edit, SaveAssets/SaveScene, renderer assignment, animation sampling, render request or production shader edit. Native basis is original packed-VS mathematical double decode cast once to float32, not bitwise original GPU float32 execution or complete material parity. Success retains only the isolated probe asset; failed probes are deleted and numeric evidence remains in this ignored output.";
            public bool passed, probeRetained, failedProbeCleaned, originalFilesUnchanged, loadedScenesUnchanged, metadataOnlyGuidAndWeldChanged;
            public Proof inputs, nativeManifest, baselineSnapshot, tangentDecoder; public List<FileState> files = new List<FileState>();
            public List<MeshResult> meshes = new List<MeshResult>(); public Comparison comparison;
        }
        sealed class FrameData { public string name; public int frame; public float weight; public Vector3[] positions, normals, tangents; }
        sealed class Captured
        {
            public MeshResult row; public Vector3[] p, n; public Vector2[] uv; public Vector4[] t; public int[] indices, sourceCornerToVertex;
            public byte[] boneCounts; public BoneWeight1[] weights; public Matrix4x4[] bindposes; public string[] weightKeys;
            public List<FrameData> frames = new List<FrameData>();
        }
        sealed class LoadedScene { public Scene scene; public bool loaded, dirty; public int[] roots; }

        static string output, expectedMeta;
        static Report report;
        static bool ownsFolder, running;
        static DateTime deadline;
        static int ticks;
        static NativeMesh source;
        static Vector3[] sourceP, sourceN;
        static Vector2[] sourceUv;
        static uint[] sourcePacked;
        static int[] sourceIndices;
        static Dictionary<string, int> sourceTriangles;
        static Captured original;
        static LoadedScene[] loadedScenes;
        static Scene activeScene;

        public static void Run()
        {
            if (running) throw new InvalidOperationException("Cloth01 import probe is already running.");
            running = true; ownsFolder = false; report = null; output = null; ticks = 0;
            try
            {
                Need(!EditorApplication.isPlayingOrWillChangePlaymode && BitConverter.IsLittleEndian, "Edit mode and little-endian host required.");
                string[] args = Environment.GetCommandLineArgs(); int arg = Array.IndexOf(args, "-endfieldCloth01ImportProbeOutput");
                Need(arg >= 0 && arg + 1 < args.Length, "Supply -endfieldCloth01ImportProbeOutput <fresh ignored output directory>; do not add -quit.");
                output = Path.GetFullPath(args[arg + 1]);
                string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                Need(!output.StartsWith(assets, StringComparison.OrdinalIgnoreCase) && !Directory.Exists(output) && !File.Exists(output), "Output must be fresh and outside Assets.");
                Directory.CreateDirectory(output);
                report = new Report { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion, output = output };
                activeScene = SceneManager.GetActiveScene();
                loadedScenes = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i)).Select(s => new LoadedScene {
                    scene = s, loaded = s.isLoaded, dirty = s.isDirty,
                    roots = s.isLoaded ? s.GetRootGameObjects().Select(o => o.GetInstanceID()).OrderBy(i => i).ToArray() : Array.Empty<int>() }).ToArray();
                foreach (string path in new[] { Original, Original + ".meta", Preview, Preview + ".meta" }) Track(path);
                Need(Hash(File.ReadAllBytes(Original)) == FbxSha, "Pinned original FBX changed.");
                Need(!Directory.Exists(Folder) && !File.Exists(Folder + ".meta") && !AssetDatabase.IsValidFolder(Folder), "Refusing an existing/unidentified probe folder: " + Folder);
                LoadSource();
                original = Capture(Original, "A_original"); Analyze(original);
                VerifyBaseline(original);
                Need(original.row.weldVertices, "Original importer is not the verified welded A condition.");
                PrepareProbe();
                deadline = DateTime.UtcNow.AddMinutes(3);
                EditorApplication.update += Tick;
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception error) { Finish(error); }
        }

        static void Tick()
        {
            try
            {
                Need(DateTime.UtcNow < deadline, "Timed out waiting for the isolated FBX import.");
                if (EditorApplication.isCompiling || EditorApplication.isUpdating || ++ticks < 2) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                EditorApplication.update -= Tick;
                var probe = Capture(Probe, "B_no_weld"); Analyze(probe);
                report.actualProbeMetaSha256 = Hash(File.ReadAllBytes(Probe + ".meta"));
                report.metadataOnlyGuidAndWeldChanged = File.ReadAllText(Probe + ".meta") == expectedMeta;
                Need(Hash(File.ReadAllBytes(Probe)) == FbxSha && report.metadataOnlyGuidAndWeldChanged, "Unity changed the copied FBX or metadata beyond the two intended substitutions.");
                Need(!probe.row.weldVertices, "Probe importer did not consume weldVertices=false.");
                report.comparison = Compare(original, probe);
                Need(probe.row.nativePerVertexBasisRecoverable, "No-weld did not restore complete N/UV and unique packed tangent basis per referenced imported vertex; inspect the retained numeric report.");
                Need(report.comparison.safeMeshOnlySkinTransfer, "No-weld skin/bindpose/blendshape correspondence is not safe for a later mesh-only transfer.");
                Finish(null);
            }
            catch (Exception error) { Finish(error); }
        }

        static void LoadSource()
        {
            report.inputs = ProofOf(InputsPath);
            report.tangentDecoder = ProofOf("Assets/Editor/EndfieldOriginalTangents.cs");
            Need(report.tangentDecoder.sha256 == "B98A0638D6F9C8A7C38036B5186891CA55222D5C5E0D25807DE3A0C823194647", "Verified native tangent decoder helper changed.");
            var inputs = Read<Inputs>(InputsPath);
            Need(inputs.schema == "endfield-original-packed-tangents-inputs-v1" && inputs.nativeManifest.sha256 == NativeSha, "Unexpected native source DTO.");
            Verify(inputs.nativeManifest); Verify(inputs.unitySnapshot);
            report.nativeManifest = inputs.nativeManifest; report.baselineSnapshot = inputs.unitySnapshot;
            var manifest = Read<NativeManifest>(inputs.nativeManifest.path);
            Need(manifest.schema == "endfield-native-source-mesh-snapshot-v1" && manifest.meshes?.Length == 5, "Unexpected native source manifest.");
            Verify(manifest.inputReport); Verify(manifest.decoderLibrary); Verify(manifest.sourceTool);
            source = manifest.meshes.Single(m => m.name == Target);
            Need(source.sourceCab == "CAB-5f9f10ede7ed16525076942e8e9501eb" && source.sourceMeshPathId == 5702492451365917878L && source.vertexCount == 27314, "Original Cloth01 identity changed.");
            Verify(source.sourceBundle); report.sourceCab = source.sourceCab; report.sourceMeshPathId = source.sourceMeshPathId.ToString();
            sourceP = V3(ReadPayload(source.positions, null, 3)); sourceN = V3(ReadPayload(source.normals, null, 3));
            sourceUv = V2(ReadPayload(source.uv0, null, 2));
            byte[] packed = ReadPayload(source.packed, null, 1), indices = ReadPayload(source.indices, null, 1);
            sourcePacked = new uint[packed.Length / 4]; Buffer.BlockCopy(packed, 0, sourcePacked, 0, packed.Length);
            sourceIndices = new int[indices.Length / 4]; Buffer.BlockCopy(indices, 0, sourceIndices, 0, indices.Length);
            Need(sourceP.Length == 27314 && sourceN.Length == 27314 && sourceUv.Length == 27314 && sourcePacked.Length == 27314 && sourceIndices.Length == 101994, "Incomplete original Cloth01 arrays.");
            sourceTriangles = new Dictionary<string, int>();
            for (int c = 0; c < sourceIndices.Length; c += 3)
            {
                string key = TriangleKey(SourcePosition(sourceIndices[c]), SourcePosition(sourceIndices[c + 1]), SourcePosition(sourceIndices[c + 2]));
                Need(!sourceTriangles.ContainsKey(key), "Source position-only oriented triangle mapping is ambiguous.");
                sourceTriangles.Add(key, c / 3);
            }
            Need(sourceIndices.Distinct().Count() == source.vertexCount, "Source contains unreferenced vertices; no default tangent fill is allowed.");
        }

        static void PrepareProbe()
        {
            string meta = File.ReadAllText(Original + ".meta");
            Need(File.ReadAllBytes(Original + ".meta").SequenceEqual(new UTF8Encoding(false).GetBytes(meta)), "Source metadata is not unchanged UTF8 without BOM; preserve its encoding before adapting this fixture.");
            var guid = new Regex(@"(?m)^guid: [0-9a-fA-F]{32}\r?$"); var weld = new Regex(@"(?m)^    weldVertices: 1\r?$");
            Need(guid.Matches(meta).Count == 1 && weld.Matches(meta).Count == 1, "Expected exactly one original GUID and weldVertices:1 metadata entry.");
            string newGuid = Guid.NewGuid().ToString("N"); Need(string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(newGuid)), "Fresh probe GUID collided.");
            expectedMeta = guid.Replace(meta, m => "guid: " + newGuid + (m.Value.EndsWith("\r") ? "\r" : ""));
            expectedMeta = weld.Replace(expectedMeta, m => m.Value.Replace("weldVertices: 1", "weldVertices: 0"));
            string restored = Regex.Replace(expectedMeta, @"(?m)^guid: " + newGuid, Regex.Match(meta, @"(?m)^guid: [0-9a-fA-F]{32}").Value);
            restored = restored.Replace("    weldVertices: 0", "    weldVertices: 1");
            Need(restored == meta, "Probe metadata edit was not limited to GUID and weldVertices.");
            report.probeGuid = newGuid; report.expectedProbeMetaSha256 = Hash(new UTF8Encoding(false).GetBytes(expectedMeta));
            File.WriteAllText(Path.Combine(output, "probe-meta.expected.txt"), expectedMeta, new UTF8Encoding(false));
            ownsFolder = true;
            Need(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", "__EndfieldCloth01ImportProbe")), "Could not create owned probe folder.");
            File.WriteAllBytes(Probe, File.ReadAllBytes(Original));
            File.WriteAllText(Probe + ".meta", expectedMeta, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(Probe, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }

        static Captured Capture(string asset, string label)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(asset); Need(model != null, "Imported model missing: " + asset);
            var renderer = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == Target);
            Mesh mesh = renderer.sharedMesh; Need(mesh != null && mesh.isReadable && AssetDatabase.GetAssetPath(mesh) == asset, "Readable original Cloth01 mesh required.");
            Need(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long id), "Imported mesh has no stable asset identity.");
            var row = new MeshResult { label = label, asset = asset, meshName = mesh.name, guid = guid, localFileId = id.ToString(), vertexCount = mesh.vertexCount,
                indexFormat = (int)mesh.indexFormat, subMeshCount = mesh.subMeshCount, blendShapeCount = mesh.blendShapeCount, bounds = BoundsValues(mesh.bounds),
                weldVertices = ((ModelImporter)AssetImporter.GetAtPath(asset)).weldVertices,
                bones = renderer.bones.Select(b => b == null ? "<null>" : AnimationUtility.CalculateTransformPath(b, model.transform)).ToArray(),
                rendererLocalToWorld = Enumerable.Range(0, 16).Select(i => renderer.localToWorldMatrix[i]).ToArray(),
                modelLocalToWorld = Enumerable.Range(0, 16).Select(i => model.transform.localToWorldMatrix[i]).ToArray(),
                rootBone = renderer.rootBone == null ? null : AnimationUtility.CalculateTransformPath(renderer.rootBone, model.transform) };
            report.meshes.Add(row);
            var capture = new Captured { row = row, p = mesh.vertices, n = mesh.normals, uv = mesh.uv, t = mesh.tangents, bindposes = mesh.bindposes };
            Need(capture.p.Length == mesh.vertexCount && capture.n.Length == mesh.vertexCount && capture.uv.Length == mesh.vertexCount && capture.t.Length == mesh.vertexCount, "Incomplete imported P/N/UV/T channels.");
            row.positions = Put(label, "positions.f32.bin", VBytes(capture.p), mesh.vertexCount, 3, "float32-le");
            row.normals = Put(label, "normals.f32.bin", VBytes(capture.n), mesh.vertexCount, 3, "float32-le");
            row.uv0 = Put(label, "uv0.f32.bin", VBytes(capture.uv), mesh.vertexCount, 2, "float32-le");
            row.tangents = Put(label, "tangents.f32.bin", VBytes(capture.t), mesh.vertexCount, 4, "float32-le");
            foreach (var a in mesh.GetVertexAttributes()) row.attributes.Add(new Attribute { attribute = (int)a.attribute, format = (int)a.format, dimension = a.dimension,
                stream = a.stream, offset = mesh.GetVertexAttributeOffset(a.attribute), stride = mesh.GetVertexBufferStride(a.stream) });
            row.layoutSha256 = Hash(Encoding.UTF8.GetBytes(string.Join(";", row.attributes.Select(a => a.attribute + ":" + a.format + ":" + a.dimension + ":" + a.stream + ":" + a.offset + ":" + a.stride))));
            using (var dataArray = Mesh.AcquireReadOnlyMeshData(mesh))
            {
                var data = dataArray[0];
                for (int s = 0; s < mesh.vertexBufferCount; s++)
                {
                    var native = data.GetVertexData<byte>(s); var raw = new byte[native.Length]; for (int i = 0; i < raw.Length; i++) raw[i] = native[i];
                    row.streams.Add(new Stream { stream = s, stride = mesh.GetVertexBufferStride(s), data = Put(label, "vertex-stream" + s + ".raw.bin", raw, raw.Length, 1, "uint8") });
                }
                byte[] indexBytes;
                using (var memory = new MemoryStream())
                {
                    using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
                    {
                        if (mesh.indexFormat == IndexFormat.UInt16) { var index = data.GetIndexData<ushort>(); foreach (ushort value in index) writer.Write(value); }
                        else { var index = data.GetIndexData<uint>(); foreach (uint value in index) writer.Write(value); }
                    }
                    indexBytes = memory.ToArray();
                }
                row.rawIndexBuffer = Put(label, "indexbuffer.raw.bin", indexBytes, indexBytes.Length / (mesh.indexFormat == IndexFormat.UInt16 ? 2 : 4), 1,
                    mesh.indexFormat == IndexFormat.UInt16 ? "uint16-le" : "uint32-le");
            }
            var allIndices = new List<int>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var sub = mesh.GetSubMesh(s); int[] part = mesh.GetIndices(s, true);
                Need(sub.topology == MeshTopology.Triangles && part.Length % 3 == 0, "Only original triangle-list submeshes are supported.");
                row.submeshes.Add(new Submesh { submesh = s, topology = (int)sub.topology, indexStart = sub.indexStart, indexCount = sub.indexCount,
                    baseVertex = sub.baseVertex, firstVertex = sub.firstVertex, vertexCount = sub.vertexCount, bounds = BoundsValues(sub.bounds),
                    indices = Put(label, "submesh" + s + ".indices.i32.bin", IBytes(part), part.Length, 1, "int32-le") });
                allIndices.AddRange(part);
            }
            capture.indices = allIndices.ToArray(); row.indices = Put(label, "indices.i32.bin", IBytes(capture.indices), capture.indices.Length, 1, "int32-le");
            using (var counts = mesh.GetBonesPerVertex()) { capture.boneCounts = new byte[counts.Length]; for (int i = 0; i < counts.Length; i++) capture.boneCounts[i] = counts[i]; }
            using (var weights = mesh.GetAllBoneWeights()) { capture.weights = new BoneWeight1[weights.Length]; for (int i = 0; i < weights.Length; i++) capture.weights[i] = weights[i]; }
            row.boneWeightCount = capture.weights.Length;
            Need(capture.boneCounts.Length == mesh.vertexCount && capture.boneCounts.Sum(c => (int)c) == capture.weights.Length && row.bones.Length == capture.bindposes.Length
                && row.bones.Distinct().Count() == row.bones.Length && row.bones.All(b => b != "<null>"), "Incomplete or ambiguous skin/bindpose identities.");
            row.bonesPerVertex = Put(label, "bones-per-vertex.u8.bin", capture.boneCounts, capture.boneCounts.Length, 1, "uint8");
            row.boneWeights = Put(label, "boneweights.i32f32.bin", Bytes(w => { foreach (var weight in capture.weights) { w.Write(weight.boneIndex); w.Write(weight.weight); } }), capture.weights.Length, 2, "int32-boneIndex,float32-weight-le");
            row.bindposes = Put(label, "bindposes.f32.bin", Bytes(w => { foreach (var matrix in capture.bindposes) for (int i = 0; i < 16; i++) w.Write(matrix[i]); }), capture.bindposes.Length, 16, "float32-le-column-major");
            capture.weightKeys = new string[mesh.vertexCount]; int at = 0;
            for (int v = 0; v < mesh.vertexCount; v++)
            {
                var entries = new List<string>();
                for (int j = 0; j < capture.boneCounts[v]; j++) { var weight = capture.weights[at++]; Need(weight.boneIndex >= 0 && weight.boneIndex < row.bones.Length && Finite(weight.weight) && weight.weight >= 0, "Invalid skin influence."); entries.Add(row.bones[weight.boneIndex] + "=" + Bits(weight.weight)); }
                entries.Sort(StringComparer.Ordinal); capture.weightKeys[v] = string.Join(";", entries);
            }
            for (int s = 0; s < mesh.blendShapeCount; s++)
            {
                var shape = new Shape { name = mesh.GetBlendShapeName(s) }; row.blendShapes.Add(shape);
                for (int f = 0; f < mesh.GetBlendShapeFrameCount(s); f++)
                {
                    var frame = new FrameData { name = shape.name, frame = f, weight = mesh.GetBlendShapeFrameWeight(s, f), positions = new Vector3[mesh.vertexCount], normals = new Vector3[mesh.vertexCount], tangents = new Vector3[mesh.vertexCount] };
                    mesh.GetBlendShapeFrameVertices(s, f, frame.positions, frame.normals, frame.tangents); capture.frames.Add(frame);
                    string prefix = "blendshape" + s + "-frame" + f;
                    shape.frames.Add(new ShapeFrame { frame = f, weight = frame.weight,
                        positions = Put(label, prefix + ".positions.f32.bin", VBytes(frame.positions), mesh.vertexCount, 3, "float32-le"),
                        normals = Put(label, prefix + ".normals.f32.bin", VBytes(frame.normals), mesh.vertexCount, 3, "float32-le"),
                        tangents = Put(label, prefix + ".tangents.f32.bin", VBytes(frame.tangents), mesh.vertexCount, 3, "float32-le") });
                }
            }
            return capture;
        }

        static void Analyze(Captured actual)
        {
            var row = actual.row; Need(actual.indices.Length == sourceIndices.Length, "Imported triangle coverage changed.");
            var visited = new bool[sourceIndices.Length / 3]; var vertexSource = Enumerable.Repeat(-1, actual.p.Length).ToArray();
            var cornerSource = new int[actual.indices.Length]; actual.sourceCornerToVertex = Enumerable.Repeat(-1, sourceIndices.Length).ToArray();
            var firstPacked = new uint[actual.p.Length]; var packedConflict = new bool[actual.p.Length]; var tangentConflict = new bool[actual.p.Length];
            var expectedT = new Vector4[actual.p.Length]; var cornerT = new Vector4[actual.indices.Length];
            for (int c = 0; c < actual.indices.Length; c += 3)
            {
                int ia = actual.indices[c], ib = actual.indices[c + 1], ic = actual.indices[c + 2];
                Need(new[] { ia, ib, ic }.All(v => v >= 0 && v < actual.p.Length), "Imported index exceeds vertex buffer.");
                string key = TriangleKey(actual.p[ia], actual.p[ib], actual.p[ic]);
                Need(sourceTriangles.TryGetValue(key, out int triangle) && !visited[triangle], "Imported oriented geometric triangle does not map uniquely to native source.");
                visited[triangle] = true; int shift = -1, matches = 0;
                for (int r = 0; r < 3; r++) if (Enumerable.Range(0, 3).All(j => Exact(actual.p[actual.indices[c + j]], SourcePosition(sourceIndices[triangle * 3 + (j + r) % 3])))) { shift = r; matches++; }
                Need(matches == 1, "Source triangle cyclic corner alignment is ambiguous.");
                bool badNormal = false, badUv = false;
                for (int j = 0; j < 3; j++)
                {
                    int sourceCorner = triangle * 3 + (j + shift) % 3, sourceVertex = sourceIndices[sourceCorner], target = actual.indices[c + j];
                    cornerSource[c + j] = sourceVertex; actual.sourceCornerToVertex[sourceCorner] = target;
                    double error = NormalError(sourceN[sourceVertex], actual.n[target]); row.maximumNormalizedNormalComponentError = Math.Max(row.maximumNormalizedNormalComponentError, error);
                    if (error > NormalBound) { row.normalMismatchCorners++; badNormal = true; }
                    Need(Finite(actual.uv[target].x) && Finite(actual.uv[target].y), "Nonfinite imported UV.");
                    double uvError = Math.Max(Math.Abs((double)sourceUv[sourceVertex].x - actual.uv[target].x), Math.Abs((double)sourceUv[sourceVertex].y - actual.uv[target].y));
                    row.maximumUvComponentError = Math.Max(row.maximumUvComponentError, uvError);
                    if (sourceUv[sourceVertex].x != actual.uv[target].x || sourceUv[sourceVertex].y != actual.uv[target].y) { row.uvMismatchCorners++; badUv = true; }
                    uint packed = sourcePacked[sourceVertex]; Vector4 tangent = EndfieldOriginalTangents.DecodeNative(packed); cornerT[c + j] = tangent;
                    if (vertexSource[target] < 0) { vertexSource[target] = sourceVertex; firstPacked[target] = packed; expectedT[target] = tangent; }
                    else { if (firstPacked[target] != packed) packedConflict[target] = true; if (!SameBits(expectedT[target], tangent)) tangentConflict[target] = true; }
                    row.maximumImportedNativeAngleDegrees = Math.Max(row.maximumImportedNativeAngleDegrees, Angle(actual.t[target], tangent));
                    if (actual.t[target].w != tangent.w) row.importedNativeWMismatchCorners++;
                }
                if (badNormal) row.normalMismatchTriangles++; if (badUv) row.uvMismatchTriangles++; if (badNormal || badUv) row.attributeMismatchTriangles++;
            }
            Need(visited.All(v => v) && actual.sourceCornerToVertex.All(v => v >= 0), "Imported geometry did not cover the complete native triangle multiset.");
            row.triangleCount = visited.Length; row.exactOrientedPositionTopology = true;
            row.unreferencedVertices = vertexSource.Count(v => v < 0); row.verticesWithMultiplePackedWords = packedConflict.Count(v => v); row.verticesWithMultipleDecodedTangents = tangentConflict.Count(v => v);
            row.allCornerNormalsAndUvCorrect = row.normalMismatchCorners == 0 && row.uvMismatchCorners == 0;
            row.nativePerVertexBasisRecoverable = row.allCornerNormalsAndUvCorrect && row.unreferencedVertices == 0 && row.verticesWithMultiplePackedWords == 0 && row.verticesWithMultipleDecodedTangents == 0;
            row.vertexSourceIndices = Put(row.label, "vertex-source.i32.bin", IBytes(vertexSource), vertexSource.Length, 1, "int32-le");
            row.cornerSourceIndices = Put(row.label, "corner-source.i32.bin", IBytes(cornerSource), cornerSource.Length, 1, "int32-le");
            row.sourceCornerToVertex = Put(row.label, "source-corner-to-vertex.i32.bin", IBytes(actual.sourceCornerToVertex), actual.sourceCornerToVertex.Length, 1, "int32-le");
            row.nativeTangentsPerCorner = Put(row.label, "native-tangents.per-corner.f32.bin", VBytes(cornerT), cornerT.Length, 4, "float32-le");
            if (row.nativePerVertexBasisRecoverable) row.nativeTangentsPerVertex = Put(row.label, "native-tangents.per-vertex.f32.bin", VBytes(expectedT), expectedT.Length, 4, "float32-le");
        }

        static Comparison Compare(Captured a, Captured b)
        {
            var result = new Comparison { sameBonePathOrder = a.row.bones.SequenceEqual(b.row.bones), sameRootBone = a.row.rootBone == b.row.rootBone,
                sameRendererFrame = a.row.rendererLocalToWorld.Select(Bits).SequenceEqual(b.row.rendererLocalToWorld.Select(Bits))
                    && a.row.modelLocalToWorld.Select(Bits).SequenceEqual(b.row.modelLocalToWorld.Select(Bits)),
                sameVertexLayout = a.row.layoutSha256 == b.row.layoutSha256 };
            result.exactBindposesByBonePath = a.row.bones.Length == b.row.bones.Length && a.row.bones.All(path => b.row.bones.Contains(path)
                && SameBits(a.bindposes[Array.IndexOf(a.row.bones, path)], b.bindposes[Array.IndexOf(b.row.bones, path)]));
            bool frameIdentity = a.frames.Count == b.frames.Count && a.frames.Select(f => f.name + ":" + f.frame + ":" + Bits(f.weight)).SequenceEqual(b.frames.Select(f => f.name + ":" + f.frame + ":" + Bits(f.weight)));
            for (int c = 0; c < sourceIndices.Length; c++)
            {
                int av = a.sourceCornerToVertex[c], bv = b.sourceCornerToVertex[c];
                if (a.weightKeys[av] != b.weightKeys[bv]) result.skinWeightMismatchCorners++;
                if (!frameIdentity || a.frames.Where((f, i) => !SameBits(f.positions[av], b.frames[i].positions[bv]) || !SameBits(f.normals[av], b.frames[i].normals[bv]) || !SameBits(f.tangents[av], b.frames[i].tangents[bv])).Any()) result.blendShapeMismatchCorners++;
            }
            result.exactCornerSkinWeights = result.skinWeightMismatchCorners == 0; result.exactCornerBlendShapes = frameIdentity && result.blendShapeMismatchCorners == 0;
            result.safeMeshOnlySkinTransfer = result.sameBonePathOrder && result.sameRootBone && result.sameRendererFrame && result.exactBindposesByBonePath && result.exactCornerSkinWeights && result.exactCornerBlendShapes;
            return result;
        }

        static void VerifyBaseline(Captured a)
        {
            var old = Read<OldSnapshot>(report.baselineSnapshot.path); var mesh = old.renderers.Single(m => m.rendererName == Target);
            Need(old.schema == "endfield-readonly-unity-static-mesh-tangents-v1" && old.sourceFbxSha256 == FbxSha && a.row.guid == mesh.meshGuid && a.row.localFileId == mesh.meshLocalFileId, "Original imported identity differs from the pinned baseline.");
            string root = Path.GetDirectoryName(report.baselineSnapshot.path);
            Need(VBytes(a.p).SequenceEqual(ReadPayload(mesh.positions, root, 3)) && VBytes(a.n).SequenceEqual(ReadPayload(mesh.normals, root, 3))
                && VBytes(a.uv).SequenceEqual(ReadPayload(mesh.uv0, root, 2)) && VBytes(a.t).SequenceEqual(ReadPayload(mesh.tangents, root, 4)), "Original imported P/N/UV/T differs from baseline.");
            Need(IBytes(a.indices).SequenceEqual(mesh.submeshes.SelectMany(s => ReadPayload(s.indices, root, 1)).ToArray()), "Original imported indices differ from baseline.");
        }

        static void Finish(Exception error)
        {
            EditorApplication.update -= Tick; running = false;
            if (report != null)
            {
                try { CheckOriginals(); if (!report.originalFilesUnchanged || !report.loadedScenesUnchanged) throw new InvalidDataException("Original files or loaded scene state changed during isolated import."); }
                catch (Exception check) { error = Combine(error, check); }
                if (error != null && ownsFolder)
                {
                    try
                    {
                        string expected = Path.GetFullPath(Path.Combine(Application.dataPath, "__EndfieldCloth01ImportProbe"));
                        Need(Path.GetFullPath(Folder) == expected, "Refusing cleanup outside the exact owned probe directory.");
                        AssetDatabase.DeleteAsset(Folder);
                        if (Directory.Exists(expected)) Directory.Delete(expected, true);
                        if (File.Exists(expected + ".meta")) File.Delete(expected + ".meta");
                        report.failedProbeCleaned = !Directory.Exists(expected) && !File.Exists(expected + ".meta");
                        Need(report.failedProbeCleaned, "Failed probe remains after cleanup.");
                    }
                    catch (Exception cleanup) { error = Combine(error, cleanup); }
                }
                try { CheckOriginals(); if (!report.originalFilesUnchanged || !report.loadedScenesUnchanged) throw new InvalidDataException("Original files or loaded scene state changed after probe cleanup."); }
                catch (Exception check) { error = Combine(error, check); }
                report.probeRetained = error == null && ownsFolder && File.Exists(Probe);
                report.passed = error == null && report.probeRetained && report.originalFilesUnchanged && report.loadedScenesUnchanged;
                report.status = report.passed ? "PASS_NO_WELD_SOURCE_BASIS_RECOVERED" : ownsFolder && !report.failedProbeCleaned ? "FAILED_CLEANUP_INCOMPLETE" : "FAILED_PROBE";
                report.error = error?.ToString() ?? ""; report.completedUtc = DateTime.UtcNow.ToString("O");
                try { File.WriteAllText(Path.Combine(output, "cloth01-import-probe.json"), JsonUtility.ToJson(report, true)); }
                catch (Exception write) { error = Combine(error, write); }
            }
            if (error != null) Debug.LogException(error);
            bool passed = error == null && report != null && report.passed;
            Debug.Log("ENDFIELD_CLOTH01_IMPORT_PROBE passed=" + passed);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        static void Track(string path) { var p = ProofOf(path); report.files.Add(new FileState { path = path, beforeBytes = p.bytes, beforeSha256 = p.sha256 }); }
        static void CheckOriginals()
        {
            foreach (var file in report.files) { file.afterBytes = File.Exists(file.path) ? new FileInfo(file.path).Length : -1; file.afterSha256 = File.Exists(file.path) ? Hash(File.ReadAllBytes(file.path)) : "missing"; file.unchanged = file.beforeBytes == file.afterBytes && file.beforeSha256 == file.afterSha256; }
            report.originalFilesUnchanged = report.files.Count == 4 && report.files.All(f => f.unchanged);
            report.loadedScenesUnchanged = loadedScenes != null && SceneManager.sceneCount == loadedScenes.Length && SceneManager.GetActiveScene() == activeScene
                && loadedScenes.All(s => s.scene.IsValid() && s.scene.isLoaded == s.loaded && s.scene.isDirty == s.dirty
                    && (!s.loaded || s.scene.GetRootGameObjects().Select(o => o.GetInstanceID()).OrderBy(i => i).SequenceEqual(s.roots)));
        }
        static Payload Put(string label, string name, byte[] bytes, int count, int components, string type)
        {
            string directory = Path.Combine(output, label); Directory.CreateDirectory(directory); string path = Path.Combine(directory, name);
            Need(!File.Exists(path), "Refusing to overwrite probe evidence: " + path); File.WriteAllBytes(path, bytes);
            return new Payload { path = label + "/" + name, sha256 = Hash(bytes), bytes = bytes.Length, count = count, components = components, scalarType = type };
        }
        static byte[] ReadPayload(Payload p, string root, int components)
        {
            Need(p != null && p.components == components && p.count > 0, "Incomplete source payload descriptor.");
            string path = root == null ? p.path : Path.Combine(root, p.path); byte[] bytes = File.ReadAllBytes(path);
            Need(bytes.Length == p.count * components * 4 && Hash(bytes) == p.sha256, "Source payload length/hash changed: " + path); return bytes;
        }
        static Vector3 SourcePosition(int v) { Need(v >= 0 && v < sourceP.Length, "Native index exceeds vertex count."); var p = sourceP[v]; return new Vector3(-p.x, p.z, p.y); }
        static string PositionKey(Vector3 p) { Need(Finite(p.x) && Finite(p.y) && Finite(p.z), "Nonfinite source/imported position."); return Bits(p.x == 0 ? 0 : p.x) + Bits(p.y == 0 ? 0 : p.y) + Bits(p.z == 0 ? 0 : p.z); }
        static string TriangleKey(Vector3 a, Vector3 b, Vector3 c) { string x = PositionKey(a), y = PositionKey(b), z = PositionKey(c); return new[] { x + y + z, y + z + x, z + x + y }.OrderBy(s => s, StringComparer.Ordinal).First(); }
        static bool Exact(Vector3 a, Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;
        static double NormalError(Vector3 native, Vector3 actual)
        {
            double x = -native.x, y = native.z, z = native.y, a = actual.x, b = actual.y, c = actual.z; Normalize(ref x, ref y, ref z); Normalize(ref a, ref b, ref c);
            return Math.Max(Math.Abs(x - a), Math.Max(Math.Abs(y - b), Math.Abs(z - c)));
        }
        static double Angle(Vector4 a, Vector4 b)
        {
            Need(Finite(a.w) && Finite(b.w), "Nonfinite tangent handedness."); double x = a.x, y = a.y, z = a.z, i = b.x, j = b.y, k = b.z;
            Normalize(ref x, ref y, ref z); Normalize(ref i, ref j, ref k); return Math.Acos(Math.Max(-1, Math.Min(1, x * i + y * j + z * k))) * 180 / Math.PI;
        }
        static void Normalize(ref double x, ref double y, ref double z) { double length = Math.Sqrt(x * x + y * y + z * z); Need(length > 0 && !double.IsNaN(length) && !double.IsInfinity(length), "Degenerate/nonfinite source/imported basis."); x /= length; y /= length; z /= length; }
        static string Bits(float value) => BitConverter.ToUInt32(BitConverter.GetBytes(value), 0).ToString("X8");
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool SameBits(Vector4 a, Vector4 b) => VBytes(new[] { a }).SequenceEqual(VBytes(new[] { b }));
        static bool SameBits(Vector3 a, Vector3 b) => VBytes(new[] { a }).SequenceEqual(VBytes(new[] { b }));
        static bool SameBits(Matrix4x4 a, Matrix4x4 b) => Enumerable.Range(0, 16).All(i => Bits(a[i]) == Bits(b[i]));
        static Vector3[] V3(byte[] b) { var v = new Vector3[b.Length / 12]; for (int i = 0; i < v.Length; i++) v[i] = new Vector3(BitConverter.ToSingle(b, i * 12), BitConverter.ToSingle(b, i * 12 + 4), BitConverter.ToSingle(b, i * 12 + 8)); return v; }
        static Vector2[] V2(byte[] b) { var v = new Vector2[b.Length / 8]; for (int i = 0; i < v.Length; i++) v[i] = new Vector2(BitConverter.ToSingle(b, i * 8), BitConverter.ToSingle(b, i * 8 + 4)); return v; }
        static byte[] VBytes(Vector3[] a) => Bytes(w => { foreach (var v in a) { w.Write(v.x); w.Write(v.y); w.Write(v.z); } });
        static byte[] VBytes(Vector2[] a) => Bytes(w => { foreach (var v in a) { w.Write(v.x); w.Write(v.y); } });
        static byte[] VBytes(Vector4[] a) => Bytes(w => { foreach (var v in a) { w.Write(v.x); w.Write(v.y); w.Write(v.z); w.Write(v.w); } });
        static byte[] IBytes(int[] a) => Bytes(w => { foreach (int value in a) w.Write(value); });
        static byte[] Bytes(Action<BinaryWriter> write) { using (var memory = new MemoryStream()) { using (var writer = new BinaryWriter(memory, Encoding.UTF8, true)) write(writer); return memory.ToArray(); } }
        static float[] BoundsValues(Bounds b) => new[] { b.center.x, b.center.y, b.center.z, b.extents.x, b.extents.y, b.extents.z };
        static Proof ProofOf(string path) { Need(File.Exists(path), "Missing probe input: " + path); return new Proof { path = Path.GetFullPath(path), bytes = new FileInfo(path).Length, sha256 = Hash(File.ReadAllBytes(path)) }; }
        static void Verify(Proof proof) { Need(proof != null && File.Exists(proof.path) && new FileInfo(proof.path).Length == proof.bytes && Hash(File.ReadAllBytes(proof.path)) == proof.sha256, "Changed probe input proof: " + proof?.path); }
        static T Read<T>(string path) => JsonUtility.FromJson<T>(File.ReadAllText(path));
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
        static Exception Combine(Exception a, Exception b) => a == null ? b : new AggregateException(a, b);
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
