using UnityEditor;
using UnityEngine;

namespace HoShader.SkinStylizedURP.Editor
{
    public sealed class SkinShaderGUI : ShaderGUI
    {
        public static void SyncMaterial(Material material) => SkinMaterialUtility.SyncMaterial(material);
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUI.BeginChangeCheck();
            foreach (MaterialProperty property in properties)
                if ((property.propertyFlags & UnityEngine.Rendering.ShaderPropertyFlags.HideInInspector) == 0 && !property.name.StartsWith("_GUI_", System.StringComparison.Ordinal))
                    editor.DefaultShaderProperty(property, property.displayName);
            editor.RenderQueueField();
            editor.EnableInstancingField();
            editor.LightmapEmissionProperty();
            editor.DoubleSidedGIField();
            if (EditorGUI.EndChangeCheck())
            {
                foreach (Material material in editor.targets) SkinMaterialUtility.SyncMaterial(material);
            }
        }
        public override void ValidateMaterial(Material material)
        {
            SkinMaterialUtility.SyncMaterial(material);
        }
        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            SkinMaterialUtility.SyncMaterial(material);
        }
    }
}
