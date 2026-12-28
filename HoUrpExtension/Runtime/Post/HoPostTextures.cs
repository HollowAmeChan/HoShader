using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.PostProcessing
{
    internal static class HoPostTextures
    {
        internal static void EnsureHdrDescriptor(ref RenderTextureDescriptor descriptor)
        {
            GraphicsFormat hdrFormat = GetHdrGraphicsFormat();
            if (hdrFormat != GraphicsFormat.None)
            {
                descriptor.graphicsFormat = hdrFormat;
            }
        }

        internal static void EnsureHdrTextureDesc(ref TextureDesc descriptor, bool preservePackedHdr = false)
        {
            if (preservePackedHdr && descriptor.colorFormat == GraphicsFormat.B10G11R11_UFloatPack32)
                return;
            GraphicsFormat hdrFormat = GetHdrGraphicsFormat();
            if (hdrFormat != GraphicsFormat.None)
            {
                descriptor.format = hdrFormat;
            }
        }

        private static GraphicsFormat GetHdrGraphicsFormat()
        {
            const GraphicsFormat preferredFormat = GraphicsFormat.R16G16B16A16_SFloat;
            return SystemInfo.IsFormatSupported(preferredFormat, GraphicsFormatUsage.Render)
                ? preferredFormat
                : GraphicsFormat.None;
        }

    }
}
