using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchAnimatedConfiguredGpuStagesV2
{
    /// <summary>Research-only scene bridge. Original depth58 SampleLevel to R32 and
    /// original68 GatherRed/min to half D32S8. This wrapper has CPU compile only;
    /// its Unity binding and physical output remain separate gates.</summary>
    public sealed class EndfieldNativeConfiguredDepthBridgeV2 : IDisposable
    {
        readonly Material material;
        readonly ComputeBuffer blitConstants;
        public readonly RenderTexture FullCopiedDepth;
        public readonly RenderTexture HalfDepthStencil;
        bool disposed;

        public EndfieldNativeConfiguredDepthBridgeV2(Shader importedCandidate, byte[] exactFrozenBlitConstants)
        {
            if (importedCandidate == null || importedCandidate.name != "Hidden/HoShader/Endfield/Research/NativeSceneDepthBridge")
                throw new ArgumentException("Supply the prepared depth bridge shader.");
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || !SystemInfo.usesReversedZBuffer)
                throw new NotSupportedException("The declared bridge route requires reversed-Z D3D11.");
            if (exactFrozenBlitConstants == null || exactFrozenBlitConstants.Length != 256
                || BitConverter.ToSingle(exactFrozenBlitConstants, 0) != 1f || BitConverter.ToSingle(exactFrozenBlitConstants, 4) != 1f
                || BitConverter.ToUInt32(exactFrozenBlitConstants, 8) != 0 || BitConverter.ToUInt32(exactFrozenBlitConstants, 12) != 0
                || BitConverter.ToUInt32(exactFrozenBlitConstants, 32) != 0)
                throw new ArgumentException("Supply original58 identity scale/bias, mip0, exact256-byte constants.");
            try
            {
                material = new Material(importedCandidate) { hideFlags = HideFlags.HideAndDontSave, name = "Research source depth58/68 bridge" };
                uint[] words = new uint[64]; Buffer.BlockCopy(exactFrozenBlitConstants, 0, words, 0, 256);
                blitConstants = new ComputeBuffer(64, 4, ComputeBufferType.Constant); blitConstants.SetData(words);
                material.SetConstantBuffer(Shader.PropertyToID("EFDepthBlitRaw"), blitConstants, 0, 256);
                FullCopiedDepth = Make(2560, 1600, GraphicsFormat.R32_SFloat, GraphicsFormat.None, "Source58 full copied depth");
                HalfDepthStencil = Make(1280, 800, GraphicsFormat.None, GraphicsFormat.D32_SFloat_S8_UInt, "Source68 half native depth/stencil");
            }
            catch { Dispose(); throw; }
        }

        /// <summary>
        /// The caller has finished writing full D32S8. Copy58 and reduce68 both read
        /// that original native depth resource; reduce68 does not silently substitute
        /// copied R32. Half stencil starts from the caller's explicit seed and is
        /// preserved. Viewports are controlled full-size candidate viewports because
        /// original log omitted their values. Caller restores its own render state.
        /// </summary>
        public void Record(CommandBuffer commands, RenderTexture fullNativeDepthStencil, uint initialHalfStencil)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EndfieldNativeConfiguredDepthBridgeV2));
            if (commands == null || fullNativeDepthStencil == null || fullNativeDepthStencil.width != 2560 || fullNativeDepthStencil.height != 1600
                || fullNativeDepthStencil.depthStencilFormat != GraphicsFormat.D32_SFloat_S8_UInt || fullNativeDepthStencil.antiAliasing != 1 || initialHalfStencil > 255)
                throw new ArgumentException("Supply exact full native D32S8 and explicit byte stencil seed.");
            commands.SetRenderTarget(FullCopiedDepth);
            commands.SetViewport(new Rect(0, 0, 2560, 1600));
            commands.ClearRenderTarget(RTClearFlags.Color, new Color(float.MaxValue, 0, 0, 0), 0f, 0);
            commands.SetGlobalTexture("_EFDepthSource", fullNativeDepthStencil);
            commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
            // Use Unity's single depth-RT binding. The unrelated transport probe
            // found explicit None+Depth binding produced no depth writes on this host.
            commands.SetRenderTarget(HalfDepthStencil);
            commands.SetViewport(new Rect(0, 0, 1280, 800));
            // Same measured API1 -> native0 clear contract as the full producer.
            commands.ClearRenderTarget(RTClearFlags.Depth | RTClearFlags.Stencil, Color.clear, 1f, initialHalfStencil);
            commands.SetGlobalTexture("_EFDepthSource", fullNativeDepthStencil);
            commands.DrawProcedural(Matrix4x4.identity, material, 1, MeshTopology.Triangles, 3, 1);
        }

        static RenderTexture Make(int width, int height, GraphicsFormat color, GraphicsFormat depth, string name)
        {
            var target = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = color, depthStencilFormat = depth, stencilFormat = depth == GraphicsFormat.None ? GraphicsFormat.None : GraphicsFormat.R8_UInt,
                msaaSamples = 1, volumeDepth=1,dimension=TextureDimension.Tex2D,enableRandomWrite=false,useDynamicScale=false,memoryless=RenderTextureMemoryless.None,shadowSamplingMode=ShadowSamplingMode.None,useMipMap = false, autoGenerateMips = false,mipCount=1,sRGB=false }) { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapModeU = TextureWrapMode.Clamp,wrapModeV=TextureWrapMode.Clamp,wrapModeW=TextureWrapMode.Clamp,anisoLevel=0,mipMapBias=0 };
            if (!target.Create() || target.graphicsFormat != color || target.depthStencilFormat != depth) { Object.DestroyImmediate(target); throw new NotSupportedException("Exact target format unavailable: " + name); }
            return target;
        }
        public void Dispose()
        {
            if (disposed) return;
            blitConstants?.Dispose();
            foreach (var value in new Object[] { material, FullCopiedDepth, HalfDepthStencil }) if (value != null)
            {
                if (value is RenderTexture target) target.Release();
                if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value);
            }
            disposed = true;
        }
    }
}
