using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    // Legacy standalone profiles remain inspectable for migration; new curves live inside .mat files.
    [CustomEditor(typeof(SkinShadowCurve))]
    public sealed class SkinShadowCurveEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("gradient"), new GUIContent(HoShaderSkinLanguage.Get("curve.label")));
            if (serializedObject.ApplyModifiedProperties()) SkinLutAssets.BakeCurve((SkinShadowCurve)target);
        }

        internal static void DrawInMaterial(MaterialEditor editor)
        {
            var materials = editor.targets.OfType<Material>().ToArray();
            var profiles = materials.Select(SkinLutAssets.FindMaterialCurve).ToArray();
            var first = profiles.FirstOrDefault(p => p != null);
            if (first == null) return;
            var authored = first.Gradient;
            bool mixed = profiles.Any(p => p == null || !SameGradient(authored, p.Gradient));
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            var working = new Gradient { mode = authored.mode };
            working.SetKeys(authored.colorKeys, authored.alphaKeys);
            var next = EditorGUILayout.GradientField(HoShaderSkinLanguage.Get("curve.label"), working);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObjects(profiles.Where(p => p != null).Cast<Object>().ToArray(), "Edit Skin Shadow Gradient");
                foreach (var profile in profiles)
                {
                    if (profile == null) continue;
                    var copy = new Gradient { mode = next.mode };
                    copy.SetKeys(next.colorKeys, next.alphaKeys);
                    profile.Gradient = copy;
                    SkinLutAssets.BakeCurve(profile);
                }
            }
            EditorGUI.showMixedValue = false;
        }

        private static bool SameGradient(Gradient a, Gradient b)
        {
            return b != null && a.mode == b.mode && a.colorKeys.SequenceEqual(b.colorKeys) && a.alphaKeys.SequenceEqual(b.alphaKeys);
        }
    }
}
