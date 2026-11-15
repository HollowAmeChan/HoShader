using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Complete original menu-floor pixel programs, with explicit controlled
    /// varyings and raw CBs. This interface retains the original 3D integrated
    /// scattering input; it does not synthesize or approximate missing live fog.
    /// Render state/samplers are declared study controls, not recovered state.
    /// </summary>
    public sealed class EndfieldNativeMenuFloorConsumer : IDisposable
    {
        public enum NativePass { HGBuffer54 = 54, Forward87 = 87 }
        public enum ControlledSampler { LinearClamp = 0, LinearRepeat = 1 }
        readonly ComputeBuffer[] constants = new ComputeBuffer[4];
        readonly int firstPass;
        Material material;
        bool disposed;

        public EndfieldNativeMenuFloorConsumer(Shader shader, NativePass pass,
            byte[] view, byte[] globals, byte[] properties, byte[] controlledVaryings,
            Texture sdf, Texture floorBase, Texture integratedScattering = null)
        {
            if (shader == null || shader.name != "Hidden/HoShader/Endfield/NativeMenuFloorConsumer") throw new ArgumentException("Supply the original floor consumer shader.", nameof(shader));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) throw new NotSupportedException("This exact raw-CB route is validated on D3D11 only.");
            if (pass != NativePass.HGBuffer54 && pass != NativePass.Forward87) throw new ArgumentOutOfRangeException(nameof(pass));
            if (sdf == null || floorBase == null || sdf.dimension != TextureDimension.Tex2D || floorBase.dimension != TextureDimension.Tex2D) throw new ArgumentException("Supply both explicit 2D floor inputs.");
            bool forward = pass == NativePass.Forward87;
            int[] sizes = forward ? new[] { 720, 1408, 112, 96 } : new[] { 448, 448, 112, 96 };
            string prefix = forward ? "EFF87" : "EFF54";
            string[] names = { prefix + "_RawCB0", prefix + "_RawCB1", prefix + "_RawCB2", "EFF_ControlCB" };
            byte[][] raw = { view, globals, properties, controlledVaryings };
            for (int i = 0; i < raw.Length; i++) if (raw[i] == null || raw[i].Length != sizes[i]) throw new ArgumentException("Exact floor/control CB extent required for " + names[i]);
            if (forward && BitConverter.ToSingle(globals, 83 * 16 + 8) > 0 && integratedScattering == null) throw new ArgumentException("Original volumetric branch is enabled; supply its explicit 3D scattering resource.");
            if (integratedScattering != null && integratedScattering.dimension != TextureDimension.Tex3D) throw new ArgumentException("Integrated scattering input must be 3D.");
            firstPass = forward ? 2 : 0;
            try
            {
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Original floor pixel consumer " + (int)pass };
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

        /// <summary>Caller binds 5 MRTs for 54, or 2 for 87, and the exact viewport.</summary>
        public void RecordControlled(CommandBuffer commands, ControlledSampler sampler)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeMenuFloorConsumer));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            if (sampler != ControlledSampler.LinearClamp && sampler != ControlledSampler.LinearRepeat) throw new ArgumentOutOfRangeException(nameof(sampler));
            commands.DrawProcedural(Matrix4x4.identity, material, firstPass + (int)sampler, MeshTopology.Triangles, 3);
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
