using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private void DrawRgbChannelSeparatorElement(Rect rect, SerializedProperty element)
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

            Vector4 separatorParams = parameters0.vector4Value;
            int channel = Mathf.Clamp(Mathf.RoundToInt(separatorParams.x), 0, 4);
            channel = EditorGUI.Popup(new Rect(rect.x, y, rect.width, LineHeight), "通道", channel, new[] { "RGB", "红", "绿", "蓝", "Alpha" });
            separatorParams.x = channel;
            y += LineHeight + LineSpacing;
            parameters0.vector4Value = separatorParams;
            EditorGUI.indentLevel--;
        }

    }
}
