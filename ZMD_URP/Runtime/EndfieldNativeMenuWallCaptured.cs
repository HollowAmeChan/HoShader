using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Isolated original event86 rigid mesh VS/PS route using explicit captured raw CBs.
    /// Captured camera-relative/TAA projection is fixed; Unity object/camera matrices are unused.
    /// Live skin resources and original sampler/raster/depth/blend state remain unverified.
    /// </summary>
    public sealed class EndfieldNativeMenuWallCaptured : IDisposable
    {
        public enum ControlledMainSampler { LinearClamp = 0, LinearRepeat = 1 }
        static readonly string[] Names = {
            "EndfieldWallVertexObjectCB", "EndfieldWallVertexViewCB", "EndfieldWallVertexGlobalCB", "EndfieldWallVertexDrawCB", "EndfieldWallVertexMaterialCB",
            "EndfieldWallViewCB", "EndfieldWallGlobalCB", "EndfieldWallDrawCB", "EndfieldWallMaterialCB"
        };
        static readonly int[] Extents = { 32, 1312, 1760, 65520, 304, 448, 1760, 65360, 464 };
        readonly ComputeBuffer[] constants = new ComputeBuffer[9];
        Material material;
        bool disposed;

        public EndfieldNativeMenuWallCaptured(Shader shader, byte[][] vertexConstants, byte[][] pixelConstants, Texture main, Texture noise)
        {
            if (shader == null || shader.name != "Hidden/HoShader/Endfield/NativeMenuWallCaptured") throw new ArgumentException("Supply the captured menu-wall shader.", nameof(shader));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) throw new NotSupportedException("The captured contract is validated on D3D11 only.");
            if (vertexConstants == null || vertexConstants.Length != 5 || pixelConstants == null || pixelConstants.Length != 4) throw new ArgumentException("Supply all five VS and four PS constant-buffer prefixes.");
            if (main == null || noise == null || main.dimension != TextureDimension.Tex2D || noise.dimension != TextureDimension.Tex2D) throw new ArgumentException("Both texture inputs must be explicit 2D resources.");
            var raw = new byte[9][]; Array.Copy(vertexConstants, raw, 5); Array.Copy(pixelConstants, 0, raw, 5, 4);
            for (int i = 0; i < raw.Length; i++) if (raw[i] == null || raw[i].Length != Extents[i]) throw new ArgumentException("Exact raw-CB extent required: " + Names[i]);
            if (BitConverter.ToUInt32(raw[3], 76) != 0) throw new ArgumentException("Only the proved captured rigid instance is supported; a skin SRV contract must be supplied separately.");
            SamePrefix(raw[1], raw[5], 448); SamePrefix(raw[2], raw[6], 1760); SamePrefix(raw[3], raw[7], 65360); SamePrefix(raw[4], raw[8], 304);
            try
            {
                material = new Material(shader) { name = "Endfield captured rigid menu-wall study", hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < raw.Length; i++)
                {
                    var words = new uint[raw[i].Length / 4]; Buffer.BlockCopy(raw[i], 0, words, 0, raw[i].Length);
                    constants[i] = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); constants[i].SetData(words);
                    material.SetConstantBuffer(Shader.PropertyToID(Names[i]), constants[i], 0, raw[i].Length);
                }
                material.SetTexture("_MainTex", main); material.SetTexture("_InkWashDistortNoiseTex", noise);
            }
            catch { Dispose(); throw; }
        }

        static void SamePrefix(byte[] vertex, byte[] pixel, int count)
        {
            for (int i = 0; i < count; i++) if (vertex[i] != pixel[i]) throw new ArgumentException("Captured shared VS/PS buffer prefixes differ at byte " + i);
        }

        /// <summary>Caller sets two MRTs and viewport. Retain this object, source mesh, and textures until GPU completion.</summary>
        public void RecordCapturedMesh(CommandBuffer commands, Mesh originalMesh, ControlledMainSampler mainSampler)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeMenuWallCaptured));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            if (originalMesh == null || originalMesh.vertexCount != 1028 || originalMesh.subMeshCount != 1 || originalMesh.GetTopology(0) != MeshTopology.Triangles || originalMesh.GetIndexCount(0) != 5400)
                throw new ArgumentException("Supply the independently verified event86 GeoSphere001 source mesh.", nameof(originalMesh));
            int pass = (int)mainSampler; if (pass < 0 || pass > 1) throw new ArgumentOutOfRangeException(nameof(mainSampler));
            commands.DrawMesh(originalMesh, Matrix4x4.identity, material, 0, pass);
        }

        public void Dispose()
        {
            if (disposed) return;
            foreach (var constant in constants) constant?.Dispose();
            if (material != null) { if (Application.isPlaying) Object.Destroy(material); else Object.DestroyImmediate(material); }
            material = null; disposed = true;
        }
    }
}
