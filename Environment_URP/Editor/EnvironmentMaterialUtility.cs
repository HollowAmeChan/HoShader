using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.EnvironmentURP.Editor
{
    public static class EnvironmentMaterialUtility
    {
        public const string ShaderName = "Ho/Environment/URP/Lit";
        public const string TransparentPlanarProbeShaderName = "Ho/Environment/URP/Planar Probe Transparent";
        public const string TransparentPlanarProbeTag = "HoPlanarProbeTransparent";

        // A textured metallic channel may deliberately mix dielectric and metal regions.
        public static bool HasMutedDirectLight(Material material)
        {
            if (!material || !material.shader ||
                (material.shader.name != ShaderName && !IsTransparentPlanarProbeMaterial(material)) ||
                material.GetFloat("_Metallic") < .98f || IsEnabled(material, "_SpecularHighlights"))
                return false;
            var map = material.GetTexture(material.GetFloat("_PBRInputMode") >= .5f ? "_PBRMap" : "_MetallicGlossMap");
            return !map || map == Texture2D.whiteTexture;
        }

        public static void DrawDirectLightHint(Material[] materials)
        {
            foreach (var material in materials)
            {
                if (!HasMutedDirectLight(material)) continue;
                bool chinese = Application.systemLanguage is SystemLanguage.Chinese or
                    SystemLanguage.ChineseSimplified or SystemLanguage.ChineseTraditional;
                EditorGUILayout.HelpBox(chinese
                    ? "金属度接近 1 且直接高光已关闭，材质几乎不响应直射光。需要彩灯照亮时，可开启直接高光或降低金属度。"
                    : "Near-full metallic with specular highlights disabled leaves almost no direct lighting. Enable specular highlights or lower metallic for coloured lights.",
                    MessageType.Info);
                break;
            }
        }

        public static bool IsTransparentPlanarProbeMaterial(Material material) =>
            material != null && material.shader != null &&
            material.shader.name == TransparentPlanarProbeShaderName &&
            material.GetTag(TransparentPlanarProbeTag, false) == "1";

        public static void SyncMaterial(Material material)
        {

            if (material != null && material.HasProperty("_HasEnvironmentCube"))
                {
                float assigned = material.GetTexture("_EnvironmentCube") != null ? 1f : 0f;
                if (material.GetFloat("_HasEnvironmentCube") != assigned) material.SetFloat("_HasEnvironmentCube", assigned);
            }
            if (material == null || material.shader == null ||
                (material.shader.name != ShaderName && !IsTransparentPlanarProbeMaterial(material)))
                return;

            bool transparent = IsEnabled(material, "_Surface");
            bool clipped = IsEnabled(material, "_AlphaClip");
            bool premultiplied = transparent && IsEnabled(material, "_Blend");
            SetKeyword(material, "_SURFACE_TYPE_TRANSPARENT", transparent);
            SetKeyword(material, "_ALPHATEST_ON", clipped);
            SetKeyword(material, "_ALPHAPREMULTIPLY_ON", premultiplied);
            bool receivesShadows = IsEnabled(material, "_ReceiveShadows");
            SetKeyword(material, "_RECEIVE_SHADOWS_OFF", !receivesShadows);
            SetKeyword(material, "_ENVIRONMENT_BACKLIGHT", IsEnabled(material, "_UseBacklight"));
            SetKeyword(material, "_ENVIRONMENT_RIM", IsEnabled(material, "_UseRim"));
            SetKeyword(material, "_ENVIRONMENT_DIFFUSE_LIMIT",
                material.HasProperty("_DiffuseLightLimit") && material.GetFloat("_DiffuseLightLimit") > 0);
            SetKeyword(material, "_ENVIRONMENT_DIFFUSE_AO", material.GetFloat("_AOSource") > 1.5f &&
                IsEnabled(material, "_RealtimeAODiffuse") && material.GetFloat("_RealtimeAOStrength") > 0);
            SetKeyword(material, "_NORMALMAP", material.GetTexture("_BumpMap") != null);
            MaterialEditor.FixupEmissiveFlag(material);
            Color emission = material.GetColor("_EmissionColor");
            bool emissive = Mathf.Max(emission.r, Mathf.Max(emission.g, emission.b)) > 0;
            SetKeyword(material, "_EMISSION", emissive);

            BlendMode source = transparent && !premultiplied ? BlendMode.SrcAlpha : BlendMode.One;
            BlendMode destination = transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero;
            SetFloat(material, "_SrcBlend", (float)source);
            SetFloat(material, "_DstBlend", (float)destination);
            SetFloat(material, "_SrcBlendAlpha", (float)BlendMode.One);
            SetFloat(material, "_DstBlendAlpha", (float)destination);

            string renderType = transparent ? "Transparent" : clipped ? "TransparentCutout" : "Opaque";
            if (material.GetTag("RenderType", false) != renderType)
                material.SetOverrideTag("RenderType", renderType == "Opaque" ? string.Empty : renderType);

            if (!IsEnabled(material, "_QueueControl"))
            {
                int baseQueue = (int)(transparent ? RenderQueue.Transparent : clipped ? RenderQueue.AlphaTest : RenderQueue.Geometry);
                int offset = Mathf.RoundToInt(material.GetFloat("_QueueOffset"));
                int targetQueue = Mathf.Clamp(baseQueue + offset, 0, 5000);
                int rawQueue = targetQueue == material.shader.renderQueue ? -1 : targetQueue;
                if (material.rawRenderQueue != rawQueue)
                    material.renderQueue = rawQueue;
            }

            SetPass(material, "ShadowCaster", IsEnabled(material, "_CastShadows"));
            SetPass(material, "MotionVectors", !transparent);
            SetPass(material, "HoGeometryBuffer", !transparent || IsEnabled(material, "_TransparentHoCoverage"));
            // HLSL owns outline toggles, including runtime/MPB changes.
            SetPass(material, "SRPDefaultUnlit", true);
            SetPass(material, "HoGeometryBufferOutlineNormalDepth", !transparent);
        }

        // Original Inspector surface-change defaults. Explicit utility callers retain authored depth/caster values.
        public static void ApplySurfaceTransition(Material material, bool wasTransparent)
        {
            bool transparent = IsEnabled(material, "_Surface");
            if (transparent == wasTransparent) return;
            SetFloat(material, "_ZWrite", transparent ? 0 : 1);
            SetFloat(material, "_CastShadows", transparent ? 0 : 1);
        }

        private static bool IsEnabled(Material material, string name)
        {
            return material.HasProperty(name) && material.GetFloat(name) > 0.5f;
        }

        private static void SetFloat(Material material, string name, float value)
        {
            if (material.HasProperty(name) && material.GetFloat(name) != value)
                material.SetFloat(name, value);
        }

        private static void SetKeyword(Material material, string name, bool enabled)
        {
            LocalKeyword keyword = material.shader.keywordSpace.FindKeyword(name);
            if (keyword.isValid && material.IsKeywordEnabled(keyword) != enabled)
                material.SetKeyword(keyword, enabled);
        }

        private static void SetPass(Material material, string name, bool enabled)
        {
            if (material.GetShaderPassEnabled(name) != enabled)
                material.SetShaderPassEnabled(name, enabled);
        }
    }
}
