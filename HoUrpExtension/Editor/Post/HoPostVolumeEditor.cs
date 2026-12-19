using System;
using System.Collections.Generic;
using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEditorInternal;
using UnityEditor.Rendering;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    [CustomEditor(typeof(HoPostVolume))]
    internal sealed partial class HoPostVolumeEditor : HoVolumeComponentEditor
    {
        private const float LineHeight = 18.0f;
        private const float LineSpacing = 2.0f;
        private const float LevelAdjustmentInitMarker = -12345.0f;
        private const float RgbSplitInitMarker = -12346.0f;
        private const float LogoOverlayInitMarker = -12347.0f;
        private const float ColorWheelMinSize = 64.0f;
        private const float ColorWheelMaxSize = 120.0f;
        private const float ColorWheelGap = 4.0f;
        private const string TrackballShaderName = "Hidden/Universal Render Pipeline/Editor/Trackball";
        private const string DefaultDistortionTextureGuid = "bc72c17f40a9561680ad914317119289";
        private const string DefaultVhsEdgeNoiseTextureGuid = "76e65726acb0515eb4c21cc6abc0529a";
        private const string DefaultFeatherParticleLargeTextureGuid = "cc32a2cf0c5f5ee183210b156da9b2fb";
        private const string DefaultFeatherParticleSmallTextureGuid = "53789c9120975643a55184a665902245";
        private const string PackageAssetRoot = "Packages/com.hoshader.urp-extension";
        private const bool showAdvancedSettings = false;
        private static Texture2D colorWheelTexture;
        private static GUIStyle colorWheelThumbStyle;
        private static Vector2 colorWheelThumbSize;
        private static Material trackballMaterial;

        private static readonly GUIContent[] BlendModeDisplayNames =
        {
            new GUIContent("正常"),
            new GUIContent("相加"),
            new GUIContent("正片叠底"),
            new GUIContent("滤色"),
            new GUIContent("变暗"),
            new GUIContent("颜色加深"),
            new GUIContent("线性加深"),
            new GUIContent("变亮"),
            new GUIContent("颜色减淡"),
            new GUIContent("叠加"),
            new GUIContent("柔光"),
            new GUIContent("强光"),
            new GUIContent("亮光"),
            new GUIContent("线性光"),
            new GUIContent("点光"),
            new GUIContent("实色混合"),
            new GUIContent("差值"),
            new GUIContent("排除"),
            new GUIContent("减去"),
            new GUIContent("划分"),
            new GUIContent("色相"),
            new GUIContent("饱和度"),
            new GUIContent("颜色"),
            new GUIContent("明度")
        };

        private static readonly string[] ColorGradingWheelModeNames =
        {
            "色轮",
            "对数色轮"
        };

        private static readonly string[] ColorGradingShiftModeNames =
        {
            "色相对色相",
            "色相对饱和度",
            "色相对明度",
            "明度对饱和度"
        };

        private static readonly string[] SixColorNames =
        {
            "红色",
            "黄色",
            "绿色",
            "青色",
            "蓝色",
            "洋红"
        };

        private static readonly string[] LuminanceBandNames =
        {
            "阴影",
            "暗部",
            "中间调",
            "亮部",
            "明亮",
            "高光"
        };

        private static readonly Color[] SixColorSwatches =
        {
            new Color(0.85f, 0.0f, 0.0f),
            new Color(0.78f, 0.78f, 0.0f),
            new Color(0.0f, 0.75f, 0.0f),
            new Color(0.0f, 0.7f, 0.75f),
            new Color(0.0f, 0.08f, 0.75f),
            new Color(0.7f, 0.0f, 0.7f)
        };

        private static readonly Color[] LuminanceBandSwatches =
        {
            new Color(0.08f, 0.08f, 0.08f),
            new Color(0.2f, 0.2f, 0.2f),
            new Color(0.38f, 0.38f, 0.38f),
            new Color(0.58f, 0.58f, 0.58f),
            new Color(0.78f, 0.78f, 0.78f),
            new Color(0.95f, 0.95f, 0.95f)
        };

        private static readonly int[] BlendModeValues =
        {
            (int)HoPostBlendMode.Normal,
            (int)HoPostBlendMode.Add,
            (int)HoPostBlendMode.Multiply,
            (int)HoPostBlendMode.Screen,
            (int)HoPostBlendMode.Darken,
            (int)HoPostBlendMode.ColorBurn,
            (int)HoPostBlendMode.LinearBurn,
            (int)HoPostBlendMode.Lighten,
            (int)HoPostBlendMode.ColorDodge,
            (int)HoPostBlendMode.Overlay,
            (int)HoPostBlendMode.SoftLight,
            (int)HoPostBlendMode.HardLight,
            (int)HoPostBlendMode.VividLight,
            (int)HoPostBlendMode.LinearLight,
            (int)HoPostBlendMode.PinLight,
            (int)HoPostBlendMode.HardMix,
            (int)HoPostBlendMode.Difference,
            (int)HoPostBlendMode.Exclusion,
            (int)HoPostBlendMode.Subtract,
            (int)HoPostBlendMode.Divide,
            (int)HoPostBlendMode.Hue,
            (int)HoPostBlendMode.Saturation,
            (int)HoPostBlendMode.Color,
            (int)HoPostBlendMode.Luminosity
        };

        /// <summary>Search text + sidebar style, remembered per editor type (see EffectBrowserState).</summary>
        private EffectBrowserState effectBrowserState;

        /// <summary>The palette handed to the shared effect browser (see EffectBrowserView).</summary>
        private EffectBrowserCatalog effectBrowserCatalog;

        /// <summary>Row highlight tint for layers that match the current search.</summary>
        private static readonly Color LayerHighlightColor = new Color(0.30f, 0.55f, 0.95f, 0.16f);

        /// <summary>Accent bar drawn on the left edge of a highlighted row.</summary>
        private static readonly Color LayerHighlightAccent = new Color(0.35f, 0.65f, 1.0f, 0.85f);

        private SerializedDataParameter enable;
        private SerializedDataParameter showInSceneView;
        private SerializedDataParameter replaceBuiltinPostProcessing;
        private SerializedProperty layers;
        private SerializedProperty layerValues;
        private ReorderableList layerList;

        public override void OnEnable()
        {
            PropertyFetcher<HoPostVolume> fetcher = new PropertyFetcher<HoPostVolume>(serializedObject);
            enable = Unpack(fetcher.Find(x => x.Enable));
            showInSceneView = Unpack(fetcher.Find(x => x.ShowInSceneView));
            replaceBuiltinPostProcessing = Unpack(fetcher.Find(x => x.ReplaceBuiltinPostProcessing));
            layers = serializedObject.FindProperty("layers");
            layerValues = layers != null ? layers.FindPropertyRelative("m_Value") : null;
            if (layerValues == null || !layerValues.isArray)
            {
                return;
            }

            layerList = new ReorderableList(serializedObject, layerValues, true, false, false, false);
            layerList.drawHeaderCallback = null;
            layerList.headerHeight = 0.0f;
            layerList.elementHeightCallback = GetElementHeight;
            layerList.drawElementCallback = DrawElement;
            layerList.onReorderCallbackWithDetails = OnReorder;
        }

        public override void OnDisable()
        {
            DisableGradientViewControlForThisEditor();
            DisableColorLayerLayerViewControlsForThisEditor();
            DisableSceneLayerLayerViewControlsForThisEditor();
            base.OnDisable();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            PropertyField(enable, new GUIContent("启用图层"));
            PropertyField(replaceBuiltinPostProcessing, new GUIContent("仅使用 Ho 后处理"));
            PropertyField(showInSceneView, new GUIContent("场景视图"));
            if (enable.value.boolValue && ((HoPostVolume)target).active)
            {
                bool? hoOnly = replaceBuiltinPostProcessing.overrideState.boolValue
                    ? replaceBuiltinPostProcessing.value.boolValue
                    : null;
                SceneViewPostProcessingNotice.Draw(showInSceneView.value.boolValue, hoOnly);
            }
            EditorGUILayout.Space(4.0f);
            EnsureEffectBrowser();
            EffectBrowserView.Draw(effectBrowserCatalog, effectBrowserState, DrawLayerList);
            if (!string.IsNullOrEmpty(orderNotice)) EditorGUILayout.HelpBox(orderNotice, MessageType.Info);
            serializedObject.ApplyModifiedProperties();
        }

        private void EnsureEffectBrowser()
        {
            if (effectBrowserState == null)
            {
                effectBrowserState = EffectBrowserState.For("HoPost");
            }

            if (effectBrowserCatalog != null)
            {
                return;
            }

            var entries = new List<EffectBrowserEntry>();
            foreach (var info in HoPostCatalog.All)
            {
                if (!info.InBrowser) continue;
                string keyword = info.Stage == HoPostStage.BeforeTransparents ? "透明物前 光追"
                    : info.UsesSceneInputs ? "屏幕 画面" : "图像 颜色";
                entries.Add(new EffectBrowserEntry((int)info.Effect, info.Label, info.Effect + " " + keyword, info.Icon));
            }
            effectBrowserCatalog = new EffectBrowserCatalog("HoPost", entries.ToArray(),
                effect => HasLayer((HoPostEffect)effect), effect => ToggleEffect((HoPostEffect)effect),
                ResetEffectToDefaults, CountLayersForEffect, effect =>
                {
                    AddLayer((HoPostEffect)effect);
                    ApplyLayerListChanges();
                });
        }

        /// <summary>How many layers use that effect (right-click menu and the highlight count).</summary>
        private int CountLayersForEffect(int effectValue)
        {
            if (layerValues == null || !layerValues.isArray)
            {
                return 0;
            }

            int count = 0;
            for (int index = 0; index < layerValues.arraySize; index++)
            {
                if (GetEffectIndex(layerValues.GetArrayElementAtIndex(index)) == effectValue)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Adds the effect when missing, otherwise puts its layers back to the effect defaults.</summary>
        private void ResetEffectToDefaults(int effectValue)
        {
            HoPostEffect effect = (HoPostEffect)effectValue;
            if (!HasLayer(effect))
            {
                AddLayer(effect);
                ApplyLayerListChanges();
                return;
            }

            Undo.RecordObject(serializedObject.targetObject, "重置后处理效果");
            for (int index = 0; index < layerValues.arraySize; index++)
            {
                SerializedProperty element = layerValues.GetArrayElementAtIndex(index);
                if (GetEffectIndex(element) != effectValue)
                {
                    continue;
                }

                if (HoPostCatalog.Get(effect).UsesSceneInputs)
                    ResetSceneDefaults(element, effect, resetMask: false);
                else
                    ResetEffectDefaults(element, effect);
                if (effect == HoPostEffect.GradientMap)
                {
                    SetGradientMapRamp(element, CreateDefaultGradientMapRamp());
                }
            }

            ApplyLayerListChanges();
        }

        /// <summary>Removes one specific row (the × button), unlike RemoveLayer which drops every match.</summary>
        internal void RemoveLayerAt(int index)
        {
            if (layerValues == null || !layerValues.isArray || index < 0 || index >= layerValues.arraySize)
            {
                return;
            }

            Undo.RecordObject(serializedObject.targetObject, "移除后处理图层");
            layerValues.DeleteArrayElementAtIndex(index);
            ApplyLayerListChanges();
        }

        /// <summary>Pushes the serialized list to the object.</summary>
        internal void ApplyLayerListChanges()
        {
            serializedObject.ApplyModifiedProperties();
            if (serializedObject.targetObject != null)
            {
                EditorUtility.SetDirty(serializedObject.targetObject);
            }
        }

        /// <summary>Array index of a serialized layer element ("layers.m_Value.Array.data[3]").</summary>
        private static int GetLayerArrayIndex(SerializedProperty element)
        {
            if (element == null)
            {
                return -1;
            }

            string path = element.propertyPath;
            int open = path.LastIndexOf('[');
            int close = path.LastIndexOf(']');
            if (open < 0 || close <= open + 1)
            {
                return -1;
            }

            return int.TryParse(path.Substring(open + 1, close - open - 1), out int index) ? index : -1;
        }

        /// <summary>Background tint + accent bar for a layer whose effect matches the search.</summary>
        private void DrawLayerHighlight(Rect rect, SerializedProperty element)
        {
            string query = EffectBrowserView.CurrentQuery;
            if (string.IsNullOrEmpty(query) || effectBrowserCatalog == null)
            {
                return;
            }

            if (!effectBrowserCatalog.LayerEffectMatches(GetEffectIndex(element), query))
            {
                return;
            }

            EditorGUI.DrawRect(rect, LayerHighlightColor);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 2.0f, rect.height), LayerHighlightAccent);
        }

        private void DrawLayerList()
        {
            if (layers == null)
            {
                return;
            }

            if (layerList != null)
            {
                layerList.DoLayoutList();
            }
            else
            {
                EditorGUILayout.PropertyField(layers, true);
            }
        }

        internal float GetElementHeight(int index)
        {
            SerializedProperty element = GetLayerProperty(index);
            if (element == null || !element.isExpanded)
            {
                return LineHeight + 6.0f;
            }

            var info = HoPostCatalog.Get(GetEffect(element));
            int lineCount = info.UsesSceneInputs ? GetSceneLineCount(element) : GetElementLineCount(element);
            if (!info.UsesSceneInputs && CanDrawMask(element)) lineCount += 1 + GetMaskExtraLineCount(element);
            return (LineHeight + LineSpacing) * lineCount + 12.0f;
        }

        private void DrawElement(Rect rect, int index, bool isActive, bool isFocused)
        {
            SerializedProperty element = GetLayerProperty(index);
            if (element == null)
            {
                return;
            }

            if (HoPostCatalog.Get(GetEffect(element)).UsesSceneInputs)
            {
                DrawSceneElement(rect, element);
                return;
            }
            DrawLayerHighlight(rect, element);
            rect.y += 2.0f;
            if (GetEffect(element) == HoPostEffect.SharpenBefore || GetEffect(element) == HoPostEffect.SharpenAfter)
            {
                DrawSharpenElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.RGBSplit)
            {
                DrawRgbSplitElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.RGBBlurV2)
            {
                DrawRgbBlurV2Element(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.IrisBlur)
            {
                DrawIrisBlurElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.LensFlare)
            {
                DrawLensFlareElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.AutoWhiteBalance)
            {
                DrawAutoWhiteBalanceElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.LogoOverlay)
            {
                DrawLogoOverlayElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Fisheye)
            {
                DrawFisheyeElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.GateWeave)
            {
                DrawGateWeaveElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.FilmBreathGateWeave)
            {
                DrawFilmBreathGateWeaveElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.GrainCustom)
            {
                DrawGrainCustomElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.DitheringCustom)
            {
                DrawDitheringCustomElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.BlueNoise)
            {
                DrawBlueNoiseElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.CRTEffects)
            {
                DrawCrtEffectsElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.VHS)
            {
                DrawVhsElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Tube)
            {
                DrawTubeElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Pixelize)
            {
                DrawPixelizeElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.ChangeFrameRate)
            {
                DrawChangeFrameRateElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.DownScaleResolution)
            {
                DrawDownScaleResolutionElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Distortion)
            {
                DrawDistortionElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.RGBChannelSeparator)
            {
                DrawRgbChannelSeparatorElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.VignetteCustom)
            {
                DrawVignetteCustomElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Gradient)
            {
                DrawGradientElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Glow)
            {
                DrawGlowElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.ToonMap)
            {
                DrawToonMapElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.CenterColorCorrection)
            {
                DrawCenterColorCorrectionElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Kuwahara)
            {
                DrawKuwaharaElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Weather)
            {
                DrawWeatherElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Particle)
            {
                DrawParticleElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.CinematicBars)
            {
                DrawCinematicBarsElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.GlitchArt)
            {
                DrawGlitchArtElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.PrismFracture)
            {
                DrawPrismFractureElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Glass)
            {
                DrawGlassElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.SpeedLines)
            {
                DrawSpeedLinesElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.SkyGodRays)
            {
                DrawSkyGodRaysElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.LevelAdjustment)
            {
                DrawLevelAdjustmentElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.GradientMap)
            {
                DrawGradientMapElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.Halftone)
            {
                DrawHalftoneElement(rect, element);
                return;
            }

            if (GetEffect(element) == HoPostEffect.ColorGradingCustom)
            {
                DrawColorGradingCustomElement(rect, element);
            }
            else
            {
                DrawSimpleLayerElement(rect, element);
            }
        }

        private int GetElementLineCount(SerializedProperty element)
        {
            if (element == null)
            {
                return 1;
            }

            HoPostEffect effect = GetEffect(element);
            bool showAdvanced = showAdvancedSettings;

            int lineCount = 1;

            switch (effect)
            {
                case HoPostEffect.SharpenBefore:
                case HoPostEffect.SharpenAfter:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 1;
                    break;
                case HoPostEffect.RGBSplit:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 2 + (GetRgbSplitUsesAngle(element) ? 1 : 0);
                    break;
                case HoPostEffect.RGBBlurV2:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 3;
                    break;
                case HoPostEffect.IrisBlur:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 6;
                    break;
                case HoPostEffect.LensFlare:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 18;
                    break;
                case HoPostEffect.AutoWhiteBalance:
                    lineCount += GetCoreLineCount(false, true, false, false, false, showAdvanced);
                    lineCount += 3;
                    break;
                case HoPostEffect.LogoOverlay:
                    lineCount += GetCoreLineCount(false, true, false, false, false, showAdvanced);
                    lineCount += 24;
                    break;
                case HoPostEffect.Fisheye:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 6;
                    break;
                case HoPostEffect.GateWeave:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 5;
                    break;
                case HoPostEffect.FilmBreathGateWeave:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 7;
                    break;
                case HoPostEffect.GrainCustom:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 2;
                    break;
                case HoPostEffect.DitheringCustom:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += GetDitheringCustomUsesColorMode(element) ? 8 : 8;
                    break;
                case HoPostEffect.BlueNoise:
                    lineCount += GetCoreLineCount(false, true, false, false, false, showAdvanced);
                    lineCount += 8;
                    break;
                case HoPostEffect.CRTEffects:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 2;
                    break;
                case HoPostEffect.VHS:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += GetVhsUsesScanline(element) ? 5 : 4;
                    break;
                case HoPostEffect.Tube:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 4;
                    break;
                case HoPostEffect.Pixelize:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 1;
                    break;
                case HoPostEffect.ChangeFrameRate:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 1;
                    break;
                case HoPostEffect.DownScaleResolution:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 1 + (GetDownScaleUsesCustomResolution(element) ? 2 : 0) + 1;
                    break;
                case HoPostEffect.Distortion:
                    lineCount += GetCoreLineCount(false, false, true, false, false, showAdvanced);
                    lineCount += 8;
                    break;
                case HoPostEffect.RGBChannelSeparator:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 1;
                    break;
                case HoPostEffect.VignetteCustom:
                    lineCount += GetCoreLineCount(false, GetVignetteCustomUsesTintMode(element), false, false, false, showAdvanced);
                    lineCount += 7; // 模式 + 视图控件按钮 + 中心X/Y + 半径 + 柔和度 + 色散开关 + 色散强度
                    break;
                case HoPostEffect.Gradient:
                    lineCount += GetGradientLineCount(element);
                    break;
                case HoPostEffect.Glow:
                    lineCount += GetGlowLineCount(element);
                    break;
                case HoPostEffect.ToonMap:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 1;
                    break;
                case HoPostEffect.CenterColorCorrection:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 11;
                    break;
                case HoPostEffect.Kuwahara:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 7;
                    break;
                case HoPostEffect.Weather:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += GetWeatherLineCount(element);
                    break;
                case HoPostEffect.Particle:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += GetParticleLineCount(element);
                    break;
                case HoPostEffect.CinematicBars:
                    lineCount += GetCoreLineCount(false, true, false, false, false, showAdvanced);
                    lineCount += 3;
                    break;
                case HoPostEffect.GlitchArt:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 8;
                    break;
                case HoPostEffect.PrismFracture:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 11;
                    break;
                case HoPostEffect.Glass:
                    lineCount += GetCoreLineCount(false, true, false, false, false, showAdvanced);
                    lineCount += 17;
                    break;
                case HoPostEffect.GradientMap:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += GetGradientMapLineCount(element);
                    break;
                case HoPostEffect.Halftone:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += GetHalftoneLineCount(element);
                    break;
                case HoPostEffect.SpeedLines:
                    lineCount += GetCoreLineCount(false, true, false, false, false, showAdvanced);
                    lineCount += 11;
                    break;
                case HoPostEffect.SkyGodRays:
                    lineCount += GetCoreLineCount(false, true, false, false, false, showAdvanced);
                    lineCount += 19;
                    break;
                case HoPostEffect.LevelAdjustment:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 6;
                    break;
                case HoPostEffect.ColorGradingCustom:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    lineCount += 19 + (GetColorGradingUsesLogWheels(element) ? 2 : 0);
                    break;
                case HoPostEffect.CustomMaterial:
                    lineCount += GetCoreLineCount(true, true, true, true, true, showAdvanced);
                    break;
                default:
                    lineCount += GetCoreLineCount(false, false, false, false, false, showAdvanced);
                    break;
            }

            return lineCount;
        }

        private static int GetCoreLineCount(bool includeBlendMode, bool includeColor, bool includeTexture, bool includePassIndex, bool includeMaterialOverride, bool showAdvancedFields)
        {
            int count = 0;

            if (includeBlendMode)
            {
                count += 1;
            }

            if (includeColor)
            {
                count += 1;
            }

            if (includeTexture)
            {
                count += 1;
            }

            if (includeMaterialOverride)
            {
                count += 2;
            }

            if (includePassIndex)
            {
                count += 1;
            }

            return count;
        }

        internal void AddLayer(HoPostEffect effect)
        {
            if (layerValues == null || !layerValues.isArray) return;
            Undo.RecordObject(target, "添加后处理图层");
            int index = InsertionIndex(layerValues, effect);
            layerValues.InsertArrayElementAtIndex(index);
            SerializedProperty element = layerValues.GetArrayElementAtIndex(index);
            element.boxedValue = new HoPostLayer();
            SetEnum(element, "effect", (int)effect);
            if (HoPostCatalog.Get(effect).UsesSceneInputs)
                ResetSceneDefaults(element, effect);
            else
            {
                ResetEffectDefaults(element, effect);
                if (effect == HoPostEffect.GradientMap)
                    SetGradientMapRamp(element, CreateDefaultGradientMapRamp());
            }
            SetString(element, "name", GetEffectDisplayName(effect));
            element.isExpanded = true;
            orderNotice = null;
        }

        private void RemoveLayer(HoPostEffect effect)
        {
            if (layerValues == null || !layerValues.isArray)
            {
                return;
            }

            for (int index = layerValues.arraySize - 1; index >= 0; --index)
            {
                if (GetEffect(layerValues.GetArrayElementAtIndex(index)) != effect) continue;
                RemoveLayerAt(index);
                return;
            }
        }

        private void ToggleEffect(HoPostEffect effect)
        {
            if (HasLayer(effect))
            {
                RemoveLayer(effect);
            }
            else
            {
                AddLayer(effect);
            }

            // Context-menu callbacks run after the inspector's normal apply pass; persist the
            // mutation here as well as for the immediate left-click path.
            ApplyLayerListChanges();
        }

        private bool HasLayer(HoPostEffect effect)
        {
            if (layerValues == null || !layerValues.isArray)
            {
                return false;
            }

            int effectIndex = (int)effect;
            for (int index = 0; index < layerValues.arraySize; index++)
            {
                if (GetEffectIndex(layerValues.GetArrayElementAtIndex(index)) == effectIndex)
                {
                    return true;
                }
            }

            return false;
        }

        private SerializedProperty GetLayerProperty(int index)
        {
            if (layerList == null || layerList.serializedProperty == null || index < 0 || index >= layerList.serializedProperty.arraySize)
            {
                return null;
            }

            return layerList.serializedProperty.GetArrayElementAtIndex(index);
        }

        private static GUIContent GetLayerLabel(SerializedProperty layer)
        {
            var info = HoPostCatalog.Get(GetEffect(layer));
            bool early = info.Stage == HoPostStage.BeforeTransparents;
            string stage = early ? "透明物前" : "普通后期";
            return new GUIContent(info.Label + "  ·  " + stage,
                early ? "透明物绘制前混合已有光照。可在同一阶段内排序。" : "按列表顺序处理普通后期。");
        }

        private static string GetEffectDisplayName(HoPostEffect effect) =>
            HoPostCatalog.TryGet(effect, out var info) ? info.Label : effect.ToString();

        private static HoPostEffect GetEffect(SerializedProperty layer)
        {
            var property = layer?.FindPropertyRelative("effect");
            var effect = property == null ? HoPostEffect.CustomMaterial : (HoPostEffect)property.intValue;
            return HoPostCatalog.TryGet(effect, out _) ? effect : HoPostEffect.CustomMaterial;
        }

        private static int GetEffectIndex(SerializedProperty layer)
        {
            return (int)GetEffect(layer);
        }

        private void DrawSimpleLayerElement(Rect rect, SerializedProperty element)
        {
            SerializedProperty enabled = element.FindPropertyRelative("enabled");
            bool isCustomMaterial = GetEffect(element) == HoPostEffect.CustomMaterial;
            float y = rect.y;
            y = DrawFoldoutLine(rect, y, element, enabled);
            if (!element.isExpanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            DrawLayerCoreFields(
                rect.x,
                y,
                rect.width,
                element,
                includeBlendMode: isCustomMaterial,
                includeColor: isCustomMaterial,
                includeTexture: isCustomMaterial,
                includePassIndex: isCustomMaterial,
                includeMaterialOverride: isCustomMaterial,
                includeParameters: false,
                showAdvancedFields: showAdvancedSettings);
            EditorGUI.indentLevel--;
        }

        private float DrawFoldoutLine(Rect rect, float y, SerializedProperty element, SerializedProperty enabled)
        {
            Rect lineRect = new Rect(rect.x, y, rect.width, LineHeight);
            float checkboxWidth = 18.0f;
            SerializedProperty intensity = element.FindPropertyRelative("intensity");
            float presetWidth = LayerPresetButtonSize;
            float removeWidth = 18.0f;
            float intensityWidth = Mathf.Clamp(rect.width * 0.34f, 140.0f, 220.0f);
            float foldoutWidth = Mathf.Max(0.0f, rect.width - checkboxWidth - presetWidth - intensityWidth - removeWidth - 12.0f);

            if (enabled != null)
            {
                Rect enabledRect = new Rect(lineRect.x, lineRect.y, checkboxWidth, lineRect.height);
                enabled.boolValue = EditorGUI.Toggle(enabledRect, enabled.boolValue);
            }

            Rect foldoutRect = new Rect(lineRect.x + checkboxWidth, lineRect.y, foldoutWidth, lineRect.height);
            element.isExpanded = EditorGUI.Foldout(foldoutRect, element.isExpanded, GetLayerLabel(element), true);

            Rect removeRect = new Rect(lineRect.xMax - removeWidth, lineRect.y + 1.0f, removeWidth, lineRect.height - 2.0f);
            if (EffectBrowserView.DrawChromeLessButton(removeRect, new GUIContent("×", "移除这一层")))
            {
                RemoveLayerAt(GetLayerArrayIndex(element));
                return y + LineHeight + LineSpacing;
            }

            Rect presetRect = new Rect(lineRect.xMax - removeWidth - intensityWidth - presetWidth - 6.0f, lineRect.y, presetWidth, lineRect.height);
            DrawLayerPresetButton(presetRect, element);

            if (intensity != null && intensity.propertyType == SerializedPropertyType.Float)
            {
                Rect intensityRect = new Rect(lineRect.xMax - removeWidth - intensityWidth - 2.0f, lineRect.y, intensityWidth, lineRect.height);
                Rect sliderRect = new Rect(intensityRect.x, intensityRect.y + 2.0f, intensityRect.width, intensityRect.height - 4.0f);
                intensity.floatValue = GUI.HorizontalSlider(sliderRect, intensity.floatValue, 0.0f, 1.0f);
            }

            return y + LineHeight + LineSpacing;
        }

        private float DrawLayerCoreFields(
            float x,
            float y,
            float width,
            SerializedProperty element,
            bool includeBlendMode,
            bool includeColor,
            bool includeTexture,
            bool includePassIndex,
            bool includeMaterialOverride,
            bool includeParameters,
            bool showAdvancedFields)
        {
            SerializedProperty blendMode = element.FindPropertyRelative("blendMode");
            SerializedProperty color = element.FindPropertyRelative("color");
            SerializedProperty texture = element.FindPropertyRelative("texture");
            SerializedProperty materialOverride = element.FindPropertyRelative("materialOverride");
            SerializedProperty shaderOverride = element.FindPropertyRelative("shaderOverride");
            SerializedProperty passIndex = element.FindPropertyRelative("passIndex");
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty parameters2 = element.FindPropertyRelative("parameters2");
            SerializedProperty parameters3 = element.FindPropertyRelative("parameters3");
            SerializedProperty parameters4 = element.FindPropertyRelative("parameters4");
            SerializedProperty parameters5 = element.FindPropertyRelative("parameters5");
            SerializedProperty parameters6 = element.FindPropertyRelative("parameters6");
            SerializedProperty parameters7 = element.FindPropertyRelative("parameters7");
            SerializedProperty parameters8 = element.FindPropertyRelative("parameters8");
            SerializedProperty parameters9 = element.FindPropertyRelative("parameters9");
            SerializedProperty parameters10 = element.FindPropertyRelative("parameters10");
            SerializedProperty parameters11 = element.FindPropertyRelative("parameters11");
            SerializedProperty parameters12 = element.FindPropertyRelative("parameters12");

            if (includeBlendMode)
            {
                y = DrawBlendModeLine(x, y, width, blendMode);
            }

            if (includeColor)
            {
                y = DrawPropertyLine(x, y, width, color, "颜色");
            }

            if (includeTexture)
            {
                y = DrawPropertyLine(x, y, width, texture, "纹理");
            }

            if (includeMaterialOverride)
            {
                y = DrawPropertyLine(x, y, width, materialOverride, "材质覆盖");
                y = DrawPropertyLine(x, y, width, shaderOverride, "Shader 覆盖");
            }

            if (includePassIndex)
            {
                y = DrawPropertyLine(x, y, width, passIndex, "Pass 索引");
            }

            if (includeParameters)
            {
                y = DrawPropertyLine(x, y, width, parameters0, "参数 0");
                y = DrawPropertyLine(x, y, width, parameters1, "参数 1");
                y = DrawPropertyLine(x, y, width, parameters2, "参数 2");
                y = DrawPropertyLine(x, y, width, parameters3, "参数 3");
                y = DrawPropertyLine(x, y, width, parameters4, "参数 4");
                y = DrawPropertyLine(x, y, width, parameters5, "参数 5");
                y = DrawPropertyLine(x, y, width, parameters6, "参数 6");
                y = DrawPropertyLine(x, y, width, parameters7, "参数 7");
                y = DrawPropertyLine(x, y, width, parameters8, "参数 8");
                y = DrawPropertyLine(x, y, width, parameters9, "参数 9");
                y = DrawPropertyLine(x, y, width, parameters10, "参数 10");
                y = DrawPropertyLine(x, y, width, parameters11, "参数 11");
                y = DrawPropertyLine(x, y, width, parameters12, "参数 12");
            }

            return y;
        }

        private static float DrawPopupLine(float x, float y, float width, SerializedProperty property, string label, string[] options)
        {
            if (property == null)
            {
                return y;
            }

            Rect lineRect = new Rect(x, y, width, LineHeight);
            int value = Mathf.Clamp(property.intValue, 0, options.Length - 1);
            value = EditorGUI.Popup(lineRect, label, value, options);
            property.intValue = value;
            return y + LineHeight + LineSpacing;
        }

        private static float DrawBlendModeLine(float x, float y, float width, SerializedProperty property)
        {
            if (property == null)
            {
                return y;
            }

            Rect lineRect = new Rect(x, y, width, LineHeight);
            int selected = System.Array.IndexOf(BlendModeValues, property.intValue);
            if (selected < 0)
            {
                selected = 0;
            }

            selected = EditorGUI.Popup(lineRect, new GUIContent("混合模式"), selected, BlendModeDisplayNames);
            property.intValue = BlendModeValues[Mathf.Clamp(selected, 0, BlendModeValues.Length - 1)];
            return y + LineHeight + LineSpacing;
        }

        private static float DrawSliderLine(float x, float y, float width, string label, float value, float min, float max, System.Action<float> setter)
        {
            Rect lineRect = new Rect(x, y, width, LineHeight);
            float newValue = EditorGUI.Slider(lineRect, label, value, min, max);
            setter?.Invoke(newValue);
            return y + LineHeight + LineSpacing;
        }

        private static float DrawPropertyLine(float x, float y, float width, SerializedProperty property, string label)
        {
            if (property == null)
            {
                return y;
            }

            Rect lineRect = new Rect(x, y, width, LineHeight);
            EditorGUI.PropertyField(lineRect, property, new GUIContent(label, property.tooltip));
            return y + LineHeight + LineSpacing;
        }

        private static void DrawSixColorAdjustmentSliders(
            float x,
            ref float y,
            float width,
            int mode,
            ref Vector4 hueVsHueA,
            ref Vector4 hueVsHueB,
            ref Vector4 hueVsSatA,
            ref Vector4 hueVsSatB,
            ref Vector4 hueVsLumA,
            ref Vector4 hueVsLumB)
        {
            float min = mode == 0 ? -180.0f : -1.0f;
            float max = mode == 0 ? 180.0f : 1.0f;
            Color[] swatches = mode == 3 ? LuminanceBandSwatches : SixColorSwatches;
            for (int i = 0; i < SixColorNames.Length; i++)
            {
                float value = GetSixColorAdjustment(mode, i, hueVsHueA, hueVsHueB, hueVsSatA, hueVsSatB, hueVsLumA, hueVsLumB);
                value = DrawSixColorAdjustmentLine(x, y, width, GetSixColorAdjustmentLabel(mode, i), swatches[i], value, min, max);
                SetSixColorAdjustment(mode, i, value, ref hueVsHueA, ref hueVsHueB, ref hueVsSatA, ref hueVsSatB, ref hueVsLumA, ref hueVsLumB);
                y += LineHeight + LineSpacing;
            }
        }

        private static string GetSixColorAdjustmentLabel(int mode, int index)
        {
            if (mode == 3)
            {
                return LuminanceBandNames[Mathf.Clamp(index, 0, LuminanceBandNames.Length - 1)] + "饱和度";
            }

            string colorName = SixColorNames[Mathf.Clamp(index, 0, SixColorNames.Length - 1)];
            switch (mode)
            {
                case 0:
                    return colorName + "色相";
                case 1:
                    return colorName + "饱和度";
                case 2:
                    return colorName + "明度";
                default:
                    return colorName;
            }
        }

        private static float GetSixColorAdjustment(
            int mode,
            int colorIndex,
            Vector4 hueVsHueA,
            Vector4 hueVsHueB,
            Vector4 hueVsSatA,
            Vector4 hueVsSatB,
            Vector4 hueVsLumA,
            Vector4 hueVsLumB)
        {
            int index = mode * 6 + colorIndex;
            switch (index)
            {
                case 0: return hueVsHueA.x;
                case 1: return hueVsHueA.y;
                case 2: return hueVsHueA.z;
                case 3: return hueVsHueA.w;
                case 4: return hueVsHueB.x;
                case 5: return hueVsHueB.y;
                case 6: return hueVsHueB.z;
                case 7: return hueVsHueB.w;
                case 8: return hueVsSatA.x;
                case 9: return hueVsSatA.y;
                case 10: return hueVsSatA.z;
                case 11: return hueVsSatA.w;
                case 12: return hueVsSatB.x;
                case 13: return hueVsSatB.y;
                case 14: return hueVsSatB.z;
                case 15: return hueVsSatB.w;
                case 16: return hueVsLumA.x;
                case 17: return hueVsLumA.y;
                case 18: return hueVsLumA.z;
                case 19: return hueVsLumA.w;
                case 20: return hueVsLumB.x;
                case 21: return hueVsLumB.y;
                case 22: return hueVsLumB.z;
                case 23: return hueVsLumB.w;
                default: return 0.0f;
            }
        }

        private static void SetSixColorAdjustment(
            int mode,
            int colorIndex,
            float value,
            ref Vector4 hueVsHueA,
            ref Vector4 hueVsHueB,
            ref Vector4 hueVsSatA,
            ref Vector4 hueVsSatB,
            ref Vector4 hueVsLumA,
            ref Vector4 hueVsLumB)
        {
            int index = mode * 6 + colorIndex;
            switch (index)
            {
                case 0: hueVsHueA.x = value; break;
                case 1: hueVsHueA.y = value; break;
                case 2: hueVsHueA.z = value; break;
                case 3: hueVsHueA.w = value; break;
                case 4: hueVsHueB.x = value; break;
                case 5: hueVsHueB.y = value; break;
                case 6: hueVsHueB.z = value; break;
                case 7: hueVsHueB.w = value; break;
                case 8: hueVsSatA.x = value; break;
                case 9: hueVsSatA.y = value; break;
                case 10: hueVsSatA.z = value; break;
                case 11: hueVsSatA.w = value; break;
                case 12: hueVsSatB.x = value; break;
                case 13: hueVsSatB.y = value; break;
                case 14: hueVsSatB.z = value; break;
                case 15: hueVsSatB.w = value; break;
                case 16: hueVsLumA.x = value; break;
                case 17: hueVsLumA.y = value; break;
                case 18: hueVsLumA.z = value; break;
                case 19: hueVsLumA.w = value; break;
                case 20: hueVsLumB.x = value; break;
                case 21: hueVsLumB.y = value; break;
                case 22: hueVsLumB.z = value; break;
                case 23: hueVsLumB.w = value; break;
            }
        }

        private static void ResetEffectDefaults(SerializedProperty element, HoPostEffect effect)
        {
            if (element == null)
            {
                return;
            }

            switch (effect)
            {
                case HoPostEffect.AutoWhiteBalance:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.white);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 0.0f, 1.0f, 0.0f));
                    break;
                case HoPostEffect.LogoOverlay:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.white);
                    SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 0.2f, 1.0f));
                    SetVector4(element, "parameters1", new Vector4(0.5f, 0.5f, 0.2f, 1.0f));
                    SetVector4(element, "parameters2", new Vector4(0.5f, 0.5f, 0.2f, 1.0f));
                    SetVector4(element, "parameters3", new Vector4(0.5f, 0.5f, 0.2f, 1.0f));
                    SetVector4(element, "parameters4", new Vector4(0.5f, 0.5f, 0.2f, 1.0f));
                    SetVector4(element, "parameters5", new Vector4(0.5f, 0.5f, 0.2f, 1.0f));
                    SetVector4(element, "parameters6", new Vector4(0.5f, 0.5f, 0.2f, 1.0f));
                    SetVector4(element, "parameters7", new Vector4(0.5f, 0.5f, 0.2f, 1.0f));
                    SetVector4(element, "parameters8", new Vector4(0.0f, 1.0f, 2.0f, 3.0f));
                    SetVector4(element, "parameters9", new Vector4(4.0f, 5.0f, 6.0f, 7.0f));
                    SetVector4(element, "parameters10", Vector4.one);
                    SetVector4(element, "parameters11", Vector4.one);
                    SetVector4(element, "parameters12", new Vector4(LogoOverlayInitMarker, 0.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.Fisheye:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.black);
                    SetVector4(element, "parameters0", new Vector4(0.2f, 1.0f, 0.1f, 0.0f));
                    SetVector4(element, "parameters1", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.IrisBlur:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 1.0f, 1.0f, 0.0f));
                    SetVector4(element, "parameters1", new Vector4(1.0f, 2.0f, 3.0f, 0.0f));
                    SetVector4(element, "parameters2", new Vector4(0.5f, 0.5f, 0.8f, 0.1f));
                    SetVector4(element, "parameters3", Vector4.zero);
                    break;
                case HoPostEffect.GateWeave:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.02f, 20.0f, 0.05f, 15.0f));
                    SetVector4(element, "parameters1", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.FilmBreathGateWeave:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 0.0f, 1.0f, 0.0f));
                    SetVector4(element, "parameters1", new Vector4(0.2f, 1.0f, 1.0f, 0.0f));
                    SetVector4(element, "parameters2", new Vector4(0.0f, 0.0f, 0.0f, 202605.0f));
                    SetVector4(element, "parameters3", Vector4.zero);
                    SetObjectReference(element, "texture", AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath("fb2e393cf06b5458a44a1a40745a45cf")));
                    break;
                case HoPostEffect.GrainCustom:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.5f, 2.0f, 0.9f, 0.0f));
                    SetVector4(element, "parameters1", Vector4.zero);
                    SetObjectReference(element, "texture", LoadDefaultGrainNoiseTexture());
                    break;
                case HoPostEffect.ColorGradingCustom:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(1.0f, 1.0f, 1.0f, 0.0f));
                    SetVector4(element, "parameters1", new Vector4(1.0f, 1.0f, 1.0f, 0.0f));
                    SetVector4(element, "parameters2", new Vector4(1.0f, 1.0f, 1.0f, 0.0f));
                    SetVector4(element, "parameters3", Vector4.zero);
                    SetVector4(element, "parameters4", Vector4.zero);
                    SetVector4(element, "parameters5", Vector4.zero);
                    SetVector4(element, "parameters6", new Vector4(0.3f, 0.55f, 0.0f, 0.0f));
                    SetVector4(element, "parameters7", Vector4.zero);
                    SetVector4(element, "parameters8", Vector4.zero);
                    SetVector4(element, "parameters9", Vector4.zero);
                    SetVector4(element, "parameters10", Vector4.zero);
                    SetVector4(element, "parameters11", Vector4.zero);
                    SetVector4(element, "parameters12", Vector4.zero);
                    break;
                case HoPostEffect.Pixelize:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 1920.0f, 1080.0f, 1.0f));
                    SetVector4(element, "parameters1", new Vector4(0.0f, 1.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.ChangeFrameRate:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(12.0f, 0.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.RGBBlurV2:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", Vector4.zero);
                    break;
                case HoPostEffect.RGBSplit:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 0.35f, 0.0f, RgbSplitInitMarker));
                    break;
                case HoPostEffect.DownScaleResolution:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 0.0f, 0.0f, 1.0f));
                    break;
                case HoPostEffect.Distortion:
                    SetFloat(element, "intensity", 1.0f);
                    SetObjectReference(element, "texture", LoadDefaultDistortionTexture());
                    SetVector4(element, "parameters0", new Vector4(5.0f, 0.1f, 0.2f, 0.1f));
                    SetVector4(element, "parameters1", new Vector4(1.0f, 1.0f, 0.0f, -2.0f));
                    break;
                case HoPostEffect.DitheringCustom:
                    SetFloat(element, "intensity", 1.0f);
                    SetObjectReference(element, "texture", LoadDitheringTexture(0));
                    SetVector4(element, "parameters0", new Vector4(0.0f, 1.0f, 0.0f, 1.0f));
                    SetVector4(element, "parameters1", new Vector4(4.0f, 32.0f, 32.0f, 32.0f));
                    SetVector4(element, "parameters2", new Vector4(0.5f, 0.0f, 0.0f, 0.0f));
                    SetVector4(element, "parameters3", new Vector4(0.1254902f, 0.2f, 0.1764706f, 1.0f));
                    SetVector4(element, "parameters4", new Vector4(0.3372549f, 0.4980392f, 0.3803922f, 1.0f));
                    SetVector4(element, "parameters5", new Vector4(0.8627451f, 0.8862745f, 0.3882353f, 1.0f));
                    break;
                case HoPostEffect.BlueNoise:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.black);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 1.0f, 18.0f, 0.78f));
                    SetVector4(element, "parameters1", new Vector4(0.35f, 0.75f, 0.18f, 12.0f));
                    break;
                case HoPostEffect.CRTEffects:
                    SetFloat(element, "intensity", 1.0f);
                    SetObjectReference(element, "texture", LoadCrtEffectsTexture(0));
                    SetVector4(element, "parameters0", new Vector4(0.0f, 1.0f, 3.0f, 0.0f));
                    break;
                case HoPostEffect.RGBChannelSeparator:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", Vector4.zero);
                    break;
                case HoPostEffect.VignetteCustom:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 1.0f, 0.5f));
                    break;
                case HoPostEffect.Tube:
                    SetFloat(element, "intensity", 1.0f);
                    SetObjectReference(element, "texture", LoadTubeLutTexture(0));
                    SetVector4(element, "parameters0", new Vector4(0.0f, 0.0f, 1.0f, 0.0f));
                    SetVector4(element, "parameters1", Vector4.zero);
                    SetVector4(element, "parameters2", new Vector4(0.0f, 0.0f, 0.0f, TubeInitMarker));
                    break;
                case HoPostEffect.VHS:
                    SetFloat(element, "intensity", 1.0f);
                    SetObjectReference(element, "texture", LoadDefaultVhsEdgeNoiseTexture());
                    SetVector4(element, "parameters0", new Vector4(0.0f, 0.0f, 0.0f, 1.0f));
                    SetVector4(element, "parameters1", new Vector4(1.0f, 0.0f, 0.0f, 1.0f));
                    break;
                case HoPostEffect.Gradient:
                    SetFloat(element, "intensity", 1.0f);
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.SoftLight);
                    SetColor(element, "color", Color.white);
                    SetVector4(element, "parameters0", new Vector4(1.0f, 1.0f, 5.0f, 1.0f));
                    SetVector4(element, "parameters1", new Vector4(0.0f, 0.0f, 0.0f, 0.0f));
                    SetVector4(element, "parameters2", new Vector4(1.0f, 0.5f, 1.0f, 0.0f));
                    SetVector4(element, "parameters3", new Vector4(0.0f, 0.0f, 0.0f, 1.0f));
                    // Two-point geometry defaults: B just below the centre, smooth falloff, aspect 1.
                    SetVector4(element, "parameters4", new Vector4(0.0f, -0.25f, 1.0f, 0.0f));
                    SetVector4(element, "parameters5", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.Glow:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.white);
                    SetVector4(element, "parameters0", new Vector4(1.0f, 0.0f, 2.0f, 0.0f));
                    SetVector4(element, "parameters1", new Vector4(0.2f, 0.0f, 0.0f, 1.0f));
                    SetVector4(element, "parameters2", new Vector4(3.0f, 180.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.ToonMap:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(2.0f, 0.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.CenterColorCorrection:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.18f, 0.0f, 0.0f, 0.0f));
                    SetVector4(element, "parameters1", new Vector4(0.5f, 0.5f, 0.0f, 0.0f));
                    SetVector4(element, "parameters2", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.Kuwahara:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.black);
                    SetVector4(element, "parameters0", new Vector4(3.0f, 1.0f, 0.0f, 0.1f));
                    SetVector4(element, "parameters1", new Vector4(0.25f, 0.05f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.LensFlare:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", new Color(1.0f, 0.86f, 0.55f, 1.0f));
                    SetVector4(element, "parameters0", new Vector4(-0.38f, 0.32f, -18.0f, 1.0f));
                    SetVector4(element, "parameters1", new Vector4(0.065f, 0.34f, 0.92f, 6.0f));
                    SetVector4(element, "parameters2", new Vector4(0.78f, 1.0f, 0.55f, 0.55f));
                    SetVector4(element, "parameters3", new Vector4(0.85f, 2.4f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.Weather:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.white);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 1.0f, 1.0f, 1.0f));
                    SetVector4(element, "parameters1", new Vector4(1.0f, 0.35f, 1.0f, 1.0f));
                    SetVector4(element, "parameters2", new Vector4(1.0f, 1.0f, 1.0f, 0.35f));
                    SetVector4(element, "parameters3", Vector4.one);
                    break;
                case HoPostEffect.Particle:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.white);
                    SetDefaultFeatherParticleTextures(element);
                    SetVector4(element, "parameters0", new Vector4(0.85f, 0.85f, 0.85f, 13.0f));
                    SetVector4(element, "parameters1", new Vector4(0.0f, -90.0f, 0.16f, 0.85f));
                    SetVector4(element, "parameters2", new Vector4(0.5f, 0.58f, 0.0f, 0.0f));
                    SetVector4(element, "parameters3", new Vector4(0.62f, 0.85f, 0.35f, 2.0f));
                    SetVector4(element, "parameters4", new Vector4(0.16f, 0.0f, 0.55f, 0.34f));
                    SetVector4(element, "parameters5", new Vector4(0.0f, 1.0f, 1.0f, 0.22f));
                    SetVector4(element, "parameters6", new Vector4(0.13f, 2.4f, 0.65f, 0.58f));
                    SetVector4(element, "parameters7", new Vector4(1.15f, 1.45f, 0.75f, 1.25f));
                    SetVector4(element, "parameters8", new Vector4(2.0f, 0.0f, 1.0f, 3.0f));
                    SetVector4(element, "parameters9", new Vector4(0.0f, -90.0f, 0.0f, 0.75f));
                    break;
                case HoPostEffect.CinematicBars:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.black);
                    SetVector4(element, "parameters0", new Vector4(2.39f, 0.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.GlitchArt:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.18f, 0.34f, 0.24f, 0.12f));
                    SetVector4(element, "parameters1", new Vector4(0.42f, 1.10f, 0.04f, 7.0f));
                    break;
                case HoPostEffect.PrismFracture:
                    SetFloat(element, "intensity", 1.0f);
                    SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 0.42f, 0.12f));
                    SetVector4(element, "parameters1", new Vector4(0.58f, 0.74f, 15.0f, 0.0f));
                    SetVector4(element, "parameters2", new Vector4(0.38f, 1.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.Glass:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", new Color(0.82f, 0.92f, 1.0f, 1.0f));
                    SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 0.55f, 0.35f));
                    SetVector4(element, "parameters1", new Vector4(0.0f, 0.0f, 0.06f, 6.0f));
                    SetVector4(element, "parameters2", new Vector4(6.0f, 1.0f, 3.0f, 2.0f));
                    SetVector4(element, "parameters3", new Vector4(0.0f, 2.0f, 0.35f, 1.0f));
                    break;
                case HoPostEffect.GradientMap:
                    SetFloat(element, "intensity", 1.0f);
                    // Normal + the black-to-white ramp: adding the effect turns the image into its
                    // own luminance, which is the behaviour artists expect from a gradient map with
                    // its default ramp. The ramp itself is a Unity Gradient (see Filters/GradientMap.cs).
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
                    SetVector4(element, "parameters0", new Vector4(0.0f, 0.0f, 1.0f, 0.0f));
                    SetVector4(element, "parameters6", Vector4.zero);
                    SetGradientMapRamp(element, CreateDefaultGradientMapRamp());
                    break;
                case HoPostEffect.Halftone:
                    SetFloat(element, "intensity", 1.0f);
                    // Defaults to the look an artist expects from "网点": black ink dots in the
                    // shadows of an otherwise untouched image (mode 1 round, 6 px cells at 45
                    // degrees, dark areas inked, white paper, OverInk). See Documentation~/后处理/Halftone.md.
                    SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
                    SetColor(element, "color", Color.black);
                    SetVector4(element, "parameters0", new Vector4(1.0f, 0.0f, 0.0f, 1.0f));
                    SetVector4(element, "parameters1", new Vector4(6.0f, 45.0f, 1.0f, 0.15f));
                    SetVector4(element, "parameters2", new Vector4(1.0f, 1.0f, 1.0f, 0.0f));
                    SetVector4(element, "parameters3", new Vector4(1.0f, 0.0f, 3.0f, 0.0f));
                    SetVector4(element, "parameters4", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
                    break;
                case HoPostEffect.SpeedLines:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.black);
                    SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 0.34f, 0.82f));
                    SetVector4(element, "parameters1", new Vector4(88.0f, 0.24f, 0.72f, 0.05f));
                    SetVector4(element, "parameters2", new Vector4(2.0f, 0.0f, 0.16f, 2.0f));
                    SetVector4(element, "parameters3", new Vector4(0.55f, 0.10f, 10.0f, 0.10f));
                    break;
                case HoPostEffect.SkyGodRays:
                    SetFloat(element, "intensity", 1.0f);
                    SetColor(element, "color", Color.white);
                    SetVector4(element, "parameters0", new Vector4(1.22f, 0.99f, 181.0f, 1.08f));
                    SetVector4(element, "parameters1", new Vector4(130.0f, 85.0f, 234.0f, -53.0f));
                    SetVector4(element, "parameters2", new Vector4(1.04f, 146.0f, 3.0f, 3.0f));
                    SetVector4(element, "parameters3", new Vector4(32.0f, 0.36f, 0.0f, 0.21f));
                    break;
                case HoPostEffect.LED:
                case HoPostEffect.CameraSwitcher:
                case HoPostEffect.TransparentBackground:
                    SetFloat(element, "intensity", 1.0f);
                    break;
            }
        }

        private static void ResetLayerDefaults(SerializedProperty element)
        {
            if (element == null)
            {
                return;
            }

            SetBool(element, "enabled", true);
            SetEnum(element, "effect", (int)HoPostEffect.CustomMaterial);
            SetObjectReference(element, "materialOverride", null);
            SetObjectReference(element, "shaderOverride", null);
            SetInt(element, "passIndex", 0);
            SetFloat(element, "intensity", 1.0f);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
            SetColor(element, "color", Color.white);
            SetObjectReference(element, "texture", null);
            SetObjectReference(element, "logoTexture0", null);
            SetObjectReference(element, "logoTexture1", null);
            SetObjectReference(element, "logoTexture2", null);
            SetObjectReference(element, "logoTexture3", null);
            SetObjectReference(element, "logoTexture4", null);
            SetObjectReference(element, "logoTexture5", null);
            SetObjectReference(element, "logoTexture6", null);
            SetObjectReference(element, "logoTexture7", null);
            SetVector4(element, "parameters0", Vector4.zero);
            SetVector4(element, "parameters1", Vector4.zero);
            SetVector4(element, "parameters2", Vector4.zero);
            SetVector4(element, "parameters3", Vector4.zero);
            SetVector4(element, "parameters4", Vector4.zero);
            SetVector4(element, "parameters5", Vector4.zero);
            SetVector4(element, "parameters6", Vector4.zero);
            SetVector4(element, "parameters7", Vector4.zero);
            SetVector4(element, "parameters8", Vector4.zero);
            SetVector4(element, "parameters9", Vector4.zero);
            SetVector4(element, "parameters10", Vector4.zero);
            SetVector4(element, "parameters11", Vector4.zero);
            SetVector4(element, "parameters12", Vector4.zero);
        }

        private static void SetBool(SerializedProperty element, string name, bool value)
        {
            SerializedProperty property = element.FindPropertyRelative(name);
            if (property != null && property.propertyType == SerializedPropertyType.Boolean)
            {
                property.boolValue = value;
            }
        }

        private static void SetInt(SerializedProperty element, string name, int value)
        {
            SerializedProperty property = element.FindPropertyRelative(name);
            if (property != null && property.propertyType == SerializedPropertyType.Integer)
            {
                property.intValue = value;
            }
        }

        private static void SetFloat(SerializedProperty element, string name, float value)
        {
            SerializedProperty property = element.FindPropertyRelative(name);
            if (property != null && property.propertyType == SerializedPropertyType.Float)
            {
                property.floatValue = value;
            }
        }

        private static void SetEnum(SerializedProperty element, string name, int value)
        {
            SerializedProperty property = element.FindPropertyRelative(name);
            if (property != null && property.propertyType == SerializedPropertyType.Enum)
            {
                property.intValue = value;
            }
        }

        private static void SetColor(SerializedProperty element, string name, Color value)
        {
            SerializedProperty property = element.FindPropertyRelative(name);
            if (property != null && property.propertyType == SerializedPropertyType.Color)
            {
                property.colorValue = value;
            }
        }

        private static void SetObjectReference(SerializedProperty element, string name, UnityEngine.Object value)
        {
            SerializedProperty property = element.FindPropertyRelative(name);
            if (property != null && property.propertyType == SerializedPropertyType.ObjectReference)
            {
                property.objectReferenceValue = value;
            }
        }

        private static void SetVector4(SerializedProperty element, string name, Vector4 value)
        {
            SerializedProperty property = element.FindPropertyRelative(name);
            if (property != null && property.propertyType == SerializedPropertyType.Vector4)
            {
                property.vector4Value = value;
            }
        }

    }
}
