using UnityEditor;
using UnityEngine;

public sealed class HoSoftRangeDrawer : MaterialPropertyDrawer
{
    private const float FieldWidth = 64f;
    private const float Spacing = 4f;
    private const float MinimumSliderWidth = 24f;

    public override void OnGUI(
        Rect position,
        MaterialProperty property,
        GUIContent label,
        MaterialEditor editor)
    {
        if (property.type != MaterialProperty.PropType.Range)
        {
            editor.DefaultShaderProperty(position, property, label.text);
            return;
        }

        Rect contentRect = string.IsNullOrEmpty(label.text)
            ? position
            : EditorGUI.PrefixLabel(position, label);
        float fieldWidth = Mathf.Min(FieldWidth, contentRect.width);
        float sliderWidth = contentRect.width - fieldWidth - Spacing;
        Rect fieldRect = new Rect(
            contentRect.xMax - fieldWidth,
            contentRect.y,
            fieldWidth,
            contentRect.height);

        bool previousMixedValue = EditorGUI.showMixedValue;
        EditorGUI.showMixedValue = property.hasMixedValue;

        float currentValue = property.floatValue;
        bool sliderChanged = false;
        float sliderValue = currentValue;
        if (sliderWidth >= MinimumSliderWidth)
        {
            Rect sliderRect = new Rect(
                contentRect.x,
                contentRect.y,
                sliderWidth,
                contentRect.height);
            Vector2 limits = property.rangeLimits;
            EditorGUI.BeginChangeCheck();
            sliderValue = GUI.HorizontalSlider(
                sliderRect,
                Mathf.Clamp(currentValue, limits.x, limits.y),
                limits.x,
                limits.y);
            sliderChanged = EditorGUI.EndChangeCheck();
        }
        else
        {
            fieldRect = contentRect;
        }

        EditorGUI.BeginChangeCheck();
        float fieldValue = EditorGUI.FloatField(fieldRect, currentValue);
        bool fieldChanged = EditorGUI.EndChangeCheck();

        EditorGUI.showMixedValue = previousMixedValue;
        if (fieldChanged)
        {
            property.floatValue = fieldValue;
        }
        else if (sliderChanged)
        {
            property.floatValue = sliderValue;
        }
    }

    public override float GetPropertyHeight(
        MaterialProperty property,
        string label,
        MaterialEditor editor)
    {
        return EditorGUIUtility.singleLineHeight;
    }
}
