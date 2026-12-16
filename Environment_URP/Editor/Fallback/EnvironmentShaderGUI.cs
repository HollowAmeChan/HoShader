using UnityEditor;
using UnityEngine;

namespace HoShader.EnvironmentURP.Editor
{
    public sealed class EnvironmentShaderGUI : ShaderGUI
    {
        public static void SyncMaterial(Material material) => EnvironmentMaterialUtility.SyncMaterial(material);
        public const string ShaderName = EnvironmentMaterialUtility.ShaderName;
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            var materials = System.Array.ConvertAll(editor.targets, target => (Material)target);
            EnvironmentMaterialUtility.DrawDirectLightHint(materials);
            var surfaces = System.Array.ConvertAll(materials, material => material.GetFloat("_Surface") > 0.5f);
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
                for (int i = 0; i < materials.Length; i++)
                {
                    EnvironmentMaterialUtility.ApplySurfaceTransition(materials[i], surfaces[i]);
                    EnvironmentMaterialUtility.SyncMaterial(materials[i]);
                }
            }
        }
        public override void ValidateMaterial(Material material)
        {
            EnvironmentMaterialUtility.SyncMaterial(material);
        }
        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            EnvironmentMaterialUtility.SyncMaterial(material);
        }
    }
}
