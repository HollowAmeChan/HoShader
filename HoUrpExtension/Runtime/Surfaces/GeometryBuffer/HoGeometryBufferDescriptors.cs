using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.GeometryBuffer
{
    internal static class HoGeometryBufferDescriptors
    {
        internal static RenderTextureDescriptor CreateColorDescriptor(RenderTextureDescriptor cameraTextureDescriptor, HoGeometryBufferSettings settings)
        {
            int divisor = Mathf.Max(1, (int)settings.renderScale);
            RenderTextureDescriptor descriptor = cameraTextureDescriptor;
            descriptor.depthBufferBits = 0;
            descriptor.depthStencilFormat = GraphicsFormat.None;
            // Auxiliary geometry data is sampled as a regular texture.
            descriptor.msaaSamples = 1;
            descriptor.bindMS = false;
            descriptor.width = Mathf.Max(1, descriptor.width / divisor);
            descriptor.height = Mathf.Max(1, descriptor.height / divisor);
            return descriptor;
        }

        internal static RenderTextureDescriptor CreateDepthDescriptor(RenderTextureDescriptor cameraTextureDescriptor, HoGeometryBufferSettings settings)
        {
            return CreateDepthDescriptor(cameraTextureDescriptor, settings, 1, false);
        }

        internal static RenderTextureDescriptor CreateDepthDescriptor(RenderTextureDescriptor cameraTextureDescriptor, HoGeometryBufferSettings settings, int msaaSamples, bool bindMS)
        {
            int divisor = Mathf.Max(1, (int)settings.renderScale);
            int width = Mathf.Max(1, cameraTextureDescriptor.width / divisor);
            int height = Mathf.Max(1, cameraTextureDescriptor.height / divisor);
            GraphicsFormat depthFormat = HoGeometryBufferFormatUtility.GetDepthStencilFormat(cameraTextureDescriptor);
            RenderTextureDescriptor descriptor = new RenderTextureDescriptor(width, height, GraphicsFormat.None, depthFormat);
            descriptor.dimension = cameraTextureDescriptor.dimension;
            descriptor.volumeDepth = cameraTextureDescriptor.volumeDepth;
            descriptor.msaaSamples = Mathf.Max(1, msaaSamples);
            descriptor.bindMS = bindMS && descriptor.msaaSamples > 1;
            descriptor.useMipMap = false;
            descriptor.autoGenerateMips = false;
            descriptor.useDynamicScale = cameraTextureDescriptor.useDynamicScale;
            descriptor.vrUsage = cameraTextureDescriptor.vrUsage;
            return descriptor;
        }

        internal static int GetSupportedMsaaSampleCount(RenderTextureDescriptor cameraTextureDescriptor, HoGeometryBufferSettings settings)
        {
            if (settings == null ||
                cameraTextureDescriptor.msaaSamples <= 1 ||
                SystemInfo.supportsMultisampledTextures == 0)
            {
                return 1;
            }

            int requestedSamples = Mathf.Max(1, cameraTextureDescriptor.msaaSamples);
            RenderTextureDescriptor colorDescriptor = CreateColorDescriptor(cameraTextureDescriptor, settings);
            colorDescriptor.msaaSamples = requestedSamples;
            colorDescriptor.bindMS = false;
            GraphicsFormat colorFormat = HoGeometryBufferFormatUtility.GetHighPrecisionGraphicsFormat();
            if (colorFormat != GraphicsFormat.None)
            {
                colorDescriptor.graphicsFormat = colorFormat;
            }

            RenderTextureDescriptor depthDescriptor = CreateDepthDescriptor(cameraTextureDescriptor, settings, requestedSamples, false);
            int colorSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(colorDescriptor);
            int depthSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(depthDescriptor);
            int supportedSamples = Mathf.Min(requestedSamples, colorSamples, depthSamples);
            return supportedSamples > 1 ? supportedSamples : 1;
        }
    }
}
