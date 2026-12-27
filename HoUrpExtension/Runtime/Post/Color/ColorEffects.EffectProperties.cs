using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ColorEffects
    {
        internal static void ApplyLayerProperties(HoPostLayer layer, Material material)
        {

            material.SetFloat(ColorShaderIDs.IntensityId, layer.intensity);
            material.SetFloat(ColorShaderIDs.SharpnessId, layer.parameters0.x);
            material.SetFloat(ColorShaderIDs.ModeId, layer.parameters0.x);
            material.SetFloat(ColorShaderIDs.AngleId, layer.parameters0.z * Mathf.Deg2Rad);
            material.SetFloat(ColorShaderIDs.LayerBlendModeId, (float)layer.blendMode);

            material.SetColor(ColorShaderIDs.LayerColorId, layer.color);
            if (layer.effect is HoPostEffect.Weather or HoPostEffect.SkyGodRays or HoPostEffect.GrainCustom)
                material.SetVector(ColorShaderIDs.ExplicitValuesId, layer.explicitValues);
            material.SetFloat(ColorShaderIDs.LayerTextureEnabledId, layer.texture != null ? 1.0f : 0.0f);
            material.SetVector(ColorShaderIDs.LayerParams0Id, layer.parameters0);
            material.SetVector(ColorShaderIDs.LayerParams1Id, layer.parameters1);
            material.SetVector(ColorShaderIDs.LayerParams2Id, layer.parameters2);
            material.SetVector(ColorShaderIDs.LayerParams3Id, layer.parameters3);
            material.SetVector(ColorShaderIDs.LayerParams4Id, layer.parameters4);
            material.SetVector(ColorShaderIDs.LayerParams5Id, layer.parameters5);
            material.SetVector(ColorShaderIDs.LayerParams6Id, layer.parameters6);
            material.SetVector(ColorShaderIDs.LayerParams7Id, layer.parameters7);
            material.SetVector(ColorShaderIDs.LayerParams8Id, layer.parameters8);
            material.SetVector(ColorShaderIDs.LayerParams9Id, layer.parameters9);
            material.SetVector(ColorShaderIDs.LayerParams10Id, layer.parameters10);
            material.SetVector(ColorShaderIDs.LayerParams11Id, layer.parameters11);
            material.SetVector(ColorShaderIDs.LayerParams12Id, layer.parameters12);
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
    }
}
