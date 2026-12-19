using HoUrpExtension.RT;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.RT
{
    [CustomEditor(typeof(HoRTRendererFeature))]
    internal sealed class HoRTRendererFeatureEditor : UnityEditor.Editor
    {
        private bool showStatus;

        public override void OnInspectorGUI()
        {
            var feature = (HoRTRendererFeature)target;
            if (!HoVolumeEditorGUI.Section(ref showStatus, "运行状态",
                "在 Ho RT Volume 启用公共光追资源，并将此 Feature 排在 RTDI、RTGI 和 RTShadow 之前。"))
                return;

            using (new EditorGUI.IndentLevelScope())
            {
                EditorGUILayout.LabelField("状态", feature.Status, EditorStyles.wordWrappedLabel);
            }
        }
    }
}
