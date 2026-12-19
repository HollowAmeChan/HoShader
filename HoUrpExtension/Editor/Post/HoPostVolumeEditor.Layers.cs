using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static HoPostLayer clipboard;
        private string orderNotice;

        internal static bool CanDrawMask(SerializedProperty element)
        {
            var effect = GetEffect(element);
            Material material = element.FindPropertyRelative("materialOverride").objectReferenceValue as Material;
            Shader shader = element.FindPropertyRelative("shaderOverride").objectReferenceValue as Shader;
            return HoPostLayer.SupportsRegion(effect, material, shader, element.FindPropertyRelative("passIndex").intValue);
        }

        internal static int InsertionIndex(SerializedProperty items, HoPostEffect effect)
        {
            if (!HoPostCatalog.IsRTLightingEffect(effect)) return items.arraySize;
            int i = 0;
            while (i < items.arraySize && HoPostCatalog.IsRTLightingEffect(GetEffect(items.GetArrayElementAtIndex(i)))) i++;
            return i;
        }

        internal static bool RestoreInvalidMove(SerializedProperty items, int previous, int current)
        {
            // Unity has already moved the element when this callback runs.
            bool seenFilter = false;
            for (int i = 0; i < items.arraySize; i++)
            {
                var layer = items.GetArrayElementAtIndex(i);
                if (!HoPostCatalog.IsRTLightingEffect(GetEffect(layer))) seenFilter = true;
                else if (seenFilter)
                {
                    items.MoveArrayElement(current, previous);
                    return true;
                }
            }
            return false;
        }

        private void OnReorder(ReorderableList list, int previous, int current)
        {
            orderNotice = null;
            if (RestoreInvalidMove(layerValues, previous, current))
            {
                list.index = previous;
                orderNotice = "光追混合先于透明物绘制。只能在同一阶段内拖动图层。";
            }
            ApplyLayerListChanges();
        }

        private void AddLayerCommands(GenericMenu menu, SerializedProperty element)
        {
            int index = GetLayerArrayIndex(element);
            var volume = (HoPostVolume)target;
            var source = volume.layers.value[index];
            menu.AddItem(new GUIContent("复制为新图层"), false, () => InsertCopy(source, index + 1));
            menu.AddItem(new GUIContent("复制"), false, () => clipboard = source.Duplicate());
            if (clipboard == null)
                menu.AddDisabledItem(new GUIContent("粘贴为新图层"));
            else
                menu.AddItem(new GUIContent("粘贴为新图层"), false, () => InsertCopy(clipboard));
            menu.AddItem(new GUIContent("保存图层预设…"), false, () => SaveLayer(source));
            menu.AddItem(new GUIContent("从预设添加…"), false, LoadLayer);
        }

        internal void InsertCopy(HoPostLayer source, int index = -1)
        {
            serializedObject.Update();
            var volume = (HoPostVolume)target;
            Undo.RecordObject(volume, "添加后处理图层");
            if (index < 0) index = InsertionIndex(layerValues, source.effect);
            volume.layers.value.Insert(index, source.Duplicate());
            EditorUtility.SetDirty(volume);
            serializedObject.Update();
            layerValues.GetArrayElementAtIndex(index).isExpanded = true;
            Repaint();
        }

        private static void SaveLayer(HoPostLayer source)
        {
            string path = EditorUtility.SaveFilePanelInProject("保存后处理图层", source.effect.ToString(), "asset", "保存为项目中的预设。");
            if (string.IsNullOrEmpty(path)) return;
            var existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing != null && !(existing is HoPostLayerPreset))
            {
                EditorUtility.DisplayDialog("保存预设", "请选择空路径或现有的后处理图层预设。", "确定");
                return;
            }
            var preset = existing as HoPostLayerPreset;
            if (preset == null) preset = CreateInstance<HoPostLayerPreset>();
            else Undo.RecordObject(preset, "更新后处理预设");
            preset.Capture(source);
            if (existing == null) AssetDatabase.CreateAsset(preset, path);
            EditorUtility.SetDirty(preset);
            AssetDatabase.SaveAssetIfDirty(preset);
        }

        private void LoadLayer()
        {
            string path = EditorUtility.OpenFilePanel("加载后处理图层", Application.dataPath, "asset");
            if (string.IsNullOrEmpty(path)) return;
            string relative = FileUtil.GetProjectRelativePath(path);
            var preset = AssetDatabase.LoadAssetAtPath<HoPostLayerPreset>(relative);
            if (preset == null || !preset.IsValid)
            {
                orderNotice = "请选择当前工程中的有效后处理图层预设。";
                return;
            }
            InsertCopy(preset.InstantiateLayer());
        }
    }
}
