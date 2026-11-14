using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.Editor
{
    /// <summary>Rendering-state contract shared by the inspector and import tools.</summary>
    public static class EndfieldMaterialUtility
    {
        /// <param name="synchronizeQueue">Set true after changing surface/cutout mode or creating a material.</param>
        public static void Validate(Material material, bool synchronizeQueue = false)
        {
            if (material == null || !material.HasProperty("_Surface")) return;
            bool transparent = material.GetFloat("_Surface") > 0.5f;
            bool clip = material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > 0.5f;
            bool explicitState = material.HasProperty("_RenderStateMode") && material.GetFloat("_RenderStateMode") > 0.5f;
            Set(material, "_Surface", transparent ? 1f : 0f);
            Set(material, "_AlphaClip", clip ? 1f : 0f);
            if (transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            else material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            // Source transparent materials can write depth and disable a
            // different pass set. Revalidation must not erase that contract.
            // A deliberate surface-preset synchronization opts back into Auto.
            if (!explicitState || synchronizeQueue)
            {
                Set(material, "_RenderStateMode", 0f);
                Set(material, "_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
                Set(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                Set(material, "_AlphaSrcBlend", (float)BlendMode.One);
                Set(material, "_AlphaDstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                Set(material, "_ZWrite", transparent ? 0f : 1f);
                Set(material, "_ZTest", (float)CompareFunction.LessEqual);
                material.SetShaderPassEnabled("ShadowCaster", !transparent);
                material.SetShaderPassEnabled("DepthOnly", !transparent);
                material.SetShaderPassEnabled("DepthNormalsOnly", !transparent);
                material.SetOverrideTag("RenderType", transparent ? "Transparent" : clip ? "TransparentCutout" : "Opaque");
                if (synchronizeQueue || material.renderQueue < 0)
                    material.renderQueue = (int)(transparent ? RenderQueue.Transparent : clip ? RenderQueue.AlphaTest : RenderQueue.Geometry);
                material.doubleSidedGI = material.HasProperty("_Cull") && material.GetFloat("_Cull") < 0.5f;
            }
            if (material.HasProperty("_MaterialType"))
                Set(material, "_MaterialType", Mathf.Clamp(Mathf.Round(material.GetFloat("_MaterialType")), 0f, 5f));
        }

        public static void ApplyMaterialType(Material material, int type)
        {
            if (material == null) return;
            Undo.RecordObject(material, "Endfield material type");
            Set(material, "_MaterialType", Mathf.Clamp(type, 0, 5));
            EditorUtility.SetDirty(material);
        }

        private static void Set(Material material, string property, float value)
        {
            if (material.HasProperty(property) && material.GetFloat(property) != value) material.SetFloat(property, value);
        }
    }
}
