using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LWGUI
{
    /// <summary>Three authoring surface modes backed by URP's existing Surface and AlphaClip ABI.</summary>
    public sealed class SurfaceModeDrawer : SubDrawer
    {
        public SurfaceModeDrawer(string group) : base(group) { }
        public override bool IsMatchPropType(ShaderPropertyType type) => type == ShaderPropertyType.Float;
        public override void BuildStaticMetaData(Shader shader, MaterialProperty prop, MaterialProperty[] props, PropertyStaticData data)
        {
            base.BuildStaticMetaData(shader, prop, props, data);
            data.AddExtraProperty("_AlphaClip");
        }
        public override void DrawProp(Rect rect, MaterialProperty prop, GUIContent label, MaterialEditor editor)
        {
            var clip = MaterialEditor.GetMaterialProperty(prop.targets, "_AlphaClip");
            int current = prop.floatValue > 0.5f ? 2 : clip.floatValue > 0.5f ? 1 : 0;
            EditorGUI.showMixedValue = prop.hasMixedValue || clip.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int selected = EditorGUI.Popup(rect, label, current, Localization.Contents(new[]{new GUIContent("Opaque"),new GUIContent("Cutout"),new GUIContent("Transparent")}));
            if (EditorGUI.EndChangeCheck())
            {
                prop.floatValue = selected == 2 ? 1f : 0f;
                clip.floatValue = selected == 1 ? 1f : 0f;
            }
            EditorGUI.showMixedValue = false;
        }
    }
}
