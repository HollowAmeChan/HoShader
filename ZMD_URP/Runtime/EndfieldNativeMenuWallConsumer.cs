using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Original menu-wall pixel consumer with explicit raw constant buffers and controlled varyings.
    /// This is not the original vertex shader or a freely movable stage-material implementation.
    /// Render state and sampler modes here are declared study controls, not recovered game state.
    /// </summary>
    public sealed class EndfieldNativeMenuWallConsumer : IDisposable
    {
        public enum ControlledMainSampler { LinearClamp = 0, LinearRepeat = 1 }
        static readonly string[] Names = { "EndfieldWallViewCB", "EndfieldWallGlobalCB", "EndfieldWallDrawCB", "EndfieldWallMaterialCB", "EFW_ControlCB" };
        static readonly int[] Bytes = { 448, 1760, 65360, 464, 96 };
        readonly ComputeBuffer[] constants = new ComputeBuffer[5];
        Material material;
        bool disposed;
        public bool IsDisposed => disposed;

        /// <param name="view">Original PS b0 declared prefix (448 bytes).</param>
        /// <param name="globals">Original PS b1 declared prefix (1760 bytes).</param>
        /// <param name="draw">Original PS b2 declared prefix (65360 bytes).</param>
        /// <param name="properties">Original PS b3 declared prefix (464 bytes).</param>
        /// <param name="controlledVaryings">Six raw float4/uint4 control vectors; see native consumer fixture contract.</param>
        public EndfieldNativeMenuWallConsumer(Shader shader, byte[] view, byte[] globals, byte[] draw,
            byte[] properties, byte[] controlledVaryings, Texture main, Texture inkWashNoise)
        {
            if (shader == null || shader.name != "Hidden/HoShader/Endfield/NativeMenuWallConsumer") throw new ArgumentException("Supply the native menu-wall consumer shader.", nameof(shader));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) throw new NotSupportedException("This consumer route is validated on D3D11 only.");
            if (main == null || inkWashNoise == null || main.dimension != TextureDimension.Tex2D || inkWashNoise.dimension != TextureDimension.Tex2D)
                throw new ArgumentException("Both declared wall texture inputs must be explicit 2D resources.");
            byte[][] raw = { view, globals, draw, properties, controlledVaryings };
            for (int i = 0; i < raw.Length; i++) if (raw[i] == null || raw[i].Length != Bytes[i]) throw new ArgumentException("Exact native/control constant-buffer extent required for " + Names[i]);
            uint instance = BitConverter.ToUInt32(controlledVaryings, 80);
            if (instance > 254) throw new ArgumentException("Controlled instance index exceeds the original per-draw declaration.");
            try
            {
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Endfield original wall PS controlled consumer" };
                for (int i = 0; i < raw.Length; i++)
                {
                    uint[] words = new uint[raw[i].Length / 4]; Buffer.BlockCopy(raw[i], 0, words, 0, raw[i].Length);
                    constants[i] = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); constants[i].SetData(words);
                    material.SetConstantBuffer(Shader.PropertyToID(Names[i]), constants[i], 0, raw[i].Length);
                }
                material.SetTexture("_MainTex", main); material.SetTexture("_InkWashDistortNoiseTex", inkWashNoise);
            }
            catch { Dispose(); throw; }
        }

        /// <summary>Caller sets both MRTs/viewport. Retain this object and textures until GPU work/readbacks finish.</summary>
        public void RecordControlled(CommandBuffer commands, ControlledMainSampler mainSampler)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeMenuWallConsumer));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            int pass = (int)mainSampler; if (pass < 0 || pass > 1) throw new ArgumentOutOfRangeException(nameof(mainSampler));
            commands.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 3);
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
