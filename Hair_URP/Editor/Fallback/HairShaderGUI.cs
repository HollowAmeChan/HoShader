using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.HairURP.Editor
{
    // The two inspector assemblies are mutually exclusive; this name stays stable in ShaderLab.
    public sealed class HairShaderGUI : ShaderGUI
    {
        public enum SurfaceMode { Opaque, Cutout, Transparent }
        public static void SetSurfaceMode(Material material, SurfaceMode mode)
            => HairMaterialUtility.SetSurfaceMode(material, (HairMaterialUtility.SurfaceMode)mode);
        public static void SyncSurfaceMode(Material material) => HairMaterialUtility.SyncSurfaceMode(material);

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            // Bypass package drawers: the fallback also works with an unsupported LWGUI version.
            Object[] targets = editor.targets;
            float[] previousModes = HairMaterialUtility.CaptureSurfaceModes(targets);
            EditorGUI.BeginChangeCheck();
            foreach (MaterialProperty property in properties)
            {
                if ((property.propertyFlags & ShaderPropertyFlags.HideInInspector) != 0
                    || property.name.StartsWith("_GUI_", System.StringComparison.Ordinal)) continue;
                editor.DefaultShaderProperty(property, property.displayName);
            }
            editor.RenderQueueField();
            editor.EnableInstancingField();
            editor.DoubleSidedGIField();
            HairMaterialUtility.SyncInspectorChanges(targets, previousModes, EditorGUI.EndChangeCheck());
        }

        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material);
            HairMaterialUtility.SyncSurfaceMode(material);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            HairMaterialUtility.SyncSurfaceMode(material);
        }
    }
}
