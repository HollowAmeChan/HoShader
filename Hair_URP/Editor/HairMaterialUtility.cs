using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.HairURP.Editor
{
    // Stable editor entry point, independent of the installed Inspector framework.
    public static class HairMaterialUtility
    {
        public enum SurfaceMode { Opaque, Cutout, Transparent }

        private const string SurfaceModeProperty = "_SurfaceMode";
        private const string LegacyAlphaClipProperty = "_AlphaClip";
        private const string AlphaClipKeyword = "_ALPHATEST_ON";
        private const string TransparentKeyword = "_SURFACE_TYPE_TRANSPARENT";
        private const string TransparentShadowsProperty = "_TransparentShadows";
        private const string TransparentHoCoverageProperty = "_TransparentHoCoverage";
        private const string UseHoOitProperty = "_UseHoOIT";
        private const string AoSourceProperty = "_AOInput";
        private const string AoDarkStrengthProperty = "_AODarkStrength";
        private const string RenderTypeTag = "RenderType";
        private const string OpaqueTag = "Opaque";
        private const string CutoutTag = "TransparentCutout";
        private const string TransparentTag = "Transparent";
        public static void SetSurfaceMode(Material material, SurfaceMode mode)
        {
            if (material == null || !material.HasProperty(SurfaceModeProperty))
                return;

            ClearLegacyAlphaClip(material);
            material.SetFloat(SurfaceModeProperty, (float)mode);
            SyncSurfaceMode(material);
        }

        public static void SyncSurfaceMode(Material material)
        {
            if (material == null || !material.HasProperty(SurfaceModeProperty))
                return;

            SurfaceMode mode = DecodeSurfaceMode(material.GetFloat(SurfaceModeProperty));
            Texture response = material.GetTexture("_ShadowRamp");
            SetFloatIfChanged(material, "_ShadowResponseMode", response != null && response.name == "HoShadowResponse.Weights" ? 1 : 0);
            if (ClearLegacyAlphaClip(material) && mode == SurfaceMode.Opaque)
            {
                mode = SurfaceMode.Cutout;
                material.SetFloat(SurfaceModeProperty, (float)mode);
            }

            bool cutout = mode == SurfaceMode.Cutout;
            bool transparent = mode == SurfaceMode.Transparent;
            SetKeywordIfChanged(material, AlphaClipKeyword, cutout);
            SetKeywordIfChanged(material, TransparentKeyword, transparent);
            SetKeywordIfChanged(material, "_HO_GD_OUTLINE", material.GetFloat("_OutlineVertexR2Width") > 2.5f);

            SetFloatIfChanged(material, "_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            SetFloatIfChanged(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloatIfChanged(material, "_DepthWrite", transparent ? 0 : 1);
            SetFloatIfChanged(material, "_UseOutlineCoverageMap", material.GetTexture("_OutlineCoverageMap") != null ? 1 : 0);
            // Width is evaluated in the vertex shader, including runtime width
            // animation from zero. It must not become a baked pass-disable state.
            SetPassIfChanged(material, "SRPDefaultUnlit", true);
            SetPassIfChanged(material, "HoGeometryBufferOutlineNormalDepth", !transparent || material.GetFloat(TransparentHoCoverageProperty) > .5f);
            SetPassIfChanged(material, "ShadowCaster", !transparent || material.GetFloat(TransparentShadowsProperty) > 0.5f);
            SetPassIfChanged(material, "HoOIT", transparent && material.GetFloat(UseHoOitProperty) > 0.5f);

            string previousType = material.GetTag(RenderTypeTag, false);
            string renderType = transparent ? TransparentTag : cutout ? CutoutTag : OpaqueTag;
            if (previousType != renderType)
            {
                // Shift the automatic queue on a surface change. Keep an explicit queue override.
                int previousQueue = material.rawRenderQueue;
                int defaultQueue = QueueForRenderType(previousType);
                bool usedDefaultQueue = previousQueue == -1 || previousQueue == defaultQueue
                    || (defaultQueue == -1 && previousQueue == material.shader.renderQueue);
                material.SetOverrideTag(RenderTypeTag, mode == SurfaceMode.Opaque ? string.Empty : renderType);
                if (usedDefaultQueue)
                    material.renderQueue = QueueForRenderType(renderType);
            }

            SetFloatIfChanged(material, "_HoOITMaterialQueue", material.renderQueue);
        }

        private static SurfaceMode DecodeSurfaceMode(float value) => value > 1.5f ? SurfaceMode.Transparent
            : value > 0.5f ? SurfaceMode.Cutout : SurfaceMode.Opaque;

        private static int QueueForRenderType(string renderType) => renderType switch
        {
            CutoutTag => (int)RenderQueue.AlphaTest,
            TransparentTag => (int)RenderQueue.Transparent,
            _ => -1
        };

        private static bool ClearLegacyAlphaClip(Material material)
        {
            if (!material.HasProperty(LegacyAlphaClipProperty) || material.GetFloat(LegacyAlphaClipProperty) <= 0.5f)
                return false;

            material.SetFloat(LegacyAlphaClipProperty, 0);
            return true;
        }

        private static void SetFloatIfChanged(Material material, string property, float value)
        {
            if (material.GetFloat(property) != value)
                material.SetFloat(property, value);
        }

        private static void SetKeywordIfChanged(Material material, string keyword, bool enabled)
        {
            if (material.IsKeywordEnabled(keyword) != enabled)
                material.SetKeyword(new LocalKeyword(material.shader, keyword), enabled);
        }

        private static void SetPassIfChanged(Material material, string pass, bool enabled)
        {
            if (material.GetShaderPassEnabled(pass) != enabled)
                material.SetShaderPassEnabled(pass, enabled);
        }

    }
}
