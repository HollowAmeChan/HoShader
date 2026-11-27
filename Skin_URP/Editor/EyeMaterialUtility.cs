using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.SkinStylizedURP.Editor
{
    public static class EyeMaterialUtility
    {
        public const string ShaderName = "Ho/Skin/URP/Eye";

        public static void SyncMaterial(Material material)
        {

            if (material != null && material.HasProperty("_HasEnvironmentCube"))
                {
                float assigned = material.GetTexture("_EnvironmentCube") != null ? 1f : 0f;
                if (material.GetFloat("_HasEnvironmentCube") != assigned) material.SetFloat("_HasEnvironmentCube", assigned);
            }
            if (material == null || material.shader == null || material.shader.name != ShaderName)
                return;

            SetFloat(material,"_UseSmoothnessMap",material.GetTexture("_SmoothnessMap")!=null?1f:0f);
            float mode = material.GetFloat("_SurfaceMode");
            bool transparent = mode >= 1.5f;
            bool cutout = IsCutout(mode);
            SetFloat(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloat(material, "_ZWrite", !transparent || material.GetFloat("_TransparentZWrite") > 0.5f ? 1f : 0f);
            SetFloat(material, "_AlphaToMask", cutout && material.GetFloat("_AlphaToCoverage") > 0.5f ? 1f : 0f);
            SetLocalKeyword(material, "_SURFACE_TYPE_TRANSPARENT", transparent);

            string renderType = transparent ? "Transparent" : cutout ? "TransparentCutout" : "Opaque";
            if (material.GetTag("RenderType", false) != renderType)
                material.SetOverrideTag("RenderType", renderType);
            int queue = (int)(transparent ? RenderQueue.Transparent : cutout ? RenderQueue.AlphaTest : RenderQueue.Geometry)
                + Mathf.RoundToInt(material.GetFloat("_QueueOffset"));
            if (material.renderQueue != queue)
                material.renderQueue = queue;

            SetPass(material, "ShadowCaster", !transparent && material.GetFloat("_CastShadows") > 0.5f);
            SetPass(material, "DepthOnly", !transparent);
            SetPass(material, "DepthNormalsOnly", !transparent);
            SetPass(material, "HoGeometryBuffer", !transparent);
            SetPass(material, "HoObjectBuffer", !transparent);
            SetPass(material, "HoSurfaceBuffer", !transparent);
        }

        private static bool IsCutout(float mode) => mode >= 0.5f && mode < 1.5f;

        private static void SetFloat(Material material, string name, float value)
        {
            if (material.GetFloat(name) != value)
                material.SetFloat(name, value);
        }

        private static void SetLocalKeyword(Material material, string name, bool enabled)
        {
            var keyword = new LocalKeyword(material.shader, name);
            if (material.IsKeywordEnabled(keyword) != enabled)
                material.SetKeyword(keyword, enabled);
        }

        private static void SetPass(Material material, string lightMode, bool enabled)
        {
            if (material.GetShaderPassEnabled(lightMode) != enabled)
                material.SetShaderPassEnabled(lightMode, enabled);
        }
    }
}
