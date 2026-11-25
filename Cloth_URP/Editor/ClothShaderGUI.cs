using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ClothURP.Editor
{
    // Package-owned implementation of docs/material-platform/contract.json.
    public sealed class ClothShaderGUI : ShaderGUI
    {
        public const string LanguagePreference = "HoShader.GUI.Language.English";
        private const string StatePrefix = "HoShader.ClothURP.GUI.";
        private static readonly string[] Languages = { "中", "EN" };
        private static readonly string[] GroupIds = { "surface", "surfaceInputs", "ao", "lighting", "environment", "shadow", "specular", "matcap", "backlight", "rim", "emission", "tension", "outline", "hoIntegration", "rendering" };
        private static readonly string[] ChineseGroups = { "主色与表面", "PBR", "AO", "照明设置", "环境照明", "阴影响应", "高光", "MatCap", "背光", "边缘光", "发光", "Tension / 张力", "描边", "Ho 集成", "高级渲染" };
        private static readonly string[] EnglishGroups = { "Surface", "PBR", "AO", "Lighting", "Environment Lighting", "Shadow Response", "Specular", "MatCap", "Backlight", "Rim", "Emission", "Tension", "Outline", "Ho Integration", "Rendering" };
        private static readonly Dictionary<string, string> GroupSwitches = new Dictionary<string, string>
        {
            { "environment", "_UseEnvironmentLighting" }, { "specular", "_UseSpecular" },
            { "matcap", "_UseMatCap" }, { "backlight", "_UseBacklight" }, { "rim", "_UseRim" },
            { "emission", "_UseEmission" }, { "tension", "_HoTesionEnabled" }, { "outline", "_OutlineEnabled" }
        };
        private static readonly Dictionary<string, string[][]> EnumLabels = new Dictionary<string, string[][]>
        {
            { "_SurfaceMode", new[] { new[] { "不透明", "裁切", "透明" }, new[] { "Opaque", "Cutout", "Transparent" } } },
            { "_PBRInputMode", new[] { new[] { "独立贴图", "打包贴图" }, new[] { "Independent", "Packed" } } },
            { "_AOSource", new[] { new[] { "关闭", "烘焙", "实时", "混合" }, new[] { "Off", "Baked", "Realtime", "Mixed" } } },
            { "_AlphaMaskMode", new[] { new[] { "关闭", "替换", "相乘", "相加", "相减" }, new[] { "Off", "Replace", "Multiply", "Add", "Subtract" } } },
            { "_MatCapBlend", new[] { new[] { "相加", "相乘" }, new[] { "Add", "Multiply" } } },
            { "_Cull", new[] { new[] { "双面", "剔除正面", "剔除背面" }, new[] { "Off", "Front", "Back" } } },
            { "_OutlineWidthMode", new[] { new[] { "屏幕像素", "物体空间（每单位 0.01）" }, new[] { "Screen Pixels", "Object (0.01 units)" } } },
            { "_OutlineVertexR2Width", new[] { new[] { "网格法线", "顶点 R 宽度", "顶点 RGB 方向 / A 宽度", "GeometryData 方向 / 宽度" }, new[] { "Mesh Normal", "Vertex R Width", "Vertex RGB Direction / A Width", "GeometryData Direction / Width" } } },
            { "_QueueControl", new[] { new[] { "自动", "手动" }, new[] { "Automatic", "Manual" } } }
        };
        private readonly Dictionary<string, MaterialProperty> _properties = new Dictionary<string, MaterialProperty>();
        private MaterialEditor _editor;
        private bool _english;
        private GUIStyle _titleStyle, _foldoutStyle;
        private GUIContent _textureTransform;
        private string Text(string chinese, string english) => _english ? english : chinese;
        private MaterialProperty Property(string name) => _properties[name];
        private bool IsOff(string name) => !Property(name).hasMixedValue && Property(name).floatValue < 0.5f;

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            _editor = editor;
            _properties.Clear();
            foreach (var property in properties) _properties[property.name] = property;
            _english = EditorPrefs.GetBool(LanguagePreference, false);
            bool wide = EditorGUIUtility.wideMode;
            int indent = EditorGUI.indentLevel;
            EditorGUIUtility.wideMode = true;
            EditorGUI.indentLevel = 0;
            try
            {
                DrawTitle();
                EditorGUI.BeginChangeCheck();
                for (int i = 0; i < GroupIds.Length; ++i) DrawGroup(i);
                if (EditorGUI.EndChangeCheck())
                    foreach (Object target in editor.targets) SyncMaterial((Material)target);
            }
            finally
            {
                EditorGUIUtility.wideMode = wide;
                EditorGUI.indentLevel = indent;
            }
        }

        private void DrawTitle()
        {
            _titleStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft, fontSize = 13 };
            Rect rect = GUILayoutUtility.GetRect(0f, 32f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(.12f, .14f, .17f) : new Color(.86f, .88f, .90f));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4f, rect.height), new Color(.24f, .54f, .88f));
            GUI.Label(new Rect(rect.x + 13f, rect.y, Mathf.Max(0f, rect.width - 85f), rect.height), Text("布料材质", "Cloth URP"), _titleStyle);
            bool changed = GUI.changed;
            int language = GUI.Toolbar(new Rect(rect.xMax - 65f, rect.y + 4f, 58f, 24f), _english ? 1 : 0, Languages, EditorStyles.toolbarButton);
            GUI.changed = changed;
            if ((language == 1) != _english)
            {
                _english = language == 1;
                EditorPrefs.SetBool(LanguagePreference, _english);
                _editor.Repaint();
            }
        }

        private void DrawGroup(int index)
        {
            string id = GroupIds[index];
            string title = (_english ? EnglishGroups : ChineseGroups)[index];
            string stateKey = StatePrefix + ((Material)_editor.target).shader.name + "." + id;
            GUILayout.Space(4f);
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            Rect rect = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(.17f, .18f, .20f) : new Color(.82f, .83f, .85f));
            Color accent = index < 3 ? new Color(.24f, .54f, .88f) : index < 11 ? new Color(.86f, .54f, .20f) : new Color(.55f, .58f, .62f);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4f, rect.height), accent);
            _foldoutStyle ??= new GUIStyle(EditorStyles.foldout) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            bool open = SessionState.GetBool(stateKey, index < 5);
            bool changed = GUI.changed;
            bool next = EditorGUI.Foldout(new Rect(rect.x + 12f, rect.y, rect.width - 45f, rect.height), open, title, true, _foldoutStyle);
            GUI.changed = changed;
            if (next != open) SessionState.SetBool(stateKey, next);
            GroupSwitches.TryGetValue(id, out string switchName);
            if (switchName != null)
                _editor.ShaderProperty(new Rect(rect.xMax - 25f, rect.y + 5f, 20f, 18f), Property(switchName), GUIContent.none);
            if (!next) return;
            GUILayout.Space(4f);
            using var enabled = new EditorGUI.DisabledScope(switchName != null && IsOff(switchName));
            if (id == "surfaceInputs") { DrawPbr(); return; }
            foreach (string name in ClothPropertyLabels.Groups[id])
            {
                if (name == switchName || name.StartsWith("_Stencil") || name.StartsWith("_OutlineStencil") || !Visible(name)) continue;
                string parent = ParentSwitch(name);
                using var nested = new EditorGUI.DisabledScope(parent != null && IsOff(parent) || name.StartsWith("_PlanarReflection") && IsOff("_EnvironmentReflections"));
                DrawProperty(name);
            }
            if (id == "rendering")
            {
                using (new EditorGUI.DisabledScope(!Property("_QueueControl").hasMixedValue && Property("_QueueControl").floatValue < .5f))
                    _editor.RenderQueueField();
                DrawStencil("_Stencil", Text("表面模板", "Surface Stencil"));
                DrawStencil("_OutlineStencil", Text("描边模板", "Outline Stencil"));
                _editor.EnableInstancingField();
                _editor.DoubleSidedGIField();
            }
        }

        private void DrawStencil(string prefix, string title)
        {
            string key = StatePrefix + ((Material)_editor.target).shader.name + prefix;
            bool open = SessionState.GetBool(key, false);
            bool changed = GUI.changed;
            bool next = EditorGUILayout.Foldout(open, title, true);
            GUI.changed = changed;
            if (next != open) SessionState.SetBool(key, next);
            if (next)
                foreach (string suffix in new[] { "Ref", "ReadMask", "WriteMask", "Comp", "Pass", "Fail", "ZFail" }) DrawProperty(prefix + suffix);
        }

        private bool Visible(string name)
        {
            bool objectWidth = Property("_OutlineWidthMode").hasMixedValue || Property("_OutlineWidthMode").floatValue > .5f;
            if (name == "_OutlineFixWidth" || name == "_OutlineWidthMask" || name == "_OutlineZBias" || name == "_OutlineZBiasMask") return objectWidth;
            if (name == "_OutlineDepthBias" || name == "_OutlineMask" || name == "_OutlineMaskStrength") return Property("_OutlineWidthMode").hasMixedValue || !objectWidth;
            if (name == "_Cutoff") return Property("_SurfaceMode").hasMixedValue || Property("_SurfaceMode").floatValue > .5f;
            if (name == "_OutlineCoverageMap") return Property("_SurfaceMode").hasMixedValue || Property("_SurfaceMode").floatValue > .5f;
            if (name == "_OutlineCutoff") return Property("_SurfaceMode").hasMixedValue || Property("_SurfaceMode").floatValue > 1.5f
                || Property("_SurfaceMode").floatValue > .5f && (Property("_OutlineCoverageMap").hasMixedValue || Property("_OutlineCoverageMap").textureValue != null);
            if (name == "_AlphaMask" || name == "_AlphaMaskScale" || name == "_AlphaMaskValue") return !IsOff("_AlphaMaskMode");
            if (name == "_TransparentHoCoverage" || name == "_UseHoOIT") return Property("_SurfaceMode").hasMixedValue || Property("_SurfaceMode").floatValue > 1.5f;
            return true;
        }

        private static string ParentSwitch(string name)
        {
            switch (name)
            {
                case "_AODarkColor": case "_AODarkStrength": return "_UseAODarkening";
                case "_SilkStrength": case "_SilkAnisotropy": case "_SilkViewShift": return "_UseSilk";
                case "_EnvironmentReflectionStrength": case "_ProbeReflections": case "_UsePlanarReflection": return "_EnvironmentReflections";
                case "_PlanarReflectionStrength": case "_PlanarReflectionMinSmoothness": case "_PlanarReflectionTint": return "_UsePlanarReflection";
                case "_LightRimStrength": return "_UseLightRim";
                default: return null;
            }
        }

        private void DrawPbr()
        {
            DrawProperty("_BumpMap"); DrawProperty("_BumpScale"); DrawProperty("_FlipNormal");
            DrawProperty("_PBRInputMode");
            MaterialProperty mode = Property("_PBRInputMode");
            if (mode.hasMixedValue || mode.floatValue > .5f) DrawProperty("_PBRMap");
            if (mode.hasMixedValue || mode.floatValue < .5f)
            {
                DrawProperty("_MetallicGlossMap"); DrawProperty("_ReflectanceTex"); DrawProperty("_SmoothnessTex");
            }
            bool metalMap = false, metalValue = false, smoothMap = false, smoothValue = false;
            foreach (Object target in _editor.targets)
            {
                var material = (Material)target;
                bool packed = material.GetFloat("_PBRInputMode") > .5f;
                bool m = HasTexture(material, packed ? "_PBRMap" : "_MetallicGlossMap");
                bool s = HasTexture(material, packed ? "_PBRMap" : "_SmoothnessTex");
                metalMap |= m; metalValue |= !m; smoothMap |= s; smoothValue |= !s;
            }
            if (metalValue) DrawProperty("_Metallic");
            if (metalMap) DrawProperty("_MetallicMapScale");
            DrawProperty("_Reflectance");
            if (smoothValue) DrawProperty("_Smoothness");
            if (smoothMap) DrawProperty("_SmoothnessMapScale");
            DrawProperty("_GSAAStrength");
        }

        private void DrawProperty(string name)
        {
            MaterialProperty property = Property(name);
            string label = !_english && ClothPropertyLabels.Chinese.TryGetValue(name, out string chinese) ? chinese : property.displayName;
            var content = new GUIContent(label, Tooltip(name));
            if (property.type == MaterialProperty.PropType.Texture)
            {
                string key = StatePrefix + "Texture." + name;
                bool canScale = (property.propertyFlags & ShaderPropertyFlags.NoScaleOffset) == 0;
                bool show = canScale && SessionState.GetBool(key, false);
                using (new EditorGUILayout.HorizontalScope())
                {
                    _editor.TexturePropertySingleLine(content, property);
                    if (canScale)
                    {
                        _textureTransform ??= new GUIContent("ST");
                        _textureTransform.tooltip = Text("平铺与偏移", "Tiling and Offset");
                        bool changed = GUI.changed;
                        bool next = GUILayout.Toggle(show, _textureTransform, EditorStyles.miniButton, GUILayout.Width(24f), GUILayout.Height(18f));
                        GUI.changed = changed;
                        if (next != show) { show = next; SessionState.SetBool(key, show); }
                    }
                }
                if (show) _editor.TextureScaleOffsetProperty(property);
            }
            else if (EnumLabels.TryGetValue(name, out string[][] labels))
            {
                Rect rect = EditorGUILayout.GetControlRect();
                MaterialEditor.BeginProperty(rect, property);
                using (new EditorGUI.MixedValueScope(property.hasMixedValue))
                {
                    EditorGUI.BeginChangeCheck();
                    int value = EditorGUI.Popup(rect, content, property.hasMixedValue ? -1 : Mathf.RoundToInt(property.floatValue), System.Array.ConvertAll(labels[_english ? 1 : 0], item => new GUIContent(item)));
                    if (EditorGUI.EndChangeCheck() && value >= 0)
                    {
                        _editor.RegisterPropertyChangeUndo(label);
                        property.floatValue = value;
                    }
                }
                MaterialEditor.EndProperty();
            }
            else if (name.EndsWith("Range"))
            {
                Rect rect = EditorGUILayout.GetControlRect();
                MaterialEditor.BeginProperty(rect, property);
                using (new EditorGUI.MixedValueScope(property.hasMixedValue))
                {
                    Vector4 value = property.vectorValue;
                    EditorGUI.BeginChangeCheck();
                    Vector2 range = EditorGUI.Vector2Field(rect, content, new Vector2(value.x, value.y));
                    if (EditorGUI.EndChangeCheck()) { _editor.RegisterPropertyChangeUndo(label); property.vectorValue = new Vector4(range.x, range.y, value.z, value.w); }
                }
                MaterialEditor.EndProperty();
            }
            else _editor.ShaderProperty(property, content);
        }

        private string Tooltip(string name)
        {
            switch (name)
            {
                case "_Reflectance": return Text("非金属正入射反射率，线性绝对值；权重图 R 与此值相乘。常用 0.04。", "Absolute linear dielectric reflectance at normal incidence, multiplied by the R weight map. Typical: 0.04.");
                case "_PBRMap": return Text("线性数据：RGBA = 金属度 / F0 权重 / AO / 光滑度。", "Linear data: RGBA = metallic / dielectric F0 weight / AO / smoothness.");
                case "_SpecularStrength": return Text("只缩放直接高光，不控制环境反射。", "Scales direct specular only; environment reflection is independent.");
                case "_UseSilk": return Text("需要有效网格切线；丝向直接高光与基础 GGX 可叠加。", "Requires a valid mesh tangent frame; adds directional direct highlights alongside optional GGX.");
                case "_OutlineWidth": return Text("像素模式为屏幕像素；物体模式每单位为 0.01 物体单位，可原值迁移旧描边。", "Pixels in screen mode; each saved unit is 0.01 object units in object mode, preserving source widths.");
                case "_OutlineFixWidth": return Text("物体模式：乘以 lerp(1, saturate(相机距离), 补偿)。", "Object mode: multiply by lerp(1, saturate(camera distance), compensation).");
                case "_OutlineZBias": return Text("物体单位；沿物体空间视线远离相机偏移。", "Object units, displaced away from the camera along the object-space view direction.");
                case "_OutlineWidthMask": case "_OutlineZBiasMask": return Text("线性 R；使用主色的 UV0 平铺和偏移，固定线性重复采样。", "Linear R; uses Base Map transformed UV0 and linear-repeat sampling.");
                case "_OutlineVertexR2Width": return Text("RGBA：RGB 为切线空间方向，A 为宽度；GD 不可用时回退网格法线和完整宽度。", "RGBA uses tangent-space RGB direction and A width. Unavailable GeometryData falls back to mesh normal and full width.");
                case "_OutlineDeleteMesh": return Text("裁掉插值宽度为零的描边片元；不生成无效顶点。", "Discards zero interpolated-width outline fragments without generating invalid vertices.");
                case "_OutlineCoverageMap": return Text("线性 R，独立 UV0 平铺与偏移。绑定后替代表面覆盖，仍乘描边颜色 A；未绑定时使用表面覆盖。", "Linear R with its own UV0 transform. Replaces surface coverage when assigned, then multiplies Outline Color alpha; otherwise uses surface coverage.");
                case "_OutlineCutoff": return Text("透明壳至少裁掉低于 0.001 的覆盖；绑定独立覆盖图时也用于裁切壳。", "Transparent shells use a minimum 0.001 cutoff; also controls cutout shells with an assigned coverage map.");
                case "_RealtimeAOMask": return Text("线性 R；使用主色变换后的 UV0，只调制实时 AO 权重。", "Linear R at Base Map transformed UV0; affects realtime AO weight only.");
                case "_TransparentHoCoverage": return Text("发布透明前层几何与身份，不代表光学不透明度。", "Publishes front-layer geometry and identity, not optical opacity.");
                default: return string.Empty;
            }
        }

        public override void ValidateMaterial(Material material) => SyncMaterial(material);
        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            SyncMaterial(material);
        }

        // Explicit authoring/import/migration entry point; never called by a passive repaint.
        public static void SyncMaterial(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != "HoShader/Cloth URP") return;
            float Flag(string name) => HasTexture(material, name) ? 1f : 0f;
            SetVector(material, "_PBRMapFlags", new Vector4(Flag("_PBRMap"), Flag("_MetallicGlossMap"), Flag("_ReflectanceTex"), Flag("_SmoothnessTex")));
            SetVector(material, "_HoTesionMaps", new Vector4(Flag("_HoTesionStretchBaseColor"), Flag("_HoTesionCompressionBaseColor"), Flag("_HoTesionStretchNormal"), Flag("_HoTesionCompressionNormal")));
            SetFloat(material, "_UseOutlineCoverageMap", Flag("_OutlineCoverageMap"));
            bool cutout = material.GetFloat("_SurfaceMode") > .5f && material.GetFloat("_SurfaceMode") < 1.5f;
            bool transparent = material.GetFloat("_SurfaceMode") >= 1.5f;
            Keyword(material, "_ALPHATEST_ON", cutout);
            Keyword(material, "_SURFACE_TYPE_TRANSPARENT", transparent);
            Keyword(material, "_HO_GD_OUTLINE", material.GetFloat("_OutlineVertexR2Width") > 2.5f);
            Keyword(material, "_HO_GD_TENSION", material.GetFloat("_HoTesionEnabled") > .5f);
            Keyword(material, "_CLOTH_HO_SHADOWS", material.GetFloat("_UseHoShadowCast") > .5f);
            SetFloat(material, "_SrcBlend", (float)BlendMode.One);
            SetFloat(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloat(material, "_ZWrite", transparent ? 0f : 1f);
            string renderType = transparent ? "Transparent" : cutout ? "TransparentCutout" : "Opaque";
            if (material.GetTag("RenderType", false) != renderType) material.SetOverrideTag("RenderType", renderType);
            if (material.GetFloat("_QueueControl") < .5f)
            {
                int queue = (transparent ? 3000 : cutout ? 2450 : 2000) + Mathf.RoundToInt(material.GetFloat("_QueueOffset"));
                if (material.renderQueue != queue) material.renderQueue = queue;
            }
            SetFloat(material, "_HoOITMaterialQueue", material.renderQueue);
            Pass(material, "ShadowCaster", material.GetFloat("_CastShadows") > .5f);
            Pass(material, "HoOIT", transparent && material.GetFloat("_UseHoOIT") > .5f);
            Pass(material, "DepthOnly", !transparent);
            Pass(material, "DepthNormalsOnly", !transparent);
            Pass(material, "MotionVectors", !transparent);
            Pass(material, "HoSurfaceBuffer", !transparent);
            Pass(material, "HoSurfaceSemantic", !transparent);
            Pass(material, "HoSurfaceCorrelatedV1", !transparent);
            bool outline = material.GetFloat("_OutlineEnabled") > .5f;
            Pass(material, "SRPDefaultUnlit", outline);
            Pass(material, "HoGeometryBufferOutlineNormalDepth", outline && (!transparent || material.GetFloat("_TransparentHoCoverage") > .5f));
            SetFloat(material, "_ClothMaterialVersion", 1f);
        }

        private static bool HasTexture(Material material, string name) => material.GetTexture(name) != null;
        private static void SetFloat(Material material, string name, float value) { if (material.GetFloat(name) != value) material.SetFloat(name, value); }
        private static void SetVector(Material material, string name, Vector4 value) { if (material.GetVector(name) != value) material.SetVector(name, value); }
        private static void Keyword(Material material, string name, bool enabled) { if (material.IsKeywordEnabled(name) != enabled) material.SetKeyword(new LocalKeyword(material.shader, name), enabled); }
        private static void Pass(Material material, string name, bool enabled) { if (material.GetShaderPassEnabled(name) != enabled) material.SetShaderPassEnabled(name, enabled); }
    }
}
