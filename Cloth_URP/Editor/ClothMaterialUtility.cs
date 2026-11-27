using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ClothURP.Editor
{
    // Stable editor entry point, independent of the installed Inspector framework.
    public static class ClothMaterialUtility
    {
        public const string ScreenShadowPreviewKeyword = "_HO_SHADOWS_SCREEN_PREVIEW";
        private const string ShaderName = "Ho/Cloth/URP/Cloth";
        private const string TransparentScreenShadowKeyword = "_CLOTH_TRANSPARENT_SCREEN_SHADOW_SURFACE";
        private const string EarlyTransparentScreenShadowKeyword = "_CLOTH_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE";

        public static void SetScreenShadowPreview(Material material, bool enabled)
        {
            if (material == null || material.shader == null || material.shader.name != ShaderName) return;
            Keyword(material, ScreenShadowPreviewKeyword, enabled);
            SyncTransparentScreenShadowSurface(material);
        }

        // Explicit authoring/import/migration entry point; never called by a passive repaint.
        public static void SyncMaterial(Material material)
        {

            if (material != null && material.HasProperty("_HasEnvironmentCube"))
                {
                float assigned = material.GetTexture("_EnvironmentCube") != null ? 1f : 0f;
                if (material.GetFloat("_HasEnvironmentCube") != assigned) material.SetFloat("_HasEnvironmentCube", assigned);
            }
            if (material == null || material.shader == null || material.shader.name != ShaderName) return;
            float Flag(string name) => HasTexture(material, name) ? 1f : 0f;
            SetVector(material, "_PBRMapFlags", new Vector4(Flag("_PBRMap"), Flag("_MetallicGlossMap"), Flag("_ReflectanceTex"), Flag("_SmoothnessTex")));
            SetVector(material, "_HoTesionMaps", new Vector4(Flag("_HoTesionStretchBaseColor"), Flag("_HoTesionCompressionBaseColor"), Flag("_HoTesionStretchNormal"), Flag("_HoTesionCompressionNormal")));
            SetFloat(material, "_UseOutlineCoverageMap", Flag("_OutlineCoverageMap"));
            bool cutout = material.GetFloat("_SurfaceMode") > .5f && material.GetFloat("_SurfaceMode") < 1.5f;
            bool transparent = material.GetFloat("_SurfaceMode") >= 1.5f;
            Keyword(material, "_ALPHATEST_ON", cutout);
            Keyword(material, "_SURFACE_TYPE_TRANSPARENT", transparent);
            Keyword(material, "_HO_GD_OUTLINE", material.GetFloat("_OutlineVertexR2Width") > 2.5f);
            Keyword(material, "_HO_GD_TENSION", material.GetFloat("_HoTesionEnabled") > .5f);
            SetFloat(material, "_SrcBlend", (float)BlendMode.One);
            SetFloat(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloat(material, "_ZWrite", transparent ? 0f : 1f);
            string renderType = transparent ? "Transparent" : cutout ? "TransparentCutout" : "Opaque";
            if (material.GetTag("RenderType", false) != renderType) material.SetOverrideTag("RenderType", renderType);
            if (material.GetFloat("_QueueControl") < .5f)
            {
                int queue = (transparent ? 3000 : cutout ? 2450 : 2000) + Mathf.RoundToInt(material.GetFloat("_QueueOffset"));
                if (material.renderQueue != queue) material.renderQueue = queue;
            }
            SetFloat(material, "_HoOITMaterialQueue", material.renderQueue);
            SyncTransparentScreenShadowSurface(material);
            Pass(material, "ShadowCaster", material.GetFloat("_CastShadows") > .5f);
            Pass(material, "HoOIT", transparent && material.GetFloat("_UseHoOIT") > .5f);
            Pass(material, "DepthOnly", !transparent);
            Pass(material, "DepthNormalsOnly", !transparent);
            Pass(material, "MotionVectors", !transparent);
            Pass(material, "HoSurfaceBuffer", !transparent);
            Pass(material, "HoSurfaceSemantic", !transparent);
            Pass(material, "HoSurfaceCorrelatedV1", !transparent);
            // Runtime material/MPB toggles are evaluated by both outline fragments.
            Pass(material, "SRPDefaultUnlit", true);
            Pass(material, "HoGeometryBufferOutlineNormalDepth", !transparent || material.GetFloat("_TransparentHoCoverage") > .5f);
            SetFloat(material, "_ClothMaterialVersion", 1f);
        }

        private static void SyncTransparentScreenShadowSurface(Material material)
        {
            int queue = material.renderQueue;
            bool eligible = material.IsKeywordEnabled(ScreenShadowPreviewKeyword)
                && material.GetFloat("_SurfaceMode") > 1.5f
                && material.GetFloat("_UseHoOIT") <= .5f
                && material.GetFloat("_StencilComp") == (float)CompareFunction.Always;
            var lateRange = RenderQueueRange.transparent;
            var earlyRange = RenderQueueRange.opaque;
            Keyword(material, TransparentScreenShadowKeyword,
                eligible && queue >= lateRange.lowerBound && queue <= lateRange.upperBound);
            Keyword(material, EarlyTransparentScreenShadowKeyword,
                eligible && queue >= earlyRange.lowerBound && queue <= earlyRange.upperBound && material.GetFloat("_ZWrite") == 0f);
        }

        private static bool HasTexture(Material material, string name) => material.GetTexture(name) != null;
        private static void SetFloat(Material material, string name, float value) { if (material.GetFloat(name) != value) material.SetFloat(name, value); }
        private static void SetVector(Material material, string name, Vector4 value) { if (material.GetVector(name) != value) material.SetVector(name, value); }
        private static void Keyword(Material material, string name, bool enabled) { if (material.IsKeywordEnabled(name) != enabled) material.SetKeyword(new LocalKeyword(material.shader, name), enabled); }
        private static void Pass(Material material, string name, bool enabled) { if (material.GetShaderPassEnabled(name) != enabled) material.SetShaderPassEnabled(name, enabled); }
    }
}
