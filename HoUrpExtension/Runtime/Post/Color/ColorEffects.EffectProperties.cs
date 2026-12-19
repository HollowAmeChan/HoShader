using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ColorEffects
    {
        internal static void ApplyLayerProperties(HoPostLayer layer, Material material)
        {
            LayerPropertyBlock properties = LayerPropertyBlock.FromLayer(layer);
            ApplyEffectPropertyDefaults(layer.effect, ref properties);

            material.SetFloat(ColorShaderIDs.IntensityId, layer.intensity);
            material.SetFloat(ColorShaderIDs.SharpnessId, properties.Sharpness);
            material.SetFloat(ColorShaderIDs.ModeId, layer.parameters0.x);
            material.SetFloat(ColorShaderIDs.AngleId, layer.parameters0.z * Mathf.Deg2Rad);
            material.SetFloat(ColorShaderIDs.LayerBlendModeId, (float)layer.blendMode);

            material.SetColor(ColorShaderIDs.LayerColorId, properties.Color);
            material.SetFloat(ColorShaderIDs.LayerTextureEnabledId, layer.texture != null ? 1.0f : 0.0f);
            material.SetVector(ColorShaderIDs.LayerParams0Id, properties.Params0);
            material.SetVector(ColorShaderIDs.LayerParams1Id, properties.Params1);
            material.SetVector(ColorShaderIDs.LayerParams2Id, properties.Params2);
            material.SetVector(ColorShaderIDs.LayerParams3Id, properties.Params3);
            material.SetVector(ColorShaderIDs.LayerParams4Id, properties.Params4);
            material.SetVector(ColorShaderIDs.LayerParams5Id, properties.Params5);
            material.SetVector(ColorShaderIDs.LayerParams6Id, properties.Params6);
            material.SetVector(ColorShaderIDs.LayerParams7Id, properties.Params7);
            material.SetVector(ColorShaderIDs.LayerParams8Id, properties.Params8);
            material.SetVector(ColorShaderIDs.LayerParams9Id, properties.Params9);
            material.SetVector(ColorShaderIDs.LayerParams10Id, properties.Params10);
            material.SetVector(ColorShaderIDs.LayerParams11Id, properties.Params11);
            material.SetVector(ColorShaderIDs.LayerParams12Id, properties.Params12);
            if (layer.texture != null)
            {
                material.SetTexture(ColorShaderIDs.LayerTextureId, layer.texture);
            }

            material.SetVector(
                ColorShaderIDs.LogoTextureEnabled0Id,
                new Vector4(
                    layer.logoTexture0 != null ? 1.0f : 0.0f,
                    layer.logoTexture1 != null ? 1.0f : 0.0f,
                    layer.logoTexture2 != null ? 1.0f : 0.0f,
                    layer.logoTexture3 != null ? 1.0f : 0.0f));
            material.SetVector(
                ColorShaderIDs.LogoTextureEnabled1Id,
                new Vector4(
                    layer.logoTexture4 != null ? 1.0f : 0.0f,
                    layer.logoTexture5 != null ? 1.0f : 0.0f,
                    layer.logoTexture6 != null ? 1.0f : 0.0f,
                    layer.logoTexture7 != null ? 1.0f : 0.0f));
            SetLogoTexture(material, 0, layer.logoTexture0);
            SetLogoTexture(material, 1, layer.logoTexture1);
            SetLogoTexture(material, 2, layer.logoTexture2);
            SetLogoTexture(material, 3, layer.logoTexture3);
            SetLogoTexture(material, 4, layer.logoTexture4);
            SetLogoTexture(material, 5, layer.logoTexture5);
            SetLogoTexture(material, 6, layer.logoTexture6);
            SetLogoTexture(material, 7, layer.logoTexture7);
        }

        private static void ApplyLayerRamp(Texture2D ramp, Material material)
        {
            material.SetFloat(ColorShaderIDs.LayerRampTextureEnabledId, ramp != null ? 1.0f : 0.0f);
            if (ramp == null)
            {
                return;
            }

            material.SetTexture(ColorShaderIDs.LayerRampTextureId, ramp);
            // The shader stretches its ramp coordinate by half a texel (see GradientMap.shader), so
            // it needs the texel size; passing it explicitly keeps the binding independent of
            // whether Unity fills in _LayerRampTex_TexelSize for a runtime-created texture.
            material.SetVector(
                ColorShaderIDs.LayerRampTexelSizeId,
                new Vector4(1.0f / Mathf.Max(ramp.width, 1), 1.0f / Mathf.Max(ramp.height, 1), ramp.width, ramp.height));
        }

        private static void SetLogoTexture(Material material, int index, Texture texture)
        {
            if (texture == null)
            {
                return;
            }

            material.SetTexture(ColorShaderIDs.LogoTextureIds[index], texture);
            material.SetVector(
                ColorShaderIDs.LogoTextureTexelSizeIds[index],
                new Vector4(
                    1.0f / Mathf.Max(texture.width, 1),
                    1.0f / Mathf.Max(texture.height, 1),
                    texture.width,
                    texture.height));
        }

        private static void ApplyEffectPropertyDefaults(HoPostEffect effect, ref LayerPropertyBlock properties)
        {
            switch (effect)
            {
                case HoPostEffect.Fisheye:
                    ApplyFisheyePropertyDefaults(ref properties);
                    break;
                case HoPostEffect.SharpenBefore:
                case HoPostEffect.SharpenAfter:
                    ApplySharpenPropertyDefaults(ref properties);
                    break;
                case HoPostEffect.SkyGodRays:
                    ApplySkyGodRaysPropertyDefaults(ref properties);
                    break;
                case HoPostEffect.LogoOverlay:
                    ApplyLogoOverlayPropertyDefaults(ref properties);
                    break;
            }
        }

        private struct LayerPropertyBlock
        {
            public float Sharpness;
            public Color Color;
            public Vector4 Params0;
            public Vector4 Params1;
            public Vector4 Params2;
            public Vector4 Params3;
            public Vector4 Params4;
            public Vector4 Params5;
            public Vector4 Params6;
            public Vector4 Params7;
            public Vector4 Params8;
            public Vector4 Params9;
            public Vector4 Params10;
            public Vector4 Params11;
            public Vector4 Params12;

            public static LayerPropertyBlock FromLayer(HoPostLayer layer)
            {
                return new LayerPropertyBlock
                {
                    Sharpness = layer.parameters0.x,
                    Color = layer.color,
                    Params0 = layer.parameters0,
                    Params1 = layer.parameters1,
                    Params2 = layer.parameters2,
                    Params3 = layer.parameters3,
                    Params4 = layer.parameters4,
                    Params5 = layer.parameters5,
                    Params6 = layer.parameters6,
                    Params7 = layer.parameters7,
                    Params8 = layer.parameters8,
                    Params9 = layer.parameters9,
                    Params10 = layer.parameters10,
                    Params11 = layer.parameters11,
                    Params12 = layer.parameters12
                };
            }
        }

    }
}
