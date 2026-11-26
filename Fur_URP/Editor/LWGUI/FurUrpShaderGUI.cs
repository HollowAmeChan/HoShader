using UnityEditor;
using UnityEngine;

namespace HoShader.FurURP.Editor
{
    // Uses upstream LWGUI when available; material state remains owned by this package.
    public sealed class FurUrpShaderGUI : LWGUI.LWGUI
    {
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUI.BeginChangeCheck();
            base.OnGUI(editor, properties);
            if (EditorGUI.EndChangeCheck())
                foreach (Object target in editor.targets) FurMaterialUtility.Validate(target as Material);
        }

        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material); FurMaterialUtility.Validate(material);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            FurMaterialUtility.Validate(material);
        }

        public static void PadBounds(MaterialProperty property, MaterialEditor editor, LWGUI.LWGUIMetaDatas metadata, string[] args)
        {
            FuzzBoundsTools.PadSelected();
        }
    }
}
