using System;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LWGUI
{
    // Independent scalar controls backed by one existing Vector property.
    // Each label/min/max triple adds a slider. Its range is an editing aid; numeric input
    // remains unrestricted, and drawing never normalises existing material data.
    [LwguiDrawerCategory("Vector")]
    public sealed class PackedVectorDrawer : SubDrawer
    {
        private readonly Channel[] channels;
        private readonly struct Channel
        {
            public readonly string name;
            public readonly float min, max;
            public readonly bool slider;
            public Channel(string label, object lower, object upper)
            {
                name = label == "_" ? "_" : label.Replace('_', ' ');
                min = Limit(lower); max = Limit(upper); slider = max > min;
                if (!Finite(min) || !Finite(max) || max < min)
                    throw new ArgumentException("PackedVector slider limits must be finite and ordered; equal limits use a numeric field only.");
            }
        }

        public PackedVectorDrawer(string group, string x, object xmin, object xmax)
            : this(group, new[] { new Channel(x, xmin, xmax) }) { }
        public PackedVectorDrawer(string group, string x, object xmin, object xmax, string y, object ymin, object ymax)
            : this(group, new[] { new Channel(x, xmin, xmax), new Channel(y, ymin, ymax) }) { }
        public PackedVectorDrawer(string group, string x, object xmin, object xmax, string y, object ymin, object ymax, string z, object zmin, object zmax)
            : this(group, new[] { new Channel(x, xmin, xmax), new Channel(y, ymin, ymax), new Channel(z, zmin, zmax) }) { }
        public PackedVectorDrawer(string group, string x, object xmin, object xmax, string y, object ymin, object ymax, string z, object zmin, object zmax, string w, object wmin, object wmax)
            : this(group, new[] { new Channel(x, xmin, xmax), new Channel(y, ymin, ymax), new Channel(z, zmin, zmax), new Channel(w, wmin, wmax) }) { }
        private PackedVectorDrawer(string group, Channel[] definitions) : base(group)
        {
            if (definitions.All(channel => channel.name == "_" || string.IsNullOrEmpty(channel.name)))
                throw new ArgumentException("PackedVector needs at least one visible channel.");
            channels = definitions;
        }
        public override bool IsMatchPropType(ShaderPropertyType type) => type == ShaderPropertyType.Vector;
        protected override float GetVisibleHeight(MaterialProperty prop) =>
            channels.Count(c => !string.IsNullOrEmpty(c.name) && c.name != "_")
            * (EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing) - EditorGUIUtility.standardVerticalSpacing;

        internal static float ReadChannel(MaterialProperty prop, int component, out bool mixed)
        {
            var materials = prop.targets.OfType<Material>().Where(m => m && m.HasProperty(prop.name)).ToArray();
            float value = materials.Length == 0 ? prop.vectorValue[component] : materials[0].GetVector(prop.name)[component];
            mixed = materials.Skip(1).Any(m => !m.GetVector(prop.name)[component].Equals(value));
            return value;
        }

        internal static bool WriteChannel(MaterialProperty prop, int component, float value, MaterialEditor editor = null)
        {
            if (component < 0 || component > 3 || !Finite(value)) return false;
            var changed = prop.targets.OfType<Material>().Where(m => m && m.HasProperty(prop.name)
                && !m.GetVector(prop.name)[component].Equals(value)).ToArray();
            if (changed.Length == 0) return false;
            Undo.RecordObjects(changed, "Edit " + prop.displayName);
            foreach (var material in changed)
            {
                var vector = material.GetVector(prop.name);
                vector[component] = value;
                material.SetVector(prop.name, vector);
                EditorUtility.SetDirty(material);
            }
            editor?.PropertiesChanged();
            return true;
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static float Limit(object value)
        {
            // ShaderLab attribute arguments reject unary minus. Neg1 / Neg0_5
            // are identifier spellings of negative limits; ordinary numbers stay numeric.
            if (value is string token && token.StartsWith("Neg", StringComparison.Ordinal))
                return -float.Parse(token.Substring(3).Replace('_', '.'), CultureInfo.InvariantCulture);
            return Convert.ToSingle(value, CultureInfo.InvariantCulture);
        }

        public override void DrawProp(Rect position, MaterialProperty prop, GUIContent label, MaterialEditor editor)
        {
            bool previousMixed = EditorGUI.showMixedValue;
            try
            {
                int visible = 0;
                for (int component = 0; component < channels.Length; ++component)
                {
                    var channel = channels[component];
                    if (string.IsNullOrEmpty(channel.name) || channel.name == "_") continue;
                    var row = new Rect(position.x, position.y + visible++ * (EditorGUIUtility.singleLineHeight
                        + EditorGUIUtility.standardVerticalSpacing), position.width, EditorGUIUtility.singleLineHeight);
                    string tooltip = label.text + (string.IsNullOrEmpty(label.tooltip) ? "" : "\n" + label.tooltip);
                    if (channel.slider) tooltip += "\n" + Localization.Translate("Slider") + " " + channel.min.ToString(CultureInfo.InvariantCulture)
                        + " " + Localization.Translate("to") + " " + channel.max.ToString(CultureInfo.InvariantCulture) + "; " + Localization.Translate("numeric input may exceed this range.");
                    EditorGUI.PrefixLabel(row, new GUIContent(Localization.Translate(channel.name), tooltip));
                    var input = MaterialEditor.GetRectAfterLabelWidth(row);
                    float value = ReadChannel(prop, component, out bool mixed);
                    EditorGUI.showMixedValue = mixed;
                    if (channel.slider && input.width > EditorGUIUtility.fieldWidth + 40)
                    {
                        var slider = input;
                        slider.width -= EditorGUIUtility.fieldWidth + 6;
                        EditorGUI.BeginChangeCheck();
                        float next = GUI.HorizontalSlider(slider, value, channel.min, channel.max);
                        if (Helper.EndChangeCheck(metaDatas, prop)) { WriteChannel(prop, component, next, editor); value = next; }
                        input.xMin = slider.xMax + 6;
                    }
                    GUI.SetNextControlName("PackedVector/" + prop.name + "/" + component);
                    EditorGUI.BeginChangeCheck();
                    float number = EditorGUI.FloatField(input, value);
                    if (Helper.EndChangeCheck(metaDatas, prop)) WriteChannel(prop, component, number, editor);
                }
            }
            finally { EditorGUI.showMixedValue = previousMixed; }
        }
    }
}
