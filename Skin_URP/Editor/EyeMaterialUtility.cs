using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.SkinStylizedURP.Editor
{
    public static class EyeMaterialUtility
    {
        public const string ShaderName = "Ho/Skin/URP/Eye";
        private const string EarlyTransparentScreenShadowKeyword = "_EYE_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE";
        private const string TransparentScreenShadowKeyword = "_EYE_TRANSPARENT_SCREEN_SHADOW_SURFACE";

        // Synchronizes only the routing keywords from the current authored surface state.
        public static void SyncScreenShadowSurface(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != ShaderName)
                return;

            bool transparent = material.GetFloat("_SurfaceMode") >= 1.5f;
            int queue = material.renderQueue;
            var earlyRange = RenderQueueRange.opaque;
            var lateRange = RenderQueueRange.transparent;
            bool early = transparent && queue >= earlyRange.lowerBound && queue <= earlyRange.upperBound
                && material.GetFloat("_StencilComp") == (float)CompareFunction.Always;
            bool late = transparent && queue >= lateRange.lowerBound && queue <= lateRange.upperBound;
            SetLocalKeyword(material, EarlyTransparentScreenShadowKeyword, early);
            SetLocalKeyword(material, TransparentScreenShadowKeyword, late);
        }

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
            SyncScreenShadowSurface(material);

            SetPass(material, "ShadowCaster", !transparent && material.GetFloat("_CastShadows") > 0.5f);
            SetPass(material, "DepthOnly", !transparent);
            SetPass(material, "DepthNormalsOnly", !transparent);
            SetPass(material, "HoGeometryBuffer", !transparent);
            SetPass(material, "HoObjectBuffer", !transparent);
            // Geometry Buffer still reads this saved material declaration during route synchronization.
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
