using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private void DrawGrainCustomElement(Rect rect, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty texture = element.FindPropertyRelative("texture");
            SerializedProperty enabled = element.FindPropertyRelative("enabled");

            if (texture != null && texture.propertyType == SerializedPropertyType.ObjectReference && texture.objectReferenceValue == null)
            {
                texture.objectReferenceValue = LoadDefaultGrainNoiseTexture();
            }

            float y = rect.y;
            y = DrawFoldoutLine(rect, y, element, enabled);
            if (!element.isExpanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            y = DrawLayerCoreFields(rect.x, y, rect.width, element, includeBlendMode: false, includeColor: false, includeTexture: false, includePassIndex: false, includeMaterialOverride: false, includeParameters: false, showAdvancedFields: showAdvancedSettings);

            Vector4 grainParams0 = parameters0.vector4Value;
            grainParams0.x = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "强度", grainParams0.x, 0.0f, 1.0f);
            y += LineHeight + LineSpacing;
            grainParams0.y = EditorGUI.Slider(new Rect(rect.x, y, rect.width, LineHeight), "大小", grainParams0.y, 0.3f, 3.0f);
            y += LineHeight + LineSpacing;

            parameters0.vector4Value = grainParams0;
            EditorGUI.indentLevel--;
        }

        private static Texture2D LoadDefaultGrainNoiseTexture()
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{PackageAssetRoot}/Runtime/Post/Color/Textures/ColorLayerGrainNoise.png");
        }
    }
}
