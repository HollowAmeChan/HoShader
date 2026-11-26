using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LWGUI
{
    /// <summary>Three surface modes plus a transparent blend choice, preserving Effect's saved 0..5 ABI.</summary>
    public sealed class SurfaceBlendModeDrawer : SubDrawer
    {
        public SurfaceBlendModeDrawer(string group) : base(group) { }
        public override bool IsMatchPropType(ShaderPropertyType type) => type == ShaderPropertyType.Float;
        protected override float GetVisibleHeight(MaterialProperty prop)
            => prop.floatValue >= 1.5f ? EditorGUIUtility.singleLineHeight * 2f + 2f : EditorGUIUtility.singleLineHeight;
        public override void DrawProp(Rect rect, MaterialProperty prop, GUIContent label, MaterialEditor editor)
        {
            int current=Mathf.Clamp(Mathf.RoundToInt(prop.floatValue),0,5);
            rect.height=EditorGUIUtility.singleLineHeight;
            bool surfaceMixed=false;
            foreach(var target in prop.targets)
                if(target is Material material && Mathf.Min(Mathf.Clamp(Mathf.RoundToInt(material.GetFloat(prop.name)),0,5),2)!=Mathf.Min(current,2)) surfaceMixed=true;
            EditorGUI.showMixedValue=surfaceMixed;
            EditorGUI.BeginChangeCheck();
            int surface=EditorGUI.Popup(rect,label,Mathf.Min(current,2),Localization.Contents(new[]{new GUIContent("Opaque"),new GUIContent("Cutout"),new GUIContent("Transparent")}));
            if(EditorGUI.EndChangeCheck()) { prop.floatValue=surface;current=surface; }
            if(current>=2)
            {
                EditorGUI.showMixedValue=prop.hasMixedValue;
                rect.y+=EditorGUIUtility.singleLineHeight+2f;
                EditorGUI.BeginChangeCheck();
                int blend=EditorGUI.Popup(rect,Localization.Content("Blend"),current-2,Localization.Contents(new[]{new GUIContent("Alpha"),new GUIContent("Premultiplied"),new GUIContent("Additive"),new GUIContent("Custom")}));
                if(EditorGUI.EndChangeCheck())prop.floatValue=blend+2;
            }
            EditorGUI.showMixedValue=false;
        }
    }
}
