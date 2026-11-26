using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    // Uses upstream LWGUI when available; material state remains owned by this package.
    public sealed class SkinUrpShaderGUI : LWGUI.LWGUI
    {
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUI.BeginChangeCheck();
            base.OnGUI(editor, properties);
            if (EditorGUI.EndChangeCheck())
                foreach (Object target in editor.targets) SkinMaterialUtility.ValidateMaterial(target as Material);
        }

        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material); SkinMaterialUtility.ValidateMaterial(material);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            SkinMaterialUtility.ValidateMaterial(material);
        }

        public static void EditCurve(MaterialProperty property, MaterialEditor editor, LWGUI.LWGUIMetaDatas metadata, string[] args)
        {
            SkinShadowCurveEditor.OpenMaterialCurves(editor);
        }
    }
}
