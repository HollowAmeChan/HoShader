using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ColorEffects
    {
        private static readonly int PreGlowTexture = Shader.PropertyToID("_HoPreGlowTexture");

        internal TextureHandle Record(
            RenderGraph renderGraph,
            TextureHandle source,
            TextureHandle destination,
            HoPostRuntimeLayer runtimeLayer,
            int layerIndex,
            ContextContainer frameData, TextureHandle beforeGlow = default)
        {
            switch (runtimeLayer.settings.effect)
            {
                case HoPostEffect.ChangeFrameRate:
                    return RecordChangeFrameRateLayer(renderGraph, source, destination, runtimeLayer, layerIndex, frameData.Get<UniversalCameraData>());
                case HoPostEffect.Glow:
                    return RecordGlowLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case HoPostEffect.IrisBlur:
                    return RecordIrisBlurLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case HoPostEffect.RGBBlurV2:
                    return RecordRGBBlurV2Layer(renderGraph, source, destination, runtimeLayer, layerIndex);
                default:
                    return RecordSinglePassLayer(renderGraph, source, destination, runtimeLayer, layerIndex, beforeGlow);
            }
        }

        private TextureHandle RecordSinglePassLayer(
            RenderGraph renderGraph,
            TextureHandle source,
            TextureHandle destination,
            HoPostRuntimeLayer runtimeLayer,
            int layerIndex, TextureHandle beforeGlow)
        {
            using (var builder = renderGraph.AddRasterRenderPass<PassData>($"{_passName} Layer {layerIndex}", out PassData passData, _profilingSampler))
            {
                passData.source = source;
                passData.layer = runtimeLayer.settings;
                passData.material = runtimeLayer.material;
                passData.passIndex = Mathf.Max(0, runtimeLayer.settings.passIndex);
                passData.rampTexture = runtimeLayer.rampTexture;
                passData.clock = runtimeLayer.clock;

                builder.UseTexture(source, AccessFlags.Read);
                if (runtimeLayer.material.HasProperty(PreGlowTexture))
                {
                    passData.originalTexture = beforeGlow.IsValid() ? beforeGlow : source;
                    if (beforeGlow.IsValid() && !beforeGlow.Equals(source)) builder.UseTexture(beforeGlow, AccessFlags.Read);
                }
                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    if (!IsMaterialUsable(data.material))
                    {
                        Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), 0.0f, false);
                        return;
                    }

                    if (HoPostClock.UsesShaderTime(data.layer.effect))
                    {
                        bool builtIn = data.layer.materialOverride == null && data.layer.shaderOverride == null;
                        data.material.SetVector(ColorShaderIDs.ClockId, builtIn ? data.clock.ShaderValue : Vector4.zero);
                    }
                    ApplyLayerProperties(data.layer, data.material);
                    ApplyLayerRamp(data.rampTexture, data.material);
                    if (data.originalTexture.IsValid())
                    {
                        var block = context.renderGraphPool.GetTempMaterialPropertyBlock();
                        block.SetTexture(GlowSourceId, (Texture)data.source);
                        block.SetVector(GlowScaleBiasId, new Vector4(1, 1, 0, 0));
                        block.SetTexture(PreGlowTexture, (Texture)data.originalTexture);
                        CoreUtils.DrawFullScreen(context.cmd, data.material, block, data.passIndex);
                    }
                    else Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, data.passIndex);
                });
            }

            return destination;
        }

        private static bool IsMaterialUsable(Material material)
        {
            return material != null && material.shader != null && material.shader.isSupported;
        }
    }
}
