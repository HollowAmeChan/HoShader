using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    public static class SkinMaterialUtility
    {
        public static void ValidateMaterial(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != "HoShader/Skin/URP/Skin") return;
            // ShaderGUI validation also runs in import workers, where adding subassets is forbidden.
            // The main editor's delayed material postprocessor establishes resource ownership.
            if (!AssetDatabase.IsAssetImportWorkerProcess()) SkinLutAssets.MaterialCurve(material);
            var response = material.GetTexture("_SkinResponseLUT");
            bool custom = material.GetFloat("_ShadowPaletteCustom") > 0.5f;
            if ((!custom && response == null) || AssetDatabase.GetAssetPath(response) == SkinLutAssets.LegacyResponsePath)
                material.SetTexture("_SkinResponseLUT", AssetDatabase.LoadAssetAtPath<Texture2D>(SkinLutAssets.DefaultResponsePath));
            SetFlag(material, "_HasShadowCurveLUT", material.GetTexture("_ShadowCurveLUT") != null);
            SetFlag(material, "_HasSkinResponseLUT", material.GetTexture("_SkinResponseLUT") != null);
            SetLookupSize(material, "_ShadowCurveLUT", "_ShadowCurveLutSize");
            SetLookupSize(material, "_SkinResponseLUT", "_SkinResponseLutSize");
            SetKeyword(material, "_ALPHATEST_ON", material.GetFloat("_AlphaClip") > 0.5f);
            SetKeyword(material, "_SKIN_RIM", material.GetFloat("_EnableRim") > 0.5f);
            SetKeyword(material, "_SKIN_RIMSHADE", material.GetFloat("_EnableRimShade") > 0.5f);
            material.SetOverrideTag("RenderType", material.GetFloat("_AlphaClip") > 0.5f ? "TransparentCutout" : "Opaque");
        }

        private static void SetKeyword(Material material, string keyword, bool enabled)
        {
            if (material.IsKeywordEnabled(keyword) == enabled) return;
            if (enabled) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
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
