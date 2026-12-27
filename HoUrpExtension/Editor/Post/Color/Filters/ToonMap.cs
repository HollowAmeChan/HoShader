using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static readonly string[] ToonMapModeNames =
        {
            "None",
            "Neutral",
            "ACES",
            "自定义曲线",
        };

        private void DrawToonMapElement(Rect rect, SerializedProperty element)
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
            y = DrawLayerCoreFields(rect.x, y, rect.width, element,
                includeBlendMode: false,
                includeColor: false,
                includeTexture: false,
                includePassIndex: false,
                includeMaterialOverride: false,
                includeParameters: false,
                showAdvancedFields: showAdvancedSettings);

            Vector4 p0 = parameters0.vector4Value;
            int mode = Mathf.Clamp(Mathf.RoundToInt(p0.x), 0, ToonMapModeNames.Length - 1);
            mode = EditorGUI.Popup(new Rect(rect.x, y, rect.width, LineHeight), "模式", mode, ToonMapModeNames);
            y += LineHeight + LineSpacing;
            if (mode == 3)
            {
                var curve = element.FindPropertyRelative("parameters1");
                var rolloff = element.FindPropertyRelative("parameters2");
                var p1 = curve.vector4Value;
                var p2 = rolloff.vector4Value;
                if (p1 == Vector4.zero && p2 == Vector4.zero)
                {
                    p1 = new Vector4(0, .08f, .65f, 2);
                    p2.x = 1;
                }
                PostSlider(rect, ref y, "黑位", ref p1.x, 0, .5f);
                PostSlider(rect, ref y, "暗部过渡终点", ref p1.y, 0, .5f);
                PostSlider(rect, ref y, "高光压缩起点", ref p1.z, .1f, .95f);
                PostSlider(rect, ref y, "暗部曲线", ref p1.w, 1, 4);
                PostSlider(rect, ref y, "高光曲线", ref p2.x, .25f, 4);
                curve.vector4Value = p1;
                rolloff.vector4Value = p2;
            }
            p0.x = mode;
            parameters0.vector4Value = p0;
            EditorGUI.indentLevel--;
        }
    }
}
