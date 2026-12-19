using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ImageProcessPass
    {
        private TextureHandle RecordEffectLayer(
            RenderGraph renderGraph,
            TextureHandle source,
            TextureHandle destination,
            ImageProcessRuntimeLayer runtimeLayer,
            int layerIndex,
            ContextContainer frameData)
        {
            switch (runtimeLayer.settings.effect)
            {
                case ImageProcessEffect.CustomMaterial:
                    return RecordCustomMaterialLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.AutoWhiteBalance:
                    return RecordAutoWhiteBalanceLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.ChangeFrameRate:
                    return RecordChangeFrameRateLayer(renderGraph, source, destination, runtimeLayer, layerIndex, frameData.Get<UniversalCameraData>());
                case ImageProcessEffect.ColorGradingCustom:
                    return RecordColorGradingCustomLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.CRTEffects:
                    return RecordCRTEffectsLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Distortion:
                    return RecordDistortionLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.DitheringCustom:
                    return RecordDitheringCustomLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.BlueNoise:
                    return RecordBlueNoiseLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.DownScaleResolution:
                    return RecordDownScaleResolutionLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.FilmBreathGateWeave:
                    return RecordFilmBreathGateWeaveLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Fisheye:
                    return RecordFisheyeLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.GateWeave:
                    return RecordGateWeaveLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.GrainCustom:
                    return RecordGrainCustomLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.IrisBlur:
                    return RecordIrisBlurLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.LensDistortionCustom:
                    return RecordLensDistortionCustomLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.LevelAdjustment:
                    return RecordLevelAdjustmentLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.MotionTrail:
                    return RecordMotionTrailLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Pixelize:
                    return RecordPixelizeLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.RGBBlur:
                    return RecordRGBBlurLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.RGBBlurV2:
                    return RecordRGBBlurV2Layer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.RGBChannelSeparator:
                    return RecordRGBChannelSeparatorLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.RGBSplit:
                    return RecordRGBSplitLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.SharpenBefore:
                    return RecordSharpenBeforeLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.SharpenAfter:
                    return RecordSharpenAfterLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Tube:
                    return RecordTubeLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.VignetteCustom:
                    return RecordVignetteCustomLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.RetroLookProBleedCustom:
                    return RecordRetroLookProBleedCustomLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.RetroLookProNoise2Custom:
                    return RecordRetroLookProNoise2CustomLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.RetroLookProOldFilm2Custom:
                    return RecordRetroLookProOldFilm2CustomLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.RetroLookProTVEffectCustom:
                    return RecordRetroLookProTVEffectCustomLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Gradient:
                    return RecordGradientLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Glow:
                    return RecordGlowLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.CenterColorCorrection:
                    return RecordCenterColorCorrectionLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.LED:
                    return RecordLEDLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Weather:
                    return RecordWeatherLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Particle:
                    return RecordParticleLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.CameraSwitcher:
                    return RecordCameraSwitcherLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.TransparentBackground:
                    return RecordTransparentBackgroundLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.VHS:
                    return RecordVHSLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.ToonMap:
                    return RecordToonMapLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Kuwahara:
                    return RecordKuwaharaLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.LensFlare:
                    return RecordLensFlareLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.CinematicBars:
                    return RecordCinematicBarsLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.GlitchArt:
                    return RecordGlitchArtLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.PrismFracture:
                    return RecordPrismFractureLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.SpeedLines:
                    return RecordSpeedLinesLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.SkyGodRays:
                    return RecordSkyGodRaysLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.LogoOverlay:
                    return RecordLogoOverlayLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Glass:
                    return RecordGlassLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.GradientMap:
                    return RecordGradientMapLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                case ImageProcessEffect.Halftone:
                    return RecordHalftoneLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
                default:
                    return RecordSinglePassLayer(renderGraph, source, destination, runtimeLayer, layerIndex);
            }
        }

        private TextureHandle RecordSinglePassLayer(
            RenderGraph renderGraph,
            TextureHandle source,
            TextureHandle destination,
            ImageProcessRuntimeLayer runtimeLayer,
            int layerIndex)
        {
            using (var builder = renderGraph.AddRasterRenderPass<PassData>($"{_passName} Layer {layerIndex}", out PassData passData, _profilingSampler))
            {
                passData.source = source;
                passData.layer = runtimeLayer.settings;
                passData.material = runtimeLayer.material;
                passData.passIndex = Mathf.Max(0, runtimeLayer.settings.passIndex);
                passData.rampTexture = runtimeLayer.rampTexture;

                builder.UseTexture(source, AccessFlags.Read);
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

                    ApplyLayerProperties(data.layer, data.material);
                    ApplyLayerRamp(data.rampTexture, data.material);
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, data.passIndex);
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
