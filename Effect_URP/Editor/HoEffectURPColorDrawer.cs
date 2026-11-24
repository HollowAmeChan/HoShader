using System;
using UnityEditor;
using UnityEngine;

namespace HoShader.EffectURP.Editor
{
    /// <summary>
    /// Inline RGB Hex entry for standalone colours and texture/colour rows.
    /// HDR normalization follows lilHDRDrawer (lilToon, MIT); see ThirdPartyNotices.md.
    /// </summary>
    public sealed class HoEffectURPColorDrawer : MaterialPropertyDrawer
    {
        private const float HexWidth = 64f;
        private const float MinimumHexWidth = 44f;
        private const float SwatchWidth = 28f;
        private const float Spacing = 4f;

        public override float GetPropertyHeight(MaterialProperty property, string label, MaterialEditor editor)
        {
            return EditorGUIUtility.singleLineHeight;
        }

        public override void OnGUI(Rect position, MaterialProperty property, string label, MaterialEditor editor)
        {
            int previousIndent = EditorGUI.indentLevel;
            bool previousMixed = EditorGUI.showMixedValue;
            try
            {
                float inputWidth = string.IsNullOrEmpty(label)
                    ? position.width
                    : position.width - EditorGUIUtility.labelWidth;
                float hexWidth = Mathf.Min(HexWidth, Mathf.Max(0f, inputWidth - SwatchWidth - Spacing));
                bool showHex = hexWidth >= MinimumHexWidth;
                Rect swatch = position;
                if (showHex) swatch.width -= hexWidth + Spacing;

                bool hdr = (property.propertyFlags & UnityEngine.Rendering.ShaderPropertyFlags.HDR) != 0;
                EditorGUI.showMixedValue = property.hasMixedValue;
                EditorGUI.BeginChangeCheck();
                Color color = EditorGUI.ColorField(swatch,
                    new GUIContent(label, EffectShaderLanguage.GetPropertyTooltip(property.name)),
                    property.colorValue, true, true, hdr);
                if (EditorGUI.EndChangeCheck())
                {
                    editor.RegisterPropertyChangeUndo(property.displayName);
                    property.colorValue = color;
                }
                if (!showHex) return;

                Rect hexRect = new Rect(position.xMax - hexWidth, position.y, hexWidth, position.height);
                EditorGUI.indentLevel = 0;
                EditorGUI.showMixedValue = property.hasMixedValue;
                EditorGUI.BeginChangeCheck();
                string hex = EditorGUI.DelayedTextField(hexRect, GUIContent.none, ToHex(property.colorValue));
                if (EditorGUI.EndChangeCheck() && ApplyHex(property, hex, editor))
                {
                    GUI.changed = true;
                    editor.PropertiesChanged();
                }
                GUI.Label(hexRect, new GUIContent(string.Empty, EffectShaderLanguage.Get("tooltip.colorHex")));
            }
            finally
            {
                EditorGUI.indentLevel = previousIndent;
                EditorGUI.showMixedValue = previousMixed;
            }
        }

        internal static string ToHex(Color color)
        {
            float intensity = Mathf.Max(1f, color.maxColorComponent);
            return ColorUtility.ToHtmlStringRGB(new Color(
                color.r / intensity, color.g / intensity, color.b / intensity, 1f));
        }

        internal static bool ApplyHex(MaterialProperty property, string text, MaterialEditor editor)
        {
            if (property.propertyType != UnityEngine.Rendering.ShaderPropertyType.Color || string.IsNullOrWhiteSpace(text)) return false;
            string hex = text.Trim();
            if (hex.StartsWith("#", StringComparison.Ordinal)) hex = hex.Substring(1);
            if (hex.Length != 3 && hex.Length != 6) return false;
            Color rgb;
            if (!ColorUtility.TryParseHtmlString("#" + hex, out rgb)) return false;

            editor.RegisterPropertyChangeUndo(property.displayName + " Hex");
            // Apply RGB only, preserving each selected material's own alpha and HDR scale.
            foreach (UnityEngine.Object target in property.targets)
            {
                Material material = target as Material;
                if (material == null || !material.HasProperty(property.name)) continue;
                Color current = material.GetColor(property.name);
                float intensity = Mathf.Max(1f, current.maxColorComponent);
                material.SetColor(property.name, new Color(
                    rgb.r * intensity, rgb.g * intensity, rgb.b * intensity, current.a));
                EditorUtility.SetDirty(material);
            }
            return true;
        }
    }
}
