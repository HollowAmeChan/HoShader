using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LWGUI
{
    /// <summary>Display a physical quantity in convenient units without changing its saved ABI.</summary>
    public sealed class ScaledRangeDrawer : SubDrawer
    {
        private readonly float scale, minimum, maximum;
        public ScaledRangeDrawer(string group, float scale, string minimum, float maximum)
            : this(group, scale, -float.Parse(minimum.Replace("Neg", ""), System.Globalization.CultureInfo.InvariantCulture), maximum) { }
        public ScaledRangeDrawer(string group, float scale, float minimum, float maximum) : base(group)
        {
            this.scale = Mathf.Max(scale, 0.000001f);
            this.minimum = minimum;
            this.maximum = maximum;
        }
        public override bool IsMatchPropType(ShaderPropertyType type)
            => type == ShaderPropertyType.Float || type == ShaderPropertyType.Range;
        public override void DrawProp(Rect position, MaterialProperty prop, GUIContent label, MaterialEditor editor)
        {
            // The shader label describes stored units for the native fallback Inspector.
            label = new GUIContent(Localization.Translate(prop.displayName.Replace("(m)", "(mm)")), label.tooltip);
            EditorGUI.BeginChangeCheck();
            float value = EditorGUI.Slider(position, label, prop.floatValue * scale, minimum, maximum);
            if (EditorGUI.EndChangeCheck()) prop.floatValue = value / scale;
        }
    }
}
