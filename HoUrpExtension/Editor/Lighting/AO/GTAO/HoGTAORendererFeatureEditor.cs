using HoUrpExtension.GTAO;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.GTAO
{
    [CustomEditor(typeof(HoGTAORendererFeature))]
    internal sealed class HoGTAORendererFeatureEditor : UnityEditor.Editor
    {
        private bool showDefaults = true;
        private bool showAdvancedSettings;
        private SerializedProperty settingsProperty;

        private void OnEnable()
        {
            settingsProperty = serializedObject.FindProperty("settings");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            if (settingsProperty == null)
                return;

            DrawDefaults();
            DrawAdvanced();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawDefaults()
        {
            if (!HoVolumeEditorGUI.Section(ref showDefaults, "追踪默认值", "启用、仅发布纹理与调试可由相机的 Ho GTAO Volume 控制。"))
                return;

            using (new EditorGUI.IndentLevelScope())
            {
                DrawProperty("resolution", "计算分辨率");
                DrawProperty("sliceCount", "切片数");
                DrawProperty("stepCount", "步数");
            }
        }

        private void DrawAdvanced()
        {
            if (!HoVolumeEditorGUI.Section(ref showAdvancedSettings, "高级", "追踪距离、时空滤波和绘制资源。"))
                return;

            using (new EditorGUI.IndentLevelScope())
            {
                DrawProperty("worldSpaceRadius", "世界空间半径（米）");
                DrawProperty("screenSpaceRadius", "最小屏幕半径（像素）");
                DrawProperty("thickness", "厚度");
                DrawProperty("temporalFrameCount", "时间累积帧数");
                DrawProperty("temporalRejection", "历史拒绝");
                DrawProperty("spatialFilter", "空间滤波");
                DrawProperty("filterRadius", "滤波半径");
                DrawProperty("filterAdaptivity", "滤波自适应");
                DrawProperty("boxPassCount", "Box 迭代次数");
                DrawProperty("shader", "着色器");
            }
        }

        private void DrawProperty(string relativeName, string label = null, string tooltip = null)
        {
            SerializedProperty property = Find(relativeName);
            if (property != null)
                EditorGUILayout.PropertyField(property, new GUIContent(label ?? property.displayName, tooltip ?? property.tooltip));
        }

        private SerializedProperty Find(string relativeName)
        {
            return settingsProperty?.FindPropertyRelative(relativeName);
        }
    }
}
