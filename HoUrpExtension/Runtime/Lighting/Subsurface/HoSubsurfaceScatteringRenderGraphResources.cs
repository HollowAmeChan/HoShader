using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
// SSS 的输入全部来自 AC 门面（覆盖率吃 OB 身份池、表面数值吃 SB），MB 在这条链上已经没有输入：

namespace HoUrpExtension.SubsurfaceScattering
{
    internal sealed class HoSubsurfaceScatteringRenderGraphResources : ContextItem
    {
        public TextureHandle sourceTexture = TextureHandle.nullHandle;
        public TextureHandle diffusionTexture = TextureHandle.nullHandle;
        public TextureHandle transmissionTexture = TextureHandle.nullHandle;
        public TextureHandle transmissionTempTexture = TextureHandle.nullHandle;

        public override void Reset()
        {
            sourceTexture = TextureHandle.nullHandle;
            diffusionTexture = TextureHandle.nullHandle;
            transmissionTexture = TextureHandle.nullHandle;
            transmissionTempTexture = TextureHandle.nullHandle;
        }

        public static TextureDesc CreateDescriptor(
            RenderTextureDescriptor cameraTextureDescriptor,
            HoSubsurfaceScatteringSettings settings,
            string name)
        {
            int divisor = Mathf.Max(1, (int)settings.renderScale);
            TextureDesc descriptor = new TextureDesc(
                Mathf.Max(1, cameraTextureDescriptor.width / divisor),
                Mathf.Max(1, cameraTextureDescriptor.height / divisor));
            descriptor.name = name;
            descriptor.format = HoSubsurfaceScatteringDescriptors.GetColorGraphicsFormat(cameraTextureDescriptor);
            descriptor.dimension = cameraTextureDescriptor.dimension;
            descriptor.slices = cameraTextureDescriptor.volumeDepth;
            descriptor.depthBufferBits = 0;
            descriptor.msaaSamples = MSAASamples.None;
            descriptor.clearBuffer = false;
            descriptor.filterMode = FilterMode.Bilinear;
            descriptor.wrapMode = TextureWrapMode.Clamp;
            descriptor.useDynamicScale = cameraTextureDescriptor.useDynamicScale;
            descriptor.useDynamicScaleExplicit = cameraTextureDescriptor.useDynamicScaleExplicit;
            descriptor.vrUsage = cameraTextureDescriptor.vrUsage;
            return descriptor;
        }
    }
}
