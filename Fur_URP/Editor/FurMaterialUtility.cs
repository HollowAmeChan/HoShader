using UnityEditor;
using UnityEngine;

namespace HoShader.FurURP.Editor
{
    public enum FuzzDebugView
    {
        Off, Density, Length, Flow, LayerHeight, Roughness, Transmission, Direct, Indirect
    }

    public static class FurMaterialUtility
    {
        public static void Validate(Material material)
        {
            if (!material || material.GetTag("HoShaderFurProfile", false) != "Fuzz") return;
            SetOffKeyword(material, "_EnableFuzz", "_FUZZ_SHELLS_OFF");
            SetOffKeyword(material, "_EnableFuzzLighting", "_FUZZ_LIGHTING_OFF");
            // Actual geometry capacity: 32 GS invocations x 8 samples minus the base.
            SetClamped(material, "_LayerCount", Mathf.Clamp(Mathf.Round(material.GetFloat("_LayerCount")), 1, 255));
            SetClamped(material, "_FurTiling", Mathf.Max(1, material.GetFloat("_FurTiling")));
            foreach (string name in new[] {"_FurLength", "_FurDensity", "_FurWidth", "_TipTaper", "_DirectionRandom", "_SpecularStrength", "_SheenStrength"})
                SetClamped(material, name, Mathf.Max(0, material.GetFloat(name)));
        }

        private static void SetClamped(Material material, string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) value = 0;
            if (material.GetFloat(name) != value) material.SetFloat(name, value);
        }

        private static void SetOffKeyword(Material material, string property, string keyword)
        {
            bool off = material.GetFloat(property) < 0.5f;
            if (off == material.IsKeywordEnabled(keyword)) return;
            if (off) material.EnableKeyword(keyword); else material.DisableKeyword(keyword);
        }
    }

    internal sealed class FurMaterialPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (string path in imported)
                if (path.EndsWith(".mat", System.StringComparison.OrdinalIgnoreCase))
                    FurMaterialUtility.Validate(AssetDatabase.LoadAssetAtPath<Material>(path));
        }
    }
}
