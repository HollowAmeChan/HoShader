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
        private const float SmallButtonWidth = 22f;
        private const float SmallButtonHeight = 18f;
        private const float SmallButtonIconSize = 14f;
        private const string GlobalPresetFolderMarker = "/Presets/";
        private const string GemRuntimeFolderMarker = "/Gem_BIRP/Runtime/Shaders/";
        private const string RuntimeShadersFolderMarker = "/Runtime/Shaders/";

        private static readonly Dictionary<string, string> GlobalPresetNameKeys =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Ice", "preset.global.ice" },
                { "Opal_00", "preset.global.opal00" },
                { "Opal_01", "preset.global.opal01" },
                { "Pink_Diamond", "preset.global.pinkDiamond" },
                { "Amethyst_00", "preset.global.amethyst00" },
                { "Amethyst_01", "preset.global.amethyst01" },
                { "Amethyst_02", "preset.global.amethyst02" },
                { "Ruby_00", "preset.global.ruby00" },
                { "Ruby_01", "preset.global.ruby01" },
                { "Ruby_02", "preset.global.ruby02" },
                { "Emerald_00", "preset.global.emerald00" },
                { "Emerald_01", "preset.global.emerald01" },
                { "Emerald_02", "preset.global.emerald02" },
                { "Sapphire_00", "preset.global.sapphire00" },
                { "Sapphire_01", "preset.global.sapphire01" },
                { "Sapphire_02", "preset.global.sapphire02" },
                { "Diamond", "preset.global.diamond" }
            };

        protected enum ComponentControlKind
        {
            Strength,
            Toggle
        }

        protected struct ComponentControl
        {
            public readonly string PropertyName;
            public readonly float DefaultValue;
            public readonly float PreviewValue;
            public readonly ComponentControlKind Kind;

            public ComponentControl(
                string propertyName,
                float defaultValue,
                ComponentControlKind kind,
                float previewValue = float.NaN)
            {
                PropertyName = propertyName;
                DefaultValue = defaultValue;
                PreviewValue = float.IsNaN(previewValue) ? defaultValue : previewValue;
                Kind = kind;
            }

            public float NeutralValue
            {
                get { return 0f; }
            }
        }

        protected sealed class ComponentDefinition
        {
            public readonly string Key;
            public readonly string LabelKey;
            public readonly string DescriptionKey;
            public readonly string CompilePropertyName;
            public readonly string Keyword;
            public readonly ComponentControl[] Controls;
            public string[] DefaultPropertyNames { get; private set; }

            public ComponentDefinition(
                string key,
                string label,
                string description,
                string compilePropertyName,
                string keyword,
                params ComponentControl[] controls)
            {
                Key = key;
                LabelKey = label;
                DescriptionKey = description;
                CompilePropertyName = compilePropertyName;
                Keyword = keyword;
                Controls = controls ?? new ComponentControl[0];
                DefaultPropertyNames = new string[Controls.Length];
                for (int i = 0; i < Controls.Length; i++)
                {
                    DefaultPropertyNames[i] = Controls[i].PropertyName;
                }
            }

            public ComponentDefinition WithDefaults(params string[] propertyNames)
            {
                DefaultPropertyNames = propertyNames ?? new string[0];
                return this;
            }
        }

        private readonly Dictionary<string, MaterialProperty> propertyMap =
            new Dictionary<string, MaterialProperty>();

        private MaterialEditor materialEditor;
        private ComponentDefinition[] componentDefinitions;
        private GUIStyle sectionTitleStyle;
        private GUIStyle smallIconButtonStyle;
        private GUIStyle smallIconTextStyle;
        private GUIStyle inspectorHeaderTitleStyle;
        private bool previousWideMode;
        private int previousIndentLevel;

        protected bool IsEnglish { get { return HoShaderLanguage.IsEnglish; } }

        protected MaterialEditor MaterialEditor
        {
            get { return materialEditor; }
        }

        protected string T(string key) { return HoShaderLanguage.Get(key); }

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

        private GUIStyle SmallIconButtonStyle
        {
            get
            {
                if (smallIconButtonStyle == null)
                {
                    smallIconButtonStyle = new GUIStyle(EditorStyles.iconButton)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        padding = new RectOffset(3, 3, 2, 2),
                        margin = new RectOffset(0, 0, 0, 0)
                    };
                }

                return smallIconButtonStyle;
            }
        }

        private GUIStyle SmallIconTextStyle
        {
            get
            {
                if (smallIconTextStyle == null)
                {
                    smallIconTextStyle = new GUIStyle(EditorStyles.miniLabel)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        clipping = TextClipping.Clip
                    };
                }

                return smallIconTextStyle;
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
            componentDefinitions = null;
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
            componentDefinitions = null;
            propertyMap.Clear();
        }

        protected void BeginComponentPresetScope(params ComponentDefinition[] definitions)
        {
            componentDefinitions = definitions ?? new ComponentDefinition[0];
        }

        protected void DrawInspectorHeader(string titleKey)
        {
            EditorGUILayout.Space(2f);
            Rect headerRect = GUILayoutUtility.GetRect(0f, 32f, GUILayout.ExpandWidth(true));
            Color background = EditorGUIUtility.isProSkin
                ? new Color(0.12f, 0.14f, 0.17f)
                : new Color(0.86f, 0.88f, 0.90f);
            Color accent = new Color(0.24f, 0.54f, 0.88f);
            EditorGUI.DrawRect(headerRect, background);
            EditorGUI.DrawRect(new Rect(headerRect.x, headerRect.y, 4f, headerRect.height), accent);

            float right = headerRect.xMax - 7f;
            float presetWidth = 72f;
            float languageWidth = 28f;
            Rect presetRect = new Rect(
                right - presetWidth,
                headerRect.y + 4f,
                presetWidth,
                headerRect.height - 8f);
            right = presetRect.x - 5f;
            Rect englishRect = new Rect(
                right - languageWidth,
                presetRect.y,
                languageWidth,
                presetRect.height);
            right = englishRect.x - 2f;
            Rect chineseRect = new Rect(
                right - languageWidth,
                presetRect.y,
                languageWidth,
                presetRect.height);

            GUI.Label(
                new Rect(headerRect.x + 13f, headerRect.y, Mathf.Max(0f, chineseRect.x - headerRect.x - 18f), headerRect.height),
                T(titleKey),
                InspectorHeaderTitleStyle);

            bool english = IsEnglish;
            bool englishSelected = english;
            bool languageChanged = false;
            if (CanBeginControlInteraction())
            {
                EditorGUI.BeginChangeCheck();
                GUI.Toggle(chineseRect, !english, "中", EditorStyles.toolbarButton);
                englishSelected = GUI.Toggle(englishRect, english, "EN", EditorStyles.toolbarButton);
                languageChanged = EditorGUI.EndChangeCheck();
                if (languageChanged)
                {
                    bool nextEnglish = englishRect.Contains(Event.current.mousePosition)
                        ? true
                        : (chineseRect.Contains(Event.current.mousePosition) ? false : englishSelected);
                    HoShaderLanguage.SetEnglish(nextEnglish);
                    GUI.changed = true;
                }
            }
            else
            {
                GUI.Label(chineseRect, "中", EditorStyles.toolbarButton);
                GUI.Label(englishRect, "EN", EditorStyles.toolbarButton);
            }

            if (EditorGUI.DropdownButton(
                presetRect,
                new GUIContent(T("header.presets")),
                FocusType.Passive,
                EditorStyles.toolbarDropDown))
            {
                ShowGlobalPresetMenu(presetRect);
            }
        }

        protected void DrawPanel(string titleKey, Color accent, Action drawContent)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawPanelHeader(T(titleKey), accent);
                GUILayout.Space(5f);
                drawContent();
                GUILayout.Space(2f);
            }
        }

        private void DrawPanelHeader(string title, Color accent)
        {
            Rect rect = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
            Color background = EditorGUIUtility.isProSkin
                ? new Color(0.17f, 0.18f, 0.20f)
                : new Color(0.82f, 0.83f, 0.85f);
            EditorGUI.DrawRect(rect, background);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4f, rect.height), accent);

            float titleLeft = rect.x + 12f;
            float titleRight = rect.xMax - 9f;

            Rect titleRect = new Rect(
                titleLeft,
                rect.y,
                Mathf.Max(0f, titleRight - titleLeft),
                rect.height);
            GUI.Label(titleRect, title, SectionTitleStyle);
        }

        protected MaterialProperty GetProperty(string name)
        {
            MaterialProperty property;
            return propertyMap.TryGetValue(name, out property) ? property : null;
        }

        protected virtual string GetPropertyDisplayName(MaterialProperty property)
        {
            return property == null ? string.Empty : HoShaderLanguage.GetProperty(property.name, property.displayName);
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

        protected void DrawCurveSection(
            string key,
            string label,
            string offsetPropertyName,
            string powerPropertyName,
            string contrastPropertyName)
        {
            DrawResettableSection(
                "curve." + key,
                label,
                new[] { offsetPropertyName, powerPropertyName, contrastPropertyName },
                delegate
                {
                    DrawProperties(offsetPropertyName, powerPropertyName, contrastPropertyName);
                });
        }

        protected void DrawResettableSection(
            string key,
            string label,
            string[] resetPropertyNames,
            Action drawContent,
            bool defaultOpen = false)
        {
            bool ignored;
            DrawSectionInternal(
                key,
                label,
                drawContent,
                defaultOpen,
                null,
                null,
                null,
                out ignored,
                resetPropertyNames);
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
            GUIContent label = new GUIContent(GetPropertyDisplayName(texture));
            bool noScaleOffset = (texture.flags & MaterialProperty.PropFlags.NoScaleOffset) != 0;
            bool canDrawScaleOffset = drawScaleOffset && !noScaleOffset;
            string key = BuildStateKey("texture." + textureName);
            bool open = canDrawScaleOffset && SessionState.GetBool(key, false);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (extra != null)
                {
                    materialEditor.TexturePropertySingleLine(label, texture, extra);
                }
                else
                {
                    materialEditor.TexturePropertySingleLine(label, texture);
                }

                if (canDrawScaleOffset)
                {
                    GUIContent scaleOffsetContent = GetIconContent(
                        "RectTool",
                        null,
                        "T",
                        T(open ? "tooltip.hideTextureTransform" : "tooltip.showTextureTransform"));
                    Rect buttonRect = GUILayoutUtility.GetRect(
                        GUIContent.none,
                        SmallIconButtonStyle,
                        GUILayout.Width(SmallButtonWidth),
                        GUILayout.Height(SmallButtonHeight));
                    bool nextOpen = DrawSmallIconToggle(buttonRect, open, scaleOffsetContent);
                    if (nextOpen != open)
                    {
                        open = nextOpen;
                        SessionState.SetBool(key, open);
                    }
                }
            }

            if (open)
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
                GetPropertyDisplayName(property),
                new Vector3(current.x, current.y, current.z));
            if (EditorGUI.EndChangeCheck())
            {
                materialEditor.RegisterPropertyChangeUndo(GetPropertyDisplayName(property));
                property.vectorValue = new Vector4(next.x, next.y, next.z, current.w);
            }

            EditorGUI.showMixedValue = false;
        }

        protected void DrawSection(string key, string label, Action drawContent, bool defaultOpen = false)
        {
            bool ignored;
            DrawSectionInternal(key, label, drawContent, defaultOpen, null, null, null, out ignored, null);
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
                null,
                out enabled,
                null);
            return enabled;
        }

        protected bool DrawKeywordProperty(
            string label,
            string togglePropertyName,
            string keyword,
            string valuePropertyName,
            out bool mixed)
        {
            MaterialProperty toggleProperty = GetProperty(togglePropertyName);
            MaterialProperty valueProperty = GetProperty(valuePropertyName);
            mixed = toggleProperty != null && toggleProperty.hasMixedValue;
            bool enabled = toggleProperty == null || toggleProperty.floatValue > 0.5f;

            Rect rowRect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            Rect indentedRect = EditorGUI.IndentedRect(rowRect);
            Rect toggleRect = new Rect(
                Mathf.Max(rowRect.x, indentedRect.x - 20f),
                indentedRect.y,
                18f,
                indentedRect.height);
            Rect valueRect = new Rect(
                indentedRect.x + 20f,
                indentedRect.y,
                Mathf.Max(0f, indentedRect.xMax - indentedRect.x - 20f),
                indentedRect.height);

            bool previousMixedValue = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            bool nextEnabled = enabled;
            if (toggleProperty != null && CanBeginControlInteraction())
            {
                nextEnabled = EditorGUI.Toggle(
                    toggleRect,
                    new GUIContent(string.Empty, T("tooltip.compileProperty") + " " + T(label)),
                    enabled);
            }

            if (EditorGUI.EndChangeCheck())
            {
                materialEditor.RegisterPropertyChangeUndo(T(label) + " " + T("tooltip.compileComponent"));
                toggleProperty.floatValue = nextEnabled ? 1f : 0f;
                SetKeywordForTargets(keyword, nextEnabled);
                enabled = nextEnabled;
                mixed = false;
            }
            EditorGUI.showMixedValue = previousMixedValue;

            if (valueProperty != null && valueRect.width > 0f)
            {
                using (new EditorGUI.DisabledScope(!mixed && !enabled))
                {
                    int previousIndentLevel = EditorGUI.indentLevel;
                    EditorGUI.indentLevel = 0;
                    materialEditor.ShaderProperty(
                        valueRect,
                        valueProperty,
                        new GUIContent(GetPropertyDisplayName(valueProperty)));
                    EditorGUI.indentLevel = previousIndentLevel;
                }
            }

            return enabled;
        }

        protected bool DrawComponentSection(
            ComponentDefinition component,
            Action drawContent,
            bool defaultOpen = false)
        {
            bool enabled;
            DrawSectionInternal(
                component.Key,
                component.LabelKey,
                drawContent,
                defaultOpen,
                component.CompilePropertyName,
                component.Keyword,
                component,
                out enabled,
                null);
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
            ComponentDefinition component,
            out bool enabled,
            string[] resetPropertyNames = null)
        {
            MaterialProperty toggleProperty = string.IsNullOrEmpty(togglePropertyName)
                ? null
                : GetProperty(togglePropertyName);
            bool hasToggle = toggleProperty != null && !string.IsNullOrEmpty(keyword);
            bool mixed = hasToggle && toggleProperty.hasMixedValue;
            enabled = !hasToggle || toggleProperty.floatValue > 0.5f;
            string displayLabel = T(label);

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
            bool nextOpen = CanBeginControlInteraction()
                ? EditorGUI.Foldout(foldoutRect, open, GUIContent.none, true)
                : open;
            x += 18f;

            if (hasToggle)
            {
                Rect toggleRect = new Rect(x, headerRect.y, 16f, headerRect.height);
                EditorGUI.showMixedValue = mixed;
                EditorGUI.BeginChangeCheck();
                bool nextEnabled = enabled;
                if (CanBeginControlInteraction())
                {
                    nextEnabled = GUI.Toggle(
                        toggleRect,
                        enabled,
                        new GUIContent(string.Empty, T("tooltip.compileComponent")));
                }
                if (EditorGUI.EndChangeCheck())
                {
                    materialEditor.RegisterPropertyChangeUndo(displayLabel + " " + T("tooltip.compileComponent"));
                    toggleProperty.floatValue = nextEnabled ? 1f : 0f;
                    SetKeywordForTargets(keyword, nextEnabled);
                    enabled = nextEnabled;
                    mixed = false;
                }

                EditorGUI.showMixedValue = false;
                x += 20f;
            }

            Rect toolbarRect = new Rect(0f, headerRect.y, 0f, headerRect.height);
            if (component != null && topLevel)
            {
                float right = headerRect.xMax;
                float toolbarWidth = SmallButtonWidth * 2f;
                toolbarRect = new Rect(
                    right - toolbarWidth,
                    headerRect.y + (headerRect.height - SmallButtonHeight) * 0.5f,
                    toolbarWidth,
                    SmallButtonHeight);
                Rect infoRect = new Rect(
                    toolbarRect.x,
                    toolbarRect.y,
                    SmallButtonWidth,
                    SmallButtonHeight);
                Rect presetRect = new Rect(
                    infoRect.xMax,
                    toolbarRect.y,
                    SmallButtonWidth,
                    SmallButtonHeight);

                string infoKey = BuildStateKey("component-info." + component.Key);
                bool infoOpen = SessionState.GetBool(infoKey, false);
                GUIContent infoContent = GetIconContent(
                    "_Help",
                    null,
                    "i",
                    T(infoOpen ? "tooltip.hideComponentInfo" : "tooltip.showComponentInfo"));
                bool nextInfoOpen = DrawSmallIconToggle(infoRect, infoOpen, infoContent);
                if (nextInfoOpen != infoOpen)
                {
                    SessionState.SetBool(infoKey, nextInfoOpen);
                }

                GUIContent presetContent = GetIconContent(
                    "Preset.Context",
                    "SettingsIcon",
                    "...",
                    T("header.presets"));
                if (DrawSmallIconButton(presetRect, presetContent))
                {
                    ShowComponentPresetMenu(component, presetRect);
                }
            }

            if (resetPropertyNames != null
                && resetPropertyNames.Length > 0
                && toolbarRect.width <= 0f)
            {
                float right = headerRect.xMax;
                toolbarRect = new Rect(
                    right - SmallButtonWidth,
                    headerRect.y + (headerRect.height - SmallButtonHeight) * 0.5f,
                    SmallButtonWidth,
                    SmallButtonHeight);
                GUIContent resetContent = GetIconContent(
                    "Refresh",
                    "TreeEditor.Refresh",
                    "R",
                    T("tooltip.resetSection"));
                if (DrawSmallIconButton(toolbarRect, resetContent))
                {
                    ResetPropertiesToShaderDefaults(displayLabel + " " + T("tooltip.resetSection"), resetPropertyNames);
                }
            }

            Rect titleRect = new Rect(
                x,
                headerRect.y,
                Mathf.Max(0f, (toolbarRect.width > 0f ? toolbarRect.x : headerRect.xMax) - x - 6f),
                headerRect.height);
            GUI.Label(titleRect, displayLabel, topLevel ? SectionTitleStyle : EditorStyles.label);

            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.MouseDown
                && GUIUtility.hotControl == 0
                && headerRect.Contains(currentEvent.mousePosition)
                && !foldoutRect.Contains(currentEvent.mousePosition)
                && !toolbarRect.Contains(currentEvent.mousePosition)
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

            bool showInfo = component != null
                && SessionState.GetBool(BuildStateKey("component-info." + component.Key), false);
            EditorGUI.indentLevel++;
            if (showInfo)
            {
                DrawComponentInfo(component);
            }
            using (new EditorGUI.DisabledScope(hasToggle && !mixed && !enabled))
            {
                drawContent();
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(topLevel ? 1f : 0f);
        }

        private static GUIContent GetIconContent(
            string primaryIconName,
            string fallbackIconName,
            string fallbackText,
            string tooltip)
        {
            GUIContent icon = EditorGUIUtility.IconContent(primaryIconName);
            if ((icon == null || icon.image == null) && !string.IsNullOrEmpty(fallbackIconName))
            {
                icon = EditorGUIUtility.IconContent(fallbackIconName);
            }

            return icon != null && icon.image != null
                ? new GUIContent(icon.image, tooltip)
                : new GUIContent(fallbackText, tooltip);
        }

        private bool DrawSmallIconButton(Rect rect, GUIContent content)
        {
            bool clicked = CanBeginControlInteraction() && GUI.Button(
                rect,
                new GUIContent(string.Empty, content.tooltip),
                SmallIconButtonStyle);
            DrawSmallIconContent(rect, content);
            return clicked;
        }

        private bool DrawSmallIconToggle(Rect rect, bool value, GUIContent content)
        {
            bool nextValue = value;
            if (CanBeginControlInteraction())
            {
                nextValue = GUI.Toggle(
                    rect,
                    value,
                    new GUIContent(string.Empty, content.tooltip),
                    SmallIconButtonStyle);
            }
            DrawSmallIconContent(rect, content);
            return nextValue;
        }

        private static bool CanBeginControlInteraction()
        {
            return Event.current.type != EventType.MouseDown || GUIUtility.hotControl == 0;
        }

        private void DrawSmallIconContent(Rect rect, GUIContent content)
        {
            if (content.image == null)
            {
                GUI.Label(rect, content.text, SmallIconTextStyle);
                return;
            }

            Rect iconRect = new Rect(
                rect.x + (rect.width - SmallButtonIconSize) * 0.5f,
                rect.y + (rect.height - SmallButtonIconSize) * 0.5f,
                SmallButtonIconSize,
                SmallButtonIconSize);
            Color previousColor = GUI.color;
            if (!GUI.enabled)
            {
                GUI.color = new Color(previousColor.r, previousColor.g, previousColor.b, previousColor.a * 0.45f);
            }
            GUI.DrawTexture(iconRect, content.image, ScaleMode.ScaleToFit, true);
            GUI.color = previousColor;
        }

        private void DrawComponentInfo(ComponentDefinition component)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(T(component.DescriptionKey), EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }

        private void ShowComponentPresetMenu(ComponentDefinition component, Rect buttonRect)
        {
            GenericMenu menu = new GenericMenu();
            bool canUseComponent = HasAnyComponentProperty(component);
            bool canOnlyEnable = canUseComponent && HasCompiledComponent(component);
            MaterialEditor editorSnapshot = materialEditor;
            Dictionary<string, MaterialProperty> propertySnapshot =
                new Dictionary<string, MaterialProperty>(propertyMap);
            ComponentDefinition[] definitionSnapshot = componentDefinitions ?? new ComponentDefinition[0];

            if (canUseComponent)
            {
                menu.AddItem(new GUIContent(T("preset.default")), false, delegate
                {
                    ApplyComponentPreset(editorSnapshot, propertySnapshot, definitionSnapshot, component, 0);
                });
                menu.AddItem(new GUIContent(T("preset.disable")), false, delegate
                {
                    ApplyComponentPreset(editorSnapshot, propertySnapshot, definitionSnapshot, component, 1);
                });
            }
            else
            {
                menu.AddDisabledItem(new GUIContent(T("preset.default")));
                menu.AddDisabledItem(new GUIContent(T("preset.disable")));
            }

            if (canOnlyEnable)
            {
                menu.AddItem(new GUIContent(T("preset.enableOnly")), false, delegate
                {
                    ApplyComponentPreset(editorSnapshot, propertySnapshot, definitionSnapshot, component, 2);
                });
            }
            else
            {
                menu.AddDisabledItem(new GUIContent(T("preset.enableOnlyUnavailable")));
            }

            menu.DropDown(buttonRect);
        }

        private void ShowGlobalPresetMenu(Rect buttonRect)
        {
            GenericMenu menu = new GenericMenu();
            MaterialEditor editorSnapshot = materialEditor;
            Dictionary<string, MaterialProperty> propertySnapshot =
                new Dictionary<string, MaterialProperty>(propertyMap);
            ComponentDefinition[] definitionSnapshot = componentDefinitions ?? new ComponentDefinition[0];

            menu.AddItem(new GUIContent(T("preset.restoreAll")), false, delegate
            {
                if (editorSnapshot == null)
                {
                    return;
                }

                editorSnapshot.RegisterPropertyChangeUndo(T("preset.restoreAll"));
                foreach (ComponentDefinition component in definitionSnapshot)
                {
                    ResetComponentProperties(editorSnapshot, propertySnapshot, component);
                }
            });

            menu.AddItem(new GUIContent(T("preset.disableOptional")), false, delegate
            {
                if (editorSnapshot == null)
                {
                    return;
                }

                editorSnapshot.RegisterPropertyChangeUndo(T("preset.disableOptional"));
                foreach (ComponentDefinition component in definitionSnapshot)
                {
                    SetComponentControls(propertySnapshot, component, 1);
                }
            });

            Material currentMaterial = editorSnapshot != null ? editorSnapshot.target as Material : null;
            List<string> globalPresetPaths = FindGlobalPresetPaths(currentMaterial != null ? currentMaterial.shader : null);
            if (globalPresetPaths.Count == 0)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                globalPresetPaths = FindGlobalPresetPaths(currentMaterial != null ? currentMaterial.shader : null);
            }
            if (globalPresetPaths.Count > 0)
            {
                menu.AddSeparator(string.Empty);
                foreach (string assetPath in globalPresetPaths)
                {
                    string menuName = GetGlobalPresetDisplayName(assetPath);
                    menu.AddItem(new GUIContent(menuName), false, delegate
                    {
                        ApplyGlobalPreset(editorSnapshot, assetPath);
                    });
                }
            }
            else
            {
                menu.AddSeparator(string.Empty);
                menu.AddDisabledItem(new GUIContent(T("preset.globalUnavailable")));
            }

            // Use the context position so the menu remains reliable inside MaterialEditor inspectors.
            menu.ShowAsContext();
            GUIUtility.ExitGUI();
        }

        private string GetGlobalPresetDisplayName(string assetPath)
        {
            string normalizedPath = assetPath.Replace('\\', '/');
            int slashIndex = normalizedPath.LastIndexOf('/');
            string fileName = slashIndex >= 0 ? normalizedPath.Substring(slashIndex + 1) : normalizedPath;
            if (fileName.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
            {
                fileName = fileName.Substring(0, fileName.Length - 4);
            }

            string key;
            return GlobalPresetNameKeys.TryGetValue(fileName, out key) ? T(key) : fileName;
        }

        private static List<string> FindGlobalPresetPaths(Shader currentShader)
        {
            List<string> paths = new List<string>();
            List<string> searchFolders = new List<string>();
            string shaderPath = currentShader != null ? AssetDatabase.GetAssetPath(currentShader) : string.Empty;
            string normalizedShaderPath = shaderPath.Replace('\\', '/');
            int runtimeIndex = normalizedShaderPath.IndexOf(GemRuntimeFolderMarker, StringComparison.OrdinalIgnoreCase);
            if (runtimeIndex >= 0)
            {
                searchFolders.Add(
                    normalizedShaderPath.Substring(0, runtimeIndex) + "/Gem_BIRP/Presets");
            }
            else
            {
                runtimeIndex = normalizedShaderPath.IndexOf(RuntimeShadersFolderMarker, StringComparison.OrdinalIgnoreCase);
                if (runtimeIndex >= 0)
                {
                    searchFolders.Add(
                        normalizedShaderPath.Substring(0, runtimeIndex) + "/Presets");
                }
            }

            string[] guids = searchFolders.Count > 0
                ? AssetDatabase.FindAssets("t:Material", searchFolders.ToArray())
                : AssetDatabase.FindAssets("t:Material");
            if (guids.Length == 0 && searchFolders.Count > 0)
            {
                guids = AssetDatabase.FindAssets("t:Material");
            }
            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                string normalizedPath = assetPath.Replace('\\', '/');
                int markerIndex = normalizedPath.IndexOf(GlobalPresetFolderMarker, StringComparison.OrdinalIgnoreCase);
                if (markerIndex < 0 || !normalizedPath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                paths.Add(normalizedPath);
            }

            paths.Sort(StringComparer.OrdinalIgnoreCase);
            return paths;
        }

        private static string GetGlobalPresetMenuPath(string assetPath)
        {
            string normalizedPath = assetPath.Replace('\\', '/');
            int markerIndex = normalizedPath.IndexOf(GlobalPresetFolderMarker, StringComparison.OrdinalIgnoreCase);
            string relativePath = markerIndex >= 0
                ? normalizedPath.Substring(markerIndex + GlobalPresetFolderMarker.Length)
                : normalizedPath;
            if (relativePath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
            {
                relativePath = relativePath.Substring(0, relativePath.Length - 4);
            }

            return relativePath;
        }

        private static void ApplyGlobalPreset(MaterialEditor editor, string assetPath)
        {
            if (editor == null)
            {
                return;
            }

            Material preset = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (preset == null || preset.shader == null)
            {
                return;
            }

            List<Material> matchingTargets = new List<Material>();
            foreach (UnityEngine.Object target in editor.targets)
            {
                Material material = target as Material;
                if (material != null && material.shader == preset.shader)
                {
                    matchingTargets.Add(material);
                }
            }

            if (matchingTargets.Count == 0)
            {
                return;
            }

            string undoLabel = HoShaderLanguage.Get("preset.global") + ": " + GetGlobalPresetMenuPath(assetPath);
            Undo.RecordObjects(matchingTargets.ToArray(), undoLabel);
            foreach (Material material in matchingTargets)
            {
                Shader targetShader = material.shader;
                material.CopyPropertiesFromMaterial(preset);
                material.shader = targetShader;
                material.shaderKeywords = preset.shaderKeywords;
                material.renderQueue = preset.renderQueue;
                material.enableInstancing = preset.enableInstancing;
                material.doubleSidedGI = preset.doubleSidedGI;
                material.globalIlluminationFlags = preset.globalIlluminationFlags;
                EditorUtility.SetDirty(material);
            }

            GUI.changed = true;
        }

        private bool HasAnyComponentProperty(ComponentDefinition component)
        {
            if (component == null)
            {
                return false;
            }

            foreach (ComponentControl control in component.Controls)
            {
                if (GetProperty(control.PropertyName) != null)
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasCompiledComponent(ComponentDefinition component)
        {
            MaterialProperty compileProperty = string.IsNullOrEmpty(component.CompilePropertyName)
                ? null
                : GetProperty(component.CompilePropertyName);
            return compileProperty == null || compileProperty.hasMixedValue || compileProperty.floatValue > 0.5f;
        }

        private static void ApplyComponentPreset(
            MaterialEditor editor,
            Dictionary<string, MaterialProperty> properties,
            ComponentDefinition[] definitions,
            ComponentDefinition component,
            int mode)
        {
            if (component == null || editor == null)
            {
                return;
            }

            editor.RegisterPropertyChangeUndo(HoShaderLanguage.Get(component.LabelKey) + " " + HoShaderLanguage.Get("header.presets"));
            if (mode == 2)
            {
                foreach (ComponentDefinition other in definitions)
                {
                    if (other == null || other == component)
                    {
                        continue;
                    }

                    SetComponentControls(properties, other, 1);
                }

                SetComponentControls(properties, component, 2);
            }
            else if (mode == 0)
            {
                ResetComponentProperties(editor, properties, component);
            }
            else
            {
                SetComponentControls(properties, component, mode);
            }
        }

        private static void ResetComponentProperties(
            MaterialEditor editor,
            Dictionary<string, MaterialProperty> properties,
            ComponentDefinition component)
        {
            Material material = editor.target as Material;
            Shader shader = material != null ? material.shader : null;
            if (shader == null)
            {
                return;
            }

            foreach (string propertyName in component.DefaultPropertyNames)
            {
                MaterialProperty property;
                if (!properties.TryGetValue(propertyName, out property) || property == null)
                {
                    continue;
                }

                int propertyIndex = shader.FindPropertyIndex(propertyName);
                if (propertyIndex < 0)
                {
                    continue;
                }

                UnityEngine.Rendering.ShaderPropertyType propertyType = shader.GetPropertyType(propertyIndex);
                switch (propertyType)
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Color:
                        property.colorValue = shader.GetPropertyDefaultVectorValue(propertyIndex);
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Vector:
                        property.vectorValue = shader.GetPropertyDefaultVectorValue(propertyIndex);
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Float:
                    case UnityEngine.Rendering.ShaderPropertyType.Range:
                        property.floatValue = shader.GetPropertyDefaultFloatValue(propertyIndex);
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Texture:
                        property.textureValue = null;
                        property.textureScaleAndOffset = new Vector4(1f, 1f, 0f, 0f);
                        break;
                }
            }
        }

        private void ResetPropertiesToShaderDefaults(string undoLabel, string[] propertyNames)
        {
            Material material = materialEditor != null ? materialEditor.target as Material : null;
            Shader shader = material != null ? material.shader : null;
            if (shader == null || propertyNames == null)
            {
                return;
            }

            materialEditor.RegisterPropertyChangeUndo(undoLabel);
            foreach (string propertyName in propertyNames)
            {
                MaterialProperty property = GetProperty(propertyName);
                if (property == null)
                {
                    continue;
                }

                int propertyIndex = shader.FindPropertyIndex(propertyName);
                if (propertyIndex < 0)
                {
                    continue;
                }

                UnityEngine.Rendering.ShaderPropertyType propertyType = shader.GetPropertyType(propertyIndex);
                switch (propertyType)
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Color:
                        property.colorValue = shader.GetPropertyDefaultVectorValue(propertyIndex);
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Vector:
                        property.vectorValue = shader.GetPropertyDefaultVectorValue(propertyIndex);
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Float:
                    case UnityEngine.Rendering.ShaderPropertyType.Range:
                        property.floatValue = shader.GetPropertyDefaultFloatValue(propertyIndex);
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Texture:
                        property.textureValue = null;
                        property.textureScaleAndOffset = new Vector4(1f, 1f, 0f, 0f);
                        break;
                }
            }
        }

        private static void SetComponentControls(
            Dictionary<string, MaterialProperty> properties,
            ComponentDefinition component,
            int mode)
        {
            foreach (ComponentControl control in component.Controls)
            {
                MaterialProperty property;
                if (!properties.TryGetValue(control.PropertyName, out property) || property == null)
                {
                    continue;
                }

                property.floatValue = mode == 0
                    ? control.DefaultValue
                    : (mode == 2 ? control.PreviewValue : control.NeutralValue);
            }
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
