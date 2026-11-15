using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Explicit opaque role-shadow resolve of the original forced-scene menu
    /// branch. The caller supplies original depth, role atlas, packed receiver
    /// ownership, octahedral normals and raw b0/b1/b3 windows. This does not create
    /// any of those inputs, apply CMM/HairT, publish globals or enable cast flags.
    /// Retain this immutable submission and all textures until GPU readers finish.
    /// </summary>
    public sealed class EndfieldNativeRoleShadowResolve : IDisposable
    {
        public enum OutputEncoding { NativeUNorm8, RawFloat32Control }
        static readonly string[] ConstantNames = { "EndfieldRoleTransformVariables", "EndfieldRoleShaderVariablesGlobal", "EndfieldRoleShadowData" };
        static readonly int[] MinimumBytes = { 45 * 16, 106 * 16, 395 * 16 };
        readonly ComputeBuffer[] constants = new ComputeBuffer[3];
        readonly Texture depth, atlas, owner, normal;
        readonly int allocationWidth, allocationHeight, atlasWidth, atlasHeight, activeRoleCount;
        Material material;
        bool disposed;

        public bool IsDisposed => disposed;
        public int RecordCount { get; private set; }
        public int NativeReceiverRecords { get; private set; }
        public int ControlledRawRecords { get; private set; }
        public int AllocationWidth => allocationWidth;
        public int AllocationHeight => allocationHeight;
        public int ActiveRoleCount => activeRoleCount;

        /// <param name="rawConstants">Original b0, b1, b3 byte windows, in that order; no float repacking or active-count rewriting.</param>
        public EndfieldNativeRoleShadowResolve(Shader shader, byte[][] rawConstants, Texture fullResolutionDepth,
            Texture originalRoleAtlas, Texture packedReceiverOwner, Texture originalOctahedralNormals)
        {
            if (shader == null || shader.name != "Hidden/HoShader/Endfield/NativeRoleShadowResolve")
                throw new ArgumentException("Supply the native role-shadow resolve shader.", nameof(shader));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
                throw new NotSupportedException("The original role-shadow resolve contract is D3D11 only.");
            if (rawConstants == null || rawConstants.Length != 3) throw new ArgumentException("Supply original b0, b1 and b3 windows.", nameof(rawConstants));
            for (int i = 0; i < rawConstants.Length; i++)
                if (rawConstants[i] == null || rawConstants[i].Length < MinimumBytes[i] || rawConstants[i].Length > 65536 || rawConstants[i].Length % 16 != 0)
                    throw new ArgumentException("Supply an aligned original CB window covering the exact shader prefix: " + ConstantNames[i]);
            allocationWidth = Dimension(rawConstants[1], 0, "screen allocation width");
            allocationHeight = Dimension(rawConstants[1], 4, "screen allocation height");
            atlasWidth = Dimension(rawConstants[2], 233 * 16 + 8, "role atlas width");
            atlasHeight = Dimension(rawConstants[2], 233 * 16 + 12, "role atlas height");
            Positive(rawConstants[1], 8, "inverse allocation width"); Positive(rawConstants[1], 12, "inverse allocation height");
            Positive(rawConstants[2], 233 * 16, "role atlas inverse width"); Positive(rawConstants[2], 233 * 16 + 4, "role atlas inverse height");
            float count = BitConverter.ToSingle(rawConstants[2], 234 * 16 + 8);
            if (!float.IsFinite(count) || count < 0 || count > 15 || count != (int)count)
                throw new ArgumentException("The original role arrays contain at most fifteen explicit slots.");
            activeRoleCount = (int)count;
            float forced = BitConverter.ToSingle(rawConstants[2], 35 * 16 + 8), forcedMode = BitConverter.ToSingle(rawConstants[2], 35 * 16 + 12);
            if (forced != 1 || !float.IsFinite(forcedMode) || forcedMode < .99f || !float.IsFinite(BitConverter.ToSingle(rawConstants[2], 34 * 16)))
                throw new ArgumentException("This bounded producer requires the original forced-scene menu branch with exact R=1.");
            depth = fullResolutionDepth; atlas = originalRoleAtlas; owner = packedReceiverOwner; normal = originalOctahedralNormals;
            ValidateInputs();
            try
            {
                material = new Material(shader) { name = "Endfield original opaque raw-role resolve", hideFlags = HideFlags.HideAndDontSave };
                if (material.FindPass("ControlledRawMath") != 0 || material.FindPass("NativeRoleReceivers") != 1)
                    throw new ArgumentException("Native role-shadow pass order changed.");
                for (int i = 0; i < constants.Length; i++)
                {
                    var words = new uint[rawConstants[i].Length / 4]; Buffer.BlockCopy(rawConstants[i], 0, words, 0, rawConstants[i].Length);
                    constants[i] = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); constants[i].SetData(words);
                    material.SetConstantBuffer(Shader.PropertyToID(ConstantNames[i]), constants[i], 0, rawConstants[i].Length);
                }
                material.SetTexture("_EFRR_Depth", depth); material.SetTexture("_EFRR_Atlas", atlas);
                material.SetTexture("_EFRR_Owner", owner); material.SetTexture("_EFRR_Normal", normal);
            }
            catch { Dispose(); throw; }
        }

        static int Dimension(byte[] raw, int offset, string label)
        {
            float value = BitConverter.ToSingle(raw, offset);
            if (!float.IsFinite(value) || value < 1 || value > SystemInfo.maxTextureSize || value != (int)value)
                throw new ArgumentException("Invalid explicit " + label + ".");
            return (int)value;
        }
        static void Positive(byte[] raw, int offset, string label)
        { float value = BitConverter.ToSingle(raw, offset); if (!float.IsFinite(value) || value <= 0) throw new ArgumentException("Invalid explicit " + label + "."); }
        static void RequireTexture(Texture texture, int width, int height, GraphicsFormat format, string label)
        {
            if (texture == null || texture.dimension != TextureDimension.Tex2D || texture.width != width || texture.height != height
                || texture.mipmapCount != 1 || texture.graphicsFormat != format
                || texture is RenderTexture rt && (!rt.IsCreated() || rt.antiAliasing != 1 || rt.sRGB))
                throw new ArgumentException("Supply the exact live linear one-mip input: " + label);
        }
        static void RequireSampler(Texture texture, FilterMode filter, string label)
        {
            if (texture.filterMode != filter || texture.wrapModeU != TextureWrapMode.Clamp || texture.wrapModeV != TextureWrapMode.Clamp
                || texture.wrapModeW != TextureWrapMode.Clamp || texture.anisoLevel != 0 || texture.mipMapBias != 0)
                throw new ArgumentException("Supply the explicitly validated controlled sampler policy: " + label);
        }
        void ValidateInputs()
        {
            RequireTexture(depth, allocationWidth, allocationHeight, GraphicsFormat.R32_SFloat, "t0 depth");
            RequireTexture(atlas, atlasWidth, atlasHeight, GraphicsFormat.R16_UNorm, "t2 role atlas");
            RequireTexture(owner, allocationWidth, allocationHeight, GraphicsFormat.A2B10G10R10_UNormPack32, "t5 packed receiver owner");
            RequireTexture(normal, allocationWidth, allocationHeight, GraphicsFormat.A2B10G10R10_UNormPack32, "t6 original oct normal");
            RequireSampler(depth, FilterMode.Point, "s0 PointClamp"); RequireSampler(atlas, FilterMode.Trilinear, "s1 LinearClamp (one mip)");
        }
        void ValidateOutput(RenderTexture output, OutputEncoding encoding)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeRoleShadowResolve));
            if (material == null || material.shader == null) throw new InvalidOperationException("The role-shadow material/shader no longer exists.");
            ValidateInputs();
            GraphicsFormat format = encoding == OutputEncoding.NativeUNorm8 ? GraphicsFormat.R8G8_UNorm
                : encoding == OutputEncoding.RawFloat32Control ? GraphicsFormat.R32G32_SFloat : throw new ArgumentOutOfRangeException(nameof(encoding));
            if (output == null || !output.IsCreated() || output.width < 1 || output.height < 1 || output.width > allocationWidth || output.height > allocationHeight
                || output.dimension != TextureDimension.Tex2D || output.mipmapCount != 1 || output.graphicsFormat != format || output.antiAliasing != 1 || output.sRGB
                || output.depthStencilFormat != GraphicsFormat.None || ReferenceEquals(output, depth) || ReferenceEquals(output, atlas) || ReferenceEquals(output, owner) || ReferenceEquals(output, normal))
                throw new ArgumentException("Supply a separate created single-mip, non-MSAA RG color target with the declared encoding.", nameof(output));
        }

        /// <summary>Read-only preflight; no commands, allocations or counter changes.</summary>
        public void Validate(RenderTexture output, RenderTexture originalReceiverDepthStencil, OutputEncoding encoding = OutputEncoding.NativeUNorm8)
        {
            ValidateOutput(output, encoding);
            if (originalReceiverDepthStencil == null || !originalReceiverDepthStencil.IsCreated()
                || originalReceiverDepthStencil.width != output.width || originalReceiverDepthStencil.height != output.height
                || originalReceiverDepthStencil.dimension != TextureDimension.Tex2D || originalReceiverDepthStencil.mipmapCount != 1
                || originalReceiverDepthStencil.antiAliasing != 1 || originalReceiverDepthStencil.depthStencilFormat != GraphicsFormat.D32_SFloat_S8_UInt
                || ReferenceEquals(output, originalReceiverDepthStencil))
                throw new ArgumentException("Supply matching original D32S8 receiver classification; ownership alone is not a stencil substitute.", nameof(originalReceiverDepthStencil));
        }

        /// <summary>
        /// Clears only RG to1, preserves caller stencil, then resolves original
        /// Ref4/ReadMask7/Equal receivers. Sets target/viewport; caller owns later
        /// command-buffer state. No global product or cast setting is modified.
        /// </summary>
        public void Record(CommandBuffer commands, RenderTexture output, RenderTexture originalReceiverDepthStencil, OutputEncoding encoding = OutputEncoding.NativeUNorm8)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            Validate(output, originalReceiverDepthStencil, encoding);
            commands.SetRenderTarget(new RenderTargetIdentifier(output), new RenderTargetIdentifier(originalReceiverDepthStencil));
            commands.SetViewport(new Rect(0, 0, output.width, output.height));
            commands.ClearRenderTarget(false, true, Color.white);
            commands.DrawProcedural(Matrix4x4.identity, material, 1, MeshTopology.Triangles, 3, 1);
            RecordCount++; NativeReceiverRecords++;
        }

        /// <summary>
        /// Diagnostic raw-math entry for the fourteen original-DXBC control cases.
        /// It deliberately does not claim stencil classification or live integration.
        /// </summary>
        public void RecordUnclassifiedForControls(CommandBuffer commands, RenderTexture output)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            ValidateOutput(output, OutputEncoding.RawFloat32Control);
            commands.SetRenderTarget(output); commands.SetViewport(new Rect(0, 0, output.width, output.height));
            commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
            RecordCount++; ControlledRawRecords++;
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
