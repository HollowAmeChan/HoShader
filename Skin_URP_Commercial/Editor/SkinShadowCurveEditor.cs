using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    // Native asset authoring stays available independently of the material GUI framework.
    [CustomEditor(typeof(SkinShadowCurve))]
    public sealed class SkinShadowCurveEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            bool curveMode = serializedObject.FindProperty("useCurve").boolValue;
            EditorGUILayout.PropertyField(serializedObject.FindProperty(curveMode ? "curve" : "gradient"), new GUIContent(EditorPrefs.GetBool("HoShader.GUI.Language.English", false) ? "Shadow Curve" : "阴影曲线"));
            if (serializedObject.ApplyModifiedProperties()) SkinLutAssets.BakeCurve((SkinShadowCurve)target);
        }

        public static void OpenMaterialCurves(MaterialEditor editor)
        {
            foreach (Object target in editor.targets) OpenCurve(target as Material);
        }

        [MenuItem("CONTEXT/Material/Edit Skin Shadow Curve")]
        private static void OpenCurve(MenuCommand command) => OpenCurve(command.context as Material);

        [MenuItem("CONTEXT/Material/Edit Skin Shadow Curve", true)]
        private static bool CanOpenCurve(MenuCommand command) => SkinLutAssets.FindMaterialCurve(command.context as Material) != null;

        private static void OpenCurve(Material material)
        {
            var profile = SkinLutAssets.FindMaterialCurve(material);
            if (profile != null) EditorUtility.OpenPropertyEditor(profile);
        }
    }
}
