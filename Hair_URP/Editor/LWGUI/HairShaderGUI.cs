using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.HairURP.Editor
{
    // The two inspector assemblies are mutually exclusive; this name stays stable in ShaderLab.
    public sealed class HairShaderGUI : LWGUI.LWGUI
    {
        public enum SurfaceMode { Opaque, Cutout, Transparent }
        public static void SetSurfaceMode(Material material, SurfaceMode mode)
            => HairMaterialUtility.SetSurfaceMode(material, (HairMaterialUtility.SurfaceMode)mode);
        public static void SyncSurfaceMode(Material material) => HairMaterialUtility.SyncSurfaceMode(material);

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            Object[] targets = editor.targets;
            float[] previousModes = HairMaterialUtility.CaptureSurfaceModes(targets);
            EditorGUI.BeginChangeCheck();
            base.OnGUI(editor, properties);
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
