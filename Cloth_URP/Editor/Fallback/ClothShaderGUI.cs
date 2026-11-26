using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ClothURP.Editor
{
    // The two inspector assemblies are mutually exclusive; this name stays stable in ShaderLab.
    public sealed class ClothShaderGUI : ShaderGUI
    {
        public static void SyncMaterial(Material material) => ClothMaterialUtility.SyncMaterial(material);

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            // Bypass package drawers: the fallback also works with an unsupported LWGUI version.
            EditorGUI.BeginChangeCheck();
            foreach (MaterialProperty property in properties)
            {
                if ((property.propertyFlags & ShaderPropertyFlags.HideInInspector) != 0
                    || property.name.StartsWith("_GUI_", System.StringComparison.Ordinal)) continue;
                editor.DefaultShaderProperty(property, property.displayName);
            }
            editor.RenderQueueField();
            editor.EnableInstancingField();
            editor.DoubleSidedGIField();
            if (EditorGUI.EndChangeCheck())
                foreach (Object target in editor.targets)
                    ClothMaterialUtility.SyncMaterial(target as Material);
        }

        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material);
            ClothMaterialUtility.SyncMaterial(material);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            ClothMaterialUtility.SyncMaterial(material);
        }
    }
}
