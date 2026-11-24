using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace HoShader.ZMDTextureResearch.Editor
{
    /// <summary>
    /// Read-only exporter for local Endfield cloth UV/source bindings.
    /// Writes JSON only; it never marks, reimports, or saves source assets.
    /// Run with -executeMethod HoShader.ZMDTextureResearch.Editor.HoZmdReferenceUvExporter.Export.
    /// </summary>
    public static class HoZmdReferenceUvExporter
    {
        const string DefaultOutputRelative = "TestResults/HoZmdTextureResearch/SourceUvs";
        const string OutputEnvironmentVariable = "HOZMD_TEXTURE_RESEARCH_UV_OUTPUT";

        static readonly MeshSource[] MeshSources =
        {
            new MeshSource("Seraph", "S_actor_seraph_cloth_01_lod0",
                "Assets/EndfieldLocal/Seraph/Meshes/S_actor_seraph_cloth_01_lod0.asset",
                "Assets/EndfieldLocal/Seraph/Materials/M_actor_seraph_cloth_01.mat"),
            new MeshSource("Seraph", "S_actor_seraph_cloth_02_lod0",
                "Assets/EndfieldLocal/Seraph/Meshes/S_actor_seraph_cloth_02_lod0.asset",
                "Assets/EndfieldLocal/Seraph/Materials/M_actor_seraph_cloth_02.mat"),
            new MeshSource("Seraph", "S_actor_seraph_cloth_03_lod0",
                "Assets/EndfieldLocal/Seraph/Meshes/S_actor_seraph_cloth_03_lod0.asset",
                "Assets/EndfieldLocal/Seraph/Materials/M_actor_seraph_cloth_03.mat"),
            new MeshSource("Yvonne", "S_actor_yvonne_cloth_03_lod0",
                "Assets/EndfieldLocal/Yvonne/Meshes/S_actor_yvonne_cloth_03_lod0.asset",
                "Assets/EndfieldLocal/Yvonne/Materials/M_actor_yvonne_cloth_03.mat"),
            new MeshSource("Endministrator", "S_actor_endminf_cloth_01_lod0",
                "Assets/EndfieldPreview/Meshes/S_actor_endminf_cloth_01_lod0_NativeTangents.asset",
                "Assets/EndfieldPreview/Materials/M_actor_endminf_cloth_01_ZMD.mat")
        };

        static readonly PrefabSource[] PrefabSources =
        {
            new PrefabSource("Seraph", "Assets/EndfieldLocal/Seraph/Seraph.prefab"),
            new PrefabSource("Yvonne", "Assets/EndfieldLocal/Yvonne/YvonneFormal.prefab")
        };

        static readonly string[] MaterialFloatProperties =
        {
            "_SILK_STOCKINGS", "_SilkStockingsAdvance", "_SilkStockingsMinAffect", "_SilkStockingsMaxAffect",
            "_SilkStockingsAnisoDirection", "_SilkStockingsSpecularInt", "_SilkStockingsSpecularFalloff",
            "_SilkStockingsSpecularMinAtMinWetness", "_SilkStockingsSpecularValue", "_SilkStockingsWetness",
            "_CLEARCOAT", "_ClearCoat", "_ClearCoatSmoothness", "_ClearCoatMetallic", "_ClearCoatNormalMode",
            "_UsePackedMap", "_UseBumpMap", "_UseSpecRamp", "_ClothRsStrength", "_Roughness", "_Metallic"
        };

        static readonly string[] MaterialColorProperties =
        {
            "_SilkStockingsColor", "_SilkStockingsDryColor", "_SilkStockingsWetColor", "_ClearCoatColor"
        };

        sealed class MeshSource
        {
            public readonly string character;
            public readonly string name;
            public readonly string assetPath;
            public readonly string materialPath;

            public MeshSource(string character, string name, string assetPath, string materialPath)
            {
                this.character = character;
                this.name = name;
                this.assetPath = assetPath;
                this.materialPath = materialPath;
            }
        }

        sealed class PrefabSource
        {
            public readonly string character;
            public readonly string assetPath;

            public PrefabSource(string character, string assetPath)
            {
                this.character = character;
                this.assetPath = assetPath;
            }
        }

        [Serializable]
        sealed class ExportReport
        {
            public string schema = "hozmd-reference-uv-export-v1";
            public string exportedAtLocal;
            public string unityVersion;
            public string projectRoot;
            public string outputDirectory;
            public string assetDatabaseReadOnlyPolicy = "AssetDatabase.LoadAssetAtPath and PrefabUtility.LoadPrefabContents only; no source mesh/material/importer is modified, saved, or reimported.";
            public string meshReadPolicy = "Use Mesh.uv/GetTriangles when Mesh.isReadable; otherwise try Mesh.AcquireReadOnlyMeshData and decode UV0 from its vertex stream. If both paths fail, emit explicit unavailable status and reason.";
            public MeshRecord[] meshes;
            public PrefabRecord[] prefabs;
            public string status;
            public string[] warnings;
        }

        [Serializable]
        sealed class MeshRecord
        {
            public string character;
            public string meshName;
            public string meshAssetPath;
            public string meshGuid;
            public long meshLocalFileId;
            public bool meshReadable;
            public int vertexCount;
            public int subMeshCount;
            public string uv0Status;
            public string uv0ReadMethod;
            public string uv0ReadError;
            public string uv0Encoding;
            public float[] uv0;
            public string triangleIndexSemantics;
            public SubMeshRecord[] subMeshes;
            public MaterialRecord[] materials;
            public AssociationRecord association;
        }

        [Serializable]
        sealed class SubMeshRecord
        {
            public int subMeshIndex;
            public string topology;
            public int indexStart;
            public int indexCount;
            public int baseVertex;
            public string indexFormat;
            public int[] triangleIndices;
            public int nonTriangleIndexCount;
            public string indexStatus;
            public string indexError;
        }

        [Serializable]
        sealed class AssociationRecord
        {
            public string status;
            public string explanation;
            public RendererRecord[] renderers;
        }

        [Serializable]
        sealed class RendererRecord
        {
            public string prefabPath;
            public string hierarchyPath;
            public string rendererType;
            public string meshName;
            public string meshAssetPath;
            public string meshGuid;
            public long meshLocalFileId;
            public MaterialSlotRecord[] materialSlots;
        }

        [Serializable]
        sealed class MaterialSlotRecord
        {
            public int slot;
            public string materialName;
            public string materialAssetPath;
            public string materialGuid;
        }

        [Serializable]
        sealed class PrefabRecord
        {
            public string character;
            public string prefabPath;
            public string prefabGuid;
            public string loadStatus;
            public string loadError;
            public RendererRecord[] renderers;
        }

        [Serializable]
        sealed class MaterialRecord
        {
            public string status;
            public string materialName;
            public string materialAssetPath;
            public string materialGuid;
            public long materialLocalFileId;
            public string shaderName;
            public string shaderAssetPath;
            public string shaderGuid;
            public string sourceFileSha256;
            public int renderQueue;
            public string[] shaderKeywords;
            public string[] bindingEvidence;
            public TextureSlotRecord[] textureSlots;
            public FloatValueRecord[] silkAndCoatParameters;
            public ColorValueRecord[] silkAndCoatColors;
            public string note;
        }

        [Serializable]
        sealed class TextureSlotRecord
        {
            public string propertyName;
            public string textureName;
            public string textureType;
            public string textureAssetPath;
            public string textureGuid;
            public long textureLocalFileId;
            public int width;
            public int height;
            public string textureFormat;
            public string graphicsFormat;
            public bool srgb;
            public int mipCount;
            public string metadataStatus;
            public float scaleX;
            public float scaleY;
            public float offsetX;
            public float offsetY;
        }

        [Serializable]
        sealed class FloatValueRecord
        {
            public string propertyName;
            public float value;
        }

        [Serializable]
        sealed class ColorValueRecord
        {
            public string propertyName;
            public float r;
            public float g;
            public float b;
            public float a;
        }

        struct UvResult
        {
            public float[] uv;
            public string method;
            public string error;
        }

        struct SubMeshResult
        {
            public MeshTopology topology;
            public int indexStart;
            public int indexCount;
            public int baseVertex;
            public int[] indices;
            public string error;
        }

        [StructLayout(LayoutKind.Explicit)]
        struct FloatBits
        {
            [FieldOffset(0)] public uint unsigned;
            [FieldOffset(0)] public float single;
        }

        /// <summary>Batch entry point; does not open a scene or alter the current scene.</summary>
        public static void Export()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            RequireUniqueTestProject(projectRoot);

            var warnings = new List<string>();
            string outputDirectory = ResolveOutputDirectory(projectRoot);
            Directory.CreateDirectory(outputDirectory);

            PrefabRecord[] prefabRecords = ExportPrefabs(warnings);
            var meshRecords = new List<MeshRecord>(MeshSources.Length);
            foreach (MeshSource source in MeshSources)
                meshRecords.Add(ExportMeshAndMaterial(source, prefabRecords, warnings));

            ExportReport report = new ExportReport
            {
                exportedAtLocal = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffK"),
                unityVersion = Application.unityVersion,
                projectRoot = projectRoot,
                outputDirectory = outputDirectory,
                meshes = meshRecords.ToArray(),
                prefabs = prefabRecords,
                status = CountFailures(meshRecords, prefabRecords) == 0 ? "PASS" : "PARTIAL",
                warnings = warnings.ToArray()
            };

            string outputPath = Path.Combine(outputDirectory, "source-uv-bindings.json");
            File.WriteAllText(outputPath, JsonUtility.ToJson(report, true) + Environment.NewLine, new UTF8Encoding(false));
            Debug.Log("HoZmd reference UV/source binding export " + report.status + ": " + outputPath
                + " | meshes=" + meshRecords.Count + " | warnings=" + warnings.Count);
        }

        static void RequireUniqueTestProject(string projectRoot)
        {
            string normalized = projectRoot.Replace('\\', '/').TrimEnd('/');
            const string expectedSuffix = "/Tests~/ZMD_viewer/UnityProject";
            if (!normalized.EndsWith(expectedSuffix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("This exporter is restricted to HoShader/Tests~/ZMD_viewer/UnityProject. Current project: " + normalized);
        }

        static string ResolveOutputDirectory(string projectRoot)
        {
            string configured = Environment.GetEnvironmentVariable(OutputEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(configured))
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                return Path.GetFullPath(Path.Combine(projectRoot,
                    DefaultOutputRelative.Replace('/', Path.DirectorySeparatorChar), stamp));
            }

            string expanded = Environment.ExpandEnvironmentVariables(configured.Trim());
            return Path.GetFullPath(Path.IsPathRooted(expanded)
                ? expanded
                : Path.Combine(projectRoot, expanded));
        }

        static PrefabRecord[] ExportPrefabs(List<string> warnings)
        {
            var records = new List<PrefabRecord>(PrefabSources.Length);
            foreach (PrefabSource source in PrefabSources)
            {
                var record = new PrefabRecord
                {
                    character = source.character,
                    prefabPath = source.assetPath,
                    prefabGuid = AssetDatabase.AssetPathToGUID(source.assetPath),
                    loadStatus = "unavailable",
                    renderers = new RendererRecord[0]
                };

                if (!File.Exists(PhysicalAssetPath(source.assetPath)))
                {
                    record.loadError = "Prefab asset path does not exist in this project.";
                    warnings.Add(source.character + " prefab unavailable: " + source.assetPath);
                    records.Add(record);
                    continue;
                }

                GameObject root = null;
                try
                {
                    root = PrefabUtility.LoadPrefabContents(source.assetPath);
                    if (root == null) throw new InvalidDataException("PrefabUtility returned null root.");
                    Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                    var rendererRecords = new List<RendererRecord>(renderers.Length);
                    foreach (Renderer renderer in renderers)
                        rendererRecords.Add(DescribeRenderer(source.assetPath, root.transform, renderer));
                    record.renderers = rendererRecords.ToArray();
                    record.loadStatus = "loaded-read-only";
                }
                catch (Exception exception)
                {
                    record.loadError = exception.GetType().Name + ": " + exception.Message;
                    warnings.Add(source.character + " prefab load failed: " + record.loadError);
                }
                finally
                {
                    if (root != null) PrefabUtility.UnloadPrefabContents(root);
                }

                records.Add(record);
            }
            return records.ToArray();
        }

        static MeshRecord ExportMeshAndMaterial(MeshSource source, PrefabRecord[] prefabs,
            List<string> warnings)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(source.assetPath);
            var record = new MeshRecord
            {
                character = source.character,
                meshName = source.name,
                meshAssetPath = source.assetPath,
                meshGuid = AssetDatabase.AssetPathToGUID(source.assetPath),
                meshReadable = mesh != null && mesh.isReadable,
                vertexCount = mesh != null ? mesh.vertexCount : 0,
                subMeshCount = mesh != null ? mesh.subMeshCount : 0,
                uv0Status = "unavailable",
                uv0ReadMethod = "not-read",
                uv0Encoding = "flat float array in vertex order: [u0,v0,u1,v1,...]; Unity mesh UV coordinates are preserved without image-origin flipping",
                uv0 = new float[0],
                triangleIndexSemantics = "Each submesh triangleIndices is a flattened triangle list; indices are vertex-array indices with baseVertex applied.",
                subMeshes = new SubMeshRecord[0],
                materials = new MaterialRecord[0]
            };

            if (mesh == null)
            {
                record.uv0ReadError = "Mesh asset was not found or did not load as UnityEngine.Mesh.";
                warnings.Add(source.character + " mesh unavailable: " + source.assetPath);
            }
            else
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out record.meshGuid, out record.meshLocalFileId);
                UvResult uv = ReadUv0(mesh);
                record.uv0 = uv.uv ?? new float[0];
                record.uv0ReadMethod = uv.method;
                record.uv0ReadError = uv.error;
                record.uv0Status = uv.error == null ? (record.uv0.Length == mesh.vertexCount * 2 ? "complete" : "missing-or-short") : "unavailable";
                if (uv.error != null) warnings.Add(source.name + " UV0 unavailable: " + uv.error);

                record.subMeshes = ReadSubMeshes(mesh, warnings, source.name);
            }

            record.association = FindAssociation(source, record.meshGuid, record.meshLocalFileId, prefabs);
            record.materials = ExportMaterials(source, record.association, warnings);
            return record;
        }

        static UvResult ReadUv0(Mesh mesh)
        {
            if (mesh.isReadable)
            {
                try
                {
                    Vector2[] uv = mesh.uv;
                    if (uv == null || uv.Length == 0)
                        return new UvResult { uv = new float[0], method = "Mesh.uv", error = "UV0 attribute is empty." };
                    var flattened = new float[uv.Length * 2];
                    for (int i = 0; i < uv.Length; i++)
                    {
                        flattened[i * 2] = uv[i].x;
                        flattened[i * 2 + 1] = uv[i].y;
                    }
                    return new UvResult { uv = flattened, method = "Mesh.uv", error = null };
                }
                catch (Exception exception)
                {
                    // If Unity reports readable but property access fails, still try its read-only mesh data view.
                    UvResult fallback = ReadUv0FromMeshData(mesh);
                    if (fallback.error == null) return fallback;
                    return new UvResult
                    {
                        uv = new float[0],
                        method = "Mesh.uv -> Mesh.AcquireReadOnlyMeshData",
                        error = exception.GetType().Name + ": " + exception.Message + "; fallback: " + fallback.error
                    };
                }
            }

            return ReadUv0FromMeshData(mesh);
        }

        static UvResult ReadUv0FromMeshData(Mesh mesh)
        {
            try
            {
                VertexAttributeDescriptor[] attributes = mesh.GetVertexAttributes();
                VertexAttributeDescriptor uvAttribute = default(VertexAttributeDescriptor);
                bool foundUv0 = false;
                foreach (VertexAttributeDescriptor attribute in attributes)
                {
                    if (attribute.attribute == VertexAttribute.TexCoord0)
                    {
                        uvAttribute = attribute;
                        foundUv0 = true;
                        break;
                    }
                }
                if (!foundUv0)
                    return new UvResult { uv = new float[0], method = "Mesh.AcquireReadOnlyMeshData", error = "Vertex layout has no TEXCOORD0 attribute." };
                if (uvAttribute.dimension < 2)
                    return new UvResult { uv = new float[0], method = "Mesh.AcquireReadOnlyMeshData", error = "TEXCOORD0 dimension is less than two." };

                using (Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(mesh))
                {
                    Mesh.MeshData data = dataArray[0];
                    int stream = uvAttribute.stream;
                    int stride = mesh.GetVertexBufferStride(stream);
                    int offset = mesh.GetVertexAttributeOffset(VertexAttribute.TexCoord0);
                    int componentBytes = FormatComponentByteSize(uvAttribute.format);
                    if (componentBytes <= 0)
                        return new UvResult { uv = new float[0], method = "Mesh.AcquireReadOnlyMeshData", error = "Unsupported TEXCOORD0 format: " + uvAttribute.format };
                    if (offset < 0 || stride <= 0 || offset + componentBytes * 2 > stride)
                        return new UvResult { uv = new float[0], method = "Mesh.AcquireReadOnlyMeshData", error = "Invalid TEXCOORD0 stream layout." };

                    NativeArray<byte> bytes = data.GetVertexData<byte>(stream);
                    if (bytes.Length < stride * mesh.vertexCount)
                        return new UvResult { uv = new float[0], method = "Mesh.AcquireReadOnlyMeshData", error = "Vertex stream is shorter than vertexCount * stride." };

                    var flattened = new float[mesh.vertexCount * 2];
                    for (int vertex = 0; vertex < mesh.vertexCount; vertex++)
                    {
                        int baseOffset = vertex * stride + offset;
                        flattened[vertex * 2] = ReadVertexComponent(bytes, baseOffset, uvAttribute.format);
                        flattened[vertex * 2 + 1] = ReadVertexComponent(bytes, baseOffset + componentBytes, uvAttribute.format);
                    }
                    return new UvResult { uv = flattened, method = "Mesh.AcquireReadOnlyMeshData/TEXCOORD0 " + uvAttribute.format, error = null };
                }
            }
            catch (Exception exception)
            {
                return new UvResult
                {
                    uv = new float[0],
                    method = "Mesh.AcquireReadOnlyMeshData",
                    error = exception.GetType().Name + ": " + exception.Message
                };
            }
        }

        static int FormatComponentByteSize(VertexAttributeFormat format)
        {
            switch (format)
            {
                case VertexAttributeFormat.Float32:
                case VertexAttributeFormat.UInt32:
                case VertexAttributeFormat.SInt32: return 4;
                case VertexAttributeFormat.Float16:
                case VertexAttributeFormat.UNorm16:
                case VertexAttributeFormat.SNorm16:
                case VertexAttributeFormat.UInt16:
                case VertexAttributeFormat.SInt16: return 2;
                case VertexAttributeFormat.UNorm8:
                case VertexAttributeFormat.SNorm8:
                case VertexAttributeFormat.UInt8:
                case VertexAttributeFormat.SInt8: return 1;
                default: return 0;
            }
        }

        static float ReadVertexComponent(NativeArray<byte> bytes, int offset, VertexAttributeFormat format)
        {
            switch (format)
            {
                case VertexAttributeFormat.Float32:
                    return new FloatBits { unsigned = ReadUInt32(bytes, offset) }.single;
                case VertexAttributeFormat.Float16:
                    ushort halfBits = ReadUInt16(bytes, offset);
                    return HalfToSingle(halfBits);
                case VertexAttributeFormat.UNorm8:
                    return bytes[offset] / 255f;
                case VertexAttributeFormat.SNorm8:
                    return Mathf.Max(unchecked((sbyte)bytes[offset]) / 127f, -1f);
                case VertexAttributeFormat.UNorm16:
                    return ReadUInt16(bytes, offset) / 65535f;
                case VertexAttributeFormat.SNorm16:
                    return Mathf.Max(unchecked((short)ReadUInt16(bytes, offset)) / 32767f, -1f);
                case VertexAttributeFormat.UInt8:
                    return bytes[offset];
                case VertexAttributeFormat.SInt8:
                    return unchecked((sbyte)bytes[offset]);
                case VertexAttributeFormat.UInt16:
                    return ReadUInt16(bytes, offset);
                case VertexAttributeFormat.SInt16:
                    return unchecked((short)ReadUInt16(bytes, offset));
                case VertexAttributeFormat.UInt32:
                    return ReadUInt32(bytes, offset);
                case VertexAttributeFormat.SInt32:
                    return unchecked((int)ReadUInt32(bytes, offset));
                default:
                    throw new NotSupportedException("Unsupported vertex attribute format " + format);
            }
        }

        static ushort ReadUInt16(NativeArray<byte> bytes, int offset)
        {
            return BitConverter.IsLittleEndian
                ? (ushort)(bytes[offset] | (bytes[offset + 1] << 8))
                : (ushort)((bytes[offset] << 8) | bytes[offset + 1]);
        }

        static float HalfToSingle(ushort bits)
        {
            float sign = (bits & 0x8000) == 0 ? 1f : -1f;
            int exponent = (bits >> 10) & 0x1f;
            int mantissa = bits & 0x03ff;
            if (exponent == 0)
                return sign * (mantissa / 1024f) * Mathf.Pow(2f, -14f);
            if (exponent == 0x1f)
                return mantissa == 0 ? sign * float.PositiveInfinity : float.NaN;
            return sign * (1f + mantissa / 1024f) * Mathf.Pow(2f, exponent - 15);
        }

        static uint ReadUInt32(NativeArray<byte> bytes, int offset)
        {
            if (BitConverter.IsLittleEndian)
                return (uint)(bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16) | (bytes[offset + 3] << 24));
            return (uint)((bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3]);
        }

        static SubMeshRecord[] ReadSubMeshes(Mesh mesh, List<string> warnings, string label)
        {
            var records = new List<SubMeshRecord>(mesh.subMeshCount);
            for (int subMeshIndex = 0; subMeshIndex < mesh.subMeshCount; subMeshIndex++)
            {
                try
                {
                    SubMeshResult result = mesh.isReadable
                        ? ReadSubMeshReadable(mesh, subMeshIndex)
                        : ReadSubMeshFromMeshData(mesh, subMeshIndex);
                    bool triangles = result.topology == MeshTopology.Triangles;
                    records.Add(new SubMeshRecord
                    {
                        subMeshIndex = subMeshIndex,
                        topology = result.topology.ToString(),
                        indexStart = result.indexStart,
                        indexCount = result.indexCount,
                        baseVertex = result.baseVertex,
                        indexFormat = mesh.indexFormat.ToString(),
                        triangleIndices = triangles ? result.indices : new int[0],
                        nonTriangleIndexCount = triangles ? 0 : result.indexCount,
                        indexStatus = result.error == null ? "complete" : "unavailable",
                        indexError = result.error
                    });
                    if (result.error != null) warnings.Add(label + " submesh " + subMeshIndex + " indices unavailable: " + result.error);
                }
                catch (Exception exception)
                {
                    string error = exception.GetType().Name + ": " + exception.Message;
                    records.Add(new SubMeshRecord
                    {
                        subMeshIndex = subMeshIndex,
                        topology = "unknown",
                        indexFormat = mesh.indexFormat.ToString(),
                        triangleIndices = new int[0],
                        indexStatus = "unavailable",
                        indexError = error
                    });
                    warnings.Add(label + " submesh " + subMeshIndex + " indices unavailable: " + error);
                }
            }
            return records.ToArray();
        }

        static SubMeshResult ReadSubMeshReadable(Mesh mesh, int subMeshIndex)
        {
            try
            {
                SubMeshDescriptor descriptor = mesh.GetSubMesh(subMeshIndex);
                int[] indices = mesh.GetIndices(subMeshIndex, true);
                return new SubMeshResult
                {
                    topology = descriptor.topology,
                    indexStart = descriptor.indexStart,
                    indexCount = descriptor.indexCount,
                    baseVertex = descriptor.baseVertex,
                    indices = indices,
                    error = null
                };
            }
            catch (Exception exception)
            {
                return new SubMeshResult { error = exception.GetType().Name + ": " + exception.Message };
            }
        }

        static SubMeshResult ReadSubMeshFromMeshData(Mesh mesh, int subMeshIndex)
        {
            try
            {
                using (Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(mesh))
                {
                    Mesh.MeshData data = dataArray[0];
                    SubMeshDescriptor descriptor = data.GetSubMesh(subMeshIndex);
                    int[] indices = new int[descriptor.indexCount];
                    if (mesh.indexFormat == IndexFormat.UInt16)
                    {
                        NativeArray<ushort> source = data.GetIndexData<ushort>();
                        for (int i = 0; i < indices.Length; i++)
                            indices[i] = source[descriptor.indexStart + i] + descriptor.baseVertex;
                    }
                    else
                    {
                        NativeArray<uint> source = data.GetIndexData<uint>();
                        for (int i = 0; i < indices.Length; i++)
                        {
                            uint index = source[descriptor.indexStart + i];
                            long adjusted = (long)index + descriptor.baseVertex;
                            if (adjusted < 0 || adjusted > int.MaxValue) throw new InvalidDataException("Adjusted UInt32 mesh index exceeds JSON Int32 range.");
                            indices[i] = (int)adjusted;
                        }
                    }
                    return new SubMeshResult
                    {
                        topology = descriptor.topology,
                        indexStart = descriptor.indexStart,
                        indexCount = descriptor.indexCount,
                        baseVertex = descriptor.baseVertex,
                        indices = indices,
                        error = null
                    };
                }
            }
            catch (Exception exception)
            {
                return new SubMeshResult { error = exception.GetType().Name + ": " + exception.Message };
            }
        }

        static MaterialRecord[] ExportMaterials(MeshSource source, AssociationRecord association,
            List<string> warnings)
        {
            var evidenceByMaterialPath = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            AddMaterialEvidence(evidenceByMaterialPath, source.materialPath,
                "candidate material path paired with this source mesh in exporter manifest; renderer binding must be confirmed below");

            if (association != null && association.renderers != null)
            {
                foreach (RendererRecord renderer in association.renderers)
                {
                    if (renderer.materialSlots == null) continue;
                    foreach (MaterialSlotRecord slot in renderer.materialSlots)
                    {
                        if (string.IsNullOrEmpty(slot.materialAssetPath)) continue;
                        AddMaterialEvidence(evidenceByMaterialPath, slot.materialAssetPath,
                            renderer.prefabPath + " :: " + renderer.hierarchyPath + " :: material slot " + slot.slot);
                    }
                }
            }

            var result = new List<MaterialRecord>(evidenceByMaterialPath.Count);
            foreach (KeyValuePair<string, List<string>> pair in evidenceByMaterialPath)
                result.Add(ExportMaterial(pair.Key, pair.Value.ToArray(), warnings));
            return result.ToArray();
        }

        static void AddMaterialEvidence(Dictionary<string, List<string>> evidenceByMaterialPath,
            string materialPath, string evidence)
        {
            if (string.IsNullOrEmpty(materialPath)) return;
            if (!evidenceByMaterialPath.TryGetValue(materialPath, out List<string> evidenceList))
            {
                evidenceList = new List<string>();
                evidenceByMaterialPath.Add(materialPath, evidenceList);
            }
            if (!evidenceList.Contains(evidence)) evidenceList.Add(evidence);
        }

        static MaterialRecord ExportMaterial(string materialPath, string[] bindingEvidence,
            List<string> warnings)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                warnings.Add("Material unavailable: " + materialPath);
                return new MaterialRecord
                {
                    status = "unavailable",
                    materialAssetPath = materialPath,
                    textureSlots = new TextureSlotRecord[0],
                    shaderKeywords = new string[0],
                    bindingEvidence = bindingEvidence,
                    silkAndCoatParameters = new FloatValueRecord[0],
                    silkAndCoatColors = new ColorValueRecord[0],
                    note = "Material was not loaded; associations remain unknown unless a prefab renderer match is found."
                };
            }

            string guid;
            long localId;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(material, out guid, out localId);
            string shaderPath = material.shader != null ? AssetDatabase.GetAssetPath(material.shader) : string.Empty;
            string shaderGuid = string.IsNullOrEmpty(shaderPath) ? string.Empty : AssetDatabase.AssetPathToGUID(shaderPath);
            string physicalMaterialPath = PhysicalAssetPath(materialPath);

            return new MaterialRecord
            {
                status = "loaded",
                materialName = material.name,
                materialAssetPath = materialPath,
                materialGuid = guid,
                materialLocalFileId = localId,
                shaderName = material.shader != null ? material.shader.name : string.Empty,
                shaderAssetPath = shaderPath,
                shaderGuid = shaderGuid,
                sourceFileSha256 = File.Exists(physicalMaterialPath) ? Sha256(File.ReadAllBytes(physicalMaterialPath)) : string.Empty,
                renderQueue = material.renderQueue,
                shaderKeywords = material.shaderKeywords,
                bindingEvidence = bindingEvidence,
                textureSlots = ExportTextureSlots(material),
                silkAndCoatParameters = ExportFloatParameters(material),
                silkAndCoatColors = ExportColorParameters(material),
                note = "Shader-declared texture properties are enumerated; null slots are retained with empty GUID/path and still report material ST."
            };
        }

        static TextureSlotRecord[] ExportTextureSlots(Material material)
        {
            if (material.shader == null) return new TextureSlotRecord[0];
            var slots = new List<TextureSlotRecord>();
            int count = ShaderUtil.GetPropertyCount(material.shader);
            for (int i = 0; i < count; i++)
            {
                if (ShaderUtil.GetPropertyType(material.shader, i) != ShaderUtil.ShaderPropertyType.TexEnv) continue;
                string propertyName = ShaderUtil.GetPropertyName(material.shader, i);
                Texture texture = material.GetTexture(propertyName);
                string texturePath = texture != null ? AssetDatabase.GetAssetPath(texture) : string.Empty;
                string textureGuid = string.IsNullOrEmpty(texturePath) ? string.Empty : AssetDatabase.AssetPathToGUID(texturePath);
                long textureLocalId = 0;
                if (texture != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(texture, out textureGuid, out textureLocalId);

                var slot = new TextureSlotRecord
                {
                    propertyName = propertyName,
                    textureName = texture != null ? texture.name : string.Empty,
                    textureType = texture != null ? texture.GetType().Name : string.Empty,
                    textureAssetPath = texturePath,
                    textureGuid = textureGuid,
                    textureLocalFileId = textureLocalId,
                    scaleX = material.GetTextureScale(propertyName).x,
                    scaleY = material.GetTextureScale(propertyName).y,
                    offsetX = material.GetTextureOffset(propertyName).x,
                    offsetY = material.GetTextureOffset(propertyName).y,
                    metadataStatus = texture != null ? "texture-resolved" : "null-slot"
                };

                Texture2D texture2D = texture as Texture2D;
                if (texture != null)
                {
                    slot.width = texture.width;
                    slot.height = texture.height;
                    slot.graphicsFormat = texture.graphicsFormat.ToString();
                    slot.srgb = GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat);
                    slot.mipCount = texture.mipmapCount;
                    if (texture2D != null)
                    {
                        slot.textureFormat = texture2D.format.ToString();
                        slot.metadataStatus = texture2D.isReadable ? "resolved-readable" : "resolved-imported-data";
                    }
                    else
                    {
                        slot.textureFormat = "not-Texture2D";
                    }
                }
                else
                {
                    slot.textureFormat = string.Empty;
                    slot.graphicsFormat = string.Empty;
                }
                slots.Add(slot);
            }
            return slots.ToArray();
        }

        static FloatValueRecord[] ExportFloatParameters(Material material)
        {
            var records = new List<FloatValueRecord>();
            foreach (string property in MaterialFloatProperties)
            {
                if (material.HasProperty(property))
                    records.Add(new FloatValueRecord { propertyName = property, value = material.GetFloat(property) });
            }
            return records.ToArray();
        }

        static ColorValueRecord[] ExportColorParameters(Material material)
        {
            var records = new List<ColorValueRecord>();
            foreach (string property in MaterialColorProperties)
            {
                if (!material.HasProperty(property)) continue;
                Color value = material.GetColor(property);
                records.Add(new ColorValueRecord
                {
                    propertyName = property,
                    r = value.r,
                    g = value.g,
                    b = value.b,
                    a = value.a
                });
            }
            return records.ToArray();
        }

        static RendererRecord DescribeRenderer(string prefabPath, Transform root, Renderer renderer)
        {
            Mesh mesh = null;
            SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
            if (skinned != null) mesh = skinned.sharedMesh;
            else
            {
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter != null) mesh = filter.sharedMesh;
            }

            string meshPath = mesh != null ? AssetDatabase.GetAssetPath(mesh) : string.Empty;
            string meshGuid = string.IsNullOrEmpty(meshPath) ? string.Empty : AssetDatabase.AssetPathToGUID(meshPath);
            long meshLocalId = 0;
            if (mesh != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out meshGuid, out meshLocalId);
            Material[] sharedMaterials = renderer.sharedMaterials;
            var slots = new MaterialSlotRecord[sharedMaterials.Length];
            for (int i = 0; i < sharedMaterials.Length; i++)
            {
                Material material = sharedMaterials[i];
                string materialPath = material != null ? AssetDatabase.GetAssetPath(material) : string.Empty;
                string materialGuid = string.IsNullOrEmpty(materialPath) ? string.Empty : AssetDatabase.AssetPathToGUID(materialPath);
                slots[i] = new MaterialSlotRecord
                {
                    slot = i,
                    materialName = material != null ? material.name : string.Empty,
                    materialAssetPath = materialPath,
                    materialGuid = materialGuid
                };
            }

            return new RendererRecord
            {
                prefabPath = prefabPath,
                hierarchyPath = GetHierarchyPath(root, renderer.transform),
                rendererType = renderer.GetType().Name,
                meshName = mesh != null ? mesh.name : string.Empty,
                meshAssetPath = meshPath,
                meshGuid = meshGuid,
                meshLocalFileId = meshLocalId,
                materialSlots = slots
            };
        }

        static AssociationRecord FindAssociation(MeshSource source, string targetMeshGuid,
            long targetLocalId, PrefabRecord[] prefabs)
        {
            var matches = new List<RendererRecord>();
            foreach (PrefabRecord prefab in prefabs)
            {
                if (!string.Equals(prefab.character, source.character, StringComparison.Ordinal)
                    || prefab.renderers == null) continue;
                foreach (RendererRecord renderer in prefab.renderers)
                {
                    bool exactGuid = !string.IsNullOrEmpty(targetMeshGuid)
                        && string.Equals(renderer.meshGuid, targetMeshGuid, StringComparison.OrdinalIgnoreCase);
                    bool exactLocalId = targetLocalId == 0 || renderer.meshLocalFileId == targetLocalId;
                    if (exactGuid && exactLocalId) matches.Add(CopyRendererRecord(renderer));
                }
            }

            if (matches.Count > 0)
            {
                return new AssociationRecord
                {
                    status = "confirmed-exact-mesh-asset-id",
                    explanation = "A renderer in the named character prefab references the same mesh asset GUID/local file ID. Its material slots are included per renderer.",
                    renderers = matches.ToArray()
                };
            }

            return new AssociationRecord
            {
                status = "unknown",
                explanation = "No exact mesh GUID/local file ID match was found in the expected character prefab. Filename or mesh-name similarity is not treated as association evidence.",
                renderers = new RendererRecord[0]
            };
        }

        static RendererRecord CopyRendererRecord(RendererRecord source)
        {
            var copy = new RendererRecord
            {
                prefabPath = source.prefabPath,
                hierarchyPath = source.hierarchyPath,
                rendererType = source.rendererType,
                meshName = source.meshName,
                meshAssetPath = source.meshAssetPath,
                meshGuid = source.meshGuid,
                meshLocalFileId = source.meshLocalFileId
            };
            if (source.materialSlots == null)
            {
                copy.materialSlots = new MaterialSlotRecord[0];
                return copy;
            }
            copy.materialSlots = new MaterialSlotRecord[source.materialSlots.Length];
            for (int i = 0; i < source.materialSlots.Length; i++)
            {
                MaterialSlotRecord slot = source.materialSlots[i];
                copy.materialSlots[i] = new MaterialSlotRecord
                {
                    slot = slot.slot,
                    materialName = slot.materialName,
                    materialAssetPath = slot.materialAssetPath,
                    materialGuid = slot.materialGuid
                };
            }
            return copy;
        }

        static string GetHierarchyPath(Transform root, Transform target)
        {
            var names = new List<string>();
            Transform current = target;
            while (current != null)
            {
                names.Add(current.name);
                if (current == root) break;
                current = current.parent;
            }
            names.Reverse();
            return string.Join("/", names.ToArray());
        }

        static int CountFailures(List<MeshRecord> meshes, PrefabRecord[] prefabs)
        {
            int failures = 0;
            foreach (MeshRecord mesh in meshes)
            {
                if (mesh.uv0Status != "complete") failures++;
                if (mesh.association == null || mesh.association.status == "unknown") failures++;
            }
            foreach (PrefabRecord prefab in prefabs)
                if (prefab.loadStatus != "loaded-read-only") failures++;
            return failures;
        }

        static string PhysicalAssetPath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..",
                assetPath.Replace('/', Path.DirectorySeparatorChar)));
        }

        static string Sha256(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) builder.Append(hash[i].ToString("x2"));
                return builder.ToString();
            }
        }
    }
}
