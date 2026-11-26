using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LWGUI
{
    /// <summary>Screen pixels or local millimetres, retaining legacy object-width storage.</summary>
    public sealed class OutlineWidthDrawer : SubDrawer
    {
        private readonly string mode;
        public OutlineWidthDrawer(string group, string mode) : base(group) { this.mode = mode; }
        public override bool IsMatchPropType(ShaderPropertyType type)
            => type == ShaderPropertyType.Float || type == ShaderPropertyType.Range;
        public override void DrawProp(Rect rect, MaterialProperty prop, GUIContent label, MaterialEditor editor)
        {
            var modeProperty = MaterialEditor.GetMaterialProperty(prop.targets, mode);
            bool objectUnits = modeProperty.floatValue > 0.5f;
            float scale = objectUnits ? 10f : 1f; // Saved object unit = 0.01 local metres.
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
