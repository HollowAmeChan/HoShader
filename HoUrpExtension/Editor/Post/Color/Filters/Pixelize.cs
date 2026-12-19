using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private void DrawPixelizeElement(Rect rect, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty enabled = element.FindPropertyRelative("enabled");

            float y = rect.y;
            y = DrawFoldoutLine(rect, y, element, enabled);
            if (!element.isExpanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            y = DrawLayerCoreFields(rect.x, y, rect.width, element, includeBlendMode: false, includeColor: false, includeTexture: false, includePassIndex: false, includeMaterialOverride: false, includeParameters: false, showAdvancedFields: showAdvancedSettings);

            Vector4 pixelParams0 = parameters0.vector4Value;
            pixelParams0.x = 0.0f;
            pixelParams0.y = 1920.0f;
            pixelParams0.z = 1080.0f;
            pixelParams0.w = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "分辨率缩放", Mathf.Clamp01(pixelParams0.w), 0.0f, 1.0f);
            y += LineHeight + LineSpacing;

            parameters0.vector4Value = pixelParams0;
            EditorGUI.indentLevel--;
        }

    }
}
