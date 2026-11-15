using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP
{
    /// <summary>
    /// Bounded source105 receiver. Raw constants, current SH and current role atlas
    /// belong to one explicit camera/frame packet. Record multiplies the caller's
    /// existing HDR color under its full D32S8; it never clears either attachment.
    /// The caller declares all graph reads/read-writes and retains every input
    /// until GPU completion. No capture depth, global textures or white target is
    /// allocated here. The exact validated source plane is fixed at construction.
    /// </summary>
    public sealed class EndfieldNativeReceiver105Raster : IDisposable
    {
        public sealed class FramePacket
        {
            internal readonly byte[][] Constants;
            public int CameraInstanceId { get; }
            public ulong SourceFrame { get; }
            public Texture SH { get; }
            public Texture RoleAtlas { get; }
            public Texture Csm { get; }
            public Texture Cloud { get; }
            public Texture Asm { get; }
            public Texture AbLut { get; }

            public FramePacket(int cameraInstanceId, ulong sourceFrame, byte[][] allTenConstants,
                Texture samePacketSH, Texture samePacketRoleAtlas, Texture csm,
                Texture cloud, Texture asm, Texture abLut)
            {
                CameraInstanceId = cameraInstanceId; SourceFrame = sourceFrame;
                SH = samePacketSH; RoleAtlas = samePacketRoleAtlas;
                Csm = csm; Cloud = cloud; Asm = asm; AbLut = abLut;
                if (allTenConstants == null) throw new ArgumentNullException(nameof(allTenConstants));
                Constants = new byte[allTenConstants.Length][];
                for (int i = 0; i < Constants.Length; i++)
                    Constants[i] = allTenConstants[i] == null ? null : (byte[])allTenConstants[i].Clone();
            }

            /// <summary>Returned CPU bytes are a copy; packet storage stays private to the adapter.</summary>
            public byte[][] CopyConstants()
            {
                var result = new byte[Constants.Length][];
                for (int i = 0; i < result.Length; i++) result[i] = Constants[i] == null ? null : (byte[])Constants[i].Clone();
                return result;
            }

            /// <summary>Declare these six inputs as read-only in the consuming graph pass.</summary>
            public Texture[] CopyReadTextures() => new[] { Csm, RoleAtlas, Cloud, Asm, AbLut, SH };
        }

        static readonly int[] ConstantBytes = { 720, 320, 65344, 720, 1696, 96, 16, 6320, 64, 64 };
        static readonly string[] ConstantNames = {
            "ER105V_RawCB0", "ER105V_RawCB1", "ER105V_RawCB2",
            "ER105P_RawCB0", "ER105P_RawCB1", "ER105P_RawCB2", "ER105P_RawCB3",
            "ER105P_RawCB4", "ER105P_RawCB5", "ER105P_RawCB6"
        };
        readonly Shader shader;
        readonly Mesh plane;
        ComputeBuffer[] constants;
        Material material;
        FramePacket packet;
        bool disposed, gpuUsePending;

        public bool HasFramePacket => packet != null;
        public int CameraInstanceId => packet == null ? 0 : packet.CameraInstanceId;
        public ulong SourceFrame => packet == null ? 0 : packet.SourceFrame;
        public bool IsGpuUsePending => gpuUsePending;
        public int AppliedPackets { get; private set; }
        public int RecordedDraws { get; private set; }

        public EndfieldNativeReceiver105Raster(Shader source105Shader, Mesh originalShadowPlane)
        {
            if (source105Shader == null || source105Shader.name != "Hidden/HoShader/Endfield/NativeReceiver105")
                throw new ArgumentException("Supply the strict actual-Unity verified source105 shader.", nameof(source105Shader));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || !SystemInfo.usesReversedZBuffer)
                throw new NotSupportedException("Source105 requires the measured reversed-Z D3D11 path.");
            shader = source105Shader; plane = originalShadowPlane; ValidatePlane();
        }

        static void EqualRange(byte[] a, byte[] b, int start, int count, string label)
        {
            for (int i = start; i < start + count; i++)
                if (a[i] != b[i]) throw new ArgumentException("Incoherent vertex/pixel camera constants: " + label);
        }
        static void Dimension(byte[] raw, int offset, int expected, string label)
        {
            float actual = BitConverter.ToSingle(raw, offset);
            if (!float.IsFinite(actual) || actual != expected) throw new ArgumentException("Unexpected " + label + ".");
        }
        static void RequireTexture(Texture texture, int width, int height, GraphicsFormat format, string label)
        {
            if (texture == null || texture.dimension != TextureDimension.Tex2D || texture.width != width || texture.height != height
                || texture.mipmapCount != 1 || texture.graphicsFormat != format
                || texture is RenderTexture rt && (!rt.IsCreated() || rt.antiAliasing != 1 || rt.bindTextureMS || rt.useDynamicScale || rt.memorylessMode != RenderTextureMemoryless.None))
                throw new ArgumentException("Require a live exact-format single-mip input: " + label);
            // The verified shader uses explicit inline LinearClamp/LinearRepeat/
            // Comparison samplers. Texture.filterMode is not that sampler; the
            // actual VisibilitySH producer deliberately owns a Point-filter RT.
        }
        void ValidatePlane()
        {
            if (plane == null || plane.vertexCount != 121 || plane.subMeshCount != 1 || plane.indexFormat != IndexFormat.UInt16
                || plane.GetTopology(0) != MeshTopology.Triangles || plane.GetIndexCount(0) != 600
                || plane.GetVertexBufferStride(0) != 24
                || plane.GetVertexAttributeFormat(VertexAttribute.Position) != VertexAttributeFormat.Float32
                || plane.GetVertexAttributeFormat(VertexAttribute.Normal) != VertexAttributeFormat.Float32
                || plane.GetVertexAttributeDimension(VertexAttribute.Position) != 3 || plane.GetVertexAttributeDimension(VertexAttribute.Normal) != 3
                || plane.GetVertexAttributeStream(VertexAttribute.Position) != 0 || plane.GetVertexAttributeStream(VertexAttribute.Normal) != 0
                || plane.GetVertexAttributeOffset(VertexAttribute.Position) != 0 || plane.GetVertexAttributeOffset(VertexAttribute.Normal) != 12)
                throw new ArgumentException("Preserve the verified original ShadowPlane121v600i, compact position/normal stride24.");
            var sm = plane.GetSubMesh(0);
            if (sm.baseVertex != 0 || sm.indexStart != 0 || sm.firstVertex != 0 || sm.vertexCount != 121 || sm.indexCount != 600)
                throw new ArgumentException("Original ShadowPlane submesh extent changed.");
        }
        void RequireAlive()
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeReceiver105Raster));
            if (shader == null) throw new InvalidOperationException("The original receiver shader no longer exists.");
            ValidatePlane();
        }
        void ValidatePacket(FramePacket value)
        {
            RequireAlive();
            if (value == null || value.CameraInstanceId == 0 || value.Constants.Length != 10)
                throw new ArgumentException("Supply all ten raw CB windows and a concrete camera/frame packet.");
            for (int i = 0; i < ConstantBytes.Length; i++)
                if (value.Constants[i] == null || value.Constants[i].Length != ConstantBytes[i])
                    throw new ArgumentException("Exact source105 CB prefix/order required: " + ConstantNames[i]);
            EqualRange(value.Constants[0], value.Constants[3], 0, 720, "Transform prefix");
            foreach (int offset in new[] { 0, 48, 64, 304 })
                EqualRange(value.Constants[1], value.Constants[4], offset, 16, "Global camera field at " + offset);
            Dimension(value.Constants[1], 0, 2560, "screen width"); Dimension(value.Constants[1], 4, 1600, "screen height");
            Dimension(value.Constants[7], 233 * 16 + 8, 4096, "role atlas width"); Dimension(value.Constants[7], 233 * 16 + 12, 2048, "role atlas height");
            float roles = BitConverter.ToSingle(value.Constants[7], 234 * 16 + 8);
            if (!float.IsFinite(roles) || roles < 0 || roles > 15 || roles != (int)roles)
                throw new ArgumentException("Source105 role array permits at most fifteen explicit slots.");
            RequireTexture(value.SH, 1280, 800, GraphicsFormat.R16G16B16A16_SFloat, "current packet SH");
            RequireTexture(value.RoleAtlas, 4096, 2048, GraphicsFormat.R16_UNorm, "current packet role atlas");
            RequireTexture(value.Csm, 1, 1, GraphicsFormat.R16_UNorm, "explicit CSM control");
            RequireTexture(value.Asm, 1, 1, GraphicsFormat.R16_UNorm, "explicit ASM control");
            RequireTexture(value.Cloud, 4, 4, GraphicsFormat.R8G8B8A8_SRGB, "explicit cloud control");
            RequireTexture(value.AbLut, 256, 1, GraphicsFormat.R8G8B8A8_UNorm, "original AB LUT");
            if (ReferenceEquals(value.SH, value.RoleAtlas) || ReferenceEquals(value.SH, value.AbLut))
                throw new ArgumentException("Source105 product inputs must not alias.");
        }

        /// <summary>
        /// Validate the entire immutable packet before any GPU allocation/upload.
        /// New material/buffers are staged and swapped only after successful setup;
        /// an invalid or failed upload never replaces the previously applied packet.
        /// Previous GPU readers must have completed before applying another packet.
        /// </summary>
        public void ApplyFramePacket(FramePacket value)
        {
            ValidatePacket(value);
            if (gpuUsePending) throw new InvalidOperationException("Acknowledge actual GPU completion before replacing receiver packet resources.");
            var next = new ComputeBuffer[10]; Material nextMaterial = null;
            try
            {
                nextMaterial = new Material(shader) { name = "Original105 same-camera packet multiply", hideFlags = HideFlags.HideAndDontSave };
                if (nextMaterial.FindPass("Original105MultiplyReceiver") != 0) throw new ArgumentException("Original105 pass order changed.");
                for (int i = 0; i < next.Length; i++)
                {
                    var words = new uint[value.Constants[i].Length / 4]; Buffer.BlockCopy(value.Constants[i], 0, words, 0, value.Constants[i].Length);
                    next[i] = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); next[i].SetData(words);
                    nextMaterial.SetConstantBuffer(Shader.PropertyToID(ConstantNames[i]), next[i], 0, value.Constants[i].Length);
                }
                nextMaterial.SetTexture("_CSMShadowmapTex", value.Csm); nextMaterial.SetTexture("_CharacterShadowmapTex", value.RoleAtlas);
                nextMaterial.SetTexture("_CloudShadowTex", value.Cloud); nextMaterial.SetTexture("_ASMShadowmapTex", value.Asm);
                nextMaterial.SetTexture("_ABLutTex", value.AbLut); nextMaterial.SetTexture("_VisibilitySHRT", value.SH);
            }
            catch { Release(next, nextMaterial); throw; }
            Release(constants, material); constants = next; material = nextMaterial; packet = value; AppliedPackets++;
        }

        public void ValidateRecord(RenderTexture hdr, RenderTexture sameCameraFullD32S8, Rect viewport,
            bool unityInvertCulling, int expectedCameraInstanceId, ulong expectedSourceFrame, bool requirePacket)
        {
            RequireAlive();
            if (requirePacket && packet == null) throw new InvalidOperationException("A current receiver frame packet is required.");
            if (packet == null || material == null) throw new InvalidOperationException("Apply a complete source105 packet before Record.");
            ValidatePacket(packet);
            if (gpuUsePending) throw new InvalidOperationException("This receiver packet already has pending GPU readers.");
            if (expectedCameraInstanceId == 0 || packet.CameraInstanceId != expectedCameraInstanceId || packet.SourceFrame != expectedSourceFrame)
                throw new ArgumentException("Receiver SH, role atlas, constants and HDR stage must identify the same camera/source frame.");
            if (unityInvertCulling) throw new ArgumentException("Source105's strict actual-Unity mapping requires invertCulling=false.");
            if (viewport != new Rect(0, 0, 2560, 1600)) throw new ArgumentException("Require the original full2560x1600 viewport.");
            if (hdr == null || !hdr.IsCreated() || hdr.dimension != TextureDimension.Tex2D || hdr.width != 2560 || hdr.height != 1600
                || hdr.volumeDepth != 1 || hdr.mipmapCount != 1 || hdr.antiAliasing != 1 || hdr.sRGB || hdr.bindTextureMS || hdr.useDynamicScale
                || hdr.memorylessMode != RenderTextureMemoryless.None || hdr.graphicsFormat != GraphicsFormat.B10G11R11_UFloatPack32
                || hdr.depthStencilFormat != GraphicsFormat.None)
                throw new ArgumentException("Supply the existing linear captured R11G11B10 full-resolution HDR color attachment.");
            var ds = sameCameraFullD32S8;
            if (ds == null || !ds.IsCreated() || ds.dimension != TextureDimension.Tex2D || ds.width != 2560 || ds.height != 1600
                || ds.volumeDepth != 1 || ds.mipmapCount != 1 || ds.antiAliasing != 1 || ds.bindTextureMS || ds.useDynamicScale
                || ds.memorylessMode != RenderTextureMemoryless.None || ds.graphicsFormat != GraphicsFormat.None
                || ds.depthStencilFormat != GraphicsFormat.D32_SFloat_S8_UInt || ReferenceEquals(hdr, ds))
                throw new ArgumentException("Supply this same-camera frame's populated native full D32S8 attachment.");
            foreach (var texture in packet.CopyReadTextures())
                if (ReferenceEquals(hdr, texture) || ReferenceEquals(ds, texture)) throw new ArgumentException("Receiver attachments must not alias its sampled inputs.");
        }

        /// <summary>
        /// Record exactly one original105 indexed draw into existing HDR contents.
        /// Captured HDR stays R11G11B10; no format conversion. Both attachments use
        /// Load/Store. Source shader owns Back/LEqual/WriteOff,
        /// Ref32 ReadMask32 NotEqual Keep and Zero/SrcColor multiply. No clear, blit,
        /// global binding, execution, resource import or readback occurs here.
        /// The caller owns subsequent command-buffer state and graph declarations.
        /// </summary>
        public void Record(CommandBuffer commands, RenderTexture hdr, RenderTexture sameCameraFullD32S8,
            Rect viewport, bool unityInvertCulling, int expectedCameraInstanceId, ulong expectedSourceFrame, bool requirePacket)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            ValidateRecord(hdr, sameCameraFullD32S8, viewport, unityInvertCulling, expectedCameraInstanceId, expectedSourceFrame, requirePacket);
            commands.SetRenderTarget(new RenderTargetIdentifier(hdr), RenderBufferLoadAction.Load, RenderBufferStoreAction.Store,
                new RenderTargetIdentifier(sameCameraFullD32S8), RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
            commands.SetViewport(viewport); commands.SetInvertCulling(false);
            commands.DrawMesh(plane, Matrix4x4.identity, material, 0, 0);
            RecordedDraws++; gpuUsePending = true;
        }

        /// <summary>Call only after a graphics fence or synchronous GPU readback proves this draw's readers have completed.</summary>
        public void AcknowledgeGpuCompletion()
        {
            RequireAlive();
            if (!gpuUsePending) throw new InvalidOperationException("No receiver draw is awaiting GPU completion.");
            gpuUsePending = false;
        }
        static void Release(ComputeBuffer[] buffers, Material value)
        {
            if (buffers != null) foreach (var buffer in buffers) buffer?.Dispose();
            if (value != null) { if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value); }
        }
        public void Dispose()
        {
            if (disposed) return;
            if (gpuUsePending) throw new InvalidOperationException("Retain receiver packet resources until actual GPU completion.");
            Release(constants, material); constants = null; material = null; packet = null; disposed = true;
        }
    }
}
