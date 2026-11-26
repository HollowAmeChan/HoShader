using UnityEditor;
using UnityEngine;

namespace HoShader.SkinStylizedURP.Editor
{
    public sealed class EyeShaderGUI : ShaderGUI
    {
        public static void SyncMaterial(Material material) => EyeMaterialUtility.SyncMaterial(material);
        public const string ShaderName = EyeMaterialUtility.ShaderName;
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
                foreach (Material material in editor.targets) EyeMaterialUtility.SyncMaterial(material);
            }
        }
        public override void ValidateMaterial(Material material)
        {
            EyeMaterialUtility.SyncMaterial(material);
        }
        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            EyeMaterialUtility.SyncMaterial(material);
        }
    }
}
