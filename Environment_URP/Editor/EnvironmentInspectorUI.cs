using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.EnvironmentURP.Editor
{
    internal static class EnvironmentInspectorUI
    {
        private const string LanguagePreference = "HoShader.GUI.Language.English";
        private const string StatePrefix = "HoShader.EnvironmentURP.GUI.";

        internal static readonly Color MaterialAccent = new Color(.24f, .54f, .88f);
        internal static readonly Color LightingAccent = new Color(.86f, .54f, .20f);
        internal static readonly Color RenderingAccent = new Color(.55f, .58f, .62f);

        private static GUIStyle headerStyle;
        private static GUIStyle panelStyle;
        private static Texture transformIcon;

        internal static bool IsEnglish => EditorPrefs.GetBool(LanguagePreference, false);

        internal static string Text(string chinese, string english) => IsEnglish ? english : chinese;

        internal static void DrawHeader(MaterialEditor editor, string chinese, string english)
        {
            EditorGUILayout.Space(2);
            Rect header = GUILayoutUtility.GetRect(0, 32, GUILayout.ExpandWidth(true));
            DrawBar(header, MaterialAccent, new Color(.12f, .14f, .17f), new Color(.86f, .88f, .90f));
            headerStyle ??= new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            Rect englishButton = new Rect(header.xMax - 35, header.y + 4, 28, header.height - 8);
            Rect chineseButton = new Rect(englishButton.x - 30, englishButton.y, 28, englishButton.height);
            Rect title = new Rect(header.x + 13, header.y, Mathf.Max(0, chineseButton.x - header.x - 18), header.height);
            GUI.Label(title, Text(chinese, english), headerStyle);

            bool useEnglish = IsEnglish;
            bool materialChanged = GUI.changed;
            bool chineseSelected = GUI.Toggle(chineseButton, !useEnglish, "中", EditorStyles.toolbarButton);
            bool englishSelected = GUI.Toggle(englishButton, useEnglish, "EN", EditorStyles.toolbarButton);
            GUI.changed = materialChanged;
            if (useEnglish ? chineseSelected : englishSelected)
            {
                EditorPrefs.SetBool(LanguagePreference, !useEnglish);
                editor.Repaint();
            }
        }

        internal static void DrawPanel(MaterialEditor editor, string id, string chinese, string english, Color accent,
            Action content, bool expandedByDefault = false)
        {
            string stateKey = StateKey(editor, "section", id);
            bool expanded = SessionState.GetBool(stateKey, expandedByDefault);
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                Rect header = GUILayoutUtility.GetRect(0, 28, GUILayout.ExpandWidth(true));
                DrawBar(header, accent, new Color(.17f, .18f, .20f), new Color(.82f, .83f, .85f));
                header.xMin += 10;
                panelStyle ??= new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };

                bool materialChanged = GUI.changed;
                bool next = EditorGUI.Foldout(header, expanded, Text(chinese, english), true, panelStyle);
                GUI.changed = materialChanged;
                if (next != expanded)
                    SessionState.SetBool(stateKey, next);
                if (!next)
                    return;

                EditorGUILayout.Space(5);
                content();
                EditorGUILayout.Space(2);
            }
        }

        internal static void DrawTexture(MaterialEditor editor, MaterialProperty texture, GUIContent label,
            MaterialProperty extra = null, bool textureTransform = false, bool readOnly = false)
        {
            bool showControl = textureTransform && (texture.propertyFlags & ShaderPropertyFlags.NoScaleOffset) == 0;
            string stateKey = showControl ? StateKey(editor, "texture", texture.name) : null;
            bool expanded = showControl && SessionState.GetBool(stateKey, false);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(readOnly))
                    editor.TexturePropertySingleLine(label, texture, extra);
                if (showControl)
                {
                    transformIcon ??= EditorGUIUtility.IconContent("RectTool").image;
                    var button = new GUIContent(transformIcon == null ? "T" : string.Empty, transformIcon,
                        expanded ? Text("隐藏平铺与偏移", "Hide Tiling & Offset") : Text("显示平铺与偏移", "Show Tiling & Offset"));
                    bool materialChanged = GUI.changed;
                    bool next = GUILayout.Toggle(expanded, button, EditorStyles.toolbarButton, GUILayout.Width(22),
                        GUILayout.Height(EditorGUIUtility.singleLineHeight));
                    GUI.changed = materialChanged;
                    if (next != expanded)
                    {
                        expanded = next;
                        SessionState.SetBool(stateKey, expanded);
                    }
                }
            }
            if (expanded)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                using (new EditorGUI.DisabledScope(readOnly))
                    editor.TextureScaleOffsetProperty(texture);
            }
        }

        private static string StateKey(MaterialEditor editor, string control, string id)
        {
            var material = (Material)editor.target;
            return StatePrefix + material.shader.name + "." + control + "." + id;
        }

        private static void DrawBar(Rect rect, Color accent, Color dark, Color light)
        {
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? dark : light);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4, rect.height), accent);
        }
    }
}
