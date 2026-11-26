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
            EditorGUI.BeginChangeCheck();
            base.OnGUI(editor, properties);
            if (EditorGUI.EndChangeCheck())
                foreach (Object target in editor.targets)
                    HairMaterialUtility.SyncSurfaceMode(target as Material);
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
