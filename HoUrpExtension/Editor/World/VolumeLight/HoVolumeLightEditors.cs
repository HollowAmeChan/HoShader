using HoUrpExtension.VolumeLight;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace HoUrpExtension.Editor.VolumeLight
{
    [CustomEditor(typeof(HoVolumeLightRendererFeature))]
    internal sealed class HoVolumeLightFeatureEditor : UnityEditor.Editor
    {
        private bool showDefaults = true;
        private bool showAdvanced;
        private bool showStatus;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var settings = serializedObject.FindProperty("settings");
            if (HoVolumeEditorGUI.Section(ref showDefaults, "体积光默认值", "读取 Ho Atmosphere 介质。启用与调试在 Ho VolumeLight Volume；局部灯由灯光组件声明。"))
                using (new EditorGUI.IndentLevelScope())
                {
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("intensity"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("maxDistance"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("stepCount"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("localLightScissor"));
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("antialiasing"));
                }
            if (HoVolumeEditorGUI.Section(ref showAdvanced, "着色器"))
                using (new EditorGUI.IndentLevelScope())
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative("shader"));
            serializedObject.ApplyModifiedProperties();
            if (HoVolumeEditorGUI.Section(ref showStatus, "运行状态"))
                using (new EditorGUI.IndentLevelScope())
                {
                    var feature = (HoVolumeLightRendererFeature)target;
                    EditorGUILayout.LabelField("状态", feature.Status);
                }
        }
    }
    [CustomEditor(typeof(HoVolumeLightSource)), CanEditMultipleObjects]
    internal sealed class HoVolumeLightSourceEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("同步同物体 Light 的颜色、强度、范围、锥角与开关。", EditorStyles.wordWrappedMiniLabel);
            foreach (string name in new[] { "quality", "intensity", "tint", "sourceRadius", "edgeSoftness", "stepCount", "jitter" })
                EditorGUILayout.PropertyField(serializedObject.FindProperty(name));
            var light = ((HoVolumeLightSource)target).GetComponent<Light>();
            var quality = serializedObject.FindProperty("quality");
            if (targets.Length > 1 || light && light.type == LightType.Spot)
            {
                EditorGUILayout.LabelField("聚光灯与光柱", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("ignoreCookie"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("beamAngle"));
                bool sd = quality.hasMultipleDifferentValues || quality.enumValueIndex == (int)HoVolumeLightQuality.SD;
                bool blocked = !sd || (targets.Length == 1 && light.cookie != null);
                var aperture = serializedObject.FindProperty("apertureRadius");
                using (new EditorGUI.DisabledScope(blocked))
                    EditorGUILayout.PropertyField(aperture);
                if (blocked && (aperture.hasMultipleDifferentValues || aperture.floatValue > 0))
                    EditorGUILayout.HelpBox("出光口半径已保留。仅 SD 聚光灯且 Light 上未指定 Cookie 时生效，勾选忽略 Cookie 仍使用原束形。", MessageType.Info);
                var stabilize = serializedObject.FindProperty("stabilizeBeam");
                EditorGUILayout.PropertyField(stabilize);
                if (stabilize.hasMultipleDifferentValues || stabilize.boolValue)
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("maxBeamGain"));
                if (targets.Length == 1 && light.spotAngle < 2.6f)
                    EditorGUILayout.HelpBox("本版 URP 将物表角度衰减的外角下限设为 2.6°。建议实际灯角至少 2.6°，再用独立光柱外角控制更细的光束。", MessageType.Info);
            }
            if (quality.hasMultipleDifferentValues || quality.enumValueIndex == (int)HoVolumeLightQuality.HD)
                foreach (string name in new[] { "occlusion", "shadowResolution", "shadowStrength" })
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(name));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length == 1)
            {
                var source = (HoVolumeLightSource)target;
                if (source.quality == HoVolumeLightQuality.HD && source.occlusion == HoVolumeLightOcclusion.BakedBackground)
                {
                    string reason = Spatial.HoVisibilityPlan.Exclusion(source);
                    EditorGUILayout.HelpBox(reason ?? "在大气区域选择固定布景并烘焙。需要角色投影的光束请保留实时。", MessageType.Info);
                }
                EditorGUILayout.LabelField("运行状态", source.Status);
            }
        }
    }
    [CustomEditor(typeof(HoVolumeLightVolume))]
    internal sealed class HoVolumeLightVolumeEditor : HoVolumeComponentEditor
    {

        private static bool showRuntime = true, showDebug;
        private SerializedDataParameter enable, intensity, distance, steps, antialiasing, anisotropy, debug, scene, game;
        public override void OnEnable()
        {
            var f = new PropertyFetcher<HoVolumeLightVolume>(serializedObject);
            enable = Unpack(f.Find(x => x.enable));
            intensity = Unpack(f.Find(x => x.intensity));
            distance = Unpack(f.Find(x => x.maxDistance));
            steps = Unpack(f.Find(x => x.stepCount));
            anisotropy = Unpack(f.Find(x => x.anisotropy));
            antialiasing = Unpack(f.Find(x => x.antialiasing));
            debug = Unpack(f.Find(x => x.debugMode));
            scene = Unpack(f.Find(x => x.debugInSceneView));
            game = Unpack(f.Find(x => x.debugInGameView));
        }
        public override void OnInspectorGUI()
        {
            if (HoVolumeEditorGUI.Section(ref showRuntime, "运行", "太阳 HD"))
                using (new EditorGUILayout.VerticalScope())
                {
                    PropertyField(enable, new GUIContent("启用"));
                    PropertyField(intensity, new GUIContent("体积亮度倍率"));
                    PropertyField(distance, new GUIContent("最大照亮距离"));
                    PropertyField(steps, new GUIContent("采样步数"));
                    PropertyField(anisotropy, new GUIContent("散射方向性覆盖"));
                    PropertyField(antialiasing, new GUIContent("抗锯齿"));
                }
            if (HoVolumeEditorGUI.Section(ref showDebug, "调试", HoEditorSection.EnumSummary(debug)))
                using (new EditorGUILayout.VerticalScope())
                {
                    string description = debug.value.intValue == 1 ? "仅显示实际体积 RGB 贡献，包含 SDF 激活与光源遮挡。" :
                        debug.value.intValue == 2 ? "仅显示忽略阴影的体积 RGB 贡献，用于比较遮挡。" :
                        debug.value.intValue == 3 ? "只看当前相机实际使用烘焙遮挡的体积光。逐灯切片位于大气区域。" :
                        debug.value.intValue == 4 ? "只看标为烘焙背景却正在实时计算阴影的灯。黑色表示没有可见的回退贡献。" : "";
                    PropertyField(debug, new GUIContent("调试模式", description));
                    PropertyField(scene, new GUIContent("场景视图"));
                    PropertyField(game, new GUIContent("游戏视图"));
                }
        }
    }
}
