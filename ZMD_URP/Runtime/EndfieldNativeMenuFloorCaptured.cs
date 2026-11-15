using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP
{
    /// <summary>Original source floor mesh and captured raw VS/PS CB entry.
    /// Uses fixed captured camera-relative/TAA projection. Live sampler/depth/
    /// blend state and live source texture pixels have not been established.</summary>
    public sealed class EndfieldNativeMenuFloorCaptured : IDisposable
    {
        readonly ComputeBuffer[] constants = new ComputeBuffer[6];
        readonly int firstPass;
        Material material;
        bool disposed;

        public EndfieldNativeMenuFloorCaptured(Shader shader, EndfieldNativeMenuFloorConsumer.NativePass pass,
            byte[][] vertexConstants, byte[][] pixelConstants, Texture sdf, Texture floorBase, Texture integratedScattering = null)
        {
            if (shader == null || shader.name != "Hidden/HoShader/Endfield/NativeMenuFloorCaptured") throw new ArgumentException("Supply the captured floor shader.", nameof(shader));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) throw new NotSupportedException("Captured floor contract is D3D11 only.");
            bool forward = pass == EndfieldNativeMenuFloorConsumer.NativePass.Forward87;
            if (!forward && pass != EndfieldNativeMenuFloorConsumer.NativePass.HGBuffer54) throw new ArgumentOutOfRangeException(nameof(pass));
            if (vertexConstants == null || vertexConstants.Length != 3 || pixelConstants == null || pixelConstants.Length != 3) throw new ArgumentException("Supply all three VS and PS raw CB prefixes.");
            if (sdf == null || floorBase == null || sdf.dimension != TextureDimension.Tex2D || floorBase.dimension != TextureDimension.Tex2D) throw new ArgumentException("Explicit source SDF/base 2D textures required.");
            if (integratedScattering != null && integratedScattering.dimension != TextureDimension.Tex3D) throw new ArgumentException("Integrated scattering must be 3D.");
            int[] sizes = forward ? new[] { 1312, 320, 65456, 720, 1408, 112 } : new[] { 1312, 320, 65456, 448, 448, 112 };
            string prefix = forward ? "EFF87" : "EFF54";
            string[] names = { "EFFV_RawCB0", "EFFV_RawCB1", "EFFV_RawCB2", prefix + "_RawCB0", prefix + "_RawCB1", prefix + "_RawCB2" };
            var raw = new byte[6][]; Array.Copy(vertexConstants, raw, 3); Array.Copy(pixelConstants, 0, raw, 3, 3);
            for (int i = 0; i < raw.Length; i++) if (raw[i] == null || raw[i].Length != sizes[i]) throw new ArgumentException("Exact floor CB extent required: " + names[i]);
            SamePrefix(raw[0], raw[3], sizes[3]); SamePrefix(raw[1], raw[4], 320);
            if (forward && BitConverter.ToSingle(raw[4], 83 * 16 + 8) > 0 && integratedScattering == null) throw new ArgumentException("Enabled volumetric branch requires its explicit external 3D input.");
            firstPass = forward ? 2 : 0;
            try
            {
                material = new Material(shader) { name = "Original captured floor " + (int)pass, hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < raw.Length; i++)
                {
                    var words = new uint[raw[i].Length / 4]; Buffer.BlockCopy(raw[i], 0, words, 0, raw[i].Length);
                    constants[i] = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); constants[i].SetData(words);
                    material.SetConstantBuffer(Shader.PropertyToID(names[i]), constants[i], 0, raw[i].Length);
                }
                material.SetTexture("_EndfieldFloorSDF", sdf); material.SetTexture("_EndfieldFloorBase", floorBase);
                if (integratedScattering != null) material.SetTexture("_EndfieldFloorScattering", integratedScattering);
            }
            catch { Dispose(); throw; }
        }
        static void SamePrefix(byte[] a, byte[] b, int bytes) { for (int i = 0; i < bytes; i++) if (a[i] != b[i]) throw new ArgumentException("Shared captured VS/PS prefix differs at " + i); }
        /// <summary>Caller binds 5 MRTs for54 or2 for87 and exact captured viewport.
        /// Source mesh/texture and this object must survive until GPU completion.</summary>
        public void RecordCapturedMesh(CommandBuffer command, Mesh source, EndfieldNativeMenuFloorConsumer.ControlledSampler sampler)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeMenuFloorCaptured));
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (source == null || source.vertexCount != 4 || source.subMeshCount != 1 || source.GetTopology(0) != MeshTopology.Triangles || source.GetIndexCount(0) != 6) throw new ArgumentException("Supply original CharFloorEffect four-vertex/six-index mesh.");
            if (sampler != EndfieldNativeMenuFloorConsumer.ControlledSampler.LinearClamp && sampler != EndfieldNativeMenuFloorConsumer.ControlledSampler.LinearRepeat) throw new ArgumentOutOfRangeException(nameof(sampler));
            command.DrawMesh(source, Matrix4x4.identity, material, 0, firstPass + (int)sampler);
        }
        public void Dispose()
        {
            if (disposed) return; foreach (var c in constants) c?.Dispose();
            if (material != null) { if (Application.isPlaying) Object.Destroy(material); else Object.DestroyImmediate(material); }
            material = null; disposed = true;
        }
    }
}
