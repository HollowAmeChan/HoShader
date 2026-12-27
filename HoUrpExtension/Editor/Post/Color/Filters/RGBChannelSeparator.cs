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
            int channel = Mathf.Clamp(Mathf.RoundToInt(separatorParams.x), 0, 5);
            int previous = channel;
            channel = EditorGUI.Popup(new Rect(rect.x, y, rect.width, LineHeight), "通道", channel, new[] { "RGB", "红", "绿", "蓝", "Alpha", "通道混合矩阵" });
            separatorParams.x = channel;
            y += LineHeight + LineSpacing;
            if (channel == 5)
            {
                var red = element.FindPropertyRelative("parameters1");
                var green = element.FindPropertyRelative("parameters2");
                var blue = element.FindPropertyRelative("parameters3");
                if (previous != channel && separatorParams.w == 0)
                {
                    if (red.vector4Value == Vector4.zero && green.vector4Value == Vector4.zero && blue.vector4Value == Vector4.zero)
                    {
                        red.vector4Value = new Vector4(1, 0, 0, 0);
                        green.vector4Value = new Vector4(0, 1, 0, 0);
                        blue.vector4Value = new Vector4(0, 0, 1, 0);
                    }
                    separatorParams.w = 1;
                }
                PostMatrixRow(rect, ref y, "红输出（RGB）", red);
                PostMatrixRow(rect, ref y, "绿输出（RGB）", green);
                PostMatrixRow(rect, ref y, "蓝输出（RGB）", blue);
            }
            parameters0.vector4Value = separatorParams;
            EditorGUI.indentLevel--;
        }

    }
}
