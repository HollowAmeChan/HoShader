using UnityEditor;
using UnityEngine;

namespace HoShader.EnvironmentURP.Editor
{
    public sealed class EnvironmentShaderGUI : LWGUI.LWGUI
    {
        public static void SyncMaterial(Material material) => EnvironmentMaterialUtility.SyncMaterial(material);
        public const string ShaderName = EnvironmentMaterialUtility.ShaderName;
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            var materials = System.Array.ConvertAll(editor.targets, target => (Material)target);
            EnvironmentMaterialUtility.DrawDirectLightHint(materials);
            var surfaces = System.Array.ConvertAll(materials, material => material.GetFloat("_Surface") > 0.5f);
            EditorGUI.BeginChangeCheck();
            base.OnGUI(editor, properties);
            if (EditorGUI.EndChangeCheck())
            {
                for (int i = 0; i < materials.Length; i++)
                {
                    EnvironmentMaterialUtility.ApplySurfaceTransition(materials[i], surfaces[i]);
                    EnvironmentMaterialUtility.SyncMaterial(materials[i]);
                }
            }
        }
        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material);
            EnvironmentMaterialUtility.SyncMaterial(material);
        }
        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            EnvironmentMaterialUtility.SyncMaterial(material);
        }
    }
}
