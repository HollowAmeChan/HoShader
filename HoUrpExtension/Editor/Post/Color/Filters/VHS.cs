using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static readonly string[] VhsTypeNames = { "弱", "中", "强", "独立发光扫描线" };

        private static bool GetVhsUsesScanline(SerializedProperty element)
        {
            SerializedProperty parameters0 = element?.FindPropertyRelative("parameters0");
            if (parameters0 == null || parameters0.propertyType != SerializedPropertyType.Vector4)
            {
                return false;
            }

            return parameters0.vector4Value.w > 0.5f;
        }

        private void DrawVhsElement(Rect rect, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty texture = element.FindPropertyRelative("texture");
            SerializedProperty enabled = element.FindPropertyRelative("enabled");

            if (texture != null && texture.propertyType == SerializedPropertyType.ObjectReference && texture.objectReferenceValue == null)
            {
                texture.objectReferenceValue = LoadDefaultVhsEdgeNoiseTexture();
            }

            float y = rect.y;
            y = DrawFoldoutLine(rect, y, element, enabled);
            if (!element.isExpanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            y = DrawLayerCoreFields(rect.x, y, rect.width, element, includeBlendMode: false, includeColor: false, includeTexture: false, includePassIndex: false, includeMaterialOverride: false, includeParameters: false, showAdvancedFields: showAdvancedSettings);

            Vector4 p0 = parameters0.vector4Value;
            Vector4 p1 = parameters1.vector4Value;

            int type = Mathf.Clamp(Mathf.RoundToInt(p0.x), 0, VhsTypeNames.Length - 1);
            int previous = type;
            type = EditorGUI.Popup(new Rect(rect.x, y, rect.width, LineHeight), "类型", type, VhsTypeNames);
            p0.x = type;
            y += LineHeight + LineSpacing;

            if (type == 3)
            {
                var lines = element.FindPropertyRelative("parameters2");
                var limits = element.FindPropertyRelative("parameters3");
                var tint = element.FindPropertyRelative("color");
                Vector4 shape = lines.vector4Value, range = limits.vector4Value;
                if (previous != type && shape == Vector4.zero && range == Vector4.zero)
                {
                    shape = new Vector4(6, .25f, 1, .25f);
                    range = new Vector4(0, 1, 0, 0);
                }
                tint.colorValue = EditorGUI.ColorField(NextPostRow(rect, ref y), new GUIContent("发光颜色"),
                    tint.colorValue, true, false, true);
                PostSlider(rect, ref y, "间距（像素）", ref shape.x, 2, 128);
                PostSlider(rect, ref y, "线宽占比", ref shape.y, 0, 1);
                PostSlider(rect, ref y, "速度（周期/秒）", ref shape.z, -60, 60);
                PostSlider(rect, ref y, "发光强度", ref shape.w, 0, 16);
                PostPair(rect, ref y, "纵向范围", ref range.x, ref range.y, 0, 1);
                PostSlider(rect, ref y, "范围羽化", ref range.z, 0, .5f);
                lines.vector4Value = shape;
                limits.vector4Value = range;
                parameters0.vector4Value = p0;
                EditorGUI.indentLevel--;
                return;
            }

            p0.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "噪点强度", Mathf.Clamp01(p0.y), 0.0f, 1.0f);
            y += LineHeight + LineSpacing;

            p0.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "锐化", Mathf.Clamp01(p0.z), 0.0f, 1.0f);
            y += LineHeight + LineSpacing;

            p0.w = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight), "扫描线", p0.w > 0.5f) ? 1.0f : 0.0f;
            y += LineHeight + LineSpacing;

            if (p0.w > 0.5f)
            {
                p1.x = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "大小", Mathf.Clamp(p1.x, 0.01f, 1.0f), 0.01f, 1.0f);
                y += LineHeight + LineSpacing;
            }

            parameters0.vector4Value = p0;
            parameters1.vector4Value = p1;
            EditorGUI.indentLevel--;
        }

        private static Texture2D LoadDefaultVhsEdgeNoiseTexture()
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(DefaultVhsEdgeNoiseTextureGuid);
            if (string.IsNullOrEmpty(assetPath))
            {
                return null;
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }
    }
}
