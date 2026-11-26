using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ClothURP.Editor
{
    // The two inspector assemblies are mutually exclusive; this name stays stable in ShaderLab.
    public sealed class ClothShaderGUI : LWGUI.LWGUI
    {
        public static void SyncMaterial(Material material) => ClothMaterialUtility.SyncMaterial(material);

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUI.BeginChangeCheck();
            base.OnGUI(editor, properties);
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
