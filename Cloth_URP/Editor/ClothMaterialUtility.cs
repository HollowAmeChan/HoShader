using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ClothURP.Editor
{
    // Stable editor entry point, independent of the installed Inspector framework.
    public static class ClothMaterialUtility
    {
        // Explicit authoring/import/migration entry point; never called by a passive repaint.
        public static void SyncMaterial(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != "Ho/Cloth/URP/Cloth") return;
            Texture shadowResponse = material.GetTexture("_ShadowRamp");
            SetFloat(material, "_ShadowResponseMode", shadowResponse != null && shadowResponse.name == "HoShadowResponse.Weights" ? 1f : 0f);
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
            Keyword(material, "_CLOTH_HO_SHADOWS", material.GetFloat("_UseHoShadowCast") > .5f);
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
            Pass(material, "ShadowCaster", material.GetFloat("_CastShadows") > .5f);
            Pass(material, "HoOIT", transparent && material.GetFloat("_UseHoOIT") > .5f);
            Pass(material, "DepthOnly", !transparent);
            Pass(material, "DepthNormalsOnly", !transparent);
            Pass(material, "MotionVectors", !transparent);
            Pass(material, "HoSurfaceBuffer", !transparent);
            Pass(material, "HoSurfaceSemantic", !transparent);
            Pass(material, "HoSurfaceCorrelatedV1", !transparent);
            bool outline = material.GetFloat("_OutlineEnabled") > .5f;
            Pass(material, "SRPDefaultUnlit", outline);
            Pass(material, "HoGeometryBufferOutlineNormalDepth", outline && (!transparent || material.GetFloat("_TransparentHoCoverage") > .5f));
            SetFloat(material, "_ClothMaterialVersion", 1f);
        }

        private static bool HasTexture(Material material, string name) => material.GetTexture(name) != null;
        private static void SetFloat(Material material, string name, float value) { if (material.GetFloat(name) != value) material.SetFloat(name, value); }
        private static void SetVector(Material material, string name, Vector4 value) { if (material.GetVector(name) != value) material.SetVector(name, value); }
        private static void Keyword(Material material, string name, bool enabled) { if (material.IsKeywordEnabled(name) != enabled) material.SetKeyword(new LocalKeyword(material.shader, name), enabled); }
        private static void Pass(Material material, string name, bool enabled) { if (material.GetShaderPassEnabled(name) != enabled) material.SetShaderPassEnabled(name, enabled); }
    }
}
