using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using UnityEngine;
using UnityEngine.Rendering;
using ReceiverRaster = HoShader.ZMDURP.EndfieldNativeReceiver105Raster;

namespace HoShader.ZMDURP.ResearchReceiver105SamePacketV1
{
    public sealed class NativeReceiver105NeutralControlsV1
    {
        public readonly Texture Csm, Asm, Cloud, AbLut;
        public readonly string ExplicitNeutralProvenance;
        public const string OriginalAbLutSha256 = "CA1A648D1A19434B41A9DBBE9F6AD0191C4C4E7F088341761725895748F33ED0";
        public bool OriginalLiveDefaultPixelsRecovered => false;
        public NativeReceiver105NeutralControlsV1(Texture csm, Texture asm, Texture cloud, Texture originalAbLut,
            string verifiedOriginalAbLutSha256, string explicitNeutralProvenance)
        {
            if (csm == null || asm == null || cloud == null || originalAbLut == null
                || verifiedOriginalAbLutSha256 != OriginalAbLutSha256 || string.IsNullOrWhiteSpace(explicitNeutralProvenance))
                throw new ArgumentException("Provide verified original AB LUT and explicitly labeled neutral CSM/ASM/cloud controls.");
            Csm = csm; Asm = asm; Cloud = cloud; AbLut = originalAbLut; ExplicitNeutralProvenance = explicitNeutralProvenance;
        }
    }
    /// <summary>Only binds live earlier-stage products from this exact frame
    /// resource lease. There is no HDR-before, captured depth/SH/atlas, file path,
    /// upload, clear, execution, fallback or frame completion operation here.</summary>
    public static class EndfieldNativeReceiver105SamePacketSetupV1
    {
        public static ReceiverRaster.FramePacket BindLiveProducts(FrozenNativeReceiver105ConstantsV1 frozen,
            NativeStageContextV1 context, NativeStageProductV1<RenderTexture> currentVisibilitySH,
            NativeStageProductV1<RenderTexture> currentRoleR16Atlas, NativeReceiver105NeutralControlsV1 explicitControls)
        {
            if (frozen == null || context == null || currentVisibilitySH == null || currentRoleR16Atlas == null || explicitControls == null)
                throw new ArgumentNullException("No missing live receiver input may fall back to a captured resource.");
            frozen.Require(context.Stamp);
            RenderTexture sh = currentVisibilitySH.Require(context), role = currentRoleR16Atlas.Require(context);
            if (sh == null || role == null || ReferenceEquals(sh, role)) throw new InvalidDataException("Distinct current SH and role atlas products required.");
            return new ReceiverRaster.FramePacket(context.Stamp.CameraInstanceId, checked((ulong)context.Stamp.SourceFrame),
                frozen.CopyConstants(), sh, role, explicitControls.Csm, explicitControls.Cloud, explicitControls.Asm, explicitControls.AbLut);
        }
        public static Mesh CreateExactOriginalPlane(byte[] positionNormalStride24, byte[] indicesUInt16)
        {
            if (positionNormalStride24 == null || positionNormalStride24.Length != 2904 || indicesUInt16 == null || indicesUInt16.Length != 1200
                || NativeGpuFrameStampV1.Hash(positionNormalStride24) != "F9AB7236E3C2CBC31D4DF1D27FB507110228B6F95408A5B6981A01A781D22544"
                || NativeGpuFrameStampV1.Hash(indicesUInt16) != "2C0B8003822B86CF6AF9994FC7BAFE9663A2536C89A0EE4A3A00E5434A949D41")
                throw new InvalidDataException("Exact original105 ShadowPlane121v600i raw IA is required.");
            var vb = (byte[])positionNormalStride24.Clone(); var ib = (byte[])indicesUInt16.Clone();
            for (int i = 0; i < 600; i++) if (BitConverter.ToUInt16(ib, i * 2) >= 121) throw new InvalidDataException("Original source plane index exceeds extent.");
            var mesh = new Mesh { name = "Original105 exact ShadowPlane121v600i", hideFlags = HideFlags.HideAndDontSave };
            try
            {
                mesh.SetVertexBufferParams(121, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3));
                mesh.SetVertexBufferData(vb, 0, 0, vb.Length, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                mesh.SetIndexBufferParams(600, IndexFormat.UInt16); mesh.SetIndexBufferData(ib, 0, 0, ib.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                mesh.subMeshCount = 1; var bounds = new Bounds(Vector3.zero, Vector3.one * 20);
                mesh.SetSubMesh(0, new SubMeshDescriptor(0, 600, MeshTopology.Triangles) { firstVertex = 0, vertexCount = 121, bounds = bounds }, MeshUpdateFlags.DontRecalculateBounds); mesh.bounds = bounds;
                return mesh;
            }
            catch { UnityEngine.Object.DestroyImmediate(mesh); throw; }
        }
    }
}
