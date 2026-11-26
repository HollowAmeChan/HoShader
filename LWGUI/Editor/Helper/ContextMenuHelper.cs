// Copyright (c) Jason Ma

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LWGUI
{
    public static class ContextMenuHelper
    {
	    #region Material Context Menu
		
	    [MenuItem("CONTEXT/Material/Reimport Shader", false, 100)]
	    static void MenuItem_ReimportShader(MenuCommand command)
	    {
		    var mat = command.context as Material;
		    if (mat != null)
		    {
			    var path = AssetDatabase.GetAssetPath(mat.shader);
			    if (!string.IsNullOrEmpty(path))
			    {
				    AssetDatabase.ImportAsset(path);
			    }
		    }
	    }

	    [MenuItem("CONTEXT/Material/Copy Material Name", false, 990)]
	    static void MenuItem_CopyMaterialName(MenuCommand command)
	    {
		    var mat = command.context as Material;
		    if (mat != null)
		    {
			    GUIUtility.systemCopyBuffer = mat.name;
		    }
	    }

	    #endregion
	    
		#region Copy and Paste
		
        private static Material _copiedMaterial;
        private static readonly List<string> _copiedProps = new();
        private static bool _copiedPropertyIsGroup;
        private static uint _copiedValueMask = ToolbarHelper.CopyMaterialValueMaskAll;

        public static void CopyMaterial(Material material)
        {
            if (_copiedMaterial) Object.DestroyImmediate(_copiedMaterial);
            _copiedMaterial = material ? Object.Instantiate(material) : null;
            _copiedProps.Clear();
            _copiedPropertyIsGroup = false;
            _copiedValueMask = ToolbarHelper.CopyMaterialValueMaskAll;
        }

        // Shared by the actual context menu and integration checks. ShowIf controls
        // visibility only: hidden members still belong to the copied component.
        public static void CopyProperty(Material material, PropertyStaticData property)
        {
            CopyMaterial(material);
            CollectPropertyScope(property, _copiedProps);
            _copiedPropertyIsGroup = IsPropertyGroup(property);
        }

        public static void CopyPropertyValues(Material material, PropertyStaticData property)
        {
            CopyProperty(material, property);
            _copiedValueMask &= ~(uint)ToolbarHelper.CopyMaterialValueMask.Texture;
        }

        private static bool IsPropertyGroup(PropertyStaticData property)
            => property.isMain || property.isAdvancedHeader || property.isAdvancedHeaderProperty || property.children.Count > 0;

        private static void CollectPropertyScope(PropertyStaticData property, List<string> names)
        {
            if (!names.Contains(property.name)) names.Add(property.name);
            foreach (string extra in property.extraPropNames)
                if (!names.Contains(extra)) names.Add(extra);
            foreach (var child in property.children) CollectPropertyScope(child, names);
        }

        public static void PastePropertiesToMaterials(LWGUIMetaDatas metaDatas, uint valueMask)
        {
            if (!_copiedMaterial)
            {
                Debug.LogError("LWGUI: Please copy Material Properties first!");
                return;
            }
            var editor = metaDatas.GetMaterialEditor();
            var targets = editor.targets;
            if (!VersionControlHelper.Checkout(targets)) return;
            Undo.RecordObjects(targets, "LWGUI: Paste Material Properties");
            foreach (Material material in targets) PastePropertiesToMaterial(material, valueMask);
            ValidatePastedMaterials(editor);
        }

        public static void PastePropertiesToMaterial(Material target, uint valueMask = ToolbarHelper.CopyMaterialValueMaskAll)
        {
            valueMask &= _copiedValueMask;
            if (!_copiedMaterial)
            {
                Debug.LogError("LWGUI: Please copy Material Properties first!");
                return;
            }
            if (!target || !VersionControlHelper.Checkout(target)) return;
            Undo.RecordObject(target, "LWGUI: Paste Material Properties");
            for (int i = 0; i < _copiedMaterial.shader.GetPropertyCount(); i++)
            {
                string name = _copiedMaterial.shader.GetPropertyName(i);
                PastePropertyValueToMaterial(target, name, name, valueMask);
            }
            if ((valueMask & (uint)ToolbarHelper.CopyMaterialValueMask.Keyword) != 0)
                target.shaderKeywords = _copiedMaterial.shaderKeywords;
            if ((valueMask & (uint)ToolbarHelper.CopyMaterialValueMask.RenderQueue) != 0)
                target.renderQueue = _copiedMaterial.renderQueue;
            EditorUtility.SetDirty(target);
        }

        public static void PastePropertyToMaterials(MaterialEditor editor, PropertyStaticData property,
            uint valueMask = ToolbarHelper.CopyMaterialValueMaskAll)
        {
            valueMask &= _copiedValueMask;
            if (!_copiedMaterial || _copiedProps.Count == 0 || !editor) return;
            if (!VersionControlHelper.Checkout(editor.targets)) return;
            var targetNames = new List<string>();
            CollectPropertyScope(property, targetNames);
            bool matchNames = _copiedPropertyIsGroup || IsPropertyGroup(property);
            Undo.RecordObjects(editor.targets, "LWGUI: Paste Material Properties");
            foreach (Material material in editor.targets)
            {
                if (matchNames)
                {
                    // Components can contain family-specific controls in any order.
                    // Copy only the common IDs, never map a different field by index.
                    foreach (string name in targetNames)
                        if (_copiedProps.Contains(name))
                            PastePropertyValueToMaterial(material, name, name, valueMask);
                }
                else
                {
                    // A single row may intentionally be pasted into a differently
                    // named row (for example a second tint); retain that workflow.
                    for (int i = 0; i < targetNames.Count && i < _copiedProps.Count; i++)
                        PastePropertyValueToMaterial(material, _copiedProps[i], targetNames[i], valueMask);
                }
            }
            ValidatePastedMaterials(editor);
        }

        private static void ValidatePastedMaterials(MaterialEditor editor)
        {
            // Menu callbacks execute outside the Inspector's Begin/EndChangeCheck.
            // Re-evaluate texture flags, keywords and pass state explicitly.
            UnityEditorExtension.ApplyMaterialPropertyAndDecoratorDrawers(editor.targets);
            foreach (Material material in editor.targets)
            {
                editor.customShaderGUI?.ValidateMaterial(material);
                EditorUtility.SetDirty(material);
                MetaDataHelper.ForceUpdateMaterialMetadataCache(material);
            }
            editor.PropertiesChanged();
        }

        private static void PastePropertyValueToMaterial(Material target, string sourceName, string targetName,
            uint valueMask = ToolbarHelper.CopyMaterialValueMaskAll)
        {
            int sourceIndex = _copiedMaterial.shader.FindPropertyIndex(sourceName);
            int targetIndex = target.shader.FindPropertyIndex(targetName);
            if (sourceIndex < 0 || targetIndex < 0) return;
            var type = _copiedMaterial.shader.GetPropertyType(sourceIndex);
            var targetType = target.shader.GetPropertyType(targetIndex);
            bool scalar = type == ShaderPropertyType.Float || type == ShaderPropertyType.Range;
            bool targetScalar = targetType == ShaderPropertyType.Float || targetType == ShaderPropertyType.Range;
            if (type != targetType && !(scalar && targetScalar)) return;
            switch (type)
            {
                case ShaderPropertyType.Color:
                    if ((valueMask & (uint)ToolbarHelper.CopyMaterialValueMask.Vector) != 0)
                        target.SetColor(targetName, _copiedMaterial.GetColor(sourceName));
                    break;
                case ShaderPropertyType.Vector:
                    if ((valueMask & (uint)ToolbarHelper.CopyMaterialValueMask.Vector) != 0)
                        target.SetVector(targetName, _copiedMaterial.GetVector(sourceName));
                    break;
                case ShaderPropertyType.Texture:
                    if ((valueMask & (uint)ToolbarHelper.CopyMaterialValueMask.Texture) != 0
                        && _copiedMaterial.shader.GetPropertyTextureDimension(sourceIndex) == target.shader.GetPropertyTextureDimension(targetIndex))
                    {
                        target.SetTexture(targetName, _copiedMaterial.GetTexture(sourceName));
                        target.SetTextureScale(targetName, _copiedMaterial.GetTextureScale(sourceName));
                        target.SetTextureOffset(targetName, _copiedMaterial.GetTextureOffset(sourceName));
                    }
                    break;
                case ShaderPropertyType.Int:
                    if ((valueMask & (uint)ToolbarHelper.CopyMaterialValueMask.Float) != 0)
                        target.SetInteger(targetName, _copiedMaterial.GetInteger(sourceName));
                    break;
                case ShaderPropertyType.Float:
                case ShaderPropertyType.Range:
                    if ((valueMask & (uint)ToolbarHelper.CopyMaterialValueMask.Float) != 0)
                        target.SetFloat(targetName, _copiedMaterial.GetFloat(sourceName));
                    break;
            }
        }

		#endregion
		
        private static void EditPresetEvent(string mode, LwguiShaderPropertyPreset presetAsset, List<LwguiShaderPropertyPreset.Preset> targetPresets, MaterialProperty prop, LWGUIMetaDatas metaDatas)
		{
			if (!VersionControlHelper.Checkout(presetAsset))
			{
				Debug.LogError("LWGUI: Can not edit the preset: " + presetAsset);
				return;
			}
			foreach (var targetPreset in targetPresets)
			{
				switch (mode)
				{
					case "Add":
					case "Update":
						targetPreset.AddOrUpdateIncludeExtraProperties(metaDatas, prop);
						break;
					case "Remove":
						targetPreset.RemoveIncludeExtraProperties(metaDatas, prop.name);
						break;
				}
			}
			EditorUtility.SetDirty(presetAsset);
			MetaDataHelper.ForceUpdateMaterialMetadataCache(metaDatas.GetMaterial());
		}

		public static void DoPropertyContextMenus(Rect rect, MaterialProperty prop, LWGUIMetaDatas metaDatas)
		{
			if (Event.current.type != EventType.ContextClick || !rect.Contains(Event.current.mousePosition)) return;
			ShowPropertyContextMenu(rect, prop, metaDatas);
		}

		public static void ShowPropertyContextMenu(Rect rect, MaterialProperty prop, LWGUIMetaDatas metaDatas)
		{

			Event.current.Use();

			var (perShaderData, perMaterialData, perInspectorData) = metaDatas.GetDatas();
			var (propStaticData, propDynamicData) = metaDatas.GetPropDatas(prop);
			var menu = new GenericMenu();

			// 2022+ Material Varant Menus
#if UNITY_2022_1_OR_NEWER
			ReflectionHelper.HandleApplyRevert(menu, prop);
#endif

            // The menu and non-GUI callers use the same validated clipboard path.
            menu.AddItem(Localization.Content("Copy Including Textures"), false,
                () => CopyProperty(metaDatas.GetMaterial(), propStaticData));
            menu.AddItem(Localization.Content("Copy Values Only"), false,
                () => CopyPropertyValues(metaDatas.GetMaterial(), propStaticData));
            GenericMenu.MenuFunction pasteAction = () =>
                PastePropertyToMaterials(metaDatas.GetMaterialEditor(), propStaticData);

			if (_copiedMaterial != null && _copiedProps.Count > 0 && GUI.enabled)
				menu.AddItem(Localization.Content("Paste"), false, pasteAction);
			else
				menu.AddDisabledItem(Localization.Content("Paste"));

			menu.AddSeparator("");

			// Copy Display Name
			menu.AddItem(Localization.Content("Copy Display Name"), false, () =>
			{
				EditorGUIUtility.systemCopyBuffer = Localization.Translate(propStaticData.displayName);
			});

			// Copy Property Names
			menu.AddItem(Localization.Content("Copy Property Names"), false, () =>
			{
				EditorGUIUtility.systemCopyBuffer = prop.name;
				foreach (var extraPropName in propStaticData.extraPropNames)
				{
					EditorGUIUtility.systemCopyBuffer += ", " + extraPropName;
				}
			});

			// menus.AddSeparator("");
			//
			// // Add to Favorites
			// menus.AddItem(new GUIContent("Add to Favorites"), false, () =>
			// {
			// });
			//
			// // Remove from Favorites
			// menus.AddItem(new GUIContent("Remove from Favorites"), false, () =>
			// {
			// });

			// Preset
			if (GUI.enabled)
			{
				menu.AddSeparator("");
				foreach (var activePresetData in perMaterialData.activePresetDatas)
				{
					// Cull self
					if (activePresetData.property == prop) continue;

					var activePreset = activePresetData.preset;
					var (presetPropStaticData, presetPropDynamicData) = metaDatas.GetPropDatas(activePresetData.property);
					var presetAsset = presetPropStaticData.propertyPresetAsset;
					var presetPropDisplayName = Localization.Translate(presetPropStaticData.displayName);
					
					// Cull invisible presets
					if (!presetPropDynamicData.isShowing) continue;

					if (activePreset.GetPropertyValue(prop.name) != null)
					{
						menu.AddItem(new GUIContent(Localization.Translate("Update to Preset") + "/" + presetPropDisplayName + "/" + Localization.Translate("All")), false, () => EditPresetEvent("Update", presetAsset, presetAsset.GetPresets(), prop, metaDatas));
						menu.AddItem(new GUIContent(Localization.Translate("Update to Preset") + "/" + presetPropDisplayName + "/" + activePreset.presetName), false, () => EditPresetEvent("Update", presetAsset, new List<LwguiShaderPropertyPreset.Preset>(){activePreset}, prop, metaDatas));
						menu.AddItem(new GUIContent(Localization.Translate("Remove from Preset") + "/" + presetPropDisplayName + "/" + Localization.Translate("All")), false, () => EditPresetEvent("Remove", presetAsset, presetAsset.GetPresets(), prop, metaDatas));
						menu.AddItem(new GUIContent(Localization.Translate("Remove from Preset") + "/" + presetPropDisplayName + "/" + activePreset.presetName), false, () => EditPresetEvent("Remove", presetAsset, new List<LwguiShaderPropertyPreset.Preset>(){activePreset}, prop, metaDatas));
					}
					else
					{
						menu.AddItem(new GUIContent(Localization.Translate("Add to Preset") + "/" + presetPropDisplayName + "/" + Localization.Translate("All")), false, () => EditPresetEvent("Add", presetAsset, presetAsset.GetPresets(), prop, metaDatas));
						menu.AddItem(new GUIContent(Localization.Translate("Add to Preset") + "/" + presetPropDisplayName + "/" + activePreset.presetName), false, () => EditPresetEvent("Add", presetAsset, new List<LwguiShaderPropertyPreset.Preset>(){activePreset}, prop, metaDatas));
					}
				}
			}
			
			// Custom
			if (propStaticData.baseDrawers != null)
			{
				foreach (var baseDrawer in propStaticData.baseDrawers)
				{
					baseDrawer.GetCustomContextMenus(menu, rect, prop, metaDatas);
				}
			}

			menu.ShowAsContext();
		}

    }
}
