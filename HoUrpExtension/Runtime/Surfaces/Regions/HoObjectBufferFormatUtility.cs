using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace HoUrpExtension.ObjectBuffer
{
    internal static class HoObjectBufferFormatUtility
    {
        // One normalized 16-bit identity per sample. The resolver reconstructs integer IDs.
        public const GraphicsFormat SampleFormat = GraphicsFormat.R16_UNorm;

        public static GraphicsFormat GetLayerGraphicsFormat()
        {
            return IsUsable(GraphicsFormat.R8G8B8A8_UNorm) ? GraphicsFormat.R8G8B8A8_UNorm : GraphicsFormat.B8G8R8A8_UNorm;
        }

        public static GraphicsFormat GetDepthStencilFormat(RenderTextureDescriptor cameraTextureDescriptor)
        {
            GraphicsFormat format = cameraTextureDescriptor.depthStencilFormat;
            if (IsUsable(format))
            {
                return format;
            }

            format = CoreUtils.GetDefaultDepthStencilFormat();
            if (IsUsable(format))
            {
                return format;
            }

            format = GraphicsFormatUtility.GetDepthStencilFormat(24);
            if (IsUsable(format))
            {
                return format;
            }

            return GraphicsFormat.D32_SFloat;
        }

        /// <summary>
        /// 协商本 feature 自建 MSAA 的采样数：从 <paramref name="requestedSamples"/> 往下取平台支持的最大值。
        /// 不支持多重采样纹理时返回 1（此时覆盖率退化成 0/1——这是平台能力问题，不是"跟随相机"）。
        /// </summary>
        public static int GetSupportedSampleCount(RenderTextureDescriptor cameraTextureDescriptor, int requestedSamples)
        {
            if (SystemInfo.supportsMultisampledTextures == 0 || requestedSamples <= 1)
            {
                return 1;
            }

            if (!IsUsable(SampleFormat))
            {
                return 1;
            }

            int samples = Mathf.Max(2, requestedSamples);
            var idDescriptor = new RenderTextureDescriptor(
                Mathf.Max(1, cameraTextureDescriptor.width),
                Mathf.Max(1, cameraTextureDescriptor.height),
                SampleFormat,
                GraphicsFormat.None)
            {
                msaaSamples = samples,
                bindMS = false
            };

            int supported = SystemInfo.GetRenderTextureSupportedMSAASampleCount(idDescriptor);
            // RGBA8 also carries the correlated semantic sample packet. Negotiate a common sample count.
            {
                var semanticDescriptor = new RenderTextureDescriptor(
                    Mathf.Max(1, cameraTextureDescriptor.width),
                    Mathf.Max(1, cameraTextureDescriptor.height),
                    GetLayerGraphicsFormat(),
                    GraphicsFormat.None)
                {
                    msaaSamples = samples,
                    bindMS = false
                };

                supported = Mathf.Min(supported, SystemInfo.GetRenderTextureSupportedMSAASampleCount(semanticDescriptor));
            }

            var depthDescriptor = CreateDepthDescriptor(cameraTextureDescriptor, samples, false);
            supported = Mathf.Min(supported, SystemInfo.GetRenderTextureSupportedMSAASampleCount(depthDescriptor));

            return Mathf.Clamp(supported, 1, samples);
        }

        public static RenderTextureDescriptor CreateDepthDescriptor(RenderTextureDescriptor cameraTextureDescriptor, int samples, bool bindMS)
        {
            var descriptor = new RenderTextureDescriptor(
                Mathf.Max(1, cameraTextureDescriptor.width),
                Mathf.Max(1, cameraTextureDescriptor.height),
                GraphicsFormat.None,
                GetDepthStencilFormat(cameraTextureDescriptor))
            {
                dimension = cameraTextureDescriptor.dimension,
                volumeDepth = cameraTextureDescriptor.volumeDepth,
                msaaSamples = Mathf.Max(1, samples),
                useMipMap = false,
                autoGenerateMips = false,
                useDynamicScale = cameraTextureDescriptor.useDynamicScale,
                vrUsage = cameraTextureDescriptor.vrUsage
            };
            descriptor.bindMS = bindMS && descriptor.msaaSamples > 1;
            return descriptor;
        }

        private static bool IsUsable(GraphicsFormat format)
        {
            return format != GraphicsFormat.None && SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render);
        }
    }
}
