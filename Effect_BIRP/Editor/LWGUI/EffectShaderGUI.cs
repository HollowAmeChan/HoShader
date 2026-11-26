using UnityEditor;
using UnityEngine;

namespace HoShader.EffectBIRP.Editor
{
    // Uses upstream LWGUI when available; material state remains owned by this package.
    public sealed class EffectShaderGUI : LWGUI.LWGUI
    {
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            EffectMaterialUtility.DrawValidated(editor, () => {
            base.OnGUI(editor, properties);
            });
        }

        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material); EffectMaterialUtility.Sync(material);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            EffectMaterialUtility.Sync(material);
        }

        public static void StencilPreset(MaterialProperty property, MaterialEditor editor, LWGUI.LWGUIMetaDatas metadata, string[] args)
        {
            Undo.RecordObjects(editor.targets, "Apply Effect stencil preset");
            foreach (Object target in editor.targets)
            {
                var material = target as Material;
                switch (args[0])
                {
                    case "Inner": EffectMaterialUtility.InnerOutline(material); break;
                    case "Outer": EffectMaterialUtility.OuterOutline(material); break;
                    default: EffectMaterialUtility.ResetStencilOutline(material); break;
                }
                EditorUtility.SetDirty(material);
            }
        }
    }
}
