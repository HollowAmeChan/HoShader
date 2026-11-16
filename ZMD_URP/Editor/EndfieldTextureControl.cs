using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMDURP.Editor
{
    /// <summary>Compact fixed slots; details and staged replacement are optional.</summary>
    internal sealed class EndfieldTextureControl
    {
        private readonly Dictionary<string, Texture> pending = new Dictionary<string, Texture>();
        private readonly HashSet<string> expanded = new HashSet<string>();
        private string selectionKey = string.Empty, search = string.Empty;
        private int filter;
        private bool stageMode;
        private static string T(bool english, string zh, string en) => english ? en : zh;

        internal void Draw(MaterialEditor editor, Dictionary<string, MaterialProperty> properties, bool english)
        {
            string key = string.Join(",", editor.targets.Select(t => t.GetInstanceID()));
            if (key != selectionKey) { pending.Clear(); selectionKey = key; }
            EndfieldTextureRegistry.Document registry;
            try { registry = EndfieldTextureRegistry.Read(); }
            catch (Exception error) { EditorGUILayout.HelpBox(error.Message, MessageType.Error); return; }
            int family = properties.TryGetValue("_MaterialType", out var type) && !type.hasMixedValue
                ? Mathf.RoundToInt(type.floatValue) : -1;
            using (new EditorGUILayout.HorizontalScope())
            {
                search = EditorGUILayout.TextField(GUIContent.none, search, EditorStyles.toolbarSearchField);
                if (!string.IsNullOrEmpty(search) && GUILayout.Button(new GUIContent("×", T(english, "清空筛选", "Clear filter")),
                    EditorStyles.miniButton, GUILayout.Width(20))) search = string.Empty;
                if (GUILayout.Button(T(english, "纹理表", "Registry"), EditorStyles.miniButton, GUILayout.Width(58)))
                    EndfieldTextureRegistry.OpenDocument("TextureRegistry.md");
                if (GUILayout.Button(T(english, "流程", "Workflow"), EditorStyles.miniButton, GUILayout.Width(english ? 65 : 42)))
                    EndfieldTextureRegistry.OpenDocument("TextureWorkflow.md");
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                filter = GUILayout.Toolbar(filter, english ? new[] { "Family", "All", "Assigned" } : new[] { "当前家族", "全部槽位", "已绑定" }, EditorStyles.miniButton);
                bool nextStage = GUILayout.Toggle(stageMode, new GUIContent(T(english, "批量替换", "Batch"),
                    T(english, "先暂存替换，再统一应用；平时直接编辑当前绑定。", "Stage replacements and apply together; otherwise edit current bindings directly.")),
                    EditorStyles.miniButton, GUILayout.Width(english ? 52 : 65));
                // Preserve staged changes when hiding the batch controls.
                if (nextStage != stageMode) stageMode = nextStage;
            }
            if (stageMode || pending.Count > 0)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(T(english, "已暂存 ", "Staged ") + pending.Count, EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(pending.Count == 0))
                    {
                        if (GUILayout.Button(T(english, "应用", "Apply"), EditorStyles.miniButton, GUILayout.Width(54))) Apply(editor, null);
                        if (GUILayout.Button(T(english, "撤回", "Discard"), EditorStyles.miniButton, GUILayout.Width(58))) pending.Clear();
                    }
                }
            }
            EditorGUILayout.Space(3);
            int visible = 0, applicable = 0;
            foreach (var slot in registry.slots)
            {
                if (!editor.targets.OfType<Material>().Any(m => m.shader != null && m.shader.name == slot.shader)) continue;
                if (!properties.TryGetValue(slot.property, out var property)) continue;
                if (slot.AppliesTo(family)) applicable++;
                if (filter == 0 && !slot.AppliesTo(family)) continue;
                if (filter == 2 && !property.hasMixedValue && property.textureValue == null) continue;
                string terms = slot.property + " " + slot.labelZh + " " + slot.labelEn + " " + slot.id + " "
                    + slot.Channels(english) + " " + string.Join(" ", slot.originalProperties ?? Array.Empty<string>());
                if (!string.IsNullOrWhiteSpace(search) && terms.IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) < 0) continue;
                DrawSlot(editor, property, slot, english, ref visible);
            }
            if (visible == 0) EditorGUILayout.LabelField(T(english, "没有匹配的贴图槽位", "No matching texture slots"), EditorStyles.centeredGreyMiniLabel);
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(T(english, "显示 ", "Showing ") + visible + " / " + registry.slots.Length
                    + T(english, "  ·  当前家族 ", "  ·  Family ") + applicable, EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                GUILayout.Label(EndfieldInspectorUI.Info(T(english,
                    "展开箭头查看通道与采样，悬浮槽名查看完整说明。空槽或关闭分支不等于缺效果。相机深度、AO、角色阴影与 Rim 由 Feature 发布，不是可拖入的材质槽。",
                    "Expand a row for channels and sampling, or hover its label. Empty/inactive slots need not mean missing effects. Camera depth, AO, shadows and Rim are Feature inputs, not material slots.")),
                    GUILayout.Width(18), GUILayout.Height(18));
            }
        }

        private void DrawSlot(MaterialEditor editor, MaterialProperty property, EndfieldTextureRegistry.Slot slot, bool english, ref int visible)
        {
            bool open = expanded.Contains(slot.id), staged = pending.TryGetValue(slot.id, out Texture candidate);
            Texture shown = staged ? candidate : property.textureValue;
            string warning = EndfieldTextureRegistry.InspectImport(shown, slot, english);
            string tooltip = slot.property + " ← " + string.Join(" / ", slot.originalProperties ?? Array.Empty<string>())
                + "\n" + slot.Channels(english) + "\n" + slot.Sampling(english) + "\n" + slot.Notes(english);
            if (!string.IsNullOrEmpty(warning)) tooltip += "\n\n" + warning;
            // Keep the registry dense: the expanded body carries long explanations.
            // A rect-based ObjectField keeps the texture thumbnail to one line.
            Rect row = EndfieldInspectorUI.Row(ref visible, 20);
            Rect arrow = new Rect(row.x, row.y + 1, 15, 18);
            bool nextOpen = EditorGUI.Foldout(arrow, open, GUIContent.none);
            if (nextOpen != open) { if (nextOpen) expanded.Add(slot.id); else expanded.Remove(slot.id); open = nextOpen; }
            Rect idRect = new Rect(row.x + 16, row.y + 1, 26, 18);
            GUI.Label(idRect, new GUIContent(staged ? "●" : slot.id, staged ? T(english, "已暂存替换", "Staged replacement") : slot.property), EditorStyles.centeredGreyMiniLabel);
            float labelWidth = Mathf.Clamp(row.width * .37f, 75, 168);
            Rect label = new Rect(idRect.xMax + 3, row.y + 1, labelWidth, 18);
            GUI.Label(label, new GUIContent(slot.Label(english), tooltip), EditorStyles.label);
            Rect field = new Rect(label.xMax + 3, row.y + 1, Mathf.Max(25, row.xMax - label.xMax - 24), 18);
            Rect info = new Rect(row.xMax - 18, row.y + 1, 18, 18);
            if (!string.IsNullOrEmpty(warning))
            {
                GUIContent icon = EditorGUIUtility.IconContent("console.warnicon.sml");
                GUI.Label(info, new GUIContent(icon.image, warning));
            }
            else GUI.Label(info, EndfieldInspectorUI.Info(tooltip));
            bool mixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = !staged && property.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            Texture selected = EditorGUI.ObjectField(field, GUIContent.none, shown, typeof(Texture2D), false) as Texture;
            if (EditorGUI.EndChangeCheck())
            {
                pending[slot.id] = selected;
                if (!stageMode) Apply(editor, slot.id);
            }
            EditorGUI.showMixedValue = mixed;
            if (!open) return;
            using (new EditorGUILayout.VerticalScope(EndfieldInspectorUI.SectionBody))
            {
                EditorGUILayout.SelectableLabel(slot.property + "  ·  " + slot.colorSpace, EditorStyles.miniLabel, GUILayout.Height(18));
                EditorGUILayout.LabelField(slot.Channels(english), EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField(slot.Sampling(english), EditorStyles.wordWrappedMiniLabel);
                if (!string.IsNullOrEmpty(slot.Notes(english))) EditorGUILayout.LabelField(slot.Notes(english), EditorStyles.wordWrappedMiniLabel);
                if (!string.IsNullOrEmpty(warning)) EditorGUILayout.HelpBox(warning, MessageType.Warning);
                if (shown != null) EditorGUILayout.LabelField(shown.width + " × " + shown.height + " · " + shown.graphicsFormat
                    + (shown is Texture2D texture2D ? " · mips " + texture2D.mipmapCount : string.Empty), EditorStyles.miniLabel);
            }
        }

        private void Apply(MaterialEditor editor, string onlySlot)
        {
            var changes = pending.Where(p => onlySlot == null || p.Key == onlySlot).ToArray();
            if (changes.Length == 0) return;
            var slots = EndfieldTextureRegistry.Read().slots.ToDictionary(s => s.id);
            Undo.RecordObjects(editor.targets, "Assign Endfield fixed texture slots");
            foreach (var target in editor.targets)
            {
                if (!(target is Material material)) continue;
                bool changed = false;
                foreach (var pair in changes)
                {
                    if (!slots.TryGetValue(pair.Key, out var slot) || material.shader == null || material.shader.name != slot.shader
                        || !material.HasProperty(slot.property) || material.GetTexture(slot.property) == pair.Value) continue;
                    material.SetTexture(slot.property, pair.Value);
                    changed = true;
                }
                if (changed) EditorUtility.SetDirty(material);
            }
            foreach (var pair in changes) pending.Remove(pair.Key);
            editor.Repaint();
        }
    }
}
