using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static readonly string[] TubeModeNames = { "60年代", "70年代", "80年代", "90年代" };
        private static readonly string[] TubeLutGuids =
        {
            "fb2e393cf06b5458a44a1a40745a45cf",
            "ca478978de3d5ce6b78121bebca8675c",
            "ca478978de3d5ce6b78121bebca8675c",
            "3c5d5547171f568391dfdc1944595384"
        };

        private void DrawTubeElement(Rect rect, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty texture = element.FindPropertyRelative("texture");
            SerializedProperty enabled = element.FindPropertyRelative("enabled");

            float y = rect.y;
            y = DrawFoldoutLine(rect, y, element, enabled);
            if (!element.isExpanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            y = DrawLayerCoreFields(rect.x, y, rect.width, element, includeBlendMode: false, includeColor: false, includeTexture: false, includePassIndex: false, includeMaterialOverride: false, includeParameters: false, showAdvancedFields: showAdvancedSettings);

            Vector4 tubeParams0 = parameters0.vector4Value;

            int mode = Mathf.Clamp(Mathf.RoundToInt(tubeParams0.x), 0, TubeModeNames.Length - 1);
            mode = EditorGUI.Popup(new Rect(rect.x, y, rect.width, LineHeight), "模式", mode, TubeModeNames);
            tubeParams0.x = mode;
            AssignTubeLutTexture(texture, mode);
            y += LineHeight + LineSpacing;

            tubeParams0.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "锐化", Mathf.Clamp01(tubeParams0.y), 0.0f, 1.0f);
            y += LineHeight + LineSpacing;

            tubeParams0.z = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "屏幕抖动量", Mathf.Clamp(tubeParams0.z, 0.0f, 2.0f), 0.0f, 2.0f);
            y += LineHeight + LineSpacing;

            tubeParams0.w = EditorGUI.Toggle(new Rect(rect.x, y, rect.width, LineHeight), "运动残影", tubeParams0.w > 0.5f) ? 1.0f : 0.0f;
            y += LineHeight + LineSpacing;

            parameters0.vector4Value = tubeParams0;
            EditorGUI.indentLevel--;
        }

        private static void AssignTubeLutTexture(SerializedProperty texture, int mode)
        {
            if (texture == null || texture.propertyType != SerializedPropertyType.ObjectReference)
            {
                return;
            }

            texture.objectReferenceValue = LoadTubeLutTexture(mode);
        }

        private static Texture2D LoadTubeLutTexture(int mode)
        {
            string guid = TubeLutGuids[Mathf.Clamp(mode, 0, TubeLutGuids.Length - 1)];
            string path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
