using UnityEditor;
using UnityEngine;

namespace HoShader.SkinStylizedURP.Editor
{
    public sealed class EyeShaderGUI : LWGUI.LWGUI
    {
        public static void SyncMaterial(Material material) => EyeMaterialUtility.SyncMaterial(material);
        public const string ShaderName = EyeMaterialUtility.ShaderName;
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUI.BeginChangeCheck();
            base.OnGUI(editor, properties);
            if (EditorGUI.EndChangeCheck())
            {
                foreach (Material material in editor.targets) EyeMaterialUtility.SyncMaterial(material);
            }
        }
        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material);
            EyeMaterialUtility.SyncMaterial(material);
        }
        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            EyeMaterialUtility.SyncMaterial(material);
        }
    }
}
