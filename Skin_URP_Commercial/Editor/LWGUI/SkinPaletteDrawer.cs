using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.SkinURP.Editor
{
    // This texture has two independent lookup axes; it is not a one-dimensional Ramp.
    public sealed class SkinPaletteDrawer : LWGUI.SubDrawer
    {
        private const string CustomProperty = "_ShadowPaletteCustom";
        private const float PreviewHeight = 48f;
        private const float Spacing = 3f;
        private static readonly GUIContent PresetsLabel = new GUIContent("Presets", "Choose one of the nine fixed skin palettes.");
        private static readonly GUIContent NoneLabel = new GUIContent("None", "Use the custom fallback with no palette texture.");
        private static readonly GUIContent PreviewLabel = new GUIContent("", "X: shadow grade. Y: cool/warm palette weight. The original 16-bit texture and encoding remain unchanged.");
        private static Texture2D[] palettes;

        public SkinPaletteDrawer(string group) : base(group) { }

        public override bool IsMatchPropType(ShaderPropertyType propType) => propType == ShaderPropertyType.Texture;

        protected override float GetVisibleHeight(MaterialProperty prop) => EditorGUIUtility.singleLineHeight * 2f + PreviewHeight + Spacing * 2f;

        public override void BuildStaticMetaData(Shader shader, MaterialProperty prop, MaterialProperty[] properties, LWGUI.PropertyStaticData data)
        {
            base.BuildStaticMetaData(shader, prop, properties, data);
            data.AddExtraProperty(CustomProperty);
        }

        public override void DrawProp(Rect position, MaterialProperty prop, GUIContent label, MaterialEditor editor)
        {
            bool previousMixed = EditorGUI.showMixedValue;
            try
            {
                Rect field = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
                EditorGUI.showMixedValue = prop.hasMixedValue;
                EditorGUI.BeginChangeCheck();
                var next = (Texture2D)EditorGUI.ObjectField(field, label, prop.textureValue, typeof(Texture2D), false);
                if (EditorGUI.EndChangeCheck()) ApplySelection(prop, editor, next, IsPreset(next));

                Rect preview = new Rect(position.x, field.yMax + Spacing, position.width, PreviewHeight);
                EditorGUI.DrawRect(preview, new Color(.12f, .12f, .12f));
                if (prop.textureValue != null && !prop.hasMixedValue)
                    EditorGUI.DrawPreviewTexture(preview, prop.textureValue, null, ScaleMode.ScaleToFit);
                else
                    GUI.Label(preview, LWGUI.Localization.Translate(prop.hasMixedValue ? "Mixed palettes" : "No palette"), EditorStyles.centeredGreyMiniLabel);
                GUI.Label(preview, LWGUI.Localization.Content(PreviewLabel));

                Rect buttons = new Rect(position.x, preview.yMax + Spacing, position.width, EditorGUIUtility.singleLineHeight);
                Rect presetButton = new Rect(buttons.x, buttons.y, Mathf.Max(0f, buttons.width - 58f), buttons.height);
                bool changed = GUI.changed;
                if (GUI.Button(presetButton, LWGUI.Localization.Content(PresetsLabel), EditorStyles.miniButtonLeft))
                    LWGUI.RampSelectorWindow.ShowWindow(prop, LoadPalettes(), (property, texture, index) => ApplySelection(property, editor, texture, true));
                GUI.changed = changed;
                Rect noneButton = new Rect(presetButton.xMax, buttons.y, 58f, buttons.height);
                if (GUI.Button(noneButton, LWGUI.Localization.Content(NoneLabel), EditorStyles.miniButtonRight)) ApplySelection(prop, editor, null, false);
            }
            finally
            {
                EditorGUI.showMixedValue = previousMixed;
            }
        }

        private static Texture2D[] LoadPalettes()
        {
            if (palettes == null || palettes.Length != SkinLutAssets.PaletteNames.Length)
                palettes = new Texture2D[SkinLutAssets.PaletteNames.Length];
            for (int i = 0; i < palettes.Length; ++i)
                if (palettes[i] == null) palettes[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(SkinLutAssets.PalettePath(i));
            return palettes;
        }

        private static bool IsPreset(Texture2D texture)
        {
            if (texture == null) return false;
            foreach (Texture2D palette in LoadPalettes())
                if (palette == texture) return true;
            return false;
        }

        private void ApplySelection(MaterialProperty prop, MaterialEditor editor, Texture2D texture, bool preset)
        {
            if (prop == null || editor == null) return;
            if (prop.targets.Length != editor.targets.Length) return;
            for (int i = 0; i < prop.targets.Length; ++i)
                if (prop.targets[i] != editor.targets[i]) return;
            MaterialProperty custom = null;
            // Drawer instances are shared by MaterialEditor windows; use this selection's properties.
            foreach (MaterialProperty candidate in MaterialEditor.GetMaterialProperties(editor.targets))
                if (candidate.name == CustomProperty) { custom = candidate; break; }
            editor.RegisterPropertyChangeUndo("Change Skin Shadow Palette");
            prop.textureValue = texture;
            if (custom != null) custom.floatValue = preset ? 0f : 1f;
            foreach (Object target in editor.targets) SkinMaterialUtility.ValidateMaterial(target as Material);
            LWGUI.LWGUI.OnValidate(editor.targets);
            GUI.changed = true;
        }
    }
}
