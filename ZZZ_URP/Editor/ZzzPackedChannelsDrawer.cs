using System;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZZZURP.Editor
{
    // Package-owned native drawer: independent semantic channels, original Vector storage.
    public sealed class ZzzPackedChannelsDrawer : MaterialPropertyDrawer
    {
        private const string LanguagePreferenceKey = "HoShader.GUI.Language.English";
        private readonly string[] names;
        private readonly Vector2[] ranges;
        public ZzzPackedChannelsDrawer(string a,object a0,object a1,string b,object b0,object b1)
            : this(new[]{a,b},new[]{Bounds(a0,a1),Bounds(b0,b1)}) { }
        public ZzzPackedChannelsDrawer(string a,object a0,object a1,string b,object b0,object b1,string c,object c0,object c1)
            : this(new[]{a,b,c},new[]{Bounds(a0,a1),Bounds(b0,b1),Bounds(c0,c1)}) { }
        public ZzzPackedChannelsDrawer(string a,object a0,object a1,string b,object b0,object b1,string c,object c0,object c1,string d,object d0,object d1)
            : this(new[]{a,b,c,d},new[]{Bounds(a0,a1),Bounds(b0,b1),Bounds(c0,c1),Bounds(d0,d1)}) { }
        private static Vector2 Bounds(object lower,object upper) => new Vector2(Bound(lower),Bound(upper));
        private static float Bound(object value)
        {
            // ShaderLab attribute arguments reject literal minus signs.
            if(value is string text && text.StartsWith("Neg",StringComparison.Ordinal))
                return -float.Parse(text.Substring(3).Replace('_','.'),CultureInfo.InvariantCulture);
            return Convert.ToSingle(value,CultureInfo.InvariantCulture);
        }
        private ZzzPackedChannelsDrawer(string[] labels, Vector2[] bounds)
        {
            names = labels.Select(value => value.Replace('_',' ')).ToArray();
            ranges = bounds;
            for (int i = 0; i < names.Length; ++i)
            {
                if (ranges[i].y <= ranges[i].x) throw new ArgumentException("Slider maximum must exceed minimum.");
            }
        }
        // Only presentation follows the shared Ho editor preference; Vector storage stays unchanged.
        internal static string Localize(string source, bool english)
        {
            if (english) return source;
            switch (source)
            {
                case "Saturation": return "饱和度";
                case "Contrast": return "对比度";
                case "Native Decolorization Contrast": return "原生去色与对比度";
                default: return source;
            }
        }
        public override float GetPropertyHeight(MaterialProperty property, string label, MaterialEditor editor)
            => (names.Length + 1) * EditorGUIUtility.singleLineHeight + names.Length * EditorGUIUtility.standardVerticalSpacing;
        public override void OnGUI(Rect position, MaterialProperty property, GUIContent label, MaterialEditor editor)
        {
            bool english = EditorPrefs.GetBool(LanguagePreferenceKey, false);
            if (property.type != MaterialProperty.PropType.Vector)
            {
                EditorGUI.LabelField(position, Localize(label.text, english), english ? "Expected Vector" : "需要 Vector 属性");
                return;
            }
            var row = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(row, new GUIContent(Localize(label.text, english), label.tooltip));
            bool originalMixed = EditorGUI.showMixedValue;
            try
            {
                for (int channel = 0; channel < names.Length; ++channel)
                {
                    row.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
                    float current = property.vectorValue[channel];
                    EditorGUI.showMixedValue = ChannelIsMixed(property, channel);
                    var content = new GUIContent(Localize(names[channel], english), english
                        ? "The slider covers a suggested range. The numeric field preserves unrestricted values."
                        : "滑条显示建议范围；数值输入不受此范围限制。");
                    Rect field = EditorGUI.PrefixLabel(row, content);
                    float numberWidth = Mathf.Min(72, field.width * .35f);
                    var slider = new Rect(field.x, field.y, Mathf.Max(0, field.width - numberWidth - 6), field.height);
                    var number = new Rect(field.xMax - numberWidth, field.y, numberWidth, field.height);
                    EditorGUI.BeginChangeCheck();
                    float knob = GUI.HorizontalSlider(slider, Mathf.Clamp(current, ranges[channel].x, ranges[channel].y), ranges[channel].x, ranges[channel].y);
                    bool sliderChanged = EditorGUI.EndChangeCheck();
                    GUI.SetNextControlName("NativePacked/" + property.name + "/" + channel);
                    EditorGUI.BeginChangeCheck();
                    float entered = EditorGUI.FloatField(number, current);
                    bool numberChanged = EditorGUI.EndChangeCheck();
                    if (sliderChanged || numberChanged)
                    {
                        ApplyChannel(property, channel, numberChanged ? entered : knob);
                        editor.PropertiesChanged();
                    }
                }
            }
            finally { EditorGUI.showMixedValue = originalMixed; }
        }
        public static bool ChannelIsMixed(MaterialProperty property, int channel)
        {
            var targets = property.targets.OfType<Material>().ToArray();
            if (targets.Length < 2) return false;
            float first = targets[0].GetVector(property.name)[channel];
            return targets.Skip(1).Any(material => !material.GetVector(property.name)[channel].Equals(first));
        }
        public static void ApplyChannel(MaterialProperty property, int channel, float value)
        {
            if (channel < 0 || channel > 3) throw new ArgumentOutOfRangeException(nameof(channel));
            if (float.IsNaN(value) || float.IsInfinity(value)) return;
            var changed = property.targets.OfType<Material>().Where(material => material && material.HasProperty(property.name)
                && !material.GetVector(property.name)[channel].Equals(value)).ToArray();
            if (changed.Length == 0) return;
            Undo.RecordObjects(changed, "Edit " + property.displayName);
            foreach (Material material in changed)
            {
                Vector4 vector = material.GetVector(property.name);
                vector[channel] = value;
                material.SetVector(property.name, vector);
                EditorUtility.SetDirty(material);
            }
        }
    }
}
