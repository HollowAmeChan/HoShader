using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.SkinStylizedURP.Editor
{
    public static class SkinMaterialUtility
    {
        private const string RampProperty = "_RampMap";
        private const string UseRampProperty = "_UseRamp";
        private const string UseFaceProperty = "_UseFaceSdf";
        private const string FaceMapProperty = "_FaceSdfMap";
        private const string HoCastShadowsProperty = "_UseHoCastShadows";
        private const string TensionProperty = "_HoTesionEnabled";
        private const string TensionMapsProperty = "_HoTesionMaps";

        public static void SyncMaterial(Material material)
        {
            if (material == null)
                return;

            if (material.HasProperty("_AlphaClip"))
            {
                bool cutout = Enabled(material, "_AlphaClip");
                SetLocalKeyword(material, "_ALPHATEST_ON", cutout);
                string oldType = material.GetTag("RenderType", false);
                string newType = cutout ? "TransparentCutout" : "Opaque";
                if (oldType != newType)
                {
                    // Move only the prior mode's default queue; preserve authored queue overrides.
                    int oldQueue = oldType == "TransparentCutout" ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
                    bool defaultQueue = material.renderQueue < 0 || material.renderQueue == oldQueue;
                    material.SetOverrideTag("RenderType", newType);
                    if (defaultQueue)
                        material.renderQueue = (int)(cutout ? RenderQueue.AlphaTest : RenderQueue.Geometry);
                }
            }

            if (material.HasProperty("_UseSmoothnessMap"))
            {
                float assigned = HasTexture(material, "_SmoothnessMap") ? 1f : 0f;
                if (material.GetFloat("_UseSmoothnessMap") != assigned)
                    material.SetFloat("_UseSmoothnessMap", assigned);
            }

            if (material.HasProperty(UseRampProperty) && material.HasProperty(RampProperty))
            {
                Texture response = material.GetTexture(RampProperty);
                float responseMode = response != null && response.name == "HoShadowResponse.Weights" ? 1f : 0f;
                if (material.HasProperty("_ShadowResponseMode") && material.GetFloat("_ShadowResponseMode") != responseMode)
                    material.SetFloat("_ShadowResponseMode", responseMode);
                float useRamp = HasTexture(material, RampProperty) ? 1f : 0f;
                if (material.GetFloat(UseRampProperty) != useRamp)
                    material.SetFloat(UseRampProperty, useRamp);
            }

            if (material.HasProperty(UseFaceProperty))
                SetLocalKeyword(material, "_SKIN_FACE_SDF", Enabled(material, UseFaceProperty) && HasTexture(material, FaceMapProperty));

            if (material.HasProperty(HoCastShadowsProperty))
                SetLocalKeyword(material, "_SKIN_HO_CAST_SHADOWS", Enabled(material, HoCastShadowsProperty));

            if (material.HasProperty(TensionProperty))
                SetLocalKeyword(material, "_HO_GD_TENSION", Enabled(material, TensionProperty));

            if (material.HasProperty("_OutlineEnabled"))
            {
                bool outline = Enabled(material, "_OutlineEnabled");
                int unit = Mathf.RoundToInt(material.GetFloat("_OutlineWidthMode"));
                bool objectWidth = unit == 2;
                bool biasOnly = objectWidth && !Enabled(material, "_OutlineDeleteMesh") && material.GetFloat("_OutlineZBias") != 0f;
                outline &= material.GetFloat(unit == 1 ? "_OutlineWidthMeters" : "_OutlineWidth") > 0f || biasOnly;
                bool geometryData = objectWidth ? material.GetFloat("_OutlineVertexR2Width") > 2.5f : material.GetFloat("_OutlineNormalSource") > 1.5f;
                SetLocalKeyword(material, "_HO_GD_OUTLINE", outline && geometryData);
                SetPass(material, "SRPDefaultUnlit", outline);
                SetPass(material, "HoGeometryBufferOutlineNormalDepth", outline);
            }

            if (material.HasProperty(TensionMapsProperty))
            {
                var maps = new Vector4(
                    HasTexture(material, "_HoTesionStretchBaseColor") ? 1f : 0f,
                    HasTexture(material, "_HoTesionCompressionBaseColor") ? 1f : 0f,
                    HasTexture(material, "_HoTesionStretchNormal") ? 1f : 0f,
                    HasTexture(material, "_HoTesionCompressionNormal") ? 1f : 0f);
                if (material.GetVector(TensionMapsProperty) != maps)
                    material.SetVector(TensionMapsProperty, maps);
            }
        }

        private static bool HasTexture(Material material, string property) =>
            material.HasProperty(property) && material.GetTexture(property) != null;

        private static bool Enabled(Material material, string property) => material.GetFloat(property) > 0.5f;

        private static void SetLocalKeyword(Material material, string name, bool enabled)
        {
            LocalKeyword keyword = material.shader.keywordSpace.FindKeyword(name);
            if (keyword.isValid && material.IsKeywordEnabled(keyword) != enabled)
                material.SetKeyword(keyword, enabled);
        }

        private static void SetPass(Material material, string lightMode, bool enabled)
        {
            if (material.GetShaderPassEnabled(lightMode) != enabled)
                material.SetShaderPassEnabled(lightMode, enabled);
        }
    }
}
