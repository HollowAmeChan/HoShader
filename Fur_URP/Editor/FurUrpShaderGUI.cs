using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.FurURP.Editor
{
    /// <summary>Shared small inspector; properties determine which controls are available.</summary>
    public sealed class FurUrpShaderGUI : ShaderGUI
    {
        private const string LanguageKey = "HoShader.GUI.Language.English";
        private MaterialEditor editor;
        private readonly Dictionary<string, MaterialProperty> properties = new Dictionary<string, MaterialProperty>();
        private bool English => EditorPrefs.GetBool(LanguageKey, false);
        private string T(string zh, string en) => English ? en : zh;

        private static readonly Dictionary<string, string> EnglishLabels = new Dictionary<string, string>
        {
            {"_BaseMap", "Color Map"}, {"_BaseColor", "Color"}, {"_NormalMap", "Base Normal"},
            {"_NormalScale", "Normal Strength"}, {"_DensityMap", "Density Map"}, {"_FurDensity", "Density"},
            {"_LengthMap", "Length Map"}, {"_FurLength", "Length (meters)"}, {"_LayerCount", "Shell Layers"},
            {"_FurTiling", "Root Frequency"}, {"_FurWidth", "Fiber Width"}, {"_LengthVariation", "Length Variation"},
            {"_TipTaper", "Tip Taper"}, {"_Seed", "Random Seed"}, {"_DirectionMap", "Direction Map"},
            {"_DirectionStrength", "Direction Strength"}, {"_FurDirection", "Tangent-space Direction"},
            {"_DirectionRandom", "Direction Randomness"},
            {"_Bend", "Bend"}, {"_Gravity", "Droop"}, {"_TipColor", "Tip Color"},
            {"_TipColorStrength", "Root-to-tip Tint"}, {"_RoughnessMap", "Roughness Map"},
            {"_Roughness", "Roughness"}, {"_SpecularStrength", "Specular Strength"},
            {"_SheenStrength", "Soft Sheen"}, {"_TransmissionMap", "Transmission Map"},
            {"_Transmission", "Transmission"}, {"_RootOcclusion", "Root Occlusion"},
            {"_ReceiveShadows", "Receive Shadows"}, {"_CoverageCutoff", "Coverage Cutoff"},
            {"_AlphaToCoverage", "Alpha to Coverage"}, {"_Cull", "Culling"}
        };

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] materialProperties)
        {
            editor = materialEditor;
            properties.Clear();
            foreach (MaterialProperty property in materialProperties) properties[property.name] = property;
            bool wide = EditorGUIUtility.wideMode;
            int indent = EditorGUI.indentLevel;
            EditorGUIUtility.wideMode = true;
            try
            {
                DrawHeader();
                EditorGUI.BeginChangeCheck();
                Section("surface", "颜色与基底", "Color & Base", () =>
                {
                    Texture("_BaseMap", "_BaseColor");
                    Texture("_NormalMap", "_NormalScale");
                    Property("_TipColor"); Property("_TipColorStrength");
                }, true);
                Section("shape", "绒毛形态", "Fuzz Shape", () =>
                {
                    Texture("_DensityMap", "_FurDensity");
                    Texture("_LengthMap", "_FurLength");
                    Property("_FurTiling"); Property("_FurWidth");
                    Property("_LengthVariation"); Property("_TipTaper"); Property("_Seed");
                }, true, "_EnableFuzz");
                Section("flow", "毛流与弯曲", "Flow & Bend", () =>
                {
                    Texture("_DirectionMap", "_DirectionStrength");
                    DrawDirection(); Property("_DirectionRandom"); Property("_Bend"); Property("_Gravity");
                });
                Section("lighting", "绒毛光照", "Fuzz Lighting", () =>
                {
                    Texture("_RoughnessMap", "_Roughness");
                    Property("_SpecularStrength"); Property("_SheenStrength");
                    Texture("_TransmissionMap", "_Transmission");
                    Property("_RootOcclusion"); Property("_ReceiveShadows");
                }, true, "_EnableFuzzLighting");
                Section("render", "渲染与调试", "Rendering & Debug", () =>
                {
                    DrawLayerCount(); Property("_CoverageCutoff");
                    Property("_AlphaToCoverage"); Property("_Cull"); DrawDebug();
                    editor.EnableInstancingField(); editor.RenderQueueField();
                    if (GUILayout.Button(T("为所选物体扩展绒毛剔除范围", "Pad fuzz bounds on selected objects"))) AddBounds();
                });
                if (EditorGUI.EndChangeCheck())
                    foreach (UnityEngine.Object target in editor.targets) FurMaterialUtility.Validate(target as Material);
            }
            finally { EditorGUIUtility.wideMode = wide; EditorGUI.indentLevel = indent; EditorGUI.showMixedValue = false; }
        }

        private void DrawHeader()
        {
            Rect rect = EditorGUILayout.GetControlRect(false, 32);
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(0.12f, 0.14f, 0.17f) : new Color(0.86f, 0.88f, 0.9f));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4, rect.height), new Color(0.24f, 0.54f, 0.88f));
            GUI.Label(new Rect(rect.x + 12, rect.y + 6, rect.width - 92, 20), T("HoShader 绒毛 URP", "HoShader Fuzz URP"), EditorStyles.boldLabel);
            bool beforeLanguage = GUI.changed;
            if (GUI.Button(new Rect(rect.xMax - 67, rect.y + 4, 62, 22), English ? "EN / 中" : "中 / EN", EditorStyles.miniButton))
            {
                EditorPrefs.SetBool(LanguageKey, !English);
                editor.Repaint();
            }
            GUI.changed = beforeLanguage;
        }

        private void Section(string id, string zh, string en, Action draw, bool defaultOpen = false, string toggleName = null)
        {
            string state = "HoShader.FurGUI." + ((Material)editor.target).shader.name + "." + id;
            bool open = SessionState.GetBool(state, defaultOpen);
            properties.TryGetValue(toggleName ?? "", out MaterialProperty toggle);
            EditorGUILayout.Space(3);
            Rect rect = EditorGUILayout.GetControlRect(false, 28);
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(0.235f, 0.235f, 0.235f) : new Color(0.86f, 0.86f, 0.86f));
            Rect arrow = new Rect(rect.x + 3, rect.y + 3, 16, 18);
            bool beforeFoldout = GUI.changed;
            bool nextOpen = EditorGUI.Foldout(arrow, open, GUIContent.none, true);
            GUI.changed = beforeFoldout;
            float labelX = rect.x + 23;
            Rect toggleRect = new Rect(labelX, rect.y + 3, 17, 18);
            bool enabled = toggle == null || toggle.floatValue > 0.5f;
            if (toggle != null)
            {
                EditorGUI.showMixedValue = toggle.hasMixedValue;
                EditorGUI.BeginChangeCheck();
                bool nextEnabled = EditorGUI.Toggle(toggleRect, enabled);
                if (EditorGUI.EndChangeCheck())
                {
                    editor.RegisterPropertyChangeUndo(T(zh, en));
                    toggle.floatValue = nextEnabled ? 1 : 0;
                    enabled = nextEnabled;
                    foreach (UnityEngine.Object target in editor.targets) FurMaterialUtility.Validate(target as Material);
                }
                EditorGUI.showMixedValue = false;
                labelX += 21;
            }
            Rect menuRect = new Rect(rect.xMax - 25, rect.y + 3, 22, 18);
            GUI.Label(new Rect(labelX, rect.y + 3, menuRect.x - labelX - 3, 18), T(zh, en), EditorStyles.boldLabel);
            bool beforeMenu = GUI.changed;
            bool openMenu = GUI.Button(menuRect, "⋮", EditorStyles.miniButton);
            GUI.changed = beforeMenu;
            if (openMenu)
            {
                GenericMenu menu = new GenericMenu();
                menu.AddItem(new GUIContent(T("重置本组", "Reset section")), false, () => ResetGroup(id));
                if (toggle != null)
                    menu.AddItem(new GUIContent(T("关闭本组", "Disable section")), false, () => SetToggle(toggleName, false));
                menu.ShowAsContext();
            }
            Event evt = Event.current;
            if (evt.type == EventType.MouseDown && evt.button == 0 && rect.Contains(evt.mousePosition)
                && !arrow.Contains(evt.mousePosition) && !(toggle != null && toggleRect.Contains(evt.mousePosition)) && !menuRect.Contains(evt.mousePosition))
            { nextOpen = !open; evt.Use(); }
            SessionState.SetBool(state, nextOpen);
            if (!nextOpen) return;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            using (new EditorGUI.DisabledScope(toggle != null && !toggle.hasMixedValue && !enabled)) draw();
        }

        private void Property(string name)
        {
            if (!properties.TryGetValue(name, out MaterialProperty property)) return;
            GUIContent label = new GUIContent(Label(property), Hint(name));
            if (TrySoftRange(name, out Vector2 range)) SoftSlider(property, label, range);
            else editor.ShaderProperty(property, label);
        }
        private string Label(MaterialProperty property) => English && EnglishLabels.TryGetValue(property.name, out string en) ? en : property.displayName;
        private void Texture(string name, string extra)
        {
            if (!properties.TryGetValue(name, out MaterialProperty map)) return;
            properties.TryGetValue(extra, out MaterialProperty property);
            bool scalar = property != null && (property.propertyType == ShaderPropertyType.Float || property.propertyType == ShaderPropertyType.Range);
            bool canScale = (map.propertyFlags & ShaderPropertyFlags.NoScaleOffset) == 0;
            string key = "HoShader.FurGUI.Texture." + ((Material)editor.target).shader.name + "." + name;
            bool open = canScale && SessionState.GetBool(key, false);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (scalar) editor.TexturePropertySingleLine(new GUIContent(Label(map)), map);
                else editor.TexturePropertySingleLine(new GUIContent(Label(map), Hint(extra)), map, property);
                if (canScale)
                {
                    bool changed = GUI.changed;
                    bool next = GUILayout.Toggle(open, "ST", EditorStyles.miniButton, GUILayout.Width(24f), GUILayout.Height(18f));
                    GUI.changed = changed;
                    if (next != open) { open = next; SessionState.SetBool(key, open); }
                }
            }
            if (scalar) Property(extra);
            if (open) editor.TextureScaleOffsetProperty(map);
        }
        // These ranges guide dragging only. The adjacent numeric field stays extensible.
        private static bool TrySoftRange(string name, out Vector2 range)
        {
            switch (name)
            {
                case "_FurLength": range = new Vector2(0, 0.02f); return true;
                case "_FurDensity": range = new Vector2(0, 2); return true;
                case "_FurTiling": range = new Vector2(1, 512); return true;
                case "_FurWidth": range = new Vector2(0, 1); return true;
                case "_TipTaper": range = new Vector2(0, 4); return true;
                case "_DirectionRandom": range = new Vector2(0, 3); return true;
                case "_Bend": range = new Vector2(-1, 2); return true;
                case "_Gravity": range = new Vector2(-1, 1); return true;
                case "_NormalScale": case "_DirectionStrength": range = new Vector2(0, 2); return true;
                case "_SpecularStrength": range = new Vector2(0, 2); return true;
                case "_SheenStrength": range = new Vector2(0, 1); return true;
                default: range = default; return false;
            }
        }
        private void SoftSlider(MaterialProperty property, GUIContent label, Vector2 range)
        {
            float value = property.floatValue;
            if (float.IsNaN(value) || float.IsInfinity(value)) value = 0;
            float min = Mathf.Min(range.x, value), max = Mathf.Max(range.y, value);
            Rect rect = EditorGUILayout.GetControlRect();
            EditorGUI.showMixedValue = property.hasMixedValue;
            Rect controls = EditorGUI.PrefixLabel(rect, label);
            float fieldWidth = Mathf.Min(76f, controls.width * 0.42f);
            Rect field = new Rect(controls.xMax - fieldWidth, controls.y, fieldWidth, controls.height);
            Rect slider = new Rect(controls.x, controls.y + 3, Mathf.Max(1, controls.width - fieldWidth - 6), controls.height - 6);
            EditorGUI.BeginChangeCheck();
            float next = GUI.HorizontalSlider(slider, value, min, max);
            next = EditorGUI.FloatField(field, next);
            if (EditorGUI.EndChangeCheck() && !float.IsNaN(next) && !float.IsInfinity(next))
            {
                editor.RegisterPropertyChangeUndo(label.text);
                property.floatValue = next;
            }
            EditorGUI.showMixedValue = false;
        }
        private string Hint(string name)
        {
            switch (name)
            {
                case "_FurDensity": return T("1 对应三组毛根覆盖；更大值继续加密，高密度通过频率加密控制查询成本。", "1 fills three root sets; higher values add density. Very dense fur increases frequency within a fixed lookup budget.");
                case "_FurLength": return T("世界尺寸，单位米；常用短绒毛约 0.001–0.02，可输入更大值。", "World-space meters. Typical short fuzz: 0.001–0.02; larger values are allowed.");
                case "_FurTiling": return T("每 UV 单位的毛根频率，常用参考 64–512，无固定上限。", "Roots per UV unit. Typical reference: 64–512; no fixed upper limit.");
                case "_FurWidth": return T("相对毛根间距的粗细，常用参考 0.1–0.9；0 不显示毛丝。", "Width relative to root spacing. Typical reference: 0.1–0.9; 0 hides fibers.");
                case "_DirectionRandom": return T("逐毛根的稳定随机朝向，0 关闭；较大值逐渐接近最大扰动，查询成本有固定预算。", "Stable per-root direction variation; 0 disables it. Large values approach full variation with bounded lookup work.");
                default: return "";
            }
        }
        private void DrawDirection()
        {
            if (!properties.TryGetValue("_FurDirection", out MaterialProperty direction)) return;
            EditorGUI.showMixedValue = direction.hasMixedValue;
            Vector4 value = direction.vectorValue;
            EditorGUI.BeginChangeCheck();
            Vector3 next = EditorGUILayout.Vector3Field(T("切线空间方向", "Tangent-space Direction"), new Vector3(value.x, value.y, value.z));
            if (EditorGUI.EndChangeCheck()) { editor.RegisterPropertyChangeUndo("Fur direction"); direction.vectorValue = new Vector4(next.x, next.y, next.z, 0); }
            EditorGUI.showMixedValue = false;
        }
        private void DrawLayerCount()
        {
            if (!properties.TryGetValue("_LayerCount", out MaterialProperty layers)) return;
            EditorGUI.showMixedValue = layers.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int next = EditorGUILayout.IntSlider(new GUIContent(T("Shell 层数", "Shell Layers"),
                T("当前几何路径容量为 1–255 层；密度另由疏密参数控制。", "Geometry capacity: 1–255 layers. Density is controlled separately.")), Mathf.RoundToInt(layers.floatValue), 1, 255);
            if (EditorGUI.EndChangeCheck())
            { editor.RegisterPropertyChangeUndo("Fuzz layers"); layers.floatValue = Mathf.Clamp(next, 1, 255); }
            EditorGUI.showMixedValue = false;
        }
        private void DrawDebug()
        {
            if (!properties.TryGetValue("_DebugMode", out MaterialProperty property)) return;
            string[] names = English ? new[] {"Off", "Density", "Length", "Flow", "Layer Height", "Roughness", "Transmission", "Direct Light", "Indirect Light"}
                : new[] {"关闭", "疏密", "长度", "毛流", "层高", "粗糙度", "透光度", "直接光", "间接光"};
            EditorGUI.showMixedValue = property.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int next = EditorGUILayout.Popup(T("分项调试", "Debug View"), Mathf.Clamp((int)property.floatValue, 0, names.Length - 1), names);
            if (EditorGUI.EndChangeCheck()) { editor.RegisterPropertyChangeUndo("Fuzz debug"); property.floatValue = next; }
            EditorGUI.showMixedValue = false;
        }

        private void SetToggle(string name, bool enabled)
        {
            Undo.RecordObjects(editor.targets, "Fuzz component");
            foreach (UnityEngine.Object target in editor.targets)
            {
                Material material = target as Material;
                material.SetFloat(name, enabled ? 1 : 0); FurMaterialUtility.Validate(material); EditorUtility.SetDirty(material);
            }
        }
        private void ResetGroup(string id)
        {
            string[] names;
            switch (id)
            {
                case "surface": names = new[] {"_BaseMap", "_BaseColor", "_NormalMap", "_NormalScale", "_TipColor", "_TipColorStrength"}; break;
                case "shape": names = new[] {"_EnableFuzz", "_DensityMap", "_FurDensity", "_LengthMap", "_FurLength", "_FurTiling", "_FurWidth", "_LengthVariation", "_TipTaper", "_Seed"}; break;
                case "flow": names = new[] {"_DirectionMap", "_DirectionStrength", "_FurDirection", "_DirectionRandom", "_Bend", "_Gravity"}; break;
                case "lighting": names = new[] {"_EnableFuzzLighting", "_RoughnessMap", "_Roughness", "_SpecularStrength", "_SheenStrength", "_TransmissionMap", "_Transmission", "_RootOcclusion", "_ReceiveShadows"}; break;
                default: names = new[] {"_LayerCount", "_CoverageCutoff", "_AlphaToCoverage", "_Cull", "_DebugMode"}; break;
            }
            Undo.RecordObjects(editor.targets, "Reset fuzz section");
            foreach (UnityEngine.Object target in editor.targets)
            {
                Material material = target as Material;
                Material defaults = new Material(material.shader);
                try
                {
                    foreach (string name in names)
                    {
                        int index = material.shader.FindPropertyIndex(name);
                        if (index < 0) continue;
                        switch (material.shader.GetPropertyType(index))
                        {
                            case ShaderPropertyType.Texture: material.SetTexture(name, defaults.GetTexture(name)); material.SetTextureScale(name, defaults.GetTextureScale(name)); material.SetTextureOffset(name, defaults.GetTextureOffset(name)); break;
                            case ShaderPropertyType.Color: material.SetColor(name, defaults.GetColor(name)); break;
                            case ShaderPropertyType.Vector: material.SetVector(name, defaults.GetVector(name)); break;
                            default: material.SetFloat(name, defaults.GetFloat(name)); break;
                        }
                    }
                    FurMaterialUtility.Validate(material); EditorUtility.SetDirty(material);
                }
                finally { UnityEngine.Object.DestroyImmediate(defaults); }
            }
        }
        private static void AddBounds()
        {
            foreach (GameObject selected in Selection.gameObjects)
                foreach (Renderer renderer in selected.GetComponentsInChildren<Renderer>(true))
                    if (!renderer.GetComponent<FuzzBounds>()) Undo.AddComponent<FuzzBounds>(renderer.gameObject);
        }
        public override void ValidateMaterial(Material material) => FurMaterialUtility.Validate(material);
        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        { base.AssignNewShaderToMaterial(material, oldShader, newShader); FurMaterialUtility.Validate(material); }
    }
}
