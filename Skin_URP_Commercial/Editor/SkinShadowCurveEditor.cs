using System;
using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    [CustomEditor(typeof(SkinShadowCurve))]
    public sealed class SkinShadowCurveEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var profile = (SkinShadowCurve)target;
            serializedObject.Update();
            bool packageDefault = AssetDatabase.GetAssetPath(profile).StartsWith("Packages/", StringComparison.Ordinal);
            using (new EditorGUI.DisabledScope(packageDefault))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("curve"), new GUIContent(HoShaderSkinLanguage.Get("curve.label")));
            if (serializedObject.ApplyModifiedProperties()) SkinLutAssets.BakeCurve(profile);
            DrawPreview(profile.LookupTexture);
            EditorGUILayout.HelpBox(HoShaderSkinLanguage.Get("curve.help"), MessageType.Info);
        }

        internal static void DrawInMaterial(MaterialEditor materialEditor, MaterialProperty textureProperty)
        {
            if (textureProperty == null || textureProperty.hasMixedValue) return;
            var profile = SkinLutAssets.FindCurve(textureProperty.textureValue);
            if (profile == null)
            {
                EditorGUILayout.HelpBox(HoShaderSkinLanguage.Get("curve.external"), MessageType.Info);
                DrawPreview(textureProperty.textureValue as Texture2D);
                return;
            }
            bool packageDefault = AssetDatabase.GetAssetPath(profile).StartsWith("Packages/", StringComparison.Ordinal);
            using (new EditorGUI.DisabledScope(packageDefault))
            {
                EditorGUI.BeginChangeCheck();
                // The popup may mutate its input. Edit a copy so Undo records the authored curve before replacement.
                AnimationCurve authored = profile.Curve ?? AnimationCurve.Linear(0f, 0f, 1f, 1f);
                AnimationCurve working = new AnimationCurve(authored.keys);
                AnimationCurve next = EditorGUILayout.CurveField(HoShaderSkinLanguage.Get("curve.label"), working, Color.cyan, new Rect(0f, 0f, 1f, 1f));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(profile, "Edit Skin Shadow Curve");
                    profile.Curve = next;
                    SkinLutAssets.BakeCurve(profile);
                }
            }
            DrawPreview(profile.LookupTexture);
            if (GUILayout.Button(HoShaderSkinLanguage.Get("curve.copy")))
            {
                string path = EditorUtility.SaveFilePanelInProject(HoShaderSkinLanguage.Get("curve.copy"), "Skin Shadow Curve", "asset", "");
                if (!string.IsNullOrEmpty(path))
                {
                    var copy = SkinLutAssets.CreateCurve(path, profile.Curve);
                    materialEditor.RegisterPropertyChangeUndo("Assign Skin Shadow Curve");
                    textureProperty.textureValue = copy.LookupTexture;
                    materialEditor.PropertiesChanged();
                }
            }
            EditorGUILayout.HelpBox(HoShaderSkinLanguage.Get(packageDefault ? "curve.default" : "curve.shared"), MessageType.Info);
            if (!packageDefault)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(HoShaderSkinLanguage.Get("curve.linear"))) SetPreset(profile, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                    if (GUILayout.Button(HoShaderSkinLanguage.Get("curve.soft"))) SetPreset(profile, AnimationCurve.EaseInOut(0f, 0f, 1f, 1f));
                    if (GUILayout.Button(HoShaderSkinLanguage.Get("curve.steps")))
                        SetPreset(profile, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.25f, 0.18f), new Keyframe(0.45f, 0.20f), new Keyframe(0.60f, 0.64f), new Keyframe(0.80f, 0.67f), new Keyframe(1f, 1f)));
                }
            }
        }

        private static void SetPreset(SkinShadowCurve profile, AnimationCurve curve)
        {
            Undo.RecordObject(profile, "Change Skin Shadow Curve Preset");
            profile.Curve = curve;
            SkinLutAssets.BakeCurve(profile);
        }

        private static void DrawPreview(Texture2D texture)
        {
            if (texture == null) return;
            Rect rect = GUILayoutUtility.GetRect(0f, 22f, GUILayout.ExpandWidth(true));
            if (!texture.isReadable)
            {
                EditorGUI.DrawPreviewTexture(rect, texture, null, ScaleMode.StretchToFill);
                return;
            }
            int columns = Mathf.Min(texture.width, Mathf.CeilToInt(rect.width));
            for (int i = 0; i < columns; i++)
            {
                float value = texture.GetPixel(Mathf.RoundToInt(i * (texture.width - 1f) / Mathf.Max(1, columns - 1)), 0).r;
                EditorGUI.DrawRect(new Rect(rect.x + i * rect.width / columns, rect.y, rect.width / columns + 1f, rect.height), new Color(value, value, value, 1f));
            }
        }
    }
}
