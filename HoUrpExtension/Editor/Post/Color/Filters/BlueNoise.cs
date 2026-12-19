using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static readonly string[] BlueNoiseModeNames = { "Voronoi 色块", "柔和马赛克", "彩窗边线", "海报色块" };

        private void DrawBlueNoiseElement(Rect rect, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty enabled = element.FindPropertyRelative("enabled");

            float y = rect.y;
            y = DrawFoldoutLine(rect, y, element, enabled);
            if (!element.isExpanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            y = DrawLayerCoreFields(rect.x, y, rect.width, element, includeBlendMode: false, includeColor: true, includeTexture: false, includePassIndex: false, includeMaterialOverride: false, includeParameters: false, showAdvancedFields: showAdvancedSettings);

            Vector4 p0 = parameters0.vector4Value;
            Vector4 p1 = parameters1.vector4Value;

            int mode = Mathf.Clamp(Mathf.RoundToInt(p0.x), 0, BlueNoiseModeNames.Length - 1);
            mode = EditorGUI.Popup(new Rect(rect.x, y, rect.width, LineHeight), "模式", mode, BlueNoiseModeNames);
            p0.x = mode;
            y += LineHeight + LineSpacing;

            y = DrawSliderLine(rect.x, y, rect.width, "混合强度", Mathf.Clamp01(p0.y), 0.0f, 1.0f, value => p0.y = value);
            y = DrawSliderLine(rect.x, y, rect.width, "色块尺寸", Mathf.Clamp(p0.z, 4.0f, 96.0f), 4.0f, 96.0f, value => p0.z = value);
            y = DrawSliderLine(rect.x, y, rect.width, "点位扰动", Mathf.Clamp01(p0.w), 0.0f, 1.0f, value => p0.w = value);
            y = DrawSliderLine(rect.x, y, rect.width, "颜色平均", Mathf.Clamp(p1.x, 0.0f, 2.0f), 0.0f, 2.0f, value => p1.x = value);
            y = DrawSliderLine(rect.x, y, rect.width, "边线宽度", Mathf.Clamp(p1.y, 0.0f, 6.0f), 0.0f, 6.0f, value => p1.y = value);
            y = DrawSliderLine(rect.x, y, rect.width, "边线透明", Mathf.Clamp01(p1.z), 0.0f, 1.0f, value => p1.z = value);

            if (mode == 3)
            {
                p1.w = EditorGUI.IntSlider(new Rect(rect.x, y, rect.width, LineHeight), "色阶数量", Mathf.RoundToInt(Mathf.Clamp(p1.w, 2.0f, 32.0f)), 2, 32);
                y += LineHeight + LineSpacing;
            }
            else
            {
                y = DrawSliderLine(rect.x, y, rect.width, "色阶数量", Mathf.Clamp(p1.w, 2.0f, 32.0f), 2.0f, 32.0f, value => p1.w = value);
            }

            parameters0.vector4Value = p0;
            parameters1.vector4Value = p1;
            EditorGUI.indentLevel--;
        }

    }
}
