using HoUrpExtension.PlanarReflection;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PlanarReflection
{
    [CustomEditor(typeof(HoPlanarReflectionProbe)), CanEditMultipleObjects]
    public sealed class HoPlanarReflectionProbeEditor : UnityEditor.Editor
    {
        // Growing an empty serialized list bypasses the receiver's field initializers.
        internal static void InitializeNewReceivers(SerializedProperty receivers, int previousCount)
        {
            if (receivers.hasMultipleDifferentValues || previousCount != 0) return;
            for (int i = 0; i < receivers.arraySize; i++)
            {
                var parameters = receivers.GetArrayElementAtIndex(i).FindPropertyRelative("reflection");
                parameters.FindPropertyRelative("strength").floatValue = 1f;
                parameters.FindPropertyRelative("tint").colorValue = Color.white;
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var receivers = serializedObject.FindProperty("receivers");
            int oldCount = receivers.arraySize;
            EditorGUILayout.PropertyField(receivers, true);
            InitializeNewReceivers(receivers, oldCount);
            DrawPropertiesExcluding(serializedObject, "m_Script", "receivers");
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1)
                return;
            var probeTarget = (HoPlanarReflectionProbe)target;
            foreach (HoPlanarReflectionReceiver receiver in probeTarget.Receivers)
            {
                MeshRenderer renderer = receiver?.Renderer;
                if (renderer && !receiver.TryGetSourceMaterial(out _, out _))
                    EditorGUILayout.HelpBox($"「{renderer.name}」的材质槽或子网格无效，或材质不支持平面探针。", MessageType.Warning);
            }
            var sceneView = SceneView.lastActiveSceneView;
            Camera camera = Application.isPlaying ? Camera.main : sceneView ? sceneView.camera : Camera.main;

            if (HoPlanarReflectionPreview.TryGetProbeTexture(camera, probeTarget, out var texture))
            {
                EditorGUILayout.LabelField("相机", camera.name);
                Rect rect = GUILayoutUtility.GetAspectRect(texture.width / (float)texture.height);
                EditorGUI.DrawPreviewTexture(rect, texture);
            }
        }
    }
}
