using System.Collections.Generic;
using HoUrpExtension.PostProcessing;
using HoUrpExtension.AttributeComposite;
using UnityEditor;
using UnityEditorInternal;
using UnityEditor.Rendering;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static readonly string[] BlurResolutionOptions =
        {
            "半密度采样（跳过1个）",
            "四分之一密度（跳过3个）",
            "完整采样"
        };

        private static void DrawBlurResolution(Rect rect, ref float y, SerializedProperty element)
        {
            SerializedProperty resolution = element.FindPropertyRelative("blurResolution");
            if (resolution == null)
            {
                return;
            }

            resolution.enumValueIndex = EditorGUI.Popup(
                new Rect(rect.x, y, rect.width, LineHeight),
                "滤波分辨率",
                Mathf.Clamp(resolution.enumValueIndex, 0, BlurResolutionOptions.Length - 1),
                BlurResolutionOptions);
            y += LineHeight + LineSpacing;
        }

        private void DrawSceneElement(Rect rect, SerializedProperty element)
        {
            rect.y += 2.0f;
            DrawLayerHighlight(rect, element);
            SerializedProperty enabledProperty = element.FindPropertyRelative("enabled");
            float y = DrawFoldoutLine(rect, rect.y, element, enabledProperty);
            if (!element.isExpanded)
            {
                if (IsSceneLayerDirectionDistanceViewControlActive(element))
                {
                    SceneLayerDirectionDistanceViewControl.Stop();
                }

                if (IsSceneLayerCenterRadiusViewControlActive(element))
                {
                    SceneLayerCenterRadiusViewControl.Stop();
                }

                return;
            }

            EditorGUI.indentLevel++;
            HoPostEffect effect = GetEffect(element);
            bool rtLighting = HoPostCatalog.IsRTLightingEffect(effect);
            DrawCoreFields(
                rect,
                ref y,
                element,
                includeColorBlend: !rtLighting && effect != HoPostEffect.DepthOfField,
                includeTexture: effect == HoPostEffect.SurfaceMaterial,
                includePassIndex: effect == HoPostEffect.SurfaceMaterial,
                includeMaterialOverride: effect == HoPostEffect.SurfaceMaterial);
            if (rtLighting)
                DrawRTLightingProperties(rect, ref y, element, effect);
            if (CanDrawMask(element)) DrawMaskProperties(rect, ref y, element);

            switch (effect)
            {
                case HoPostEffect.EdgeLight:
                    DrawEdgeLightProperties(rect, ref y, element);
                    break;
                case HoPostEffect.Outline:
                    DrawOutlineProperties(rect, ref y, element);
                    break;
                case HoPostEffect.DropShadow:
                    DrawDropShadowProperties(rect, ref y, element);
                    break;
                case HoPostEffect.DepthOfField:
                    DrawDepthOfFieldProperties(rect, ref y, element);
                    break;
                case HoPostEffect.BokehZoomBlur:
                    DrawBokehZoomProperties(rect, ref y, element);
                    break;
                case HoPostEffect.PostLighting:
                    DrawPostLightingProperties(rect, ref y, element);
                    break;
                case HoPostEffect.SkyTyndall:
                    DrawSkyTyndallProperties(rect, ref y, element);
                    break;
                case HoPostEffect.DepthFog:
                    DrawDepthFogProperties(rect, ref y, element);
                    break;
            }

            EditorGUI.indentLevel--;
        }

        private static int GetSceneLineCount(SerializedProperty element) =>
            SceneParameterRows(element) + (CanDrawMask(element) ? GetMaskExtraLineCount(element) : -1);

        private static int SceneParameterRows(SerializedProperty element)
        {
            switch (GetEffect(element))
            {
                case HoPostEffect.EdgeLight:
                    return 16;
                case HoPostEffect.Outline:
                    return 11;
                case HoPostEffect.DepthOfField:
                    return GetDepthOfFieldLineCount(element);
                case HoPostEffect.BokehZoomBlur:
                    return GetBokehZoomLineCount(element);
                case HoPostEffect.PostLighting:
                    return GetPostLightingLineCount(element);
                case HoPostEffect.SkyTyndall:
                    return GetSkyTyndallLineCount(element);
                case HoPostEffect.DepthFog:
                    // foldout + colour + blend mode + mask switch, then the fog rows
                    return 4 + GetDepthFogLineCount(element);
                case HoPostEffect.SurfaceMaterial:
                    return 7;
                case HoPostEffect.RTDI:
                    return 11;
                case HoPostEffect.RTGI:
                    return 10;
                case HoPostEffect.DropShadow:
                default:
                    return 9;
            }
        }

        private static void DrawCoreFields(Rect rect, ref float y, SerializedProperty element, bool includeColorBlend, bool includeTexture, bool includePassIndex, bool includeMaterialOverride)
        {
            if (includeColorBlend)
            {
                DrawPropertyLine(rect, ref y, element, "color", "颜色");
                DrawPropertyLine(rect, ref y, element, "blendMode", "混合模式");
            }

            if (includeTexture)
            {
                DrawPropertyLine(rect, ref y, element, "texture", "纹理");
            }

            if (includeMaterialOverride)
            {
                DrawPropertyLine(rect, ref y, element, "materialOverride", "材质覆盖");
                DrawPropertyLine(rect, ref y, element, "shaderOverride", "Shader 覆盖");
            }

            if (includePassIndex)
            {
                DrawPropertyLine(rect, ref y, element, "passIndex", "Pass 索引");
            }
        }

        private static void DrawRTLightingProperties(
            Rect rect,
            ref float y,
            SerializedProperty element,
            HoPostEffect effect)
        {
            DrawPropertyLine(rect, ref y, element, effect == HoPostEffect.RTDI ? "rtLightingMode" : "rtIndirectMode", "消费模式");
            DrawPropertyLine(rect, ref y, element, "rtGain", "光照增益");
            DrawPropertyLine(rect, ref y, element, "rtExposure", "曝光（EV）");
            DrawPropertyLine(rect, ref y, element, "rtTint", "光照颜色（HDR）");
            DrawPropertyLine(rect, ref y, element, "rtDiffuseWeight", "Diffuse 权重");
            if (effect == HoPostEffect.RTDI)
                DrawPropertyLine(rect, ref y, element, "rtSpecularWeight", "Specular 权重");
            DrawPropertyLine(rect, ref y, element, "rtEmissionWeight", "替换时保留自发光");
            DrawPropertyLine(rect, ref y, element, "rtReceiver", "材质接收范围");
            DrawPropertyLine(rect, ref y, element, "rtDepthRange", "接收深度范围（0=关闭）");
        }

        private const float MaskToggleWidth = 62.0f;

        /// <summary>
        /// Mask selection and domain rows share their exact line budget with GetMaskExtraLineCount.
        /// </summary>
        private static void DrawMaskProperties(Rect rect, ref float y, SerializedProperty element)
        {
            SerializedProperty useMask = element.FindPropertyRelative("useMask");
            SerializedProperty invertMask = element.FindPropertyRelative("invertMask");
            SerializedProperty debugMask = element.FindPropertyRelative("debugMask");
            if (useMask == null || invertMask == null || debugMask == null)
            {
                return;
            }

            Rect row = new Rect(rect.x, y, rect.width, LineHeight);
            Rect invertRect = new Rect(row.xMax - MaskToggleWidth, row.y, MaskToggleWidth, row.height);
            Rect debugRect = new Rect(invertRect.x - MaskToggleWidth, row.y, MaskToggleWidth, row.height);
            Rect enableRect = new Rect(debugRect.x - MaskToggleWidth, row.y, MaskToggleWidth, row.height);
            float labelWidth = Mathf.Max(0.0f, enableRect.x - row.x - 4.0f);
            EditorGUI.LabelField(
                new Rect(row.x, row.y, labelWidth, row.height),
                new GUIContent("遮罩", "选择具名选区、表面或几何覆盖率。反选在指定范围内生效，调试直接预览本层遮罩。"));
            useMask.boolValue = EditorGUI.ToggleLeft(enableRect, "启用", useMask.boolValue);
            invertMask.boolValue = EditorGUI.ToggleLeft(invertRect, "反转", invertMask.boolValue);
            debugMask.boolValue = EditorGUI.ToggleLeft(debugRect, "调试", debugMask.boolValue);
            y += LineHeight + LineSpacing;
            if (!useMask.boolValue && !debugMask.boolValue) return;
            var sourceProperty = element.FindPropertyRelative("maskSource");
            var sourceRect = new Rect(rect.x, y, rect.width, LineHeight);
            EditorGUI.BeginProperty(sourceRect, new GUIContent("遮罩来源"), sourceProperty);
            sourceProperty.intValue = EditorGUI.IntPopup(sourceRect, "遮罩来源", sourceProperty.intValue,
                MaskSourceLabels, MaskSourceValues);
            EditorGUI.EndProperty();
            y += LineHeight + LineSpacing;
            var source = (HoACQueryKind)sourceProperty.intValue;
            if (source is HoACQueryKind.SelectionGroup or HoACQueryKind.SelectionWithMaterial)
            {
                var name = element.FindPropertyRelative("maskSemanticName");
                var names = HoACSurfaceCatalog.SharedSelectionNames;
                var labels = new string[names.Count + 1];
                labels[0] = "未指定";
                int selected = 0;
                for (int i = 0; i < names.Count; i++)
                {
                    labels[i + 1] = names[i];
                    if (names[i] == name.stringValue) selected = i + 1;
                }
                if (selected == 0 && !string.IsNullOrEmpty(name.stringValue))
                    labels[0] = "选区已失效（" + name.stringValue + "）";
                EditorGUI.BeginChangeCheck();
                int next = EditorGUI.Popup(new Rect(rect.x, y, rect.width, LineHeight), "共享选区", selected, labels);
                if (EditorGUI.EndChangeCheck() && next > 0) name.stringValue = names[next - 1];
                y += LineHeight + LineSpacing;
            }
            else if (source == HoACQueryKind.Group || source == HoACQueryKind.Identity)
                DrawPropertyLine(rect, ref y, element, "maskId", source == HoACQueryKind.Group ? "遮罩 ID" : "完整身份 ID");
            if (source == HoACQueryKind.SelectionWithMaterial)
            {
                var filter = element.FindPropertyRelative("maskMaterialSemanticName");
                var entries = HoSemanticSchema.Declarations;
                var labels = new string[entries.Count];
                int selected = -1;
                for (int i = 0; i < entries.Count; i++)
                {
                    labels[i] = entries[i].displayName;
                    if (entries[i].name == filter.stringValue) selected = i;
                }
                EditorGUI.BeginChangeCheck();
                int next = EditorGUI.Popup(new Rect(rect.x, y, rect.width, LineHeight), "材质限定", selected, labels);
                if (EditorGUI.EndChangeCheck() && next >= 0) filter.stringValue = entries[next].name;
                y += LineHeight + LineSpacing;
            }
            DrawPropertyLine(rect, ref y, element, "maskDomain", "选择与反选范围");
            if (ShowStrictExclusion(element))
                DrawPropertyLine(rect, ref y, element, "rtStrictExclusion", "严格排除边缘");
            HoACQueryDescriptor query = ResolveMask(element);
            if (!string.IsNullOrEmpty(query.Error))
            {
                EditorGUI.HelpBox(new Rect(rect.x, y, rect.width, LineHeight * 2 + LineSpacing), query.Error, MessageType.Warning);
                y += (LineHeight + LineSpacing) * 2;
            }
        }

        private static readonly string[] MaskSourceLabels =
        {
            "已登记表面", "具名选区", "具名选区 + 材质限定", "整个区域遮罩", "表面身份", "场景几何", "描边", "全屏"
        };
        private static readonly int[] MaskSourceValues =
        {
            (int)HoACQueryKind.TotalCoverage, (int)HoACQueryKind.SelectionGroup, (int)HoACQueryKind.SelectionWithMaterial,
            (int)HoACQueryKind.Group, (int)HoACQueryKind.Identity, (int)HoACQueryKind.Geometry,
            (int)HoACQueryKind.Outline, (int)HoACQueryKind.Screen
        };

        private static bool ShowStrictExclusion(SerializedProperty element) =>
            HoPostCatalog.IsRTLightingEffect(GetEffect(element)) &&
            element.FindPropertyRelative("invertMask").boolValue;

        private static int GetMaskExtraLineCount(SerializedProperty element)
        {
            if (!element.FindPropertyRelative("useMask").boolValue && !element.FindPropertyRelative("debugMask").boolValue) return 0;
            HoACQueryKind source = (HoACQueryKind)element.FindPropertyRelative("maskSource").intValue;
            return 2 + (source == HoACQueryKind.SelectionWithMaterial ? 2 : source == HoACQueryKind.SelectionGroup || source == HoACQueryKind.Group || source == HoACQueryKind.Identity ? 1 : 0)
                + (ShowStrictExclusion(element) ? 1 : 0)
                + (string.IsNullOrEmpty(ResolveMask(element).Error) ? 0 : 2);
        }

        private static HoACQueryDescriptor ResolveMask(SerializedProperty element)
        {
            return HoACQueryDescriptor.Resolve((HoACQueryKind)element.FindPropertyRelative("maskSource").intValue,
                element.FindPropertyRelative("maskSemanticName").stringValue,
                element.FindPropertyRelative("maskId").intValue,
                (HoACMaskDomain)element.FindPropertyRelative("maskDomain").intValue,
                element.FindPropertyRelative("maskMaterialSemanticName").stringValue);
        }

        private static void DrawPropertyLine(Rect rect, ref float y, SerializedProperty element, string propertyName, string label)
        {
            SerializedProperty property = element.FindPropertyRelative(propertyName);
            if (property == null)
            {
                return;
            }

            EditorGUI.PropertyField(new Rect(rect.x, y, rect.width, LineHeight), property, new GUIContent(label, property.tooltip));
            y += LineHeight + LineSpacing;
        }

        private static void ResetSceneDefaults(SerializedProperty element, HoPostEffect effect, bool resetMask = true)
        {
            SetBool(element, "enabled", true);
            SetEnum(element, "effect", (int)effect);
            SetString(element, "name", GetEffectDisplayName(effect));
            SetObjectReference(element, "materialOverride", null);
            SetObjectReference(element, "shaderOverride", null);
            SetObjectReference(element, "texture", null);
            SetInt(element, "passIndex", 0);
            SetEnum(element, "rtLightingMode", (int)HoLightingBlendMode.Replace);
            SetEnum(element, "rtIndirectMode", (int)HoLightingBlendMode.Additive);
            SetFloat(element, "rtGain", 1.0f);
            SetFloat(element, "rtExposure", 0.0f);
            SetColor(element, "rtTint", Color.white);
            SetFloat(element, "rtDiffuseWeight", 1.0f);
            SetFloat(element, "rtSpecularWeight", 1.0f);
            SetFloat(element, "rtEmissionWeight", 1.0f);
            SetEnum(element, "rtReceiver", (int)HoLightingReceiver.All);
            element.FindPropertyRelative("rtDepthRange").vector2Value = Vector2.zero;
            SetFloat(element, "intensity", 1.0f);
            SetColor(element, "color", Color.white);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Add);
            SetVector4(element, "parameters0", Vector4.zero);
            SetVector4(element, "parameters1", Vector4.zero);
            SetVector4(element, "parameters2", Vector4.zero);
            SetVector4(element, "parameters3", Vector4.zero);
            SetVector4(element, "parameters4", Vector4.zero);
            SetVector4(element, "parameters5", Vector4.zero);
            SetObjectReference(element, "depthOfFieldFocusTarget", null);
            SetString(element, "depthOfFieldFocusTargetPath", string.Empty);
            SetFloat(element, "depthOfFieldFocusOffset", 0.0f);
            SetObjectReference(element, "bokehZoomFocusTarget", null);
            SetString(element, "bokehZoomFocusTargetPath", string.Empty);
            SetFloat(element, "bokehZoomFocusOffset", 0.0f);
            if (resetMask)
            {
                SetBool(element, "useMask", effect == HoPostEffect.DropShadow);
                SetBool(element, "invertMask", false);
                SetBool(element, "rtStrictExclusion", HoPostCatalog.IsRTLightingEffect(effect));
                SetBool(element, "debugMask", false);
                SetEnum(element, "maskSource", (int)HoACQueryKind.TotalCoverage);
                SetEnum(element, "maskDomain", (int)HoACMaskDomain.Screen);
                SetString(element, "maskSemanticName", string.Empty);
                SetString(element, "maskMaterialSemanticName", string.Empty);
                SetInt(element, "maskId", 1);
            }

            switch (effect)
            {
                case HoPostEffect.EdgeLight:
                    SetColor(element, "color", new Color(1.0f, 0.82f, 0.55f, 1.0f));
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Add);
                    SetVector4(element, "parameters0", new Vector4(0.45f, 2.0f, 0.35f, 1.0f));
                    SetVector4(element, "parameters1", new Vector4(0.0f, 1.0f, 0.0f, 0.0f));
                    SetVector4(element, "parameters2", new Vector4(1.0f, 0.65f, 0.45f, 1.0f));
                    break;
                case HoPostEffect.RTDI:
                    SetString(element, "name", "RTDI 直接光");
                    SetEnum(element, "rtLightingMode", (int)HoLightingBlendMode.Replace);
                    SetFloat(element, "intensity", 1.0f);
                    break;
                case HoPostEffect.RTGI:
                    SetString(element, "name", "RTGI 间接光");
                    SetFloat(element, "intensity", 0.25f);
                    break;
                case HoPostEffect.Outline:
                    SetColor(element, "color", Color.black);
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
                    SetVector4(element, "parameters0", new Vector4(0.85f, 0.85f, 0.45f, 0.11f));
                    SetVector4(element, "parameters1", new Vector4(0.08f, 0.85f, 0.32f, 0.9f));
                    break;
                case HoPostEffect.DropShadow:
                    SetColor(element, "color", new Color(0.0f, 0.0f, 0.0f, 0.65f));
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Multiply);
                    SetVector4(element, "parameters0", new Vector4(0.35f, -45.0f, 0.85f, 6.0f));
                    SetVector4(element, "parameters1", new Vector4(1.0f, 0.0f, 0.0f, 1.0f));
                    break;
                case HoPostEffect.DepthFog:
                    SetColor(element, "color", new Color(0.66f, 0.71f, 0.76f, 1.0f));
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
                    // Depth slot on (exponential, 5 m -> 400 m), height slot off: the usual "distance
                    // haze" starting point. Both slots and their switches are documented in
                    // Documentation~/后处理/DepthFog.md.
                    SetVector4(element, "parameters0", new Vector4(1.0f, (float)HoPostFogDepthMode.Exponential, 5.0f, 400.0f));
                    SetVector4(element, "parameters1", new Vector4(0.01f, 0.6f, 1.0f, 0.3f));
                    SetVector4(element, "parameters2", new Vector4(0.49f, 0.58f, 0.71f, 0.0f));
                    SetVector4(element, "parameters3", new Vector4((float)HoPostFogHeightMode.WindowBelow, (float)HoPostFogHeightReference.World, 0.0f, 12.0f));
                    SetVector4(element, "parameters4", new Vector4(1.0f, 0.5f, 0.85f, 0.88f));
                    SetVector4(element, "parameters5", new Vector4(0.92f, (float)HoPostFogSkyMode.Skip, 0.4f, 0.5f));
                    break;
                case HoPostEffect.BokehZoomBlur:
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Add);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 10.0f, 50.0f, 5.6f));
                    SetVector4(element, "parameters1", new Vector4(0.2f, 1.0f, 0.25f, 1.0f));
                    SetVector4(element, "parameters2", new Vector4(0.0f, 0.0f, 1.0f, 1.0f));
                    SetVector4(element, "parameters3", new Vector4(3.0f, 1.0f, 1.0f, 1.0f));
                    SetVector4(element, "parameters4", new Vector4(6.0f, 1.0f, 0.0f, 0.0f));
                    SetVector4(element, "parameters5", new Vector4(1.0f, 0.0f, 0.25f, 0.0f));
                    break;
                case HoPostEffect.DepthOfField:
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
                    SetVector4(element, "parameters0", new Vector4(1.0f, 10.0f, 50.0f, 5.6f));
                    SetVector4(element, "parameters1", new Vector4(10.0f, 30.0f, 18.0f, 1.0f));
                    SetVector4(element, "parameters2", new Vector4(5.0f, 1.0f, 0.0f, 0.0f));
                    SetVector4(element, "parameters3", new Vector4(3.0f, 1.35f, 1.0f, 1.0f));
                    break;
                case HoPostEffect.PostLighting:
                    SetColor(element, "color", new Color(1.0f, 0.82f, 0.55f, 1.0f));
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Screen);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 0.55f, 0.18f, 0.38f));
                    SetVector4(element, "parameters1", new Vector4(90.0f, 1.15f, 0.06f, 0.55f));
                    SetVector4(element, "parameters2", new Vector4(0.5f, 0.58f, 0.62f, 0.28f));
                    SetVector4(element, "parameters3", new Vector4(1.0f, 0.84f, 0.62f, 1.0f));
                    SetVector4(element, "parameters4", new Vector4(0.0f, 0.0f, 0.0f, 1.0f));
                    SetVector4(element, "parameters5", new Vector4(0.35f, 0.28f, 0.0f, 0.45f));
                    break;
                case HoPostEffect.SkyTyndall:
                    SetColor(element, "color", new Color(1.0f, 0.72f, 0.42f, 1.0f));
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Screen);
                    SetVector4(element, "parameters0", new Vector4(1.0f, 8.0f, 1.52f, 1.15f));
                    SetVector4(element, "parameters1", new Vector4(0.65f, 1.0f, 0.70f, 2.0f));
                    SetVector4(element, "parameters2", new Vector4(0.72f, 0.45f, 1.15f, 0.75f));
                    SetVector4(element, "parameters3", new Vector4(0.68f, 0.0f, 1.0f, 1.0f));
                    SetVector4(element, "parameters4", new Vector4(0.0f, 1.0f, 90.0f, 0.0f));
                    SetVector4(element, "parameters5", new Vector4(0.06f, 1.2f, 0.0f, 0.99f));
                    break;
                case HoPostEffect.SurfaceMaterial:
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
                    break;
            }
        }

        private static void SetString(SerializedProperty element, string propertyName, string value)
        {
            SerializedProperty property = element.FindPropertyRelative(propertyName);
            if (property != null)
            {
                property.stringValue = value;
            }
        }

    }
}
