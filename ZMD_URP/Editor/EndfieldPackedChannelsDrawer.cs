using System;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMDURP.Editor
{
    // Package-owned native drawer: independent semantic channels, original Vector storage.
    public sealed class EndfieldPackedChannelsDrawer : MaterialPropertyDrawer
    {
        private const string LanguagePreferenceKey = "HoShader.GUI.Language.English";
        private readonly string[] names;
        private readonly Vector2[] ranges;
        public EndfieldPackedChannelsDrawer(string a,object a0,object a1,string b,object b0,object b1)
            : this(new[]{a,b},new[]{Bounds(a0,a1),Bounds(b0,b1)}) { }
        public EndfieldPackedChannelsDrawer(string a,object a0,object a1,string b,object b0,object b1,string c,object c0,object c1)
            : this(new[]{a,b,c},new[]{Bounds(a0,a1),Bounds(b0,b1),Bounds(c0,c1)}) { }
        public EndfieldPackedChannelsDrawer(string a,object a0,object a1,string b,object b0,object b1,string c,object c0,object c1,string d,object d0,object d1)
            : this(new[]{a,b,c,d},new[]{Bounds(a0,a1),Bounds(b0,b1),Bounds(c0,c1),Bounds(d0,d1)}) { }
        private static Vector2 Bounds(object lower,object upper) => new Vector2(Bound(lower),Bound(upper));
        private static float Bound(object value)
        {
            // ShaderLab attribute arguments reject literal minus signs.
            if(value is string text && text.StartsWith("Neg",StringComparison.Ordinal))
                return -float.Parse(text.Substring(3).Replace('_','.'),CultureInfo.InvariantCulture);
            return Convert.ToSingle(value,CultureInfo.InvariantCulture);
        }
        private EndfieldPackedChannelsDrawer(string[] labels, Vector2[] bounds)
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
                case "Main U Speed": return "主图 U 速度";
                case "Main V Speed": return "主图 V 速度";
                case "Blend U Speed": return "混合图 U 速度";
                case "Blend V Speed": return "混合图 V 速度";
                case "U Speed": return "U 速度";
                case "V Speed": return "V 速度";
                case "Particle U": return "粒子 U 偏移";
                case "Particle V": return "粒子 V 偏移";
                case "Primary UV Weight": return "主 UV 权重";
                case "Secondary UV Weight": return "次 UV 权重";
                case "Direction X": return "X 方向";
                case "Direction Y": return "Y 方向";
                case "Direction Z": return "Z 方向";
                case "Particle Intensity": return "粒子强度";
                case "Cloth Effect Main XY / Blend ZW Velocity": return "服装特效 UV 速度";
                case "Main UV Speed": return "主图 UV 速度";
                case "Offset UV Speed": return "扰动 UV 速度";
                case "Offset Direction / Particle Intensity": return "扰动方向与粒子强度";
                case "UV Speed XY / Particle Phase ZW": return "UV 速度与粒子偏移";
                case "Blend UV Speed XY / Particle Phase ZW": return "混合图 UV 速度与粒子偏移";
                case "Main UV Weights": return "主图 UV 权重";
                case "Sample 0 UV Speed": return "采样图 0 UV 速度";
                case "Sample 1 UV Speed": return "采样图 1 UV 速度";
                case "Sample 2 UV Speed": return "采样图 2 UV 速度";
                case "Sample 3 UV Speed": return "采样图 3 UV 速度";
                case "Sample 0 UV Weights": return "采样图 0 UV 权重";
                case "Sample 1 UV Weights": return "采样图 1 UV 权重";
                case "Sample 2 UV Weights": return "采样图 2 UV 权重";
                case "Sample 3 UV Weights": return "采样图 3 UV 权重";
                default: return source;
            }
        }
        public override float GetPropertyHeight(MaterialProperty property, string label, MaterialEditor editor)
            => (names.Length + 1) * EditorGUIUtility.singleLineHeight + names.Length * EditorGUIUtility.standardVerticalSpacing;
        public override void OnGUI(Rect position, MaterialProperty property, GUIContent label, MaterialEditor editor)
        {
            bool english = EditorPrefs.GetBool(LanguagePreferenceKey, false);
            if (property.propertyType != UnityEngine.Rendering.ShaderPropertyType.Vector)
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
