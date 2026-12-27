using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private void DrawFisheyeElement(Rect rect, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty color = element.FindPropertyRelative("color");
            SerializedProperty enabled = element.FindPropertyRelative("enabled");

            if (color != null && color.propertyType == SerializedPropertyType.Color)
            {
                color.colorValue = Color.black;
            }

            float y = rect.y;
            y = DrawFoldoutLine(rect, y, element, enabled);
            if (!element.isExpanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            y = DrawLayerCoreFields(rect.x, y, rect.width, element, includeBlendMode: false, includeColor: false, includeTexture: false, includePassIndex: false, includeMaterialOverride: false, includeParameters: false, showAdvancedFields: showAdvancedSettings);

            Vector4 fisheyeParams = parameters0.vector4Value;
            Vector4 scaleParams = parameters1.vector4Value;
            scaleParams.z = EditorGUI.Toggle(NextPostRow(rect, ref y), "偏心径向畸变", scaleParams.z > .5f) ? 1 : 0;
            if (scaleParams.z > .5f)
            {
                var property = element.FindPropertyRelative("parameters2");
                var radial = property.vector4Value;
                if (radial == Vector4.zero) radial = new Vector4(.5f, .5f, 0, 1);
                PostPair(rect, ref y, "中心 UV", ref radial.x, ref radial.y, 0, 1);
                PostSlider(rect, ref y, "径向系数", ref radial.z, -.75f, 1);
                PostSlider(rect, ref y, "放大倍率", ref radial.w, .5f, 2);
                property.vector4Value = radial;
            }
            else
            {
                fisheyeParams.x = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "强度", fisheyeParams.x, 0.0f, 1.0f);
                y += LineHeight + LineSpacing;
                fisheyeParams.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "镜头缩放", fisheyeParams.y, 0.01f, 2.0f);
                y += LineHeight + LineSpacing;
                scaleParams.x = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "RT 缩放", Mathf.Max(scaleParams.x, 0.01f), 0.5f, 2.0f);
                y += LineHeight + LineSpacing;
                bool autoFill = scaleParams.y > 0.5f;
                autoFill = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight), "自动适配", autoFill);
                scaleParams.y = autoFill ? 1.0f : 0.0f;
                y += LineHeight + LineSpacing;
                fisheyeParams.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "柔和度", fisheyeParams.z, 0.01f, 0.5f);
                y += LineHeight + LineSpacing;
                bool isCircular = fisheyeParams.w > 0.5f;
                isCircular = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight), "是否圆形", isCircular);
                fisheyeParams.w = isCircular ? 1.0f : 0.0f;
                y += LineHeight + LineSpacing;
            }
            parameters0.vector4Value = fisheyeParams;
            parameters1.vector4Value = scaleParams;
            EditorGUI.indentLevel--;
        }

    }
}
