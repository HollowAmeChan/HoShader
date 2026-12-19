using UnityEngine;
using UnityEngine.Rendering;
namespace HoUrpExtension.RT
{
    // Shared bounded alpha domain; shading adapters remain owned by their channels.
    internal static class HoRTCutoutSupport
    {
        private static readonly string[] Scalars = { "_Cutoff", "_AlphaMaskMode", "_AlphaMaskScale", "_AlphaMaskValue" };
        internal static bool Supports(Material material)
        {
            if (material == null || material.shader == null || material.renderQueue >= (int)RenderQueue.Transparent
                || material.GetTag("RenderType", false) != "TransparentCutout") return false;
            if (IsEnvironmentSurface(material))
                return Float(material, "_AlphaClip") > 0.5f && Finite(Float(material, "_Cutoff"))
                    && Finite(material.GetColor("_BaseColor").a) && SupportsTexture(material, "_BaseMap");
            HoRTMaterialFamily family = HoRTMaterialFamilies.Get(material);
            if (family == HoRTMaterialFamily.Skin)
                return Float(material, "_AlphaClip") > .5f && Finite(Float(material, "_Cutoff"))
                    && Finite(material.GetColor("_BaseColor").a) && SupportsTexture(material, "_CoverageMap");
            if (family == HoRTMaterialFamily.Cloth || family == HoRTMaterialFamily.Hair || family == HoRTMaterialFamily.Eye)
            {
                if (Float(material, "_SurfaceMode") < .5f || Float(material, "_SurfaceMode") >= 1.5f
                    || !Finite(Float(material, "_Cutoff")) || !Finite(material.GetColor("_BaseColor").a)
                    || !SupportsTexture(material, "_BaseMap")) return false;
                if (family == HoRTMaterialFamily.Eye) return SupportsTexture(material, "_CoverageMap");
                if (family == HoRTMaterialFamily.Hair) return true;
                foreach (string name in Scalars) if (!Finite(Float(material, name))) return false;
                float clothMode = Float(material, "_AlphaMaskMode");
                return clothMode >= 0 && clothMode <= 4 && clothMode == Mathf.Floor(clothMode)
                    && SupportsTexture(material, "_AlphaMask");
            }
            return false;
        }

        internal static bool IsEnvironmentSurface(Material material) => material != null && material.shader != null
            && material.GetTag("HoEnvironmentSurface", false) == "1"
            && material.HasProperty("_BaseMap") && material.HasProperty("_BaseColor");

        internal static void CopyEnvironmentBaseToAdapter(Material source, Material adapter)
        {
            HoRTMaterialFamilies.CopyBaseAndAlpha(source, adapter);
        }

        private static bool SupportsTexture(Material material, string name)
        {
            if (!material.HasProperty(name)) return true;
            var texture = material.GetTexture(name);
            if (texture != null && !(texture is Texture2D)) return false;
            var scale = material.GetTextureScale(name); var offset = material.GetTextureOffset(name);
            return Finite(scale.x) && Finite(scale.y) && Finite(offset.x) && Finite(offset.y);
        }
        private static float Float(Material m, string p) => m.HasProperty(p) ? m.GetFloat(p) : 0;
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    }
}
