using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    // Uses upstream LWGUI when available; material state remains owned by this package.
    public sealed class SkinUrpShaderGUI : ShaderGUI
    {
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUI.BeginChangeCheck();
            foreach (MaterialProperty property in properties)
                if (!property.name.StartsWith("_GUI_", System.StringComparison.Ordinal) &&
                    (property.propertyFlags & UnityEngine.Rendering.ShaderPropertyFlags.HideInInspector) == 0)
                    editor.DefaultShaderProperty(property, property.displayName);
            editor.RenderQueueField();
            editor.EnableInstancingField();
            editor.DoubleSidedGIField();
            if (EditorGUI.EndChangeCheck())
                foreach (Object target in editor.targets) SkinMaterialUtility.ValidateMaterial(target as Material);
        }

        public override void ValidateMaterial(Material material)
        {
            SkinMaterialUtility.ValidateMaterial(material);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            SkinMaterialUtility.ValidateMaterial(material);
        }
    }
}
