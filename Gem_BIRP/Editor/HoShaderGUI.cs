using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HoShader.Editor
{
    /// <summary>
    /// HoShader 材质面板的公共绘制基础。具体 ShaderGUI 只负责声明分组和属性顺序。
    /// </summary>
    public abstract class HoShaderGUI : ShaderGUI
    {
        private readonly Dictionary<string, MaterialProperty> propertyMap =
            new Dictionary<string, MaterialProperty>();

        private MaterialEditor materialEditor;
        private GUIStyle sectionTitleStyle;
        private GUIStyle sectionSummaryStyle;
        private bool previousWideMode;
        private int previousIndentLevel;

        protected MaterialEditor MaterialEditor
        {
            get { return materialEditor; }
        }

        private GUIStyle SectionTitleStyle
        {
            get
            {
                if (sectionTitleStyle == null)
                {
                    sectionTitleStyle = new GUIStyle(EditorStyles.boldLabel)
                    {
                        alignment = TextAnchor.MiddleLeft,
                        clipping = TextClipping.Clip
                    };
                }

                sectionTitleStyle.normal.textColor = EditorGUIUtility.isProSkin
                    ? Color.white
                    : new Color(0.12f, 0.12f, 0.12f);
                return sectionTitleStyle;
            }
        }

        private GUIStyle SectionSummaryStyle
        {
            get
            {
                if (sectionSummaryStyle == null)
                {
                    sectionSummaryStyle = new GUIStyle(EditorStyles.miniLabel)
                    {
                        alignment = TextAnchor.MiddleRight,
                        clipping = TextClipping.Clip
                    };
                }

                sectionSummaryStyle.normal.textColor = EditorGUIUtility.isProSkin
                    ? new Color(0.86f, 0.88f, 0.90f)
                    : new Color(0.22f, 0.22f, 0.22f);
                return sectionSummaryStyle;
            }
        }

        protected void BeginInspector(MaterialEditor editor, MaterialProperty[] properties)
        {
            materialEditor = editor;
            propertyMap.Clear();
            foreach (MaterialProperty property in properties)
            {
                propertyMap[property.name] = property;
            }

            previousWideMode = EditorGUIUtility.wideMode;
            previousIndentLevel = EditorGUI.indentLevel;
            EditorGUIUtility.wideMode = true;
            EditorGUI.indentLevel = 0;
        }

        protected void EndInspector()
        {
            EditorGUIUtility.wideMode = previousWideMode;
            EditorGUI.indentLevel = previousIndentLevel;
            materialEditor = null;
            propertyMap.Clear();
        }

        protected void DrawPanel(string title, string status, Color accent, Action drawContent)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawPanelHeader(title, status, accent);
                GUILayout.Space(5f);
                drawContent();
                GUILayout.Space(2f);
            }
        }

        private void DrawPanelHeader(string title, string status, Color accent)
        {
            Rect rect = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
            Color background = EditorGUIUtility.isProSkin
                ? new Color(0.17f, 0.18f, 0.20f)
                : new Color(0.82f, 0.83f, 0.85f);
            EditorGUI.DrawRect(rect, background);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4f, rect.height), accent);

            Rect titleRect = new Rect(rect.x + 12f, rect.y, rect.width - 24f, rect.height);
            GUI.Label(titleRect, title, SectionTitleStyle);

            if (!string.IsNullOrEmpty(status) && rect.width >= 220f)
            {
                float statusWidth = Mathf.Min(120f, rect.width * 0.34f);
                Rect statusRect = new Rect(
                    rect.xMax - statusWidth - 9f,
                    rect.y,
                    statusWidth,
                    rect.height);
                GUI.Label(statusRect, status, SectionSummaryStyle);
            }
        }

        protected MaterialProperty GetProperty(string name)
        {
            MaterialProperty property;
            return propertyMap.TryGetValue(name, out property) ? property : null;
        }

        protected MaterialProperty DrawProperty(string name)
        {
            MaterialProperty property = GetProperty(name);
            if (property != null)
            {
                materialEditor.ShaderProperty(property, property.displayName);
            }

            return property;
        }

        protected void DrawProperties(params string[] names)
        {
            foreach (string name in names)
            {
                DrawProperty(name);
            }
        }

        protected void DrawTexture(string textureName, string extraPropertyName = null, bool drawScaleOffset = true)
        {
            MaterialProperty texture = GetProperty(textureName);
            if (texture == null)
            {
                return;
            }

            MaterialProperty extra = string.IsNullOrEmpty(extraPropertyName)
                ? null
                : GetProperty(extraPropertyName);
            GUIContent label = new GUIContent(texture.displayName);
            Rect textureRect = extra != null
                ? materialEditor.TexturePropertySingleLine(label, texture, extra)
                : materialEditor.TexturePropertySingleLine(label, texture);

            bool noScaleOffset = (texture.flags & MaterialProperty.PropFlags.NoScaleOffset) != 0;
            if (!drawScaleOffset || noScaleOffset)
            {
                return;
            }

            string key = BuildStateKey("texture." + textureName);
            bool open = SessionState.GetBool(key, false);
            Rect foldoutRect = EditorGUI.IndentedRect(textureRect);
            foldoutRect.width = 16f;
            bool nextOpen = EditorGUI.Foldout(foldoutRect, open, GUIContent.none, true);
            if (nextOpen != open)
            {
                SessionState.SetBool(key, nextOpen);
            }

            if (nextOpen)
            {
                EditorGUI.indentLevel += 2;
                materialEditor.TextureScaleOffsetProperty(texture);
                EditorGUI.indentLevel -= 2;
            }
        }

        protected void DrawVector3(string name)
        {
            MaterialProperty property = GetProperty(name);
            if (property == null)
            {
                return;
            }

            EditorGUI.showMixedValue = property.hasMixedValue;
            Vector4 current = property.vectorValue;
            EditorGUI.BeginChangeCheck();
            Vector3 next = EditorGUILayout.Vector3Field(
                property.displayName,
                new Vector3(current.x, current.y, current.z));
            if (EditorGUI.EndChangeCheck())
            {
                materialEditor.RegisterPropertyChangeUndo(property.displayName);
                property.vectorValue = new Vector4(next.x, next.y, next.z, current.w);
            }

            EditorGUI.showMixedValue = false;
        }

        protected void DrawSection(string key, string label, Action drawContent, bool defaultOpen = false)
        {
            bool ignored;
            DrawSectionInternal(key, label, drawContent, defaultOpen, null, null, out ignored);
        }

        protected bool DrawKeywordSection(
            string key,
            string label,
            string togglePropertyName,
            string keyword,
            Action drawContent,
            bool defaultOpen = false)
        {
            bool enabled;
            DrawSectionInternal(
                key,
                label,
                drawContent,
                defaultOpen,
                togglePropertyName,
                keyword,
                out enabled);
            return enabled;
        }

        protected void DrawStandardMaterialSettings()
        {
            EditorGUILayout.Space(5f);
            materialEditor.RenderQueueField();
            materialEditor.EnableInstancingField();
            materialEditor.DoubleSidedGIField();
        }

        protected void SynchronizeKeyword(string propertyName, string keyword)
        {
            foreach (UnityEngine.Object target in materialEditor.targets)
            {
                Material material = target as Material;
                SetKeywordFromProperty(material, propertyName, keyword);
            }
        }

        protected static void SetKeywordFromProperty(Material material, string propertyName, string keyword)
        {
            if (material == null || !material.HasProperty(propertyName))
            {
                return;
            }

            SetKeyword(material, keyword, material.GetFloat(propertyName) > 0.5f);
        }

        private void DrawSectionInternal(
            string key,
            string label,
            Action drawContent,
            bool defaultOpen,
            string togglePropertyName,
            string keyword,
            out bool enabled)
        {
            MaterialProperty toggleProperty = string.IsNullOrEmpty(togglePropertyName)
                ? null
                : GetProperty(togglePropertyName);
            bool hasToggle = toggleProperty != null && !string.IsNullOrEmpty(keyword);
            bool mixed = hasToggle && toggleProperty.hasMixedValue;
            enabled = !hasToggle || toggleProperty.floatValue > 0.5f;
            string status = hasToggle
                ? (mixed ? "多选" : (enabled ? "已编译" : "未编译"))
                : string.Empty;

            string stateKey = BuildStateKey("section." + key);
            bool open = SessionState.GetBool(stateKey, defaultOpen);
            bool topLevel = EditorGUI.indentLevel == 0;
            EditorGUILayout.Space(topLevel ? 2f : 1f);
            float height = topLevel ? 24f : EditorGUIUtility.singleLineHeight;
            Rect headerRect = EditorGUILayout.GetControlRect(false, height);
            Rect indentedRect = EditorGUI.IndentedRect(headerRect);
            if (topLevel)
            {
                Color background = EditorGUIUtility.isProSkin
                    ? new Color(0.235f, 0.235f, 0.235f)
                    : new Color(0.86f, 0.86f, 0.86f);
                EditorGUI.DrawRect(headerRect, background);
            }

            float x = Mathf.Max(headerRect.x + 4f, indentedRect.xMin);
            Rect foldoutRect = new Rect(x, headerRect.y, 16f, headerRect.height);
            bool nextOpen = EditorGUI.Foldout(foldoutRect, open, GUIContent.none, true);
            x += 18f;

            if (hasToggle)
            {
                Rect toggleRect = new Rect(x, headerRect.y, 16f, headerRect.height);
                EditorGUI.showMixedValue = mixed;
                EditorGUI.BeginChangeCheck();
                bool nextEnabled = EditorGUI.Toggle(toggleRect, new GUIContent(string.Empty, "编译此组分"), enabled);
                if (EditorGUI.EndChangeCheck())
                {
                    materialEditor.RegisterPropertyChangeUndo(label + " 编译开关");
                    toggleProperty.floatValue = nextEnabled ? 1f : 0f;
                    SetKeywordForTargets(keyword, nextEnabled);
                    enabled = nextEnabled;
                    mixed = false;
                }

                EditorGUI.showMixedValue = false;
                x += 20f;
            }

            bool showStatus = !string.IsNullOrEmpty(status) && headerRect.width >= 250f;
            float summaryWidth = showStatus ? Mathf.Min(92f, headerRect.width * 0.32f) : 0f;
            Rect summaryRect = new Rect(
                headerRect.xMax - summaryWidth - 9f,
                headerRect.y,
                summaryWidth,
                headerRect.height);
            Rect titleRect = new Rect(
                x,
                headerRect.y,
                Mathf.Max(0f, (showStatus ? summaryRect.x : headerRect.xMax) - x - 6f),
                headerRect.height);
            GUI.Label(titleRect, label, topLevel ? SectionTitleStyle : EditorStyles.label);
            if (showStatus)
            {
                GUI.Label(summaryRect, status, SectionSummaryStyle);
            }

            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.MouseDown
                && headerRect.Contains(currentEvent.mousePosition)
                && !foldoutRect.Contains(currentEvent.mousePosition)
                && (!hasToggle || !new Rect(x - 20f, headerRect.y, 18f, headerRect.height).Contains(currentEvent.mousePosition)))
            {
                nextOpen = !open;
                currentEvent.Use();
            }

            if (nextOpen != open)
            {
                open = nextOpen;
                SessionState.SetBool(stateKey, open);
            }

            if (!open)
            {
                return;
            }

            EditorGUI.indentLevel++;
            using (new EditorGUI.DisabledScope(hasToggle && !mixed && !enabled))
            {
                drawContent();
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(topLevel ? 1f : 0f);
        }

        private string BuildStateKey(string suffix)
        {
            Material material = materialEditor != null ? materialEditor.target as Material : null;
            string shaderName = material != null && material.shader != null
                ? material.shader.name
                : "Unknown";
            return "HoShader.GUI." + shaderName + "." + suffix;
        }

        private void SetKeywordForTargets(string keyword, bool enabled)
        {
            foreach (UnityEngine.Object target in materialEditor.targets)
            {
                SetKeyword(target as Material, keyword, enabled);
            }
        }

        private static void SetKeyword(Material material, string keyword, bool enabled)
        {
            if (material == null || material.IsKeywordEnabled(keyword) == enabled)
            {
                return;
            }

            if (enabled)
            {
                material.EnableKeyword(keyword);
            }
            else
            {
                material.DisableKeyword(keyword);
            }

            EditorUtility.SetDirty(material);
        }
    }
}
