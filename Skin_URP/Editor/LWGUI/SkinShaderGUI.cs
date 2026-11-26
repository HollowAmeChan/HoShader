using UnityEditor;
using UnityEngine;

namespace HoShader.SkinStylizedURP.Editor
{
    public sealed class SkinShaderGUI : LWGUI.LWGUI
    {
        public static void SyncMaterial(Material material) => SkinMaterialUtility.SyncMaterial(material);
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUI.BeginChangeCheck();
            base.OnGUI(editor, properties);
            if (EditorGUI.EndChangeCheck())
            {
                foreach (Material material in editor.targets) SkinMaterialUtility.SyncMaterial(material);
            }
        }
        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material);
            SkinMaterialUtility.SyncMaterial(material);
        }
        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            SkinMaterialUtility.SyncMaterial(material);
        }
    }
}
