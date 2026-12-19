using UnityEngine;
using UnityEngine.Experimental.Rendering;
// SSS 的输入全部来自 AC 门面（覆盖率吃 OB 身份池、表面数值吃 SB），MB 在这条链上已经没有输入：

namespace HoUrpExtension.SubsurfaceScattering
{
    internal static class HoSubsurfaceScatteringDescriptors
    {
        internal static GraphicsFormat GetColorGraphicsFormat(RenderTextureDescriptor cameraTextureDescriptor)
        {
            if (cameraTextureDescriptor.graphicsFormat != GraphicsFormat.None &&
                SystemInfo.IsFormatSupported(cameraTextureDescriptor.graphicsFormat, GraphicsFormatUsage.Render))
            {
                return cameraTextureDescriptor.graphicsFormat;
            }

            if (SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.Render))
            {
                return GraphicsFormat.R16G16B16A16_SFloat;
            }

            return SystemInfo.GetGraphicsFormat(DefaultFormat.HDR);
        }
    }
}
