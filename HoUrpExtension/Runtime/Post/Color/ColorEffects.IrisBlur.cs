using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.PostProcessing
{
    public sealed partial class HoPostLayer
    {
        // Legacy profiles use zero as the unset value. Resolve it once in UV units
        // for both the shader and the inspector-space (-1..1) animation channel.
        internal float IrisRadius => explicitValues.x > 0 || parameters1.x > 0 ? parameters1.x : 1;
        internal Vector2 IrisCenter => explicitValues.y == 0 && Mathf.Abs(parameters2.x) + Mathf.Abs(parameters2.y) < .0001f
            ? new Vector2(.5f, .5f) : new Vector2(parameters2.x, parameters2.y);
        internal float IrisCenterSize => explicitValues.z > 0 || parameters2.z > 0 ? parameters2.z : .8f;
        internal float IrisSoftness => explicitValues.w > 0 || parameters2.w > 0 ? parameters2.w : .1f;
    }

    internal sealed partial class ColorEffects
    {
        private static IrisBlurParameters GetIrisBlurParameters(HoPostLayer layer)
        {
            Vector4 parameters0 = layer.parameters0;
            Vector4 parameters1 = layer.parameters1;
            Vector4 parameters3 = layer.parameters3;

            return new IrisBlurParameters
            {
                resolutionType = Mathf.Clamp(Mathf.RoundToInt(parameters0.x), 0, 1),
                customResolution = new Vector2Int(Mathf.RoundToInt(parameters0.y), Mathf.RoundToInt(parameters0.z)),
                radius = layer.IrisRadius,
                downScale = Mathf.Clamp(Mathf.RoundToInt(parameters1.y > 0.0f ? parameters1.y : 2.0f), 1, 4),
                iterations = Mathf.Clamp(Mathf.RoundToInt(parameters1.z > 0.0f ? parameters1.z : 3.0f), 1, 8),
                center = layer.IrisCenter,
                centerSize = layer.IrisCenterSize,
                smoothness = layer.IrisSoftness,
                enableRgbSplit = parameters3.x > 0.5f,
                blurRadiusR = Mathf.Max(0.0f, parameters3.y),
                blurRadiusG = Mathf.Max(0.0f, parameters3.z),
                blurRadiusB = Mathf.Max(0.0f, parameters3.w),
                distance = Mathf.Max(0.0f, parameters0.w),
                angleRadians = parameters1.w * Mathf.Deg2Rad
            };
        }

        private TextureHandle RecordIrisBlurLayer(
            RenderGraph renderGraph,
            TextureHandle source,
            TextureHandle destination,
            HoPostRuntimeLayer runtimeLayer,
            int layerIndex)
        {
            TextureDesc sourceDesc = renderGraph.GetTextureDesc(source);
            HoPostLayer layer = runtimeLayer.settings;
            Material material = runtimeLayer.material;
            IrisBlurParameters parameters = GetIrisBlurParameters(layer);
            // Downsampling alone would still blur the image at the end of a fade.
            if (parameters.radius <= 0 && !parameters.enableRgbSplit) return source;

            int width = parameters.resolutionType == 1 && parameters.customResolution.x > 0 ? parameters.customResolution.x : sourceDesc.width;
            int height = parameters.resolutionType == 1 && parameters.customResolution.y > 0 ? parameters.customResolution.y : sourceDesc.height;
            width = Mathf.Max(1, width / parameters.downScale);
            height = Mathf.Max(1, height / parameters.downScale);

            TextureDesc blurDesc = sourceDesc;
            blurDesc.name = $"_HoPostIrisBlur_{layerIndex}";
            blurDesc.width = width;
            blurDesc.height = height;
            blurDesc.clearBuffer = false;
            blurDesc.depthBufferBits = 0;
            HoPostTextures.EnsureHdrTextureDesc(ref blurDesc);

            TextureHandle blurA = renderGraph.CreateTexture(blurDesc);
            TextureHandle blurB = renderGraph.CreateTexture(blurDesc);
            float screenRatio = Mathf.Max(1.0f, sourceDesc.width) / Mathf.Max(1.0f, sourceDesc.height);

            TextureHandle current = AddIrisPass(renderGraph, source, blurA, material, 0, parameters, screenRatio, runtimeLayer.settings, _profilingSampler, _passName);
            TextureHandle next = blurB;
            for (int i = 1; i < parameters.iterations; i++)
            {
                TextureHandle passSource = current;
                TextureHandle passDestination = next;
                current = AddIrisPass(renderGraph, passSource, passDestination, material, 1, parameters, screenRatio, runtimeLayer.settings, _profilingSampler, _passName);
                next = passSource;
            }

            return AddIrisPass(renderGraph, source, destination, material, 2, parameters, screenRatio, runtimeLayer.settings, _profilingSampler, _passName, current);
        }

        private TextureHandle AddIrisPass(
            RenderGraph renderGraph,
            TextureHandle source,
            TextureHandle destination,
            Material material,
            int passIndex,
            IrisBlurParameters parameters,
            float screenRatio,
            HoPostLayer layer,
            ProfilingSampler passProfilingSampler,
            string label,
            TextureHandle blurredTexture = default)
        {
            using (var builder = renderGraph.AddRasterRenderPass<PassData>($"{label} Iris", out PassData passData, passProfilingSampler))
            {
                passData.source = source;
                passData.layer = layer;
                passData.material = material;
                passData.passIndex = Mathf.Max(0, passIndex);
                passData.radius = parameters.radius;
                passData.screenRatio = screenRatio;
                passData.center = parameters.center;
                passData.centerSize = parameters.centerSize;
                passData.smoothness = parameters.smoothness;
                passData.distance = parameters.distance;
                passData.angle = parameters.angleRadians;
                passData.blurOffsetR = parameters.blurRadiusR;
                passData.blurOffsetG = parameters.blurRadiusG;
                passData.blurOffsetB = parameters.blurRadiusB;
                passData.enableRgbSplit = parameters.enableRgbSplit;
                passData.blurredTexture = blurredTexture;

                builder.UseTexture(source, AccessFlags.Read);
                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);

                if (blurredTexture.IsValid())
                {
                    builder.UseTexture(blurredTexture, AccessFlags.Read);
                    builder.SetGlobalTextureAfterPass(blurredTexture, ColorShaderIDs.BlurredTexId);
                }

                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    ApplyLayerProperties(data.layer, data.material);
                    data.material.SetFloat(ColorShaderIDs.RadiusId, data.radius * 0.01f);
                    data.material.SetFloat(ColorShaderIDs.ScreenRatioId, data.screenRatio);
                    data.material.SetVector(ColorShaderIDs.CenterId, new Vector4(data.center.x, data.center.y, 0.0f, 0.0f));
                    data.material.SetFloat(ColorShaderIDs.CenterSizeId, 1.0f - data.centerSize);
                    data.material.SetFloat(ColorShaderIDs.SmoothnessId, data.smoothness);
                    data.material.SetFloat(ColorShaderIDs.BlurOffsetRId, data.blurOffsetR * 0.01f);
                    data.material.SetFloat(ColorShaderIDs.BlurOffsetGId, data.blurOffsetG * 0.01f);
                    data.material.SetFloat(ColorShaderIDs.BlurOffsetBId, data.blurOffsetB * 0.01f);
                    data.material.SetFloat(ColorShaderIDs.DistanceId, data.distance * 0.01f);
                    data.material.SetFloat(ColorShaderIDs.AngleId, data.angle);

                    if (data.enableRgbSplit)
                    {
                        data.material.EnableKeyword("ENABLE_RGBSPLIT");
                    }
                    else
                    {
                        data.material.DisableKeyword("ENABLE_RGBSPLIT");
                    }

                    if (data.blurredTexture.IsValid())
                    {
                        context.cmd.SetGlobalTexture(ColorShaderIDs.BlurredTexId, data.blurredTexture);
                    }

                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, data.passIndex);
                });
            }

            return destination;
        }

    }
}
