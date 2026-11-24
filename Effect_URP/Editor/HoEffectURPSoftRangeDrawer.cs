using UnityEditor;
using UnityEngine;

namespace HoShader.EffectURP.Editor
{
    /// <summary>A slider with a soft upper limit: typed widths can exceed the slider range.</summary>
    public sealed class HoEffectURPSoftRangeDrawer : MaterialPropertyDrawer
    {
        public override void OnGUI(Rect position,MaterialProperty property,GUIContent label,MaterialEditor editor)
        {
            if(property.propertyType!=UnityEngine.Rendering.ShaderPropertyType.Range)
            {
                editor.DefaultShaderProperty(position,property,label.text);
                return;
            }
            Rect content=string.IsNullOrEmpty(label.text)?position:EditorGUI.PrefixLabel(position,label);
            float fieldWidth=Mathf.Min(64f,content.width),sliderWidth=content.width-fieldWidth-4f;
            Rect field=new Rect(content.xMax-fieldWidth,content.y,fieldWidth,content.height);
            bool mixed=EditorGUI.showMixedValue;
            EditorGUI.showMixedValue=property.hasMixedValue;
            float current=property.floatValue,slider=current;
            bool sliderChanged=false;
            try
            {
                if(sliderWidth>=24f)
                {
                    Rect sliderRect=new Rect(content.x,content.y,sliderWidth,content.height);
                    EditorGUI.BeginChangeCheck();
                    slider=GUI.HorizontalSlider(sliderRect,Mathf.Clamp(current,property.rangeLimits.x,property.rangeLimits.y),
                        property.rangeLimits.x,property.rangeLimits.y);
                    sliderChanged=EditorGUI.EndChangeCheck();
                }
                else field=content;
                EditorGUI.BeginChangeCheck();
                float typed=EditorGUI.FloatField(field,current);
                bool fieldChanged=EditorGUI.EndChangeCheck();
                if(fieldChanged&&!float.IsNaN(typed)&&!float.IsInfinity(typed))
                {
                    editor.RegisterPropertyChangeUndo(property.displayName);
                    property.floatValue=Mathf.Max(property.rangeLimits.x,typed);
                }
                else if(sliderChanged)
                {
                    editor.RegisterPropertyChangeUndo(property.displayName);
                    property.floatValue=slider;
                }
            }
            finally{EditorGUI.showMixedValue=mixed;}
        }
        public override float GetPropertyHeight(MaterialProperty property,string label,MaterialEditor editor)
        {
            return EditorGUIUtility.singleLineHeight;
        }
    }
}
