using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static bool GetVignetteCustomUsesTintMode(SerializedProperty element)
        {
            SerializedProperty passIndex = element?.FindPropertyRelative("passIndex");
            return passIndex != null && passIndex.propertyType == SerializedPropertyType.Integer && passIndex.intValue == 1;
        }

        private void DrawVignetteCustomElement(Rect rect, SerializedProperty element)
        {
            SerializedProperty passIndex = element.FindPropertyRelative("passIndex");
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty enabled = element.FindPropertyRelative("enabled");

            float y = rect.y;
            y = DrawFoldoutLine(rect, y, element, enabled);
            if (!element.isExpanded)
            {
                if (IsColorLayerCenterRadiusViewControlActive(element))
                {
                    ColorLayerCenterRadiusViewControl.Stop();
                }

                return;
            }

            EditorGUI.indentLevel++;
            y = DrawPopupLine(rect.x, y, rect.width, passIndex, "模式", new[] { "压暗", "染色" });
            y = DrawLayerCoreFields(
                rect.x,
                y,
                rect.width,
                element,
                includeBlendMode: false,
                includeColor: GetVignetteCustomUsesTintMode(element),
                includeTexture: false,
                includePassIndex: false,
                includeMaterialOverride: false,
                includeParameters: false,
                showAdvancedFields: showAdvancedSettings);
            y = DrawColorLayerCenterRadiusViewControlButton(rect, y, element);

            Vector4 vignetteParams = parameters0.vector4Value;
            Vector2 originalCenter = vignetteParams;
            y = DrawSliderLine(rect.x, y, rect.width, "中心 X", vignetteParams.x, 0.0f, 1.0f, value => vignetteParams.x = value);
            y = DrawSliderLine(rect.x, y, rect.width, "中心 Y", vignetteParams.y, 0.0f, 1.0f, value => vignetteParams.y = value);
            y = DrawSliderLine(rect.x, y, rect.width, "半径", vignetteParams.z, 0.0f, 2.0f, value => vignetteParams.z = value);
            y = DrawSliderLine(rect.x, y, rect.width, "柔和度", vignetteParams.w, 0.0f, 1.0f, value => vignetteParams.w = value);
            parameters0.vector4Value = vignetteParams;

            // 色散：x 是开关、y 是强度。强度只在开关打开时被 shader 读，所以默认值不会改变旧观感。
            Vector4 dispersionParams = parameters1.vector4Value;
            if ((Vector2)vignetteParams != originalCenter) dispersionParams.w = 1;
            dispersionParams.z = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight), "随画幅拉伸", dispersionParams.z > .5f) ? 1 : 0;
            y += LineHeight + LineSpacing;
            dispersionParams.x = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight), "色散", dispersionParams.x > 0.5f) ? 1.0f : 0.0f;
            y += LineHeight + LineSpacing;
            y = DrawSliderLine(rect.x, y, rect.width, "色散强度", dispersionParams.y, 0.0f, 1.0f, value => dispersionParams.y = value);
            parameters1.vector4Value = dispersionParams;

            EditorGUI.indentLevel--;
        }

    }
}
