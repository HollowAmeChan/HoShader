using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>
    /// Explicit original VisibilitySH raster route for the fixed captured contract.
    /// This owns no camera inputs, clears, targets, CPU capsule animation or renderer
    /// feature. The caller supplies those contracts and retains resources to completion.
    /// </summary>
    public sealed class EndfieldNativeVisibilityCandidateV2Raster : IDisposable
    {
        static readonly string[] Names = {
            "EndfieldVisibilityTransformVariables", "EndfieldVisibilityShaderVariablesGlobal",
            "EndfieldVisibilitySHConstData", "EndfieldVisibilityCapsuleData"
        };
        static readonly int[] Extents = { 1536, 3328, 256, 6400 };
        readonly ComputeBuffer[] constants = new ComputeBuffer[4];
        readonly Matrix4x4[] identityInstances = new Matrix4x4[10];
        Material material;
        bool disposed;

        public EndfieldNativeVisibilityCandidateV2Raster(Shader shader, byte[][] capturedConstants,
            Texture fullResolutionDepth, Texture octahedralNormals, Texture originalLogShLut)
        {
            if (shader == null || shader.name != "Hidden/HoShader/Endfield/NativeVisibilitySHCandidatePrecise4")
                throw new ArgumentException("Supply the native VisibilitySH shader.", nameof(shader));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || !SystemInfo.supportsInstancing)
                throw new NotSupportedException("This fixed original raster route requires D3D11 instancing.");
            if (capturedConstants == null || capturedConstants.Length != 4)
                throw new ArgumentException("Supply four exact raw original constant windows.", nameof(capturedConstants));
            for (int i = 0; i < 4; i++)
                if (capturedConstants[i] == null || capturedConstants[i].Length != Extents[i])
                    throw new ArgumentException("Exact original CB extent required: " + Names[i]);
            RequireTexture(fullResolutionDepth, 2560, 1600, GraphicsFormat.R32_SFloat, "copied depth");
            RequireTexture(octahedralNormals, 2560, 1600, GraphicsFormat.A2B10G10R10_UNormPack32, "oct normal buffer");
            RequireTexture(originalLogShLut, 256, 1, GraphicsFormat.R8G8B8A8_UNorm, "Log-SH LUT");
            if (BitConverter.ToSingle(capturedConstants[3], 0) != 10f)
                throw new ArgumentException("The fixed native draw requires ten uploaded capsules.");
            try
            {
                material = new Material(shader) { name = "Endfield original VisibilitySH raster", hideFlags = HideFlags.HideAndDontSave, enableInstancing = true };
                for (int i = 0; i < 4; i++)
                {
                    var words = new uint[Extents[i] / 4]; Buffer.BlockCopy(capturedConstants[i], 0, words, 0, Extents[i]);
                    constants[i] = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); constants[i].SetData(words);
                    material.SetConstantBuffer(Shader.PropertyToID(Names[i]), constants[i], 0, Extents[i]);
                }
                material.SetTexture("_InputDepthTexture", fullResolutionDepth);
                material.SetTexture("_CameraDepthTexture", fullResolutionDepth);
                material.SetTexture("_GBufferTexture1", octahedralNormals);
                material.SetTexture("_LogSHLutTex", originalLogShLut);
                for (int i = 0; i < identityInstances.Length; i++) identityInstances[i] = Matrix4x4.identity;
            }
            catch { Dispose(); throw; }
        }

        static void RequireTexture(Texture texture, int width, int height, GraphicsFormat format, string label)
        {
            if (texture == null || texture.dimension != TextureDimension.Tex2D || texture.width != width || texture.height != height
                || texture.graphicsFormat != format || texture.mipmapCount != 1)
                throw new ArgumentException("Supply the exact linear, one-mip " + label + " input.");
        }

        /// <summary>Caller binds the half-resolution D32S8 depth target and viewport.</summary>
        public void RecordDepthMinimum(CommandBuffer commands)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeVisibilityCandidateV2Raster));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
        }

        /// <summary>Caller binds RGBA16F plus the preserved half-resolution D32S8 target.</summary>
        public void RecordCapsules(CommandBuffer commands, Mesh originalSphere)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeVisibilityCandidateV2Raster));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            if (originalSphere == null || originalSphere.vertexCount != 79 || originalSphere.subMeshCount != 1
                || originalSphere.GetTopology(0) != MeshTopology.Triangles || originalSphere.GetIndexCount(0) != 336)
                throw new ArgumentException("Supply the independently verified original pSphere1 mesh.", nameof(originalSphere));
            commands.DrawMeshInstancedProcedural(originalSphere, 0, material, 1, 10);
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
