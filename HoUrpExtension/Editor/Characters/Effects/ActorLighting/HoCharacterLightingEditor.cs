using HoUrpExtension.CharacterSpecialization;
using HoUrpExtension.Editor.ObjectBuffer;
using HoUrpExtension.ObjectBuffer;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.CharacterSpecialization
{
    [CustomEditor(typeof(HoCharacterLighting))]
    internal sealed class HoCharacterLightingEditor : UnityEditor.Editor
    {
        private bool showRim;

        private void OnEnable() => serializedObject.FindProperty("key").isExpanded = true;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var actor = (HoCharacterLighting)target;
            var owner = actor.Owner;
            if (!owner || !owner.isActiveAndEnabled)
                EditorGUILayout.HelpBox("请在同一物体上添加并启用 Ho Region Mask，登记要补光的表面。", MessageType.Warning);
            EditorGUILayout.LabelField("在角色特化 Volume 中启用「角色受光」。", EditorStyles.wordWrappedMiniLabel);
            DrawLight(serializedObject.FindProperty("key"), owner, -1);
            var fills = serializedObject.FindProperty("fills");
            for (int i = 0; i < fills.arraySize; i++)
            {
                if (DrawLight(fills.GetArrayElementAtIndex(i), owner, i))
                {
                    fills.DeleteArrayElementAtIndex(i);
                    break;
                }
            }
            serializedObject.ApplyModifiedProperties();
            if (GUILayout.Button("添加补光"))
            {
                Undo.RecordObject(actor, "添加角色补光");
                actor.AddFill();
                PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
                serializedObject.Update();
                fills = serializedObject.FindProperty("fills");
                fills.GetArrayElementAtIndex(fills.arraySize - 1).isExpanded = true;
            }

            EditorGUILayout.Space();
            showRim = EditorGUILayout.Foldout(showRim, "角色轮廓光", true);
            if (!showRim) return;
            using (new EditorGUI.IndentLevelScope())
            {
                EditorGUILayout.LabelField("由角色特化的边缘光开关控制，沿用各灯自己的投影设置。", EditorStyles.wordWrappedMiniLabel);
                foreach (var rim in actor.GetComponentsInChildren<HoCharacterRimLight>(true))
                {
                    if (rim.OwnerGroup != owner) continue;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(true))
                            EditorGUILayout.ObjectField(rim, typeof(HoCharacterRimLight), true);
                        if (GUILayout.Button("编辑", GUILayout.Width(48))) Selection.activeGameObject = rim.gameObject;
                    }
                }
                using (new EditorGUI.DisabledScope(!owner || EditorUtility.IsPersistent(actor)))
                    if (GUILayout.Button("添加角色轮廓光"))
                        HoCharacterRimLightEditor.Create(new MenuCommand(actor.gameObject));
            }
        }

        private bool DrawLight(SerializedProperty light, HoObjectBufferGroup owner, int index)
        {
            var enabled = light.FindPropertyRelative("enabled");
            var label = light.FindPropertyRelative("label");
            string title = index < 0 ? "角色主光" : string.IsNullOrEmpty(label.stringValue) ? $"补光 {index + 1}" : label.stringValue;
            using (new EditorGUILayout.HorizontalScope())
            {
                light.isExpanded = EditorGUILayout.Foldout(light.isExpanded, title, true);
                enabled.boolValue = EditorGUILayout.Toggle(enabled.boolValue, GUILayout.Width(18));
                if (index >= 0 && GUILayout.Button("移除", EditorStyles.miniButton, GUILayout.Width(48))) return true;
            }
            if (!light.isExpanded) return false;
            using (new EditorGUI.IndentLevelScope())
            {
                if (index >= 0) EditorGUILayout.PropertyField(label, new GUIContent("名称"));
                using (new EditorGUI.DisabledScope(!enabled.boolValue))
                {
                    var direction = light.FindPropertyRelative("direction");
                    EditorGUILayout.PropertyField(direction, new GUIContent("方向来源", direction.tooltip));
                    if (!direction.objectReferenceValue) Draw("cameraAngles", "镜头角度");
                    Draw("color", "光色");
                    Draw("intensity", "强度");
                    Draw("normalInfluence", "法线影响");
                    Draw("ramp", "受光渐变");
                    HoRegionMaskEditorFields.Choose(light.FindPropertyRelative("selectionId"), owner, "接收选区", "整个角色");
                    if (index < 0)
                    {
                        var follow = serializedObject.FindProperty("followKey");
                        EditorGUILayout.PropertyField(follow, new GUIContent("前发投影跟随", follow.tooltip));
                    }
                }
                if (GUILayout.Button("复制灯光 ID", EditorStyles.miniButton))
                    EditorGUIUtility.systemCopyBuffer = light.FindPropertyRelative("id").stringValue;
            }
            return false;

            void Draw(string name, string caption)
            {
                var property = light.FindPropertyRelative(name);
                EditorGUILayout.PropertyField(property, new GUIContent(caption, property.tooltip));
            }
        }
    }
}
