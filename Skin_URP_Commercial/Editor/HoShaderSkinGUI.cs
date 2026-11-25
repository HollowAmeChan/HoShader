using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    /// <summary>
    /// HoShader Skin URP 材质面板的公共绘制基础。
    /// 具体 ShaderGUI 只负责声明分组和属性顺序。
    ///
    /// 命名上刻意不使用 Gem BIRP 的 `HoShader.Editor.HoShaderGUI`，
    /// 这样两个包可以同时安装在同一个工程而不会产生类型冲突。
    /// </summary>
    public abstract class HoShaderSkinGUI : ShaderGUI
    {
        private static readonly Color PanelAccent = new Color(0.24f, 0.54f, 0.88f);

        private readonly Dictionary<string, MaterialProperty> propertyMap =
            new Dictionary<string, MaterialProperty>();

        private MaterialEditor materialEditor;
        private GUIStyle sectionTitleStyle;
        private GUIStyle inspectorHeaderTitleStyle;
        private bool previousWideMode;
        private int previousIndentLevel;

        protected bool IsEnglish { get { return HoShaderSkinLanguage.IsEnglish; } }

        protected MaterialEditor MaterialEditor { get { return materialEditor; } }

        protected string T(string key) { return HoShaderSkinLanguage.Get(key); }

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

        private GUIStyle InspectorHeaderTitleStyle
        {
            get
            {
                if (inspectorHeaderTitleStyle == null)
                {
                    inspectorHeaderTitleStyle = new GUIStyle(EditorStyles.boldLabel)
                    {
                        alignment = TextAnchor.MiddleLeft,
                        clipping = TextClipping.Clip,
                        fontSize = 13
                    };
                }

                inspectorHeaderTitleStyle.normal.textColor = EditorGUIUtility.isProSkin
                    ? Color.white
                    : new Color(0.10f, 0.10f, 0.10f);
                return inspectorHeaderTitleStyle;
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

        protected void DrawInspectorHeader(string titleKey)
        {
            EditorGUILayout.Space(2f);
            Rect headerRect = GUILayoutUtility.GetRect(0f, 32f, GUILayout.ExpandWidth(true));
            Color background = EditorGUIUtility.isProSkin
                ? new Color(0.12f, 0.14f, 0.17f)
                : new Color(0.86f, 0.88f, 0.90f);
            EditorGUI.DrawRect(headerRect, background);
            EditorGUI.DrawRect(new Rect(headerRect.x, headerRect.y, 4f, headerRect.height), PanelAccent);

            const float languageWidth = 28f;
            Rect englishRect = new Rect(
                headerRect.xMax - 7f - languageWidth,
                headerRect.y + 4f,
                languageWidth,
                headerRect.height - 8f);
            Rect chineseRect = new Rect(
                englishRect.x - 2f - languageWidth,
                englishRect.y,
                languageWidth,
                englishRect.height);

            GUI.Label(
                new Rect(
                    headerRect.x + 13f,
                    headerRect.y,
                    Mathf.Max(0f, chineseRect.x - headerRect.x - 18f),
                    headerRect.height),
                T(titleKey),
                InspectorHeaderTitleStyle);

            bool previousLanguageChanged = GUI.changed;
            bool english = IsEnglish;
            EditorGUI.BeginChangeCheck();
            GUI.Toggle(chineseRect, !english, "中", EditorStyles.toolbarButton);
            bool englishSelected = GUI.Toggle(englishRect, english, "EN", EditorStyles.toolbarButton);
            if (EditorGUI.EndChangeCheck())
            {
                bool nextEnglish = englishRect.Contains(Event.current.mousePosition)
                    ? true
                    : (chineseRect.Contains(Event.current.mousePosition) ? false : englishSelected);
                HoShaderSkinLanguage.SetEnglish(nextEnglish);
                GUI.changed = previousLanguageChanged;
            }
            GUI.changed = previousLanguageChanged;
        }

        protected void DrawPanel(string titleKey, Color accent, Action drawContent)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                Rect rect = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
                Color background = EditorGUIUtility.isProSkin
                    ? new Color(0.17f, 0.18f, 0.20f)
                    : new Color(0.82f, 0.83f, 0.85f);
                EditorGUI.DrawRect(rect, background);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4f, rect.height), accent);
                GUI.Label(
                    new Rect(rect.x + 12f, rect.y, Mathf.Max(0f, rect.width - 21f), rect.height),
                    T(titleKey),
                    SectionTitleStyle);

                GUILayout.Space(5f);
                drawContent();
                GUILayout.Space(2f);
            }
        }

        protected MaterialProperty GetProperty(string name)
        {
            MaterialProperty property;
            return propertyMap.TryGetValue(name, out property) ? property : null;
        }

        protected virtual string GetPropertyDisplayName(MaterialProperty property)
        {
            return property == null
                ? string.Empty
                : HoShaderSkinLanguage.GetProperty(property.name, property.displayName);
        }

        protected MaterialProperty DrawProperty(string name)
        {
            MaterialProperty property = GetProperty(name);
            if (property != null)
            {
                materialEditor.ShaderProperty(property, GetPropertyDisplayName(property));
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

        protected void DrawTexture(string textureName, string extraPropertyName = null)
        {
            MaterialProperty texture = GetProperty(textureName);
            if (texture == null)
            {
                return;
            }

            MaterialProperty extra = string.IsNullOrEmpty(extraPropertyName)
                ? null
                : GetProperty(extraPropertyName);
            GUIContent label = new GUIContent(GetPropertyDisplayName(texture));

            bool canScale = (texture.propertyFlags & UnityEngine.Rendering.ShaderPropertyFlags.NoScaleOffset) == 0;
            string key = BuildStateKey("texture." + textureName);
            bool open = canScale && SessionState.GetBool(key, false);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (extra != null) materialEditor.TexturePropertySingleLine(label, texture, extra);
                else materialEditor.TexturePropertySingleLine(label, texture);
                if (canScale)
                {
                    bool changed = GUI.changed;
                    bool next = GUILayout.Toggle(open, "ST", EditorStyles.miniButton, GUILayout.Width(24f), GUILayout.Height(18f));
                    GUI.changed = changed;
                    if (next != open) { open = next; SessionState.SetBool(key, open); }
                }
            }
            if (open) materialEditor.TextureScaleOffsetProperty(texture);
        }

        protected void DrawStandardMaterialSettings()
        {
            EditorGUILayout.Space(5f);
            materialEditor.RenderQueueField();
            materialEditor.EnableInstancingField();
            materialEditor.DoubleSidedGIField();
        }

        protected void DrawSection(string key, string label, Action drawContent, bool defaultOpen = false)
        {
            bool ignored;
            DrawSectionInternal(key, label, drawContent, defaultOpen, null, null, out ignored);
        }

        /// <summary>
        /// 绘制带编译开关的组分标题栏。
        /// 开关同时写入材质属性和关键字，两者始终保持一致。
        /// </summary>
        protected bool DrawComponentSection(
            string key,
            string label,
            string togglePropertyName,
            string keyword,
            Action drawContent,
            bool defaultOpen = false)
        {
            bool enabled;
            DrawSectionInternal(key, label, drawContent, defaultOpen, togglePropertyName, keyword, out enabled);
            return enabled;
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

            string stateKey = BuildStateKey("section." + key);
            bool open = SessionState.GetBool(stateKey, defaultOpen);
            bool topLevel = EditorGUI.indentLevel == 0;

            EditorGUILayout.Space(topLevel ? 3f : 1f);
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
            bool beforeFoldout = GUI.changed;
            bool nextOpen = EditorGUI.Foldout(foldoutRect, open, GUIContent.none, true);
            GUI.changed = beforeFoldout;
            x += 18f;

            Rect toggleRect = new Rect(x, headerRect.y, 0f, headerRect.height);
            if (hasToggle)
            {
                toggleRect = new Rect(x, headerRect.y, 16f, headerRect.height);
                EditorGUI.showMixedValue = mixed;
                EditorGUI.BeginChangeCheck();
                bool nextEnabled = EditorGUI.Toggle(toggleRect, GUIContent.none, enabled);
                if (EditorGUI.EndChangeCheck())
                {
                    materialEditor.RegisterPropertyChangeUndo(
                        T(label) + " " + T("tooltip.compileComponent"));
                    toggleProperty.floatValue = nextEnabled ? 1f : 0f;
                    SetKeywordForTargets(keyword, nextEnabled);
                    enabled = nextEnabled;
                    mixed = false;
                }

                EditorGUI.showMixedValue = false;
                x += 20f;
            }

            GUI.Label(
                new Rect(x, headerRect.y, Mathf.Max(0f, headerRect.xMax - x - 6f), headerRect.height),
                T(label),
                topLevel ? SectionTitleStyle : EditorStyles.label);

            // 点击标题栏空白处也能展开/折叠，但避开折叠箭头和编译开关。
            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.MouseDown
                && GUIUtility.hotControl == 0
                && headerRect.Contains(currentEvent.mousePosition)
                && !foldoutRect.Contains(currentEvent.mousePosition)
                && !toggleRect.Contains(currentEvent.mousePosition))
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
        }

        private string BuildStateKey(string suffix)
        {
            Material material = materialEditor != null ? materialEditor.target as Material : null;
            string shaderName = material != null && material.shader != null
                ? material.shader.name
                : "Unknown";
            return "HoShader.SkinGUI." + shaderName + "." + suffix;
        }

        private void SetKeywordForTargets(string keyword, bool enabled)
        {
            foreach (UnityEngine.Object target in materialEditor.targets)
            {
                SetKeyword(target as Material, keyword, enabled);
            }
        }

        protected static void SetKeyword(Material material, string keyword, bool enabled)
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
