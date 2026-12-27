using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static bool GetRgbSplitUsesAngle(SerializedProperty element)
        {
            SerializedProperty parameters0 = element?.FindPropertyRelative("parameters0");
            if (parameters0 == null || parameters0.propertyType != SerializedPropertyType.Vector4)
            {
                return false;
            }

            return Mathf.RoundToInt(parameters0.vector4Value.x) == 0;
        }

        private void DrawRgbSplitElement(Rect rect, SerializedProperty element)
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

            Vector4 splitParams = parameters0.vector4Value;
            int mode = Mathf.Clamp(Mathf.RoundToInt(splitParams.x), 0, 2);
            mode = EditorGUI.Popup(new Rect(rect.x, y, rect.width, LineHeight), "模式", mode, new[] { "RGB 分离", "径向色差", "三向色差" });
            splitParams.x = mode;
            y += LineHeight + LineSpacing;

            splitParams.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "分离强度", splitParams.y, 0.0f, 1.0f);
            y += LineHeight + LineSpacing;
            if (mode == 0)
            {
                splitParams.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "角度", splitParams.z, 0.0f, 360.0f);
                y += LineHeight + LineSpacing;
            }

            if (mode == 2)
            {
                var directions = element.FindPropertyRelative("parameters1");
                var cadence = element.FindPropertyRelative("parameters2");
                Vector4 p1 = directions.vector4Value, p2 = cadence.vector4Value;
                if (p1.w <= 0)
                {
                    p1 = new Vector4(0, 120, 240, 8);
                    p2 = new Vector4(0, 1, 0, 12);
                }
                PostSlider(rect, ref y, "红方向", ref p1.x, 0, 360);
                PostSlider(rect, ref y, "绿方向", ref p1.y, 0, 360);
                PostSlider(rect, ref y, "蓝方向", ref p1.z, 0, 360);
                PostSlider(rect, ref y, "距离（像素）", ref p2.w, 0, 128);
                PostSlider(rect, ref y, "方向扰动", ref p2.z, 0, 180);
                PostSlider(rect, ref y, "频率（Hz）", ref p1.w, .1f, 60);
                PostSlider(rect, ref y, "每周期开启比例", ref p2.y, 0, 1);
                p2.x = Mathf.Clamp(EditorGUI.IntField(NextPostRow(rect, ref y), "种子", Mathf.RoundToInt(p2.x)), 0, 65535);
                directions.vector4Value = p1;
                cadence.vector4Value = p2;
            }
            parameters0.vector4Value = splitParams;
            EditorGUI.indentLevel--;
        }

    }
}
