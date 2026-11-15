using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Research
{
    /// <summary>
    /// Research candidate only. Draws original-space captured vertex channels using
    /// the complete original PS and an explicitly identified original-VS adapter.
    /// It is not compatible with an already Unity-skinned FBX mesh. No fallback
    /// maps, synthesized previous pose, normal normalization, or Animator palette
    /// conversion is performed. Unity import/draw and original-VS parity are pending.
    /// </summary>
    public sealed class EndfieldNativeSceneInputCandidateV3 : IDisposable
    {
        [Serializable] public sealed class FileId { public string path, sha256; public int bytes; }
        [Serializable] public sealed class Stream { public string attribute, format; public int dimension, stream, stride; public FileId data; }
        [Serializable] public sealed class MeshSpec { public int vertexCount, indexCount; public string indexFormat; public Stream[] streams; public FileId indices; }
        [Serializable] public sealed class Constant { public string stage, name; public int slot, declaredBytes, capturedBytes; public FileId data; }
        [Serializable] public sealed class Row
        {
            public int @event, observedStencilReference, stencilReadMask, stencilWriteMask;
            public string shaderName, stencilCompare;
            public MeshSpec mesh; public Constant[] constants; public FileId skinMatrices;
            public int[] requiredTextureSlots;
        }
        [Serializable] sealed class Manifest { public string schema, status; public Row[] rows; }
        struct UInt4 { public uint x, y, z, w; }

        readonly List<ComputeBuffer> ownedConstants = new List<ComputeBuffer>();
        readonly Constant[] definitions;
        readonly ComputeBuffer palette;
        readonly int paletteBytes;
        readonly Material material;
        readonly Mesh sourceMesh;
        bool disposed;

        public Row Contract { get; }
        public Mesh SourceMesh => sourceMesh;
        public Material SourceMaterial => material;

        /// <param name="sourceTextures">Every declared PS slot, with source identity
        /// independently checked by the caller. There are no default texture inputs.</param>
        /// <param name="sourceCull">Explicit source material Cull, not a guessed default.</param>
        public EndfieldNativeSceneInputCandidateV3(FileId frozenManifest, int sourceEvent,
            Shader importedCandidate, CullMode sourceCull, Texture[] sourceTextures)
        {
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || !SystemInfo.usesReversedZBuffer)
                throw new NotSupportedException("This candidate declares the reversed-Z D3D11 source contract.");
            var manifest = JsonUtility.FromJson<Manifest>(System.Text.Encoding.UTF8.GetString(Read(frozenManifest)));
            if (manifest == null || manifest.schema != "endfield-native-scene-input-producer-candidate-v1" || manifest.status != "CPU_PREPARED_NOT_UNITY_VALIDATED")
                throw new InvalidDataException("Supply the separately frozen Research manifest.");
            Contract = manifest.rows.Single(x => x.@event == sourceEvent);
            if (sourceEvent < 42 || sourceEvent > 49 || importedCandidate == null || importedCandidate.name != Contract.shaderName)
                throw new ArgumentException("Supply the exact prepared event shader.");
            if (sourceCull != CullMode.Off && sourceCull != CullMode.Front && sourceCull != CullMode.Back)
                throw new ArgumentOutOfRangeException(nameof(sourceCull));
            if (sourceTextures == null || sourceTextures.Length != Contract.requiredTextureSlots.Max() + 1)
                throw new ArgumentException("Supply the complete explicit texture-slot array.");
            foreach (int slot in Contract.requiredTextureSlots)
                if (sourceTextures[slot] == null || sourceTextures[slot].dimension != TextureDimension.Tex2D)
                    throw new ArgumentException("Missing source Texture2D slot " + slot);
            definitions = Contract.constants;
            try
            {
                sourceMesh = CreateSourceMesh(Contract.mesh, sourceEvent);
                material = new Material(importedCandidate) { name = "Research original input event " + sourceEvent, hideFlags = HideFlags.HideAndDontSave };
                material.SetInt("_SourceCull", (int)sourceCull);
                material.SetInt("_SourceStencilRef", Contract.observedStencilReference);
                foreach (int slot in Contract.requiredTextureSlots) material.SetTexture("_EFTexture" + slot, sourceTextures[slot]);
                foreach (var c in definitions)
                {
                    byte[] raw = Read(c.data);
                    if (raw.Length != c.capturedBytes || raw.Length < c.declaredBytes || raw.Length % 16 != 0 || raw.Length > 65536)
                        throw new InvalidDataException("Constant extent mismatch: " + c.name);
                    uint[] words = Words(raw);
                    var buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant);
                    ownedConstants.Add(buffer); buffer.SetData(words);
                    material.SetConstantBuffer(Shader.PropertyToID(c.name), buffer, 0, raw.Length);
                }
                byte[] skin = Read(Contract.skinMatrices); paletteBytes = skin.Length;
                UInt4[] rows = PaletteRows(skin);
                palette = new ComputeBuffer(rows.Length, 16, ComputeBufferType.Structured);
                palette.SetData(rows); material.SetBuffer("EF_SourceSkinMatrices", palette);
            }
            catch { Dispose(); throw; }
        }

        /// <summary>
        /// Caller supplies all original current/previous rows. Do not call until
        /// prior GPU commands have finished consuming these buffers. Updating raw
        /// rows is explicit and does not assert that an Animator conversion is valid.
        /// </summary>
        public void UploadSourcePose(byte[][] allConstantsInManifestOrder, byte[] completeCurrentAndPreviousPalette)
        {
            RequireAlive();
            if (allConstantsInManifestOrder == null || allConstantsInManifestOrder.Length != definitions.Length
                || completeCurrentAndPreviousPalette == null || completeCurrentAndPreviousPalette.Length != paletteBytes)
                throw new ArgumentException("Complete exact-size source pose is required.");
            for (int i = 0; i < definitions.Length; i++)
                if (allConstantsInManifestOrder[i] == null || allConstantsInManifestOrder[i].Length != definitions[i].capturedBytes)
                    throw new ArgumentException("All constants must be validated before mutation.");
            for (int i = 0; i < definitions.Length; i++) ownedConstants[i].SetData(Words(allConstantsInManifestOrder[i]));
            palette.SetData(PaletteRows(completeCurrentAndPreviousPalette));
        }

        /// <summary>
        /// Caller binds five exact MRTs and native full D32S8, supplies an explicit
        /// viewport and controls/restores invert-culling. Raw matrices include camera,
        /// object, previous object, and jitter; Unity camera matrices are not substituted.
        /// This records exactly one instance with instanceID/baseInstance zero.
        /// </summary>
        public void Record(CommandBuffer commands)
        {
            RequireAlive();
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            commands.DrawMesh(sourceMesh, Matrix4x4.identity, material, 0, 0);
        }

        static Mesh CreateSourceMesh(MeshSpec spec, int sourceEvent)
        {
            if (spec == null || spec.vertexCount <= 0 || spec.indexCount <= 0 || spec.indexCount % 3 != 0 || spec.indexFormat != "UInt16")
                throw new InvalidDataException("Invalid source mesh extent/topology.");
            var streams = spec.streams.OrderBy(x => x.stream).ToArray();
            if (!streams.Select(x => x.stream).SequenceEqual(Enumerable.Range(0, streams.Length))) throw new InvalidDataException("Dense source streams are required.");
            var data = streams.Select(s => Read(s.data)).ToArray();
            for (int i = 0; i < data.Length; i++) if (data[i].Length != spec.vertexCount * streams[i].stride) throw new InvalidDataException("Source stream extent mismatch.");
            byte[] indexBytes = Read(spec.indices);
            if (indexBytes.Length != spec.indexCount * 2) throw new InvalidDataException("Index extent mismatch.");
            var indices = new ushort[spec.indexCount]; Buffer.BlockCopy(indexBytes, 0, indices, 0, indexBytes.Length);
            if (indices.Any(i => i >= spec.vertexCount)) throw new InvalidDataException("Source index out of range.");
            // Unity Mesh supports at most four streams. Interleave unchanged source
            // attribute bytes into its documented Position/Normal/Tangent, UV, skin
            // three-stream layout. No attribute conversion or normalization occurs.
            int Group(Stream s) => s.attribute == "Position" || s.attribute == "Normal" || s.attribute == "Tangent" ? 0
                : s.attribute == "BlendWeight" || s.attribute == "BlendIndices" ? 2 : 1;
            var descriptors = streams.Select(s => new VertexAttributeDescriptor((VertexAttribute)Enum.Parse(typeof(VertexAttribute), s.attribute),
                (VertexAttributeFormat)Enum.Parse(typeof(VertexAttributeFormat), s.format), s.dimension, Group(s))).ToArray();
            var interleaved = new byte[3][];
            for (int g = 0; g < 3; g++)
            {
                int stride = streams.Where(s => Group(s) == g).Sum(s => s.stride);
                interleaved[g] = new byte[checked(stride * spec.vertexCount)];
                int elementOffset = 0;
                for (int i = 0; i < streams.Length; i++) if (Group(streams[i]) == g)
                {
                    for (int vertex = 0; vertex < spec.vertexCount; vertex++)
                        Buffer.BlockCopy(data[i], vertex * streams[i].stride, interleaved[g], vertex * stride + elementOffset, streams[i].stride);
                    elementOffset += streams[i].stride;
                }
            }
            var mesh = new Mesh { name = "Original source-space captured input " + sourceEvent, hideFlags = HideFlags.HideAndDontSave };
            try
            {
                mesh.SetVertexBufferParams(spec.vertexCount, descriptors);
                for (int i = 0; i < interleaved.Length; i++) mesh.SetVertexBufferData(interleaved[i], 0, 0, interleaved[i].Length, i, MeshUpdateFlags.DontRecalculateBounds);
                mesh.SetIndexBufferParams(spec.indexCount, IndexFormat.UInt16);
                mesh.SetIndexBufferData(indices, 0, 0, indices.Length, MeshUpdateFlags.DontRecalculateBounds);
                mesh.subMeshCount = 1;
                // Command-buffer DrawMesh is explicit. This generous transient bound
                // does not alter source positions or claim a captured culling volume.
                var bound = new Bounds(Vector3.zero, Vector3.one * 100000f);
                mesh.SetSubMesh(0, new SubMeshDescriptor(0, spec.indexCount, MeshTopology.Triangles) { vertexCount = spec.vertexCount, bounds = bound }, MeshUpdateFlags.DontRecalculateBounds);
                mesh.bounds = bound;
                return mesh;
            }
            catch { Destroy(mesh); throw; }
        }

        static uint[] Words(byte[] bytes) { var words = new uint[bytes.Length / 4]; Buffer.BlockCopy(bytes, 0, words, 0, bytes.Length); return words; }
        static UInt4[] PaletteRows(byte[] bytes)
        {
            if (bytes.Length == 0 || bytes.Length % 16 != 0) throw new ArgumentException("Structured palette stride must be16.");
            var values = Words(bytes); var rows = new UInt4[values.Length / 4];
            for (int i = 0; i < rows.Length; i++) rows[i] = new UInt4 { x = values[i * 4], y = values[i * 4 + 1], z = values[i * 4 + 2], w = values[i * 4 + 3] };
            return rows;
        }
        static byte[] Read(FileId file)
        {
            if (file == null || string.IsNullOrEmpty(file.path) || string.IsNullOrEmpty(file.sha256)) throw new InvalidDataException("Explicit frozen identity required.");
            byte[] bytes = File.ReadAllBytes(file.path);
            using (var hash = SHA256.Create())
                if (bytes.Length != file.bytes || !string.Equals(BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", ""), file.sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Frozen source identity mismatch: " + file.path);
            return bytes;
        }
        void RequireAlive() { if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeSceneInputCandidateV3)); }
        static void Destroy(Object value) { if (value != null) { if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value); } }
        public void Dispose()
        {
            if (disposed) return;
            foreach (var c in ownedConstants) c.Dispose(); palette?.Dispose(); Destroy(material); Destroy(sourceMesh); disposed = true;
        }
    }

    /// <summary>Exact source target formats, without a Renderer Feature or camera hook.
    /// Allocation/clear/draw are still untested Unity candidate operations.</summary>
    public sealed class EndfieldNativeSceneInputTargetsV3 : IDisposable
    {
        public readonly RenderTexture[] Colors = new RenderTexture[5];
        public readonly RenderTexture DepthStencil;
        public RenderTexture PackedNormal => Colors[3];
        public RenderTexture PackedMotion => Colors[1];
        bool disposed;
        public EndfieldNativeSceneInputTargetsV3()
        {
            var formats = new[] { GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormat.A2B10G10R10_UNormPack32,
                GraphicsFormat.A2B10G10R10_UNormPack32, GraphicsFormat.A2B10G10R10_UNormPack32, GraphicsFormat.R8G8B8A8_SRGB };
            try
            {
                for (int i = 0; i < Colors.Length; i++) Colors[i] = Create(formats[i], GraphicsFormat.None, "Original input MRT" + i);
                DepthStencil = Create(GraphicsFormat.None, GraphicsFormat.D32_SFloat_S8_UInt, "Original input full native D32S8");
            }
            catch { Dispose(); throw; }
        }
        public void BindAndClear(CommandBuffer commands, Rect explicitViewport, uint initialStencil)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeSceneInputTargetsV3));
            if (commands == null || explicitViewport.width <= 0 || explicitViewport.height <= 0 || explicitViewport.xMin < 0 || explicitViewport.yMin < 0 || explicitViewport.xMax > 2560 || explicitViewport.yMax > 1600 || initialStencil > 255)
                throw new ArgumentException("Explicit in-bounds viewport and byte stencil required.");
            commands.SetRenderTarget(Colors.Select(c => new RenderTargetIdentifier(c)).ToArray(), DepthStencil);
            // Measured D3D11 reversed-Z: Unity clear1 maps to native far-depth0.
            commands.ClearRenderTarget(RTClearFlags.All, Color.clear, 1f, initialStencil);
            commands.SetViewport(explicitViewport);
        }
        static RenderTexture Create(GraphicsFormat color, GraphicsFormat depth, string name)
        {
            var texture = new RenderTexture(new RenderTextureDescriptor(2560, 1600) { graphicsFormat = color, depthStencilFormat = depth, stencilFormat = depth == GraphicsFormat.None ? GraphicsFormat.None : GraphicsFormat.R8_UInt,
                msaaSamples = 1, useMipMap = false, autoGenerateMips = false }) { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (!texture.Create() || texture.graphicsFormat != color || texture.depthStencilFormat != depth) { Object.DestroyImmediate(texture); throw new NotSupportedException("Exact source target format unavailable: " + name); }
            return texture;
        }
        public void Dispose()
        {
            if (disposed) return;
            foreach (var texture in Colors.Concat(new[] { DepthStencil })) if (texture != null) { texture.Release(); if (Application.isPlaying) Object.Destroy(texture); else Object.DestroyImmediate(texture); }
            disposed = true;
        }
    }
}
