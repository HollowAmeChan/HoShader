using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    [CustomEditor(typeof(ImageProcessRendererFeature))]
    internal sealed class ImageProcessRendererFeatureEditor : UnityEditor.Editor
    {
        private SerializedProperty defaultLayerShader;

        private void OnEnable()
        {
            defaultLayerShader = serializedObject.FindProperty("settings.defaultLayerShader");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(defaultLayerShader, new GUIContent("默认图层 Shader", defaultLayerShader.tooltip));
            serializedObject.ApplyModifiedProperties();
        }
    }
}
