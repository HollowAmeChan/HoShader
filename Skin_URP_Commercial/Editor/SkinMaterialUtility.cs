using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    public static class SkinMaterialUtility
    {
        public static void ValidateMaterial(Material material)
        {
            if (material != null && material.HasProperty("_HasEnvironmentCube"))
                {
                float assigned = material.GetTexture("_EnvironmentCube") != null ? 1f : 0f;
                if (material.GetFloat("_HasEnvironmentCube") != assigned) material.SetFloat("_HasEnvironmentCube", assigned);
            }
            if (material == null || material.shader == null || material.shader.name != "Ho/Skin/URP/Commercial") return;
            // ThreeBand mode must not create unused native curves or assign a palette.
            // Existing native references survive switching and remain readable below.
            if (material.GetFloat("_ShadowMode") < 0.5f)
            {
                // Import workers cannot add subassets; the main editor establishes ownership.
                if (!AssetDatabase.IsAssetImportWorkerProcess()) SkinLutAssets.MaterialCurve(material);
                var response = material.GetTexture("_SkinResponseLUT");
                bool custom = material.GetFloat("_ShadowPaletteCustom") > 0.5f;
                if ((!custom && response == null) || AssetDatabase.GetAssetPath(response) == SkinLutAssets.LegacyResponsePath)
                    material.SetTexture("_SkinResponseLUT", AssetDatabase.LoadAssetAtPath<Texture2D>(SkinLutAssets.DefaultResponsePath));
            }
            SetFlag(material, "_HasShadowCurveLUT", material.GetTexture("_ShadowCurveLUT") != null);
            SetFlag(material, "_HasSkinResponseLUT", material.GetTexture("_SkinResponseLUT") != null);
            SetPaletteEncoding(material);
            SetLookupSize(material, "_ShadowCurveLUT", "_ShadowCurveLutSize");
            SetLookupSize(material, "_SkinResponseLUT", "_SkinResponseLutSize");
            SetKeyword(material, "_ALPHATEST_ON", material.GetFloat("_AlphaClip") > 0.5f);
            SetKeyword(material, "_SKIN_RIM", material.GetFloat("_EnableRim") > 0.5f);
            SetKeyword(material, "_SKIN_RIMSHADE", material.GetFloat("_EnableRimShade") > 0.5f);
            string renderType = material.GetFloat("_AlphaClip") > 0.5f ? "TransparentCutout" : "Opaque";
            if (material.GetTag("RenderType", false) != renderType) material.SetOverrideTag("RenderType", renderType);
        }

        private static void SetKeyword(Material material, string keyword, bool enabled)
        {
            if (material.IsKeywordEnabled(keyword) == enabled) return;
            if (enabled) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        private static void SetPaletteEncoding(Material material)
        {
            var texture = material.GetTexture("_SkinResponseLUT") as Texture2D;
            string path = AssetDatabase.GetAssetPath(texture);
            var importer = string.IsNullOrEmpty(path) ? null : AssetImporter.GetAtPath(path);
            // The source-encoding tag follows copied PNG/meta files as well as UPM resources.
            bool manualSRGB = importer != null && importer.userData == SkinLutAssets.PaletteEncodingTag;
            // Ordinary custom sRGB textures retain hardware decoding. Also handle custom
            // encoded RGB16/RGBA16 textures, whose GPU formats have no sRGB variant.
            if (texture != null && texture.isDataSRGB &&
                (texture.format == TextureFormat.RGB48 || texture.format == TextureFormat.RGBA64)) manualSRGB = true;
            SetFlag(material, "_SkinResponseManualSRGB", manualSRGB);
        }

        private static void SetFlag(Material material, string property, bool enabled)
        {
            float value = enabled ? 1f : 0f;
            if (material.GetFloat(property) != value) material.SetFloat(property, value);
        }

        private static void SetLookupSize(Material material, string textureProperty, string sizeProperty)
        {
            Texture texture = material.GetTexture(textureProperty);
            if (texture == null) return;
            var size = new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height);
            // Store dimensions explicitly: newly baked sub-assets must sample correctly on their first draw.
            if (material.GetVector(sizeProperty) != size) material.SetVector(sizeProperty, size);
        }
    }
}
