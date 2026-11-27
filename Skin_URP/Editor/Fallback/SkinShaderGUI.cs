using UnityEditor;
using UnityEngine;

namespace HoShader.SkinStylizedURP.Editor
{
    public sealed class SkinShaderGUI : ShaderGUI
    {
        private static readonly string[] LightingModels = { "Default", "SDF" };

        public static void SyncMaterial(Material material) => SkinMaterialUtility.SyncMaterial(material);
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty lightingModel = FindProperty("_UseFaceSdf", properties, false);
            EditorGUI.BeginChangeCheck();
            foreach (MaterialProperty property in properties)
            {
                if ((property.propertyFlags & UnityEngine.Rendering.ShaderPropertyFlags.HideInInspector) != 0 ||
                    property.name.StartsWith("_GUI_", System.StringComparison.Ordinal))
                    continue;
                if (property == lightingModel)
                {
                    using (new EditorGUI.MixedValueScope(property.hasMixedValue))
                    {
                        EditorGUI.BeginChangeCheck();
                        int selection = EditorGUILayout.Popup(property.displayName,
                            property.floatValue == 1f ? 1 : 0, LightingModels);
                        if (EditorGUI.EndChangeCheck())
                        {
                            editor.RegisterPropertyChangeUndo(property.displayName);
                            property.floatValue = selection;
                        }
                    }
                    continue;
                }
                if ((property.name == "_FaceSdfMap" || property.name == "_FaceGeometryBlend") &&
                    lightingModel != null && !lightingModel.hasMixedValue && lightingModel.floatValue != 1f)
                    continue;
                editor.DefaultShaderProperty(property, property.displayName);
            }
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
