using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LWGUI
{
    /// <summary>Screen pixels or stored local millimetres.</summary>
    public sealed class OutlineWidthDrawer : SubDrawer
    {
        private readonly string mode;
        private readonly float localDisplayScale;
        public OutlineWidthDrawer(string group, string mode) : this(group, mode, 10f) { }
        public OutlineWidthDrawer(string group, string mode, float localDisplayScale) : base(group)
        { this.mode = mode; this.localDisplayScale = Mathf.Max(localDisplayScale, .000001f); }
        public override bool IsMatchPropType(ShaderPropertyType type)
            => type == ShaderPropertyType.Float || type == ShaderPropertyType.Range;
        public override void DrawProp(Rect rect, MaterialProperty prop, GUIContent label, MaterialEditor editor)
        {
            var modeProperty = MaterialEditor.GetMaterialProperty(prop.targets, mode);
            bool objectUnits = modeProperty.floatValue > 0.5f;
            float scale = objectUnits ? localDisplayScale : 1f;
            var content = new GUIContent(Localization.Translate(objectUnits ? "Width (local mm)" : "Width (px)"), label.tooltip);
            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.DisabledScope(modeProperty.hasMixedValue))
            {
                float value = EditorGUI.Slider(rect, content, prop.floatValue * scale, 0f, objectUnits ? 10f : 8f);
                if (EditorGUI.EndChangeCheck()) prop.floatValue = value / scale;
            }
        }
    }
}
