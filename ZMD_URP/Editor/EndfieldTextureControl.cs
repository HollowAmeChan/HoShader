using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMDURP.Editor
{
    /// <summary>Fixed slots; explicit staged assignment never guesses a resource from its filename.</summary>
    internal sealed class EndfieldTextureControl
    {
        private readonly Dictionary<string, Texture> pending = new Dictionary<string, Texture>();
        private string selectionKey = string.Empty, search = string.Empty;
        private int filter;
        private bool details = true;
        private string T(bool english, string zh, string en) => english ? en : zh;

        internal void Draw(MaterialEditor editor, Dictionary<string, MaterialProperty> properties, bool english)
        {
            string key = string.Join(",", editor.targets.Select(t => t.GetInstanceID()));
            if (key != selectionKey) { pending.Clear(); selectionKey = key; }
            EndfieldTextureRegistry.Document registry;
            try { registry = EndfieldTextureRegistry.Read(); }
            catch (Exception error) { EditorGUILayout.HelpBox(error.Message, MessageType.Error); return; }
            int family = properties.TryGetValue("_MaterialType", out var type) && !type.hasMixedValue
                ? Mathf.RoundToInt(type.floatValue) : -1;
            EditorGUILayout.HelpBox(T(english,
                "固定槽位由同一份纹理注册表维护。当前绑定只读；把资源放入候选后显式应用，可多选材质并撤销。此操作不修改纹理导入、ST、开关、关键词或渲染状态。缺槽不等于缺效果，关闭分支也可能保留原始资源。",
                "Fixed slots share the maintained registry. Stage a candidate and apply explicitly, with multi-material Undo. Assignment preserves import settings, ST, toggles, keywords and render state. Empty or inactive slots do not by themselves indicate a missing effect."), MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                search = EditorGUILayout.TextField(new GUIContent(T(english, "筛选槽位", "Find slot")), search);
                if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(24))) search = string.Empty;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                filter = GUILayout.Toolbar(filter, english ? new[] { "This family", "All slots", "Assigned" } : new[] { "当前家族", "全部固定槽", "已绑定" });
                details = GUILayout.Toggle(details, T(english, "通道说明", "Details"), EditorStyles.miniButton, GUILayout.Width(72));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(pending.Count == 0))
                {
                    if (GUILayout.Button(T(english, "应用全部候选", "Apply all candidates"))) Apply(editor, null);
                    if (GUILayout.Button(T(english, "清空候选", "Clear candidates"))) pending.Clear();
                }
                if (GUILayout.Button(T(english, "纹理表", "Registry"))) EndfieldTextureRegistry.OpenDocument("TextureRegistry.md");
                if (GUILayout.Button(T(english, "资源流程", "Workflow"))) EndfieldTextureRegistry.OpenDocument("TextureWorkflow.md");
            }
            int visible = 0;
            foreach (var slot in registry.slots)
            {
                if (!editor.targets.OfType<Material>().Any(m => m.shader != null && m.shader.name == slot.shader)) continue;
                if (!properties.TryGetValue(slot.property, out var property)) continue;
                if (filter == 0 && !slot.AppliesTo(family)) continue;
                if (filter == 2 && !property.hasMixedValue && property.textureValue == null) continue;
                string terms = slot.property + " " + slot.labelZh + " " + slot.labelEn + " " + string.Join(" ", slot.originalProperties ?? Array.Empty<string>());
                if (!string.IsNullOrWhiteSpace(search) && terms.IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) < 0) continue;
                visible++;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(new GUIContent(slot.id + "  " + slot.Label(english), slot.property), EditorStyles.boldLabel);
                        GUILayout.Label(slot.colorSpace + " · " + Status(slot.status, english), EditorStyles.miniLabel, GUILayout.MaxWidth(185));
                    }
                    EditorGUILayout.SelectableLabel(slot.property + " ← " + string.Join(" / ", slot.originalProperties ?? Array.Empty<string>()), EditorStyles.miniLabel, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                    bool oldMixed = EditorGUI.showMixedValue;
                    EditorGUI.showMixedValue = property.hasMixedValue;
                    using (new EditorGUI.DisabledScope(true)) EditorGUILayout.ObjectField(T(english, "当前", "Current"), property.textureValue, typeof(Texture2D), false);
                    EditorGUI.showMixedValue = oldMixed;
                    bool staged = pending.TryGetValue(slot.id, out Texture candidate);
                    EditorGUI.BeginChangeCheck();
                    var selected = EditorGUILayout.ObjectField(T(english, "候选", "Candidate"), candidate, typeof(Texture2D), false) as Texture;
                    if (EditorGUI.EndChangeCheck()) pending[slot.id] = selected;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(T(english, "候选设为空", "Stage empty"), EditorStyles.miniButton)) pending[slot.id] = null;
                        using (new EditorGUI.DisabledScope(!staged))
                        {
                            if (GUILayout.Button(T(english, "撤回候选", "Discard"), EditorStyles.miniButton)) pending.Remove(slot.id);
                            if (GUILayout.Button(T(english, "应用此槽", "Apply slot"), EditorStyles.miniButton)) Apply(editor, slot.id);
                        }
                    }
                    if (staged && candidate == null) EditorGUILayout.LabelField(T(english, "已暂存：清除此槽", "Staged: clear this slot"), EditorStyles.miniLabel);
                    if (details)
                    {
                        EditorGUILayout.LabelField(slot.Channels(english), EditorStyles.wordWrappedMiniLabel);
                        EditorGUILayout.LabelField(slot.Sampling(english), EditorStyles.wordWrappedMiniLabel);
                        if (!string.IsNullOrEmpty(slot.Notes(english))) EditorGUILayout.LabelField(slot.Notes(english), EditorStyles.wordWrappedMiniLabel);
                        string warning = EndfieldTextureRegistry.InspectImport(staged ? candidate : property.textureValue, slot, english);
                        if (!string.IsNullOrEmpty(warning)) EditorGUILayout.HelpBox(warning, MessageType.Warning);
                        Texture shown = staged ? candidate : property.textureValue;
                        if (shown != null) EditorGUILayout.LabelField(shown.width + " × " + shown.height + " · " + shown.graphicsFormat
                            + (shown is Texture2D texture2D ? " · mips " + texture2D.mipmapCount : string.Empty), EditorStyles.miniLabel);
                    }
                }
            }
            EditorGUILayout.LabelField(T(english, "显示 ", "Showing ") + visible + " / " + registry.slots.Length, EditorStyles.miniLabel);
            EditorGUILayout.HelpBox(T(english,
                "相机深度、AO、角色阴影、Rim 遮挡和 Overlay 接收器属于同帧 Feature 输入，由组件发布，不可拖入这些材质槽。注册表另列 runtimeInputs。中控的颜色空间检查不是 payload / 全 mip 哈希验收。",
                "Camera depth, AO, character shadows, Rim occlusion and Overlay receivers are current-frame Feature inputs published by components, not assignable material slots. They are listed separately as runtimeInputs. Import hints are not payload or full-mip hash validation."), MessageType.None);
        }

        private static string Status(string status, bool english)
        {
            if (status == "source-verified") return english ? "Source verified" : "原生已核对";
            if (status == "source-optional") return english ? "Optional source branch" : "原生可选分支";
            return english ? "Compatibility adapter" : "兼容适配";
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
